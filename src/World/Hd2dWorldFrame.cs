using Godot;
using Fronglet.Simulation;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

// Immutable engine-neutral presentation state. The rig replacement boundary is this
// frame (rather than a Frong, SimulationWorld, Godot texture or input controller).
internal readonly record struct ActorPresentationFrame(Guid Id, string Species, NVector Ground,
    float LiftPixels, int Direction, int WalkFrame, bool Moving, float LifeScale, string Expression,
    string Action, string BodyArt, NVector Size, NVector TopLeft, bool Selected, string Tool,
    bool Bag, bool Bleeding, bool Alarm, float SleepRise, float NibbleOffset, bool Dead=false, bool Crushed=false,
    float WalkDistance=0, bool Held=false, bool Speaking=false, bool Listening=false, bool Processing=false,
    bool Stabbed=false, NVector Facing=default, bool BedAnchored=false);
internal readonly record struct WoodlandPresentationPose(NVector Ground, float LiftPixels);

internal interface IWorldActorPresenter : IDisposable
{
    int Count {get;}
    bool TryHit(Vector2 projected,out Guid id,out Vector3 physicalHit);
    void Show(in ActorPresentationFrame frame, System.Numerics.Vector3 tint);
    void ReleaseAfterOwnerExit();
    void RetireMissing(IReadOnlySet<Guid> live);
}

public partial class PixelWorld
{
    private ActorPresentationFrame ReadActorFrame(Frong f, Pose pose)
    {
        float life = LifeScale(f), height = pose.Lift?.Height ?? 0;
        int frame = WalkFrame(pose.Walk, pose.Moving);
        Vector2 size = (f.Action == "sleep" ? new Vector2(24,17) :
            f.Action == "meditate" ? new Vector2(23,20) : new Vector2(23,26)) * life;
        string state = FrongExpression(f, pose);
        float breath = !pose.Moving && f.Action != "sleep" ? MathF.Sin((float)_ambienceTime*2.2f+(f.Id.GetHashCode()&31))*.18f : 0;
        var session=Hd2dWorldNext?World.ConversationFor(f.Id):null;
        bool speaking=!f.Held&&(session!=null
            ? session.PresentationId.HasValue&&session.ActiveSpeakerId==f.Id
            : f.LastSpeech!=null&&f.SpeechUntil>World.Time);
        bool listening=session is {Phase:"talk"}&&!session.Joining.Contains(f.Id)&&!speaking;
        NVector facing=pose.Lift!=null?NVector.Zero:f.FacingDirection;
        if(pose.Lift==null&&!pose.Moving&&f.FaceTarget is {} target&&NVector.DistanceSquared(target,pose.Position)>4)
            facing=target-pose.Position;
        return new(f.Id, f.Species, pose.Position, height, pose.Direction, frame, pose.Moving, life, state,
            f.Action, state.Length > 0 ? $"{f.Species}:{pose.Direction}:{state}" : $"{f.Species}:{pose.Direction}:{frame}",
            new(size.X, size.Y+breath), new(-size.X/2, -size.Y-height-breath),
            Selected == f.Id, _art.ContainsKey(f.Tool ?? "") ? f.Tool! : "",
            f.PersonalInventory.UsedSlots > 0, f.Bleeding > 0, f.FearScreamUntil > World.Time,
            (float)(_ambienceTime%2)*2, MathF.Sin((float)_ambienceTime*6)*4,
            WalkDistance:pose.Walk,Held:f.Held,Speaking:speaking,Listening:listening,Processing:f.PendingRequest.HasValue,Facing:facing);
    }

    internal bool TryActorFrame(Frong f, out ActorPresentationFrame frame)
    {
        frame=default;
        if(!_poses.TryGetValue(f.Id,out var pose))return false;
        if(_hd2d!=null)pose.RoomOffset=Vector2.Zero;
        if(f.IsDead)
        {
            bool crushed=f.DeathCause=="crushed";float life=LifeScale(f);
            NVector size=(crushed?new NVector(25,7):new NVector(24,12))*life;
            frame=new(f.Id,f.Species,pose.Position,0,2,0,false,life,"dead","dead",
                $"{f.Species}:2:dead",size,new(-size.X/2,-size.Y),Selected==f.Id,"",false,false,false,0,0,true,crushed,Stabbed:f.DeathCause=="stabbed",Facing:f.FacingDirection);
            return true;
        }
        frame=ReadActorFrame(f,pose);
        if(f.Action=="sleep" && !f.Held && pose.Lift==null && f.HomeId is {} homeId && _hd2d!=null)
        {
            var b=World.Buildings.Find(b=>b.Id==homeId);
            // Never project an actor drifting or sleeping outside their assigned room into a bed.
            if(b!=null && pose.Position.X>=b.Position.X-10 && pose.Position.X<=b.Position.X-10+20*b.WidthPlots
                && pose.Position.Y>=b.Position.Y-10 && pose.Position.Y<=b.Position.Y-10+20*b.HeightPlots
                && _hd2d.TrySleepAt(homeId,f.Id,out var ground,out var lift))
            {
                pose.RoomOffset=ToScreen(new(ground.X,ground.Y))-ToScreen(new(pose.Position.X,pose.Position.Y))-new Vector2(0,lift);
                frame=frame with {Ground=ground,LiftPixels=lift,TopLeft=frame.TopLeft-new NVector(0,lift),BedAnchored=true};
            }
        }
        return true;
    }

    internal WoodlandPresentationPose ReadWoodlandPose(WorldProp prop)
        => _poses.TryGetValue(prop.Id, out var pose)
            ? new(pose.Position, pose.Lift?.Height ?? 0) : new(prop.Position, 0);

    internal Texture2D PreviewEggArt(EggState egg)=>EggTexture(egg);
    internal Texture2D PreviewOutlineTexture(Texture2D tex)=>OutlineFor(tex);
    internal float EggWiggle(EggState egg)=>egg.Health>0&&!ReducedMotion?MathF.Sin((float)_ambienceTime*12)
        *MathF.Pow(Math.Max(0,MathF.Sin((float)_ambienceTime*1.3f+egg.Id.GetHashCode()%11)),12)
        *(.3f+egg.Incubation/SimulationWorld.EggIncubationSeconds*.7f):0;

    internal Texture2D PreviewArt(string key) => _art[key];
    internal Texture2D PreviewOutline(string key) => OutlineFor(_art[key]);
}
