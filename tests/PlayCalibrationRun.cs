using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Persistence;
internal static class PlayCalibrationRun
{
    public static async Task RunAsync(string id)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("A world ID is required.");
        var save=SqliteWorldStore.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds",id,"world.sqlite"));var profiles=save.ModelProfiles!;
        using var stop=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await LocalModelSetup.EnsureLoadedAsync(profiles,stop.Token);var progress=new Progress<CalibrationProgress>(p=>Console.WriteLine($"CALIBRATION {p.Stage} completed={p.Completed}/{p.Planned} permits_in_use={p.Active}"));
            var report=await PlayCalibration.RunAsync(profiles,40,true,progress,stop.Token);Directory.CreateDirectory("reports/measurements");string file="reports/measurements/2026-11-29-play-calibration.json";await File.WriteAllTextAsync(file,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine($"CALIBRATION_RECORDED responsive_permits={report.ResponsivePermits} canceled={report.Canceled} "+file);foreach(var preset in report.Presets)Console.WriteLine($"PRESET {preset.Name} verified={preset.Verified} permits={preset.Minds.InferencePermits} "+preset.Status);
        }
        finally{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(35));await LocalModelSetup.ReleaseOwnedAsync(cleanup.Token);}
    }
}
