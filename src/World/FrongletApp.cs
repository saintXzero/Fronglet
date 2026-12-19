using Godot;
using Fronglet.Inference;
using Fronglet.Inference.Backends;
using Fronglet.Simulation;
using Fronglet.Persistence;
using Fronglet.PropWorld;
using Fronglet.UI;
using Fronglet.Audio;
using Fronglet.Navigation;
namespace Fronglet.World;

public partial class FrongletApp : Node2D
{
    private SimulationWorld _world=null!;
    private V004Selection _backendSelection=null!;
    private LlamaCppFleet? _directLlamaFleet;
    private DirectBackendSetupStore? _machineBackendSetups;
    private DirectBackendSetupWindow? _machineBackendWindow;
    private bool _allowMachineBackendSelection,_worldBackendDirect;
    private bool _practicalPlansOptIn,_autonomousWorkOptIn,_witnessDialogueOptIn;
    private DirectBackendSetupStore MachineBackendSetups=>_machineBackendSetups??=new(ProjectSettings.GlobalizePath("user://direct-backend"));
    private bool _dailyLifeOptIn,_nextLightingOptIn;

    private V004BackendRoute SelectedBackendRoute()=>_backendSelection.Route(_allowMachineBackendSelection?MachineBackendSetups:null);
    private DirectRuntimeSetup SelectedDirectMapping(ModelProfile[] selected)=>_backendSelection.ResolveDirect(selected,_allowMachineBackendSelection?MachineBackendSetups:null);
    // Source development retains its existing config override behavior. The exported app always
    // reads packaged public defaults beside its executable; explicit user edits go elsewhere.
    private static bool SourceLaunch=>OS.HasFeature("editor");
    private static string ShippedConfig=>SourceLaunch?ProjectSettings.GlobalizePath("res://config"):
        Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())??throw new InvalidDataException("Missing game installation folder."),"config");
    private string EditableDefaultsDirectory=>_p6FixtureRoot!=null?Path.Combine(_p6FixtureRoot,"config"):
        SourceLaunch?ShippedConfig:ProjectSettings.GlobalizePath("user://model-defaults");
    private ModelProfile[] ReadDefaultProfiles()
    {
        if(SourceLaunch||File.Exists(Path.Combine(EditableDefaultsDirectory,"model-settings.json")))
            return ModelConfigurationStore.Read(EditableDefaultsDirectory);
        // No machine override from an installer. A missing shipped file fails even if the package
        // was launched with a working directory containing someone else's source project.
        return ModelConfigurationStore.NormalizeAndValidate(LocalInferenceProvider.LoadProfiles(Path.Combine(ShippedConfig,"Models")));
    }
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
    private bool _picking,_modelReady,_started,_paused,_food,_dragging,_groundDrag,_translation,_showDiagnostics,_smoke,_saveBusy,_exiting,_closing;
    private float _targetZoom=1.45f,_speed=1;
    private int _smokeTicks;
    private string _tool="hand",_foodKind="apple";
    private long _savedRevision;
    private readonly CancellationTokenSource _lifetime=new();
    private string? _p6FixtureRoot;
    private bool _hd2dPreviewRequested,_hd2dLaunchOptIn,_hd2dProofStepping;
    private string BenchmarkDirectory=>_p6FixtureRoot!=null?Path.Combine(_p6FixtureRoot,"reports"):ProjectSettings.GlobalizePath("user://benchmarks");
    private readonly Dictionary<Guid,double> _heard=[];
    private readonly Dictionary<Guid,int> _heardScreams=[];
    public override async void _Ready()
    {
        try
        {
            GetTree().AutoAcceptQuit=false;
            DisplayServer.WindowSetTitle("Fronglet v"+ProjectSettings.GetSetting("application/config/version","0.01").AsString());
            var args=OS.GetCmdlineUserArgs();
            bool directSetupUi=args.Contains("--direct-setup-ui-smoke");
            // This proof can capture the setup screen; never read personalized profile names,
            // model prompts or saved user preferences for it, even on a developer installation.
            _settings=directSetupUi?new WorldSettings{Mode="real",InitialPopulation=2,PopulationCap=2}:WorldSettings.Load(Path.Combine(ShippedConfig,"world.json"));
            _profiles=directSetupUi?ModelConfigurationStore.NormalizeAndValidate([
                new(){RegistryId="ground-default",DisplayName="Synthetic Ground",ApiModelId="fixture-ground",EnableThinking=false},
                new(){RegistryId="sun-default",DisplayName="Synthetic Sun",ApiModelId="fixture-sun",EnableThinking=true,ReasoningTokenBudget=256}
            ]):ReadDefaultProfiles();
            _defaults=_settings;_defaultProfiles=_profiles;string preferencesPath=ProjectSettings.GlobalizePath("user://new-world-preferences.json");if(!directSetupUi&&File.Exists(preferencesPath)){try{_defaults=WorldSettings.Load(preferencesPath);}catch(Exception e){GD.PushWarning("New world preferences ignored: "+e.Message);}}
            _backendSelection=V004Selection.ParseCli(args);
            _dailyLifeOptIn=args.Contains("--daily-life-next");
            _practicalPlansOptIn=args.Contains("--practical-plans-next");
            _witnessDialogueOptIn=args.Contains("--witness-dialogue-next");
            _autonomousWorkOptIn=args.Contains("--autonomous-work-next");
            _nextLightingOptIn=args.Contains("--hd2d-light-next");
            bool nextEndurance=args.Any(a=>a.StartsWith("--next-endurance=",StringComparison.Ordinal));
            if(directSetupUi)
            {
                _p6FixtureRoot=ProjectSettings.GlobalizePath((SourceLaunch?"res://work/":"user://validation/")+"direct-setup-"+Guid.NewGuid().ToString("N"));
                _machineBackendSetups=new(Path.Combine(_p6FixtureRoot,"direct-backend"));
                _setupStore=new(Path.Combine(_p6FixtureRoot,"setups"));
            }
            if(nextEndurance) ConfigureNextEnduranceFixture(args);
            _hd2dPreviewRequested=_hd2dLaunchOptIn=args.Contains("--hd2d-world-preview");bool worldProof=args.Any(a=>a.StartsWith("--hd2d-world-proof=",StringComparison.Ordinal));bool interaction=args.Contains("--interaction-smoke");bool capture=args.Any(a=>a.StartsWith("--capture-"));
            bool backendReview=args.Contains("--backend-review-smoke");
            bool p6World=args.Contains("--p6-menu-smoke")||args.Contains("--capture-p6")||args.Contains("--graphics-memory-check"),p6Hub=args.Contains("--landscape-ui-proof")||args.Contains("--p6-hub-exit-smoke")||args.Contains("--creation-hub-preview-check")||args.Contains("--creation-live-preview-check")||args.Contains("--creation-close-preview-check")||args.Contains("--pixel-gui-route");
            _smoke=args.Contains("--smoke-test")||args.Contains("--live-smoke");bool bootLive=args.Contains("--boot-live-check")||args.Contains("--boot-recovery-check");bool fixture=nextEndurance||worldProof||_smoke||interaction||capture||args.Contains("--exit-smoke")||bootLive||backendReview||p6World||p6Hub;
            _allowMachineBackendSelection=directSetupUi||!fixture&&!args.Contains("--p4-hub-smoke")&&!args.Contains("--hub-smoke");
            if(args.Contains("--smoke-test")||interaction||capture||args.Contains("--exit-smoke"))_settings=_settings with{Mode="mock",StartWithEgg=false};
            if(worldProof)
            {
                _settings=new WorldSettings{Seed=4317,Mode="mock",StartWithEgg=false,InitialPopulation=2,PopulationCap=2,
                    ReducedMotion=true,AutosaveEnabled=false,StartingHunger=15,StartingEnergy=90,DayLengthSeconds=360,VoiceVolume=0};
                _profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="preview-mock-ground",DisplayName="Preview Mock Ground"},new(){RegistryId="sun-default",ApiModelId="preview-mock-sun",DisplayName="Preview Mock Sun"}]);
                _defaults=_settings;_defaultProfiles=_profiles;
                _setupStore=new(ProjectSettings.GlobalizePath("res://work/hd2d-proof-setups-"+Guid.NewGuid().ToString("N")));
            }
            if(args.Contains("--capture-hall-planning"))
            {
                _settings=new WorldSettings{Mode="mock",InitialPopulation=3,PopulationCap=40,Seed=4317,DayLengthSeconds=3600,AutosaveEnabled=false};
                _profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="hall-mock-ground",DisplayName="Hall mock Ground"},new(){RegistryId="sun-default",ApiModelId="hall-mock-sun",DisplayName="Hall mock Sun"}]);
                _defaults=_settings;_defaultProfiles=_profiles;
                _p6FixtureRoot=ProjectSettings.GlobalizePath("res://work/hall-planning-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_p6FixtureRoot);_setupStore=new(Path.Combine(_p6FixtureRoot,"setups"));
            }
            if(args.Contains("--capture-p5"))_settings=_settings with{Mode="mock",StartWithEgg=false,InitialPopulation=4,PopulationCap=4,GroundPopulationCap=4,SunPopulationCap=4,InitialChunkColumns=3,InitialChunkRows=3,Seed=4317,DayLengthSeconds=3600,AutosaveEnabled=false};
            if(backendReview)
            {
                string? config=args.FirstOrDefault(a=>a.StartsWith("--backend-review-config=",StringComparison.Ordinal))?[24..];
                if(config!=null)_profiles=ModelConfigurationStore.Read(config);
                _settings=_settings with{Mode=config==null?"mock":"real",StartWithEgg=false,InitialPopulation=2,PopulationCap=2};
            }
            if(p6World||p6Hub)
            {
                _p6FixtureRoot=ProjectSettings.GlobalizePath("res://work/p6-interface-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_p6FixtureRoot);
                _settings=new WorldSettings{Mode="mock",StartWithEgg=false,InitialPopulation=2,PopulationCap=40,AutosaveEnabled=false,StartingHunger=11.37f,StartingEnergy=91.23f,StartingHealth=99.13f,SimulationSpeed=1.37f,ZoomSensitivity=1.13f,ObservationSensitivity=.87f,VoiceVolume=.437f,PersonalityDefaults=PersonalityDefaults.Standard with{Curiosity=.823f},Minds=new(){MeditationInterval=151.37f}};
                _profiles=ModelConfigurationStore.NormalizeAndValidate([new(){RegistryId="ground-default",ApiModelId="p6-mock-ground",DisplayName="P6 mock Ground",MaxFrongs=40},new(){RegistryId="sun-default",ApiModelId="p6-mock-sun",DisplayName="P6 mock Sun",MaxFrongs=40}]);
                if(args.Contains("--creation-live-preview-check")){string previewConfig=args.FirstOrDefault(a=>a.StartsWith("--creation-preview-config="))?[26..]??ShippedConfig;_profiles=ModelConfigurationStore.Read(previewConfig);_settings=_settings with{Mode="real"};}
                _defaults=_settings;_defaultProfiles=_profiles;_setupStore=new(Path.Combine(_p6FixtureRoot,"setups"));GD.Print("FRONGLET_P6_FIXTURE_ROOT "+_p6FixtureRoot);
            }
            if(args.Contains("--p4-hub-smoke"))_setupStore=new(ProjectSettings.GlobalizePath("res://work/p4-hub-"+Guid.NewGuid().ToString("N")));
            _library=new(_p6FixtureRoot!=null?Path.Combine(_p6FixtureRoot,"worlds"):ProjectSettings.GlobalizePath((fixture||args.Contains("--p4-hub-smoke"))?"res://work/engine-worlds-"+Guid.NewGuid().ToString("N"):"user://worlds"),
                FrozenVisualCheckpoints.Open(relative=>Godot.FileAccess.GetFileAsString("res://"+relative),args.Contains("--next-visual-saves")));
            _voices=new();AddChild(_voices);if(fixture)_voices.Volume=0;
            _camera=new Camera2D{Zoom=Vector2.One*_targetZoom,PositionSmoothingEnabled=true,PositionSmoothingSpeed=8};AddChild(_camera);
            var listener=new AudioListener2D();_camera.AddChild(listener);listener.MakeCurrent();
            _hud=new();AddChild(_hud);BuildGameUi();_hub=new();_hud.AddChild(_hub);
            _hub.Initialize(_library,_settings,_profiles,CreateWorldAsync,LoadWorldAsync,ShowBackups,ImportLegacy,_lifetime.Token);
            _hub.CreatePreviewSession=CreateSelectedPreviewSession;
            _hub.UpdateDefaults(_defaults,_defaultProfiles);_hub.OpenSettings=ShowHubSettings;_hub.OpenModels=ShowNamedSetups;_hub.OpenCapacityLab=ShowCapacityLab;_hub.ExitRequested=RequestExit;_hub.SetupStore=SetupStore;
            await _hub.RefreshAsync();
            if(_allowMachineBackendSelection&&!_backendSelection.HasCliOverride&&!directSetupUi)
            {
                try{if(SelectedBackendRoute()==V004BackendRoute.DirectSetupRequired)
                    _hub.SetMessage("First real-model world? Open Settings › Models › Direct backend setup. You can also keep Bionic there.");}
                catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException)
                {_hub.SetMessage("This computer's backend choice could not be read. Open Settings › Models › Direct backend setup to review it.");}
            }
            if(directSetupUi){await RunDirectBackendSetupUiSmokeAsync();return;}
            if(nextEndurance){await RunNextEnduranceAsync(args);return;}
            if(worldProof){await RunWorldPreviewProofAsync(args);return;}
            if(capture)await CaptureVisualAsync("hub");
            if(args.Contains("--creation-hub-preview-check")||args.Contains("--creation-live-preview-check")||args.Contains("--creation-close-preview-check")){await CheckMainMenuChatPreviewAsync(args.Contains("--creation-live-preview-check"));return;}
            if(args.Contains("--pixel-gui-route")){await RunPixelGuiRouteAsync();return;}
            if(args.Contains("--landscape-ui-proof")){await RunLandscapeUiProofAsync();return;}
            if(p6Hub){await RunP6HubCheckAsync();return;}
            if(args.Contains("--p4-hub-smoke")){await RunP4HubSmokeAsync();return;}
            if(args.Contains("--hub-smoke")){bool lazy=_world==null&&_entry==null&&!_modelReady&&_hub.Visible;GD.Print("FRONGLET_HUB_"+(lazy?"OK":"FAILED")+" world_loaded=False");GetTree().Quit(lazy?0:1);return;}
            if(bootLive){await RunBootLiveCheckAsync(args.First(a=>a.StartsWith("--source-world="))[15..],args.Contains("--boot-recovery-check"));return;}
            if(fixture){await CreateWorldAsync(new("Engine check",_settings,_profiles));if(interaction)StartInteractionChecks();}
            if(backendReview){await RunBackendReviewAsync();return;}
            if(args.Contains("--graphics-memory-check")){await RunGraphicsMemoryCheckAsync();return;}
            if(p6World){await RunP6MenuCheckAsync(capture);return;}
            if(capture)await RunVisualCaptureAsync();
            if(args.Contains("--exit-smoke")){_paused=true;_world.Step(.5f);Notification((int)NotificationWMCloseRequest);}
            GD.Print("FRONGLET_HUB_READY world_loaded="+(_world!=null));
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private async Task RunDirectBackendSetupUiSmokeAsync()
    {
        if(_backendSelection.HasCliOverride||_entry!=null||_worldBackendLock!=null||MachineBackendSetups.DirectSelected)
            throw new InvalidOperationException("The direct-setup UI fixture must begin in a clean local hub.");
        ShowHubSettings();
        var menu=_settingsWindow??throw new InvalidOperationException("Hub settings did not open.");
        menu.SelectCategory(3);
        var control=menu.FindChild("DirectBackendSetup",true,false) as Button
            ??throw new InvalidOperationException("Direct backend setup is missing from Models settings.");
        control.EmitSignal(Button.SignalName.Pressed);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if(!IsInstanceValid(_machineBackendWindow)||!_machineBackendWindow!.Visible||_world!=null||_worldBackendLock!=null||MachineBackendSetups.DirectSelected)
            throw new InvalidOperationException("Opening the editor must not load a world, activate a backend or run validation.");
        GD.Print("FRONGLET_DIRECT_SETUP_UI_OK lazy=True no_activation=True");
        _machineBackendWindow!.QueueFree();menu.QueueFree();
        while(IsInstanceValid(menu))await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var original=System.Text.Json.JsonSerializer.Serialize(_profiles);
        await CreateWorldAsync(new("Isolated first run",_settings with{Mode="real",InitialPopulation=2,PopulationCap=2},_profiles));
        var recovery=_machineBackendWindow;
        if(!IsInstanceValid(recovery)||!recovery!.Visible||_modelReady||_worldBackendLock!=null||_directLlamaFleet!=null||_provider!=null||_cognition!=null||
            MachineBackendSetups.Selection!=V004BackendRoute.DirectSetupRequired||_boot==null||!_boot.Visible)
            throw new InvalidOperationException("Fresh real world did not stop on the CRT and show local setup, without initializing a provider or retaining a lease.");
        if(OS.GetCmdlineUserArgs().Contains("--v004-setup-capture"))
        {
            if(DisplayServer.GetName()=="headless")throw new InvalidOperationException("The optional native setup capture needs a renderer.");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame=GetViewport().GetTexture().GetImage();
            var size=DisplayServer.WindowGetSize();
            string filename=$"direct-setup-client-{size.X}x{size.Y}-viewport.png";
            if(frame==null||frame.IsEmpty()||frame.SavePng(Path.Combine(_p6FixtureRoot!,filename))!=Error.Ok)
                throw new IOException("Missing native setup frame.");
            GD.Print($"FRONGLET_V004_SETUP_FRAME window={size.X}x{size.Y} viewport={frame.GetWidth()}x{frame.GetHeight()} synthetic=true");
        }
        var useBionic=recovery.FindChild("UseBionic",true,false) as Button??throw new InvalidOperationException("Explicit compatibility choice is missing.");
        useBionic.EmitSignal(Button.SignalName.Pressed);
        if(SelectedBackendRoute()!=V004BackendRoute.Bionic||_modelReady||_worldBackendLock!=null||_provider!=null||
            System.Text.Json.JsonSerializer.Serialize(_profiles)!=original)
            throw new InvalidOperationException("Explicit compatibility selection must not retry or change the world's profiles.");
        GD.Print("FRONGLET_V004_FIRST_RUN_OK direct_setup=True no_provider=True no_lease=True explicit_bionic=True profiles_unchanged=True");
        await recovery.CloseAndDrainAsync();GetTree().Quit();
    }
    private void ShowHubSettings()
    {
        ShowSettings();
        if(_allowMachineBackendSelection&&_entry==null&&IsInstanceValid(_settingsWindow))
            _settingsWindow!.SetDirectBackendSetupAction(()=>ShowDirectBackendSetup(_defaultProfiles));
    }
    private void ShowDirectBackendSetup(ModelProfile[] profiles)
    {
        if(MenuOperationBusy||_worldBackendLock!=null||IsInstanceValid(_machineBackendWindow))return;
        if(_backendSelection.HasCliOverride)
        {
            const string reminder="A command-line backend override is in effect. Restart without the override to change the machine selection. Nothing was saved.";
            if(_entry==null)_hub.SetMessage(reminder);else if(IsInstanceValid(_boot))_boot!.Failed(reminder);
            return;
        }
        OpenDirectSetupWindow(profiles);
    }
    private void OpenDirectSetupWindow(ModelProfile[] profiles)
    {
        if(_closing||_worldBackendLock!=null||IsInstanceValid(_machineBackendWindow)||_backendSelection.HasCliOverride)return;
        try
        {
            var window=new DirectBackendSetupWindow();_machineBackendWindow=window;AttachSettingsChild(window);
            window.Initialize(MachineBackendSetups,profiles,_lifetime.Token);
            GameUi.Popup(window,new(860,665));
        }
        catch(Exception error)
        {
            if(IsInstanceValid(_machineBackendWindow))_machineBackendWindow!.QueueFree();
            _machineBackendWindow=null;
            string message="Direct backend setup could not open: "+error.Message;
            if(_entry==null)_hub.SetMessage(message);else if(IsInstanceValid(_boot))_boot!.Failed(message);
        }
    }
    private void SelectDirectBootRecovery(ModelBootScreen boot)
    {
        boot.SetDirectSetupRecovery(true);
        boot.OpenModels=()=>ShowDirectBackendSetup(_profiles);
    }
    private bool _hubTransitionBusy;
    private async Task FromHubAsync(Func<WorldSession> prepare)
    {
        if(_entry!=null||_hubTransitionBusy||_interfaceBusy)throw new InvalidOperationException("Finish the current world operation first.");
        _hubTransitionBusy=true;try{await CheckHubBackendAsync();await OpenSessionAsync(await Task.Run(prepare));}finally{_hubTransitionBusy=false;}
    }
    private Task CreateWorldAsync(NewWorldDraft draft)
    {
        // Applies only to new worlds. Loads and rollback reconstruct their saved authority.
        int version=OS.GetCmdlineUserArgs().Contains("--landscape-next")?PlotTerrain.NaturalWaterVersion:2;
        return FromHubAsync(()=>_library.Create(draft.Name,draft.Settings,draft.Profiles,version));
    }
    private Task LoadWorldAsync(string id)=>FromHubAsync(()=>_library.Load(id));
    private async Task OpenSessionAsync(WorldSession session,bool resume=true)
    {
        if(_benchmarkOpen||_calibrationOpen||IsInstanceValid(_labWindow)||_closing)throw new InvalidOperationException("Close and drain the backend test before switching worlds.");
        _modelReady=false;_started=false;EndPickup();
        if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}
        if(_world!=null){string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
        _voices.StopAll();_heard.Clear();_heardScreams.Clear();foreach(var creature in session.World.Creatures)_heardScreams[creature.Id]=creature.FearScreamSerial;if(_view!=null){_view.ReleaseHd2dPreview();RemoveChild(_view);_view.QueueFree();}
        _graphicsMemory.ResetPeak();_world=session.World;_world.DailyLifeCandidateEnabled=_dailyLifeOptIn;_world.HallMealWitnessEnabled=OS.GetCmdlineUserArgs().Contains("--hall-meal-witness");_world.PracticalPlansEnabled=_practicalPlansOptIn;_world.SpeechWitnessEvidenceEnabled=_witnessDialogueOptIn;_world.AutonomousWorkCandidateEnabled=_autonomousWorkOptIn;_settings=_world.Settings;_profiles=session.Profiles;_entry=session.Entry;
        _world.HallEvidenceRecheckEnabled=OS.GetCmdlineUserArgs().Contains("--hall-evidence-recheck");
        _selected=null;_selectedBuilding=null;_pressCandidate=null;_accumulator=0;_lastAutosave=_world.Time;_savedRevision=_world.SaveRevision;
        _view=new PixelWorld{World=_world,TranslationEnabled=_translation,NextLighting=_nextLightingOptIn};AddChild(_view);
        _view.ConfigureHd2dPreview(_entry!.Id,_hd2dPreviewRequested);
        _selectedEgg=null;ApplyPresentationPreferences();
        _hub.Visible=false;_gameUi.Visible=true;_menu.Visible=true;SetSavePage(false);SetTool("hand");FocusFrongs();RebuildInspector();
        await InitializeInferenceAsync();if(_modelReady&&!_closing){_started=true;if(resume)ResumeWorld();else{PauseForInterface();SetSavePage(true);}}
    }
    private int DecisionQueueCapacity=>Math.Max(1,Math.Max(_settings.PopulationCap,_world.Creatures.Count(f=>!f.IsDead)));
    private async Task InitializeInferenceAsync()
    {
        _modelReady=false;_enterButton.Disabled=true;_menuMode.Text="Checking this world's models…";
        var boot=BeginModelBoot();using var bootStop=CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);_bootStop=bootStop;
        if(OS.GetCmdlineUserArgs().Contains("--boot-live-check"))_=CaptureLiveBootAsync(boot);
        IProgress<ModelLoadProgress> progress=new Progress<ModelLoadProgress>(update=>{if(IsInstanceValid(boot))boot.Report(update);});
        bool directRecovery=false;
        try
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(_settings.Mode=="real")
            {
                if(_worldBackendLock!=null){string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);}
                // Resolve before acquiring a lease. Neither a fresh/malformed store nor a missing
                // mapping authorizes starting or cleaning up a Bionic session.
                directRecovery=true;
                var route=SelectedBackendRoute();
                directRecovery=route!=V004BackendRoute.Bionic;
                if(directRecovery)SelectDirectBootRecovery(boot);
                if(route==V004BackendRoute.DirectSetupRequired)throw new InvalidOperationException(V004Selection.SetupInstruction);
                _worldBackendLock=BackendWorkloadLock.Acquire();_worldBackendDirect=directRecovery;
                if(_worldBackendDirect)
                {
                    progress.Report(new("Direct backend","","Validating explicitly selected local server bindings…"));
                    _directLlamaFleet=await Task.Run(async ()=>
                    {
                        var mapping=SelectedDirectMapping(_profiles);
                        return await LlamaCppFleet.OpenAsync(mapping.Profiles,mapping.Specs,bootStop.Token,progress);
                    },bootStop.Token);
                    var fleet=_directLlamaFleet;
                    var exact=NamedModelSetup.From("World readiness",_profiles,_settings);
                    var report=await Task.Run(()=>ModelPreflight.RunBoundAsync(exact,fleet,progress,bootStop.Token,readinessOnly:true));
                    bootStop.Token.ThrowIfCancellationRequested();
                    if(!report.Passed)throw new ModelResponseException(report.Error??"PreflightFailed",report.Stage,report.Detail??"Direct readiness was not verified. Review the selected binding.");
                    var live=new LocalInferenceProvider(fleet){RequireFullAllowance=true,WitnessSpeechCandidate=_witnessDialogueOptIn};
                    await live.ValidateAsync(bootStop.Token);_provider=live;
                    foreach(var receipt in _directLlamaFleet.Receipts)
                        GD.Print($"FRONGLET_DIRECT_LLAMA_READY port={receipt.Port} mode={receipt.Mode} slots={receipt.Slots?.ToString()??"unknown"} context={receipt.Context?.ToString()??"unknown"}");
                }
                else
                {
                    var exact=NamedModelSetup.From("World preflight",_profiles,_settings);var report=await Task.Run(()=>ModelPreflight.RunAsync(exact,progress,bootStop.Token));
                    try{string path=Path.Combine(BenchmarkDirectory,"preflight-"+Guid.NewGuid().ToString("N")+".json");await Task.Run(()=>ModelPreflight.WriteReport(path,report));}catch(Exception e){GD.PushWarning("Preflight report could not be saved: "+e.Message);}
                    bootStop.Token.ThrowIfCancellationRequested();if(!report.Passed)throw new ModelResponseException(report.Error??"PreflightFailed",report.Stage,report.Detail??"Model readiness was not verified. Retry or review this world's model settings.");
                    var live=new LocalInferenceProvider(_profiles){RequireFullAllowance=true,WitnessSpeechCandidate=_witnessDialogueOptIn};await live.ValidateAsync(bootStop.Token);_provider=live;
                }
            }
            else{_provider=new MockInferenceProvider();progress.Report(new("Mock","","Development cognition · no model or API loading"));}
            if(_exiting)return;
            _cognition=new(_provider,_settings.Mode=="real"?_settings.Minds.InferencePermits:Math.Min(_settings.Minds.InferencePermits,_settings.MockConcurrency),DecisionQueueCapacity,_profiles.Max(p=>p.RequestTimeoutSeconds)*(_settings.Minds.Planning=="off"?4:6)+15);
            _modelReady=true;_enterButton.Text="Return to world";
            _menuMode.Text=_settings.Mode=="real"?(_directLlamaFleet!=null?"Direct llama.cpp · local models":"Bionic compatibility · local models"):"Mock development cognition";
            if(!_worldBackendDirect&&LocalModelSetup.RecoveryWarnings.Count>0){string warning="Earlier model leases need review; no uncertain instance was unloaded.";_menuMode.Text+=" | "+warning;GD.PushWarning(warning+" "+string.Join("; ",LocalModelSetup.RecoveryWarnings));}
            _status.Text=_entry!.Name+" · "+(_settings.Mode=="real"?"local models":"mock cognition");
            if(IsInstanceValid(boot))boot.Complete();
        }
        catch(Exception error)
        {
            if(error is LlamaCppStartupCleanupException retained){_directLlamaFleet=retained.Fleet;_worldBackendDirect=true;}
            string message=error is OperationCanceledException?"Model startup cancelled.":error is ModelResponseException response?"Model readiness failed ("+response.Category+"): "+response.Message:"Model startup failed: "+error.Message;
            string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)message+=" | "+cleanup;
            if(directRecovery&&IsInstanceValid(boot))SelectDirectBootRecovery(boot);
            _menuMode.Text=message;if(IsInstanceValid(boot))boot.Failed(message);GD.PushWarning(message);_enterButton.Text="Return to world";
            // Present the editor only after *known* cleanup. It does not prepare, select or retry
            // until the user explicitly acts. Cancel and pinned CLI errors remain on the CRT.
            if(directRecovery&&_allowMachineBackendSelection&&!_backendSelection.HasCliOverride&&cleanup==null&&
                error is not OperationCanceledException&&!_interfaceBusy)OpenDirectSetupWindow(_profiles);
            if(_smoke)GetTree().Quit(1);
        }
        finally{if(ReferenceEquals(_bootStop,bootStop))_bootStop=null;_enterButton.Disabled=false;}
    }
    private void ResumeWorld(){_started=true;SetSavePage(false);_menu.Visible=false;_paused=false;GetViewport().GuiGetFocusOwner()?.ReleaseFocus();}
    private async void StartWorld(){if(MenuOperationBusy||HasPauseChild)return;if(!_modelReady){if(_cognition!=null){_menuMode.Text="Previous cognition has not drained. Return to worlds or exit to retry cleanup.";return;}await InitializeInferenceAsync();if(!_modelReady)return;}ResumeWorld();}
    private async Task<bool> SaveCurrentAsync()
    {
        while(_saveBusy&&!_exiting)await ToSignal(GetTree().CreateTimer(.03),SceneTreeTimer.SignalName.Timeout);
        if(_entry==null||_exiting)return false;
        _saveBusy=true;
        try{var snapshot=WorldSnapshots.Capture(_world);var profiles=_profiles;var entry=_entry;long revision=_world.SaveRevision;_entry=await Task.Run(()=>_library.Save(entry.Id,entry.Name,snapshot,profiles));_savedRevision=revision;_status.Text=_library.VocabularyExportWarning??"Saved "+_entry.Name+" · three previous saves retained";if(_menu.Visible)_menuMode.Text=_library.VocabularyExportWarning??"Saved "+_entry.SavedUtc.ToLocalTime().ToString("HH:mm:ss")+" · "+_entry.Name;return true;}
        catch(Exception error){_status.Text="Save failed: "+error.Message;if(_menu.Visible)_menuMode.Text=_status.Text;GD.PushWarning(_status.Text);return false;}
        finally{_saveBusy=false;}
    }
    private async void SaveWorld()=>await SaveCurrentAsync();
    private async void ReturnToHub()
    {
        if(MenuOperationBusy||HasPauseChild){_menuMode.Text="Finish the current operation before leaving.";return;}
        PauseForInterface();_interfaceBusy=true;
        try{if(!await SaveCurrentAsync())return;
        _started=false;_modelReady=false;
        try{if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}}
        catch(Exception error){_menuMode.Text="Cannot leave: cognition has not drained. "+error.Message;return;}
        string? cleanup=await ReleaseWorldModelsAsync();
        if(cleanup!=null){_menuMode.Text=cleanup+". Retry leaving or exit to review the retained ledger.";return;}
        // Leave the per-world provider and its caches behind, but keep ownership intact on a failed drain.
        _provider=null!;
        if(IsInstanceValid(_boot))_boot!.QueueFree();_boot=null;
        _voices.StopAll();_view.ReleaseHd2dPreview();RemoveChild(_view);_view.QueueFree();_view=null!;_world=null!;_entry=null;
        _settings=_defaults;_profiles=_defaultProfiles;_hub.UpdateDefaults(_defaults,_defaultProfiles);
        _gameUi.Visible=false;_hub.Visible=true;await _hub.RefreshAsync();}
        finally{_interfaceBusy=false;}
    }
    private async void ImportLegacy()
    {
        try{await FromHubAsync(()=>_library.ImportLegacy(ProjectSettings.GlobalizePath("user://saves/world.sqlite"),"Imported world",_profiles));}
        catch(Exception error){_hub.SetMessage("Import failed: "+error.Message);}
    }
    private Task ApplyProfilesAsync(ModelProfile[] profiles)=>ApplyProfilesAsync(profiles,null);
    private async Task ApplyProfilesAsync(ModelProfile[] profiles,NamedModelSetup? named)
    {
        if(_interfaceBusy||_closing||_bootStop!=null||_saveBusy||_benchmarkOpen||(_calibrationOpen&&!_applyingCalibration))throw new InvalidOperationException("Close and drain the backend test before replacing profiles.");
        _interfaceBusy=true;try{
        var validated=ModelConfigurationStore.NormalizeAndValidate(profiles);
        var nextSettings=named?.CopyInto(_settings);
        // The player explicitly applied these logical profiles. Only compatibility mode validates
        // against the old API endpoints. A changed identity/context/Thinking on direct will need
        // a new reviewed binding; boot remains stopped, never silently remaps or falls back.
        if(_settings.Mode=="real"&&SelectedBackendRoute()==V004BackendRoute.Bionic)
        {var next=new LocalInferenceProvider(validated);await next.ValidateAsync(_lifetime.Token,beforeManagedLoad:true);}
        if(_saveBusy)throw new InvalidOperationException("A save is still being written. Try again shortly.");
        _paused=true;_modelReady=false;if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}_world.CancelCognition();string? cleanup=await ReleaseWorldModelsAsync();if(cleanup!=null)throw new InvalidOperationException(cleanup);_profiles=validated;if(nextSettings!=null)_world.UpdatePreferences(nextSettings);
        _world.UpdateSpeciesLimits(validated.Single(p=>p.RegistryId=="ground-default").MaxFrongs,validated.Single(p=>p.RegistryId=="sun-default").MaxFrongs);_settings=_world.Settings;
        await InitializeInferenceAsync();if(!await SaveCurrentAsync())throw new IOException("The model settings could not be saved with this world.");
        }finally{_interfaceBusy=false;}
    }
    private void ToggleMenu()
    {
        if(_world==null)return;
        switch(PauseMenuContract.Escape(_menu.Visible,_savePage,HasPauseChild,MenuOperationBusy,_closing))
        {
            case PauseEscape.Open: PauseForInterface();_dragging=_groundDrag=false;SetSavePage(false);break;
            case PauseEscape.Back: SetSavePage(false);break;
            case PauseEscape.Resume: StartWorld();break;
        }
    }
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
        if(!_settings.DevMode&&_showDiagnostics){_showDiagnostics=false;_diagnostics.Visible=false;}
        bool presentationRunning=_started&&!_menu.Visible&&!_paused&&_modelReady;
        _voices.SetPresentationPaused(!presentationRunning);
        if(presentationRunning)_world.AdvanceConversationPresentation(delta,playback:_voices.TrackedSpeechState);
        _voices.RetainTrackedSpeech(_world.Conversations.Where(s=>s.PresentationId.HasValue).Select(s=>s.PresentationId!.Value));
        _camera.Zoom=_camera.Zoom.Lerp(Vector2.One*_targetZoom,(float)(1-Math.Exp(-delta*12)));
        if(_started&&!_menu.Visible)
        {
            if(_pressCandidate is {} id&&Input.IsMouseButtonPressed(MouseButton.Left)&&_tool=="hand")
            {
                if(!_picking&&(Time.GetTicksMsec()/1000.0-_pressTime>.16||GetViewport().GetMousePosition().DistanceTo(_pressPoint)>5))_picking=_view.StartPickup(id);
                if(_picking)_view.MovePickup(PixelWorld.ToGround(GetGlobalMousePosition()+new Vector2(0,9)));
            }
            Vector2 direction=new((Input.IsPhysicalKeyPressed(Key.D)?1:0)-(Input.IsPhysicalKeyPressed(Key.A)?1:0),(Input.IsPhysicalKeyPressed(Key.S)?1:0)-(Input.IsPhysicalKeyPressed(Key.W)?1:0));_camera.Position+=direction.Normalized()*(float)delta*380/_targetZoom;
            if(!_paused&&_modelReady&&_cognition!=null)
            {
                if(_selected is {} observed)_world.Observe(observed,(float)Math.Min(1,delta)*_settings.ObservationSensitivity);
                while(_cognition.TryTake(out var result))if(result!=null){bool applied=_world.Apply(result);_v004MeasuredApply?.Invoke(result,applied);}
                _accumulator=Math.Min(_accumulator+delta*_speed,.8);
                while(_accumulator>=_settings.FixedStepSeconds)
                {
                    _world.Step(_settings.FixedStepSeconds,false);_accumulator-=_settings.FixedStepSeconds;_world.QueueDecisions(_cognition);
                    if(_smoke&&++_smokeTicks==70)
                    {
                        bool valid=_world.Creatures.All(f=>f.Revision>0)&&(_provider is not LocalInferenceProvider live||live.Completed>=_world.Creatures.Count&&live.Failed==0);
                        _paused=true;_=FinishSmokeAsync(valid);
                    }
                }
                if(!_smoke&&_settings.AutosaveEnabled&&!_saveBusy&&(_world.Time-_lastAutosave>=_settings.AutosaveIntervalSeconds||(_world.SaveRevision!=_savedRevision&&_world.Time-_lastRevisionSave>=8))){_lastAutosave=_world.Time;_lastRevisionSave=_world.Time;SaveWorld();}
            }
        }
        _voices.RetainTrackedSpeech(_world.Conversations.Where(s=>s.PresentationId.HasValue).Select(s=>s.PresentationId!.Value));
        if(presentationRunning)
            foreach(var command in _world.TakeConversationPresentations())
            {
                if(!_world.Conversations.Any(c=>c.Id==command.SessionId&&c.PresentationId==command.MessageId&&c.ActiveSpeakerId==command.SpeakerId))continue;
                var actor=_world.Creatures.Find(f=>f.Id==command.SpeakerId&&!f.IsDead&&!f.Held);
                if(actor!=null)_voices.SayTracked(command.MessageId,actor.Id,command.Text,PixelWorld.ToScreen(new(actor.Position.X,actor.Position.Y)),_world.EncodeSpeech(command.Text));
            }
        foreach(var f in _world.Creatures.Where(f=>presentationRunning&&!f.IsDead&&f.LastSpeech!=null&&f.SpeechUntil>_world.Time&&_world.ConversationFor(f.Id,false)==null))
            if(!_heard.TryGetValue(f.Id,out double until)||until!=f.SpeechUntil){_heard[f.Id]=f.SpeechUntil;_voices.Say(f.Id,f.LastSpeech!,PixelWorld.ToScreen(new(f.Position.X,f.Position.Y)),_world.EncodeSpeech(f.LastSpeech));}
        foreach(var f in _world.Creatures.Where(f=>presentationRunning&&!f.IsDead&&f.FearScreamSerial>_heardScreams.GetValueOrDefault(f.Id)))
        {_heardScreams[f.Id]=f.FearScreamSerial;_voices.Scream(f.Id,PixelWorld.ToScreen(new(f.Position.X,f.Position.Y)));}
        if(presentationRunning&&_cognition!=null)_world.RefreshConversationRequestStages(_cognition);
        _view.InterpolationAlpha=_hd2dProofStepping?1:Math.Clamp((float)(_accumulator/_settings.FixedStepSeconds),0,1);_view.Animate=_hd2dProofStepping||(_started&&!_paused&&!_menu.Visible);
        UpdateDeveloperControl();
        _uiTimer+=delta;if(_uiTimer>.25){SyncEggSelection();UpdateInfo();_uiTimer=0;}
    }
    public override void _UnhandledInput(InputEvent e)
    {
        if(_world==null||_closing||HasPauseChild)return;
        if(e is InputEventKey{Pressed:true,Echo:false} key)
        {
            var code=key.PhysicalKeycode==Key.None?key.Keycode:key.PhysicalKeycode;
            if(code==Key.Escape){if(_menu.Visible)ToggleMenu();else if(_tool!="hand")SetTool("hand");else ToggleMenu();GetViewport().SetInputAsHandled();return;}
            if(code==Key.F8&&(_hd2dLaunchOptIn||_settings.DevMode)&&!_menu.Visible)
            {_hd2dPreviewRequested=!_hd2dPreviewRequested;_view.ConfigureHd2dPreview(_entry!.Id,_hd2dPreviewRequested);GetViewport().SetInputAsHandled();return;}
            if(code==Key.F3&&_settings.DevMode){_showDiagnostics=!_showDiagnostics;_diagnostics.Visible=_showDiagnostics;}
            if(code==Key.Space)TogglePause();if(code==Key.F&&!_menu.Visible)SetFood(!_food);if(code==Key.Home)FocusFrongs();
        }
        if(!_started||_menu.Visible)return;
        if(e is InputEventMouseButton mouse)
        {
            if(mouse.ButtonIndex==MouseButton.Middle){_dragging=mouse.Pressed;_panPoint=mouse.Position;}if(!mouse.Pressed)return;
            float zoomFactor=MathF.Pow(1.14f,_settings.ZoomSensitivity);if(mouse.ButtonIndex==MouseButton.WheelUp)_targetZoom=Math.Clamp(_targetZoom*zoomFactor,.45f,3.5f);if(mouse.ButtonIndex==MouseButton.WheelDown)_targetZoom=Math.Clamp(_targetZoom/zoomFactor,.45f,3.5f);
            if(mouse.ButtonIndex==MouseButton.Left)
            {
                var projected=GetViewport().GetCanvasTransform().AffineInverse()*mouse.Position;var p=PixelWorld.ToGround(projected);var ground=new System.Numerics.Vector2(p.X,p.Y);
                var hit=_view.Hit(projected);var f=_world.Creatures.Find(f=>f.Id==hit);_selected=f?.Id;_view.Selected=_selected;_selectedBuilding=null;_view.SelectedBuilding=null;
                _selectedEgg=_tool=="hand"?_view.HitVisibleEgg(projected):null;_view.SelectedEgg=_selectedEgg;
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
    public override void _Notification(int what){if(what==NotificationWMCloseRequest)RequestExit();}
    private bool _cleanupExitAcknowledged;
    private async void RequestExit()
    {
        if(_closing)return;if(_interfaceBusy||(_hubTransitionBusy&&_bootStop==null)){if(_entry!=null)_menuMode.Text="Finish the current operation before exiting.";else _hub.SetMessage("Finish the current operation before exiting.");return;}_closing=true;_bootStop?.Cancel();
        if(IsInstanceValid(_machineBackendWindow))
        {
            try{await _machineBackendWindow!.CloseAndDrainAsync();}
            catch(Exception error)
            {
                _closing=false;
                string message="Exit paused: the direct setup probe has not fully cleaned up. Retry exit to check it again. "+error.Message;
                if(_entry==null)_hub.SetMessage(message);else _menuMode.Text=message;
                return;
            }
        }
        if(_entry==null){await ExitHubAsync();return;}
        PauseForInterface();
        try
        {
            await DrainBackendToolsAsync();
            while(_bootStop!=null)await ToSignal(GetTree().CreateTimer(.03),SceneTreeTimer.SignalName.Timeout);
            if(!await SaveCurrentAsync()){_menuMode.Text="Exit paused: saving failed. Your world is still open; retry Save checkpoint.";_closing=false;return;}
            if(OS.GetCmdlineUserArgs().Contains("--exit-smoke")||_p6FixtureRoot!=null)
            {
                double expected=_world.Time;var loaded=await Task.Run(()=>_library.Load(_entry.Id));
                if(loaded.World.Time!=expected||!loaded.Profiles.SequenceEqual(_profiles))throw new IOException("Exit save did not retain current progress and profiles.");
                GD.Print("FRONGLET_EXIT_SAVE_OK native_close=True simulation_time="+expected);if(_p6FixtureRoot!=null)GD.Print("FRONGLET_P6_SAVE_EXIT_OK");
            }
            _modelReady=false;
            if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}
            string? cleanup=await ReleaseWorldModelsAsync();
            if(cleanup!=null&&(_worldBackendDirect||!_cleanupExitAcknowledged))
            {
                _cleanupExitAcknowledged=!_worldBackendDirect;_closing=false;
                _menuMode.Text=cleanup+(_worldBackendDirect?". Retry exit to confirm cleanup; the original process handles are retained.":". Exit again to leave the unresolved ledger for review.");
                return;
            }
            _view?.ConfigureHd2dPreview(_entry!.Id,false);_voices.StopAll();await ToSignal(GetTree().CreateTimer(.15),SceneTreeTimer.SignalName.Timeout);GetTree().Quit();
        }
        catch(Exception error){_closing=false;_menuMode.Text="Exit incomplete: "+error.Message;if(OS.GetCmdlineUserArgs().Contains("--exit-smoke")||_p6FixtureRoot!=null)GetTree().Quit(1);}
    }
    private async Task FinishSmokeAsync(bool valid)
    {
        try
        {
            if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}
            string? cleanup=await ReleaseWorldModelsAsync();
            valid=valid&&cleanup==null;
            GD.Print("FRONGLET_SMOKE_"+(valid?"OK":"FAILED")+" mode="+_settings.Mode+" cleanup="+(cleanup??"released"));
            GetTree().Quit(valid?0:1);
        }
        catch(Exception error){GD.PushError("Smoke cleanup failed: "+error.Message);GetTree().Quit(1);}
    }
    private async Task<string?> ReleaseWorldModelsAsync()
    {
        if(_worldBackendLock==null)return null;
        if(!_worldBackendDirect&&LocalModelSetup.HasPendingCleanup)_menuMode.Text="Releasing this world's local models…";
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
        try
        {
            if(_worldBackendDirect)
            {
                if(_directLlamaFleet is {} direct)
                {
                    var outcomes=await direct.ReleaseAsync(timeout.Token);
                    foreach(var outcome in outcomes)
                        GD.Print($"FRONGLET_DIRECT_LLAMA_RELEASE port={outcome.Port} mode={outcome.Mode} outcome={outcome.Outcome} remote_quiescence_proven={outcome.RemoteQuiescenceProven} local_requests_drained={outcome.LocalRequestsDrained} owned_exit_confirmed={outcome.OwnedExitConfirmed} had_uncertain_dispatch={outcome.HadUncertainDispatch} borrowed_reuse_blocked={outcome.BorrowedReuseBlocked}");
                    await direct.DisposeAsync();
                    _directLlamaFleet=null;
                }
            }
            else await LocalModelSetup.ReleaseOwnedAsync(timeout.Token);
            _worldBackendLock.Dispose();_worldBackendLock=null;_worldBackendDirect=false;return null;
        }
        catch(Exception error){string message="Model cleanup unresolved (local ledger retained): "+error.Message;GD.PushWarning(message);_status.Text=message;return message;}
    }
    public override void _ExitTree(){_exiting=true;_lifetime.Cancel();if(_cognition!=null)_=_cognition.DisposeAsync();}
}

