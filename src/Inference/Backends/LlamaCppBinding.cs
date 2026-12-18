using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fronglet.Inference.Backends;

internal sealed class LlamaCppBinding
{
    const int MaxReply=2*1024*1024, MaxRequest=512*1024;
    readonly ModelProfile profile;
    readonly LlamaCppLaunchSpec spec;
    readonly SemaphoreSlim slots;
    readonly HttpClient wire;
    readonly CancellationTokenSource stop=new();
    readonly object sync=new();
    readonly string alias,secret;
    Process? child;
    FileStream? modelLock,serverLock;
    TaskCompletionSource? idle;
    int entered; bool sealedForRelease,released,uncertain;
    int? slotEvidence,contextEvidence;
    long sent,queueRejected,cancelled;
    string phase="created";
    string? build;
    HashSet<string> rejectedEfforts=new(StringComparer.Ordinal);
    LlamaCppRelease? final;
    public LlamaCppBinding(ModelProfile p,LlamaCppLaunchSpec s)
    {
        profile=p;spec=s;slots=new(p.RequestedBackendParallel);
        // An existing/restarted foreign listener doesn't know this per-process alias. Never use a discovered PID.
        alias=s.Mode=="owned"?"fronglet-session-"+Guid.NewGuid().ToString("N"):p.ApiModelId;
        secret=s.Mode=="owned"?Convert.ToHexString(RandomNumberGenerator.GetBytes(32)):"";
        wire=new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false,ConnectTimeout=TimeSpan.FromSeconds(2)})
            {BaseAddress=new Uri($"http://127.0.0.1:{s.Port}/"),Timeout=Timeout.InfiniteTimeSpan};
        if(secret.Length>0)wire.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",secret);
    }
    public LlamaCppReceipt Receipt()
    {
        lock(sync)return new(spec.Port,spec.Mode,phase,profile.ApiModelId,spec.ModelSha256,spec.TemplateSha256,build,
            slotEvidence,contextEvidence,entered,Interlocked.Read(ref sent),Interlocked.Read(ref queueRejected),Interlocked.Read(ref cancelled));
    }
    static async Task<FileStream> PinAsync(string path,string digest,bool gguf,CancellationToken ct)
    {
        // Advisory on Unix. A borrowed server's already mapped bytes cannot be remotely attested by this API.
        var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous|FileOptions.SequentialScan);
        try
        {
            if(gguf){byte[] magic=new byte[4];await f.ReadExactlyAsync(magic,ct);if(!magic.AsSpan().SequenceEqual("GGUF"u8))throw new InvalidDataException("Not a GGUF file.");f.Position=0;}
            var actual=Convert.ToHexString(await SHA256.HashDataAsync(f,ct));
            if(!actual.Equals(digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException(gguf?"GGUF SHA-256 mismatch.":"Server executable SHA-256 mismatch.");
            return f;
        }
        catch{await f.DisposeAsync();throw;}
    }
    internal async Task OpenAsync(CancellationToken ct,IProgress<ModelLoadProgress>? progress=null,Action<string>? inspectOwnedTemplate=null)
    {
        if(inspectOwnedTemplate!=null && spec.Mode!="owned")throw new InvalidOperationException("Borrowed servers cannot establish a trusted template pin.");
        void Stage(string detail)=>progress?.Report(new("Direct preparation",profile.ApiModelId,detail));
        phase="checking-files";Stage("Hashing and pinning the selected local files…");
        modelLock=await PinAsync(spec.ModelPath,spec.ModelSha256,true,ct);
        if(spec.Mode=="owned")serverLock=await PinAsync(spec.ServerPath,spec.ServerSha256,false,ct);
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(spec.ReadySeconds));
        try
        {
            if(spec.Mode=="owned")
            {
                // Refuse to "recover" ports left occupied by a prior crash. Check again via random alias after launch.
                if(OperatingSystem.IsWindows())
                {
                    // Exclusive rebinding also rejects recently closed TIME_WAIT sockets on Windows.
                    // Refuse actual listeners; child liveness, a random alias and the private key still
                    // verify ownership after the unavoidable check/start race. Never adopt a listener.
                    for(int check=0;;check++)
                    {
                        var listeners=System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                        bool occupied=listeners.Any(e=>e.Port==spec.Port&&(e.Address.Equals(IPAddress.Loopback)||e.Address.Equals(IPAddress.Any)||e.Address.Equals(IPAddress.IPv6Loopback)||e.Address.Equals(IPAddress.IPv6Any)));
                        if(!occupied)break;
                        if(check==5)throw new InvalidOperationException("Selected port is occupied; its existing owner was left untouched.");
                        // Kernel listener removal can trail observed process exit. Wait briefly,
                        // without contacting, adopting, configuring or terminating its owner.
                        await Task.Delay(100,limit.Token);
                    }
                }
                else
                {
                    var probe=new TcpListener(IPAddress.Loopback,spec.Port);
                    try{probe.Server.ExclusiveAddressUse=true;probe.Start();}catch(SocketException ex){throw new InvalidOperationException("Selected port is occupied; its existing owner was left untouched.",ex);}finally{probe.Stop();}
                }
                var cfg=new ProcessStartInfo(Path.GetFullPath(spec.ServerPath))
                    {UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(spec.ServerPath))!,
                     RedirectStandardError=true,RedirectStandardOutput=true};
                // Strip ambient llama-server overrides (including network, prompts, executable tools and model selection).
                foreach(string key in cfg.Environment.Keys.Where(k=>k.StartsWith("LLAMA_",StringComparison.OrdinalIgnoreCase)).ToArray())cfg.Environment.Remove(key);
                cfg.Environment["LLAMA_API_KEY"]=secret;
                foreach(string a in new[]{"--host","127.0.0.1","--port",spec.Port.ToString(),"--model",Path.GetFullPath(spec.ModelPath),"--alias",alias,
                    "--ctx-size",checked(profile.ContextLength*profile.RequestedBackendParallel).ToString(),"--parallel",profile.RequestedBackendParallel.ToString(),
                    "--jinja","--offline","--no-webui","--no-agent","--log-verbosity","0"})cfg.ArgumentList.Add(a);
                var proc=Process.Start(cfg)??throw new InvalidOperationException("Could not start selected server.");
                child=proc; // retain original Process object through verified termination; never adopt by PID
                _=DrainDiscardAsync(proc.StandardError.BaseStream);_=DrainDiscardAsync(proc.StandardOutput.BaseStream);
            }
            phase="waiting-ready";Stage(spec.Mode=="owned"?"Started the selected binary; waiting for its own binding…":"Waiting on the explicitly selected borrowed binding…");
            while(true)
            {
                limit.Token.ThrowIfCancellationRequested();RequireChild();
                try
                {
                    using var health=await GetAsync("health",limit.Token);
                    if(health.RootElement.GetProperty("status").GetString()=="ok")break;
                }catch(HttpRequestException e)when(e.StatusCode is null or HttpStatusCode.ServiceUnavailable){}
                await Task.Delay(100,limit.Token);
            }
            Stage("Checking exact alias, path, context, slots and effective template…");
            await VerifyAsync(limit.Token,inspectOwnedTemplate);RequireChild();
            lock(sync)phase=inspectOwnedTemplate==null?"ready":"template-inspected";
            progress?.Report(new(inspectOwnedTemplate==null?"Verified":"Pin observed",profile.ApiModelId,inspectOwnedTemplate==null?"Selected binding verified.":"Owned pin measured; awaiting explicit approval."));
        }
        catch(OperationCanceledException)when(!ct.IsCancellationRequested)
        {throw new TimeoutException("Direct server readiness deadline expired.");}
    }
    static async Task DrainDiscardAsync(Stream stream)
    {try{await stream.CopyToAsync(Stream.Null);}catch(IOException){}catch(ObjectDisposedException){}}
    void RequireChild()
    {
        if(spec.Mode=="owned"&&(child==null||child.HasExited))throw new InvalidOperationException("The selected owned llama-server exited or is unavailable; no substitute was contacted.");
    }
    async Task<JsonDocument> GetAsync(string route,CancellationToken ct)
    {
        using var req=new HttpRequestMessage(HttpMethod.Get,route);using var res=await wire.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
        res.EnsureSuccessStatusCode();return JsonDocument.Parse(await BoundedAsync(res.Content,MaxReply,ct));
    }
    async Task VerifyAsync(CancellationToken ct,Action<string>? inspectOwnedTemplate=null)
    {
        using var models=await GetAsync("v1/models",ct);
        var data=models.RootElement.GetProperty("data");
        if(data.ValueKind!=JsonValueKind.Array||data.GetArrayLength()!=1||data[0].GetProperty("id").GetString()!=alias)
            throw new InvalidDataException("Server alias mismatch: no substitute, router or previous instance accepted.");
        using var props=await GetAsync("props",ct);var v=props.RootElement;
        string? reported=v.GetProperty("model_path").GetString();
        if(reported==null||!Path.IsPathFullyQualified(reported)||!string.Equals(Path.GetFullPath(reported),Path.GetFullPath(spec.ModelPath),OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))
            throw new InvalidDataException("The native server does not report the exact absolute local model path.");
        int n=v.GetProperty("total_slots").GetInt32(),ctx=v.GetProperty("default_generation_settings").GetProperty("n_ctx").GetInt32();
        if(n!=profile.RequestedBackendParallel||ctx!=profile.ContextLength)throw new InvalidDataException("Observed slot count/per-slot context differs from explicit settings.");
        string template=v.GetProperty("chat_template").GetString()??"";
        string effectiveDigest=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(template)));
        if(template.Length==0||(inspectOwnedTemplate==null&&!effectiveDigest.Equals(spec.TemplateSha256,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Declared native prompt template digest mismatch.");
        if(v.TryGetProperty("is_sleeping",out var sleeping)&&sleeping.ValueKind==JsonValueKind.True)throw new InvalidDataException("Expected a loaded model, not a sleeping server.");
        var no=new HashSet<string>(StringComparer.Ordinal);
        if(v.TryGetProperty("chat_template_caps",out var caps)&&caps.ValueKind==JsonValueKind.Object&&
           caps.TryGetProperty("reasoning_effort_rejected",out var incompatible)&&incompatible.ValueKind==JsonValueKind.Array)
            foreach(var e in incompatible.EnumerateArray())if(e.ValueKind==JsonValueKind.String)no.Add(e.GetString()!);
        if(ModelRequestPolicy.ResponseModeFor(profile)!="qwen_direct" && no.Contains(profile.EnableThinking?"low":"none"))
            throw new ModelResponseException("UnsupportedSetting","transport","This template rejects the selected Thinking setting; the saved preference was not changed.");
        // Only a private freshly owned process may provide an initial pin. Checks above include random
        // per-process alias, exact local file, boot flags, context and liveness. No client escapes this path.
        if(inspectOwnedTemplate!=null){RequireChild();inspectOwnedTemplate(effectiveDigest);}
        lock(sync){slotEvidence=n;contextEvidence=ctx;rejectedEfforts=no;build=v.TryGetProperty("build_info",out var b)?b.GetString():null;}
    }
    internal void RequireCompatibleThinking(ModelProfile selected)
    {
        if(ModelRequestPolicy.ResponseModeFor(selected)!="qwen_direct")
            lock(sync)if(rejectedEfforts.Contains(selected.EnableThinking?"low":"none"))
                throw new ModelResponseException("UnsupportedSetting","transport","This template rejects the selected Thinking setting; the saved preference was not changed.");
    }
    static async Task<byte[]> BoundedAsync(HttpContent content,int cap,CancellationToken ct)
    {
        if(content.Headers.ContentLength>cap)throw new InvalidDataException("Direct API payload exceeds limit.");
        using var ms=new MemoryStream();using var source=await content.ReadAsStreamAsync(ct);var buf=new byte[8192];
        int n;while((n=await source.ReadAsync(buf,ct))>0){if(ms.Length+n>cap)throw new InvalidDataException("Direct API payload exceeds limit.");ms.Write(buf,0,n);}
        return ms.ToArray();
    }
    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken caller)
    {
        lock(sync)
        {
            if(sealedForRelease||uncertain||phase!="ready")throw new InvalidOperationException("Direct binding stopped or quarantined; no new generation dispatched.");
            if(entered>=profile.RequestedBackendParallel+32){Interlocked.Increment(ref queueRejected);throw new ModelResponseException("QueueFull","admission","Direct backend queue is full.");}
            if(entered++==0)idle=new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(caller,stop.Token);
        bool slot=false,dispatched=false;
        try
        {
            var route=req.RequestUri!.AbsolutePath;RequireChild();
            if(req.Method==HttpMethod.Get&&route=="/v1/models")
            {
                using var d=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);d.CancelAfter(TimeSpan.FromSeconds(5));await VerifyAsync(d.Token);
                return Json(HttpStatusCode.OK,JsonSerializer.SerializeToUtf8Bytes(new{data=new[]{new{id=profile.ApiModelId}}}));
            }
            if(req.Method!=HttpMethod.Post||route is not ("/v1/chat/completions" or "/v1/completions")||req.Content==null)throw new InvalidOperationException("Unsupported direct API route.");
            // LocalInferenceProvider already reserves the shared binding before starting its HTTP timer. This is a separate
            // bounded guard for direct callers/concurrent probes, never an unbounded load wait on the simulation thread.
            if(!(slot=await slots.WaitAsync(TimeSpan.FromSeconds(spec.QueueSeconds),lifetime.Token))){Interlocked.Increment(ref queueRejected);throw new ModelResponseException("QueueExpired","admission","Direct backend admission expired before generation.");}
            lock(sync)if(uncertain||sealedForRelease)throw new InvalidOperationException("Direct binding was quarantined or stopped while waiting.");
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(profile.RequestTimeoutSeconds));
            var ct=timeout.Token;RequireChild();
            if(spec.Mode=="borrowed")await VerifyAsync(ct); // trusted local daemon identity/properties may drift between calls
            var obj=JsonNode.Parse(await BoundedAsync(req.Content,MaxRequest,ct)) as JsonObject??throw new InvalidDataException("Expected completion object.");
            if(obj["model"]?.GetValue<string>()!=profile.ApiModelId||obj["stream"]?.GetValue<bool>()==true)throw new InvalidDataException("Streaming or substituted request is outside the direct contract.");
            if(obj["reasoning_effort"] is JsonValue effort && effort.TryGetValue<string>(out var level))
                lock(sync)if(rejectedEfforts.Contains(level))throw new ModelResponseException("UnsupportedSetting","transport","The selected template rejects this reasoning setting; the preference was not changed.");
            obj["model"]=alias;obj["cache_prompt"]=false; // complete per-actor context each call; never restore a slot/file
            using var post=new HttpRequestMessage(HttpMethod.Post,route){Content=new StringContent(obj.ToJsonString(),Encoding.UTF8,"application/json")};
            dispatched=true;Interlocked.Increment(ref sent);
            using var response=await wire.SendAsync(post,HttpCompletionOption.ResponseHeadersRead,ct);
            byte[] raw=await BoundedAsync(response.Content,MaxReply,ct);
            if(!response.IsSuccessStatusCode)return SafeError(response.StatusCode,raw);
            var answer=JsonNode.Parse(raw) as JsonObject??throw new InvalidDataException("Expected non-streaming completion envelope.");
            if(answer["model"]?.GetValue<string>()!=alias)throw new ModelResponseException("ModelMismatch","transport","Direct completion came from a different model.");
            answer["model"]=profile.ApiModelId; // only undo our per-child alias. Usage, choices and finish reasons untouched.
            return Json(response.StatusCode,Encoding.UTF8.GetBytes(answer.ToJsonString()));
        }
        catch(Exception ex)when(dispatched && ex is OperationCanceledException or HttpRequestException or IOException)
        {
            // HTTP cancellation/disconnect isn't evidence the daemon's slot is free. Do not retry on an uncertain binding.
            lock(sync){uncertain=true;if(!sealedForRelease)phase="quarantined";}Interlocked.Increment(ref cancelled);throw;
        }
        finally
        {
            if(slot)slots.Release();lock(sync){if(--entered==0)idle?.TrySetResult();}
        }
    }
    static HttpResponseMessage SafeError(HttpStatusCode code,byte[] content)
    {
        // Preserve the existing failure classifier without echoing user prompts or paths from arbitrary server errors.
        var message="Direct server rejected the request.";
        try
        {
            using var e=JsonDocument.Parse(content);var d=e.RootElement;
            if(d.ValueKind==JsonValueKind.Object&&d.TryGetProperty("error",out var x))
            {
                string raw=x.ValueKind==JsonValueKind.String?x.GetString()??"":x.ValueKind==JsonValueKind.Object&&x.TryGetProperty("message",out var y)&&y.ValueKind==JsonValueKind.String?y.GetString()??"":"";
                string norm=raw.ToLowerInvariant();
                if(norm.Contains("context")&&(norm.Contains("exceed")||norm.Contains("too long")))message="Context size exceeded.";
                else if(norm.Contains("kv")&&(norm.Contains("allocat")||norm.Contains("space")))message="KV allocation failed.";
            }
        }
        catch(JsonException){}
        return Json(code,JsonSerializer.SerializeToUtf8Bytes(new{error=message}));
    }
    static HttpResponseMessage Json(HttpStatusCode code,byte[] content)
    {
        var result=new HttpResponseMessage(code){Content=new ByteArrayContent(content)};
        result.Content.Headers.ContentType=new MediaTypeHeaderValue("application/json");return result;
    }
    public void Seal()
    {
        bool cancel=false;
        lock(sync){if(!sealedForRelease){sealedForRelease=true;phase="draining";cancel=true;}}
        if(cancel)stop.Cancel();
    }
    public async Task<LlamaCppRelease> ReleaseAsync(CancellationToken token)
    {
        if(released)return final!;Seal();
        Task wait;lock(sync)wait=entered==0?Task.CompletedTask:idle!.Task;
        // A failed/cancelled drain retains the original process handle and can be retried.
        await wait.WaitAsync(TimeSpan.FromSeconds(10),token);
        bool hadChild=child!=null;
        if(child!=null)
        {
            if(!child.HasExited){try{child.Kill(entireProcessTree:false);}catch(InvalidOperationException)when(child.HasExited){}}
            await child.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(8),token);
            child.Dispose();child=null;
        }
        wire.Dispose();modelLock?.Dispose();serverLock?.Dispose();
        var outcome=spec.Mode=="borrowed"?"borrowed-untouched":hadChild?"owned-exited":"no-process-started";
        lock(sync){released=true;phase=outcome;final=new(spec.Port,spec.Mode,outcome,hadChild);return final;}
    }
}
