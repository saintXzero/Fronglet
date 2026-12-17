using Fronglet.PropWorld;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Pure process selection. No saved preference, I/O, backend activation or world
    // materialization here. Existing pilot writes still require --next-visual-saves.
    public override void _EnterTree()
    {
        FrozenVisualCheckpoints.WorldNextLaunchSelection=static ()=>
        {
            var args=OS.GetCmdlineUserArgs();
            return args.Contains("--hd2d-world-next")&&args.Contains("--hd2d-world-preview");
        };
    }
}
