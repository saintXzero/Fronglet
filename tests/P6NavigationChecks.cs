using Fronglet.Navigation;
using Fronglet.Simulation;
using Fronglet.Inference;
using Fronglet.Persistence;

internal static class P6NavigationChecks
{
    public static void Run(Action<bool,string> check)
    {
        check(PauseMenuContract.Heading=="Simulation paused"&&PauseMenuContract.Primary.Select(p=>p.Caption).SequenceEqual(new[]{"Return to world","Save/load","Settings","Save and return to main menu","Save and exit game"}),"P6 exact five ordered primary actions and heading");
        check(PauseMenuContract.Primary.Select(p=>p.Command).Distinct().Count()==5,"P6 distinct primary destinations");
        check(PauseMenuContract.Escape(false,false,false,false,false)==PauseEscape.Open&&PauseMenuContract.Escape(true,false,false,false,false)==PauseEscape.Resume,"P6 escape opens and explicitly resumes the primary menu");
        check(PauseMenuContract.Escape(true,true,false,false,false)==PauseEscape.Back&&PauseMenuContract.Escape(true,true,true,false,false)==PauseEscape.Ignore,"P6 child escape cannot resume the world");
        check(PauseMenuContract.Escape(true,true,false,true,false)==PauseEscape.Ignore&&PauseMenuContract.Escape(true,false,false,true,false)==PauseEscape.Ignore&&PauseMenuContract.Escape(false,false,false,true,false)==PauseEscape.Open,"P6 operation blocks navigation but allows pausing");
        check(PauseMenuContract.Escape(true,false,false,false,true)==PauseEscape.Ignore,"P6 closing blocks resume");
        string root=Path.Combine(Path.GetTempPath(),"fronglet-p6-"+Guid.NewGuid().ToString("N"));
        try
        {
            var library=new WorldLibrary(Path.Combine(root,"worlds"));var setups=new NamedSetupStore(Path.Combine(root,"setups"));
            ModelProfile[] profiles=[new(){RegistryId="ground-default",ApiModelId="p6-ground"},new(){RegistryId="sun-default",ApiModelId="p6-sun"}];
            var settings=new WorldSettings{Mode="mock",SimulationSpeed=1.37f,VoiceVolume=.437f,StartingHunger=37.23f,Minds=new(){MeditationInterval=151.37f}};
            var first=library.Create("P6 first",settings,profiles);var other=library.Create("P6 other",settings with{Seed=4318},profiles);
            var named=setups.Save(NamedModelSetup.From("P6 alternate",profiles.Select(p=>p with{ApiModelId="alternate-"+p.ApiModelId,Temperature=.873f}).ToArray(),settings with{Minds=settings.Minds with{InferencePermits=3}}));
            first.World.UpdatePreferences(named.CopyInto(first.World.Settings));first.World.Step(.5f);library.Save(first.Entry.Id,first.Entry.Name,WorldSnapshots.Capture(first.World),named.Profiles);
            var saved=library.Load(first.Entry.Id);check(saved.World.Settings.SimulationSpeed==1.37f&&saved.World.Settings.VoiceVolume==.437f&&saved.World.Settings.StartingHunger==37.23f&&saved.World.Settings.Minds.MeditationInterval==151.37f,"P6 exact world preferences survive named setup copy and save");
            check(saved.Profiles.SequenceEqual(named.Profiles)&&library.Load(other.Entry.Id).Profiles.SequenceEqual(ModelConfigurationStore.NormalizeAndValidate(profiles)),"P6 named copy changes only the selected world");
            saved.World.Step(.25f);double unsaved=saved.World.Time;var checkpoint=library.ListBackups(first.Entry.Id).Single();var restored=library.RestoreBackup(first.Entry.Id,checkpoint.BackupId,WorldSnapshots.Capture(saved.World),saved.Profiles);
            check(restored.World.Time==checkpoint.SimulationTime&&library.ListBackups(first.Entry.Id).First().SimulationTime==unsaved,"P6 rollback preserves unsaved roll-forward");
            string blocked=Path.Combine(root,"blocked");File.WriteAllText(blocked,"not a directory");bool failed=false;try{new WorldLibrary(blocked).Save(first.Entry.Id,first.Entry.Name,WorldSnapshots.Capture(saved.World),saved.Profiles);}catch(IOException){failed=true;}
            check(failed&&library.Load(first.Entry.Id).World.Time==checkpoint.SimulationTime&&library.Load(other.Entry.Id).World.Settings.Seed==4318,"P6 failed checkpoint cannot replace committed world or another world");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
}
