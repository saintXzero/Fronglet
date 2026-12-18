using Fronglet.Inference;
using Fronglet.Simulation;
using Godot;

namespace Fronglet.UI;

public partial class NamedSetupWindow : Window
{
    private NamedSetupStore _store=null!;private NamedModelSetup _source=null!,_draft=null!;private NamedModelSetup[] _rows=[];
    private OptionButton _list=null!,_planning=null!;private LineEdit _name=null!,_path=null!;private Label _status=null!,_summary=null!;
    private SpinBox _permits=null!,_talkers=null!,_memories=null!,_characters=null!,_routine=null!,_decision=null!,_meditation=null!,_meditationChars=null!,_group=null!;
    private double _shownRoutine,_shownDecision,_shownMeditation;private bool _busy;private CancellationToken _token;
    public void Initialize(NamedSetupStore store,NamedModelSetup source,Func<NamedModelSetup,Task>? apply,string applyLabel,Action<NamedModelSetup>? lab,CancellationToken token)
    {
        _store=store;_source=source.Validated();_token=token;Title="Fronglet · Model Setups";Theme=GameUi.CreateTheme();Transient=true;Exclusive=true;CloseRequested+=()=>{if(!_busy)QueueFree();};
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Sky);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shell=new VBoxContainer();shell.AddThemeConstantOverride("separation",10);panel.AddChild(shell);shell.AddChild(PixelForms.Heading("Model Setups","model_setup"));
        var intro=GameUi.Label("Reusable local copies. Saved worlds keep their own profiles and rollback settings. No model loads while editing.",13,GameUi.Muted);intro.AutowrapMode=TextServer.AutowrapMode.WordSmart;shell.AddChild(intro);
        _list=new OptionButton{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,ClipText=true,FitToLongestItem=false};shell.AddChild(_list);_list.ItemSelected+=index=>Select((int)index);
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};shell.AddChild(scroll);var box=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};box.AddThemeConstantOverride("separation",8);scroll.AddChild(box);
        void Row(string caption,Control field){var row=new HBoxContainer();var label=PixelForms.FieldLabel(caption,192);PixelForms.Identify(field,caption);row.AddChild(label);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);box.AddChild(row);}
        SpinBox Number(string label,double min,double max,double step=1){var n=new SpinBox{MinValue=min,MaxValue=max,Step=step<1||label.StartsWith("Meditation interval") ? .01 : step,CustomArrowStep=step};Row(label,n);return n;}
        _name=new LineEdit{MaxLength=64};Row("Setup name",_name);_summary=GameUi.Label("",13,GameUi.Muted);_summary.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(_summary);
        box.AddChild(GameUi.Button("Edit exact Ground / Sun profiles",()=>{
            if(_busy)return;var editor=new ModelSettingsWindow();AddChild(editor);editor.Initialize(_draft.Profiles,p=>{_draft=_draft with{Profiles=p,Minds=_draft.Minds with{Preset="custom"}};UpdateSummary();return Task.CompletedTask;},_token,validateOnSave:false);GameUi.Popup(editor,new(900,690));}));
        box.AddChild(PixelForms.Section("Capacity & memory"));_permits=Number("Weighted inference permits",2,12);_talkers=Number("Conversation participants",2,40);_group=Number("Maximum group members",2,16);_memories=Number("Retrieved memories",1,10);_characters=Number("Memory characters",300,3000);
        _routine=Number("Routine interval (sim seconds)",1,30,.25);_decision=Number("Decision interval (sim seconds)",1,300,.25);_meditation=Number("Meditation interval (sim seconds)",30,1800);_meditationChars=Number("Meditation context characters",700,6000);
        _planning=new OptionButton();foreach(string s in new[]{"off","important","social"})_planning.AddItem(s);Row("Optional planning",_planning);
        var actions=new HFlowContainer();box.AddChild(actions);actions.AddChild(GameUi.Button("New from current",()=>{if(!_busy){_list.Select(0);Select(0);}}));actions.AddChild(GameUi.Button("Save / rename",()=>Run(()=>{var saved=_store.Save(ReadDraft());Reload(saved.Id);_status.Text="Saved locally; existing worlds unchanged.";}),true));
        actions.AddChild(GameUi.Button("Duplicate",()=>Run(()=>{var draft=ReadDraft();string name=draft.Name==_draft.Name?draft.Name+" copy":draft.Name;var saved=_store.Duplicate(draft,name);Reload(saved.Id);_status.Text="Independent copy saved.";})));
        actions.AddChild(GameUi.Button("Delete selected",()=>Run(()=>{if(_draft.Revision==0)throw new InvalidOperationException("Select a saved setup first.");_store.Delete(_draft.Id,_draft.Revision);Reload();_status.Text="Setup deleted. Existing worlds and backups are unchanged.";})));
        box.AddChild(PixelForms.Section("Share a setup"));_path=new LineEdit{PlaceholderText="Absolute local JSON path (or user://...)"};Row("Import / export file",_path);
        var transfer=new HFlowContainer();box.AddChild(transfer);transfer.AddChild(GameUi.Button("Export draft",()=>Run(()=>{NamedSetupStore.Export(TransferPath(),ReadDraft());_status.Text="Exported locally. Contains editable guidance; share only if intended.";})));
        transfer.AddChild(GameUi.Button("Import as named copy",()=>Run(()=>{var saved=_store.Import(TransferPath(),_name.Text);Reload(saved.Id);_status.Text="Imported and validated without backend contact.";})));
        _status=GameUi.Label("",13,GameUi.Teal);_status.AutowrapMode=TextServer.AutowrapMode.WordSmart;_status.CustomMinimumSize=new(0,40);shell.AddChild(_status);
        var footer=new HBoxContainer();shell.AddChild(footer);footer.AddChild(GameUi.Button("Close",()=>{if(!_busy)QueueFree();}));footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});
        if(lab!=null)footer.AddChild(GameUi.Button("Open Benchmark",()=>Run(()=>{var s=ReadDraft();Hide();QueueFree();lab(s);})));if(apply!=null)footer.AddChild(GameUi.Button(applyLabel,async()=>{
            if(_busy)return;try{var s=ReadDraft();_busy=true;Hide();await apply(s);QueueFree();}catch(Exception e){if(IsInstanceValid(this)){Show();_status.Text=e.Message;}}finally{_busy=false;}},true));
        try{Reload();}catch(Exception e){_rows=[];_list.Clear();_list.AddItem("New draft from current settings");_list.Select(0);Select(0);_status.Text=e.Message;}
    }
    private string TransferPath(){string path=_path.Text.Trim();if(path.StartsWith("user://",StringComparison.Ordinal))path=ProjectSettings.GlobalizePath(path);if(!System.IO.Path.IsPathFullyQualified(path))throw new InvalidDataException("Choose an absolute local file path.");return path;}
    private void Run(Action action){if(_busy)return;try{action();}catch(Exception e){_status.Text=e.Message;}}
    private void Reload(Guid? id=null)
    {
        _rows=_store.List();_list.Clear();_list.AddItem("New draft from current settings");foreach(var s in _rows)_list.AddItem(s.Name);int index=id==null?0:Array.FindIndex(_rows,s=>s.Id==id)+1;_list.Select(index);Select(index);
    }
    private void Select(int index)
    {
        if(index<0||index>_rows.Length)return;_draft=index==0?_source with{Id=Guid.NewGuid(),Revision=0,Name="New setup",Profiles=_source.Profiles.Select(p=>p with{}).ToArray()}:_rows[index-1].Validated();
        var m=_draft.Minds;_name.Text=_draft.Name;_permits.Value=m.InferencePermits;_talkers.Value=m.ActiveTalkers;_group.Value=_draft.MaxConversationParticipants;_memories.Value=m.RetrievedMemories;_characters.Value=m.MemoryCharacters;_routine.Value=m.RoutineInterval;_decision.Value=_draft.DecisionIntervalSeconds;_meditation.Value=m.MeditationInterval;_meditationChars.Value=m.MeditationCharacters;_shownRoutine=_routine.Value;_shownDecision=_decision.Value;_shownMeditation=_meditation.Value;_planning.Select(Array.IndexOf(new[]{"off","important","social"},m.Planning));UpdateSummary();
    }
    private void UpdateSummary()=>_summary.Text=string.Join("\n",_draft.Profiles.Select(p=>$"{p.RegistryId}: {p.ApiModelId} · {p.ContextLength} context · {p.ConcurrencyLimit} client / {p.RequestedBackendParallel} requested slots · Thinking {(p.EnableThinking?"on":"off")}"));
    private NamedModelSetup ReadDraft()
    {
        var m=_draft.Minds with{InferencePermits=(int)_permits.Value,ActiveTalkers=(int)_talkers.Value,RetrievedMemories=(int)_memories.Value,MemoryCharacters=(int)_characters.Value,RoutineInterval=_routine.Value==_shownRoutine?_draft.Minds.RoutineInterval:(float)_routine.Value,Planning=new[]{"off","important","social"}[_planning.Selected],MeditationInterval=_meditation.Value==_shownMeditation?_draft.Minds.MeditationInterval:(float)_meditation.Value,MeditationCharacters=(int)_meditationChars.Value};
        if(m!=_draft.Minds)m=m with{Preset="custom"};return (_draft with{Name=_name.Text,Minds=m,DecisionIntervalSeconds=_decision.Value==_shownDecision?_draft.DecisionIntervalSeconds:(float)_decision.Value,MaxConversationParticipants=(int)_group.Value}).Validated();
    }
}
