using System.Numerics;
using System.Net;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
internal static class SocialCognitionChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        SimulationWorld World(int n=6,int limit=12)
        {
            var w=new SimulationWorld(new(){InitialPopulation=n,Minds=new(){ActiveTalkers=limit}});w.Props.Clear();
            for(int i=0;i<n;i++){var f=w.Creatures[i];f.Position=f.PreviousPosition=f.Target=new(760+i%3*25,490+i/3*50);f.Hunger=0;f.Energy=90;f.NextDecision=1000;}
            return w;
        }
        void Tick(SimulationWorld w,float seconds){for(int i=0;i<seconds/.05f;i++)w.Step(.05f);}
        bool Open(SimulationWorld w,int a,int b,string speech="What do you enjoy doing?")
        {var f=w.Creatures[a];var other=w.Creatures[b];f.FaceTarget=other.Position;var c=w.Capture(f);f.PendingRequest=c.RequestId;return w.Apply(new(c,new("speak",f.Position,"Greeting",other.Id,speech)));}
        bool Say(SimulationWorld w,ConversationState group,string speech)
        {ConversationFixture.UntilReady(w,group);var f=w.Creatures.First(f=>f.Id==group.NextSpeakerId);var c=w.Capture(f);f.PendingRequest=c.RequestId;return w.Apply(new(c,new("speak",f.Position,"Reply",Message:speech)));}
        var queued=World(limit:2);check(Open(queued,0,1)&&Open(queued,2,3)&&Open(queued,4,5)&&queued.ActiveTalkers==2&&queued.WaitingConversations.Count==2,"global talker cap queues new conversations independently of living population");
        check(queued.Creatures.Count==6&&queued.Creatures.Skip(2).All(f=>f.ConversationPartnerId==null),"waiting invitations do not freeze the remaining population into conversation mode");
        var saved=WorldSnapshots.Capture(queued);var load=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(saved))!);
        check(load.WaitingConversations.SequenceEqual(queued.WaitingConversations)&&load.Settings.Minds.ActiveTalkers==2,"conversation admission queue and per-world cognition tuning persist");
        queued.LeaveConversation(queued.Creatures[0].Id);queued.Step(.05f);check(queued.Conversations.Single().Contains(queued.Creatures[2].Id)&&queued.WaitingConversations.Count==1&&queued.ActiveTalkers==2,"available conversation capacity admits the oldest valid invitation");
        var stale=WorldSnapshots.Restore(saved);stale.Creatures[2].Hunger=95;stale.LeaveConversation(stale.Creatures[0].Id);stale.Step(.05f);
        check(stale.Conversations.Single().Contains(stale.Creatures[4].Id)&&stale.WaitingConversations.Count==0,"survival needs discard an unsuitable invitation without blocking later pairs");
        var memories=World();var self=memories.Creatures[0];var friend=memories.Creatures[1];var rival=memories.Creatures[2];
        self.Memories.Add(new(0,friend.Id,"Friend said they enjoy fishing."));self.Memories.Add(new(0,rival.Id,"Rival was near a tree."));self.Memories.Add(new(0,friend.Id,"Friend wants to make a fishing rod."));
        var found=memories.RetrieveSocialMemory(self,friend.Id,"fishing rod plans");check(found.Count>=2&&found[0].OtherId==friend.Id&&found[0].Text.Contains("rod"),"retrieval ranks the named person's relevant experience above unrelated recent memories");
        self.FaceTarget=friend.Position;var context=memories.Capture(self);
        check(context.SocialMemory.Contains("affinity")&&context.SocialMemory.Contains("fishing")&&context.Evidence!.Count>0,"actual decision context includes an attributed relationship dossier and selected memories");
        check(Open(memories,0,1),"memory fixture starts conversation");Tick(memories,2);var group=memories.Conversations.Single();ConversationFixture.UntilReady(memories,group);
        check(self.SocialEpisodes.Count>0&&friend.SocialEpisodes.Count>0&&self.RecentOwnSpeech.Count==1,"accepted audible speech enters participants' persistent personal histories");
        check(Say(memories,group,"I prefer fishing to chopping trees."),"new social reply is accepted");
        var speaker=memories.Creatures.First(f=>f.Id==group.LastSpeakerId);ConversationFixture.UntilReady(memories,group);group.NextSpeakerId=speaker.Id;
        check(!Say(memories,group,"I prefer fishing to chopping trees.")&&speaker.RepetitionHint.Length>0,"repetition guard requests one grounded alternative instead of replaying a sentence");
        check(!Say(memories,group,"I prefer fishing to chopping trees.")&&!memories.Conversations.Contains(group),"a second repeated reply ends the exchange instead of creating an infinite retry loop");
        var archive=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(WorldSnapshots.Capture(memories)))!);
        check(archive.Creatures[0].SocialEpisodes.SequenceEqual(self.SocialEpisodes)&&archive.Creatures[0].RecentOwnSpeech.SequenceEqual(self.RecentOwnSpeech),"retrieval archives and anti-repetition history survive save/rollback snapshots");
        var invalid=WorldSnapshots.Capture(memories);var state=invalid.Gameplay!.SocialMemories!.First();var corrupt=invalid with{Gameplay=invalid.Gameplay with{SocialMemories=[state with{Episodes=[new(Guid.NewGuid(),friend.Id,friend.Id,double.NaN,"Claim","topic")]}]}};
        bool rejected=false;try{WorldSnapshots.Restore(corrupt);}catch(InvalidDataException){rejected=true;}check(rejected,"nonfinite archived social evidence is rejected before world replacement");
        var legacy=WorldSnapshots.Restore(invalid with{Gameplay=invalid.Gameplay with{SocialMemories=null,WaitingConversations=null}});check(legacy.Creatures.All(f=>f.SocialEpisodes.Count==0),"old snapshots do not invent a personal speech archive");
        var profiles=new[]{new ModelProfile{RegistryId="ground-default",ApiModelId="fixture-ground",Endpoint="http://fixture/v1"},new ModelProfile{RegistryId="sun-default",ApiModelId="fixture-sun",Endpoint="http://fixture/v1"}};
        var local=profiles.Select(p=>p with{Endpoint="http://127.0.0.1:1244/v1"}).ToArray();
        var observed=local.Select(p=>new BackendModelObservation(p.RegistryId,p.ApiModelId,p.Endpoint,4,2048,true,"fixture")).ToArray();
        var guarded=PlayCalibration.WithCacheGuard(local,observed);
        check(guarded.All(p=>p.ConcurrencyLimit==1)&&local.All(p=>p.ConcurrencyLimit==4),"small loaded local contexts get explicit per-model client cache guards without changing source profiles or backend slots");
        check(PlayCalibration.WithCacheGuard(local,observed.Select(b=>b with{ContextLength=8192}).ToArray()).All(p=>p.ConcurrencyLimit==4),"cache guard retains configured client concurrency when a larger loaded context is observed");
        using var transport=new SocialTransport();using var http=new HttpClient(transport);var provider=new LocalInferenceProvider(profiles,http);
        var prepared=context with{CreatureId=Guid.NewGuid(),ConversationMode=true,ConversationSessionId=Guid.NewGuid(),PlanSocialTurn=true,PlanningKey="one-exchange",ConversationMessage="Friend: What do you remember about my plans?"};
        await provider.DecideAsync(prepared,default);await provider.DecideAsync(prepared with{RequestId=Guid.NewGuid(),ConversationMessage="Friend: Shall we go fishing?"},default);
        check(provider.SocialPlanRequests==1&&provider.HttpRequests==3&&transport.FocusCalls==1,"short planning is cached per exchange rather than adding a model call to every reply");
        check(transport.Bodies.Last().Contains("fishing")&&!transport.Bodies.Last().Contains("My recent sentences")&&transport.Bodies.Last().Contains("never copy their words"),"production speech requests retain evidence while avoiding verbatim negative repetition lists");
        await provider.DecideAsync(prepared with{PlanningKey="new-evidence"},default);check(provider.SocialPlanRequests==2,"a changed salient-evidence planning key refreshes the cached social intention");
        var oversized=prepared with{PlanSocialTurn=false,SocialMemory="About Friend: last seen alive; proof is personal.\n"+string.Join("\n",Enumerable.Range(0,30).Select(i=>$"m{i}: record-{i} "+new string('x',200)))};
        await provider.DecideAsync(oversized,default);
        check(transport.Bodies.Last().Contains("proof is personal")&&!transport.Bodies.Last().Contains("record-29"),"speech compaction preserves relationship proof while dropping whole low-ranked memories to fit a small loaded context");
        var tuning=new CognitionTuning{InferencePermits=2,ActiveTalkers=4,Planning="social"};
        var trial=await PlayCalibration.RunTrialAsync("slow",profiles,tuning,40,null,default,new(profiles,http));
        check(trial.Passed&&trial.Turns.Length==40&&trial.PeakConcurrent<=2&&trial.PeakConversations<=2,"40-agent calibration uses bounded decisions and conversation admission rather than a simultaneous request burst");
        check(trial.Turns.GroupBy(t=>t.ConversationId).All(g=>g.Select(t=>t.Round).SequenceEqual(new[]{0,1})),"calibration preserves serial turns within every pair");
        check(trial.InputTokens==1600&&trial.OutputTokens==800&&trial.PlanRequests==40,"calibration accounts for the extra planning requests and exact provider token usage");
        var permitTrial=await PlayCalibration.RunPermitProbeAsync(profiles,24,4,null,default,new(profiles,http));
        check(permitTrial.Passed&&permitTrial.PeakPermits==4&&permitTrial.Turns.Count(t=>t.Round==2)==3,"permit benchmark mixes ordinary decisions and two-permit reviews while measuring a saturated limit");
        using var canceled=new CancellationTokenSource();canceled.Cancel();bool stopped=false;try{await PlayCalibration.RunTrialAsync("fast",profiles,tuning,40,null,canceled.Token,new(profiles,http));}catch(OperationCanceledException){stopped=true;}check(stopped,"calibration cancellation stops queued conversations without inventing completed turns");
    }
    private sealed class SocialTransport:HttpMessageHandler
    {
        public int FocusCalls;public List<string> Bodies=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            var body=await request.Content!.ReadAsStringAsync(token);using var data=JsonDocument.Parse(body);string model=data.RootElement.GetProperty("model").GetString()!;string stage=data.RootElement.GetProperty("response_format").GetProperty("json_schema").GetProperty("name").GetString()!;
            lock(Bodies)Bodies.Add(body);await Task.Delay(3,token);bool focus=stage=="social_focus";if(focus)Interlocked.Increment(ref FocusCalls);
            string content=stage=="frong_speech"&&body.Contains("Would you like to make a fishing rod?",StringComparison.Ordinal)?"{\"speech\":\"I would rather make an axe.\",\"leave\":false,\"to\":\"all\"}":focus?"{\"goal\":\"ask\",\"memory\":\"m0\"}":stage=="self_review"?"{\"goal\":\"explore\",\"summary\":\"I will learn more about my companions.\"}":stage=="frong_action"?"{\"action\":\"wait\"}":"{\"speech\":\"Would you like to make a fishing rod?\",\"leave\":false,\"to\":\"all\"}";
            return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model,choices=new[]{new{finish_reason="stop",message=new{content}}},usage=new{prompt_tokens=20,completion_tokens=10,completion_tokens_details=new{reasoning_tokens=0}}}),Encoding.UTF8,"application/json")};
        }
    }
}
