using Godot;
using System.Runtime.CompilerServices;
using Fronglet.Landscape;
using Fronglet.Props.LandscapeFlora;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class PixelWorld
{
    internal static readonly bool LandscapeFloraEnabled=OS.GetCmdlineUserArgs().Contains("--landscape-next") && !OS.GetCmdlineUserArgs().Contains("--next-visual-saves");
    private sealed record ResolvedPlant(FloraKey Key);
    private sealed record SpritePlant(FloraStamp Stamp,Texture2D Texture);
    private ConditionalWeakTable<WorldProp,ResolvedPlant>? _floraKeys;
    private readonly SpritePlant?[] _floraStamps=new SpritePlant?[FloraKey.Capacity];
    private LandscapeWind.Frame _floraWind;
    private double _floraWindTime=double.NaN;
    private int _floraWindSeed;
    internal FloraKey FloraKeyFor(WorldProp p)
    {
        _floraKeys??=new();
        if(_floraKeys.TryGetValue(p,out var held))return held.Key;
        uint key=FloraGenerator.Identity(World.Settings.Seed,p.Id,out int bx,out int by,out bool generated);
        bool wet=false;
        if(generated){
            // Resolve once at the native origin embedded in generated prop IDs. Expansion, dragging and draw order don't shuffle the siblings.
            var v=new Plot(bx,by).Center; int d=PlotTerrain.Size*3;
            wet=World.Terrain.IsWater(v+new N2(d,0))||World.Terrain.IsWater(v+new N2(-d,0))||
                World.Terrain.IsWater(v+new N2(0,d))||World.Terrain.IsWater(v+new N2(0,-d));
        }
        else {bx=(int)(key%65521);by=(int)(key>>16);}
        var fk=FloraGenerator.Choose(p.Kind=="tree",key,wet,bx,by,World.Settings.Seed);
        _floraKeys.Add(p,new(fk));return fk;
    }
    private SpritePlant FloraSprite(WorldProp p)
    {
        var key=FloraKeyFor(p);if(_floraStamps[key.Index] is {} found)return found;
        var stamp=FloraStamp.Bake(FloraGenerator.Build(key));
        using var img=Image.CreateFromData(stamp.Width,stamp.Height,false,Image.Format.Rgba8,stamp.Rgba);
        return _floraStamps[key.Index]=new(stamp,ImageTexture.CreateFromImage(img));
    }
    private WindSample FloraAir(WorldProp p)
    {
        if(ReducedMotion)return default;
        if(_floraWindTime!=World.Time||_floraWindSeed!=World.Settings.Seed){
            _floraWind=LandscapeWind.At(World.Settings.Seed,World.Time);_floraWindSeed=World.Settings.Seed;_floraWindTime=World.Time;}
        return _floraWind.SampleAt(p.Position.X,p.Position.Y);
    }
    private float FloraLean(WorldProp p,bool tree)
    {
        var w=FloraAir(p);
        return Math.Clamp((w.DirectionX-w.DirectionY)*.7071f*w.Motion01*(tree?1.2f:.4f),-1.2f,1.2f);
    }
    internal Basis FloraMeshBasis(WorldProp p)
    {
        if(ReducedMotion)return Basis.Identity;
        var w=FloraAir(p);float amount=(p.Kind=="tree"?.018f:.014f)*w.Motion01;
        return new(Vector3.Right,new(w.DirectionX*amount,1,w.DirectionY*amount),Vector3.Back);
    }
    private bool DrawLandscapePlant(WorldProp p,Vector2 anchor,float height)
    {
        if(!LandscapeFloraEnabled||p.Kind is not ("tree" or "bush"))return false;
        var sprite=FloraSprite(p);var stamp=sprite.Stamp;float lean=FloraLean(p,p.Kind=="tree");
        // Shear about the ground socket; the stem foot does not slide. No rebuild or texture replacement in a frame.
        DrawSetTransformMatrix(new Transform2D(Vector2.Right,new(-lean/stamp.RootY,1),anchor-new Vector2(0,height)));
        DrawTexture(sprite.Texture,new(-stamp.RootX,-stamp.RootY));DrawSetTransformMatrix(Transform2D.Identity);
        return true;
    }
    private bool LandscapeTreeHit(WorldProp p,Vector2 mouse,Vector2 anchor)
    {
        var stamp=FloraSprite(p).Stamp;var local=mouse-anchor;
        // Exact alpha rather than the old generic 50x63 rectangle. Invert the small plant shear first.
        return stamp.Contains((int)MathF.Floor(local.X+local.Y*FloraLean(p,true)/stamp.RootY+stamp.RootX),
            (int)MathF.Floor(local.Y+stamp.RootY));
    }
    private void DisposeLandscapePlants()
    {
        foreach(var p in _floraStamps)p?.Texture.Dispose();
        Array.Clear(_floraStamps);_floraKeys=null;_floraWindTime=double.NaN;
    }
}
