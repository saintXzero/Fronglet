using Godot;
using Fronglet.Simulation;
using System.Text.Json;

namespace Fronglet.World;

// Invoked only by the explicit validation scene. Never installed in the playable tree.
// Headless mode checks resource ownership/data, not shadow pixels, visual readability or FPS.
public partial class Hd2dWorldLightingProof:Node3D
{
    public override void _Ready()
    {
        if(OS.GetCmdlineUserArgs().Contains("--world-effects-proof")||OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--world-effects-render=",StringComparison.Ordinal))){RunWorldEffectsProof();return;}
        if(!OS.GetCmdlineUserArgs().Contains("--light-proof")){GetTree().Quit(2);return;}
        int checks=0;
        void Require(bool yes,string label){if(!yes)throw new InvalidOperationException(label);checks++;}
        try{
            var world=new SimulationWorld(new(){Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,ReducedMotion=true});
            var frozen=WorldSnapshots.Capture(world);var snapshot=JsonSerializer.SerializeToUtf8Bytes(frozen);
            var random=world.RandomState;
            using(var t=new Hd2dWorldTerrain(this)){
                t.Sync(world);int plain=t.VertexCount,baseBuild=t.Builds;
                Require(plain>0&&t.Count==world.Chunks.Count,"control has actual chunk meshes");
                t.SetEnhanced(true);t.Sync(world);int detailed=t.VertexCount,enhancedBuild=t.Builds;
                Require(detailed>plain&&enhancedBuild==baseBuild*2,"candidate rebuilds existing chunks once");
                for(int i=0;i<60;i++){t.SetEnhanced(true);t.Sync(world);}
                Require(t.VertexCount==detailed&&t.Builds==enhancedBuild,"60 static frames did not rebuild geometry");
                t.SetEnhanced(false);t.Sync(world);Require(t.VertexCount==plain,"control tessellation restored");
                GD.Print($"FRONGLET_LIGHT_MESH_CONTROL vertices={plain} candidate={detailed} chunks={t.Count} static_frames=60");
                Require(snapshot.SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(world)))&&random==world.RandomState,
                    "static terrain presentation preserves snapshot and RNG");
                if(world.Expand(true)!=null){
                    int before=t.Builds;t.SetEnhanced(false);t.Sync(world);
                    Require(t.Count==world.Chunks.Count&&t.Builds>before&&t.Builds-before<t.Count,"expansion dirties only affected chunks");
                }
            }
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=15,Current=true};
            var sun=new DirectionalLight3D();AddChild(camera);AddChild(sun);
            var target=Hd2dWorldCamera.Physical(world.Creatures[0].Position);
            camera.Transform=new Transform3D(Hd2dWorldCamera.CameraBasis,target+Hd2dWorldCamera.Back*12f);
            sun.LookAt(sun.Position+new Vector3(1,-.42f,.12f),Vector3.Up);
            using var ambient=new Godot.Environment();var originalAmbient=ambient.AmbientLightColor;int oldCount=GetChildCount();
            var rig=new Hd2dWorldLighting(this);
            try{
                rig.Sync(camera,sun,ambient,world,true);
                Require(GetChildCount()==oldCount+2&&rig.Contacts>0&&rig.Contacts<=2,"actual shared batches have visible feet");
                Require(rig.WindowPatches==0,"absent aperture data emits no sunlight");
                float initial=sun.LightEnergy;int contacts=rig.Contacts;
                for(int i=0;i<60;i++)rig.Sync(camera,sun,ambient,world,i%2==0);
                Require(rig.Contacts==contacts&&sun.LightEnergy==initial,"static and reduced-motion frames agree");
                Require(GetChildCount()==oldCount+2,"native cue nodes stay bounded");
            }finally{rig.Release(false);}
            Require(GetChildCount()==oldCount&&ambient.AmbientLightColor==originalAmbient,"cue nodes retired and original ambient restored");
            // Controlled opening: native batches must require the actual callback, a valid inward
            // ray and shadows. This is not a GPU assertion or evidence of 05's particular building.
            var room=new BuildingState(Guid.Parse("00000000-0000-0000-0000-000000000007"),"house",world.Creatures[0].Position);
            world.Buildings.Add(room);
            var origin=Fronglet.Props.Catalogue.Registry.BuildingOrigin(room.Position);
            bool eastInstead=false;
            bool Pane(Guid id,int face,int slot,out Vector3 c,out Vector3 outward,out Vector2 half){
                c=new(origin.X,.09f,origin.Z+.30f);outward=eastInstead?Vector3.Right:Vector3.Left;half=new(.03f,.025f);
                return id==room.Id&&face==3&&slot==0;
            }
            rig=new Hd2dWorldLighting(this,null,Pane);
            try{
                sun.ShadowEnabled=true;rig.Sync(camera,sun,ambient,world,true);
                Require(rig.WindowPatches==1,"one inward exposed synthetic pane, native batch");
                eastInstead=true;rig.Sync(camera,sun,ambient,world,true);
                Require(rig.WindowPatches==0,"no light through back of synthetic wall");
                eastInstead=false;sun.ShadowEnabled=false;rig.Sync(camera,sun,ambient,world,true);
                Require(rig.WindowPatches==0,"shadowless setup cannot fake a window cue");
                var night=WorldSnapshots.Restore(frozen with{Time=world.Settings.DayLengthSeconds*2.0/3.0});
                night.Buildings.Add(room);sun.ShadowEnabled=true;rig.Sync(camera,sun,ambient,night,true);
                Require(night.IsNight&&rig.WindowPatches==0&&sun.LightEnergy<.2f,"real clock midnight suppresses daylight");
                rig.Sync(camera,sun,ambient,world,true);
                Require(rig.WindowPatches==1&&sun.LightEnergy>.4f,"day restores one daylight patch");
            }finally{rig.Release(false);}
            Require(GetChildCount()==oldCount,"second rig retired and original restored");
            camera.Free();sun.Free();
            GD.Print($"FRONGLET_LIGHT_STRUCTURAL_OK checks={checks} renderer={RenderingServer.GetCurrentRenderingMethod()} display={DisplayServer.GetName()} pixel_acceptance=not_measured");
            GetTree().Quit();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
