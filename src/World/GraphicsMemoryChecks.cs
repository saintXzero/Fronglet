using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
using System.Text.Json;

namespace Fronglet.World;

public partial class FrongletApp
{
    private async Task RunGraphicsMemoryCheckAsync()
    {
        InteractionAssert(DisplayServer.GetName()!="headless","graphics-memory check needs native rendering");
        GetWindow().ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        await InteractionWait(.6);_paused=true;
        InteractionAssert(!_settings.ShowGraphicsMemory&&!_graphicsMemory.Visible,"memory overlay defaults off");
        int hiddenSamples=_graphicsMemory.Samples;await InteractionWait(.15);
        InteractionAssert(_graphicsMemory.Samples==hiddenSamples,"hidden overlay does not sample the renderer");
        ShowSettings();var settings=_settingsWindow!;settings.SelectCategory(1);
        var toggle=settings.FindChild("ShowGraphicsMemory",true,false) as CheckBox;
        InteractionAssert(toggle!=null&&!toggle.ButtonPressed,"graphics preference is in settings without dev mode");
        toggle!.ButtonPressed=true;
        var apply=settings.FindChild("ApplySettings",true,false) as Button;
        InteractionAssert(apply!=null,"apply settings action exists");apply!.EmitSignal(Button.SignalName.Pressed);
        await P6Until(()=>!IsInstanceValid(settings),"graphics settings did not save",10);
        InteractionAssert(_settings.ShowGraphicsMemory&&_graphicsMemory.Visible&&_library.Load(_entry!.Id).World.Settings.ShowGraphicsMemory,"graphics preference saves and reloads with this world");
        _menu.Visible=false;_paused=true;
        await InteractionWait(.15);var baseline=_graphicsMemory.SampleNow();
        InteractionAssert(baseline.Available&&baseline.TextureBytes>0&&baseline.TotalBytes>=baseline.TextureBytes,"native graphics counters are available and scoped");
        using(var image=Image.CreateEmpty(1024,1024,false,Image.Format.Rgba8))
        {
            image.Fill(Colors.CornflowerBlue);
            var texture=ImageTexture.CreateFromImage(image);
            try
            {
                await InteractionWait(.2);var allocated=_graphicsMemory.SampleNow();
                InteractionAssert(allocated.TextureBytes>=baseline.TextureBytes+4ul*1024*1024,"a real 4 MiB texture increases tracked graphics memory");
            }
            finally{texture.Dispose();}
        }
        await InteractionWait(.2);var released=_graphicsMemory.SampleNow();
        InteractionAssert(released.TextureBytes<=baseline.TextureBytes+1024*1024&&_graphicsMemory.PeakBytes>=released.TotalBytes+3ul*1024*1024,"released texture falls out of current memory and peak retains it");
        InteractionAssert(_graphicsMemory.Readout.Contains("Godot estimate")&&_graphicsMemory.Readout.Contains("external LLM excluded")&&_graphicsMemory.Readout.Contains("MiB"),"readout states scope and units");
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using(var screenshot=GetViewport().GetTexture().GetImage())screenshot.SavePng(Path.Combine(_p6FixtureRoot!,"graphics-memory-overlay.png"));
        var enabledPeak=_graphicsMemory.PeakBytes;
        await ApplyPreferencesAsync(PreferencesFor(_settings) with{ShowGraphicsMemory=false});
        InteractionAssert(!_graphicsMemory.Visible&&!_library.Load(_entry!.Id).World.Settings.ShowGraphicsMemory,"turning memory display off persists");
        var older=JsonSerializer.Deserialize<WorldSettings>("{}")!;
        InteractionAssert(!older.ShowGraphicsMemory,"older settings without the additive flag stay off");
        File.WriteAllText(Path.Combine(_p6FixtureRoot!,"graphics-memory-receipt.json"),JsonSerializer.Serialize(new{Renderer=baseline.Renderer,Baseline=baseline,Released=released,Peak=enabledPeak,SettingsRoundTrip=true,HiddenDoesNotSample=true,ActualTextureAllocationBytes=4*1024*1024,Source="Godot engine rendering counters; not device-wide or process residency; external LLM not included"},new JsonSerializerOptions{WriteIndented=true}));
        GD.Print("FRONGLET_GRAPHICS_MEMORY_OK folder="+_p6FixtureRoot);GetTree().Quit();
    }
}
