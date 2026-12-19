using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Inference.Backends;

// Independent reviewer, not an actual inference service. Only ephemeral loopback
// listeners with synthetic file/response bytes; no model discovery or borrowed process controls.
var root=Directory.CreateTempSubdirectory("fronglet-b1-");
int checks=0;
void Need(bool yes,string tag){if(!yes)throw new InvalidOperationException(tag);checks++;Console.WriteLine("PASS "+tag);}
async Task Throws<T>(Func<Task> call,string tag) where T:Exception
{try{await call();}catch(T){Need(true,tag);return;}throw new Exception("expected rejection: "+tag);}
string Sha(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
try
{
    var store=new DirectBackendSetupStore(Path.Combine(root.FullName,"machine"));
    var auto=V004Selection.ParseCli([]);
    Need(auto.Route(store)==V004BackendRoute.DirectSetupRequired&&!Directory.Exists(Path.Combine(root.FullName,"machine")),"unopened install selects local setup without a disk write");
    store.UseBionic();
    var machineFile=Path.Combine(root.FullName,"machine","direct-setups-v1.json");
    byte[] initial=File.ReadAllBytes(machineFile);
    Need(auto.Route(store)==V004BackendRoute.Bionic,"owner-selected compatibility survives reopen");
    var sidecar=Path.Combine(root.FullName,"fixtures with é.json");
    var cli=V004Selection.ParseCli(["--llama-cpp-spec="+sidecar]);
    Need(cli.Route(store)==V004BackendRoute.DirectSidecar&&!File.Exists(sidecar),"CLI sidecar overrides stored compatibility without opening files");
    var p=new ModelProfile{RegistryId="ground-default",ApiModelId="test-ground",ContextLength=2048,ConcurrencyLimit=1,BackendParallelPredictions=1,RequestTimeoutSeconds=8};
    ModelProfile[] profiles=[p,p with {RegistryId="sun-default",ApiModelId="test-sun"}];
    var origin=JsonSerializer.Serialize(profiles);
    await Throws<FileNotFoundException>(()=>Task.FromResult(cli.ResolveDirect(profiles,store)),"missing sidecar fails closed; existing compatibility is not used");

    var locks=new[] { new Fixture(root.FullName,"a",p),new Fixture(root.FullName,"b",profiles[1]) };
    await using var a=locks[0];await using var b=locks[1];
    LlamaCppLaunchSpec Spec(Fixture s,ModelProfile x)=>new(){
       RegistryId=x.RegistryId,ApiModelId=x.ApiModelId,Mode="borrowed",Port=s.Port,
       ModelPath=s.Model,ModelSha256=Sha(File.ReadAllBytes(s.Model)),TemplateSha256=Sha(Encoding.UTF8.GetBytes(s.Template)),ReadySeconds=4,QueueSeconds=1};
    LlamaCppLaunchSpec[] specs=[Spec(a,p),Spec(b,profiles[1])];
    File.WriteAllBytes(sidecar,JsonSerializer.SerializeToUtf8Bytes(specs));
    var chosen=cli.ResolveDirect(profiles,store);
    Need(chosen.Specs.SequenceEqual(specs)&&chosen.Profiles.SequenceEqual(profiles)&&
        !ReferenceEquals(chosen.Profiles[0],profiles[0])&&File.ReadAllBytes(machineFile).SequenceEqual(initial),"explicit direct mapping yields cloned profiles and leaves persistent legacy selection untouched");
    await using var f=await LlamaCppFleet.OpenAsync(chosen.Profiles,chosen.Specs,default);
    Need(f.Receipts.Count==2&&a.Posts==0&&b.Posts==0,"two distinct exact borrowed resources open without inference");
    Task<HttpResponseMessage> Post(Fixture s,ModelProfile x,CancellationToken cancel=default)=>
        f.Client.PostAsJsonAsync($"http://127.0.0.1:{s.Port}/v1/completions",new{model=x.ApiModelId},cancel);
    a.Drift=true;
    await Throws<InvalidDataException>(()=>Post(a,p),"changed reported context rejects the request before dispatch");
    Need(a.Posts==0&&f.Receipts.Single(x=>x.Port==a.Port).Dispatched==0,"drift rejection dispatches no POST");
    a.Drift=false;
    using (var ok=await Post(a,p))Need(ok.IsSuccessStatusCode&&a.Posts==1,"same binding remains usable after a pre-dispatch validation failure is corrected");
    a.Hold=true;
    using var cancel=new CancellationTokenSource();
    var stalled=Post(a,p,cancel.Token);
    await a.Started.Task.WaitAsync(TimeSpan.FromSeconds(4));cancel.Cancel();
    await Throws<OperationCanceledException>(()=>stalled,"observed remote POST really preceded cancellation");
    Need(f.Receipts.Single(x=>x.Port==a.Port).Phase=="quarantined","only the uncertain borrowed binding is quarantined");
    using(var ok=await Post(b,profiles[1]))Need(ok.IsSuccessStatusCode&&b.Posts==1,"unaffected second binding can still complete on its own resource");
    var r=await Task.WhenAll(f.ReleaseAsync(),f.ReleaseAsync());
    Need(r[0].SequenceEqual(r[1])&&r[0].Count==2,"concurrent release is idempotent across both exact bindings");
    Need(r[0].Single(x=>x.Port==a.Port) is {LocalRequestsDrained:true,BorrowedReuseBlocked:true,HadUncertainDispatch:true,OwnedExitConfirmed:false,RemoteQuiescenceProven:false},"local drain does not claim remote cancellation or exit");
    Need(r[0].Single(x=>x.Port==b.Port) is {LocalRequestsDrained:true,BorrowedReuseBlocked:false,HadUncertainDispatch:false,OwnedExitConfirmed:false,RemoteQuiescenceProven:false},"clean sibling is not quarantined");
    await Throws<InvalidOperationException>(async()=>{await using var retry=await LlamaCppFleet.OpenAsync(profiles,specs,default);},"a new automatic borrowed session cannot clear the uncertain-port hold");
    using var observer=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(3)};
    foreach(var service in locks)
      Need(await observer.GetStringAsync($"http://127.0.0.1:{service.Port}/health")=="{\"status\":\"ok\"}","borrowed fixture still responds after release");
    Need(origin==JsonSerializer.Serialize(profiles)&&initial.SequenceEqual(File.ReadAllBytes(machineFile)),"all operations leave both original portable profiles and stored selection untouched");
    Console.WriteLine("B1_INDEPENDENT_OK checks="+checks+" syntheticOnly=true");
}
finally {root.Delete(true);}

