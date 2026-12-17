using Godot;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.PropWorld;
using Fronglet.Simulation;
using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

/// <summary>Separate proof scene. Reuses the real game's world, UI, camera, coordinator,
/// save/return/reload and renderer. Does not read user settings, find a backend or open a personal save.</summary>
public partial class VisualCheckpointProofWorld : FrongletApp
{
    public override async void _Ready()
    {
        try{await RunRegisteredWorldProof();GD.Print("FRONGLET_WORLD_PRESENTATION_PROOF_OK");GetTree().Quit();}
        catch(Exception ex){GD.PushError("FRONGLET_WORLD_PRESENTATION_PROOF_FAILED "+ex);GetTree().Quit(1);}
    }
}

public partial class FrongletApp
{
    // Reflection is fixture-only: the isolated module can build and run the unchanged controls.
    // Candidate observations are mandatory by concrete name and type, never substituted by launch flags.
    private const BindingFlags ProofFlags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static object Observe(object? o,string name) => o?.GetType().GetProperty(name,ProofFlags)?.GetValue(o)
        ??throw new InvalidDataException("Actual candidate observation missing: "+name);
    private static int CountOf(object o,string name)=>Convert.ToInt32(Observe(o,name),System.Globalization.CultureInfo.InvariantCulture);
    private static string Hex(byte[] x)=>Convert.ToHexStringLower(SHA256.HashData(x));
    private static WorldSave MakeRegisteredFixture(int pop)
    {
        var settings=new WorldSettings{Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=pop,PopulationCap=40,SunPopulationCap=40,GroundPopulationCap=40,
            ReducedMotion=true,AutosaveEnabled=false,DayLengthSeconds=360,StartingHunger=15,StartingEnergy=90,VoiceVolume=0};
        var world=new SimulationWorld(settings);var centre=world.Creatures[0].Position;
        // A hall is not on the observer placement palette. Only this fixture stages a valid
        // completed hall/site pair, then asks the ordinary restore and assignment logic to accept it.
        var buildPlot=world.Terrain.Plots.OrderBy(p=>N2.DistanceSquared(p.Center,centre)).First(p=>
            world.CanPlaceBuilding("house",p.Center)&&Enumerable.Range(0,3).All(dx=>Enumerable.Range(0,3).All(dz=>world.Terrain.WaterMask(new(p.X+dx,p.Y+dz))==0)));
        var placeholder=world.PlaceBuilding("house",buildPlot.Center)!;
        var begin=WorldSnapshots.Capture(world);
        var hallRow=begin.Gameplay!.Buildings.Single(x=>x.Id==placeholder.Id) with{Kind="town_hall",SettlementId=placeholder.Id,ConsumedTimber=20,SleepingSlots=new Guid?[3]};
        var site=new ConstructionSite(placeholder.Id,placeholder.Id,world.Creatures[0].Id,"town_hall",buildPlot.X,buildPlot.Y,buildPlot.X+1,buildPlot.Y+2,0,12,"completed",0);
        world=WorldSnapshots.Restore(begin with{Gameplay=begin.Gameplay with{Buildings=[hallRow]},Settlements=begin.Settlements! with{Sites=[site],HarvestedTimber=20}});
        var hall=world.Buildings.Single();centre=hall.Center;
        N2[] offsets=[new(-79,15),new(70,0),new(5,-78)];string[] kinds=["house","restaurant","workshop"];
        for(int k=0;k<kinds.Length;k++)
        {
            var tip=centre+offsets[k];
            var loc=world.Terrain.Plots.Select(p=>p.Center).OrderBy(p=>N2.DistanceSquared(p,tip)).First(p=>world.CanPlaceBuilding(kinds[k],p));
            _=world.PlaceBuilding(kinds[k],loc)??throw new InvalidDataException("Cannot stage normal building");
        }
        var house=world.Buildings.Single(x=>x.Kind=="house");
        for(int i=1;i<Math.Min(pop,5);i++)
            if(!world.AssignHouse(i<4?hall.Id:house.Id,world.Creatures[i].Id))throw new InvalidDataException("Real bed allocation failed.");
        if(!world.TrySetRoomAccent(hall.Id,"sage"))throw new InvalidDataException("Room material allocation failed.");
        var snap=WorldSnapshots.Capture(world);
        return snap with {Time=100,Creatures=snap.Creatures.Select((c,i)=>{
            var p=i is >=1 and <=3?hall.Center:i==4?house.Center:world.FindLand(hall.Center+new N2(40+18*(i%7),55+17*(i/7)));
            return c with{X=p.X,Y=p.Y,TargetX=p.X,TargetY=p.Y,Action=i is >=1 and <=4?"sleep":"wait",ActionUntil=250,NextSocialTime=250,
                LastSpeech=i==0?"A patch of grass by the hall.":null,SpeechUntil=i==0?115:0};
        }).ToList()};
    }

