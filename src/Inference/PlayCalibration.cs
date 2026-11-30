using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Fronglet.Simulation;
namespace Fronglet.Inference;

public sealed record PcObservation(string Cpu,int LogicalProcessors,long? PhysicalRamMiB,long? AvailableRamMiB,string Environment);
public sealed record CalibrationProgress(string Stage,int Completed,int Planned,int Active);
public sealed record CalibrationTurn(Guid ActorId,Guid ConversationId,string RegistryId,int Round,bool Success,double QueueMs,double DecisionMs,string? Speech,string? Error);
public sealed record CalibrationTrial(string Preset,int Participants,int PermitLimit,int PeakConcurrent,int PeakConversations,double Seconds,CalibrationTurn[] Turns,long? InputTokens,long? OutputTokens,long? ReasoningTokens,long PlanRequests,string[] Warnings,int PeakPermits=0)
{
    public bool Passed=>Turns.Length==Participants&&Turns.All(t=>t.Success);
    public double? P95Ms=>Turns.Length==0?null:Turns.OrderBy(t=>t.DecisionMs).ElementAt(Math.Min(Turns.Length-1,(int)Math.Ceiling(Turns.Length*.95)-1)).DecisionMs;
}
public sealed record PlayPreset(string Name,string Description,bool Verified,string Status,CognitionTuning Minds,ModelProfile[] Profiles,CalibrationTrial[] Trials);
public sealed record NativeThinkingProbe(string RegistryId,bool Completed,bool ReasoningObserved,double Seconds,string Status);
public sealed record PlayCalibrationReport(DateTimeOffset StartedUtc,int TargetPopulation,PcObservation Pc,BackendModelObservation[] Backend,GpuSample[] GpuSamples,NativeThinkingProbe[] NativeThinking,PlayPreset[] Presets,bool Canceled,string Interpretation,CalibrationTrial[]? PermitSweep=null,int ResponsivePermits=0);

