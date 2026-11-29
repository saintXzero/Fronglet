using System.Numerics;
using Fronglet.Simulation;
internal static class AwarenessChecks
{
    public static void Run(Action<bool,string> check)
    {
        var w=new SimulationWorld(new(){InitialPopulation=4});w.Props.Clear();var dead=w.Creatures[0];var friend=w.Creatures[1];var stranger=w.Creatures[2];var far=w.Creatures[3];
        dead.IsDead=true;dead.Health=0;dead.DeathCause="crushed";dead.Position=new(760,490);friend.Position=dead.Position+new Vector2(20,0);stranger.Position=dead.Position+new Vector2(0,30);far.Position=w.FindLand(dead.Position+new Vector2(300,0));
        friend.FaceTarget=stranger.FaceTarget=dead.Position;
        friend.Relationships[dead.Id]=95;stranger.Relationships[dead.Id]=10;friend.Personality=stranger.Personality=new(.5f,.5f,.5f,.5f,.5f,.5f,.5f);
        w.Step(.05f);
        check(friend.Perceptions.Any(p=>p.Type=="corpse")&&!far.Perceptions.Any(p=>p.SubjectId==dead.Id),"corpse discovery respects local perception distance");
        check(friend.Sadness>stranger.Sadness&&friend.Memories.Last().Text.Contains(dead.Name),"death emotion scales with relationship and recognizes known individual");
        check(!friend.Perceptions.First(p=>p.Type=="corpse").Description.Contains("observer",StringComparison.OrdinalIgnoreCase),"discovering a corpse does not identify its killer");
        var alarm=new SimulationWorld(new(){InitialPopulation=3});alarm.Props.Clear();var body=alarm.Creatures[0];body.IsDead=true;body.Health=0;body.DeathCause="crushed";
        var timid=alarm.Creatures[1];var calm=alarm.Creatures[2];timid.Position=body.Position+new Vector2(20,0);calm.Position=body.Position+new Vector2(0,25);timid.Personality=timid.Personality with{Fearfulness=.95f};calm.Personality=calm.Personality with{Fearfulness=.1f};timid.FaceTarget=calm.FaceTarget=body.Position;alarm.Step(.05f);
        check(timid.FearScreamSerial==1&&calm.FearScreamSerial==0,"easily frightened Frong screams on death discovery while calm Frong need not");
        for(int i=0;i<200;i++)alarm.Step(.05f);var alarmLoad=WorldSnapshots.Restore(WorldSnapshots.Capture(alarm));alarmLoad.Step(1);
        check(alarmLoad.Creatures[1].FearScreamSerial==1,"death scream does not repeat on continued sight or reload");
        int memories=friend.Memories.Count;float sadness=friend.Sadness;for(int i=0;i<100;i++)w.Step(.05f);
        check(friend.Memories.Count==memories&&friend.Sadness<=sadness,"repeated corpse sight is deduplicated without renewed penalties");
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(w));var f=restored.Creatures[1];int before=f.Perceptions.Count(p=>p.Type=="corpse");restored.Step(1);
        check(f.Perceptions.Count(p=>p.Type=="corpse")==before&&before==1,"important perceptions and deduplication persist across save load");
        stranger.Position=friend.Position+new Vector2(30,0);
        var report=Guid.NewGuid();check(w.LearnReport(friend.Id,stranger.Id,"Someone said a fire started near the shore.",report),"nearby Frong can hear a report");
        var claim=friend.Perceptions.Last();check(!claim.Direct&&claim.SourceId==stranger.Id&&claim.Type=="reported_claim","reported claims retain source and remain distinct from direct observation");
        int count=friend.Perceptions.Count;w.LearnReport(friend.Id,stranger.Id,"Same report",report);check(friend.Perceptions.Count==count,"hearsay report deduplicates by report identity");
        var observation=new SimulationWorld(new());var watched=observation.Creatures[0];for(int i=0;i<100;i++)observation.Observe(watched.Id,.1f);
        check(watched.ObserverDiscomfort>0&&watched.Perceptions.Count(p=>p.Type=="observation")==1,"prolonged player observation creates bounded discomfort and one notice");
        float trust=watched.ObserverTrust;observation.Stab(watched.Id);observation.Step(.05f);check(watched.ObserverTrust<trust,"witnessed observer attack reduces observer trust");
        var events=new SimulationWorld(new());var near=events.Creatures[0];events.PublishEvent("fire",near.Position,null,.9f,"A dangerous fire is nearby.");events.Step(.05f);
        check(near.Perceptions.Any(p=>p.Type=="fire")&&near.Fear>0&&events.Capture(near).Awareness.Contains("fire"),"general salient hazards enter compact cognition context");
        events.Foods.Clear();events.PlaceFood(events.FindLand(near.Position+new Vector2(350,0)));check(events.Capture(near).NearestFood==null,"food outside perception radius is not omniscient knowledge");
    }
}
