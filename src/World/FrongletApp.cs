using Godot;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
using Fronglet.UI;
using Fronglet.Audio;
namespace Fronglet.World;

public partial class FrongletApp : Node2D
{
    private SimulationWorld _world=null!;
    private CognitionScheduler _cognition=null!;
    private IInferenceProvider _provider=null!;
    private ModelProfile[] _profiles=[];
    private WorldSettings _settings=null!;
    private WorldLibrary _library=null!;
    private WorldSaveEntry? _entry;
    private SaveHub _hub=null!;
    private PixelWorld _view=null!;
    private Camera2D _camera=null!;
    private FrongVoicePlayer _voices=null!;
    private CanvasLayer _hud=null!;
    private Control _gameUi=null!,_menu=null!;
    private Label _status=null!,_diagnostics=null!,_menuMode=null!;
    private Button _enterButton=null!;
    private Guid? _selected,_pressCandidate;
    private Vector2 _pressPoint,_panPoint;
    private double _pressTime,_accumulator,_uiTimer,_lastAutosave,_lastRevisionSave;
    private bool _picking,_modelReady,_started,_paused,_food,_dragging,_groundDrag,_translation,_showDiagnostics,_smoke,_saveBusy,_exiting;
    private float _targetZoom=1.45f,_speed=1;
    private int _smokeTicks;
    private string _tool="hand",_foodKind="apple";
    private long _savedRevision;
    private readonly CancellationTokenSource _lifetime=new();
    private readonly Dictionary<Guid,double> _heard=[];
    public override async void _Ready()
    {
        try
        {
            _settings=WorldSettings.Load(ProjectSettings.GlobalizePath("res://config/world.json"));
            _profiles=ModelConfigurationStore.Read(ProjectSettings.GlobalizePath("res://config"));
            var args=OS.GetCmdlineUserArgs();bool interaction=args.Contains("--interaction-smoke");bool capture=args.Any(a=>a.StartsWith("--capture-"));
            _smoke=args.Contains("--smoke-test")||args.Contains("--live-smoke");bool fixture=_smoke||interaction||capture;
            if(args.Contains("--smoke-test")||interaction||capture)_settings=_settings with{Mode="mock"};
            _library=new(ProjectSettings.GlobalizePath(fixture?"res://work/engine-worlds-"+Guid.NewGuid().ToString("N"):"user://worlds"));
            _voices=new();AddChild(_voices);if(fixture)_voices.Volume=0;
            _camera=new Camera2D{Zoom=Vector2.One*_targetZoom,PositionSmoothingEnabled=true,PositionSmoothingSpeed=8};AddChild(_camera);
            var listener=new AudioListener2D();_camera.AddChild(listener);listener.MakeCurrent();
            _hud=new();AddChild(_hud);BuildGameUi();_hub=new();_hud.AddChild(_hub);
            _hub.Initialize(_library,_settings,_profiles,CreateWorldAsync,LoadWorldAsync,ShowBackups,ImportLegacy,_lifetime.Token);
            await _hub.RefreshAsync();
            if(capture)await CaptureVisualAsync("hub");
            if(args.Contains("--hub-smoke")){bool lazy=_world==null&&_entry==null&&!_modelReady&&_hub.Visible;GD.Print("FRONGLET_HUB_"+(lazy?"OK":"FAILED")+" world_loaded=False");GetTree().Quit(lazy?0:1);return;}
            if(fixture){await CreateWorldAsync(new("Engine check",_settings,_profiles));if(interaction)StartInteractionChecks();}
            if(capture)await RunVisualCaptureAsync();
            GD.Print("FRONGLET_HUB_READY world_loaded="+(_world!=null));
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private async Task CreateWorldAsync(NewWorldDraft draft)=>await OpenSessionAsync(await Task.Run(()=>_library.Create(draft.Name,draft.Settings,draft.Profiles)));
    private async Task LoadWorldAsync(string id)=>await OpenSessionAsync(await Task.Run(()=>_library.Load(id)));
    private async Task OpenSessionAsync(WorldSession session)
    {
        _modelReady=false;_started=false;EndPickup();
        if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}
        _voices.StopAll();_heard.Clear();if(_view!=null){RemoveChild(_view);_view.QueueFree();}
        _world=session.World;_settings=_world.Settings;_profiles=session.Profiles;_entry=session.Entry;
        _selected=null;_selectedBuilding=null;_pressCandidate=null;_accumulator=0;_lastAutosave=_world.Time;_savedRevision=_world.SaveRevision;
        _view=new PixelWorld{World=_world,TranslationEnabled=_translation};AddChild(_view);
        _hub.Visible=false;_gameUi.Visible=true;_menu.Visible=true;SetTool("hand");FocusFrongs();RebuildInspector();
        await InitializeInferenceAsync();if(_modelReady)StartWorld();
    }
    private async Task InitializeInferenceAsync()
    {
        _modelReady=false;_enterButton.Disabled=true;_menuMode.Text="Checking this world's models…";
        try
        {
            if(_settings.Mode=="real"){var live=new LocalInferenceProvider(_profiles);await live.ValidateAsync(_lifetime.Token);_menuMode.Text="Preparing this world's local models…";await LocalModelSetup.EnsureLoadedAsync(_profiles,_lifetime.Token);_provider=live;}
            else _provider=new MockInferenceProvider();
            if(_exiting)return;
            _cognition=new(_provider,_settings.Mode=="real"?_profiles.Sum(p=>p.ConcurrencyLimit):_settings.MockConcurrency,_settings.PopulationCap,_profiles.Max(p=>p.RequestTimeoutSeconds)+5);
            _modelReady=true;_enterButton.Text="Return to world";
            _menuMode.Text=_settings.Mode=="real"?"Bionic connected · local models":"Mock development cognition";
            _status.Text=_entry!.Name+" · "+(_settings.Mode=="real"?"local models":"mock cognition");
        }
        catch(Exception error){_menuMode.Text="Bionic unavailable: "+error.Message;_enterButton.Text="Retry connection";if(_smoke)GetTree().Quit(1);}
        finally{_enterButton.Disabled=false;}
    }
    private async void StartWorld(){if(!_modelReady){await InitializeInferenceAsync();if(!_modelReady)return;}_started=true;_menu.Visible=false;_paused=false;}
    private async Task<bool> SaveCurrentAsync()
    {
        while(_saveBusy&&!_exiting)await ToSignal(GetTree().CreateTimer(.03),SceneTreeTimer.SignalName.Timeout);
        if(_entry==null||_exiting)return false;
        _saveBusy=true;var snapshot=WorldSnapshots.Capture(_world);var profiles=_profiles;var entry=_entry;long revision=_world.SaveRevision;
        try{_entry=await Task.Run(()=>_library.Save(entry.Id,entry.Name,snapshot,profiles));_savedRevision=revision;_status.Text="Saved "+_entry.Name+" · three previous saves retained";if(_menu.Visible)_menuMode.Text="Saved "+_entry.SavedUtc.ToLocalTime().ToString("HH:mm:ss")+" · "+_entry.Name;return true;}
        catch(Exception error){_status.Text="Save failed: "+error.Message;return false;}
        finally{_saveBusy=false;}
    }
    private async void SaveWorld()=>await SaveCurrentAsync();
    private async void ReturnToHub()
    {
        if(!await SaveCurrentAsync())return;
        _started=false;_modelReady=false;if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}
        _voices.StopAll();RemoveChild(_view);_view.QueueFree();_view=null!;_world=null!;_entry=null;
        _gameUi.Visible=false;_hub.Visible=true;await _hub.RefreshAsync();
    }
    private async void ImportLegacy()
    {
        try{var session=await Task.Run(()=>_library.ImportLegacy(ProjectSettings.GlobalizePath("user://saves/world.sqlite"),"Imported clearing",_profiles));await OpenSessionAsync(session);}
        catch(Exception error){_hub.SetMessage("Import failed: "+error.Message);}
    }
    private async Task ApplyProfilesAsync(ModelProfile[] profiles)
    {
        var validated=ModelConfigurationStore.NormalizeAndValidate(profiles);
        if(_settings.Mode=="real"){var next=new LocalInferenceProvider(validated);await next.ValidateAsync(_lifetime.Token);}
        if(_saveBusy)throw new InvalidOperationException("A save is still being written. Try again shortly.");
        if(_cognition!=null)await _cognition.DisposeAsync();_world.CancelCognition();_profiles=validated;
        _world.UpdateSpeciesLimits(validated.Single(p=>p.RegistryId=="ground-default").MaxFrongs,validated.Single(p=>p.RegistryId=="sun-default").MaxFrongs);_settings=_world.Settings;
        await InitializeInferenceAsync();if(!await SaveCurrentAsync())throw new IOException("The model settings could not be saved with this world.");
    }
    private void ToggleMenu(){if(_world==null)return;EndPickup();_dragging=_groundDrag=false;_menu.Visible=!_menu.Visible;CloseTools();}
    private void TogglePause(){if(_started&&!_menu.Visible)_paused=!_paused;}
    private void SetFood(bool value)=>SetTool(value?"food":"hand");
    private void SetTool(string tool)
    {
        EndPickup();_tool=tool;_food=tool=="food";_groundDrag=false;
        if(_view!=null){_view.FoodTool=_food;_view.BuildingPreviewKind=SimulationWorld.BuildingKinds.Contains(tool)?tool:null;}
        if(_status!=null)_status.Text=tool switch{"knife"=>"Knife · click a Frong to stab","trees"=>"Click trees to mark or unmark them for timber","food"=>"Offer "+_foodKind+" on open ground","item"=>"Place "+_foodKind+" for Frongs to discover","house" or "workshop" or "restaurant"=>"Place "+tool+" · unlimited observer supplies",_=>"Drag ground to pan · hold a Frong or stone to lift"};
    }
    private void FocusFrongs(){if(_world==null)return;var f=_world.Creatures.FirstOrDefault(f=>!f.IsDead)??_world.Creatures.FirstOrDefault();_camera.Position=PixelWorld.ToScreen(f==null?new(790,500):new(f.Position.X+55,f.Position.Y+25));}
    private void ExpandWorld(bool east)
    {
        var watch=System.Diagnostics.Stopwatch.StartNew();var chunk=_world.Expand(east);
        _status.Text=chunk==null?"All 64 chunks are in use":$"Added land {chunk.X},{chunk.Y} · simulation {watch.Elapsed.TotalMilliseconds:0.0} ms";
    }
    public override void _Process(double delta)
    {
        if(_world==null)return;
        _camera.Zoom=_camera.Zoom.Lerp(Vector2.One*_targetZoom,(float)(1-Math.Exp(-delta*12)));
        if(_started&&!_menu.Visible)
        {
            if(_pressCandidate is {} id&&Input.IsMouseButtonPressed(MouseButton.Left)&&_tool=="hand")
            {
                if(!_picking&&(Time.GetTicksMsec()/1000.0-_pressTime>.16||GetViewport().GetMousePosition().DistanceTo(_pressPoint)>5))_picking=_view.StartPickup(id);
                if(_picking)_view.MovePickup(PixelWorld.ToGround(GetGlobalMousePosition()+new Vector2(0,9)));
            }
            Vector2 direction=new((Input.IsPhysicalKeyPressed(Key.D)?1:0)-(Input.IsPhysicalKeyPressed(Key.A)?1:0),(Input.IsPhysicalKeyPressed(Key.S)?1:0)-(Input.IsPhysicalKeyPressed(Key.W)?1:0));_camera.Position+=direction.Normalized()*(float)delta*380/_targetZoom;
            if(!_paused&&_modelReady)
            {
                if(_selected is {} observed)_world.Observe(observed,(float)Math.Min(1,delta));
                while(_cognition.TryTake(out var result))if(result!=null)_world.Apply(result);
                _accumulator=Math.Min(_accumulator+delta*_speed,.8);
                while(_accumulator>=_settings.FixedStepSeconds)
                {
                    _world.Step(_settings.FixedStepSeconds);_accumulator-=_settings.FixedStepSeconds;_world.QueueDecisions(_cognition);
                    if(_smoke&&++_smokeTicks==70)
                    {
                        bool valid=_world.Creatures.All(f=>f.Revision>0)&&(_provider is not LocalInferenceProvider live||live.Completed>=_world.Creatures.Count&&live.Failed==0);
                        GD.Print("FRONGLET_SMOKE_"+(valid?"OK":"FAILED")+" mode="+_settings.Mode);GetTree().Quit(valid?0:1);
                    }
                }
                if(!_smoke&&!_saveBusy&&(_world.Time-_lastAutosave>=60||(_world.SaveRevision!=_savedRevision&&_world.Time-_lastRevisionSave>=8))){_lastAutosave=_world.Time;_lastRevisionSave=_world.Time;SaveWorld();}
            }
        }
        foreach(var f in _world.Creatures.Where(f=>!f.IsDead&&f.LastSpeech!=null&&f.SpeechUntil>_world.Time))
            if(!_heard.TryGetValue(f.Id,out double until)||until!=f.SpeechUntil){_heard[f.Id]=f.SpeechUntil;_voices.Say(f.Id,f.LastSpeech!,PixelWorld.ToScreen(new(f.Position.X,f.Position.Y)));}
        _view.InterpolationAlpha=Math.Clamp((float)(_accumulator/_settings.FixedStepSeconds),0,1);_view.Animate=_started&&!_paused&&!_menu.Visible;
        _uiTimer+=delta;if(_uiTimer>.25){UpdateInfo();_uiTimer=0;}
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(_world==null)return;
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            var code=key.PhysicalKeycode==Key.None?key.Keycode:key.PhysicalKeycode;
            if(code==Key.Escape){if(_tool!="hand")SetTool("hand");else ToggleMenu();}
            if(code==Key.F3){_showDiagnostics=!_showDiagnostics;_diagnostics.Visible=_showDiagnostics;}
            if(code==Key.Space)TogglePause();if(code==Key.F&&!_menu.Visible)SetFood(!_food);if(code==Key.Home)FocusFrongs();
        }
        if(!_started||_menu.Visible)return;
        if(e is InputEventMouseButton mouse)
        {
            if(mouse.ButtonIndex==MouseButton.Middle){_dragging=mouse.Pressed;_panPoint=mouse.Position;}if(!mouse.Pressed)return;
            if(mouse.ButtonIndex==MouseButton.WheelUp)_targetZoom=Math.Clamp(_targetZoom*1.14f,.45f,3.5f);if(mouse.ButtonIndex==MouseButton.WheelDown)_targetZoom=Math.Clamp(_targetZoom/1.14f,.45f,3.5f);
            if(mouse.ButtonIndex==MouseButton.Left)
            {
                var projected=GetViewport().GetCanvasTransform().AffineInverse()*mouse.Position;var p=PixelWorld.ToGround(projected);var ground=new System.Numerics.Vector2(p.X,p.Y);
                var hit=_view.Hit(projected);var f=_world.Creatures.Find(f=>f.Id==hit);_selected=f?.Id;_view.Selected=_selected;_selectedBuilding=null;_view.SelectedBuilding=null;
                if(_tool=="knife"&&f!=null)_world.Stab(f.Id);
                else if(_tool=="trees"){if(_view.HitTree(projected) is {} tree)_world.DesignateTree(tree);}
                else if(_food)_status.Text=_world.OfferFood(ground,_foodKind)?"Offered "+_foodKind:"No food in stock, or this plot is unavailable";
                else if(_tool=="item")_status.Text=_world.SpawnWorldItem(_foodKind,1,ground)!=null?"Placed "+_foodKind:"Choose open land";
                else if(SimulationWorld.BuildingKinds.Contains(_tool))_status.Text=_world.PlaceBuilding(_tool,ground)!=null?"Built "+_tool+". Click it with the hand to assign Frongs.":"Choose nine clear land plots and enough timber";
                else{_pressCandidate=hit;_pressPoint=_panPoint=mouse.Position;_pressTime=Time.GetTicksMsec()/1000.0;_selectedBuilding=_view.HitBuilding(projected);_view.SelectedBuilding=_selectedBuilding;_groundDrag=hit==null;}
                RebuildInspector();
            }
        }
        if(e is InputEventMouseMotion motion)
        {
            if(_pressCandidate is {} id&&(motion.ButtonMask&MouseButtonMask.Left)!=0&&_tool=="hand")
            {
                if(!_picking&&motion.Position.DistanceTo(_pressPoint)>5)_picking=_view.StartPickup(id);
                if(_picking)_view.MovePickup(PixelWorld.ToGround(GetViewport().GetCanvasTransform().AffineInverse()*motion.Position+new Vector2(0,9)));
            }
            if(_dragging||(_groundDrag&&(motion.ButtonMask&MouseButtonMask.Left)!=0)){_camera.Position-=(motion.Position-_panPoint)/_camera.Zoom;_panPoint=motion.Position;}
        }
    }
    public override void _Input(InputEvent e)
    {
        if(e is InputEventMouseButton{ButtonIndex:MouseButton.Middle,Pressed:false})_dragging=false;
        if(e is InputEventMouseButton{ButtonIndex:MouseButton.Left,Pressed:false} released){EndPickup(GetViewport().GetCanvasTransform().AffineInverse()*released.Position);_groundDrag=false;}
    }
    private void EndPickup(Vector2? projected=null){if(_picking&&_view!=null)_view.DropPickup(PixelWorld.ToGround((projected??GetGlobalMousePosition())+new Vector2(0,9)));_picking=false;_pressCandidate=null;}
    public override void _ExitTree(){_exiting=true;_lifetime.Cancel();if(_cognition!=null)_=_cognition.DisposeAsync();}
}
