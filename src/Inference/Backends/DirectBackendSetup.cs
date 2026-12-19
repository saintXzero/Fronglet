namespace Fronglet.Inference.Backends;

/// <summary>Only these operational identity fields leave the profile; prompts and saved-world data do not.</summary>
public sealed record DirectProfileStamp(string RegistryId,string ApiModelId,int Context,int Slots,bool Thinking)
{
    internal static DirectProfileStamp From(ModelProfile p)=>new(p.RegistryId,p.ApiModelId,p.ContextLength,p.RequestedBackendParallel,p.EnableThinking);
}
public sealed record DirectSetupRow(DirectProfileStamp Selected,int Context,int Slots,LlamaCppLaunchSpec Spec);
public sealed record DirectRuntimeSetup(ModelProfile[] Profiles,LlamaCppLaunchSpec[] Specs);

public sealed class ReviewedDirectSetup
{
    readonly DirectSetupRow[] rows;
    internal ReviewedDirectSetup(DirectSetupRow[] source)=>rows=source.ToArray();
    public DirectSetupRow[] Rows=>rows.ToArray();
}

/// <summary>Inspection is a no-generation transaction. No caller receives a live client or process handle.</summary>
public static class DirectBackendPreparation
{
    static readonly SemaphoreSlim mutex=new(1,1);
    // Keep the actual original handle(s) and the cross-process workload lock if a release fails.
    static readonly List<LlamaCppBinding> retained=[];
    static FileStream? workload;
    public static bool CleanupPending=>Volatile.Read(ref workload)!=null;
    static readonly string Unmeasured=new('0',64);

    internal static DirectRuntimeSetup Bind(ModelProfile[] selected,DirectSetupRow[] rows,bool inspecting)
    {
        if(selected.Length!=2||rows.Length!=2||rows.Any(r=>r?.Spec==null||r.Selected==null)||
           !rows.Select(r=>r.Selected.RegistryId).Order().SequenceEqual(new[]{"ground-default","sun-default"}))
            throw new InvalidDataException("A setup must bind both Ground and Sun exactly once.");
        var pp=new List<ModelProfile>();var ss=new List<LlamaCppLaunchSpec>();
        foreach(var p in selected)
        {
            var row=rows.SingleOrDefault(r=>r.Selected.RegistryId==p.RegistryId);
            if(row==null||row.Selected!=DirectProfileStamp.From(p)||row.Spec.RegistryId!=p.RegistryId||row.Spec.ApiModelId!=p.ApiModelId)
                throw new InvalidDataException("This selected model, context, slots or Thinking changed. Rebind explicitly or use Bionic.");
            if(row.Context is <512 or >32768||row.Slots is <1 or >50||p.ConcurrencyLimit>row.Slots||
                row.Context<=p.MaxOutputTokens+(p.EnableThinking?p.ReasoningTokenBudget:0))
                throw new InvalidDataException("Direct context must leave room for input and selected answer/Thinking budgets; slots must cover client concurrency.");
            var s=row.Spec;
            if(!LocalPath(s.ModelPath)||(s.Mode=="owned"&&!LocalPath(s.ServerPath)))
                throw new InvalidDataException("Select absolute local files, not a network path.");
            if(s.Mode=="borrowed"&&(s.ServerPath!=""||s.ServerSha256!=""))
                throw new InvalidDataException("Borrowed mode never starts or verifies a server executable. Supply its independently trusted effective template pin.");
            if(string.IsNullOrEmpty(s.TemplateSha256)&&(!inspecting||s.Mode!="owned"))
                throw new InvalidDataException("A borrowed or saved binding requires an independently trusted effective template SHA-256.");
            pp.Add(p with{ContextLength=row.Context,BackendParallelPredictions=row.Slots});
            ss.Add(inspecting&&s.TemplateSha256==""?s with{TemplateSha256=Unmeasured}:s);
        }
        var result=new DirectRuntimeSetup(pp.ToArray(),ss.ToArray());
        LlamaCppFleet.Plan(result.Profiles,result.Specs); // all shared-port conflicts, aliases and pins before any child launch
        return result;
    }
    internal static bool LocalPath(string? s)=>!string.IsNullOrWhiteSpace(s)&&s.Length<=4096&&!s.StartsWith(@"\\",StringComparison.Ordinal)
        &&!s.StartsWith("//",StringComparison.Ordinal)&&Path.IsPathFullyQualified(s);
    public static async Task<ReviewedDirectSetup> InspectAsync(ModelProfile[] selected,DirectSetupRow[] requested,
        IProgress<ModelLoadProgress>? progress,CancellationToken cancel)
    {
        var rows=requested.ToArray();
        var run=Bind(selected,rows,true);
        await mutex.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if(workload!=null)throw new IOException("Previous setup cleanup is unresolved. Retry cleanup before another probe.");
            workload=BackendWorkloadLock.Acquire();
            Exception? original=null;var pins=new Dictionary<int,string>();
            try
            {
                foreach(var group in LlamaCppFleet.Plan(run.Profiles,run.Specs).GroupBy(pair=>pair.S.Port))
                {
                    cancel.ThrowIfCancellationRequested();var (profile,spec)=group.First();
                    bool firstPin=rows.Where(r=>r.Spec.Port==spec.Port).All(r=>r.Spec.TemplateSha256=="");
                    if(!firstPin&&rows.Any(r=>r.Spec.Port==spec.Port&&r.Spec.TemplateSha256==""))
                        throw new InvalidDataException("Shared bindings must use the same template verification method.");
                    var b=new LlamaCppBinding(profile,spec);retained.Add(b);
                    await b.OpenAsync(cancel,progress,firstPin?pin=>pins.Add(spec.Port,pin):null).ConfigureAwait(false);
                    foreach(var member in group)b.RequireCompatibleThinking(member.P);
                    if(!firstPin)pins.Add(spec.Port,spec.TemplateSha256);
                }
                cancel.ThrowIfCancellationRequested();
            }
            catch(Exception e){original=e;throw;}
            finally
            {
                try{await ReleaseAll().ConfigureAwait(false);}
                catch(Exception cleanup){throw new AggregateException("Setup cleanup is unresolved. Original handles and workload lock retained; use Retry cleanup.",original==null?[cleanup]:[original,cleanup]);}
            }
            cancel.ThrowIfCancellationRequested();
            return new(rows.Select(r=>r with{Spec=r.Spec with{TemplateSha256=pins[r.Spec.Port]}}).ToArray());
        }
        finally{mutex.Release();}
    }
    public static async Task RetryCleanupAsync()
    {
        await mutex.WaitAsync().ConfigureAwait(false);
        try{await ReleaseAll().ConfigureAwait(false);}finally{mutex.Release();}
    }
    static async Task ReleaseAll()
    {
        foreach(var b in retained)b.Seal();
        var faults=new List<Exception>();
        for(int i=retained.Count-1;i>=0;i--)
        {
            try{await retained[i].ReleaseAsync(CancellationToken.None).ConfigureAwait(false);retained.RemoveAt(i);}
            catch(Exception e){faults.Add(e);}
        }
        if(faults.Count>0)throw new AggregateException("Could not verify every setup probe was released.",faults);
        workload?.Dispose();workload=null;
    }
    public static DirectSetupRow Draft(ModelProfile selected,int context,int slots,LlamaCppLaunchSpec spec)=>
        new(DirectProfileStamp.From(selected),context,slots,spec);
}
