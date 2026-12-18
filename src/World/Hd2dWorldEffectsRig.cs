using Godot;
using Fronglet.Simulation;
using Fronglet.Props.Catalogue;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;

namespace Fronglet.World;

internal delegate bool Hd2dWindowRevealReader(Guid room,out float metres);
internal readonly record struct Hd2dEffectsReceipt(string Quality,int Contacts,int WindowPatches,int Shafts,int Batches,
    bool DepthEnabled,float ShadowRangeMetres,float Daylight,int InstanceWrites,bool ReducedMotion);

// A single owner's resources on top of the scene's existing sun. No state in the save or in physics.
internal sealed class Hd2dWorldEffectsRig
{
    private sealed class Batch
    {
        private readonly MultiMesh mesh=new();
        private readonly MultiMeshInstance3D node=new();
        private readonly Mesh shape;private readonly Material paint;private readonly Transform3D[] last;
        private int prev=-1;private Aabb bounds,prevBounds;private bool closed;
        internal int Count{get;private set;}
        internal int Writes{get;private set;}
        internal bool Full=>Count>=last.Length;
        internal Batch(Node3D owner,int limit,Mesh shape,Material paint,string name)
        {
            this.shape=shape;this.paint=paint;last=new Transform3D[limit];
            try{
                mesh.TransformFormat=MultiMesh.TransformFormatEnum.Transform3D;mesh.Mesh=shape;mesh.InstanceCount=limit;mesh.VisibleInstanceCount=0;
                node.Name=name;node.Multimesh=mesh;node.MaterialOverride=paint;node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;owner.AddChild(node);
            }catch{Release(false);throw;}
        }
        internal void Begin(){Count=0;Writes=0;bounds=default;}
        internal void Add(Transform3D transform,Vector3 centre,Vector3 halfBounds){
            int i=Count++;if(i>=last.Length)throw new InvalidOperationException("Effect batch exceeded its declared budget.");
            if(!last[i].Equals(transform)){last[i]=transform;mesh.SetInstanceTransform(i,transform);Writes++;}
            var a=new Aabb(centre-halfBounds,halfBounds*2);bounds=i==0?a:bounds.Merge(a);
        }
        internal void End(){
            if(Count>0&&!bounds.Equals(prevBounds)){mesh.CustomAabb=bounds;prevBounds=bounds;}
            if(Count!=prev){mesh.VisibleInstanceCount=Count;prev=Count;}
        }
        internal void Gain(float gain){((ShaderMaterial)paint).SetShaderParameter("gain",gain);}
        internal void Release(bool ownerExiting){
            if(closed)return;closed=true;
            if(!ownerExiting&&GodotObject.IsInstanceValid(node))node.Free();
            mesh.Dispose();shape.Dispose();paint.Dispose();
        }
    }

