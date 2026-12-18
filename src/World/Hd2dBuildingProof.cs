using Godot;
using Fronglet.PropWorld;
using Fronglet.Props;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;

namespace Fronglet.World;

// Invoked by the separate proof scene only. No library, saved world, provider or owner profile.
public partial class Hd2dBuildingProof : Node3D
{
    readonly List<string> checks=[];
    readonly Dictionary<string,Texture2D> art=[];
    Hd2dWorldBuildings? rooms;
    WorldEnvironment? worldLight;
    void Check(bool yes,string msg){if(!yes)throw new InvalidDataException(msg);checks.Add(msg);}

    public override async void _Ready(){
        try{await Run();GD.Print("FRONGLET_SHELL05_NATIVE_OK assertions="+checks.Count+
             " display="+DisplayServer.GetName()+" renderer="+RenderingServer.GetCurrentRenderingMethod());GetTree().Quit();}
        catch(Exception ex){GD.PushError("FRONGLET_SHELL05_FAILED "+ex);GetTree().Quit(1);}
    }
    async Task Run(){
        string[] args=OS.GetCmdlineUserArgs();
        bool capture=args.Contains("--shell05-capture");
        if(capture&&DisplayServer.GetName()=="headless")throw new InvalidOperationException("No image capture with dummy renderer.");
        bool night=args.Contains("--shell05-night");
        bool next=args.Contains("--hd2d-world-next");
        var window=GetWindow();window.ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
        string folder="";
        if(capture){
            var arg=args.Single(a=>a.StartsWith("--shell05-size=",StringComparison.Ordinal)).Split('=')[1];
            Vector2I wanted=arg switch {"960x640"=>new(960,640),"1440x900"=>new(1440,900),_=>throw new ArgumentException("Only accepted viewports.")};
            Check(window.Size==wanted,"actual window dimensions");
            folder=ProjectSettings.GlobalizePath("res://work/hd2d-building-proof/"+(next?"v2-":"v1-")+arg+(night?"-night":"-day"));
            if(Directory.Exists(folder)&&Directory.EnumerateFileSystemEntries(folder).Any())throw new IOException("Fresh capture directory required.");
            Directory.CreateDirectory(folder);
        }
        Preset Load(string path)=>Presets.Parse(Godot.FileAccess.GetFileAsString("res://assets/props/presets/"+path)).Value!;
        var lib=Library.Open(Godot.FileAccess.GetFileAsString("res://art-src/prop-kits/matte.v2.json"),Load("trees/small-deciduous.v1.json"),
              Load("stones/fieldstone.v1.json"),Load("bushes/leafy.v1.json"));
        var model=new SimulationWorld(new WorldSettings{Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=4,PopulationCap=40});
        Check(lib.Ok,"original complete catalogue");
        var roomRoot=new Node3D{Name="ProofRooms"};if(next)roomRoot.SetMeta("fronglet_hd2d_world_next",true);AddChild(roomRoot);
        string accent="original";
        rooms=new Hd2dWorldBuildings(roomRoot,new WorldBridge(lib.Value!),id=>accent);
        var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Current=true,Near=.05f,Far=65};
        AddChild(camera);
        var sun=new DirectionalLight3D{LightEnergy=night?.22f:1.15f,LightColor=night?new("#b5c8ef"):new("#ffe4b2"),ShadowEnabled=true};AddChild(sun);
        sun.LookAt(sun.Position+new Vector3(1,-.42f,.12f),Vector3.Up);
        worldLight=new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=new("#314d3d"),AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new("#b8c5c6"),AmbientLightEnergy=night?.30f:.55f}};AddChild(worldLight);
        var kinds=new[]{"house","town_hall","workshop","restaurant"};
        for(int i=0;i<4;i++)model.Buildings.Add(new BuildingState(new Guid(i+1,0,0,new byte[8]),kinds[i],new N2((i%2)*86,(i/2)*86)));
        var hall=model.Buildings[1];for(int i=0;i<3;i++)Check(model.AssignHouse(hall.Id,model.Creatures[i].Id),"real hall assignment");
        Check(!model.AssignHouse(hall.Id,model.Creatures[3].Id),"fourth hall bed denied by simulation");
        Check(model.AssignHouse(model.Buildings[0].Id,model.Creatures[3].Id),"house assignment remains separate");
        N2 centre=new(63,63);
        void Point(float degrees,float zoom,N2 focus){
            float a=degrees*Mathf.Pi/180,pitch=Hd2dWorldCamera.Pitch;
            var back=new Vector3(Mathf.Cos(a)*Mathf.Cos(pitch),Mathf.Sin(pitch),Mathf.Sin(a)*Mathf.Cos(pitch));
            camera.Transform=new(Basis.LookingAt(-back,Vector3.Up),Hd2dWorldCamera.Physical(focus)+back*24);
            camera.Size=Math.Max(2,window.Size.Y)/(zoom*Hd2dWorldCamera.PixelsPerMetre);
        }
        string Snapshot()=>System.Text.Json.JsonSerializer.Serialize(WorldSnapshots.Capture(model));
        string before=Snapshot();
        Point(45,1.45f,centre);rooms.Sync(model,camera,1.45f,true,.05);
        Check(rooms.Count==4&&roomRoot.GetChildCount()==4,"all actual kinds in scene");
        Check(rooms.CandidateActive==next && rooms.GeometryRevision==(next?Fronglet.Props.BuildingShells.ShellV2.Revision:Fronglet.Props.BuildingShells.ShellV1.Revision),"actual room revision not inferred from renderer");
        Check(rooms.ShadowCasterCount==24 && rooms.VisiblePartCount>20,"each room has six permanent physical occluders and distinct furnishings");
        Check(rooms.TryWindowRevealDepth(hall.Id,out var reveal)&&Mathf.IsEqualApprox(reveal,next?.03f:.02f),"actual physical aperture depth");
        Check(!rooms.TryWindowRevealDepth(Guid.Empty,out _),"missing room does not invent an aperture");
        if(next){
            var kit=roomRoot.GetChildren().OfType<Node3D>().ToArray();
            var roofMeshes=kit.Select(n=>n.GetNode<MeshInstance3D>("roof_left").Mesh).ToArray();
            Check(roofMeshes.Select(m=>m.GetAabb().End.Y).Distinct().Count()>=3,"built roof pitches/caps make distinct skyline heights");
            Check(rooms.InteriorRevision==Fronglet.Props.RoomsV2.WorkedRoom.Revision,"worked interior active");
            var mattress=kit[0].GetNode<MeshInstance3D>("slot-0-bed");
            var hearth=kit[3].GetNode<MeshInstance3D>("slot-0-stove");
            Check(mattress.Mesh!=hearth.Mesh && hearth.Mesh.GetSurfaceCount()==1,"physical stove and bed use separate low-material meshes");
        }
        Node3D hallNode=roomRoot.GetChild<Node3D>(1);
        Check(roomRoot.GetChildren().OfType<Node3D>().Select((n,i)=>next?n.GetMeta("fronglet_physical_light_root","").AsString()==model.Buildings[i].Id.ToString("N"):!n.HasMeta("fronglet_physical_light_root")).All(ok=>ok),"only candidate exposes a bounded physical-light query root for each room");
        Check(hallNode.GetChildren().OfType<MeshInstance3D>().Count(n=>n.Name.ToString().EndsWith("-bed"))==3,"three independent bed instances");
        var roof=hallNode.GetNode<MeshInstance3D>("roof_left");
        var proxy=hallNode.GetNode<MeshInstance3D>("roof_left_shadow");
        Check(!roof.Visible&&proxy.Visible&&proxy.CastShadow==GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,"cutaway does not remove physical roof shadow");
        var physical=proxy.Transform;
        Check(rooms.TryWindowPane(hall.Id,Fronglet.Props.BuildingShells.ShellFace.West,0,out var aperture,out var outward,out var halfSize)
            &&outward==Vector3.Left&&halfSize.X>0,"physical west pane valid, camera cut independent");
        Check(rooms.TryWindowPane(hall.Id,Fronglet.Props.BuildingShells.ShellFace.West,1,out var pane2,out _,out _)
            &&pane2.Z-aperture.Z>2*halfSize.X,"pair of apertures excludes central mullion");
        Check(!rooms.TryWindowPane(hall.Id,Fronglet.Props.BuildingShells.ShellFace.South,0,out _,out _,out _),"door not counted as window");
        int meshCount=rooms.MeshCount,generations=rooms.GeneratedRoomStates;
        for(int i=0;i<20;i++)rooms.Sync(model,camera,1.45f,false,.03);
        Check(rooms.MeshCount==meshCount&&rooms.GeneratedRoomStates==generations,"no steady-frame mesh rebuild or kit resolution");
        Check(before==Snapshot(),"reconciliation preserves complete fixture snapshot and RNG");
        var mark=hallNode.GetNode<MeshInstance3D>("door-mark");var markMesh=mark.Mesh;
        accent="indigo";rooms.Sync(model,camera,1.45f,true,.03);
        Check(mark.MaterialOverride is StandardMaterial3D && mark.Mesh==markMesh && rooms.MeshCount==meshCount,"selected indigo changes only material");
        accent="invalid";rooms.Sync(model,camera,1.45f,true,.03);Check(mark.MaterialOverride==null,"unknown accent is original, not loaded");
        hall.Stock["mushroom"]=1;
        rooms.Sync(model,camera,1.45f,false,.03);
        Check(rooms.GeneratedRoomStates==generations+1,"only room with changed stock reconciled");

        // Fixture uses the real original sprite textures and depth material, not overlay artwork.
        foreach(var kv in PixelArt.Create())art.Add(kv.Key,kv.Value);
        var actors=new List<(Sprite3D Node,N2 P,float Rise,bool Sleep,int Index)>();
        for(int i=0;i<4;i++){
            N2 p;float rise;bool sleep=i<3;
            if(sleep){Check(rooms.TrySleepAnchor(hall.Id,model.Creatures[i].Id,out p,out rise),"assigned bed "+i);}
            else {p=hall.Position+new N2(23,14);rise=0;}
            var s=Hd2dWorldBillboards.MakeSprite();AddChild(s);actors.Add((s,p,rise,sleep,i));
        }
        Check(actors.Select(a=>a.P).Distinct().Count()==4 && !rooms.TrySleepAnchor(hall.Id,model.Creatures[3].Id,out _,out _),"standing not snapped to free bed");
        void Pose(){
            foreach(var a in actors){
                var sz=a.Sleep?new N2(24,17):new N2(23,26);
                // Current production camera doesn't rotate. For this isolated rotating-room proof
                // the visual quad uses the explicitly selected proof camera's orientation.
                a.Node.Texture=art[(a.Index%2==0?"ground":"sun")+":2:"+(a.Sleep?"sleep":"0")];
                var image=a.Node.Texture.GetSize();var basis=camera.GlobalBasis;
                var p=Hd2dWorldCamera.Physical(a.P,a.Rise)+basis.Y*(sz.Y*.5f/Hd2dWorldCamera.PixelsPerMetre);
                a.Node.Transform=new(new Basis(basis.X*sz.X/image.X,basis.Y*sz.Y/image.Y,basis.Z),p);
                a.Node.Visible=true;
            }
        }
        async Task Shot(string label){
            Pose();if(!capture)return;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            Check(image.GetSize()==window.Size && image.GetSize().X>100,"captured native dimensions");
            Check(image.SavePng(Path.Combine(folder,label+".png"))==Error.Ok,"stored real native "+label);
        }
        Check(rooms.TrySleepAnchor(hall.Id,model.Creatures[1].Id,out var bedGround,out var bedRise),"bed ray anchor");
        var overBed=Hd2dWorldCamera.Physical(bedGround,bedRise)+Vector3.Up*.15f;
        float bedDistance=.175f;rooms.TraceBuildingOcclusion(overBed,Vector3.Down,ref bedDistance);
        Check(bedDistance<.175f&&bedDistance>.13f,"actual real mattress triangles hit when roof cut");
        await Shot("four-rooms-normal-occupied");
        Point(45,3.25f,hall.Center);rooms.Sync(model,camera,3.25f,true,.03);await Shot("hall-inspect-three-sleep-one-standing");
        Point(225,3.25f,hall.Center);rooms.Sync(model,camera,3.25f,false,.025);
        Check(hallNode.GetNode<MeshInstance3D>("wall_North").Scale.Y is >0 and <1,"near/far transition uses partial geometry, not alpha order");
        await Shot("rotating-hall-transition");
        rooms.Sync(model,camera,3.25f,true,.03);
        Check(!hallNode.GetNode<MeshInstance3D>("wall_North").Visible&&hallNode.GetNode<MeshInstance3D>("wall_South").Visible,"near vs far wall reverses");
        await Shot("opposite-cutaway");
        Point(45,.85f,centre);rooms.Sync(model,camera,.85f,true,.03);
        Check(roof.Visible&&proxy.Transform==physical,"complete shell restored, physical light unchanged");await Shot("far-closed");
        Check(rooms.TryWindowPane(hall.Id,Fronglet.Props.BuildingShells.ShellFace.West,0,out var farPane,out _,out _)&&farPane==aperture,"far shell retains physical aperture");
        var roomOrigin=Hd2dBuildingMeshes.V(Registry.BuildingOrigin(hall.Position))+Vector3.Up*Hd2dWorldBuildings.FloorClearance;
        void SouthRay(float along,bool wall){
            float nearest=.10f;rooms.TraceBuildingOcclusion(roomOrigin+new Vector3(along,.12f,.65f),Vector3.Forward,ref nearest);
            Check(wall?nearest is >.045f and <.060f:nearest==.10f,wall?"short ray hits solid facade":"short ray passes actual open door");
        }
        SouthRay(.30f,false);SouthRay(next?.16f:.22f,true);
        if(next){
            foreach(float x in new[]{.198f,.40f}){
                float gap=.09f;rooms.TraceBuildingOcclusion(roomOrigin+new Vector3(x,.247f,.64f),Vector3.Forward,ref gap);
                Check(gap==.09f,"full-sized 3D actor envelope clears both top door corners");
            }
            float lintel=.09f;rooms.TraceBuildingOcclusion(roomOrigin+new Vector3(.3f,.271f,.64f),Vector3.Forward,ref lintel);
            Check(lintel<.09f,"opaque cross beam still occludes above door");
            var mull=(aperture+pane2)*.5f;
            float block=.09f;rooms.TraceBuildingOcclusion(mull+outward*.04f,-outward,ref block);
            Check(block is >.0401f and <.065f,"physical mullion is actually recessed within window reveal");
        }
        float paneDistance=.09f;rooms.TraceBuildingOcclusion(aperture+outward*.05f,-outward,ref paneDistance);
        Check(paneDistance==.09f,"short ray passes actual open window");
        float roofDistance=.5f;rooms.TraceBuildingOcclusion(roomOrigin+new Vector3(.31f,.53f,.31f),Vector3.Down,ref roofDistance);
        Check(next?roofDistance is >.03f and <.15f:roofDistance is >.15f and <.25f,"same triangle picker hits restored pitched roof");
        model.Buildings.Remove(hall);rooms.Sync(model,camera,.85f,true,.03);
        Check(rooms.Count==3&&!rooms.TrySleepAnchor(hall.Id,model.Creatures[0].Id,out _,out _),"missing room and anchors retire");
        rooms.Dispose();Check(roomRoot.GetChildCount()==0,"disposal releases room nodes");
        if(capture)File.WriteAllText(Path.Combine(folder,"receipt.json"),System.Text.Json.JsonSerializer.Serialize(new{mode="controlled room fixture (sprite occupancy markers, not actor-rig proof)",actualRoomRevision=rooms.GeometryRevision,seed=4317,night,viewport=$"{window.Size.X}x{window.Size.Y}",renderer=RenderingServer.GetCurrentRenderingMethod().ToString(),checks},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }
    public override void _ExitTree(){rooms?.Dispose();foreach(var tex in art.Values.Distinct())tex.Dispose();art.Clear();}
}
