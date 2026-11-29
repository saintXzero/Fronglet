using Godot;
using Fronglet.Inference;
using Fronglet.UI;
namespace Fronglet.World;
public partial class FrongletApp
{
    private ModelBootScreen? _boot;
    private CancellationTokenSource? _bootStop;
    private ModelBootScreen BeginModelBoot()
    {
        if(IsInstanceValid(_boot))_boot!.QueueFree();
        var boot=new ModelBootScreen();_boot=boot;_hud.AddChild(boot);boot.Initialize(_entry?.Name??"World",_profiles,_settings.ReducedMotion);
        boot.CancelLoading=()=>_bootStop?.Cancel();boot.Retry=StartWorld;boot.OpenModels=ShowModels;boot.Back=ReturnToHub;boot.UseFastMode=UseFastModels;
        return boot;
    }
    private async void UseFastModels()
    {
        try{await ApplyProfilesAsync(_profiles.Select(p=>p with{EnableThinking=false}).ToArray());if(_modelReady)StartWorld();}
        catch(Exception error){if(IsInstanceValid(_boot))_boot!.Failed(error.Message);}
    }
    private async Task VerifyStartupInferenceAsync(LocalInferenceProvider live,IProgress<ModelLoadProgress> progress,CancellationToken token)
    {
        var representatives=_world.Creatures.Where(f=>!f.IsDead).GroupBy(f=>f.ModelProfile).Select(g=>g.First()).ToArray();
        if(representatives.Length==0){progress.Report(new("Verified","","No hatched Frongs yet; model instances are prepared for later speech."));return;}
        await Task.WhenAll(representatives.Select(async creature=>
        {
            var profile=_profiles.Single(p=>p.RegistryId==creature.ModelProfile);
            progress.Report(new("Checking inference",profile.ApiModelId,"Testing a real decision with this world's context…"));
            try{await live.DecideAsync(_world.Capture(creature),token);progress.Report(new("Verified",profile.ApiModelId,"Gameplay decision and visible response validated"));}
            catch(Exception error){progress.Report(new("Error",profile.ApiModelId,error.Message));throw;}
        }));
    }
}
