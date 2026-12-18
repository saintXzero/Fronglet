using Fronglet.Inference;
using Fronglet.Simulation;
using System.Numerics;
using System.Text.Json;

public static class LifecycleChecks
{
    public static void Run(Action<bool,string> Check)
    {
        void Tick(SimulationWorld world,float seconds){for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)world.Step(.05f);}
        void Tend(SimulationWorld world){foreach(var egg in world.Eggs){world.CareEgg(egg.Id,"feed");world.CareEgg(egg.Id,"clean");world.CareEgg(egg.Id,"play");world.CareEgg(egg.Id,"warm");}}
        void Grow(SimulationWorld world,float seconds)
        {
            for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)
            {
                foreach(var f in world.Creatures.Where(f=>!f.IsDead))
                {if(f.Hunger>35)world.CareFrong(f.Id,"feed");if(f.Cleanliness<60)world.CareFrong(f.Id,"clean");if(f.Stimulation<50)world.CareFrong(f.Id,"play");}
                world.Step(.05f);
            }
        }
        bool Invalid(Action action){try{action();return false;}catch(InvalidDataException){return true;}}
        SimulationWorld NewEgg(int groundCap=40,int cap=40)=>new(new WorldSettings{StartWithEgg=true,GroundPopulationCap=groundCap,PopulationCap=cap,InitialPopulation=Math.Min(2,cap)});
        var adultFixture=new SimulationWorld(new WorldSettings());var adultIds=adultFixture.Creatures.Select(f=>f.Id).ToArray();adultFixture.InitializeLifecycle();
        Check(adultFixture.Eggs.Count==0&&adultFixture.Creatures.Count==2&&adultFixture.Creatures.All(f=>f.LifeStage=="adult")&&adultIds.SequenceEqual(adultFixture.Creatures.Select(f=>f.Id)),"legacy adult fixture stays adult and lifecycle initialization is idempotent");
        var world=NewEgg();var egg=world.Eggs.Single();Guid eggId=egg.Id,childId=egg.ChildId;
        Check(world.Creatures.Count==0&&world.CanWalk(egg.Position)&&egg.Species=="ground"&&eggId!=childId,"one-egg world starts with one distinct ground egg on valid land");
        var scheduler=new CognitionScheduler(new MockInferenceProvider(),1,4);
        Check(world.QueueDecisions(scheduler)==0,"an unhatched egg never consumes a creature inference request");scheduler.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Tick(world,40);
        Check(world.Creatures.Count==0&&egg.Incubation==0&&egg.Status.Contains("food"),"neglected egg does not hatch merely because time passed");
        float before=egg.Nourishment;Check(!world.CareEgg(egg.Id,"invented")&&egg.Nourishment==before,"unknown egg care is rejected without modifying state");
        Tend(world);Check(egg.Incubation==0&&egg.Nourishment>before&&egg.Cleanliness==100&&egg.Stimulation>30&&egg.Warmth>70,"feeding cleaning play and warmth improve care without instant hatching");
        Tick(world,30);Check(world.Creatures.Count==0&&egg.Incubation is >29 and <31,"comfortable egg advances physical incubation without spawning early");
        var captured=WorldSnapshots.Capture(world);var serialized=JsonSerializer.Deserialize<WorldSave>(JsonSerializer.Serialize(captured))!;var restored=WorldSnapshots.Restore(serialized);
        Check(restored.Eggs.Single().Id==eggId&&restored.Eggs.Single().ChildId==childId&&Math.Abs(restored.Eggs.Single().Incubation-egg.Incubation)<.001&&restored.Creatures.Count==0,"save-load mid-incubation preserves egg identity future child and care progress");
        Tend(world);Tend(restored);Tick(world,46);Tick(restored,46);
        var juvenile=world.Creatures.Single();var restoredYoung=restored.Creatures.Single();
        Check(world.Eggs.Count==0&&juvenile.Id==childId&&restoredYoung.Id==childId&&juvenile.BirthEggId==eggId&&juvenile.LifeStage=="juvenile"&&juvenile.ModelProfile=="ground-default","cared egg hatches exactly its persisted child with correct species and model profile");
        Check(juvenile.PersonalInventory.Capacity==3&&juvenile.Personality==restoredYoung.Personality,"new juvenile has bounded inventory and stable independent personality");
        world.InitializeLifecycle();Tick(world,3);Check(world.Creatures.Count==1&&world.Eggs.Count==0,"reinitializing and further ticks cannot duplicate a hatched child");
        world.PlayerGiveItem(juvenile.Id,"apple",2);world.PlayerGiveItem(juvenile.Id,"timber",3);Grow(world,40);
        var youngSave=WorldSnapshots.Capture(world);var youngCopy=WorldSnapshots.Restore(youngSave);var copied=youngCopy.Creatures.Single();
        Check(copied.Id==childId&&copied.LifeStage=="juvenile"&&Math.Abs(copied.AgeSeconds-juvenile.AgeSeconds)<.001&&copied.PersonalInventory.Count("apple")==2&&copied.PersonalInventory.Capacity==3,"juvenile age growth and owned belongings round-trip together");
        Grow(world,181);Grow(youngCopy,181);
        Check(juvenile.LifeStage=="adult"&&copied.LifeStage=="adult"&&juvenile.PersonalInventory.Capacity==6&&juvenile.PersonalInventory.Count("apple")==2&&juvenile.PersonalInventory.Count("timber")==3&&world.Creatures.Count==1,"well-cared juvenile matures once and expands inventory without duplicating possessions");
        Check(juvenile.Memories.Any(m=>m.Text.Contains("grew into an adult"))&&world.LocalEvents.Any(e=>e.Type=="growth"),"maturation becomes a persistent memory and local awareness event");
        EggVisitorChecks.Run(Check,world);
        var limited=NewEgg(0);Tend(limited);Tick(limited,76);
        Check(limited.Creatures.Count==0&&limited.Eggs.Single().Status.Contains("limit"),"a ready egg waits for its species population cap instead of bypassing it");
        limited.UpdateSpeciesLimits(1,40);limited.Step(.05f);Check(limited.Creatures.Count==1&&limited.Eggs.Count==0,"raising the species cap allows one already-ready cared egg to hatch");
        var full=NewEgg(40,1);var blocker=new Frong(Guid.NewGuid(),"Existing adult","ground",full.Eggs.Single().Position);full.Creatures.Add(blocker);full.InitializeEconomy();Tend(full);Tick(full,76);
        Check(full.Creatures.Count==1&&full.Eggs.Count==1,"living population capacity reserves births without overwriting another creature");
        blocker.IsDead=true;blocker.Health=0;blocker.DeathCause="crushed";blocker.Action="dead";full.Step(.05f);
        Check(full.Creatures.Count==2&&full.Creatures.Count(f=>!f.IsDead)==1&&full.Eggs.Count==0,"retained corpse does not block a valid living-population hatch");
        var stalled=NewEgg();Tend(stalled);Tick(stalled,76);var child=stalled.Creatures.Single();child.Hunger=90;child.Cleanliness=0;child.Stimulation=0;float growth=child.GrowthProgress;Tick(stalled,20);
        Check(child.GrowthProgress==growth&&child.AgeSeconds>20,"poor juvenile care stops growth while chronological age still advances");
        Check(stalled.CareFrong(child.Id,"feed")&&stalled.CareFrong(child.Id,"feed")&&stalled.CareFrong(child.Id,"clean")&&stalled.CareFrong(child.Id,"play"),"juvenile care supports feeding cleanliness and stimulation");Tick(stalled,1);
        Check(child.GrowthProgress>growth,"restored care allows juvenile growth to continue");
        float trust=child.ObserverTrust;for(int i=0;i<20;i++){child.Stimulation=20;stalled.CareFrong(child.Id,"play");}
        Check(child.ObserverTrust<=trust+.5f,"repeated care cannot farm observer trust within its reward cooldown");
        child.IsDead=true;Check(!stalled.CareFrong(child.Id,"feed")&&!stalled.CareEgg(Guid.NewGuid(),"feed"),"care rejects dead creatures and nonexistent eggs");
        var legacy=WorldSnapshots.Capture(adultFixture) with{Lifecycle=null,Settings=adultFixture.Settings with{StartWithEgg=true}};
        var legacyCopy=WorldSnapshots.Restore(legacy);
        Check(legacyCopy.Eggs.Count==0&&legacyCopy.Creatures.All(f=>f.LifeStage=="adult"),"missing optional lifecycle data imports old adults without inventing a new egg");
        var bad=NewEgg();var good=bad.CaptureLifecycle();Guid original=bad.Eggs.Single().Id;
        Check(Invalid(()=>bad.RestoreLifecycle(good with{Eggs=[good.Eggs[0] with{Health=float.NaN}]}))&&bad.Eggs.Single().Id==original,"nonfinite lifecycle snapshot is rejected before replacing current egg state");
        Check(Invalid(()=>bad.RestoreLifecycle(good with{Eggs=[good.Eggs[0],good.Eggs[0]]})),"duplicate egg identities are rejected");
        var adultLife=adultFixture.CaptureLifecycle();Check(Invalid(()=>adultFixture.RestoreLifecycle(adultLife with{Frongs=adultLife.Frongs.Select((f,i)=>i==0?f with{LifeStage="invented"}:f).ToList()})),"unsupported saved life stages are rejected");
        var nursery=NewEgg();Tend(nursery);Tick(nursery,30);var nurseryCopy=WorldSnapshots.Restore(WorldSnapshots.Capture(nursery));
        nurseryCopy.InitializeLifecycle();Check(nurseryCopy.Eggs.Count==1&&nurseryCopy.Eggs[0].Id==nursery.Eggs[0].Id,"restoring an egg world cannot re-run the opening initializer");
        var recovering=NewEgg();var weakened=recovering.CaptureLifecycle();recovering.RestoreLifecycle(weakened with{Eggs=[weakened.Eggs[0] with{Health=20}]});Tend(recovering);Tick(recovering,30);
        Check(recovering.Eggs.Count==1&&recovering.Eggs[0].Health>20&&recovering.Eggs[0].Incubation==0,"gentle care heals a weakened living egg before incubation resumes");
        var lost=NewEgg();Tick(lost,600);Check(lost.Eggs.Single().Health==0&&!lost.CareEgg(lost.Eggs[0].Id,"feed")&&lost.Creatures.Count==0,"fully neglected egg can be lost without spawning or free resurrection");
    }
}
