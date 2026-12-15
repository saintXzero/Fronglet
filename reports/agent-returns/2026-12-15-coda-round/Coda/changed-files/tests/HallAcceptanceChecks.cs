using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

// The saved snapshot is the replay authority. Seed labels alone are not: world
// construction creates GUIDs, and personalities are derived from those identities.
internal sealed record HallFrozenInput(string Case,int Seed,int? ModelSeed,WorldSave Snapshot,Dictionary<Guid,double> NextDecisions,string Prelude)
{
    internal SimulationWorld Restore()
    {
        if(Snapshot.Settings.Seed!=Seed||Snapshot.Settings.Mode!="real"||Snapshot.ModelProfiles!=null)throw new InvalidDataException("Invalid frozen hall input.");
        var w=WorldSnapshots.Restore(Snapshot);
        if(w.Creatures.Count!=3||w.Buildings.Count(b=>b.Kind=="town_hall")!=1||NextDecisions.Count!=3)throw new InvalidDataException("Invalid hall fixture shape.");
        foreach(var f in w.Creatures)
        {
            if(!NextDecisions.TryGetValue(f.Id,out double due)||!double.IsFinite(due))throw new InvalidDataException("Missing frozen decision schedule.");
            f.NextDecision=due;
        }
        return w;
    }
}
internal sealed record HallMatrixOptions(int[] Seeds,string[] Cases,int WallSeconds,int SimSeconds,int TraceCapacity,string Arm)
{
    internal void Validate()
    {
        if(Seeds.Length is <1 or >8||Seeds.Any(s=>s<=0)||Seeds.Distinct().Count()!=Seeds.Length||Cases.Length is <1 or >4||Cases.Distinct().Count()!=Cases.Length||Cases.Any(c=>c is not("staged" or "ordinary" or "self-care" or "depleted-arrival"))||WallSeconds is <30 or >300||SimSeconds is <15 or >300||TraceCapacity is <1 or >65536||Arm is not("canonical" or "A" or "B"))throw new ArgumentException("Use 1–8 distinct positive seeds, distinct valid cases, 30–300 wall / 15–300 sim seconds, capacity 1–65536 and arm canonical/A/B.");
    }
}
internal sealed record HallMatrixTrial(string Id,string Case,int Seed,string? FrozenHash=null,string State="planned",string? Error=null,bool CleanupVerified=false,string? ResultHash=null);
internal sealed record HallMatrixManifest(int Version,Guid RunId,string SetupHash,string DefaultsHash,string Implementation,HallMatrixOptions Options,HallMatrixTrial[] Trials,string? Fingerprint=null,string? BindingHash=null,string? ReplaySource=null);

