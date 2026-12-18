using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.BackendContractTests;

if(args.Length>0 && args[0]=="--host")
{
    // Only the synthetic contract-test child host accepts server flags. Production uses an owner-selected binary.
    return await FakeLlamaServer.MainLoop(args);
}
if(args.SequenceEqual(new[]{"self-test"}))
{
    try{await ContractChecks.RunAsync();await DirectSetupChecks.RunAsync();return 0;}
    catch(Exception e){Console.Error.WriteLine(e);return 1;}
}
if(args.Length==3 && args[0]=="probe")
{
    // Trusted local setup only. Nothing here is loaded automatically from a save or a handover ZIP.
    var opts=new JsonSerializerOptions{PropertyNameCaseInsensitive=true};
    var profiles=JsonSerializer.Deserialize<ModelProfile[]>(File.ReadAllText(args[1]),opts);
    var specs=JsonSerializer.Deserialize<LlamaCppLaunchSpec[]>(File.ReadAllText(args[2]),opts);
    await using var fleet=await LlamaCppFleet.OpenAsync(profiles!,specs!,CancellationToken.None);
    var live=new LocalInferenceProvider(fleet.RuntimeProfiles,fleet.Client);
    await live.ValidateAsync(CancellationToken.None);
    foreach(var r in fleet.Receipts)Console.WriteLine(JsonSerializer.Serialize(r));
    Console.WriteLine(JsonSerializer.Serialize(await fleet.ReleaseAsync()));
    return 0;
}
Console.Error.WriteLine("self-test | probe <trusted-local-model-profile-array.json> <trusted-local-direct-spec-array.json>");
return 2;
