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
        // Exercise the styles resolved by the real draft controls, not a detached palette.
        // RGB channels in these Theme colors are encoded sRGB; linearize before luminance.
        var skyControls=new Dictionary<string,double>();
        static double Y(Color c){static double Linear(double v)=>v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
        void Pair(string key,Color ink,Color background,double required){
            double a=Y(ink),b=Y(background);double ratio=(Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
            InteractionAssert(ink.A>=.99f&&background.A>=.99f&&ratio>=required,"faint "+key+" control cue: "+ratio);
            skyControls.Add(key,Math.Round(ratio,4));
        }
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
        object? noticeGlyphs=null;
        void CheckWorldNotice(string stage,Image frame)
        {
            if(stage!="09-world-events")return;
            var extent=GetViewport().GetVisibleRect().Size;
            float scale=Math.Min(frame.GetWidth()/extent.X,frame.GetHeight()/extent.Y);
            var border=((Vector2)frame.GetSize()-extent*scale)/2;
            var rect=_status.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,_status.Size);
            var lo=(Vector2I)(border+rect.Position*scale).Ceil();var hi=(Vector2I)(border+rect.End*scale).Floor();
            var box=new Rect2I(lo,hi-lo);InteractionAssert(box.HasArea()&&new Rect2I(Vector2I.Zero,frame.GetSize()).Encloses(box),"status label outside captured window: "+box+" frame="+frame.GetSize()+" canvas="+rect+" extent="+extent+" hud="+_gameUi.Size+" plate="+_noticePanel.GetGlobalRect());
            float nominal=_status.GetThemeFontSize("font_size")*scale;
            InteractionAssert(nominal>=13.3f&&!_noticePanel.GetGlobalRect().Intersects(_toolDock.GetGlobalRect()),"small status type or toolbar collision");
            InteractionAssert(_status.IsVisibleInTree()&&_status.AccessibilityName==_status.Text&&_status.TooltipText==_status.Text&&_status.Text.Contains("Açúcar"),"world status expired or lost full synthetic name");
            int tallest=0,run=0,occupied=0,paper=0;
            var warm=new Color(SkyPalette.Paper);
            for(int y=lo.Y;y<hi.Y;y++){
                int ink=0;
                for(int x=lo.X;x<hi.X;x++){
                    var c=frame.GetPixel(x,y);if(c.R<.42f&&c.G<.47f&&c.B<.52f)ink++;
                    if(Math.Abs(c.R8-warm.R8)<=8&&Math.Abs(c.G8-warm.G8)<=8&&Math.Abs(c.B8-warm.B8)<=8)paper++;
                }
                run=ink>=3?run+1:0;if(ink>=3)occupied++;
                tallest=Math.Max(tallest,run);
            }
            InteractionAssert(5*paper>=3*box.Size.X*box.Size.Y,"status paper missing from the actual capture: "+paper);
            InteractionAssert(tallest>=8&&tallest<=Mathf.CeilToInt(nominal)+3&&occupied<box.Size.Y,"world name strokes do not match readable type: "+tallest);
            noticeGlyphs=new{x=lo.X,y=lo.Y,w=box.Size.X,h=box.Size.Y,nominal,tallest,occupied,paper};
        }
        var captionGlyphProbes=new Dictionary<string,List<object>>();
        void CheckCaptionTails(string stage,Image frame)
        {
            if(stage is not ("10-world-captions" or "10b-close-captions"))return;
            var extent=_view.GetViewportRect().Size;
            float scale=Math.Min(frame.GetWidth()/extent.X,frame.GetHeight()/extent.Y);
            var border=((Vector2)frame.GetSize()-extent*scale)/2;
            var probes=new List<object>();int hinted=0,dotted=0;
            foreach(var (glyph,rect) in _view.CompactTailRegions()){
                // Sample pixel centers inside this particular ending glyph's advance, not
                // the whole word/line, outline or adjacent glyph. Half-open pixel bounds.
                var lo=(Vector2I)(border+rect.Position*scale-new Vector2(.5f,.5f)).Ceil();
                var hi=(Vector2I)(border+rect.End*scale-new Vector2(.5f,.5f)).Ceil();
                var box=new Rect2I(lo,hi-lo);int ink=0,paper=0;
                InteractionAssert(box.Size.X>=2&&box.Size.Y>=4&&new Rect2I(Vector2I.Zero,frame.GetSize()).Encloses(box),"caption tail exceeds actual image");
                for(int y=lo.Y;y<hi.Y;y++)for(int x=lo.X;x<hi.X;x++){
                    var px=frame.GetPixel(x,y);if(px.R<.62f&&px.G<.65f&&px.B<.67f)ink++;
                    if(px.R>.77f&&px.G>.73f&&px.B>.60f)paper++;
                }
                InteractionAssert(ink>=2&&paper>=2,"missing terminal "+glyph+" strokes: "+box+" "+ink+"/"+paper);
                if(glyph=="hint_final_s")hinted++;else dotted++;
                probes.Add(new{glyph,x=lo.X,y=lo.Y,w=box.Size.X,h=box.Size.Y,ink,paper});
            }
            InteractionAssert(hinted==2&&dotted==2,"expected two full Events hints and two visible ellipses");
            captionGlyphProbes.Add(stage,probes);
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
                    CheckBootPixels(name,frame);CheckWorldNotice(name,frame);CheckCaptionTails(name,frame);if(frame.SavePng(Path.Combine(root,name+".png"))!=Error.Ok)throw new IOException("Could not save private window pixels: "+name);
                }
                else{imageWidth=im.GetWidth();imageHeight=im.GetHeight();CheckBootPixels(name,im);CheckWorldNotice(name,im);CheckCaptionTails(name,im);if(im.SavePng(Path.Combine(root,name+".png"))!=Error.Ok)throw new IOException("Missing native frame: "+name);}
            }
            stages.Add(name);GD.Print("PIXEL_GUI_STAGE "+name);
        }
        bool Lazy()=>_world==null&&_entry==null&&!_modelReady&&_provider==null&&_cognition==null&&!LocalModelSetup.OwnedModelIds.Any()&&_worldBackendLock==null;
        InteractionAssert(Lazy(),"hub already holds a model, provider or simulation");
        await Shot("01-menu");P6Click(_hub,"New World");await InteractionWait(.05);
        var win=_hub.GetChildren().OfType<CreateWorldWindow>().Single();
        var original=win.ReadDraft();
        const string decisionGuidance="Observe the synthetic willow and remember its name.";
        const string socialGuidance="Use the synthetic meeting point by the meadow.";
        var profiles=original.Profiles.Select((p,i)=>p with{SystemPrompt=decisionGuidance,SocialPrompt=socialGuidance,Endpoint=$"http://127.0.0.1:{18341+i}/v1",ApiModelId="probe-"+i+"-"+new string('x',72),EnableThinking=i==1,ReasoningTokenBudget=i==1?512:0}).ToArray();
        const string longName="Long meadow · Açúcar 舞 0123456789 0123456789 0123456789";
        win.ApplyDraft(original with{Name=longName,Settings=original.Settings with{Mode="mock",StartWithEgg=false,InitialPopulation=2,ReducedMotion=true},Profiles=profiles});
        InteractionAssert(Enumerable.Range(0,4).Select(win.Tabs.GetTabTitle).SequenceEqual(new[]{"World","Models","Personality","Conversation"}),"creation tab order");
        for(int i=0;i<4;i++){win.Tabs.CurrentTab=i;await Shot(new[]{"02-world-form","03-model-form","04-personality","05-preview-empty"}[i]);}
        var nameField=win.FindChildren("*","LineEdit",true,false).OfType<LineEdit>().Single(e=>e.Name=="WorldName");
        var guidance=win.FindChildren("*","TextEdit",true,false).OfType<TextEdit>().First(e=>e.AccessibilityName=="Individual decision guidance");
        var disabledSetup=win.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="Load setup");
        InteractionAssert(disabledSetup.Disabled,"empty saved-setup decision no longer visibly disabled");
        void Selection(Control edit,string textKey,string spanKey){
            var fill=edit.GetThemeColor("selection_color");
            Pair(textKey,edit.GetThemeColor("font_selected_color"),fill,4.5);
            Pair(spanKey,fill,edit.GetThemeColor("background_color"),3);
        }
        Selection(nameField,"selectedNameText","nameSelectionAgainstField");
        Selection(guidance,"selectedGuidanceText","guidanceSelectionAgainstField");
        Pair("disabledSetupText",disabledSetup.GetThemeColor("font_disabled_color"),new Color(SkyPalette.DisabledFill),4.5);
        // A palette can be right on paper but use the wrong engine property. Confirm the
        // working selection and the actual read-only number in this fresh synthetic draft.
        win.Tabs.CurrentTab=0;await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        var egg=win.FindChildren("*","CheckBox",true,false).OfType<CheckBox>().Single(c=>c.Text=="Start with one egg");
        var adults=win.FindChildren("*","SpinBox",true,false).OfType<SpinBox>().Single(c=>c.AccessibilityName=="Adults (preview start)");
        var number=adults.GetLineEdit();
        var previousFocus=win.GuiGetFocusOwner();int oldCaret=nameField.CaretColumn;
        bool selected=nameField.HasSelection(),wasEgg=egg.ButtonPressed;
        int from=selected?nameField.GetSelectionFromColumn():0,to=selected?nameField.GetSelectionToColumn():0;
        async Task CropControl(Control field,string key)
        {
            if(!pixels)return;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var frame=win.GetTexture().GetImage();
            if(frame==null||frame.IsEmpty())throw new IOException("Missing embedded form pixels: "+key);
            var extent=win.GetVisibleRect().Size;
            var scale=(Vector2)frame.GetSize()/extent;
            var rect=field.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,field.Size);
            var at=(Vector2I)(rect.Position*scale).Round();var end=(Vector2I)(rect.End*scale).Round();
            var region=new Rect2I(at,end-at);
            InteractionAssert(region.Size.X>40&&region.Size.Y>12&&new Rect2I(Vector2I.Zero,frame.GetSize()).Encloses(region),"control left actual embedded window: "+key);
            using var strip=frame.GetRegion(region);
            if(strip.SavePng(Path.Combine(root,"cue-"+key+".png"))!=Error.Ok)throw new IOException(key);
        }
        nameField.Deselect();nameField.ReleaseFocus();nameField.CaretColumn=0;
        await CropControl(nameField,"name-rest");
        nameField.GrabFocus();nameField.CaretColumn=0;nameField.Select(0,4);
        InteractionAssert(nameField.HasSelection()&&nameField.GetSelectedText()=="Long","long-name control lost native selection");
        await CropControl(nameField,"name-selection");
        egg.ButtonPressed=true;
        InteractionAssert(!adults.Editable&&!number.Editable&&number.Text=="2","wrong disabled numeric control");
        Pair("uneditableAdultsText",number.GetThemeColor("font_uneditable_color"),new Color(SkyPalette.DisabledFill),4.5);
        await CropControl(number,"adults-readonly");
        egg.ButtonPressed=wasEgg;nameField.Deselect();nameField.CaretColumn=oldCaret;
        if(selected)nameField.Select(from,to);
        if(previousFocus!=null&&IsInstanceValid(previousFocus)&&previousFocus.IsVisibleInTree())previousFocus.GrabFocus();else nameField.ReleaseFocus();
        win.Tabs.CurrentTab=3;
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
        var transcript=_inspectorContents.FindChild("RecentSpeechTranscript",true,false);
        var visibleLines=transcript!.GetChildren().OfType<Label>().Where(l=>l.Visible).Select(l=>l.Text);
        var expectedLines=exact.Select(line=>_world.Creatures.Single(c=>c.Id==line.SpeakerId).Name+": "+line.Text);
        InteractionAssert(visibleLines.SequenceEqual(expectedLines),"Events did not retain all three exact attributed labels in order");
        var selectedTab=_inspectorContents.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="Events");
        InteractionAssert(selectedTab.AccessibilityDescription=="Current selection.","Events button has no independent current-state cue");
        float inspectorTextPixels=openLine.GetThemeFontSize("font_size")*GetWindow().GetStretchTransform().Scale.X;
        if(pixels)InteractionAssert(inspectorTextPixels>=12.5f,"full speech below the native reading size");
        Pair("transcriptAgainstPaper",openLine.GetThemeColor("font_color"),new Color(SkyPalette.Paper),4.5);
        string? originalBackupId=null;
        if(pixels)
        {
            // The entry toast can expire while a cold renderer warms up. Capture a
            // real checkpoint toast, but don't persist the artificial caption state.
            // SaveCurrentAsync captures on this thread before its background write.
            var originalSavedAt=_entry!.SavedUtc;
            InteractionAssert(_paused&&!_saveBusy&&_world.Conversations.Remove(chat),"fixture notice needs an idle paused world and its synthetic conversation");
            Task<bool> noticeSave;
            try{noticeSave=SaveCurrentAsync();}finally{_world.Conversations.Add(chat);}
            string expectedNotice="Saved "+longName+" · three previous saves retained";
            InteractionAssert(await noticeSave&&_status.Text==expectedNotice,"fixture checkpoint did not produce its full status");
            var initialPoint=_library.ListBackups(_entry!.Id).SingleOrDefault(b=>b.SavedUtc==originalSavedAt);
            InteractionAssert(initialPoint is {IsValid:true},"the original rollback point was not retained");
            originalBackupId=initialPoint!.BackupId;
            await P6Until(()=>_status.IsVisibleInTree()&&_status.AccessibilityName==expectedNotice,"fresh checkpoint status did not appear",10);
        }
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
        var backupRows=_library.ListBackups(_entry!.Id).ToArray();
        int restoreIndex=originalBackupId==null?0:Array.FindIndex(backupRows,b=>b.BackupId==originalBackupId);
        InteractionAssert(restoreIndex>=0&&restoreIndex<backupRows.Length&&backupRows[restoreIndex].IsValid,"intended rollback point not available");
        var backup=backupRows[restoreIndex];_world.Step(.5f,false);double unsaved=_world.Time;
        P6Click(_saveActions,"Previous saves");await P6Until(()=>GetChildren().OfType<Window>().Any(w=>w.Title=="Previous saves"&&w.FindChildren("*","Button",true,false).OfType<Button>().Count(b=>b.Text=="Restore")==backupRows.Length),"backup list");
        var chooser=GetChildren().OfType<Window>().Single(w=>w.Title=="Previous saves");await Shot("12-backups");
        var restore=chooser.FindChildren("*","Button",true,false).OfType<Button>().Where(b=>b.Text=="Restore").ElementAt(restoreIndex);
        InteractionAssert(!restore.Disabled,"intended rollback action is disabled");
        restore.EmitSignal(Button.SignalName.Pressed);
        string? RestoreError()=>IsInstanceValid(chooser)?chooser.FindChildren("*","Label",true,false).OfType<Label>().Select(l=>l.Text).FirstOrDefault(t=>t.StartsWith("Restore failed:",StringComparison.Ordinal)):null;
        await P6Until(()=>(!IsInstanceValid(chooser)&&!_interfaceBusy&&_modelReady)||RestoreError()!=null,"rollback");
        InteractionAssert(RestoreError()==null,RestoreError()??"rollback failed");
        InteractionAssert(_paused&&_savePage&&_world.Time==backup.SimulationTime&&_library.ListBackups(_entry!.Id).First().SimulationTime==unsaved,"rollback/roll-forward");
        P6Click(_saveActions,"Back");P6Click(_pauseActions,"Save and return to main menu");
        await P6Until(()=>_world==null&&_hub.Visible&&!_interfaceBusy,"hub return");
        InteractionAssert(_cognition==null&&!_modelReady&&_worldBackendLock==null,"retained world backend");
        await Shot("13-returned-menu");
        string result=System.Text.Json.JsonSerializer.Serialize(new{mode="mock",nativePixels=pixels,width=DisplayServer.WindowGetSize().X,height=DisplayServer.WindowGetSize().Y,imageWidth,imageHeight,captureMethod=privateX?"dedicated X11 client rectangle":"Godot viewport",stages,realModelLoads=0,usedMesh,normalWidth,closeWidth,inspectorTextPixels,skyControls,captionGlyphProbes,noticeGlyphs,crtPixelGuard=pixels,offscreenAudience=true,lifecycle=new{initialHub=initialCounts,world=worldCounts,returnedHub=Counts()},
            evidence="Mock provider and empty owned-model set; not a network packet trace or hardware benchmark."},new System.Text.Json.JsonSerializerOptions{WriteIndented=true});
        File.WriteAllText(Path.Combine(root,"receipt.json"),result);
        GD.Print("FRONGLET_PIXEL_GUI_ROUTE_OK frames="+(pixels?stages.Count:0)+" full_history=true rollback=true mock=true");
        P6Click(_hub,"Exit");await InteractionWait(30);throw new TimeoutException("Hub exit did not quit.");
    }
}
