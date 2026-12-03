using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class ConversationStateChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        var world=P2ConversationRun.MakeWorld("off","preference");var session=world.Conversations.Single();
        void Deliver(string text)
        {
            ConversationFixture.UntilReady(world,session);var f=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);
            var c=world.Capture(f);f.PendingRequest=c.RequestId;if(!world.Apply(new(c,new("speak",f.Position,"state fixture",Message:text))))throw new InvalidOperationException("State fixture speech failed: "+text);
            ConversationFixture.UntilReady(world,session);
        }
        Deliver("I prefer mushrooms.");var own=session.Lines.Last();
        Deliver("What food do you prefer?");var question=session.Lines.Last();
        var actor=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);var c=world.Capture(actor);var state=c.TurnState;
        check(state is{RetrievalNeed:ConversationRetrievalNeed.AnswerSelf,Policy:ConversationTurnPolicy.Answer,ResponseAttempted:false}&&state.QuestionId==question.Id&&state.ActorId==own.SpeakerId&&state.Facts.Single().MessageId==own.Id,"derived turn state keeps the actual addressed question and actor's own delivered preference source");
        check(c.Evidence is{Count:>0}&&c.Evidence[0].Text.Contains("I said: I prefer mushrooms.")&&!c.Evidence.Any(e=>e.Text.Contains("self-reported: I enjoy fishing")),"a question about you ranks your own quotation instead of adopting the questioner's preference");
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(world));var restoredContext=restored.Capture(restored.Creatures.Single(f=>f.Id==actor.Id));
        check(restoredContext.TurnState?.QuestionId==state?.QuestionId&&restoredContext.TurnState?.Facts.Single().MessageId==own.Id,"turn state rebuilds after save/load from delivered evidence without a new saved ledger");
        var peer=world.Creatures.Single(f=>f.Id!=actor.Id);var irrelevant=state! with{RetrievalNeed=ConversationRetrievalNeed.None,QuestionId=null,QuestionText=""};
        check(world.RetrieveSocialMemory(actor,peer.Id,"Hello there.",true,irrelevant).Count==0,"ordinary unrelated greetings abstain from injecting partner memories");
        var partnerQuestion=state! with{RetrievalNeed=ConversationRetrievalNeed.AnswerPartner,QuestionText="Do you remember my favorite activity?"};
        check(world.RetrieveSocialMemory(actor,peer.Id,partnerQuestion.QuestionText,true,partnerQuestion).First().Text.Contains("self-reported: I enjoy fishing"),"questions about the partner retrieve that partner's attributed quotation");

        Guid self=Guid.NewGuid(),p=Guid.NewGuid(),third=Guid.NewGuid(),sid=Guid.NewGuid();var all=new List<Guid>{self,p,third};
        var privateQuestion=new ConversationLine(p,"What do you like?",0,third,Guid.NewGuid(),all,"delivered");
        var unheardQuestion=new ConversationLine(p,"How are you feeling?",0,self,Guid.NewGuid(),[p,third],"delivered");
        var notMine=SimulationWorld.BuildPreviewTurnState(sid,self,p,[privateQuestion,unheardQuestion]);
        check(notMine.QuestionId==null,"heard private questions for others and unheard addressed turns create no response obligation");
        var heardQuestion=privateQuestion with{RecipientId=self,Id=Guid.NewGuid()};var attempted=new ConversationLine(self,"I am a table.",1,p,Guid.NewGuid(),all,"delivered");
        var response=SimulationWorld.BuildPreviewTurnState(sid,self,p,[heardQuestion,attempted]);
        check(response.QuestionId==heardQuestion.Id&&response.ResponseAttempted&&response.Policy==ConversationTurnPolicy.Respond,"state records a response attempt without claiming semantic correctness");
        var otherQuestion=new ConversationLine(third,"What is your name?",1,self,Guid.NewGuid(),all,"delivered");
        var newest=heardQuestion with{Time=2,Text="What would you make?",Id=Guid.NewGuid()};
        var multiple=SimulationWorld.BuildPreviewTurnState(sid,self,p,[heardQuestion,otherQuestion,newest]);
        check(multiple.QuestionId==newest.Id&&multiple.AddresseeId==p&&multiple.PlanningReason=="competing_questions","competing questions retain the newest actual question rather than dictionary insertion order");
        var ownChat=new ConversationLine(self,"I prefer mushrooms.",0,p,Guid.NewGuid(),all,"delivered");
        var preview=SimulationWorld.BuildPreviewTurnState(sid,self,p,[ownChat,heardQuestion]);
        check(preview.Facts.Single().SpeakerId==self&&preview.Facts.Single().MessageId==ownChat.Id,"text-only preview derives provenance from accepted chat lines without a disposable world");

        var report=new ConversationLine(p,"I prefer berries.",0,self,Guid.NewGuid(),all,"delivered");
        var ask=new ConversationLine(p,"Do you remember my favorite food?",1,self,Guid.NewGuid(),all,"delivered");
        var detail=new ConversationLine(third,"I prefer apples.",2,self,Guid.NewGuid(),all,"delivered");
        var pending=heardQuestion with{Delivery="pending",Id=Guid.NewGuid()};var interrupted=pending with{Delivery="interrupted",Id=Guid.NewGuid()};
        var group=SimulationWorld.BuildPreviewTurnState(sid,self,third,[report,ask,detail,pending,interrupted]);
        check(group.QuestionId==ask.Id&&group.Facts.Single().MessageId==report.Id&&group.Facts.Single().SpeakerId==p,"a newer third-party preference and undelivered questions do not replace the actual questioner's attributed evidence");
        check(world.RetrieveSocialMemory(actor,Guid.NewGuid(),partnerQuestion.QuestionText,true,partnerQuestion).First().Text.Contains("self-reported: I enjoy fishing"),"retrieval follows the actual questioner even when latest speaker differs");

        var profiles=new[]{"ground-default","sun-default"}.Select(id=>new ModelProfile{RegistryId=id,ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192,SystemPrompt="EXACT OWNER SYSTEM",SocialPrompt="EXACT OWNER SOCIAL"}).ToArray();
        using var transport=new Transport();using var http=new HttpClient(transport);
        var candidate=new LocalInferenceProvider(profiles,http);await candidate.DecideAsync(c with{PlanSocialTurn=true,PlanningKey="ordinary"},default);
        var old=new LocalInferenceProvider(profiles,http){V035SpeechForEvaluation=true};await old.DecideAsync(c with{RequestId=Guid.NewGuid(),PlanSocialTurn=true,PlanningKey="ordinary"},default);
        check(candidate.SocialPlanRequests==0&&candidate.HttpRequests==1&&old.SocialPlanRequests==1&&old.HttpRequests==2,"unambiguous derived turn state removes the optional planner request while v0035 control retains it");
        string body=transport.Bodies[0].GetProperty("messages").ToString();
        check(body.Contains("EXACT OWNER SYSTEM")&&body.Contains("EXACT OWNER SOCIAL")&&body.Split("I prefer mushrooms.",StringSplitOptions.None).Length==2&&!body.Contains(own.Id!.Value.ToString()),"compact state renders one attributed quotation, preserves editable guides and omits internal identifiers");
        using var conflictTransport=new Transport();using var conflictHttp=new HttpClient(conflictTransport);var conflict=new LocalInferenceProvider(profiles,conflictHttp);
        await conflict.DecideAsync(c with{RequestId=Guid.NewGuid(),PlanSocialTurn=true,PlanningKey="concern",TurnState=state! with{PlanningReason="salient_concern",Policy=ConversationTurnPolicy.Deliberate}},default);
        check(conflict.SocialPlanRequests==1&&conflict.HttpRequests==2,"salient ambiguous state retains the bounded optional social planner");
    }
    private sealed class Transport:HttpMessageHandler
    {
        internal List<JsonElement> Bodies=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var doc=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var body=doc.RootElement.Clone();Bodies.Add(body);
            bool focus=body.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()=="social_focus";
            string text=focus?"{\"goal\":\"answer\",\"memory\":\"none\"}":"{\"speech\":\"I prefer mushrooms, and could gather some together.\",\"leave\":false,\"to\":\"all\"}";
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture",choices=new[]{new{finish_reason="stop",message=new{content=text}}}}),Encoding.UTF8,"application/json")};
        }
    }
}
