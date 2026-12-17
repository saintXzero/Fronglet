using Fronglet.PlanAcceptance;
using var stop=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;stop.Cancel();};
try
{
    if(args is ["self-test"]){await PracticalPledgeChecks.Run();return 0;}
    if(args.Length>0&&args[0] is "pair-live" or "pair-mock")return await PairTrial.Run(args,stop.Token);
    Console.Error.WriteLine("Usage: self-test | pair-mock NEW_REPORT.json SECONDS ORDER | pair-live NEW_REPORT.json SECONDS ORDER COPIED_WORLD.sqlite VERIFIED_BORROWED_SPEC.json");
    return 2;
}
catch(Exception e){Console.Error.WriteLine("Run incomplete: "+e.GetType().Name+". "+(args.Length>0&&args[0]=="pair-live"?"Inspect private local inputs; no live details emitted.":e.ToString()));return 1;}