// These are optional hooks on the experimental scene, not changes to original input or renderer policy.
public partial class PixelWorld
{
    internal bool NextLighting {get;init;}

    partial void CheckBuildingExtension(SimulationWorld world,ref bool supported)
    {
        supported=world.Buildings.Count<=Hd2dWorldBuildings.Limit
            && world.Buildings.All(Hd2dWorldBuildings.Supports)
            && !world.ConstructionSites.Any(site=>site.Status=="active");
    }
}

internal sealed partial class Hd2dWorldScene
{
    private Hd2dWorldBuildings? _nextBuildings;
    private FrozenVisualBindings? _savedVisuals;
    private Hd2dWorldLighting? _nextLight;

    partial void BindSavedVisuals(SimulationWorld world,string key)
        =>_savedVisuals=FrozenVisualCheckpoints.ReadBindings(world.RestoredVisualCheckpoint,key);

    partial void ResolveSavedKit(SourceIdentity identity,string kind,string stage,ref Fronglet.Props.Catalogue.Kit? kit)
    {
        if(_savedVisuals is {} saved&&saved.TryKit(identity,kind,stage,out var retained))kit=retained;
    }

    partial void SyncBuildingExtension(PixelWorld source,Node3D root,Camera3D camera,SimulationWorld world)
    {
        if(world.Buildings.Count==0&&_nextBuildings is null)return;
        _nextBuildings??=new(root,bridge!,world.RoomAccent);
        _nextBuildings.Sync(world,camera,source.GetCanvasTransform().X.Length(),source.ReducedMotion,source.GetProcessDeltaTime());
    }