    protected async Task RunRegisteredWorldProof()
    {
        var args=OS.GetCmdlineUserArgs();
        string Arg(string key)=>args.Single(x=>x.StartsWith("--world-proof-"+key+"=",StringComparison.Ordinal)).Split('=',2)[1];
        string token=Arg("run"),arm=Arg("arm");int pop=int.Parse(Arg("population"));
        if(token.Length is 0 or >48||token.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='_')||arm is not("original" or "current" or "candidate")||pop is not(1 or 2 or 6 or 40))
            throw new InvalidDataException("Invalid bounded proof selection.");
        var sz=Arg("size") switch{"960x640"=>new Vector2I(960,640),"1440x900"=>new Vector2I(1440,900),_=>throw new InvalidDataException("Use an actual target size.")};
        bool mechanics=args.Contains("--hd2d-next-mechanics-proof"),preview=arm!="original",next=arm=="candidate",headless=DisplayServer.GetName()=="headless";
        if(mechanics!=headless||!headless&&RenderingServer.GetCurrentRenderingMethod()!="forward_plus"||(!headless&&GetWindow().Size!=sz)||
            preview!=args.Contains("--hd2d-world-preview")||next!=args.Contains("--hd2d-world-next")||!args.Contains("--next-visual-saves")||
            args.Any(x=>x.StartsWith("--llama-",StringComparison.Ordinal)||x.Contains("live-smoke",StringComparison.Ordinal)))
            throw new InvalidOperationException("Mismatch in actual display/size/renderer or explicitly requested controls. Dummy mode cannot certify pixels.");
        GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;GetWindow().ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        string run=ProjectSettings.GlobalizePath("res://work/hd2d-six-proof/"+token);
        var outDir=Path.Combine(run,$"{arm}-{sz.X}x{sz.Y}-n{pop}");if(Directory.Exists(outDir))throw new IOException("Preserve earlier proof: fresh arm directory required.");
        Directory.CreateDirectory(outDir);var privateDir=Path.Combine(outDir,"private");Directory.CreateDirectory(privateDir);
        // Share exactly the same synthetic snapshot between arms; no arbitrary filesystem input.
        string source=Path.Combine(run,$"fixture-n{pop}.mock.json");
        if(args.Contains("--world-proof-write-fixture"))
        {
            var synthetic=MakeRegisteredFixture(pop);if(args.Contains("--world-proof-night"))synthetic=synthetic with{Time=330};
            var data=JsonSerializer.SerializeToUtf8Bytes(synthetic);using var f=new FileStream(source,FileMode.CreateNew,System.IO.FileAccess.Write);f.Write(data);
        }
        if(!File.Exists(source)||new FileInfo(source).Length>12*1024*1024)throw new IOException("Create one bounded matched synthetic input first.");
        var bytes=File.ReadAllBytes(source);
        var frozen=JsonSerializer.Deserialize<WorldSave>(bytes)??throw new InvalidDataException("No fixture.");
        if(frozen.SaveId!=null||frozen.ModelProfiles!=null||frozen.Visuals!=null||frozen.Settings.Seed!=4317||frozen.Settings.Mode!="mock"||frozen.Settings.AutosaveEnabled||frozen.Creatures.Count!=pop||
            frozen.Gameplay?.Buildings.Count!=4)throw new InvalidDataException("Only a controlled synthetic test may run.");
        _settings=frozen.Settings;_defaults=_settings;
        _profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="test-ground",DisplayName="Test Ground",MaxFrongs=40},new(){RegistryId="sun-default",ApiModelId="test-sun",DisplayName="Test Sun",MaxFrongs=40}]);_defaultProfiles=_profiles;
        _setupStore=new(Path.Combine(privateDir,"setups"));
        _library=new(Path.Combine(privateDir,"worlds"),FrozenVisualCheckpoints.Open(p=>Godot.FileAccess.GetFileAsString("res://"+p),true));
        _hd2dPreviewRequested=_hd2dLaunchOptIn=preview;
        _voices=new();AddChild(_voices);_voices.Volume=0;
        _camera=new(){Zoom=Vector2.One*1.45f,PositionSmoothingEnabled=false};AddChild(_camera);
        _hud=new();AddChild(_hud);BuildGameUi();_hub=new();_hud.AddChild(_hub);
        _hub.Initialize(_library,_settings,_profiles,CreateWorldAsync,LoadWorldAsync,ShowBackups,ImportLegacy,_lifetime.Token);
        _hub.UpdateDefaults(_defaults,_defaultProfiles);_hub.SetupStore=SetupStore;
        await _hub.RefreshAsync();const string key="26d39a1e2b9c499882bd7039e372ec2b";
        _library.Save(key,"Synthetic HD2D world",frozen,_profiles);
        List<object> frames=[],intervals=[],hub=[],parity=[];List<string> checks=[];
        void Need(bool b,string msg){if(!b)throw new InvalidDataException(msg);checks.Add(msg);}
        async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(!headless)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
        async Task Settle()
        {
            // The Camera2D may apply scroll one engine frame after the viewport was resized.
            // Rebind the real 3D view against that effective canvas; never shift evidence in post.
            for(int i=0;i<3;i++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);_camera.ForceUpdateScroll();_view._Process(0);
                if(!headless)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
        }
        async Task Open(WorldSession? prepared=null)
        {
            await OpenSessionAsync(prepared??_library.Load(key),false);_paused=true;_menu.Visible=false;_gameUi.Visible=false;
            _view.Animate=false;_view.ReducedMotion=true;_view.MeasureDrawing=true;_view.TranslationEnabled=true;
            _view.Selected=_world.Creatures[0].Id;
            var point=_world.Buildings.First(b=>b.Kind=="town_hall").Center+new N2(15,10);
            _targetZoom=1.45f;_camera.Zoom=Vector2.One*1.45f;_camera.Position=PixelWorld.ToScreen(new(point.X,point.Y));_camera.ResetSmoothing();
            await P6Until(()=>!IsInstanceValid(_boot)||!_boot!.IsVisibleInTree(),"Boot overlay did not drain",90);
            await Settle();
            Need(_provider is MockInferenceProvider&&_worldBackendLock==null,"no model process and actual mock provider");
            Need(_view.Hd2dActive==preview,"requested presentation is actual; no unexpected fallback: "+_view.Hd2dStatus);
            if(preview)Need(_view.Hd2dScene!.InternalSize==new Vector2I((int)_view.GetViewportRect().Size.X,(int)_view.GetViewportRect().Size.Y),"internal pixel resolution explicitly equals canvas");
        }
        async Task Close()
        {
            ReturnToHub();await P6Until(()=>_entry==null&&_world==null&&!_interfaceBusy&&_hub.Visible,"World did not return to the real hub",90);await Frame();await Frame();
            var m=_graphicsMemory.SampleNow();hub.Add(new{providerDrained=_cognition==null,viewReleased=_view==null,engineGraphicsBytes=m.Available?(ulong?)m.TotalBytes:null,objects=Performance.GetMonitor(Performance.Monitor.ObjectCount)});
            Need(_cognition==null&&_view==null&&_worldBackendLock==null,"normal hub return released view, cognition and workload owner");
        }
        string? Identity()
        {
            if(!next)return null;
            var scene=_view.Hd2dScene!;
            var a=CountOf(scene,"RigActorCount");var b=FrozenVisualCheckpoints.ReadBindings(_world.RestoredVisualCheckpoint,key).WorldNext;
            Need(b!=null&&a==pop&&CountOf(scene,"ActorFallbackCount")==0,"v2 checkpoint + all actual rig meshes, zero actor fallbacks");
            var actors=new List<object>();var meshPins=new Dictionary<ulong,string>();int sleepers=0;var method=scene.GetType().GetMethod("TryRigState",ProofFlags)??throw new InvalidDataException("Rig observer not registered");
            Node scopedRig(Guid id)=>_view.FindChild("Rig_"+id.ToString("N"),true,false)??throw new InvalidDataException("Live authored rig not found");
            foreach(var r in b!.Actors)
            {
                object?[] values=[r.Id,null];
                Need(method.Invoke(scene,values) is true&&CountOf(values[1]!,"Variant")==r.Variant,"actual actor variant matches stored registration");
                var st=values[1]!;if((bool)Observe(st,"BedAnchored"))sleepers++;
                var authored=typeof(FrongletApp).Assembly.GetType("Fronglet.Actors3D.RigIdentity")?.GetMethod("GeometryDigest")?.Invoke(null,[r.Species,r.Variant]) as string;
                Need(authored==r.Geometry,"actual installed rig recipe hash matches registered actor");
                var root=(Vector3)Observe(st,"Root");var head=(Vector3)Observe(st,"Head");
                // Native only: hash actual measured triangles, normals, vertex pigments and surface material,
                // using local Resource IDs solely as a dedup cache (never carried into the digest).
                string? nativeMesh=null;
                if(!headless){
                    var rig=scopedRig(r.Id);var pieces=new List<string>();
                    foreach(var part in rig.GetChildren().OfType<MeshInstance3D>().OrderBy(n=>n.Name.ToString(),StringComparer.Ordinal)){
                        Mesh mesh=part.Mesh;ulong id=mesh.GetInstanceId();
                        if(!meshPins.TryGetValue(id,out var pin)){
                            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                            int surfaces=mesh.GetSurfaceCount();if(surfaces==0)throw new InvalidDataException("Rig mesh has no surfaces");
                            for(int s=0;s<surfaces;s++){
                                using var arrays=mesh.SurfaceGetArrays(s);var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                                if(vertices.Length<3)throw new InvalidDataException("No native rig triangles");
                                h.AppendData(GD.VarToBytes(arrays));
                                var mat=part.GetActiveMaterial(s) as StandardMaterial3D??throw new InvalidDataException("No native rig material");
                                h.AppendData(GD.VarToBytes(mat.AlbedoColor));h.AppendData([(byte)(mat.VertexColorUseAsAlbedo?1:0)]);
                            }
                            pin=Convert.ToHexStringLower(h.GetHashAndReset());meshPins.Add(id,pin);
                        }
                        pieces.Add(part.Name+":"+pin);
                    }
                    if(pieces.Count!=CountOf(st,"PartCount"))throw new InvalidDataException("Wrong live mesh topology");
                    nativeMesh=Hex(System.Text.Encoding.UTF8.GetBytes(string.Join("\n",pieces)));
                }
                actors.Add(new{r.Id,r.Species,r.Variant,r.Geometry,nativeMesh,Mode=Observe(st,"Mode"),parts=CountOf(st,"PartCount"),root=new[]{root.X,root.Y,root.Z},head=new[]{head.X,head.Y,head.Z},bed=Observe(st,"BedAnchored")});
            }
            Need(sleepers==Math.Min(pop-1,4),"all authorized sleepers are attached to their own real room anchors");
            var cover=Observe(Observe(scene,"ProofTerrain"),"GroundCoverStats");var rooms=Observe(scene,"ProofRooms");var light=Observe(scene,"WorldEffectsReceipt");
            Need(CountOf(cover,"RecipeVersion")==1&&CountOf(cover,"Tufts")>0&&CountOf(cover,"Batches")>0,"actual nonempty multi-instance 3D ground cover");
            Need(Convert.ToBoolean(Observe(rooms,"CandidateActive"))&&Equals(Observe(rooms,"GeometryRevision"),b.Shell),"actual versioned room geometry matches stored shell");
            Need(CountOf(rooms,"Count")==4&&CountOf(rooms,"ShadowCasterCount")>0&&CountOf(rooms,"VisiblePartCount")>0,"four rendered rooms have visible parts and physical shadow casters");
            Need(CountOf(scene,"ActorMeshCount")>0&&CountOf(scene,"ActorMaterialCount")>0&&CountOf(scene,"ActorPartInstanceCount")>=pop,"actual shared rig mesh, material and part population");
            return Hex(JsonSerializer.SerializeToUtf8Bytes(new{b.Rig,b.Cover,b.Shell,b.Furniture,actors,cover=Observe(cover,"BindingDigest"),tufts=CountOf(cover,"Tufts"),rooms=CountOf(rooms,"VisiblePartCount"),
                meshes=CountOf(scene,"ActorMeshCount"),materials=CountOf(scene,"ActorMaterialCount"),quality=Observe(light,"Quality")}));
        }
        async Task<byte[]?> Shot(string stage)
        {
            await Settle();var sc=_view.Hd2dScene;byte[]? raw=null;string? digest=null;double? residual=null;
            if(sc!=null&&!headless)
            {
                double worst=0;
                foreach(var c in _world.Creatures){
                    if(!_view.TryActorFrame(c,out var frame))throw new InvalidDataException("Missing actor frame");
                    var actual=sc.Camera.UnprojectPosition(Hd2dWorldCamera.Physical(frame.Ground,frame.LiftPixels));
                    var expected=_view.GetGlobalTransformWithCanvas()*(PixelWorld.ToScreen(new(frame.Ground.X,frame.Ground.Y))-new Vector2(0,frame.LiftPixels));
                    worst=Math.Max(worst,actual.DistanceTo(expected));
                }
                Need(worst<=1.0,"actual 3D-to-canvas anchor residual <=1 internal pixel at "+stage);residual=worst;
            }
            if(!headless)
            {
                using var img=GetViewport().GetTexture().GetImage();
                Need(img!=null&&img.GetSize()==sz,"actual framebuffer matches target at "+stage);img!.Convert(Image.Format.Rgba8);raw=img.GetData();
                Need(raw.Length==sz.X*sz.Y*4&&raw.Where((_,i)=>i%1001==0).Distinct().Take(12).Count()>=12,"nonempty nonuniform actual image");
                string outFile=Path.Combine(outDir,stage+".png");if(img.SavePng(outFile)!=Error.Ok)throw new IOException("Cannot store PNG");digest=Hex(File.ReadAllBytes(outFile));
            }
            frames.Add(new{stage,sha256=digest,anchorWorstPixels=residual,renderer=RenderingServer.GetCurrentRenderingMethod().ToString(),preview=_view.Hd2dActive,internalSize=sc==null?null:new[]{sc.InternalSize.X,sc.InternalSize.Y},
                camera=new[]{_camera.Position.X,_camera.Position.Y,_camera.Zoom.X},worldTime=_world.Time,actualRigidActorCount=sc==null?0:sc.GetType().GetProperty("RigActorCount",ProofFlags)?.GetValue(sc)??0});
            return raw;
        }
        async Task Sample(string stage)
        {
            for(int k=0;k<3;k++)await Frame();var times=new List<double>();long? build0=_view.Hd2dScene?.TerrainBuilds;var start=Stopwatch.GetTimestamp();
            for(int k=0;k<10;k++){await Frame();var end=Stopwatch.GetTimestamp();times.Add(Stopwatch.GetElapsedTime(start,end).TotalMilliseconds);start=end;}
            var sc=_view.Hd2dScene;var m=_graphicsMemory.SampleNow();
            var cv=next?Observe(Observe(sc!,"ProofTerrain"),"GroundCoverStats"):null;var rm=next?Observe(sc!,"ProofRooms"):null;var li=next?Observe(sc!,"WorldEffectsReceipt"):null;
            intervals.Add(new{stage,frames=10,warmup=3,loopMs=times,wallFrameP95=times.Order().Last(),lastPreviewSyncMs=sc?.LastSyncMs,lastPreviewAllocatedBytes=sc?.LastSyncBytes,
                engineGraphicsBytes=m.Available?(ulong?)m.TotalBytes:null,deviceVramBytes=(long?)null,externalModelBytes=(long?)null,
                chunks=sc?.ChunkCount,rebuildDelta=sc==null?null:sc.TerrainBuilds-build0,propMeshes=sc?.KitCount,propMaterials=sc?.MaterialCount,propInstances=sc?.InstanceCount,
                rigMeshes=next?CountOf(sc!,"ActorMeshCount"):0,rigMaterials=next?CountOf(sc!,"ActorMaterialCount"):0,rigParts=next?CountOf(sc!,"ActorPartInstanceCount"):0,
                grassInstances=cv==null?0:CountOf(cv,"Tufts"),grassBatches=cv==null?0:CountOf(cv,"Batches"),grassBuilds=cv==null?0:CountOf(cv,"ChunkBuilds"),
                roomParts=rm==null?0:CountOf(rm,"VisiblePartCount"),roomShadowCasters=rm==null?0:CountOf(rm,"ShadowCasterCount"),
                effects=li==null?null:new{quality=Observe(li,"Quality"),contacts=CountOf(li,"Contacts"),windowPatches=CountOf(li,"WindowPatches"),shafts=CountOf(li,"Shafts"),batches=CountOf(li,"Batches")}});
            if(sc!=null)Need(sc.TerrainBuilds==build0,"no terrain rebuild on sampled frozen frames");
        }
        await Open();var initialInput=WorldSnapshots.Capture(_world);
        string? stable=Identity();var pixels=await Shot("settlement-before");await Sample("first-world");await Close();
        await Open();string? restored=Identity();var after=await Shot("settlement-reloaded");
        if(next)Need(stable!=null&&stable==restored,"actual pose, mesh, material, cover and room registrations survive hub/reload");
        if(pixels!=null&&after!=null)
        {
            long delta=0,changed=0;for(int i=0;i<pixels.Length;i+=4){int peak=0;for(int c=0;c<3;c++){int v=Math.Abs(pixels[i+c]-after[i+c]);delta+=v;peak=Math.Max(peak,v);}if(peak>12)changed++;}
            double different=changed/(double)(sz.X*sz.Y),mean=delta/(double)(sz.X*sz.Y*3);
            parity.Add(new{stage="frozen-reload",fractionPixelsChannelDeltaAbove12=different,meanAbsoluteChannelDelta=mean,exact=pixels.AsSpan().SequenceEqual(after)});
            Need(different<=.015&&mean<=1.5,"actual reload framebuffer within predeclared 1.5% changed / mean 1.5 tolerance");
        }
        await Sample("reloaded-world");
        _targetZoom=2.65f;_camera.Zoom=Vector2.One*_targetZoom;await Frame();await Shot("close-interior");
        _targetZoom=.85f;_camera.Zoom=Vector2.One*_targetZoom;await Frame();await Shot("far-roof");
        _targetZoom=1.45f;_camera.Zoom=Vector2.One*_targetZoom;await Frame();
        var actor=_world.Creatures[0];var at=actor.Position;
        // Match actual pickup positions and animation updates, not the speed of three different renderers.
        _view.SetProcess(false);
        Need(_view.StartPickup(actor.Id),"actual player pickup state accepted");
        for(int k=0;k<3;k++){var pos=_world.FindLand(at+new N2(5+k*10,3+k*4));_view.MovePickup(new(pos.X,pos.Y));for(int f=0;f<3;f++)_view._Process(1d/30);await Shot("motion-"+k);}
        _view.DropPickup(new(at.X,at.Y));for(int f=0;f<30;f++)_view._Process(1d/30);_view.SetProcess(true);await Frame();
        // Exercise actual observer stone pickup/drop. Independently prune another woodland ID
        // in this synthetic world to test a removed source (not a claim of autonomous harvesting).
        var rock=_world.Props.Where(p=>p.Kind=="rock").OrderBy(p=>N2.DistanceSquared(p.Position,at)).First();
        var gone=_world.Props.Where(p=>p.Kind=="tree").OrderBy(p=>N2.DistanceSquared(p.Position,at)).First();
        var rockHome=rock.Position;var target=_world.Terrain.Plots.Select(p=>p.Center).OrderBy(p=>N2.DistanceSquared(p,at))
            .First(p=>N2.DistanceSquared(p,rockHome)>400&&_world.CanPlaceBuilding("house",p));
        Need(_view.StartPickup(rock.Id),"actual observer picked up a movable rock");
        _view.MovePickup(new(target.X,target.Y));_view.DropPickup(new(target.X,target.Y));
        Need(rock.Position==target&&_world.Props.Remove(gone),"committed stone movement and distinct removed visual source");
        _world.Step(.05f);var exp=_world.Expand(true);Need(exp!=null,"real world expansion succeeded");await Frame();await Shot("expanded");
        if(next)Need(CountOf(Observe(Observe(_view.Hd2dScene,"ProofTerrain"),"GroundCoverStats"),"Tufts")>0,"expanded actual world still presents grass");
        await Close();await Open();await Shot("expanded-reload");
        void PropParity(bool reverted)
        {
            var moved=_world.Props.Single(p=>p.Id==rock.Id);
            Need(moved.Position==(reverted?rockHome:target)&&_world.Props.Any(p=>p.Id==gone.Id)==reverted,"actual prop positions and removals survived transaction");
            if(preview){
                var sc=_view.Hd2dScene!; var correct=Hd2dWorldCamera.Physical(moved.Position);
                Need(sc.PropPosition(rock.Id) is {} p&&p.DistanceTo(correct)<.001f&&sc.PropPosition(gone.Id).HasValue==reverted,"actual 3D terrain prop transform and removal match restored world");
            }
        }
        PropParity(false);var backups=_library.ListBackups(key);Need(backups.Count>=2&&backups.Count<=3,"bounded real backup list available");
        var prior=backups.First(v=>v.SimulationTime==initialInput.Time);
        _world.Step(.15f);var hall=_world.Buildings.Single(b=>b.Kind=="town_hall");
        Need(_world.TrySetRoomAccent(hall.Id,"indigo"),"change unsaved real room accent");
        var unsaved=WorldSnapshots.Capture(_world);
        await Open(_library.RestoreBackup(key,prior.BackupId,unsaved,_profiles));await Shot("rollback");
        Need(_world.Chunks.Count==initialInput.Chunks.Count&&_world.RoomAccent(hall.Id)=="sage","rollback recovered original chunk map and registered material");
        PropParity(true);if(next)Need(Identity()==stable,"render registrations and actual scene resources survive rollback");
        var future=_library.ListBackups(key).Single(v=>v.SimulationTime==unsaved.Time);
        await Open(_library.RestoreBackup(key,future.BackupId));await Shot("roll-forward");
        Need(_world.Chunks.Count==unsaved.Chunks.Count&&_world.RoomAccent(hall.Id)=="indigo","unsaved roll-forward shows latest land and room accent");
        PropParity(false);await Close();
        var report=new{schema="fronglet-hd2d-six-proof/1",evidence=headless?"headless-mechanics-no-pixels":"native-framebuffer",arm,pop,seed=frozen.Settings.Seed,
            inputSha256=Hex(bytes),worldTimeInitial=initialInput.Time,outputPixels=headless?null:new[]{sz.X,sz.Y},engine=Engine.GetVersionInfo()["string"].AsString(),
            actualRenderer=RenderingServer.GetCurrentRenderingMethod().ToString(),adapter=headless?null:RenderingServer.GetVideoAdapterName(),display=DisplayServer.GetName(),actualModelCalls=0,
            recipeIds=next?new[]{WorldRecipeBindings.RigId,WorldRecipeBindings.CoverId,WorldRecipeBindings.ShellId,WorldRecipeBindings.FurnitureId}:null,identityBefore=stable,identityReload=restored,hub,frames,parity,intervals,checks,approvedArt=(bool?)null,longRunPerformance=(bool?)null};
        File.WriteAllText(Path.Combine(outDir,"receipt.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    }
}
