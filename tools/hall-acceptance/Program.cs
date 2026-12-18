using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// Standalone evaluator; shares the production core and existing trial kernel.
// This assembly uses existing Fronglet.Tests friend access, not game integration.
try
{
    if(args is ["self-test"])
    {
        int checks=0;void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("FAIL "+label);checks++;Console.WriteLine("PASS "+label);}
        await HallOpportunityTraceChecks.RunAsync(Check);await HallProvisioningChecks.RunAsync(Check);await HallOpportunityTraceChecks.MatrixChainChecks(Check);await HallAcceptanceChecks.RunAsync(Check);await HallKnowledgeChecks.RunAsync(Check);
        Console.WriteLine("HALL ACCEPTANCE CHECKS PASSED "+checks);return 0;
    }
    if(args is ["witness-wiring-test"])
    {
        int n=0;HallWitnessChecks.Run((ok,label)=>{if(!ok)throw new InvalidOperationException("FAIL "+label);Console.WriteLine("PASS "+label);n++;},true);
        Console.WriteLine("HALL_WITNESS_WIRING_OK "+n);return 0;
    }
    if(args is ["order",var source])
    {Console.WriteLine(JsonSerializer.Serialize(HallAcceptanceMatrix.ReplayOrder(HallAcceptanceMatrix.ReadManifest(source))));return 0;}
    if(args is ["parity",var frozenDirectory,var trial])
    {var manifest=HallAcceptanceMatrix.ReadManifest(frozenDirectory);bool equal=await HallOpportunityTraceChecks.ReplayParityAsync(HallAcceptanceMatrix.ReadFrozen(frozenDirectory,manifest,trial),r=>Console.WriteLine(JsonSerializer.Serialize(r)));return equal?0:1;}
    if(args is ["report",var existing])
    {Console.WriteLine(JsonSerializer.Serialize(HallAcceptanceMatrix.Compact(existing,HallAcceptanceMatrix.ReadManifest(existing))));return 0;}
    if(args.Length==0||args[0] is not("prepare" or "run" or "resume" or "replay"))throw new ArgumentException("Use prepare/run/resume/replay/order/parity/report/self-test; see tools/hall-acceptance/README.md.");
    string command=args[0];var flags=new Dictionary<string,string>(StringComparer.Ordinal);
    if(args.Length%2!=1)throw new ArgumentException("Options require one value per flag.");
    for(int i=1;i<args.Length;i+=2)if(!flags.TryAdd(args[i],args[i+1]))throw new ArgumentException("Duplicate option: "+args[i]);
    string Required(string key)=>flags.Remove(key,out var value)?value:throw new ArgumentException("Missing "+key);
    string? Optional(string key)=>flags.Remove(key,out var value)?value:null;
    var setup=NamedSetupStore.ReadExport(Required("--setup"));string directory=HallAcceptanceMatrix.PrivateDirectory(Required("--out"));
    HallMatrixOptions? options=null;WorldSettings? defaults=null;string? sourceDirectory=null,trialId=null,arm=null;
    if(command=="replay")
    {sourceDirectory=Path.GetFullPath(Required("--source"));trialId=Required("--trial");arm=Required("--arm");}
    else
    {
        var seeds=Required("--seeds").Split(',').Select(int.Parse).ToArray();var cases=Required("--cases").Split(',');
        options=new(seeds,cases,int.Parse(Required("--wall")),int.Parse(Required("--sim")),int.Parse(Optional("--trace-capacity")??"65536"),Optional("--matrix")??"canonical");options.Validate();if(options.Arm is not("canonical" or "matched" or "daily" or "witness"))throw new ArgumentException("Use --matrix canonical, matched, daily or witness; A/B labels are legacy replay only.");
        string world=Required("--world-defaults");
        if(world!="standard"&&new FileInfo(world).Length>1024*1024)throw new InvalidDataException("World-defaults file too large.");
        defaults=world=="standard"?new WorldSettings():JsonSerializer.Deserialize<WorldSettings>(File.ReadAllText(world),HallAcceptanceMatrix.Json)??throw new InvalidDataException("Missing world defaults.");defaults.Validate();
    }
    if(flags.Count!=0)throw new ArgumentException("Unknown options: "+string.Join(", ",flags.Keys));
    if(command=="resume"&&!Directory.Exists(directory))throw new DirectoryNotFoundException(directory);
    Directory.CreateDirectory(directory);
    using var gate=new FileStream(Path.Combine(directory,"matrix.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
    if(command!="resume"&&Directory.EnumerateFileSystemEntries(directory).Any(p=>Path.GetFileName(p)!="matrix.lock"))throw new IOException("Choose a new empty private run directory.");
    using var stop=new CancellationTokenSource();ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
    try
    {
        var manifest=command switch
        {
            "run" or "prepare"=>HallAcceptanceMatrix.Prepare(directory,options!,setup,defaults!,stop.Token),
            "resume"=>HallAcceptanceMatrix.Resume(directory,options!,setup,defaults!),
            _=>HallAcceptanceMatrix.PrepareReplay(directory,sourceDirectory!,trialId!,arm!,setup)
        };
        if(command!="prepare")manifest=await HallAcceptanceMatrix.Execute(directory,manifest,(input,path,observe,cleanup,token)=>StateHallEvaluation.HallFrozenAsync(setup,path,input,manifest.Options.WallSeconds,manifest.Options.SimSeconds,manifest.Options.TraceCapacity,token,observe,cleanup),stop.Token);
        var compact=HallAcceptanceMatrix.Compact(directory,manifest);NamedSetupStore.WriteAtomic(Path.Combine(directory,"summary.json"),compact,true);
        string temporary=Path.Combine(directory,"summary."+Guid.NewGuid().ToString("N")+".tmp");File.WriteAllText(temporary,HallAcceptanceMatrix.SummaryTable(compact));File.Move(temporary,Path.Combine(directory,"summary.md"),true);
        Console.WriteLine("Private matrix: "+directory+"; run "+manifest.RunId+"; states "+string.Join(", ",manifest.Trials.GroupBy(t=>t.State).Select(g=>g.Key+"="+g.Count())));
        return stop.IsCancellationRequested?130:manifest.Trials.All(t=>command=="prepare"?t.State=="planned":t.State=="completed")?0:1;
    }
    finally{Console.CancelKeyPress-=handler;}
}
catch(Exception e){Console.Error.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
