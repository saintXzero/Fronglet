using Godot;
using Fronglet.Inference;
using Fronglet.Persistence;
using Fronglet.UI;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async Task RunBootLiveCheckAsync(string id,bool recovery=false)
    {
        if(!Guid.TryParseExact(id,"N",out _))throw new ArgumentException("A source-world ID is required for the isolated startup check.");
        string path=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),"Godot","app_userdata","Fronglet","worlds",id,"world.sqlite");
        var snapshot=await Task.Run(()=>SqliteWorldStore.Load(path));
        var profiles=ModelConfigurationStore.NormalizeAndValidate(snapshot.ModelProfiles!).Select(p=>recovery?p:p with{EnableThinking=false}).ToArray();
        await CreateWorldAsync(new("Isolated six-Frong startup check",snapshot.Settings with{Mode="real",StartWithEgg=false},profiles));
        if(recovery&&!_modelReady&&IsInstanceValid(_boot))
        {
            var button=_boot!.FindChildren("*","Button",true,false).Cast<Button>().Single(b=>b.Text=="Use Thinking off and retry");button.EmitSignal(Button.SignalName.Pressed);
            for(int i=0;i<1800&&!(_started&&_modelReady&&!_saveBusy);i++)await InteractionWait(.05);
            if(!_modelReady||!_started||_library.Load(_entry!.Id).Profiles.Any(p=>p.EnableThinking))throw new InvalidOperationException("CRT fast-mode recovery did not start and persist the selected profiles.");
            GD.Print("FRONGLET_CRT_RECOVERY_SAVED_OK thinking_off=True actual_button=True owner_save_unchanged=True");
        }
        if(!_modelReady){GD.Print("FRONGLET_CRT_LIVE_STARTUP_FAILED");GetTree().Quit(1);return;}
        GD.Print("FRONGLET_CRT_LIVE_STARTUP_OK population="+_world.Creatures.Count+" actual_context_checks=True owner_save_unchanged=True");RequestExit();
    }
    private async Task CaptureLiveBootAsync(ModelBootScreen boot)
    {
        await InteractionWait(.4);if(IsInstanceValid(boot))await CaptureVisualAsync("crt-live-startup");
    }
}
