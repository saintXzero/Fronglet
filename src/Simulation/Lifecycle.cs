using System.Numerics;

namespace Fronglet.Simulation;

public sealed class EggState(Guid id,Guid childId,Vector2 position,string species="ground")
{
    public Guid Id {get;}=id;
    public Guid ChildId {get;}=childId;
    public Vector2 Position {get;}=position;
    public string Species {get;}=species;
    public float Nourishment {get;internal set;}=35;
    public float Cleanliness {get;internal set;}=75;
    public float Stimulation {get;internal set;}=15;
    public float Warmth {get;internal set;}=70;
    public float Incubation {get;internal set;}
    public float Health {get;internal set;}=100;
    public string Status {get;internal set;}="Needs food and a little play";
}
public sealed record EggSave(Guid Id,Guid ChildId,float X,float Y,string Species,float Nourishment,float Cleanliness,float Stimulation,float Warmth,float Incubation,float Health);
public sealed record FrongLifeSave(Guid Id,double AgeSeconds,string LifeStage,float GrowthProgress,Guid? BirthEggId,float Cleanliness,float Stimulation);
public sealed record LifecycleSnapshot(int Version,List<EggSave> Eggs,List<FrongLifeSave> Frongs,List<Guid> HatchedEggIds)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Guid? WelcomedGroundVisitorId {get;init;}
}

public sealed partial class Frong
{
    public double AgeSeconds {get;internal set;}=180;
    public string LifeStage {get;internal set;}="adult";
    public float GrowthProgress {get;internal set;}=180;
    public Guid? BirthEggId {get;internal set;}
    public float Cleanliness {get;internal set;}=80;
    public float Stimulation {get;internal set;}=60;
}

public sealed partial class SimulationWorld
{
    public const float EggIncubationSeconds=75;
    public const float JuvenileGrowthSeconds=180;
    private readonly List<EggState> _eggs=[];
    private readonly HashSet<Guid> _hatchedEggIds=[];
    private bool _lifecycleInitialized;
    public IReadOnlyList<EggState> Eggs=>_eggs.AsReadOnly();

