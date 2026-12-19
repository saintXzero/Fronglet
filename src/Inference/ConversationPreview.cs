using System.Security.Cryptography;
using System.Text;
using Fronglet.Simulation;
namespace Fronglet.Inference;

public sealed record ChatPreviewParticipant(Guid Id,string Name,string Species,string Profile,Personality Personality);
public sealed record ChatPreviewMessage(int Number,ChatPreviewParticipant Speaker,string Text,bool Accepted,string? Error=null,Guid? Recipient=null);
public sealed record ChatPreviewSummary(ChatPreviewParticipant Speaker,string Text,string? Error=null);
public sealed record ChatPreviewResult(int Accepted,int Attempts,bool Mock,long? InputTokens,long? OutputTokens,IReadOnlyList<ChatPreviewSummary>? Summaries=null);
internal sealed class ConversationPreviewRuntime
{
    internal Func<FileStream> Acquire {get;init;}=BackendWorkloadLock.Acquire;
    internal Func<ModelProfile[],IProgress<ModelLoadProgress>?,CancellationToken,Task> Prepare {get;init;}=async(p,progress,t)=>{await LocalModelSetup.EnsureLoadedAsync(p,t,progress).ConfigureAwait(false);};
    internal Func<ModelProfile[],IInferenceProvider> Provider {get;init;}=p=>new LocalInferenceProvider(p);
    internal Func<CancellationToken,Task> Release {get;init;}=async t=>{await LocalModelSetup.ReleaseOwnedAsync(t).ConfigureAwait(false);};
    internal TimeSpan DrainTimeout {get;init;}=TimeSpan.FromSeconds(10);
}

