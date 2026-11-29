namespace Fronglet.Inference;

/// <summary>Serializes weighted reservations, so two-permit reviews cannot deadlock by each holding one.</summary>
public sealed class InferencePermits(int capacity) : IDisposable
{
    private readonly SemaphoreSlim _slots=new(capacity,capacity),_reservation=new(1,1);
    public int Capacity {get;}=capacity;
    public int InUse=>Capacity-_slots.CurrentCount;
    public async ValueTask<IDisposable> AcquireAsync(int count,CancellationToken token)
    {
        count=Math.Clamp(count,1,Capacity);int acquired=0;await _reservation.WaitAsync(token);
        try{for(;acquired<count;acquired++)await _slots.WaitAsync(token);return new Lease(_slots,count);}
        catch{if(acquired>0)_slots.Release(acquired);throw;}
        finally{_reservation.Release();}
    }
    public void Dispose(){_slots.Dispose();_reservation.Dispose();}
    private sealed class Lease(SemaphoreSlim slots,int count):IDisposable
    {private int _released;public void Dispose(){if(Interlocked.Exchange(ref _released,1)==0)slots.Release(count);}}
}
