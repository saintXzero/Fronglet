using Fronglet.Simulation;
internal static class PreferenceChecks
{
    public static void Run(Action<bool,string> check)
    {
        var world=new SimulationWorld(new());var original=world.Settings;double phase=world.DayPhase;
        world.UpdatePreferences(original with{DayLengthSeconds=1200,SimulationSpeed=2,AutosaveEnabled=false,VoiceLimit=3,VoiceVolume=.4f,Translation=true,ReducedMotion=true});
        for(int i=0;i<1200;i++)world.Step(1);check(Math.Abs(world.DayPhase-phase)<.001&&world.DayNumber==2,"day length is a real configurable simulation duration");
        var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(world));check(restored.Settings==world.Settings&&restored.Settings.ReducedMotion&&!restored.Settings.AutosaveEnabled,"presentation and world preferences persist inside the save");
        bool invalid=false;try{world.UpdatePreferences(world.Settings with{PopulationCap=1,InitialPopulation=1});}catch(InvalidDataException){invalid=true;}check(invalid&&world.Settings.PopulationCap==40,"lowering the cap cannot discard living creatures or break saves");
        invalid=false;try{world.UpdatePreferences(world.Settings with{Seed=111});}catch(InvalidDataException){invalid=true;}check(invalid&&world.Settings.Seed==original.Seed,"live settings cannot regenerate the existing world's seed");
        foreach(var bad in new[]{original with{DayLengthSeconds=float.NaN},original with{VoiceLimit=9},original with{ObservationSensitivity=-1},original with{SimulationSpeed=0}})
        {invalid=false;try{bad.Validate();}catch(InvalidDataException){invalid=true;}check(invalid,"invalid world preference rejected without mutation");}
    }
}
