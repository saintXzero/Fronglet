using Godot;
using Fronglet.Actors3D;
using N2=System.Numerics.Vector2;
using N3=System.Numerics.Vector3;

namespace Fronglet.World;

/// <summary>Measured state of an actual posed rig; getter is inspection-only, not a save DTO.</summary>
internal readonly record struct Hd2dActorRigState(string Mode,float Yaw,float Phase,Vector3 Root,
    Vector3 Head,Vector3 Hand,int Variant,int PartCount,bool Selected,bool BedAnchored,bool Processing,bool Hurt,Vector3 LeftHand);

/// <summary>Opt-in only. A single bank per live preview owns reusable geometry, not a mesh per actor.
/// Frames are projected from PixelWorld. No actor, input, camera, conversation or physics ownership here.</summary>
internal sealed class Hd2dWorldActor3D : IWorldActorPresenter
{
    private sealed class Entry(FrongRigInstance rig,string species)
    {
        internal readonly FrongRigInstance Rig=rig;
        internal readonly string Species=species;
        internal string? Item;
        internal Sprite3D? Accessory;
        internal List<MeshInstance3D>? Outline;
        internal ActorPresentationFrame Last;
        internal FrongPoseMode Mode;
        internal double Clock;
        internal float Yaw,Phase;
        internal bool Shown;
    }
    private readonly PixelWorld source;
    private readonly Node3D owner;
    private readonly FrongRigBank bank=new();
    private Hd2dWorldBillboards? fallback;
    private readonly Dictionary<Guid,Entry> actors=[];
    private readonly HashSet<Guid> legacy=[];
    private readonly List<Guid> retired=[];
    private readonly Dictionary<Texture2D,(int Width,int Height,byte[] Alpha)> iconPixels=[];
    private readonly Shader stroke=new();
    private readonly ShaderMaterial strokeMaterial;
    private readonly ImageTexture bag;
    private bool disposed;
    internal int MeshActors=>actors.Count;
    internal int FallbackActors=>legacy.Count;
    internal int MeshCount=>bank.MeshCount;
    internal int MaterialCount=>bank.MaterialCount+1; // selection uses one shared shader material
    internal int PartCount=>actors.Values.Sum(e=>e.Rig.Parts.Count);
    internal int OutlineCount=>actors.Values.Sum(e=>e.Outline?.Count??0);
    internal int AccessoryCount=>actors.Values.Count(e=>e.Accessory?.Visible==true);
    public int Count=>actors.Count+legacy.Count;

    internal Hd2dWorldActor3D(PixelWorld source,Node3D owner)
    {
        this.source=source;this.owner=owner;
        // Front-culled opaque hull. Keep ordinary depth testing and do not cast an extra shadow.
        // Extrude in view metres so nonuniformly posed limbs do not get disproportionately thick.
        stroke.Code="""
            shader_type spatial;
            render_mode unshaded, cull_front, shadows_disabled;
            void vertex() {
                vec4 view_vertex = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
                vec3 normal_view = normalize(MODELVIEW_NORMAL_MATRIX * NORMAL);
                view_vertex.xyz += normal_view * 0.0065;
                POSITION = PROJECTION_MATRIX * view_vertex;
            }
            void fragment() { ALBEDO = vec3(1.0, 0.84, 0.48); }
            """;
        strokeMaterial=new ShaderMaterial{Shader=stroke};
        using var img=Image.CreateEmpty(6,7,false,Image.Format.Rgba8);img.Fill(Colors.Transparent);
        for(int y=1;y<7;y++)for(int x=0;x<6;x++)
        {
            if(y==1 && x is not (2 or 3) || y==6 && x is 0 or 5)continue;
            img.SetPixel(x,y,new Color(y<=2?"#d0b481":x<=1||y==6?"#795e47":"#a38656"));
        }
        bag=ImageTexture.CreateFromImage(img);
    }

