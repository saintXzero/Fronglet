using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

namespace Fronglet.GameplaySoak;
internal static class SelfTests
{
    private static int _checks;
    private static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("FAIL: "+name);_checks++;Console.WriteLine("PASS: "+name);}
    private static async Task Until(Func<bool> condition){var timer=Stopwatch.StartNew();while(!condition()){if(timer.Elapsed.TotalSeconds>5)throw new TimeoutException("Fixture deadline");await Task.Delay(10);}}
    private static DecisionContext Context(bool meditate=false)=>new(Guid.NewGuid(),Guid.NewGuid(),0,10,90,Vector2.Zero,null,Vector2.One,MeditationMode:meditate);
    internal static async Task<int> Run()
    {
        string scratch=Path.Combine(Path.GetTempPath(),"fronglet-gameplay-soak-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(scratch);
        try
        {
            await SchedulerChecks();await LeaseChecks(scratch);await StagedConversationChecks();
            foreach(string mode in new[]{"mock","loopback"})
            {
                string file=Path.Combine(scratch,mode+".jsonl");var o=new Options(mode,file,2,2,8,2,2,4317);
                using(var report=new Report(file))Check(await new Runner(o,report).Run(default),mode+" repeated moving-world runner");
                VerifyReport(file,2,false,mode);
            }
            string cancelFile=Path.Combine(scratch,"cancel.jsonl");using(var cancel=new CancellationTokenSource(TimeSpan.FromMilliseconds(900)))using(var report=new Report(cancelFile))Check(!await new Runner(new("loopback",cancelFile,2,2,15,0,1,4317),report).Run(cancel.Token),"canceled runner returns failure");
            VerifyReport(cancelFile,0,true,"loopback");
            // Fixed-size latency and budget buffers: test actual reused metrics overflow.
            var metrics=new LabMetrics(false);var c=Context();var r=new DecisionResult(c,new("wait",Vector2.Zero,"fixture"),Timing:new(1,0,2));
            for(int i=0;i<100001;i++)metrics.Decision(r,true,"received",3);
            var row=metrics.Snapshot().Single(m=>m.Profile=="overall");Check(row.DecisionsReceived==100001&&row.Reaction.Samples==100001&&row.Reaction.P95==null,"latency overflow preserves totals and suppresses incomplete percentiles");
            Console.WriteLine($"GAMEPLAY_SOAK_SELF_TEST_OK {_checks}");return 0;
        }
        finally{Directory.Delete(scratch,true);}
    }
    // Explicit integration probe, separate from the independent synthetic self-test suite.
    internal static async Task<int> BoundaryFixture()
    {
        var setup=Runner.FixtureSetup();using var fixture=new BoundaryTransport();using var http=new HttpClient(fixture);
        using var scope=LocalInferenceProvider.StartGameplayBenchmarkScope();
        var provider=new LocalInferenceProvider(setup.Profiles,http,LocalModelSetup.BindingFor,owns:_=>false);
        var first=provider.DecideAsync(Context() with{ModelProfile="ground-default"},default);
        await fixture.First.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var before=provider.ReadGameplayAttemptCounters().Single(x=>x.Profile=="ground-default");
            Check(before.Started==1&&before.Finished==0,"actual in-flight dispatch at sampled boundary (Dot hook active)");
        }
        finally{fixture.Release.TrySetResult();}
        await first;
        var end=provider.ReadGameplayAttemptCounters().Single(x=>x.Profile=="ground-default");
        Check(end.Started==2&&end.Finished==2&&end.RetryStarted==1&&end.HardFailures==0,"actual bounded retry drains to zero");
        bool blocked=false;try{await provider.DecideAsync(Context() with{ModelProfile="sun-default"},default);}catch(ModelResponseException ex)when(ex.Category=="KvCapacity"){blocked=true;}
        var sun=provider.ReadGameplayAttemptCounters().Single(x=>x.Profile=="sun-default");
        Check(blocked&&sun.Started==1&&sun.Finished==1&&sun.HardFailures==1,"actual HTTP KV failure remains attributed to the second selected profile");
        Console.WriteLine("FRONGLET_ENDURANCE_BOUNDARY_FIXTURE_OK 3");return 0;
    }
    private sealed class BoundaryTransport:HttpMessageHandler
    {
        internal readonly TaskCompletionSource First=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int n;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel)
        {
            int k=Interlocked.Increment(ref n);
            if(k==1){First.TrySetResult();await Release.Task.WaitAsync(cancel);}
            if(k==3)return new(System.Net.HttpStatusCode.ServiceUnavailable){Content=new StringContent("KV allocation failed")};
            using var body=JsonDocument.Parse(await req.Content!.ReadAsStringAsync(cancel));
            string content=k==1?"{":JsonSerializer.Serialize(new{action="wait"});
            return new(System.Net.HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model=body.RootElement.GetProperty("model").GetString(),
                choices=new[]{new{finish_reason="stop",message=new{content}}}}))};
        }
    }
    private static void VerifyReport(string path,int completed,bool canceled,string mode)
    {
        var docs=File.ReadLines(path).Select(line=>JsonDocument.Parse(line)).ToArray();
        try
        {
            var rows=docs.Select(d=>d.RootElement).ToArray();string Kind(JsonElement r)=>r.GetProperty("kind").GetString()!;
            Check(Kind(rows[0])=="header"&&Kind(rows[^1])=="footer"&&rows.Select((r,i)=>r.GetProperty("sequence").GetInt64()==i+1).All(b=>b),"stream envelope/order/footer");
            var footer=rows[^1].GetProperty("data");Check(footer.GetProperty("completedCycles").GetInt32()==completed&&footer.GetProperty("canceled").GetBoolean()==canceled,"completion/cancellation accounting");
            if(!canceled)
            {
                var summaries=rows.Where(r=>Kind(r)=="cycle_summary").Select(r=>r.GetProperty("data")).ToArray();Check(summaries.Length==completed&&summaries.All(s=>s.GetProperty("accounting").GetBoolean()&&s.GetProperty("roundTripSelectedFields").GetBoolean()&&s.GetProperty("queued").GetInt64()==s.GetProperty("taken").GetInt64()),"drained result and state/resource parity");
                Check(summaries.All(s=>s.GetProperty("steps").GetInt64()>0&&s.GetProperty("queued").GetInt64()>0),"actual world stepped and scheduled");
                Check(rows.Where(r=>Kind(r)=="sample").Select(r=>r.GetProperty("data").GetProperty("scheduler")).All(s=>s.GetProperty("activePermits").GetInt32()<=s.GetProperty("permitLimit").GetInt32()&&s.GetProperty("outstanding").GetInt32()<=4),"periodic actor and permit bounds");
                if(mode=="loopback")Check(summaries.All(s=>s.GetProperty("provider").GetProperty("trackedRequests").GetInt32()==0&&s.GetProperty("provider").GetProperty("socialPlanCacheEntries").GetInt32()<=512),"passive provider snapshot after drain");
            }
        }
        finally{foreach(var d in docs)d.Dispose();}
    }
    // Explicit synthetic opening/group setup only. After staging, every turn
    // uses the actual scheduler/provider/Apply and virtual delivery pipeline.
    private static async Task StagedConversationChecks()
    {
        var setup=Runner.FixtureSetup();
        foreach(int size in new[]{2,3})
        {
            var world=new SimulationWorld(new(){Mode="real",InitialPopulation=size,PopulationCap=size,Minds=setup.Minds});world.Props.Clear();
            for(int i=0;i<size;i++){var f=world.Creatures[i];f.Position=f.PreviousPosition=f.Target=world.FindLand(new(760+i*24,490));f.Hunger=0;f.Energy=90;f.NextDecision=1000;f.NextMeditation=1000;f.Personality=new(.4f,.7f,.8f,.6f,.5f,.8f,.8f);}
            var first=world.Creatures[0];var second=world.Creatures[1];first.FaceTarget=second.Position;
            var opening=world.Capture(first);first.PendingRequest=opening.RequestId;
            Check(world.Apply(new(opening,new("speak",first.Position,"synthetic opening",second.Id,"Hello friend, what do you enjoy?"))),"staged opening accepted");
            // Some openings queue an invitation; allow the real admission step.
            for(int i=0;i<240&&world.Conversations.Count==0;i++)world.Step(.05f);
            var session=world.Conversations.Single();for(int i=0;i<240&&session.Phase=="approach";i++)world.Step(.05f);
            Check(session.Phase=="talk","real rendezvous completed");
            if(size==3)Check(world.JoinConversation(world.Creatures[2].Id,session.Id),"synthetic nearby third participant admitted");
            using var transport=new FixtureTransport();using var http=new HttpClient(transport);
            var provider=new LocalInferenceProvider(setup.Profiles,http,LocalModelSetup.BindingFor,owns:_=>false){RequireFullAllowance=true};await provider.ValidateAsync(default);
            await using var scheduler=new CognitionScheduler(provider,4,size,30);
            int acceptedTurns=0,acceptedSummaries=0;var timer=Stopwatch.StartNew();
            while(timer.Elapsed.TotalSeconds<15&&session.Lines.Count(l=>l.Delivery=="delivered")<2&&world.Conversations.Contains(session))
            {
                while(scheduler.TryTake(out var result)&&result!=null)if(world.Apply(result)&&result.Context.ConversationMode)acceptedTurns++;
                for(int i=0;i<5;i++)world.Step(.05f);world.QueueDecisions(scheduler);await Task.Delay(20);
            }
            Check(acceptedTurns>0&&session.Lines.Count(l=>l.Delivery=="delivered")>=2&&session.Participants.Count==size,$"{size}-actor actual scheduled reply and delivered speech");
            // Synthetic lifecycle event after the measured conversation, not a
            // policy or live decision: close the exchange to expose reflections.
            foreach(var id in session.Participants.ToArray())world.LeaveConversation(id,"fixture conversation completed");
            timer.Restart();while(timer.Elapsed.TotalSeconds<8&&acceptedSummaries==0)
            {
                while(scheduler.TryTake(out var result)&&result!=null)if(world.Apply(result)&&result.Context.SummaryMode)acceptedSummaries++;
                world.Step(.05f);world.QueueDecisions(scheduler);await Task.Delay(20);
            }
            Check(acceptedSummaries>0&&world.Creatures.Any(f=>f.Memories.Any(m=>m.Text.StartsWith("After our conversation, I remembered:",StringComparison.Ordinal))),"actual scheduled conversation summary retained");
            world.CancelCognition();await scheduler.DrainAsync(TimeSpan.FromSeconds(5));while(scheduler.TryTake(out _)){}
        }
    }
    private static async Task SchedulerChecks()
    {
        var held=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider=new BlockedProvider(entered,held);var scheduler=new CognitionScheduler(provider,2,4,10);
        var a=Context(true);var b=Context();Check(scheduler.TryEnqueue(a),"weighted work accepted");await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!scheduler.TryEnqueue(a with{RequestId=Guid.NewGuid()})&&scheduler.TryEnqueue(b)&&scheduler.ActivePermits==2,"one outstanding per actor, weighted permit hold");
        scheduler.CancelObsolete(new HashSet<Guid>());bool blocked=false;
        try{await scheduler.DrainAsync(TimeSpan.FromMilliseconds(80));}catch(TimeoutException){blocked=true;}
        Check(blocked&&scheduler.ActivePermits==2,"non-cooperative drain blocks release authorization");held.SetResult();await scheduler.DrainAsync(TimeSpan.FromSeconds(5));
        var results=new List<DecisionResult>();while(scheduler.TryTake(out var r))results.Add(r!);
        Check(results.Count==2&&results.All(r=>r.Error=="Cancelled")&&scheduler.ActivePermits==0&&scheduler.Pending==0,"obsolete cancellation race yields exactly two canceled results");
    }
    private sealed class BlockedProvider(TaskCompletionSource entered,TaskCompletionSource held):IInferenceProvider
    {
        public string Label=>"noncooperative fixture";
        public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken token){entered.TrySetResult();await held.Task;return new("wait",c.Position,"late");}
    }
    private static async Task LeaseChecks(string scratch)
    {
        using var gate=BackendWorkloadLock.AcquireAt(scratch);bool excluded=false;try{using var other=BackendWorkloadLock.AcquireAt(scratch);}catch(IOException){excluded=true;}Check(excluded,"exclusive workload lock");
        var setup=Runner.FixtureSetup();var profiles=setup.Profiles.Select(p=>p with{Endpoint="http://127.0.0.1:1244/v1"}).ToArray();
        var control=new FakeControl();var borrowed=new ModelInstanceEvidence("borrowed-ground",profiles[0].ApiModelId,8192,2);control.Rows.Add(borrowed);
        using(var lease=new ModelLeaseManager(control,Path.Combine(scratch,"leases")))
        {
            await lease.EnsureLoadedAsync(profiles,default);Check(lease.BindingFor(profiles[0]).InstanceId==borrowed.InstanceId&&lease.OwnedModelIds.Count==1,"borrowed identity preserved with one owned model");
            await lease.ReleaseOwnedAsync(default);Check(!lease.HasPendingCleanup&&control.Rows.SequenceEqual(new[]{borrowed})&&control.Unloaded.Count==1&&!control.Unloaded.Contains(borrowed.InstanceId),"only verified owned model released");
        }
        var fail=new FakeControl{FailResource=profiles[1].ApiModelId};
        using(var lease=new ModelLeaseManager(fail,Path.Combine(scratch,"partial")))
        {
            bool failed=false;try{await lease.EnsureLoadedAsync(profiles,default);}catch(IOException){failed=true;}
            Check(failed&&lease.OwnedModelIds.Count==1&&lease.HasPendingCleanup,"partial preparation has durable intent and owned receipt");
            bool unresolved=false;try{await lease.ReleaseOwnedAsync(default);}catch(IOException){unresolved=true;}
            Check(unresolved&&lease.HasPendingCleanup&&fail.Unloaded.Count==1,"partial cleanup releases proven receipt, preserves ambiguous intent");
        }
    }
    private sealed class FakeControl:IModelControl
    {
        internal readonly List<ModelInstanceEvidence> Rows=[];internal readonly List<string> Unloaded=[];internal string? FailResource;
        public Task<IReadOnlyList<ModelInstanceEvidence>> InventoryAsync(CancellationToken t)=>Task.FromResult<IReadOnlyList<ModelInstanceEvidence>>(Rows.ToArray());
        public Task LoadAsync(ModelProfile profile,string identifier,CancellationToken t,IProgress<string>? output=null){if(profile.ApiModelId==FailResource)throw new IOException("fixture partial load");Rows.Add(new(identifier,profile.ApiModelId,profile.ContextLength,profile.RequestedBackendParallel));return Task.CompletedTask;}
        public Task UnloadAsync(string identifier,CancellationToken t){Unloaded.Add(identifier);Rows.RemoveAll(r=>r.InstanceId==identifier);return Task.CompletedTask;}
    }
}
