using System.Net;
using Fronglet.Inference;
using Fronglet.Simulation;

public static class P4Checks
{
    private static ModelProfile[] Profiles()=>[new(){RegistryId="ground-default",ApiModelId="small",ContextLength=4096,ConcurrencyLimit=1,BackendParallelPredictions=3,EnableThinking=true,ReasoningTokenBudget=1024},new(){RegistryId="sun-default",ApiModelId="larger",ContextLength=8192,ConcurrencyLimit=2,BackendParallelPredictions=4}];
    public static async Task RunAsync(Action<bool,string> check)
    {
        string root=Path.Combine(Path.GetTempPath(),"fronglet-p4-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        static bool Refused(Action a){try{a();return false;}catch(IOException){return true;}catch(InvalidDataException){return true;}}
        try
        {
            var store=new NamedSetupStore(root);var settings=new WorldSettings();var input=NamedModelSetup.From("Original",Profiles(),settings);
            check(!File.Exists(Path.Combine(root,"model-setups.json"))&&store.List().Length==0,"P4 setup listing is lazy and does not create a world or model store document");
            var saved=store.Save(input);var read=store.List().Single();check(read.Id==saved.Id&&read.Revision==1&&read.Profiles.SequenceEqual(input.Profiles)&&read.Minds==input.Minds,"P4 exact profile and cognition roundtrip");
            var copy=read.CopyInto(settings with{Seed=42});var independent=read.Profiles.Select(p=>p with{}).ToArray();var renamed=store.Save(read with{Name="Renamed",Minds=read.Minds with{InferencePermits=6}});
            check(Refused(()=>store.Save(read with{Name="Stale"}))&&store.List().Single().Name=="Renamed","P4 stale edits cannot replace newer revision");
            using(var gate=new FileStream(Path.Combine(root,"model-setups.json.lock"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))check(Refused(()=>store.Save(renamed with{Name="Concurrent"})),"P4 concurrent writer fails safely");
            string export=Path.Combine(root,"export.json");NamedSetupStore.Export(export,renamed);var imported=store.Import(export,"Imported");var duplicate=store.Duplicate(renamed,"Duplicate");check(imported.Id!=renamed.Id&&duplicate.Id!=renamed.Id&&NamedSetupStore.ReadExport(export).Profiles.SequenceEqual(renamed.Profiles)&&Refused(()=>NamedSetupStore.Export(export,renamed)),"P4 import/export/duplicate create independent copies and refuse overwrite");
            string invalid=Path.Combine(root,"invalid.json");File.WriteAllText(invalid,"{\"version\":99}");check(Refused(()=>store.Import(invalid,"Invalid"))&&store.List().Length==3,"P4 invalid export does not mutate library");
            store.Delete(renamed.Id,renamed.Revision);check(copy.Seed==42&&copy.Minds.InferencePermits==settings.Minds.InferencePermits&&independent.SequenceEqual(input.Profiles)&&store.List().Length==2,"P4 delete and edit do not change copied world settings");
            string path=Path.Combine(root,"model-setups.json");string before=File.ReadAllText(path);File.WriteAllText(path,"{\"version\":99,\"setups\":[]}");check(Refused(()=>store.Save(input))&&File.ReadAllText(path).Contains("99"),"P4 unknown library version preserved without destructive repair");File.WriteAllText(path,before);
            using(var gate=BackendWorkloadLock.AcquireAt(root))check(Refused(()=>{using var other=BackendWorkloadLock.AcquireAt(root);}),"P4 exclusive standalone/world workload lock");
            using(var gate=BackendWorkloadLock.AcquireAt(root))check(gate.CanWrite,"P4 workload lock reusable after release");
            string fp=SetupFingerprint.Compute(input.Profiles,input.Minds,new{Actors=20});
            foreach(var p in new[]{input.Profiles[0] with{Temperature=.2f},input.Profiles[0] with{TopP=.7f},input.Profiles[0] with{EnableThinking=false},input.Profiles[0] with{ReasoningTokenBudget=512},input.Profiles[0] with{ContextLength=8192},input.Profiles[0] with{BackendParallelPredictions=2},input.Profiles[0] with{ConcurrencyLimit=3},input.Profiles[0] with{MaxOutputTokens=80},input.Profiles[0] with{RequestTimeoutSeconds=42},input.Profiles[0] with{SystemPrompt="other guidance"},input.Profiles[0] with{ResponseMode="schema"}})
                check(SetupFingerprint.Compute([p,input.Profiles[1]],input.Minds,new{Actors=20})!=fp,"P4 material profile change invalidates fingerprint: "+p);
            check(SetupFingerprint.Compute(input.Profiles,input.Minds with{InferencePermits=2},new{Actors=20})!=fp&&SetupFingerprint.Compute(input.Profiles,input.Minds,new{Actors=10})!=fp,"P4 tuning and workload fingerprint invalidation");
            var a=new BackendModelObservation("ground-default","small","http://example.test/v1",3,4096,null,"alias 1");check(SetupFingerprint.Compute(input.Profiles,input.Minds,observed:[a])==SetupFingerprint.Compute(input.Profiles,input.Minds,observed:[a with{Status="alias 2"}])&&SetupFingerprint.Compute(input.Profiles,input.Minds,observed:[a])!=SetupFingerprint.Compute(input.Profiles,input.Minds,observed:[a with{ContextLength=2048}]),"P4 observed configuration matters but transient alias status is not identity");
            var plan=CapacityLabSession.Plan(input,new("extended",10,10));check(plan.Any(s=>s.Ground==10&&s.Sun==10)&&new[]{4,10,20,40}.All(n=>plan.Any(s=>s.Ground+s.Sun==n))&&plan[0].Setup.Minds.InferencePermits==2&&plan[0].Setup.Profiles[0].RequestedBackendParallel==3,"P4 staged exact ten-plus-ten mix and independent client slots");
            foreach(var pair in new[]{(10,10),(0,1),(3,2),(1,0)}){var stage=CapacityLabSession.Plan(input,new("quick",pair.Item1,pair.Item2)).Last();var world=CapacityLabSession.CreateWorld(stage,4317);check(world.Creatures.Count(f=>f.Species=="ground")==pair.Item1&&world.Creatures.Count(f=>f.Species=="sun")==pair.Item2,"P4 disposable actual population "+pair);}
            check(CapacityLabSession.Plan(input,new("quick",0,0)).Length==0&&CapacityLabSession.Plan(input,new("soak",10,10)).Single().Seconds==1800&&Refused(()=>CapacityLabSession.Plan(input,new("soak",1,1,SoakMinutes:29))),"P4 zero means readiness only and soak cannot be shorter than 30 minutes");
            check(new[]{"fast","normal","slow"}.All(p=>CapacityLabSession.Preset(input,p).Profiles.SequenceEqual(input.Profiles)),"P4 presets preserve exact profiles and Thinking");
            foreach(var profile in input.Profiles)foreach(string scenario in new[]{"survival","first meeting","independent reply"}){var fixture=ModelPreflight.Fixture(input,profile.RegistryId,scenario);check(fixture.Context.ModelProfile==profile.RegistryId&&fixture.Actor.PendingRequest==fixture.Context.RequestId&&fixture.Context.ConversationMode==(scenario!="survival"),"P4 independent preflight capture "+profile.RegistryId+" "+scenario);}
            var metrics=new LabMetrics(false);var trace=new PromptAttempt(Guid.NewGuid(),"ground-default","action",1,null,null,null,"stop",15,9,2,null,20,null,"validated",true);
            metrics.Attempt(trace);metrics.Attempt(trace with{Attempt=2,InputTokens=null,OutputTokens=null,ReasoningTokens=null,Outcome="InvalidJson"});metrics.Attempt(trace with{WasDispatched=false,Outcome="ContextBudget"});var m=metrics.Snapshot().Single(x=>x.Profile=="overall");check(m.HttpAttempts==2&&m.RetryHttpAttempts==1&&m.ValidHttp==1&&m.PreDispatchFailures==1&&m.Input.KnownTokens==15&&m.Input.Total==null&&m.Visible.KnownTokens==7&&m.Visible.Total==null&&m.Http.P99==null,"P4 actual attempts and partial usage remain unknown with small-sample p99 withheld");
            using var http=new HttpClient(new NoDispatch());var strict=new LocalInferenceProvider(input.Profiles.Select(p=>p with{ContextLength=512,EnableThinking=true,ReasoningTokenBudget=8192}),http){RequireFullAllowance=true};var ctx=new DecisionContext(Guid.NewGuid(),Guid.NewGuid(),0,30,80,default,null,new(10,10));string? category=null;try{await strict.DecideAsync(ctx,default);}catch(ModelResponseException e){category=e.Category;}check(category=="ContextBudget"&&strict.HttpRequests==0,"P4 context budget is refused before generation without silent Thinking reduction");
        }
        finally{Directory.Delete(root,true);}
    }
    private sealed class NoDispatch:HttpMessageHandler{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>throw new InvalidOperationException("No HTTP expected from strict budget refusal.");}
}
