using System.Diagnostics;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.Simulation;
internal static class SixFrongRun
{
    public static async Task RunAsync(string id,bool fast)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("A world ID is required.");
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds",id,"world.sqlite");
        var saved=SqliteWorldStore.Load(path);var world=WorldSnapshots.Restore(saved);
        var profiles=saved.ModelProfiles!.Select(p=>fast?p with{EnableThinking=false}:p).ToArray();
        await LocalModelSetup.EnsureLoadedAsync(profiles,default);var provider=new LocalInferenceProvider(profiles);await provider.ValidateAsync(default);
        var contexts=world.Creatures.Where(f=>!f.IsDead).Select(world.Capture).ToArray();var timer=Stopwatch.StartNew();
        var rows=await Task.WhenAll(contexts.Select(async context=>
        {
            try{var decision=await provider.DecideAsync(context,default);var row=new{context.Name,context.ModelProfile,success=true,decision.Action,decision.Message,error=(string?)null};Console.WriteLine(JsonSerializer.Serialize(row));return (object)row;}
            catch(Exception error){var row=new{context.Name,context.ModelProfile,success=false,error=error.Message};Console.WriteLine(JsonSerializer.Serialize(row));return (object)row;}
        }));
        Directory.CreateDirectory("reports/measurements");string result="reports/measurements/2026-11-29-six-frong-"+(fast?"fast":"original")+".json";
        await File.WriteAllTextAsync(result,JsonSerializer.Serialize(new{description="Isolated actual gameplay decision contexts from the owner's six-creature save; no save modifications.",thinkingOverrideOff=fast,seconds=timer.Elapsed.TotalSeconds,participants=contexts.Length,provider.Completed,provider.Failed,provider.HttpRequests,provider.FailureReasons,provider.LastFailure,provider.LastRequestBudget,rows},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine("SIX_FRONG_RECORDED "+result);
        // Pre-existing models belong to the owner; this probe never claims them.
        await LocalModelSetup.ReleaseOwnedAsync();
    }
}
