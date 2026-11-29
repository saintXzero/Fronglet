namespace Fronglet.Simulation;

public sealed record CognitionTuning
{
    public string Preset {get;init;}="custom";
    public int ActiveTalkers {get;init;}=12;
    public int InferencePermits {get;init;}=4;
    public int RetrievedMemories {get;init;}=5;
    public int MemoryCharacters {get;init;}=1400;
    public float RoutineInterval {get;init;}=3;
    public string Planning {get;init;}="off";
    public float MeditationInterval {get;init;}=150;
    public int MeditationCharacters {get;init;}=2200;
    public void Validate()
    {
        if(Preset is not("custom" or "slow" or "normal" or "fast")||ActiveTalkers is <2 or >40||InferencePermits is <2 or >12||RetrievedMemories is <1 or >10||MemoryCharacters is <300 or >3000||!float.IsFinite(RoutineInterval)||RoutineInterval is <1 or >30||Planning is not("off" or "important" or "social"))throw new InvalidDataException("Invalid cognition tuning");
        if(!float.IsFinite(MeditationInterval)||MeditationInterval is <30 or >1800||MeditationCharacters is <700 or >6000)throw new InvalidDataException("Invalid meditation tuning");
    }
}
