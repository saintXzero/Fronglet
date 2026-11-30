using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Explicit disposable two-creature probe, not a capacity measurement or a saved-world test.
internal static class BackendSmokeRun
{
    public static async Task RunAsync(string configDirectory,bool isolated)
    {
        if(!Directory.Exists(configDirectory))throw new DirectoryNotFoundException(configDirectory);
        var profiles=ModelConfigurationStore.Read(configDirectory);
        using var stop=new CancellationTokenSource();
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        CognitionScheduler? scheduler=null;
        using var inventoryHttp=new HttpClient();
        async Task<string[]> Inventory(string stage)
        {
            if(!profiles.Any(p=>LocalModelSetup.UsesManagedEndpoint(p.Endpoint)))return [];
            var rows=await LocalModelSetup.ReadInventoryAsync("http://127.0.0.1:1244/v1",inventoryHttp,default);
            Console.WriteLine(stage+" "+JsonSerializer.Serialize(rows));return rows.Select(r=>r.InstanceId).ToArray();
        }
        string[] before=await Inventory("INVENTORY_BEFORE");
        int accepted=0,received=0,errors=0;
        try
        {
            if(isolated)await LocalModelSetup.EnsureIsolatedLoadedAsync(profiles,stop.Token);
            else await LocalModelSetup.EnsureLoadedAsync(profiles,stop.Token);
            await Inventory("INVENTORY_READY");
            var provider=new LocalInferenceProvider(profiles);await provider.ValidateAsync(stop.Token);
            var world=new SimulationWorld(new(){InitialPopulation=2,PopulationCap=2,Mode="real",DecisionIntervalSeconds=3});
            scheduler=new(provider,2,2,profiles.Max(p=>p.RequestTimeoutSeconds)+5);
            var timer=Stopwatch.StartNew();
            while(timer.Elapsed<TimeSpan.FromSeconds(60))
            {
                stop.Token.ThrowIfCancellationRequested();
                while(scheduler.TryTake(out var result))if(result!=null){received++;if(result.Error!=null)errors++;if(world.Apply(result))accepted++;Console.WriteLine(JsonSerializer.Serialize(new{result.Error,result.Timing}));}
                world.Step(.05f);world.QueueDecisions(scheduler);await Task.Delay(50,stop.Token);
            }
        }
        finally
        {
            Console.CancelKeyPress-=handler;
            // A failed drain deliberately skips release: the ledger retains evidence for review.
            if(scheduler!=null)await scheduler.DisposeAsync();
            try{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(45));await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);}
            finally{var after=await Inventory("INVENTORY_AFTER");if(before.Except(after,StringComparer.Ordinal).Any())throw new InvalidOperationException("Pre-existing inventory changed during smoke; investigate without unloading any further instances.");}
        }
        Console.WriteLine($"SMOKE received={received} accepted={accepted} errors={errors}");
        if(accepted==0||errors>0)throw new InvalidOperationException("Real cognition smoke did not complete cleanly.");
    }
}
