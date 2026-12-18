using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.Simulation;

// Opt-in, local-only evaluation. No general network endpoint, automatic install or reconfiguration.
// Counters here cover this probe only, not the owner's earlier unrelated acceptance runs.
internal static class KitchenWorkTrial
{
    // Existing, unchanged mock policy is deliberately not taught to choose the new action.
    // Useful as a refusal/control check, never a stand-in for spontaneous LLM behavior.
    internal static async Task Mock()
    {
        var seed=KitchenShiftChecks.Fixture(true);var worldBytes=JsonSerializer.SerializeToUtf8Bytes(WorldSnapshots.Capture(seed));
        var provider=new MockInferenceProvider();var ids=new[]{0,1};int observed=0,selected=0;
        foreach(int actorIndex in ids)foreach(bool arm in actorIndex==0?new[]{false,true}:new[]{true,false})
        {
            var w=WorldSnapshots.Restore(JsonSerializer.Deserialize<WorldSave>(worldBytes)!);w.AutonomousWorkCandidateEnabled=arm;
            var actor=w.Creatures[actorIndex];var c=w.Capture(actor);actor.PendingRequest=c.RequestId;int index=c.SettlementOffers!.ToList().FindIndex(o=>o.Action==SimulationWorld.AutonomousKitchenAction);
            if(arm&&index<0 || !arm&&index>=0)throw new InvalidOperationException("Run the integrated Dot checkout; unexpected candidate wiring.");
            var d=await provider.DecideAsync(c,CancellationToken.None);bool applied=w.Apply(new(c,d));
            if(index>=0)observed++;if(index>=0&&d.Action=="settle"+index)selected++;
            Console.WriteLine(JsonSerializer.Serialize(new{arm=arm?"candidate":"control",actor=actor.Species,eligible=index>=0,action=d.Action,applied}));
        }
        Console.WriteLine($"FRONGLET_KITCHEN_MOCK_PAIRED_OK synthetic=True fixtureSha256={Convert.ToHexString(SHA256.HashData(worldBytes))} offered={observed} selected={selected} modelRequests=0");
    }

    internal static async Task Run(string setupPath,string specPath)
    {
        foreach(string path in new[]{setupPath,specPath})
            if(!Path.IsPathFullyQualified(path)||!File.Exists(path)||new FileInfo(path).Length>128*1024)throw new InvalidDataException("A small explicit absolute local setup file is required.");
        var setup=NamedSetupStore.ReadExport(setupPath);
        var specs=JsonSerializer.Deserialize<LlamaCppLaunchSpec[]>(File.ReadAllBytes(specPath),
            new JsonSerializerOptions{PropertyNameCaseInsensitive=true,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow})
            ??throw new InvalidDataException("Direct specification missing.");
        var seed=KitchenShiftChecks.Fixture(true);
        var frozen=WorldSnapshots.Capture(seed);
        // Same actor, byte-identical initial world plus settings and profile budgets, both arms;
        // never override the action. This is a staged opportunity, not a town-wide adoption study.
        frozen=frozen with{Settings=setup.CopyInto(frozen.Settings),ModelProfiles=setup.Profiles};
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(frozen);
        var verify=WorldSnapshots.Restore(frozen);verify.AutonomousWorkCandidateEnabled=true;
        if(!verify.Capture(verify.Creatures[0]).SettlementOffers!.Any(o=>o.Action==SimulationWorld.AutonomousKitchenAction))
            throw new InvalidOperationException("Run the integrated Dot checkout; work offer is not wired.");
        Console.WriteLine(JsonSerializer.Serialize(new{kind="header",fixture="staged kitchen, free model choice",worldSha256=Convert.ToHexString(SHA256.HashData(bytes)),setupFingerprint=SetupFingerprint.Compute(setup.Profiles,setup.Minds),backend="explicit direct; no fallback",armsPerSpecies=2,orders="ground=control/candidate, sun=candidate/control",seedSupport="unknown"}));
        using var gate=BackendWorkloadLock.Acquire();using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(8));
        ConsoleCancelEventHandler handler=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=handler;
        try{
            await using var fleet=await LlamaCppFleet.OpenAsync(setup.Profiles,specs,stop.Token);
            var ready=new LocalInferenceProvider(fleet.RuntimeProfiles,fleet.Client){RequireFullAllowance=true};
            await ready.ValidateAsync(stop.Token);
            for(int rep=0;rep<2;rep++)foreach(var arm in rep==0?new[]{false,true}:new[]{true,false})
            {
                var world=WorldSnapshots.Restore(frozen);world.AutonomousWorkCandidateEnabled=arm;var actor=world.Creatures[rep];
                var provider=new LocalInferenceProvider(fleet.RuntimeProfiles,fleet.Client){RequireFullAllowance=true};
                var c=world.Capture(actor);actor.PendingRequest=c.RequestId;
                var clock=Stopwatch.StartNew();int index=c.SettlementOffers?.ToList().FindIndex(o=>o.Action==SimulationWorld.AutonomousKitchenAction)??-1;
                if(arm&&index<0 || !arm&&index>=0)throw new InvalidOperationException("Unexpected candidate availability in this staged opportunity.");
                string result="unresolved";bool selected=false,applied=false,completed=false;int meals=0;
                try{
                    var choice=await provider.DecideAsync(c,stop.Token);selected=index>=0&&choice.Action=="settle"+index;
                    applied=world.Apply(new(c,choice));result=applied?(selected?"selected shift":"other legitimate option"):"world rejected choice";
                    var kitchen=world.Buildings.Single();var before=kitchen.Stock.GetValueOrDefault("meals_served");
                    for(int i=0;i<600;i++)world.Step(.1f,false);
                    meals=kitchen.Stock.GetValueOrDefault("meals_served")-before;completed=selected&&applied&&meals==1&&actor.WorkplaceId==null;
                }
                catch(ModelResponseException ex){result="provider failure: "+ex.Category;}
                finally{
                    Console.WriteLine(JsonSerializer.Serialize(new{kind="trial",arm=arm?"candidate":"control",rep,species=actor.Species,eligible=index>=0,selected,applied,completed,meals,result,requests=provider.HttpRequests,retries=provider.Retries,knownInput=provider.ReportedInputTokens,knownOutput=provider.OutputTokens,input=provider.InputTokens,output=provider.TotalOutputTokens,reasoning=provider.ReasoningTokens,decisionLatencyMs=provider.LastLatencyMs,wallMs=clock.ElapsedMilliseconds,cacheUsage=(long?)null}));
                }
            }
            var released=await fleet.ReleaseAsync();Console.WriteLine(JsonSerializer.Serialize(new{kind="cleanup",receipts=released.Select(r=>new{r.Mode,r.Outcome,r.RemoteQuiescenceProven})}));
        }finally{Console.CancelKeyPress-=handler;}
    }
}
