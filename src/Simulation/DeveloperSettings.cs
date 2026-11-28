namespace Fronglet.Simulation;

/// <summary>Population means and bounded individual variation, used only when a creature is first initialized.</summary>
public sealed record PersonalityDefaults
{
    public static PersonalityDefaults Standard {get;}=new();
    public float Greed {get;init;}=.5f;
    public float Generosity {get;init;}=.5f;
    public float Empathy {get;init;}=.5f;
    public float Trust {get;init;}=.5f;
    public float Ambition {get;init;}=.5f;
    public float Curiosity {get;init;}=.5f;
    public float Sociability {get;init;}=.5f;
    public float Fearfulness {get;init;}=.5f;
    public float Variation {get;init;}=.8f;
    public void Validate()
    {
        if(new[]{Greed,Generosity,Empathy,Trust,Ambition,Curiosity,Sociability,Fearfulness,Variation}.Any(v=>!float.IsFinite(v)||v is <0 or >1))
            throw new InvalidDataException("Personality defaults and variation must be between zero and one.");
    }
}

/// <summary>Explicit development-only edits. Feelings remain derived from actual causes; possessions use normal ownership transfers.</summary>
public sealed record CreatureEdit
{
    public Personality? Personality {get;init;}
    public float? Hunger {get;init;}
    public float? Energy {get;init;}
    public float? Health {get;init;}
    public float? ObserverAffinity {get;init;}
    public float? ObserverTrust {get;init;}
}

public sealed partial class SimulationWorld
{
    public bool ApplyDeveloperEdit(Guid creatureId,CreatureEdit edit)
    {
        if(!Settings.DevMode||edit==null)return false;
        var creature=Creatures.Find(f=>f.Id==creatureId&&!f.IsDead&&f.Health>0);if(creature==null)return false;
        if(edit.Personality==null&&edit.Hunger==null&&edit.Energy==null&&edit.Health==null&&edit.ObserverAffinity==null&&edit.ObserverTrust==null)return false;
        bool InRange(float? number,float minimum=0)=>number==null||float.IsFinite(number.Value)&&number.Value>=minimum&&number.Value<=100;
        if(!InRange(edit.Hunger)||!InRange(edit.Energy)||!InRange(edit.Health,1)||!InRange(edit.ObserverAffinity)||!InRange(edit.ObserverTrust))return false;
        try{edit.Personality?.Validate();}catch(InvalidDataException){return false;}
        // Every value validates before any part of the living creature changes.
        if(edit.Personality is {} personality)creature.Personality=personality;
        if(edit.Hunger is {} hunger)creature.Hunger=hunger;
        if(edit.Energy is {} energy)creature.Energy=energy;
        if(edit.Health is {} health)creature.Health=health;
        if(edit.ObserverAffinity is {} affinity)creature.ObserverAffinity=affinity;
        if(edit.ObserverTrust is {} trust)creature.ObserverTrust=trust;
        EvaluateEmotion(creature);
        creature.PendingRequest=null;creature.Revision++;creature.NextDecision=Time+.2;SaveRevision++;
        return true;
    }
}
