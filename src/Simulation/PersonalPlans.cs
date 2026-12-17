using System.Numerics;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;
using Fronglet.Inference;
namespace Fronglet.Simulation;

public sealed record ConversationReflection(Guid ActorId,Guid SessionId,Guid? PeerId,string Transcript,string Promise,float PeerX,float PeerY,double Created,int Attempts=0,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]Guid? PromiseMessageId=null);
public sealed record PersonalPlan(Guid Id,Guid ActorId,Guid RecipientId,string Goal,string Phase,string Status,string FoodKind,int FoodId,float FoodX,float FoodY,float PeerX,float PeerY,int Gathered,int Eaten,int Given,double Created,double Deadline,string Note,double SearchUntil=0,string FollowupState="none",Guid? FollowupConversationId=null,[property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]PracticalPledge? Pledge=null);
// Source facts and the optional exchange receipt are bounded and persist in the existing v3 plan slot.
public sealed record PracticalPledge(Guid MessageId,Guid? OfferId=null,string Receipt="none",int Retargets=0);
public sealed partial class SimulationWorld
{
    // Controls creation only. A real admitted plan survives disabling the experiment or restoring the save.
    public bool PracticalPlansEnabled {get;set;}
    private const string PracticalGoal="offer_promised_portion";
    private readonly Dictionary<Guid,ConversationReflection> _reflections=[];
    private readonly Dictionary<Guid,PersonalPlan> _plans=[];
    public PersonalPlan? PlanFor(Guid actorId)=>_plans.GetValueOrDefault(actorId);
    internal bool HasActivePlan(Guid actorId)=>_plans.TryGetValue(actorId,out var p)&&p.Status is "active" or "paused";
    // This guard only offers a possible intent to the model. The model still has
    // to choose it, and every physical step is validated by the simulation.
    internal static bool IsFoodPromise(string own,string transcript)=>
        Regex.IsMatch(own,@"\b(?:i['’]ll|i will|let me|i can)\s+(?:go\s+)?(?:get|gather|bring|find|collect|fetch)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&
        Regex.IsMatch(own+" "+transcript,@"\b(?:food|berries|apple|apples|fish|bread|mushrooms?|stew|hungry)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&
        (!Regex.IsMatch(own,@"\b(?:timber|wood|stones?|rocks?|axes?|weapons?|rods?|houses?|hall|tools?)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)||Regex.IsMatch(own,@"\b(?:food|berries|apples?|fish|bread|mushrooms?|stew)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))&&
        !Regex.IsMatch(own,@"\bget\s+hungry\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&
        !(own.TrimEnd().EndsWith('?')&&Regex.IsMatch(own,@"^\s*i can\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant));
    private void QueueConversationReflection(ConversationState session,Frong self,ConversationLine[] relevant)
    {
        if(self.IsDead||relevant.Length==0)return;
        var selected=new List<ConversationLine>();int size=0;foreach(var line in relevant.Reverse().Take(12)){int cost=line.Text.Length+(Creatures.Find(f=>f.Id==line.SpeakerId)?.Name.Length??7)+6;if(size+cost>3800)break;selected.Insert(0,line);size+=cost;}var lines=selected.ToArray();
        string transcript=string.Join("\n",lines.Select(l=>(l.SpeakerId==self.Id?"Me":Creatures.Find(f=>f.Id==l.SpeakerId)?.Name??"Someone")+": "+l.Text));
        var promise=lines.LastOrDefault(l=>l.SpeakerId==self.Id&&IsFoodPromise(l.Text,transcript));
        var peer=promise?.RecipientId is {} recipient?Creatures.Find(f=>f.Id==recipient):session.HistoryParticipants.Count==2?Creatures.Find(f=>f.Id==session.HistoryParticipants.First(id=>id!=self.Id)):null;
        // A group-wide promise has no invented single recipient. An addressed
        // promise can target that peer only if they actually heard this turn.
        if(peer!=null&&((!PracticalPlansEnabled||CanSee(self,peer.Position))&&peer.IsDead||promise?.WasHeardBy(peer.Id)!=true))peer=null;
        bool withdrawn=PracticalPlansEnabled&&promise!=null&&peer!=null&&PromisedKind(promise.Text) is {} promised&&
            lines.Skip(Array.IndexOf(lines,promise)+1).Any(l=>Withdrawal(l,self.Id,peer.Id,promised));
        var lastKnown=peer!=null&&CanSee(self,peer.Position)?peer.Position:peer!=null&&self.Beliefs.TryGetValue(peer.Id,out var belief)?new Vector2(belief.X,belief.Y):session.Center;
        if(!CanWalk(lastKnown))lastKnown=self.Position;
        _reflections[self.Id]=new(self.Id,session.Id,peer?.Id,transcript,promise?.Text??"",lastKnown.X,lastKnown.Y,Time,PromiseMessageId:PracticalPlansEnabled&&!withdrawn&&promise is {Delivery:"delivered",Id: {} message,HeardBy: {} heard}&&peer!=null&&heard.Contains(peer.Id)&&promise.RecipientId==peer.Id?message:null);
    }
    private DecisionContext CaptureConversationReflection(Frong self,ConversationReflection job)
    {
        var goals=new List<string>{"remember"};
        if(PracticalPlansEnabled&&job.Promise.Length!=0)
        {
            if(CanStartPledge(self,job,out _,out _))goals.Add(PracticalGoal);
            string choice=goals.Count==2?"You said you would bring the specified portion to the addressee. You can try to collect it and offer it; the recipient may decline, and nothing has changed hands. Or choose remember.":"No actionable verified food pledge. Choose remember.";
            return new(self.Id,Guid.NewGuid(),self.Revision,self.Hunger,self.Energy,self.Position,null,self.Position,ModelProfile:self.ModelProfile,Name:self.Name,ReviewContext:"Delivered transcript:\n"+job.Transcript+"\n"+choice,ReviewGoals:goals,PlanningKey:job.SessionId.ToString(),SummaryMode:true);
        }
        if(job.PeerId!=null&&IsFoodPromise(job.Promise,job.Transcript)&&!HasActivePlan(self.Id)&&!HasActiveHallProvision(self.Id)&&KnownFoodForPlan(self)!=null)goals.Add("gather_food_for_peer");
        return new(self.Id,Guid.NewGuid(),self.Revision,self.Hunger,self.Energy,self.Position,null,self.Position,ModelProfile:self.ModelProfile,Name:self.Name,ReviewContext:"Delivered transcript:\n"+job.Transcript+"\nOwn possible commitment: "+job.Promise+"\nFood plan: gather two portions, eat one if needed, bring one to "+(Creatures.Find(f=>f.Id==job.PeerId)?.Name??"nobody")+". Choose this only to fulfill your own explicit commitment. Otherwise remember.",ReviewGoals:goals,PlanningKey:job.SessionId.ToString(),SummaryMode:true);
    }
    private Food? KnownFoodForPlan(Frong self)=>Foods.Where(f=>f.Portions>=2&&CanSee(self,f.Position)&&CanWalk(f.Position)&&self.PersonalInventory.CanAdd(f.Kind,2)).OrderBy(f=>Vector2.DistanceSquared(f.Position,self.Position)).FirstOrDefault();
    private bool ApplyConversationReflection(Frong self,DecisionResult result)
    {
        if(!_reflections.TryGetValue(self.Id,out var job)||job.SessionId.ToString()!=result.Context.PlanningKey)return false;
        var d=result.Decision;self.NextDecision=Time+.5;
        if(result.Error!=null||d.Action!="reflect"||d.ReflectionSummary is not{Length:>0 and <=480}||result.Context.ReviewGoals?.Contains(d.ReflectionGoal??"")!=true)
        {
            if(job.Attempts==0)_reflections[self.Id]=job with{Attempts=1};else _reflections.Remove(self.Id);return false;
        }
        _reflections.Remove(self.Id);
        if(PracticalPlansEnabled&&job.Promise.Length!=0)
        {
            // Generated reflection is no receipt. Keep the audible promise attributed, not its invented summary.
            if(job.PromiseMessageId.HasValue&&job.PeerId.HasValue&&PromisedKind(job.Promise)!=null)
                self.Memories.Add(new(Time,job.PeerId.Value,"What I said (not a completed transfer): "+job.Promise));
            if(d.ReflectionGoal==PracticalGoal)StartPracticalPledge(self,job);
        }
        else self.Memories.Add(new(Time,job.PeerId??Guid.Empty,"After our conversation, I remembered: "+d.ReflectionSummary));
        TrimMemories(self);
        if(!PracticalPlansEnabled&&d.ReflectionGoal=="gather_food_for_peer"&&job.PeerId is {} peer&&IsFoodPromise(job.Promise,job.Transcript))StartFoodPlan(self.Id,peer,job.PeerX,job.PeerY);
        self.Revision++;SaveRevision++;return true;
    }
    // Deliberately narrow: a speaker must make an unqualified, singular, first-person pledge.
    // Unknown quantities, hypothetical offers, quotes and unqualified "fish" do not authorize a transfer.
    private static readonly Regex ConcretePledge=new(@"^\s*I(?:['’]ll| will)\s+(?:bring|fetch|gather|collect|get|find)\s+(?<front>you\s+)?(?:one|a|an)\s+(?<kind>apple|mushroom|berries|bread|stew|cooked fish|raw fish)(?<back>\s+(?:for|to)\s+you)?\s*[.!]?\s*$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(40));
    internal static string? PromisedKind(string own)
    {
        if(own.Length is 0 or >320)return null;
        var match=ConcretePledge.Match(own);return match.Success&&(match.Groups["front"].Success||match.Groups["back"].Success)?match.Groups["kind"].Value.ToLowerInvariant().Replace(' ','_'):null;
    }
    private static readonly Regex WithdrawnPledge=new(@"^\s*(?<who>I (?:won't|will not|can't|cannot) bring you|(?:no thanks,? )?I (?:do not|don['’]t) want) (?:the |that |your |one |an? )?(?<kind>apple|mushroom|berries|bread|stew|cooked fish|raw fish)[.!]?\s*$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(40));
    private static bool Withdrawal(ConversationLine line,Guid actor,Guid peer,string kind)
    {
        if(line.Text.Length>320||line.Delivery!="delivered"||line.Id is not {} id||id==Guid.Empty||line.HeardBy==null||!line.HeardBy.Contains(actor)||!line.HeardBy.Contains(peer))return false;
        var m=WithdrawnPledge.Match(line.Text);if(!m.Success||m.Groups["kind"].Value.Replace(' ','_').ToLowerInvariant()!=kind)return false;
        return m.Groups["who"].Value.Contains("bring you",StringComparison.OrdinalIgnoreCase)
            ? line.SpeakerId==actor&&line.RecipientId==peer : line.SpeakerId==peer&&line.RecipientId==actor;
    }
    private Food[] PracticalSources(Frong a,string kind,int needed,int? exclude=null)
    {
        // At most four reachable visible source candidates. A server-side kitchen job is not a ration.
        var found=new List<Food>(2);int units=0;
        foreach(var f in Foods.Where(f=>f.Id!=exclude&&f.Kind==kind&&f.Portions>=1&&CanSee(a,f.Position)&&CanWalk(f.Position))
            .OrderBy(f=>Vector2.DistanceSquared(a.Position,f.Position)).ThenBy(f=>f.Id).Take(4))
        {
            if(Vector2.DistanceSquared(a.Position,f.Position)>20*20&&Navigation.Route(this,a.Position,f.Position).Count==0)continue;
            found.Add(f);units+=Math.Min(needed,(int)f.Portions);if(units>=needed)break;
        }
        return units>=needed?found.ToArray():[];
    }
    private bool CanStartPledge(Frong a,ConversationReflection job,out string kind,out Food? first)
    {
        first=null;kind=PromisedKind(job.Promise)??"";
        if(!PracticalPlansEnabled||kind==""||(job.PromiseMessageId==null||job.PromiseMessageId==Guid.Empty)||job.ActorId!=a.Id||job.PeerId is not {} pid||a.Id==pid||
           !Creatures.Any(f=>f.Id==pid)||a.IsDead||a.Held||a.Bleeding>0||a.DeathResponse!=null||a.Hunger>=75||a.Energy<=25||
           HasActivePlan(a.Id)||HasActiveHallProvision(a.Id)||_plans.GetValueOrDefault(a.Id)?.Pledge?.MessageId==job.PromiseMessageId||
           !CanWalk(new(job.PeerX,job.PeerY))||!a.PersonalInventory.CanAdd(kind,2))return false;
        first=PracticalSources(a,kind,2).FirstOrDefault();return first!=null;
    }
    private bool StartPracticalPledge(Frong a,ConversationReflection job)
    {
        if(!CanStartPledge(a,job,out string kind,out Food? first))return false;
        var part=first!;var pid=job.PeerId!.Value;
        LeaveConversation(a.Id,"left to look for promised food");ReleaseSettlementGoal(a,false);_friendVisits.Remove(a.Id);a.ActiveTreeId=null;a.WorkProgress=0;
        _plans[a.Id]=new(Guid.NewGuid(),a.Id,pid,PracticalGoal,"gather","active",kind,part.Id,part.Position.X,part.Position.Y,job.PeerX,job.PeerY,0,0,0,Time,Time+180,
            $"Gather two {kind} portions; offer one to {Creatures.First(f=>f.Id==pid).Name}. Their consent is still needed.",Pledge:new(job.PromiseMessageId!.Value));
        a.PendingRequest=null;a.Revision++;a.Action="plan";a.Route.Clear();a.LastIntent=_plans[a.Id].Note;SaveRevision++;return true;
    }
    private bool StepPracticalGather(Frong a,PersonalPlan p,float dt)
    {
        if(!MovePlan(a,new(p.FoodX,p.FoodY),dt,p))return true;
        int need=2-p.Gathered;
        var source=Foods.Find(f=>f.Id==p.FoodId&&f.Kind==p.FoodKind&&f.Position==new Vector2(p.FoodX,p.FoodY));
        int quantity=source==null?0:Math.Min(need,(int)source.Portions);
        if(quantity>0&&TakeFood(a.Id,p.FoodId,quantity))
        {
            p=p with{Gathered=p.Gathered+quantity};need-=quantity;
            if(need==0){UpdatePlan(a,p with{Phase="eat",Note=$"Gathered two real {p.FoodKind} portions; no portion shared yet."});return true;}
        }
        if(p.Pledge!.Retargets<2&&PracticalSources(a,p.FoodKind,need,p.FoodId).FirstOrDefault() is {} alt)
        {
            a.Route.Clear();UpdatePlan(a,p with{FoodId=alt.Id,FoodX=alt.Position.X,FoodY=alt.Position.Y,Pledge=p.Pledge with{Retargets=p.Pledge.Retargets+1},Note=$"Collected {p.Gathered} of two {p.FoodKind} portions; going to another visible source."});return true;
        }
        StopPlan(a,p,$"Could not collect two {p.FoodKind} portions; gathered {p.Gathered}. No portion was delivered.");return true;
    }
    private static bool SameOffer(PersonalPlan p,TradeOffer o)=>p.Pledge?.OfferId==o.Id&&o.SenderId==p.ActorId&&o.RecipientId==p.RecipientId&&o.GiveKind==p.FoodKind&&o.GiveQuantity==1&&o.WantKind==""&&o.WantQuantity==0;
    private bool SyncPledgeReceipt(Frong a,PersonalPlan p)
    {
        if(p.Pledge is not {OfferId:{} id,Receipt:"pending"} meta||p.Given!=0)return false;
        var o=_tradeOffers.Find(v=>v.Id==id);bool matched=o!=null&&SameOffer(p,o);
        if(matched&&o!.Status=="pending")return false;
        var recipient=Creatures.Find(f=>f.Id==p.RecipientId);string name=recipient?.Name??"my companion";
        if(matched&&o!.Status=="accepted")
        {
            string note=$"{name} accepted my offer of one {p.FoodKind}; one portion changed hands.";
            a.Memories.Add(new(Time,p.RecipientId,note));TrimMemories(a);
            UpdatePlan(a,p with{Given=1,Phase="talk",Pledge=meta with{Receipt="accepted"},FollowupState="waiting",Note=note});return true;
        }
        string receipt=matched&&o!.Status is "rejected" or "cancelled" or "expired"?o.Status:"unconfirmed";
        string text=receipt switch{"rejected"=>$"{name} declined the {p.FoodKind}; nothing changed hands.","expired"=>"My offer expired without a transfer.","cancelled"=>"My offer was cancelled without a transfer.",_=>"I could not verify what happened to my offer; I cannot claim delivery."};
        UpdatePlan(a,p with{Status="failed",Pledge=meta with{Receipt=receipt},Note=text});
        if(a.Action=="plan")Finish(a);return true;
    }
    // Called after the engine has committed an ordinary accept/decline action. No DB/LLM call or item mutation here.
    public void ObservePracticalOfferDecision(EconomyOption option)
    {
        if(option.Action is not ("accept" or "reject")||option.TargetId is not {} id)return;
        var offer=_tradeOffers.Find(o=>o.Id==id);
        if(offer!=null&&_plans.TryGetValue(offer.SenderId,out var p)&&p.Pledge?.OfferId==id&&Creatures.Find(f=>f.Id==p.ActorId) is {} a)SyncPledgeReceipt(a,p);
    }
    public string PlanOutcomeFor(Guid actorId,Guid? conversationPeer)
    {
        if(!_plans.TryGetValue(actorId,out var p)||Time-p.Created>=240)return "";
        if(p.Pledge==null)return p.Status=="completed"?p.Note:"";
        if(conversationPeer!=p.RecipientId)return "";
        // Reconstruct from admitted counters/receipt; persisted inspector prose, speech and generated
        // summaries are not proof. Only this specific partner receives the ledger result.
        string food=p.FoodKind.Replace('_',' ');
        if(p.Given==1&&p.Pledge.Receipt=="accepted")return $"Pledge outcome: My intended companion accepted one {food} from me; one portion actually transferred.";
        if(p.Status!="failed")return "";
        return p.Pledge.Receipt switch
        {
            "rejected"=>$"Pledge outcome: My intended companion declined the {food}; no portion changed hands.",
            "expired"=>$"Pledge outcome: My offer of {food} expired; no portion changed hands.",
            "cancelled"=>$"Pledge outcome: My offer of {food} was cancelled; no portion changed hands.",
            "unconfirmed"=>"Pledge outcome: I cannot verify what happened to my offer; I cannot claim delivery.",
            _=>$"Pledge outcome: I did not finish delivering the {food}; gathered {p.Gathered} of two portions, none transferred."
        };
    }
    private void RestorePracticalPlan(PersonalPlan p)
    {
        var t=p.Pledge!;
        if(p.Id==Guid.Empty||p.ActorId==p.RecipientId||!Creatures.Any(f=>f.Id==p.ActorId)||!Creatures.Any(f=>f.Id==p.RecipientId)||
           t.MessageId==Guid.Empty||t.OfferId==Guid.Empty||t.Retargets is <0 or >2||p.Goal!=PracticalGoal||
           p.Status is not("active" or "paused" or "failed" or "completed")||p.Phase is not("gather" or "eat" or "return" or "search" or "talk" or "done")||
           (p.Status=="completed")!=(p.Phase=="done")||p.Status is "active" or "paused"&&!Creatures.Any(f=>f.Id==p.ActorId&&!f.IsDead)||
           !ItemCatalog.IsFood(p.FoodKind)||p.FoodId<0||!CanWalk(new(p.FoodX,p.FoodY))||!CanWalk(new(p.PeerX,p.PeerY))||
           p.Gathered is <0 or >2||p.Eaten is <0 or >1||p.Given is <0 or >1||p.Eaten+p.Given>p.Gathered||
           p.Phase=="gather"&&p.Gathered==2||p.Phase!="gather"&&p.Gathered!=2||p.Phase is "gather" or "eat"&&p.Eaten!=0||p.Status=="failed"&&p.Given!=0||
           t.OfferId!=null&&p.Gathered!=2||
           !double.IsFinite(p.Created)||!double.IsFinite(p.Deadline)||p.Created<0||p.Created>Time+.01||p.Deadline!=p.Created+180||
           !double.IsFinite(p.SearchUntil)||p.SearchUntil<0||p.SearchUntil>p.Deadline||p.Phase=="search"&&p.SearchUntil==0||
           t.Receipt is not("none" or "pending" or "accepted" or "rejected" or "expired" or "cancelled" or "unconfirmed")||
           (t.OfferId==null)!=(t.Receipt=="none")||(t.Receipt=="accepted")!=(p.Given==1)||(p.Phase is "talk" or "done")!=(p.Given==1)||
           t.Receipt=="pending"&&(p.Phase!="return"||p.Status is not("active" or "paused"))||t.Receipt is "rejected" or "expired" or "cancelled" or "unconfirmed"&&p.Status!="failed"||
           p.FollowupState is not("none" or "waiting" or "requested" or "admitted" or "spoken" or "unavailable")||
           (p.FollowupState!="none")!=(p.Given==1)||p.FollowupState is "admitted" or "spoken"&&p.FollowupConversationId==null||
           p.FollowupConversationId==Guid.Empty||p.FollowupConversationId!=null&&p.Given!=1||p.Note is not{Length:<=600}||!_plans.TryAdd(p.ActorId,p))
            throw new InvalidDataException("Invalid practical food pledge.");
    }
    // Cross-ledger check after the pre-existing restore order has materialized economic offers.
    public void ValidatePracticalOffersAfterLoad()
    {
        foreach(var p in _plans.Values.Where(p=>p.Pledge?.OfferId!=null).ToArray())
        {
            var t=p.Pledge!;var o=_tradeOffers.Find(o=>o.Id==t.OfferId);
            if(o==null&&t.Receipt!="pending")continue; // bounded historic economy ledger may compact settled offers
            if(o==null||!SameOffer(p,o)||t.Receipt!="pending"&&t.Receipt!="unconfirmed"&&t.Receipt!=o.Status)
                throw new InvalidDataException("Practical pledge does not match the saved economic offer.");
            if(t.Receipt=="pending")SyncPledgeReceipt(Creatures.First(f=>f.Id==p.ActorId),p);
        }
    }

    internal bool StartFoodPlan(Guid actorId,Guid recipientId,float peerX,float peerY)
    {
        var self=Creatures.Find(f=>f.Id==actorId);var peer=Creatures.Find(f=>f.Id==recipientId);
        if(self==null||peer==null||self==peer||self.IsDead||peer.IsDead||self.Held||self.Bleeding>0||HasActivePlan(actorId)||HasActiveHallProvision(actorId)||!CanWalk(new(peerX,peerY)))return false;
        var food=KnownFoodForPlan(self);if(food==null||Navigation.Route(this,self.Position,food.Position).Count==0)return false;
        LeaveConversation(self.Id,"left to gather promised food");ReleaseSettlementGoal(self,false);_friendVisits.Remove(self.Id);self.ActiveTreeId=null;self.WorkProgress=0;
        _plans[self.Id]=new(Guid.NewGuid(),self.Id,recipientId,"gather_food_for_peer","gather","active",food.Kind,food.Id,food.Position.X,food.Position.Y,peerX,peerY,0,0,0,Time,Time+180,"Gather two portions, then return and share one.");
        self.PendingRequest=null;self.Revision++;self.Action="plan";self.Route.Clear();self.LastIntent="Keeping my promise to gather food for "+peer.Name+".";SaveRevision++;return true;
    }
    private void UpdatePlan(Frong self,PersonalPlan plan)
    {
        if(plan.Pledge!=null&&!plan.Note.StartsWith("Pledge to ",StringComparison.Ordinal))
        {
            string target=Creatures.Find(f=>f.Id==plan.RecipientId)?.Name??"companion";
            plan=plan with{Note=$"Pledge to {target} ({plan.RecipientId.ToString("N")[..6]}): one {plan.FoodKind.Replace('_',' ')}. "+plan.Note};
        }
        _plans[self.Id]=plan;self.LastIntent=plan.Note;SaveRevision++;
    }
    private void StopPlan(Frong self,PersonalPlan plan,string note)
    {
        if(plan.Pledge is {OfferId: {} offerId, Receipt:"pending"} terms&&plan.Given==0)
        {
            SyncPledgeReceipt(self,plan);
            plan=_plans[self.Id];if(plan.Status=="failed")return;
            if(plan.Given==0)
            {
                CancelOffer(self.Id,offerId);
                plan=plan with{Pledge=terms with{Receipt="cancelled"}};
            }
        }
        // Giving is an irreversible successful transfer. A later social failure
        // changes only the follow-up outcome, never the fulfilled promise.
        UpdatePlan(self,plan.Given==1?plan with{Status="completed",Phase="done",FollowupState="unavailable",Note=plan.Note+" Follow-up unavailable: "+note}:plan with{Status="failed",Note=note});if(self.Action=="plan")Finish(self);
    }
    private void RecordPromiseFollowup(ConversationState session,ConversationLine line)
    {
        // The two actual interlocutors can withdraw before acceptance; a bystander, hearsay, an unheard line,
        // or a comment about some other food cannot revoke somebody else's commitment.
        if(line.RecipientId is {} other)
        {
            foreach(var owner in new[]{line.SpeakerId,other})
                if(_plans.TryGetValue(owner,out var active)&&active.Pledge!=null&&active.Given==0&&HasActivePlan(owner)&&
                   Withdrawal(line,owner,active.RecipientId,active.FoodKind)&&Creatures.Find(f=>f.Id==owner) is {} holder)
                    StopPlan(holder,active,line.SpeakerId==owner?"I withdrew my pledge before delivery.":"My companion told me they no longer wanted that food.");
        }
        if(!_plans.TryGetValue(line.SpeakerId,out var plan)||plan.Given!=1||plan.FollowupConversationId!=session.Id||plan.FollowupState!="admitted"||!line.WasHeardBy(plan.RecipientId))return;
        var self=Creatures.Find(f=>f.Id==line.SpeakerId);if(self!=null)UpdatePlan(self,plan with{FollowupState="spoken",Note=plan.Note+" My companion heard my follow-up."});
    }
    private void ClosePromiseFollowups(ConversationState session,Guid? departing=null)
    {
        foreach(var plan in _plans.Values.Where(p=>p.FollowupConversationId==session.Id&&p.FollowupState=="admitted"&&(!departing.HasValue||p.ActorId==departing||p.RecipientId==departing)).ToArray())
        {
            var actor=Creatures.Find(f=>f.Id==plan.ActorId);if(actor!=null)UpdatePlan(actor,plan with{FollowupState="unavailable",Note=plan.Note+" Follow-up ended before my companion heard me."});
        }
    }
    private bool StepPersonalPlan(Frong self,float dt)
    {
        if(!_plans.TryGetValue(self.Id,out var plan)||plan.Status is not("active" or "paused"))return false;
        if(plan.Pledge is {Receipt:"pending"}&&SyncPledgeReceipt(self,plan))return true;
        if(self.IsDead){StopPlan(self,plan,"I died before completing this promise.");return false;}
        var peer=Creatures.Find(f=>f.Id==plan.RecipientId);bool seen=peer!=null&&CanSee(self,peer.Position);
        if(Time>plan.Deadline||peer==null||seen&&peer.IsDead){StopPlan(self,plan,seen&&peer?.IsDead==true?"I saw that my companion died.":"I could not finish this promise in time.");return false;}
        if(self.Held||self.Bleeding>0||self.DeathResponse!=null||self.Hunger>=85||self.Energy<=20||self.Action=="sleep"&&self.Energy<70||self.PendingRequest!=null||ConversationFor(self.Id)!=null)
        {
            bool withdrawn=plan.Pledge is{Receipt:"pending",OfferId:{} id}&&CancelOffer(self.Id,id);
            if(withdrawn)plan=plan with{Pledge=plan.Pledge! with{OfferId=null,Receipt="none"}};
            if(plan.Status!="paused"||withdrawn)UpdatePlan(self,plan with{Status="paused",Note=withdrawn?"I withdrew the unaccepted offer while caring for myself; nothing transferred.":plan.Given==1?"I already delivered the promised portion. Follow-up paused for safety or care.":"Promise paused for safety, care or an ongoing conversation."});if(self.Action=="plan")Finish(self);return false;}
        if(plan.Status=="paused")UpdatePlan(self,plan=plan with{Status="active",Note=plan.Given>0?"Food delivered; seeking a follow-up conversation.":"Returning to my food promise."});
        self.Action="plan";self.NextDecision=Time+1;
        if(plan.Pledge is {Receipt:"pending"})return true; // one pending physical offer, never a second request.
        if(plan.Phase=="gather")
        {
            if(plan.Pledge!=null)return StepPracticalGather(self,plan,dt);
            var at=new Vector2(plan.FoodX,plan.FoodY);if(!MovePlan(self,at,dt,plan))return true;
            if(!TakeFood(self.Id,plan.FoodId,2)){StopPlan(self,plan,"The food was gone or I could not carry two portions.");return true;}
            UpdatePlan(self,plan with{Gathered=2,Phase="eat",Note="I gathered two actual portions of "+plan.FoodKind+"."});return true;
        }
        if(plan.Phase=="eat")
        {
            bool eaten=self.Hunger>15&&ConsumeCarriedFood(self.Id,plan.FoodKind);
            UpdatePlan(self,plan with{Eaten=eaten?1:0,Phase="return",Note=eaten?"I ate one portion; one remains for my companion.":"I kept both portions and will bring one to my companion."});return true;
        }
        if(plan.Phase=="search")
        {
            if(seen){UpdatePlan(self,plan with{Phase="return",PeerX=peer!.Position.X,PeerY=peer.Position.Y,Note="I found my companion after looking around."});return true;}
            if(Time>=plan.SearchUntil){StopPlan(self,plan,"I looked around their last known location but could not find my companion.");return true;}
            // Look around locally instead of tracking a hidden creature through
            // world truth. The same saved deadline resumes the scan on reload.
            self.FaceTarget=null;double angle=(1-(plan.SearchUntil-Time)/6)*Math.PI*2;
            self.FacingDirection=new((float)Math.Cos(angle),(float)Math.Sin(angle));self.Velocity=Vector2.Zero;self.Route.Clear();return true;
        }
        var destination=new Vector2(plan.PeerX,plan.PeerY);
        if(seen){destination=peer!.Position;if(Vector2.DistanceSquared(destination,new(plan.PeerX,plan.PeerY))>16)UpdatePlan(self,plan=plan with{PeerX=destination.X,PeerY=destination.Y});}
        if(plan.Phase=="return")
        {
            if(!MovePlan(self,destination,dt,plan))return true;
            if(!seen){UpdatePlan(self,plan with{Phase="search",SearchUntil=Math.Min(Time+6,plan.Deadline),Note="Looking around my companion's last known location."});return true;}
            if(peer!.IsDead||peer.Held){StopPlan(self,plan,"My companion could not receive the food.");return true;}
            if(plan.Pledge!=null)
            {
                var offer=ProposeTrade(self.Id,peer.Id,plan.FoodKind,1,"",0);
                if(offer==null){StopPlan(self,plan,"The correctly addressed portion could not be offered; no transfer was confirmed.");return true;}
                UpdatePlan(self,plan with{Pledge=plan.Pledge with{OfferId=offer.Id,Receipt="pending"},Note=$"Offered one {plan.FoodKind} to {peer.Name}; awaiting their decision. Nothing transferred."});return true;
            }
            if(!GiveItem(self.Id,peer.Id,plan.FoodKind,1)){StopPlan(self,plan,"I could not transfer the promised portion. I kept my remaining food.");return true;}
            string outcome="I gave "+peer.Name+" one "+plan.FoodKind+" after gathering two"+(plan.Eaten==1?" and eating one":"")+".";
            self.Memories.Add(new(Time,peer.Id,outcome));peer.Memories.Add(new(Time,self.Id,self.Name+" brought me one "+plan.FoodKind+" as promised."));TrimMemories(self);TrimMemories(peer);
            UpdatePlan(self,plan with{Given=1,Phase="talk",FollowupState="waiting",Note=outcome});return true;
        }
        if(plan.Phase=="talk")
        {
            if(seen&&peer!=null&&!peer.Held&&!peer.IsDead&&ConversationFor(peer.Id)==null&&!HasCommittedPhysicalGoal(peer.Id)&&!_friendVisits.ContainsKey(peer.Id)&&!IsWorkingAction(peer.Action)&&peer.DeathResponse==null&&peer.Hunger<85&&peer.Energy>15&&ActiveTalkers+2<=Settings.Minds.ActiveTalkers)
            {
                UpdatePlan(self,plan=plan with{FollowupState="requested"});self.Action="wait";self.NextSocialTime=Time;BeginConversation(self,peer,"");
                var meeting=ConversationFor(self.Id);
                if(meeting!=null&&meeting.Contains(peer.Id))UpdatePlan(self,plan with{Phase="done",Status="completed",FollowupState="admitted",FollowupConversationId=meeting.Id,Note=plan.Note+" A follow-up conversation was admitted; no speech has been delivered yet."});
                else StopPlan(self,plan,"There was no reachable place to begin the follow-up conversation.");return true;
            }
            // Wait nearby without interrupting somebody else's turn or task.
            if(Vector2.DistanceSquared(self.Position,destination)>60*60)MovePlan(self,destination,dt,plan);return true;
        }
        StopPlan(self,plan,"This plan had an unsupported step.");return false;
    }
    private bool MovePlan(Frong self,Vector2 at,float dt,PersonalPlan plan)
    {
        if(Vector2.DistanceSquared(self.Position,at)>20*20&&self.Route.Count==0&&Navigation.Route(this,self.Position,at).Count==0){StopPlan(self,plan,"I could not find a route for this promise.");return false;}
        return Vector2.DistanceSquared(self.Position,at)<=20*20||MoveTo(self,at,dt);
    }
    private void RestorePersonalPlans(List<PersonalPlan>? plans,List<ConversationReflection>? jobs)
    {
        _plans.Clear();_reflections.Clear();
        if(plans?.Count>Creatures.Count||jobs?.Count>Creatures.Count)throw new InvalidDataException("Too many personal plans or summaries.");
        foreach(var p in plans??[])
        {
            if(p?.Pledge!=null){RestorePracticalPlan(p);continue;}
            if(p==null||p.Id==Guid.Empty||p.ActorId==p.RecipientId||!Creatures.Any(f=>f.Id==p.ActorId)||!Creatures.Any(f=>f.Id==p.RecipientId)||p.Goal!="gather_food_for_peer"||p.Status=="completed"&&p.Phase!="done"||p.Phase=="done"&&p.Status!="completed"||p.Status is "active" or "paused"&&!Creatures.Any(f=>f.Id==p.ActorId&&!f.IsDead)||p.Status is not("active" or "paused" or "completed" or "failed")||p.Phase is not("gather" or "eat" or "return" or "search" or "talk" or "done")||!ItemCatalog.IsFood(p.FoodKind)||p.FoodId<0||!CanWalk(new(p.FoodX,p.FoodY))||!CanWalk(new(p.PeerX,p.PeerY))||p.Gathered is not(0 or 2)||p.Eaten is <0 or >1||p.Given is <0 or >1||p.Eaten+p.Given>p.Gathered||p.Phase=="gather"&&p.Gathered!=0||p.Phase!="gather"&&p.Gathered!=2||p.Phase is "talk" or "done"&&p.Given!=1||!double.IsFinite(p.Created)||!double.IsFinite(p.Deadline)||p.Created<0||p.Created>Time+.01||p.Deadline!=p.Created+180||!double.IsFinite(p.SearchUntil)||p.SearchUntil<0||p.SearchUntil>p.Deadline||p.Phase=="search"&&p.SearchUntil==0||p.FollowupState is not("none" or "waiting" or "requested" or "admitted" or "spoken" or "unavailable")||p.FollowupState!="none"&&p.Given!=1||p.FollowupState is "admitted" or "spoken"&&p.FollowupConversationId==null||p.FollowupConversationId==Guid.Empty||p.Note is not{Length:<=600}||!_plans.TryAdd(p.ActorId,p))throw new InvalidDataException("Invalid personal plan.");
        }
        foreach(var j in jobs??[])
        {
            if(j==null||j.PromiseMessageId==Guid.Empty||!Creatures.Any(f=>f.Id==j.ActorId)||j.SessionId==Guid.Empty||j.PeerId==j.ActorId||j.PeerId!=null&&!Creatures.Any(f=>f.Id==j.PeerId)||j.Transcript is not{Length:>0 and <=4000}||j.Promise is not{Length:<=SpeechLimits.GameplayCharacters}||!CanWalk(new(j.PeerX,j.PeerY))||!double.IsFinite(j.Created)||j.Created<0||j.Created>Time+.01||j.Attempts is <0 or >1||!_reflections.TryAdd(j.ActorId,j))throw new InvalidDataException("Invalid pending conversation summary.");
        }
    }
}