public static class PlayCalibration
{
    internal static ModelProfile[] WithCacheGuard(ModelProfile[] profiles,BackendModelObservation[] backend)=>profiles.Select(p=>
        LocalModelSetup.UsesManagedEndpoint(p.Endpoint)&&backend.FirstOrDefault(b=>b.RegistryId==p.RegistryId)?.ContextLength is <=4096
        ?p with{BackendParallelPredictions=p.RequestedBackendParallel,ConcurrencyLimit=1}:p).ToArray();
    public static string Fingerprint(ModelProfile[] profiles)=>string.Join("|",profiles.OrderBy(p=>p.RegistryId).Select(p=>$"{p.RegistryId}:{p.Endpoint}:{p.ApiModelId}:{p.ContextLength}:{p.RequestedBackendParallel}:{p.ResponseMode}:{p.SystemPrompt}:{p.SocialPrompt}"));
    public static async Task<PlayCalibrationReport> RunAsync(ModelProfile[] source,int population=40,bool probeThinking=true,IProgress<CalibrationProgress>? progress=null,CancellationToken token=default)
    {
        var profiles=ModelConfigurationStore.NormalizeAndValidate(source);if(population is <2 or >200||population%2!=0)throw new ArgumentOutOfRangeException(nameof(population),"Use an even paired-test target between 2 and 200.");
        var pc=ObservePc();var backend=await CommunicationBenchmark.ObserveBackendAsync(profiles,token);
        if(backend.Any(b=>LocalModelSetup.UsesManagedEndpoint(b.Endpoint)&&b.ContextLength==null))throw new InvalidOperationException("Load both selected exact models in Bionic before calibration. The test does not change model load settings.");
        var guarded=WithCacheGuard(profiles,backend);
        var gpu=new ConcurrentBag<GpuSample>();var gpuErrors=new ConcurrentBag<string>();var timer=Stopwatch.StartNew();using var samplesStop=CancellationTokenSource.CreateLinkedTokenSource(token);var sampleTask=CommunicationBenchmark.SampleGpuAsync(timer,gpu,gpuErrors,samplesStop.Token);
        var thinking=new List<NativeThinkingProbe>();var presets=new List<PlayPreset>();var sweep=new List<CalibrationTrial>();bool canceled=false;int responsive=0;
        try
        {
            // A calibration applies no settings and never reconfigures a loaded model.
            var ready=new LocalInferenceProvider(profiles);await ready.ValidateAsync(token);
            if(probeThinking)foreach(var p in profiles)
            {
                token.ThrowIfCancellationRequested();progress?.Report(new("Native thinking probe · "+p.ApiModelId,0,1,1));
                var native=profiles.Select(q=>q.RegistryId==p.RegistryId?q with{EnableThinking=true,ReasoningTokenBudget=512,MaxOutputTokens=64,RequestTimeoutSeconds=Math.Min(15,q.RequestTimeoutSeconds),ResponseMode=q.ResponseMode=="qwen_direct"?"prompt_json":q.ResponseMode}:q).ToArray();
                var provider=new LocalInferenceProvider(native);await provider.RefreshLoadedContextsAsync(token);var watch=Stopwatch.StartNew();bool success=false;string status;
                try{using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(20));var context=Fixture(p.RegistryId,Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),"normal",0);await provider.DecideAsync(context,deadline.Token);success=true;status=provider.ReasoningTokens>0?"Short native-reasoning probe completed; not a sustained guarantee.":"Reply completed, but native reasoning was not observed/reported.";}
                catch(Exception e)when(e is ModelResponseException or OperationCanceledException or HttpRequestException){token.ThrowIfCancellationRequested();status=e.Message;}
                thinking.Add(new(p.RegistryId,success,provider.ReasoningTokens>0,watch.Elapsed.TotalSeconds,status));
            }
            var sweepProfiles=guarded.Select(p=>p with{EnableThinking=false,MaxOutputTokens=96}).ToArray();double? baseline=null;
            foreach(int permits in new[]{1,2,4,6,8,12})
            {
                token.ThrowIfCancellationRequested();var probe=await RunPermitProbeAsync(sweepProfiles,Math.Min(population,Math.Max(8,permits*2)),permits,progress,token);sweep.Add(probe);baseline??=probe.P95Ms;
                bool memoryTight=gpu.Any(g=>g.TotalMemoryMiB>0&&g.UsedMemoryMiB/g.TotalMemoryMiB>.9);
                if(!probe.Passed||memoryTight||baseline>0&&probe.P95Ms>baseline*2.5)break;
                if(probe.PeakPermits>=permits)responsive=permits;
            }
            foreach(string name in new[]{"fast","normal","slow"})
            {
                token.ThrowIfCancellationRequested();int concurrent=name=="fast"?6:name=="normal"?4:2;int talkers=name=="slow"?10:12;
                concurrent=Math.Min(concurrent,Math.Max(2,responsive));
                if(gpu.Any(g=>g.UsedMemoryMiB.HasValue&&g.TotalMemoryMiB>0&&g.UsedMemoryMiB/g.TotalMemoryMiB>.88))concurrent=Math.Min(concurrent,2);
                concurrent=Math.Min(concurrent,Math.Max(1,guarded.Sum(p=>p.ConcurrencyLimit)));
                var minds=new CognitionTuning{Preset=name,ActiveTalkers=talkers,InferencePermits=concurrent,RetrievedMemories=name=="slow"?8:name=="normal"?5:2,MemoryCharacters=name=="slow"?2000:name=="normal"?1400:700,RoutineInterval=name=="slow"?4:name=="normal"?6:10,Planning=name=="slow"?"social":name=="normal"?"important":"off",MeditationInterval=name=="slow"?90:name=="normal"?150:240,MeditationCharacters=name=="slow"?3000:name=="normal"?2200:1600};
                var selected=guarded.Select(p=>p with{EnableThinking=name=="slow"&&thinking.Any(t=>t.RegistryId==p.RegistryId&&t.Completed&&t.ReasoningObserved),ReasoningTokenBudget=name=="slow"?512:0,MaxOutputTokens=name=="slow"?128:name=="normal"?96:64,ConcurrencyLimit=Math.Min(p.ConcurrencyLimit,concurrent)}).ToArray();
                // Start small, then measure the actual queued target rather than extrapolating.
                var trials=new List<CalibrationTrial>();var small=await RunTrialAsync(name,selected,minds,Math.Min(4,population),progress,token);trials.Add(small);
                if(small.Passed&&population>small.Participants)trials.Add(await RunTrialAsync(name,selected,minds,population,progress,token));
                bool nativeFallback=false;
                if(trials.Any(t=>!t.Passed)&&selected.Any(p=>p.EnableThinking))
                {
                    nativeFallback=true;selected=selected.Select(p=>p with{EnableThinking=false}).ToArray();
                    var fallback=await RunTrialAsync(name,selected,minds,Math.Min(4,population),progress,token);trials.Add(fallback);
                    if(fallback.Passed&&population>fallback.Participants)trials.Add(await RunTrialAsync(name,selected,minds,population,progress,token));
                }
                bool verified=trials.Last().Passed&&trials.Last().Participants==population;
                string status=verified?$"Validated queued {population}-Frong sample; p95 decision {trials.Last().P95Ms:0} ms.":"Not recommended: one or more sampled replies failed. Review the saved report.";
                if(name=="slow"&&!selected.Any(p=>p.EnableThinking))status+=" Native thinking was not verified; deeper retrieved memory and one cached short planning step are used.";
                if(nativeFallback)status+=" Native reasoning failed a workload sample; failed trials are retained and the recommended profiles explicitly disable it.";
                if(guarded.Where((p,i)=>p.ConcurrencyLimit<profiles[i].ConcurrencyLimit).Any())status+=" Small-context local models use one client request per model at a time to avoid observed host KV-cache exhaustion. Loaded backend settings are unchanged.";
                presets.Add(new(name,name=="slow"?"Deep memory · extra planning · fewer concurrent decisions":name=="normal"?"Balanced memory · planning for salient events":"Small memory · fewer routine decisions · no extra planning",verified,status,minds,selected,trials.ToArray()));
            }
        }
        catch(OperationCanceledException)when(token.IsCancellationRequested){canceled=true;}
        finally{samplesStop.Cancel();await sampleTask;}
        return new(DateTimeOffset.UtcNow-timer.Elapsed,population,pc,backend,gpu.OrderBy(g=>g.ElapsedSeconds).ToArray(),thinking.ToArray(),presets.ToArray(),canceled,"Isolated queued gameplay calibration using exact configured model IDs. Permit probes mix ordinary decisions and two-permit self reviews; pairs speak serially in preset trials. Decision time includes backend/client-model waiting and extra planning calls; queue wait is measured separately. GPU telemetry is local device-wide, not proof of backend prediction slots or remote model placement. Short samples do not establish semantic quality, stable FPS or sustained capacity. Presets apply only when selected.",sweep.ToArray(),responsive);
    }
    internal static async Task<CalibrationTrial> RunTrialAsync(string name,ModelProfile[] profiles,CognitionTuning minds,int population,IProgress<CalibrationProgress>? progress,CancellationToken token,LocalInferenceProvider? supplied=null)
    {
        var provider=supplied??new LocalInferenceProvider(profiles);await provider.RefreshLoadedContextsAsync(token);
        var rows=new ConcurrentBag<CalibrationTurn>();using var requests=new SemaphoreSlim(minds.InferencePermits);using var conversations=new SemaphoreSlim(Math.Max(1,minds.ActiveTalkers/2));
        int active=0,peak=0,groups=0,peakGroups=0,complete=0;var timer=Stopwatch.StartNew();
        void Max(ref int location,int value){int previous;do{previous=Volatile.Read(ref location);if(previous>=value)return;}while(Interlocked.CompareExchange(ref location,value,previous)!=previous);}
        var ordered=profiles.OrderBy(p=>p.RegistryId).ToArray();
        var pairs=Enumerable.Range(0,(population+1)/2).Select(async index=>
        {
            await conversations.WaitAsync(token);int now=Interlocked.Increment(ref groups);Max(ref peakGroups,now);
            try
            {
                Guid a=Guid.NewGuid(),b=Guid.NewGuid(),session=Guid.NewGuid();string heard="What do you remember about my interests?";
                for(int round=0;round<2&&index*2+round<population;round++)
                {
                    var p=ordered[(index*2+round)%ordered.Length];Guid actor=round==0?a:b,peer=round==0?b:a;var context=Fixture(p.RegistryId,actor,peer,session,name,round,minds) with{ConversationMessage="Friend: "+heard,PlanSocialTurn=minds.Planning=="social",PlanningKey=actor+":"+session};
                    var queue=Stopwatch.StartNew();using var model=await ReserveModelAsync(provider,context,token);await requests.WaitAsync(token);double queueMs=queue.Elapsed.TotalMilliseconds;var watch=Stopwatch.StartNew();bool success=false;string? speech=null,error=null;
                    try
                    {
                        int count=Interlocked.Increment(ref active);Max(ref peak,count);
                        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(p.RequestTimeoutSeconds*6+15));
                        var decision=await provider.DecideReservedAsync(context,deadline.Token);speech=decision.Message;success=decision.Action=="speak"&&speech is{Length:>0 and <=100};if(!success)error="Probe did not produce a conversational reply.";
                    }
                    catch(Exception e)when(e is ModelResponseException or OperationCanceledException or HttpRequestException){token.ThrowIfCancellationRequested();error=e.Message;}
                    finally{Interlocked.Decrement(ref active);requests.Release();}
                    rows.Add(new(actor,session,p.RegistryId,round,success,queueMs,watch.Elapsed.TotalMilliseconds,speech,error));Interlocked.Increment(ref complete);progress?.Report(new(name+" · queued "+population+" Frongs",complete,population,active));
                    if(!success)break;heard=speech!;
                }
            }
            finally{Interlocked.Decrement(ref groups);conversations.Release();}
        }).ToArray();
        await Task.WhenAll(pairs);return new(name,population,minds.InferencePermits,peak,peakGroups,timer.Elapsed.TotalSeconds,rows.OrderBy(r=>r.ConversationId).ThenBy(r=>r.Round).ToArray(),provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,provider.SocialPlanRequests,provider.WarningReasons.Select(p=>p.Key+": "+p.Value).ToArray(),peak);
    }
    internal static async Task<CalibrationTrial> RunPermitProbeAsync(ModelProfile[] profiles,int population,int limit,IProgress<CalibrationProgress>? progress,CancellationToken token,LocalInferenceProvider? supplied=null)
    {
        var provider=supplied??new LocalInferenceProvider(profiles);await provider.RefreshLoadedContextsAsync(token);using var permits=new InferencePermits(limit);var timer=Stopwatch.StartNew();var rows=new ConcurrentBag<CalibrationTurn>();int active=0,peak=0,peakPermits=0,complete=0;
        void Max(ref int location,int value){int previous;do{previous=Volatile.Read(ref location);if(previous>=value)return;}while(Interlocked.CompareExchange(ref location,value,previous)!=previous);}
        await Task.WhenAll(Enumerable.Range(0,population).Select(async index=>
        {
            var profile=profiles[index%profiles.Length];Guid id=Guid.NewGuid();bool meditation=limit>=2&&index%8==0;var c=Fixture(profile.RegistryId,id,Guid.NewGuid(),Guid.NewGuid(),"normal",0) with{ConversationMode=false,Nearby=null,SocialOpportunity=false,MeditationMode=meditation,ReviewGoals=["explore","wait"],ReviewContext="Own state: health 95; hunger 20; energy 85; curiosity .6; fear .1. My last event was hearing a friend say they enjoy fishing. This is their statement, not proof about the world. I want to choose between exploring and waiting.\n"+Fixture(profile.RegistryId,id,Guid.NewGuid(),Guid.NewGuid(),"slow",0).SocialMemory};
            var queue=Stopwatch.StartNew();using var model=await ReserveModelAsync(provider,c,token);using var lease=await permits.AcquireAsync(meditation?2:1,token);double queued=queue.Elapsed.TotalMilliseconds;int n=Interlocked.Increment(ref active);Max(ref peak,n);Max(ref peakPermits,permits.InUse);var watch=Stopwatch.StartNew();bool success=false;string? speech=null,error=null;
            try{using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(profile.RequestTimeoutSeconds*6+15));var d=await provider.DecideReservedAsync(c,deadline.Token);success=meditation?d.Action=="reflect"&&d.ReflectionSummary is{Length:>0}:d.Action is "explore" or "wait" or "sleep";speech=meditation?d.ReflectionSummary:d.Intent;if(!success)error="Unsupported probe decision.";}
            catch(Exception e)when(e is ModelResponseException or OperationCanceledException or HttpRequestException){token.ThrowIfCancellationRequested();error=e.Message;}
            finally{Interlocked.Decrement(ref active);}
            rows.Add(new(id,Guid.Empty,profile.RegistryId,meditation?2:0,success,queued,watch.Elapsed.TotalMilliseconds,speech,error));int done=Interlocked.Increment(ref complete);progress?.Report(new($"Testing {limit} inference permits",done,population,permits.InUse));
        }));
        return new("permit probe",population,limit,peak,0,timer.Elapsed.TotalSeconds,rows.ToArray(),provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,provider.SocialPlanRequests,[],peakPermits);
    }
    private static async Task<IDisposable> ReserveModelAsync(LocalInferenceProvider provider,DecisionContext context,CancellationToken token)
    {
        while(true){token.ThrowIfCancellationRequested();if(provider.TryReserveModel(context) is {} lease)return lease;await Task.Delay(10,token);}
    }
    internal static DecisionContext Fixture(string registry,Guid self,Guid peer,Guid session,string preset,int round,CognitionTuning? minds=null)
    {
        string[] notes=["I heard Friend say: I prefer fishing to chopping trees.","My memory: Friend helped me find food yesterday.","I heard Friend say: I want to make a fishing rod.","My memory: I previously asked about fishing.","I heard Friend say: I want to work with others at the workshop.","My memory: Friend shared berries with me after a long walk.","I heard Friend say: I am curious about cooking fish.","My memory: Friend asked me to come along to the shore."];
        int count=minds?.RetrievedMemories??(preset=="fast"?2:preset=="slow"?8:5);int limit=minds?.MemoryCharacters??1400;
        var memories=new List<RetrievedMemory>();int length=0;foreach(string text in notes.Take(count)){if(length+text.Length>limit)break;memories.Add(new("m"+memories.Count,peer,text,8-memories.Count));length+=text.Length;}
        string dossier="About Friend: affinity 68/100; trust 60/100. Last seen alive.\n"+string.Join("\n",memories.Select(m=>m.Key+": "+m.Text));
        return new(self,Guid.NewGuid(),0,20,85,default,null,default,new(peer,"Friend","ground"),true,"We have talked before.",registry,"Probe Frong",registry=="ground-default"?"ground":"sun",true,"Friend: What do you remember about my interests?",Awareness:"No immediate danger is known.",ConversationSessionId:session,SocialMemory:dossier,RecentOwnSpeech:"Hello, what have you found here?",SocialNovelty:"Do not repeat the greeting. Follow up on a remembered plan.",Evidence:memories.ToArray(),CanLeaveConversation:false);
    }
    public static PcObservation ObservePc()
    {
        string cpu="Unknown";long? ram=null,available=null;
        if(OperatingSystem.IsWindows())
        {
            try{using var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");cpu=key?.GetValue("ProcessorNameString")?.ToString()?.Trim()??cpu;var status=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref status)){ram=(long)(status.TotalPhysical/1048576);available=(long)(status.AvailablePhysical/1048576);}}catch(Exception e)when(e is System.Security.SecurityException or IOException or UnauthorizedAccessException){}
        }
        return new(cpu,Environment.ProcessorCount,ram,available,RuntimeInformation.OSDescription);
    }
    [StructLayout(LayoutKind.Sequential)]private struct MemoryStatus{public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,Extended;}
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
