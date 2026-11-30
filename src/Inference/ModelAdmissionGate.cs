using System.Diagnostics;

namespace Fronglet.Inference;

// A model instance is a transport resource, not a species/profile name.
internal sealed class ModelAdmissionCooldown
{
    internal readonly object Sync=new();
    internal int Failures;
    internal long FailedAt;
    internal double Seconds;
    internal double Remaining {get{lock(Sync)return FailedAt==0?0:Math.Max(0,Seconds-Stopwatch.GetElapsedTime(FailedAt).TotalSeconds);}}
}
internal sealed class ModelAdmissionGate(int capacity,ModelAdmissionCooldown? inherited=null)
{
    private readonly ModelAdmissionCooldown _cooldown=inherited??new();
    private object _gate=>_cooldown.Sync;
    private int _active;
    public bool Available {get{lock(_gate)return Ready();}}
    private bool Ready()=>_active<capacity&&_cooldown.Remaining<=0;
    public IDisposable? TryReserve()
    {
        lock(_gate){if(!Ready())return null;_active++;return new Lease(this);}
    }
    public void ObserveFailure(string category,int requestTimeout)
    {
        if(category is not ("Timeout" or "Cancelled" or "ConnectionFailed" or "Http429" or "Http502" or "Http503" or "Http504" or "MissingInstance" or "ModelMismatch" or "ContextExceeded" or "ContextBudget" or "KvCapacity" or "TruncatedModelResponse" or "InvalidJson"))return;
        lock(_gate)
        {
            double remaining=_cooldown.Remaining;_cooldown.Failures=Math.Min(6,_cooldown.Failures+1);_cooldown.FailedAt=Stopwatch.GetTimestamp();
            // Client cancellation is not confirmation of server cancellation. Give the host time to drain;
            // no automatic network retry, and no claim that the backend is idle afterward.
            _cooldown.Seconds=Math.Max(remaining,Math.Max(category is "Timeout" or "Cancelled"?requestTimeout:0,Math.Min(30,Math.Pow(2,_cooldown.Failures-1))));
        }
    }
    public void ObserveSuccess(){lock(_gate){if(_cooldown.Remaining<=0){_cooldown.Failures=0;_cooldown.FailedAt=0;}}}
    private sealed class Lease(ModelAdmissionGate owner):IDisposable
    {
        private int _released;
        public void Dispose(){if(Interlocked.Exchange(ref _released,1)==0)lock(owner._gate)owner._active--;}
    }
}
