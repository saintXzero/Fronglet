using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;

internal static class CreationPreviewChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        string root=Path.Combine("work","creation-preview-checks-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var profiles=new[]{new ModelProfile{RegistryId="ground-default",ApiModelId="chosen-ground",Endpoint="http://fixture/v1",MaxFrongs=2,SystemPrompt="Owner guidance",EnableThinking=true,ReasoningTokenBudget=4096,ContextLength=8192},new ModelProfile{RegistryId="sun-default",ApiModelId="chosen-sun",Endpoint="http://fixture/v1",MaxFrongs=2}};
        var settings=new WorldSettings{Mode="real",StartWithEgg=true,Seed=981,StartingHunger=17.37f,StartingEnergy=81.23f,PersonalityDefaults=new(){Curiosity=.823f,Variation=0}};
        var speakers=ConversationPreviewSession.Participants(settings,profiles,3);
        check(speakers.Length==3&&speakers.Select(p=>p.Id).Distinct().Count()==3&&speakers.All(p=>p.Personality.Curiosity==.823f),"chat-only speakers use the selected personality distribution without creating world entities");
        check(speakers.SequenceEqual(ConversationPreviewSession.Participants(settings,profiles,3)),"speaker identity, voice seed and sampled traits repeat for the same draft seed");
        var typed=settings with{CreatureDefaultsByType=new Dictionary<string,CreatureTypeDefaults>{["ground"]=new(new(){Curiosity=.12f,Variation=0},71,60,90),["sun"]=new(new(){Curiosity=.94f,Variation=0},12,80,100),["future_type"]=new(new(){Curiosity=.6f,Variation=0})}};
        var typedSpeakers=ConversationPreviewSession.Participants(typed,profiles,2);
        check(typedSpeakers[0].Personality.Curiosity==.12f&&typedSpeakers[1].Personality.Curiosity==.94f,"separate type defaults sample independently and retain extensible type keys");
        var typedStore=new WorldCreationSetupStore(Path.Combine(root,"typed"));typedStore.Save(new(Guid.NewGuid(),0,"Types",typed,profiles));
        check(typedStore.List().Single().Settings.SameConfiguration(typed),"all type defaults roundtrip through saved world setups");
        bool rejected=false;try{ConversationPreviewSession.Participants(settings,profiles,5);}catch(InvalidDataException){rejected=true;}check(rejected,"preview participant limits respect selected per-type caps");
        var provider=new PreviewProvider();int prepared=0,released=0;ModelProfile[]? received=null;
        var runtime=new ConversationPreviewRuntime{Acquire=()=>BackendWorkloadLock.AcquireAt(Path.Combine(root,"lock")),Prepare=(p,_,_)=>{prepared++;received=p;return Task.CompletedTask;},Provider=_=>provider,Release=_=>{released++;return Task.CompletedTask;}};
        var session=new ConversationPreviewSession(runtime);var delivered=new List<ChatPreviewMessage>();
        var result=await session.RunAsync(settings,profiles,3,6,(m,_)=>{delivered.Add(m);return Task.CompletedTask;},null,default);
        check(result.Accepted==6&&provider.Peak==1&&prepared==1&&released==1&&!session.CleanupPending,"text-only preview serializes replies and releases its backend lock after draining");
        var actualProfiles=received??throw new Exception("Preparation received no profiles.");
        check(actualProfiles.SequenceEqual(ModelConfigurationStore.NormalizeAndValidate(profiles))&&actualProfiles[0].EnableThinking&&actualProfiles[0].ReasoningTokenBudget==4096,"preview preserves exact models, editable guidance, Thinking and token settings");
        check(provider.Contexts.All(c=>c.ConversationMode&&c.Hunger==17.37f&&c.Energy==81.23f)&&provider.Contexts[3].ConversationMessage!.Contains(delivered[2].Text)&&provider.Contexts[3].RecentOwnSpeech.Contains(delivered[0].Text),"each named speaker sees the shared chat and its own attributed previous replies");
        check(provider.Contexts.Where(c=>c.ConversationMode).All(c=>c.TurnState!=null),"text-only preview derives attributed turn state from accepted chat without a simulation world");
        check(settings.StartWithEgg&&settings.StartingHunger==17.37f&&profiles[0].ApiModelId=="chosen-ground","preview leaves the source creation draft unchanged");
        using(var free=BackendWorkloadLock.AcquireAt(Path.Combine(root,"lock")))check(true,"preview lock is available after successful cleanup");
        using(var stop=new CancellationTokenSource())
        {
            var canceled=new ConversationPreviewSession(runtime);
            try{await canceled.RunAsync(settings,profiles,2,10,(m,_)=>{stop.Cancel();return Task.CompletedTask;},null,stop.Token);}catch(OperationCanceledException){}
            check(!canceled.CleanupPending&&released==2,"stopping a chat drains generation and releases only the preview lifecycle");
        }
        bool fail=true;var cleanupRuntime=new ConversationPreviewRuntime{Acquire=runtime.Acquire,Prepare=runtime.Prepare,Provider=_=>new PreviewProvider(),Release=_=>fail?Task.FromException(new IOException("cleanup fixture")):Task.CompletedTask};
        var retry=new ConversationPreviewSession(cleanupRuntime);
        try{await retry.RunAsync(settings,profiles,2,1,(_,_)=>Task.CompletedTask,null,default);}catch(IOException){}
        check(retry.CleanupPending,"failed model cleanup retains the preview lock and blocks further starts");
        fail=false;await retry.CleanupAsync();check(!retry.CleanupPending,"preview cleanup can be retried without another generation request");
        var mock=new ConversationPreviewSession(runtime);int before=prepared;
        await mock.RunAsync(settings with{Mode="mock"},profiles,2,1,(_,_)=>Task.CompletedTask,null,default);
        check(before==prepared&&!mock.CleanupPending,"explicit mock preview contacts no model loader");

        var entering=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var loadedModels=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);bool setupCanceled=false;int noRequests=0;
        using(var userStop=new CancellationTokenSource())
        {
            var loading=new ConversationPreviewSession(new(){Acquire=runtime.Acquire,Prepare=async(_,_,t)=>{entering.SetResult();await loadedModels.Task;setupCanceled=t.IsCancellationRequested;},Provider=_=>{noRequests++;return new PreviewProvider();},Release=runtime.Release});
            var running=loading.RunAsync(settings,profiles,2,2,(_,_)=>Task.CompletedTask,null,userStop.Token);await entering.Task;userStop.Cancel();loadedModels.SetResult();
            try{await running;}catch(OperationCanceledException){}
            check(!setupCanceled&&noRequests==0&&!loading.CleanupPending,"stop during a model load waits for its receipt, then cleans up without sending chat requests");
        }
        var stuckProvider=new StuckProvider();int prematureRelease=0;
        var stuckSession=new ConversationPreviewSession(new(){Acquire=runtime.Acquire,Prepare=runtime.Prepare,Provider=_=>stuckProvider,Release=_=>{prematureRelease++;return Task.CompletedTask;},DrainTimeout=TimeSpan.FromMilliseconds(40)});
        using(var cancelStuck=new CancellationTokenSource())
        {
            var running=stuckSession.RunAsync(settings,profiles,2,2,(_,_)=>Task.CompletedTask,null,cancelStuck.Token);await stuckProvider.Entered.Task;cancelStuck.Cancel();
            try{await running;}catch(Exception){}
            check(stuckSession.CleanupPending&&prematureRelease==0,"an undrained model request keeps its permit/lock and is never unloaded underneath");
            stuckProvider.Done.SetResult();await stuckSession.CleanupAsync();check(!stuckSession.CleanupPending&&prematureRelease==1,"delayed generation completion permits verified cleanup retry");
        }

        int loadBefore=prepared,releaseBefore=released;var retained=new ConversationPreviewSession(runtime);
        await retained.LoadAsync(profiles,null,default);
        var retainedResult=await retained.RunAsync(settings,profiles,2,2,(_,_)=>Task.CompletedTask,null,default,keepLoaded:true);
        await retained.RunAsync(settings,profiles.Select(p=>p with{Temperature=.31f}).ToArray(),2,1,(_,_)=>Task.CompletedTask,null,default,keepLoaded:true);
        check(prepared==loadBefore+1&&released==releaseBefore&&retained.ModelsLoaded&&!retained.NeedsCleanup,"manual model loading retains weights across tests and sampling edits");
        check(retainedResult.Summaries is{Count:2}&&retainedResult.Summaries.All(s=>s.Text.Length>0&&s.Error==null),"each preview speaker receives its own attributed summary after the delivered conversation");
        var changed=profiles.Select(p=>p with{ApiModelId=p.ApiModelId+"-changed"}).ToArray();await retained.LoadAsync(changed,null,default);
        check(prepared==loadBefore+2&&released==releaseBefore+1&&retained.MatchesModels(changed),"changing the selected model releases the previous lifecycle before loading the new one");
        await retained.CleanupAsync();check(released==releaseBefore+2&&!retained.CleanupPending,"exiting a manually loaded preview releases all its owned resources");
        var store=new WorldCreationSetupStore(Path.Combine(root,"setups"));var id=Guid.NewGuid();
        var saved=store.Save(new(id,0,"My setup",settings,profiles));var loaded=store.List().Single();
        check(loaded.Settings==settings&&loaded.Profiles.SequenceEqual(ModelConfigurationStore.NormalizeAndValidate(profiles))&&loaded.Name=="My setup","world setup roundtrip includes map, needs, personalities, cognition and exact model profiles");
        rejected=false;try{store.Save(saved with{Revision=0,Name="stale"});}catch(IOException){rejected=true;}check(rejected&&store.List().Single().Name=="My setup","stale setup edits cannot overwrite a newer revision");
        var updated=store.Save(saved with{Settings=settings with{Seed=77}});check(updated.Revision==2&&store.List().Single().Settings.Seed==77,"explicit setup saving updates the selected preset atomically");
    }
    private sealed class StuckProvider:IInferenceProvider
    {
        public string Label=>"Noncooperative fixture";
        public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously),Done=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken token){Entered.SetResult();await Done.Task;return new("speak",default,"fixture",Message:"A completed late reply.");}
    }
    private sealed class PreviewProvider:IInferenceProvider
    {
        public string Label=>"Synthetic preview fixture";
        public readonly List<DecisionContext> Contexts=[];public int Peak;private int _active;
        public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken token)
        {
            if(c.SummaryMode)return new("reflect",default,"Remembering",ReflectionSummary:"My companion shared an interest, and I want to learn more.",ReflectionGoal:"remember");
            Peak=Math.Max(Peak,Interlocked.Increment(ref _active));Contexts.Add(c);
            try{await Task.Delay(5,token);return new("speak",default,"fixture",Message:"A different reply for this turn number "+Contexts.Count+".");}
            finally{Interlocked.Decrement(ref _active);}
        }
    }
}
