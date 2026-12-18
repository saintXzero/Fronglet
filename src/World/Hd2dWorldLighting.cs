using Godot;
using Fronglet.Simulation;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;

namespace Fronglet.World;

// Unit 05 provides *real open panes*, in world metres. Face numbers: N=0, E=1, S=2, W=3.
// Missing room/pane means no cue. There is deliberately no synthetic opening fallback.
internal delegate bool Hd2dWindowPaneReader(Guid room,int face,int pane,out Vector3 centre,out Vector3 outward,out Vector2 halfSize);
internal sealed class Hd2dWorldLighting
{
    private readonly PixelWorld? source;
    private readonly Hd2dWindowPaneReader? pane;
    private readonly MultiMesh feet=new(), windows=new();
    private readonly MultiMeshInstance3D feetNode=new(),windowNode=new();
    private readonly ArrayMesh disk;
    private readonly PlaneMesh quad=new(){Size=new(2,2)};
    private readonly StandardMaterial3D footPaint=new(){AlbedoColor=new Color(.18f,.22f,.13f,.26f),
        VertexColorUseAsAlbedo=true,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,CullMode=BaseMaterial3D.CullModeEnum.Disabled};
    private readonly ShaderMaterial glow=new();
    private Godot.Environment? activeEnvironment;
    private Color originalAmbient;
    private Aabb feetBounds,windowBounds;
    private static Aabb Extend(Aabb bounds,int previous,Vector3 centre,Vector3 radius){
        var box=new Aabb(centre-radius,radius*2);
        return previous==0?box:bounds.Merge(box);
    }
    private bool released;
    internal int Contacts=>released?0:feet.VisibleInstanceCount;
    internal int WindowPatches=>released?0:windows.VisibleInstanceCount;

