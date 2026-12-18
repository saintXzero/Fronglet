using Fronglet.Persistence;
using Godot;

namespace Fronglet.UI;

public partial class SaveBrowserWindow : Window
{
    private WorldLibrary _library=null!;
    private VBoxContainer _saves=null!;
    private Label _message=null!;
    private Button _back=null!, _import=null!;
    private Action<string> _load=null!, _backups=null!;
    private Func<Task>? _changed;
    private Window? _confirmation;
    private Control? _returnFocus;
    private CancellationToken _stop;
    private bool _moving;

    public void Initialize(WorldLibrary library,Action<string> load,Action<string> backups,Action import,CancellationToken stop,Func<Task>? changed=null)
    {
        _library=library;_load=load;_backups=backups;_stop=stop;_changed=changed;
        Title="Fronglet · Load Save";Theme=GameUi.CreateTheme();Size=new(920,690);Transient=true;Exclusive=true;
        CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,PixelSkin.Panel);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box=new VBoxContainer();box.AddThemeConstantOverride("separation",14);panel.AddChild(box);
        box.AddChild(GameUi.Eyebrow("A familiar place, waiting"));box.AddChild(GameUi.Label("Your saved worlds",28));
        _message=GameUi.Label("Reading saves…",13,GameUi.Muted);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(_message);
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,FollowFocus=true};box.AddChild(scroll);
        _saves=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_saves.AddThemeConstantOverride("separation",12);scroll.AddChild(_saves);
        var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",10);box.AddChild(footer);_import=GameUi.Button("Import earlier single save",import);footer.AddChild(_import);
        footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});_back=GameUi.Button("Back",Close);footer.AddChild(_back);
        _=RefreshAsync();
    }

    private void Close(){if(!_moving)QueueFree();}
    private bool IsUsable=>IsInstanceValid(this)&&IsInsideTree()&&!IsQueuedForDeletion()&&!_stop.IsCancellationRequested;

    private async Task RefreshAsync(string? status=null)
    {
        try
        {
            var entries=await Task.Run(_library.List,_stop);
            if(!IsUsable)return;
            foreach(var child in _saves.GetChildren()){_saves.RemoveChild(child);child.QueueFree();}
            foreach(var entry in entries)AddEntry(entry);
            _message.Text=status??(entries.Count==0?"No saves yet. Begin a new world, or import an earlier save.":"Each world keeps its own settings and three previous saves.");
        }
        catch(Exception error){if(IsUsable)_message.Text="Could not read saves: "+error.Message;}
    }

    private void AddEntry(WorldSaveEntry entry)
    {
        var card=GameUi.Panel(Vector2.Zero,Vector2.Zero,PixelSkin.Face);
        // This is a node identifier for the selected world, not a match by display name.
        card.Name="World_"+entry.Id;
        _saves.AddChild(card);
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",14);card.AddChild(row);row.AddChild(new SaveLandscape{Seed=entry.Seed,CustomMinimumSize=new(96,84)});
        var words=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};row.AddChild(words);
        var name=GameUi.Label(entry.Name,22);name.ClipText=true;name.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;name.TooltipText=entry.Name;
        name.MouseFilter=Control.MouseFilterEnum.Pass;words.AddChild(name);
        words.AddChild(GameUi.Label($"Day {1+(int)(entry.SimulationTime/entry.DayLengthSeconds+1.0/3)} · {entry.LivingFrongs} living Frongs · Seed {entry.Seed}",14,GameUi.Teal));
        words.AddChild(GameUi.Label(entry.SavedUtc.ToLocalTime().ToString("dd MMM yyyy · HH:mm"),12,GameUi.Muted));
        if(!entry.IsValid){var error=GameUi.Label(entry.Error??"Save is unreadable",12,GameUi.Muted);error.AutowrapMode=TextServer.AutowrapMode.WordSmart;words.AddChild(error);}
        var actions=new VBoxContainer();actions.AddThemeConstantOverride("separation",8);row.AddChild(actions);
        var play=GameUi.Button("Continue",()=>{if(_moving)return;_load(entry.Id);QueueFree();},true);play.Disabled=!entry.IsValid;actions.AddChild(play);
        actions.AddChild(GameUi.Button("Backups",()=>{if(!_moving)_backups(entry.Id);}));
        var remove=GameUi.Button("Delete save",()=>ConfirmDelete(entry));
        remove.TooltipText="Remove this saved world and its previous saves from Load Save.";
        remove.AccessibilityName="Delete save: "+entry.Name;
        actions.AddChild(remove);
    }

    private void ConfirmDelete(WorldSaveEntry entry)
    {
        if(_moving||IsInstanceValid(_confirmation)||!IsUsable)return;
        _returnFocus=GuiGetFocusOwner();
        var prompt=new Window{Title="Are you sure?",Theme=GameUi.CreateTheme(),Visible=false,Transient=true,Exclusive=true,Unresizable=true};
        _confirmation=prompt;AddChild(prompt);
        prompt.CloseRequested+=Cancel;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,PixelSkin.Panel);prompt.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var box=new VBoxContainer();box.AddThemeConstantOverride("separation",12);panel.AddChild(box);
        box.AddChild(GameUi.Label("Are you sure?",26));
        var details=GameUi.Label($"Delete “{entry.Name}” (seed {entry.Seed})? Its save and backups will be moved to {WorldLibrary.DeletedDirectoryName} in your saves folder. This will not free disk space.",16);
        details.AutowrapMode=TextServer.AutowrapMode.WordSmart;details.SizeFlagsVertical=Control.SizeFlags.ExpandFill;box.AddChild(details);
        var actions=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.End};
        actions.AddThemeConstantOverride("separation",12);box.AddChild(actions);
        var remove=GameUi.Button("Delete save",()=>{if(!IsUsable||_moving)return;_moving=true;_ = MoveAsync(entry,prompt);});
        remove.AccessibilityName="Confirm deleting "+entry.Name;actions.AddChild(remove);
        var cancel=GameUi.Button("Cancel",Cancel,true);actions.AddChild(cancel);
        GameUi.Popup(prompt,new(540,230));cancel.GrabFocus();cancel.CallDeferred(Control.MethodName.GrabFocus);
        return;

        void Cancel()
        {
            _confirmation=null;prompt.Hide();prompt.QueueFree();
            if(IsInstanceValid(_returnFocus))_returnFocus!.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    private async Task MoveAsync(WorldSaveEntry entry,Window prompt)
    {
        // Already confirmed, so prevent a second click or closing/re-entering
        // the browser until its single worker move and menu refresh finish.
        prompt.Hide();prompt.QueueFree();_confirmation=null;_back.Disabled=_import.Disabled=true;
        _message.Text="Moving saved world…";
        bool moved=false;
        try
        {
            await Task.Run(()=>_library.MoveToDeleted(entry.Id),_stop);moved=true;
            if(!IsUsable)return;
            await RefreshAsync("Saved world removed from the list.");
            if(_changed!=null&&IsUsable)await _changed();
        }
        catch(OperationCanceledException)when(_stop.IsCancellationRequested){ }
        catch(Exception error){if(IsUsable)_message.Text=(moved?"Save removed, but the menu could not refresh: ":"Could not delete the save: ")+error.Message;}
        finally
        {
            if(IsUsable){_back.Disabled=_import.Disabled=false;_back.GrabFocus();}
            _moving=false;
        }
    }
}
