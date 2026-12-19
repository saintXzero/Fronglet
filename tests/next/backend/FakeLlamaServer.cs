using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fronglet.BackendContractTests;

// Synthetic loopback only. Owned Windows children use ordinary TCP like llama-server,
// not HTTP.sys, whose kernel listener can outlive a terminated HttpListener process.
public static class FakeLlamaServer
{
    internal const string Template="fixture:{% for m in messages %}{{m.content}}{% endfor %}";
    public static async Task<int> MainLoop(string[] args)
    {
        string Arg(string key)=>args[Array.IndexOf(args,key)+1];
        var path=Arg("--model");if(!File.ReadAllText(path).StartsWith("GGUFfixture:",StringComparison.Ordinal))return 3;
        var alias=Arg("--alias");var port=int.Parse(Arg("--port"));var slots=int.Parse(Arg("--parallel"));var total=int.Parse(Arg("--ctx-size"));
        if(Arg("--host")!="127.0.0.1"||!args.Contains("--offline")||!args.Contains("--no-agent")||!args.Contains("--jinja")||!args.Contains("--no-webui"))return 4;
        string? secret=Environment.GetEnvironmentVariable("LLAMA_API_KEY");
        if(OperatingSystem.IsWindows())
        {
            var tcp=new TcpListener(IPAddress.Loopback,port);
            tcp.Server.ExclusiveAddressUse=false;
            tcp.Server.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.ReuseAddress,true);
            tcp.Start();
            try{while(true){var client=await tcp.AcceptTcpClientAsync();_=HandleTcp(client,path,alias,slots,total/slots,secret);}}
            finally{tcp.Stop();}
        }
        using var listener=new HttpListener();listener.Prefixes.Add($"http://127.0.0.1:{port}/");listener.Start();
        await Serve(listener,path,alias,slots,total/slots,secret);return 0;
    }
    internal static async Task Serve(HttpListener listener,string path,string alias,int slots,int ctx,string? secret,CancellationToken stop=default)
    {
        while(listener.IsListening&&!stop.IsCancellationRequested)
        {
            HttpListenerContext x;
            try{x=await listener.GetContextAsync();}catch(Exception)when(stop.IsCancellationRequested||!listener.IsListening){return;}
            _=Handle(x,path,alias,slots,ctx,secret);
        }
    }
    static async Task<(int Code,byte[] Bytes)> Reply(string route,string method,string? auth,byte[] payload,string path,string alias,int slots,int ctx,string? secret)
    {
        object body;int code=200;
        if(secret!=null&&auth!="Bearer "+secret){code=401;body=new{error="Test auth"};}
        else if(route=="/health")body=new{status="ok"};
        else if(route=="/props")body=new{model_path=path,total_slots=slots,default_generation_settings=new{n_ctx=ctx},chat_template=Template,chat_template_caps=new{reasoning_effort_rejected=Path.GetFileName(path)=="reject-low.fixture.gguf"?new[]{"synthetic-rejected","low"}:new[]{"synthetic-rejected"}},build_info="fixture-not-a-llama-build",is_sleeping=false};
        else if(route=="/v1/models")body=new{data=new[]{new{id=alias}}};
        else if(method=="POST"&&route is "/v1/chat/completions" or "/v1/completions")
        {
            var j=JsonNode.Parse(payload)!.AsObject();
            if(j["model"]?.GetValue<string>()!=alias||j["cache_prompt"]?.GetValue<bool>()!=false){code=400;body=new{error="Incorrect binding/cache contract"};}
            else if(j["fixture_bad_reply"]?.GetValue<string>() is {} shape)
            {
                return(200,shape switch
                {
                    "syntax"=>"non-json fixture detail"u8.ToArray(),
                    "array"=>"[]"u8.ToArray(),
                    "model-type"=>"{\"model\":123}"u8.ToArray(),
                    "oversize"=>new byte[2*1024*1024+1],
                    _=>throw new InvalidOperationException("Unknown test shape.")
                });
            }
            else if(j["fixture_error"]?.GetValue<string>() is {} fault)
            {
                code=400;
                body=fault switch
                {
                    "ctx"=>new{error=new{type="exceed_context_size_error",message="redacted fixture detail"}},
                    "kv"=>new{code="kv_cache_full",message="redacted fixture detail"},
                    "thinking"=>new{error="reasoning_effort is not supported (redacted fixture detail)"},
                    _=>(object)new{error=new{message="redacted fixture detail"}}
                };
            }
            else
            {
                // Only this test apphost, never an external/borrowed process, may simulate its own crash.
                if(secret!=null && j["fixture_crash"]?.GetValue<bool>()==true)Environment.Exit(67);
                if(j["fixture_wait"]?.GetValue<bool>()==true){File.WriteAllText(path+".synthetic-dispatched","yes");await Task.Delay(2500);}
                body=new{model=j["fixture_wrong"]!=null?"substitute":alias,choices=new[]{new{message=new{content="{\"action\":\"wait\"}"},finish_reason="stop"}},usage=new{prompt_tokens=7,completion_tokens=2},fixture_echo=new{messages=j["messages"]?.DeepClone(),reasoning_effort=j["reasoning_effort"]?.DeepClone(),chat_template_kwargs=j["chat_template_kwargs"]?.DeepClone(),max_tokens=j["max_tokens"]?.DeepClone()}};
            }
        }
        else{code=404;body=new{error="not a fixture route"};}
        return(code,JsonSerializer.SerializeToUtf8Bytes(body));
    }
    static async Task Handle(HttpListenerContext x,string path,string alias,int slots,int ctx,string? secret)
    {
        try
        {
            using var input=new MemoryStream();await x.Request.InputStream.CopyToAsync(input);
            var reply=await Reply(x.Request.Url!.AbsolutePath,x.Request.HttpMethod,x.Request.Headers["Authorization"],input.ToArray(),path,alias,slots,ctx,secret);
            x.Response.StatusCode=reply.Code;x.Response.ContentLength64=reply.Bytes.Length;x.Response.ContentType="application/json";
            await x.Response.OutputStream.WriteAsync(reply.Bytes);
        }
        catch(Exception e)when(e is HttpListenerException or IOException or ObjectDisposedException){}
        finally{try{x.Response.Close();}catch(Exception e)when(e is ObjectDisposedException or HttpListenerException or IOException){}}
    }
    static async Task HandleTcp(TcpClient client,string path,string alias,int slots,int ctx,string? secret)
    {
        using(client)
        try
        {
            using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(15));var ct=stop.Token;
            using var stream=client.GetStream();using var header=new MemoryStream();byte[] one=new byte[1];int marker=0;
            while(marker<4)
            {
                await stream.ReadExactlyAsync(one,ct);header.WriteByte(one[0]);
                if(header.Length>16384)throw new IOException("Fixture header too large.");
                marker=one[0]==(byte)"\r\n\r\n"[marker]?marker+1:one[0]=='\r'?1:0;
            }
            var lines=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n");var request=lines[0].Split(' ');
            var fields=lines.Skip(1).Where(l=>l.Contains(':')).Select(l=>l.Split(':',2)).ToDictionary(v=>v[0].Trim(),v=>v[1].Trim(),StringComparer.OrdinalIgnoreCase);
            int length=fields.TryGetValue("Content-Length",out var text)?int.Parse(text):0;
            if(length<0||length>512*1024||fields.ContainsKey("Transfer-Encoding"))throw new IOException("Unsupported fixture body.");
            byte[] body=new byte[length];if(length>0)await stream.ReadExactlyAsync(body,ct);
            var reply=await Reply(request[1],request[0],fields.GetValueOrDefault("Authorization"),body,path,alias,slots,ctx,secret);
            byte[] prefix=Encoding.ASCII.GetBytes($"HTTP/1.1 {reply.Code} Fixture\r\nContent-Type: application/json\r\nContent-Length: {reply.Bytes.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(prefix,ct);await stream.WriteAsync(reply.Bytes,ct);
        }
        catch(Exception e)when(e is IOException or SocketException or ObjectDisposedException or OperationCanceledException){}
    }
}
