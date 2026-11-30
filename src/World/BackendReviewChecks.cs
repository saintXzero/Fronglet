using Fronglet.Inference;
using Fronglet.Persistence;
using Godot;

namespace Fronglet.World;

public partial class FrongletApp
{
    // Opt-in integration fixture; _Ready selects a disposable library before this runs.
    private async Task RunBackendReviewAsync()
    {
        async Task Until(Func<bool> ready,string reason,double seconds=20)
        {
            ulong end=Time.GetTicksMsec()+(ulong)(seconds*1000);
            while(!ready()&&Time.GetTicksMsec()<end)await InteractionWait(.02);
            InteractionAssert(ready(),reason);
        }

        InteractionAssert(_modelReady,"backend review startup did not become ready");
        _paused=true;_menu.Visible=true;
        ShowBenchmark();
        await Until(()=>_benchmarkWindow!=null,"benchmark did not finish draining world inference");
        InteractionAssert(_cognition==null&&_benchmarkOpen,"benchmark overlaps a world scheduler");
        ShowPlayCalibration();StartWorld();ReturnToHub();
        InteractionAssert(!_calibrationOpen&&_paused&&_entry!=null,"exclusive backend tool allowed world resume or departure");
        bool refused=false;
        try{await ApplyProfilesAsync(_profiles);}catch(InvalidOperationException){refused=true;}
        InteractionAssert(refused,"profile replacement bypassed exclusive benchmark guard");
        _benchmarkWindow!.Close();
        await Until(()=>!_benchmarkOpen&&_cognition!=null,"closing benchmark did not restore a fresh world scheduler");
        ShowPlayCalibration();
        await Until(()=>_calibrationWindow!=null,"calibration did not drain world inference");
        InteractionAssert(_cognition==null&&!_benchmarkOpen,"calibration overlaps world inference");
        _calibrationWindow!.Close();
        await Until(()=>!_calibrationOpen&&_cognition!=null,"closing calibration did not restore world scheduler");
        GD.Print("FRONGLET_BACKEND_TOOL_EXCLUSION_OK");

        // Force a genuine filesystem save failure using a file as the temporary library root.
        var library=_library;var entry=_entry;var scheduler=_cognition;
        string blocked=Path.Combine(library.RootDirectory,"blocked-save-root");
        File.WriteAllText(blocked,"Disposable failure fixture");_library=new WorldLibrary(blocked);
        try
        {
            RequestExit();await Until(()=>!_closing,"failed mandatory checkpoint left close pending");
            InteractionAssert(_entry==entry&&ReferenceEquals(_cognition,scheduler)&&_modelReady&&_paused&&_menu.Visible&&_menuMode.Text.Contains("saving failed",StringComparison.Ordinal),"failed mandatory checkpoint closed/drained the world or lost its error");
            GD.Print("FRONGLET_BACKEND_FAILED_SAVE_OK world_retained=True");
        }
        finally{_library=library;}

        if(OS.GetCmdlineUserArgs().Contains("--backend-drain-review"))
        {
            InteractionAssert(_settings.Mode=="mock","noncooperative drain fixture must use mock cognition");
            await _cognition!.DisposeAsync();
            var blockedProvider=new ReviewBlockedProvider();var blockedScheduler=new CognitionScheduler(blockedProvider,1,2,1);
            _cognition=blockedScheduler;_modelReady=true;
            InteractionAssert(blockedScheduler.TryEnqueue(_world.Capture(_world.Creatures[0])),"could not queue drain fixture");
            await Until(()=>blockedScheduler.Active==1,"drain fixture never became active");
            try
            {
                RequestExit();await Until(()=>!_closing,"noncooperative exit drain did not return control",15);
                InteractionAssert(!_modelReady&&ReferenceEquals(_cognition,blockedScheduler)&&blockedScheduler.ActivePermits==1,"failed exit drain still advertises usable world cognition");
                StartWorld();InteractionAssert(_paused&&_menu.Visible,"failed exit drain allowed world resume");
                GD.Print("FRONGLET_BACKEND_FAILED_DRAIN_OK retained=True resume_blocked=True");
            }
            finally{blockedProvider.Completion.TrySetResult(new("wait",default,"released fixture"));await blockedScheduler.DisposeAsync();_cognition=null!;}
            await InitializeInferenceAsync();InteractionAssert(_modelReady,"mock cognition did not recover after explicit drain");_paused=true;_menu.Visible=true;
        }

        if(_settings.Mode=="mock"&&DisplayServer.GetName()!="headless")
        {
            ShowModels();await InteractionWait(.2);
            var window=GetChildren().OfType<Fronglet.UI.ModelSettingsWindow>().Single();
            InteractionAssert(window.FindChildren("*","Label",true,false).Cast<Label>().Count(l=>l.Text=="Backend prediction slots (new owned load only)")==2,"independent backend settings are missing from native UI");
            var scroll=window.FindChildren("*","ScrollContainer",true,false).Cast<ScrollContainer>().First(s=>s.IsVisibleInTree());
            scroll.ScrollVertical=260;await InteractionWait(.1);
            await CaptureVisualAsync("independent-backend-and-client-settings");window.QueueFree();await InteractionWait(.05);
        }

        string id=_entry!.Id,fixtureMode=_settings.Mode;
        for(int cycle=1;cycle<=5;cycle++)
        {
            _menu.Visible=false;_paused=false;await InteractionWait(.8);_paused=true;_menu.Visible=true;
            ReturnToHub();await Until(()=>_world==null&&_hub.Visible&&!_interfaceBusy&&!_hubTransitionBusy,"world return did not finish",50);
            InteractionAssert(_cognition==null&&!_modelReady&&!LocalModelSetup.HasPendingCleanup&&LocalModelSetup.OwnedModelIds.Count==0,"world return left cognition or owned models behind");
            GD.Print($"FRONGLET_BACKEND_RETURN_OK cycle={cycle} mode={fixtureMode} owned=0");
            await LoadWorldAsync(id);InteractionAssert(_modelReady,"re-entry did not verify models");_paused=true;_menu.Visible=true;
        }
        GD.Print("FRONGLET_BACKEND_NATIVE_REVIEW_OK cycles=5 requesting_native_close=True");
        RequestExit(); // --exit-smoke also validates the final SQLite checkpoint before normal close.
    }

    private sealed class ReviewBlockedProvider:IInferenceProvider
    {
        public string Label=>"Noncooperative mock fixture";
        public TaskCompletionSource<Decision> Completion {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<Decision> DecideAsync(DecisionContext context,CancellationToken token)=>Completion.Task;
    }
}
