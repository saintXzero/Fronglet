using System.Reflection;
using Fronglet.Inference;
using Fronglet.Simulation;

// Review probes intentionally remain separate until Coda repairs their failures.
public static class P4AcceptanceReview
{
    public static void Run()
    {
        int failed=0;
        void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
        var clean=new LabMetrics(false).Snapshot().Single(x=>x.Profile=="overall") with
        {
            HttpAttempts=100,ValidHttp=100,DecisionsReceived=100,LogicalValid=100,Accepted=100,
            Logical=new(100,100,200,null),Reaction=new(100,200,300,null),
            AttemptOutcomes=new Dictionary<string,long>{{"validated",100}},
            DecisionOutcomes=new Dictionary<string,long>{{"accepted",100}}
        };
        var minds=new CognitionTuning();
        ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="small",ContextLength=4096,BackendParallelPredictions=2},new(){RegistryId="sun-default",ApiModelId="larger",ContextLength=4096,BackendParallelPredictions=2}];
        RuntimeBindingObservation[] observed=[new("ground-default","small","test-ground","borrowed",4096,2,"schema"),new("sun-default","larger","test-sun","borrowed",4096,2,"schema")];
        var sample=new LabStageReport("sustained candidate normal","normal",1,1,1,1,2,120,120,120,1,4,2,0,2,.5,2,new Dictionary<string,int>(),profiles.Select(RequestedModelSettings.From).ToArray(),minds,3,5,observed,"synthetic-policy-fixture",[clean],
            [new(30,new("fixture",1,null,100_000_000,100_000_000,0),10_000_000,4096,[])],
            [new(30,0,"fixture GPU",30,1024,12288)],[],0,0,null,true);
        var method=typeof(CapacityLabSession).GetMethod("Recommendations",BindingFlags.NonPublic|BindingFlags.Static)!;
        bool Eligible(LabStageReport stage)=>((LabRecommendation[])method.Invoke(null,[new List<LabStageReport>{stage},new CapacityLabRequest("extended",1,1),false])!).Single(x=>x.Name=="normal").Eligible;
        Check(Eligible(sample),"P4 recommendation control: complete healthy measured fixture qualifies");
        foreach(string category in new[]{"ContextExceeded","ContextBudget","KvCapacity"})
        {
            // Two KV failures in 200 requests are repeated exhaustion while still
            // meeting the implementation's 99% percentage threshold.
            int failures=category=="KvCapacity"?2:1,total=failures*100,valid=total-failures;
            var metrics=clean with{HttpAttempts=total,DecisionsReceived=total,LogicalValid=valid,Accepted=valid,ValidHttp=valid,AttemptOutcomes=new Dictionary<string,long>{{"validated",valid},{category,failures}},DecisionOutcomes=new Dictionary<string,long>{{"accepted",valid},{category,failures}}};
            Check(!Eligible(sample with{Metrics=[metrics]}),"P4 recommendation refuses capacity failure even within percentage tolerance: "+category);
        }
        Check(!Eligible(sample with{Observed=[]}),"P4 recommendation requires backend observations, not vacuous empty evidence");
        Check(!Eligible(sample with{Observed=[observed[0]]}),"P4 recommendation requires both represented model observations");
        Check(!Eligible(sample with{Completed=false}),"P4 incomplete sample remains ineligible");
        Console.WriteLine($"P4 ACCEPTANCE REVIEW: {failed} failed");Environment.ExitCode=failed==0?0:1;
    }
}
