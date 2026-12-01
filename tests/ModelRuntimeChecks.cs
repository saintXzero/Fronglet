using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;

public static class ModelRuntimeChecks
{
    public static async Task RunAsync(Action<bool,string> check)
    {
        var profile=new ModelProfile{RegistryId="ground-default",ApiModelId="qwen-4b",ContextLength=8192,MaxOutputTokens=120,EnableThinking=true,ReasoningTokenBudget=2048};
        var enabled=ModelRequestPolicy.Budget(profile,"speech","A brief prompt",120);
        check(enabled.VisibleTokenAllowance==120&&enabled.ReasoningTokenAllowance==2048&&enabled.TotalTokenLimit==2168,"thinking requests allocate reasoning in addition to the visible response allowance");
        var generous=profile with{MaxOutputTokens=2048};generous.Validate();var split=ModelRequestPolicy.Budget(generous,"speech","A brief prompt",2048);
        check(split.VisibleTokenAllowance==2048&&split.ReasoningTokenAllowance==2048&&split.TotalTokenLimit==4096,"2048 answer plus 2048 reasoning requires 4096 generation tokens beyond input");
        var squeezed=ModelRequestPolicy.Budget(generous,"speech","A brief prompt",2048,2048);
        check(squeezed.ContextLimited&&squeezed.TotalTokenLimit<2048&&squeezed.ReasoningTokenAllowance==0,"a 2048-token context cannot also hold 2048 answer and 2048 reasoning tokens");
        var disabled=ModelRequestPolicy.Budget(profile with{EnableThinking=false},"speech","A brief prompt",120);
        check(disabled.TotalTokenLimit==120&&disabled.ReasoningTokenAllowance==0&&!ModelRequestPolicy.SystemInstruction(profile,"Reply JSON").Contains("/no_think")&&ModelRequestPolicy.SystemInstruction(profile with{EnableThinking=false},"Reply JSON").Contains("/no_think"),"thinking toggle consistently changes total allowance and the system instruction");
        var constrained=ModelRequestPolicy.Budget(profile,"speech",new string('x',1600),120,1024);
        check(constrained.ContextLimited&&constrained.TotalTokenLimit+constrained.EstimatedPromptTokens<=1024&&constrained.ReasoningTokenAllowance<2048,"reasoning allowance is reduced when the observed loaded context leaves less room");
        var observed=ModelRequestPolicy.Budget(profile with{ContextLength=2048},"speech","Brief",120,16128);
        check(observed.ContextLength==16128&&observed.ReasoningTokenAllowance==2048,"observed loaded context takes precedence over stale load-time profile context");
        bool rejected=false;try{ModelRequestPolicy.Budget(profile,"speech",new string('x',20000),120,512);}catch(ModelResponseException error){rejected=error.Category=="ContextBudget";}
        check(rejected,"oversized editable prompts fail before dispatch instead of overrunning context");
        var customized=profile with{SystemPrompt="I want to understand my neighbor.",SocialPrompt="Ask one question about their favorite activity."};
        var saved=JsonSerializer.Deserialize<ModelProfile>(JsonSerializer.Serialize(customized))!;
        check(saved.SystemPrompt==customized.SystemPrompt&&saved.SocialPrompt==customized.SocialPrompt&&saved.ReasoningTokenBudget==2048,"editable identity and social prompts persist with their reasoning allowance");
        bool bad=false;try{(profile with{ReasoningTokenBudget=9000}).Validate();}catch(InvalidDataException){bad=true;}
        check(bad,"unbounded reasoning budgets are rejected by profile validation");
        var affected=profile with{ApiModelId="qwen3.5-4b",Endpoint="http://127.0.0.1:1244/v1"};
        check(ModelRequestPolicy.ResponseModeFor(affected)=="prompt_json"&&ModelRequestPolicy.ResponseModeFor(affected with{ApiModelId="qwen/qwen3.5-9b"})=="prompt_json"&&ModelRequestPolicy.ResponseModeFor(affected with{ApiModelId="qwen3.5-0.8b-artemis"})=="schema"&&ModelRequestPolicy.ResponseModeFor(affected with{Endpoint="http://another-host/v1"})=="schema","automatic grammar workaround is scoped to known managed Qwen 3.5 4B and 9B routes");
        check(ModelRequestPolicy.ResponseModeFor(affected with{ResponseMode="schema"})=="schema"&&ModelRequestPolicy.ResponseModeFor(profile with{ResponseMode="prompt_json"})=="prompt_json","response transport overrides remain explicit per-profile choices");
        check(ModelRequestPolicy.ResponseModeFor(affected with{EnableThinking=false})=="qwen_direct","automatic non-thinking Qwen requests use the official closed-thinking template on the managed route");
        var plainProfile=affected with{EnableThinking=false,ResponseMode="prompt_json"};
        var plainProfiles=new[]{plainProfile,plainProfile with{RegistryId="sun-default"}};
        using(var transport=new PromptTransport(affected.ApiModelId,_=>"{\"action\":\"wait\"}"))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(plainProfiles,http);var context=new DecisionContext(Guid.NewGuid(),Guid.NewGuid(),0,30,100,default,null,default);var decision=await provider.DecideAsync(context,default);
            using var request=JsonDocument.Parse(transport.Bodies.Single());string contract=request.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
            check(decision.Action=="wait"&&!request.RootElement.TryGetProperty("response_format",out _)&&contract.Contains("\"enum\":[\"explore\",\"wait\"]")&&provider.WarningReasons.GetValueOrDefault("PromptValidatedJsonTransport")==1,"prompt-validated transport omits backend grammar while preserving the exact offered action contract");
            check(!request.RootElement.GetProperty("enable_thinking").GetBoolean()&&request.RootElement.GetProperty("reasoning_effort").GetString()=="none"&&provider.LastRequestBudget!.ReasoningTokenAllowance==0,"grammar compatibility never silently enables thinking when its toggle is off");
        }
        using(var transport=new PromptTransport(affected.ApiModelId,_=>"{\"action\":\"rewrite_health\"}"))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(plainProfiles,http);bool invalid=false;try{await provider.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,100,default,null,default),default);}catch(ModelResponseException error){invalid=error.Category=="UnavailableAction";}
            check(invalid&&provider.Completed==0&&provider.Retries==0,"removing host grammar does not weaken engine-side rejection of invented actions");
        }
        using(var transport=new PromptTransport(affected.ApiModelId,i=>i==1?"incomplete JSON":"{\"action\":\"wait\"}"))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider(plainProfiles,http);await provider.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,100,default,null,default),default);
            check(provider.Retries==1&&provider.HttpRequests==2&&provider.Completed==1&&transport.Bodies.All(b=>!JsonDocument.Parse(b).RootElement.TryGetProperty("response_format",out _)),"prompt JSON may recover malformed visible output once without enabling schema or adding an unbounded retry loop");
        }

        var directProfile=affected with{EnableThinking=false};
        using(var transport=new PromptTransport(affected.ApiModelId,_=>"{\"action\":\"wait\"}"))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider([directProfile,directProfile with{RegistryId="sun-default"}],http);var decision=await provider.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,100,default,null,default),default);
            using var request=JsonDocument.Parse(transport.Bodies.Single());string prompt=request.RootElement.GetProperty("prompt").GetString()!;
            check(decision.Action=="wait"&&transport.Paths.Single().EndsWith("/completions")&&!transport.Paths.Single().EndsWith("/chat/completions")&&prompt.EndsWith("<|im_start|>assistant\n<think>\n\n</think>\n\n"),"direct Qwen sends the official closed-thinking prefix through raw completions and accepts only visible JSON");
            check(!request.RootElement.TryGetProperty("messages",out _)&&!request.RootElement.TryGetProperty("response_format",out _)&&request.RootElement.GetProperty("stop").GetArrayLength()==3&&provider.LastRequestBudget!.ReasoningTokenAllowance==0,"direct Qwen avoids host chat templating and grammar while keeping explicit stops and no reasoning allowance");
        }
        using(var transport=new PromptTransport(affected.ApiModelId,_=>"<think>Hidden answer: {\"action\":\"wait\"}</think>"))
        using(var http=new HttpClient(transport))
        {
            var provider=new LocalInferenceProvider([directProfile,directProfile with{RegistryId="sun-default"}],http);bool refused=false;try{await provider.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,100,default,null,default),default);}catch(ModelResponseException error){refused=error.Category=="InvalidJson";}
            check(refused&&provider.Completed==0&&provider.Retries==1,"direct completion never extracts a hidden reasoning answer or retries without a bound");
        }
        bool invalidMode=false;try{(directProfile with{ResponseMode="qwen_direct",EnableThinking=true}).Validate();}catch(InvalidDataException){invalidMode=true;}
        check(invalidMode,"explicit direct Qwen mode cannot silently override an enabled thinking preference");

        string leaseRoot=Path.Combine(Path.GetTempPath(),"fronglet-lease-test-"+Guid.NewGuid().ToString("N"));
        var control=new FakeControl("user-preloaded-4b");using var leases=new ModelLeaseManager(control,leaseRoot);
        var preloaded=profile with{ApiModelId="user-preloaded-4b"};var gameModel=profile with{RegistryId="sun-default",ApiModelId="game-created-9b",BackendParallelPredictions=1};
        var progressEvents=new List<ModelLoadProgress>();var loaded=await leases.EnsureLoadedAsync([preloaded,gameModel],default,new InlineProgress<ModelLoadProgress>(progressEvents.Add));
        string alias=loaded.Single();
        check(progressEvents.Any(e=>e.ModelId=="user-preloaded-4b"&&e.Stage=="Ready")&&progressEvents.Any(e=>e.ModelId=="game-created-9b"&&e.Fraction==.5f)&&progressEvents.Last().Stage=="Ready","loader progress distinguishes preserved instances, reported percentages and verified completion");
        check(ModelLoadProgress.FromOutput("model","Waiting for model weights...").Fraction==null&&ModelLoadProgress.FromOutput("model","Loading 120%").Fraction==null,"missing or invalid loader percentages remain unknown rather than fabricated");
        check(ModelLoadProgress.FromOutput("model","\u001b[32mLoading 37.5%\u001b[0m").Fraction==.375f,"terminal color codes are removed before reading real loader percentages");
        check(alias!=gameModel.ApiModelId&&leases.OwnedModelIds.SequenceEqual(new[]{alias})&&control.LoadCalls==1&&leases.BindingFor(gameModel).InstanceId==alias&&leases.BindingFor(preloaded).InstanceId==preloaded.ApiModelId,"using a preloaded user model never claims ownership; successful explicit loading creates a distinct verified alias");
        check(control.Instances[alias].ParallelPredictions==1&&gameModel.ConcurrencyLimit==4,"new backend prediction slots are independent of client concurrency");
        check(Directory.EnumerateFiles(leaseRoot,"*.json").Any(path=>File.ReadAllText(path).Contains(alias)),"owned receipt is persisted outside repository before requests use its binding");
        var released=await leases.ReleaseOwnedAsync(default);
        check(released.SequenceEqual(new[]{alias})&&control.Instances.Keys.SequenceEqual(new[]{"user-preloaded-4b"})&&control.Unloaded.SequenceEqual(new[]{alias}),"world cleanup unloads only game-created exact identifiers and preserves pre-existing models");
        check((await leases.ReleaseOwnedAsync(default)).Count==0&&control.Unloaded.Count==1,"repeated cleanup does not unload additional or unrelated instances");
        alias=(await leases.EnsureLoadedAsync([gameModel],default)).Single();control.FailUnload=true;bool cleanupFailed=false;try{await leases.ReleaseOwnedAsync(default);}catch(IOException){cleanupFailed=true;}
        check(cleanupFailed&&leases.OwnedModelIds.Contains(alias),"failed cleanup retains the owned identifier for an explicit retry");
        control.FailUnload=false;await leases.ReleaseOwnedAsync(default);check(leases.OwnedModelIds.Count==0&&control.Instances.ContainsKey("user-preloaded-4b"),"cleanup retry frees the owned model without claiming the user's model");
        alias=(await leases.EnsureLoadedAsync([gameModel],default)).Single();control.Instances.Remove(alias);int unloads=control.Unloaded.Count;await leases.ReleaseOwnedAsync(default);
        check(leases.OwnedModelIds.Count==0&&control.Unloaded.Count==unloads,"already-unloaded game instances are forgotten without touching another model");
        alias=(await leases.EnsureLoadedAsync([gameModel],default)).Single();
        using(var other=new ModelLeaseManager(control,leaseRoot))
        {
            var otherAlias=(await other.EnsureLoadedAsync([gameModel],default)).Single();
            check(otherAlias!=alias&&other.OwnedModelIds.SequenceEqual(new[]{otherAlias}),"concurrent sessions create distinct aliases and do not claim one another's instances");
            await other.ReleaseOwnedAsync(default);check(control.Instances.ContainsKey(alias)&&!control.Instances.ContainsKey(otherAlias),"second session cleanup cannot unload first session's instance");
        }
        control.Instances[alias]=control.Instances[alias] with{ModelKey="unrelated-resource"};
        cleanupFailed=false;try{await leases.ReleaseOwnedAsync(default);}catch(IOException){cleanupFailed=true;}
        check(cleanupFailed&&leases.HasPendingCleanup&&control.Instances.ContainsKey(alias)&&!control.Unloaded.Contains(alias),"changed resource evidence is ambiguous and never unloaded");
        string partialRoot=Path.Combine(Path.GetTempPath(),"fronglet-lease-test-"+Guid.NewGuid().ToString("N"));
        var partialControl=new FakeControl("user-preloaded-4b"){CancelAfterLoad=true};string partialAlias;
        using(var partialLease=new ModelLeaseManager(partialControl,partialRoot))
        {
            bool loadCancelled=false;try{await partialLease.EnsureLoadedAsync([gameModel],default);}catch(OperationCanceledException){loadCancelled=true;}
            partialAlias=partialControl.Instances.Keys.Single(id=>id!="user-preloaded-4b");
            cleanupFailed=false;try{await partialLease.ReleaseOwnedAsync(default);}catch(IOException){cleanupFailed=true;}
            check(loadCancelled&&cleanupFailed&&partialLease.HasPendingCleanup&&partialLease.OwnedModelIds.Count==0&&partialControl.Unloaded.Count==0,"cancelled partial loads keep durable intent but do not grant ownership without a successful load receipt");
        }
        using(var recovered=new ModelLeaseManager(partialControl,partialRoot))
        {
            partialControl.CancelAfterLoad=false;bool refused=false;
            try{await recovered.EnsureLoadedAsync([gameModel],default);}catch(InvalidOperationException){refused=true;}
            check(refused&&recovered.RecoveryWarnings.Any(w=>w.Contains(partialAlias))&&partialControl.Instances.ContainsKey(partialAlias)&&partialControl.Unloaded.Count==0,"restart reconciles ambiguous prior intent, refuses duplicate load and preserves unverified instance");
        }
        string crashRoot=Path.Combine(Path.GetTempPath(),"fronglet-lease-test-"+Guid.NewGuid().ToString("N"));
        var crashControl=new FakeControl("user-preloaded-4b");string crashedAlias;
        using(var crashed=new ModelLeaseManager(crashControl,crashRoot))crashedAlias=(await crashed.EnsureLoadedAsync([gameModel],default)).Single();
        using(var recovered=new ModelLeaseManager(crashControl,crashRoot))
        {
            bool refused=false;try{await recovered.EnsureLoadedAsync([gameModel],default);}catch(InvalidOperationException){refused=true;}
            check(refused&&recovered.RecoveryWarnings.Any(w=>w.Contains(crashedAlias))&&crashControl.Unloaded.Count==0,"successful old receipt alone does not prove a new host incarnation after crash");
            crashControl.Instances.Remove(crashedAlias);
            string fresh=(await recovered.EnsureLoadedAsync([gameModel],default)).Single();await recovered.ReleaseOwnedAsync(default);
            check(fresh!=crashedAlias&&crashControl.Unloaded.SequenceEqual(new[]{fresh})&&crashControl.Instances.ContainsKey("user-preloaded-4b"),"absent stale receipt does not block a verified fresh load or authorize stale cleanup");
        }
        foreach(var config in new[]{(Context:16128,Slots:4,Allowed:true),(Context:15872,Slots:4,Allowed:false),(Context:16128,Slots:2,Allowed:false)})
        {
            var roundingControl=new FakeControl(){ReportedContext=config.Context,ReportedParallel=config.Slots};
            using var roundingLease=new ModelLeaseManager(roundingControl,Path.Combine(leaseRoot,Guid.NewGuid().ToString("N")));
            var requested=profile with{ApiModelId="rounded-context",ContextLength=16000,BackendParallelPredictions=4};
            bool prepared=true;try{await roundingLease.EnsureLoadedAsync([requested],default);}catch(InvalidOperationException){prepared=false;}
            check(prepared==config.Allowed&&requested.ContextLength==16000&&roundingLease.OwnedModelIds.Count==1,$"context normalization accepts sufficient capacity only and preserves cleanup receipt: {config.Context}/{config.Slots}");
            await roundingLease.ReleaseOwnedAsync(default);
            check(roundingControl.Instances.Count==0&&roundingControl.Unloaded.Count==1,"rounded or refused owned load is released by its exact verified receipt");
        }
        check(LocalModelSetup.ParseInventory("{\"models\":[{\"key\":\"resource\",\"loaded_instances\":[{\"id\":\"alias\",\"config\":{\"context_length\":4096}}]}]}").Single()==new ModelInstanceEvidence("alias","resource",4096,null),"native instance parsing preserves exact resource identity and unknown slots");

        await using(var server=new SetupServer())
        {
            var people=new[]{new BenchmarkParticipant(Guid.NewGuid(),"One","ground-default"),new BenchmarkParticipant(Guid.NewGuid(),"Two","sun-default")};
            var report=await CommunicationBenchmark.RunForSetupAsync(server.Profiles,people);
            check(report.Participants==2&&report.PlannedRequests==4&&report.SuccessfulRequests==4&&report.SuccessfulPairedConversations==1&&report.Assignments!.Count(a=>a.RegistryId=="ground-default")==1&&report.Tokens.TotalVisibleTokens==28,"current-setup communication uses two actual participants and their exact model routes");
            check(report.Requests.All(r=>people.Any(p=>p.Id==r.ParticipantId&&p.RegistryId==r.RegistryId))&&report.Requests.Select(r=>r.ApiModelId).Distinct().Count()==2,"the benchmark preserves each current participant's identity and assigned profile");
        }
        await using(var server=new SetupServer())
        {
            var people=Enumerable.Range(0,3).Select(i=>new BenchmarkParticipant(Guid.NewGuid(),"Ring-"+i,"ground-default")).ToArray();
            var report=await CommunicationBenchmark.RunForSetupAsync(server.Profiles,people);
            check(report.Topology=="ring"&&report.Participants==3&&report.SuccessfulRequests==6&&report.ParticipantsCommunicatingBothRounds==3&&report.SuccessfulPairedConversations==0,"odd current populations use an actual ring exchange without inventing another creature");
            check(report.PeakClientHttpRequests==1&&server.Peak==1,"current-setup testing respects its configured profile concurrency instead of forcing 50 requests");
            check(report.Requests.Where(r=>r.Round==2).All(r=>r.ReceivedMessage==report.Requests.Single(first=>first.Round==1&&first.ParticipantId==r.PartnerId).Speech),"ring replies receive the message actually addressed by the previous participant");
        }
        await using(var server=new SetupServer())
        {
            var report=await CommunicationBenchmark.RunForSetupAsync(server.Profiles,[new(Guid.NewGuid(),"Solo","sun-default")]);
            check(report.Topology=="single"&&report.PlannedRequests==1&&report.SuccessfulRequests==1&&report.SuccessfulPairedConversations==0&&report.ParticipantsCommunicatingBothRounds==0&&report.ToSummary().Contains("generation probe"),"one current creature receives a labeled generation probe rather than a fabricated conversation");
        }
        await using(var server=new SetupServer())
        {
            var profiles=server.Profiles.Select(p=>p with{EnableThinking=true,ReasoningTokenBudget=512,ContextLength=8192,MaxOutputTokens=64,SocialPrompt="Ask about their memories."}).ToArray();
            var report=await CommunicationBenchmark.RunForSetupAsync(profiles,[new(Guid.NewGuid(),"Thinking","ground-default")]);
            using var request=JsonDocument.Parse(server.Bodies.Single());var body=request.RootElement;
            check(body.GetProperty("enable_thinking").GetBoolean()&&body.GetProperty("max_tokens").GetInt32()==576&&report.Requests.Single().Budget!.ReasoningTokenAllowance==512&&report.Assignments!.Single().EnableThinking,"current-setup probes honor thinking and visible/reasoning settings instead of silently disabling them");
        }
    }
    private sealed class FakeControl : IModelControl
    {
        public Dictionary<string,ModelInstanceEvidence> Instances {get;}=new(StringComparer.Ordinal);
        public List<string> Unloaded {get;}=[];
        public int LoadCalls {get;private set;}
        public bool FailUnload {get;set;}
        public bool CancelAfterLoad {get;set;}
        public int? ReportedContext {get;set;}
        public int? ReportedParallel {get;set;}
        public FakeControl(params string[] preloaded){foreach(string id in preloaded)Instances[id]=new(id,id,2048,4);}
        public Task<IReadOnlyList<ModelInstanceEvidence>> InventoryAsync(CancellationToken token){token.ThrowIfCancellationRequested();return Task.FromResult<IReadOnlyList<ModelInstanceEvidence>>(Instances.Values.ToArray());}
        public Task LoadAsync(ModelProfile profile,string identifier,CancellationToken token,IProgress<string>? output=null){token.ThrowIfCancellationRequested();LoadCalls++;Instances.Add(identifier,new(identifier,profile.ApiModelId,ReportedContext??profile.ContextLength,ReportedParallel??profile.RequestedBackendParallel));output?.Report("Loading 50%");if(CancelAfterLoad)throw new OperationCanceledException("Fixture cancellation after the instance became visible.");return Task.CompletedTask;}
        public Task UnloadAsync(string identifier,CancellationToken token){token.ThrowIfCancellationRequested();if(FailUnload)throw new IOException("Test cleanup failure");Unloaded.Add(identifier);Instances.Remove(identifier);return Task.CompletedTask;}
    }
    private sealed class PromptTransport(string model,Func<int,string> visible) : HttpMessageHandler
    {
        public List<string> Bodies {get;}=[];public List<string> Paths {get;}=[];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));Paths.Add(request.RequestUri!.AbsolutePath);bool raw=Paths.Last().EndsWith("/completions")&&!Paths.Last().EndsWith("/chat/completions");object choice=raw?new{finish_reason="stop",text=visible(Bodies.Count)}:new{finish_reason="stop",message=new{content=visible(Bodies.Count),reasoning_content="never a substitute answer"}};return new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(new{model,choices=new[]{choice},usage=new{prompt_tokens=20,completion_tokens=10,completion_tokens_details=new{reasoning_tokens=0}}}),Encoding.UTF8,"application/json")};}
    }
    private sealed class SetupServer : IAsyncDisposable
    {
        private readonly HttpListener _listener=new();
        private readonly CancellationTokenSource _stop=new();
        private readonly ConcurrentBag<Task> _handlers=[];
        private readonly Task _loop;
        private int _active,_peak;
        public int Peak=>_peak;
        public ConcurrentBag<string> Bodies {get;}=[];
        public ModelProfile[] Profiles {get;}
        public SetupServer()
        {
            var reservation=new TcpListener(IPAddress.Loopback,0);reservation.Start();int port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();string endpoint=$"http://127.0.0.1:{port}";
            _listener.Prefixes.Add(endpoint+"/");_listener.Start();Profiles=[new(){RegistryId="ground-default",ApiModelId="ground-current",Endpoint=endpoint+"/v1",ConcurrencyLimit=1},new(){RegistryId="sun-default",ApiModelId="sun-current",Endpoint=endpoint+"/v1",ConcurrencyLimit=1}];
            _loop=Task.Run(async()=>{try{while(!_stop.IsCancellationRequested){var context=await _listener.GetContextAsync().WaitAsync(_stop.Token);_handlers.Add(Handle(context));}}catch(Exception error)when(error is OperationCanceledException or HttpListenerException or ObjectDisposedException){}});
        }
        private async Task Handle(HttpListenerContext context)
        {
            try
            {
                object payload;
                if(context.Request.HttpMethod=="GET")payload=new{models=Array.Empty<object>()};
                else
                {
                    using var reader=new StreamReader(context.Request.InputStream);string request=await reader.ReadToEndAsync();Bodies.Add(request);using var body=JsonDocument.Parse(request);string model=body.RootElement.GetProperty("model").GetString()!;
                    int active=Interlocked.Increment(ref _active);_peak=Math.Max(_peak,active);await Task.Delay(15,_stop.Token);Interlocked.Decrement(ref _active);
                    payload=new{model,choices=new[]{new{finish_reason="stop",message=new{content=JsonSerializer.Serialize(new{speech="Hello from "+model})}}},usage=new{prompt_tokens=9,completion_tokens=7,completion_tokens_details=new{reasoning_tokens=0}}};
                }
                byte[] bytes=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));context.Response.ContentType="application/json";context.Response.ContentLength64=bytes.Length;await context.Response.OutputStream.WriteAsync(bytes,_stop.Token);
            }
            catch(Exception error)when(error is IOException or HttpListenerException or ObjectDisposedException or OperationCanceledException){}
            finally{context.Response.Close();}
        }
        public async ValueTask DisposeAsync(){_stop.Cancel();_listener.Stop();try{await _loop;}catch(OperationCanceledException){}try{await Task.WhenAll(_handlers);}catch(OperationCanceledException){}_listener.Close();_stop.Dispose();}
    }
}