    private readonly PixelWorld? source;
    private readonly Hd2dWindowPaneReader? pane;
    private readonly Hd2dWindowRevealReader? revealDepth;
    private readonly Hd2dEffectsOptions options;
    private readonly Batch? contacts,patches,shafts;private readonly Hd2dWorldEffectsOcclusion? occlusion;
    private Godot.Environment? env;private DirectionalLight3D? light;
    private record struct Original(Color Ambient,float AmbientEnergy,bool Fog,Godot.Environment.FogModeEnum Mode,float Density,
        float Begin,float End,float Curve,Color FogColor,float FogEnergy,float Sky,float SunScatter,float HeightDensity,float Aerial,
        Color SunColor,float Energy,float Range,float Bias,float NormalBias,DirectionalLight3D.ShadowMode Split,float Fade);
    private Original original;
    private bool released;private float previousDay=-1;
    internal Hd2dEffectsReceipt Receipt{get;private set;}
    internal Hd2dWorldEffectsRig(Node3D root,PixelWorld? source,Hd2dWindowPaneReader? pane,Hd2dEffectsOptions options,
        Hd2dWindowRevealReader? revealDepth=null)
    {
        this.source=source;this.pane=pane;this.revealDepth=revealDepth;this.options=options;
        try{
            if(options.WindowLimit>0||options.ShaftLimit>0)occlusion=new(root);
            if(options.ContactLimit>0)contacts=new(root,options.ContactLimit,ContactShape(),
                new StandardMaterial3D{AlbedoColor=new Color(.14f,.18f,.17f,.24f),VertexColorUseAsAlbedo=true,
                    ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode=BaseMaterial3D.CullModeEnum.Disabled},"HD2DNextContact");
            if(options.WindowLimit>0)patches=new(root,options.WindowLimit,new PlaneMesh{Size=new(2,2)},
                MakePaint("window_receipt"),"HD2DNextWindowFloor");
            if(options.ShaftLimit>0)shafts=new(root,options.ShaftLimit,new QuadMesh{Size=new(2,2)},
                MakePaint("aperture_air.v1"),"HD2DNextWindowAir");
        }catch{Release(false);throw;}
    }
    private static ShaderMaterial MakePaint(string name){
        var s=GD.Load<Shader>("res://assets/shaders/hd2d/"+name+".gdshader")??throw new InvalidDataException("Missing HD2D light shader: "+name);
        return new ShaderMaterial{Shader=s};
    }
    private static ArrayMesh ContactShape(){
        using var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        void V(Vector3 p,float a){s.SetColor(new Color(1,1,1,a));s.SetNormal(Vector3.Up);s.AddVertex(p);}
        for(int i=0;i<8;i++){float a=i*Mathf.Tau/8,b=(i+1)*Mathf.Tau/8;
            V(Vector3.Zero,1);V(new(MathF.Cos(a),0,MathF.Sin(a)),0);V(new(MathF.Cos(b),0,MathF.Sin(b)),0);}
        return s.Commit();
    }
    private void Bind(DirectionalLight3D sun,Godot.Environment e)
    {
        if(env!=null){
            if(!ReferenceEquals(e,env)||!ReferenceEquals(sun,light))throw new InvalidOperationException("A lighting rig belongs to one preview scene.");
            return;
        }
        env=e;light=sun;
        original=new(e.AmbientLightColor,e.AmbientLightEnergy,e.FogEnabled,e.FogMode,e.FogDensity,e.FogDepthBegin,e.FogDepthEnd,
            e.FogDepthCurve,e.FogLightColor,e.FogLightEnergy,e.FogSkyAffect,e.FogSunScatter,e.FogHeightDensity,e.FogAerialPerspective,
            sun.LightColor,sun.LightEnergy,sun.DirectionalShadowMaxDistance,sun.ShadowBias,sun.ShadowNormalBias,sun.DirectionalShadowMode,sun.DirectionalShadowFadeStart);
        // Focal point stays 24m from camera, orthographic near/far fixed. No per-pan re-fit or temporal light jitter.
        sun.DirectionalShadowMode=options.Quality==Hd2dEffectQuality.Simple?DirectionalLight3D.ShadowMode.Orthogonal:DirectionalLight3D.ShadowMode.Parallel2Splits;
        sun.DirectionalShadowMaxDistance=46;sun.DirectionalShadowFadeStart=.89f;sun.ShadowBias=.08f;sun.ShadowNormalBias=1.6f;
        e.FogEnabled=options.FogCap>0;
        if(e.FogEnabled){e.FogMode=Godot.Environment.FogModeEnum.Depth;e.FogDensity=options.FogCap;e.FogDepthBegin=24.2f;e.FogDepthEnd=33;
            e.FogDepthCurve=1.6f;e.FogLightEnergy=.8f;e.FogSkyAffect=0;e.FogSunScatter=0;e.FogHeightDensity=0;e.FogAerialPerspective=0;}
    }
    private static readonly Color NightFill=new("#aab8d5"),DayFill=new("#bdc6c1"),NightSun=new("#b2c6e7"),
        DaySun=new("#ffe4be"),LowSun=new("#efb995"),NightAir=new("#627888"),DayAir=new("#a6bcb5");
    private static N3 N(Vector3 v)=>new(v.X,v.Y,v.Z);
    private static Vector3 G(N3 v)=>new(v.X,v.Y,v.Z);
    private static bool OnScreen(Camera3D camera,Vector3 p,float metreMargin){
        if(!camera.IsInsideTree())return true;
        if(camera.IsPositionBehind(p))return false;
        // Room/actor probes close to a frame edge should not disappear while the mesh spans the edge.
        var rect=camera.GetViewport().GetVisibleRect();float span=camera.KeepAspect==Camera3D.KeepAspectEnum.Height?rect.Size.Y:rect.Size.X;
        return rect.Grow(Math.Max(2,span*metreMargin/Math.Max(.01f,camera.Size))).HasPoint(camera.UnprojectPosition(p));
    }
    internal void Sync(Camera3D camera,DirectionalLight3D sun,Godot.Environment environment,SimulationWorld world,bool reducedMotion)
    {
        ObjectDisposedException.ThrowIf(released,this);Bind(sun,environment);
        bool solar = source?.LandscapeSunEnabled == true;
        var sample = solar ? source!.SolarFor(world) : default;
        float day = solar ? sample.BeamShare : Hd2dWorldEffectsMath.SoftDay(world.DayPhase);
        if(!solar)
        {
            sun.LightEnergy=.22f+.93f*day;sun.LightColor=NightSun.Lerp(DaySun,day).Lerp(LowSun,.36f*(4*day*(1-day)));
            environment.AmbientLightEnergy=.40f+.16f*day;environment.AmbientLightColor=NightFill.Lerp(DayFill,day);
        }
        if(environment.FogEnabled)environment.FogLightColor=solar ? PixelWorld.SolarFog(sample) : NightAir.Lerp(DayAir,day);
        if(day!=previousDay){patches?.Gain(.16f*day);shafts?.Gain(.12f*day);previousDay=day;}
        contacts?.Begin();patches?.Begin();shafts?.Begin();
        if(contacts!=null)foreach(var f in world.Creatures){
            if(contacts.Full)break;
            if(f.IsDead||f.Action=="sleep"||f.Held)continue;
            N2 p=f.Position;float scale=1;
            if(source!=null){
                if(!source.TryActorFrame(f,out var frame)||MathF.Abs(frame.LiftPixels)>.5f)continue;
                p=frame.Ground;scale=frame.LifeScale;
            }
            if(!world.Terrain.CanWalk(p))continue;
            // Put a short contact under grounded feet only. Do not float a spot on a bed or a held actor.
            float y=.0009f;
            foreach(var b in world.Buildings){
                float x=b.Position.X-10,z=b.Position.Y-10;
                if(p.X>=x&&p.Y>=z&&p.X<x+20*b.WidthPlots&&p.Y<z+20*b.HeightPlots){y=.0029f;break;}
            }
            var at=new Vector3(p.X*.01f,y,p.Y*.01f);
            if(!OnScreen(camera,at,.09f))continue;
            var radius=new Vector3(.055f*scale,.001f,.036f*scale);
            contacts.Add(new(Basis.Identity.Scaled(new(radius.X,1,radius.Z)),at),at,radius);
        }
        if((patches!=null||shafts!=null)&&day>.06f&&sun.ShadowEnabled&&pane!=null&&revealDepth!=null&&world.Buildings.Count<=128){
            var towardSun=sun.GlobalBasis.Z.Normalized();var ray=N(-towardSun);occlusion!.Refresh();
            foreach(var b in world.Buildings){
                if((patches?.Full??true)&&(shafts?.Full??true))break;
                var origin=Registry.BuildingOrigin(b.Position);var low=new N2(origin.X,origin.Z);
                if(!OnScreen(camera,new(origin.X+.30f,.13f,origin.Z+.30f),.55f)||!revealDepth(b.Id,out float depth))continue;
                for(int face=0;face<4;face++)for(int slot=0;slot<2;slot++){
                    if((patches?.Full??true)&&(shafts?.Full??true))break;
                    if(!pane(b.Id,face,slot,out var c,out var n,out var half)||
                        !Hd2dWorldEffectsMath.Project(N(c),N(n),new(half.X,half.Y),depth,ray,.0029f,low,low+new N2(.60f,.60f),out var b0))continue;
                    if(!occlusion.Clear(b.Id,face,slot,b0,towardSun))continue;
                    var start=G(b0.Start);var end=G(b0.End);var across=G(b0.Across);var spread=G(b0.Spread);
                    if(patches!=null&&!patches.Full){
                        if(across.Cross(spread).Y>0)spread=-spread;
                        patches.Add(new(new Basis(across,Vector3.Up,spread),end),end,across.Abs()+spread.Abs()+new Vector3(0,.002f,0));
                    }
                    if(shafts!=null&&!shafts.Full){
                        // One non-billboard slice of the real transmitted prism. Both ends are inset.
                        // Floor (UV.y==1) fades out before it intersects the receiving surface.
                        var tip=start.Lerp(end,.04f);var toe=start.Lerp(end,.94f);var up=(tip-toe)*.5f;
                        var right=across*.9f;var centre=(tip+toe)*.5f;
                        shafts.Add(new(new Basis(right,up,right.Cross(up).Normalized()),centre),centre,up.Abs()+right.Abs()+new Vector3(.001f,.001f,.001f));
                    }
                }
            }
        }
        contacts?.End();patches?.End();shafts?.End();
        Receipt=new(options.Label,contacts?.Count??0,patches?.Count??0,shafts?.Count??0,
            (contacts==null?0:1)+(patches==null?0:1)+(shafts==null?0:1),environment.FogEnabled,sun.DirectionalShadowMaxDistance,day,
            (contacts?.Writes??0)+(patches?.Writes??0)+(shafts?.Writes??0),reducedMotion);
    }
    internal void Release(bool ownerExiting)
    {
        if(released)return;released=true;
        if(!ownerExiting&&GodotObject.IsInstanceValid(env)&&GodotObject.IsInstanceValid(light)){
            var e=env!;var s=light!;var a=original;
            e.FogEnabled=a.Fog;e.FogMode=a.Mode;e.FogDensity=a.Density;e.FogDepthBegin=a.Begin;e.FogDepthEnd=a.End;
            e.FogDepthCurve=a.Curve;e.FogLightColor=a.FogColor;e.FogLightEnergy=a.FogEnergy;e.FogSkyAffect=a.Sky;
            e.FogSunScatter=a.SunScatter;e.FogHeightDensity=a.HeightDensity;e.FogAerialPerspective=a.Aerial;
            e.AmbientLightEnergy=a.AmbientEnergy;e.AmbientLightColor=a.Ambient;
            s.LightEnergy=a.Energy;s.LightColor=a.SunColor;s.DirectionalShadowMaxDistance=a.Range;s.ShadowBias=a.Bias;
            s.ShadowNormalBias=a.NormalBias;s.DirectionalShadowMode=a.Split;s.DirectionalShadowFadeStart=a.Fade;
        }
        env=null;light=null;occlusion?.Dispose();
        contacts?.Release(ownerExiting);patches?.Release(ownerExiting);shafts?.Release(ownerExiting);
        Receipt=default;
    }
}
