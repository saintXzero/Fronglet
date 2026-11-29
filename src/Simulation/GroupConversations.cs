using System.Numerics;
using Fronglet.Inference;

namespace Fronglet.Simulation;

public sealed record ConversationLine(Guid SpeakerId,string Text,double Time,Guid? RecipientId=null,Guid? Id=null,List<Guid>? HeardBy=null);
public sealed record ConversationSeatSave(Guid Id,float X,float Y);
public sealed record ConversationDiagnostic(Guid SessionId,Guid? ActorId,double SimulationTime,int AcceptedOutputs,string Cause);
public sealed class ConversationState(Guid id,Guid first,Guid second,double started,Vector2 center=default)
{
    public Guid Id {get;}=id;
    public Guid FirstId {get;}=first;
    public Guid SecondId {get;}=second;
    public double Started {get;}=started;
    public string Phase {get;internal set;}="approach";
    public Guid NextSpeakerId {get;internal set;}=second;
    public double NextTurnAt {get;internal set;}
    public double EndAt {get;internal set;}
    // Presentation time advances independently of simulation acceleration.
    public Guid? PresentationId {get;internal set;}
    public bool PresentationSubmitted {get;internal set;}
    public double PresentationElapsed {get;internal set;}
    public double ComprehensionRemaining {get;internal set;}
    public double PresentationAge {get;internal set;}
    public double IdleAge {get;internal set;}
    public int TurnRevision {get;internal set;}
    public int ConsecutiveFailures {get;internal set;}
    public string TurnStage=>Phase=="approach"?"approaching":PresentationId.HasValue?"speaking":ComprehensionRemaining>0?"comprehending":"selecting_or_waiting";
    public List<ConversationLine> Lines {get;}=[];
    public List<Guid> Participants {get;}=[first,second];
    public List<Guid> Listeners {get;}=[];
    public HashSet<Guid> Joining {get;}=[];
    public Dictionary<Guid,Vector2> Seats {get;}=[];
    public Dictionary<Guid,double> LastSpoke {get;}=[];
    public Guid LastSpeakerId {get;internal set;}=first;
    public string Topic {get;internal set;}="the clearing";
    public double LastActivity {get;internal set;}=started;
    public Vector2 Center {get;internal set;}=center;
    internal string Opening {get;set;}="";
    internal List<Guid> HistoryParticipants {get;}=[first,second];
    internal Dictionary<Guid,int> HeardFrom {get;}=new(){{first,0},{second,0}};
    internal HashSet<Guid> Summarized {get;}=[];
    public bool Contains(Guid id)=>Participants.Contains(id);
    public bool Includes(Guid id)=>Contains(id)||Listeners.Contains(id);
}
public sealed record ConversationGameplaySave(Guid Id,Guid FirstId,Guid SecondId,double Started,string Phase,Guid NextSpeakerId,double NextTurnAt,double EndAt,List<ConversationLine> Lines,string Opening,
    List<Guid>? Participants=null,List<Guid>? Listeners=null,List<Guid>? Joining=null,List<ConversationSeatSave>? Seats=null,Dictionary<Guid,double>? LastSpoke=null,Guid? LastSpeakerId=null,string? Topic=null,double? LastActivity=null,float? CenterX=null,float? CenterY=null,List<Guid>? HistoryParticipants=null,Dictionary<Guid,int>? HeardFrom=null,List<Guid>? Summarized=null);

public sealed partial class SimulationWorld
{
    private readonly Queue<ConversationDiagnostic> _conversationDiagnostics=new();
    public IReadOnlyList<ConversationDiagnostic> ConversationDiagnostics=>_conversationDiagnostics.ToArray();
    private void TraceConversation(ConversationState session,Guid? actorId,string cause)
    {
        _conversationDiagnostics.Enqueue(new(session.Id,actorId,Time,session.Lines.Count,cause));
        while(_conversationDiagnostics.Count>256)_conversationDiagnostics.Dequeue();
    }
    private static string ConversationCause(string reason)=>reason switch
    {
        "left voluntarily"=>"voluntary",
        "interrupted when I was picked up"=>"player_intervention",
        "ended when I was hurt"=>"injury",
        "ended when my companion was lost"=>"death",
        "ended because I started work"=>"work",
        "left for food"=>"hunger",
        "left for rest"=>"exhaustion",
        "left for safety"=>"fear",
        "left for food, rest or safety"=>"physical_need",
        "paused after running out of new things to say"=>"repetition",
        "could not find a comfortable meeting place" or "could not find room to stand apart"=>"distance",
        "finished and parted ways"=>"natural_conclusion",
        "conversation inactivity"=>"inactivity",
        "conversation watchdog"=>"watchdog",
        "inference timeout"=>"inference_timeout",
        "invalid model response"=>"invalid_response",
        "inference unavailable"=>"backend_failure",
        "accepted output ceiling"=>"output_ceiling",
        "ended when companions left"=>"insufficient_participants",
        _=>"other"
    };
    public ConversationState? ConversationFor(Guid id,bool includeListeners=true)=>Conversations.Find(c=>includeListeners?c.Includes(id):c.Contains(id));
    public ConversationState? TryNearbyConversation(Frong f)=>Conversations.Where(c=>!c.Contains(f.Id)&&c.Participants.Count>1&&(CanSee(f,c.Center)||CanHear(f,c.Center))).OrderBy(c=>Vector2.DistanceSquared(c.Center,f.Position)).FirstOrDefault();
    public bool ConversationReadySpeaker(Guid id)=>ConversationFor(id,false) is {} session&&session.Phase=="talk"&&session.PresentationId==null&&session.ComprehensionRemaining<=0&&session.NextSpeakerId==id&&!session.Joining.Contains(id)&&Time>=session.NextTurnAt;

