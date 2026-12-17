using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Fronglet.BackendContractTests;

// Threaded synthetic HTTP contract fixture. Requires a synthetic GGUF marker, runs only on IPv4 loopback.
// No native inference, credentials from outside this test, provider performance, or device/VRAM data.
public static class FakeLlamaServer
{
    internal const string Template="fixture:{% for m in messages %}{{m.content}}{% endfor %}";
    public static async Task<int> MainLoop(string[] args)
    {
        string Arg(string key)=>args[Array.IndexOf(args,key)+1];
        var path=Arg("--model");if(!File.ReadAllText(path).StartsWith("GGUFfixture:",StringComparison.Ordinal))return 3;
        var alias=Arg("--alias");var port=int.Parse(Arg("--port"));var slots=int.Parse(Arg("--parallel"));var total=int.Parse(Arg("--ctx-size"));
        // Marker verifies working launch args (exact paths incl spaces, bounded parallelism, no shell, offline).
        if(Arg("--host")!="127.0.0.1"||!args.Contains("--offline")||!args.Contains("--no-agent")||!args.Contains("--jinja")||!args.Contains("--no-webui"))return 4;
        using var listener=new HttpListener();listener.Prefixes.Add($"http://127.0.0.1:{port}/");listener.Start();
        await Serve(listener,path,alias,slots,total/slots,Environment.GetEnvironmentVariable("LLAMA_API_KEY"));return 0;
    }
    internal static async Task Serve(HttpListener listener,string path,string alias,int slots,int ctx,string? secret)
    {
        while(listener.IsListening)
        {
            HttpListenerContext x;
            try{x=await listener.GetContextAsync();}catch(Exception)when(!listener.IsListening){return;}
            _=Handle(x,path,alias,slots,ctx,secret);
        }
    }
    static async Task Handle(HttpListenerContext x,string path,string alias,int slots,int ctx,string? secret)
    {
        try
        {
            object body;
            if(secret!=null && x.Request.Headers["Authorization"]!="Bearer "+secret){x.Response.StatusCode=401;body=new{error="Test auth"};}
            else if(x.Request.Url!.AbsolutePath=="/health"){body=new{status="ok"};}
            else if(x.Request.Url.AbsolutePath=="/props")body=new{model_path=path,total_slots=slots,default_generation_settings=new{n_ctx=ctx},chat_template=Template,chat_template_caps=new {reasoning_effort_rejected=new[]{"synthetic-rejected"}},build_info="fixture-not-a-llama-build",is_sleeping=false};
            else if(x.Request.Url.AbsolutePath=="/v1/models")body=new{data=new[]{new{id=alias}}};
            else if(x.Request.HttpMethod=="POST" && x.Request.Url.AbsolutePath is "/v1/chat/completions" or "/v1/completions")
            {
                var j=(await JsonNode.ParseAsync(x.Request.InputStream))!.AsObject();
                if(j["model"]?.GetValue<string>()!=alias || j["cache_prompt"]?.GetValue<bool>()!=false){x.Response.StatusCode=400;body=new{error="Incorrect binding/cache contract"};}
                else
                {
                    if(j["fixture_wait"]?.GetValue<bool>()==true){File.WriteAllText(path+".synthetic-dispatched","yes");await Task.Delay(2500);}
                    body=new{model=j["fixture_wrong"]!=null?"substitute":alias, choices=new[]{new{message=new{content="{\"action\":\"wait\"}"},finish_reason="stop"}},usage=new{prompt_tokens=7,completion_tokens=2},
                        fixture_echo=new{messages=j["messages"]?.DeepClone(),reasoning_effort=j["reasoning_effort"]?.DeepClone(),chat_template_kwargs=j["chat_template_kwargs"]?.DeepClone(),max_tokens=j["max_tokens"]?.DeepClone()}};
                }
            }
            else{x.Response.StatusCode=404;body=new{error="not a fixture route"};}
            var bytes=JsonSerializer.SerializeToUtf8Bytes(body);x.Response.ContentLength64=bytes.Length;
            x.Response.ContentType="application/json";await x.Response.OutputStream.WriteAsync(bytes);
        }
        catch(HttpListenerException){}catch(IOException){}catch(ObjectDisposedException){}
        finally{try{x.Response.Close();}catch(Exception e)when(e is ObjectDisposedException or HttpListenerException or IOException){}}
    }
}
