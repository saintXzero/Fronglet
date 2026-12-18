using Fronglet.Landscape;
using Fronglet.Simulation;
using Godot;

namespace Fronglet.World;

public partial class PixelWorld
{
    // One flag per view, and no global shader parameters: destroying a world can't affect another world's wind.
    private bool? _landscapeWindEffectsEnabled;
    internal bool LandscapeWindEffectsEnabled =>
        _landscapeWindEffectsEnabled ??= Array.IndexOf(OS.GetCmdlineUserArgs(), "--landscape-next") >= 0;
    internal int LastLandscapeMotesConsidered { get; private set; }
    internal int LastLandscapeMotesDrawn { get; private set; }

    private static Vector2 ProjectLandscapeWind(WindSample wind) =>
        ToScreen(new(wind.DirectionX,wind.DirectionY)) - ToScreen(Vector2.Zero);

    private void DrawLandscapeMotes(LandscapeWind.Frame wind,Transform2D canvas,Vector2 size)
    {
        LastLandscapeMotesConsidered=LastLandscapeMotesDrawn=0;
        if(ReducedMotion)return;
        // Three stable emitters per existing physical chunk (<=192 candidates at the simulation's 64-chunk cap).
        // Adding a chunk never relocates its neighbours. These are transient drawing commands, never world entities.
        foreach(var chunk in World.Chunks)
        for(int i=0;i<3;i++){
            uint h=PlotTerrain.Hash(unchecked(World.Settings.Seed+4259*i),chunk.X,chunk.Y);
            int dx=(int)(h&65535)%SimulationWorld.ChunkWidth, dy=(int)(h>>16)%SimulationWorld.ChunkHeight;
            var ground=new Vector2(chunk.X*SimulationWorld.ChunkWidth+dx,chunk.Y*SimulationWorld.ChunkHeight+dy);
            LastLandscapeMotesConsidered++;
            var projected=ToScreen(ground);
            // Cull before sampling weather; the bounded drift/lift below fits this screen-space margin.
            var screen=canvas*projected;
            float margin=100*Math.Max(canvas.X.Length(),canvas.Y.Length());
            if(screen.X < -margin || screen.Y < -margin || screen.X > size.X+margin || screen.Y > size.Y+margin)continue;
            if(!World.CanWalk(new(ground.X,ground.Y)))continue;
            var a=wind.SampleAt(ground.X,ground.Y);
            double age=(World.Time/(6.5+(h%211)*.013) + ((h>>9)&1023)/1024.0)%1;
            float drift=(float)age*(16+48*a.Motion01);
            Vector2 p=projected+ProjectLandscapeWind(a)*drift-new Vector2(0,8+(float)age*22);
            float fade=(float)Math.Sin(Math.PI*age);fade*=fade;
            Color ink=World.IsNight?new(1,.90f,.52f,.52f*fade):new(.98f,.95f,.71f,.38f*fade);
            DrawRect(new Rect2(p,new(1.35f,1.35f)),ink);
            if(World.IsNight)DrawCircle(p,2.4f,new Color(ink.R,ink.G,ink.B,ink.A*.06f));
            LastLandscapeMotesDrawn++;
        }
    }
}
