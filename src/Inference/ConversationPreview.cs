using System.Security.Cryptography;
using System.Text;
using Fronglet.Simulation;
namespace Fronglet.Inference;

public sealed record ChatPreviewParticipant(Guid Id,string Name,string Species,string Profile,Personality Personality);
public sealed record ChatPreviewMessage(int Number,ChatPreviewParticipant Speaker,string Text,bool Accepted,string? Error=null,Guid? Recipient=null);
public sealed record ChatPreviewResult(int Accepted,int Attempts,bool Mock,long? InputTokens,long? OutputTokens);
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
    private FileStream? _lease;private CognitionScheduler? _scheduler;private bool _prepared,_running;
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
            result.Add(new(id,(species=="ground"?"Ground ":"Sun ")+(++used[type]),species,profile.RegistryId,Personality.FromIdentity(id,settings.Seed,settings.PersonalityDefaults)));
        }
        return result.ToArray();
    }
    private static string Traits(Personality p)
    {
        var words=new List<string>();foreach(var item in new[]{(p.Greed,"possessive"),(p.Generosity,"generous"),(p.Empathy,"empathetic"),(p.Trust,"trusting"),(p.Ambition,"ambitious"),(p.Curiosity,"curious"),(p.Sociability,"sociable"),(p.Fearfulness,"easily frightened")})if(item.Item1>=.65f)words.Add(item.Item2);
        if(p.Sociability<.35f)words.Add("reserved");if(p.Trust<.35f)words.Add("cautious with strangers");return string.Join(", ",words);
    }
    public async Task<ChatPreviewResult> RunAsync(WorldSettings settings,ModelProfile[] profiles,int participants,int messages,Func<ChatPreviewMessage,CancellationToken,Task> display,IProgress<ModelLoadProgress>? progress,CancellationToken token)
    {
        if(_running||CleanupPending)throw new InvalidOperationException("Finish the current preview cleanup first.");
        profiles=ModelConfigurationStore.NormalizeAndValidate(profiles);var speakers=Participants(settings,profiles,participants);
        if(messages is <1 or >40)throw new ArgumentOutOfRangeException(nameof(messages));
        _running=true;LocalInferenceProvider? local=null;int accepted=0,attempts=0;
        try
        {
            token.ThrowIfCancellationRequested();bool mock=settings.Mode=="mock";
            if(!mock)
            {
                _lease=_runtime.Acquire();_prepared=true;
                // Let an admitted model load obtain its ownership receipt before
                // honoring Stop. Aborting the CLI mid-load can leave an ambiguous
                // instance that cannot safely be claimed or unloaded.
                using var prepareDeadline=new CancellationTokenSource(TimeSpan.FromMinutes(3));
                await _runtime.Prepare(profiles,progress,prepareDeadline.Token).ConfigureAwait(false);token.ThrowIfCancellationRequested();
            }
            IInferenceProvider provider=mock?new MockInferenceProvider():_runtime.Provider(profiles);local=provider as LocalInferenceProvider;
            if(local!=null)await local.ValidateAsync(token).ConfigureAwait(false);
            _scheduler=new(provider,settings.Minds.InferencePermits,2,profiles.Max(p=>p.RequestTimeoutSeconds)*4+10);
            var history=new List<(ChatPreviewParticipant Who,string Text)>();var lastTurn=speakers.ToDictionary(p=>p.Id,_=>-1);Guid session=Guid.NewGuid();int current=0,failures=0;
            for(int turn=0;turn<messages;turn++)
            {
                token.ThrowIfCancellationRequested();var actor=speakers[current];var latest=history.LastOrDefault(l=>l.Who.Id!=actor.Id);
                var other=latest.Who??speakers[(current+1)%speakers.Length];
                var context=new DecisionContext(actor.Id,Guid.NewGuid(),0,settings.StartingHunger,settings.StartingEnergy,default,null,default,
                    Nearby:new(other.Id,other.Name,other.Species),ModelProfile:actor.Profile,Name:actor.Name,Species:actor.Species,ConversationMode:true,
                    ConversationMessage:history.Count==0?null:string.Join(" | ",history.TakeLast(6).Select(l=>l.Who.Name+": "+l.Text)),
                    ConversationSessionId:session,GroupMembers:speakers.Select(p=>new PerceivedFrong(p.Id,p.Name,p.Species)).ToArray(),
                    RecentOwnSpeech:string.Join(" | ",history.Where(l=>l.Who.Id==actor.Id).TakeLast(3).Select(l=>l.Text)),
                    PlanSocialTurn:settings.Minds.Planning=="social"&&lastTurn[actor.Id]<0,PlanningKey:session+":"+actor.Id,
                    CanLeaveConversation:turn>=speakers.Length||settings.StartingHunger>80||settings.StartingEnergy<20,
                    SocialIntent:new(latest.Who==null?"Ask about one of their interests, feelings or plans.":"Answer or react to the latest message before asking a related follow-up.",latest.Who==null?"":latest.Who.Name+": "+latest.Text,Traits(actor.Personality),"","",settings.StartingHunger>70?"You are hungry.":settings.StartingEnergy<25?"You are tired.":""));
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
                history.Add((actor,text));
                var waiting=speakers.Where(p=>p.Id!=actor.Id).OrderBy(p=>lastTurn[p.Id]).ToArray();
                var next=turn-lastTurn[waiting[0].Id]>=speakers.Length*2?waiting[0]:speakers.FirstOrDefault(p=>p.Id==result.Decision.RecipientId&&p.Id!=actor.Id)??waiting[0];
                current=Array.IndexOf(speakers,next);
            }
            return new(accepted,attempts,mock,local?.InputTokens,local?.TotalOutputTokens);
        }
        finally{try{await CleanupAsync().ConfigureAwait(false);}finally{_running=false;}}
    }
    public async Task CleanupAsync()
    {
        await _cleanupGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if(_scheduler!=null){await _scheduler.DrainAsync(_runtime.DrainTimeout).ConfigureAwait(false);_scheduler=null;}
            if(_prepared){using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(45));await _runtime.Release(deadline.Token).ConfigureAwait(false);_prepared=false;}
            _lease?.Dispose();_lease=null;
        }
        finally{_cleanupGate.Release();}
    }
}
