using Godot;
using Fronglet.Simulation;
using Fronglet.UI;
namespace Fronglet.World;

public partial class FrongletApp
{
    private Button? _developerButton;
    private DeveloperWindow? _developerWindow;
    private void UpdateDeveloperControl()
    {
        if(_gameUi==null)return;
        if(_developerButton==null)
        {
            _developerButton=GameUi.Button("DEV",()=>{var creature=_world?.Creatures.Find(f=>f.Id==_selected);if(creature!=null)ShowDeveloper(creature);});
            _developerButton.TooltipText="Edit this Frong · developer mode";_developerButton.AddThemeFontSizeOverride("font_size",10);_developerButton.CustomMinimumSize=new(36,24);_gameUi.AddChild(_developerButton);
        }
        var selected=_world?.Creatures.Find(f=>f.Id==_selected&&!f.IsDead);
        _developerButton.Visible=_world!=null&&_settings.DevMode&&selected!=null&&!_menu.Visible;
        if(!_developerButton.Visible)return;
        Vector2 point=GetViewport().GetCanvasTransform()*PixelWorld.ToScreen(new(selected!.Position.X,selected.Position.Y));
        _developerButton.Position=_gameUi.GetGlobalTransformWithCanvas().AffineInverse()*point+new Vector2(16,-42);
    }
    private void ShowDeveloper(Frong creature)
    {
        if(!_settings.DevMode||creature.IsDead||IsInstanceValid(_developerWindow))return;
        bool paused=_paused;_paused=true;
        var editor=new DeveloperWindow();_developerWindow=editor;AddChild(editor);
        editor.TreeExiting+=()=>{_developerWindow=null;_paused=paused;};
        editor.Initialize(creature,async edit=>
        {
            if(!_world.ApplyDeveloperEdit(creature.Id,edit))throw new InvalidOperationException("This Frong could not be edited. Enable developer mode and select a living Frong.");
            RebuildInspector();if(!await SaveCurrentAsync())throw new IOException("Values changed, but saving failed. Keep this world open and retry saving.");
        },_world.Creatures.Where(f=>f.Id!=creature.Id&&!f.IsDead&&!f.Held).OrderBy(f=>f.Name).ToArray(),async friendId=>
        {
            if(!_world.RequestFriendVisit(creature.Id,friendId,developer:true))throw new InvalidOperationException("Cannot start this visit. Check developer mode, needs and an available route.");
            RebuildInspector();if(!await SaveCurrentAsync())throw new IOException("Visit scheduled, but saving failed. Retry saving before exiting.");
        });
        GameUi.Popup(editor,new(720,650));
    }
}
