using Fronglet.Simulation;
using Godot;
using System.Security.Cryptography;
using System.Text.Json;
using N2=System.Numerics.Vector2;
namespace Fronglet.World;

/// Test-only build target, never an autoload. Uses production presenters and exact wet polygons.
public partial class WaterFxProof:Node3D
{
    private Hd2dWorldTerrain? terrain3;
    private Godot.Environment? environment;
    public override async void _Ready(){
        try{await Verify();GetTree().Quit();}
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    public override void _ExitTree(){terrain3?.ReleaseAfterOwnerExit();environment?.Dispose();}
    private async Task Verify()
    {
        var args=OS.GetCmdlineUserArgs();
        if(!args.Contains("--landscape-next")||!args.Contains("--water-fx-proof"))throw new InvalidOperationException("Explicit --landscape-next --water-fx-proof required");
        string key=args.Single(s=>s.StartsWith("--water-case=")).Split('=',2)[1];
        if(key.Length>48||key.Length<1||key.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'))throw new InvalidOperationException("Use an isolated proof key");
        string dir=ProjectSettings.GlobalizePath("res://work/water-fx/"+key);
        if(Directory.Exists(dir))throw new IOException("Fresh proof key required");Directory.CreateDirectory(dir);
        int checks=0;void Need(bool result,string name){if(!result)throw new InvalidOperationException(name);checks++;GD.Print("PASS "+name);}
        bool spatial=RenderingServer.GetCurrentRenderingMethod().ToString()=="forward_plus";
        GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        bool render=DisplayServer.GetName()!="headless";var w=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,AutosaveEnabled=false},3);
        byte[] before=JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w));ulong rng=w.RandomState;
        var pWet=w.Terrain.Plots.Where(p=>w.Terrain.WaterMask(p)!=0).ToArray();
        Need(pWet.Length>4,"non-empty seeded actual water");
        var edges=pWet.SelectMany(p=>w.Terrain.ShoreEdges(p)).ToArray();
        Need(edges.Length>4,"independently authored authority has actual shore");
        var probes=edges.Select(e=>{N2 m=(e.A+e.B)/2,wet=m-e.LandwardNormal*.15f;return (wet,e,s:w.Terrain.SampleShore(wet));})
            .Where(s=>s.s.HasShore&&s.s.SignedDistance<0).ToArray();
        int calm=probes.Count(p=>LandscapeWaterSurface.SurfaceField(w.Terrain,p.wet).Y==0);
        int lake=probes.Count(p=>LandscapeWaterSurface.SurfaceField(w.Terrain,p.wet).Y>.75f);
        Need(lake>4&&calm>0,"same seed contains exposed lakeshore and sheltered no-break shore");
        var best=probes.Where(s=>s.s.Fetch>100).MinBy(p=>N2.DistanceSquared(p.wet,new(1150,600)));
        var focal=best.wet-best.e.LandwardNormal*24;Need(w.Terrain.IsWater(focal),"shot aimed into real lake");
        Need(LandscapeWaterSurface.Phase(48,false)==0&&LandscapeWaterSurface.Phase(21,true)==0,"wave cycle and reduced phase exact");
        var points=new HashSet<N2>();int triangleCount=0;int escaped=0;
        foreach(var p in pWet)foreach(var poly in w.Terrain.WaterPolygons(p)){
            N2 mid=default;foreach(var a in poly){mid+=a;points.Add(a);}mid/=poly.Length;
            for(int i=0;i<poly.Length;i++){
                var a=poly[i];var b=poly[(i+1)%poly.Length];if(a==b)continue;triangleCount++;
                // Inside each of the exact triangles fed to the engine: strict interior points only.
                foreach(float t in new[]{.12f,.47f,.88f}){
                    var inside=N2.Lerp(mid,N2.Lerp(a,b,t),.79f);
                    if(!w.Terrain.Plots.Contains(PlotTerrain.At(inside))||!w.Terrain.IsWater(inside))escaped++;
                }
            }
        }
        Need(triangleCount>30&&escaped==0,"no wet triangle centroid/radial sample floods walkable land");
        PlotGround? terrain2=null;PixelWorld? parent2=null;
        if(!spatial){
            parent2=new PixelWorld{World=w};AddChild(parent2);parent2.SetProcess(false);
            terrain2=parent2.GetChildren().OfType<PlotGround>().Single();terrain2.SetProcess(false);
            // Isolate retained terrain draws from moving actors/sky/selection. The floor
            // and its water driver's parent and authoritative world remain production.
            var floorHost=new Node2D();AddChild(floorHost);terrain2.Reparent(floorHost,false);parent2.Visible=false;
            var cam=new Camera2D{Position=PixelWorld.ToScreen(new(focal.X,focal.Y)),Zoom=new(2,2),Enabled=true};AddChild(cam);cam.MakeCurrent();
        }else{
            environment=new(){BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("#19352e"),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.8f};
            AddChild(new WorldEnvironment{Environment=environment});var sun=new DirectionalLight3D{LightEnergy=.7f};AddChild(sun);sun.RotationDegrees=new(-58,-30,0);
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Current=true};
            AddChild(camera);camera.Transform=new(Hd2dWorldCamera.CameraBasis,Hd2dWorldCamera.Physical(focal)+Hd2dWorldCamera.Back*24);
            camera.Size=GetWindow().Size.Y/(2*Hd2dWorldCamera.PixelsPerMetre);terrain3=new(this);
        }
        void Sync(bool reduced){
            if(spatial){terrain3!.ConfigureGroundCover(false,reduced);terrain3.Sync(w);}
            else{terrain2!.Sync(w,false);terrain2._Process(0);
                // Detached test floor intentionally has no PixelWorld parent.
                // Reuse the exact material/clock policy used by real reduced-motion parents.
                var obj=terrain2.ProofWater;obj!.Sync(w,reduced);}
        }
        Sync(false);
        var skin=spatial?terrain3!.ProofWater:terrain2!.ProofWater;
        Need(skin is not null&&skin.DrawBatches>0&&skin.DrawBatches<=w.Chunks.Count&&skin.WetVertices>points.Count,"real renderer has bounded indexed wet batches");int builds=skin!.Builds;
        for(int i=0;i<60;i++)Sync(false);Need(skin.Builds==builds,"60 stable frames never rebuild geometry");
        Need(rng==w.RandomState&&before.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w))),"static water queries and draws do not mutate saved world or PRNG");
        async Task<byte[]> Shot(string s){
            for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();if(image==null||image.IsEmpty())throw new IOException("no physical image");
            if(image.SavePng(Path.Combine(dir,s+".png"))!=Error.Ok)throw new IOException("PNG write");
            image.Convert(Image.Format.Rgba8);return image.GetData();
        }
        static int Changes(byte[] a,byte[] b){int n=0;if(a.Length!=b.Length)throw new IOException("image mismatch");
            for(int i=0;i<a.Length;i+=4)if(Math.Abs((int)a[i]-b[i])+Math.Abs((int)a[i+1]-b[i+1])+Math.Abs((int)a[i+2]-b[i+2])>=9)n++;return n;}
        int shifted=0,still=0,ablated=0,shoreShift=0,shoreSamples=0,dryChanged=0,drySamples=0;string? digest=null;
        Vector2 Project(N2 p){
            if(!spatial)return GetViewport().GetCanvasTransform()*PixelWorld.ToScreen(new(p.X,p.Y));
            return GetViewport().GetCamera3D().UnprojectPosition(new Vector3(p.X*.01f,.002f,p.Y*.01f));
        }
        void ToggleSkin(bool yes){
            if(spatial){foreach(var n in GetChildren().OfType<MeshInstance3D>())if(n.Name.ToString().StartsWith("Beach_"))n.Visible=yes;}
            else terrain2!.GetNode<Node2D>("WaterSurface").Visible=yes;
        }
        if(render){var baseShot=await Shot("lake-t0");
            w.Step(1,false);w.Step(1,false);Sync(false);var later=await Shot("lake-t2");
            shifted=Changes(baseShot,later);Need(shifted>100,"different phases visibly move actual lake water");
            int width=GetWindow().Size.X,height=GetWindow().Size.Y;
            foreach(var p in w.Terrain.Plots)for(int y=3;y<20;y+=8)for(int x=3;x<20;x+=8){
                N2 at=new(20*p.X+x,20*p.Y+y);Vector2 q=Project(at);
                int ix=(int)MathF.Floor(q.X),iy=(int)MathF.Floor(q.Y);
                if(ix<2||ix>=width-2||iy<2||iy>=height-2)continue;
                var field=w.Terrain.SampleShore(at);int k=4*(iy*width+ix);
                bool moved=Math.Abs((int)baseShot[k]-later[k])+Math.Abs((int)baseShot[k+1]-later[k+1])+Math.Abs((int)baseShot[k+2]-later[k+2])>=9;
                if(field.SignedDistance>5){drySamples++;if(moved)dryChanged++;}
                if(field.HasShore&&field.SignedDistance is <-3 and >-18&&field.Fetch>110){shoreSamples++;if(moved)shoreShift++;}
            }
            Need(shoreSamples>10&&shoreShift>2,"water phase changes pixels in the independently measured wet bank band");
            Need(drySamples>25&&dryChanged==0,"no clock-dependent water colour on held-out dry samples");
            ToggleSkin(false);var baseOnly=await Shot("ablation-no-surface");ToggleSkin(true);
            ablated=Changes(later,baseOnly);Need(ablated>shifted/2,"removing only the water surface visibly alters this shore");
            Sync(true);var a=await Shot("reduced-t2");w.Step(1,false);Sync(true);var b=await Shot("reduced-t3");
            still=Changes(a,b);Need(a.SequenceEqual(b),"actual still-water render byte-identical across reduced-motion steps");
            digest=Convert.ToHexStringLower(SHA256.HashData(a));}
        Need(skin.Builds==builds,"clock, wind, reduced mode and rollback-friendly phase do not rebuild geometry");
        var receipt=new{checks,method=RenderingServer.GetCurrentRenderingMethod().ToString(),render,seed=4317,terrainAlgorithm=w.Terrain.AlgorithmVersion,triangleCount,escaped,calm,lake,wetVertices=skin.WetVertices,wetBatches=skin.DrawBatches,chunks=w.Chunks.Count,builds,changedMovingPixels=shifted,changedReducedPixels=still,ablatedPixels=ablated,shoreShift,shoreSamples,dryChanged,drySamples,shaReduced=digest,focal=new{focal.X,focal.Y}};
        File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true})+"\n");
        GD.Print("FRONGLET_WATER_FX_OK "+JsonSerializer.Serialize(receipt));
        if(spatial){terrain3!.Dispose();terrain3=null;}
    }
}
