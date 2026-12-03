using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private async Task CaptureVisualAsync(string name)
    {
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var stage=OS.GetCmdlineUserArgs().Contains("--capture-p6")?"p6-interface-2026-11-30":OS.GetCmdlineUserArgs().Contains("--capture-p5")?"p5-settlement-2026-11-30":OS.GetCmdlineUserArgs().Contains("--p4-acceptance-repair-review")?"p4-acceptance-repair-2026-11-30":OS.GetCmdlineUserArgs().Contains("--capture-p4-review")?"p4-review-2026-11-30":OS.GetCmdlineUserArgs().Contains("--p2-repair-review")?"p2-repair-review-2026-11-30":OS.GetCmdlineUserArgs().Contains("--p2-review")?"p2-review-2026-11-30":OS.GetCmdlineUserArgs().Contains("--backend-review-smoke")?"backend-review-2026-11-30":OS.GetCmdlineUserArgs().Contains("--capture-conversation-repair")?"coda-repair-2026-11-30":OS.GetCmdlineUserArgs().Contains("--capture-cognition")?"cognition-v002":OS.GetCmdlineUserArgs().Contains("--capture-before")?"before":"after";
        if(OS.GetCmdlineUserArgs().Contains("--release-v003-review"))stage="v003-release-2026-11-30";
        if(OS.GetCmdlineUserArgs().Contains("--vivi-before"))stage="vivi-before-2026-12-01";
        if(OS.GetCmdlineUserArgs().Contains("--vivi-after"))stage="vivi-after-2026-12-01";
        if(OS.GetCmdlineUserArgs().Contains("--vivi-p1"))stage="vivi-p1-2026-12-01";
        if(OS.GetCmdlineUserArgs().Contains("--creation-ui-capture"))stage=OS.GetCmdlineUserArgs().Contains("--creation-before")?"creation-before-2026-12-02":"creation-after-2026-12-03";
        if(OS.GetCmdlineUserArgs().Contains("--dialogue-efficiency-capture"))stage="dialogue-efficiency-2026-12-03";
        if(OS.GetCmdlineUserArgs().Contains("--capture-vivi-hd2d"))stage="hd2d-review-2026-12-03";
        var size=DisplayServer.WindowGetSize();string folder=OS.GetCmdlineUserArgs().Contains("--capture-hall-planning")?Path.Combine(_p6FixtureRoot!, $"captures-{size.X}x{size.Y}"):ProjectSettings.GlobalizePath($"res://reports/visuals/overhaul/{stage}-{size.X}x{size.Y}");Directory.CreateDirectory(folder);
        using var shot=GetViewport().GetTexture().GetImage();var error=shot.SavePng(Path.Combine(folder,name+".png"));if(error!=Error.Ok)throw new IOException(error.ToString());
        GD.Print("FRONGLET_CAPTURE "+Path.Combine(folder,name+".png"));
    }
    private async Task RunVisualCaptureAsync()
    {
        if(OS.GetCmdlineUserArgs().Contains("--capture-hall-planning")){await CaptureHallPlanningAsync();return;}
        if(OS.GetCmdlineUserArgs().Contains("--capture-dialogue-efficiency"))
        {
            _paused=true;_world.CancelCognition();_view.TranslationEnabled=true;_menu.Visible=false;
            var a=_world.Creatures[0];var b=_world.Creatures[1];var session=new ConversationState(Guid.NewGuid(),a.Id,b.Id,_world.Time,a.Position);_world.Conversations.Add(session);
            foreach(var pair in new[]{(a,"I would like to make a fishing rod so we can gather food together. I have not made one before, so I would need to learn how first."),(b,"I can come with you after I have eaten. Would you rather look for berries now, or ask someone how to make a rod?"),(a,"Let us find berries first. I will gather enough for both of us and come back here, then we can decide what to do next.")})session.Lines.Add(new(pair.Item1.Id,pair.Item2,_world.Time,Id:Guid.NewGuid()));
            _camera.Position=PixelWorld.ToScreen(new(a.Position.X,a.Position.Y))-new Vector2(0,55);_camera.ResetSmoothing();_targetZoom=1.45f;_camera.Zoom=Vector2.One*_targetZoom;
            await InteractionWait(.6);await CaptureVisualAsync("complete-dialogue");GD.Print("FRONGLET_DIALOGUE_CAPTURE_OK scripted=True");GetTree().Quit();return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--capture-vivi-hd2d")){await CaptureHd2dReviewAsync();return;}
        if(OS.GetCmdlineUserArgs().Contains("--capture-vivi")){await CaptureViviReviewAsync();return;}
        if(OS.GetCmdlineUserArgs().Contains("--capture-p5")){await CaptureSettlementAsync();return;}
        if(OS.GetCmdlineUserArgs().Contains("--capture-conversation-repair")){await CaptureConversationRepairAsync();return;}
        _paused=true;_world.CancelCognition();_translation=true;_view.TranslationEnabled=true;
        foreach(string kind in SimulationWorld.BuildingKinds)
        {
            var at=_world.Terrain.Plots.OrderBy(p=>System.Numerics.Vector2.DistanceSquared(p.Center,new(730,440))).FirstOrDefault(p=>_world.CanPlaceBuilding(kind,p.Center));
            _world.PlaceBuilding(kind,at.Center);
        }
        _camera.Position=PixelWorld.ToScreen(new(790,490));_camera.ResetSmoothing();
        foreach(var pair in new[]{("world-wide",.8f),("world-normal",1.45f),("world-close",2.7f)})
        {_targetZoom=pair.Item2;_camera.Zoom=Vector2.One*_targetZoom;await InteractionWait(.2);await CaptureVisualAsync(pair.Item1);}
        _targetZoom=1.45f;_camera.Zoom=Vector2.One*_targetZoom;_selected=_world.Creatures[0].Id;_view.Selected=_selected;RebuildInspector();await CaptureVisualAsync("inspector");
        _settings=_world.Settings with{DevMode=true};_world.UpdatePreferences(_settings);UpdateDeveloperControl();ShowDeveloper(_world.Creatures[0]);await InteractionWait(.1);await CaptureVisualAsync("developer-editor");_developerWindow!.QueueFree();await InteractionWait(.05);_settings=_world.Settings with{DevMode=false};_world.UpdatePreferences(_settings);
        _selected=null;RebuildInspector();ShowTools("inventory");await CaptureVisualAsync("inventory");CloseTools();
        await RunUiVisualCaptureAsync();ShowSettings();await InteractionWait(.15);await CaptureVisualAsync("reference-settings");foreach(var window in GetChildren().OfType<Fronglet.UI.SettingsWindow>())window.QueueFree();await InteractionWait(.05);
        _menu.Visible=false;_selected=null;RebuildInspector();var first=_world.Creatures[0];var second=_world.Creatures[1];
        var dialogue=new ConversationState(Guid.NewGuid(),first.Id,second.Id,_world.Time,first.Position);_world.Conversations.Add(dialogue);
        dialogue.Lines.Add(new(first.Id,"What do you enjoy doing?",_world.Time,Id:Guid.NewGuid()));dialogue.Lines.Add(new(second.Id,"I want to try fishing with you.",_world.Time,Id:Guid.NewGuid()));dialogue.Lines.Add(new(first.Id,"Let's ask someone how to make a rod.",_world.Time,Id:Guid.NewGuid()));
        _camera.Position=PixelWorld.ToScreen(new(first.Position.X,first.Position.Y))-new Vector2(0,55);_camera.ResetSmoothing();
        foreach(var zoom in new[]{1.1f,2.1f}){_targetZoom=zoom;_camera.Zoom=Vector2.One*zoom;await InteractionWait(.35);await CaptureVisualAsync(zoom<2?"dialogue-history-wide":"dialogue-history-close");}
        _world.Conversations.Remove(dialogue);await CaptureConversationEvidenceAsync();
        var eggSession=await Task.Run(()=>_library.Create("A new beginning",_settings with{StartWithEgg=true},_profiles));await OpenSessionAsync(eggSession);_paused=true;var egg=_world.Eggs.Single();_selectedEgg=egg.Id;_view.SelectedEgg=egg.Id;_camera.Position=PixelWorld.ToScreen(new(egg.Position.X,egg.Position.Y));_camera.ResetSmoothing();RebuildInspector();await CaptureVisualAsync("egg-care");
        foreach(string care in new[]{"feed","clean","play","warm"})_world.CareEgg(egg.Id,care);for(int i=0;i<80;i++)_world.Step(1);await InteractionWait(.4);await CaptureVisualAsync("hatched-juvenile");
        GD.Print("FRONGLET_VISUAL_CAPTURE_OK");GetTree().Quit();
    }
}