sealed class Fixture:IAsyncDisposable
{
    public readonly string Template="B1 synthetic";public readonly string Model;public readonly int Port;
    readonly string id;readonly TcpListener listener=new(IPAddress.Loopback,0);readonly CancellationTokenSource stop=new();readonly Task loop;
    public volatile bool Drift,Hold;int calls;public int Posts=>Volatile.Read(ref calls);
    public readonly TaskCompletionSource Started=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public Fixture(string root,string name,ModelProfile p){id=p.ApiModelId;Model=Path.Combine(root,name+".gguf");
        File.WriteAllText(Model,"GGUF synthetic B1 "+name);listener.Start();Port=((IPEndPoint)listener.LocalEndpoint).Port;loop=Run();}
    async Task Run(){try{while(!stop.IsCancellationRequested){var c=await listener.AcceptTcpClientAsync(stop.Token);_ = Handle(c);}}
        catch(OperationCanceledException)when(stop.IsCancellationRequested){}catch(SocketException)when(stop.IsCancellationRequested){}}
    async Task Handle(TcpClient c){using(c)try{
        var stream=c.GetStream();using var reader=new StreamReader(stream,Encoding.ASCII,leaveOpen:true);
        var req=(await reader.ReadLineAsync(stop.Token))??""; string? line;
        do{line=await reader.ReadLineAsync(stop.Token);}while(!string.IsNullOrEmpty(line));
        var target=req.Split(' ')[1];string body;
        if(target=="/health")body="{\"status\":\"ok\"}";
        else if(target=="/v1/models")body=JsonSerializer.Serialize(new{data=new[]{new{id}}});
        else if(target=="/props")body=JsonSerializer.Serialize(new{model_path=Model,total_slots=1,default_generation_settings=new{n_ctx=Drift?4096:2048},chat_template=Template,build_info="B1-fixture"});
        else if(target=="/v1/completions"&&req.StartsWith("POST ")){Interlocked.Increment(ref calls);if(Hold){Started.TrySetResult();await Task.Delay(Timeout.Infinite,stop.Token);} body=JsonSerializer.Serialize(new{model=id,choices=new[]{new{text="fixture",finish_reason="stop"}}});}
        else throw new IOException("unexpected fixture route");
        var data=Encoding.UTF8.GetBytes(body);var header=Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {data.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header,stop.Token);await stream.WriteAsync(data,stop.Token);
    }catch(Exception e)when(e is IOException or OperationCanceledException or ObjectDisposedException or SocketException){}}
    public async ValueTask DisposeAsync(){stop.Cancel();listener.Stop();await loop;stop.Dispose();}
}
