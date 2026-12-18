using Godot;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
using System.Security.Cryptography;
using System.Text.Json;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

// Explicitly selected test scene. It instantiates the same game PixelWorld and actual PlotGround/HD2D components.
public partial class LandscapeGrassProof:Node2D
{
    public override async void _Ready(){
        try{await Run();GetTree().Quit();}
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private async Task Run(){
        var args=OS.GetCmdlineUserArgs();
        if(!args.Contains("--grass-proof"))throw new InvalidOperationException("Explicit --grass-proof required");
        string key=args.Single(s=>s.StartsWith("--grass-output=",StringComparison.Ordinal)).Split('=',2)[1];
        if(key.Length is 0 or >56||key.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'&&ch!='_'))throw new InvalidDataException("Unsafe proof key");
        string dir=ProjectSettings.GlobalizePath("res://work/landscape-grass-proof/"+key);if(Directory.Exists(dir))throw new IOException("Use fresh proof key.");
        Directory.CreateDirectory(dir); GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("Real renderer required.");
        int n=0;void Check(bool v,string s){if(!v)throw new InvalidOperationException(s);n++;}
        var cam=new Camera2D{Enabled=true};AddChild(cam);
        var w=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,AutosaveEnabled=false});
        var initial=WorldSnapshots.Capture(w);var initialBytes=JsonSerializer.SerializeToUtf8Bytes(initial);
        var view=new PixelWorld{World=w,ReducedMotion=true};AddChild(view);
        bool hd=args.Contains("--grass-proof-3d");
        if(hd)view.ConfigureHd2dPreview("grass-fixture",true);
        async Task Tick(){for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
        var hashes=new Dictionary<string,string>();int width=0,height=0;
        async Task<byte[]> Shot(string s){
            await Tick();using var im=GetViewport().GetTexture().GetImage();
            if(im==null||im.IsEmpty())throw new InvalidOperationException("Missing native frame");
            im.Convert(Image.Format.Rgba8);width=im.GetWidth();height=im.GetHeight();
            if(im.SavePng(Path.Combine(dir,s+".png"))!=Error.Ok)throw new IOException(s);
            var pix=im.GetData();hashes[s]=Convert.ToHexStringLower(SHA256.HashData(pix));return pix;
        }
        void Locate(N2 p,float zoom){cam.Position=PixelWorld.ToScreen(new(p.X,p.Y));cam.Zoom=new(zoom,zoom);cam.ForceUpdateScroll();}
        static int Changed(byte[] a,byte[] b){if(a.Length!=b.Length)throw new InvalidDataException();int changes=0;for(int i=0;i<a.Length;i+=4)
            if(Math.Abs(a[i]-b[i])+Math.Abs(a[i+1]-b[i+1])+Math.Abs(a[i+2]-b[i+2])>=14)changes++;return changes;}
        N2 centre=new(812,510);
        Locate(centre,1.55f);await Tick();
        // Hold unrelated creature/prop ambience fixed for pixel A/B. Children keep their own processing.
        view.SetProcess(false);
        var full=await Shot("meadow");bool candidate=LandscapeGrassPatch.Requested;
        int tuftPixels=0,windPixels=0,far=0,total=0;
        if(hd)Check(view.Hd2dActive,"preview must not silently fall back");
        if(!hd && candidate){
            var all=view.GetChildren().OfType<PlotGround>().Single().GetChildren().OfType<PlotChunkGround>()
                .SelectMany(c=>c.GetChildren().OfType<LandscapeGrassPatch>()).ToArray();
            Check(all.Length==w.Chunks.Count,"one decoration owner per real chunk");
            total=all.Sum(p=>p.DrawSites);far=all.Sum(p=>p.CoarseSites);
            Check(total>100&&far>0&&far<total,"bounded nonempty nested LOD");
            foreach(var p in all)p.Visible=false;
            var hidden=await Shot("surface-without-tufts");tuftPixels=Changed(full,hidden);
            Check(tuftPixels>200,"grass must change native foreground pixels"); foreach(var p in all)p.Visible=true;
            var digest=all.Aggregate(0ul,(h,p)=>h^p.Digest);int builds=all.Sum(p=>p.Builds);
            Locate(centre,.81f);await Shot("far");Check(all.Any(p=>p.IsVisibleInTree()&&p.GetChildren().OfType<MeshInstance2D>().Last().Visible==false),"real low detail hide");
            Locate(centre,1.55f);await Tick();Check(digest==all.Aggregate(0ul,(h,p)=>h^p.Digest)&&builds==all.Sum(p=>p.Builds),"zoom reuses mesh and root order");
            // Compare frozen world+camera with wind enabled vs reduced motion. No creature or simulation step.
            view.ReducedMotion=false;var wind=await Shot("breeze");windPixels=Changed(wind,full);Check(windPixels>12,"shared wind motion must affect frame");
            view.ReducedMotion=true;var still=await Shot("still-again");Check(Changed(still,full)==0,"reduced mode returns exactly to original frame");
        }
        if(hd&&candidate){
            var cv=view.Hd2dScene!.ProofTerrain!.GroundCoverStats;
            Check(cv.RecipeVersion==2&&cv.Tufts>100&&cv.Batches<=2*w.Chunks.Count,"3D V2 bounded batches");
            total=cv.Tufts;int startBuilds=cv.ChunkBuilds;
            var rr=view.Hd2dScene.Camera.GetParent()!;
            var batch=rr.FindChildren("*","MultiMeshInstance3D",true,false).OfType<MultiMeshInstance3D>()
                .Where(x=>x.MaterialOverride is ShaderMaterial sm&&sm.Shader.ResourcePath.EndsWith("landscape-sward-spatial.gdshader")).ToArray();
            Check(batch.Length>0,"3D tuft shader must be present");
            foreach(var mesh in batch)mesh.Visible=false;var hidden=await Shot("surface-without-tufts");tuftPixels=Changed(full,hidden);
            Check(tuftPixels>120,"3D visible tuft pixels");foreach(var mesh in batch)mesh.Visible=true;
            Locate(centre,.81f);view.Hd2dScene.Sync(w);await Shot("far");far=batch.Sum(b=>b.Multimesh.VisibleInstanceCount);
            Check(far>0&&far<total&&startBuilds==view.Hd2dScene.ProofTerrain.GroundCoverStats.ChunkBuilds,"3D far uses the same buffers");
            Locate(centre,1.55f);view.ReducedMotion=false;view.Hd2dScene.Sync(w);var wind=await Shot("breeze");windPixels=Changed(wind,full);
            Check(windPixels>12,"3D shared wind must be visible");view.ReducedMotion=true;view.Hd2dScene.Sync(w);
            Check(Changed(await Shot("still-again"),full)==0,"3D reduced-motion returns to original frame");
        }
        Locate(new(1150,600),2.1f);if(hd)view.Hd2dScene!.Sync(w);await Shot("bank");
        Check(initialBytes.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w))),"art must not mutate snapshot or RNG");
        var summary=new{checks=n,seed=4317,source="actual PixelWorld/PlotGround in an isolated mock SimulationWorld; no model calls",renderer=RenderingServer.GetCurrentRenderingMethod(),device=RenderingServer.GetVideoAdapterName(),candidate,hd,width,height,total,far,tuftPixels,windPixels,hashes};
        File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
        GD.Print($"FRONGLET_LANDSCAPE_GRASS_OK checks={n} roots={total} far={far} grassPixels={tuftPixels} windPixels={windPixels}");
    }
}
