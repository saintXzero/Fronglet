using System.Globalization;
using Fronglet.Inference;

public static class CapacityLabRun
{
    public static async Task RunAsync(string[] args)
    {
        if(args.Length is <8 or >9||args.Length==9&&args[8]!="--private-examples")throw new ArgumentException("--capacity-lab SETUP_EXPORT MODE GROUND SUN SOAK_MINUTES ACCELERATION REPORT_JSON [--private-examples]");
        string output=Path.GetFullPath(args[7]);if(File.Exists(output))throw new IOException("Report already exists; choose a fresh private output path.");
        var setup=NamedSetupStore.ReadExport(Path.GetFullPath(args[1]));var request=new CapacityLabRequest(args[2],int.Parse(args[3],CultureInfo.InvariantCulture),int.Parse(args[4],CultureInfo.InvariantCulture),float.Parse(args[6],CultureInfo.InvariantCulture),int.Parse(args[5],CultureInfo.InvariantCulture),PrivateExamples:args.Length==9);request.Validate(setup);
        var session=new CapacityLabSession();using var stop=new CancellationTokenSource();ConsoleCancelEventHandler cancel=(_,e)=>{e.Cancel=true;stop.Cancel();};Console.CancelKeyPress+=cancel;
        try
        {
            var report=await session.RunAsync(setup,request,Path.Combine(Path.GetDirectoryName(output)!,"disposable"),new Progress<LabProgress>(p=>Console.WriteLine($"{p.Stage}: wall={p.WallSeconds:F1}s sim={p.SimSeconds:F1}s accepted={p.Accepted}/{p.Received} queue={p.Pending} permits={p.Permits}")),stop.Token);
            CapacityLabSession.WriteReport(output,report);Console.WriteLine("Private report: "+output+" | "+report.Cleanup);
            if(session.CleanupPending){try{await session.RetryCleanupAsync();Console.WriteLine("Subsequent cleanup retry verified; original report retains failure.");}catch(Exception e){Console.Error.WriteLine("Unresolved cleanup preserved: "+e.Message);}}
            if(report.Error!=null||report.Canceled||session.CleanupPending||report.Preflight?.Passed!=true)Environment.ExitCode=1;
        }
        finally{Console.CancelKeyPress-=cancel;}
    }
}