    internal Hd2dWorldLighting(Node3D root,PixelWorld? source=null,Hd2dWindowPaneReader? pane=null)
    {
        this.source=source;this.pane=pane;disk=ContactDisk();
        try{
            glow.Shader=GD.Load<Shader>("res://assets/shaders/hd2d/window_receipt.gdshader")
                ??throw new InvalidDataException("Missing opt-in window cue shader.");
            Mount(root,feetNode,feet,disk,footPaint,Hd2dWorldLightingRules.ContactCapacity,true);
            Mount(root,windowNode,windows,quad,glow,Hd2dWorldLightingRules.WindowCapacity,false);
            if(source!=null && OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--hd2d-world-proof=",StringComparison.Ordinal)))
                GD.Print("FRONGLET_LIGHT_NEXT_MOUNT");
        }catch{Release(false);throw;}
    }
    private static void Mount(Node3D root,MultiMeshInstance3D node,MultiMesh batch,Mesh mesh,Material mat,int size,bool colors)
    {
        batch.TransformFormat=MultiMesh.TransformFormatEnum.Transform3D;batch.UseColors=colors;batch.Mesh=mesh;
        batch.InstanceCount=size;batch.VisibleInstanceCount=0;node.Multimesh=batch;node.MaterialOverride=mat;
        node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;root.AddChild(node);
    }
    private static ArrayMesh ContactDisk()
    {
        // An octagonal ground contact, not a directional silhouette. Vertex alpha falls to zero at the rim.
        using var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        void V(Vector3 v,float a){s.SetColor(new Color(1,1,1,a));s.SetNormal(Vector3.Up);s.AddVertex(v);}
        for(int i=0;i<8;i++){
            float a=i*Mathf.Tau/8,b=(i+1)*Mathf.Tau/8;
            V(Vector3.Zero,1);V(new(MathF.Cos(a),0,MathF.Sin(a)),0);V(new(MathF.Cos(b),0,MathF.Sin(b)),0);
        }
        return s.Commit();
    }
    private static Vector3 G(N3 v)=>new(v.X,v.Y,v.Z);
    private static N3 N(Vector3 v)=>new(v.X,v.Y,v.Z);
    internal void Sync(Camera3D camera,DirectionalLight3D sun,Godot.Environment environment,SimulationWorld world,bool reducedMotion)
    {
        ObjectDisposedException.ThrowIf(released,this);
        if(!ReferenceEquals(activeEnvironment,environment)){
            if(GodotObject.IsInstanceValid(activeEnvironment))activeEnvironment!.AmbientLightColor=originalAmbient;
            activeEnvironment=environment;originalAmbient=environment.AmbientLightColor;
        }
        bool solar = source?.LandscapeSunEnabled == true;
        float day = solar ? source!.SolarFor(world).BeamShare : Hd2dWorldLightingRules.Daylight(world.DayPhase);
        if(!solar)
        {
            // Fixed-direction control: preserve the prior lighting and reduced-motion behavior.
            sun.LightEnergy=.19f+.97f*day;sun.LightColor=new Color("#b5c8e3").Lerp(new Color("#ffe4bd"),day);
            environment.AmbientLightEnergy=.34f+.19f*day;
            environment.AmbientLightColor=new Color("#a3adc7").Lerp(new Color("#b8c2c3"),day);
        }
        Aabb nextFeet=default,nextWindows=default;
        int n=0;foreach(var f in world.Creatures){
            if(n>=Hd2dWorldLightingRules.ContactCapacity)break;
            if(f.IsDead||f.Action=="sleep"||f.Held)continue;
            N2 p=f.Position;float lift=0,scale=1;
            if(source!=null){if(!source.TryActorFrame(f,out var frame))continue;p=frame.Ground;lift=frame.LiftPixels;scale=frame.LifeScale;}
            float strength=Hd2dWorldLightingRules.ContactStrength(lift);
            if(strength<=.02f||!world.Terrain.CanWalk(p))continue;
            var at=new Vector3(p.X*.01f,.0009f,p.Y*.01f);
            if(camera.IsInsideTree()&&!camera.IsPositionInFrustum(at))continue;
            nextFeet=Extend(nextFeet,n,at,new(.087f*scale,.002f,.056f*scale));
            feet.SetInstanceTransform(n,new(Basis.Identity.Scaled(new Vector3(.087f*scale,1,.056f*scale)),at));
            feet.SetInstanceColor(n++,new Color(1,1,1,strength));
        }
        if(n!=0 && !feetBounds.Equals(nextFeet))feet.CustomAabb=feetBounds=nextFeet;
        feet.VisibleInstanceCount=n;
        int k=0;
        if(pane!=null&&day>.06f&&sun.ShadowEnabled&&world.Buildings.Count<=Hd2dWorldLightingRules.RoomQueryLimit){
            var ray=-sun.GlobalBasis.Z.Normalized();
            foreach(var room in world.Buildings){
                if(k>=Hd2dWorldLightingRules.WindowCapacity)break;
                var origin=Fronglet.Props.Catalogue.Registry.BuildingOrigin(room.Position);
                N2 low=new(origin.X,origin.Z),hi=low+new N2(.60f,.60f);
                for(int face=0;face<4;face++)for(int slot=0;slot<2;slot++){
                    if(k>=Hd2dWorldLightingRules.WindowCapacity||!pane(room.Id,face,slot,out var c,out var o,out var h))continue;
                    // Current room floor top=0 with 05's +.002m clearance. 0.8mm lifts only this
                    // receiver above it; reject out-of-footprint quadrilaterals, never invent a passage.
                    if(!Hd2dWorldLightingRules.ProjectPane(N(c),N(o),new(h.X,h.Y),N(ray),.0028f,low,hi,out var mid,out var x,out var z))continue;
                    if(camera.IsInsideTree()&&!camera.IsPositionInFrustum(G(mid)))continue;
                    // Face up even on oppositely oriented facades.
                    if(G(x).Cross(G(z)).Y>0)z=-z;
                    nextWindows=Extend(nextWindows,k,G(mid),G(x).Abs()+G(z).Abs()+new Vector3(0,.002f,0));
                    windows.SetInstanceTransform(k++,new(new Basis(G(x),Vector3.Up,G(z)),G(mid)));
                }
            }
        }
        if(k!=0&&!windowBounds.Equals(nextWindows))windows.CustomAabb=windowBounds=nextWindows;
        windows.VisibleInstanceCount=k;if(k!=0)glow.SetShaderParameter("gain",day*.20f);
    }
    internal void Release(bool ownerExiting)
    {
        if(released)return;released=true;
        if(!ownerExiting&&GodotObject.IsInstanceValid(activeEnvironment))activeEnvironment!.AmbientLightColor=originalAmbient;
        activeEnvironment=null;
        if(!ownerExiting){if(GodotObject.IsInstanceValid(feetNode))feetNode.Free();if(GodotObject.IsInstanceValid(windowNode))windowNode.Free();}
        feet.Dispose();windows.Dispose();disk.Dispose();quad.Dispose();footPaint.Dispose();glow.Dispose();
    }
}
