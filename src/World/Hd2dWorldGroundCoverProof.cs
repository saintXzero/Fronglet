using Godot;
using Fronglet.Props.GroundCover;
using Fronglet.Simulation;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using N2=System.Numerics.Vector2;
namespace Fronglet.World;

// Explicitly selected developer scene, not an autoload or gameplay system.
public partial class Hd2dWorldGroundCoverProof:Node3D
{
    public override async void _Ready(){
        try{await Run();GetTree().Quit();}
        catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
    private async Task Run(){
        var args=OS.GetCmdlineUserArgs();
        if(!args.Contains("--ground-cover-proof"))throw new InvalidOperationException("Explicit --ground-cover-proof required");
        string key=args.Single(s=>s.StartsWith("--cover-output=",StringComparison.Ordinal)).Split('=',2)[1];
        if(key.Length is 0 or >56||key.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'&&ch!='_'))throw new InvalidDataException("Unsafe proof key");
        string dir=ProjectSettings.GlobalizePath("res://work/ground-cover-proof/"+key);if(Directory.Exists(dir))throw new IOException("Use a fresh proof key.");
        Directory.CreateDirectory(dir);bool render=args.Contains("--cover-render");string method=RenderingServer.GetCurrentRenderingMethod().ToString();
        if(render&&(DisplayServer.GetName()=="headless"||method!="forward_plus"))throw new InvalidOperationException("Pixel proof requires actual Forward+");
        GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        var env=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("#19352e"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("#b8c2c3"),AmbientLightEnergy=.54f};
        var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Current=true};
        var sun=new DirectionalLight3D{LightColor=new("#ffe4b2"),LightEnergy=1.14f,ShadowEnabled=true};
        AddChild(new WorldEnvironment{Environment=env});AddChild(camera);AddChild(sun);sun.LookAt(sun.Position+new Vector3(1,-.42f,.12f),Vector3.Up);
        var w=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,AutosaveEnabled=false});int checks=0;
        var saved=WorldSnapshots.Capture(w);byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(saved);ulong rng=w.RandomState;
        void Require(bool ok,string name){if(!ok)throw new InvalidOperationException(name);GD.Print("PASS "+name);checks++;}
        using var terrain=new Hd2dWorldTerrain(this);
        terrain.Sync(w);int baseBuilds=terrain.Builds;Require(terrain.GroundCoverStats.RecipeVersion==0&&GetChildren().OfType<MultiMeshInstance3D>().Count()==0,"no hidden grass or batch in old control");
        terrain.ConfigureGroundCover(true,true);terrain.Sync(w);var initial=terrain.GroundCoverStats;
        Require(initial.Tufts>100&&initial.Ripples>0&&initial.Batches==GetChildren().OfType<MultiMeshInstance3D>().Count()&&
            initial.Batches<=2*w.Chunks.Count&&initial.SharedMeshes==2&&initial.SharedMaterials==2,"real bounded geometry, grass and water instance batches");
        var dryNodes=GetChildren().OfType<MultiMeshInstance3D>().Where(n=>n.Name.ToString().StartsWith("Woven")).ToArray();
        // Godot may assign an automatic node name when names collide. Inspect by mesh/material identity, not display name.
        var grassMesh=dryNodes.First().Multimesh.Mesh;
        var shapeBatches=GetChildren().OfType<MultiMeshInstance3D>().ToArray();
        dryNodes=shapeBatches.Where(n=>n.Multimesh.Mesh==grassMesh).ToArray();
        var wetNodes=shapeBatches.Except(dryNodes).ToArray();
        Require(dryNodes.Sum(n=>n.Multimesh.InstanceCount)==initial.Tufts&&wetNodes.Sum(n=>n.Multimesh.InstanceCount)==initial.Ripples,"batch counts come from engine objects");
        Require(shapeBatches.All(n=>n.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off&&n.Multimesh.CustomAabb.Size.Y>.08f),"3D silhouette heights stay within submitted culling envelopes");
        var drawnFrames=new List<object>();var controlMeasure=new List<object>();var shots=new List<object>();
        void Measure(bool candidate){
            terrain.ConfigureGroundCover(candidate,true);terrain.Sync(w);var measured=terrain.GroundCoverStats;var wall=new double[30];var alloc=new long[30];
            for(int i=0;i<30;i++){long st=Stopwatch.GetTimestamp(),al=GC.GetAllocatedBytesForCurrentThread();terrain.Sync(w);wall[i]=Stopwatch.GetElapsedTime(st).TotalMicroseconds;alloc[i]=GC.GetAllocatedBytesForCurrentThread()-al;}
            var last=terrain.GroundCoverStats;Require(measured.ChunkBuilds==last.ChunkBuilds&&measured.RecipeBuilds==last.RecipeBuilds,"stable frames do not rebuild geometry: "+candidate);
            Array.Sort(wall);Array.Sort(alloc);controlMeasure.Add(new{candidate,frames=30,scope="terrain.Sync only; no GPU timing",medianMicroseconds=wall[15],p95Microseconds=wall[28],medianManagedThreadBytes=alloc[15]});
        }
        void Locate(N2 p,float zoom){
            Vector2 size=GetViewport().GetVisibleRect().Size;
            camera.Transform=new(Hd2dWorldCamera.CameraBasis,Hd2dWorldCamera.Physical(p)+Hd2dWorldCamera.Back*24);
            camera.Size=size.Y/(zoom*Hd2dWorldCamera.PixelsPerMetre);
        }
        async Task<byte[]> Shot(string name){
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();if(image==null||image.IsEmpty())throw new InvalidOperationException("No drawn image");
            if(image.SavePng(Path.Combine(dir,name+".png"))!=Error.Ok)throw new IOException("PNG write failed");
            byte[] pix=image.GetData();shots.Add(new{name,width=image.GetWidth(),height=image.GetHeight(),imageFormat=image.GetFormat().ToString(),rgbDigest=Convert.ToHexStringLower(SHA256.HashData(pix))});
            return pix;
        }
        static int Changed(byte[] a,byte[] b,int pixels){
            if(a.Length!=b.Length||a.Length%pixels!=0)throw new InvalidDataException("Image dimensions differ");int n=0,s=a.Length/pixels;
            for(int i=0;i<a.Length;i+=s)if(Math.Abs((int)a[i]-b[i])+Math.Abs((int)a[i+1]-b[i+1])+Math.Abs((int)a[i+2]-b[i+2])>=9)n++;
            return n;
        }
        object? pixelGate=null;
        if(render){
            N2 meadow=new(802,497);Locate(meadow,1.45f);
            var active=await Shot("meadow-tufts");foreach(var n in dryNodes)n.Visible=false;
            var hidden=await Shot("meadow-surface-only");foreach(var n in dryNodes)n.Visible=true;
            var size=GetWindow().Size;int green=Changed(active,hidden,size.X*size.Y);
            Require(green>120,"rendered grass-only A/B changes gameplay-scale pixels");
            var coast=w.Terrain.Plots.Where(p=>w.Terrain.WaterMask(p) is >0 and <15).MinBy(p=>N2.DistanceSquared(p.Center,new(1220,570)));
            Locate(coast.Center,1.45f);var shore=await Shot("shore-ripples");
            foreach(var n in wetNodes)n.Visible=false;var plain=await Shot("shore-water-only");foreach(var n in wetNodes)n.Visible=true;
            int blue=Changed(shore,plain,size.X*size.Y);Require(blue>8,"rendered ripple geometry changes water pixels at normal zoom");
            Locate(meadow+new N2(11,7),1.75f);await Shot("meadow-pan");terrain.Sync(w);
            Require(terrain.GroundCoverStats.BindingDigest==initial.BindingDigest&&terrain.GroundCoverStats.ChunkBuilds==initial.ChunkBuilds,"camera pan/zoom shares original bindings and buffers");
            Locate(meadow,1.45f);
            terrain.ConfigureGroundCover(true,true);terrain.Sync(w);
            var fixedA=await Shot("meadow-reduced-at-0");
            var advanced=WorldSnapshots.Restore(saved with {Time=2});terrain.Sync(advanced);
            var fixedB=await Shot("meadow-reduced-at-2");
            Require(Changed(fixedA,fixedB,size.X*size.Y)==0,"reduced-motion fixed-camera frames have no clock-dependent colour/geometry");
            terrain.ConfigureGroundCover(true,false);terrain.Sync(w);var movingA=await Shot("meadow-motion-at-0");
            terrain.Sync(advanced);var movingB=await Shot("meadow-motion-at-2");int moved=Changed(movingA,movingB,size.X*size.Y);
            Require(moved>24&&terrain.GroundCoverStats.BindingDigest==initial.BindingDigest,"ordinary wind changes pixels without changing a single binding");
            terrain.ConfigureGroundCover(true,true);terrain.Sync(w);
            async Task FrameDiagnostic(bool visible){
                foreach(var n in shapeBatches)n.Visible=visible;
                for(int i=0;i<2;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var ms=new double[12];long last=Stopwatch.GetTimestamp();
                for(int i=0;i<ms.Length;i++){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    long end=Stopwatch.GetTimestamp();ms[i]=Stopwatch.GetElapsedTime(last,end).TotalMilliseconds;last=end;}
                Array.Sort(ms);drawnFrames.Add(new{visible,samples=ms.Length,scope="wall between presented frames; batches remain resident",medianMs=ms[6],p95Ms=ms[11],
                    gpuTimeMs=(double?)null,engineTrackedTotalBytes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),
                    engineTrackedBufferBytes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed)});
            }
            await FrameDiagnostic(false);await FrameDiagnostic(true);
            pixelGate=new{visibleGrassPixels=green,visibleRipplePixels=blue,windPixels=moved,minimumRgbL1Delta=9};
        }
        Require(bytes.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(w)))&&rng==w.RandomState,"construction/rendering do not mutate saved world or PRNG");
        // Use the canonical recipe to select a real occupied clump, then mask it with a real finite food.
        var field=new Hd2dWorldGroundCoverField(w.Terrain);N2 point=default;bool sampled=false;
        foreach(var c in w.Chunks)foreach(var sprig in MeadowV1.Generate(4317,c.X,c.Y,560,380,field)){
            var p=sprig.Position;if(sprig.Water||w.Props.Any(v=>MeadowPad.At(v.Position,15).Contains(p))||w.Foods.Any(f=>MeadowPad.At(f.Position,14).Contains(p)))continue;
            point=p;sampled=true;break;}
        var beforeFood=terrain.GroundCoverStats;Require(beforeFood.BindingDigest==initial.BindingDigest,"original input rebound after motion contrast");
        Require(sampled&&w.OfferFood(point,"berries"),"real finite food placed on a known dry tuft");
        terrain.Sync(w);var changed=terrain.GroundCoverStats;
        Require(changed.Tufts<beforeFood.Tufts&&changed.RecipeBuilds==beforeFood.RecipeBuilds&&changed.ChunkBuilds>beforeFood.ChunkBuilds&&changed.ChunkBuilds<=beforeFood.ChunkBuilds+4,"blocked item removes local visible tufts without rerolling terrain");
        var restored=WorldSnapshots.Restore(saved);terrain.Sync(restored);Require(terrain.GroundCoverStats.BindingDigest==initial.BindingDigest&&terrain.GroundCoverStats.Tufts==initial.Tufts,"prior saved state restores identical semantic-free binding digest");
        var room=restored.Terrain.Plots.OrderBy(p=>N2.DistanceSquared(p.Center,new(800,510))).First(p=>restored.CanPlaceBuilding("house",p.Center));
        Require(restored.PlaceBuilding("house",room.Center)!=null,"staged house on existing actual plots");terrain.Sync(restored);
        Require(terrain.GroundCoverStats.Tufts<initial.Tufts,"full occupied room and south apron remove visible grass");
        int prev=terrain.GroundCoverStats.RecipeBuilds,prevTerrain=terrain.Builds;
        var expanded=restored.Expand(true);Require(expanded!=null,"real east expansion succeeds");terrain.Sync(restored);
        Require(terrain.GroundCoverStats.RecipeBuilds>prev&&terrain.GroundCoverStats.RecipeBuilds-prev<restored.Chunks.Count,"expansion regenerates only affected chunk recipes");
        prev=terrain.GroundCoverStats.RecipeBuilds;prevTerrain=terrain.Builds;
        restored.Chunks.Remove(expanded!);restored.Terrain.Plots.RemoveWhere(p=>p.X*20/560==expanded!.X&&p.Y*20/380==expanded.Y);
        terrain.Sync(restored);
        Require(terrain.Count==restored.Chunks.Count&&terrain.GroundCoverStats.RecipeBuilds-prev<restored.Chunks.Count&&terrain.Builds-prevTerrain<restored.Chunks.Count,
            "staged removal of a terrain chunk retires its batch and rebuilds only adjacent surviving boundaries");
        var motion=terrain.GroundCoverStats.BindingDigest;terrain.ConfigureGroundCover(true,false);terrain.Sync(restored);
        Require(!terrain.GroundCoverStats.ReducedMotion&&terrain.GroundCoverStats.BindingDigest==motion,"sway toggles without topology or binding changes");terrain.ConfigureGroundCover(true,true);
        Measure(false);Measure(true);
        // The last measured input is w, which includes the food. It must restore that exact filtered set.
        Require(terrain.GroundCoverStats.BindingDigest==changed.BindingDigest,"re-enable preserves local food exclusion");
        terrain.ConfigureGroundCover(false,true);terrain.Sync(w);Require(terrain.GroundCoverStats.RecipeVersion==0&&!GetChildren().OfType<MultiMeshInstance3D>().Any(),"opt-out releases all cosmetic instance nodes");
        var receipt=new{schema=1,kind="isolated native terrain component in an actual SimulationWorld; not whole-game/real-model acceptance",rendered=render,
            engine=Engine.GetVersionInfo()["string"].AsString(),method,display=DisplayServer.GetName(),device=render?RenderingServer.GetVideoAdapterName():"unmeasured",actualWindow=GetWindow().Size.ToString(),viewport=GetViewport().GetVisibleRect().Size.ToString(),
            initial,pairedSync=controlMeasure,visibleBatchFrameDiagnostics=drawnFrames,semanticChanges=false,deviceVramMiB=(double?)null,pixelGate,shots,checks};
        File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
        env.Dispose();GD.Print($"FRONGLET_GROUND_COVER_NATIVE_OK checks={checks} rendered={render} tufts={initial.Tufts} ripples={initial.Ripples} batches={initial.Batches}");
    }
}
