using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Godot;

namespace Fronglet.UI;

/// <summary>A machine-local editor. Opening, loading a recipe and changing fields never contact a server.</summary>
public partial class DirectBackendSetupWindow : Window
{
    sealed class Fields
    {
        public required ModelProfile Profile;
        public OptionButton Mode=new();
        public LineEdit Server=new(),ServerHash=new(),Model=new(),ModelHash=new(),Template=new();
        public SpinBox Port=new(),Context=new(),Slots=new();
    }
    readonly List<Fields> editors=[];
    DirectBackendSetupStore store=null!;ModelProfile[] profiles=[];
    Label status=null!;LineEdit name=null!;OptionButton recipes=null!;CheckBox approved=null!;
    Button inspect=null!,apply=null!,cancel=null!,bionic=null!,recover=null!,archive=null!;
    CancellationTokenSource? lifetime,operation;
    ReviewedDirectSetup? reviewed;
    int edits;bool closing;string? inspectedRevision;TaskCompletionSource? drained;
    public void Initialize(DirectBackendSetupStore store,ModelProfile[] selected,CancellationToken lifetime=default)
    {
        if(this.lifetime!=null)throw new InvalidOperationException("Setup editor already initialized.");
        this.store=store;profiles=selected.ToArray();this.lifetime=CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        Title="Fronglet · Direct backend setup";Size=new(860,665);MinSize=new(600,485);Transient=true;Exclusive=true;
        Theme=GameUi.CreateTheme();CloseRequested+=CloseEditor;
        var backdrop=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Sky);AddChild(backdrop);backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();backdrop.AddChild(margin);
        foreach(string edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,12);
        var col=new VBoxContainer();margin.AddChild(col);col.AddThemeConstantOverride("separation",6);
        col.AddChild(PixelForms.Heading("Direct backend · this computer only","models"));
        col.AddChild(Note("Prepare only trusted local files. A probe starts the chosen owned server(s) or checks a borrowed one, then releases them; it does not generate replies or change your world."));
        var named=new HBoxContainer();col.AddChild(named);
        recipes=new OptionButton{Name="SavedRecipes",FitToLongestItem=false,ClipText=true,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};named.AddChild(recipes);
        var load=GameUi.Button("Load into editor",LoadSelected);load.Name="Load";named.AddChild(load);
        name=new LineEdit{Name="SetupName",Text="My direct setup",MaxLength=50,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        Labeled(col,"Save this machine setup as",name);name.TextChanged+=_=>Invalidate();
        var tabs=new TabContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill};col.AddChild(tabs);
        foreach(var p in profiles)
        {
            string species=p.RegistryId=="ground-default"?"Ground":"Sun";
            var scroll=new ScrollContainer{Name=species,FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};tabs.AddChild(scroll);
            var form=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};scroll.AddChild(form);
            form.AddChild(Note($"{species}: {p.ApiModelId} · Thinking {(p.EnableThinking?"on":"off")} · client concurrency {p.ConcurrencyLimit}. This identity and the world's saved budgets are never edited here."));
            var e=new Fields{Profile=p};editors.Add(e);
            e.Mode.Name="Mode";e.Server.Name="Server";e.ServerHash.Name="ServerHash";e.Model.Name="ModelFile";e.ModelHash.Name="ModelHash";
            e.Template.Name="TemplatePin";e.Port.Name="Port";e.Context.Name="Context";e.Slots.Name="Slots";
            e.Mode.AddItem("Owned: launch installed server");e.Mode.AddItem("Borrowed: use existing loopback server");Labeled(form,"Process ownership",e.Mode);
            PathRow(form,"Installed llama-server",e.Server,false);TextRow(form,"Trusted executable SHA-256",e.ServerHash,"From a verified installation, required for owned mode.");
            PathRow(form,"Installed model (.gguf)",e.Model,true);TextRow(form,"Trusted GGUF SHA-256",e.ModelHash,"Required in both modes.");
            TextRow(form,"Effective template SHA-256",e.Template,"Required for borrowed; blank inspects a freshly owned child for first approval.");
            NumRow(form,"Loopback port",e.Port,1024,65535,species=="Ground"?9081:9082);
            NumRow(form,"Direct context per slot",e.Context,512,32768,p.ContextLength);
            NumRow(form,"Direct server slots",e.Slots,1,50,p.RequestedBackendParallel);
            form.AddChild(Note("Owned: compare server and model digests against independently trusted files. Borrowed: no server start/stop; supply a separately verified effective template digest. Wrong or changed pins stop; no fallback or silent re-pinning."));
            e.Mode.ItemSelected+=_=>{e.Server.Editable=e.ServerHash.Editable=e.Mode.Selected==0;Invalidate();};
        }
        status=Note("");status.Name="SetupStatus";status.CustomMinimumSize=new(0,55);col.AddChild(status);
        approved=new CheckBox{Name="ReviewPins",Text="I reviewed both effective pins and the selected files."};approved.Disabled=true;col.AddChild(approved);
        var btns=new HFlowContainer();col.AddChild(btns);
        inspect=GameUi.Button("1. Prepare and inspect",Inspect);inspect.Name="Inspect";btns.AddChild(inspect);
        apply=GameUi.Button("2. Activate direct",Apply);apply.Name="Activate";btns.AddChild(apply);
        approved.Toggled+=on=>apply.Disabled=!on||reviewed==null||operation!=null;
        bionic=GameUi.Button("Use Bionic (compatibility)",SelectBionic);bionic.Name="UseBionic";btns.AddChild(bionic);
        archive=GameUi.Button("Archive unreadable file and set up direct",ArchiveUnreadable);archive.Name="ArchiveUnreadable";archive.Visible=false;btns.AddChild(archive);
        recover=GameUi.Button("Retry probe cleanup",Retry);btns.AddChild(recover);
        cancel=GameUi.Button("Close",CloseEditor);btns.AddChild(cancel);
        RefreshList();Enabled();
    }
    static Label Note(string s)=>new(){Text=s,AutowrapMode=TextServer.AutowrapMode.WordSmart};
    static void Labeled(VBoxContainer p,string title,Control field)
    {
        var row=new HBoxContainer();p.AddChild(row);row.AddChild(PixelForms.FieldLabel(title,190));
        PixelForms.Identify(field,title);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);
    }
    void TextRow(VBoxContainer p,string title,LineEdit v,string hint)
    {v.PlaceholderText=hint;v.MaxLength=64;Labeled(p,title,v);v.TextChanged+=_=>Invalidate();}
    void PathRow(VBoxContainer p,string title,LineEdit field,bool model)
    {
        var row=new HBoxContainer();Labeled(p,title,row);field.MaxLength=4096;PixelForms.Identify(field,title);field.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;row.AddChild(field);field.TextChanged+=_=>Invalidate();
        row.AddChild(GameUi.Button("Browse…",()=>{
            if(operation!=null||!field.Editable)return;
            var dialog=new FileDialog{Title=title,Access=FileDialog.AccessEnum.Filesystem,FileMode=FileDialog.FileModeEnum.OpenFile,Exclusive=true,Transient=true};
            if(model)dialog.AddFilter("*.gguf","Single GGUF model");else if(OperatingSystem.IsWindows())dialog.AddFilter("llama-server.exe","Installed llama-server");else dialog.AddFilter("llama-server","Installed llama-server");
            AddChild(dialog);dialog.FileSelected+=path=>{field.Text=path;Invalidate();dialog.QueueFree();};dialog.Canceled+=()=>dialog.QueueFree();dialog.PopupCenteredRatio(.78f);
        }));
    }
    void NumRow(VBoxContainer p,string title,SpinBox v,int lo,int hi,int value)
    {v.MinValue=lo;v.MaxValue=hi;v.Step=1;v.Value=value;Labeled(p,title,v);v.ValueChanged+=_=>Invalidate();}
    void RefreshList()
    {
        try{archive.Visible=false;recipes.Clear();foreach(var n in store.Names())recipes.AddItem(n);status.Text=store.Selection switch
        {
            V004BackendRoute.DirectMachine=>"Active on this machine: "+store.ActiveName+". Changes apply to the next startup.",
            V004BackendRoute.Bionic=>"Bionic compatibility is selected. To migrate, prepare and activate a direct binding for these exact models. Your saved settings stay unchanged.",
            _=>V004Selection.SetupInstruction
        };}
        catch(Exception ex){archive.Visible=ex is InvalidDataException;status.Text="Cannot read machine setup: "+ex.Message;}
    }
    void LoadSelected()
    {
        if(operation!=null||recipes.Selected<0)return;
        try
        {
            string n=recipes.GetItemText(recipes.Selected);var rows=store.Get(n);
            foreach(var e in editors)
            {
                var r=rows.Single(x=>x.Selected.RegistryId==e.Profile.RegistryId);var s=r.Spec;
                if(r.Selected!=DirectBackendPreparation.Draft(e.Profile,e.Profile.ContextLength,e.Profile.RequestedBackendParallel,s).Selected)
                    throw new InvalidDataException("This recipe was reviewed for different saved bindings. Start a new named mapping for these profiles.");
            }
            foreach(var e in editors)
            {
                var r=rows.Single(x=>x.Selected.RegistryId==e.Profile.RegistryId);var s=r.Spec;e.Mode.Select(s.Mode=="owned"?0:1);e.Server.Editable=e.ServerHash.Editable=e.Mode.Selected==0;
                e.Server.Text=s.ServerPath;e.ServerHash.Text=s.ServerSha256;e.Model.Text=s.ModelPath;e.ModelHash.Text=s.ModelSha256;e.Template.Text=s.TemplateSha256;
                e.Port.Value=s.Port;e.Context.Value=r.Context;e.Slots.Value=r.Slots;
            }
            name.Text=n;Invalidate();status.Text="Loaded the saved pins into the editor; no process was contacted. Recheck before activating.";
        }
        catch(Exception ex){status.Text=ex.Message;}
    }
    DirectSetupRow[] Draft()=>editors.Select(e=>{
        bool owned=e.Mode.Selected==0;var p=e.Profile;
        var spec=new LlamaCppLaunchSpec{RegistryId=p.RegistryId,ApiModelId=p.ApiModelId,Mode=owned?"owned":"borrowed",ServerPath=owned?e.Server.Text.Trim():"",ServerSha256=owned?e.ServerHash.Text.Trim():"",ModelPath=e.Model.Text.Trim(),ModelSha256=e.ModelHash.Text.Trim(),TemplateSha256=e.Template.Text.Trim(),Port=(int)e.Port.Value};
        return DirectBackendPreparation.Draft(p,(int)e.Context.Value,(int)e.Slots.Value,spec);
    }).ToArray();
    void Invalidate(){edits++;reviewed=null;inspectedRevision=null;if(approved!=null){approved.ButtonPressed=false;Enabled();}}
    void Enabled()
    {bool busy=operation!=null;inspect.Disabled=busy;bionic.Disabled=busy;recover.Visible=DirectBackendPreparation.CleanupPending&&!busy;approved.Disabled=busy||reviewed==null;apply.Disabled=approved.Disabled||!approved.ButtonPressed;cancel.Text=busy?"Cancel probe":"Close";}
    async void Inspect()
    {
        if(operation!=null)return;
        Invalidate();drained=new(TaskCreationOptions.RunContinuationsAsynchronously);int revision=edits;var rows=Draft();operation=CancellationTokenSource.CreateLinkedTokenSource(lifetime!.Token);Enabled();
        var token=operation.Token;status.Text="Preparing selected files. No settings have been applied.";
        try
        {
            var before=store.Revision;var progress=new Progress<ModelLoadProgress>(p=>{if(Alive&&!token.IsCancellationRequested&&operation!=null)status.Text=p.ModelId+": "+p.Message;});
            var proof=await Task.Run(()=>DirectBackendPreparation.InspectAsync(profiles,rows,progress,token),token);
            if(!Alive)return;token.ThrowIfCancellationRequested();
            if(revision!=edits){status.Text="Editor changed during the probe; prepare again. Nothing applied.";return;}
            var old=store.Names().Contains(name.Text.Trim())?store.Get(name.Text.Trim()):[];
            inspectedRevision=before;reviewed=proof;status.Text="Verified and released. Review these effective template SHA-256 pins:"+string.Concat(proof.Rows.Select(r=>{
                var was=old.FirstOrDefault(x=>x.Selected.RegistryId==r.Selected.RegistryId)?.Spec.TemplateSha256;
                return "\n"+r.Spec.RegistryId+": "+r.Spec.TemplateSha256+(was!=null&&!String.Equals(was,r.Spec.TemplateSha256,StringComparison.OrdinalIgnoreCase)?" (REPLACES "+was+")":"");
            }));
        }
        catch(Exception ex){if(Alive)status.Text=ex is OperationCanceledException?"Probe cancelled; nothing applied.":"Not applied: "+ex.Message;}
        finally{operation.Dispose();operation=null;drained?.TrySetResult();if(Alive){Enabled();if(closing&&!DirectBackendPreparation.CleanupPending)QueueFree();}}
    }
    async void Retry()
    {
        if(operation!=null)return;drained=new(TaskCreationOptions.RunContinuationsAsynchronously);operation=new CancellationTokenSource();Enabled();
        try{await DirectBackendPreparation.RetryCleanupAsync();if(Alive)status.Text="Original probe resources released. Prepare again.";}
        catch(Exception ex){if(Alive)status.Text="Cleanup still unresolved: "+ex.Message;}
        finally{operation.Dispose();operation=null;drained?.TrySetResult();if(Alive)Enabled();}
    }
    void Apply()
    {
        if(operation!=null||reviewed==null||!approved.ButtonPressed)return;
        try{store.ApproveAndSelect(name.Text.Trim(),reviewed,profiles,inspectedRevision);Invalidate();RefreshList();}
        catch(Exception ex){status.Text="Not applied: "+ex.Message;}
    }
    void ArchiveUnreadable()
    {
        if(operation!=null||DirectBackendPreparation.CleanupPending)return;
        try{store.ArchiveUnreadableForDirect();Invalidate();RefreshList();}
        catch(Exception ex){status.Text="Not changed: "+ex.Message;}
    }
    void SelectBionic()
    {
        if(operation!=null||DirectBackendPreparation.CleanupPending)return;
        try{store.UseBionic();Invalidate();RefreshList();}
        catch(Exception ex){status.Text="Bionic selection was not saved: "+ex.Message;}
    }
    /// <summary>Call before quitting the main app if it hosts this editor; do not quit on an unresolved cleanup.</summary>
    public async Task CloseAndDrainAsync()
    {
        closing=true;operation?.Cancel();
        if(drained!=null)await drained.Task;
        if(DirectBackendPreparation.CleanupPending)await DirectBackendPreparation.RetryCleanupAsync();
        if(Alive)QueueFree();
    }
    bool Alive=>GodotObject.IsInstanceValid(this)&&IsInsideTree()&&!IsQueuedForDeletion()&&lifetime?.IsCancellationRequested==false;
    void CloseEditor()
    {
        if(operation!=null){closing=true;operation.Cancel();status.Text="Cancelling and waiting for probe cleanup…";return;}
        if(DirectBackendPreparation.CleanupPending){status.Text="Finish probe cleanup before closing.";return;}
        QueueFree();
    }
    public override void _ExitTree(){lifetime?.Cancel();operation?.Cancel();lifetime?.Dispose();}
}
