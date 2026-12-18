using Godot;
using Fronglet.Simulation;
using System.Text.Json;
using System.Security.Cryptography;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

public partial class FrongletApp
{
    // An opt-in disposable fixture, dispatched through the existing world-proof main-app path.
    // The headless arm verifies node/state mechanics and explicitly cannot pass a render gate.
    private async Task RunActorStateProof(string[] args)
    {
        bool capture=args.Contains("--hd2d-actor-capture"), candidate=args.Contains("--hd2d-world-next");
        if(capture&&(DisplayServer.GetName()=="headless"||RenderingServer.GetCurrentRenderingMethod()!="forward_plus"))
            throw new InvalidOperationException("Actor captures require a real Forward+ viewport.");
        string id=args.Single(s=>s.StartsWith("--hd2d-world-proof=",StringComparison.Ordinal)).Split('=',2)[1];
        if(id.Length is 0 or >60 || id.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'&&ch!='_'))throw new InvalidDataException("A fresh simple proof name is required.");
        string dir=ProjectSettings.GlobalizePath("res://work/hd2d-world-proof/"+id);
        if(Directory.Exists(dir)&&Directory.EnumerateFileSystemEntries(dir).Any())throw new IOException("Preserve existing proof output; choose a fresh name.");
        Directory.CreateDirectory(dir);List<string> checks=[];List<object> shots=[];
        void Check(bool yes,string label){if(!yes)throw new InvalidOperationException(label);checks.Add(label);}
        var settings=_settings with{Mode="mock",Seed=4317,InitialPopulation=40,PopulationCap=64,GroundPopulationCap=32,SunPopulationCap=32,ReducedMotion=true,StartWithEgg=false,AutosaveEnabled=false};
        var fixture=new SimulationWorld(settings);
        fixture.Props.Clear(); // Establish an unobstructed control, then add/remove a real catalogue tree.
        var seed=WorldSnapshots.Capture(fixture);var f=seed.Creatures;
        var life=seed.Lifecycle!;var game=seed.Gameplay!;
        Guid previousEgg=Guid.NewGuid(), egg=Guid.NewGuid(),child=Guid.NewGuid(),group=Guid.NewGuid();
        var groupIds=f.Skip(5).Take(3).Select(a=>a.Id).ToList();var spot=fixture.FindLand(new(724,488));
        NVector[] compass=[new(1,-1),new(1,0),new(1,1),new(0,1),new(-1,1),new(-1,0),new(-1,-1),new(0,-1)];
        var aware=seed.Awareness!;
        var mixed=seed with
        {
            Awareness=aware with{Frongs=aware.Frongs.Select((c,i)=>i is >=8 and <16?c with{FacingX=compass[i-8].X,FacingY=compass[i-8].Y}:c).ToList()},
            Gameplay=game with{
                Frongs=game.Frongs.Select((c,i)=>i==2?c with{IsDead=true,DeathCause="crushed"}:i==3?c with{IsDead=true,DeathCause="stabbed"}:i==4?c with{Bleeding=2}:c).ToList(),
                BloodMarks=[new(spot.X,spot.Y,"stabbed",0)],
                Conversations=[new(group,groupIds[0],groupIds[1],0,"talk",groupIds[2],.1,120,
                    [new(groupIds[0],"Did you see the stream?",0,groupIds[1],Guid.NewGuid(),groupIds,"delivered")],"",
                    Participants:groupIds,CenterX:f[6].X,CenterY:f[6].Y)]},
            Lifecycle=life with{HatchedEggIds=[previousEgg],Frongs=life.Frongs.Select((c,i)=>i==1?c with{LifeStage="juvenile",AgeSeconds=15,GrowthProgress=15,BirthEggId=previousEgg}:c).ToList(),
                Eggs=[new(egg,child,spot.X,spot.Y,"sun",65,71,65,66,33,90)]}
        };
        byte[] fixtureBytes=JsonSerializer.SerializeToUtf8Bytes(mixed);
        string? fixtureKey=args.SingleOrDefault(a=>a.StartsWith("--hd2d-actor-fixture=",StringComparison.Ordinal))?.Split('=',2)[1];
        if(fixtureKey!=null)
        {
            if(fixtureKey.Length is 0 or >56 || fixtureKey.Any(ch=>!char.IsAsciiLetterOrDigit(ch)&&ch!='-'&&ch!='_'))throw new InvalidDataException("A fresh simple fixture key is required.");
            string frozen=Path.Combine(Directory.GetParent(dir)!.FullName,fixtureKey+".mock.json");
            if(args.Contains("--hd2d-actor-create-fixture")){using var output=new FileStream(frozen,FileMode.CreateNew,System.IO.FileAccess.Write);output.Write(fixtureBytes);}
            fixtureBytes=File.ReadAllBytes(frozen);
            mixed=JsonSerializer.Deserialize<WorldSave>(fixtureBytes)??throw new InvalidDataException("Invalid actor fixture.");
            if(mixed.Settings.Mode!="mock"||mixed.Settings.Seed!=4317||mixed.Settings.AutosaveEnabled||mixed.Creatures.Count!=40)throw new InvalidDataException("Only a controlled, disposable forty-actor fixture is accepted.");
        }
        var world=WorldSnapshots.Restore(mixed);var a=world.Creatures;
        groupIds=a.Skip(5).Take(3).Select(f=>f.Id).ToList();egg=world.Eggs.Single().Id;spot=world.Eggs.Single().Position;
        string fixtureSha256=Convert.ToHexStringLower(SHA256.HashData(fixtureBytes));
        Check(world.PlayerGiveItem(a[0].Id,"axe",1)&&world.EquipTool(a[0].Id,"axe"),"fixture actor really owns and equips axe");
        var view=new PixelWorld{World=world,ReducedMotion=true,Animate=false,SelectedEgg=egg,TranslationEnabled=true,Selected=a[1].Id};
        if(capture){_hub.Visible=false;GetWindow().ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;}
        AddChild(view);_camera.Position=PixelWorld.ToScreen(new(800,520));_camera.ResetSmoothing();
        view.SetProcess(false);if(candidate)view.ConfigureHd2dPreview("actor-state-fixture",true);view._Process(0);
        string digest()=>Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(world))));
        string before=digest();
        Check(view.PreviewContentUnsupported()==null,"mixed forty admitted without hiding eggs, deceased, or juvenile");
        Check(view.TryActorFrame(a[0],out var eq)&&eq.Tool=="axe","equipped tool follows original actor");
        Check(view.TryActorFrame(a[1],out var juvenile)&&juvenile.LifeScale==.78f&&juvenile.Selected,"selected juvenile has original scaled silhouette");
        Check(view.TryActorFrame(a[2],out var flat)&&flat.Dead&&flat.Crushed&&flat.Size.Y==7&&flat.BodyArt.EndsWith(":2:dead"),"crushed corpse keeps flat dimensions and dead art");
        Check(view.TryActorFrame(a[3],out var fallen)&&fallen.Dead&&!fallen.Crushed&&fallen.Size.Y==12,"other corpse keeps distinct dimensions");
        Check(view.TryActorFrame(a[4],out var injured)&&injured.Bleeding,"actual injury propagates");
        Check(Enumerable.Range(0,8).All(k=>view.TryActorFrame(a[8+k],out var facing)&&facing.Direction==k&&facing.BodyArt.Split(':')[1]==k.ToString(System.Globalization.CultureInfo.InvariantCulture)),"eight authoritative ground headings select distinct camera-relative art");
        var session=world.Conversations.Single();Check(session.Participants.SequenceEqual(groupIds)&&session.NextSpeakerId==groupIds[2],"three-person conversation and real next speaker survive normal snapshot restoration");
        Check(view.VisibleDialogueBubbles==1&&session.Lines.Single().SpeakerId==groupIds[0]&&session.Lines.Single().RecipientId==groupIds[1],"one delivered group line is present in the existing dialogue presenter");
        Check(view.HitEgg(PixelWorld.ToScreen(new(spot.X,spot.Y))-new Vector2(0,14))==egg,"egg care target remains existing selectable entity");
        // Headless uses real native nodes, textures and lifecycle, but not pixels. Native mode uses the public toggle.
        Hd2dWorldScene? detached=null;
        if(!capture&&!view.Hd2dActive){detached=new(view,"actor-state-fixture");detached.Initialize();detached.Sync(world);}
        else if(capture){view.ConfigureHd2dPreview("actor-state-fixture",true);view._Process(0);Check(view.Hd2dActive,"Forward+ main-game alternate engaged");}
        var scene=detached??view.Hd2dScene!;
        object? actualRig=null;
        if(candidate){
            Check(scene.RigActorCount==40 && scene.ActorFallbackCount==0,"candidate has forty genuine opaque mesh rigs and zero sprite substitutes");
            Check(scene.ActorPartInstanceCount>=40*6 && scene.ActorMeshCount>0 && scene.ActorMeshCount<scene.ActorPartInstanceCount/2 &&
                  scene.ActorMaterialCount is >0 and <=8,"actual scene shares rig meshes and bounded materials");
            Check(scene.ActorAccessoryCount>0 && scene.ActorOutlineCount>0,"equipped actor and selected juvenile have depth-tested appearance");
            Check(scene.TryRigState(a[1].Id,out var js)&&js.Selected&&js.Head.Y>js.Root.Y+.035f,
                  "selected juvenile has actual head bone above its measured root");
            Check(scene.TryRigState(a[2].Id,out var cs)&&cs.Mode=="Crushed"&&
                  scene.TryRigState(a[3].Id,out var ds)&&ds.Mode=="Stabbed","crushed and stabbed corpses are disjoint real poses");
            Check(scene.TryRigState(a[4].Id,out var hurt)&&hurt.Hurt,"actual bleeding framed as hurt without changing physiology");
            Check(Enumerable.Range(8,8).Select(i=>scene.TryRigState(a[i].Id,out var h)?(int)MathF.Round(h.Yaw*100):-900).Distinct().Count()==8,
                  "eight actual mixed crowd headings resolve to eight model yaws");
            actualRig=new{actors=scene.RigActorCount,actorParts=scene.ActorPartInstanceCount,meshes=scene.ActorMeshCount,
                materials=scene.ActorMaterialCount,outlines=scene.ActorOutlineCount,icons=scene.ActorAccessoryCount,fallback=scene.ActorFallbackCount};
            ProveRigBindings(view,world,Check);
        }
        Check(scene.ActorCount==40&&scene.EggCount==1&&scene.BloodCount==1,"40 actor identities, one egg and one blood mark reconciled");
        int chunks=scene.TerrainBuilds,meshes=scene.KitCount;
        for(int i=0;i<5;i++){view._Process(.016);if(detached!=null)detached.Sync(world);}
        Check(scene.TerrainBuilds==chunks&&scene.KitCount==meshes,"stable frames do not rebuild geometry");
        Check(before==digest()&&world.Conversations.Single().NextSpeakerId==groupIds[2],"mixed view leaves complete gameplay snapshot and turn order unchanged");
        // Original source-image alpha and plane-space coordinates are CPU tests, not framebuffer proof.
        var bodyAt=PixelWorld.ToScreen(new(juvenile.Ground.X,juvenile.Ground.Y));
        var hittable=new List<Vector2>();
        for(int y=1;y<juvenile.Size.Y-1;y++)for(int x=1;x<juvenile.Size.X-1;x++)
        {
            var q=bodyAt+new Vector2(juvenile.TopLeft.X+x,juvenile.TopLeft.Y+y);
            if(scene.PickActor(q)==juvenile.Id)hittable.Add(q);
        }
        Check(hittable.Count>0,candidate?"posed juvenile triangles are pickable":"source alpha mask selects actual juvenile silhouette");
        Check(scene.PickActor(bodyAt+new Vector2(juvenile.TopLeft.X+.1f,juvenile.TopLeft.Y+.1f))!=juvenile.Id,"transparent body corner is not an actor hit");
        Check(scene.PickEgg(PixelWorld.ToScreen(new(spot.X,spot.Y))-new Vector2(0,14))==egg,"visible shell has a depth-registered care hit");
        {
            // Place actual retained tree geometry in front of the same coordinates. Tests CPU
            // triangle picking even headless; only the real Forward+ arm tests rendered output.
            bool hidden=false;
            for(int k=0;k<4&&!hidden;k++){
                var tree=new WorldProp(Guid.Parse("00000000-0000-0000-0000-000000000104"),"tree",PlotTerrain.At(juvenile.Ground+new NVector(5+10*k,5+10*k)));
                world.Props.Add(tree);view._Process(0);detached?.Sync(world);
                hidden=hittable.Any(q=>scene.PickActor(q)!=juvenile.Id);
                world.Props.Remove(tree);view._Process(0);detached?.Sync(world);
            }
            Check(hidden,"catalogue tree triangles block at least one previously pickable juvenile pixel");
            Check(hittable.All(q=>scene.PickActor(q)==juvenile.Id),"removing real occluder restores prior actor coverage");
        }
        if(capture)
        {
            // The test freezes PixelWorld._Process. Allow an actual resized window and the inherited
            // Camera2D to settle, then resample the real canvas and rebuild annotations exactly as
            // normal frames do. A screenshot from a stale independent camera is not an art proof.
            for(int settle=0;settle<3;settle++){
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                _camera.ForceUpdateScroll();view._Process(0);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            }
            if(candidate) {
                float residual=0;
                foreach(var actor in a){
                    if(!view.TryActorFrame(actor,out var frame)||!scene.TryRigState(actor.Id,out var rig))throw new InvalidOperationException("Missing displayed actor anchor.");
                    var expected=view.GetGlobalTransformWithCanvas()*(PixelWorld.ToScreen(new(frame.Ground.X,frame.Ground.Y))-new Vector2(0,frame.LiftPixels));
                    var drawn=scene.Camera.UnprojectPosition(rig.Root);
                    residual=Math.Max(residual,expected.DistanceTo(drawn));
                }
                GD.Print("FRONGLET_RIG_CANVAS_RESIDUAL logicalPixels="+residual+" viewport="+scene.InternalSize);
                Check(residual<=1.1f,"actual 3D actor roots and final speech/selection canvas register within one logical pixel");
            }
            using var image=GetViewport().GetTexture().GetImage();
            var name="mixed-forty.png";var path=Path.Combine(dir,name);
            Check(image.SavePng(path)==Error.Ok,"actual viewport captured");
            shots.Add(new{name,width=image.GetWidth(),height=image.GetHeight(),sha256=Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)))});
        }
        Check(world.LeaveConversation(groupIds[2])&&session.Participants.Count==2,"current next speaker can leave the actual conversation");
        Check(world.JoinConversation(groupIds[2],session.Id)&&session.Participants.Count==3&&session.Joining.Contains(groupIds[2]),"nearby actor legally rejoins the group and reserves a real seat");
        view._Process(.016);if(detached!=null)detached.Sync(world);
        Check(scene.ActorCount==40&&view.VisibleDialogueBubbles==1,"group membership changes do not replace actors or duplicate a delivered bubble");
        Check(view.StartPickup(a[1].Id),"juvenile can be picked up through original control");view.MovePickup(new(spot.X,spot.Y));view._Process(.09);
        Check(view.TryActorFrame(a[1],out var carried)&&carried.LiftPixels>0&&carried.BodyArt.EndsWith(":carry"),"lift, juvenile art and carry state share pose");
        if(candidate){detached?.Sync(world);Check(scene.TryRigState(a[1].Id,out var held)&&held.Mode=="Held"&&held.Root.Y>0,"actual picked and lifted juvenile moves the same rig above terrain");}
        view.DropPickup(new(spot.X,spot.Y));view._Process(.03);Check(view.TryActorFrame(a[1],out var dropped)&&dropped.BodyArt.EndsWith(":fall"),"released actor uses gravity/fall pose");
        if(candidate){detached?.Sync(world);Check(scene.TryRigState(a[1].Id,out var drop)&&drop.Mode=="Held"&&drop.Root.Y>=0,"actual release preserves the existing falling presentation until landing");}
        Check(!view.StartPickup(a[2].Id),"corpse cannot be picked up");
        var reduced=WorldSnapshots.Capture(world);
        var life2=reduced.Lifecycle!;world.RestoreLifecycle(life2 with{Eggs=[]});
        world.BloodMarks.Clear();world.Creatures.RemoveAt(a.Count-1);view._Process(0);if(detached!=null)detached.Sync(world);
        Check(scene.ActorCount==39&&scene.EggCount==0&&scene.BloodCount==0,"removed actors/eggs/marks retire without world restart");
        for(int i=a.Count;i<=PixelWorld.PreviewActorLimit;i++)a.Add(new(Guid.NewGuid(),"Fixture","ground",spot));
        Check(view.PreviewContentUnsupported()?.Contains("budget")==true,"65th actor requests whole-view fallback, never truncation");
        detached?.Dispose();view.ConfigureHd2dPreview("actor-state-fixture",false);view.Free();
        string scope=capture?"native Forward+ controlled mock, no models or performance claims":"native Godot headless node/state mechanics only; not a pixel, GPU or model test";
        File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(new{scope,seed=4317,engine=Engine.GetVersionInfo()["string"].AsString(),
            display=DisplayServer.GetName(),actualRenderer=RenderingServer.GetCurrentRenderingMethod().ToString(),fixtureSha256,checks,shots,actualRig},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("FRONGLET_ACTOR_STATE_OK checks="+checks.Count+" shots="+shots.Count+" scope="+scope);GetTree().Quit();
    }
}
