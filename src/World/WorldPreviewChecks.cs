using Godot;
using Fronglet.Persistence;
using Fronglet.Simulation;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Native proof ONLY. All writes below are confined to disposable res://work directories
    // and the app's same isolated engine-fixture library; never load the owner's world.
    private async Task RunWorldPreviewProofAsync(string[] args)
    {
        if(args.Contains("--hd2d-actor-state-proof")){await RunActorStateProof(args);return;}
        const string key="4e47fc26a42749a9a906b6979df36ebd";
        string Arg(string prefix)=>args.Single(a=>a.StartsWith(prefix,StringComparison.Ordinal))[prefix.Length..];
        string root=Path.GetFullPath(ProjectSettings.GlobalizePath("res://work/hd2d-world-proof"))+Path.DirectorySeparatorChar;
        string PathInProof(string value)
        {
            string path=Path.GetFullPath(Path.Combine(root,value));
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("HD2D proof path must be inside work/hd2d-world-proof.");
            return path;
        }
        string output=PathInProof(Arg("--hd2d-world-proof="));
        string fixture=PathInProof("frozen-world.json");
        string arm=Arg("--hd2d-proof-arm=");
        if(arm is not ("compatibility" or "forward-control" or "candidate"))throw new ArgumentException("Unknown preview proof arm.");
        string renderer=RenderingServer.GetCurrentRenderingMethod().ToString();
        bool candidate=arm=="candidate";
        var checks=new List<string>();var captures=new List<object>();var timings=new List<object>();
        void Require(bool yes,string message){InteractionAssert(yes,message);checks.Add(message);}
        string Digest(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
        byte[] Snapshot()=>JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(_world));
        if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("Proof needs a native graphics window; no pretend captures.");
        GetWindow().ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        await InteractionWait(.1);
        Require(renderer==(arm=="compatibility"?"gl_compatibility":"forward_plus"),"requested engine renderer is actual renderer");
        Require(candidate==_hd2dPreviewRequested,"explicit preview flag matches proof arm");
        Directory.CreateDirectory(root);
        if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())throw new IOException("Proof output must be fresh.");
        Directory.CreateDirectory(output);
        if(!File.Exists(fixture))
        {
            if(arm!="compatibility"||!args.Contains("--hd2d-proof-create-fixture"))throw new IOException("Run the Compatibility seed arm first.");
            var world=new SimulationWorld(_settings);
            var first=world.Creatures[0];var second=world.Creatures[1];
            Require(world.PlayerGiveItem(first.Id,"axe",1)&&world.EquipTool(first.Id,"axe"),"disposable carried axe");
            Require(world.PlayerGiveItem(second.Id,"berries",1),"disposable bag");
            Require(world.SpawnWorldItem("mushroom",2,world.FindLand(first.Position+new NVector(40,20)))!=null,"disposable dropped mushroom");
            var snapshot=WorldSnapshots.Capture(world);
            snapshot=snapshot with{Creatures=snapshot.Creatures.Select(f=>f.Id==first.Id?f with{LastSpeech="A little clearing. Let's explore!",SpeechUntil=5}:f).ToList()};
            File.WriteAllBytes(fixture,JsonSerializer.SerializeToUtf8Bytes(snapshot));
        }
        byte[] frozen=File.ReadAllBytes(fixture);
        var initial=JsonSerializer.Deserialize<WorldSave>(frozen)??throw new InvalidDataException("Invalid proof fixture.");
        Require(initial.Settings.Mode=="mock"&&initial.Settings.Seed==4317&&initial.Creatures.Count==2&&!initial.Settings.AutosaveEnabled,"only controlled two-adult mock fixture");
        _library.Save(key,"HD2D disposable proof",initial,_profiles);
        async Task Open(WorldSession session)
        {
            await OpenSessionAsync(session,resume:false);
            _paused=true;_menu.Visible=false;_view.Animate=false;_voices.Volume=0;_view.ReducedMotion=true;
            _view.MeasureDrawing=true;_view.TranslationEnabled=true;
            await P6Until(()=>!IsInstanceValid(_boot)||!_boot!.IsVisibleInTree(),"Loading transition still covers HD2D proof.",5);
            await InteractionWait(.15);
        }
        await Open(_library.Load(key));
        void Point(NVector p,float zoom=1.45f)
        {
            _targetZoom=zoom;_camera.Zoom=Vector2.One*zoom;
            _camera.Position=PixelWorld.ToScreen(new(p.X,p.Y));
            _camera.ResetSmoothing();
        }
        NVector centre=(_world.Creatures[0].Position+_world.Creatures[1].Position)/2;
        Point(centre+new NVector(35,12));
        _view.Selected=_world.Creatures[0].Id;
        _view.ReviewCursorProjected=PixelWorld.ToScreen(new(centre.X,centre.Y));
        async Task Frame()
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Shot(string name)
        {
            await Frame();
            using var image=GetViewport().GetTexture().GetImage();
            Require(!IsInstanceValid(_boot)||!_boot!.IsVisibleInTree(),"capture is clear of the loading transition");
            string filename=name+".png";
            if(image.SavePng(Path.Combine(output,filename))!=Error.Ok)throw new IOException("Failed native capture "+filename);
            captures.Add(new{filename,width=image.GetWidth(),height=image.GetHeight(),sha256=Digest(File.ReadAllBytes(Path.Combine(output,filename))),
                actualRenderer=renderer,preview=_view.Hd2dActive,status=_view.Hd2dStatus,zoom=_camera.Zoom.X,
                cameraX=_camera.Position.X,cameraY=_camera.Position.Y,worldTime=_world.Time});
        }
        async Task Measure(string stage)
        {
            for(int i=0;i<30;i++)await Frame();
            var pace=new List<double>();var draw=new List<double>();var sync=new List<double>();
            long bytes=0,sceneBytes=0;long stamp=Stopwatch.GetTimestamp();
            for(int i=0;i<60;i++)
            {
                await Frame();pace.Add(Stopwatch.GetElapsedTime(stamp).TotalMilliseconds);stamp=Stopwatch.GetTimestamp();
                draw.Add(_view.LastEntityDrawMilliseconds);bytes+=_view.LastEntityDrawAllocatedBytes;
                if(_view.Hd2dScene is {} scene){sync.Add(scene.LastSyncMs);sceneBytes+=scene.LastSyncBytes;}
            }
            double P95(List<double> values)=>values.Count==0?0:values.Order().ElementAt((int)Math.Ceiling(values.Count*.95)-1);
            var memory=_graphicsMemory.SampleNow();var s=_view.Hd2dScene;
            timings.Add(new{stage,frames=pace.Count,warmup=30,frameMsAverage=pace.Average(),frameMsP95=P95(pace),
                legacyCanvasDrawMsAverage=draw.Average(),canvasDrawBytes=bytes,previewSyncMsAverage=sync.Count==0?(double?)null:sync.Average(),
                previewSyncBytes=sync.Count==0?(long?)null:sceneBytes,graphics=memory,
                nodeCounts=s==null?null:new{propsAndItems=s.InstanceCount,actors=s.ActorCount,uniqueMeshes=s.KitCount,materials=s.MaterialCount,chunks=s.ChunkCount,chunkBuilds=s.TerrainBuilds,internalWidth=s.InternalSize.X,internalHeight=s.InternalSize.Y}});
        }
        await InteractionWait(.15);
        Require(_view.Hd2dActive==candidate,"matched arm active/inactive");
        byte[] before=Snapshot();
        var rng=_world.RandomState;var timber=_world.TimberTotals();
        await Shot("meadow-normal");
        await Measure("frozen-meadow");
        Require(before.SequenceEqual(Snapshot())&&rng==_world.RandomState&&timber==_world.TimberTotals(),"paused presentation leaves world snapshot, RNG and timber identical");
        Require(_view.VisibleDialogueBubbles>0,"legacy dialogue remains available");
        Require(_view.IsNameVisible(_world.Creatures[0].Id,new(-9999,-9999)),"selected overhead name remains visible");

        if(!candidate)
        {
            if(arm=="compatibility")
            {
                _view.ConfigureHd2dPreview(key,true);await Frame();
                Require(!_view.Hd2dActive&&_view.Hd2dStatus.Contains("Forward+"),"unsupported graphics falls back whole-view");
                _view.ConfigureHd2dPreview(key,false);
            }
        }
        else
        {
            Hd2dWorldScene Scene()=>_view.Hd2dScene??throw new InvalidOperationException(_view.Hd2dStatus);
            void Calibration()
            {
                var scene=Scene();var canvas=_view.GetCanvasTransform();var rect=_view.GetViewportRect();
                foreach(NVector logical in new[]{centre,centre+new NVector(20,0),centre+new NVector(0,20),new NVector(760,490)})
                {
                    Vector2 old=canvas*PixelWorld.ToScreen(new(logical.X,logical.Y));
                    var native=scene.Camera.UnprojectPosition(Hd2dWorldCamera.Physical(logical));
                    var mapped=rect.Position+native*new Vector2(rect.Size.X/scene.InternalSize.X,rect.Size.Y/scene.InternalSize.Y);
                    Require(old.DistanceTo(mapped)<1.1f,"native orthographic ground calibration");
                    var raised=scene.Camera.UnprojectPosition(Hd2dWorldCamera.Physical(logical,20));
                    Require(Math.Abs((native.Y-raised.Y)*rect.Size.Y/scene.InternalSize.Y-20*canvas.X.Length())<1.1f,"physical elevation calibration");
                    Require(PixelWorld.ToGround(canvas.AffineInverse()*mapped).DistanceTo(new(logical.X,logical.Y))<1.5f,"ground pick inverse");
                }
            }
            Calibration();
            var actor=_world.Creatures[0];var body=PixelWorld.ToScreen(new(actor.Position.X,actor.Position.Y))-new Vector2(0,9);
            Require(_view.Hit(body)==actor.Id,"legacy actor hit agrees with preview anchor");
            var firstScene=Scene();var builds=firstScene.TerrainBuilds;
            Point(centre+new NVector(100,-30),2.1f);await Frame();Calibration();
            Require(Scene()==firstScene&&Scene().TerrainBuilds==builds,"pan and zoom reuse scene and terrain");
            await Shot("pan-zoom");
            Point(centre+new NVector(35,12));await Frame();Calibration();

            // Orientation is driven by actual Core facing snapshots, not a second actor animation.
            var awareness=_world.CaptureAwareness();Guid actorId=_world.Creatures[0].Id;
            for(int i=0;i<8;i++)
            {
                var delta=new Vector2(Mathf.Cos(i*Mathf.Pi/4),Mathf.Sin(i*Mathf.Pi/4));
                var logical=PixelWorld.ToGround(PixelWorld.ToScreen(Vector2.Zero)+delta);
                _world.RestoreAwareness(awareness with{Frongs=awareness.Frongs.Select(f=>f.Id==actorId?f with{FacingX=logical.X,FacingY=logical.Y}:f).ToList()});
                await Frame();
                Require(_view.TryActorFrame(_world.Creatures[0],out var frame)&&frame.Direction==i&&frame.BodyArt.StartsWith(frame.Species+":"+i+":"),"shared actor direction "+i);
                await Shot("direction-"+i);
            }
            _world.RestoreAwareness(awareness);
            double clock=_view.PreviewAmbienceClock;await InteractionWait(.25);
            Require(clock==_view.PreviewAmbienceClock,"reduced motion stops decorative clock");

            // Stable stone recipe, real observer pickup and gravity/landing, no replacement IDs.
            var rock=_world.Props.Where(p=>p.Kind=="rock").OrderBy(p=>NVector.DistanceSquared(p.Position,centre)).First();
            var rockStart=rock.Position;string? rockHash=Scene().RecipeHash(rock.Id);
            Require(rockHash!=null&&_view.StartPickup(rock.Id),"actual stone pickup through PixelWorld");
            var landing=_world.Terrain.Plots.Where(p=>_world.CanWalk(p.Center)&&NVector.DistanceSquared(p.Center,rockStart)>400&&
                _world.Creatures.All(f=>NVector.DistanceSquared(f.Position,p.Center)>2500)).OrderBy(p=>NVector.DistanceSquared(p.Center,rockStart)).First().Center;
            Point(rockStart,1.8f);_view.MovePickup(new(landing.X,landing.Y));
            await InteractionWait(.45);
            Require(_view.ReadWoodlandPose(rock).LiftPixels>5&&Scene().PropPosition(rock.Id)!.Value.Y>0,"physical lift follows real pickup pose");
            await Shot("stone-lift");
            _view.DropPickup(new(landing.X,landing.Y));await InteractionWait(2);
            Require(!rock.Held&&rock.Position==landing&&_view.ReadWoodlandPose(rock).LiftPixels<.02f&&Scene().RecipeHash(rock.Id)==rockHash,"stone gravity settles; same identity and recipe");
            await Shot("stone-landed");
            int priorChunks=Scene().ChunkCount;
            Require(_world.Expand(true)!=null,"actual world expansion");await Frame();
            Require(Scene().ChunkCount==priorChunks+1&&Scene().RecipeHash(rock.Id)==rockHash,"expansion reconciles chunks without reroll");
            Require(await SaveCurrentAsync(),"actual checkpoint saved");
            await Open(_library.Load(key));
            Require(Scene().RecipeHash(rock.Id)==rockHash&&Scene().PropPosition(rock.Id)!.Value.DistanceTo(Hd2dWorldCamera.Physical(landing))<.001f,"real save/load preserves stone identity and transform");
            // Explicit occlusion and real physical harvesting fixture: stage actor near a tree
            // using a disposable saved snapshot, then let Core complete the current action.
            var tree=_world.Props.Where(p=>p.Kind=="tree"&&_world.CanWalk(p.Position-new NVector(20,20)))
                .OrderBy(p=>NVector.DistanceSquared(p.Position,centre)).First();
            Guid treeId=tree.Id;
            var at=tree.Position-new NVector(20,20);
            var checkpoint=WorldSnapshots.Capture(_world);
            var walker=checkpoint with{Creatures=checkpoint.Creatures.Select(f=>f.Id==actorId?f with
                {X=at.X,Y=at.Y,TargetX=tree.Position.X,TargetY=tree.Position.Y,Action="explore",LastSpeech=null,SpeechUntil=0}:f).ToList()};
            await Open(new WorldSession(_entry!,WorldSnapshots.Restore(walker),_profiles));
            Point(tree.Position,1.45f);_view.Selected=actorId;await Shot("actor-behind-tree");
            _hd2dProofStepping=true;_view.Animate=true;_view.InterpolationAlpha=1;
            var walkingStart=_world.Creatures[0].Position;var directions=new HashSet<int>();var walkFrames=new HashSet<int>();
            for(int i=0;i<80;i++)
            {
                _world.Step(.05f,false);await Frame();
                if(_view.TryActorFrame(_world.Creatures[0],out var f)){directions.Add(f.Direction);walkFrames.Add(f.WalkFrame);}
            }
            _hd2dProofStepping=false;
            Require(NVector.Distance(_world.Creatures[0].Position,walkingStart)>5&&walkFrames.Any(x=>x!=0),"actual Core walking advances distance-driven sprite frames");
            var ready=WorldSnapshots.Capture(_world);
            var harvest=ready with
            {
                Creatures=ready.Creatures.Select(f=>f.Id==actorId?f with{X=tree.Position.X,Y=tree.Position.Y,TargetX=tree.Position.X,TargetY=tree.Position.Y,Action="cut_tree",Energy=90,Hunger=10}:f).ToList(),
                Gameplay=ready.Gameplay! with{DesignatedTrees=[treeId],Frongs=ready.Gameplay!.Frongs.Select(f=>f.Id==actorId?f with{ActiveTreeId=treeId,WorkProgress=13.99f}:f).ToList()}
            };
            await Open(new WorldSession(_entry!,WorldSnapshots.Restore(harvest),_profiles));
            Point(tree.Position);await Frame();
            Require(Scene().RecipeHash(treeId)!=null,"tree is present before authoritative harvest");
            long harvested=_world.TimberTotals().Harvested;
            _world.Step(.1f,false);await Frame();
            Require(_world.Props.All(p=>p.Id!=treeId)&&_world.TimberTotals().Harvested>harvested&&Scene().RecipeHash(treeId)==null,"real Core tree harvest removes actual mesh and accounts timber");
            await Shot("tree-removed");
            // Day/night follows authoritative time; no ambient animation added.
            float dayEnergy=Scene().SunEnergy;
            var night=WorldSnapshots.Capture(_world) with{Time=270};
            await Open(new WorldSession(_entry!,WorldSnapshots.Restore(night),_profiles));
            Point(tree.Position);await Frame();
            Require(Scene().SunEnergy<dayEnergy,"night changes directional light using DayPhase");await Shot("night");

            // Unsupported content is not hidden or blocked. Real building operation enters
            // the unchanged 2D world and destroys the whole preview.
            var plot=_world.Terrain.Plots.First(p=>_world.CanPlaceBuilding("house",p.Center));
            var house=_world.PlaceBuilding("house",plot.Center);
            await Frame();
            Require(house!=null&&_world.Buildings.Contains(house)&&(_view.RoomsSupported(_world)
                ? _view.Hd2dActive : !_view.Hd2dActive&&_view.Hd2dStatus.Contains("rooms")),"room extension or whole-view fallback preserves building action");
            Point(house!.Center);await Shot(_view.Hd2dActive?"supported-room":"unsupported-room-fallback");
            Require(await SaveCurrentAsync(),"unsupported world checkpoint saves normally");
            var backup=_library.ListBackups(key).First(b=>b.IsValid);
            var restored=_library.RestoreBackup(key,backup.BackupId);
            await Open(restored);
            Require(_view.Hd2dActive&&_world.Buildings.Count==0&&Scene().RecipeHash(rock.Id)==rockHash,"real SQLite rollback restores supported view with stable recipe");
            // Reload initial frozen state using the same actual world ID and normal session path.
            await Open(new WorldSession(_entry!,WorldSnapshots.Restore(initial),_profiles));
            Require(Scene().RecipeHash(rock.Id)==rockHash,"world/session replacement preserves same-ID selection");
            for(int i=0;i<3;i++)
            {
                _view.ConfigureHd2dPreview(key,false);await Frame();
                Require(!_view.Hd2dActive&&_view.GetChildren().OfType<CanvasLayer>().Count()==0,"toggle retires preview layer "+i);
                _view.ConfigureHd2dPreview(key,true);await Frame();
                Require(_view.Hd2dActive&&Scene().KitCount<=32&&Scene().MaterialCount<=128,"toggle recreates bounded resources "+i);
            }
            // Exercise the same keyboard handler that the running game uses.
            _UnhandledInput(new InputEventKey{PhysicalKeycode=Key.F8,Pressed=true});await Frame();
            Require(!_view.Hd2dActive,"F8 input handler switches to original");
            _UnhandledInput(new InputEventKey{PhysicalKeycode=Key.F8,Pressed=true});await Frame();
            Require(_view.Hd2dActive,"F8 input handler restores preview");
            Point(centre+new NVector(35,12));await Measure("after-toggle-and-world-swap");
            ReturnToHub();
            for(int i=0;i<200&&(_entry!=null||_interfaceBusy);i++)await InteractionWait(.05);
            Require(_entry==null&&_world==null&&_view==null&&_hub.Visible,"normal hub return clears world/view");
            await ShotHub();
        }
        async Task ShotHub()
        {
            await Frame();using var image=GetViewport().GetTexture().GetImage();
            string file=Path.Combine(output,"hub-cleanup.png");
            if(image.SavePng(file)!=Error.Ok)throw new IOException("Failed hub capture.");
            captures.Add(new{filename="hub-cleanup.png",width=image.GetWidth(),height=image.GetHeight(),sha256=Digest(File.ReadAllBytes(file)),actualRenderer=renderer,preview=false});
        }
        File.WriteAllText(Path.Combine(output,"receipt.json"),JsonSerializer.Serialize(new{arm,renderer,fixtureSha256=Digest(frozen),
            scope="Actual existing-app native mock presentation only; staged disposable snapshots, no live inference or owner save.",
            checks,captures,timings},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("FRONGLET_HD2D_WORLD_PROOF_OK "+arm+" checks="+checks.Count);
        GetTree().Quit();
    }
}
