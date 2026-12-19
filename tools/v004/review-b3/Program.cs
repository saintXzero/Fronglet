using System.Text.Json;
using System.Text.Json.Nodes;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.Simulation;

// Independent metamorphic checks for a portable selection on two synthetic machines.
// No external configuration, backend or network calls. Every disk path is disposable.
string fixture = Directory.CreateTempSubdirectory("fronglet-b3-").FullName;
int count=0, rejected=0;
try {
    string rigA=Path.Combine(fixture,"machineA"), rigB=Path.Combine(fixture,"machineB");
    string storeFile=Path.Combine(rigA,"direct-setups-v1.json");
    var store=new DirectBackendSetupStore(rigA);
    var noFlags=V004Selection.ParseCli(["--unrelated-game-flag"]);
    var bionic=V004Selection.ParseCli(["--backend=bionic"]);
    var sidecar=Path.Combine(fixture,"missing or valid.json");
    var pinned=V004Selection.ParseCli(["--llama-cpp-spec="+sidecar]);
    var pp=ModelConfigurationStore.NormalizeAndValidate([
        new ModelProfile{RegistryId="ground-default",DisplayName="B3 Ground",ApiModelId="logical-ground",ConcurrencyLimit=1,ContextLength=4096,Endpoint="http://ground.invalid/v1",SystemPrompt="B3 ground-only fixture",EnableThinking=false,MaxOutputTokens=92},
        new ModelProfile{RegistryId="sun-default",DisplayName="B3 Sun",ApiModelId="logical-sun",ConcurrencyLimit=1,ContextLength=6144,Endpoint="http://sun.invalid/v1",SocialPrompt="B3 sun-only fixture",EnableThinking=true,ReasoningTokenBudget=512,MaxOutputTokens=75}]);
    var sig=JsonSerializer.Serialize(pp);
    void Ok(bool result,string name) { if(!result)throw new Exception("Failed: "+name);count++; }
    void Reject(Action fn,string name) {
        try{fn();}
        catch(Exception ex) when(ex is IOException or InvalidOperationException or JsonException or InvalidDataException)
        {rejected++;count++;return;}
        throw new Exception("Did not reject: "+name);
    }
    Ok(noFlags.Route(store)==V004BackendRoute.DirectSetupRequired && !Directory.Exists(rigA),"fresh direct without creating storage");
    Reject(()=>noFlags.ResolveDirect(pp,store),"unconfigured is not usable direct");
    Reject(()=>pinned.ResolveDirect(pp,store),"missing CLI mapping does not use a machine route");
    store.UseBionic();
    var explicitLegacy=File.ReadAllBytes(storeFile);
    Ok(noFlags.Route(store)==V004BackendRoute.Bionic && !store.DirectSelected,"explicit legacy survives fresh object");
    Ok(pinned.Route(store)==V004BackendRoute.DirectSidecar,"CLI direct takes priority over persisted legacy");
    Reject(()=>pinned.ResolveDirect(pp,store),"legacy still cannot replace absent direct sidecar");
    Ok(explicitLegacy.SequenceEqual(File.ReadAllBytes(storeFile)),"CLI refusal does not write storage");
    foreach(var bad in new [] {new[]{"--backend"},new[]{"--backend=direct"},new[]{"--backend=bionic","--backend=bionic"},new[]{"--llama-cpp-spec=short-path"},new[]{"--backend=bionic","--llama-cpp-spec="+sidecar}}) Reject(()=>V004Selection.ParseCli(bad),"invalid CLI");
    var specs=pp.Select((p,i)=>new LlamaCppLaunchSpec{RegistryId=p.RegistryId,ApiModelId=p.ApiModelId,Mode="borrowed",Port=28023+i,ModelPath=Path.Combine(rigA,"weights-"+i+".gguf"),ModelSha256=new string(i==0?'a':'b',64),TemplateSha256=new string(i==0?'c':'d',64)}).ToArray();
    File.WriteAllText(sidecar,JsonSerializer.Serialize(specs));
    // The verified previous-version store schema. Values are synthetic; no files are executed.
    var rows=pp.Select((p,i)=>DirectBackendPreparation.Draft(p,p.ContextLength+1024,2,specs[i])).ToArray();
    void Store(string? active)=>File.WriteAllText(storeFile,JsonSerializer.Serialize(new{Version=1,Active=active,Setups=new[]{new{Name="reviewed",Rows=rows}}}));
    Store("reviewed");
    Ok(noFlags.Route(store)==V004BackendRoute.DirectMachine,"remembered direct");
    var activated=File.ReadAllBytes(storeFile);
    var composed=noFlags.ResolveDirect(pp,store);
    Ok(composed.Profiles.Select(p=>p.ContextLength).SequenceEqual(new[]{5120,7168})&&composed.Profiles.All(p=>p.RequestedBackendParallel==2),"machine-only operational overrides");
    Ok(composed.Profiles.Zip(pp).All(x=>x.First with{ContextLength=x.Second.ContextLength,BackendParallelPredictions=x.Second.BackendParallelPredictions}==x.Second),"only operational fields differ");
    Ok(pinned.ResolveDirect(pp,store).Profiles.SequenceEqual(pp),"per-run sidecar takes precedence over machine overrides");
    Ok(bionic.Route(store)==V004BackendRoute.Bionic && activated.SequenceEqual(File.ReadAllBytes(storeFile)),"CLI legacy leaves active mapping unchanged");
    Reject(()=>noFlags.ResolveDirect([pp[0],pp[1] with {EnableThinking=false}],store),"stale mode requires explicit rebind");
    Ok(sig==JsonSerializer.Serialize(pp),"runtime binding never mutates portable inputs");
    foreach(var doc in new[]{"{}", "{\"Version\":1,\"Setups\":[]}", "{\"Version\":1,\"Active\":null,\"Active\":null,\"Setups\":[]}", "{\"Version\":1,\"Active\":\"missing\",\"Setups\":[]}", "not JSON"}){
        File.WriteAllText(storeFile,doc); var corrupt=File.ReadAllBytes(storeFile);
        Reject(()=>noFlags.Route(store),"damaged store never falls back");
        Ok(bionic.Route(store)==V004BackendRoute.Bionic && pinned.ResolveDirect(pp,store).Profiles.SequenceEqual(pp),"explicit choices do not read damaged store");
        Ok(corrupt.SequenceEqual(File.ReadAllBytes(storeFile)),"damaged bytes preserved while routing");
    }
    var old=File.ReadAllBytes(storeFile);store.ArchiveUnreadableForDirect();
    Ok(noFlags.Route(store)==V004BackendRoute.DirectSetupRequired && !File.Exists(storeFile) && Directory.EnumerateFiles(rigA,"direct-setups-unreadable-*").Select(File.ReadAllBytes).Any(b=>b.SequenceEqual(old)),"deliberate recovery is reversible");
    File.WriteAllText(storeFile,"broken source fixture");store.UseBionic();
    Ok(noFlags.Route(store)==V004BackendRoute.Bionic&&Directory.EnumerateFiles(rigA,"direct-setups-unreadable-*").Count()==2,"explicit compatibility recovery protects bytes too");
    // Copies can move between machines. They cannot choose backend trust on the new machine.
    var move=Path.Combine(fixture,"journey.json");NamedSetupStore.Export(move,NamedModelSetup.From("Trip",pp,new WorldSettings()));
    var json=File.ReadAllText(move);
    Ok(!json.Contains(rigA)&&!json.Contains(specs[0].TemplateSha256)&&!json.Contains("28023"),"portable export contains no machine pin/port/path");
    var second=new NamedSetupStore(Path.Combine(rigB,"named"));var arrived=second.Import(move,"Moved");
    var machineB=new DirectBackendSetupStore(Path.Combine(rigB,"backend"));
    Ok(arrived.Profiles.SequenceEqual(pp)&&noFlags.Route(machineB)==V004BackendRoute.DirectSetupRequired,"copied named setup does not select destination backend");
    var document=JsonNode.Parse(json)!;var jp=document["setup"]!["profiles"]![1]!;
    var prefix="fronglet-session-";
    jp["apiModelId"]=prefix+new string('a',32);
    File.WriteAllText(move,document.ToJsonString());
    Reject(()=>second.Import(move,"Do not import ephemeral model"),"reserved session alias cannot persist");
    jp["apiModelId"]=prefix+new string('g',32);File.WriteAllText(move,document.ToJsonString());
    Ok(second.Import(move,"Keep a legitimate similar name").Profiles[1].ApiModelId==prefix+new string('g',32),"valid close-looking logical model identity preserved");
    Ok(noFlags.Route(machineB)==V004BackendRoute.DirectSetupRequired,"portable edit cannot mutate machine choice");
    Console.WriteLine(JsonSerializer.Serialize(new{status="PASS",checks=count,expectedRefusals=rejected,syntheticOnly=true,noModelDispatch=true}));
} finally { Directory.Delete(fixture,true); }
