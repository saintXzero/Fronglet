using System.Net;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Original three probes from Sam's review, plus focused repair cases. The
// standalone report remains available; ordinary and aggregate suites also run them.
internal static class P2ReviewChecks
{
    public static async Task RunAsync(Action<bool,string>? check=null)
    {
        var rows=new List<object>();int failures=0;
        async Task Probe(string name,Func<Task<bool>> body)
        {
            bool passed=false;string? error=null;
            try{passed=await body();}catch(Exception e){error=e.ToString();}
            if(!passed)failures++;rows.Add(new{name,passed,error});
            if(check!=null)check(passed,"P2 repair: "+name+(error==null?"":" "+error));
            else Console.WriteLine($"P2_REVIEW_{(passed?"PASS":"FAIL")} {name}"+(error==null?"":" "+error));
        }
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192},new(){RegistryId="sun-default",ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192}];
        var peer=new PerceivedFrong(Guid.NewGuid(),"Wop-tik","sun");
        var context=new DecisionContext(Guid.NewGuid(),Guid.NewGuid(),0,0,90,default,null,default,Nearby:peer,Name:"Bii-kru-pi",ConversationMode:true,CanLeaveConversation:false);

        await Probe("spoken_dossier_metadata_is_rejected",async()=>
        {
            using var handler=new FixtureTransport("About Wop-tik (perceived identity): affinity 51/100; trust 50/100.");using var http=new HttpClient(handler);
            var provider=new LocalInferenceProvider(profiles,http);
            try{await provider.DecideAsync(context,default);return false;}
            catch(ModelResponseException e){return e.Category=="InvalidSpeech";}
        });

        await Probe("delivered_answer_plus_followup_clears_prior_question_attempt",()=>
        {
            var w=new SimulationWorld(new(){InitialPopulation=2,StartingHunger=0,StartingEnergy=90});w.Props.Clear();w.Foods.Clear();
            for(int i=0;i<2;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=w.FindLand(new(760+i*36,490));f.NextDecision=1000;}
            var a=w.Creatures[0];var b=w.Creatures[1];a.FaceTarget=b.Position;
            var opening=w.Capture(a);a.PendingRequest=opening.RequestId;
            if(!w.Apply(new(opening,new("speak",a.Position,"fixture",b.Id,"My name is Bii. What is your name?"))))throw new Exception("Opening fixture failed");
            var session=w.Conversations.Single();ConversationFixture.UntilReady(w,session);
            if(b.KnownPartner(a.Id)?.OpenQuestion==null)throw new Exception("Opening question was not delivered");
            var response=w.Capture(b);b.PendingRequest=response.RequestId;
            if(!w.Apply(new(response,new("speak",b.Position,"fixture",a.Id,"My name is Wop. What do you enjoy?"))))throw new Exception("Reply fixture failed");
            if(b.KnownPartner(a.Id)?.OpenQuestion==null)throw new Exception("Unpresented reply cleared the question");
            ConversationFixture.UntilReady(w,session);
            return Task.FromResult(b.KnownPartner(a.Id)?.OpenQuestion==null&&a.KnownPartner(b.Id)?.OpenQuestion?.Text.Contains("What do you enjoy?")==true);
        });

        await Probe("cached_plan_never_names_absent_evidence_key",async()=>
        {
            using var handler=new FixtureTransport("Would you like to go fishing?");using var http=new HttpClient(handler);
            var provider=new LocalInferenceProvider(profiles,http);
            var first=context with{PlanSocialTurn=true,PlanningKey="same-session",SocialMemory="About Wop-tik\nm0: I heard Wop-tik say: I enjoy fishing.",Evidence=[new("m0",peer.Id,"I heard Wop-tik say: I enjoy fishing.",1)]};
            await provider.DecideAsync(first,default);
            var second=first with{RequestId=Guid.NewGuid(),SocialMemory="About Wop-tik\nm1: I heard Wop-tik say: I feel lonely.",Evidence=[new("m1",peer.Id,"I heard Wop-tik say: I feel lonely.",1)]};
            await provider.DecideAsync(second,default);
            string prompt=handler.SpeechPrompts.Last();
            return !(prompt.Contains("relevant memory: m0",StringComparison.Ordinal)&&!prompt.Contains("m0:",StringComparison.Ordinal));
        });

        await Probe("ordinary_trust_memory_and_names_are_valid_speech",async()=>
        {
            using var handler=new FixtureTransport("Wop-tik, I trust you. That memory makes me happy.");using var http=new HttpClient(handler);
            var provider=new LocalInferenceProvider(profiles,http);
            var result=await provider.DecideAsync(context,default);
            return result.Action=="speak"&&result.Message=="Wop-tik, I trust you. That memory makes me happy.";
        });
        await Probe("scaffold_and_template_failures_are_bounded",async()=>
        {
            foreach(string speech in new[]{"Wop-tik: I enjoy fishing.","Earlier evidence (not new speech): I like fishing.","My recent sentences to avoid: I like fishing.","affinity 51/100; trust 50/100", "<think>private</think>"})
            {
                using var handler=new FixtureTransport(speech);using var http=new HttpClient(handler);
                var provider=new LocalInferenceProvider(profiles,http);
                try{await provider.DecideAsync(context,default);return false;}
                catch(ModelResponseException e)when(e.Category=="InvalidSpeech"){}
                if(provider.HttpRequests!=1||provider.Failed!=1||provider.Completed!=0)return false;
            }
            return true;
        });
        await Probe("response_attempt_requires_a_statement_before_followup",()=>Task.FromResult(
            SimulationWorld.HasResponseAttempt("My name is Wop. What do you enjoy?")&&
            SimulationWorld.HasResponseAttempt("Yes! Would you like to play?")&&
            SimulationWorld.HasResponseAttempt("I do not know.")&&
            !SimulationWorld.HasResponseAttempt("What do you enjoy?")&&
            !SimulationWorld.HasResponseAttempt("Do you like fishing? I do.")));
        await Probe("interrupted_answer_plus_followup_does_not_change_question_knowledge",()=>
        {
            var w=P2ConversationRun.MakeWorld("off","introduction");var session=w.Conversations.Single();
            var responder=w.Creatures.Single(f=>f.Id==session.NextSpeakerId);var asker=w.Creatures.Single(f=>f.Id!=responder.Id);
            var old=responder.KnownPartner(asker.Id)?.OpenQuestion;if(old==null)throw new Exception("Expected delivered opening question.");
            var request=w.Capture(responder);responder.PendingRequest=request.RequestId;
            if(!w.Apply(new(request,new("speak",responder.Position,"fixture",asker.Id,"My name is Wop. What do you enjoy?"))))throw new Exception("Expected accepted reply.");
            if(responder.KnownPartner(asker.Id)?.OpenQuestion!=old)return Task.FromResult(false);
            var command=w.TakeConversationPresentations().Single();w.AdvanceConversationPresentation(5,playback:_=>SpeechPlayback.Interrupted);
            return Task.FromResult(session.Lines.Last().Id==command.MessageId&&session.Lines.Last().Delivery=="interrupted"&&responder.KnownPartner(asker.Id)?.OpenQuestion==old&&asker.KnownPartner(responder.Id)?.OpenQuestion==null);
        });
        await Probe("compact_prompt_separates_body_speaker_and_complementary_evidence",async()=>
        {
            var w=P2ConversationRun.MakeWorld("off","preference");var session=w.Conversations.Single();
            var actor=w.Creatures.Single(f=>f.Id==session.NextSpeakerId);var partner=w.Creatures.Single(f=>f.Id!=actor.Id);
            actor.Memories.Add(new(w.Time,partner.Id,"I heard "+partner.Name+" say: I hope to make a fishing rod."));
            var captured=w.Capture(actor);
            // Actual capture excludes the latest quotation, its greeting wrapper, and
            // routine visible partner observations before the retrieval limit.
            if(captured.Evidence==null||captured.Evidence.Any(e=>e.Text.Contains("I enjoy fishing by the pond.")||e.Text.Contains(partner.Name+" is nearby."))||!captured.Evidence.Any(e=>e.Text.Contains("fishing rod")))return false;
            using var handler=new FixtureTransport("What kind of fish do you like?");using var http=new HttpClient(handler);
            var provider=new LocalInferenceProvider(profiles,http);await provider.DecideAsync(captured,default);
            string prompt=handler.SpeechPrompts.Single();const string quote="I enjoy fishing by the pond.";
            return prompt.Contains(partner.Name+" just said \""+quote+"\"")&&prompt.Split(quote,StringSplitOptions.None).Length==2&&prompt.Contains("furry biped with paws and ears")&&prompt.Contains("Past events, possessions and shared experiences need evidence")&&prompt.Contains("New feelings, preferences and wishes are fine")&&prompt.Contains("fishing rod")&&!prompt.Contains("perceived identity")&&!prompt.Contains("affinity 51/100")&&!prompt.Contains(partner.Name+" is nearby.");
        });
        await Probe("cached_plan_revalidates_positional_replacement_reorder_and_removal",async()=>
        {
            foreach(bool legacy in new[]{false,true})
            {
                using var handler=new FixtureTransport("Would you like to go fishing?");using var http=new HttpClient(handler);
                var provider=new LocalInferenceProvider(profiles,http){LegacyPromptsForEvaluation=legacy};
                const string fish="I heard Wop-tik say: I enjoy fishing.",lonely="I heard Wop-tik say: I feel lonely.";
                var original=context with{PlanSocialTurn=true,PlanningKey="same-session",SocialMemory="About Wop-tik\nm0: "+fish+"\nm1: "+lonely,Evidence=[new("m0",peer.Id,fish,1),new("m1",peer.Id,lonely,2)]};
                bool Planned()=>handler.SpeechPrompts.Last().Contains(legacy?"relevant memory: m0":"Optional approach: share your own view",StringComparison.Ordinal);
                await provider.DecideAsync(original,default);if(!Planned()||provider.SocialPlanRequests!=1)return false;
                // Reordering unchanged labeled records is not a new inference task.
                await provider.DecideAsync(original with{RequestId=Guid.NewGuid(),SocialMemory="About Wop-tik\nm1: "+lonely+"\nm0: "+fish,Evidence=original.Evidence!.Reverse().ToArray()},default);
                if(!Planned()||provider.SocialPlanRequests!=1)return false;
                // Same keys, different records: no stale plan, even when both keys exist.
                await provider.DecideAsync(original with{RequestId=Guid.NewGuid(),SocialMemory="About Wop-tik\nm0: "+lonely+"\nm1: "+fish,Evidence=[new("m0",peer.Id,lonely,2),new("m1",peer.Id,fish,1)]},default);
                if(Planned()||provider.SocialPlanRequests!=1)return false;
                await provider.DecideAsync(original with{RequestId=Guid.NewGuid(),SocialMemory="About Wop-tik",Evidence=[]},default);
                if(Planned()||provider.SocialPlanRequests!=1)return false;
                await provider.DecideAsync(original with{RequestId=Guid.NewGuid(),ConversationMessage="Wop-tik: What do you like?"},default);
                if(Planned()||provider.SocialPlanRequests!=1)return false;
                await provider.DecideAsync(original with{RequestId=Guid.NewGuid(),PlanningKey="next-salient-event"},default);
                if(!Planned()||provider.SocialPlanRequests!=2)return false;
            }
            return true;
        });
        await Probe("important_planning_uses_a_real_salient_event_capture",async()=>
        {
            var w=WorldSnapshots.Restore(WorldSnapshots.Capture(P2ConversationRun.MakeWorld("important","salient-event")));var session=w.Conversations.Single();
            ConversationFixture.UntilReady(w,session);
            var context=w.Capture(w.Creatures.Single(f=>f.Id==session.NextSpeakerId));
            if(!context.PlanSocialTurn||context.Concern is not{Direct:true,Severity:>=.5f}||!context.Concern.Description.Contains("smoke"))return false;
            using var handler=new FixtureTransport("Should we move away from the smoke?");using var http=new HttpClient(handler);
            var provider=new LocalInferenceProvider(profiles,http);
            var result=await provider.DecideAsync(context,default);
            var off=P2ConversationRun.MakeWorld("off","salient-event");var offContext=off.Capture(off.Creatures.Single(f=>f.Id==off.Conversations.Single().NextSpeakerId));
            return result.Action=="speak"&&provider.SocialPlanRequests==1&&provider.HttpRequests==2&&handler.PlanningPrompts.Single().Contains("smoke")&&handler.SpeechPrompts.Single().Contains("smoke")&&offContext.Concern!=null&&!offContext.PlanSocialTurn;
        });
        if(check!=null)return;
        Directory.CreateDirectory("work");File.WriteAllText("work/p2-review-results.json",JsonSerializer.Serialize(new{failedProbes=failures,probes=rows},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"P2_REVIEW failed={failures} total={rows.Count}");if(failures>0)Environment.ExitCode=1;
    }

    private sealed class FixtureTransport(string speech):HttpMessageHandler
    {
        public List<string> SpeechPrompts {get;}=[];
        public List<string> PlanningPrompts {get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=body.RootElement;
            string prompt=root.GetProperty("messages")[1].GetProperty("content").GetString()!;
            string kind=root.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()!;
            string content;
            if(kind=="social_focus")
            {
                PlanningPrompts.Add(prompt);
                var offered=root.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema").GetProperty("properties").GetProperty("memory").GetProperty("enum").EnumerateArray().Select(e=>e.GetString()).ToArray();
                content=JsonSerializer.Serialize(new{goal="share",memory=offered.Contains("m0")?"m0":offered.Contains("m1")?"m1":"none"});
            }
            else{SpeechPrompts.Add(prompt);content=JsonSerializer.Serialize(new{speech,leave=false,to="all"});}
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture",choices=new[]{new{finish_reason="stop",message=new{content}}}}))};
        }
    }
}
