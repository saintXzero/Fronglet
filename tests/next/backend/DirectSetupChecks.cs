using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
namespace Fronglet.BackendContractTests;

public static class DirectSetupChecks
{
    static int n;
    static void Check(bool yes,string s){if(!yes)throw new Exception("FAIL "+s);Console.WriteLine("PASS "+s);n++;}
    static async Task Reject(Func<Task> run,string label,Func<Exception,bool> wanted)
    {try{await run();}catch(Exception e)when(wanted(e)){Check(true,label);return;}throw new Exception("Expected rejection: "+label);}
    static int Free(){var l=new TcpListener(IPAddress.Loopback,0);l.Start();try{return ((IPEndPoint)l.LocalEndpoint).Port;}finally{l.Stop();}}
    static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
    public static async Task RunAsync()
    {
        n=0;var tmp=Directory.CreateTempSubdirectory("fronglet-setup-proof-");
        try
        {
            var dir=tmp.FullName;var store=new DirectBackendSetupStore(Path.Combine(dir,"machine"));
            Check(!store.DirectSelected&&!Directory.Exists(Path.Combine(dir,"machine")),"unopened store is Bionic; hub lookup makes no directories or connections");
            string suff=OperatingSystem.IsWindows()?".exe":"",exe=Path.Combine(dir,"llama-server"+suff),model=Path.Combine(dir,"ground.gguf"),other=Path.Combine(dir,"sun.gguf");
            foreach(string k in new[]{"BackendChecks.dll","BackendChecks.runtimeconfig.json","BackendChecks.deps.json","Fronglet.Core.dll"})
                File.Copy(Path.Combine(AppContext.BaseDirectory,k),Path.Combine(dir,k));
            File.Copy(Path.Combine(AppContext.BaseDirectory,"BackendChecks"+suff),exe);
            if(!OperatingSystem.IsWindows())File.SetUnixFileMode(exe,UnixFileMode.UserRead|UnixFileMode.UserWrite|UnixFileMode.UserExecute);
            File.WriteAllText(model,"GGUFfixture:synthetic ground");File.WriteAllText(other,"GGUFfixture:synthetic sun");
            var p=new ModelProfile{RegistryId="ground-default",ApiModelId="probe-ground",ContextLength=2048,ConcurrencyLimit=1,BackendParallelPredictions=1,MaxOutputTokens=40,SystemPrompt="PRIVATE_PROMPT_SENTINEL",SocialPrompt="PRIVATE_GUIDANCE_SENTINEL"};
            var q=p with{RegistryId="sun-default",ApiModelId="probe-sun",EnableThinking=true,ReasoningTokenBudget=120};
            ModelProfile[] profiles=[p,q];string original=JsonSerializer.Serialize(profiles);
            int a=Free(),b=Free();while(a==b)b=Free();
            var spec=new LlamaCppLaunchSpec{RegistryId=p.RegistryId,ApiModelId=p.ApiModelId,Mode="owned",Port=a,ServerPath=exe,ServerSha256=Hash(File.ReadAllBytes(exe)),ModelPath=model,ModelSha256=Hash(File.ReadAllBytes(model)),TemplateSha256="",ReadySeconds=5};
            var s2=spec with{RegistryId=q.RegistryId,ApiModelId=q.ApiModelId,Port=b,ModelPath=other,ModelSha256=Hash(File.ReadAllBytes(other))};
            DirectSetupRow[] Rows(LlamaCppLaunchSpec x,LlamaCppLaunchSpec y)=>[DirectBackendPreparation.Draft(p,3072,2,x),DirectBackendPreparation.Draft(q,2048,1,y)];
            var rows=Rows(spec,s2);var realPin=Hash(Encoding.UTF8.GetBytes(FakeLlamaServer.Template));var wrong=new string('E',64);
            Task<ReviewedDirectSetup> Inspect(DirectSetupRow[] r,CancellationToken ct=default)=>DirectBackendPreparation.InspectAsync(profiles,r,null,ct);
            using(var sharedLock=BackendWorkloadLock.Acquire())
                await Reject(()=>Inspect(rows),"probe respects active gameplay/workload lease",e=>e is IOException);
            await Reject(()=>Inspect(Rows(spec with{ModelPath="ground.gguf"},s2)),"reject relative path before starting",e=>e is InvalidDataException);
            await Reject(()=>Inspect(Rows(spec with{ServerSha256=wrong},s2)),"mismatched executable before launch cannot establish first template",e=>e is InvalidDataException);
            await Reject(()=>Inspect(Rows(spec with{ModelSha256=wrong},s2)),"mismatched GGUF file cannot become an approved pin",e=>e is InvalidDataException);
            await Reject(()=>Inspect(Rows(spec,s2 with{TemplateSha256=wrong})),"later wrong effective template rolls back earlier owned child",e=>e is InvalidDataException);
            Check(!DirectBackendPreparation.CleanupPending&&!store.DirectSelected,"failed inspection releases original handles and does not change selection");
            string limited=Path.Combine(dir,"reject-low.fixture.gguf");File.Copy(other,limited);
            await Reject(()=>Inspect(Rows(spec,s2 with{ModelPath=limited})),"declared incompatible Thinking fails setup without changing preference",
                e=>e is ModelResponseException x&&x.Category=="UnsupportedSetting"&&q.EnableThinking);
            // Shared child first profile uses Thinking off; later bound profile with Thinking on must be checked too.
            var shared=q with{ApiModelId=p.ApiModelId};var limitedSp=spec with{ModelPath=limited,ModelSha256=s2.ModelSha256,TemplateSha256=realPin};
            await Reject(async()=>{await using var unexpected=await LlamaCppFleet.OpenAsync([p,shared],[limitedSp,limitedSp with{RegistryId=q.RegistryId}],default);},
                "shared binding verifies both profiles' Thinking capabilities",e=>e is ModelResponseException x&&x.Category=="UnsupportedSetting");
            using(var c=new CancellationTokenSource())
            {
                var stage=new ImmediateProgress(update=>{if(update.Stage=="Verified"||update.Stage=="Pin observed")c.Cancel();});
                await Reject(()=>DirectBackendPreparation.InspectAsync(profiles,rows,stage,c.Token),"cancel between profile probes cleans without committing",e=>e is OperationCanceledException);
            }
            var prepared=await Inspect(rows);
            Check(prepared.Rows.All(r=>r.Spec.TemplateSha256==realPin)&&!store.DirectSelected,"separately verified owned effective digests are shown but not trusted on inspection");
            var wrongSnapshot=prepared.Rows;wrongSnapshot[0]=wrongSnapshot[0] with{Slots=50};
            Check(prepared.Rows[0].Slots==2,"mutable external array cannot rewrite verified review");
            store.ApproveAndSelect("Test profiles",prepared,profiles);
            var reloaded=new DirectBackendSetupStore(Path.Combine(dir,"machine"));var result=reloaded.ResolveRuntime(profiles);
            Check(reloaded.ActiveName=="Test profiles"&&reloaded.Names().SequenceEqual(new[]{"Test profiles"})&&result.Specs.All(x=>x.TemplateSha256==realPin),"explicit approval persists named active map across a new store instance");
            Check(result.Profiles[0].ContextLength==3072&&result.Profiles[0].RequestedBackendParallel==2&&result.Profiles[1].EnableThinking&&JsonSerializer.Serialize(profiles)==original,"explicit context/slots are runtime-only; exact original profiles, Thinking and guidance untouched");
            var doc=Path.Combine(dir,"machine","direct-setups-v1.json");var good=File.ReadAllText(doc);
            Check(!good.Contains("PRIVATE_")&&!good.Contains("SystemPrompt")&&!good.Contains("Endpoint")&&!good.Contains("ReasoningTokenBudget"),"machine-only inventory contains no profile guidance, endpoint URLs or prompts");
            void Resolve(ModelProfile first)=>reloaded.ResolveRuntime([first,q]);
            foreach(var pair in new[]{(p with{ApiModelId="renamed"},"model"),(p with{ContextLength=4096},"saved context"),(p with{BackendParallelPredictions=3},"saved slots"),(p with{EnableThinking=true},"Thinking")})
                await Reject(()=>Task.Run(()=>Resolve(pair.Item1)),pair.Item2+" drift invalidates stored binding",e=>e is InvalidDataException);
            await using(var boot=await LlamaCppFleet.OpenAsync(result.Profiles,result.Specs,default))
            {
                await new LocalInferenceProvider(boot.RuntimeProfiles,boot.Client).ValidateAsync(default);
                var receipts=boot.Receipts;Check(receipts.Count==2&&receipts.Any(r=>r.Context==3072&&r.Slots==2),"boot from the reopened store rechecks exact pins and applies actual per-profile context/slots");
                var released=await boot.ReleaseAsync();Check(released.Count==2&&released.All(r=>r.Outcome=="owned-exited"),"both actual synthetic child processes exited from runtime mapping");
            }
            var rev=reloaded.Revision;reloaded.UseBionic();await Reject(()=>Task.Run(()=>reloaded.ApproveAndSelect("Test profiles",prepared,profiles,rev)),"concurrent selection change since inspection rejects stale approval",e=>e is InvalidDataException);Check(!reloaded.DirectSelected&&reloaded.Get("Test profiles").Length==2,"explicit Bionic return retains reviewed recipes but has no active direct route");
            var borrowed=spec with{Mode="borrowed",ServerPath="",ServerSha256="",Port=Free()};while(borrowed.Port==b)borrowed=borrowed with{Port=Free()};
            await Reject(()=>Inspect(Rows(borrowed,s2)),"borrowed daemon cannot establish its own first template pin",e=>e is InvalidDataException);
            using(var http=new HttpListener())
            {
                http.Prefixes.Add($"http://127.0.0.1:{borrowed.Port}/");http.Start();using var stop=new CancellationTokenSource();
                var serve=FakeLlamaServer.Serve(http,model,p.ApiModelId,2,3072,null,stop.Token);
                try
                {
                    await Reject(()=>Inspect(Rows(borrowed with{TemplateSha256=wrong},s2)),"borrowed template drift rejected without adopting or stopping daemon",e=>e is InvalidDataException);
                    var borrowedReview=await Inspect(Rows(borrowed with{TemplateSha256=realPin},s2));Check(http.IsListening&&borrowedReview.Rows[0].Spec.Mode=="borrowed"&&!store.DirectSelected,"borrowed explicitly pinned and left running alongside an owned probe");
                }
                finally{stop.Cancel();http.Stop();await serve;}
            }
            await Reject(()=>Task.Run(()=>reloaded.ApproveAndSelect(new string('x',51),prepared,profiles)),"bad setup name cannot overwrite the previous state",e=>e is InvalidDataException);
            File.WriteAllText(doc,"{not-json");await Reject(()=>Task.Run(()=>{_ = reloaded.DirectSelected;}),"damaged store never falls back to Bionic during read",e=>e is InvalidDataException);
            reloaded.UseBionic();Check(!reloaded.DirectSelected&&Directory.EnumerateFiles(Path.GetDirectoryName(doc)!,"direct-setups-unreadable-*.json").Single() is {} kept&&File.ReadAllText(kept)=="{not-json","explicit Bionic recovery preserves damaged bytes separately");
            Check(!DirectBackendPreparation.CleanupPending,"no leaked probe lease; repeat preparation available");
            Console.WriteLine($"FRONGLET_DIRECT_SETUP_OK checks={n}; synthetic HTTP/real child processes; no inference or GPU");
        }
        finally{tmp.Delete(true);}
    }
    sealed class ImmediateProgress(Action<ModelLoadProgress> on):IProgress<ModelLoadProgress>{public void Report(ModelLoadProgress update)=>on(update);}
}
