using Fronglet.Inference;
using Fronglet.Simulation;

// Original review probes also run in the ordinary and aggregate suites.
public static class P4AcceptanceReview
{
    public static void Run()
    {
        int failed=0;
        void Check(bool ok,string name){Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)failed++;}
        Run(Check);
        Console.WriteLine($"P4 ACCEPTANCE REVIEW: {failed} failed");Environment.ExitCode=failed==0?0:1;
    }
    public static void Run(Action<bool,string> Check)
    {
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
        bool Eligible(LabStageReport stage,CapacityLabRequest? request=null)=>CapacityLabSession.Recommendations([stage],request??new("extended",1,1),false).Single(x=>x.Name=="normal").Eligible;
        Check(Eligible(sample),"P4 recommendation control: complete healthy measured fixture qualifies");
        foreach(string category in new[]{"ContextExceeded","ContextBudget","KvCapacity"})
        {
            // Two KV failures in 200 requests are repeated exhaustion while still
            // meeting the implementation's 99% percentage threshold.
            int failures=category=="KvCapacity"?2:1,total=failures*100,valid=total-failures;
            var metrics=clean with{HttpAttempts=total,DecisionsReceived=total,LogicalValid=valid,Accepted=valid,ValidHttp=valid,AttemptOutcomes=new Dictionary<string,long>{{"validated",valid},{category,failures}},DecisionOutcomes=new Dictionary<string,long>{{"accepted",valid},{category,failures}}};
            Check(!Eligible(sample with{Metrics=[metrics]}),"P4 recommendation refuses capacity failure even within percentage tolerance: "+category);
        }
        Check(!Eligible(sample with{Metrics=[clean with{AttemptOutcomes=new Dictionary<string,long>{{"validated",99},{"KvCapacity",1}}}]}),"P4 even one confirmed KV exhaustion vetoes recommendation");
        Check(!Eligible(sample with{Metrics=[clean with{Budgets=[new("action",32,0,32,4096,true,true,false)]}]}),"P4 explicitly context-limited budget vetoes recommendation");
        Check(!Eligible(sample with{Observed=[]}),"P4 recommendation requires backend observations, not vacuous empty evidence");
        Check(!Eligible(sample with{Observed=[observed[0]]}),"P4 recommendation requires both represented model observations");
        Check(!Eligible(sample with{Completed=false}),"P4 incomplete sample remains ineligible");
        Check(!Eligible(sample with{Metrics=[clean with{AttemptOutcomes=new Dictionary<string,long>{{"validated",100},{"ContextBudget",1}}}]}),"P4 recovered or predispatch capacity failure cannot be hidden behind valid logical decisions");
        Check(!Eligible(sample with{Metrics=[clean with{DecisionOutcomes=new Dictionary<string,long>{{"accepted",99},{"ContextExceeded",1}}}]}),"P4 logical-only capacity evidence vetoes recommendation");
        Check(!Eligible(sample with{Metrics=[clean with{DecisionOutcomes=new Dictionary<string,long>{{"accepted",100},{"after-window:KvCapacity",1}}}]}),"P4 after-window capacity failure vetoes recommendation");
        Check(!Eligible(sample with{Observed=[observed[0],observed[0]]}),"P4 duplicate registry cannot substitute for a missing profile");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{ResourceKey="other",InstanceId="other-instance"}]}),"P4 wrong resource identity refused");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{ContextLength=2048}]}),"P4 observed context below requested refused");
        Check(!Eligible(sample with{Metrics=[clean,clean with{Profile="sun-default",Budgets=[new("action",32,0,32,2048,true,false,false)]}]}),"P4 smaller actual context during a request cannot be hidden by a final good inventory");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{ContextLength=null}]}),"P4 unknown context refused");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{BackendSlots=0}]}),"P4 zero observed backend slots refused");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{BackendSlots=null}]}),"P4 unknown observed backend slots refused");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{Transport="prompt_json"}]}),"P4 mismatched transport refused");
        Check(!Eligible(sample with{Observed=[observed[0],observed[1] with{InstanceId=observed[0].InstanceId}]}),"P4 one endpoint alias cannot represent different resources");
        var shared=sample with{Requested=[RequestedModelSettings.From(profiles[0]),RequestedModelSettings.From(profiles[1] with{ApiModelId="small"})],Observed=[observed[0],observed[0] with{RegistryId="sun-default"}]};
        Check(Eligible(shared),"P4 shared exact model bindings remain eligible");
        Check(Eligible(sample with{Requested=[RequestedModelSettings.From(profiles[0] with{ApiModelId="test-ground"}),RequestedModelSettings.From(profiles[1])]}),"P4 explicit borrowed API instance selection remains eligible");
        Check(Eligible(sample with{PlannedSun=0,InitialSun=0,FinalLiving=1,Observed=[observed[0]]},new("extended",1,0)),"P4 single-species sample does not need unused profile observations");
        Check(!Eligible(sample with{Gpu=[]})&&!Eligible(sample with{Memory=[]})&&!Eligible(sample with{PostWarmupPrivateDelta=null}),"P4 missing required hardware telemetry cannot qualify");
    }
}