    partial void ResolveSleepExtension(Guid buildingId,Guid actorId,ref bool found,ref System.Numerics.Vector2 ground,ref float risePixels)
    {
        if(_nextBuildings is {} presenter&&presenter.TrySleepAnchor(buildingId,actorId,out var now,out float rise))
        { found=true;ground=now;risePixels=rise; }
    }

    partial void ReleaseBuildingExtension(bool ownerExiting)
    {
        if(ownerExiting)_nextBuildings?.ReleaseAfterOwnerExit();else _nextBuildings?.Dispose();
        _nextBuildings=null;
        _savedVisuals=null;
    }

    partial void TraceBuildingOcclusion(Vector3 rayOrigin,Vector3 rayDirection,ref float nearestDistance)
    {
        if(_nextBuildings is {} presenter)presenter.TraceBuildingOcclusion(rayOrigin,rayDirection,ref nearestDistance);
    }

    private bool NextWindowPane(Guid id,int face,int pane,out Vector3 center,out Vector3 outward,out Vector2 halfSize)
    {
        center=default;outward=default;halfSize=default;
        return _nextBuildings!=null&&_nextBuildings.TryWindowPane(id,(Fronglet.Props.BuildingShells.ShellFace)face,pane,out center,out outward,out halfSize);
    }

    partial void SyncLightingExtension(PixelWorld source,Node3D root,Camera3D camera,DirectionalLight3D sun,Godot.Environment environment,SimulationWorld world)
    {
        terrain?.SetEnhanced(source.NextLighting);
        if(!source.NextLighting)return;
        _nextLight??=new(root,source,NextWindowPane);
        _nextLight.Sync(camera,sun,environment,world,source.ReducedMotion);
    }

    partial void ReleaseLightingExtension(bool ownerExiting)
    {
        _nextLight?.Release(ownerExiting);
        _nextLight=null;
    }
}
