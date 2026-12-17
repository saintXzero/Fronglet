using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
namespace Fronglet.BackendContractTests;

public static class ContractChecks
{
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);checks++;Console.WriteLine("PASS "+label);}
    static async Task Reject(Func<Task> run,string label,Func<Exception,bool> wanted)
    {try{await run();}catch(Exception e)when(wanted(e)){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
    static int Free(){var tcp=new TcpListener(IPAddress.Loopback,0);tcp.Start();try{return ((IPEndPoint)tcp.LocalEndpoint).Port;}finally{tcp.Stop();}}
    static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    static async Task<JsonElement> Send(LlamaCppFleet f,int p,object body,CancellationToken ct=default)
    {using var r=await f.Client.PostAsJsonAsync($"http://127.0.0.1:{p}/v1/chat/completions",body,ct);r.EnsureSuccessStatusCode();using var j=JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));return j.RootElement.Clone();}
    public static async Task RunAsync()
    {
        checks=0;
        var d=Directory.CreateTempSubdirectory("fronglet-direct-fake-").FullName;
        Exception? failure=null;
        try
        {
            // Copy only the test apphost/managed output into a disposable sibling under the required installed-server name.
            var outdir=AppContext.BaseDirectory;string suffix=OperatingSystem.IsWindows()?".exe":"";
            var exe=Path.Combine(d,"llama-server"+suffix);
            foreach(string name in new[]{"BackendChecks.dll","BackendChecks.runtimeconfig.json","BackendChecks.deps.json","Fronglet.Core.dll"})
                File.Copy(Path.Combine(outdir,name),Path.Combine(d,name));
            File.Copy(Path.Combine(outdir,"BackendChecks"+suffix),exe);
            if(!OperatingSystem.IsWindows())File.SetUnixFileMode(exe,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            var model=Path.Combine(d,"first synthetic.gguf");File.WriteAllText(model,"GGUFfixture:one");
            var sp=new LlamaCppLaunchSpec{RegistryId="ground-default",ApiModelId="logical-test",Mode="owned",ServerPath=exe,ServerSha256=Hash(File.ReadAllBytes(exe)),
                ModelPath=model,ModelSha256=Hash(File.ReadAllBytes(model)),TemplateSha256=Hash(Encoding.UTF8.GetBytes(FakeLlamaServer.Template)),Port=Free(),ReadySeconds=12,QueueSeconds=1};
            var p=new ModelProfile{RegistryId="ground-default",ApiModelId="logical-test",ConcurrencyLimit=1,BackendParallelPredictions=1,ContextLength=2048,RequestTimeoutSeconds=8};
            var sun=p with {RegistryId="sun-default",EnableThinking=true,ReasoningTokenBudget=300,MaxOutputTokens=40};
            ModelProfile[] profiles=[p,sun];
            LlamaCppLaunchSpec[] Both(LlamaCppLaunchSpec s)=>[s,s with {RegistryId=sun.RegistryId}];
            var privateBefore=JsonSerializer.Serialize(profiles);
            async Task OpenReject(LlamaCppLaunchSpec[] s,string label,Func<Exception,bool> wanted)
            {await Reject(async()=>{await using var unexpected=await LlamaCppFleet.OpenAsync(profiles,s,default);},label,wanted);}
            await OpenReject(Both(sp with {ApiModelId="different-world-model"}),"reject a trusted mapping for a different selected model",e=>e is InvalidDataException);
            await Reject(async()=>{await using var fail=await LlamaCppFleet.OpenAsync(profiles.Select(p=>p with {ApiModelId="different-world-model"}).ToArray(),Both(sp),default);},"changed saved profile cannot relabel the old GGUF as its new model",e=>e is InvalidDataException);
            await OpenReject(Both(sp with {ModelSha256=new string('0',64)}),"reject wrong weight bytes before starting",e=>e is InvalidDataException);
            await OpenReject(Both(sp with {ServerSha256=new string('0',64)}),"reject wrong executable before starting",e=>e is InvalidDataException);
            await OpenReject(Both(sp with {TemplateSha256=new string('0',64)}),"reject native template mismatch",e=>e is InvalidDataException);
            await OpenReject(Both(sp with {Port=1244}),"reject Bionic port collision",e=>e is InvalidDataException);
            var foreign=new HttpListener();var foreignPort=Free();foreign.Prefixes.Add($"http://127.0.0.1:{foreignPort}/");foreign.Start();
            using var foreignStop=new CancellationTokenSource();
            var serve=FakeLlamaServer.Serve(foreign,model,p.ApiModelId,1,2048,null,foreignStop.Token);
            using var observer=new HttpClient(new HttpClientHandler{UseProxy=false});
            try
            {
                var borrowed=sp with {Mode="borrowed",Port=foreignPort,ServerPath="",ServerSha256=""};
                await OpenReject(Both(sp with {Port=foreignPort}),"never adopt or kill an occupied listener",e=>e is InvalidOperationException);
                await Reject(async()=>{await using var fail=await LlamaCppFleet.OpenAsync(profiles.Select(p=>p with {ContextLength=4096}).ToArray(),Both(borrowed),default);},"reject borrowed per-slot context mismatch",e=>e is InvalidDataException);
                await Reject(async()=>{await using var fail=await LlamaCppFleet.OpenAsync(profiles.Select(p=>p with {BackendParallelPredictions=2}).ToArray(),Both(borrowed),default);},"reject borrowed parallel/slot mismatch",e=>e is InvalidDataException);
                await Reject(async()=>{await using var fail=await LlamaCppFleet.OpenAsync(profiles.Select(p=>p with {ApiModelId="alternate-test"}).ToArray(),Both(borrowed with {ApiModelId="alternate-test"}),default);},"reject borrowed alias mismatch",e=>e is InvalidDataException);
                await using(var b=await LlamaCppFleet.OpenAsync(profiles,Both(borrowed),default))
                {
                    await new LocalInferenceProvider(b.RuntimeProfiles,b.Client).ValidateAsync(default);
                    var rel=await b.ReleaseAsync();Check(rel.Single().Outcome=="borrowed-untouched"&&!rel[0].RemoteQuiescenceProven,"borrowed release disclaims remote drain");
                }
                Check((await observer.GetStringAsync($"http://127.0.0.1:{foreignPort}/health")).Contains("ok"),"borrowed listener survives normal/failed cleanup");
                var other=Path.Combine(d,"second synthetic.gguf");File.WriteAllText(other,"GGUFfixture:two");
                var badSecond=sp with {RegistryId=sun.RegistryId,Mode="borrowed",Port=foreignPort,ModelPath=other,ModelSha256=Hash(File.ReadAllBytes(other))};
                await OpenReject([sp,badSecond],"second binding mismatch rolls back first owned child",e=>e is InvalidDataException);
                // Open the same port again to prove partial-load cleanup really released it.
                await using(var fleet=await LlamaCppFleet.OpenAsync(profiles,Both(sp),default))
                {
                    var r=fleet.Receipts.Single();Check(r.Slots==1&&r.Context==2048&&r.Phase=="ready"&&r.Build=="fixture-not-a-llama-build","same weights share one verified process; partial load port reusable");
                    Check(JsonSerializer.Serialize(profiles)==privateBefore&&fleet.RuntimeProfiles[1].EnableThinking&&fleet.RuntimeProfiles[1].MaxOutputTokens==40,"runtime endpoint selection preserves saved values and per-profile Thinking");
                    await new LocalInferenceProvider(fleet.RuntimeProfiles,fleet.Client).ValidateAsync(default);
                    var req=new{model=p.ApiModelId,messages=new[]{new{role="user",content="synthetic actor A"}},reasoning_effort="none",chat_template_kwargs=new{enable_thinking=false},max_tokens=23,stream=false};
                    var a=await Send(fleet,sp.Port,req);
                    Check(a.GetProperty("model").GetString()==p.ApiModelId && a.GetProperty("usage").GetProperty("prompt_tokens").GetInt32()==7 && !a.GetProperty("usage").TryGetProperty("completion_tokens_details",out _),"verified alias restored, unknown reasoning usage not manufactured");
                    var echo=a.GetProperty("fixture_echo");Check(echo.GetProperty("messages")[0].GetProperty("content").GetString()=="synthetic actor A" && !echo.GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean()&&echo.GetProperty("max_tokens").GetInt32()==23,"stateless messages, Thinking off, lower cap delivered unchanged");
                    var b=await Send(fleet,sp.Port,new{model=p.ApiModelId,messages=new[]{new{role="user",content="synthetic actor B"}},reasoning_effort="low",chat_template_kwargs=new{enable_thinking=true},max_tokens=40,stream=false});
                    Check(!b.GetProperty("fixture_echo").GetRawText().Contains("actor A")&&b.GetProperty("fixture_echo").GetProperty("chat_template_kwargs").GetProperty("enable_thinking").GetBoolean(),"second actor has independent context and Thinking preference");
                    await Reject(()=>Send(fleet,sp.Port,new{model=p.ApiModelId,reasoning_effort="synthetic-rejected"}),"known incompatible template reasoning control refused before POST",e=>e is ModelResponseException m&&m.Category=="UnsupportedSetting");
                    await Reject(()=>Send(fleet,sp.Port,new{model=p.ApiModelId,fixture_wrong=true}),"reject wrong returned physical alias",e=>e is ModelResponseException m&&m.Category=="ModelMismatch");
                    var blocked=Send(fleet,sp.Port,new{model=p.ApiModelId,fixture_wait=true});
                    await WaitHit(model);
                    await Reject(()=>Send(fleet,sp.Port,req),"queue expires independently without a POST",e=>e is ModelResponseException m&&m.Category=="QueueExpired");await blocked;
                    Check(fleet.Receipts[0].QueueRejected==1,"queue refusal counted separately");
                    File.Delete(model+".synthetic-dispatched");
                    using var cancel=new CancellationTokenSource();var pending=Send(fleet,sp.Port,new{model=p.ApiModelId,fixture_wait=true},cancel.Token);await WaitHit(model);cancel.Cancel();
                    await Reject(()=>pending,"cancel real in-flight HTTP",e=>e is OperationCanceledException);
                    Check(fleet.Receipts[0].Phase=="quarantined"&&fleet.Receipts[0].CancelledAfterDispatch==1,"ambiguous remote cancellation quarantined");
                    await Reject(()=>Send(fleet,sp.Port,req),"no generation on a quarantined resource",e=>e is InvalidOperationException);
                    var rel=await fleet.ReleaseAsync();Check(rel.Single().Outcome=="owned-exited"&&rel[0].RemoteQuiescenceProven,"owned process handle exits after client drain");
                    Check((await fleet.ReleaseAsync()).Single()==rel.Single(),"idempotent cleanup");
                }
                await using(var restart=await LlamaCppFleet.OpenAsync(profiles,Both(sp),default))
                    Check(restart.Receipts.Single().Phase=="ready","explicit restart same port after cancellation");
            }
            finally{foreignStop.Cancel();foreign.Stop();await serve;foreign.Close();}
            Console.WriteLine($"FRONGLET_LLAMA_BACKEND_CONTRACT_OK checks={checks}; fake-server loopback + real child processes, no model inference");
        }
        catch(Exception original)
        {
            failure=original;
            Console.Error.WriteLine("Backend test failed before fixture cleanup: "+original);
            throw;
        }
        finally
        {
            var target=Path.GetFullPath(d);
            if(Path.GetDirectoryName(target)!=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)||!Path.GetFileName(target).StartsWith("fronglet-direct-fake-",StringComparison.Ordinal))
                throw new IOException("Fixture cleanup target escaped the test temporary root.");
            for(int attempt=0;;attempt++)
            {
                try{Directory.Delete(target,true);break;}
                catch(Exception cleanup)when(cleanup is IOException or UnauthorizedAccessException)
                {
                    if(attempt<4){await Task.Delay(50);continue;}
                    if(failure==null)throw;
                    Console.Error.WriteLine("Fixture cleanup retained for inspection: "+cleanup.Message);break;
                }
            }
        }
    }
    static async Task WaitHit(string path)
    {for(int i=0;i<200;i++){if(File.Exists(path+".synthetic-dispatched"))return;await Task.Delay(20);}throw new TimeoutException("Fake server never received the generated request.");}
}