/// <summary>Text-only independent speaker contexts. No SimulationWorld, Frong, save or scene is created.</summary>
public sealed class ConversationPreviewSession
{
    private readonly ConversationPreviewRuntime _runtime;
    private readonly SemaphoreSlim _cleanupGate=new(1,1);
    private FileStream? _lease;private CognitionScheduler? _scheduler;private bool _prepared,_running,_cleanupFailed;private ModelProfile[]? _loadedProfiles;
    public bool ModelsLoaded=>_prepared&&!_cleanupFailed;
    public bool NeedsCleanup=>_cleanupFailed;
    public static bool SameModels(ModelProfile[] a,ModelProfile[] b)=>a.Select(p=>(p.RegistryId,p.ApiModelId,p.Endpoint,p.ContextLength,p.RequestedBackendParallel)).SequenceEqual(b.Select(p=>(p.RegistryId,p.ApiModelId,p.Endpoint,p.ContextLength,p.RequestedBackendParallel)));
    public bool MatchesModels(ModelProfile[] profiles)=>_loadedProfiles!=null&&SameModels(_loadedProfiles,profiles);
    public async Task LoadAsync(ModelProfile[] profiles,IProgress<ModelLoadProgress>? progress,CancellationToken token)
    {
        if(_running||_cleanupFailed)throw new InvalidOperationException("Finish the current operation or retry cleanup first.");
        profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);_running=true;
        try{await PrepareAsync(profiles,progress,token).ConfigureAwait(false);if(_runtime.Provider(profiles) is LocalInferenceProvider local)await local.ValidateAsync(token).ConfigureAwait(false);}
        catch{await CleanupAsync().ConfigureAwait(false);throw;}
        finally{_running=false;}
    }
    private async Task PrepareAsync(ModelProfile[] profiles,IProgress<ModelLoadProgress>? progress,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();if(ModelsLoaded&&MatchesModels(profiles))return;
        if(CleanupPending)await CleanupAsync().ConfigureAwait(false);
        _lease=_runtime.Acquire();_prepared=true;
        // Stopping the preview must not abandon an in-flight load before its ownership
        // receipt arrives. Keep the independent deadline, then honor Stop before any
        // provider inspection or chat request and clean up under the same lease.
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        await _runtime.Prepare(profiles,progress,deadline.Token).ConfigureAwait(false);_loadedProfiles=profiles.ToArray();token.ThrowIfCancellationRequested();
    }
    public bool CleanupPending=>_lease!=null||_scheduler!=null||_prepared;
    public ConversationPreviewSession():this(new ConversationPreviewRuntime()){}
    internal ConversationPreviewSession(ConversationPreviewRuntime runtime)=>_runtime=runtime;
    public static int MaximumParticipants(WorldSettings settings,ModelProfile[] profiles)=>Math.Min(16,Math.Min(settings.Minds.ActiveTalkers,profiles.Sum(p=>p.MaxFrongs)));
    public static ChatPreviewParticipant[] Participants(WorldSettings settings,ModelProfile[] profiles,int count)
    {
        profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);settings.Validate();
        if(count<2||count>MaximumParticipants(settings,profiles))throw new InvalidDataException("Choose 2–16 participants within the selected type caps and conversation participant limit.");
        var result=new List<ChatPreviewParticipant>();int[] used=[0,0];
        for(int i=0;i<count;i++)
        {
            int type=i%2;if(used[type]>=profiles[type].MaxFrongs)type=1-type;
            var profile=profiles[type];string species=profile.RegistryId=="ground-default"?"ground":"sun";
            var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"fronglet-chat-preview:{settings.Seed}:{i}")).AsSpan(0,16));
            result.Add(new(id,(species=="ground"?"Ground ":"Sun ")+(++used[type]),species,profile.RegistryId,Personality.FromIdentity(id,settings.Seed,settings.DefaultsForType(species).Personality)));
        }
        return result.ToArray();
    }
    private static string Traits(Personality p)
    {
        var words=new List<string>();foreach(var item in new[]{(p.Greed,"possessive"),(p.Generosity,"generous"),(p.Empathy,"empathetic"),(p.Trust,"trusting"),(p.Ambition,"ambitious"),(p.Curiosity,"curious"),(p.Sociability,"sociable"),(p.Fearfulness,"easily frightened")})if(item.Item1>=.65f)words.Add(item.Item2);
        if(p.Sociability<.35f)words.Add("reserved");if(p.Trust<.35f)words.Add("cautious with strangers");return string.Join(", ",words);
    }
    public async Task<ChatPreviewResult> RunAsync(WorldSettings settings,ModelProfile[] profiles,int participants,int messages,Func<ChatPreviewMessage,CancellationToken,Task> display,IProgress<ModelLoadProgress>? progress,CancellationToken token,bool keepLoaded=false)
    {
        if(_running||_cleanupFailed)throw new InvalidOperationException("Finish the current preview cleanup first.");
        profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);var speakers=Participants(settings,profiles,participants);
        if(messages is <1 or >40)throw new ArgumentOutOfRangeException(nameof(messages));
        _running=true;LocalInferenceProvider? local=null;int accepted=0,attempts=0;bool complete=false;
        try
        {
            token.ThrowIfCancellationRequested();bool mock=settings.Mode=="mock";if(mock&&CleanupPending)await CleanupAsync().ConfigureAwait(false);
            if(!mock)
            {
                await PrepareAsync(profiles,progress,token).ConfigureAwait(false);
            }
            IInferenceProvider provider=mock?new MockInferenceProvider():_runtime.Provider(profiles);local=provider as LocalInferenceProvider;
            if(local!=null)await local.ValidateAsync(token).ConfigureAwait(false);
            _scheduler=new(provider,settings.Minds.InferencePermits,2,profiles.Max(p=>p.RequestTimeoutSeconds)*4+10);
            var acceptedChat=new List<ConversationLine>();var history=new List<(ChatPreviewParticipant Who,string Text)>();var lastTurn=speakers.ToDictionary(p=>p.Id,_=>-1);Guid session=Guid.NewGuid();int current=0,failures=0;
            for(int turn=0;turn<messages;turn++)
            {
                token.ThrowIfCancellationRequested();var actor=speakers[current];var latest=history.LastOrDefault(l=>l.Who.Id!=actor.Id);
                var other=latest.Who??speakers[(current+1)%speakers.Length];
                var profile=profiles.Single(p=>p.RegistryId==actor.Profile);var needs=settings.DefaultsForType(actor.Species);
                int historyBudget=Math.Max(400,(profile.ContextLength-profile.MaxOutputTokens-(profile.EnableThinking?profile.ReasoningTokenBudget:0)-800)*2);
                var recent=new List<(ChatPreviewParticipant Who,string Text)>();int used=0;
                foreach(var line in history.AsEnumerable().Reverse().Take(6)){if(recent.Count>0&&used+line.Text.Length>historyBudget)break;recent.Insert(0,line);used+=line.Text.Length+line.Who.Name.Length+4;}
                var turnState=SimulationWorld.BuildPreviewTurnState(session,actor.Id,other.Id,acceptedChat);
                var context=new DecisionContext(actor.Id,Guid.NewGuid(),0,needs.Hunger,needs.Energy,default,null,default,
                    Nearby:new(other.Id,other.Name,other.Species),ModelProfile:actor.Profile,Name:actor.Name,Species:actor.Species,ConversationMode:true,
                    ConversationMessage:history.Count==0?null:string.Join(" | ",recent.Select(l=>l.Who.Name+": "+l.Text)),
                    ConversationSessionId:session,GroupMembers:speakers.Select(p=>new PerceivedFrong(p.Id,p.Name,p.Species)).ToArray(),
                    RecentOwnSpeech:string.Join(" | ",history.Where(l=>l.Who.Id==actor.Id).TakeLast(3).Select(l=>l.Text)),
                    PlanSocialTurn:settings.Minds.Planning=="social"&&lastTurn[actor.Id]<0,PlanningKey:session+":"+actor.Id,
                    CanLeaveConversation:turn>=speakers.Length||needs.Hunger>80||needs.Energy<20,
                    SocialIntent:new(latest.Who==null?"Ask about one of their interests, feelings or plans.":"Answer or react to the latest message before asking a related follow-up.",latest.Who==null?"":latest.Who.Name+": "+latest.Text,Traits(actor.Personality),"","",needs.Hunger>70?"You are hungry.":needs.Energy<25?"You are tired.":""),PreviewMode:true,TurnState:turnState,SpeechPacket:TypedSpeechPacket.ProjectPreview(actor.Id,acceptedChat,turnState,id=>speakers.FirstOrDefault(p=>p.Id==id)?.Name,recent.Count),SpeechCharacterLimit:Math.Clamp(Math.Min(profile.MaxOutputTokens,SpeechLimits.OutputTokens)*8,100,SpeechLimits.OutputTokens*8));
                progress?.Report(new("Conversation",profiles.First(p=>p.RegistryId==actor.Profile).ApiModelId,actor.Name+" is preparing a reply…"));
                if(!_scheduler.TryEnqueue(context))throw new InvalidOperationException("Preview admission is unavailable.");
                DecisionResult? result;while(!_scheduler.TryTake(out result))await Task.Delay(20,token).ConfigureAwait(false);
                if(result==null)throw new IOException("No preview response returned.");attempts++;
                string text=result.Decision.Message??"";string? error=result.ErrorDetail??result.Error;
                if(error==null&&result.Decision.Action=="speak"&&history.Any(l=>l.Who.Id==actor.Id&&SimulationWorld.IsSpeechEcho(text,l.Text)))error="Repeated an earlier reply.";
                bool ok=error==null;await display(new(attempts,actor,text,ok,error,result.Decision.RecipientId),token).ConfigureAwait(false);
                if(!ok){if(++failures>=2)break;continue;}
                failures=0;accepted++;lastTurn[actor.Id]=turn;
                if(result.Decision.Action=="leave")break;
                history.Add((actor,text));acceptedChat.Add(new(actor.Id,text,turn,result.Decision.RecipientId,Guid.NewGuid(),speakers.Select(p=>p.Id).ToList(),"delivered"));
                var waiting=speakers.Where(p=>p.Id!=actor.Id).OrderBy(p=>lastTurn[p.Id]).ToArray();
                var next=turn-lastTurn[waiting[0].Id]>=speakers.Length*2?waiting[0]:speakers.FirstOrDefault(p=>p.Id==result.Decision.RecipientId&&p.Id!=actor.Id)??waiting[0];
                current=Array.IndexOf(speakers,next);
            }
            var summaries=new List<ChatPreviewSummary>();
            if(history.Count>0)foreach(var speaker in speakers)
            {
                token.ThrowIfCancellationRequested();var profile=profiles.Single(p=>p.RegistryId==speaker.Profile);
                int characters=Math.Max(400,(profile.ContextLength-profile.MaxOutputTokens-(profile.EnableThinking?profile.ReasoningTokenBudget:0)-700)*2);
                var lines=new List<string>();int size=0;foreach(var line in history.AsEnumerable().Reverse()){string text=(line.Who.Id==speaker.Id?"Me":line.Who.Name)+": "+line.Text;if(size+text.Length>characters)break;lines.Insert(0,text);size+=text.Length+1;}
                var c=new DecisionContext(speaker.Id,Guid.NewGuid(),0,0,100,default,null,default,ModelProfile:speaker.Profile,Name:speaker.Name,ReviewContext:"Delivered transcript (earlier turns may be omitted):\n"+string.Join("\n",lines),ReviewGoals:["remember"],SummaryMode:true);
                progress?.Report(new("Summary",profile.ApiModelId,speaker.Name+" is remembering the conversation…"));
                if(!_scheduler.TryEnqueue(c))throw new InvalidOperationException("Summary admission unavailable.");
                DecisionResult? result;while(!_scheduler.TryTake(out result))await Task.Delay(20,token).ConfigureAwait(false);
                summaries.Add(new(speaker,result?.Decision.ReflectionSummary??"",result?.ErrorDetail??result?.Error));
            }
            complete=true;return new(accepted,attempts,mock,local?.InputTokens,local?.TotalOutputTokens,summaries);
        }
        finally{try{if(_scheduler!=null){await _scheduler.DrainAsync(_runtime.DrainTimeout).ConfigureAwait(false);_scheduler=null;}if(!keepLoaded||!complete||token.IsCancellationRequested)await CleanupAsync().ConfigureAwait(false);}catch{_cleanupFailed=true;throw;}finally{_running=false;}}
    }
    public async Task CleanupAsync()
    {
        await _cleanupGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if(_scheduler!=null){await _scheduler.DrainAsync(_runtime.DrainTimeout).ConfigureAwait(false);_scheduler=null;}
            if(_prepared){using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(45));await _runtime.Release(deadline.Token).ConfigureAwait(false);_prepared=false;}
            _lease?.Dispose();_lease=null;_loadedProfiles=null;_cleanupFailed=false;
        }
        catch{_cleanupFailed=true;throw;}
        finally{_cleanupGate.Release();}
    }
}
