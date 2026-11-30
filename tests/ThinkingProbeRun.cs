using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
internal static class ThinkingProbeRun
{
    public static async Task RunAsync(string id)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("A world ID is required.");
        var save=SqliteWorldStore.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds",id,"world.sqlite"));
        if(save.ModelProfiles?.Single(p=>p.RegistryId=="sun-default").ApiModelId!="qwen3.5-0.8b-artemis")throw new InvalidOperationException("This diagnostic specifically compares the installed Qwen3.5-0.8B Artemis model.");
        var world=WorldSnapshots.Restore(save);var context=world.Capture(world.Creatures.First(f=>f.ModelProfile=="sun-default"));var rows=new List<object>();
        try{foreach(var test in new[]{("saved-schema",false,false),("prompt-json",true,false),("8192-context",true,true)})
        {
            var profiles=save.ModelProfiles!.Select(p=>p.RegistryId!="sun-default"?p:p with{EnableThinking=true,ResponseMode=test.Item2?"prompt_json":p.ResponseMode,ContextLength=test.Item3?8192:p.ContextLength,BackendParallelPredictions=test.Item3?1:p.RequestedBackendParallel,MaxOutputTokens=test.Item3?2048:p.MaxOutputTokens}).ToArray();
            if(test.Item3)
            {
                await LocalModelSetup.ReleaseOwnedAsync();
                await LocalModelSetup.EnsureLoadedAsync(profiles.Where(p=>p.RegistryId=="ground-default").ToArray(),default);
                await LocalModelSetup.EnsureIsolatedLoadedAsync(profiles.Where(p=>p.RegistryId=="sun-default").ToArray(),default);
            }
            else await LocalModelSetup.EnsureLoadedAsync(profiles,default);
            using var observer=new ProbeObserver();using var http=new HttpClient(observer){Timeout=Timeout.InfiniteTimeSpan};
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(40));var provider=new LocalInferenceProvider(profiles,http);await provider.ValidateAsync(stop.Token);await provider.RefreshLoadedContextsAsync(stop.Token);var timer=Stopwatch.StartNew();
            string? error=null;Decision? decision=null;try{decision=await provider.DecideAsync(context,stop.Token);}catch(Exception e){error=e.Message;}
            var row=new{test=test.Item1,seconds=timer.Elapsed.TotalSeconds,success=decision!=null,decision?.Action,decision?.Message,error,budget=provider.LastRequestBudget,provider.HttpRequests,provider.OutputTokens,provider.ReasoningTokens,observer.ReturnedModel,observer.Finish,observer.VisibleCharacters,observer.VisibleJson};rows.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
        }}finally{await LocalModelSetup.ReleaseOwnedAsync();}
        string path="reports/measurements/2026-11-29-thinking-context.json";await File.WriteAllTextAsync(path,JsonSerializer.Serialize(new{description="Read-only saved Sun context; isolated probes, not a 40-Frong load test. Owner saves and profiles untouched. Verified native managed bindings are required; observed context is recorded per case. The temporary 8192-context alias uses 2048 answer plus 2048 reasoning ceilings and is unloaded afterward. No reasoning text is retained.",rows},new JsonSerializerOptions{WriteIndented=true}));
    }
    private sealed class ProbeObserver():DelegatingHandler(new HttpClientHandler())
    {
        public string? ReturnedModel,Finish;public int VisibleCharacters;public bool VisibleJson;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken)
        {
            var response=await base.SendAsync(request,cancellationToken);
            if(request.Method==HttpMethod.Post&&response.IsSuccessStatusCode)
            {
                using var data=JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));var root=data.RootElement;ReturnedModel=root.GetProperty("model").GetString();var choice=root.GetProperty("choices")[0];Finish=choice.GetProperty("finish_reason").GetString();
                string? text=choice.GetProperty("message").TryGetProperty("content",out var visible)&&visible.ValueKind==JsonValueKind.String?visible.GetString():null;VisibleCharacters=text?.Length??0;
                try{using var parsed=JsonDocument.Parse(text??"");VisibleJson=parsed.RootElement.ValueKind==JsonValueKind.Object;}catch(JsonException){VisibleJson=false;}
            }
            return response;
        }
    }
}
