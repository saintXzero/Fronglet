using Fronglet.Inference;
using Fronglet.Simulation;
int checks=0; void Need(bool b,string msg){if(!b)throw new Exception(msg);checks++;}
var pressure=new V004StabilityGuard();
Need(pressure.Observe(0,0,0,null,null)==null,"no fabricated memory");
Need(pressure.Observe(1,0,0,512,1024)!=null,"low RAM must stop");
var overload=new V004StabilityGuard();
Need(overload.Observe(0,0,1,null,null)==null,"bounded initial work");
Need(overload.Observe(70,1,1,null,null)==null,"progress resets watchdog");
Need(overload.Observe(159,1,1,null,null)==null&&overload.Observe(161,1,1,null,null)!=null,"stall requires continuous unproductive time");
var growth=new V004StabilityGuard();Need(growth.Observe(30,0,0,2000,1048576)==null,"warm sample");
Need(growth.Observe(151,1,0,2000,300*1048576L)!=null,"sustained private growth");
var pp=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="probe-a",MaxFrongs=40,EnableThinking=true,ReasoningTokenBudget=1024,ConcurrencyLimit=1,ContextLength=4096},
    new(){RegistryId="sun-default",ApiModelId="probe-b",MaxFrongs=40,ConcurrencyLimit=1,ContextLength=4096}]);
var leaseProfiles=pp.Select(p=>p with{ContextLength=3072,BackendParallelPredictions=2,Endpoint="http://127.0.0.1:31028/v1"}).ToArray();
var comparison=ModelPreflight.EffectiveDirectLimits(pp,leaseProfiles);
Need(comparison.All(p=>p.ContextLength==3072&&p.RequestedBackendParallel==2)&&pp.All(p=>p.ContextLength==4096),"compare to reviewed native limits, not old saved request");
Need(comparison.Select(p=>p.Endpoint).SequenceEqual(pp.Select(p=>p.Endpoint))&&comparison[0].EnableThinking,"no backend URL, alias or Thinking migration");
try{ModelPreflight.EffectiveDirectLimits(pp,leaseProfiles.Select(p=>p with{ApiModelId="substitution"}).ToArray());throw new Exception("substitution accepted");}catch(InvalidDataException){checks++;}
var setup=NamedModelSetup.From("Synthetic release acceptance",pp,new());
var plan=CapacityLabSession.Plan(setup,new("extended",1,1));
Need(plan[0].Ground==1&&plan[0].Sun==1,"start small");
var skewedProduction=CapacityLabSession.Plan(setup,new("extended",7,1));
Need(skewedProduction[0].Ground==1&&skewedProduction[0].Sun==1,"explicit larger and skewed production workload still opens mixed 1+1");
var queuedFixture=CapacityLabSession.Plan(setup,new("extended",2,2),oversubscribedFixture:true);
Need(queuedFixture[0].Ground==2&&queuedFixture[0].Sun==2&&queuedFixture[0].Setup.Minds.InferencePermits==2,"bounded synthetic fixture retains intentional active/queued cancellation scenario");
Need(plan.Where(s=>s.Ground+s.Sun>2).All(s=>s.SkipReason!=null),"never dispatch over selected population");
Need(plan.All(s=>s.Setup.Profiles.Select(p=>p.EnableThinking).SequenceEqual(pp.Select(p=>p.EnableThinking))),"Thinking preserved");
Need(!new LabTokenCount(5,1,2).Total.HasValue && new LabTokenCount(0,2,2).Total==0,"unknown/known zero distinct");
var dir=Directory.CreateTempSubdirectory("fronglet-a5-probe-");
try{
var n=0;var tool=new SelectedToolBackend(_=>{n++;throw new InvalidDataException("Synthetic missing binding");},()=>BackendWorkloadLock.AcquireAt(dir.FullName));
var preview=tool.Preview();Need(n==0,"hub creation does not start models");
using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(5));
try{await preview.LoadAsync(pp,null,deadline.Token);throw new Exception("missing binding accepted");}
catch(InvalidDataException ex){Need(ex.Message.StartsWith("Synthetic"),"no Bionic fallback");}
Need(n==1&&!preview.CleanupPending,"failed preview releases exact workload lock");
using(var hold=BackendWorkloadLock.AcquireAt(dir.FullName)){
    var blocked=tool.Capacity();var report=await blocked.RunAsync(setup,new("quick",0,0),Path.GetTempPath(),null,deadline.Token);
    Need(n==1&&report.Error!=null&&!blocked.CleanupPending,"competing workload refused before resolve");
}
var open=tool.Capacity();var failed=await open.RunAsync(setup,new("quick",0,0),Path.GetTempPath(),null,deadline.Token);
Need(n==2&&failed.Error!=null&&!open.CleanupPending&&!failed.Recommendations.Any(r=>r.Eligible),"failed device/recipe is never a capacity pass");
Console.WriteLine($"V004_A5_PROBE_OK checks={checks} synthetic=true modelDispatches=0");

}finally{dir.Delete(recursive:true);}
