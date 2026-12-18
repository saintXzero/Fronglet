using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.UI;
using Godot;

namespace Fronglet.World;

/// <summary>Opt-in native route. _Ready arranges the existing isolated P6 mock fixture first.</summary>
public partial class FrongletApp
{
    private async Task RunPixelGuiRouteAsync()
    {
        if(_p6FixtureRoot==null||_defaults.Mode!="mock"||_library.List().Count!=0)throw new InvalidOperationException("Requires a clean disposable mock library.");
        var pixels=DisplayServer.GetName()!="headless";string root=Path.Combine(_p6FixtureRoot,"pixel-gui");Directory.CreateDirectory(root);
        List<string> stages=[];bool privateX=OS.GetCmdlineUserArgs().Contains("--pixel-gui-private-x11");
        if(privateX&&(DisplayServer.GetName()!="X11"||System.Environment.GetEnvironmentVariable("FRONGLET_DEDICATED_TEST_DISPLAY")!="1"))
            throw new InvalidOperationException("Physical-client capture requires a dedicated, empty X11 test display and explicit environment opt-in.");
        object Counts()=>new{nodes=(int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount),resources=(int)Performance.GetMonitor(Performance.Monitor.ObjectResourceCount),orphans=(int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount)};
        var initialCounts=Counts();int imageWidth=0,imageHeight=0;
        // A unique PNG can still be the wrong stage. Sample the *captured payload*: the
        // real terminal has a near-black green screen, unlike the faded/unobstructed world.
        void CheckBootPixels(string stage,Image frame)
        {
            if(stage!="08-actual-mock-boot")return;
            int darkPhosphor=0,total=0;
            for(int y=4;y<12;y++)for(int x=5;x<15;x++){
                var c=frame.GetPixel(frame.GetWidth()*x/20,frame.GetHeight()*y/16);total++;
                if(c.R<.2f&&c.G<.26f&&c.B<.21f&&c.G>c.R)darkPhosphor++;
            }
            InteractionAssert(darkPhosphor>=total*.65f,"CRT stage PNG contains the world, not the opaque terminal");
        }
        async Task Shot(string name)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(pixels)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var im=GetViewport().GetTexture().GetImage();
                if(im==null||im.IsEmpty())throw new IOException("Missing native viewport: "+name);
                if(privateX)
                {
                    // Only opt into this on a fresh isolated X server dedicated to this disposable fixture.
                    // Root viewport at 960×640 is 960×600 due to keep-aspect; do not resize it to invent pixels.
                    int screen=DisplayServer.WindowGetCurrentScreen();using var display=DisplayServer.ScreenGetImage(screen);
                    var client=new Rect2I(DisplayServer.WindowGetPosition()-DisplayServer.ScreenGetPosition(screen),DisplayServer.WindowGetSize());
                    if(display==null||display.IsEmpty()||!new Rect2I(Vector2I.Zero,display.GetSize()).Encloses(client))throw new IOException("Client outside private test screen.");
                    using var frame=display.GetRegion(client);imageWidth=frame.GetWidth();imageHeight=frame.GetHeight();
                    CheckBootPixels(name,frame);if(frame.SavePng(Path.Combine(root,name+".png"))!=Error.Ok)throw new IOException("Could not save private window pixels: "+name);
                }
                else{imageWidth=im.GetWidth();imageHeight=im.GetHeight();CheckBootPixels(name,im);if(im.SavePng(Path.Combine(root,name+".png"))!=Error.Ok)throw new IOException("Missing native frame: "+name);}
            }
            stages.Add(name);GD.Print("PIXEL_GUI_STAGE "+name);
        }
        bool Lazy()=>_world==null&&_entry==null&&!_modelReady&&_provider==null&&_cognition==null&&!LocalModelSetup.OwnedModelIds.Any()&&_worldBackendLock==null;
        InteractionAssert(Lazy(),"hub already holds a model, provider or simulation");
        await Shot("01-menu");P6Click(_hub,"New World");await InteractionWait(.05);
        var win=_hub.GetChildren().OfType<CreateWorldWindow>().Single();
        var original=win.ReadDraft();
        var profiles=original.Profiles.Select((p,i)=>p with{ApiModelId="probe-"+i+"-"+new string('x',72),EnableThinking=i==1,ReasoningTokenBudget=i==1?512:0}).ToArray();
        const string longName="Long meadow · Açúcar 舞 0123456789 0123456789 0123456789";
        win.ApplyDraft(original with{Name=longName,Settings=original.Settings with{Mode="mock",StartWithEgg=false,InitialPopulation=2,ReducedMotion=true},Profiles=profiles});
        InteractionAssert(Enumerable.Range(0,4).Select(win.Tabs.GetTabTitle).SequenceEqual(new[]{"World","Models","Personality","Conversation"}),"creation tab order");
        for(int i=0;i<4;i++){win.Tabs.CurrentTab=i;await Shot(new[]{"02-world-form","03-model-form","04-personality","05-preview-empty"}[i]);}
        var draft=win.ReadDraft();
        InteractionAssert(draft.Name==longName&&draft.Profiles.SequenceEqual(profiles)&&Lazy()&&_library.List().Count==0,"changing tabs mutated long name, exact API ID, Thinking or hub ownership");
        var preview=win.Preview;preview.FindChildren("*","HSlider",true,false).OfType<HSlider>().Single(s=>s.Name=="Messages").Value=2;
        P6Click(preview,"Test conversation");await P6Until(()=>!preview.Busy,"mock conversation didn't drain",35);
        InteractionAssert(preview.LastResult is {Mock:true,Accepted:2}&&preview.ChatRows==2&&!preview.ModelsRetained&&Lazy()&&_library.List().Count==0,"mock preview or zero-world boundary");
        await Shot("06-preview-result");P6Escape(win);await P6Until(()=>!IsInstanceValid(win),"creation Escape did not release modal");
        P6Click(_hub,"Settings");await P6Until(()=>IsInstanceValid(_settingsWindow),"settings");_settingsWindow!.SelectCategory(1);await Shot("07-graphics");
        P6Escape(_settingsWindow);await P6Until(()=>!IsInstanceValid(_settingsWindow),"settings Escape");
        P6Click(_hub,"New World");await InteractionWait(.06);win=_hub.GetChildren().OfType<CreateWorldWindow>().Single();
        // The instantaneous mock can normally finish and fade the actual Node between two
        // draw signals. Suspend only its Node-bound presentation tween, not a provider, the
        // SceneTree or the world. The following PNG must show the real mounted terminal.
        win.ApplyDraft(draft);ModelBootScreen? heldBoot=null;
        void ObserveBoot(Node node)
        {
            if(node is ModelBootScreen boot&&heldBoot==null){heldBoot=boot;boot.ProcessMode=ProcessModeEnum.Disabled;}
        }
        GetTree().NodeAdded+=ObserveBoot;P6Click(win,"Create world");
        bool sawBoot=false;ulong deadline=Time.GetTicksMsec()+30000;
        while((!_modelReady||_hubTransitionBusy||!sawBoot)&&Time.GetTicksMsec()<deadline)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(!sawBoot&&IsInstanceValid(_boot)&&_boot!.IsVisibleInTree())
            {
                InteractionAssert(!IsInstanceValid(win)||!win.Visible,"creation still visible over boot");
                InteractionAssert(heldBoot==_boot&&heldBoot!.Modulate.A>.96f,"capture missed the unmixed terminal");
                sawBoot=true;await Shot("08-actual-mock-boot");
                InteractionAssert(IsInstanceValid(heldBoot)&&heldBoot!.IsVisibleInTree()&&heldBoot.Modulate.A>.96f,"terminal faded before physical capture");
                heldBoot!.ProcessMode=ProcessModeEnum.Inherit;
            }
        }
        GetTree().NodeAdded-=ObserveBoot;
        InteractionAssert(sawBoot&&_modelReady&&_provider is MockInferenceProvider&&_library.List().Count==1&&_world!=null,"boot and mock world entry");
        await P6Until(()=>!IsInstanceValid(_boot),"loader did not release");var view=_view;var worldCounts=Counts();
        PauseForInterface();var actor=_world!.Creatures[0];var friend=_world.Creatures[1];_translation=true;view.TranslationEnabled=true;
        var center=(actor.Position+friend.Position)*.5f;
        var chat=new ConversationState(Guid.NewGuid(),actor.Id,friend.Id,_world.Time,center);_world.Conversations.Add(chat);
        const string full="I found the warm stone by the stream. The reeds bend toward the quiet side of the water, and I think that is where the small fish gather. Shall we walk there after the rain?";
        foreach(var line in new[]{(actor.Id,"Not in the history."),(friend.Id,"Was the stone warm?"),(actor.Id,full),(friend.Id,"We can meet by the low willow after the rain. I will bring a little bread.")}) chat.Lines.Add(new(line.Item1,line.Item2,_world.Time,Id:Guid.NewGuid()));
        _menu.Visible=false;_selected=actor.Id;view.Selected=actor.Id;_inspectorTab="journal";FocusFrongs();RebuildInspector();
        await P6Until(()=>view.RecentCaptionLines(actor.Id).Count==3,"display transcript missing");
        var exact=view.RecentCaptionLines(actor.Id);
        InteractionAssert(exact.Count==3&&exact[1].Text==full&&exact[1].SpeakerId==actor.Id&&exact[0].SpeakerId==friend.Id,"full latest-three attribution");
        await P6Until(()=>_inspectorContents.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains(full)),"long line not readable in open Events");
        var openLine=_inspectorContents.FindChildren("*","Label",true,false).OfType<Label>().Single(l=>l.Text.Contains(full));
        float inspectorTextPixels=openLine.GetThemeFontSize("font_size")*GetWindow().GetStretchTransform().Scale.X;
        if(pixels)InteractionAssert(inspectorTextPixels>=12.5f,"full speech below the native reading size");
        await Shot("09-world-events");_selected=null;view.Selected=null;RebuildInspector();await Shot("10-world-captions");
        InteractionAssert(view.DrawnCaptionCount>=3&&view.WidestCaptionPixels<=263,"compact caption bounds at camera zoom");
        float normalWidth=view.WidestCaptionPixels;
        _targetZoom=3.5f;_camera.Zoom=Vector2.One*_targetZoom;await InteractionWait(.1);await Shot("10b-close-captions");
        float closeWidth=view.WidestCaptionPixels;bool usedMesh=view.Hd2dActive&&view.Hd2dWorldNext;
        InteractionAssert(view.DrawnCaptionCount==3&&closeWidth<=263,"close-up captions grew with camera or lost a speaker");
        if(OS.GetCmdlineUserArgs().Contains("--hd2d-world-next")&&pixels)InteractionAssert(usedMesh,"mesh opt-in fell back");
        // Even when the camera moves first, the selected speaker can inspect their own
        // full output or a heard receipt, but must not receive someone else's unheard line.
        _selected=actor.Id;view.Selected=actor.Id;RebuildInspector();var priorCamera=_camera.Position;_camera.Position+=new Vector2(7000,7000);_camera.ResetSmoothing();_camera.ForceUpdateScroll();
        chat.Lines.Add(new(actor.Id,"Exact off-camera own output.",_world.Time+1,Id:Guid.NewGuid()));
        chat.Lines.Add(new(friend.Id,"Exact delivered response.",_world.Time+2,Id:Guid.NewGuid(),HeardBy:[actor.Id],Delivery:"delivered"));
        chat.Lines.Add(new(friend.Id,"Negative unheard control.",_world.Time+3,Id:Guid.NewGuid(),HeardBy:[friend.Id],Delivery:"delivered"));
        await P6Until(()=>view.RecentCaptionLines(actor.Id).Any(x=>x.Text=="Exact delivered response."),"offscreen receipt not retained");
        await P6Until(()=>_inspectorContents.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains("Exact delivered response.")),"open Events did not refresh after camera pan");
        var away=view.RecentCaptionLines(actor.Id);InteractionAssert(away.Any(x=>x.Text=="Exact off-camera own output.")&&!away.Any(x=>x.Text=="Negative unheard control.")&&view.DrawnCaptionCount==0,"offscreen audience or clamping regression");
        _selected=null;view.Selected=null;_camera.Position=priorCamera;_camera.ResetSmoothing();_camera.ForceUpdateScroll();
        _targetZoom=1.45f;_camera.Zoom=Vector2.One*_targetZoom;_world.Conversations.Remove(chat);P6Click(_gameUi,"≡  Menu");await Shot("11-pause");
        if(pixels)await CheckP6KeyboardAsync(); // Real input needs a focused native window.
        P6Click(_pauseActions,"Save/load");P6Click(_saveActions,"Save checkpoint");await P6Until(()=>!_saveBusy,"save checkpoint failed");
        var backup=_library.ListBackups(_entry!.Id).First();_world.Step(.5f,false);double unsaved=_world.Time;
        P6Click(_saveActions,"Previous saves");await P6Until(()=>GetChildren().OfType<Window>().Any(w=>w.Title=="Previous saves"&&w.FindChildren("*","Button",true,false).OfType<Button>().Any(b=>b.Text=="Restore")),"backup list");
        var chooser=GetChildren().OfType<Window>().Single(w=>w.Title=="Previous saves");await Shot("12-backups");
        chooser.FindChildren("*","Button",true,false).OfType<Button>().First(b=>b.Text=="Restore").EmitSignal(Button.SignalName.Pressed);
        await P6Until(()=>!IsInstanceValid(chooser)&&!_interfaceBusy&&_modelReady,"rollback");
        InteractionAssert(_paused&&_savePage&&_world.Time==backup.SimulationTime&&_library.ListBackups(_entry!.Id).First().SimulationTime==unsaved,"rollback/roll-forward");
        P6Click(_saveActions,"Back");P6Click(_pauseActions,"Save and return to main menu");
        await P6Until(()=>_world==null&&_hub.Visible&&!_interfaceBusy,"hub return");
        InteractionAssert(_cognition==null&&!_modelReady&&_worldBackendLock==null,"retained world backend");
        await Shot("13-returned-menu");
        string result=System.Text.Json.JsonSerializer.Serialize(new{mode="mock",nativePixels=pixels,width=DisplayServer.WindowGetSize().X,height=DisplayServer.WindowGetSize().Y,imageWidth,imageHeight,captureMethod=privateX?"dedicated X11 client rectangle":"Godot viewport",stages,realModelLoads=0,usedMesh,normalWidth,closeWidth,inspectorTextPixels,crtPixelGuard=pixels,offscreenAudience=true,lifecycle=new{initialHub=initialCounts,world=worldCounts,returnedHub=Counts()},
            evidence="Mock provider and empty owned-model set; not a network packet trace or hardware benchmark."},new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(Path.Combine(root,"receipt.json"),result);
        GD.Print("FRONGLET_PIXEL_GUI_ROUTE_OK frames="+(pixels?stages.Count:0)+" full_history=true rollback=true mock=true");
        P6Click(_hub,"Exit");await InteractionWait(30);throw new TimeoutException("Hub exit did not quit.");
    }
}
