using Godot;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

// Camera-facing, alpha-cutout geometry: writes to the SAME depth buffer as trees.
// No always-on-top, no transparent sort-only actors, no second 2D body compositing.
internal sealed class Hd2dWorldBillboards : IWorldActorPresenter
{
    private sealed class ActorNodes
    {
        internal readonly Node3D Root = new();
        internal readonly Sprite3D[] Layers = new Sprite3D[12];
        internal ActorNodes(Node3D world)
        {
            world.AddChild(Root);
            for (int i=0;i<Layers.Length;i++) { Layers[i] = MakeSprite(); Root.AddChild(Layers[i]); }
        }
    }

    private readonly PixelWorld source;
    private readonly Node3D world;
    private readonly Dictionary<Guid,ActorNodes> actors = [];
    // One white pixel for legacy procedural bag, hurt, nibble and alarm accents.
    private readonly ImageTexture white;
    public int Count => actors.Count;

    internal Hd2dWorldBillboards(PixelWorld source, Node3D world)
    {
        this.source=source; this.world=world;
        using var img=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        img.Fill(Colors.White); white=ImageTexture.CreateFromImage(img);
    }

    internal static Sprite3D MakeSprite() => new()
    {
        Centered=true, PixelSize=1/Hd2dWorldCamera.PixelsPerMetre, TextureFilter=BaseMaterial3D.TextureFilterEnum.Nearest,
        AlphaCut=SpriteBase3D.AlphaCutMode.Discard, AlphaScissorThreshold=.1f, Shaded=false,
        CastShadow=GeometryInstance3D.ShadowCastingSetting.Off, DoubleSided=true, Visible=false
    };

    internal static void Place(Sprite3D sprite, Texture2D texture, NVector ground, float lift,
        NVector topLeft, NVector size, Color tint, float separation=0, float angle=0)
    {
        if (sprite.Texture != texture) sprite.Texture=texture;
        var pixels=texture.GetSize();
        var basis=Hd2dWorldCamera.CameraBasis.Rotated(Hd2dWorldCamera.Back,-angle);
        // Local scale must preserve aspect ratios of the original 2D stretched sprite rect.
        basis = new Basis(basis.X*(size.X/pixels.X),basis.Y*(size.Y/pixels.Y),basis.Z);
        sprite.Transform=new Transform3D(basis,Hd2dWorldCamera.ArtCentre(ground,lift,topLeft,size,separation));
        sprite.Modulate=tint; sprite.Visible=true;
    }

    public void Show(in ActorPresentationFrame frame, System.Numerics.Vector3 light)
    {
        var f=frame; // value copy only; presenter owns no simulation entity
        var tint=new Color(light.X,light.Y,light.Z,1);
        if (!actors.TryGetValue(f.Id,out var actor)) actors[f.Id]=actor=new(world);
        foreach (var sprite in actor.Layers){sprite.Visible=false;sprite.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
        int layer=0;
        void Art(Texture2D tex,NVector xy,NVector size,Color color,float separation,float angle=0)
            => Place(actor.Layers[layer++],tex,f.Ground,f.LiftPixels,xy,size,color,separation,angle);
        void Rect(float x,float y,float w,float h,string color)
            => Art(white,new(x,y-f.LiftPixels),new(w,h),new Color(color)*tint,.004f);
        void Line(float x,float y,float x2,float y2,float width,string color)
        {
            var start=new NVector(x,y-f.LiftPixels);var end=new NVector(x2,y2-f.LiftPixels);
            var centre=(start+end)/2;var size=new NVector(NVector.Distance(start,end),width);
            Art(white,centre-size/2,size,new Color(color)*tint,.005f,MathF.Atan2(y2-y,x2-x));
        }

        var body=source.PreviewArt(f.BodyArt);
        if(f.Selected)
        {
            var px=body.GetSize();var pad=new NVector(2*f.Size.X/px.X,2*f.Size.Y/px.Y);
            Art(source.PreviewOutline(f.BodyArt),f.TopLeft-pad,f.Size+2*pad,Colors.White,-.001f);
        }
        Art(body,f.TopLeft,f.Size,tint,0);
        actor.Layers[layer-1].CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
        if(f.Tool.Length>0) Art(source.PreviewArt(f.Tool),new(6,-14-f.LiftPixels),new(9,8),tint,.003f);
        else if(f.Bag){Rect(7,-9,4,5,"#ae8b55");Rect(8,-10,2,1,"#d2b377");}
        if(f.Bleeding){Line(2,-8,4,-5,2,"#a94e48");Rect(3,-3,2,2,"#b9584b");}
        if(f.Action=="eat"&&!f.Moving)Rect(f.NibbleOffset,-11,1,1,"#e6c594");
        if(f.Alarm)
        {
            float y=-(f.Action=="sleep"?17:f.Action=="meditate"?20:26)*f.LifeScale-4;
            Line(-7,y+2,-10,y-1,1,"#f5da8f");Line(7,y+2,10,y-1,1,"#f5da8f");Line(0,y,0,y-4,1,"#f5da8f");
        }
        // Sleep 'z' and meditation rings are legacy projected status annotations, drawn by PixelWorld.
    }

    public void RetireMissing(IReadOnlySet<Guid> live)
    {
        foreach(var id in actors.Keys.Where(id=>!live.Contains(id)).ToArray())
        { actors[id].Root.Free(); actors.Remove(id); }
    }

    public void ReleaseAfterOwnerExit(){actors.Clear();white.Dispose();}

    public void Dispose()
    {
        foreach(var actor in actors.Values) if(GodotObject.IsInstanceValid(actor.Root)) actor.Root.Free();
        actors.Clear();white.Dispose();
    }
}
