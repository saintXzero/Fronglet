using System.Text;
using Fronglet.Inference;
namespace Fronglet.Simulation;

public sealed record SelfReviewState(Guid Id,double Next,double Last,string Summary,string Goal,int Completed);
public sealed partial class Frong
{
    public double NextMeditation {get;internal set;}
    public double LastMeditation {get;internal set;}
    public string MeditationSummary {get;internal set;}="";
    public string ConsideredGoal {get;internal set;}="";
    public int MeditationCount {get;internal set;}
}
public sealed partial class SimulationWorld
{
    private bool ShouldMeditate(Frong f)
    {
        if(f.NextMeditation==0){f.NextMeditation=Time+Settings.Minds.MeditationInterval+f.Id.ToByteArray()[0]%45;return false;}
        return Time>=f.NextMeditation&&f.LifeStage=="adult"&&f.Action=="wait"&&f.Hunger<65&&f.Energy>40&&f.Bleeding<=0&&ConversationFor(f.Id)==null;
    }
    private string BuildSelfReview(Frong f)
    {
        var text=new StringBuilder($"Own state: health {f.Health:0}; hunger {f.Hunger:0}; energy {f.Energy:0}; cleanliness {f.Cleanliness:0}; stimulation {f.Stimulation:0}; age {f.AgeSeconds:0}s; stage {f.LifeStage}.\nFeelings: mood {f.Mood:0}; joy {f.Emotions.Joy:F2}; fear {f.Emotions.Fear:F2}; sadness {f.Emotions.Sadness:F2}; anger {f.Emotions.Anger:F2}; curiosity {f.Emotions.Curiosity:F2}; calm {f.Emotions.Calm:F2}. Cause: {f.Emotions.Cause}\nTraits: {f.Personality}.\nObserver: affinity {f.ObserverAffinity:0}; trust {f.ObserverTrust:0}; discomfort {f.ObserverDiscomfort:0}.\nWork {f.WorkRole}; tool {f.Tool}; home {(f.HomeId.HasValue?"assigned":"none")}; belongings: "+string.Join(",",f.PersonalInventory.Items.Select(i=>i.Kind+"="+i.Quantity))+".\nPrevious reflection: "+f.MeditationSummary+"\n");
        var hierarchy=PerceivedHierarchy(f);
        text.AppendLine($"Personal view: {f.Beliefs.Count} known people; {f.Relationships.Count(r=>r.Value>=70)} close bonds; {f.Relationships.Count(r=>r.Value<30)} strained bonds; {f.Beliefs.Count(b=>b.Value.Status=="dead")} believed dead (including reports).");
        void Add(string entry){if(text.Length+entry.Length+1<=Settings.Minds.MeditationCharacters)text.AppendLine(entry);}
        Add("Recent observations (hearsay stays uncertain):");
        foreach(var e in f.EventJournal.OrderByDescending(e=>e.Severity).ThenByDescending(e=>e.Time).Take(6))Add((e.Direct?"Observed: ":"Reported: ")+(e.Description.Length>150?e.Description[..150]+"…":e.Description));
        Add("Most relevant relationships (remaining people summarized above):");
        foreach(var id in f.Relationships.Keys.Concat(f.Beliefs.Keys).Distinct().OrderByDescending(id=>Math.Abs(f.Relationships.GetValueOrDefault(id,50)-50)).Take(10))
            Add((Creatures.Find(o=>o.Id==id)?.Name??"Someone")+$": bond {f.Relationships.GetValueOrDefault(id,50):0}; "+BeliefSummary(f,id)+"; impression "+hierarchy.FirstOrDefault(n=>n.PersonId==id)?.Role);
        string result=text.ToString();return result.Length>Settings.Minds.MeditationCharacters?result[..Settings.Minds.MeditationCharacters]:result;
    }
    private DecisionContext CaptureMeditation(Frong f)
    {
        var c=Capture(f);var goals=new List<string>{"explore","wait"};if(c.Nearby!=null)goals.Add("socialize");if(c.NearestFood!=null)goals.Add("eat");if(f.Energy<95)goals.Add("rest");if(c.WorkOpportunity)goals.Add("work");if(c.Concern!=null)goals.Add("inspect");
        return c with{MeditationMode=true,ReviewContext=BuildSelfReview(f),ReviewGoals=goals,PlanSocialTurn=false,ConversationMode=false};
    }
    private bool ApplyMeditation(Frong f,DecisionResult result)
    {
        f.Action="wait";f.Velocity=System.Numerics.Vector2.Zero;f.NextMeditation=Time+Settings.Minds.MeditationInterval;
        var d=result.Decision;
        if(result.Error!=null||d.Action!="reflect"||d.ReflectionSummary is not{Length:>0 and <=160}||result.Context.ReviewGoals?.Contains(d.ReflectionGoal??"")!=true)
        {f.LastIntent="My reflection did not finish. I can continue my day.";f.NextDecision=Time+2;return false;}
        f.LastMeditation=Time;f.MeditationCount++;f.MeditationSummary=d.ReflectionSummary;f.ConsideredGoal=d.ReflectionGoal!;
        f.Memories.Add(new(Time,Guid.Empty,"After meditating, I intended: "+d.ReflectionSummary));TrimMemories(f);
        JournalObservation(f,new(Guid.NewGuid(),"self_review",f.Id,f.Position.X,f.Position.Y,Time,.2f,true,"I reflected and intended: "+d.ReflectionSummary,f.Id));
        f.LastIntent="After reflecting: "+d.ReflectionSummary;f.NextDecision=Time+.5;f.Revision++;SaveRevision++;
        if(d.ReflectionGoal=="rest"&&f.Energy<95)f.Action="sleep";
        else if(d.ReflectionGoal=="work")TryStartWork(f);
        else if(d.ReflectionGoal=="socialize")f.NextSocialTime=Math.Min(f.NextSocialTime,Time);
        else if(d.ReflectionGoal is "explore" or "eat" or "inspect")
        {
            var target=d.ReflectionGoal=="eat"?result.Context.NearestFood??f.Position:d.ReflectionGoal=="inspect"&&result.Context.Concern is {} concern?new(concern.X,concern.Y):result.Context.ExploreTarget;
            if(CanWalk(target)){f.Target=target;f.Route.Clear();f.Route.AddRange(Navigation.Route(this,f.Position,target));f.Action=d.ReflectionGoal=="eat"?"eat":"explore";}
        }
        return true;
    }
    private List<SelfReviewState> CaptureSelfReviews()=>Creatures.Select(f=>new SelfReviewState(f.Id,f.NextMeditation,f.LastMeditation,f.MeditationSummary,f.ConsideredGoal,f.MeditationCount)).ToList();
    private void RestoreSelfReviews(List<SelfReviewState>? saved)
    {
        if(saved==null)return;
        if(saved.Count>10000||saved.Any(s=>s==null)||saved.Select(s=>s.Id).Distinct().Count()!=saved.Count)throw new InvalidDataException("Invalid self review owners");
        foreach(var s in saved)
        {
            var f=Creatures.Find(f=>f.Id==s.Id)??throw new InvalidDataException("Unknown self review owner");
            if(!double.IsFinite(s.Next)||!double.IsFinite(s.Last)||s.Next<0||s.Last<0||s.Last>Time+.01||s.Summary is not{Length:<=160}||s.Goal is not("" or "explore" or "wait" or "rest" or "eat" or "work" or "socialize" or "inspect")||s.Completed<0)throw new InvalidDataException("Invalid self review");
            f.NextMeditation=s.Next;f.LastMeditation=s.Last;f.MeditationSummary=s.Summary;f.ConsideredGoal=s.Goal;f.MeditationCount=s.Completed;
            if(f.Action=="meditate"){f.Action="wait";f.NextMeditation=Time+1;}
        }
    }
}
