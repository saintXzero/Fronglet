using Godot;
using System.Text.Json;

namespace Fronglet.Actors3D;

/// <summary>Manual, disposable kit-only scene. Actual integrated world proof is a separate acceptance lane.</summary>
public partial class FrongRigProof : Node3D
{
    private readonly List<FrongRigInstance> actors=[];
    private FrongRigBank bank=null!;
    private Camera3D cam=null!;
    private readonly List<string> checks=[];
    public override async void _Ready()
    {
        try{
            var args=OS.GetCmdlineUserArgs();
            if(!args.Contains("--frong-rig-fixture"))throw new InvalidOperationException("Explicit disposable fixture flag required.");
            string? token=args.SingleOrDefault(a=>a.StartsWith("--kit-capture="));
            if(token!=null&&(!RenderingServer.GetCurrentRenderingMethod().Equals("forward_plus")||DisplayServer.GetName()=="headless"))throw new InvalidOperationException("Rendered proof needs a non-headless Forward+ device.");
            string? dir=null;
            if(token!=null){
                string key=token["--kit-capture=".Length..];
                if(key.Length is 0 or >48||key.Any(x=>!char.IsAsciiLetterOrDigit(x)&&x!='-'))throw new InvalidDataException("Fresh simple label required.");
                dir=ProjectSettings.GlobalizePath("res://work/frong3d-kit/"+key);if(Directory.Exists(dir))throw new IOException("Preserve earlier captures.");
                Directory.CreateDirectory(dir);
            }
            GetWindow().ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
            var env=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("#485e51"),
                AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("#ddd9ca"),AmbientLightEnergy=.68f,
                ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled};
            AddChild(new WorldEnvironment{Environment=env});
            var light=new DirectionalLight3D{LightEnergy=1.0f,ShadowEnabled=true,LightColor=new("#ffedc9")};AddChild(light);
            light.LookAtFromPosition(new(-3,4,3),Vector3.Zero,Vector3.Up);
            var groundMat=new StandardMaterial3D{AlbedoColor=new("#65795f"),Roughness=1};
            AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=new(16,.016f,16),Material=groundMat},Position=new(0,-.008f,0)});
            cam=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Near=.02f,Far=20,Current=true};
            AddChild(cam);cam.LookAtFromPosition(new Vector3(0,1.48f,2.60f)+new Vector3(0,.1f,0),new(0,.1f,0),Vector3.Up);
            bank=new();var rect=GetViewport().GetVisibleRect().Size;
            void Check(bool yes,string s){if(!yes)throw new InvalidDataException(s);checks.Add(s);}
            for(int i=0;i<20;i++){
                string species=i<10?"ground":"sun";var id=Guid.Parse($"ad71c000-1111-4a2d-b004-{i+1:D12}");
                actors.Add(bank.Add(this,id,species));
            }
            var actor=actors[0]; float idleHeight,fallenHeight;
            actor.Show(new(FrongPoseMode.Idle,0,0));idleHeight=actor.LocalBounds.Size.Y;
            Check(idleHeight>.19f&&idleHeight<=.23f,"native transformed standing mesh fits specified clearance");
            Check(actor.Parts.All(p=>p.Mesh is ArrayMesh&&p.Mesh.GetSurfaceCount()==1&&p.CastShadow==GeometryInstance3D.ShadowCastingSetting.On),"all rigid parts actual opaque shadow-casting ArrayMesh");
            Check(actor.TryPick(new(.019f,.149f,.5f),Vector3.Forward,out var face)&&face.Z>.040f,"native triangle hit dark/cream face in front of cheek");
            Check(!actor.TryPick(new(.074f,.197f,.5f),Vector3.Forward,out _),"air over low ear is not picked inside overall bounds");
            actor.Show(new(FrongPoseMode.Crushed,0,0));fallenHeight=actor.LocalBounds.Size.Y;
            Check(fallenHeight<idleHeight*.25f&&!actor.TryPick(new(0,.149f,.5f),Vector3.Forward,out _),"crushed shape really flattened; old face ray misses");
            Check(actor.TryPick(new(0,.5f,0),Vector3.Down,out _),"flattened body is still a ground pick");
            int budget=bank.MeshCount;
            Check(bank.MaterialCount==1&&budget<=28,"twenty actors use <=28 mesh resources and one surface material");
            var dup=bank.Add(this,Guid.Parse("ad71c000-1111-4a2d-b004-000000000001"),"ground");
            Check(ReferenceEquals(dup.Parts[0].Mesh,actor.Parts[0].Mesh)&&dup.Variant==actor.Variant,"reload identity reuses exact cached managed mesh and variant");dup.Dispose();
            var shots=new List<object>();
            async Task Snapshot(string name){
                if(dir==null)return;
                for(int n=0;n<3;n++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var im=GetViewport().GetTexture().GetImage();
                if(im==null||im.IsEmpty()||im.GetSize()!=GetWindow().Size)throw new InvalidDataException("No correctly sized real image.");
                string f=name+"-"+im.GetWidth()+"x"+im.GetHeight()+".png";if(im.SavePng(Path.Combine(dir,f))!=Error.Ok)throw new IOException("Capture failed.");
                shots.Add(new{file=f,width=im.GetWidth(),height=im.GetHeight(),pixelsPerMetre=im.GetHeight()/cam.Size});
            }
            void Grid(bool close,int frame){
                var layouts=Enum.GetValues<FrongPoseMode>();
                cam.Size=close?1.18f:rect.Y/(120.2082f*1.45f);
                for(int i=0;i<20;i++){
                    var a=actors[i];int row=close?i/5:i/10,col=close?i%5:i%10;
                    float gapX=close?.328f:.45f,gapZ=close?.42f:.67f;
                    a.Root.Position=new((col-(close?2:4.5f))*gapX,0,(row-(close?1.5f:.5f))*gapZ);
                    var mode=close?layouts[i%10]:(col<8?FrongPoseMode.Idle:FrongPoseMode.Walk);
                    float yaw=close?((i%5)-2)*.28f:(col<8?col*MathF.PI/4f:(col-8)*.70f+.26f);
                    a.Root.Rotation=new(0,yaw,0);a.Show(new(mode,.3f+frame*MathF.PI*.5f+i*.17f,.3f+frame*.16f,false,false,false));
                }
            }
            for(int i=0;i<3;i++){Grid(false,i);await Snapshot("normal-"+i);}
            Grid(true,1);await Snapshot("pose-detail");
            Check(bank.MeshCount==budget&&bank.MaterialCount==1,"full pose, facing and phase sweeps allocate zero extra assets");
            for(int i=0;i<actors.Count;i++)actors[i].Dispose();actors.Clear();bank.Dispose();
            Check(bank.MeshCount==0&&bank.MaterialCount==0,"explicit retirement frees actors and releases scene-owned kit");
            if(dir!=null)File.WriteAllText(Path.Combine(dir,"receipt.json"),JsonSerializer.Serialize(new{revision=RigIdentity.Revision,renderer=RenderingServer.GetCurrentRenderingMethod(),display=DisplayServer.GetName(),classification="staged native asset fixture; not game world or performance proof",standingHeightM=idleHeight,crushedHeightM=fallenHeight,sharedMeshCount=budget,checks,shots},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"FRONGLET_MOSSBUD_NATIVE_OK checks={checks.Count} captured={shots.Count} stand={idleHeight:F4} crushed={fallenHeight:F4} pooledMeshes={budget}");GetTree().Quit();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
