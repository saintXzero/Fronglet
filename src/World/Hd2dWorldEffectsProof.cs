using Godot;
using Fronglet.Simulation;
using Fronglet.Props.Catalogue;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Fronglet.World;

public partial class Hd2dWorldLightingProof
{
    // An opt-in optical test bench, NOT the six-agent actual-world acceptance or artistic proof.
    // Two physical planes of a real reveal, fixed roof, optional real shadow-casting shutter.
    private async void RunWorldEffectsProof()
    {
        try{
            var renderArg=OS.GetCmdlineUserArgs().SingleOrDefault(a=>a.StartsWith("--world-effects-render=",StringComparison.Ordinal));
            bool render=renderArg!=null;
            string root="";
            if(render){
                if(DisplayServer.GetName()=="headless"||RenderingServer.GetCurrentRenderingMethod()!="forward_plus")throw new InvalidOperationException("Pixel proof requires an actual Forward+ display.");
                string label=renderArg!["--world-effects-render=".Length..];
                if(label.Length is <1 or >48||label.Any(c=>!(char.IsAsciiLetterOrDigit(c)||c=='-')))throw new InvalidDataException("Unsafe proof label.");
                root=ProjectSettings.GlobalizePath("res://work/hd2d-effects/"+label);
                if(Directory.Exists(root))throw new IOException("Preserve the existing proof folder; use a fresh label.");
                Directory.CreateDirectory(root);
                GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
            }
            int checks=0;
            void Need(bool b,string msg){if(!b)throw new InvalidOperationException(msg);checks++;}
            var initial=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,ReducedMotion=true});
            var origin0=initial.Creatures[0].Position;var room=new BuildingState(Guid.Parse("00000000-0000-0000-0000-000000000075"),"house",origin0);initial.Buildings.Add(room);
            var baseline=WorldSnapshots.Capture(initial);
            SimulationWorld Clock(double phase){double fraction=(phase-1.0/3+1)%1;return WorldSnapshots.Restore(baseline with{Time=fraction*initial.Settings.DayLengthSeconds});}
            var noon=Clock(.5);var dawn=Clock(.28);var night=Clock(0);
            var baseHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(noon))));
            var centre3=Registry.BuildingOrigin(origin0);var origin=new Vector3(centre3.X,0,centre3.Z);
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=1.5f,Current=true};
            var sun=new DirectionalLight3D{ShadowEnabled=true};var env=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
                BackgroundColor=new("#29373e"),AmbientLightSource=Godot.Environment.AmbientSource.Color,
                AmbientLightColor=new("#aab7bf"),AmbientLightEnergy=.53f,FogEnabled=false};
            AddChild(new WorldEnvironment{Environment=env});AddChild(camera);AddChild(sun);
            var focus=origin+new Vector3(.3f,.095f,.30f);
            camera.Transform=new(Hd2dWorldCamera.CameraBasis,focus+Hd2dWorldCamera.Back*24);
            var ray=new Vector3(1,-.42f,.12f).Normalized();sun.LookAt(sun.Position+ray,Vector3.Up);
            var theatre=new Node3D();theatre.SetMeta(Hd2dWorldEffectsOcclusion.Marker,room.Id.ToString("N"));AddChild(theatre);
            // Boxes are deliberately lit matte in the native scene, not software-drawn or postprocessed.
            MeshInstance3D Part(Vector3 p,Vector3 size,string color,bool only=false){
                var mesh=new BoxMesh{Size=size};var mat=new StandardMaterial3D{AlbedoColor=new(color),Roughness=1};
                var piece=new MeshInstance3D{Mesh=mesh,MaterialOverride=mat,Position=origin+p,
                    CastShadow=only?GeometryInstance3D.ShadowCastingSetting.ShadowsOnly:GeometryInstance3D.ShadowCastingSetting.On};
                theatre.AddChild(piece);return piece;
            }
            Part(new(.30f,-.015f,.30f),new(2.4f,.02f,2.4f),"#748569");
            Part(new(.30f,-.003f,.30f),new(.60f,.01f,.60f),"#8c7865");
            Part(new(.30f,.139f,.010f),new(.60f,.276f,.020f),"#a99377");
            // West facade in metres: actual central cut z .22..38, y .10..20, .03 thick with a .012 mullion.
            Part(new(.015f,.05f,.30f),new(.03f,.10f,.60f),"#a79680");
            Part(new(.015f,.239f,.30f),new(.03f,.078f,.60f),"#a79680");
            Part(new(.015f,.15f,.11f),new(.03f,.10f,.22f),"#a79680");
            Part(new(.015f,.15f,.49f),new(.03f,.10f,.22f),"#a79680");
            Part(new(.015f,.15f,.30f),new(.03f,.10f,.012f),"#8c765e");
            Part(new(.30f,.286f,.30f),new(.605f,.015f,.605f),"#7e674e",true);
            var shutter=Part(new(-.018f,.15f,.30f),new(.014f,.16f,.22f),"#8c765e");
            bool open=true,depthKnown=true;shutter.Visible=false;
            bool Pane(Guid id,int face,int slot,out Vector3 c,out Vector3 n,out Vector2 h){
                c=origin+new Vector3(0,.15f,slot==0?.257f:.343f);n=Vector3.Left;h=new(.037f,.05f);
                return open&&id==room.Id&&face==3&&slot is 0 or 1;
            }
            bool Depth(Guid id,out float value){value=.03f;return depthKnown&&id==room.Id;}
            // Shader, actual 3D resources, disabled-cohort, no repeated transform uploads.
            var opt=Hd2dEffectsOptions.FromArgs(["--hd2d-light-quality=enhanced"]);
            int nodes=GetChildCount();var originalAmbient=env.AmbientLightColor;float oldRange=sun.DirectionalShadowMaxDistance;
            var rig=new Hd2dWorldEffectsRig(this,null,Pane,opt,Depth);
            try{
                rig.Sync(camera,sun,env,noon,false);var bright=rig.Receipt;
                Need(bright.Contacts>0&&bright.WindowPatches==2&&bright.Shafts==2&&bright.Batches==3&&bright.DepthEnabled&&bright.Daylight>.99f,"candidate actually emitted distinct physical panes and shafts");
                for(int i=0;i<60;i++)rig.Sync(camera,sun,env,noon,i%2==0);
                Need(rig.Receipt.InstanceWrites==0&&GetChildCount()==nodes+3,"60 frozen frames do not rewrite transforms or grow resource nodes");
                Need(rig.Receipt.WindowPatches==bright.WindowPatches&&rig.Receipt.Shafts==bright.Shafts,"reduced motion is static; no alternate geometry");
                shutter.Visible=true;rig.Sync(camera,sun,env,noon,true);Need(rig.Receipt.Shafts+rig.Receipt.WindowPatches==0,"actual opaque external box seals an otherwise open callback");
                shutter.Position+=Vector3.Back*.5f;rig.Sync(camera,sun,env,noon,false);Need(rig.Receipt.Shafts==2,"moving actual blocker reopens both optical paths");
                shutter.Position-=Vector3.Back*.5f;shutter.Visible=false;
                depthKnown=false;rig.Sync(camera,sun,env,noon,true);Need(rig.Receipt.WindowPatches+rig.Receipt.Shafts==0,"missing physical thickness forbids both effects");
                depthKnown=true;open=false;rig.Sync(camera,sun,env,noon,true);Need(rig.Receipt.Shafts+rig.Receipt.WindowPatches==0,"closed aperture has no invented light");
                open=true;sun.ShadowEnabled=false;rig.Sync(camera,sun,env,noon,true);Need(rig.Receipt.WindowPatches+rig.Receipt.Shafts==0,"shadowless setup never gets unoccluded light");
                sun.ShadowEnabled=true;rig.Sync(camera,sun,env,night,false);Need(rig.Receipt.Daylight==0&&rig.Receipt.WindowPatches+rig.Receipt.Shafts==0,"real night has no lit window effect");
                rig.Sync(camera,sun,env,dawn,true);Need(rig.Receipt.Daylight>0&&rig.Receipt.Daylight<1,"dawn uses existing world phase");
            }finally{rig.Release(false);}
            Need(GetChildCount()==nodes&&!env.FogEnabled&&sun.DirectionalShadowMaxDistance==oldRange&&env.AmbientLightColor==originalAmbient,"release cleanly restores environment and caster");
            foreach(string mode in new[]{"simple","balanced","enhanced"}){
                rig=new(this,null,Pane,Hd2dEffectsOptions.FromArgs(["--hd2d-light-quality="+mode]),Depth);
                try{rig.Sync(camera,sun,env,noon,false);
                    Need(rig.Receipt.Quality==mode&&rig.Receipt.Batches==(mode=="simple"?0:3)&&camera.Size==1.5f,"correct explicit tier without camera resolution change");
                }finally{rig.Release(false);}
            }
            if(render){
                var cases=new(string id,string quality,string disabled,bool shutter,string phase)[]{
                    ("open","enhanced","",false,"day"),("no-contact","enhanced","contact",false,"day"),("no-window","enhanced","window",false,"day"),
                    ("no-shafts","enhanced","shafts",false,"day"),("no-depth","enhanced","depth",false,"day"),("no-panes","enhanced","window,shafts",false,"day"),
                    ("shutter","enhanced","",true,"day"),("shutter-no-panes","enhanced","window,shafts",true,"day"),
                    ("simple","simple","",false,"day"),("balanced","balanced","",false,"day"),("night","enhanced","",false,"night"),("dawn","enhanced","",false,"dawn")};
                var results=new List<object>();var output=DisplayServer.WindowGetSize();
                Need(output==new Vector2I(960,640)||output==new Vector2I(1440,900),"use requested native sizes for rendered check");
                foreach(var arm in cases){
                    var flags=new List<string>{"--hd2d-light-quality="+arm.quality};if(arm.disabled.Length>0)flags.Add("--hd2d-light-disable="+arm.disabled);
                    var current=arm.phase=="day"?noon:arm.phase=="night"?night:dawn;
                    // In CLOSED-SHUTTER controls the *same* callback still reports open, specifically to test true physical occlusion.
                    open=true;shutter.Visible=arm.shutter;
                    rig=new(this,null,Pane,Hd2dEffectsOptions.FromArgs(flags),Depth);
                    try{
                        for(int i=0;i<8;i++){rig.Sync(camera,sun,env,current,true);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                        var times=new double[12];long then=Stopwatch.GetTimestamp();
                        for(int i=0;i<times.Length;i++){rig.Sync(camera,sun,env,current,true);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                            long now=Stopwatch.GetTimestamp();times[i]=(now-then)*1000.0/Stopwatch.Frequency;then=now;}
                        Array.Sort(times);
                        using var image=GetViewport().GetTexture().GetImage();
                        Need(image.GetSize()==output,"actual readback matches requested pixels");
                        image.Convert(Image.Format.Rgb8);
                        string name=arm.id+".png";string path=Path.Combine(root,name);
                        if(image.SavePng(path)!=Error.Ok)throw new IOException("Could not save proof PNG");
                        results.Add(new{id=arm.id,arm.quality,arm.disabled,arm.shutter,arm.phase,width=image.GetWidth(),height=image.GetHeight(),
                            cameraSize=camera.Size,receipt=rig.Receipt,frames=12,warmup=8,frameMsP50=times[5],frameMsP95=times[^1],
                            engineTrackedBytes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),
                            engineTextureBytes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed),
                            engineBufferBytes=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed),
                            file=name,sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant()});
                    }finally{rig.Release(false);}
                }
                var summary=new{schema=1,scene="procedural physical window booth; not the combined game",renderer=RenderingServer.GetCurrentRenderingMethod().ToString(),
                    display=DisplayServer.GetName(),adapter=RenderingServer.GetVideoAdapterName(),worldSnapshotSha256=baseHash,
                    engineFramesAreGpuTimes=false,deviceWideVram=(long?)null,externalModelMemory=(long?)null,results};
                File.WriteAllText(Path.Combine(root,"receipt.json"),JsonSerializer.Serialize(summary,new JsonSerializerOptions{WriteIndented=true}));
            }
            Need(baseHash==Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(noon)))),"lighting never mutates frozen gameplay");
            GD.Print($"FRONGLET_WORLD_EFFECTS_PROOF_OK checks={checks} rendered={render} display={DisplayServer.GetName()}");
            GetTree().Quit();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
