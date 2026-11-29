using System.Numerics;
using Fronglet.Simulation;
internal static class AppraisalChecks
{
    public static void Run(Action<bool,string> check)
    {
        var w=new SimulationWorld(new(){InitialPopulation=3});w.Props.Clear();var self=w.Creatures[0];var other=w.Creatures[1];var rival=w.Creatures[2];
        self.Position=new(760,490);other.Position=self.Position+new Vector2(60,0);rival.Position=self.Position+new Vector2(15,0);self.Relationships[other.Id]=95;self.Relationships[rival.Id]=10;self.KnownFrongs.UnionWith([other.Id,rival.Id]);
        self.FaceTarget=other.Position;var choice=w.Capture(self);check(choice.Nearby?.Id==other.Id,"social utility can prefer a trusted friend over a nearer rival");
        check(self.Motivations.Any(m=>m.PersonId==other.Id)&&self.Motivations.Any(m=>m.Goal=="explore"),"movement and social proposals retain inspectable utility reasons");
        self.Hunger=95;var food=w.Foods.OrderBy(f=>Vector2.Distance(f.Position,self.Position)).First();food.Position.ToString();
        w.Capture(self);check(self.Motivations.Any(m=>m.Reason.Contains("food relevance")),"exploration evaluates food relevance alongside novelty and remembered risk");
        w.PublishEvent("fire",self.Position,null,.9f,"I saw a dangerous fire.");w.Step(.05f);float scared=self.Fear;check(scared>0&&self.Appraisals.Any(e=>e.Cause.Contains("fire")),"emotion emerges from a stored causal event appraisal");
        var snapshot=WorldSnapshots.Capture(w);var loaded=WorldSnapshots.Restore(snapshot);check(loaded.Creatures[0].Appraisals.SequenceEqual(self.Appraisals)&&Math.Abs(loaded.Creatures[0].Fear-self.Fear)<.01,"causal appraisal state reproduces feelings after save and load");
        w.LocalEvents.Clear();for(int i=0;i<200;i++)w.Step(.1f);check(self.Fear<scared*.6f,"fear decays from episode age rather than a repeated point penalty");
        var reports=new SimulationWorld(new());reports.Props.Clear();var listener=reports.Creatures[0];var source=reports.Creatures[1];listener.Personality=listener.Personality with{Fearfulness=.95f};
        source.Position=listener.Position+new Vector2(30,0);
        reports.LearnReport(listener.Id,source.Id,"There is a dangerous fire nearby.",Guid.NewGuid());float hearsayFear=listener.Fear;
        reports.PublishEvent("fire",listener.Position,null,.9f,"A fire is directly visible.");reports.Step(.05f);check(hearsayFear>0&&listener.Fear>hearsayFear,"uncertain testimony has less emotional force than a witnessed hazard");
        check(listener.Perceptions.Any(p=>!p.Direct)&&listener.Appraisals.Any(e=>e.Certainty<1),"emotion appraisal preserves belief uncertainty and source attribution");
        var vulnerable=WorldSnapshots.Restore(WorldSnapshots.Capture(reports));var tired=vulnerable.Creatures[0];float rested=tired.Fear;tired.Energy=1;tired.Health=30;vulnerable.Step(.05f);check(tired.Fear>rested,"the same remembered event is reappraised against current vulnerability");
        listener.Fear=99;reports.Step(.05f);check(listener.Fear<99,"derived emotion meters cannot replace the causal emotional model");
    }
}