internal static class HallAcceptanceMatrix
{
    internal static readonly JsonSerializerOptions Json=new(){PropertyNameCaseInsensitive=true};
    internal const int Version=1;
    internal static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    internal static string HashObject<T>(T value)=>Hash(JsonSerializer.SerializeToUtf8Bytes(value));
    private static string FileHash(string path,long cap)
    {
        using var stream=File.OpenRead(path);if(stream.Length>cap)throw new InvalidDataException("Private artifact exceeds bounded size: "+Path.GetFileName(path));return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    private static T Read<T>(string path,long cap) where T:class
    {
        using var stream=File.OpenRead(path);if(stream.Length>cap)throw new InvalidDataException("Private input too large.");return JsonSerializer.Deserialize<T>(stream,Json)??throw new InvalidDataException("Empty private input.");
    }
    private const long SnapshotCap=16*1024*1024, ResultCap=256L*1024*1024, ManifestCap=1024*1024;
    internal static string SetupHash(NamedModelSetup setup)=>HashObject(setup.Validated());
    internal static string Implementation=>typeof(HallAcceptanceMatrix).Assembly.ManifestModule.ModuleVersionId+"/"+typeof(SimulationWorld).Assembly.ManifestModule.ModuleVersionId;
    private static string ManifestPath(string directory)=>Path.Combine(directory,"manifest.json");
    private static string FrozenPath(string directory,HallMatrixTrial trial)=>Path.Combine(directory,trial.Id+".frozen.json");
    private static string ResultPath(string directory,HallMatrixTrial trial)=>Path.Combine(directory,trial.Id+".jsonl");
    private static void Save(string directory,HallMatrixManifest m)=>NamedSetupStore.WriteAtomic(ManifestPath(directory),m,true);
    internal static string InputFingerprint(HallMatrixManifest m)=>HashObject(new{m.Version,m.SetupHash,m.DefaultsHash,m.Implementation,m.Options,m.ReplaySource,inputs=m.Trials.Select(t=>new{t.Id,t.Case,t.Seed,t.FrozenHash})});
    internal static string BindingFingerprint(RuntimeBindingObservation[] bindings)=>HashObject(bindings.OrderBy(b=>b.RegistryId).Select(b=>new{b.RegistryId,b.ResourceKey,b.ContextLength,b.BackendSlots,b.Transport,b.Ownership,borrowedIdentity=b.Ownership=="owned"?null:b.InstanceId}));
    internal static string PrivateDirectory(string output)
    {
        string path=Path.GetFullPath(output);
        for(DirectoryInfo? parent=new(path);parent!=null;parent=parent.Parent)
        {
            if(parent.Exists&&(parent.Attributes&FileAttributes.ReparsePoint)!=0)throw new ArgumentException("Reparse-point output directories are not supported.");
            if(Directory.Exists(Path.Combine(parent.FullName,".git"))||File.Exists(Path.Combine(parent.FullName,".git")))
            {
                string relative=Path.GetRelativePath(parent.FullName,path);
                if(!relative.StartsWith("work"+Path.DirectorySeparatorChar,StringComparison.Ordinal))throw new ArgumentException("Use private output outside the checkout or under work/ (not work itself).");
                break;
            }
        }
        return path;
    }
    internal static HallMatrixTrial[] Plan(HallMatrixOptions options)
    {
        options.Validate();return options.Seeds.SelectMany(seed=>options.Cases.Select(c=>(seed,c))).Select((x,i)=>new HallMatrixTrial($"{i:D3}-{x.c}-{x.seed}",x.c,x.seed)).ToArray();
    }
    private static void At(Frong f,Vector2 point,Vector2 facing)
    {f.Position=f.PreviousPosition=f.Target=point;f.FacingDirection=facing;f.FaceTarget=null;f.Velocity=Vector2.Zero;f.Route.Clear();f.Action="wait";}
    private static void Require(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
    private static WorldSave SeededBase(int seed,CancellationToken stop)
    {
        // Same explicit construction prelude as the existing staged fixture, but
        // actual terrain/RNG are initialized using the requested seed.
        var w=SettlementFixture.CreateWithHallGoal(new(){Mode="mock",Seed=seed,InitialPopulation=3,StartingHunger=0,StartingEnergy=100,DayLengthSeconds=3600,AutosaveEnabled=false});
        for(int i=0;i<7200&&!w.Buildings.Any(b=>b.Kind=="town_hall");i++){if(i%100==0)stop.ThrowIfCancellationRequested();w.Step(.05f);}
        var hall=w.Buildings.Single(b=>b.Kind=="town_hall");w.Props.Clear();w.Foods.Clear();
        foreach(string food in SimulationWorld.FoodTypes)w.Inventory[food]=0;
        var start=w.FindLand(hall.Center-new Vector2(90,0));
        for(int i=0;i<3;i++)
        {
            var f=w.Creatures[i];At(f,i==0?start:hall.Center,Vector2.UnitX);f.Hunger=i==1?50:20;f.Energy=100;f.NextSocialTime=w.Time+1000;f.NextDecision=w.Time;
            Require(w.AssignHouse(hall.Id,f.Id),"Fixture hall assignment failed.");
        }
        w.PlaceFood(w.FindLand(start+new Vector2(100,0)),"mushroom");w.Foods.Single().Portions=2;
        return WorldSnapshots.Capture(w);
    }
    internal static HallFrozenInput Freeze(WorldSave baseline,string scenario,NamedModelSetup setup,WorldSettings defaults)
    {
        var settings=setup.CopyInto(baseline.Settings with{Mode="real",PersonalityDefaults=defaults.PersonalityDefaults,CreatureDefaultsByType=defaults.CreatureDefaultsByType});
        var w=WorldSnapshots.Restore(baseline with{Settings=settings});
        if(w.Creatures.GroupBy(f=>f.Species).Any(g=>g.Count()>setup.Profiles.Single(p=>p.RegistryId==g.Key+"-default").MaxFrongs))throw new InvalidOperationException("Selected setup cannot support three fixture actors.");
        foreach(var f in w.Creatures)
        {
            f.Personality=Personality.FromIdentity(f.Id,w.Settings.Seed,defaults.DefaultsForType(f.Species).Personality);
            if(scenario=="staged")f.Personality=f.Personality with{Generosity=1,Greed=0};
            f.NextDecision=w.Time;
        }
        string prelude="Scripted hall construction; three residents, two existing mushroom portions, fixed starting positions and needs (20/50/20 hunger, 100 energy), social start delayed. No measured-trajectory edits.";
        var hall=w.Buildings.Single();var donor=w.Creatures[0];var other=w.Creatures[1];var food=w.Foods.Single();
        if(scenario=="self-care")
        {
            var origin=donor.Position;At(donor,food.Position,Vector2.UnitX);Require(w.TakeFood(donor.Id,food.Id),"Self-care fixture collection failed.");At(donor,origin,Vector2.UnitX);donor.Hunger=90;
            prelude+=" Self-care control: one existing portion moved to actor 0's inventory and hunger set to 90 before freeze; alternative choices remain legitimate.";
        }
        else if(scenario=="depleted-arrival")
        {
            // Prepare a real meal goal and withdraw its only portion BEFORE the
            // measurement. This is a scripted mechanical control, not a donation.
            var traveller=w.Creatures[0];var resident=w.Creatures[1];var origin=traveller.Position;
            At(resident,food.Position,Vector2.UnitX);Require(w.TakeFood(resident.Id,food.Id),"Depletion control collection failed.");At(resident,hall.Center,Vector2.UnitX);Require(w.DepositItem(resident.Id,hall.Id,"mushroom"),"Depletion control deposit failed.");
            At(traveller,origin,Vector2.Normalize(hall.Center-origin));traveller.Hunger=50;
            var c=w.Capture(traveller);int i=c.SettlementOffers?.ToList().FindIndex(o=>o.Action=="eat_hall")??-1;Require(i>=0,"Depletion control had no real meal offer.");traveller.PendingRequest=c.RequestId;
            Require(w.Apply(new(c,new("settle"+i,traveller.Position,"Scripted prelude only"))),"Depletion control goal failed.");Require(w.TakeStoredItem(resident.Id,hall.Id,"mushroom"),"Depletion control withdrawal failed.");
            prelude+=" Depleted-arrival control: actual pre-run deposit, scripted meal selection, and actual pre-run withdrawal; no prelude events count as voluntary evidence, restored trip has no measured request ID.";
        }
        var input=new HallFrozenInput(scenario,w.Settings.Seed,w.Settings.Seed,WorldSnapshots.Capture(w),w.Creatures.ToDictionary(f=>f.Id,f=>f.NextDecision),prelude);
        // Validate the same serialization/restore boundary used by a resumed trial.
        var roundTrip=JsonSerializer.Deserialize<HallFrozenInput>(JsonSerializer.SerializeToUtf8Bytes(input),Json)!;_ = roundTrip.Restore();return roundTrip;
    }
    private static void WriteFrozen(string directory,HallMatrixTrial t,HallFrozenInput input)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(input);if(bytes.Length>SnapshotCap)throw new InvalidDataException("Frozen input too large.");
        using var file=new FileStream(FrozenPath(directory,t),FileMode.CreateNew,FileAccess.Write,FileShare.None);file.Write(bytes);file.Flush(true);
    }
    internal static HallMatrixManifest Prepare(string directory,HallMatrixOptions options,NamedModelSetup setup,WorldSettings defaults,CancellationToken stop=default)
    {
        var m=new HallMatrixManifest(Version,Guid.NewGuid(),SetupHash(setup),HashObject(defaults),Implementation,options,Plan(options));Save(directory,m);
        foreach(int seed in options.Seeds)
        {
            WorldSave? baseline=null;string? failure=null;
            try{stop.ThrowIfCancellationRequested();baseline=SeededBase(seed,stop);}catch(Exception e){failure=Bounded(e.Message);}
            for(int i=0;i<m.Trials.Length;i++)if(m.Trials[i].Seed==seed)
            {
                var t=m.Trials[i];
                try
                {
                    stop.ThrowIfCancellationRequested();
                    if(baseline==null)throw new InvalidOperationException("Seeded fixture unavailable: "+failure);
                    WriteFrozen(directory,t,Freeze(baseline,t.Case,setup,defaults));m.Trials[i]=t with{FrozenHash=FileHash(FrozenPath(directory,t),SnapshotCap)};
                }
                catch(Exception e){m.Trials[i]=t with{State=e is OperationCanceledException?"cancelled":"failed",Error="fixture preparation: "+Bounded(e.Message),CleanupVerified=true};}
                Save(directory,m);
            }
        }
        m=m with{Fingerprint=InputFingerprint(m)};Save(directory,m);return m;
    }
    private static string Bounded(string s)=>s.Length>600?s[..600]:s;
    internal static HallMatrixManifest ReadManifest(string directory)
    {
        var m=Read<HallMatrixManifest>(ManifestPath(directory),ManifestCap);var plan=Plan(m.Options);
        if(m.Version!=Version||m.RunId==Guid.Empty||m.Trials.Length!=plan.Length||m.Fingerprint==null||m.Fingerprint!=InputFingerprint(m))throw new InvalidDataException("Incomplete or changed manifest; do not resume.");
        for(int i=0;i<plan.Length;i++)
        {
            var t=m.Trials[i];if(t.Id!=plan[i].Id||t.Case!=plan[i].Case||t.Seed!=plan[i].Seed||t.State is not("planned" or "running" or "completed" or "cancelled" or "failed"))throw new InvalidDataException("Invalid trial plan/state.");
            if(t.FrozenHash!=null&&FileHash(FrozenPath(directory,t),SnapshotCap)!=t.FrozenHash)throw new InvalidDataException("Frozen input changed: "+t.Id);
            if(t.FrozenHash==null&&(t.State is not("failed" or "cancelled")||!t.CleanupVerified))throw new InvalidDataException("Missing frozen input: "+t.Id);
            if(t.ResultHash!=null&&FileHash(ResultPath(directory,t),ResultCap)!=t.ResultHash)throw new InvalidDataException("Result stream changed: "+t.Id);
            if(t.State=="completed"&&(!t.CleanupVerified||t.ResultHash==null))throw new InvalidDataException("Incomplete completed trial receipt.");
        }
        return m;
    }
    internal static HallMatrixManifest Resume(string directory,HallMatrixOptions options,NamedModelSetup setup,WorldSettings defaults)
    {
        var m=ReadManifest(directory);
        if(m.SetupHash!=SetupHash(setup)||m.DefaultsHash!=HashObject(defaults)||m.Implementation!=Implementation||HashObject(m.Options)!=HashObject(options)||m.ReplaySource!=null)throw new InvalidDataException("Settings, implementation, plan or world defaults changed; use a new run directory.");
        // An abrupt process exit has no trustworthy cleanup receipt. Record it,
        // preserve partial bytes and stop; never replay an already-started trial.
        for(int i=0;i<m.Trials.Length;i++)if(m.Trials[i].State=="running")
        {m.Trials[i]=m.Trials[i] with{State="failed",Error="Interrupted before terminal receipt; backend cleanup unverified."};Save(directory,m);}
        if(m.Trials.Any(t=>(t.State is "failed" or "cancelled")&&!t.CleanupVerified))throw new InvalidOperationException("Unresolved prior cleanup. Review private evidence and start a new run only after Sam verifies backend state.");
        return m;
    }
    internal static HallMatrixManifest PrepareReplay(string directory,string sourceDirectory,string trialId,string arm,NamedModelSetup setup)
    {
        if(arm is not("A" or "B"))throw new ArgumentException("Replay requires explicit A or B arm.");
        var source=ReadManifest(sourceDirectory);if(source.SetupHash!=SetupHash(setup))throw new InvalidDataException("Replay setup differs from frozen setup.");
        var original=source.Trials.Single(t=>t.Id==trialId);if(original.FrozenHash==null)throw new InvalidDataException("Trial has no frozen input.");
        var options=source.Options with{Seeds=[original.Seed],Cases=[original.Case],Arm=arm};var t=Plan(options).Single();
        File.Copy(FrozenPath(sourceDirectory,original),FrozenPath(directory,t),false);t=t with{FrozenHash=FileHash(FrozenPath(directory,t),SnapshotCap)};
        if(t.FrozenHash!=original.FrozenHash)throw new InvalidDataException("Replay bytes changed.");
        var m=new HallMatrixManifest(Version,Guid.NewGuid(),source.SetupHash,source.DefaultsHash,Implementation,options,[t],BindingHash:source.BindingHash,ReplaySource:source.RunId+"/"+original.Id+"/"+original.FrozenHash);
        m=m with{Fingerprint=InputFingerprint(m)};Save(directory,m);return m;
    }
    internal static HallFrozenInput ReadFrozen(string directory,HallMatrixManifest m,string trialId)
    {var t=m.Trials.Single(x=>x.Id==trialId);if(t.FrozenHash==null||FileHash(FrozenPath(directory,t),SnapshotCap)!=t.FrozenHash)throw new InvalidDataException("Frozen input absent or changed.");return Read<HallFrozenInput>(FrozenPath(directory,t),SnapshotCap);}
    internal static object ReplayOrder(HallMatrixManifest m)=>m.Trials.Where(t=>t.FrozenHash!=null).Select((t,i)=>new{t.Id,t.Case,t.Seed,t.FrozenHash,order=i%2==0?new[]{"A","B"}:new[]{"B","A"}}).ToArray();
    internal delegate Task TrialExecutor(HallFrozenInput input,string output,Action<RuntimeBindingObservation[]> observe,Action cleanup,CancellationToken stop);
    internal static async Task<HallMatrixManifest> Execute(string directory,HallMatrixManifest m,TrialExecutor run,CancellationToken stop)
    {
        for(int i=0;i<m.Trials.Length;i++)
        {
            if(stop.IsCancellationRequested)break;
            var t=m.Trials[i];if(t.State!="planned")continue;
            bool cleanup=false;string path=ResultPath(directory,t);m.Trials[i]=t=t with{State="running"};Save(directory,m);
            try
            {
                if(FileHash(FrozenPath(directory,t),SnapshotCap)!=t.FrozenHash)throw new InvalidDataException("Frozen bytes changed before trial.");
                var input=Read<HallFrozenInput>(FrozenPath(directory,t),SnapshotCap);if(input.Seed!=t.Seed||input.Case!=t.Case)throw new InvalidDataException("Frozen trial identity mismatch.");
                await run(input,path,bindings=>
                {
                    string hash=BindingFingerprint(bindings);
                    if(m.BindingHash!=null&&m.BindingHash!=hash)throw new InvalidDataException("Observed backend binding changed; start a new run after review.");
                    if(m.BindingHash==null){m=m with{BindingHash=hash};Save(directory,m);}
                },()=>cleanup=true,stop);
                if(!cleanup)throw new InvalidOperationException("Cleanup was not verified.");
                m.Trials[i]=t with{State="completed",CleanupVerified=true,ResultHash=FileHash(path,ResultCap)};
            }
            catch(Exception e)
            {
                string? hash=null;try{if(File.Exists(path))hash=FileHash(path,ResultCap);}catch(IOException){}catch(InvalidDataException){}
                m.Trials[i]=t with{State=e is OperationCanceledException?"cancelled":"failed",Error=Bounded(e.GetType().Name+": "+e.Message),CleanupVerified=cleanup,ResultHash=hash};Save(directory,m);break;
            }
            Save(directory,m);
        }
        return m;
    }
    // Stream one line at a time; don't retain raw prompt/telemetry rows in the compact report.
    internal static object Compact(string directory,HallMatrixManifest m)
    {
        var trials=new List<object>();
        foreach(var t in m.Trials)
        {
            JsonElement? counts=null,beneficiaries=null,voluntary=null;bool? complete=null,conserved=null;bool torn=false;string? ended=null;int? captures=null;
            string path=ResultPath(directory,t);
            if(t.ResultHash!=null&&File.Exists(path))foreach(string line in File.ReadLines(path))
            {
                try
                {
                    using var doc=JsonDocument.Parse(line);var r=doc.RootElement;
                    if(!r.TryGetProperty("kind",out var kind))continue;
                    if(kind.GetString()=="hall_trace_summary")
                    {
                        complete=r.GetProperty("traceComplete").GetBoolean();ended=r.GetProperty("ended").GetString();var report=r.GetProperty("report");counts=report.GetProperty("reasonCounts").Clone();
                        beneficiaries=report.GetProperty("strictNoncontributorBeneficiaries").Clone();voluntary=report.GetProperty("observedVoluntaryChainBeneficiaries").Clone();captures=report.GetProperty("funnels").EnumerateArray().Sum(f=>f.GetProperty("captures").GetInt32());
                    }
                    else if(kind.GetString()=="hall_result")conserved=r.GetProperty("conserved").GetBoolean();
                }
                catch(JsonException){torn=true;} // torn or malformed row stays censored
            }
            if(torn)complete=false;
            bool eligible=t.State=="completed"&&complete==true&&conserved==true;
            trials.Add(new{t.Id,t.Case,t.Seed,t.State,t.Error,t.CleanupVerified,t.FrozenHash,t.ResultHash,traceComplete=complete,conserved,ended,torn,stockedCaptureCount=captures,reasonCounts=counts,strictBeneficiaries=eligible?beneficiaries:null,observedVoluntaryChain=eligible?voluntary:null});
        }
        return new{m.RunId,m.Fingerprint,m.SetupHash,m.BindingHash,m.Options.Arm,states=m.Trials.GroupBy(t=>t.State).ToDictionary(g=>g.Key,g=>g.Count()),trials,note="Separate cohorts, not matched interventions. Stage counts have different denominators. Missing/partial telemetry is unknown; no opportunity or alternative is not unwillingness. Backend seed requested, support unverified. No adoption or efficiency claim."};
    }
    internal static string SummaryTable(object compact)
    {
        using var doc=JsonDocument.Parse(JsonSerializer.Serialize(compact));var root=doc.RootElement;
        var text=new System.Text.StringBuilder("# Living Hall acceptance (private)\n\nSeparate fixture cohorts; no matched intervention or adoption claim. Counts at different stages have different denominators. Missing or partial observations are not negative evidence.\n\n| Trial | Seed | Case | State | Complete trace | Conserved | Stocked captures | Strict physical beneficiaries | Observed choice/transfer chain |\n|---|---:|---|---|---|---|---:|---:|---:|\n");
        string Value(JsonElement r,string name)=>!r.TryGetProperty(name,out var v)||v.ValueKind==JsonValueKind.Null?"unknown":v.ValueKind==JsonValueKind.Array?v.GetArrayLength().ToString():v.ToString();
        foreach(var row in root.GetProperty("trials").EnumerateArray())
            text.AppendLine("| "+string.Join(" | ",new[]{"Id","Seed","Case","State","traceComplete","conserved","stockedCaptureCount","strictBeneficiaries","observedVoluntaryChain"}.Select(k=>Value(row,k)))+" |");
        foreach(var row in root.GetProperty("trials").EnumerateArray())
        {
            text.AppendLine("\n## "+Value(row,"Id"));if(row.GetProperty("reasonCounts").ValueKind!=JsonValueKind.Object){text.AppendLine("No report observed; reason counts unknown.");continue;}
            text.AppendLine("| Stage | Observed reason | Count |\n|---|---|---:|");
            foreach(var group in row.GetProperty("reasonCounts").EnumerateObject())
                if(group.Value.ValueKind==JsonValueKind.Object)foreach(var reason in group.Value.EnumerateObject())text.AppendLine($"| {group.Name} | {reason.Name.Replace("|","/").Replace("\n"," ")} | {reason.Value} |");
                else text.AppendLine($"| {group.Name} | observed subtotal | {group.Value} |");
        }
        return text.ToString();
    }

}

internal static class HallAcceptanceChecks
{
    internal static NamedModelSetup TestSetup()=>NamedModelSetup.From("loopback fixture",[new(){RegistryId="ground-default",ApiModelId="hall-ground",Endpoint="http://127.0.0.1:9999/v1"},new(){RegistryId="sun-default",ApiModelId="hall-sun",Endpoint="http://127.0.0.1:9999/v1"}],new WorldSettings());
    internal static async Task RunAsync(Action<bool,string> check)
    {
        var setup=TestSetup();var defaults=new WorldSettings();var options=new HallMatrixOptions([4317,4318],["staged","ordinary"],30,15,65536,"canonical");
        check(HallAcceptanceMatrix.Plan(options).Select(t=>(t.Seed,t.Case)).SequenceEqual(new[]{(4317,"staged"),(4317,"ordinary"),(4318,"staged"),(4318,"ordinary")}),"Hall matrix preserves every seed/case and declared iteration order");
        var frozen=WorldSnapshots.Capture(HallProvisioningChecks.Fixture());var staged=HallAcceptanceMatrix.Freeze(frozen,"staged",setup,defaults);var ordinary=HallAcceptanceMatrix.Freeze(frozen,"ordinary",setup,defaults);
        var w=ordinary.Restore();var other=ordinary.Restore();check(w.Creatures.Select(f=>f.Id).SequenceEqual(staged.Restore().Creatures.Select(f=>f.Id))&&w.Creatures.All(f=>f.Personality==Personality.FromIdentity(f.Id,4317,defaults.DefaultsForType(f.Species).Personality))&&staged.Restore().Creatures.All(f=>f.Personality.Generosity==1&&f.Personality.Greed==0),"Hall frozen ordinary traits derive from defaults; staged bias explicit, same initial identities");
        check(w.RandomState==other.RandomState&&w.Creatures.Select(f=>(f.Id,f.Position,f.NextDecision)).SequenceEqual(other.Creatures.Select(f=>(f.Id,f.Position,f.NextDecision))),"Hall exact frozen restores preserve RNG, actor identities, positions and explicit schedules");
        var self=HallAcceptanceMatrix.Freeze(frozen,"self-care",setup,defaults).Restore();check(self.Creatures[0].Hunger==90&&self.Creatures[0].PersonalInventory.Count("mushroom")==1&&Math.Abs(self.FoodSupplyForDiagnostics()-w.FoodSupplyForDiagnostics())<.001,"Hall self-care prelude transfers real existing food without duplication");
        var depleted=HallAcceptanceMatrix.Freeze(frozen,"depleted-arrival",setup,defaults).Restore();var traceDepleted=new HallOpportunityTrace();depleted.HallOpportunityDiagnostics=traceDepleted;double depletedSupply=depleted.FoodSupplyForDiagnostics();
        for(int i=0;i<4000&&depleted.SettlementGoals.Count>0;i++)depleted.Step(.05f);
        check(depleted.SettlementGoals.Count==0&&traceDepleted.Rows.Select(r=>r.Data).OfType<HallPhysical>().Any(p=>p.Stage=="arrived_depleted"&&p.RequestId==null)&&!traceDepleted.Rows.Select(r=>r.Data).OfType<HallPhysical>().Any(p=>p.Stage=="hall_meal")&&Math.Abs(depletedSupply+depleted.FoodProducedForDiagnostics-depleted.FoodConsumedForDiagnostics-depleted.FoodSupplyForDiagnostics())<.001,"Hall frozen depleted-arrival control uses actual saved goal, no measured request or meal, finite supply conserved");
        var donor=Guid.NewGuid();var eater=Guid.NewGuid();var hall=Guid.NewGuid();var different=Guid.NewGuid();var ledger=new List<(long Sequence,SettlementEvent Event)>();
        void E(string kind,Guid? actor,Guid h,string food,int n)=>ledger.Add((ledger.Count,new(0,kind,actor,h,food,n)));
        E("hall_meal",eater,hall,"apple",1);E("hall_food_deposited",donor,hall,"apple",1);E("hall_meal",donor,hall,"apple",1);E("hall_meal",eater,different,"apple",1);E("hall_meal",eater,hall,"berries",1);E("hall_food_deposited",donor,hall,"berries",0);
        check(HallOpportunityReport.StrictBeneficiaries(ledger).Length==0,"Hall strict beneficiaries reject pre-deposit, own, wrong hall/kind and zero-quantity events");
        E("hall_meal",eater,hall,"apple",1);check(HallOpportunityReport.StrictBeneficiaries(ledger).SequenceEqual(new[]{eater}),"Hall strict beneficiary requires matching earlier finite deposit");E("hall_food_deposited",eater,hall,"apple",1);check(HallOpportunityReport.StrictBeneficiaries(ledger).Length==0,"Hall contributor later in trial is excluded retrospectively");
        using(var report=JsonDocument.Parse(JsonSerializer.Serialize(HallOpportunityReport.Build([],0,false))))check(report.RootElement.GetProperty("observedVoluntaryChainBeneficiaries").ValueKind==JsonValueKind.Null&&report.RootElement.GetProperty("strictNoncontributorBeneficiaries").ValueKind==JsonValueKind.Null,"Hall incomplete zero-opportunity trace is unknown, not failure to cooperate");
        string directory=Path.Combine(Path.GetTempPath(),"fronglet-hall-matrix-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try
        {
            // Persist real frozen inputs without repeating expensive terrain construction in this storage fixture.
            var one=options with{Seeds=[4317]};var trials=HallAcceptanceMatrix.Plan(one);for(int i=0;i<trials.Length;i++)
            {byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(i==0?staged:ordinary);File.WriteAllBytes(Path.Combine(directory,trials[i].Id+".frozen.json"),bytes);trials[i]=trials[i] with{FrozenHash=HallAcceptanceMatrix.Hash(bytes)};}
            var m=new HallMatrixManifest(1,Guid.NewGuid(),HallAcceptanceMatrix.SetupHash(setup),HallAcceptanceMatrix.HashObject(defaults),HallAcceptanceMatrix.Implementation,one,trials);m=m with{Fingerprint=HallAcceptanceMatrix.InputFingerprint(m)};NamedSetupStore.WriteAtomic(Path.Combine(directory,"manifest.json"),m,false);
            using var cancel=new CancellationTokenSource();int calls=0;
            async Task Execute(HallFrozenInput input,string path,Action<RuntimeBindingObservation[]> observe,Action cleanup,CancellationToken stop)
            {
                // Actual queue + Apply using a deterministic provider. No network or owner setup access.
                var world=input.Restore();var trace=new HallOpportunityTrace();world.HallOpportunityDiagnostics=trace;var provider=new WaitProvider();
                await using(var scheduler=new CognitionScheduler(provider,2,8,5){DecisionQueued=c=>trace.Queued(world.Time,c)})
                {
                    trace.BeginPass();try{world.SampleHallOpportunityWindow();world.QueueDecisions(scheduler);}finally{trace.EndPass();}
                    int expected=trace.Rows.Count(r=>r.Data is HallQueued);int got=0;var timer=System.Diagnostics.Stopwatch.StartNew();while(got<expected&&timer.Elapsed.TotalSeconds<5)
                    {while(scheduler.TryTake(out var result)){bool applied=world.Apply(result!);trace.Result(world,result!,applied);got++;}if(got<expected)await Task.Delay(2);}
                    if(expected==0||got!=expected)throw new InvalidOperationException("Matrix queue fixture did not execute all admitted decisions.");
                    world.Step(.05f);world.CancelCognition();
                }
                using(var writer=new StreamWriter(path)){HallOpportunityReport.WriteRows(trace.Rows,row=>writer.WriteLine(JsonSerializer.Serialize(row)));writer.WriteLine(JsonSerializer.Serialize(new{kind="hall_trace_summary",traceComplete=trace.Complete,ended="test_tick",report=HallOpportunityReport.Build(trace.Rows,world.Time)}));writer.WriteLine(JsonSerializer.Serialize(new{kind="hall_result",conserved=Math.Abs(world.FoodSupplyForDiagnostics()-input.Restore().FoodSupplyForDiagnostics())<.001}));}
                observe([]);cleanup();calls++;if(calls==1)cancel.Cancel();
            }
            m=await HallAcceptanceMatrix.Execute(directory,m,Execute,cancel.Token);check(m.Trials[0].State=="completed"&&m.Trials[1].State=="planned"&&calls==1,"Hall matrix cancellation between trials persists completed and unstarted rows");
            m=HallAcceptanceMatrix.Resume(directory,one,setup,defaults);m=await HallAcceptanceMatrix.Execute(directory,m,Execute,default);check(calls==2&&m.Trials.All(t=>t.State=="completed"),"Hall matrix resumes only unstarted trials, never repeats completed run");
            bool mismatch=false;try{HallAcceptanceMatrix.Resume(directory,one,setup with{DecisionIntervalSeconds=4},defaults);}catch(InvalidDataException){mismatch=true;}check(mismatch,"Hall matrix rejects changed setup on resume");
            mismatch=false;try{HallAcceptanceMatrix.Resume(directory,one,setup,defaults with{StartingHunger=31});}catch(InvalidDataException){mismatch=true;}check(mismatch,"Hall matrix rejects changed world defaults on resume");
            mismatch=false;try{HallAcceptanceMatrix.Resume(directory,one with{WallSeconds=31},setup,defaults);}catch(InvalidDataException){mismatch=true;}check(mismatch,"Hall matrix rejects changed trial limits on resume");
            string replay=Path.Combine(directory,"replay");Directory.CreateDirectory(replay);var arm=HallAcceptanceMatrix.PrepareReplay(replay,directory,m.Trials[0].Id,"A",setup);check(arm.Trials[0].FrozenHash==m.Trials[0].FrozenHash&&arm.RunId!=m.RunId,"Hall replay uses byte-identical frozen input with independent run identity");
            using var activeStop=new CancellationTokenSource();var blocking=new BlockingProvider();
            var interrupted=await HallAcceptanceMatrix.Execute(replay,arm,async(input,path,_,cleanup,token)=>
            {
                var world=input.Restore();var trace=new HallOpportunityTrace();world.HallOpportunityDiagnostics=trace;
                var scheduler=new CognitionScheduler(blocking,1,8,5){DecisionQueued=c=>trace.Queued(world.Time,c)};
                try
                {
                    trace.BeginPass();try{world.SampleHallOpportunityWindow();world.QueueDecisions(scheduler);}finally{trace.EndPass();}
                    await blocking.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));activeStop.Cancel();token.ThrowIfCancellationRequested();
                }
                finally
                {
                    world.CancelCognition();await scheduler.DisposeAsync();while(scheduler.TryTake(out var result))trace.Result(world,result!,false,true);
                    using(var writer=new StreamWriter(path)){HallOpportunityReport.WriteRows(trace.Rows,row=>writer.WriteLine(JsonSerializer.Serialize(row)));writer.WriteLine("partial");}
                    cleanup();
                }
            },activeStop.Token);
            check(interrupted.Trials[0].State=="cancelled"&&interrupted.Trials[0].ResultHash!=null&&blocking.Cancelled.Task.IsCompletedSuccessfully,"Hall active cancellation drains actual scheduler provider and preserves partial terminal receipt");
            using(var compact=JsonDocument.Parse(JsonSerializer.Serialize(HallAcceptanceMatrix.Compact(replay,interrupted))))
            {var row=compact.RootElement.GetProperty("trials")[0];check(row.GetProperty("traceComplete").ValueKind==JsonValueKind.False&&row.GetProperty("strictBeneficiaries").ValueKind==JsonValueKind.Null,"Hall cancelled torn stream remains censored, not a negative result");}
            string failed=Path.Combine(directory,"failed");Directory.CreateDirectory(failed);var failure=HallAcceptanceMatrix.PrepareReplay(failed,directory,m.Trials[0].Id,"B",setup);
            failure=await HallAcceptanceMatrix.Execute(failed,failure,(_,path,_,_,_)=>{File.WriteAllText(path,"partial\n");throw new IOException("scripted unresolved cleanup");},default);
            check(failure.Trials[0].State=="failed"&&!failure.Trials[0].CleanupVerified,"Hall failed trial records unresolved cleanup without retrying");

            File.AppendAllText(Path.Combine(directory,m.Trials[0].Id+".frozen.json")," ");mismatch=false;try{HallAcceptanceMatrix.Resume(directory,one,setup,defaults);}catch(InvalidDataException){mismatch=true;}check(mismatch,"Hall matrix detects frozen byte changes before resume");
        }
        finally{Directory.Delete(directory,true);}
    }
    private sealed class BlockingProvider:IInferenceProvider
    {
        public string Label=>"Deterministic cancellable matrix test";
        public TaskCompletionSource Started{get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled{get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<Decision> DecideAsync(DecisionContext c,CancellationToken stop)
        {Started.TrySetResult();try{await Task.Delay(Timeout.Infinite,stop);return new Decision("wait",c.Position,"Unexpected completion");}finally{if(stop.IsCancellationRequested)Cancelled.TrySetResult();}}
    }
    private sealed class WaitProvider:IInferenceProvider
    {public string Label=>"Deterministic matrix storage test";public Task<Decision> DecideAsync(DecisionContext c,CancellationToken stop)=>Task.FromResult(new Decision("wait",c.Position,"Scripted test only"));}
}
