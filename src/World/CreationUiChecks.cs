using Fronglet.Inference;
using Fronglet.UI;
using Godot;
namespace Fronglet.World;

public partial class FrongletApp
{
    private async Task CheckMainMenuChatPreviewAsync(bool live)
    {
        try
        {
            InteractionAssert(_world==null&&_entry==null&&!_modelReady,"main-menu chat fixture started a world");
            P6Click(_hub,"New World");await InteractionWait(.05);var window=_hub.GetChildren().OfType<CreateWorldWindow>().Single();
            var before=window.ReadDraft();if(live){window.ApplyDraft(before with{Settings=before.Settings with{VoiceSoundVersion="2.0"}});before=window.ReadDraft();}window.Tabs.CurrentTab=3;await InteractionWait(.03);var preview=window.Preview;
            preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single(s=>s.Name=="Messages").Value=2;
            if(live){var keep=preview.FindChildren("*","CheckButton",true,false).OfType<CheckButton>().Single();keep.ButtonPressed=true;await P6Until(()=>!preview.Busy,"manual preview load did not finish",180);InteractionAssert(preview.ModelsRetained,"manual model toggle did not retain models");}
            P6Click(preview,"Test conversation");bool audio=false;ulong deadline=Time.GetTicksMsec()+(live?180000UL:25000UL);
            while(preview.Busy&&Time.GetTicksMsec()<deadline){audio|=preview.SoundPlaying;await InteractionWait(.025);}
            File.WriteAllText(ProjectSettings.GlobalizePath("res://work/creation-ui/last-ui-preview.json"),System.Text.Json.JsonSerializer.Serialize(new{preview.StatusText,preview.Transcript,preview.LastResult},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
            InteractionAssert(!preview.Busy&&preview.ChatRows==2&&preview.SummaryRows==2&&audio&&preview.LastResult is{Accepted:2,Attempts:2},"main-menu preview did not complete two accepted audible replies: "+preview.StatusText);
            InteractionAssert(_world==null&&_entry==null&&!_modelReady&&_library.List().Count==0&&before.Settings.SameConfiguration(window.ReadDraft().Settings)&&before.Profiles.SequenceEqual(window.ReadDraft().Profiles),"main-menu preview created a world/save or changed the draft");
            if(live)
            {
                InteractionAssert(preview.ModelsRetained,"chat discarded manually retained models");
                File.WriteAllText(ProjectSettings.GlobalizePath("res://work/creation-ui/live-preview-result.json"),System.Text.Json.JsonSerializer.Serialize(preview.LastResult,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
                var originalProfiles=window.ModelEditor.ReadDraftProfiles();window.ModelEditor.SetDraftProfiles(originalProfiles.Select(p=>p with{ApiModelId=p.ApiModelId+"-changed"}).ToArray());
                await InteractionWait(.5);await P6Until(()=>!preview.Busy&&!preview.ModelsRetained,"changing selected models did not unload preview ownership",60);window.ModelEditor.SetDraftProfiles(originalProfiles);
            }
            if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))
            {
                await CaptureVisualAsync(live?"main-menu-real-chat":"main-menu-mock-chat");
                for(int i=0;i<3;i++){window.Tabs.CurrentTab=i;await InteractionWait(.04);await CaptureVisualAsync("main-menu-tab-"+i);}
            }
            if(OS.GetCmdlineUserArgs().Contains("--creation-close-preview-check"))
            {
                preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single(s=>s.Name=="Messages").Value=10;
                window.Tabs.CurrentTab=3;P6Click(preview,"Test conversation");await InteractionWait(.04);Notification((int)NotificationWMCloseRequest);return;
            }
            await window.CloseAndDrainAsync();await InteractionWait(.05);
            InteractionAssert(LocalModelSetup.OwnedModelIds.Count==0,"main-menu chat left an owned model behind");
            GD.Print($"FRONGLET_MAIN_MENU_CHAT_OK real_models={live} no_world=True no_save=True sound=True exact_draft=True cleanup=True");GetTree().Quit();
        }
        catch(Exception error){GD.PrintErr(error);try{await _hub.DrainCreationPreviewsAsync();}catch(Exception cleanup){GD.PrintErr(cleanup);}GetTree().Quit(1);}
    }
    private async Task CheckCreationTabsAsync(CreateWorldWindow window)
    {
        InteractionAssert(Enumerable.Range(0,window.Tabs.GetTabCount()).Select(window.Tabs.GetTabTitle).SequenceEqual(new[]{"World","Models","Personality","Conversation"}),"creation tabs differ from the requested four sections");
        var original=window.ReadDraft();var world=_world;double time=_world.Time;int vocabulary=_world.Language.Count,saves=_library.List().Count;
        InteractionAssert(!window.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text is "Edit models" or "Edit creature guidance" or "Personality and starting needs"),"creation retained redundant navigation buttons");
        var p=original.Profiles.Select(p=>p with{ContextLength=8192,EnableThinking=true,ReasoningTokenBudget=4096,Temperature=.713f,PresencePenalty=.625f}).ToArray();
        window.ModelEditor.SetDraftProfiles(p);window.Tabs.CurrentTab=2;await InteractionWait(.03);
        var sliders=window.FindChildren("*","HSlider",true,false).OfType<HSlider>().Where(s=>s.Name!="Participants"&&s.Name!="Messages").ToArray();
        InteractionAssert(sliders.Length==18&&sliders.All(s=>s.MinValue==0&&s.MaxValue==1),"personality is not separate normalized type sliders");
        sliders.First(s=>s.Name=="Curiosity").Value=.91;
        sliders.Last(s=>s.Name=="Curiosity").Value=.27;
        var chosen=window.ReadDraft() with{Name="Creation UI setup"};
        var additional=chosen.Settings.CreatureDefaultsByType!.ToDictionary(p=>p.Key,p=>p.Value);additional["future_type"]=new(chosen.Settings.PersonalityDefaults);
        window.ApplyDraft(chosen with{Settings=chosen.Settings with{CreatureDefaultsByType=additional}});
        InteractionAssert(window.FindChildren("*","TabContainer",true,false).OfType<PersonalityTypeEditor>().Single().GetTabCount()==3,"an additional configured type did not receive a personality subtab");
        window.ApplyDraft(chosen);InteractionAssert(window.FindChildren("*","TabContainer",true,false).OfType<PersonalityTypeEditor>().Single().GetTabCount()==2,"loading another setup retained an obsolete personality subtab");
        window.Tabs.CurrentTab=0;P6Click(window,"Save setup");await InteractionWait(.03);
        window.ApplyDraft(chosen with{Settings=chosen.Settings with{Seed=77,PersonalityDefaults=chosen.Settings.PersonalityDefaults with{Curiosity=.1f}},Profiles=original.Profiles});
        P6Click(window,"Load setup");await InteractionWait(.03);var loaded=window.ReadDraft();
        InteractionAssert(loaded.Settings.SameConfiguration(chosen.Settings)&&loaded.Profiles.SequenceEqual(chosen.Profiles)&&loaded.Settings.DefaultsForType("ground").Personality.Curiosity==.91f&&loaded.Settings.DefaultsForType("sun").Personality.Curiosity==.27f,"setup buttons did not preserve all three settings sections");
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))
        {
            for(int i=0;i<3;i++){window.Tabs.CurrentTab=i;await InteractionWait(.05);await CaptureVisualAsync("new-world-"+i);}
        }
        // The text-only preview may run while this existing fixture world is paused;
        // its reference, clock, vocabulary and save library must remain unchanged.
        window.ApplyDraft(chosen with{Settings=chosen.Settings with{Mode="mock",VoiceVolume=.5f}});window.Tabs.CurrentTab=3;await InteractionWait(.03);
        var preview=window.Preview;var counts=preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().ToArray();counts.Single(s=>s.Name=="Participants").Value=3;counts.Single(s=>s.Name=="Messages").Value=2;
        InteractionAssert(preview.FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(b=>b.Text=="Sound").ButtonPressed,"preview sound was not enabled by default");
        var soundSystem=preview.FindChildren("*","OptionButton",true,false).OfType<OptionButton>().Single(o=>o.Name=="SpeechSystem");soundSystem.Select(1);soundSystem.EmitSignal(OptionButton.SignalName.ItemSelected,1L);
        InteractionAssert(window.ReadDraft().Settings.VoiceSoundVersion=="2.0","conversation sound choice did not reach the world draft");
        P6Click(preview,"Test conversation");bool played=false;ulong deadline=Time.GetTicksMsec()+25000;
        while(preview.Busy&&Time.GetTicksMsec()<deadline){played|=preview.SoundPlaying;await InteractionWait(.025);}
        InteractionAssert(!preview.Busy&&preview.ChatRows==2&&preview.SummaryRows==3&&played&&preview.LastSoundVersion=="2.0","text-only chat failed to display two replies with synthesized audio");
        InteractionAssert(ReferenceEquals(world,_world)&&_world.Time==time&&_world.Language.Count==vocabulary&&_library.List().Count==saves&&_profiles.SequenceEqual(original.Profiles),"chat preview changed a live world, vocabulary, profiles or save library");
        InteractionAssert(!preview.FindChildren("*","FrongPortrait",true,false).Any(),"text-only chat rendered Frong entities");
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))await CaptureVisualAsync("conversation-chat");
        counts.Single(s=>s.Name=="Messages").Value=8;P6Click(preview,"Test conversation");await InteractionWait(.04);P6Click(preview,"Stop");
        await P6Until(()=>!preview.Busy,"chat stop did not drain its scheduler/audio");InteractionAssert(!preview.SoundPlaying&&!window.Tabs.IsTabDisabled(0),"stopping the preview left audio or settings locked");
        window.ApplyDraft(original);window.Tabs.CurrentTab=0;
        GD.Print("FRONGLET_CREATION_TABS_OK tabs=True embedded_models=True sliders=True complete_setup=True text_only=True audio=True stop=True preserved_world=True");
    }
}
