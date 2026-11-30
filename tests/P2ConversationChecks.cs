using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

internal static class P2ConversationChecks
{
    private static (SimulationWorld World,ConversationState Session,Frong A,Frong B) Open(string speech)
    {
        var w=new SimulationWorld(new(){InitialPopulation=2,StartingHunger=0,StartingEnergy=90});w.Props.Clear();w.Foods.Clear();
        var a=w.Creatures[0];var b=w.Creatures[1];
        for(int i=0;i<2;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=w.FindLand(new(760+i*36,490));f.NextDecision=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);}
        a.FaceTarget=b.Position;var c=w.Capture(a);a.PendingRequest=c.RequestId;
        if(!w.Apply(new(c,new("speak",a.Position,"P2 fixture",b.Id,speech))))throw new Exception("P2 fixture invitation rejected.");
        var session=w.Conversations.Single();for(int i=0;i<240&&session.Phase=="approach";i++)w.Step(.05f,false);
        if(session.Phase!="talk")throw new Exception("P2 fixture rendezvous failed.");return(w,session,a,b);
    }
    private static bool Say(SimulationWorld w,ConversationState session,string line)
    {
        ConversationFixture.UntilReady(w,session);var f=w.Creatures.First(f=>f.Id==session.NextSpeakerId);var c=w.Capture(f);f.PendingRequest=c.RequestId;
        return w.Apply(new(c,new("speak",f.Position,"P2 fixture",Message:line)));
    }
    public static async Task RunAsync(Action<bool,string> check)
    {
        var (w,session,a,b)=Open("My name is Bii. What is your name?");
        check(b.KnownPartner(a.Id)==null,"P2 pending introduction does not establish a partner fact or question");
        var before=WorldSnapshots.Capture(w);var interrupted=WorldSnapshots.Restore(before);
        check(interrupted.Creatures.Single(f=>f.Id==b.Id).KnownPartner(a.Id)==null,"P2 mid-speech reload does not infer a partner fact from accepted transcript");
        ConversationFixture.UntilReady(w,session);var known=b.KnownPartner(a.Id)!;
        check(known.Encounters==1&&known.Notes.Single().Kind=="introduction"&&known.OpenQuestion?.Text.Contains("your name")==true,"P2 delivered introduction records one encounter, attributed name quote and directed question");
        var context=w.Capture(b);check(context.SocialIntent?.LatestOtherSpeech.Contains("What is your name?")==true&&context.SocialIntent?.Goal.StartsWith("Answer")==true&&!context.CanLeaveConversation,"P2 latest heard question takes priority without an arbitrary early leave option");
        check(Say(w,session,"My name is Wop. I enjoy playing near the pond."),"P2 accepts model-shaped introduction reply");
        check(b.KnownPartner(a.Id)?.OpenQuestion!=null&&a.KnownPartner(b.Id)==null,"P2 accepted but unpresented answer cannot clear the question or teach the other creature");
        ConversationFixture.UntilReady(w,session);
        check(b.KnownPartner(a.Id)?.OpenQuestion==null&&a.KnownPartner(b.Id)?.Notes.Single().Kind=="introduction","P2 delivered answer marks a response attempt and creates reciprocal acquaintance once");
        check(Say(w,session,"I feel lonely when nobody plays with me."),"P2 feeling statement accepted");
        float speakerSadness=a.Sadness;ConversationFixture.UntilReady(w,session);var feeling=w.Capture(b);
        check(b.KnownPartner(a.Id)?.Notes.Any(n=>n.Kind=="feelings"&&n.Text.Contains("lonely"))==true&&feeling.SocialIntent?.Goal.Contains("expressed feeling")==true,"P2 personal self-report is attributed and prompts causal follow-up");
        check(a.Sadness<=speakerSadness+.01f,"P2 speech does not set the speaker's numeric sadness");
        var captured=WorldSnapshots.Capture(w);var saved=JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(captured))!;var loaded=WorldSnapshots.Restore(saved);
        var loadedKnown=loaded.Creatures.Single(f=>f.Id==b.Id).KnownPartner(a.Id)!;
        check(loadedKnown.Notes.SequenceEqual(b.KnownPartner(a.Id)!.Notes)&&loadedKnown.Encounters==1&&loadedKnown.OpenQuestion==null,"P2 notes and encounter counters round-trip once through v3 serialization");
        var legacy=saved with{Gameplay=saved.Gameplay! with{SocialMemories=saved.Gameplay!.SocialMemories!.Select(s=>s with{Acquaintances=null}).ToList()}};
        var legacyWorld=WorldSnapshots.Restore(legacy);check(legacyWorld.Creatures.Single(f=>f.Id==b.Id).KnownPartner(a.Id)==null&&legacyWorld.Creatures.Single(f=>f.Id==b.Id).SocialEpisodes.Count==b.SocialEpisodes.Count,"P2 old v3 snapshots retain the old archive but invent no new knowledge");
        var corrupt=saved with{Gameplay=saved.Gameplay! with{SocialMemories=saved.Gameplay!.SocialMemories!.Select(s=>s.Id==b.Id?s with{Acquaintances=[loadedKnown,loadedKnown]}:s).ToList()}};
        bool invalid=false;try{WorldSnapshots.Restore(corrupt);}catch(InvalidDataException){invalid=true;}check(invalid,"P2 duplicate acquaintance owners are rejected before restore");
        string[] statements=["I like fishing by the pond.","I want to learn a new game.","I prefer climbing rocks.","I saw a bright flower.","I hope to make a fishing rod.","I enjoyed walking along the river.","I feel happy when we play.","I prefer quiet evenings.","I want to build a shelter.","I saw a large tree.","I plan to help at the workshop.","I love exploring new paths.","I feel proud of my work.","I want to visit the river.","I saw a red mushroom.","I prefer playing in the shade.","I hope to find a quiet home.","I like watching the sunset."];
        foreach(string statement in statements)check(Say(w,session,statement),"P2 varied scripted line accepted");
        ConversationFixture.UntilReady(w,session);
        check(session.Lines.Count>=15&&w.Conversations.Contains(session)&&a.KnownPartner(b.Id)!.Notes.Count==SimulationWorld.PartnerNoteLimit&&b.KnownPartner(a.Id)!.Notes.Count==SimulationWorld.PartnerNoteLimit,"P2 healthy conversation exceeds ten lines while facts remain bounded (mechanics only)");
        var tired=w.Creatures.First(f=>f.Id==session.NextSpeakerId);tired.Hunger=80;check(w.Capture(tired).CanLeaveConversation,"P2 physical needs immediately offer departure irrespective of line count");
        tired.Hunger=95;w.Step(.05f);check(!w.Conversations.Contains(session)&&w.ConversationDiagnostics.Any(d=>d.Cause=="hunger"),"P2 urgent hunger retains the engine exit path");
        var fatigue=new[]{"Is this place safe?","This area is safe.","Do you think this place is safe?","We are safe here.","Is the area safe?","Is this place safe today?"}.Select((text,i)=>new ConversationLine(i%2==0?a.Id:b.Id,text,i)).ToArray();
        check(SimulationWorld.TopicFatigued(fatigue)&&!SimulationWorld.TopicFatigued(statements.Take(6).Select((text,i)=>new ConversationLine(i%2==0?a.Id:b.Id,text,i))),"P2 repeated safety questions create fatigue, varied personal details do not");
        var remembered=loaded.Creatures.Single(f=>f.Id==b.Id);
        for(int i=0;i<20;i++)remembered.Memories.Add(new(loaded.Time,a.Id,"Food is safe near berry patch "+i));
        var retrieval=loaded.RetrieveSocialMemory(remembered,a.Id,"Why do you feel lonely?");
        check(retrieval.Count<=loaded.Settings.Minds.RetrievedMemories&&retrieval.Any(m=>m.Text.Contains("self-reported")&&m.Text.Contains("lonely"))&&remembered.MemoryTermIndex.Count<=512,"P2 retrieval prioritizes attributed partner feelings despite repeated survival records and keeps cache bounded");
        // Matched fake transport checks the actual request path, not real token savings or intelligence.
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192,EnableThinking=true,ReasoningTokenBudget=256,SystemPrompt="PRIVATE SYSTEM GUIDANCE",SocialPrompt="PRIVATE SOCIAL GUIDANCE"},new(){RegistryId="sun-default",ApiModelId="fixture",Endpoint="http://fixture/v1",ContextLength=8192,EnableThinking=true,ReasoningTokenBudget=256,SystemPrompt="PRIVATE SYSTEM GUIDANCE",SocialPrompt="PRIVATE SOCIAL GUIDANCE"}];
        using var transport=new ReplyTransport();using var http=new HttpClient(transport);var compactRows=new List<PromptAttempt>();var legacyRows=new List<PromptAttempt>();
        var compact=new LocalInferenceProvider(profiles,http){EvaluationTrace=compactRows.Add};var baseline=new LocalInferenceProvider(profiles,http){LegacyPromptsForEvaluation=true,EvaluationTrace=legacyRows.Add};
        var fixture=feeling with{Awareness="Unrelated awareness "+new string('x',1500),PlanSocialTurn=false,RecentOwnSpeech="I enjoy exploring.",RequestId=Guid.NewGuid()};
        await baseline.DecideAsync(fixture,default);await compact.DecideAsync(fixture,default);
        var trace=compactRows.Single();string prompt=trace.Prompt??"";check(prompt.Length<legacyRows.Single().Prompt!.Length&&prompt.Contains("lonely")&&!prompt.Contains("Unrelated awareness")&&prompt.Contains("PRIVATE SYSTEM GUIDANCE")&&prompt.Contains("PRIVATE SOCIAL GUIDANCE"),"P2 actual compact request removes unrelated dossier text while preserving latest heard speech and both editable prompts");
        check(trace.RequestId==fixture.RequestId&&trace.InputTokens==42&&trace.OutputTokens==12&&trace.ReasoningTokens==3&&trace.CachedInputTokens==null&&trace.VisibleJson?.Contains("Would you")==true&&!trace.VisibleJson.Contains("DO NOT LOG HIDDEN REASONING")&&trace.FinishReason=="stop"&&trace.Budget is {ThinkingRequested:true,TotalTokenLimit:<=376},"P2 opt-in trace preserves request identity, exact/unknown usage, visible output and owner's Thinking budget");
        check(transport.Thinking.All(v=>v),"P2 matched comparison never disables saved Thinking");
    }
    private sealed class ReplyTransport:HttpMessageHandler
    {
        public List<bool> Thinking=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            using var json=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));var root=json.RootElement;Thinking.Add(root.GetProperty("enable_thinking").GetBoolean());
            string content="{\"speech\":\"Would you like to play near the pond?\",\"leave\":false,\"to\":\"all\"}";
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model=root.GetProperty("model").GetString(),choices=new[]{new{finish_reason="stop",message=new{content,reasoning_content="DO NOT LOG HIDDEN REASONING"}}},usage=new{prompt_tokens=42,completion_tokens=12,completion_tokens_details=new{reasoning_tokens=3}}}),Encoding.UTF8,"application/json")};
        }
    }
}
