using System.Numerics;
namespace Fronglet.Simulation;

// What this individual knows, rather than a projection of the world's live/dead flag.
public sealed record PersonBelief(Guid SubjectId,string Status,string Proof,Guid? SourceId,double ObservedAt,double LearnedAt,float X,float Y,Guid EpisodeId,string Cause="unknown",float CauseConfidence=0,string CauseProof="unknown",bool Warned=false,Guid? AttackerId=null)
{
    public bool Confirmed=>Proof is "seen_alive" or "body_seen" or "witnessed_death";
}
public sealed record DeathResponse(Guid SubjectId,string Phase,double Until,double Expires,float TargetX,float TargetY);
public sealed partial class Frong
{
    public Dictionary<Guid,PersonBelief> Beliefs {get;}=[];
    public DeathResponse? DeathResponse {get;internal set;}
}
public sealed partial class SimulationWorld
{
    private void RestoreDeathKnowledge(Frong f,AwarenessState state)
    {
        var beliefs=state.Beliefs??[];
        if(beliefs.Count>10000||beliefs.Any(b=>b==null||b.SubjectId==f.Id||!Creatures.Any(o=>o.Id==b.SubjectId)||b.Status is not("alive" or "dead")||b.Proof is not("seen_alive" or "body_seen" or "witnessed_death" or "reported")||b.Cause is not("unknown" or "crushing injuries" or "stab wounds and blood loss")||b.CauseProof is not("unknown" or "reported" or "witnessed" or "body examined")||!double.IsFinite(b.ObservedAt)||!double.IsFinite(b.LearnedAt)||b.ObservedAt<0||b.ObservedAt>b.LearnedAt||b.LearnedAt>Time+.01||!float.IsFinite(b.X)||!float.IsFinite(b.Y)||!float.IsFinite(b.CauseConfidence)||b.CauseConfidence<0||b.CauseConfidence>1||b.EpisodeId==Guid.Empty||b.Proof=="reported"&&(b.SourceId==null||!Creatures.Any(o=>o.Id==b.SourceId))||b.Proof=="seen_alive"&&b.Status!="alive")||beliefs.Select(b=>b.SubjectId).Distinct().Count()!=beliefs.Count)throw new InvalidDataException("Invalid personal life beliefs");
        f.Beliefs.Clear();foreach(var belief in beliefs)f.Beliefs.Add(belief.SubjectId,belief);
        if(beliefs.Any(b=>b.AttackerId is {} attacker&&(b.Proof=="reported"||b.Cause!="stab wounds and blood loss"||attacker!=Guid.Empty&&!Creatures.Any(o=>o.Id==attacker))||b.Status=="alive"&&(b.Proof!="seen_alive"||b.Cause!="unknown"||b.CauseConfidence!=0)||b.Cause=="unknown"&&b.CauseConfidence!=0||b.Proof=="reported"&&(b.CauseConfidence>.55f||b.CauseProof is not("unknown" or "reported"))))throw new InvalidDataException("Invalid belief evidence provenance");
        if(state.DeathResponse is {} r&&(!f.Beliefs.ContainsKey(r.SubjectId)||r.Phase is not("panic" or "seek" or "examine")||!double.IsFinite(r.Until)||!double.IsFinite(r.Expires)||r.Until<0||r.Expires<0||!float.IsFinite(r.TargetX)||!float.IsFinite(r.TargetY)))throw new InvalidDataException("Invalid death investigation");
        f.DeathResponse=state.DeathResponse;
    }
    public string BeliefSummary(Frong self,Guid subject)
    {
        if(!self.Beliefs.TryGetValue(subject,out var b))return "Unknown · no personal evidence";
        string proof=b.Proof switch{"seen_alive"=>"seen alive","body_seen"=>"body seen","witnessed_death"=>"witnessed death",_=>"reported by "+(Creatures.Find(f=>f.Id==b.SourceId)?.Name??"someone")};
        string status=b.Status=="dead"?"Believes dead":"Last seen alive";
        string responsibility=b.AttackerId is {} attacker?" Matching attack witnessed: "+(attacker==Guid.Empty?"the observer":Creatures.Find(f=>f.Id==attacker)?.Name??"someone")+".":" Attacker not established.";
        return status+" · "+proof+(b.Status=="dead"?"\nCause: "+(b.Cause=="unknown"?"not established":b.Cause+" ("+b.CauseProof+", "+b.CauseConfidence.ToString("P0")+")")+"."+responsibility:"");
    }
    private void ObserveAlive(Frong self,Frong other)
    {
        if(self.Beliefs.TryGetValue(other.Id,out var old)&&old.Status=="alive"&&old.Confirmed){self.Beliefs[other.Id]=old with{ObservedAt=Time,LearnedAt=Time,X=other.Position.X,Y=other.Position.Y};return;}
        if(old?.Status=="dead")
        {
            self.Appraisals.RemoveAll(e=>e.EventId==old.EpisodeId);EvaluateEmotion(self);
            self.Memories.Add(new(Time,other.Id,"I saw "+other.Name+" alive. The death report was mistaken."));TrimMemories(self);
            if(self.DeathResponse?.SubjectId==other.Id){self.DeathResponse=null;Finish(self);}
        }
        self.Beliefs[other.Id]=new(other.Id,"alive","seen_alive",null,Time,Time,other.Position.X,other.Position.Y,Guid.NewGuid());SaveRevision++;
    }
    private void ObserveDeath(Frong self,Frong body,Guid episode,bool witnessed)
    {
        self.Beliefs.TryGetValue(body.Id,out var old);
        if(old?.Confirmed==true&&old.Status=="dead")return;
        if(old!=null)self.Appraisals.RemoveAll(e=>e.EventId==old.EpisodeId);
        self.Beliefs[body.Id]=new(body.Id,"dead",witnessed?"witnessed_death":"body_seen",null,Time,Time,body.Position.X,body.Position.Y,episode,Warned:old?.Warned??false);
        if(witnessed&&(body.DeathCause=="crushed"||self.Perceptions.Any(p=>p.Direct&&p.Type=="attack"&&p.SubjectId==body.Id&&Time-p.Time<90)))ConcludeDeath(self,body,true);
        StartDeathResponse(self,self.Beliefs[body.Id],true);SaveRevision++;
    }
    private void StartDeathResponse(Frong f,PersonBelief belief,bool witnessed)
    {
        if(f.DeathResponse!=null||belief.Warned||f.Held||f.IsDead||f.Bleeding>0||f.Hunger>85||f.Energy<15)return;
        LeaveConversation(f.Id,witnessed?"panicked after seeing a death":"left to check a death report");
        f.PendingRequest=null;f.Revision++;f.Route.Clear();f.Velocity=Vector2.Zero;
        var away=f.Position-new Vector2(belief.X,belief.Y);if(away.LengthSquared()<1)away=f.FacingDirection;
        if(away.LengthSquared()<1)away=Vector2.UnitX;
        var target=FindLand(f.Position+Vector2.Normalize(away)*(20+f.Personality.Fearfulness*25));
        f.DeathResponse=new(belief.SubjectId,witnessed?"panic":"seek",Time+(witnessed?1.2+f.Personality.Fearfulness*1.8:0),Time+24,target.X,target.Y);
        _friendVisits.Remove(f.Id);
        if(HasActiveHallProvision(f.Id))UpdateHallProvision(f,_hallProvisions[f.Id] with{Status="paused",Note="Food delivery paused to respond to a death."});
        if(HasActivePlan(f.Id)){var plan=_plans[f.Id];UpdatePlan(f,plan with{Status="paused",Note=plan.Given==1?"I already delivered the promised portion. Follow-up paused to respond to a death.":"Promise paused to respond to a death."});}
        ReleaseSettlementGoal(f,false);f.ActiveTreeId=null;f.WorkProgress=0;f.Action=witnessed?"panic":"investigate";f.LastIntent=witnessed?"Startled by a death. Getting away, then warning anyone within hearing.":"Checking an unconfirmed report. I need to see evidence myself.";
    }
    private void WarnOfDeath(Frong speaker,PersonBelief belief)
    {
        if(belief.Status!="dead")return;
        var body=Creatures.Find(f=>f.Id==belief.SubjectId);if(body==null)return;
        string text=body.Name+" is dead! "+(belief.Confirmed?"I saw "+(belief.Proof=="witnessed_death"?"it happen.":"the body."):"That is what I heard.")+(belief.Cause=="unknown"?"":belief.Cause=="crushing injuries"?" Crushing injuries.":" Stab wounds.");
        if(text.Length>120)text=text[..120];EncodeSpeech(text);speaker.LastSpeech=text;speaker.SpeechUntil=Time+4.5;
        speaker.FaceTarget=new(belief.X,belief.Y);
        speaker.Beliefs[belief.SubjectId]=belief with{Warned=true};
        foreach(var listener in Creatures.Where(f=>f.Id!=speaker.Id&&CanHear(f,speaker.Position)).ToArray())ReceiveDeathReport(listener,speaker,SpokenCause(belief,text),Guid.NewGuid());
        SaveRevision++;
    }
    private void ReceiveDeathReport(Frong listener,Frong speaker,PersonBelief report,Guid messageId)
    {
        if(report.Status!="dead"||listener.Id==report.SubjectId||!CanHear(listener,speaker.Position))return;
        if(listener.Beliefs.TryGetValue(report.SubjectId,out var prior)&&(prior.Confirmed&&prior.Status=="dead"||prior.ObservedAt>report.ObservedAt||prior.Status=="dead"&&prior.ObservedAt>=report.ObservedAt))return;
        string name=Creatures.Find(f=>f.Id==report.SubjectId)?.Name??"A Frong";
        if(prior!=null)listener.Appraisals.RemoveAll(e=>e.EventId==prior.EpisodeId);
        listener.Beliefs[report.SubjectId]=report with{Proof="reported",SourceId=speaker.Id,LearnedAt=Time,EpisodeId=messageId,CauseConfidence=Math.Min(.55f,report.CauseConfidence),CauseProof=report.Cause=="unknown"?"unknown":"reported",Warned=prior?.Warned??false,AttackerId=null};
        Notice(listener,"death-report:"+messageId,messageId,"death_report",report.SubjectId,speaker.Position,.65f,speaker.Name+" says "+name+" is dead. I have not confirmed this.",false,speaker.Id);
        StartDeathResponse(listener,listener.Beliefs[report.SubjectId],false);SaveRevision++;
    }
    private bool ShareDeathBeliefs(Frong speaker,Frong listener,string speech,Guid messageId)
    {
        if(!new[]{"dead","died","killed"}.Any(w=>speech.Contains(w,StringComparison.OrdinalIgnoreCase)))return false;
        if(System.Text.RegularExpressions.Regex.IsMatch(speech,@"\b(?:not|isn't|isn’t|aren't|aren’t)\s+(?:dead|killed)\b|\balive\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return false;
        foreach(var person in Creatures.Where(f=>f.Id!=speaker.Id&&f.Id!=listener.Id&&speech.Contains(f.Name,StringComparison.OrdinalIgnoreCase)).Take(1))
        {
            var belief=speaker.Beliefs.GetValueOrDefault(person.Id);
            // An unsupported spoken claim still is testimony. It supplies no hidden location or cause.
            if(belief?.Status!="dead")belief=new(person.Id,"dead","reported",speaker.Id,Time,Time,speaker.Position.X,speaker.Position.Y,messageId);
            ReceiveDeathReport(listener,speaker,SpokenCause(belief,speech),messageId);
            return true;
        }
        return false;
    }
    private static PersonBelief SpokenCause(PersonBelief belief,string speech)
    {
        bool mentions=belief.Cause=="crushing injuries"?speech.Contains("crush",StringComparison.OrdinalIgnoreCase):belief.Cause=="stab wounds and blood loss"&&new[]{"stab","wound","blood"}.Any(w=>speech.Contains(w,StringComparison.OrdinalIgnoreCase));
        return mentions?belief:belief with{Cause="unknown",CauseConfidence=0,CauseProof="unknown"};
    }
    private void ConcludeDeath(Frong self,Frong body,bool witnessed)
    {
        if(!self.Beliefs.TryGetValue(body.Id,out var b))return;
        // These are visible corpse presentations. Discovery cannot identify who inflicted them.
        string cause=body.DeathCause switch{"crushed"=>"crushing injuries","stabbed"=>"stab wounds and blood loss",_=>"unknown"};
        if(cause=="unknown"||b.CauseConfidence>=(witnessed?1:.85f))return;
        float certainty=witnessed?1:.85f;
        var attack=cause=="stab wounds and blood loss"?self.Perceptions.LastOrDefault(p=>p.Direct&&p.Type=="attack"&&p.SubjectId==body.Id&&p.SourceId!=null&&Time-p.Time<90):null;
        self.Beliefs[body.Id]=b with{Cause=cause,CauseConfidence=certainty,CauseProof=witnessed?"witnessed":"body examined",AttackerId=attack?.SourceId};
        string explanation="I "+(witnessed?"saw ":"examined ")+body.Name+": "+cause+(attack==null?". I do not know who was responsible.":". I witnessed a matching attack by "+(attack.SourceId==Guid.Empty?"the observer":Creatures.Find(f=>f.Id==attack.SourceId)?.Name??"someone")+".");
        var previous=self.Appraisals.FirstOrDefault(e=>e.EventId==b.EpisodeId);
        self.Appraisals.RemoveAll(e=>e.EventId==b.EpisodeId);
        float bond=Math.Clamp(self.Relationships.GetValueOrDefault(body.Id,30)/100,0,1);
        self.Appraisals.Add(new(b.EpisodeId,explanation,body.Id,Time,certainty,(cause=="crushing injuries"?.28f:.7f)*(.3f+.7f*self.Personality.Fearfulness),previous?.Loss??bond*self.Personality.Empathy*.7f,cause=="crushing injuries"?0:(.1f+bond*.4f)*self.Personality.Empathy,0,0));
        while(self.Appraisals.Count>32)self.Appraisals.RemoveAt(0);EvaluateEmotion(self);
        self.Memories.Add(new(Time,body.Id,explanation));TrimMemories(self);SaveRevision++;
    }
    private bool StepDeathResponse(Frong f,float dt)
    {
        var reaction=f.DeathResponse;if(reaction==null)return false;
        if(!f.Beliefs.TryGetValue(reaction.SubjectId,out var belief)||belief.Status!="dead"||Time>=reaction.Expires||f.Hunger>85||f.Energy<15||f.Bleeding>0)
        {f.DeathResponse=null;Finish(f);return false;}
        if(reaction.Phase=="panic")
        {
            MoveTo(f,new(reaction.TargetX,reaction.TargetY),dt);
            if(Time<reaction.Until)return true;
            WarnOfDeath(f,belief);f.DeathResponse=reaction with{Phase="seek"};f.Action="investigate";f.LastIntent="Finding evidence about the death, without assuming an attacker.";
            return true;
        }
        if(!belief.Warned)WarnOfDeath(f,belief);
        if(belief.CauseConfidence>=.85f&&belief.Confirmed){f.DeathResponse=null;Finish(f);return true;}
        var at=new Vector2(belief.X,belief.Y);
        if(reaction.Phase=="seek")
        {
            if(!MoveTo(f,at,dt))return true;
            f.FaceTarget=at;f.DeathResponse=reaction with{Phase="examine",Until=Time+2};return true;
        }
        if(Time<reaction.Until)return true;
        var body=Creatures.Find(o=>o.Id==belief.SubjectId&&o.IsDead&&Vector2.DistanceSquared(o.Position,f.Position)<=24*24&&CanSee(f,o.Position));
        if(body!=null){Notice(f,"corpse:"+body.Id,body.Id,"corpse",body.Id,body.Position,.8f,"I found "+body.Name+" dead. I need evidence about the cause.");ObserveDeath(f,body,body.Id,false);ConcludeDeath(f,body,false);}
        else{f.Memories.Add(new(Time,belief.SubjectId,"I checked the reported place but could not verify the death."));TrimMemories(f);}
        f.DeathResponse=null;f.FaceTarget=null;Finish(f);SaveRevision++;return true;
    }
}
