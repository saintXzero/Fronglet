using System.Numerics;
namespace Fronglet.Simulation;
public sealed record PerceptionEvent(Guid Id,string Type,Guid? SubjectId,float X,float Y,double Time,float Severity,bool Direct,string Description,Guid? SourceId=null,Guid? TargetId=null);
public sealed record LocalWorldEvent(Guid Id,string Type,Guid? SubjectId,float X,float Y,double Time,float Severity,string Description,Guid? SourceId=null);
public sealed record AwarenessState(Guid Id,float Mood,float Fear,float Sadness,float ObserverAffinity,float ObserverTrust,float ObserverDiscomfort,float ObservedSeconds,List<PerceptionEvent> Perceptions,List<string> Seen,List<Guid> Known,float FacingX,float FacingY,int FearScreamSerial=0,double LastFearScream=-1000,List<AppraisalEpisode>? Appraisals=null,List<VisitedPlace>? Visits=null,List<PersonBelief>? Beliefs=null,DeathResponse? DeathResponse=null,List<PerceptionEvent>? Journal=null);
public sealed record AwarenessSnapshot(List<AwarenessState> Frongs,List<LocalWorldEvent> Events);
public sealed partial class Frong
{
    public float Mood {get;internal set;}=60;
    public float Fear {get;internal set;}
    public float Sadness {get;internal set;}
    public float ObserverAffinity {get;internal set;}=50;
    public float ObserverTrust {get;internal set;}=50;
    public float ObserverDiscomfort {get;internal set;}
    public List<PerceptionEvent> Perceptions {get;}=[];
    public int FearScreamSerial {get;internal set;}
    public double FearScreamUntil {get;internal set;}
    internal double LastFearScream=-1000;
    internal HashSet<string> SeenPerceptions {get;}=[];
    internal HashSet<Guid> KnownFrongs {get;}=[];
    internal float ObservedSeconds;
    internal double NextPerception,NextAttentionDecision,NextObserverNotice,NextObserverReward;
}
public sealed partial class SimulationWorld
{
    public List<LocalWorldEvent> LocalEvents {get;}=[];
    public Guid PublishEvent(string type,Vector2 position,Guid? subjectId,float severity,string description,Guid? sourceId=null,bool audible=false)
    {
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(severity)||description.Length>300)throw new ArgumentException("Invalid local event");
        var e=new LocalWorldEvent(Guid.NewGuid(),type,subjectId,position.X,position.Y,Time,Math.Clamp(severity,0,1),description,sourceId);
        LocalEvents.Add(e);if(LocalEvents.Count>128)LocalEvents.RemoveAt(0);
        if(type!="death")foreach(var witness in Creatures.Where(f=>!f.IsDead&&(f.Id==subjectId||CanSee(f,position)||audible&&CanHear(f,position))).ToArray())Notice(witness,"event:"+e.Id,e.Id,e.Type,e.SubjectId,position,e.Severity,e.Description,true,e.SourceId);
        return e.Id;
    }
    public const float HearingRadius=PlotTerrain.Size*2;
    public const float VisionRadius=PlotTerrain.Size*8;
    public bool CanHear(Frong observer,Vector2 point)=>!observer.IsDead&&!observer.Held&&observer.Action!="sleep"&&Vector2.DistanceSquared(observer.Position,point)<=HearingRadius*HearingRadius;
    public bool CanPerceive(Frong observer,Vector2 point,float radius=VisionRadius)=>CanSee(observer,point,radius);
    public Vector2 PerceptionFacing(Frong observer)
    {
        var facing=observer.FaceTarget is {} target&&observer.Velocity.LengthSquared()<1?target-observer.Position:observer.FacingDirection;
        return facing.LengthSquared()>.01f?Vector2.Normalize(facing):observer.FacingDirection;
    }
    public bool CanSee(Frong observer,Vector2 point,float radius=VisionRadius)
    {
        radius=Math.Min(VisionRadius,radius);
        float distance=Vector2.DistanceSquared(observer.Position,point);if(observer.IsDead||observer.Held||observer.Action is "sleep" or "meditate"||distance>radius*radius)return false;
        if(distance<1)return true;Vector2 ray=point-observer.Position;
        var facing=PerceptionFacing(observer);
        if(facing.LengthSquared()<.01f||Vector2.Dot(Vector2.Normalize(facing),Vector2.Normalize(ray))<.7071067f)return false;
        // Tree crowns obscure sight, never the circular hearing sense.
        int blockers=0;foreach(var tree in Props.Where(p=>p.Kind=="tree"))
        {float t=Vector2.Dot(tree.Position-observer.Position,ray)/distance;if(t>.1f&&t<.9f&&Vector2.DistanceSquared(tree.Position,observer.Position+ray*t)<9*9&&++blockers>=2)return false;}
        return true;
    }
    private void Notice(Frong f,string key,Guid id,string type,Guid? subject,Vector2 at,float severity,string description,bool direct=true,Guid? source=null,Guid? target=null)
    {
        if(!f.SeenPerceptions.Add(key))return;
        if(type=="death"&&subject is {} deceased)f.SeenPerceptions.Add("corpse:"+deceased);
        if(f.SeenPerceptions.Count>4096)f.SeenPerceptions.Remove(f.SeenPerceptions.First());
        f.Perceptions.Add(new(id,type,subject,at.X,at.Y,Time,severity,direct,description,source,target));if(f.Perceptions.Count>24)f.Perceptions.RemoveAt(0);
        Appraise(f,f.Perceptions[^1]);
        JournalObservation(f,f.Perceptions[^1]);
        if(type is "corpse" or "death"&&subject is {} bodyId&&Creatures.Find(o=>o.Id==bodyId&&o.IsDead) is {} body)ObserveDeath(f,body,id,type=="death");
        if(type=="offering"&&f.Hunger>45&&Time>=f.NextObserverReward){f.NextObserverReward=Time+30;f.ObserverAffinity=Math.Min(100,f.ObserverAffinity+1);f.ObserverTrust=Math.Min(100,f.ObserverTrust+.5f);}
        if(severity>=.45f)
        {
            if(source==Guid.Empty&&type=="attack"){f.ObserverTrust=Math.Max(0,f.ObserverTrust-8);f.ObserverAffinity=Math.Max(0,f.ObserverAffinity-6);}
            if(type is "corpse" or "death" && f.Personality.Fearfulness>=.65f&&Time-f.LastFearScream>=8)
            {f.LastFearScream=Time;f.FearScreamUntil=Time+1.1;f.FearScreamSerial++;}
            f.Memories.Add(new(Time,subject??Guid.Empty,(direct?"I witnessed: ":"I heard a claim: ")+description));TrimMemories(f);SaveRevision++;
            // Attention advances a future decision, never creates a second request.
            if(Time>=f.NextAttentionDecision){f.NextDecision=Math.Min(f.NextDecision,Time+.25);f.NextAttentionDecision=Time+6;}
        }
    }
    private void StepAwareness(float dt)
    {
        foreach(var f in Creatures.Where(f=>!f.IsDead))
        {
            EvaluateEmotion(f);f.ObserverDiscomfort=Math.Max(0,f.ObserverDiscomfort-dt*.025f);
            if(Time<f.NextPerception||f.Held)continue;f.NextPerception=Time+.8;
            if(KnownHallAccessForEvaluation)ObserveHallLocations(f);
            if(f.Action is not("sleep" or "meditate"))Notice(f,"daylight:"+DayNumber+":"+IsNight,Guid.NewGuid(),"daylight",null,f.Position,.05f,IsNight?"The daylight has faded.":"It is daylight now.");
            // Witnessing death is captured at the actual occurrence; a later glance only discovers a body.
            // Event witnesses were recorded by PublishEvent at occurrence, not from a later view.
            foreach(var other in Creatures.Where(o=>o.Id!=f.Id).OrderBy(o=>Vector2.DistanceSquared(o.Position,f.Position)).Take(12))
            {
                if(!CanPerceive(f,other.Position))continue;
                if(other.IsDead)
                {
                    bool known=f.KnownFrongs.Contains(other.Id)||f.Relationships.ContainsKey(other.Id);
                    Notice(f,"corpse:"+other.Id,other.Id,"corpse",other.Id,other.Position,.8f,"I found "+(known?other.Name:"an unfamiliar Frong")+" dead here. I do not know what happened.");
                }
                else
                {
                    f.KnownFrongs.Add(other.Id);
                    ObserveAlive(f,other);
                    if(f.LifeStage=="juvenile"&&other.LifeStage=="adult")Notice(f,"older:"+other.Id,Guid.NewGuid(),"older_companion",other.Id,other.Position,.1f,other.Name+" was already grown while I was young.");
                    if(other.Bleeding>0||other.Health<70)Notice(f,"injury:"+other.Id,other.Id,"injury",other.Id,other.Position,.55f,other.Name+" looks injured.");
                    else Notice(f,"living:"+other.Id,other.Id,"living",other.Id,other.Position,.1f,other.Name+" is nearby.");
                }
            }
            foreach(var food in Foods.Where(p=>p.Portions>0&&CanSee(f,p.Position)).Take(3))Notice(f,"food:"+food.Id,Guid.Empty,"food",null,food.Position,.1f,"There is "+food.Kind+" nearby.");
            foreach(var prop in Props.Where(p=>CanSee(f,p.Position)).Take(2))Notice(f,"resource:"+prop.Id,prop.Id,"resource",prop.Id,prop.Position,.05f,"A "+prop.Kind+" is within reach.");
            foreach(var item in DroppedItems.Where(p=>CanSee(f,p.Position)).Take(2))Notice(f,"item:"+item.Id,item.Id,"item",item.Id,item.Position,.1f,"Someone dropped "+item.Kind+" nearby.");
            foreach(var group in Conversations.Where(c=>!c.Contains(f.Id)))
            {
                var host=Creatures.Find(o=>o.Id==group.LastSpeakerId);if(host!=null&&group.PresentationSubmitted&&group.PresentationId.HasValue&&CanHear(f,host.Position))Notice(f,"conversation:"+group.Id,group.Id,"conversation",group.Id,host.Position,.2f,"I can hear a nearby conversation.");
            }
            if(f.DeathResponse==null&&f.Beliefs.Values.FirstOrDefault(b=>b.Status=="dead"&&!b.Warned) is {} warning)StartDeathResponse(f,warning,warning.Confirmed);
        }
    }
    public void Observe(Guid creatureId,float seconds)
    {
        if(!float.IsFinite(seconds)||seconds<=0||seconds>1)return;var f=Creatures.Find(f=>f.Id==creatureId&&!f.IsDead);if(f==null)return;
        f.ObservedSeconds+=seconds;
        if(f.ObservedSeconds<3)return;
        float discomfort=seconds*(.07f+(1-f.Personality.Trust)*.15f);f.ObserverDiscomfort=Math.Min(100,f.ObserverDiscomfort+discomfort);
        if(Time>=f.NextObserverNotice){f.NextObserverNotice=Time+30;Notice(f,"observation:"+(int)(Time/30),Guid.NewGuid(),"observation",Guid.Empty,f.Position,.25f,"The observer is watching me closely.");}
    }
    public bool LearnReport(Guid listenerId,Guid speakerId,string claim,Guid reportId)
    {
        var listener=Creatures.Find(f=>f.Id==listenerId&&!f.IsDead);var speaker=Creatures.Find(f=>f.Id==speakerId&&!f.IsDead);
        if(listener==null||speaker==null||claim.Length is <1 or >240||!CanHear(listener,speaker.Position))return false;
        if(!ShareDeathBeliefs(speaker,listener,claim,reportId))Notice(listener,"report:"+reportId,reportId,"reported_claim",null,speaker.Position,.5f,speaker.Name+" said: "+claim,false,speaker.Id);return true;
    }
    public string AwarenessSummary(Frong f,bool conversation=false)=>(conversation?"Feeling "+f.Emotions.Dominant+(f.Fear>10||f.Sadness>10||f.Emotions.Anger>.1f?": "+f.Emotions.Cause:"."):MotivationSummary(f))+" "+string.Join(" ",f.Perceptions.Where(p=>p.Severity>=(conversation?.5f:.2f)&&Time-p.Time<90).TakeLast(2).Select(p=>(p.Direct?"Observed: ":"Unverified report: ")+p.Description))+" "+string.Join(" ",f.Beliefs.Values.Where(b=>b.Status=="dead").OrderByDescending(b=>b.LearnedAt).Take(2).Select(b=>(Creatures.Find(o=>o.Id==b.SubjectId)?.Name??"Someone")+": "+BeliefSummary(f,b.SubjectId)));
    public AwarenessSnapshot CaptureAwareness()=>new(Creatures.Select(f=>new AwarenessState(f.Id,f.Mood,f.Fear,f.Sadness,f.ObserverAffinity,f.ObserverTrust,f.ObserverDiscomfort,f.ObservedSeconds,f.Perceptions.ToList(),f.SeenPerceptions.ToList(),f.KnownFrongs.ToList(),f.FacingDirection.X,f.FacingDirection.Y,f.FearScreamSerial,f.LastFearScream,f.Appraisals.ToList(),f.Visited.Select(v=>new VisitedPlace(v.Key.X,v.Key.Y,v.Value)).ToList(),f.Beliefs.Values.ToList(),f.DeathResponse,f.EventJournal.ToList())).ToList(),LocalEvents.ToList());
    public void RestoreAwareness(AwarenessSnapshot? snapshot)
    {
        if(snapshot==null)return;
        if(snapshot.Frongs==null||snapshot.Events==null||snapshot.Frongs.Any(f=>f==null)||snapshot.Frongs.Count>10000||snapshot.Events.Count>128||snapshot.Frongs.Select(f=>f.Id).Distinct().Count()!=snapshot.Frongs.Count)throw new InvalidDataException("Invalid awareness snapshot");
        foreach(var state in snapshot.Frongs)
        {
            if(state==null||state.Perceptions==null||state.Seen==null||state.Known==null||state.Perceptions.Count>24||state.Seen.Count>4096||state.Known.Count>10000||new[]{state.Mood,state.Fear,state.Sadness,state.ObserverAffinity,state.ObserverTrust,state.ObserverDiscomfort,state.ObservedSeconds,state.FacingX,state.FacingY}.Any(v=>!float.IsFinite(v))||new[]{state.Mood,state.Fear,state.Sadness,state.ObserverAffinity,state.ObserverTrust,state.ObserverDiscomfort}.Any(v=>v<0||v>100)||state.Perceptions.Any(p=>p==null||p.Description==null||p.Description.Length>500||!double.IsFinite(p.Time)||!float.IsFinite(p.Severity)||p.Severity<0||p.Severity>1||!float.IsFinite(p.X)||!float.IsFinite(p.Y)))throw new InvalidDataException("Invalid perception state");
            var f=Creatures.Find(f=>f.Id==state.Id)??throw new InvalidDataException("Unknown awareness owner");
            f.Mood=state.Mood;f.Fear=state.Fear;f.Sadness=state.Sadness;f.ObserverAffinity=state.ObserverAffinity;f.ObserverTrust=state.ObserverTrust;f.ObserverDiscomfort=state.ObserverDiscomfort;f.ObservedSeconds=state.ObservedSeconds;
            if(state.FearScreamSerial<0||!double.IsFinite(state.LastFearScream))throw new InvalidDataException("Invalid death alarm state");f.FearScreamSerial=state.FearScreamSerial;f.LastFearScream=state.LastFearScream;
            if(state.Appraisals!=null)
            {if(state.Appraisals.Count>32||state.Appraisals.Any(e=>e==null||e.Cause==null||e.Cause.Length>500||!double.IsFinite(e.Time)||new[]{e.Certainty,e.Threat,e.Loss,e.Injustice,e.Reward,e.Novelty}.Any(v=>!float.IsFinite(v)||v<0||v>1)))throw new InvalidDataException("Invalid emotional appraisal");f.Appraisals.Clear();f.Appraisals.AddRange(state.Appraisals);EvaluateEmotion(f);}
            else if(state.Fear>0||state.Sadness>0)
            {f.Appraisals.Add(new(Guid.NewGuid(),"A feeling remembered from an earlier save.",null,Time,1,state.Fear/100,state.Sadness/100,0,0,0));EvaluateEmotion(f);}
            if(state.Visits!=null){if(state.Visits.Count>256||state.Visits.Any(v=>v==null||v.X<0||v.Y<0||!double.IsFinite(v.Time)||v.Time<0||v.Time>Time+.01))throw new InvalidDataException("Invalid exploration history");f.Visited.Clear();foreach(var visit in state.Visits)f.Visited[new(visit.X,visit.Y)]=visit.Time;}
            f.Perceptions.Clear();f.Perceptions.AddRange(state.Perceptions);f.SeenPerceptions.Clear();f.SeenPerceptions.UnionWith(state.Seen);f.KnownFrongs.Clear();f.KnownFrongs.UnionWith(state.Known);
            RestoreDeathKnowledge(f,state);
            var journal=state.Journal??state.Perceptions;
            if(journal.Count>160||journal.Any(p=>p==null||p.Description is not{Length:<=500}||!double.IsFinite(p.Time)||p.Time<0||p.Time>Time+.01||!float.IsFinite(p.Severity)||p.Severity<0||p.Severity>1||!float.IsFinite(p.X)||!float.IsFinite(p.Y)))throw new InvalidDataException("Invalid observation journal");
            f.EventJournal.Clear();f.EventJournal.AddRange(journal);
            var facing=new Vector2(state.FacingX,state.FacingY);if(facing.LengthSquared()>.01)f.FacingDirection=f.IntendedDirection=Vector2.Normalize(facing);
        }
        if(snapshot.Events.Any(e=>e==null||e.Description==null||e.Description.Length>300||!double.IsFinite(e.Time)||!float.IsFinite(e.X)||!float.IsFinite(e.Y)||!float.IsFinite(e.Severity)))throw new InvalidDataException("Invalid local events");
        LocalEvents.Clear();LocalEvents.AddRange(snapshot.Events);
    }
}
