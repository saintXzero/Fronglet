namespace Fronglet.Navigation;

// Engine-independent navigation contract; the native buttons consume this exact ordered list.
public enum PauseCommand { Resume, Saves, Settings, SaveAndReturn, SaveAndExit }
public enum PauseEscape { Ignore, Open, Back, Resume }
public static class PauseMenuContract
{
    public const string Heading="Simulation paused";
    public static IReadOnlyList<(PauseCommand Command,string Caption)> Primary {get;}=Array.AsReadOnly(new (PauseCommand,string)[]{
        (PauseCommand.Resume,"Return to world"),
        (PauseCommand.Saves,"Save/load"),
        (PauseCommand.Settings,"Settings"),
        (PauseCommand.SaveAndReturn,"Save and return to main menu"),
        (PauseCommand.SaveAndExit,"Save and exit game")});
    public static PauseEscape Escape(bool open,bool savePage,bool childOpen,bool busy,bool closing)
    {
        if(childOpen||closing)return PauseEscape.Ignore;
        if(!open)return PauseEscape.Open; // Opening a pause is safe even while an autosave is finishing.
        if(busy)return PauseEscape.Ignore;
        return savePage?PauseEscape.Back:PauseEscape.Resume;
    }
}