    /// <summary>New-world initialization only. Snapshot restoration always replaces this temporary state.</summary>
    public void InitializeLifecycle()
    {
        if(_lifecycleInitialized)return;
        _lifecycleInitialized=true;
        if(!Settings.StartWithEgg)return;
        Creatures.Clear();
        _eggs.Add(new(Guid.NewGuid(),Guid.NewGuid(),FindLand(new(790,500))));
    }
    public bool CareEgg(Guid id,string kind)
    {
        var egg=_eggs.Find(e=>e.Id==id&&e.Health>0);
        if(egg==null)return false;
        switch(kind)
        {
            case "feed":egg.Nourishment=Math.Min(100,egg.Nourishment+40);break;
            case "clean":egg.Cleanliness=Math.Min(100,egg.Cleanliness+45);break;
            case "play":egg.Stimulation=Math.Min(100,egg.Stimulation+45);break;
            case "warm":egg.Warmth=Math.Min(100,egg.Warmth+35);break;
            default:return false;
        }
        egg.Status=DescribeEgg(egg);SaveRevision++;
        PublishEvent("egg_care",egg.Position,egg.Id,.12f,"The observer tended an egg.",Guid.Empty);
        return true;
    }
    public bool CareFrong(Guid id,string kind)
    {
        var f=Creatures.Find(f=>f.Id==id&&!f.IsDead&&!f.Held);
        if(f==null)return false;
        bool helpful;
        switch(kind)
        {
            case "feed":helpful=f.Hunger>35;f.Hunger=Math.Max(0,f.Hunger-28);break;
            case "clean":helpful=f.Cleanliness<65;f.Cleanliness=Math.Min(100,f.Cleanliness+45);break;
            case "play":helpful=f.Stimulation<65;f.Stimulation=Math.Min(100,f.Stimulation+40);break;
            default:return false;
        }
        if(helpful&&Time>=f.NextObserverReward)
        {f.NextObserverReward=Time+30;f.ObserverAffinity=Math.Min(100,f.ObserverAffinity+1);f.ObserverTrust=Math.Min(100,f.ObserverTrust+.5f);}
        SaveRevision++;PublishEvent("care",f.Position,f.Id,.1f,"The observer offered care to a Frong.",Guid.Empty);return true;
    }
    public void StepLifecycle(float dt)
    {
        if(!float.IsFinite(dt)||dt<=0||dt>1)throw new ArgumentOutOfRangeException(nameof(dt));
        foreach(var f in Creatures.Where(f=>!f.IsDead))
        {
            f.AgeSeconds+=dt;f.Cleanliness=Math.Max(0,f.Cleanliness-dt*.035f);f.Stimulation=Math.Max(0,f.Stimulation-dt*.055f);
            if(f.LifeStage!="juvenile"||f.Held)continue;
            if(f.Hunger<65&&f.Energy>25&&f.Cleanliness>35&&f.Stimulation>20&&f.Health>=50)f.GrowthProgress=Math.Min(JuvenileGrowthSeconds,f.GrowthProgress+dt);
            if(f.GrowthProgress<JuvenileGrowthSeconds)continue;
            // Growing a container only adds empty capacity; possessions never return to a shared stock.
            int capacity=Math.Max(f.PersonalInventory.Capacity,Settings.InventorySlots);
            if(f.PersonalInventory.Capacity<capacity)
            {
                var adultInventory=new InventoryContainer(capacity);
                foreach(var item in f.PersonalInventory.Items)
                    if(!adultInventory.TryAdd(item.Kind,item.Quantity))throw new InvalidOperationException("Maturation could not retain possessions.");
                f.PersonalInventory=adultInventory;
            }
            f.LifeStage="adult";f.LastIntent="I have grown into my feet. There is more to discover.";
            f.Memories.Add(new(Time,Guid.Empty,"I grew into an adult after being cared for."));TrimMemories(f);f.Revision++;SaveRevision++;
            PublishEvent("growth",f.Position,f.Id,.3f,"A young Frong grew into an adult.");
        }
        foreach(var egg in _eggs.ToArray())
        {
            if(egg.Health<=0){egg.Status="The egg has been lost";continue;}
            egg.Nourishment=Math.Max(0,egg.Nourishment-dt*.14f);egg.Cleanliness=Math.Max(0,egg.Cleanliness-dt*.05f);egg.Stimulation=Math.Max(0,egg.Stimulation-dt*.09f);egg.Warmth=Math.Max(0,egg.Warmth-dt*.07f);
            bool comfortable=egg.Nourishment>=45&&egg.Cleanliness>=40&&egg.Stimulation>=30&&egg.Warmth>=35;
            if(comfortable)
            {egg.Health=Math.Min(100,egg.Health+dt*.3f);if(egg.Health>=40)egg.Incubation=Math.Min(EggIncubationSeconds,egg.Incubation+dt);}
            egg.Status=DescribeEgg(egg);
            if(new[]{egg.Nourishment,egg.Cleanliness,egg.Stimulation,egg.Warmth}.Any(v=>v<10))egg.Health=Math.Max(0,egg.Health-dt*.25f);
            if(egg.Health<=0){egg.Status="The egg has been lost";SaveRevision++;continue;}
            if(!comfortable||egg.Health<40||egg.Incubation<EggIncubationSeconds)continue;
            if(!WithinBirthCaps(egg))
            {egg.Status="Ready to hatch · population limit reached";continue;}
            HatchEgg(egg);
        }
    }
    private bool WithinBirthCaps(EggState egg)
    {
        int otherEggs=_eggs.Count(e=>e.Id!=egg.Id&&e.Health>0),speciesEggs=_eggs.Count(e=>e.Id!=egg.Id&&e.Health>0&&e.Species==egg.Species);
        int speciesLimit=egg.Species=="ground"?Settings.GroundPopulationCap:Settings.SunPopulationCap;
        return Creatures.Count(f=>!f.IsDead)+otherEggs<Settings.PopulationCap&&Creatures.Count(f=>!f.IsDead&&f.Species==egg.Species)+speciesEggs<speciesLimit;
    }
    private string DescribeEgg(EggState egg)=>egg.Health<=0?"The egg has been lost":egg.Nourishment<45?"Needs food":egg.Cleanliness<40?"Needs cleaning":egg.Stimulation<30?"Needs a little play":egg.Warmth<35?"Needs warmth":egg.Health<40?"Recovering with gentle care":egg.Incubation>=EggIncubationSeconds?WithinBirthCaps(egg)?"Ready to hatch":"Ready to hatch · population limit reached":"Growing quietly";
    private void HatchEgg(EggState egg)
    {
        if(_hatchedEggIds.Contains(egg.Id)||Creatures.Any(f=>f.Id==egg.ChildId))return;
        var young=new Frong(egg.ChildId,"Bii-kru-pi",egg.Species,egg.Position)
        {LifeStage="juvenile",AgeSeconds=0,GrowthProgress=0,BirthEggId=egg.Id,Hunger=18,Energy=90,Cleanliness=egg.Cleanliness,Stimulation=Math.Max(45,egg.Stimulation),LastIntent="A wide new world. I have just hatched."};
        Creatures.Add(young);InitializeEconomy(applyStartingNeeds:true);young.PersonalInventory=new(Math.Min(3,Settings.InventorySlots));
        young.Memories.Add(new(Time,Guid.Empty,FrongKnowledge.HatchMemory));
        _hatchedEggIds.Add(egg.Id);_eggs.Remove(egg);SaveRevision++;
        PublishEvent("hatching",egg.Position,young.Id,.45f,"An egg hatched into a young Frong.");
    }
    public LifecycleSnapshot CaptureLifecycle()=>new(1,
        _eggs.Select(e=>new EggSave(e.Id,e.ChildId,e.Position.X,e.Position.Y,e.Species,e.Nourishment,e.Cleanliness,e.Stimulation,e.Warmth,e.Incubation,e.Health)).ToList(),
        Creatures.Select(f=>new FrongLifeSave(f.Id,f.AgeSeconds,f.LifeStage,f.GrowthProgress,f.BirthEggId,f.Cleanliness,f.Stimulation)).ToList(),_hatchedEggIds.ToList()){WelcomedGroundVisitorId=_welcomedGroundVisitorId};
    public void RestoreLifecycle(LifecycleSnapshot? snapshot)
    {
        if(snapshot==null)
        {
            _eggs.Clear();_hatchedEggIds.Clear();_welcomedGroundVisitorId=null;_lifecycleInitialized=true;
            foreach(var f in Creatures){f.AgeSeconds=180;f.LifeStage="adult";f.GrowthProgress=180;f.BirthEggId=null;f.Cleanliness=80;f.Stimulation=60;}
            return;
        }
        if(snapshot.Version!=1||snapshot.Eggs==null||snapshot.Frongs==null||snapshot.HatchedEggIds==null||snapshot.Eggs.Count>64||snapshot.Frongs.Count!=Creatures.Count||snapshot.Frongs.Count>10000||snapshot.HatchedEggIds.Count>10000
            ||snapshot.Eggs.Any(e=>e==null)||snapshot.Frongs.Any(f=>f==null)||snapshot.Eggs.Select(e=>e.Id).Distinct().Count()!=snapshot.Eggs.Count||snapshot.Eggs.Select(e=>e.ChildId).Distinct().Count()!=snapshot.Eggs.Count
            ||snapshot.Frongs.Select(f=>f.Id).Distinct().Count()!=snapshot.Frongs.Count||snapshot.HatchedEggIds.Any(id=>id==Guid.Empty)||snapshot.HatchedEggIds.Distinct().Count()!=snapshot.HatchedEggIds.Count)
            throw new InvalidDataException("Invalid lifecycle snapshot.");
        var restoredEggs=new List<EggState>();
        foreach(var e in snapshot.Eggs)
        {
            if(e.Id==Guid.Empty||e.ChildId==Guid.Empty||snapshot.Eggs.Any(other=>other.Id==e.ChildId)||snapshot.HatchedEggIds.Contains(e.Id)||Creatures.Any(f=>f.Id==e.ChildId||f.Id==e.Id)||e.Species is not("ground" or "sun")
                ||!CanWalk(new(e.X,e.Y))||new[]{e.X,e.Y,e.Nourishment,e.Cleanliness,e.Stimulation,e.Warmth,e.Incubation,e.Health}.Any(v=>!float.IsFinite(v))
                ||new[]{e.Nourishment,e.Cleanliness,e.Stimulation,e.Warmth,e.Health}.Any(v=>v<0||v>100)||e.Incubation<0||e.Incubation>EggIncubationSeconds)
                throw new InvalidDataException("Invalid saved egg.");
            restoredEggs.Add(new(e.Id,e.ChildId,new(e.X,e.Y),e.Species){Nourishment=e.Nourishment,Cleanliness=e.Cleanliness,Stimulation=e.Stimulation,Warmth=e.Warmth,Incubation=e.Incubation,Health=e.Health});
        }
        foreach(var state in snapshot.Frongs)
        {
            if(!Creatures.Any(f=>f.Id==state.Id)||!double.IsFinite(state.AgeSeconds)||state.AgeSeconds<0||state.AgeSeconds>1e10||state.LifeStage is not("adult" or "juvenile")
                ||new[]{state.GrowthProgress,state.Cleanliness,state.Stimulation}.Any(v=>!float.IsFinite(v))||state.GrowthProgress<0||state.GrowthProgress>JuvenileGrowthSeconds
                ||state.Cleanliness<0||state.Cleanliness>100||state.Stimulation<0||state.Stimulation>100||state.LifeStage=="adult"&&state.GrowthProgress!=JuvenileGrowthSeconds
                ||state.LifeStage=="juvenile"&&state.BirthEggId==null||state.BirthEggId is {} eggId&&!snapshot.HatchedEggIds.Contains(eggId))
                throw new InvalidDataException("Invalid saved life stage.");
        }
        if(snapshot.Frongs.Where(f=>f.BirthEggId!=null).Select(f=>f.BirthEggId).Distinct().Count()!=snapshot.Frongs.Count(f=>f.BirthEggId!=null))throw new InvalidDataException("Two Frongs share one birth egg.");
        if(snapshot.WelcomedGroundVisitorId is {} guest && (guest==Guid.Empty||!Creatures.Any(f=>f.Id==guest&&f.Species=="ground")||!snapshot.Frongs.Any(f=>f.Id==guest&&f.BirthEggId==null&&f.LifeStage=="adult")))
            throw new InvalidDataException("Invalid first-visitor receipt.");
        _welcomedGroundVisitorId=snapshot.WelcomedGroundVisitorId;
        // Commit only after every record validates, preserving existing live state on rejection.
        _eggs.Clear();_eggs.AddRange(restoredEggs);_hatchedEggIds.Clear();_hatchedEggIds.UnionWith(snapshot.HatchedEggIds);_lifecycleInitialized=true;
        foreach(var egg in _eggs)egg.Status=DescribeEgg(egg);
        foreach(var state in snapshot.Frongs)
        {var f=Creatures.Find(f=>f.Id==state.Id)!;f.AgeSeconds=state.AgeSeconds;f.LifeStage=state.LifeStage;f.GrowthProgress=state.GrowthProgress;f.BirthEggId=state.BirthEggId;f.Cleanliness=state.Cleanliness;f.Stimulation=state.Stimulation;}
    }
}
