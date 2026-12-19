using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Fronglet.Simulation;

namespace Fronglet.Inference;

public sealed record ModelProfile
{
    public string RegistryId { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public string ApiModelId { get; init; } = "";
    public string Endpoint { get; init; } = "http://127.0.0.1:1244/v1";
    public int MaxOutputTokens { get; init; } = 120;
    public float Temperature { get; init; } = .65f;
    public int ConcurrencyLimit { get; init; } = 4;
    // Null preserves the former load-time default for older v3 saves; client edits are independent once explicit.
    public int? BackendParallelPredictions { get; init; }
    [System.Text.Json.Serialization.JsonIgnore] public int RequestedBackendParallel=>BackendParallelPredictions??ConcurrencyLimit;
    public int RequestTimeoutSeconds { get; init; } = 30;
    public int ContextLength { get; init; } = 2048;
    public int MaxFrongs { get; init; } = 40;
    public float TopP { get; init; } = .9f;
    public float PresencePenalty {get;init;}
    public bool EnableThinking { get; init; }
    public int ReasoningTokenBudget { get; init; } = 2048;
    public string ResponseMode { get; init; } = "auto";
    public string SystemPrompt { get; init; } = "You are an independent small living creature with your own needs, personality and relationships. Learn who nearby individuals are. Be curious, ask meaningful questions and develop friendships or disagreements through what actually happens. Do not invent shared memories or repeat the same topic.";
    public string SocialPrompt { get; init; } = "Ask about the other creature's experiences, preferences, plans or feelings. Share something specific you actually noticed. Let the topic develop and avoid repetitive generic reassurances. You may disagree, request help, listen or leave.";
    // Owned direct identifiers are transient GUID-N aliases, not portable model selections.
    // Do not reserve arbitrary logical names merely because they use the same readable prefix.
    private static bool IsDirectSessionAlias(string id)
    {
        const string prefix="fronglet-session-";
        return id.Length==prefix.Length+32&&id.StartsWith(prefix,StringComparison.Ordinal)&&id.AsSpan(prefix.Length).IndexOfAnyExcept("0123456789abcdefABCDEF".AsSpan())<0;
    }
    public void Validate()
    {
        if (RegistryId is not ("ground-default" or "sun-default") || string.IsNullOrWhiteSpace(ApiModelId) || ApiModelId.StartsWith("fronglet-owned-",StringComparison.Ordinal) || IsDirectSessionAlias(ApiModelId) || !Uri.TryCreate(Endpoint,UriKind.Absolute,out var uri) || uri.Scheme is not ("http" or "https") || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) || ConcurrencyLimit is < 1 or > 50 || BackendParallelPredictions is <1 or >50 || RequestTimeoutSeconds is < 1 or > 180 || ContextLength is < 512 or > 32768 || MaxFrongs is < 0 or > 1000 || MaxOutputTokens is < 16 or > 2048 || !float.IsFinite(Temperature) || Temperature is < 0 or > 2 || !float.IsFinite(TopP) || TopP is <= 0 or > 1)
            throw new InvalidDataException("Invalid model profile: " + RegistryId);
        if(!float.IsFinite(PresencePenalty)||PresencePenalty is <0 or >2)throw new InvalidDataException("Invalid speech presence penalty: "+RegistryId);
        if(ReasoningTokenBudget is <0 or >8192 || ResponseMode is not("auto" or "schema" or "prompt_json" or "qwen_direct") || SystemPrompt is null || SocialPrompt is null || SystemPrompt.Length>4000 || SocialPrompt.Length>2000)throw new InvalidDataException("Invalid reasoning allowance, response mode or editable prompts: "+RegistryId);
        if(ResponseMode=="qwen_direct"&&(EnableThinking||!ApiModelId.Contains("qwen3.5",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Direct Qwen template requires a Qwen3.5 model and Thinking off.");
    }
}
public sealed class ModelResponseException(string category,string stage,string message,bool repairable=false) : Exception(category+" ["+stage+"]: "+message)
{
    public string Category {get;}=category;
    public string Stage {get;}=stage;
    internal bool Repairable {get;}=repairable;
}
public sealed record ModelFailure(string Category,string Stage,string Message);

public sealed partial class LocalInferenceProvider : IInferenceProvider,IInferenceActivity,IModelAdmission
{
    private static readonly HttpClient SharedHttp=new(){Timeout=Timeout.InfiniteTimeSpan};
    private readonly HttpClient _http;
    private readonly Dictionary<string,ModelProfile> _profiles;
    private readonly Dictionary<string,ModelAdmissionGate> _limits;
    private readonly Dictionary<string,RuntimeModelBinding> _bindings;
    private readonly ConcurrentDictionary<string,long> _failureReasons=new(),_responseFailures=new();
    private readonly ConcurrentDictionary<string,int> _loadedContexts=new(),_loadedParallel=new();
    private readonly ConcurrentDictionary<Guid,string> _requestStages=new();
    public string RequestStage(Guid id)=>_requestStages.GetValueOrDefault(id,"queued");
    private readonly ConcurrentDictionary<string,long> _warningReasons=new();
    private long _completed,_failed,_httpRequests,_discoveryRequests,_retries,_outputTokens,_inputTokens,_reasoningTokens,_visibleTokens,_inputUsageResponses,_outputUsageResponses,_reasoningUsageResponses,_visibleUsageResponses;
    private double _lastLatency,_lastHttpLatency;
    private long _httpResponsesRead;
    private ModelFailure? _lastFailure;
    private ModelRequestBudget? _lastRequestBudget;
    public string Label=>"LIVE · configured API · individual creature cognition";
    public long Completed=>Interlocked.Read(ref _completed);
    public long Failed=>Interlocked.Read(ref _failed);
    /// <summary>Actual chat-completion POST attempts, including explicitly counted retries.</summary>
    public long HttpRequests=>Interlocked.Read(ref _httpRequests);
    public long DiscoveryRequests=>Interlocked.Read(ref _discoveryRequests);
    public long Retries=>Interlocked.Read(ref _retries);
    /// <summary>Known provider-reported subtotal; use TotalOutputTokens for an exact complete total.</summary>
    public long OutputTokens=>Interlocked.Read(ref _outputTokens);
    public long ReportedInputTokens=>Interlocked.Read(ref _inputTokens);
    public long? InputTokens=>Interlocked.Read(ref _inputUsageResponses)==HttpRequests?ReportedInputTokens:null;
    public long? TotalOutputTokens=>Interlocked.Read(ref _outputUsageResponses)==HttpRequests?OutputTokens:null;
    public long? ReasoningTokens=>Interlocked.Read(ref _reasoningUsageResponses)==HttpRequests?Interlocked.Read(ref _reasoningTokens):null;
    public long? VisibleOutputTokens=>Interlocked.Read(ref _visibleUsageResponses)==HttpRequests?Interlocked.Read(ref _visibleTokens):null;
    public IReadOnlyDictionary<string,long> FailureReasons=>new Dictionary<string,long>(_failureReasons);
    public IReadOnlyDictionary<string,long> ResponseFailures=>new Dictionary<string,long>(_responseFailures);
    public ModelFailure? LastFailure=>Volatile.Read(ref _lastFailure);
    public ModelRequestBudget? LastRequestBudget=>Volatile.Read(ref _lastRequestBudget);
    public IReadOnlyDictionary<string,long> WarningReasons=>new Dictionary<string,long>(_warningReasons);
    public double LastLatencyMs=>Volatile.Read(ref _lastLatency);
    public double? LastHttpLatencyMs=>Interlocked.Read(ref _httpResponsesRead)==0?null:Volatile.Read(ref _lastHttpLatency);
    public LocalInferenceProvider(IEnumerable<ModelProfile> profiles,HttpClient? httpClient=null):this(profiles,httpClient,LocalModelSetup.BindingFor){}
    internal LocalInferenceProvider(IEnumerable<ModelProfile> profiles,HttpClient? httpClient,Func<ModelProfile,RuntimeModelBinding> bind,Dictionary<string,ModelAdmissionCooldown>? cooldowns=null,Func<string,bool>? owns=null)
    {
        _owns=owns??(id=>LocalModelSetup.OwnedModelIds.Contains(id));_http=httpClient??SharedHttp;_profiles=profiles.ToDictionary(p=>p.RegistryId);
        if(_profiles.Count!=2)throw new InvalidDataException("Two valid local model profiles are required.");
        foreach(var profile in _profiles.Values)profile.Validate();
        _bindings=_profiles.ToDictionary(p=>p.Key,p=>bind(p.Value));
        _limits=new();
        foreach(var group in _profiles.Values.GroupBy(p=>_bindings[p.RegistryId].ResourceKey))
        {
            ModelAdmissionCooldown? shared=null;
            if(cooldowns!=null&&!cooldowns.TryGetValue(group.Key,out shared))cooldowns[group.Key]=shared=new();
            var gate=new ModelAdmissionGate(group.Min(p=>p.ConcurrencyLimit),shared);
            foreach(var p in group)_limits[p.RegistryId]=gate;
        }
    }
    public static ModelProfile[] LoadProfiles(string directory)=>Directory.GetFiles(directory,"*.json").Select(path=>JsonSerializer.Deserialize<ModelProfile>(File.ReadAllText(path),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException(path)).ToArray();
    public async Task ValidateAsync(CancellationToken token,bool beforeManagedLoad=false)
    {
        foreach(var group in _profiles.Values.Where(p=>!beforeManagedLoad||!LocalModelSetup.UsesManagedEndpoint(p.Endpoint)).GroupBy(p=>p.Endpoint))
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(5));
            Interlocked.Increment(ref _discoveryRequests);
            using var response=await _http.GetAsync(group.Key.TrimEnd('/')+"/models",timeout.Token);response.EnsureSuccessStatusCode();
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var ids=json.RootElement.GetProperty("data").EnumerateArray().Select(m=>m.GetProperty("id").GetString()).ToHashSet();
            foreach(var profile in group)if(!ids.Contains(_bindings[profile.RegistryId].InstanceId)&&!_bindings[profile.RegistryId].Managed)throw new InvalidOperationException("The selected backend does not list required model "+profile.ApiModelId+". Check its setup before entering the world.");
        }
        if(beforeManagedLoad)return;
        await RefreshLoadedContextsAsync(token);
        foreach(var profile in _profiles.Values.Where(p=>_bindings[p.RegistryId].Managed))await VerifyBoundProfileAsync(profile,token);
    }
    public async Task RefreshLoadedContextsAsync(CancellationToken token)
    {
        foreach(var group in _profiles.Values.Where(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint)).GroupBy(p=>p.Endpoint))
        {
            try
            {
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(2));
                var uri=new UriBuilder(group.Key){Path="/api/v1/models",Query="",Fragment=""}.Uri;
                Interlocked.Increment(ref _discoveryRequests);using var response=await _http.GetAsync(uri,deadline.Token);response.EnsureSuccessStatusCode();
                using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
                foreach(var model in json.RootElement.GetProperty("models").EnumerateArray())
                    if(model.TryGetProperty("loaded_instances",out var instances))foreach(var instance in instances.EnumerateArray())
                        if(instance.TryGetProperty("id",out var id)&&instance.TryGetProperty("config",out var config))
                            foreach(var profile in group.Where(p=>_bindings[p.RegistryId].InstanceId==id.GetString()))
                            {
                                if(config.TryGetProperty("context_length",out var length)&&length.TryGetInt32(out int contextLength)&&contextLength>=512)_loadedContexts[profile.RegistryId]=contextLength;
                                if(config.TryGetProperty("parallel",out var parallel)&&parallel.TryGetInt32(out int slots)&&slots>=1)_loadedParallel[profile.RegistryId]=slots;
                            }
            }
            catch(Exception error)when(error is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or OperationCanceledException){token.ThrowIfCancellationRequested();}
        }
    }
    public IReadOnlyList<BackendModelObservation> EffectiveBackend=>_profiles.Values.Select(p=>
    {
        var direct=CurrentDirect(p);
        if(direct!=null&&!Ready(direct,p))return new BackendModelObservation(p.RegistryId,p.ApiModelId,p.Endpoint,null,null,null,"Direct binding no longer ready.");
        return new BackendModelObservation(p.RegistryId,p.ApiModelId,p.Endpoint,_loadedParallel.TryGetValue(p.RegistryId,out int slots)?slots:null,_loadedContexts.TryGetValue(p.RegistryId,out int context)?context:null,null,"Runtime instance: "+_bindings[p.RegistryId].InstanceId);
    }).ToArray();
    private async Task VerifyBoundProfileAsync(ModelProfile profile,CancellationToken token)
    {
        Interlocked.Increment(ref _discoveryRequests);var evidence=await LocalModelSetup.VerifyBindingAsync(_bindings[profile.RegistryId],_http,token);
        if(evidence.ContextLength is >=512)_loadedContexts[profile.RegistryId]=evidence.ContextLength.Value;else _loadedContexts.TryRemove(profile.RegistryId,out _);
        if(evidence.ParallelPredictions is >=1)_loadedParallel[profile.RegistryId]=evidence.ParallelPredictions.Value;else _loadedParallel.TryRemove(profile.RegistryId,out _);
    }
    public bool RepresentsProfile(string id)=>id!=null&&_profiles.ContainsKey(id);
    public bool ModelAvailable(DecisionContext context)=>RepresentsProfile(context.ModelProfile)&&_limits[context.ModelProfile].Available;
    public string? ModelWaitReason(DecisionContext context)=>RepresentsProfile(context.ModelProfile)?_limits[context.ModelProfile].WaitReason:null;
    public IDisposable? TryReserveModel(DecisionContext context)=>RepresentsProfile(context.ModelProfile)?_limits[context.ModelProfile].TryReserve():null;
    public async Task<Decision> DecideAsync(DecisionContext context,CancellationToken cancellationToken)
    {
        IDisposable? reservation=null;var wait=Stopwatch.StartNew();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if(!RepresentsProfile(context.ModelProfile))throw new ModelResponseException("UnknownProfile","admission","No model binding for the selected registry profile.");
            var gate=_limits[context.ModelProfile];reservation=gate.TryReserve();
            if(reservation==null)
            {
                using var waiting=gate.TryRegisterWaiter()??throw new ModelResponseException("QueueFull","admission","Shared model waiting limit reached. No generation was dispatched.");
                do
                {
                    if(wait.Elapsed.TotalSeconds>=120)throw new ModelResponseException("QueueExpired","admission","Model admission expired.");
                    await Task.Delay(10,cancellationToken);
                }while((reservation=gate.TryReserve())==null);
            }
        }
        catch(Exception error){RecordFailure(error,cancellationToken);throw;}
        using(reservation)return await DecideReservedAsync(context,cancellationToken);
    }
    public async Task<Decision> DecideReservedAsync(DecisionContext context,CancellationToken cancellationToken)
    {
        if(!RepresentsProfile(context.ModelProfile))throw new ModelResponseException("UnknownProfile","admission","No model binding for the selected registry profile.");
        var profile=_profiles[context.ModelProfile];var limiter=_limits[profile.RegistryId];var timer=Stopwatch.StartNew();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();_requestStages[context.RequestId]="generating";
            Decision decision;
            if(context.MeditationMode||context.SummaryMode)decision=await ReviewAsync(context,profile,cancellationToken);
            else if(context.ConversationMode)
            {
                if(context.Nearby==null)throw new ModelResponseException("MissingContext","speech","Conversation partner is missing.");
                var reply=await RequestSpeechAsync(context,profile,cancellationToken);
                decision=new(reply.Leave?"leave":"speak",context.Position,reply.Leave?"I am leaving this conversation.":"Speaking with the group.",reply.Recipient,reply.Speech);
            }
            else
            {
                var actions=AvailableActions(context);
                string prompt=LegacyPromptsForEvaluation?ActionPrompt(context,actions):CompactActionPrompt(context,actions);
                string action=await RequestStructuredAsync(profile,"action",profile.EnableThinking?profile.MaxOutputTokens:Math.Min(32,profile.MaxOutputTokens),(budget,retry)=>new
                {
                    model=profile.ApiModelId,messages=new[]{new{role="system",content=ModelRequestPolicy.SystemInstruction(profile,FrongKnowledge.Prompt+" Reply exactly JSON with one action field.")},new{role="user",content=prompt+(retry?"\nReturn one allowed action in complete JSON. No explanation.":"")}},
                    temperature=retry?0:profile.Temperature,top_p=profile.TopP,max_tokens=budget,stream=false,reasoning_effort=profile.EnableThinking?"low":"none",enable_thinking=profile.EnableThinking,chat_template_kwargs=new{enable_thinking=profile.EnableThinking},
                    response_format=new{type="json_schema",json_schema=new{name="frong_action",strict=true,schema=new{type="object",properties=new{action=new{type="string",@enum=actions}},required=new[]{"action"},additionalProperties=false}}}
                },content=>
                {
                    if(content.ValueKind!=JsonValueKind.Object||content.EnumerateObject().Count()!=1||!content.TryGetProperty("action",out var value)||value.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse","action","Expected exactly one string action field.");
                    string chosen=value.GetString()??"";if(!actions.Contains(chosen))throw new ModelResponseException("UnavailableAction","action","The model selected an action that was not offered.");return chosen;
                },cancellationToken,context.RequestId);
                string speech="";Guid? recipient=null;
                if(action=="speak")
                {
                    if(context.Nearby==null)throw new ModelResponseException("MissingContext","speech","No nearby recipient is available.");
                    var reply=await RequestSpeechAsync(context,profile,cancellationToken);speech=reply.Speech;recipient=context.Nearby.Id;
                }
                decision=new(action,action=="eat"?context.NearestFood!.Value:action=="explore"?context.ExploreTarget:context.Position,"Chose to "+action+" through "+profile.ApiModelId+".",recipient,speech);
            }
            cancellationToken.ThrowIfCancellationRequested();limiter.ObserveSuccess();Interlocked.Increment(ref _completed);return decision;
        }
        catch(Exception error)
        {
            string category=RecordFailure(error,cancellationToken);
            // The wire boundary below handles cancellation/timeout only when a POST may still be active.
            // Backlog cancellation, identity discovery and retry delay are not failed generations.
            if(category is not ("Cancelled" or "Timeout"))limiter.ObserveFailure(category,profile.RequestTimeoutSeconds);
            throw;
        }
        finally{_requestStages.TryRemove(context.RequestId,out _);Volatile.Write(ref _lastLatency,timer.Elapsed.TotalMilliseconds);}
    }
    private string RecordFailure(Exception error,CancellationToken token)
    {
        string category=error is ModelResponseException model?model.Category:error is OperationCanceledException?token.IsCancellationRequested?"Cancelled":"Timeout":error is HttpRequestException?"ConnectionFailed":"Other";
        _failureReasons.AddOrUpdate(category,1,(_,count)=>count+1);Interlocked.Increment(ref _failed);
        Volatile.Write(ref _lastFailure,new(category,error is ModelResponseException m?m.Stage:"request",error.Message.Length>300?error.Message[..300]:error.Message));return category;
    }
    private static List<string> AvailableActions(DecisionContext context)
    {
        var actions=new List<string>{"explore","wait"};
        if(context.Energy<45||context.Night&&context.Energy<85)actions.Insert(1,"sleep");
        if(context.NearestFood!=null)actions.Insert(context.Hunger>45?0:1,"eat");
        if(context.Nearby!=null&&context.SocialOpportunity)actions.Insert(context.Hunger<=45?0:1,"speak");
        if(context.Energy<25){actions.Remove("sleep");actions.Insert(0,"sleep");}
        if(context.WorkOpportunity&&context.Energy>=25)actions.Insert(context.Hunger>60?1:0,"work");
        if(context.SettlementOffers!=null)for(int i=0;i<context.SettlementOffers.Count;i++)actions.Add("settle"+i);
        if(context.Economy!=null)for(int i=0;i<context.Economy.Count;i++)actions.Add("item"+i);
        if(context.FriendToVisit!=null)actions.Add("seek_friend");
        if(context.NearbyConversationId!=null){actions.Add("join");if(!context.Listening)actions.Add("listen");}
        if(context.Listening)actions.Add("leave");if(context.Concern!=null){actions.Add("inspect");actions.Add("avoid");}return actions;
    }
    private static string ActionPrompt(DecisionContext c,List<string> actions)=>$"You are {c.Name}, a {c.Species} Frong.\nHunger {(int)c.Hunger}/100 (100=starving). Energy {(int)c.Energy}/100 (0=exhausted).\n"+
        (c.NearestFood!=null?"Food is available: eat relieves hunger.\n":"No food seen.\n")+(c.Nearby!=null?"Nearby: "+c.Nearby.Name+". Speak lets you talk to them.\n":"Nobody nearby.\n")+
        (c.RecentMemory==null?"":"Recent memory: "+c.RecentMemory+"\n")+(c.Awareness.Length==0?"":"Noticed locally: "+c.Awareness+"\n")+(c.SocialMemory.Length==0?"":"About the nearby person: "+c.SocialMemory[..Math.Min(600,c.SocialMemory.Length)]+"\n")+c.Personality+"\n"+c.Possessions+"\n"+
        (c.SettlementOffers==null?"":string.Join("\n",c.SettlementOffers.Select((o,i)=>"settle"+i+": "+o.Label)))+"\n"+
        (c.Economy==null?"":string.Join("\n",c.Economy.Select((o,i)=>"item"+i+": "+o.Label)))+"\n"+(c.NearbyConversationId!=null?"A nearby group is talking: join them or listen quietly.\n":"")+
        (c.Concern!=null?"You may inspect the worrying event, avoid its location, tell someone, or continue your day.\n":"")+(c.WorkOpportunity?"Work is available: gather marked timber or help at a building.\n":"")+
        "Explore discovers your surroundings; sleep restores energy; wait stays still.\nAvailable actions: "+string.Join(", ",actions)+".\nChoose your next action.";
    private async Task<(string Speech,bool Leave,Guid? Recipient)> RequestSpeechAsync(DecisionContext c,ModelProfile profile,CancellationToken token)
    {
        if(LegacyPromptsForEvaluation)c=CompactSocialContext(c,profile);
        var plan=await SocialPlanAsync(LegacyPromptsForEvaluation?c:CompactPlanningContext(c),profile,token);
        profile=profile with{MaxOutputTokens=Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)};
        _requestStages[c.RequestId]="generating";
        var people=(c.GroupMembers??new[]{c.Nearby!}).Where(p=>p!=null&&p.Id!=c.CreatureId).ToArray();string[] recipients=new[]{"all"}.Concat(people.Select((p,i)=>"p"+i)).ToArray();
        var typed=SelectTypedSpeech(c,people);
        if(typed?.Witness==true)typed.WitnessPlanGoal=plan?.Goal;
        string prompt=LegacyPromptsForEvaluation?"You are "+c.Name+", a "+c.Species+" Frong, speaking to "+c.Nearby!.Name+".\n"+(c.ConversationMessage is {} heard?"Recent audible turns (speaker names label each turn): "+heard+"\nReply to the most recent other speaker. Answer their question before asking one of your own. Do not repeat the greeting or your earlier sentence.\n":"Start a friendly conversation.\n")+
            (c.RecentMemory is {} memory?"Your memory: "+memory+"\n":"")+(c.Awareness.Length==0?"":"What you know: "+c.Awareness+"\n")+c.Personality+"\n"+
            "Recipients: all = whole group; "+string.Join(", ",people.Select((p,i)=>"p"+i+" = "+p.Name))+".\n"+(c.ConversationMode&&c.CanLeaveConversation?"You may leave if uninterested, hungry, tired or afraid: leave true with empty speech. Otherwise leave false.\n":"This exchange is beginning. Give one brief response and set leave false.\n")+
            "Personal relationship and retrieved evidence:\n"+c.SocialMemory+"\nMy recent sentences (do not repeat): "+c.RecentOwnSpeech+"\n"+c.SocialNovelty+"\n"+RenderLegacyPlan(plan,c)+"\n"+profile.SocialPrompt+"\nBody: small furry biped with paws and ears. Base factual claims on supplied evidence; do not invent physical abilities.\n"+$"Hunger {(int)c.Hunger}, energy {(int)c.Energy}. One short natural sentence, no more than 12 words and 100 characters.":SpeechPrompt(V034SpeechForEvaluation?3:2,true);
        string SpeechPrompt(int count,bool extras)=>V035SpeechForEvaluation?V035SpeechPrompt(c,profile,people,plan,count,extras):V034SpeechForEvaluation?V034SpeechPrompt(c,profile,people,plan,count,extras):PreviousSpeechForEvaluation?PreviousSpeechPrompt(c,profile,people,plan,count,extras):CompactSpeechPrompt(c,profile,people,plan,count,extras,typed);
        int speechLimit=Math.Clamp(c.SpeechCharacterLimit,100,SpeechLimits.OutputTokens*8);
        int initial=profile.EnableThinking||speechLimit>100?profile.MaxOutputTokens:Math.Min(96,profile.MaxOutputTokens);
        object Body(int budget,bool retry)=>new
        {
            model=profile.ApiModelId,messages=V035SpeechForEvaluation?V035SpeechMessages(c,profile,prompt,retry,false):V034SpeechForEvaluation?V034SpeechMessages(c,profile,prompt,retry,false):SpeechMessages(c,profile,prompt,retry,LegacyPromptsForEvaluation||PreviousSpeechForEvaluation,typed),
            temperature=retry?0:profile.Temperature,top_p=profile.TopP,presence_penalty=profile.PresencePenalty,max_tokens=budget,stream=false,reasoning_effort=profile.EnableThinking?"low":"none",enable_thinking=profile.EnableThinking,chat_template_kwargs=new{enable_thinking=profile.EnableThinking},
            response_format=new{type="json_schema",json_schema=new{name="frong_speech",strict=true,schema=new{type="object",properties=new{speech=new{type="string",minLength=c.ConversationMode&&c.CanLeaveConversation?0:1,maxLength=speechLimit},leave=new{type="boolean",@enum=c.ConversationMode&&c.CanLeaveConversation?new[]{false,true}:new[]{false}},to=new{type="string",@enum=recipients}},required=new[]{"speech","leave","to"},additionalProperties=false}}}
        };
        if(!LegacyPromptsForEvaluation)
        {
            int context=_loadedContexts.GetValueOrDefault(profile.RegistryId,profile.ContextLength);
            // Measure the actual transport-specific prompt (including direct JSON
            // schema text), then remove complete optional records before allowing
            // the existing policy to report a context-limited generation allowance.
            int desired=initial+(profile.EnableThinking?profile.ReasoningTokenBudget:0);
            int Estimate()=>ModelRequestPolicy.EstimatePromptTokens(ModelRequestPolicy.PromptText(ModelRequestPolicy.PrepareRequest(profile,Body(initial,true))));
            for(int count=EvidenceLines(c,typed).Length-1;count>=0&&Estimate()+desired>context;count--)prompt=SpeechPrompt(count,true);
            if(Estimate()+desired>context)prompt=SpeechPrompt(0,false);
        }
        return await RequestStructuredAsync(profile,"speech",initial,Body,content=>
        {
            if(content.ValueKind!=JsonValueKind.Object||content.EnumerateObject().Count()!=3||!content.TryGetProperty("speech",out var speechValue)||speechValue.ValueKind!=JsonValueKind.String||!content.TryGetProperty("leave",out var leaveValue)||leaveValue.ValueKind is not(JsonValueKind.True or JsonValueKind.False)||!content.TryGetProperty("to",out var toValue)||toValue.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse","speech","Expected string speech, boolean leave and string to fields.");
            string speech=speechValue.GetString()?.Trim()??"",to=toValue.GetString()??"";bool leave=leaveValue.GetBoolean();
            if(speech.Length>speechLimit)throw new ModelResponseException("InvalidSpeech","speech","Visible speech exceeds the "+speechLimit+" character limit.");
            ValidateSpeechQuality(speech,c,people);
            if(!leave&&speech.Length<1)throw new ModelResponseException("InvalidSpeech","speech","A speaking response contains no visible speech.");
            if(leave&&(!c.ConversationMode||!c.CanLeaveConversation))throw new ModelResponseException("InvalidSpeech","speech","Leaving was not offered during the opening of this conversation.");
            if(!recipients.Contains(to))throw new ModelResponseException("UnavailableAction","speech","The model selected an unavailable speech recipient.");
            Guid? recipient=to=="all"?null:people[Array.IndexOf(recipients,to)-1].Id;return(speech,leave,recipient);
        },token,c.RequestId);
    }
    private async Task<T> RequestStructuredAsync<T>(ModelProfile profile,string stage,int initialBudget,Func<int,bool,object> body,Func<JsonElement,T> parse,CancellationToken token,Guid requestId)
    {
        int budget=initialBudget;
        for(int attempt=0;;attempt++)
        {
            string? tracedPrompt=null,tracedSchema=null,tracedFinish=null,tracedVisible=null,rejectedVisible=null;
            string tracedOutcome="not_dispatched";ModelRequestBudget? tracedBudget=null;
            (long? Input,long? Output,long? Reasoning,long? Cached) tracedUsage=(null,null,null,null);
            double? tracedMs=null;bool dispatched=false,httpActive=false;Stopwatch? attemptTimer=null;
            try
            {
                CheckDirectBeforeAttempt(profile,stage);var binding=_bindings[profile.RegistryId];
                if(binding.Managed)await VerifyBoundProfileAsync(profile,token);
                var preliminary=ModelRequestPolicy.PrepareRequest(profile,body(budget,attempt>0));
                string promptText=ModelRequestPolicy.PromptText(preliminary);
                if(EvaluationTrace!=null){tracedPrompt=promptText;tracedSchema=preliminary["response_format"]?.ToJsonString();}
                var allowance=ModelRequestPolicy.Budget(profile,stage,promptText,budget,_loadedContexts.TryGetValue(profile.RegistryId,out int observedContext)?observedContext:null);
                tracedBudget=allowance;Volatile.Write(ref _lastRequestBudget,allowance);
                if(allowance.ContextLimited){_warningReasons.AddOrUpdate("ContextLimitedAllowance",1,(_,count)=>count+1);if(RequireFullAllowance)throw new ModelResponseException("ContextBudget",stage,"Observed or configured context cannot fit this task and requested reasoning allowance without reduction. Edit settings or explicitly load a larger context.");}
                if(ModelRequestPolicy.ResponseModeFor(profile)=="prompt_json")_warningReasons.AddOrUpdate("PromptValidatedJsonTransport",1,(_,count)=>count+1);
                if(ModelRequestPolicy.ResponseModeFor(profile)=="qwen_direct")_warningReasons.AddOrUpdate("DirectQwenTemplateTransport",1,(_,count)=>count+1);
                var prepared=ModelRequestPolicy.PrepareRequest(profile,body(allowance.TotalTokenLimit,attempt>0));prepared["model"]=binding.InstanceId;if(EvaluationSeed is{} evaluationSeed)prepared["seed"]=evaluationSeed;
                token.ThrowIfCancellationRequested();tracedOutcome="dispatched";Interlocked.Increment(ref _httpRequests);if(attempt>0)Interlocked.Increment(ref _retries);dispatched=httpActive=true;attemptTimer=Stopwatch.StartNew();BeginLabHttp(profile.RegistryId);BenchmarkDispatch(profile.RegistryId,attempt+1);
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(profile.RequestTimeoutSeconds));
                var httpTimer=Stopwatch.StartNew();
                using var post=new HttpRequestMessage(HttpMethod.Post,profile.Endpoint.TrimEnd('/')+ModelRequestPolicy.RequestPath(profile)){Content=JsonContent.Create(prepared)};
                using var response=await _http.SendAsync(post,HttpCompletionOption.ResponseHeadersRead,deadline.Token);
                string payload=await ReadCompletionPayloadAsync(response.Content,stage,deadline.Token);deadline.Token.ThrowIfCancellationRequested();EndLabHttp(profile.RegistryId);httpActive=false;
                tracedMs=httpTimer.Elapsed.TotalMilliseconds;Volatile.Write(ref _lastHttpLatency,tracedMs.Value);Interlocked.Increment(ref _httpResponsesRead);
                if(!response.IsSuccessStatusCode)
                {
                    string message=payload;
                    try{using var failure=JsonDocument.Parse(payload);var errorRoot=failure.RootElement;if(errorRoot.ValueKind==JsonValueKind.Object){if(errorRoot.TryGetProperty("error",out var error))message=error.ValueKind==JsonValueKind.String?error.GetString()??"":error.ValueKind==JsonValueKind.Object&&error.TryGetProperty("message",out var description)&&description.ValueKind==JsonValueKind.String?description.GetString()??"":payload;else if(errorRoot.TryGetProperty("message",out var description)&&description.ValueKind==JsonValueKind.String)message=description.GetString()??"";}}catch(JsonException){}
                    bool contextFailure=message.Contains("context",StringComparison.OrdinalIgnoreCase)&&(message.Contains("exceed",StringComparison.OrdinalIgnoreCase)||message.Contains("too long",StringComparison.OrdinalIgnoreCase));
                    bool kvFailure=message.Contains("KV",StringComparison.OrdinalIgnoreCase)&&(message.Contains("allocat",StringComparison.OrdinalIgnoreCase)||message.Contains("space",StringComparison.OrdinalIgnoreCase));
                    bool thinkingFailure=(message.Contains("reasoning_effort",StringComparison.OrdinalIgnoreCase)||message.Contains("thinking",StringComparison.OrdinalIgnoreCase))&&
                        (message.Contains("unsupported",StringComparison.OrdinalIgnoreCase)||message.Contains("not supported",StringComparison.OrdinalIgnoreCase));
                    string explanation=kvFailure?"KV allocation failed; reduce the workload or change the reviewed runtime setup.":
                        contextFailure?$"Context size exceeded. Estimated input {allowance.EstimatedPromptTokens}, generation {allowance.TotalTokenLimit}, loaded context {allowance.ContextLength}.":
                        thinkingFailure?"Selected Thinking setting is unsupported. No preference was changed and no alternate model was contacted.":
                        "The selected server rejected the request. Server-provided text is not retained.";
                    throw new ModelResponseException(kvFailure?"KvCapacity":contextFailure?"ContextExceeded":thinkingFailure?"UnsupportedSetting":"Http"+(int)response.StatusCode,stage,$"{profile.ApiModelId}: HTTP {(int)response.StatusCode} during {stage}: {explanation}");
                }
                using var envelope=ParseEnvelope(payload,stage);
                var root=envelope.RootElement;RecordUsage(root);if(EvaluationTrace!=null)tracedUsage=ReadEvaluationUsage(root);
                if(!profile.EnableThinking&&root.ValueKind==JsonValueKind.Object&&root.TryGetProperty("usage",out var used)&&used.ValueKind==JsonValueKind.Object&&used.TryGetProperty("completion_tokens_details",out var details)&&details.ValueKind==JsonValueKind.Object&&ReportedCount(details,"reasoning_tokens") is >0)_warningReasons.AddOrUpdate("BackendReasoningWhileDisabled",1,(_,count)=>count+1);
                if(root.ValueKind!=JsonValueKind.Object)throw new ModelResponseException("InvalidResponse",stage,"Expected an object completion envelope.");
                if(!root.TryGetProperty("model",out var model)||model.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse",stage,"The server omitted the model identifier.");
                if(model.GetString()!=binding.InstanceId)throw new ModelResponseException("ModelMismatch",stage,"The server returned a different model; substitution was refused.");
                if(!root.TryGetProperty("choices",out var choices)||choices.ValueKind!=JsonValueKind.Array||choices.GetArrayLength()!=1)throw new ModelResponseException("InvalidResponse",stage,"Expected exactly one completion choice.");
                var choice=choices[0];
                if(choice.ValueKind!=JsonValueKind.Object)throw new ModelResponseException("InvalidResponse",stage,"Expected an object completion choice.");
                if(!choice.TryGetProperty("finish_reason",out var finish)||finish.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse",stage,"The completion has no finish reason.");
                // Serve only the standard bounded tags to diagnostics; arbitrary server text is neither metadata nor a trusted error.
                tracedFinish=finish.GetString() switch {"stop"=>"stop","length"=>"length","content_filter"=>"content_filter","tool_calls"=>"tool_calls","function_call"=>"function_call",_=>"unknown"};
                if(finish.GetString()=="length")throw new ModelResponseException("TruncatedModelResponse",stage,profile.ApiModelId+": exhausted "+allowance.TotalTokenLimit+" total generation tokens (answer "+allowance.VisibleTokenAllowance+", reasoning "+allowance.ReasoningTokenAllowance+" of "+(profile.EnableThinking?profile.ReasoningTokenBudget:0)+" requested). Loaded context "+allowance.ContextLength+"; estimated input "+allowance.EstimatedPromptTokens+" tokens. "+(allowance.ContextLimited?"The loaded context reduced this request's allowance. Increase context and reload the selected model. ":"")+(profile.EnableThinking?"The model did not finish within the combined limit; more room may help, but cannot guarantee it exits reasoning.":"Thinking was disabled in this request; check the host's effective reasoning setting if it still generated reasoning."));
                if(finish.GetString()!="stop")throw new ModelResponseException("InvalidResponse",stage,"Unsupported completion finish reason: "+tracedFinish);
                string visible;
                if(ModelRequestPolicy.ResponseModeFor(profile)=="qwen_direct")
                {if(!choice.TryGetProperty("text",out var text)||text.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse",stage,"The direct completion contains no visible text.");visible=text.GetString()??"";}
                else
                {if(!choice.TryGetProperty("message",out var message)||message.ValueKind!=JsonValueKind.Object||!message.TryGetProperty("content",out var content)||content.ValueKind!=JsonValueKind.String)throw new ModelResponseException("InvalidResponse",stage,"The completion contains no visible string content.");visible=content.GetString()??"";}
                if(string.IsNullOrWhiteSpace(visible))throw new ModelResponseException("NoVisibleContent",stage,"The selected backend returned no visible answer. Hidden reasoning is never used as a decision; review the template and generation budget.");
                if(CaptureRejectedSpeechForEvaluation&&EvaluationTrace!=null&&stage=="speech")rejectedVisible=visible[..Math.Min(16000,visible.Length)];
                if(stage=="speech"&&root.TryGetProperty("usage",out var u)&&u.ValueKind==JsonValueKind.Object&&
                    ReportedCount(u,"completion_tokens") is long total&&u.TryGetProperty("completion_tokens_details",out var d)&&
                    d.ValueKind==JsonValueKind.Object&&ReportedCount(d,"reasoning_tokens") is long hidden&&hidden<=total&&
                    total-hidden>allowance.VisibleTokenAllowance)
                    throw new ModelResponseException("VisibleTokenBudget",stage,"The backend reported more non-reasoning output tokens than the selected visible allowance. No reply was delivered.");
                using var parsed=ParseJson(visible,stage);var result=parse(parsed.RootElement);
                // Only validated visible JSON, never reasoning_content or a raw error payload.
                if(EvaluationTrace!=null)tracedVisible=visible;tracedOutcome="validated";return result;
            }
            catch(ModelResponseException error)
            {
                if(httpActive){EndLabHttp(profile.RegistryId);httpActive=false;}tracedOutcome=error.Category;_responseFailures.AddOrUpdate(error.Category,1,(_,count)=>count+1);
                bool retryable=error.Category=="InvalidJson"||(error.Category=="TruncatedModelResponse"&&budget<profile.MaxOutputTokens)||(stage=="speech"&&error.Repairable);
                if(attempt>0||!retryable)throw;
                budget=profile.MaxOutputTokens;await Task.Delay(100,token);
            }
            catch(OperationCanceledException)when(!token.IsCancellationRequested)
            {tracedOutcome="Timeout";if(httpActive)_limits[profile.RegistryId].ObserveFailure("Timeout",profile.RequestTimeoutSeconds);throw new ModelResponseException("Timeout",stage,$"{profile.ApiModelId}: {stage} request exceeded {profile.RequestTimeoutSeconds} seconds. Thinking {(profile.EnableThinking?"on":"off")}; response mode {ModelRequestPolicy.ResponseModeFor(profile)}.");}
            catch(Backends.DirectBindingUnavailableException)
            {tracedOutcome="BindingUnavailable";throw new ModelResponseException("BindingUnavailable",stage,"The direct binding stopped or became uncertain. Finish cleanup and explicitly retry the selected setup.");}
            catch(Exception error)when(error is HttpRequestException or IOException)
            {
                tracedOutcome="ConnectionFailed";
                string cause=error.Message.Contains("refused",StringComparison.OrdinalIgnoreCase)?"Connection refused by the selected backend.":"Connection failed before the complete response was received.";
                throw new ModelResponseException("ConnectionFailed",stage,$"{profile.ApiModelId}: {cause}");
            }
            catch(OperationCanceledException){tracedOutcome="Cancelled";if(httpActive)_limits[profile.RegistryId].ObserveFailure("Cancelled",profile.RequestTimeoutSeconds);throw;}
            catch(Exception){tracedOutcome="Other";throw;}
            finally
            {
                if(httpActive)EndLabHttp(profile.RegistryId);
                BenchmarkFinish(profile.RegistryId,attempt+1,dispatched,tracedOutcome);
                EvaluationTrace?.Invoke(new(requestId,profile.RegistryId,stage,attempt+1,tracedPrompt,tracedSchema,tracedBudget,tracedFinish,tracedUsage.Input,tracedUsage.Output,tracedUsage.Reasoning,tracedUsage.Cached,tracedMs,tracedVisible,tracedOutcome,dispatched,attemptTimer?.Elapsed.TotalMilliseconds,tracedOutcome=="validated"?null:rejectedVisible));
            }
        }
    }
    private static JsonDocument ParseEnvelope(string payload,string stage)
    {
        try{return JsonDocument.Parse(payload);}
        catch(JsonException){throw new ModelResponseException("InvalidEnvelope",stage,"Missing or malformed completion envelope. Generation was not repeated.");}
    }
    private static JsonDocument ParseJson(string content,string stage)
    {try{return JsonDocument.Parse(content);}catch(JsonException){throw new ModelResponseException("InvalidJson",stage,"The visible response was not complete JSON.");}}
    private void RecordUsage(JsonElement root)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("usage",out var usage)||usage.ValueKind!=JsonValueKind.Object)return;
        if(ReportedCount(usage,"prompt_tokens") is {} input){Interlocked.Add(ref _inputTokens,input);Interlocked.Increment(ref _inputUsageResponses);}
        if(ReportedCount(usage,"completion_tokens") is {} output){Interlocked.Add(ref _outputTokens,output);Interlocked.Increment(ref _outputUsageResponses);}
        if(usage.TryGetProperty("completion_tokens_details",out var details)&&details.ValueKind==JsonValueKind.Object&&ReportedCount(details,"reasoning_tokens") is {} reasoning)
        {
            Interlocked.Add(ref _reasoningTokens,reasoning);Interlocked.Increment(ref _reasoningUsageResponses);
            if(ReportedCount(usage,"completion_tokens") is {} completion&&completion>=reasoning){Interlocked.Add(ref _visibleTokens,completion-reasoning);Interlocked.Increment(ref _visibleUsageResponses);}
        }
    }
    private static long? ReportedCount(JsonElement usage,string name)=>usage.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt64(out long count)&&count>=0?count:null;
}
