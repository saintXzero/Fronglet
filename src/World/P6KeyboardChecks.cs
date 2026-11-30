using Godot;
using Fronglet.UI;

namespace Fronglet.World;

public partial class FrongletApp
{
    private async Task P6KeyAsync(Key code)
    {
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Pressed=true});
        await InteractionWait(.025);
        Input.ParseInputEvent(new InputEventKey{Keycode=code,PhysicalKeycode=code,Pressed=false});
        await InteractionWait(.025);
    }
    private async Task CheckP6KeyboardAsync()
    {
        double before=_world.Time;_enterButton.GrabFocus();await InteractionWait(.03);
        InteractionAssert(_enterButton.GetThemeColor("font_focus_color")==GameUi.Ink,"P6 focused cream button lost dark readable text");
        await P6KeyAsync(Key.Tab);
        InteractionAssert((GetViewport().GuiGetFocusOwner() as Button)?.Text=="Save/load","P6 Tab did not reach Save/load");
        await P6KeyAsync(Key.Enter);
        InteractionAssert(_savePage&&_paused,"P6 Enter did not open Save/load while paused");
        await P6KeyAsync(Key.Escape);
        InteractionAssert(!_savePage&&_menu.Visible&&_paused,"P6 Escape from save page resumed the world");
        _enterButton.GrabFocus();await P6KeyAsync(Key.Tab);await P6KeyAsync(Key.Tab);
        InteractionAssert((GetViewport().GuiGetFocusOwner() as Button)?.Text=="Settings","P6 Tab did not reach Settings");
        await P6KeyAsync(Key.Enter);await P6Until(()=>IsInstanceValid(_settingsWindow),"P6 keyboard settings did not open");
        var window=_settingsWindow!;await P6KeyAsync(Key.Escape);
        await P6Until(()=>!IsInstanceValid(window),"P6 parsed Escape did not close the settings window");
        InteractionAssert(_paused&&_menu.Visible&&_world.Time==before,"P6 keyboard navigation advanced the paused world");
        GD.Print("FRONGLET_P6_KEYBOARD_OK input_parsed=True tab=True enter=True modal_escape=True contrast=True");
    }
}
