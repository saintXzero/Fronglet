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
                await CheckV004Ownership(profiles,sp,borrowed,other,observer);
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
    sealed class Observe(Action<ModelLoadProgress> notify) : IProgress<ModelLoadProgress>
    { public void Report(ModelLoadProgress value)=>notify(value); }

    // Deliberately non-cooperative local input; no request is sent to any daemon until the
    // body has been read. This makes the client-drain failure deterministic without a test hook.
    sealed class StalledBody(byte[] body) : MemoryStream(body)
    {
        public readonly TaskCompletionSource Blocked=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Resume=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancel=default)
        {Blocked.TrySetResult();await Resume.Task;return await base.ReadAsync(buffer,cancel);}
    }

    static async Task CheckV004Ownership(ModelProfile[] profiles,LlamaCppLaunchSpec spec,LlamaCppLaunchSpec borrowed,string other,HttpClient observer)
    {
        string logical=profiles[0].ApiModelId;
        LlamaCppLaunchSpec[] Both(LlamaCppLaunchSpec s)=>[s,s with{RegistryId=profiles[1].RegistryId}];
        Task<LlamaCppFleet> Open(LlamaCppLaunchSpec s,CancellationToken ct=default,IProgress<ModelLoadProgress>? progress=null)=>
            LlamaCppFleet.OpenAsync(profiles,Both(s),ct,progress);
        var otherSha=Hash(File.ReadAllBytes(other));
        async Task AssertRefused(LlamaCppLaunchSpec x,string reason)
        {
            await Reject(async()=>{await using var unexpected=await Open(x);},reason,e=>e is InvalidOperationException);
        }
        // 5 x 20 actual fleet attempts: 2 good releases, 2 last-ready cancellations and a
        // partial two-binding startup. Every attempt reaches at least one verified real listener.
        var tally=new int[5];
        for(int i=0;i<20;i++)
        {
            var owned=spec with{Port=Free()};
            for(int j=0;j<2;j++)
            {
                var selected=j==0?owned:borrowed;
                await using var opened=await Open(selected);
                if(opened.Receipts.Count!=1 || opened.Receipts[0].Phase!="ready")throw new Exception("Shared weight incorrectly opened.");
                var result=(await opened.ReleaseAsync()).Single();
                if(!result.LocalRequestsDrained || result.OwnedExitConfirmed!=(j==0) || result.RemoteQuiescenceProven!=(j==0) ||
                   result.Outcome!=(j==0?"owned-exited":"borrowed-untouched") || result.HadUncertainDispatch || result.BorrowedReuseBlocked)
                    throw new Exception("Invalid release evidence for synthetic lifecycle.");
                tally[j]++;
            }
            for(int j=0;j<2;j++)
            {
                using var stop=new CancellationTokenSource();
                bool observed=false;
                var progress=new Observe(v=>{if(v.Stage=="Verified"){observed=true;stop.Cancel();}});
                try {await using var unexpected=await Open(j==0?spec with{Port=Free()}:borrowed,stop.Token,progress);throw new Exception("Cancelled final callback exposed a live fleet.");}
                catch(OperationCanceledException)when(observed && stop.IsCancellationRequested){tally[2+j]++;}
            }
            // First owned child is verified; the second exact weight's file is absent. Its
            // trusted mapping is valid but must never fall back to another path or profile.
            var first=spec with{Port=Free()};var second=spec with{RegistryId=profiles[1].RegistryId,Port=Free(),ModelPath=other+".missing.gguf",ModelSha256=otherSha};
            while(second.Port==first.Port)second=second with{Port=Free()};
            bool firstReady=false;var track=new Observe(v=>firstReady|=v.Stage=="Verified");
            try{await using var unexpected=await LlamaCppFleet.OpenAsync(profiles,[first,second],default,track);throw new Exception("Missing second model accepted.");}
            catch(FileNotFoundException)when(firstReady){tally[4]++;}
        }
        Check(tally.SequenceEqual(new[]{20,20,20,20,20}),"100 synthetic real-listener fleet cycles: owned/borrowed release, owned/borrowed last-ready cancellation, partial owned rollback (20 each)");
        Check((await observer.GetStringAsync($"http://127.0.0.1:{borrowed.Port}/health")).Contains("ok"),"borrowed observer still live after 100 synthetic cycles");

        await using(var gated=await Open(borrowed))
        {
            await AssertRefused(borrowed,"second client cannot reuse even a healthy active in-process reservation");
            foreach(var pair in new[]{("ctx","Context size exceeded."),("kv","KV allocation failed."),("thinking","Selected Thinking setting is unsupported."),("unrecognized","Direct server rejected the request.")})
            {
                using var r=await gated.Client.PostAsJsonAsync($"http://127.0.0.1:{borrowed.Port}/v1/completions",new{model=logical,fixture_error=pair.Item1});
                using var body=JsonDocument.Parse(await r.Content.ReadAsStringAsync());
                Check(r.StatusCode==HttpStatusCode.BadRequest&&body.RootElement.GetProperty("error").GetString()==pair.Item2,"native "+pair.Item1+" safely classified; fixture details not echoed");
            }
            long before=gated.Receipts.Single().Dispatched;
            using var stream=new StalledBody(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{model=logical})));
            using var content=new StreamContent(stream);
            var pending=gated.Client.PostAsync($"http://127.0.0.1:{borrowed.Port}/v1/completions",content);
            try
            {
                await stream.Blocked.Task.WaitAsync(TimeSpan.FromSeconds(5));
                using var deadline=new CancellationTokenSource();
                var release=gated.ReleaseAsync(deadline.Token);deadline.Cancel();
                await Reject(()=>release,"cancelled drain reports incomplete cleanup",e=>e is AggregateException ae&&ae.Flatten().InnerExceptions.Any(x=>x is OperationCanceledException));
                Check(gated.Receipts[0].Phase=="cleanup-pending"&&gated.Receipts[0].Active==1,"failed drain remains visible with active local request");
                await AssertRefused(borrowed,"failed cleanup keeps the port hold until original release succeeds");
            }
            finally{stream.Resume.TrySetResult();}
            await Reject(()=>pending,"pre-dispatch stalled body observes cancellation after unblock",e=>e is OperationCanceledException);
            Check(gated.Receipts[0].Dispatched==before,"no generation dispatched during failed local drain");
            var r2=(await gated.ReleaseAsync()).Single();
            Check(r2.Outcome=="borrowed-untouched"&&r2.LocalRequestsDrained&&!r2.BorrowedReuseBlocked&&!r2.RemoteQuiescenceProven,"successful retry releases exact local hold without claiming remote quiescence");
        }

        // A setup pins bytes, not just a filename. Replacing a model at an approved path
        // between separate sessions must fail before binding; restoring it allows a new open.
        var replacement=Path.Combine(Path.GetDirectoryName(other)!,"replace-between-sessions.gguf");
        File.Copy(spec.ModelPath,replacement);
        var prior=spec with{Port=Free(),ModelPath=replacement};
        await using(var first=await Open(prior))
            Check((await first.ReleaseAsync()).Single().OwnedExitConfirmed,"original replace-file control releases its child");
        File.Copy(other,replacement,overwrite:true);
        await Reject(async()=>{await using var unexpected=await Open(prior);},"changed file at unchanged path fails the trusted weight pin",e=>e is InvalidDataException);
        File.Copy(spec.ModelPath,replacement,overwrite:true);
        await using(var restored=await Open(prior))
            Check(restored.Receipts.Single().Phase=="ready","explicit restart after restoring verified bytes");

        var wireShape=spec with{Port=Free()};
        await using(var shapeFleet=await Open(wireShape))
        {
            foreach(var shape in new[]{"syntax","array","model-type","oversize"})
            {
                string category=shape=="oversize"?"ResponseTooLarge":"InvalidEnvelope";
                await Reject(()=>Send(shapeFleet,wireShape.Port,new{model=logical,fixture_bad_reply=shape}),
                    "malformed/large native "+shape+" classified without repair or raw payload",
                    e=>e is ModelResponseException m&&m.Category==category&&!m.Message.Contains("fixture detail"));
            }
            Check(shapeFleet.Receipts.Single().Phase=="quarantined","partly read oversized response does not imply remote quiescence");
            Check((await shapeFleet.ReleaseAsync()).Single().OwnedExitConfirmed,"only exact owned exit clears incomplete response hold");
        }

        // Open a verified child, let the fixture exit itself, then observe an independent
        // listener on its old port. Releasing the dead child must never signal that listener.
        var crash=spec with{Port=Free()};
        await using(var first=await Open(crash))
        {
            await Reject(()=>Send(first,crash.Port,new{model=logical,fixture_crash=true}),"fixture child crash is visible",e=>e is HttpRequestException or IOException or OperationCanceledException);
            using var sentinel=new TcpListener(IPAddress.Loopback,crash.Port);
            sentinel.Server.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
            sentinel.Start();
            try
            {
                await Reject(()=>Send(first,crash.Port,new{model=logical}),"dead/quarantined child cannot dispatch to reused port",e=>e is DirectBindingUnavailableException);
                var done=(await first.ReleaseAsync()).Single();
                Check(done.OwnedExitConfirmed&&done.RemoteQuiescenceProven&&sentinel.Server.IsBound,"old-child exit verified and foreign reused listener left bound");
                using var client=new TcpClient();await client.ConnectAsync(IPAddress.Loopback,crash.Port);
                using var accepted=await sentinel.AcceptTcpClientAsync();
                Check(accepted.Connected,"independent listener accepts after original handle release");
            }
            finally{sentinel.Stop();}
        }

        // A cancelled POST to a borrowed service does not tell us when its slot is free.
        // Leave the service alone and keep the ambiguous port blocked across fresh fleets.
        await using(var b=await Open(borrowed))
        {
            File.Delete(spec.ModelPath+".synthetic-dispatched");
            using var stop=new CancellationTokenSource();
            var active=Send(b,borrowed.Port,new{model=logical,fixture_wait=true},stop.Token);await WaitHit(spec.ModelPath);stop.Cancel();
            await Reject(()=>active,"borrowed dispatched request cancellation observed",e=>e is OperationCanceledException);
            var done=(await b.ReleaseAsync()).Single();
            Check(done.LocalRequestsDrained&&!done.RemoteQuiescenceProven&&!done.OwnedExitConfirmed&&done.HadUncertainDispatch&&done.BorrowedReuseBlocked,"borrowed local drain explicitly distinct from remote generation completion");
        }
        await AssertRefused(borrowed,"fresh fleet cannot immediately reuse an uncertain borrowed port");
        Check((await observer.GetStringAsync($"http://127.0.0.1:{borrowed.Port}/health")).Contains("ok"),"uncertain borrowed listener still serves independent health check, not inference evidence");
    }
    static async Task WaitHit(string path)
    {for(int i=0;i<200;i++){if(File.Exists(path+".synthetic-dispatched"))return;await Task.Delay(20);}throw new TimeoutException("Fake server never received the generated request.");}
}
