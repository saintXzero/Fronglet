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
var setup=NamedModelSetup.From("Synthetic release acceptance",pp,new());
var plan=CapacityLabSession.Plan(setup,new("extended",1,1));
Need(plan[0].Ground==1&&plan[0].Sun==1,"start small");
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