    public sealed record ConversationPresentationCommand(Guid SessionId,Guid MessageId,Guid SpeakerId,string Text);
    public IEnumerable<ConversationPresentationCommand> TakeConversationPresentations()
    {
        // Main-thread pull bridge; at most one command per live session.
        foreach(var session in Conversations)
        {
            if(session.PresentationId is not {} id||session.PresentationSubmitted)continue;
            var line=session.Lines.LastOrDefault();
            if(line?.Id!=id)continue;
            session.PresentationSubmitted=true;
            yield return new(session.Id,id,line.SpeakerId,line.Text);
        }
    }
    public void AdvanceConversationPresentation(double seconds,Func<Guid,bool>? voicePending=null)
    {
        if(!double.IsFinite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        foreach(var session in Conversations.ToArray())
        {
            session.PresentationAge+=seconds;
            if(session.PresentationId is {} id)
            {
                // In the native app, do not advance a message that has not been submitted.
                if(voicePending!=null&&!session.PresentationSubmitted)continue;
                session.PresentationElapsed+=seconds;
                // Muted/dropped/headless voices retain the same minimum readability window.
                // A stuck audio request is abandoned at the watchdog, and the app cancels
                // that exact message before admitting another presentation.
                if(session.PresentationElapsed<4.5||(session.PresentationElapsed<15&&voicePending?.Invoke(id)==true))continue;
                var speaker=Creatures.Find(f=>f.Id==session.LastSpeakerId);
                if(speaker!=null)speaker.SpeechUntil=Time;
                session.PresentationId=null;session.PresentationSubmitted=false;
                string text=session.Lines.LastOrDefault()?.Text??"";
                session.ComprehensionRemaining=text.Contains('?')?.8:.5;
                session.IdleAge=0;
                continue;
            }
            if(session.ComprehensionRemaining>0)
            {
                session.ComprehensionRemaining=Math.Max(0,session.ComprehensionRemaining-seconds);
                continue;
            }
            if(session.Phase=="talk"&&!session.Participants.Any(id=>Creatures.Find(f=>f.Id==id)?.PendingRequest!=null))session.IdleAge+=seconds;
        }
    }
    private void InvalidateConversationTurn(ConversationState session)
    {
        session.TurnRevision++;
        var responder=Creatures.Find(f=>f.Id==session.NextSpeakerId);
        if(responder?.PendingRequest!=null){responder.PendingRequest=null;responder.Revision++;}
    }
    private void ConversationFailure(ConversationState session,string error)
    {
        session.ConsecutiveFailures++;
        string cause=error=="Timeout"?"inference timeout":error is "ConnectionFailed" or "Cancelled"?"inference unavailable":"invalid model response";
        TraceConversation(session,session.NextSpeakerId,ConversationCause(cause));
        if(session.ConsecutiveFailures>=2)EndConversation(session,cause);
        else {session.ComprehensionRemaining=2;session.IdleAge=0;session.NextTurnAt=Time;}
    }

    private void BeginConversation(Frong first,Frong second,string opening)
    {
        if(ConversationFor(first.Id)!=null)LeaveConversation(first.Id,"left to begin another conversation");
        if(ConversationFor(second.Id)!=null)LeaveConversation(second.Id,"left to begin another conversation");
        var session=new ConversationState(Guid.NewGuid(),first.Id,second.Id,Time){Opening=opening,Topic=TopicFor(opening),Center=(first.Position+second.Position)*.5f,NextTurnAt=Time+2,EndAt=Time+32};
        Conversations.Add(session);
        foreach(var f in new[]{first,second}){EngageConversation(f);session.Seats[f.Id]=f.Position;}
        var direction=second.Position-first.Position;if(direction.LengthSquared()<1)direction=Vector2.UnitX;direction=Vector2.Normalize(direction);
        bool meetingFound=false;
        for(int i=0;i<16;i++)
        {
            float angle=MathF.Atan2(direction.Y,direction.X)+i*MathF.Tau/16;var offset=new Vector2(MathF.Cos(angle),MathF.Sin(angle))*18;
            var a=session.Center-offset;var b=session.Center+offset;
            if(!CanWalk(a)||!CanWalk(b)||Navigation.Route(this,first.Position,a).Count==0||Navigation.Route(this,second.Position,b).Count==0)continue;
            session.Seats[first.Id]=a;session.Seats[second.Id]=b;meetingFound=true;break;
        }
        if(!meetingFound){EndConversation(session,"could not find room to stand apart");return;}
        UpdateConversationPartners(session);
        first.FaceTarget=second.Position;second.FaceTarget=first.Position;
        SaveRevision++;
    }
    private void EngageConversation(Frong f)
    {
        f.Action="converse";f.WorkProgress=0;f.ActiveTreeId=null;f.Route.Clear();f.PendingRequest=null;f.Velocity=Vector2.Zero;
        f.Revision++;f.NextSocialTime=Time+35;f.LastIntent="Taking part in a conversation.";
    }
    public bool JoinConversation(Guid creatureId,Guid sessionId,bool listenOnly=false)
    {
        var f=Creatures.Find(f=>f.Id==creatureId&&!f.IsDead&&!f.Held);
        var session=Conversations.Find(c=>c.Id==sessionId);
        if(f==null||session==null||session.Participants.Count<2||f.Hunger>85||f.Energy<15||f.DeathResponse!=null||!(CanSee(f,session.Center)||CanHear(f,session.Center)))return false;
        var previous=ConversationFor(f.Id);
        if(previous!=null&&(previous!=session||session.Contains(f.Id)||listenOnly))return false;
        if(listenOnly)
        {
            if(session.Listeners.Count>=32)return false;
            session.Listeners.Add(f.Id);session.HeardFrom[f.Id]=session.Lines.Count;session.Seats[f.Id]=ChooseConversationSeat(session,f,true);
            f.Action="wait";f.Route.Clear();f.PendingRequest=null;f.Velocity=Vector2.Zero;f.FaceTarget=ConversationFace(session,f);f.Revision++;f.LastIntent="Listening to a nearby conversation.";
        }
        else
        {
            if(session.Participants.Count>=Settings.MaxConversationParticipants||ActiveTalkers>=Settings.Minds.ActiveTalkers)return false;
            InvalidateConversationTurn(session);
            session.Listeners.Remove(f.Id);session.Participants.Add(f.Id);session.Joining.Add(f.Id);session.HeardFrom.TryAdd(f.Id,session.Lines.Count);session.Summarized.Remove(f.Id);
            if(!session.HistoryParticipants.Contains(f.Id))session.HistoryParticipants.Add(f.Id);
            session.Seats[f.Id]=ChooseConversationSeat(session,f,false);EngageConversation(f);
            foreach(var member in session.Participants.Where(id=>id!=f.Id).Select(id=>Creatures.Find(c=>c.Id==id)).OfType<Frong>())
                if(member.Personality.Sociability<.3f&&member.Personality.Curiosity<.4f)member.Relationships[f.Id]=Math.Max(0,member.Relationships.GetValueOrDefault(f.Id,50)-1);
            UpdateConversationPartners(session);
        }
        SaveRevision++;return true;
    }
    private Vector2 ChooseConversationSeat(ConversationState session,Frong f,bool listener)
    {
        var occupied=session.Participants.Concat(session.Listeners).Where(id=>id!=f.Id).Select(id=>session.Seats.GetValueOrDefault(id,Creatures.Find(c=>c.Id==id)?.Position??session.Center)).ToArray();
        int offset=f.Id.ToByteArray()[0]%16;
        for(int i=0;i<32;i++)
        {
            float angle=(offset+i*5)*MathF.Tau/32,radius=(listener?27:19)+(i%3-1);
            var point=session.Center+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*radius;
            if(CanWalk(point)&&occupied.All(p=>Vector2.DistanceSquared(p,point)>15*15))return point;
        }
        return FindLand(session.Center+Vector2.Normalize(f.Position-session.Center+new Vector2(.01f,.01f))*(listener?27:20));
    }
    public bool LeaveConversation(Guid creatureId,string reason="left voluntarily")
    {
        var session=ConversationFor(creatureId);var f=Creatures.Find(f=>f.Id==creatureId);if(session==null||f==null)return false;
        if(session.Listeners.Remove(creatureId))
        {
            session.Seats.Remove(creatureId);session.HeardFrom.Remove(creatureId);f.FacingDirection=PerceptionFacing(f);f.FaceTarget=null;if(f.Action=="wait"){f.Route.Clear();f.Velocity=Vector2.Zero;}SaveRevision++;return true;
        }
        TraceConversation(session,creatureId,ConversationCause(reason));
        InvalidateConversationTurn(session);
        if(session.PresentationId!=null&&session.LastSpeakerId==creatureId)
        {session.PresentationId=null;session.PresentationSubmitted=false;session.ComprehensionRemaining=.6;}
        WriteConversationSummary(session,f,reason);session.Participants.Remove(creatureId);session.Joining.Remove(creatureId);session.Seats.Remove(creatureId);ReleaseConversationActor(session,f,reason);
        if(session.Participants.Count<2){EndConversation(session,reason);return true;}
        if(session.NextSpeakerId==creatureId){session.NextSpeakerId=SelectConversationSpeaker(session,null);session.NextTurnAt=Time;session.ComprehensionRemaining=Math.Max(session.ComprehensionRemaining,.6);}
        UpdateConversationPartners(session);SaveRevision++;return true;
    }
    private void EndConversationFor(Guid id,string reason)=>LeaveConversation(id,reason);
    private void StepConversations(float dt)
    {
        StepConversationAdmission();
        foreach(var session in Conversations.ToArray())
        {
            foreach(var id in session.Participants.ToArray())
            {
                var f=Creatures.Find(f=>f.Id==id);
                if(f==null||f.IsDead||f.Held||f.Hunger>85||f.Energy<15||f.Fear>85)
                {
                    if(f!=null)LeaveConversation(id,f.IsDead?"ended when my companion was lost":f.Held?"interrupted when I was picked up":f.Hunger>85?"left for food":f.Energy<15?"left for rest":"left for safety");
                    else {TraceConversation(session,id,"missing_participant");session.Participants.Remove(id);}
                }
            }
            if(!Conversations.Contains(session))continue;
            if(session.Participants.Count<2){EndConversation(session,"ended when companions left");continue;}
            if(session.Phase=="approach")
            {
                var first=Creatures.First(f=>f.Id==session.Participants[0]);var second=Creatures.First(f=>f.Id==session.Participants[1]);
                bool firstReady=MoveToConversationSeat(first,session.Seats[first.Id],dt),secondReady=MoveToConversationSeat(second,session.Seats[second.Id],dt);
                if(!firstReady||!secondReady||!CanHear(first,second.Position))
                {
                    if(Time-session.Started>12)EndConversation(session,"could not find a comfortable meeting place");
                    continue;
                }
                session.Phase="talk";session.EndAt=Time+20;session.NextSpeakerId=second.Id;session.NextTurnAt=Time;
                first.Route.Clear();second.Route.Clear();first.Velocity=second.Velocity=Vector2.Zero;session.Seats[first.Id]=first.Position;session.Seats[second.Id]=second.Position;
                Remember(first,second,"I greeted "+second.Name+": "+session.Opening);Remember(second,first,"I heard "+first.Name+" greet me: "+session.Opening);
                SayInSession(first,session,session.Opening,second.Id);
            }
            foreach(var id in session.Joining.ToArray())
            {
                var joining=Creatures.Find(f=>f.Id==id);if(joining==null){session.Joining.Remove(id);continue;}
                if(MoveToConversationSeat(joining,session.Seats[id],dt))
                {
                    session.Joining.Remove(id);joining.FaceTarget=ConversationFace(session,joining);joining.LastIntent="Joined the conversation.";session.LastActivity=Time;session.IdleAge=0;
                    if(session.Participants.Count>=3&&session.Lines.FirstOrDefault() is {} opening)
                        foreach(var observer in Creatures.Where(f=>opening.HeardBy?.Contains(f.Id)==true&&CanSee(f,session.Center)))Notice(observer,"gathering:"+session.Id,session.Id,"group_organized",session.FirstId,session.Center,.2f,"I heard "+(Creatures.Find(f=>f.Id==session.FirstId)?.Name??"someone")+" open a conversation and saw others join.",true,session.FirstId);
                }
            }
            foreach(var member in session.Participants.Select(id=>Creatures.Find(f=>f.Id==id)).OfType<Frong>())member.FaceTarget=ConversationFace(session,member);
            foreach(var id in session.Listeners.ToArray())
            {
                var listener=Creatures.Find(f=>f.Id==id);
                if(listener==null||listener.IsDead||listener.Held||listener.Hunger>85||listener.Energy<15||listener.Action is "explore" or "eat" or "sleep"||!(CanSee(listener,session.Center)||CanHear(listener,session.Center)))
                {if(listener!=null)LeaveConversation(id,"stopped listening");else session.Listeners.Remove(id);continue;}
                if(listener.PendingRequest==null)MoveTo(listener,session.Seats[id],dt);listener.FaceTarget=ConversationFace(session,listener);
            }
            if(session.Joining.Contains(session.NextSpeakerId)||!session.Contains(session.NextSpeakerId))
            {InvalidateConversationTurn(session);session.NextSpeakerId=SelectConversationSpeaker(session,null);}
            if(session.PresentationId!=null)
            {
                var audible=Creatures.Find(f=>f.Id==session.LastSpeakerId);
                if(audible!=null)audible.SpeechUntil=Time+1;
            }
            if(session.PresentationAge>=300){EndConversation(session,"conversation watchdog");continue;}
            if(session.PresentationId!=null||session.ComprehensionRemaining>0)continue;
            bool waiting=session.Participants.Any(id=>Creatures.Find(f=>f.Id==id)?.PendingRequest!=null);
            if(waiting)continue;
            if(session.Lines.Count>=40){EndConversation(session,"accepted output ceiling");continue;}
            if(session.IdleAge>=20){EndConversation(session,"conversation inactivity");continue;}
            // No extra inference call: close after sustained topic fatigue, not a participant-count cap.
            if(session.Lines.Count>=10&&session.Lines.TakeLast(5).Select(l=>TopicFor(l.Text)).Distinct().Count()==1&&!session.Lines.Last().Text.Contains('?'))
                EndConversation(session,"finished and parted ways");
        }
    }
    private bool MoveToConversationSeat(Frong f,Vector2 seat,float dt)
    {
        float distance=Vector2.DistanceSquared(f.Position,seat);
        if(distance<2*2){f.Velocity=Vector2.Zero;f.Route.Clear();return true;}
        if(distance<7*7&&Navigation.Clear(this,f.Position,seat)){AdvanceMotion(f,seat,dt);return false;}
        MoveTo(f,seat,dt);return false;
    }
    private Vector2 ConversationFace(ConversationState session,Frong f)
    {
        var speaker=Creatures.Find(c=>c.Id==session.LastSpeakerId&&session.Contains(c.Id));
        if(speaker!=null&&speaker.Id!=f.Id)return speaker.Position;
        var other=session.Participants.Where(id=>id!=f.Id).Select(id=>Creatures.Find(c=>c.Id==id)).OfType<Frong>().FirstOrDefault();return other?.Position??session.Center;
    }
    private void UpdateConversationPartners(ConversationState session)
    {
        foreach(var id in session.Participants)
        {var f=Creatures.Find(f=>f.Id==id);if(f==null)continue;f.ConversationPartnerId=session.LastSpeakerId!=id&&session.Contains(session.LastSpeakerId)?session.LastSpeakerId:session.Participants.FirstOrDefault(other=>other!=id);}
    }
    private bool ApplyConversationSpeech(Frong speaker,Decision decision)
    {
        var session=ConversationFor(speaker.Id,false);
        if(session==null||!ConversationReadySpeaker(speaker.Id)||decision.Action!="speak"||(decision.RecipientId is {} target&&(target==speaker.Id||!session.Contains(target)))||decision.Message is not{Length:>0 and <=120}){RejectedActions++;return false;}
        if(RepeatedSpeech(speaker,decision.Message))
        {
            speaker.RepeatedReplies++;speaker.RepetitionHint="Your last proposed reply repeated an earlier sentence. Refer to a specific memory or ask a new follow-up.";speaker.LastIntent="Looking for something new to say.";speaker.Revision++;session.NextTurnAt=Time;session.ComprehensionRemaining=.5;
            if(speaker.RepeatedReplies>=2)LeaveConversation(speaker.Id,"paused after running out of new things to say");return false;
        }
        speaker.RepeatedReplies=0;speaker.RepetitionHint="";session.ConsecutiveFailures=0;
        SayInSession(speaker,session,decision.Message,decision.RecipientId);speaker.Revision++;
        session.TurnRevision++;session.NextSpeakerId=SelectConversationSpeaker(session,decision.RecipientId);session.NextTurnAt=Time;session.EndAt=Time+20;UpdateConversationPartners(session);return true;
    }
    private Guid SelectConversationSpeaker(ConversationState session,Guid? directlyAddressed)
    {
        var candidates=session.Participants.Where(id=>id!=session.LastSpeakerId&&!session.Joining.Contains(id)).Select(id=>Creatures.Find(f=>f.Id==id&&!f.IsDead&&!f.Held)).OfType<Frong>().ToArray();
        if(candidates.Length==0)return session.Participants.FirstOrDefault(id=>!session.Joining.Contains(id));
        if(directlyAddressed is {} addressed&&candidates.Any(f=>f.Id==addressed))return addressed;
        return candidates.OrderByDescending(f=>
            Math.Min(20,Time-session.LastSpoke.GetValueOrDefault(f.Id,session.Started-6))*.12+f.Personality.Sociability*2+f.Personality.Curiosity+f.Relationships.GetValueOrDefault(session.LastSpeakerId,50)/100.0+(session.Topic=="food"?f.Hunger/100.0:0))
            .ThenBy(f=>f.Id).First().Id;
    }
    private void SayInSession(Frong speaker,ConversationState session,string speech,Guid? recipientId=null)
    {
        EncodeSpeech(speech);
        var line=new ConversationLine(speaker.Id,speech,Time,recipientId,Guid.NewGuid(),Creatures.Where(f=>f.Id==speaker.Id||CanHear(f,speaker.Position)).Select(f=>f.Id).ToList());speaker.LastSpeech=speech;speaker.SpeechUntil=Time+1;speaker.Action="converse";
        session.PresentationId=line.Id;session.PresentationSubmitted=false;session.PresentationElapsed=0;session.ComprehensionRemaining=0;session.IdleAge=0;
        session.Lines.Add(line);session.LastSpeakerId=speaker.Id;session.LastSpoke[speaker.Id]=Time;session.LastActivity=Time;session.Topic=TopicFor(speech);
        RememberAudibleSpeech(speaker,session,line);
        NoticeSocialSignals(speaker,session,line);
        if(IsNoteworthyClaim(speech))
            foreach(var listener in Creatures.Where(f=>f.Id!=speaker.Id&&CanHear(f,speaker.Position)).ToArray())LearnReport(listener.Id,speaker.Id,speech,line.Id!.Value);
        SaveRevision++;
    }
    private static bool IsNoteworthyClaim(string text)=>new[]{"dead","died","hurt","danger","fire","found","food","fish","berries","help","need","avoid","killed","attack"}.Any(word=>text.Contains(word,StringComparison.OrdinalIgnoreCase));
    private static string TopicFor(string text)=>new[]{"enjoy","prefer","favorite","like doing"}.Any(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase))?"preferences":new[]{"plan","want to","learn","make a","build"}.Any(w=>text.Contains(w,StringComparison.OrdinalIgnoreCase))?"plans":text.Contains("fishing",StringComparison.OrdinalIgnoreCase)?"fishing":text.Contains("fire",StringComparison.OrdinalIgnoreCase)||text.Contains("danger",StringComparison.OrdinalIgnoreCase)?"safety":text.Contains("dead",StringComparison.OrdinalIgnoreCase)||text.Contains("died",StringComparison.OrdinalIgnoreCase)?"a lost companion":new[]{"food","fish","berries","eat"}.Any(word=>text.Contains(word,StringComparison.OrdinalIgnoreCase))?"food":"the clearing";
    private void WriteConversationSummary(ConversationState session,Frong self,string reason)
    {
        if(!session.Summarized.Add(self.Id))return;
        int heard=session.HeardFrom.GetValueOrDefault(self.Id,0);var relevant=session.Lines.Skip(heard).Where(l=>l.HeardBy==null||l.HeardBy.Contains(self.Id)).ToArray();
        var peers=session.HistoryParticipants.Where(id=>id!=self.Id&&relevant.Any(l=>l.SpeakerId==id)).ToArray();
        if(peers.Length==0)peers=session.Participants.Where(id=>id!=self.Id).Take(1).ToArray();
        string mine=relevant.FirstOrDefault(l=>l.SpeakerId==self.Id)?.Text??"I listened";
        foreach(var otherId in peers)
        {
            var other=Creatures.Find(f=>f.Id==otherId);if(other==null)continue;string theirs=relevant.LastOrDefault(l=>l.SpeakerId==otherId)?.Text??"we exchanged greetings";
            self.Memories.Add(new(Time,other.Id,$"I talked with {other.Name}. I said: {mine}. They told me: {theirs}. Our conversation {reason}."));TrimMemories(self);
            int delta=SessionTone(theirs)+(self.Hunger>70?-1:1);self.Relationships[other.Id]=Math.Clamp(self.Relationships.GetValueOrDefault(other.Id,50)+delta,0,100);
        }
    }
    private void ReleaseConversationActor(ConversationState session,Frong self,string reason)
    {
        self.FacingDirection=PerceptionFacing(self);self.ConversationPartnerId=null;self.FaceTarget=null;self.PendingRequest=null;self.SpeechUntil=Time;self.Revision++;self.NextSocialTime=Time+25;
        if(self.IsDead||self.Held)return;
        var away=self.Position-session.Center;if(away.LengthSquared()<1)away=self.Id==session.FirstId?Vector2.UnitX:-Vector2.UnitX;
        var target=FindLand(self.Position+Vector2.Normalize(away)*65);self.Target=target;self.Route.Clear();self.Route.AddRange(Navigation.Route(this,self.Position,target));self.Action="explore";self.NextDecision=Time+3;self.LastIntent="Leaving the conversation: "+reason+".";
    }
    private void EndConversation(ConversationState session,string reason)
    {
        if(!Conversations.Remove(session))return;
        TraceConversation(session,null,ConversationCause(reason));
        foreach(var id in session.Participants){var f=Creatures.Find(f=>f.Id==id);if(f==null)continue;WriteConversationSummary(session,f,reason);ReleaseConversationActor(session,f,reason);}
        foreach(var id in session.Listeners){var f=Creatures.Find(f=>f.Id==id);if(f!=null){f.FacingDirection=PerceptionFacing(f);f.FaceTarget=null;if(f.Action=="wait")f.NextDecision=Time+.5;}}
        SaveRevision++;
    }
    private static int SessionTone(string text)
    {
        string lower=text.ToLowerInvariant();if(new[]{"hate","stupid","idiot","go away","angry"}.Any(lower.Contains))return -3;
        return new[]{"friend","thank","hello","help","nice","good"}.Any(lower.Contains)?2:1;
    }
    private static ConversationGameplaySave CaptureConversation(ConversationState c)=>new(c.Id,c.FirstId,c.SecondId,c.Started,c.Phase,c.NextSpeakerId,c.NextTurnAt,c.EndAt,c.Lines.Select(l=>l with{HeardBy=l.HeardBy?.ToList()}).ToList(),c.Opening,c.Participants.ToList(),c.Listeners.ToList(),c.Joining.ToList(),c.Seats.Select(p=>new ConversationSeatSave(p.Key,p.Value.X,p.Value.Y)).ToList(),new(c.LastSpoke),c.LastSpeakerId,c.Topic,c.LastActivity,c.Center.X,c.Center.Y,c.HistoryParticipants.ToList(),new(c.HeardFrom),c.Summarized.ToList());
    private void RestoreConversations(List<ConversationGameplaySave> saved)
    {
        var sessions=new List<ConversationState>();var assigned=new HashSet<Guid>();var ids=new HashSet<Guid>();
        foreach(var c in saved)
        {
            if(c==null||c.Lines==null||c.Id==Guid.Empty||!ids.Add(c.Id))throw new InvalidDataException("Invalid conversation identity.");
            var participants=c.Participants??[c.FirstId,c.SecondId];var listeners=c.Listeners??[];var history=c.HistoryParticipants??participants;
            bool known(Guid id)=>Creatures.Any(f=>f.Id==id);
            if(participants.Count<2||participants.Count>16||participants.Distinct().Count()!=participants.Count||listeners.Count>32||listeners.Distinct().Count()!=listeners.Count||participants.Intersect(listeners).Any()||participants.Concat(listeners).Any(id=>!known(id)||assigned.Contains(id)||Creatures.First(f=>f.Id==id).IsDead)||history.Count>1000||history.Distinct().Count()!=history.Count||history.Any(id=>!known(id))||participants.Any(id=>!history.Contains(id))||c.Phase is not("approach" or "talk")||!double.IsFinite(c.Started)||!double.IsFinite(c.NextTurnAt)||!double.IsFinite(c.EndAt)||c.Started<0||c.Started>Time+.01||c.NextTurnAt<0||c.EndAt<c.Started||!participants.Contains(c.NextSpeakerId)||c.Opening is not{Length:>0 and <=120}||c.Lines.Count>64||c.Lines.Any(l=>l==null||!double.IsFinite(l.Time)||l.Time<0||l.Time>Time+.01||l.Text is not{Length:>0 and <=120}||!history.Contains(l.SpeakerId)||(l.RecipientId is {} recipient&&!history.Contains(recipient))))throw new InvalidDataException("Invalid group conversation state.");
            if(c.Lines.Any(l=>l.Id==Guid.Empty)||c.Lines.Where(l=>l.Id.HasValue).Select(l=>l.Id).Distinct().Count()!=c.Lines.Count(l=>l.Id.HasValue))throw new InvalidDataException("Duplicate public message identity.");
            if(c.Lines.Any(l=>l.HeardBy!=null&&(l.HeardBy.Count>10000||l.HeardBy.Distinct().Count()!=l.HeardBy.Count||l.HeardBy.Any(id=>!known(id)))))throw new InvalidDataException("Invalid speech audience.");
            var first=Creatures.Find(f=>f.Id==c.FirstId);var second=Creatures.Find(f=>f.Id==c.SecondId);if(first==null||second==null||first.Id==second.Id)throw new InvalidDataException("Invalid conversation founders.");
            var session=new ConversationState(c.Id,c.FirstId,c.SecondId,c.Started){Phase=c.Phase,NextSpeakerId=c.NextSpeakerId,NextTurnAt=Time,EndAt=Math.Max(Time+1,c.EndAt),ComprehensionRemaining=c.Phase=="talk"?.6:0,Opening=c.Opening,Center=c.CenterX.HasValue&&c.CenterY.HasValue?new(c.CenterX.Value,c.CenterY.Value):(first.Position+second.Position)*.5f,LastSpeakerId=c.LastSpeakerId??c.Lines.LastOrDefault()?.SpeakerId??c.FirstId,Topic=c.Topic??TopicFor(c.Opening),LastActivity=c.LastActivity??c.Started};
            if(!float.IsFinite(session.Center.X)||!float.IsFinite(session.Center.Y)||!double.IsFinite(session.LastActivity)||session.LastActivity<0||session.LastActivity>Time+.01||session.Topic.Length>120||!history.Contains(session.LastSpeakerId))throw new InvalidDataException("Invalid conversation topic or location.");
            session.Participants.Clear();session.Participants.AddRange(participants);session.Listeners.AddRange(listeners);session.HistoryParticipants.Clear();session.HistoryParticipants.AddRange(history);session.HeardFrom.Clear();
            if(c.Joining!=null){if(c.Joining.Distinct().Count()!=c.Joining.Count||c.Joining.Any(id=>!participants.Contains(id)))throw new InvalidDataException("Invalid approaching participants.");session.Joining.UnionWith(c.Joining);}
            if(c.Seats!=null)foreach(var seat in c.Seats){if(seat==null||!participants.Concat(listeners).Contains(seat.Id)||!float.IsFinite(seat.X)||!float.IsFinite(seat.Y)||!session.Seats.TryAdd(seat.Id,new(seat.X,seat.Y)))throw new InvalidDataException("Invalid conversation seats.");}
            foreach(var id in participants.Concat(listeners)){session.Seats.TryAdd(id,Creatures.First(f=>f.Id==id).Position);session.HeardFrom[id]=c.HeardFrom?.GetValueOrDefault(id,0)??0;if(session.HeardFrom[id]<0||session.HeardFrom[id]>c.Lines.Count)throw new InvalidDataException("Invalid heard transcript range.");assigned.Add(id);}
            if(c.LastSpoke!=null)foreach(var spoke in c.LastSpoke){if(!history.Contains(spoke.Key)||!double.IsFinite(spoke.Value)||spoke.Value<0||spoke.Value>Time+.01)throw new InvalidDataException("Invalid speaker timing.");session.LastSpoke[spoke.Key]=spoke.Value;}
            if(c.Summarized!=null){if(c.Summarized.Any(id=>!history.Contains(id)))throw new InvalidDataException("Invalid summarized participant.");session.Summarized.UnionWith(c.Summarized);}
            session.Lines.AddRange(c.Lines.Select(l=>l with{HeardBy=l.HeardBy?.ToList()}));sessions.Add(session);
        }
        Conversations.Clear();Conversations.AddRange(sessions);
        foreach(var session in sessions){foreach(var id in session.Participants){var f=Creatures.First(f=>f.Id==id);f.Action="converse";f.SpeechUntil=Time;}UpdateConversationPartners(session);TraceConversation(session,null,"reload_interruption");}
        foreach(var f in Creatures.Where(f=>f.ConversationPartnerId!=null&&!Conversations.Any(c=>c.Contains(f.Id)))){f.ConversationPartnerId=null;f.FaceTarget=null;if(!f.IsDead)f.Action="wait";}
    }
}
