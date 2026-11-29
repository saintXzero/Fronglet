using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
internal static class CalibratedSoakRun
{
    public static async Task ProbeAsync()
    {
        var report=JsonSerializer.Deserialize<PlayCalibrationReport>(File.ReadAllText("reports/measurements/2026-11-29-play-calibration.json"))!;var profiles=report.Presets.Single(p=>p.Name=="normal").Profiles;
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,default);using var transport=new PromptObserver();using var http=new HttpClient(transport);var provider=new LocalInferenceProvider(profiles,http);await provider.ValidateAsync(default);var world=WorldSnapshots.Restore(SqliteWorldStore.Load("work/calibrated-soak.sqlite"));
            foreach(var f in world.Creatures.Where(f=>f.Species=="sun").Take(6))
            {try{await provider.DecideAsync(world.Capture(f),default);Console.WriteLine("PROBE_OK");}catch(Exception e){Console.WriteLine(e.Message);}Console.WriteLine(JsonSerializer.Serialize(provider.LastRequestBudget));}
        }
        finally{await LocalModelSetup.ReleaseOwnedAsync(default);}
    }
    private sealed class PromptObserver:DelegatingHandler
    {
        public PromptObserver():base(new HttpClientHandler()){}
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            string? body=request.Content==null?null:await request.Content.ReadAsStringAsync(token);var response=await base.SendAsync(request,token);
            if(body!=null&&!response.IsSuccessStatusCode){using var json=JsonDocument.Parse(body);Console.WriteLine("FAILED_PROMPT_BYTES "+System.Text.Encoding.UTF8.GetByteCount(string.Join("\n",json.RootElement.GetProperty("messages").EnumerateArray().Select(m=>m.GetProperty("content").GetString()))));lock(this)File.WriteAllText("work/context-probe-request.json",body);}
            return response;
        }
    }
    public static async Task RunAsync(bool serialHybrid=false)
    {
        var calibration=JsonSerializer.Deserialize<PlayCalibrationReport>(File.ReadAllText("reports/measurements/2026-11-29-play-calibration.json"))!;
        var preset=calibration.Presets.Single(p=>p.Name=="normal"&&p.Verified);var profiles=preset.Profiles.Select(p=>serialHybrid&&p.ApiModelId.Contains("qwen3.5",StringComparison.OrdinalIgnoreCase)?p with{ConcurrencyLimit=1}:p).ToArray();
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,stop.Token);using var transport=new PromptObserver();using var http=new HttpClient(transport);var provider=new LocalInferenceProvider(profiles,http);await provider.ValidateAsync(stop.Token);
            var world=new SimulationWorld(new(){Mode="real",InitialPopulation=40,PopulationCap=40,Minds=preset.Minds});
            var timer=Stopwatch.StartNew();int peakPermits=0,peakTalkers=0,peakQueue=0,received=0,accepted=0;var errors=new Dictionary<string,int>();var errorSamples=new List<string>();double nextStatus=15;
            await using(var scheduler=new CognitionScheduler(provider,preset.Minds.InferencePermits,8,120))
            {
                while(timer.Elapsed.TotalSeconds<90&&world.Time<210)
                {
                    while(scheduler.TryTake(out var result))if(result!=null){received++;if(result.Error!=null){errors[result.Error]=errors.GetValueOrDefault(result.Error)+1;if(errorSamples.Count<6){errorSamples.Add(result.ErrorDetail??result.Error);Console.WriteLine("SOAK_ERROR "+result.ErrorDetail);}}if(world.Apply(result))accepted++;}
                    for(int i=0;i<3;i++)world.Step(.05f);world.QueueDecisions(scheduler);
                    peakPermits=Math.Max(peakPermits,scheduler.ActivePermits);peakTalkers=Math.Max(peakTalkers,world.ActiveTalkers);peakQueue=Math.Max(peakQueue,scheduler.Pending);
                    if(world.Creatures.Any(f=>!float.IsFinite(f.Health)||!world.CanWalk(f.Position)))throw new Exception("Invalid autonomous state");
                    if(world.ActiveTalkers>preset.Minds.ActiveTalkers||scheduler.ActivePermits>preset.Minds.InferencePermits)throw new Exception("Cognition budget exceeded");
                    if(timer.Elapsed.TotalSeconds>=nextStatus){Console.WriteLine($"CALIBRATED_SOAK wall={timer.Elapsed.TotalSeconds:0}s sim={world.Time:0}s received={received} talkers={world.ActiveTalkers} reviews={world.Creatures.Sum(f=>f.MeditationCount)}");nextStatus+=15;}
                    await Task.Delay(50,stop.Token);
                }
            }
            world.CancelCognition();string checkpoint="work/calibrated-soak.sqlite";SqliteWorldStore.Save(checkpoint,WorldSnapshots.Capture(world));var loaded=WorldSnapshots.Restore(SqliteWorldStore.Load(checkpoint));
            bool persisted=loaded.Creatures.Sum(f=>f.MeditationCount)==world.Creatures.Sum(f=>f.MeditationCount)&&loaded.Creatures.Sum(f=>f.SocialEpisodes.Count)==world.Creatures.Sum(f=>f.SocialEpisodes.Count)&&loaded.Creatures.Sum(f=>f.EventJournal.Count)==world.Creatures.Sum(f=>f.EventJournal.Count);
            if(!persisted)throw new Exception("Cognition checkpoint lost evidence");
            var report=new{description="Isolated real-model world, Normal preset, 40 independent Frongs. Three fixed simulation steps per 50ms wall interval. No render/FPS measurement or scripted dialogue. Shutdown cancellation is excluded from received errors and included in provider counters.",serialHybrid,wallSeconds=timer.Elapsed.TotalSeconds,simulationSeconds=world.Time,models=profiles.Select(p=>new{p.ApiModelId,p.ConcurrencyLimit}),minds=preset.Minds,received,accepted,errors,errorSamples,peakPermits,peakTalkers,peakQueue,reviews=world.Creatures.Sum(f=>f.MeditationCount),speechRecords=world.Creatures.Sum(f=>f.SocialEpisodes.Count),journalRecords=world.Creatures.Sum(f=>f.EventJournal.Count),living=world.Creatures.Count(f=>!f.IsDead),provider.HttpRequests,provider.Completed,provider.Failed,provider.Retries,provider.FailureReasons,provider.ResponseFailures,provider.InputTokens,provider.TotalOutputTokens,provider.ReasoningTokens,checkpointRoundTrip=persisted};
            string file="reports/measurements/2026-11-29-calibrated-soak.json";File.WriteAllText(file,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("CALIBRATED_SOAK_OK "+file);
        }
        finally{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(35));await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);}
    }
}
