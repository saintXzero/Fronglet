using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Inference.Backends;

internal static class V004DirectPeerChecks
{
    // Tests the public provider using an independently started borrowed HTTP fixture, not model weights or GPU execution.
    internal static async Task RunAsync(Action<bool,string> check)
    {
        int port;using(var picker=new TcpListener(IPAddress.Loopback,0)){picker.Start();port=((IPEndPoint)picker.LocalEndpoint).Port;}
        string path=Path.Combine(Path.GetTempPath(),"fronglet-a2-"+Guid.NewGuid().ToString("N")+".gguf");
        var bytes=Encoding.UTF8.GetBytes("GGUFfixture:A2");await File.WriteAllBytesAsync(path,bytes);
        try
        {
            using var server=new HttpListener();server.Prefixes.Add($"http://127.0.0.1:{port}/");server.Start();
            using var stop=new CancellationTokenSource();
            const string model="a2-scripted-fixture", template="a2-independent-fixture-template";int mode=0,actualPosts=0;
            async Task Serve()
            {
                while(!stop.IsCancellationRequested)
                {
                    HttpListenerContext x;
                    try{x=await server.GetContextAsync();}catch(HttpListenerException)when(stop.IsCancellationRequested){return;}
                    catch(ObjectDisposedException)when(stop.IsCancellationRequested){return;}
                    try
                    {
                        string route=x.Request.Url!.AbsolutePath;string body;
                        if(route=="/health")body="""{"status":"ok"}""";
                        else if(route=="/v1/models")body=JsonSerializer.Serialize(new{data=new[]{new{id=model}}});
                        else if(route=="/props")body=JsonSerializer.Serialize(new{model_path=path,total_slots=1,
                            default_generation_settings=new{n_ctx=8192},chat_template=template,build_info="a2-fixture"});
                        else if(route=="/v1/chat/completions"&&x.Request.HttpMethod=="POST")
                        {
                            using var req=await JsonDocument.ParseAsync(x.Request.InputStream);
                            if(req.RootElement.GetProperty("model").GetString()!=model||req.RootElement.GetProperty("cache_prompt").GetBoolean())
                                throw new InvalidOperationException("The selected binding changed.");
                            Interlocked.Increment(ref actualPosts);
                            body=Volatile.Read(ref mode) switch
                            {
                                1=>"private-fixture malformed envelope",2=>"[]",3=>"""{"model":42}""",
                                _=>JsonSerializer.Serialize(new{model,choices=new[]{new{finish_reason="stop",message=new{content="{\"action\":\"wait\"}"}}},usage=new{prompt_tokens=7,completion_tokens=2}})
                            };
                        }
                        else{body="{}";x.Response.StatusCode=404;}
                        var raw=Encoding.UTF8.GetBytes(body);x.Response.ContentLength64=raw.Length;await x.Response.OutputStream.WriteAsync(raw);
                    }
                    finally{x.Response.Close();}
                }
            }
            var serving=Serve();
            try
            {
                var g=new ModelProfile{RegistryId="ground-default",ApiModelId=model,ContextLength=8192,ConcurrencyLimit=1};
                var s=g with{RegistryId="sun-default",EnableThinking=true,ReasoningTokenBudget=32};
                var spec=new LlamaCppLaunchSpec{Mode="borrowed",RegistryId=g.RegistryId,ApiModelId=model,Port=port,ModelPath=path,
                    ModelSha256=Convert.ToHexString(SHA256.HashData(bytes)),TemplateSha256=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(template)))};
                var original=System.Text.Json.JsonSerializer.Serialize(new[]{g,s});
                await using var fleet=await LlamaCppFleet.OpenAsync([g,s],[spec,spec with{RegistryId=s.RegistryId}],default);
                var p=new LocalInferenceProvider(fleet){RequireFullAllowance=true};
                await p.ValidateAsync(default);
                check(p.ObserveBindings().All(b=>b.Ownership=="borrowed"&&b.ContextLength==8192&&b.BackendSlots==1)&&fleet.Receipts.Single().Dispatched==0,
                    "both profiles observe one verified borrowed slot and context; discovery is not inference");
                foreach(var profile in new[]{g,s})
                {
                    var c=new DecisionContext(Guid.NewGuid(),Guid.NewGuid(),0,30,95,default,null,default,ModelProfile:profile.RegistryId);
                    var result=await p.DecideAsync(c,default);
                    check(result.Action=="wait"&&p.LastRequestBudget?.ContextObserved==true&&p.LastRequestBudget.ThinkingRequested==profile.EnableThinking,
                        "accepted synthetic decision preserves observed context and selected Thinking: "+profile.RegistryId);
                }
                check(fleet.Receipts.Single().Dispatched==2&&p.HttpRequests==2&&p.Retries==0&&p.ReasoningTokens==null&&p.TotalOutputTokens==4&&
                    System.Text.Json.JsonSerializer.Serialize(new[]{g,s})==original,"two exact gateway dispatches; unknown reasoning stays unknown and selected profiles are byte-stable");
                for(int malformed=1;malformed<=3;malformed++)
                {
                    Volatile.Write(ref mode,malformed);
                    // Deliberate new client for independent failure arms; it cannot change the active fleet.
                    var arm=new LocalInferenceProvider(fleet);
                    string? category=null;
                    try{await arm.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,95,default,null,default),default);}
                    catch(ModelResponseException e)when(!e.Message.Contains("private-fixture")){category=e.Category;}
                    check(category=="InvalidEnvelope"&&arm.Completed==0&&arm.Retries==0&&arm.HttpRequests==1&&
                        Volatile.Read(ref actualPosts)==malformed+2,"malformed native shape "+malformed+" rejected once at the real gateway with no raw-body echo");
                }
                var rel=(await fleet.ReleaseAsync()).Single();
                string? oldOutcome=null;try{await p.DecideAsync(new(Guid.NewGuid(),Guid.NewGuid(),0,30,95,default,null,default),default);}
                catch(ModelResponseException e){oldOutcome=e.Category;}
                check(oldOutcome=="BindingUnavailable"&&p.HttpRequests==2&&p.ObserveBindings().All(b=>b.Ownership=="direct / not ready"&&b.BackendSlots==null)&&
                    p.EffectiveBackend.All(b=>b.ParallelPredictions==null),"old provider cannot claim live slots or spend a dispatch after the fleet has released");
                bool refused=false;try{_=new LocalInferenceProvider(fleet);}catch(InvalidOperationException){refused=true;}
                using var observer=new HttpClient(new HttpClientHandler{UseProxy=false});
                check(refused&&rel.Outcome=="borrowed-untouched"&&rel.LocalRequestsDrained&&!rel.RemoteQuiescenceProven&&
                      (await observer.GetStringAsync($"http://127.0.0.1:{port}/health")).Contains("ok"),
                      "released fleet refused for a new provider while independently owned fixture remains alive");
            }
            finally{stop.Cancel();server.Stop();await serving;}
        }
        finally{File.Delete(path);}
    }
}
