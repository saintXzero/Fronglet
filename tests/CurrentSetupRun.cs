using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;

/// <summary>Read-only saved-profile verification. All conversations are isolated and no save is written.</summary>
internal static class CurrentSetupRun
{
    public static async Task RunAsync(string saveId)
    {
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds");
        var session=new WorldLibrary(root).Load(saveId);
        var profiles=session.Profiles.Select(p=>p with{RequestTimeoutSeconds=90}).ToArray();
        var participants=session.World.Creatures.Where(f=>!f.IsDead).Select(f=>new BenchmarkParticipant(f.Id,f.Name,f.ModelProfile)).ToArray();
        Console.WriteLine($"CURRENT_SETUP_START participants={participants.Length} save={session.Entry.Name} timeout_override_seconds=90");
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,deadline.Token);
            Console.WriteLine("CURRENT_SETUP_LOADED owned="+string.Join(",",LocalModelSetup.OwnedModelIds));
            var progress=new Progress<BenchmarkProgress>(p=>Console.WriteLine($"CURRENT_SETUP_PROGRESS phase={p.Phase} completed={p.Completed}/{p.Total} active={p.ActiveRequests}"));
            var report=await CommunicationBenchmark.RunForSetupAsync(profiles,participants,progress,deadline.Token);
            Directory.CreateDirectory("reports/measurements");string file="reports/measurements/2026-11-28-current-model-pair.json";
            await File.WriteAllTextAsync(file,JsonSerializer.Serialize(new{description="Read-only owner saved-profile probe; timeout increased from saved 30 to 90 seconds for diagnosis; default new reasoning allowance 2048; no saved settings modified.",saveName=session.Entry.Name,report},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine(report.ToSummary());Console.WriteLine("CURRENT_SETUP_RECORDED "+file);
        }
        finally
        {
            using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            var released=await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);Console.WriteLine("CURRENT_SETUP_CLEANED released="+string.Join(",",released));
        }
    }
}
