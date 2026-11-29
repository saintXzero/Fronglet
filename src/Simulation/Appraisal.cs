using System.Numerics;
namespace Fronglet.Simulation;

// Episodes retain causes and appraisals. Rendered meters are derived views, not
// independently incremented feelings or instructions for obligatory behavior.
public sealed record AppraisalEpisode(Guid EventId,string Cause,Guid? SubjectId,double Time,float Certainty,float Threat,float Loss,float Injustice,float Reward,float Novelty);
public sealed record EmotionalState(float Joy,float Fear,float Sadness,float Anger,float Curiosity,float Calm,string Dominant,string Cause);
public sealed record Motivation(string Goal,float Utility,string Reason,Guid? PersonId=null,float X=0,float Y=0);
public sealed record VisitedPlace(int X,int Y,double Time);
public sealed partial class Frong
{
    public List<AppraisalEpisode> Appraisals {get;}=[];
    public EmotionalState Emotions {get;internal set;}=new(.1f,0,0,0,.5f,.9f,"calm","I have not learned much about these individuals yet.");
    public List<Motivation> Motivations {get;}=[];
    internal Dictionary<Plot,double> Visited {get;}=[];
}
public sealed partial class SimulationWorld
{
    private void Appraise(Frong f,PerceptionEvent perception)
    {
        float closeness=perception.SubjectId is {} person?Math.Clamp((f.Relationships.GetValueOrDefault(person,30)-10)/90,0,1):0;
        bool self=perception.SubjectId==f.Id;
        float certainty=perception.Direct?1:perception.SourceId is {} source?.25f+.5f*f.TradeTrust.GetValueOrDefault(source,50)/100:.3f;
        bool death=perception.Type is "death" or "corpse" or "death_report"||!perception.Direct&&(perception.Description.Contains("dead",StringComparison.OrdinalIgnoreCase)||perception.Description.Contains("died",StringComparison.OrdinalIgnoreCase));
        bool harm=perception.Type is "injury" or "attack" or "fire"||!perception.Direct&&new[]{"fire","danger","hurt"}.Any(w=>perception.Description.Contains(w,StringComparison.OrdinalIgnoreCase));
        float threat=(death||harm)?perception.Severity*(.15f+.8f*f.Personality.Fearfulness)*(self?1.2f:1):0;
        float loss=death?perception.Severity*(.08f*f.Personality.Empathy+MathF.Pow(closeness,1.4f)*(.3f+.7f*f.Personality.Empathy)):0;
        float injustice=perception.Type=="attack"&&perception.SourceId!=null?perception.Severity*(self?.6f:closeness*.6f)*(.4f+.6f*f.Personality.Ambition):0;
        float reward=perception.Type is "care" or "offering" or "gift" or "growth"?(.2f+.7f*f.Personality.Trust)*(perception.Type=="offering"?f.Hunger/100:1):0;
        float novelty=perception.Type is "conversation" or "living" or "resource" or "item"?f.Personality.Curiosity*.4f:0;
        f.Appraisals.Add(new(perception.Id,perception.Description,perception.SubjectId,Time,certainty,Math.Clamp(threat,0,1),Math.Clamp(loss,0,1),Math.Clamp(injustice,0,1),reward,novelty));
        if(f.Appraisals.Count>32){var least=f.Appraisals.MinBy(e=>Math.Max(Math.Max(e.Threat,e.Loss),Math.Max(e.Injustice,Math.Max(e.Reward,e.Novelty)))*Math.Pow(.5,Math.Max(0,Time-e.Time)/180));f.Appraisals.Remove(least!);}EvaluateEmotion(f);
    }
    private void EvaluateEmotion(Frong f)
    {
        float fearProduct=1,lossProduct=1,angerProduct=1,rewardProduct=1,curiosityProduct=1;float strongest=0;string cause="Nothing urgent has happened. I can learn about nearby individuals.";
        float vulnerability=.75f+(1-f.Health/100)*.4f+(1-f.Energy/100)*.18f+f.Hunger/100*.12f;
        foreach(var episode in f.Appraisals)
        {
            double age=Math.Max(0,Time-episode.Time);
            float threat=episode.Threat*episode.Certainty*(float)Math.Pow(.5,age/18)*vulnerability;
            float loss=episode.Loss*episode.Certainty*(float)Math.Pow(.5,age/180);
            float anger=episode.Injustice*episode.Certainty*(float)Math.Pow(.5,age/55);
            float reward=episode.Reward*episode.Certainty*(float)Math.Pow(.5,age/65);
            float curious=episode.Novelty*(float)Math.Pow(.5,age/24);
            fearProduct*=1-Math.Clamp(threat,0,.96f);lossProduct*=1-Math.Clamp(loss,0,.96f);angerProduct*=1-Math.Clamp(anger,0,.96f);rewardProduct*=1-Math.Clamp(reward,0,.96f);curiosityProduct*=1-Math.Clamp(curious,0,.96f);
            float importance=Math.Max(Math.Max(threat,loss),Math.Max(anger,reward));if(importance>strongest){strongest=importance;cause=episode.Cause;}
        }
        float fear=1-fearProduct,sad=1-lossProduct,angerState=(1-angerProduct)*(1-fear*.3f),joy=(1-rewardProduct)*(1-sad*.7f),curiosity=(.15f+f.Personality.Curiosity*.4f+(1-curiosityProduct)*.3f)*(1-fear*.85f);
        float calm=Math.Clamp(1-fear*.8f-angerState*.5f-f.ObserverDiscomfort/200,0,1);
        var ranked=new[]{("fear",fear),("sadness",sad),("anger",angerState),("joy",joy),("curiosity",curiosity*.7f),("calm",calm*.35f)}.MaxBy(p=>p.Item2);
        f.Emotions=new(joy,fear,sad,angerState,curiosity,calm,ranked.Item1,cause);f.Fear=fear*100;f.Sadness=sad*100;
        f.Mood=Math.Clamp(62+joy*35-fear*24-sad*30-angerState*18-Math.Max(0,f.Hunger-65)*.25f,0,100);
    }
    private float SocialUtility(Frong self,Frong other)
    {
        float bond=self.Relationships.GetValueOrDefault(other.Id,40)/100;
        float unfamiliar=self.KnownFrongs.Contains(other.Id)?0:1;
        float distance=Vector2.Distance(self.Position,other.Position)/100;
        float recentlyTalked=self.SocialEpisodes.Where(e=>e.OtherId==other.Id).Select(e=>Math.Max(0,1-(float)(Time-e.Time)/120)).DefaultIfEmpty(0).Max();
        return self.Personality.Sociability*.5f+bond*.9f+self.Emotions.Curiosity*unfamiliar*.35f+self.Emotions.Sadness*bond*.3f-self.Emotions.Fear*unfamiliar*.9f-distance*.28f-recentlyTalked*.65f;
    }
    private Vector2 ChooseExploration(Frong f,IEnumerable<Vector2> candidates)
    {
        f.Visited[PlotTerrain.At(f.Position)]=Time;if(f.Visited.Count>256)f.Visited.Remove(f.Visited.MinBy(p=>p.Value).Key);
        var options=new List<Motivation>();
        foreach(var point in candidates.Where(CanWalk))
        {
            float novelty=f.Visited.TryGetValue(PlotTerrain.At(point),out double visited)?(float)Math.Min(1,(Time-visited)/180):1;
            float danger=f.Appraisals.Where(e=>e.Threat>.2f).Select(e=>f.Perceptions.FirstOrDefault(p=>p.Id==e.EventId)).OfType<PerceptionEvent>().Where(p=>p.Direct).Sum(p=>Math.Max(0,1-Vector2.Distance(point,new(p.X,p.Y))/90)*p.Severity);
            float food=Foods.Where(food=>food.Portions>0&&CanPerceive(f,food.Position,170)).Select(food=>Math.Max(0,1-Vector2.Distance(point,food.Position)/90)).DefaultIfEmpty(0).Max();
            float value=novelty*(.3f+f.Emotions.Curiosity)+food*MathF.Pow(f.Hunger/100,2)*3-danger*(.3f+f.Emotions.Fear)*2-Vector2.Distance(f.Position,point)/400;
            options.Add(new(food>.5f&&f.Hunger>40?"seek food":danger>.3f?"find safety":"explore",value,$"Novelty {novelty:0.0}; food relevance {food*f.Hunger/100:0.0}; remembered risk {danger:0.0}",X:point.X,Y:point.Y));
        }
        f.Motivations.Clear();f.Motivations.AddRange(options.OrderByDescending(o=>o.Utility).Take(3));var choice=options.MaxBy(o=>o.Utility);return choice==null?f.Position:new(choice.X,choice.Y);
    }
    public string MotivationSummary(Frong f)=>$"Feeling {f.Emotions.Dominant} because {f.Emotions.Cause} "+string.Join("; ",f.Motivations.Take(2).Select(m=>m.Goal+": "+m.Reason));
}
