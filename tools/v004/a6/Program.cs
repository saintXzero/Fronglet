using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.Persistence;
using Fronglet.Simulation;

// No paths/ports from the caller. All payloads, recipe pins and identities are synthetic.
// Deliberately separate machine-only state from transfer, source and destination trees.
if (args is not ["--check"] and not ["--native-seed"] and not ["--native-timed-seed"])
{
    Console.Error.WriteLine("Usage: Compatibility --check | --native-seed | --native-timed-seed (disposable generated fixtures only)");
    return 2;
}
string sandbox = Directory.CreateTempSubdirectory("fronglet-v004-a6-").FullName;
var results = new List<string>();
int negative = 0;
string stage = "setup";
try
{
    var originals = ModelConfigurationStore.NormalizeAndValidate([
        new ModelProfile { RegistryId="ground-default", DisplayName="Synthetic Ground", ApiModelId="fixture-ground",
            Endpoint="http://ground.invalid/v1", MaxFrongs=7, EnableThinking=true, ReasoningTokenBudget=1024,
            ContextLength=4096, Temperature=.37f, MaxOutputTokens=67, ConcurrencyLimit=1,
            ResponseMode="prompt_json", SystemPrompt="Synthetic Ground guidance", SocialPrompt="Ground fixture social guidance" },
        new ModelProfile { RegistryId="sun-default", DisplayName="Synthetic Sun", ApiModelId="fixture-sun",
            Endpoint="http://sun.invalid/v1", MaxFrongs=5, EnableThinking=false, ReasoningTokenBudget=0,
            ContextLength=3072, Temperature=.81f, MaxOutputTokens=118, ConcurrencyLimit=2,
            ResponseMode="schema", SystemPrompt="Synthetic Sun guidance", SocialPrompt="Sun fixture social guidance" }]);
    var options = new WorldSettings { Mode="mock", Seed=4317, InitialPopulation=2, PopulationCap=7,
        StartWithEgg=false, GroundPopulationCap=7, SunPopulationCap=5, AutosaveEnabled=true };
    if(args is ["--native-seed"] or ["--native-timed-seed"])
    {
        // The timer-only arm generates an ordinary valid actorless save: no cognition or
        // social revision can fire the revision-coalescing arm before the timer.
        // Leave the two normal synthetic profiles and populated seed unchanged.
        bool timerOnly=args[0]=="--native-timed-seed";
        var profiles=timerOnly?originals.Select(p=>p with { MaxFrongs=0 }).ToArray():originals;
        var library=new WorldLibrary(Path.Combine(sandbox,"native-only"));
        var live=library.Create("Autosave synthetic fixture",options with { SimulationSpeed=4, AutosaveIntervalSeconds=15 },profiles);
        Require(live.World.Creatures.Count==(timerOnly?0:2),"native seed has exactly the selected fixture population");
        var db=Path.Combine(library.RootDirectory,live.Entry.Id,"world.sqlite");
        Console.WriteLine(JsonSerializer.Serialize(new{ id=live.Entry.Id, snapshot=Convert.ToBase64String(File.ReadAllBytes(db)) }));
        return 0;
    }
    string transfer = Path.Combine(sandbox, "transfér");
    Directory.CreateDirectory(transfer);
    string machine = Directory.CreateDirectory(Path.Combine(sandbox, "private-machine-only")).FullName;
    string Pin(char c) => new(c,64);
    var rows = originals.Select((p,i) => DirectBackendPreparation.Draft(p, p.ContextLength+512, 3+i,
        new LlamaCppLaunchSpec { RegistryId=p.RegistryId, ApiModelId=p.ApiModelId, Mode="owned",
            ServerPath=Path.Combine(machine, OperatingSystem.IsWindows()?"llama-server.exe":"llama-server"),
            ModelPath=Path.Combine(machine, "fixture-"+i+".gguf"), ServerSha256=Pin('a'),
            ModelSha256=Pin(i==0?'b':'c'), TemplateSha256=Pin('d'), Port=37001+i })).ToArray();
    // Real v1 machine file from older installs, not runtime startup/identity verification.
    File.WriteAllText(Path.Combine(machine, "direct-setups-v1.json"), JsonSerializer.Serialize(
        new { Version=1, Active="fixture-only", Setups=new[]{new { Name="fixture-only", Rows=rows }} }));
    var runtime = new DirectBackendSetupStore(machine).ResolveRuntime(originals);
    Require(runtime.Profiles.Select(p=>p.ContextLength).SequenceEqual(rows.Select(r=>r.Context)) &&
        runtime.Profiles.Select(p=>p.RequestedBackendParallel).SequenceEqual(rows.Select(r=>r.Slots)) &&
        runtime.Profiles.Zip(originals).All(pair=>pair.First!=pair.Second),
        "machine-only binding produces distinct runtime clones without touching portable originals");

    stage = "named setups";
    var sourceSetup = new NamedSetupStore(Path.Combine(sandbox, "source-recipes")).Save(
        NamedModelSetup.From("Étoile fixture", originals, options));
    string publicSetup = Path.Combine(transfer, "model-setup.json");
    NamedSetupStore.Export(publicSetup, sourceSetup);
    var importedSetup = new NamedSetupStore(Path.Combine(sandbox, "destination-recipes")).Import(publicSetup, "Copied fixture");
    Require(importedSetup.Profiles.SequenceEqual(originals) && importedSetup.Id != sourceSetup.Id &&
        importedSetup.Minds==sourceSetup.Minds && importedSetup.CopyInto(options).SameConfiguration(options),
        "named setup import has new identity but preserves every portable profile and setting");
    var encoded = JsonNode.Parse(File.ReadAllText(publicSetup))!;
    Audit(encoded);
    const string generatedAlias="fronglet-session-0123456789abcdef0123456789abcdef";
    var aliased=encoded.DeepClone();
    aliased["setup"]!["profiles"]![0]!["apiModelId"]=generatedAlias;
    string aliasExport=Path.Combine(transfer,"ephemeral-alias-control.json");
    File.WriteAllText(aliasExport,aliased.ToJsonString());
    MustReject(()=>new NamedSetupStore(Path.Combine(sandbox,"rejected-setups")).Import(aliasExport,"Alias control"),
        "portable setup rejects an actual ephemeral direct model ID");
    Require(!Directory.Exists(Path.Combine(sandbox,"rejected-setups")),"rejected import does not materialize a named setup");
    foreach (var (name,value) in new[]{("ServerPath",rows[0].Spec.ServerPath),("ignored_key","synthetic-key-sentinel"),
            ("extra",Pin('a')),("alias","fronglet-session-canary"),("endpoint","http://127.0.0.1:37001/v1")})
    {
        JsonNode poisoned = encoded.DeepClone();
        poisoned["setup"]!["nestedSyntheticLeak"]=new JsonObject{[name]=value};
        MustReject(()=>Audit(poisoned),"audit rejects "+name);
    }

    stage = "legacy fixtures";
    var sourceLibrary = new WorldLibrary(Path.Combine(sandbox,"source-worlds"));
    var target = new WorldLibrary(Path.Combine(sandbox,"copied-worlds"));
    foreach (int version in new[]{1,2,3})
    {
        // Old save schema 1 and 2 both use terrain algorithm 1; current schema 3 can use terrain 2.
        int terrain = version<3?1:2;
        var scene = sourceLibrary.Create("Synthetic terrain "+version,options,originals,terrain);
        var actors = scene.World.Creatures;
        actors[0].Memories.Add(new(scene.World.Time,actors[1].Id,"A synthetic shared meal."));
        WorldSave snapshot = WorldSnapshots.Capture(scene.World);
        string directory = Directory.CreateDirectory(Path.Combine(sandbox,"origin-"+version)).FullName;
        string original = Path.Combine(directory,"world.sqlite");
        SqliteWorldStore.Save(original,snapshot with { Version=version, TerrainVersion=terrain, ModelProfiles=version==3?originals:null });
        if (version<3)
        {
            // Omit modern fields entirely, as historical SQLite envelopes did. No owner databases required.
            var old = JsonNode.Parse(RawDb.Read(original))!.AsObject();
            var allowed = new HashSet<string>{"Version","Settings","Time","RandomState","Chunks","Creatures","Foods"};
            if(version==2){allowed.Add("Plots");allowed.Add("Props");}
            foreach(var key in old.Select(p=>p.Key).Where(k=>!allowed.Contains(k)).ToList())old.Remove(key);
            RawDb.Replace(original,old.ToJsonString());
        }
        byte[] before = SHA256.HashData(File.ReadAllBytes(original));
        string copy = Path.Combine(transfer,"source-"+version+".sqlite"); File.Copy(original,copy);
        var world = target.ImportLegacy(copy,"Imported copy "+version,version==3?
            originals.Select(p=>p with {ApiModelId="would-be-wrong-"+p.RegistryId}).ToArray():originals);
        var again = target.ImportLegacy(copy,"Duplicate import",originals);
        Require(again.Entry.Id==world.Entry.Id && File.ReadAllBytes(copy).SequenceEqual(File.ReadAllBytes(original)) &&
            before.SequenceEqual(SHA256.HashData(File.ReadAllBytes(original))),"v"+version+" copied/imported once; input bytes unchanged");
        Require(world.Profiles.SequenceEqual(originals) && world.World.Terrain.AlgorithmVersion==terrain &&
            world.World.Creatures[0].Memories.SequenceEqual(actors[0].Memories) &&
            world.World.Creatures.Select(c=>c.Id).SequenceEqual(actors.Select(c=>c.Id)) &&
            world.World.Terrain.Plots.SetEquals(scene.World.Terrain.Plots) && Shore(world.World).SequenceEqual(Shore(scene.World)),
            "v"+version+" exact profiles, memory, actors, plots and sampled shoreline retained");
        var states=new List<double>();
        for(int i=1;i<=4;i++)
        {
            world.World.Step(.1f*i); states.Add(world.World.Time);
            target.Save(world.Entry.Id,world.Entry.Name,WorldSnapshots.Capture(world.World),originals);
        }
        var backups=target.ListBackups(world.Entry.Id);
        Require(backups.Count==3 && backups.Select(b=>b.SimulationTime).SequenceEqual(states.Take(3).Reverse()),
            "v"+version+" newest three committed checkpoints retained in order");
        var point=backups[^1]; world.World.Step(.81f); double unsaved=world.World.Time;
        var unsavedProfiles=originals.Select(p=>p with {Temperature=p.Temperature/2}).ToArray();
        var restored=target.RestoreBackup(world.Entry.Id,point.BackupId,WorldSnapshots.Capture(world.World),unsavedProfiles);
        Require(restored.World.Time==point.SimulationTime && restored.Profiles.SequenceEqual(originals),"v"+version+" restored checkpoint and exact profiles");
        var roll=target.ListBackups(world.Entry.Id)[0];var forward=target.RestoreBackup(world.Entry.Id,roll.BackupId);
        Require(roll.SimulationTime==unsaved && forward.World.Time==unsaved && forward.Profiles.SequenceEqual(unsavedProfiles),
            "v"+version+" unsaved time and edited profiles roll forward together");
        string active=Path.Combine(target.RootDirectory,world.Entry.Id,"world.sqlite");
        string oldPayload=RawDb.Read(active);
        var malformed=unsavedProfiles.Select((p,i)=>i==0?p with { ApiModelId="fronglet-owned-fixture" }:p).ToArray();
        MustReject(()=>target.Save(world.Entry.Id,world.Entry.Name,WorldSnapshots.Capture(forward.World),malformed),"v"+version+" rejected broken save");
        var ephemeral=unsavedProfiles.Select((p,i)=>i==0?p with { ApiModelId=generatedAlias }:p).ToArray();
        MustReject(()=>target.Save(world.Entry.Id,world.Entry.Name,WorldSnapshots.Capture(forward.World),ephemeral),
            "v"+version+" direct session ID cannot become a persistent model identity");
        Require(RawDb.Read(active)==oldPayload && target.Load(world.Entry.Id).Profiles.SequenceEqual(unsavedProfiles),"v"+version+" previous save intact after failure");
        foreach(var f in Directory.EnumerateFiles(Path.GetDirectoryName(active)!,"*.sqlite",SearchOption.AllDirectories))Audit(JsonNode.Parse(RawDb.Read(f))!);
        // Negative control mutates a literal unknown column INSIDE the portable JSON payload,
        // not an object after deserialization (typed readers may drop extension properties).
        string poison=Path.Combine(sandbox,"audit-control-"+version+".sqlite");File.Copy(active,poison);
        var node=JsonNode.Parse(oldPayload)!;node["machineMetadata"]=new JsonObject{["TemplateSha256"]=Pin('d')};RawDb.Replace(poison,node.ToJsonString());
        MustReject(()=>Audit(JsonNode.Parse(RawDb.Read(poison))!),"v"+version+" raw SQLite audit rejects an unexpected trust field");
    }
    stage="mock preview";
    var ids=target.List().Select(w=>w.Id).Order().ToArray();
    var beforePreview=ids.ToDictionary(id=>id,id=>RawDb.Read(Path.Combine(target.RootDirectory,id,"world.sqlite")));
    var preview=new ConversationPreviewSession();
    using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20)))
    {
        var delivered=new List<ChatPreviewMessage>();
        var report=await preview.RunAsync(options,originals,2,3,(m,_)=>{delivered.Add(m);return Task.CompletedTask;},null,timeout.Token);
        var speakers=ConversationPreviewSession.Participants(options,originals,2).Select(s=>s.Id).ToHashSet();
        Require(delivered.Count==report.Attempts && delivered.Count(m=>m.Accepted)==report.Accepted &&
            delivered.Where(m=>m.Accepted).Select(m=>m.Speaker.Id).ToHashSet().SetEquals(speakers) &&
            delivered.All(m=>speakers.Contains(m.Speaker.Id) && (m.Recipient==null||
                (m.Recipient!=m.Speaker.Id && speakers.Contains(m.Recipient.Value)))),
            "delivered callbacks match attempt/acceptance counts, both actors and any explicit recipients");
        Require(report.Mock && report.Accepted>0 && report.Summaries is {Count:2} summaries &&
            summaries.All(s=>s.Error==null && !string.IsNullOrWhiteSpace(s.Text)) && summaries.Select(s=>s.Speaker.Profile).Distinct().Count()==2 &&
            !preview.CleanupPending,"mock preview returned messages and attributed summaries for both profiles; drained");
    }
    Require(ids.Length==3 && target.List().Count==3 && ids.All(id=>RawDb.Read(Path.Combine(target.RootDirectory,id,"world.sqlite"))==beforePreview[id]),
        "preview neither creates nor alters a copied world");
    string digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(WorldLibrary).Assembly.Location))).ToLowerInvariant();
    Console.WriteLine(JsonSerializer.Serialize(new{schema=1,gate="G6",scope="synthetic-copied-SQLite-and-mock-preview",status="PASS",
        assertions=results.Count,negativeControls=negative,legacySchemas=new[]{1,2},terrainAlgorithms=new[]{1,2},coreDllSha256=digest,
        windows=OperatingSystem.IsWindows(),runtime=Environment.Version.ToString(),uiAutosave="not tested by this probe",realModel="NOT RUN"}));
    return 0;

    void Audit(JsonNode node)
    {
        var forbidden=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"ServerPath","ModelPath","ServerSha256","ModelSha256","TemplateSha256",
            "ApiKey","AccessToken","Authorization","SessionAlias","LaunchSpec","MachineBackend","BackendRecipe"};
        var markers=new[]{Path.GetFileName(machine),"synthetic-key-sentinel","fronglet-session-","fronglet-owned-","127.0.0.1:37001","127.0.0.1:37002",Pin('a'),Pin('b'),Pin('c'),Pin('d')};
        void Walk(JsonNode? n)
        {
            if(n is JsonObject o)foreach(var p in o){if(forbidden.Contains(p.Key))throw new InvalidDataException("machine-only field");Walk(p.Value);}
            else if(n is JsonArray a)foreach(var x in a)Walk(x);
            else if(n is JsonValue v && v.TryGetValue<string>(out string? val) && val!=null && markers.Any(val.Contains))
                throw new InvalidDataException("machine-only marker");
        }
        Walk(node);
    }
}
catch(Exception error)
{
    // Do not export machine paths, user content or full exception messages.
    Console.Error.WriteLine(JsonSerializer.Serialize(new{schema=1,gate="G6",status="FAIL",stage,error=error.GetType().Name,
        failedAssertion=error is CheckFailed?error.Message:null,assertions=results.Count})); return 1;
}
finally{Directory.Delete(sandbox,true);}

void Require(bool ok,string label){if(!ok)throw new CheckFailed(label);results.Add(label);}
void MustReject(Action act,string label){try{act();}catch(InvalidDataException){negative++;results.Add(label);return;}throw new CheckFailed(label);}
static byte[] Shore(SimulationWorld w)
{
    var water=new List<byte>(); // both major v1 lake areas, plus regular samples across chunk edges.
    for(int y=385;y<1080;y+=13)for(int x=260;x<1400;x+=17)water.Add(w.Terrain.IsWater(new Vector2(x,y))?(byte)1:(byte)0);
    if(!water.Contains((byte)0)||!water.Contains((byte)1))throw new CheckFailed("shoreline samples include land and water");
    return water.ToArray();
}
sealed class CheckFailed(string text):Exception(text){}
