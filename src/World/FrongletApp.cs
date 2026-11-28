using Godot;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Persistence;
using Fronglet.UI;
using Fronglet.Audio;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

public partial class FrongletApp : Node2D
{
    private SimulationWorld _world = null!;
    private CognitionScheduler _cognition = null!;
    private IInferenceProvider _provider = null!;
    private ModelProfile[] _profiles=[];
    private FrongVoicePlayer _voices=null!;
    private Button _translationButton=null!;
    private bool _translation;
    private Guid? _pressCandidate;
    private Vector2 _pressPoint;
    private double _pressTime;
    private bool _picking;
    private bool _modelReady;
    private Label _cognitionLabel = null!, _cognitionExplanation = null!, _menuMode = null!;
    private PixelWorld _view = null!;
    private Camera2D _camera = null!;
    private CanvasLayer _hud = null!;
    private Control _menu = null!, _inspector = null!;
    private Label _population = null!, _time = null!, _status = null!, _details = null!, _name = null!, _intent = null!, _diagnostics = null!;
    private ProgressBar _hunger = null!, _energy = null!;
    private Button _pauseButton = null!, _foodButton = null!, _enterButton = null!;
    private bool _started, _paused, _food, _dragging, _showDiagnostics;
    private float _targetZoom = 1.3f, _speed = 1;
    private double _accumulator, _uiTimer;
    private Guid? _selected;
    private WorldSettings _settings = null!;
    private readonly Color _cream = new("#eee4c9"), _muted = new("#9fb3a3"), _gold = new("#e2c486");
    private bool _smoke;
    private int _smokeTicks;
    private bool _saveBusy;
    private bool _exiting;
    private readonly CancellationTokenSource _lifetime = new();
    private double _lastAutosave;
    private string SavePath => ProjectSettings.GlobalizePath("user://saves/world.sqlite");
    public override void _Ready()
    {
        try { _settings = WorldSettings.Load(ProjectSettings.GlobalizePath("res://config/world.json")); }
        catch (Exception e) { GD.PushError(e.Message); GetTree().Quit(1); return; }
        bool mockSmoke = OS.GetCmdlineUserArgs().Contains("--smoke-test");
        bool interactionSmoke=OS.GetCmdlineUserArgs().Contains("--interaction-smoke");
        _smoke = mockSmoke || OS.GetCmdlineUserArgs().Contains("--live-smoke");
        if (mockSmoke || interactionSmoke) _settings = _settings with { Mode = "mock" };
        try{_profiles=ModelConfigurationStore.Read(ProjectSettings.GlobalizePath("res://config"));}
        catch(Exception e){GD.PushError(e.Message);GetTree().Quit(1);return;}
        _settings=_settings with {GroundPopulationCap=_profiles.First(p=>p.RegistryId=="ground-default").MaxFrongs,SunPopulationCap=_profiles.First(p=>p.RegistryId=="sun-default").MaxFrongs};
        _world = new(_settings);
        _view = new PixelWorld { World = _world }; AddChild(_view);
        _voices=new FrongVoicePlayer();AddChild(_voices);if(_smoke)_voices.Volume=0;
        _camera = new Camera2D { Position = PixelWorld.ToScreen(new(500,380)), Zoom = Vector2.One * _targetZoom, PositionSmoothingEnabled = true, PositionSmoothingSpeed = 8 }; AddChild(_camera);
        var listener=new AudioListener2D();_camera.AddChild(listener);listener.MakeCurrent();
        BuildHud(); BuildMenu();
        InitializeInference();
        if(interactionSmoke)StartInteractionChecks();
        GD.Print("FRONGLET_READY mode=" + _settings.Mode + " population=" + _world.Creatures.Count + " seed=" + _settings.Seed);
    }
    private async void InitializeInference()
    {
        _enterButton.Disabled = true; _enterButton.Text = "Checking Bionic…";
        try
        {
            if (_settings.Mode == "real")
            {
                var live = new LocalInferenceProvider(_profiles);
                await live.ValidateAsync(_lifetime.Token); if (_exiting) return; _provider = live;
            }
            else _provider = new MockInferenceProvider();
            _cognition = new(_provider, _settings.Mode == "real" ? _profiles.Sum(p=>p.ConcurrencyLimit) : _settings.MockConcurrency, _settings.PopulationCap, _profiles.Max(p=>p.RequestTimeoutSeconds)+5);
            _modelReady = true; _enterButton.Disabled = false; _enterButton.Text = "Enter the clearing";
            _cognitionLabel.Text = _settings.Mode == "real" ? "COGNITION  /  LIVE MODELS" : "COGNITION  /  MOCK";
            _cognitionExplanation.Text = _settings.Mode == "real" ? "Bionic local API · two shared models.\nEach Frong has its own context." : "Rule-based preview behavior.\nNo real model is connected.";
            _menuMode.Text = _settings.Mode == "real" ? "LOCAL API CONNECTED  ·  INDIVIDUAL LLM COGNITION" : "DEVELOPMENT MODE  ·  MOCK COGNITION";
            if (_smoke) StartWorld();
        }
        catch (Exception e)
        {
            if (_exiting) return;
            _modelReady = false; _enterButton.Disabled = false; _enterButton.Text = "Retry Bionic connection";
            _menuMode.Text = "LOCAL API UNAVAILABLE  ·  CHECK MODEL SETTINGS";
            _status.Text = "Bionic unavailable: " + e.Message; GD.PushWarning(_status.Text);
            if (_smoke) GetTree().Quit(1);
        }
    }
    private static StyleBoxFlat Box(string color, int radius = 2, string border = "#7c8b60")
    {
        var style = new StyleBoxFlat { BgColor = new(color), BorderColor = new(border), BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius, CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14 };
        return style;
    }
    private Label Text(string value, int size = 16, Color? color = null)
    {
        var label = new Label { Text = value, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", color ?? _cream); return label;
    }
    private Button Button(string caption, Action action, bool accent = false)
    {
        var b = new Button { Text = caption, CustomMinimumSize = new(0, 42), MouseDefaultCursorShape = Control.CursorShape.PointingHand, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 15);
        b.AddThemeColorOverride("font_color", accent ? new Color("#243f34") : _cream);
        b.AddThemeColorOverride("font_hover_color", _cream);
        b.AddThemeStyleboxOverride("normal", Box(accent ? "#d6bd83" : "#293f34", 8));
        b.AddThemeStyleboxOverride("hover", Box("#486550", 8, "#a7b386"));
        b.AddThemeStyleboxOverride("pressed", Box("#567158", 8));
        b.Pressed += action; return b;
    }
    private static void Space(VBoxContainer box, float height = 8) => box.AddChild(new Control { CustomMinimumSize = new(0, height), MouseFilter = Control.MouseFilterEnum.Ignore });
    private void BuildHud()
    {
        _hud = new CanvasLayer(); AddChild(_hud);
        var top = new PanelContainer { Position = new(24, 20), Size = new(1392, 76), MouseFilter = Control.MouseFilterEnum.Stop };
        top.AddThemeStyleboxOverride("panel", Box("#1d342b")); _hud.AddChild(top);
        var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 24); top.AddChild(row);
        row.AddChild(Text("fronglet", 30));
        row.AddChild(Text("/", 24, new Color("#526e59")));
        var worldName = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        worldName.AddChild(Text("THE FIRST CLEARING", 13, _gold)); worldName.AddChild(Text("Genesis  ·  Seed " + _settings.Seed, 13, _muted)); row.AddChild(worldName);
        _population = Text("2 frongs", 15); row.AddChild(_population);
        _time = Text("Day 1  ·  08:00", 15); row.AddChild(_time);
        row.AddChild(Button("Menu", ToggleMenu));

        var inspectorPanel = new PanelContainer { Position = new(1104, 120), Size = new(312, 510) };
        inspectorPanel.AddThemeStyleboxOverride("panel", Box("#1d342bf5")); _hud.AddChild(inspectorPanel); _inspector = inspectorPanel;
        var info = new VBoxContainer(); info.AddThemeConstantOverride("separation", 8); inspectorPanel.AddChild(info);
        info.AddChild(Text("A LIFE IN THE CLEARING", 12, _gold)); Space(info);
        _name = Text("Meet your Frongs", 24); info.AddChild(_name);
        _details = Text("Ground & Sun\nTwo small lives. A world ahead.", 14, _muted); info.AddChild(_details);
        Space(info, 14); info.AddChild(Text("HUNGER", 11, _muted)); _hunger = Bar(info, "#cd9c6d");
        info.AddChild(Text("ENERGY", 11, _muted)); _energy = Bar(info, "#9ab77b"); Space(info);
        _intent = Text("Click a Frong to see what it is doing.\n\nScroll to look closer.\nWASD or middle-drag to explore.", 15); _intent.AutowrapMode = TextServer.AutowrapMode.WordSmart; _intent.CustomMinimumSize = new(260, 120); info.AddChild(_intent);
        _cognitionLabel = Text("COGNITION  /  CONNECTING", 12, _gold); info.AddChild(_cognitionLabel);
        _cognitionExplanation = Text("Checking the local API…", 13, _muted); info.AddChild(_cognitionExplanation);
        Space(info); info.AddChild(Button("Find the Frongs", FocusFrongs));

        var bottom = new PanelContainer { Position = new(24, 798), Size = new(1392, 78) };
        bottom.AddThemeStyleboxOverride("panel", Box("#1d342b")); _hud.AddChild(bottom);
        var tools = new HBoxContainer(); tools.AddThemeConstantOverride("separation", 10); bottom.AddChild(tools);
        _pauseButton = Button("Ⅱ  Pause", TogglePause); tools.AddChild(_pauseButton);
        tools.AddChild(Button("1× / 2× / 4×", () => { _speed = _speed == 4 ? 1 : _speed * 2; _status.Text = $"Simulation speed  {_speed}×"; }));
        _foodButton = Button("+  Place food", () => SetFood(!_food)); tools.AddChild(_foodButton);
        tools.AddChild(Button("⌖  Recenter", FocusFrongs));
        _status = Text("Click to inspect · hold and drag a Frong or stone to pick it up.", 14, _muted);_status.ClipText=true; _status.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; tools.AddChild(_status);
        _translationButton=Button("Translate: off",ToggleTranslation);tools.AddChild(_translationButton);
        var worldTools = new HBoxContainer { Position = new(24,112) }; worldTools.AddThemeConstantOverride("separation",8); _hud.AddChild(worldTools);
        worldTools.AddChild(Button("+ East land", () => ExpandWorld(true))); worldTools.AddChild(Button("+ South land", () => ExpandWorld(false)));
        worldTools.AddChild(Button("Save", SaveWorld)); worldTools.AddChild(Button("Load", LoadWorld));
        worldTools.AddChild(Button("Plots",()=>_view.ShowGrid=!_view.ShowGrid));
        _diagnostics = Text("", 13, _cream); _diagnostics.Position = new(30, 170); _diagnostics.Visible = false; _hud.AddChild(_diagnostics);
    }
    private ProgressBar Bar(VBoxContainer box, string color)
    {
        var bar = new ProgressBar { CustomMinimumSize = new(0, 9), ShowPercentage = false, Value = 0 };
        bar.AddThemeStyleboxOverride("background", Box("#344b3d", 4)); bar.AddThemeStyleboxOverride("fill", Box(color, 4, color)); box.AddChild(bar); return bar;
    }
    private void BuildMenu()
    {
        var backdrop = new ColorRect { Color = new(0.035f, .08f, .06f, .84f) }; backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect); _hud.AddChild(backdrop); _menu = backdrop;
        var panel = new PanelContainer { Position = new(450, 90), Size = new(540, 710) }; panel.AddThemeStyleboxOverride("panel", Box("#1b3329", 12, "#688060")); backdrop.AddChild(panel);
        var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", 12); panel.AddChild(v);
        v.AddChild(Text("A LITTLE WORLD, WITH LIVES OF ITS OWN", 12, _gold)); Space(v, 10);
        v.AddChild(Text("fronglet", 56));
        v.AddChild(Text("Every small life begins somewhere.", 20, _cream));
        v.AddChild(Text("A growing island, plot by plot.\nSmall lives with minds of their own.", 16, _muted)); Space(v, 8);
        _enterButton = Button("Enter Genesis", StartWorld, true); v.AddChild(_enterButton);
        v.AddChild(Button("Model configuration", ShowModels));
        v.AddChild(Button("World settings", ShowWorldSettings));
        v.AddChild(Button("Creature voices",ShowAudioSettings));
        v.AddChild(Button("50-Frong GPU communication test",ShowBenchmark));
        v.AddChild(Button("Exit", () => GetTree().Quit()));
        Space(v); _menuMode = Text("CHECKING LOCAL COGNITION SERVER…", 12, _gold); v.AddChild(_menuMode);
        v.AddChild(Text("Early development · an autonomous world in the making.", 13, _muted));
    }
    private void ShowModels()
    {
        var window=new ModelSettingsWindow();AddChild(window);window.Initialize(_profiles,ApplyProfilesAsync,_lifetime.Token);window.PopupCentered(new(900,690));
    }
    private async Task ApplyProfilesAsync(ModelProfile[] profiles)
    {
        var validated=ModelConfigurationStore.NormalizeAndValidate(profiles);
        var next=new LocalInferenceProvider(validated);
        if(_settings.Mode=="real")await next.ValidateAsync(_lifetime.Token);
        ModelConfigurationStore.Save(ProjectSettings.GlobalizePath("res://config"),validated);
        if(_cognition!=null)await _cognition.DisposeAsync();
        _world.CancelCognition();_profiles=validated;_world.UpdateSpeciesLimits(validated.First(p=>p.RegistryId=="ground-default").MaxFrongs,validated.First(p=>p.RegistryId=="sun-default").MaxFrongs);
        _settings=_world.Settings;_modelReady=false;InitializeInference();
        _status.Text="Model settings saved. Existing Frongs retained; type caps apply to new spawns.";
    }
    private void ShowBenchmark()
    {
        var window=new BenchmarkWindow();AddChild(window);window.Initialize(_profiles,ProjectSettings.GlobalizePath("user://benchmarks"),_lifetime.Token);window.PopupCentered(new(940,720));
    }
    private void ToggleTranslation()
    {
        _translation=!_translation;_view.TranslationEnabled=_translation;_translationButton.Text=_translation?"Translate: on":"Translate: off";UpdateInfo();
    }
    private void ShowAudioSettings()
    {
        var dialog=new AcceptDialog{Title="Creature voices · procedural meow synthesizer"};AddChild(dialog);
        var box=new VBoxContainer{Position=new(20,20),Size=new(520,230)};box.AddThemeConstantOverride("separation",12);dialog.AddChild(box);
        var note=Text("Sentences become meows and chirps, not spoken words.\nEach Frong has a stable voice. Use Translate to read speech.",15);box.AddChild(note);
        box.AddChild(Text("Creature voice volume",14));var volume=new HSlider{MinValue=0,MaxValue=1,Step=.05,Value=_voices.Volume,CustomMinimumSize=new(460,24)};volume.ValueChanged+=value=>_voices.Volume=(float)value;box.AddChild(volume);
        box.AddChild(Button("Preview a meow",()=>_voices.TestVoice(_camera.Position)));
        dialog.PopupCentered(new(570,350));dialog.Confirmed+=()=>dialog.QueueFree();
    }
    private void ShowWorldSettings()
    {
        var window=new WorldSettingsWindow();AddChild(window);window.Initialize(WorldSettings.Load(ProjectSettings.GlobalizePath("res://config/world.json")),ProjectSettings.GlobalizePath("res://config/world.json"),()=>_status.Text="New-world settings saved for the next launch. Current save unchanged.");window.PopupCentered(new(670,650));
    }
    private void StartWorld() { if (!_modelReady) { InitializeInference(); return; } _started = true; _enterButton.Text = "Continue this world"; _menu.Visible = false; _paused = false; _pauseButton.Text = "Ⅱ  Pause"; FocusFrongs(); }
    private void ToggleMenu() { if(_picking)EndPickup();_menu.Visible = !_menu.Visible; if (_menu.Visible) _dragging = false; }
    private void TogglePause() { if (!_started || _menu.Visible) return; _paused = !_paused; _pauseButton.Text = _paused ? "▶  Resume" : "Ⅱ  Pause"; }
    private void SetFood(bool value) { _food = value; _view.FoodTool = value; _foodButton.Text = value ? "✓  Food tool active" : "+  Place food"; _status.Text = value ? "Click open ground to offer food. F or Esc to finish." : "Click a Frong to get acquainted."; }
    private void FocusFrongs() { var f = _world.Creatures.FirstOrDefault(); _camera.Position = PixelWorld.ToScreen(f == null ? new(790,500) : new(f.Position.X+70,f.Position.Y+30)); _targetZoom = 1.45f; }
    private void ExpandWorld(bool east)
    {
        if (!_started || _menu.Visible) return;
        var chunk = _world.Expand(east);
        if (chunk == null) { _status.Text = "This preview supports up to 64 active chunks."; return; }
        _camera.Position = PixelWorld.ToScreen(new((chunk.X+.5f)*SimulationWorld.ChunkWidth,(chunk.Y+.5f)*SimulationWorld.ChunkHeight));
        _status.Text = $"Generated chunk {chunk.X},{chunk.Y}. Existing land is preserved. Save to keep expansion.";
    }
    private async void SaveWorld()
    {
        if (_saveBusy || !_started) return; _saveBusy = true;
        var snapshot = WorldSnapshots.Capture(_world); string path = SavePath;
        try { await Task.Run(() => SqliteWorldStore.Save(path,snapshot)); if (_exiting) return; _status.Text = $"World saved · {snapshot.Chunks.Count} chunks · {snapshot.Creatures.Count} Frongs"; }
        catch (Exception e) { _status.Text = "Save failed: " + e.Message; GD.PushWarning(_status.Text); }
        finally { _saveBusy = false; }
    }
    private async void LoadWorld()
    {
        if (_saveBusy || !_modelReady) return; _saveBusy = true; string path = SavePath;
        try
        {
            var loaded=await Task.Run(()=>SqliteWorldStore.Load(path));
            var restored = await Task.Run(() => WorldSnapshots.Restore(loaded));
            if (_exiting) return;
            if (restored.Settings.Mode != _settings.Mode) throw new InvalidDataException("Save uses a different cognition mode. Match config/world.json before loading.");
            restored.UpdateSpeciesLimits(_profiles.First(p=>p.RegistryId=="ground-default").MaxFrongs,_profiles.First(p=>p.RegistryId=="sun-default").MaxFrongs);
            _voices.StopAll();_world = restored; _settings = restored.Settings; _view.World = _world; _view.Selected = _selected = null; _accumulator = 0; _lastAutosave = _world.Time;
            StartWorld(); _status.Text = loaded.Version==1?"Imported old save into square plots; identities and memories retained.":$"Loaded world · {_world.Chunks.Count} chunks · {_world.Creatures.Count} Frongs";
        }
        catch (Exception e) { _status.Text = "Load failed: " + e.Message; GD.PushWarning(_status.Text); }
        finally { _saveBusy = false; }
    }
    public override void _Process(double delta)
    {
        if (_world == null) return;
        _camera.Zoom = _camera.Zoom.Lerp(Vector2.One * _targetZoom, (float)(1 - Math.Exp(-delta * 12)));
        if (_started && !_menu.Visible)
        {
            if(_pressCandidate is {} candidate && Input.IsMouseButtonPressed(MouseButton.Left))
            {
                if(!_picking && (Time.GetTicksMsec()/1000.0-_pressTime>.16 || GetViewport().GetMousePosition().DistanceTo(_pressPoint)>5))_picking=_view.StartPickup(candidate);
                if(_picking)_view.MovePickup(PixelWorld.ToGround(GetGlobalMousePosition()+new Vector2(0,9)));
            }
            Vector2 movement = new((Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1 : 0), (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1 : 0));
            _camera.Position += movement.Normalized() * (float)delta * 380 / _targetZoom; ClampCamera();
            if (!_paused)
            {
                while (_cognition.TryTake(out var result))
                {
                    if(result==null || !_world.Apply(result) || result.Decision.Action!="speak")continue;
                    var speaking=_world.Creatures.Find(f=>f.Id==result.Context.CreatureId);
                    if(speaking!=null)_voices.Say(speaking.Id,speaking.LastSpeech,PixelWorld.ToScreen(new(speaking.Position.X,speaking.Position.Y)));
                }
                _accumulator = Math.Min(_accumulator + delta * _speed, .8);
                while (_accumulator >= _settings.FixedStepSeconds)
                {
                    _world.Step(_settings.FixedStepSeconds); _accumulator -= _settings.FixedStepSeconds;
                    _world.QueueDecisions(_cognition);
                    if (_smoke && ++_smokeTicks == 35)
                    {
                        bool valid = _world.Creatures.All(f => f.Revision > 0) && (_provider is not LocalInferenceProvider live || (live.Completed >= _world.Creatures.Count && live.Failed == 0));
                        GD.Print($"FRONGLET_SMOKE_{(valid ? "OK" : "FAILED")} mode={_settings.Mode} ticks={_smokeTicks} creatures={_world.Creatures.Count} accepted={_world.Creatures.Count(f => f.Revision > 0)}");
                        GetTree().Quit(valid ? 0 : 1);
                    }
                }
                if (!_smoke && _world.Time - _lastAutosave >= 60) { _lastAutosave = _world.Time; SaveWorld(); }
            }
        }
        _view.InterpolationAlpha=Math.Clamp((float)(_accumulator/_settings.FixedStepSeconds),0,1);_view.Animate=_started && !_paused && !_menu.Visible;
        _uiTimer += delta;
        if (_uiTimer > .2) { UpdateInfo(); _uiTimer = 0; }
    }
    private void ClampCamera()
    {
        var ground = PixelWorld.ToGround(_camera.Position).Clamp(new Vector2(0,0),new Vector2(_world.MapWidth,_world.MapHeight));
        _camera.Position = PixelWorld.ToScreen(ground);
    }
    private void UpdateInfo()
    {
        _population.Text = $"{_world.Creatures.Count} frongs  /  {_settings.PopulationCap}";
        int minutes = 480 + (int)(_world.Time / 2);
        _time.Text = $"Day {1 + minutes / 1440}  ·  {minutes / 60 % 24:00}:{minutes % 60:00}";
        var f = _world.Creatures.Find(f => f.Id == _selected);
        if (f != null)
        {
            _name.Text = f.Name; _details.Text = $"{(f.Species == "ground" ? "Ground" : "Sun")} Frong  ·  {f.Action}\nHealth {f.Health:0}  ·  {f.ModelProfile}";
            _hunger.Value = f.Hunger; _energy.Value = f.Energy;
            _intent.Text = (f.Held?"Being carried.":f.LastIntent) + $"\n\nHunger {f.Hunger:0}/100  ·  Energy {f.Energy:0}/100\n" + (f.Memories.LastOrDefault() is { } memory ? _translation?memory.Text:"A conversation remembered.\nTurn on Translate to read it." : f.PendingRequest != null ? "Considering a decision…" : "Following its current action.");
        }
        _diagnostics.Text = $"DIAGNOSTICS · measured runtime\nFPS {Engine.GetFramesPerSecond()} · fixed step {1 / _settings.FixedStepSeconds:0} Hz\nSimulation {_world.Time:0.0}s · speed {_speed}×\n{_settings.Mode} active {_cognition?.Active ?? 0} · queued {_cognition?.Pending ?? 0}\nPlots {_world.Terrain.Plots.Count} · chunks {_world.Chunks.Count}\nVoices {_voices.ActiveVoices} · pending {_voices.PendingVoices}\nRejected actions {_world.RejectedActions}" + (_provider is LocalInferenceProvider live ? $"\nLLM completed {live.Completed} · failed {live.Failed}\nOutput tokens {live.OutputTokens} · last {live.LastLatencyMs:0}ms" : "\nMock decisions · LLM requests 0");
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
            if (code == Key.Escape) { if (_food) SetFood(false); else ToggleMenu(); }
            if (code == Key.F3) { _showDiagnostics = !_showDiagnostics; _diagnostics.Visible = _showDiagnostics; }
            if (code == Key.Space) TogglePause();
            if (code == Key.F && _started && !_menu.Visible) SetFood(!_food);
            if (code == Key.Home) FocusFrongs();
        }
        if (!_started || _menu.Visible) return;
        if (e is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Middle) _dragging = mouse.Pressed;
            if (!mouse.Pressed) return;
            if (mouse.ButtonIndex == MouseButton.WheelUp) _targetZoom = Math.Clamp(_targetZoom * 1.14f, .65f, 3.5f);
            if (mouse.ButtonIndex == MouseButton.WheelDown) _targetZoom = Math.Clamp(_targetZoom / 1.14f, .65f, 3.5f);
            if (mouse.ButtonIndex == MouseButton.Left)
            {
                var projected=GetViewport().GetCanvasTransform().AffineInverse()*mouse.Position;
                var p = PixelWorld.ToGround(projected);
                if (_food) _status.Text = _world.PlaceFood(new(p.X, p.Y)) ? "Food offered. A hungry Frong may discover it." : "Choose open ground. Water and full food limits cannot accept food.";
                else
                {
                    _pressCandidate=_view.Hit(projected);_pressPoint=mouse.Position;_pressTime=Time.GetTicksMsec()/1000.0;
                    var nearest=_world.Creatures.Find(f=>f.Id==_pressCandidate);
                    if(nearest!=null){_selected=nearest.Id;_view.Selected=_selected;UpdateInfo();GD.Print("FRONGLET_SELECTED "+nearest.Name);}
                    else if(_pressCandidate!=null)_status.Text="Hold and drag to lift this stone. Drop onto a land plot.";
                }
            }
        }
        if(e is InputEventMouseMotion carrying && _pressCandidate is {} candidate && (carrying.ButtonMask&MouseButtonMask.Left)!=0)
        {
            if(!_picking && carrying.Position.DistanceTo(_pressPoint)>5)_picking=_view.StartPickup(candidate);
            if(_picking)_view.MovePickup(PixelWorld.ToGround(GetViewport().GetCanvasTransform().AffineInverse()*carrying.Position+new Vector2(0,9)));
        }
        if (e is InputEventMouseMotion motion && _dragging) { _camera.Position -= motion.Relative / _camera.Zoom; ClampCamera(); }
    }
    public override void _Input(InputEvent e)
    {
        // Release drag even if the mouse is now over a UI panel.
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false }) _dragging = false;
        if(e is InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:false} released)EndPickup(GetViewport().GetCanvasTransform().AffineInverse()*released.Position);
    }
    private void EndPickup(Vector2? projected=null)
    {
        if(_picking)_view.DropPickup(PixelWorld.ToGround((projected??GetGlobalMousePosition())+new Vector2(0,9)));
        _picking=false;_pressCandidate=null;
    }
    public override void _ExitTree() { _exiting = true; _lifetime.Cancel(); if (_cognition != null) _ = _cognition.DisposeAsync(); }
}
