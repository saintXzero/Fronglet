using System.Numerics;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class EvaluationChecks
{
    private static NamedModelSetup Setup()=>NamedModelSetup.From("mechanical only",new[]{
        new ModelProfile{RegistryId="ground-default",ApiModelId="scripted-ground",ContextLength=4096,Endpoint="http://127.0.0.1:1/v1"},
        new ModelProfile{RegistryId="sun-default",ApiModelId="scripted-sun",ContextLength=4096,Endpoint="http://127.0.0.1:1/v1"}},new WorldSettings());
    internal static async Task RunAsync()
    {
        int passed=0;void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("FAIL: "+name);passed++;Console.WriteLine("PASS: "+name);}
        await TypedSpeechRoutingChecks.RunAsync(Check);
        await TaskCardSpeechChecks.RunAsync(Check);
        await TypedSpeechRoutingChecks.RunGroundedAsync(Check);
        await TypedSpeechRoutingChecks.RunWitnessAsync(Check);
        var setup=Setup();
        foreach(var spec in DialogueFixtures.GroundedCases.Except(DialogueFixtures.TaskCardCases))
        for(int rep=0;rep<2;rep++)
        {
            var w=DialogueFixtures.Build(setup,spec,4317,rep,true);var snap=WorldSnapshots.Capture(w);
            var first=DialogueFixtures.RestoreReady(snap);var second=DialogueFixtures.RestoreReady(snap);
            DecisionContext Capture(SimulationWorld x)=>x.Capture(x.Creatures.Single(f=>f.Id==x.Conversations.Single().NextSpeakerId));
            var a=Capture(first);var b=Capture(second);var g=GroundedTurn.From(a);
            Check(TypedDialogueEval.ContextHash(a)==TypedDialogueEval.ContextHash(b)&&g==GroundedTurn.From(b),spec.Name+": exact matched input and deterministic evidence after restore");
            bool correct=spec.Name switch {
                "polite-self-food"=>g.Subject==a.CreatureId&&g.Quote=="I prefer mushrooms.",
                "intervening-hobby"=>g.Subject==a.CreatureId&&g.Quote=="I prefer apples.",
                "swapped-food"=>g.Subject==a.CreatureId&&g.Quote=="I enjoy apples.",
                "third-person-food"=>g.Subject==null&&g.Quote==null&&g.Move=="answer",
                _=>false};
            Check(correct,spec.Name+": expected rubric marker for real captured preference and role (not a model score)");
        }
        for(int i=0;i<DialogueFixtures.Cases.Length;i++)
        {
            var spec=DialogueFixtures.Cases[i];var order=TypedDialogueEval.Order(i,0);var reverse=TypedDialogueEval.Order(i,1);
            Check(order.Length==2&&order[0]!=order[1]&&order.Reverse().SequenceEqual(reverse),spec.Name+": paired counterbalance");
            Check(TypedDialogueEval.BudgetedTurns(spec,8)==(spec.Free?8:1),spec.Name+": turn budget");
            var fixture=DialogueFixtures.Build(setup,spec,4317,0);var snapshot=WorldSnapshots.Capture(fixture);string original=TypedDialogueEval.Hash(snapshot);
            var a=DialogueFixtures.RestoreReady(snapshot);var b=DialogueFixtures.RestoreReady(snapshot);
            var sa=a.Conversations.Single();var sb=b.Conversations.Single();var ca=a.Capture(a.Creatures.Single(f=>f.Id==sa.NextSpeakerId));var cb=b.Capture(b.Creatures.Single(f=>f.Id==sb.NextSpeakerId));
            Check(sa.Id==sb.Id&&ca.CreatureId==cb.CreatureId&&sa.Lines.Select(l=>l.Id).SequenceEqual(sb.Lines.Select(l=>l.Id))&&TypedDialogueEval.ContextHash(ca)==TypedDialogueEval.ContextHash(cb)&&TypedDialogueEval.Hash(snapshot)==original,spec.Name+": exact matched ready capture and unmodified source snapshot");
            if(spec.Name is "self-preference" or "direct-restatement" or "mixed-question")
                Check(ca.TurnState is {RetrievalNeed:ConversationRetrievalNeed.AnswerSelf}&&ca.TurnState.Facts.Any(f=>f.SpeakerId==ca.CreatureId&&f.Text.Contains("mushrooms")),spec.Name+": actual delivered own preference evidence");
            if(spec.Name=="partner-preference")
                Check(ca.TurnState is {RetrievalNeed:ConversationRetrievalNeed.AnswerPartner}&&ca.TurnState.Facts.Any(f=>f.SpeakerId!=ca.CreatureId&&f.Text.Contains("fishing")),"partner preference attributed to actual questioner");
            if(spec.Name=="answered-question")Check(ca.TurnState?.ResponseAttempted==true,"answered question not open");
            if(spec.Name is "group-addressee" or "duplicate-names" or "misleading-names")
                Check(ca.SpeechPacket?.OpenQuestion?.Text=="What food do you prefer?"&&ca.SpeechPacket.LatestOther?.Text=="What food do you prefer?","addressed group question not replaced by other recipient's newer statement");
            if(spec.Name=="interrupted-speech")Check(sa.Lines.Any(l=>l.Delivery=="interrupted"&&l.Text.Contains("silver crown"))&&ca.SpeechPacket!.Window.All(l=>!l.Text.Contains("silver crown")),"interrupted speech excluded from actual heard window");
            if(spec.Name=="unheard-late-join")Check(!sa.Lines[0].WasHeardBy(ca.CreatureId)&&a.Creatures.Single(f=>f.Id==ca.CreatureId).SocialEpisodes.All(e=>e.Id!=sa.Lines[0].Id)&&ca.SpeechPacket!.Window.All(l=>l.MessageId!=sa.Lines[0].Id),"unheard opening not leaked by late join");
        }
        Check(TypedDialogueEval.Arm(false,"typed","task-card")=="typed"&&TypedDialogueEval.Arm(true,"typed","task-card")=="task-card"&&
            TypedDialogueEval.Arm(false,"canonical","task-card")=="canonical","explicit comparison labels distinguish both controls and card");
        foreach(var spec in DialogueFixtures.TaskCardCases)
        {
            var species=new List<string>();
            for(int rep=0;rep<2;rep++)
            {
                var worldFixture=DialogueFixtures.Build(setup,spec,4317,rep,true);
                var snapshot=WorldSnapshots.Capture(worldFixture);var a=DialogueFixtures.RestoreReady(snapshot);var b=DialogueFixtures.RestoreReady(snapshot);
                var ca=a.Capture(a.Creatures.Single(f=>f.Id==a.Conversations.Single().NextSpeakerId));
                var cb=b.Capture(b.Creatures.Single(f=>f.Id==b.Conversations.Single().NextSpeakerId));
                species.Add(ca.Species);
                Check(TypedDialogueEval.ContextHash(ca)==TypedDialogueEval.ContextHash(cb)&&ca.SpeechPacket!=null,
                    spec.Name+"/rep"+rep+": candidate comparison starts with same actual packet/actor/context");
                if(spec.Name=="explicit-preference-change")
                    Check(ca.TurnState is{RetrievalNeed:ConversationRetrievalNeed.AnswerSelf}&&ca.TurnState.Facts.Any(f=>f.SpeakerId==ca.CreatureId&&f.Text.Contains("prefer apples")),
                        "fixture delivers explicit change and actual answer-self evidence");
                if(spec.Name=="unheard-late-join")
                    Check(!a.Conversations.Single().Lines[0].WasHeardBy(ca.CreatureId)&&ca.SpeechPacket!.Window.All(l=>!l.Text.Contains("purple berries")),
                        "rotated late joiner cannot acquire the prejoin report");
            }
            if(!spec.Free)Check(species.Distinct().Count()==2,spec.Name+": frozen responder rotates across Ground and Sun");
        }
        var group=DialogueFixtures.Cases.Single(s=>s.Name=="free-group");
        Check(DialogueFixtures.Exclusion(setup with{MaxConversationParticipants=2},group)!=null,"owner group limit is skipped not changed");
        var profile=setup.Profiles[0] with{ContextLength=1024,EnableThinking=true,ReasoningTokenBudget=512};
        var budget=ModelRequestPolicy.Budget(profile,"speech",new string('x',1000),120);
        Check(budget.EstimatedPromptTokens+budget.TotalTokenLimit<=1024&&budget.ReasoningTokenAllowance<512&&budget.ContextLimited,"budget remains production context bounded");
        // Real scheduler cancellation: one pending owner, no second submission;
        // cancellation/drain returns a discarded result and no delivered speech.
        var world=DialogueFixtures.Build(setup,DialogueFixtures.Cases.Single(s=>s.Name=="free-pair"),4317,0);
        var session=world.Conversations.Single();int before=session.Lines.Count;var provider=new Blocking();
        var scheduler=new CognitionScheduler(provider,2,2,10);try
        {
            Check(world.QueueDecisions(scheduler)==1&&world.QueueDecisions(scheduler)==0&&world.Creatures.Count(f=>f.PendingRequest.HasValue)==1,"normal queue admits only the turn owner");
            await provider.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));world.CancelCognition();await scheduler.DrainAsync(TimeSpan.FromSeconds(10));
            Check(scheduler.TryTake(out var cancelled)&&cancelled?.Error=="Cancelled"&&!world.Apply(cancelled)&&session.Lines.Count==before,"cancelled request drained, stale result never changes speech ledger");
        }
        finally{await scheduler.DisposeAsync();}
        Console.WriteLine($"TYPED_DIALOGUE_EVAL_MECHANICAL_OK {passed}");
    }
    private sealed class Blocking:IInferenceProvider
    {
        public string Label=>"scripted cancellation only";
        internal TaskCompletionSource<bool> Entered {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken token)
        {Entered.TrySetResult(true);await Task.Delay(Timeout.Infinite,token);return new("wait",Vector2.Zero,"never delivered");}
    }
}