    // Prefer unquantized authoritative facing. For legacy frames, map the original projected
    // directions E, SE, S ... to the eight actual world compass headings (+X/-Z, +X ...).
    internal static float FacingYaw(in ActorPresentationFrame f)
    {
        if(f.BedAnchored && f.Action=="sleep" && !f.Held) return Mathf.Pi/2; // long axis of all four real sockets: head -X
        var v=f.Facing;
        if(!float.IsFinite(v.X)||!float.IsFinite(v.Y))throw new InvalidDataException("Non-finite model heading.");
        if(v.LengthSquared()<1e-10f)return Mathf.Wrap((3-(f.Direction&7))*Mathf.Pi/4,-Mathf.Pi,Mathf.Pi);
        return MathF.Atan2(v.X,v.Y); // +Z is model forward
    }
    private static float Turn(float previous,float target,float seconds,bool moving)
    {
        float delta=Mathf.AngleDifference(previous,target);
        // Heading and positions are independent: never animate a backwards walk while waiting
        // for a half-turn. Big reversals catch up to the forward hemisphere; smaller turns ease.
        if(moving&&Math.Abs(delta)>Mathf.Pi/3)
            previous=target-MathF.CopySign(Mathf.Pi/3,delta);
        return Mathf.LerpAngle(previous,target,1-MathF.Exp(-14*Math.Clamp(seconds,0,.15f)));
    }
    private static FrongPoseMode Mode(in ActorPresentationFrame f)
    {
        if(f.Dead)return f.Crushed?FrongPoseMode.Crushed:f.Stabbed?FrongPoseMode.Stabbed:FrongPoseMode.Dead;
        if(f.Held || f.Expression is "carry" or "fall")return FrongPoseMode.Held;
        if(f.Action=="sleep")return FrongPoseMode.Sleep;
        if(f.Action=="meditate")return FrongPoseMode.Sit;
        if(f.Moving)return FrongPoseMode.Walk;
        if(f.Speaking)return FrongPoseMode.Talk;
        if(f.Listening || f.Processing)return FrongPoseMode.Listen;
        return FrongPoseMode.Idle;
    }
    private static bool Supported(string expression)=>expression is "" or "blink" or "happy" or "fear" or "sad" or "eat" or "talk" or "sleep" or "hurt" or "carry" or "fall" or "dead";

