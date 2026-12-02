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
            var before=window.ReadDraft();window.Tabs.CurrentTab=3;await InteractionWait(.03);var preview=window.Preview;
            preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single(s=>s.Name=="Messages").Value=2;
            P6Click(preview,"Test conversation");bool audio=false;ulong deadline=Time.GetTicksMsec()+(live?180000UL:25000UL);
            while(preview.Busy&&Time.GetTicksMsec()<deadline){audio|=preview.SoundPlaying;await InteractionWait(.025);}
            InteractionAssert(!preview.Busy&&preview.ChatRows==2&&audio&&preview.LastResult is{Accepted:2,Attempts:2},"main-menu preview did not complete two accepted audible replies");
            InteractionAssert(_world==null&&_entry==null&&!_modelReady&&_library.List().Count==0&&before.Settings==window.ReadDraft().Settings&&before.Profiles.SequenceEqual(window.ReadDraft().Profiles),"main-menu preview created a world/save or changed the draft");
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
        catch(Exception error){GD.PrintErr(error);GetTree().Quit(1);}
    }
    private async Task CheckCreationTabsAsync(CreateWorldWindow window)
    {
        InteractionAssert(Enumerable.Range(0,window.Tabs.GetTabCount()).Select(window.Tabs.GetTabTitle).SequenceEqual(new[]{"World","Models","Personality","Conversation"}),"creation tabs differ from the requested four sections");
        var original=window.ReadDraft();var world=_world;double time=_world.Time;int vocabulary=_world.Language.Count,saves=_library.List().Count;
        InteractionAssert(!window.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text is "Edit models" or "Edit creature guidance" or "Personality and starting needs"),"creation retained redundant navigation buttons");
        var p=original.Profiles.Select(p=>p with{ContextLength=8192,EnableThinking=true,ReasoningTokenBudget=4096,Temperature=.713f}).ToArray();
        window.ModelEditor.SetDraftProfiles(p);window.Tabs.CurrentTab=2;await InteractionWait(.03);
        var sliders=window.FindChildren("*","HSlider",true,false).OfType<HSlider>().Where(s=>s.Name!="Participants"&&s.Name!="Messages").ToArray();
        InteractionAssert(sliders.Length==9&&sliders.All(s=>s.MinValue==0&&s.MaxValue==1),"personality is not nine normalized sliders");
        sliders.Single(s=>s.Name=="Curiosity").Value=.91;
        var chosen=window.ReadDraft() with{Name="Creation UI setup"};window.ApplyDraft(chosen);
        window.Tabs.CurrentTab=0;P6Click(window,"Save setup");await InteractionWait(.03);
        window.ApplyDraft(chosen with{Settings=chosen.Settings with{Seed=77,PersonalityDefaults=chosen.Settings.PersonalityDefaults with{Curiosity=.1f}},Profiles=original.Profiles});
        P6Click(window,"Load setup");await InteractionWait(.03);var loaded=window.ReadDraft();
        InteractionAssert(loaded.Settings==chosen.Settings&&loaded.Profiles.SequenceEqual(chosen.Profiles)&&loaded.Settings.PersonalityDefaults.Curiosity==.91f,"setup buttons did not preserve all three settings sections");
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))
        {
            for(int i=0;i<3;i++){window.Tabs.CurrentTab=i;await InteractionWait(.05);await CaptureVisualAsync("new-world-"+i);}
        }
        // The text-only preview may run while this existing fixture world is paused;
        // its reference, clock, vocabulary and save library must remain unchanged.
        window.ApplyDraft(chosen with{Settings=chosen.Settings with{Mode="mock",VoiceVolume=.5f}});window.Tabs.CurrentTab=3;await InteractionWait(.03);
        var preview=window.Preview;var counts=preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().ToArray();counts.Single(s=>s.Name=="Participants").Value=3;counts.Single(s=>s.Name=="Messages").Value=2;
        InteractionAssert(preview.FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(b=>b.Text=="Sound").ButtonPressed,"preview sound was not enabled by default");
        P6Click(preview,"Test conversation");bool played=false;ulong deadline=Time.GetTicksMsec()+25000;
        while(preview.Busy&&Time.GetTicksMsec()<deadline){played|=preview.SoundPlaying;await InteractionWait(.025);}
        InteractionAssert(!preview.Busy&&preview.ChatRows==2&&played,"text-only chat failed to display two replies with synthesized audio");
        InteractionAssert(ReferenceEquals(world,_world)&&_world.Time==time&&_world.Language.Count==vocabulary&&_library.List().Count==saves&&_profiles.SequenceEqual(original.Profiles),"chat preview changed a live world, vocabulary, profiles or save library");
        InteractionAssert(!preview.FindChildren("*","FrongPortrait",true,false).Any(),"text-only chat rendered Frong entities");
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))await CaptureVisualAsync("conversation-chat");
        counts.Single(s=>s.Name=="Messages").Value=8;P6Click(preview,"Test conversation");await InteractionWait(.04);P6Click(preview,"Stop");
        await P6Until(()=>!preview.Busy,"chat stop did not drain its scheduler/audio");InteractionAssert(!preview.SoundPlaying&&!window.Tabs.IsTabDisabled(0),"stopping the preview left audio or settings locked");
        window.ApplyDraft(original);window.Tabs.CurrentTab=0;
        GD.Print("FRONGLET_CREATION_TABS_OK tabs=True embedded_models=True sliders=True complete_setup=True text_only=True audio=True stop=True preserved_world=True");
    }
}
