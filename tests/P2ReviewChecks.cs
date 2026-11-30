using System.Net;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Additional contract probes from Sam's live review. Kept separate so the
// previously reported full regression count and these new failures stay distinct.
internal static class P2ReviewChecks
{
    public static async Task RunAsync()
    {
        var rows=new List<object>();int failures=0;
        async Task Probe(string name,Func<Task<bool>> body)
        {
            bool passed=false;string? error=null;
            try{passed=await body();}catch(Exception e){error=e.ToString();}
            if(!passed)failures++;rows.Add(new{name,passed,error});Console.WriteLine($"P2_REVIEW_{(passed?"PASS":"FAIL")} {name}"+(error==null?"":" "+error));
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

        Directory.CreateDirectory("work");File.WriteAllText("work/p2-review-results.json",JsonSerializer.Serialize(new{failedProbes=failures,probes=rows},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"P2_REVIEW failed={failures} total={rows.Count}");if(failures>0)Environment.ExitCode=1;
    }

    private sealed class FixtureTransport(string speech):HttpMessageHandler
    {
        public List<string> SpeechPrompts {get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=body.RootElement;
            string prompt=root.GetProperty("messages")[1].GetProperty("content").GetString()!;
            string kind=root.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()!;
            string content;
            if(kind=="social_focus")content=JsonSerializer.Serialize(new{goal="share",memory=prompt.Contains("m0:",StringComparison.Ordinal)?"m0":"m1"});
            else{SpeechPrompts.Add(prompt);content=JsonSerializer.Serialize(new{speech,leave=false,to="all"});}
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model="fixture",choices=new[]{new{finish_reason="stop",message=new{content}}}}))};
        }
    }
}