    public void Show(in ActorPresentationFrame f,N3 legacyTint)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(f.Id==Guid.Empty||!float.IsFinite(f.LifeScale)||f.LifeScale is <=0 or >2 ||
           !float.IsFinite(f.Ground.X)||!float.IsFinite(f.Ground.Y)||!float.IsFinite(f.LiftPixels)||
           !float.IsFinite(f.WalkDistance)||f.WalkDistance<0)throw new InvalidDataException("Invalid 3D actor frame.");
        if(f.Species is not ("ground" or "sun")||!Supported(f.Expression))
        {
            // Content guard normally falls back to original BEFORE reaching an unknown species.
            // A future state with exact registered sprite art can be rendered explicitly, never
            // counted as a rig. No invented proxy for a missing sprite or a broken 3D binding.
            if(!source.HasHd2dLegacyBody(f.BodyArt))throw new InvalidDataException("No actor mesh or registered sprite: "+f.Species+"/"+f.Expression);
            if(actors.Remove(f.Id,out var prior))Free(prior,false);
            if(!legacy.Contains(f.Id)&&Count>=PixelWorld.PreviewActorLimit)throw new InvalidOperationException("Fallback actor budget exceeded.");
            fallback??=new Hd2dWorldBillboards(source,owner);legacy.Add(f.Id);fallback.Show(f,legacyTint);return;
        }
        if(legacy.Remove(f.Id))fallback!.RetireMissing(legacy);
        if(!actors.TryGetValue(f.Id,out var e))
        {
            if(Count>=PixelWorld.PreviewActorLimit)throw new InvalidOperationException("3D actor budget exceeded.");
            actors.Add(f.Id,e=new(bank.Add(owner,f.Id,f.Species),f.Species));
        }
        else if(e.Species!=f.Species)throw new InvalidDataException("A live rig's identity changed species.");
        double now=source.PreviewAmbienceClock;
        bool airborne=f.Held||f.Expression is "carry" or "fall";
        float target=airborne&&e.Shown&&f.Facing.LengthSquared()<1e-10f?e.Yaw:FacingYaw(f);
        if(f.Moving&&!airborne&&e.Shown){
            var travel=f.Ground-e.Last.Ground;float d2=travel.LengthSquared();
            if(d2 is >.00005f and <2500f){
                var forward=new N2(MathF.Sin(target),MathF.Cos(target));
                if(N2.Dot(forward,travel)<.70f*MathF.Sqrt(d2))
                    target=MathF.Atan2(travel.X,travel.Y); // interpolated feet can lead a stale stationary facing
            }
        }
        // Sleep obeys the actual registered bed axis as soon as the existing transform resolves.
        bool snap=!e.Shown || source.ReducedMotion || f.BedAnchored || f.Dead;
        e.Yaw=snap?target:Turn(e.Yaw,target,(float)Math.Max(0,now-e.Clock),f.Moving);
        e.Phase=(f.WalkDistance%14)*(Mathf.Tau/14); // 7 world units per original half-step
        var mode=Mode(f);
        var transform=new Transform3D(new Basis(Vector3.Up,e.Yaw).Scaled(Vector3.One*f.LifeScale),
            Hd2dWorldCamera.Physical(f.Ground,f.LiftPixels));
        if(e.Rig.Root.Transform!=transform)e.Rig.Root.Transform=transform;
        e.Rig.Show(new FrongRigPose(mode,e.Phase,(float)now,source.ReducedMotion,f.Expression=="blink",f.Bleeding||f.Expression=="hurt"));
        UpdateOutline(e,f.Selected);
        UpdateAccessory(e,f);
        e.Mode=mode;e.Clock=now;e.Last=f;e.Shown=true;
    }

    private void UpdateOutline(Entry e,bool selected)
    {
        if(selected==(e.Outline!=null))return;
        if(!selected){foreach(var n in e.Outline!)n.Free();e.Outline=null;return;}
        e.Outline=new(e.Rig.Parts.Count);
        foreach(var part in e.Rig.Parts){
            var shell=new MeshInstance3D{Mesh=part.Mesh,MaterialOverride=strokeMaterial,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            // Each shell follows the live bone, not the actor-body bounds or a second sprite.
            part.AddChild(shell);e.Outline.Add(shell);
        }
    }

    private void UpdateAccessory(Entry e,in ActorPresentationFrame f)
    {
        string? kind=f.Dead?null:f.Tool.Length>0?f.Tool:f.Bag?"bag":null;
        if(kind==null){if(e.Accessory?.Visible==true)e.Accessory.Visible=false;e.Item=null;return;}
        if(e.Accessory==null){e.Accessory=Hd2dWorldBillboards.MakeSprite();owner.AddChild(e.Accessory);}
        var icon=e.Accessory;
        if(e.Item!=kind){icon.Texture=kind=="bag"?bag:source.PreviewArt(kind);e.Item=kind;}
        var p=e.Rig.Anchor(kind=="bag"?"hand.l":"hand.r");
        // Only the inventory icon is a retained legacy cutout; it does not replace the creature.
        // It writes depth in the same viewport and is anchored to the pose at juvenile/adult scale.
        float px=kind=="bag"?5:9,py=kind=="bag"?6:8;
        var tex=icon.Texture.GetSize();var b=Hd2dWorldCamera.CameraBasis;
        icon.Transform=new Transform3D(new Basis(b.X*(px/tex.X*f.LifeScale),b.Y*(py/tex.Y*f.LifeScale),b.Z),
            p+b.Y*((kind=="bag"?-.012f:.012f)*f.LifeScale));
        icon.Visible=true;
    }
    private bool AccessoryHit(Entry e, Vector3 origin,Vector3 ray,out Vector3 hit)
    {
        hit=default;
        if(e.Accessory is not {Visible:true,Texture:{} texture} n)return false;
        // Card plane is parallel to canonical camera. Same nearest-pixel threshold as GPU alpha scissor.
        var normal=n.GlobalBasis.Z.Normalized();float t=normal.Dot(n.GlobalPosition-origin)/normal.Dot(ray);
        if(t<0)return false;var p=origin+t*ray;var local=n.ToLocal(p);
        if(!iconPixels.TryGetValue(texture,out var image)){
            using var img=texture.GetImage();int w=img.GetWidth(),h=img.GetHeight();var data=new byte[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)data[y*w+x]=img.GetPixel(x,y).A>.1f?(byte)1:(byte)0;
            iconPixels.Add(texture,image=(w,h,data));
        }
        int ix=(int)MathF.Floor(local.X/n.PixelSize+image.Width*.5f),iy=(int)MathF.Floor(-local.Y/n.PixelSize+image.Height*.5f);
        if(ix<0||iy<0||ix>=image.Width||iy>=image.Height||image.Alpha[iy*image.Width+ix]==0)return false;
        hit=p;return true;
    }
    public bool TryHit(Vector2 projected,out Guid id,out Vector3 physicalHit)
    {
        id=Guid.Empty;physicalHit=default;
        var ground=PixelWorld.ToGround(projected);
        var ray=-Hd2dWorldCamera.Back;
        var origin=Hd2dWorldCamera.Physical(new(ground.X,ground.Y))-ray*64;
        float nearest=float.PositiveInfinity;Guid winner=Guid.Empty;Vector3 at=default;
        void Consider(Guid candidate,Vector3 p){
            float t=(p-origin).Dot(ray);
            if(t<0||!float.IsFinite(t))return;
            if(t<nearest||(t==nearest&&candidate.CompareTo(winner)<0)){nearest=t;winner=candidate;at=p;}
        }
        foreach(var (candidate,e) in actors){
            if(e.Rig.TryPick(origin,ray,out var hit))Consider(candidate,hit);
            if(AccessoryHit(e,origin,ray,out hit))Consider(candidate,hit);
        }
        if(fallback!=null&&fallback.TryHit(projected,out var fid,out var fhit))Consider(fid,fhit);
        id=winner;physicalHit=at;return id!=Guid.Empty;
    }
    public void RetireMissing(IReadOnlySet<Guid> live)
    {
        retired.Clear();foreach(var id in actors.Keys)if(!live.Contains(id))retired.Add(id);
        foreach(var id in retired){Free(actors[id],false);actors.Remove(id);}
        if(legacy.Count>0){legacy.IntersectWith(live);fallback!.RetireMissing(legacy);}
    }
    internal bool TryState(Guid id,out Hd2dActorRigState state)
    {
        state=default;if(!actors.TryGetValue(id,out var e))return false;
        state=new(e.Mode.ToString(),e.Yaw,e.Phase,e.Rig.Root.GlobalPosition,e.Rig.Anchor("head"),e.Rig.Anchor("hand.r"),
            e.Rig.Variant,e.Rig.Parts.Count,e.Outline!=null,e.Last.BedAnchored,e.Last.Processing,e.Last.Bleeding,e.Rig.Anchor("hand.l"));
        return true;
    }
    private static void Free(Entry e,bool exited)
    {
        // Outline children are owned by rig parts and die with those nodes.
        if(exited){e.Rig.ReleaseAfterOwnerExit();}else{
            if(GodotObject.IsInstanceValid(e.Accessory))e.Accessory!.Free();
            e.Rig.Dispose();
        }
        e.Outline=null;
    }
    public void ReleaseAfterOwnerExit()=>Release(true);
    public void Dispose()=>Release(false);
    private void Release(bool exited)
    {
        if(disposed)return;disposed=true;
        foreach(var e in actors.Values)Free(e,exited);
        if(exited){fallback?.ReleaseAfterOwnerExit();bank.ReleaseAfterOwnerExit();}
        else {fallback?.Dispose();bank.Dispose();}
        strokeMaterial.Dispose();stroke.Dispose();bag.Dispose();actors.Clear();legacy.Clear();iconPixels.Clear();
    }
}

public partial class PixelWorld
{
    internal bool HasHd2dLegacyBody(string key)=>_art.ContainsKey(key);
}

internal sealed partial class Hd2dWorldScene
{
    internal int RigActorCount=>(actors as Hd2dWorldActor3D)?.MeshActors??0;
    internal int ActorFallbackCount=>actors is Hd2dWorldActor3D p?p.FallbackActors:actors?.Count??0;
    internal int ActorMeshCount=>(actors as Hd2dWorldActor3D)?.MeshCount??0;
    internal int ActorMaterialCount=>(actors as Hd2dWorldActor3D)?.MaterialCount??0;
    internal int ActorPartInstanceCount=>(actors as Hd2dWorldActor3D)?.PartCount??0;
    internal int ActorOutlineCount=>(actors as Hd2dWorldActor3D)?.OutlineCount??0;
    internal int ActorAccessoryCount=>(actors as Hd2dWorldActor3D)?.AccessoryCount??0;
    internal bool TryRigState(Guid id,out Hd2dActorRigState state)
    {
        if(actors is Hd2dWorldActor3D p)return p.TryState(id,out state);
        state=default;return false;
    }
}
