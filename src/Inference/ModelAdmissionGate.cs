using System.Diagnostics;

namespace Fronglet.Inference;

// A model instance is a transport resource, not a species/profile name.
internal sealed class ModelAdmissionGate(int capacity)
{
    private readonly object _gate=new();
    private int _active,_failures;
    private long _failedAt;
    private double _cooldownSeconds;
    public bool Available {get{lock(_gate)return Ready();}}
    private bool Ready()=>_active<capacity&&(_failedAt==0||Stopwatch.GetElapsedTime(_failedAt).TotalSeconds>=_cooldownSeconds);
    public IDisposable? TryReserve()
    {
        lock(_gate){if(!Ready())return null;_active++;return new Lease(this);}
    }
    public void ObserveFailure(string category,int requestTimeout)
    {
        if(category is not ("Timeout" or "Cancelled" or "ConnectionFailed" or "Http429" or "Http502" or "Http503" or "Http504" or "MissingInstance" or "ModelMismatch" or "ContextExceeded" or "ContextBudget" or "TruncatedModelResponse" or "InvalidJson"))return;
        lock(_gate)
        {
            _failures=Math.Min(6,_failures+1);_failedAt=Stopwatch.GetTimestamp();
            // Client cancellation is not confirmation of server cancellation. Give the host time to drain;
            // no automatic network retry, and no claim that the backend is idle afterward.
            _cooldownSeconds=Math.Max(category is "Timeout" or "Cancelled"?requestTimeout:0,Math.Min(30,Math.Pow(2,_failures-1)));
        }
    }
    public void ObserveSuccess(){lock(_gate){if(_failedAt==0||Stopwatch.GetElapsedTime(_failedAt).TotalSeconds>=_cooldownSeconds){_failures=0;_failedAt=0;}}}
    private sealed class Lease(ModelAdmissionGate owner):IDisposable
    {
        private int _released;
        public void Dispose(){if(Interlocked.Exchange(ref _released,1)==0)lock(owner._gate)owner._active--;}
    }
}
