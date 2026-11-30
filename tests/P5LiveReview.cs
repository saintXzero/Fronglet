using Fronglet.Inference;

public static class P5LiveReview
{
    // Deliberately bounded review of the production settlement evaluator. This
    // cancels its requested 30-minute stage; it is never a completed Soak result.
    public static async Task RunAsync(string setupPath,string output,int seconds)
    {
        if(seconds is <30 or >300)throw new ArgumentOutOfRangeException(nameof(seconds));
        if(File.Exists(output))throw new IOException("Choose a new private report path.");
        var setup=NamedSetupStore.ReadExport(Path.GetFullPath(setupPath));
        var session=new CapacityLabSession();using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        var request=new CapacityLabRequest("settlement",2,2,1,30,PrivateExamples:true);
        var report=await session.RunAsync(setup,request,Path.Combine(Path.GetDirectoryName(Path.GetFullPath(output))!,"p5-disposable"),new Progress<LabProgress>(p=>Console.WriteLine($"{p.Stage}: wall={p.WallSeconds:F1} sim={p.SimSeconds:F1} accepted={p.Accepted}/{p.Received} permits={p.Permits}")),stop.Token);
        report=report with{Interpretation=report.Interpretation+$" Bounded Sam review intentionally canceled after {seconds} total wall seconds; no full settlement-stage or Soak completion claim."};
        CapacityLabSession.WriteReport(output,report);
        Console.WriteLine($"P5_LIVE_REVIEW report={output} canceled={report.Canceled} cleanup={report.Cleanup}");
        if(session.CleanupPending)await session.RetryCleanupAsync();
        if(session.CleanupPending||report.Preflight?.Passed!=true)Environment.ExitCode=1;
    }
}
