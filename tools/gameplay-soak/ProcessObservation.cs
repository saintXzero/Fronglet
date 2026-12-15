using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Fronglet.Inference;

namespace Fronglet.GameplaySoak;
internal static class ProcessObservation
{
    private static long? Try(Func<long> read){try{return read();}catch(Exception){return null;}}
    internal static object Capture()
    {
        using var p=Process.GetCurrentProcess();var gc=GC.GetGCMemoryInfo();
        return new{managedBytes=GC.GetTotalMemory(false),heapBytesAtLastGc=gc.HeapSizeBytes,fragmentedBytesAtLastGc=gc.FragmentedBytes,allocatedBytes=GC.GetTotalAllocatedBytes(false),gen0=GC.CollectionCount(0),gen1=GC.CollectionCount(1),gen2=GC.CollectionCount(2),workingSetBytes=Try(()=>p.WorkingSet64),privateBytes=Try(()=>p.PrivateMemorySize64)};
    }
    // One read-only query at a time, no kill even on timeout. On failure stop
    // sampling rather than accumulating children or fabricating a zero sample.
    internal static async Task GpuAsync(Stopwatch timer,ConcurrentBag<GpuSample> rows,ConcurrentBag<string> errors,CancellationToken token)
    {
        while(!token.IsCancellationRequested)
        {
            using var query=new Process{StartInfo=new(){FileName="nvidia-smi",UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
            query.StartInfo.ArgumentList.Add("--query-gpu=index,name,utilization.gpu,memory.used,memory.total");query.StartInfo.ArgumentList.Add("--format=csv,noheader,nounits");
            try
            {
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(token);limit.CancelAfter(TimeSpan.FromSeconds(2));query.Start();
                var stdout=query.StandardOutput.ReadToEndAsync(limit.Token);var stderr=query.StandardError.ReadToEndAsync(limit.Token);
                await query.WaitForExitAsync(limit.Token);string text=await stdout;await stderr;
                if(query.ExitCode!=0){errors.Add("nvidia-smi exited nonzero");return;}
                int count=0;
                foreach(var line in text.Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Take(64))
                {
                    var f=line.Split(',',StringSplitOptions.TrimEntries);if(f.Length!=5||!int.TryParse(f[0],out int index))continue;
                    rows.Add(new(timer.Elapsed.TotalSeconds,index,f[1],Number(f[2]),Number(f[3]),Number(f[4])));count++;
                }
                if(count==0){errors.Add("GPU query yielded no parsed rows; unknown");return;}
            }
            catch(OperationCanceledException){errors.Add(token.IsCancellationRequested?"GPU query canceled; no further query":"GPU query timed out; no further query; child not killed");return;}
            catch(Exception e){errors.Add("GPU query unavailable: "+e.GetType().Name);return;}
            try{await Task.Delay(5000,token);}catch(OperationCanceledException){return;}
        }
    }
    private static double? Number(string value)=>double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&double.IsFinite(n)&&n>=0?n:null;
}
