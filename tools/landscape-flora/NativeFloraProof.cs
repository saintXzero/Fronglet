using Godot;
using Fronglet.Props.LandscapeFlora;
using Fronglet.Simulation;
using System.Security.Cryptography;
using System.Text.Json;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

/// <summary>Disposable entrypoint for native vegetation evidence. Compile only via Proof.targets.</summary>
public partial class NativeFloraProof:Node
{
    readonly List<string> checks=[];readonly List<Texture2D> plateTextures=[];
    void Need(bool b,string text){if(!b)throw new InvalidDataException(text);checks.Add(text);}
    public override async void _Ready(){
        try{await Run();GetTree().Quit();}
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    async Task Run(){
        string[] args=OS.GetCmdlineUserArgs();bool candidate=args.Contains("--landscape-next"), mesh=args.Contains("--hd2d-world-preview");
        Need(args.Contains("--flora-proof"),"explicit fixture flag");
        string key=args.Single(s=>s.StartsWith("--flora-output=")).Split('=',2)[1];
        if(key.Length is 0 or >48 || key.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'))throw new InvalidDataException("Unsafe capture key");
        string dir=ProjectSettings.GlobalizePath("res://work/flora-proof/"+key);if(Directory.Exists(dir))throw new IOException("Fresh folder required");Directory.CreateDirectory(dir);
        Need(DisplayServer.GetName()!="headless","real display");
        GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        var world=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,AutosaveEnabled=false});
        var sample=WorldSnapshots.Capture(world);var saved=JsonSerializer.Serialize(sample);var rng=world.RandomState;
        var view=new PixelWorld{World=world,ReducedMotion=true};AddChild(view);
        var camera=new Camera2D{Zoom=Vector2.One*1.65f};AddChild(camera);camera.MakeCurrent();
        var plants=world.Props.Where(p=>p.Kind is "tree" or "bush").ToArray();
        // Densest actual multi-family grove; not a generated plate passed off as the main world.
        var centre=plants.Where(p=>p.Kind=="tree").OrderByDescending(p=>plants.Count(q=>N2.DistanceSquared(p.Position,q.Position)<128*128)).
            ThenBy(p=>p.Id).First().Position;
        camera.Position=PixelWorld.ToScreen(new(centre.X,centre.Y));camera.ResetSmoothing();camera.ForceUpdateScroll();
        view.ConfigureHd2dPreview("c360dc7005934a62af0c3163c638f87b",mesh);
        async Task Draw(){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
        async Task Shot(string f){
            await Draw();await Draw();using var im=GetViewport().GetTexture().GetImage();
            Need(im!=null&&!im.IsEmpty()&&im.GetWidth()==GetWindow().Size.X&&im.GetHeight()==GetWindow().Size.Y,"real "+f+" framebuffer");
            if(im!.SavePng(Path.Combine(dir,f+".png"))!=Error.Ok)throw new IOException("save "+f);
        }
        await Shot("grove");Need(view.Hd2dActive==mesh,"actual selected renderer");
        var roster=plants.GroupBy(p=>view.FloraKeyFor(p).KeyTuple()).ToDictionary(g=>g.Key,g=>g.Count());
        Need(roster.Count>=16&&plants.Select(p=>view.FloraKeyFor(p).Family).Distinct().Count()==6,"six families naturally occupied");
        if(candidate && mesh){
             var scene=view.Hd2dScene!; var p=plants.First();
             Need(scene.RecipeHash(p.Id)!=null&&scene.TryBounds(p.Id,out var b)&&b.Size.X>2&&b.Size.Y>2,"generated mesh owns bounds and recipe digest");
        }
        camera.Zoom=Vector2.One*3.1f;camera.ForceUpdateScroll();await Shot("close");
        Need(rng==world.RandomState&&saved==JsonSerializer.Serialize(WorldSnapshots.Capture(world)),"rendering never changes gameplay or RNG");
        // Production lookup for a reloaded-and-relocated asset must still use the archived original root.
        var original=plants[0];var previous=view.FloraKeyFor(original);
        var drop=world.Terrain.Plots.Select(p=>p.Center).First(pt=>world.CanWalk(pt)&&N2.DistanceSquared(pt,original.Position)>100*100&&world.Props.All(p=>p.Position!=pt));
        var moved=WorldSnapshots.Restore(sample with{Props=sample.Props!.Select(p=>p.Id==original.Id?p with{X=drop.X,Y=drop.Y}:p).ToList()});
        var other=new PixelWorld{World=moved};Need(other.FloraKeyFor(moved.Props.Single(p=>p.Id==original.Id))==previous,"relocation and restore preserve recipe");
        other.Free();
        if(candidate&&!mesh){
            // A separately labelled inspection plate, not a world screenshot; exact source stamps, integer scale.
            var overlay=new CanvasLayer{Layer=3};AddChild(overlay);var bg=new ColorRect{Color=new("#243739"),Size=GetWindow().Size};overlay.AddChild(bg);
            float width=bg.Size.X,height=bg.Size.Y;
            void LabelAt(string text,float x,float y,int fs){var l=new Label{Text=text,Position=new(x,y)};l.AddThemeFontSizeOverride("font_size",fs);l.AddThemeColorOverride("font_color",new("#e4e6cc"));bg.AddChild(l);}
            LabelAt("FIELD SPECIMENS  /  generated crowns and understory",25,14,24);
            LabelAt("Four seeded siblings per form. Sprites below are projected from the same triangles used in 3D.",26,50,16);
            for(int f=0;f<6;f++){
                int col=f%3,row=f/3;float dx=(width-48)/3,dy=(height-100)/2;
                float left=22+col*dx,top=90+dy*row;
                string[] names=["Crown oak","Silver alder","Ridge fir","Spindle fan","Heath cushion","Saltbrush"];
                LabelAt(names[f],left+8,top,21);
                for(int v=0;v<4;v++){var plant=FloraStamp.Bake(FloraGenerator.Build(new((FloraFamily)f,v)));
                    using var im=Image.CreateFromData(plant.Width,plant.Height,false,Image.Format.Rgba8,plant.Rgba);
                    var t=ImageTexture.CreateFromImage(im);plateTextures.Add(t);
                    float sc=dx>=400?2:1,slot=dx/4;
                    var rr=new TextureRect{Texture=t,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,Position=new(left+slot*(v+.5f)-sc*plant.RootX,top+dy*.70f-sc*plant.RootY),
                        Size=new(sc*plant.Width,sc*plant.Height),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize};
                    bg.AddChild(rr);}
            }
            await Shot("specimen-plate");overlay.Free();foreach(var tex in plateTextures)tex.Dispose();plateTextures.Clear();
        }
        File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(new{seed=4317,candidate,mesh,renderer=RenderingServer.GetCurrentRenderingMethod().ToString(),
            pixels=new[]{GetWindow().Size.X,GetWindow().Size.Y},centre=new[]{centre.X,centre.Y},realPropCount=plants.Length,recipes=roster,checks,
            scope="production PixelWorld scene with a fixed mock world, no provider, actual framebuffer, not hardware performance"},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print($"FRONGLET_FLORA_NATIVE_OK checks={checks.Count} plants={plants.Length} recipes={roster.Count} candidate={candidate} mesh={mesh}");
    }
}
internal static class FloraProofNames{internal static string KeyTuple(this FloraKey k)=>k.Family.ToString()+"/"+k.Sibling;}
