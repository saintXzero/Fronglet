using System.Numerics;
using System.Text.Json;
using System.Collections.Concurrent;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
namespace Fronglet.PlanAcceptance;

internal static class PracticalPledgeChecks
{
    const string Goal="offer_promised_portion";
    static int checks;
    static void Check(bool yes,string what){if(!yes)throw new Exception("FAIL "+what);checks++;Console.WriteLine("PASS "+what);}
    private sealed class Reflector(bool agree):IInferenceProvider
    {
        public ConcurrentQueue<DecisionContext> Observed {get;}=new();
        public string Label=>"Scripted mechanical fixture; no model";
        public Task<Decision> DecideAsync(DecisionContext c,CancellationToken cancel)
        {
            Observed.Enqueue(c);
            return Task.FromResult(c.SummaryMode?new Decision("reflect",c.Position,"fixture",ReflectionSummary:"I already gave the fish.",ReflectionGoal:agree&&c.ReviewGoals!.Contains(Goal)?Goal:"remember"):new Decision("wait",c.Position,"fixture"));
        }
    }
    static SimulationWorld Field(bool flag=true,float portions=1)
    {
        var w=new SimulationWorld(new(){InitialPopulation=2,StartWithEgg=false,StartingHunger=35,StartingEnergy=90,Seed=4317});w.PracticalPlansEnabled=flag;
        w.Foods.Clear();w.Props.Clear();var a=w.Creatures[0];var b=w.Creatures[1];
        a.Position=a.PreviousPosition=a.Target=w.FindLand(new(760,490));b.Position=b.PreviousPosition=b.Target=w.FindLand(a.Position+new Vector2(30,0));
        a.FacingDirection=Vector2.UnitX;b.FacingDirection=-Vector2.UnitX;
        void Food(string kind,int dx,float n){w.PlaceFood(w.FindLand(a.Position+new Vector2(dx,0)),kind);w.Foods[^1].Portions=n;}
        Food("mushroom",15,2);Food("cooked_fish",34,portions);Food("cooked_fish",55,portions);
        return w;
    }
    static (Guid actor,Guid peer) IDs(SimulationWorld w)=>(w.Creatures[0].Id,w.Creatures[1].Id);
    static async Task<(Reflector provider,Guid sourceMessage)> Choose(SimulationWorld w,bool agree=true,string pledge="I'll bring you one cooked fish.",bool addressed=true,bool delivered=true,Guid? source=null,string? withdrawal=null,bool fromDonor=false)
    {
        var a=w.Creatures[0];var b=w.Creatures[1];var s=new ConversationState(Guid.NewGuid(),a.Id,b.Id,w.Time,(a.Position+b.Position)/2);
        var message=source??Guid.NewGuid();
        s.Lines.Add(new(b.Id,"Could you get me food?",w.Time,a.Id,Guid.NewGuid(),[a.Id,b.Id],"delivered"));
        s.Lines.Add(new(a.Id,pledge,w.Time,addressed?b.Id:null,message,delivered?[a.Id,b.Id]:[a.Id],delivered?"delivered":"pending"));
        if(withdrawal!=null)s.Lines.Add(new(fromDonor?a.Id:b.Id,withdrawal,w.Time,fromDonor?b.Id:a.Id,Guid.NewGuid(),[a.Id,b.Id],"delivered"));
        w.Conversations.Add(s);a.ConversationPartnerId=b.Id;b.ConversationPartnerId=a.Id;w.LeaveConversation(a.Id);
        var model=new Reflector(agree);await using var scheduler=new CognitionScheduler(model,2,8,4);
        w.QueueDecisions(scheduler);
        for(int i=0;i<120&&(a.PendingRequest!=null||b.PendingRequest!=null);i++)
        {while(scheduler.TryTake(out var r))w.Apply(r!);await Task.Delay(1);}
        Check(a.PendingRequest==null&&b.PendingRequest==null,"one pending request per actor drains after reflection");
        return(model,message);
    }
    static void Until(SimulationWorld w,Func<PersonalPlan,bool> test,int max=4300)
    {
        var (a,_)=IDs(w);for(int i=0;i<max;i++)
        {
            if(w.PlanFor(a) is {} p&&test(p))return;w.Step(.05f);
        }
        throw new Exception("Missing expected phase: "+JsonSerializer.Serialize(w.PlanFor(a)));
    }
    static SimulationWorld Copy(WorldSave s)
    {
        var w=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(s))!);w.ValidatePracticalOffersAfterLoad();return w;
    }
    static int Sum(SimulationWorld w,string kind)=>w.Creatures.Sum(f=>f.PersonalInventory.Count(kind))+(int)w.Foods.Where(v=>v.Kind==kind).Sum(v=>v.Portions);
    static void Decision(SimulationWorld w,bool accept,bool sync=true)
    {
        var (a,b)=IDs(w);var id=w.PlanFor(a)!.Pledge!.OfferId!.Value;var row=w.GetEconomyOptions(w.Creatures[1]).Single(x=>x.TargetId==id&&x.Action==(accept?"accept":"reject"));
        var ctx=w.Capture(w.Creatures[1]);int ix=Array.FindIndex(ctx.Economy!.ToArray(),x=>x.Key==row.Key);
        Check(ix>=0,"recipient sees the exact accept/decline action in its normal model context");
        w.Creatures[1].PendingRequest=ctx.RequestId;
        Check(w.Apply(new(ctx,new("item"+ix,ctx.Position,"scripted choice"))),"normal recipient decision dispatches the existing finite exchange");
        if(sync)w.ObservePracticalOfferDecision(row);
    }
    static void Rejects(Action fn,string note){try{fn();}catch(InvalidDataException){Check(true,note);return;}throw new Exception("Accepted invalid "+note);}
    internal static async Task Run()
    {
        foreach(string value in new[]{"I will bring you an apple.","I'll fetch one apple for you."})Check(SimulationWorld.PromisedKind(value)=="apple","concrete personally owned singular pledge: "+value);
        foreach(string value in new[]{"Moss said ‘I will bring you an apple’.","Can I get you an apple?","I will bring you two apples.","I'll bring you fish.","I'll bring you an apple if you help.","I will bring you an apple and a mushroom.","I'll bring you an apple, or not.","I will get an apple.","I will bring you berries."})
            Check(SimulationWorld.PromisedKind(value)==null,"no silently invented commitment: "+value);
        var control=Field(false);var (aa,_)=IDs(control);var (old,_m)=await Choose(control);
        Check(!old.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true)&&control.PlanFor(aa)==null,"candidate not offered with switch off");
        var controlLegacy=Field(false);var (legacyActor,legacyPeer)=IDs(controlLegacy);controlLegacy.StartFoodPlan(legacyActor,legacyPeer,controlLegacy.Creatures[1].Position.X,controlLegacy.Creatures[1].Position.Y);
        Check(!JsonSerializer.Serialize(WorldSnapshots.Capture(controlLegacy)).Contains("\"Pledge\"")&&!JsonSerializer.Serialize(new ConversationReflection(legacyActor,Guid.NewGuid(),legacyPeer,"t","p",0,0,0)).Contains("PromiseMessageId"),"absent extension fields do not change legacy plan/reflection JSON shape");
        var w=Field();var (a,b)=IDs(w);var (model,message)=await Choose(w);
        Check(model.Observed.Any(c=>c.CreatureId==a&&c.SummaryMode&&c.ReviewGoals!.SequenceEqual(new[]{"remember",Goal})),"ordinary reflection offers voluntary exact pledge alongside remember");
        Check(!model.Observed.Any(c=>c.CreatureId==b&&c.ReviewGoals?.Contains(Goal)==true),"recipient never inherits speaker's commitment");
        Check(w.PlanFor(a) is {Pledge:{} terms,Gathered:0,Given:0}&&terms.MessageId==message&&w.PlanFor(a)!.FoodKind=="cooked_fish","saved plan ties exact item, addressee and actual message ID");
        Check(!w.Creatures[0].Memories.Any(m=>m.Text.Contains("already gave the fish"))&&w.PlanOutcomeFor(a,b)=="","generated summary cannot count as completed action evidence");
        int initial=Sum(w,"cooked_fish");Until(w,p=>p.Phase=="gather"&&p.Gathered==1);var partial=WorldSnapshots.Capture(w);
        Check(w.PlanFor(a)!.FoodId==w.Foods.Last().Id&&Sum(w,"cooked_fish")==initial,"one of two distinct served portions collected; acquisition points at actual remaining source");
        var paused=Copy(partial);paused.Creatures[0].Energy=10;paused.Step(.05f);Check(paused.PlanFor(a)!.Status=="paused"&&Sum(paused,"cooked_fish")==initial,"survival interrupts without performing second pickup");
        paused.Creatures[0].Energy=85;Until(paused,p=>p.Pledge?.Receipt=="pending");Check(paused.PlanFor(a)!.Gathered==2&&paused.PlanFor(a)!.Given==0,"resumed physical plan asks recipient before sharing");
        var lost=Copy(partial);lost.Foods.Last().Portions=0;Until(lost,p=>p.Status=="failed");
        Check(lost.PlanFor(a) is{Given:0,Gathered:1}&&lost.Creatures[0].PersonalInventory.Count("cooked_fish")==1&&lost.Creatures[1].PersonalInventory.Count("cooked_fish")==0,"depletion leaves actually acquired first portion and never swaps in nearest mushroom");
        Check(lost.PlanOutcomeFor(a,b).Contains("gathered 1")&&lost.PlanOutcomeFor(a,Guid.NewGuid())=="","honest failure data only for intended recipient, nothing about other actors");
        Until(w,p=>p.Pledge?.Receipt=="pending");var pending=WorldSnapshots.Capture(w);var offer=w.PlanFor(a)!.Pledge!.OfferId!.Value;
        Check(w.PlanFor(a) is{Gathered:2,Eaten:1,Given:0}&&w.Creatures[1].PersonalInventory.Count("cooked_fish")==0&&w.TradeOffers.Count==1,"one real offer, one self-care meal, nothing transferred");
        var declined=Copy(pending);Decision(declined,false);declined.Step(.05f);Check(declined.PlanFor(a) is{Status:"failed",Given:0,Pledge.Receipt:"rejected"}&&declined.Creatures[0].PersonalInventory.Count("cooked_fish")==1,"recipient really declines and donor keeps portion");
        Check(declined.PlanOutcomeFor(a,b).Contains("declined")&&!declined.PlanOutcomeFor(a,b).Contains("accepted"),"declined exchange never stated as delivered");
        Check(LocalInferenceProvider.FormatCurrentActionOutcome(declined.PlanOutcomeFor(a,b)).StartsWith("Pledge outcome: ",StringComparison.Ordinal)&&!LocalInferenceProvider.FormatCurrentActionOutcome(declined.PlanOutcomeFor(a,b)).Contains("Actually done:")&&LocalInferenceProvider.FormatCurrentActionOutcome("I shared berries.")=="Actually done: I shared berries.","current speech presents refusal neutrally; legacy success prefix unchanged");
        var dsave=WorldSnapshots.Capture(declined);var honest=dsave.Gameplay!.PersonalPlans!.Single();
        var falseNote=Copy(dsave with{Gameplay=dsave.Gameplay with{PersonalPlans=[honest with{Note="I gave you an apple."}]}});
        Check(falseNote.PlanOutcomeFor(a,b).Contains("declined")&&!falseNote.PlanOutcomeFor(a,b).Contains("apple"),"free-form saved inspector prose cannot substitute for an audited transfer or changed item");
        var confirmed=Copy(pending);Decision(confirmed,true);confirmed.Step(.05f);var done=confirmed.PlanFor(a)!;
        Check(done.Given==1&&done.Pledge!.Receipt=="accepted"&&!confirmed.AcceptTrade(b,offer)&&Sum(confirmed,"cooked_fish")+done.Eaten==initial,"exact recipient accepted once with conserved personal and source counters");
        Check(confirmed.Creatures[1].PersonalInventory.Count("cooked_fish")==1&&confirmed.Creatures[1].PersonalInventory.Count("mushroom")==0,"incorrect nearer food cannot satisfy explicit cooked-fish promise");
        var reload=Copy(WorldSnapshots.Capture(confirmed));for(int i=0;i<30;i++)reload.Step(.05f);
        Check(reload.PlanFor(a)!.Given==1&&reload.Creatures[1].PersonalInventory.Count("cooked_fish")==1,"completed checkpoint never retransfers on reload even when creation disabled");
        var acceptedAtBoundary=Copy(pending);Check(acceptedAtBoundary.AcceptTrade(b,offer),"direct economic API can accept between capture ticks");
        var restoredBoundary=Copy(WorldSnapshots.Capture(acceptedAtBoundary));Check(restoredBoundary.PlanFor(a)!.Given==1&&restoredBoundary.PlanFor(a)!.Pledge!.Receipt=="accepted","accepted economic ledger recovered without a second debit");
        var cancelled=Copy(pending);cancelled.BeginPickup(a);Check(cancelled.TradeOffers.Single().Status=="cancelled"&&!cancelled.AcceptTrade(b,offer),"actor interruption closes pending exchange; stale accepts rejected");
        var expired=Copy(pending);Until(expired,p=>p.Status=="failed");Check(expired.PlanFor(a) is{Pledge.Receipt:"expired",Given:0},"no recipient answer expires instead of transferring or inventing refusal");
        var missingPeer=Copy(partial);var peer=missingPeer.Creatures[1];peer.Position=peer.PreviousPosition=peer.Target=missingPeer.FindLand(peer.Position+new Vector2(500,500));
        Until(missingPeer,p=>p.Status=="failed");Check(missingPeer.PlanFor(a)!.Note.Contains("could not find")&&missingPeer.Creatures[1].PersonalInventory.Count("cooked_fish")==0,"hidden unreachable peer is not tracked or gifted remotely");
        var dead=Copy(partial);var d=dead.Creatures[1];for(int i=0;i<4;i++)dead.Stab(d.Id);Until(dead,p=>p.Status=="failed");Check(dead.PlanFor(a)!.Given==0&&dead.Creatures[1].PersonalInventory.Count("cooked_fish")==0,"dead nearby recipient never receives a meal");
        var silent=Field();var (declineModel,_s)=await Choose(silent,false);Check(silent.PlanFor(silent.Creatures[0].Id)==null&&declineModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"actor can choose remember instead of forming a plan");
        var scarce=Field();scarce.Foods.Last().Portions=0;var (scarceModel,_t)=await Choose(scarce);Check(!scarceModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"one actual fish alone cannot support a two-portion plan");
        var vague=Field();var (vagueModel,_u)=await Choose(vague,true,"I'll bring you two apples.");Check(!vagueModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"unsupported spoken quantity never becomes a one-portion goal");
        var group=Field();var (groupModel,_v)=await Choose(group,true,addressed:false);Check(!groupModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"an unaddressed group pledge never gains an invented recipient");
        var unseen=Field();var (unseenModel,_w)=await Choose(unseen,true,delivered:false);Check(!unseenModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"undelivered speech cannot authorize a pledge");
        var mind=Field();var (minds,_x)=await Choose(mind,withdrawal:"I do not want that cooked fish.");
        Check(!minds.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true)&&mind.PlanFor(mind.Creatures[0].Id)==null,"actually heard later refusal before commitment supersedes an earlier matching promise");
        var donorChanged=Field();var (donorMind,_t2)=await Choose(donorChanged,withdrawal:"I won't bring you cooked fish.",fromDonor:true);
        Check(!donorMind.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"the original speaker can retract the precise promise before starting a task");
        var unrelated=Field();var (unrelatedModel,_t3)=await Choose(unrelated,withdrawal:"I do not want that mushroom.");
        Check(unrelatedModel.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true),"refusal concerning a different item does not cancel the promised fish");
        var tampered=pending.Gameplay!.PersonalPlans!.Single();var forged=pending with{Gameplay=pending.Gameplay with{PersonalPlans=[tampered with{Pledge=tampered.Pledge! with{OfferId=Guid.NewGuid()}}]}};
        Rejects(()=>Copy(forged),"wrong or missing pending transaction id is rejected");
        var offerList=pending.Economy!.Offers;Rejects(()=>Copy(pending with{Economy=pending.Economy with{Offers=[offerList.Single() with{GiveKind="mushroom"}]}}),"same offer ID with wrong item rejected after economy restore");
        Rejects(()=>Copy(pending with{Gameplay=pending.Gameplay with{PersonalPlans=[tampered with{Given=1}]}}),"invented fulfilled quantity rejected by plan/receipt validation");
        var reserved=Copy(pending);reserved.Creatures[0].Energy=10;reserved.Step(.05f);
        Check(reserved.PlanFor(a) is{Status:"paused",Pledge.OfferId:null}&&reserved.TradeOffers.Single().Status=="cancelled"&&!reserved.AcceptTrade(b,offer),"urgent survival withdraws an open offer before the recipient spends it");
        reserved.Creatures[0].Energy=90;Until(reserved,p=>p.Pledge?.Receipt=="pending");
        Check(reserved.TradeOffers.Count(o=>o.Status=="pending")==1&&reserved.PlanFor(a)!.Pledge!.OfferId!=offer,"resume issues at most one new offer; prior cancelled receipt cannot be replayed");
        var wrong=Copy(pending);Check(!wrong.AcceptTrade(a,offer)&&wrong.PlanFor(a)!.Given==0,"wrong recipient's acceptance does not settle the commitment");
        var duplicate=Copy(WorldSnapshots.Capture(declined));duplicate.PracticalPlansEnabled=true;
        var donor=duplicate.Creatures[0];var other=duplicate.Creatures[1];donor.Position=donor.PreviousPosition=donor.Target=duplicate.FindLand(new(760,490));other.Position=other.PreviousPosition=other.Target=duplicate.FindLand(donor.Position+new Vector2(30,0));
        donor.FacingDirection=Vector2.UnitX;other.FacingDirection=-Vector2.UnitX;duplicate.PlaceFood(duplicate.FindLand(donor.Position+new Vector2(37,0)),"cooked_fish");
        var (again,_y)=await Choose(duplicate,true,source:message);
        Check(!again.Observed.Any(c=>c.ReviewGoals?.Contains(Goal)==true)&&duplicate.PlanFor(a)!.Id==declined.PlanFor(a)!.Id,"replayed exact pledge line cannot create another task or transfer");
        var kitchen=new SimulationWorld(new(){InitialPopulation=3,StartWithEgg=false,StartingHunger=25,StartingEnergy=90,Seed=4317});kitchen.PracticalPlansEnabled=true;
        kitchen.Foods.Clear();kitchen.Props.Clear();var host=kitchen.Creatures[0];var guest=kitchen.Creatures[1];var chef=kitchen.Creatures[2];
        var plot=kitchen.Terrain.Plots.Where(p=>kitchen.CanPlaceBuilding("restaurant",p.Center)).OrderBy(p=>Vector2.DistanceSquared(p.Center,new(760,490))).First();
        var room=kitchen.PlaceBuilding("restaurant",plot.Center)!;
        chef.Position=chef.PreviousPosition=chef.Target=room.Center;
        Check(kitchen.PlayerGiveItem(chef.Id,"raw_fish",2)&&kitchen.DepositItem(chef.Id,room.Id,"raw_fish",2)&&kitchen.AssignWorker(room.Id,chef.Id,"cook"),"staged cook receives two finite inputs and uses existing job, not fabricated cooked output");
        for(int i=0;i<450&&kitchen.Foods.Sum(x=>x.Portions)<2;i++)kitchen.Step(.05f);
        var served=kitchen.Foods.Where(x=>x.Kind=="cooked_fish"&&x.Portions==1).ToArray();
        Check(served.Length==2&&room.Stock.GetValueOrDefault("raw_fish")==0&&chef.PersonalInventory.Count("raw_fish")==0,"actual restaurant production depletes both inputs and produces distinct one-portion food IDs");
        host.Position=host.PreviousPosition=host.Target=kitchen.FindLand(served[0].Position-new Vector2(12,0));host.FacingDirection=Vector2.UnitX;
        guest.Position=guest.PreviousPosition=guest.Target=kitchen.FindLand(served[0].Position+new Vector2(12,0));guest.FacingDirection=-Vector2.UnitX;
        await Choose(kitchen);Until(kitchen,p=>p.Pledge?.Receipt=="pending");Decision(kitchen,true);kitchen.Step(.05f);
        Check(served.All(x=>x.Portions==0)&&host.PersonalInventory.Count("cooked_fish")==0&&guest.PersonalInventory.Count("cooked_fish")==1&&kitchen.PlanFor(host.Id) is{Given:1,Eaten:1},
            "real cooked output → two physical pickups → self-care → consented exact-recipient transfer; no invented production credit");
        Rejects(()=>Copy(pending with{Gameplay=pending.Gameplay with{PersonalPlans=[tampered with{Phase="eat",Eaten=1,Pledge=tampered.Pledge! with{OfferId=null,Receipt="none"}}]}}),"cannot load a consumed self-ration back into the consume phase");
        var dir=Path.Combine(Path.GetTempPath(),"fronglet-pledge-"+Guid.NewGuid().ToString("N"));try
        {
            var lib=new WorldLibrary(dir);ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="fixture-ground"},new(){RegistryId="sun-default",ApiModelId="fixture-sun"}];
            var store=lib.Create("Synthetic delivery",w.Settings,profiles);string id=store.Entry.Id;lib.Save(id,"Synthetic delivery",pending,profiles);
            lib.Save(id,"Synthetic delivery",WorldSnapshots.Capture(confirmed),profiles);var before=lib.ListBackups(id).First();
            var rollback=lib.RestoreBackup(id,before.BackupId);rollback.World.ValidatePracticalOffersAfterLoad();
            Check(rollback.World.PlanFor(a)!.Given==0&&rollback.World.TradeOffers.Single().Status=="pending"&&rollback.World.Creatures[1].PersonalInventory.Count("cooked_fish")==0,"real SQLite rollback atomically restores pending offer and untransferred inventories");
            Decision(rollback.World,true);Check(rollback.World.Creatures[1].PersonalInventory.Count("cooked_fish")==1,"exactly one delivery on rolled-back branch");
            lib.Save(id,"Synthetic delivery",WorldSnapshots.Capture(rollback.World),profiles);var final=lib.Load(id);final.World.ValidatePracticalOffersAfterLoad();
            Check(final.World.PlanFor(a)!.Given==1&&final.World.Creatures[1].PersonalInventory.Count("cooked_fish")==1,"reloaded real SQLite retains accepted transaction and finite quantities");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        Console.WriteLine($"FRONGLET_PRACTICAL_PLEDGES_OK checks={checks} model_calls=0");
    }
}
