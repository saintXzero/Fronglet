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
}
