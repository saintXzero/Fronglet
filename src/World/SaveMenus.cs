using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async void ShowBackups(string id)
    {
        if(MenuOperationBusy||(_entry!=null&&_entry.Id!=id))return;
        if(_entry!=null){PauseForInterface();SetSavePage(true);}
        var window=new Window{Title="Previous saves",Theme=GameUi.CreateTheme(),Size=new(750,510),Transient=true,Exclusive=true};AddChild(window);
        bool restoring=false;
        void Close(){if(!restoring)window.QueueFree();}
        window.CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero);window.AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box=new VBoxContainer();box.AddThemeConstantOverride("separation",14);panel.AddChild(box);
        box.AddChild(GameUi.Label("Previous saves",28));var note=GameUi.Label("Restore a checkpoint. Your current state, including unsaved progress, becomes a backup.",15);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(note);
        var message=GameUi.Label("Reading backups…",15);message.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(message);
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};box.AddChild(scroll);
        var rows=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};rows.AddThemeConstantOverride("separation",12);scroll.AddChild(rows);
        var back=GameUi.Button("Back",Close);box.AddChild(back);GameUi.Popup(window,new(750,510));
        try
        {
            var backups=await Task.Run(()=>_library.ListBackups(id));if(!IsInstanceValid(window)||window.IsQueuedForDeletion())return;
            message.Text=backups.Count==0?"No previous saves yet. Save a checkpoint first.":"Newest first · up to three backups";
            foreach(var backup in backups)
            {
                var row=new HBoxContainer();rows.AddChild(row);var text=GameUi.Label($"{backup.SavedUtc.ToLocalTime():g} · {backup.SimulationTime:0}s · {backup.LivingFrongs} living Frongs",14);text.AutowrapMode=TextServer.AutowrapMode.WordSmart;text.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(text);
                var restore=GameUi.Button("Restore",async()=>
                {
                    if(restoring||MenuOperationBusy)return;restoring=true;_interfaceBusy=true;back.Disabled=true;
                    try
                    {
                        // Capture on the main thread, before draining. No write until the old scheduler has stopped.
                        var current=_entry?.Id==id?WorldSnapshots.Capture(_world):null;var profiles=current!=null?_profiles:null;
                        if(current!=null){_modelReady=false;if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}_world.CancelCognition();string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
                        else if(_worldBackendLock!=null){string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
                        var session=await Task.Run(()=>_library.RestoreBackup(id,backup.BackupId,current,profiles));
                        window.Hide();await OpenSessionAsync(session,resume:false);_status.Text="Rollback restored · current state retained in backups";if(_modelReady)_menuMode.Text=_status.Text;window.QueueFree();
                    }
                    catch(Exception error){if(IsInstanceValid(window)){window.Show();message.Text="Restore failed: "+error.Message;}}
                    finally{restoring=false;_interfaceBusy=false;if(IsInstanceValid(back))back.Disabled=false;}
                });restore.Disabled=!backup.IsValid;restore.FocusMode=Control.FocusModeEnum.All;restore.AddThemeStyleboxOverride("focus",GameUi.FocusRing());row.AddChild(restore);
            }
        }
        catch(Exception error){if(IsInstanceValid(message))message.Text="Could not read backups: "+error.Message;}
    }
}
