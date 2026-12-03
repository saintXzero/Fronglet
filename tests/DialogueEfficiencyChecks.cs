using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class DialogueEfficiencyChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        check(LocalInferenceProvider.CopiesLongPassage("I think how colors change with the angle of the sunlight is fascinating.","How colors change with the angle of the sunlight is fascinating.")&&!LocalInferenceProvider.CopiesLongPassage("Yes, I enjoy fishing too.","I enjoy fishing."),"long copied passages are distinguished from short natural agreements");
        var profiles=new[]{"ground-default","sun-default"}.Select(id=>new ModelProfile{RegistryId=id,ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192,MaxOutputTokens=180,PresencePenalty=.625f,SystemPrompt="EDITABLE PRIVATE GUIDANCE",SocialPrompt="EDITABLE SOCIAL GUIDANCE"}).ToArray();
        using var transport=new Transport();using var http=new HttpClient(transport);
        var c=DialogueEfficiencyRun.Fixture(profiles[0],"preference");
        var old=new LocalInferenceProvider(profiles,http){V034SpeechForEvaluation=true};await old.DecideAsync(c,default);
        var current=new LocalInferenceProvider(profiles,http);await current.DecideAsync(c,default);
        var before=transport.Bodies[0];var after=transport.Bodies[1];string Text(JsonElement b)=>string.Join("\n",b.GetProperty("messages").EnumerateArray().Select(m=>m.GetProperty("content").GetString()));
        string original=Text(before),compact=Text(after);
        check(compact.Length<original.Length&&compact.Contains("EDITABLE PRIVATE GUIDANCE")&&compact.Contains("EDITABLE SOCIAL GUIDANCE"),"compact dialogue preserves both editable guides while removing redundant instructions");
        check(compact.Split("Fishing helped me relax earlier.",StringSplitOptions.None).Length==2&&!compact.Contains("My recent sentences")&&!compact.Contains("curious, sociable"),"own history appears once without a duplicate forbidden quotation or personality readout");
        check(after.GetProperty("messages").EnumerateArray().Last().GetProperty("content").GetString()!.Contains("First answer their question about yourself"),"latest heard question remains last with an answer-first task");
        check(after.GetProperty("presence_penalty").GetSingle()==.625f&&after.GetProperty("max_tokens").GetInt32()<=180,"speech-only variety setting is sent with the existing answer ceiling");
        var direct=ModelRequestPolicy.PrepareRequest(profiles[0] with{ApiModelId="qwen3.5-4b",ResponseMode="qwen_direct"},after);
        check(direct["presence_penalty"]?.ToString()=="0.625","direct Qwen transport retains the explicitly selected speech penalty");
        bool invalid=false;try{(profiles[0] with{PresencePenalty=float.NaN}).Validate();}catch(InvalidDataException){invalid=true;}check(invalid,"invalid speech sampling is rejected before network dispatch");
        var restoredProfile=JsonSerializer.Deserialize<ModelProfile>(JsonSerializer.Serialize(profiles[0]));
        check(restoredProfile==profiles[0]&&JsonSerializer.Deserialize<ModelProfile>("{\"RegistryId\":\"sun-default\",\"ApiModelId\":\"old\"}")!.PresencePenalty==0,"sampling roundtrip preserves precision and older profiles keep penalties off");

        using var identityTransport=new Transport("I am Wop.","I enjoy fishing.");using var identityHttp=new HttpClient(identityTransport);
        var identity=new LocalInferenceProvider(profiles,identityHttp);var repaired=await identity.DecideAsync(c,default);
        check(repaired.Message=="I enjoy fishing."&&identity.HttpRequests==2&&identity.Retries==1,"another participant's identity receives exactly one repair rather than being spoken");
        using var agreementTransport=new Transport("Yes, I enjoy fishing too.");using var agreementHttp=new HttpClient(agreementTransport);
        var agreement=new LocalInferenceProvider(profiles,agreementHttp);var agreed=await agreement.DecideAsync(c,default);
        check(agreed.Message=="Yes, I enjoy fishing too."&&agreement.HttpRequests==1,"ordinary brief agreement is spoken without a repetition repair");
        var world=P2ConversationRun.MakeWorld("off","preference");var session=world.Conversations.Single();var actor=world.Creatures.Single(f=>f.Id==session.NextSpeakerId);
        var turn=world.Capture(actor);actor.PendingRequest=turn.RequestId;
        const string complete="I would like to make a fishing rod so we can gather food together. I have not made one before, so I would need to learn how first.";
        check(turn.SpeechCharacterLimit==512&&world.Apply(new(turn,new("speak",actor.Position,"fixture",Message:complete))),"gameplay accepts a complete bounded reply beyond the old 100-character grammar ceiling");
        ConversationFixture.UntilReady(world,session);var copy=WorldSnapshots.Restore(WorldSnapshots.Capture(world));
        check(copy.Conversations.Single().Lines.Last().Text==complete&&copy.Creatures.Single(f=>f.Id==actor.Id).RecentOwnSpeech.Contains(complete),"longer delivered replies survive social memory, save and rollback without fragments");
        var tiny=profiles.Select(p=>p with{ContextLength=1024,EnableThinking=true,ReasoningTokenBudget=512}).ToArray();
        var longHistory=c with{ConversationMessage="Bii: "+new string('a',400)+" | Wop: "+new string('b',400)+" | Wop: What do you enjoy doing?"};
        using var boundedTransport=new Transport();using var boundedHttp=new HttpClient(boundedTransport);var bounded=new LocalInferenceProvider(tiny,boundedHttp);
        await bounded.DecideAsync(longHistory,default);string boundedText=Text(boundedTransport.Bodies.Single());
        check(boundedText.Contains("What do you enjoy doing?")&&!boundedText.Contains(new string('a',400))&&!boundedText.Contains(new string('b',400))&&boundedText.Contains("EDITABLE PRIVATE GUIDANCE"),"tight context drops whole older history records while retaining the latest question and owner guidance");
    }
    private sealed class Transport(params string[] replies):HttpMessageHandler
    {
        internal List<JsonElement> Bodies=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));Bodies.Add(body.RootElement.Clone());
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture",choices=new[]{new{finish_reason="stop",message=new{content=JsonSerializer.Serialize(new{speech=replies.Length==0?"I enjoy fishing.":replies[Math.Min(Bodies.Count-1,replies.Length-1)],leave=false,to="all"})}}}}),Encoding.UTF8,"application/json")};
        }
    }
}
