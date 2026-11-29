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
        bool owned=false;
        try{foreach(var test in new[]{("saved-schema",false,false),("prompt-json",true,false),("8192-context",true,true)})
        {
            if(!test.Item3)await LocalModelSetup.EnsureLoadedAsync(save.ModelProfiles!,default);
            // Load the alias only after baseline probes. This host reports the
            // latest alias for duplicate weights, which would confound identity.
            if(test.Item3){await CliAsync("load","qwen3.5-0.8b-artemis","--identifier","fronglet-thinking-probe","--context-length","8192","--parallel","1","--ttl","180","--yes");owned=true;}
            var profiles=save.ModelProfiles!.Select(p=>p.RegistryId!="sun-default"?p:p with{EnableThinking=true,ResponseMode=test.Item2?"prompt_json":p.ResponseMode,ApiModelId=test.Item3?"fronglet-thinking-probe":p.ApiModelId,ContextLength=test.Item3?8192:p.ContextLength,MaxOutputTokens=test.Item3?2048:p.MaxOutputTokens}).ToArray();
            using var observer=new ProbeObserver();using var http=new HttpClient(observer){Timeout=Timeout.InfiniteTimeSpan};
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(40));var provider=new LocalInferenceProvider(profiles,http);await provider.ValidateAsync(stop.Token);await provider.RefreshLoadedContextsAsync(stop.Token);var timer=Stopwatch.StartNew();
            string? error=null;Decision? decision=null;try{decision=await provider.DecideAsync(context,stop.Token);}catch(Exception e){error=e.Message;}
            var row=new{test=test.Item1,seconds=timer.Elapsed.TotalSeconds,success=decision!=null,decision?.Action,decision?.Message,error,budget=provider.LastRequestBudget,provider.HttpRequests,provider.OutputTokens,provider.ReasoningTokens,observer.ReturnedModel,observer.Finish,observer.VisibleCharacters,observer.VisibleJson};rows.Add(row);Console.WriteLine(JsonSerializer.Serialize(row));
        }}finally{if(owned)await CliAsync("unload","fronglet-thinking-probe");await LocalModelSetup.ReleaseOwnedAsync();}
        string path="reports/measurements/2026-11-29-thinking-context.json";await File.WriteAllTextAsync(path,JsonSerializer.Serialize(new{description="Read-only saved Sun context; isolated probes, not a 40-Frong load test. Owner saves and profiles untouched. API requests may JIT-load models with host defaults; observed context is recorded per case. The temporary 8192-context alias uses 2048 answer plus 2048 reasoning ceilings and is unloaded afterward. No reasoning text is retained.",rows},new JsonSerializerOptions{WriteIndented=true}));
    }
    private static async Task CliAsync(params string[] arguments)
    {
        var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".lmstudio","bin","lms.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var argument in arguments)start.ArgumentList.Add(argument);
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(40));await process.WaitForExitAsync(stop.Token);await output;string details=await error;if(process.ExitCode!=0)throw new IOException("Isolated model probe CLI failed: "+details);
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
