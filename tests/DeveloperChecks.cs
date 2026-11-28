using System.Text.Json;
using Fronglet.Inference;
using Fronglet.Simulation;

public static class DeveloperChecks
{
    public static void Run(Action<bool,string> check)
    {
        var custom=new PersonalityDefaults{Greed=.8f,Generosity=.2f,Empathy=.1f,Trust=.6f,Ambition=.7f,Curiosity=.3f,Sociability=.9f,Fearfulness=.4f,Variation=0};
        var settings=new WorldSettings{PersonalityDefaults=custom,StartingHunger=67,StartingEnergy=41,StartingHealth=88};
        var world=new SimulationWorld(settings);var f=world.Creatures[0];
        check(f.Personality==new Personality(.8f,.2f,.1f,.6f,.7f,.3f,.9f,.4f),"new Frongs receive editable personality means when variation is zero");
        check(f.Hunger==67&&f.Energy==41&&f.Health==88,"new Frongs receive configured starting needs and health");
        Guid id=Guid.Parse("0a3c91dd-dcae-438f-a7cc-6d005dc282b1");
        check(Personality.FromIdentity(id,27)==Personality.FromIdentity(id,27,PersonalityDefaults.Standard)&&Personality.FromIdentity(id,27)!=Personality.FromIdentity(id,28),"personality variation is deterministic by identity and world seed");
        var ordinary=Enumerable.Range(0,80).Select(i=>Personality.FromIdentity(new Guid(i,0,0,new byte[8]),27)).ToArray();
        check(ordinary.All(p=>new[]{p.Greed,p.Generosity,p.Empathy,p.Trust,p.Ambition,p.Curiosity,p.Sociability,p.Fearfulness}.All(v=>v>=.099f&&v<=.901f))&&ordinary.Select(p=>p.Greed).Distinct().Count()>30,"standard personality defaults retain broad bounded individual variation");
        var serialized=JsonSerializer.Deserialize<WorldSettings>(JsonSerializer.Serialize(settings))!;serialized.Validate();
        check(serialized.PersonalityDefaults==custom&&serialized.StartingHunger==67&&!serialized.DevMode,"personality and starting defaults round-trip through world settings");
        var legacy=JsonSerializer.Deserialize<WorldSettings>("{\"PersonalityDefaults\":null}")!;legacy.Validate();
        check(legacy.PersonalityDefaults==PersonalityDefaults.Standard&&legacy.StartingHealth==100&&!legacy.DevMode,"older or null personality settings use safe standard defaults");
        bool Reject(WorldSettings invalid){try{invalid.Validate();return false;}catch(InvalidDataException){return true;}}
        check(Reject(settings with{PersonalityDefaults=custom with{Variation=float.NaN}})&&Reject(settings with{PersonalityDefaults=custom with{Fearfulness=1.01f}})&&Reject(settings with{StartingHealth=0})&&Reject(settings with{StartingHunger=-1}),"invalid personality and starting values are rejected");
        float health=f.Health;int revision=f.Revision;
        check(!world.ApplyDeveloperEdit(f.Id,new(){Health=10})&&f.Health==health&&f.Revision==revision,"manual creature edits are disabled outside development mode");
        world.UpdatePreferences(world.Settings with{DevMode=true});
        string before=JsonSerializer.Serialize(WorldSnapshots.Capture(world));
        check(!world.ApplyDeveloperEdit(f.Id,new(){Hunger=3,Energy=7,Personality=f.Personality with{Greed=float.NaN}})&&before==JsonSerializer.Serialize(WorldSnapshots.Capture(world)),"invalid developer edits reject the complete batch without partial mutation");
        check(!world.ApplyDeveloperEdit(f.Id,new(){Health=0})&&!world.ApplyDeveloperEdit(f.Id,new(){ObserverTrust=float.PositiveInfinity})&&!world.ApplyDeveloperEdit(Guid.NewGuid(),new(){Health=50}),"developer edits reject invalid health, nonfinite trust and missing targets");
        world.PlayerGiveItem(f.Id,"axe");var possessions=f.PersonalInventory.Items.ToArray();var pending=world.Capture(f);f.PendingRequest=pending.RequestId;long saveRevision=world.SaveRevision;
        check(world.ApplyDeveloperEdit(f.Id,new(){Personality=f.Personality with{Fearfulness=.95f},Hunger=48,Energy=72,Health=91,ObserverAffinity=36,ObserverTrust=67})&&f.Hunger==48&&f.Energy==72&&f.Health==91&&f.ObserverAffinity==36&&f.ObserverTrust==67&&f.Personality.Fearfulness==.95f,"development edits atomically update explicit selected-creature values");
        check(f.PendingRequest==null&&world.SaveRevision>saveRevision&&!world.Apply(new(pending,new Decision("wait",f.Position,"old response"))),"development edits invalidate outstanding cognition and request persistence");
        check(possessions.SequenceEqual(f.PersonalInventory.Items)&&world.DroppedItems.Count==0,"numeric development edits cannot duplicate possessions or world items");
        f.Appraisals.Add(new(Guid.NewGuid(),"I remember a nearby danger.",null,world.Time,1,.5f,0,0,0,0));int causes=f.Appraisals.Count;
        check(world.ApplyDeveloperEdit(f.Id,new(){Health=30,Hunger=90})&&f.Fear>0&&f.Emotions.Cause=="I remember a nearby danger."&&f.Appraisals.Count==causes,"development edits preserve causal memories while recalculating derived feelings");
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(world));var saved=restored.Creatures.First(c=>c.Id==f.Id);
        check(restored.Settings.DevMode&&restored.Settings.PersonalityDefaults==custom&&saved.Personality==f.Personality&&saved.Hunger==f.Hunger&&saved.ObserverTrust==f.ObserverTrust,"development configuration and selected edits persist through a snapshot");
        var changed=custom with{Greed=.15f,Generosity=.85f};var previous=f.Personality;float oldHunger=f.Hunger;
        world.UpdatePreferences(world.Settings with{PersonalityDefaults=changed,StartingHunger=12,StartingEnergy=34,StartingHealth=56});
        var newcomer=new Frong(Guid.NewGuid(),"Newcomer","ground",f.Position);world.Creatures.Add(newcomer);world.InitializeEconomy(applyStartingNeeds:true);
        check(f.Personality==previous&&f.Hunger==oldHunger&&newcomer.Personality.Greed==.15f&&newcomer.Hunger==12&&newcomer.Health==56,"changing population defaults affects future creatures without rewriting existing individuals");
        var oldSave=WorldSnapshots.Capture(world) with{Economy=null};var imported=WorldSnapshots.Restore(oldSave);
        check(imported.Creatures.First(c=>c.Id==f.Id).Hunger==oldHunger&&imported.Creatures.First(c=>c.Id==f.Id).Health==30,"legacy economy migration preserves saved needs instead of applying new-world defaults");
        for(int i=0;i<4;i++)world.Stab(newcomer.Id);int corpseItems=newcomer.PersonalInventory.UsedSlots;
        check(newcomer.IsDead&&!world.ApplyDeveloperEdit(newcomer.Id,new(){Health=100,Personality=previous})&&newcomer.Health==0&&newcomer.PersonalInventory.UsedSlots==corpseItems,"development mode cannot resurrect a corpse or duplicate its belongings");
        world.UpdatePreferences(world.Settings with{DevMode=false});
        check(!world.ApplyDeveloperEdit(f.Id,new(){Energy=100}),"turning development mode off immediately closes the edit gate");
        var birth=new SimulationWorld(settings with{StartWithEgg=true,StartingHunger=23,StartingEnergy=86,StartingHealth=77});var egg=birth.Eggs.Single();foreach(string care in new[]{"feed","clean","play","warm"})birth.CareEgg(egg.Id,care);
        for(int i=0;i<180&&birth.Eggs.Count>0;i++)birth.Step(.5f);
        var young=birth.Creatures.Single();
        check(young.LifeStage=="juvenile"&&young.Personality.Greed==custom.Greed&&Math.Abs(young.Hunger-23)<1&&Math.Abs(young.Energy-86)<1&&young.Health==77,"hatching uses the current world personality and starting-value defaults once");
    }
}
