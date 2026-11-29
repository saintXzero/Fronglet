using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;

/// <summary>Read-only saved-profile verification. All conversations are isolated and no save is written.</summary>
internal static class CurrentSetupRun
{
    public static async Task RunAsync(string saveId,bool fast=false)
    {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds");
        if(!Guid.TryParseExact(saveId,"N",out _))throw new ArgumentException("A saved-world ID is required.",nameof(saveId));
        var snapshot=SqliteWorldStore.Load(Path.Combine(root,saveId,"world.sqlite"));var world=Fronglet.Simulation.WorldSnapshots.Restore(snapshot);
        var profiles=ModelConfigurationStore.NormalizeAndValidate(snapshot.ModelProfiles??throw new InvalidDataException("No saved model profiles.")).Select(p=>p with{RequestTimeoutSeconds=fast?30:90,EnableThinking=fast?false:p.EnableThinking}).ToArray();
        var participants=world.Creatures.Where(f=>!f.IsDead).Select(f=>new BenchmarkParticipant(f.Id,f.Name,f.ModelProfile)).ToArray();
        Console.WriteLine($"CURRENT_SETUP_START participants={participants.Length} save={snapshot.SaveName} timeout_seconds={(fast?30:90)} thinking_override_off={fast}");
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,deadline.Token);
            Console.WriteLine("CURRENT_SETUP_LOADED owned="+string.Join(",",LocalModelSetup.OwnedModelIds));
            var progress=new Progress<BenchmarkProgress>(p=>Console.WriteLine($"CURRENT_SETUP_PROGRESS phase={p.Phase} completed={p.Completed}/{p.Total} active={p.ActiveRequests}"));
            var report=await CommunicationBenchmark.RunForSetupAsync(profiles,participants,progress,deadline.Token);
            Directory.CreateDirectory("reports/measurements");string file="reports/measurements/2026-11-29-current-model-pair"+(fast?"-fast":"")+".json";
            await File.WriteAllTextAsync(file,JsonSerializer.Serialize(new{description=fast?"Isolated exact saved 4B/9B assignments with Thinking disabled for this probe, 30-second saved timeout and automatic direct Qwen template. Owner save/settings are untouched.":"Read-only owner saved-profile probe; timeout increased from saved 30 to 90 seconds for diagnosis; new reasoning allowance 2048 and automatic prompt-validated JSON compatibility; no saved settings modified.",saveName=snapshot.SaveName,report},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine(report.ToSummary());Console.WriteLine("CURRENT_SETUP_RECORDED "+file);
        }
        finally
        {
            using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            var released=await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);Console.WriteLine("CURRENT_SETUP_CLEANED released="+string.Join(",",released));
        }
    }
}
