using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async void ShowBackups(string id)
    {
        var window=new Window{Title="Rollback · last three saves",Size=new(750,510),Transient=true,Exclusive=true};AddChild(window);window.CloseRequested+=window.QueueFree;
        var panel=GameUi.Panel(Vector2.Zero,new(750,510));window.AddChild(panel);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",14);panel.AddChild(box);
        box.AddChild(GameUi.Label("Saved checkpoints",28));var note=GameUi.Label("Restore a previous save. Your current state becomes a backup,\nso you can return to it from this menu.",15);box.AddChild(note);
        var message=GameUi.Label("Reading backups…",15);message.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(message);window.PopupCentered();
        try
        {
            var backups=await Task.Run(()=>_library.ListBackups(id));message.Text=backups.Count==0?"No previous saves yet. Use Save game now to create checkpoints.":"Newest first · each world keeps its own three backups";
            bool restoring=false;
            foreach(var backup in backups)
            {
                var row=new HBoxContainer();box.AddChild(row);var text=GameUi.Label($"{backup.SavedUtc.ToLocalTime():g} · {backup.SimulationTime:0}s · {backup.LivingFrongs} living Frongs",14);text.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(text);
                var restore=GameUi.Button("Restore",async()=>
                {
                    if(restoring||_saveBusy){message.Text="A save is in progress. Try again shortly.";return;}restoring=true;_saveBusy=true;
                    try
                    {
                        var current=_entry?.Id==id?WorldSnapshots.Capture(_world):null;var profiles=current!=null?_profiles:null;
                        var session=await Task.Run(()=>_library.RestoreBackup(id,backup.BackupId,current,profiles));
                        await OpenSessionAsync(session);_paused=true;_menu.Visible=true;_status.Text="Rollback restored · current state retained in backups";_menuMode.Text=_status.Text;window.QueueFree();
                    }
                    catch(Exception error){message.Text="Restore failed: "+error.Message;}
                    finally{restoring=false;_saveBusy=false;}
                });restore.Disabled=!backup.IsValid;row.AddChild(restore);
            }
            box.AddChild(GameUi.Button("Close",window.QueueFree));
        }
        catch(Exception error){message.Text="Could not read backups: "+error.Message;}
    }
}
