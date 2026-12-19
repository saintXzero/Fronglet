using Godot;
using Fronglet.UI;
using Fronglet.Inference;
using Fronglet.Simulation;
using Fronglet.Navigation;
namespace Fronglet.World;

public partial class FrongletApp
{
    private GraphicsMemoryOverlay _graphicsMemory=null!;
    private PanelContainer _toolPanel=null!,_inspector=null!,_noticePanel=null!;
    private VBoxContainer _toolContents=null!,_inspectorContents=null!;
    private Guid? _selectedBuilding,_relationship;
    private string _inspectorTab="overview",_openTools="",_lastNotice="";
    private string _basketCategory="food";
    private ulong _noticeAt;
    private Label? _liveDetails;private PersonalPlan? _shownPlan;private HallProvisionPlan? _shownHallProvision;
    private ProgressBar? _needHealth,_needFood,_needEnergy;
    private ToolbarIcon _timeIcon=null!;private PanelContainer _toolDock=null!;
    private readonly Dictionary<string,ToolbarIcon> _toolbar=[];
    private static void Clear(Control parent){foreach(Node child in parent.GetChildren()){parent.RemoveChild(child);child.QueueFree();}}
    private void BuildGameUi()
    {
        _gameUi=new Control{MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false,Theme=GameUi.CreateTheme()};_hud.AddChild(_gameUi);_gameUi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var menu=GameUi.Button("≡  Menu",ToggleMenu);menu.AccessibilityName="Pause menu";menu.TooltipText="Pause menu (Esc)";_gameUi.AddChild(menu);
        menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);menu.OffsetLeft=-120;menu.OffsetRight=-16;menu.OffsetTop=16;menu.OffsetBottom=54;
        var toolbar=_toolDock=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Cloud);_gameUi.AddChild(toolbar);
        toolbar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);toolbar.OffsetLeft=-175;toolbar.OffsetRight=175;toolbar.OffsetTop=-92;toolbar.OffsetBottom=-12;
        var row=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center};row.AddThemeConstantOverride("separation",4);toolbar.AddChild(row);
        foreach(var pair in new[]{("time","Time · pause and speed"),("tools","World · trees, land and translation"),("hand","Hand · pick up, drop or use a tool"),("inventory","Items · unlimited observer offerings"),("buildings","Build · homes and places to work")})
        {string name=pair.Item1;var icon=new ToolbarIcon{Icon=name,TooltipText=pair.Item2};if(name=="time")_timeIcon=icon;_toolbar[name]=icon;icon.Pressed+=()=>ShowTools(name);row.AddChild(icon);}
        _noticePanel=GameUi.Panel(new(969,792),new(447,82),SkyPalette.Paper);_noticePanel.MouseFilter=Control.MouseFilterEnum.Pass;_gameUi.AddChild(_noticePanel);
        _status=GameUi.Label("",14);_status.MouseFilter=Control.MouseFilterEnum.Pass;_status.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        _status.SizeFlagsVertical=Control.SizeFlags.ExpandFill;_status.ClipText=true;_status.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;_status.VerticalAlignment=VerticalAlignment.Center;_noticePanel.AddChild(_status);
        _toolPanel=GameUi.Panel(new(508,410),new(424,365));_toolPanel.Visible=false;_gameUi.AddChild(_toolPanel);_toolContents=new VBoxContainer();_toolContents.AddThemeConstantOverride("separation",8);_toolPanel.AddChild(_toolContents);
        _inspector=GameUi.Panel(new(20,420),new(421,456));_inspector.Visible=false;_gameUi.AddChild(_inspector);
        var scroll=new ScrollContainer{CustomMinimumSize=new(390,340),FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};_inspector.AddChild(scroll);_inspectorContents=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_inspectorContents.AddThemeConstantOverride("separation",10);scroll.AddChild(_inspectorContents);
        _diagnostics=GameUi.Label("",13);_diagnostics.AddThemeStyleboxOverride("normal",PixelSkin.Frame(SkyPalette.Cloud,"well",8,5));_diagnostics.Position=new(20,140);_diagnostics.Visible=false;_gameUi.AddChild(_diagnostics);_graphicsMemory=new GraphicsMemoryOverlay{Position=new(20,20),Visible=false};
        // This optional readout supplies its own legacy dark plate in _Ready. Retain the readout
        // and its sampling/visibility rules; replace only that panel once at the HUD mount.
        _graphicsMemory.Ready+=()=>_graphicsMemory.AddThemeStyleboxOverride("panel",PixelSkin.Frame(SkyPalette.Cloud,"well",10,7));_gameUi.AddChild(_graphicsMemory);BuildPauseMenu();
        _gameUi.Resized+=FitHud;var root=GetTree().Root;root.SizeChanged+=FitHud;
        _gameUi.TreeExiting+=()=>root.SizeChanged-=FitHud;FitHud();
    }
    private void FitHud()
    {
        var size=_gameUi.Size;if(size.X<=0||size.Y<=0)return;
        // Dock remains centred across aspect ratios; keep the toast out of its hit area.
        bool narrow=size.X<1160;float scale=Math.Max(.05f,GetWindow().GetStretchTransform().Scale.X);bool compact=scale<.85f;
        int point=Math.Clamp(Mathf.CeilToInt(13.5f/scale),14,23),lines=compact?3:2;
        _status.AddThemeFontSizeOverride("font_size",point);_status.MaxLinesVisible=lines;
        float width=narrow?280:Math.Min(compact?426:380,Mathf.Floor((size.X-380)/2)-32);
        float height=Mathf.Ceil(lines*GameUi.Font.GetHeight(point)+(lines-1)*Math.Max(0,_status.GetThemeConstant("line_spacing"))+20);
        _noticePanel.Size=new(width,height);_noticePanel.Position=new(Mathf.Floor(size.X-width-16),narrow?68:Mathf.Floor(size.Y-height-12));
        _inspector.Size=new(420,Math.Clamp(size.Y-160,390,454));_inspector.Position=new(14,Mathf.Floor(size.Y-_inspector.Size.Y-(narrow?102:16)));
        if(_toolPanel.Visible)PositionToolPalette();
    }
    private VBoxContainer _pauseActions=null!,_saveActions=null!;
    private bool _savePage;
    private void BuildPauseMenu()
    {
        var shade=new ColorRect{Color=new Color(SkyPalette.Sky,.64f)};_gameUi.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);_menu=shade;
        var center=new CenterContainer();shade.AddChild(center);center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Cloud);center.AddChild(panel);
        var box=new VBoxContainer{CustomMinimumSize=new(390,0)};box.AddThemeConstantOverride("separation",8);panel.AddChild(box);
        var heading=new HBoxContainer();heading.AddThemeConstantOverride("separation",8);heading.AddChild(new FieldMark());heading.AddChild(GameUi.Label(PauseMenuContract.Heading,28));box.AddChild(heading);_menuMode=GameUi.Label("",14,GameUi.Muted);_menuMode.AutowrapMode=TextServer.AutowrapMode.WordSmart;_menuMode.CustomMinimumSize=new(0,35);box.AddChild(_menuMode);
        _pauseActions=new VBoxContainer();_pauseActions.AddThemeConstantOverride("separation",10);box.AddChild(_pauseActions);
        foreach(var item in PauseMenuContract.Primary)
        {
            Action handler=item.Command switch
            {
                PauseCommand.Resume=>StartWorld,
                PauseCommand.Saves=>()=>{if(!MenuOperationBusy&&!HasPauseChild)SetSavePage(true);},
                PauseCommand.Settings=>()=>{if(!HasPauseChild)ShowSettings();},
                PauseCommand.SaveAndReturn=>ReturnToHub,
                PauseCommand.SaveAndExit=>()=>{if(!MenuOperationBusy&&!HasPauseChild)RequestExit();},
                _=>throw new InvalidOperationException("Unknown pause action")
            };
            var button=GameUi.Button(item.Caption,handler,item.Command==PauseCommand.Resume);
            button.Icon=GameIcons.Ui(item.Command switch{PauseCommand.Resume=>"play",PauseCommand.Saves=>"save",PauseCommand.Settings=>"settings",PauseCommand.SaveAndReturn=>"world",_=>"exit"});
            button.ExpandIcon=true;button.AddThemeConstantOverride("icon_max_width",16);button.IconAlignment=HorizontalAlignment.Left;
            _pauseActions.AddChild(button);if(item.Command==PauseCommand.Resume)_enterButton=button;
        }
        foreach(var button in _pauseActions.GetChildren().OfType<Button>()){button.CustomMinimumSize=new(0,40);button.FocusMode=Control.FocusModeEnum.All;}
        _saveActions=new VBoxContainer();_saveActions.AddThemeConstantOverride("separation",10);box.AddChild(_saveActions);
        _saveActions.AddChild(GameUi.Label("Save/load",24));
        _saveActions.AddChild(GameUi.Button("Save checkpoint",()=>{if(!MenuOperationBusy)SaveWorld();},true));
        _saveActions.AddChild(GameUi.Button("Previous saves",()=>{if(!MenuOperationBusy&&_entry!=null)ShowBackups(_entry.Id);}));
        var libraryNote=GameUi.Label("To load a different world, save and return to the main menu first.",14,GameUi.Muted);libraryNote.AutowrapMode=TextServer.AutowrapMode.WordSmart;_saveActions.AddChild(libraryNote);
        _saveActions.AddChild(GameUi.Button("Save and return to main menu",ReturnToHub));
        _saveActions.AddChild(GameUi.Button("Back",()=>{if(!MenuOperationBusy)SetSavePage(false);}));
        foreach(var button in _saveActions.GetChildren().OfType<Button>())button.FocusMode=Control.FocusModeEnum.All;
        void Trap(VBoxContainer controls){var all=controls.GetChildren().OfType<Button>().ToArray();if(all.Length<2)return;all[0].FocusPrevious=all[0].GetPathTo(all[^1]);all[^1].FocusNext=all[^1].GetPathTo(all[0]);}
        Trap(_pauseActions);Trap(_saveActions);SetSavePage(false);
        box.AddChild(GameUi.Label("Fronglet v"+ProjectSettings.GetSetting("application/config/version","0.01").AsString()+" · Three previous saves per world",13,GameUi.Muted));
    }
    private void SetSavePage(bool open){_savePage=open;_pauseActions.Visible=!open;_saveActions.Visible=open;if(_menu.IsVisibleInTree()){if(open)_saveActions.GetChildren().OfType<Button>().First().GrabFocus();else _enterButton.GrabFocus();}}
    private bool _interfaceBusy;
    private bool MenuOperationBusy=>_hubTransitionBusy||_interfaceBusy||_saveBusy||_closing||_bootStop!=null||_benchmarkOpen||_calibrationOpen||IsInstanceValid(_labWindow);
    private void PauseForInterface(){_paused=true;_menu.Visible=true;_voices.SetPresentationPaused(true);EndPickup();CloseTools();}
    private void CloseTools(){_toolPanel.Visible=false;_openTools="";}
    private void ShowTools(string name)
    {
        if(_menu.Visible)return;if(_openTools==name){CloseTools();return;}_openTools=name;_toolPanel.Visible=true;Clear(_toolContents);
        void Choice(string text,Action action)=>_toolContents.AddChild(GameUi.Button(text,()=>{action();CloseTools();}));
        _toolContents.AddChild(GameUi.Eyebrow(name switch{"inventory"=>"The observer's basket","buildings"=>"Make room for their lives","hand"=>"A gentle hand · or otherwise",_=>"A little help from above"}));
        _toolContents.AddChild(GameUi.Label(name switch{"time"=>"Passing time","tools"=>"Tend the island","hand"=>"Your touch","inventory"=>"Offer something","buildings"=>"Places to belong",_=>name},24));
        switch(name)
        {
            case "time":
                _toolContents.AddChild(GameUi.Label($"Day {_world.DayNumber}   {_world.ClockMinutes/60:00}:{_world.ClockMinutes%60:00}",17,GameUi.Teal));Choice(_paused?"▶  Let time pass":"Ⅱ  Pause the world",()=>_paused=!_paused);
                var speeds=new HBoxContainer();speeds.AddThemeConstantOverride("separation",8);_toolContents.AddChild(speeds);foreach(float speed in new[]{1f,2f,4f}){var button=GameUi.Button(speed+"×",()=>{_speed=speed;_paused=false;CloseTools();},_speed==speed);PixelForms.Current(button,_speed==speed);button.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;speeds.AddChild(button);}break;
            case "tools":
                var worldTools=new GridContainer{Columns=3};_toolContents.AddChild(worldTools);
                void Tool(string glyph,string caption,string detail,Action action){var tile=new ActionTile{Glyph=glyph,Caption=caption,Detail=detail,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};tile.Pressed+=()=>{action();CloseTools();};worldTools.AddChild(tile);}
                Tool("tree","Timber","Mark trees",()=>SetTool("trees"));Tool("east","Grow east","Add land",()=>ExpandWorld(true));Tool("south","Grow south","Add land",()=>ExpandWorld(false));Tool("grid","Plots",_view.ShowGrid?"Visible":"Hidden",()=>_view.ShowGrid=!_view.ShowGrid);Tool("translate","Translate",_translation?"On":"Off",()=>{_translation=!_translation;_view.TranslationEnabled=_translation;RebuildInspector();});Tool("focus","Find Frongs","Recenter",FocusFrongs);break;
            case "hand":
                var touches=new HBoxContainer();touches.AddThemeConstantOverride("separation",8);_toolContents.AddChild(touches);foreach(var pair in new[]{("hand","Carry","Lift & drop"),("knife","Knife","Wound a Frong")}){var selected=pair;var tile=new ActionTile{Glyph=pair.Item1,Caption=pair.Item2,Detail=pair.Item3,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};tile.Pressed+=()=>{SetTool(selected.Item1);CloseTools();};touches.AddChild(tile);}_toolContents.AddChild(GameUi.Label("Drag empty ground to pan. Click outside to deselect.",12,GameUi.Muted));break;
            case "inventory":
                _toolContents.AddChild(GameUi.Label("Unlimited offerings · their belongings stay their own.",12,GameUi.Muted));
                var categories=new HBoxContainer();categories.AddThemeConstantOverride("separation",6);_toolContents.AddChild(categories);
                foreach(string category in new[]{"food","tools","resources"}){string selected=category;var categoryButton=GameUi.Button(char.ToUpper(category[0])+category[1..],()=>{_basketCategory=selected;_openTools="";ShowTools("inventory");},_basketCategory==category);PixelForms.Current(categoryButton,_basketCategory==category);categoryButton.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;categoryButton.AddThemeFontSizeOverride("font_size",12);categories.AddChild(categoryButton);}
                var grid=new GridContainer{Columns=3,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_toolContents.AddChild(grid);
                string[] offerings=_basketCategory switch{"tools"=>["axe","knife","weapon","fishing_rod"],"resources"=>["timber","stone"],_=>SimulationWorld.FoodTypes};
                foreach(string offering in offerings){string kind=offering;var tile=new ItemTile{Kind=kind,Quantity="∞",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};tile.TooltipText="Offer "+kind.Replace('_',' ')+" on clear land. Your basket is unlimited.";tile.Pressed+=()=>{_foodKind=kind;SetTool(SimulationWorld.FoodTypes.Contains(kind)?"food":"item");CloseTools();};grid.AddChild(tile);}break;
            case "buildings":
                var places=new GridContainer{Columns=3};_toolContents.AddChild(places);foreach(string building in SimulationWorld.BuildingKinds){string kind=building;var tile=new ActionTile{Glyph=kind,Caption=char.ToUpper(kind[0])+kind[1..],Detail=kind=="house"?"Sleep":kind=="workshop"?"Craft":"Fish & cook",SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};tile.Pressed+=()=>{SetTool(kind);CloseTools();};places.AddChild(tile);}
                _toolContents.AddChild(GameUi.Label("Supplies are unlimited. Click a finished place\nwith the hand to assign residents or work.",12,GameUi.Muted));break;
        }
        _toolPanel.CustomMinimumSize=new(424,0);_toolPanel.Size=new(424,0);_toolPanel.ResetSize();CallDeferred(MethodName.PositionToolPalette);
    }
    private void PositionToolPalette()=>_toolPanel.Position=new(Mathf.Floor((_gameUi.Size.X-_toolPanel.Size.X)/2),Math.Max(42,Mathf.Floor(_toolDock.Position.Y-8-_toolPanel.Size.Y)));
    private void RebuildInspector()
    {
        Clear(_inspectorContents);_liveDetails=null;_settlementDetails=null;_needHealth=_needFood=_needEnergy=null;if(TryBuildEggInspector())return;var f=_world?.Creatures.Find(f=>f.Id==_selected);var b=_world?.Buildings.Find(b=>b.Id==_selectedBuilding);var site=_world?.ConstructionSites.FirstOrDefault(s=>s.Id==_selectedBuilding&&s.Status=="active");_inspector.Visible=f!=null||b!=null||site!=null;if(!_inspector.Visible)return;if(b!=null){BuildBuildingInspector(b);return;}if(site!=null){BuildSiteInspector(site);return;}
        var header=new HBoxContainer();header.AddThemeConstantOverride("separation",12);header.AddChild(new FrongPortrait{Species=f!.Species,Hurt=f.Bleeding>0||f.IsDead});var identity=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};identity.AddChild(GameUi.Eyebrow(f.Species+" Frong"));var name=GameUi.Label(f.Name,23);name.AutowrapMode=TextServer.AutowrapMode.WordSmart;identity.AddChild(name);identity.AddChild(GameUi.Label(f.IsDead?"Remembered":f.Held?"In your hands":f.Action.Replace('_',' '),13,GameUi.Muted));header.AddChild(identity);_inspectorContents.AddChild(header);
        bool compactTabs=GetWindow().GetStretchTransform().Scale.X<.85f;
        var tabs=new GridContainer{Columns=compactTabs?3:4};tabs.AddThemeConstantOverride("h_separation",4);_inspectorContents.AddChild(tabs);
        foreach(var tab in new[]{("overview","Life"),("relationships","Bonds"),("inventory","Items"),("mind","Mind"),("planning","Planning"),("journal","Events"),("work","Work")}){string current=tab.Item1;var button=GameUi.Button(tab.Item2,()=>{_inspectorTab=current;RebuildInspector();},_inspectorTab==current);PixelForms.Current(button,_inspectorTab==current);button.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;button.AddThemeFontSizeOverride("font_size",compactTabs?18:16);button.Icon=GameIcons.Get(current);button.ExpandIcon=true;button.AddThemeConstantOverride("icon_max_width",16);tabs.AddChild(button);}
        switch(_inspectorTab)
        {
            case "overview":
                var needs=new HBoxContainer();needs.AddThemeConstantOverride("separation",8);_inspectorContents.AddChild(needs);_needHealth=Need(needs,"HEALTH",PixelForms.UmberInk);_needFood=Need(needs,"FED",PixelForms.MossInk);_needEnergy=Need(needs,"RESTED",SkyPalette.Focus);
                _liveDetails=GameUi.Label("",14);_liveDetails.AutowrapMode=TextServer.AutowrapMode.WordSmart;_liveDetails.CustomMinimumSize=new(365,60);_inspectorContents.AddChild(_liveDetails);
                if(!f.IsDead){var care=new HBoxContainer();_inspectorContents.AddChild(care);foreach(string kind in new[]{"feed","clean","play"}){string action=kind;care.AddChild(GameUi.Button(char.ToUpper(kind[0])+kind[1..],()=>{_world!.CareFrong(f.Id,action);RebuildInspector();}));}}
                if(f.LastSpeech is {} speech&&f.SpeechUntil>_world!.Time){var speaking=GameUi.Panel(Vector2.Zero,new(0,0),SkyPalette.Paper);_inspectorContents.AddChild(speaking);var line=GameUi.Label(_translation?"“"+speech+"”":"mrr-iaow?",14,GameUi.Teal);line.AutowrapMode=TextServer.AutowrapMode.WordSmart;line.CustomMinimumSize=new(340,0);speaking.AddChild(line);}
                AddEggVisitorControl(f);
                _inspectorContents.AddChild(GameUi.Eyebrow("A moment remembered"));if(f.Memories.Count==0)AddWrapped("A quiet beginning. There are stories still to make.",13);foreach(var memory in f.Memories.TakeLast(2).Reverse())AddWrapped(_translation?memory.Text:"A memory · turn Translation on to read it.",13);break;
            case "relationships":
                BuildInfluenceTree(f);
                AddWrapped("Their own knowledge · hearing a report does not confirm a death.",12);
                if(f.Relationships.Count==0&&f.Beliefs.Count==0)AddWrapped("A world full of strangers, for now. Conversations turn faces into friends.");
                foreach(var id in f.Relationships.Keys.Concat(f.Beliefs.Keys).Distinct().OrderByDescending(id=>f.Relationships.GetValueOrDefault(id,50)))
                {
                    var other=_world!.Creatures.Find(o=>o.Id==id);var belief=f.Beliefs.GetValueOrDefault(id);
                    string status=belief==null?"unknown":belief.Status=="alive"?"last seen alive":belief.Confirmed?"dead · confirmed":"dead · reported";
                    var peer=GameUi.Button((other?.Name??"Unfamiliar Frong")+$"   {f.Relationships.GetValueOrDefault(id,50):0}/100 · "+status,()=>{_relationship=id;RebuildInspector();},_relationship==id);_inspectorContents.AddChild(PixelForms.Current(peer,_relationship==id));
                }
                if(_relationship is {} partner){AddWrapped(_world!.BeliefSummary(f,partner),13);foreach(var memory in f.Memories.Where(m=>m.OtherId==partner).TakeLast(8).Reverse())AddWrapped(_translation?memory.Text:"A shared memory · turn Translation on to read it.",13);}break;
            case "inventory":BuildPersonalInventory(f);break;
            case "mind":BuildMindInspector(f);break;
            case "planning":
                var hallPlan=_world!.HallProvisionFor(f.Id);_shownHallProvision=hallPlan;
                if(hallPlan!=null)
                {
                    AddWrapped("Hall food delivery: "+hallPlan.Status,14);AddWrapped(hallPlan.Note,13);
                    foreach(var step in new[]{("gather","Gather actual food"),("return","Return to the hall"),("deposit","Deposit owned portions")})AddWrapped((hallPlan.Phase==step.Item1?"-> ":"- ")+step.Item2,13);
                    AddWrapped($"Gathered {hallPlan.Gathered} / retained for meals {hallPlan.Eaten} / deposited {hallPlan.Deposited}",12);
                }
                var plan=_world.PlanFor(f.Id);_shownPlan=plan;if(plan==null){if(hallPlan==null)AddWrapped("No personal plan yet. Food promises and a nearby hall's food shortage can offer a goal.",13);break;}
                AddWrapped(plan.Status+" · "+plan.Note,14);
                if(plan.Given==1)AddWrapped("Promise fulfilled",13);if(plan.FollowupState!="none")AddWrapped("Follow-up: "+plan.FollowupState,12);
                foreach(var step in new[]{("gather","Gather two portions"),("eat","Eat if hungry"),("return","Return and share one"),("talk","Meet again and discuss")})AddWrapped((plan.Phase==step.Item1||plan.Phase=="search"&&step.Item1=="return"?"→ ":"• ")+step.Item2,13);
                AddWrapped($"Gathered {plan.Gathered} · eaten {plan.Eaten} · shared {plan.Given}",12);break;
            case "journal":BuildObservationJournal(f);break;
            default:
                AddWrapped("HOME  "+(_world!.Buildings.Find(b=>b.Id==f.HomeId)?.Kind??"not yet assigned")+"\nWORK  "+(string.IsNullOrEmpty(f.WorkRole)?"free to wander":f.WorkRole)+"\nTOOL  "+(string.IsNullOrEmpty(f.Tool)?"empty hands":f.Tool.Replace('_',' ')));
                AddWrapped("Click a house or workplace to offer a place. Mark trees with World tools to make timber available.",13);break;
        }
        UpdateInfo();
    }
    private ProgressBar Need(HBoxContainer parent,string title,string color)
    {
        var column=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};column.AddChild(GameUi.Label(title,16,GameUi.Muted));var bar=new ProgressBar{ShowPercentage=false,CustomMinimumSize=new(112,9)};bar.AddThemeStyleboxOverride("background",GameUi.Box(SkyPalette.DisabledFill,0));bar.AddThemeStyleboxOverride("fill",GameUi.Box(color,0));column.AddChild(bar);parent.AddChild(column);return bar;
    }
    private void BuildPersonalInventory(Frong f)
    {
        AddWrapped("Their own belongings · inspection never takes an item.",12);var grid=new GridContainer{Columns=4};_inspectorContents.AddChild(grid);
        foreach(var item in f.PersonalInventory.Items)grid.AddChild(new ItemTile{Kind=item.Kind,Quantity=item.Quantity.ToString(),Equipped=f.Tool==item.Kind,Compact=true,ReadOnly=true});
        for(int slot=f.PersonalInventory.Items.Count;slot<f.PersonalInventory.Capacity;slot++){var empty=GameUi.Panel(Vector2.Zero,new(76,68),SkyPalette.DisabledFill);empty.CustomMinimumSize=new(76,68);empty.TooltipText="Empty inventory slot";grid.AddChild(empty);}
        AddWrapped($"{f.PersonalInventory.Items.Count}/{f.PersonalInventory.Capacity} slots  ·  "+(f.IsDead?"Belongings remain with this body.":"Food, tools and resources belong to this Frong."),12);
    }
    private void BuildMindInspector(Frong f)
    {
        _inspectorContents.AddChild(GameUi.Eyebrow("Last meditation"));AddWrapped(f.MeditationCount==0?"No completed reflection yet. A calm Frong will occasionally sit and review its own state.":$"{f.MeditationCount} reviews · {f.MeditationSummary}",12);
        _inspectorContents.AddChild(GameUi.Eyebrow("Relevant memories found"));
        if(f.RetrievedMemories.Count==0)AddWrapped("Relevant personal memories will appear when they consider someone nearby.",12);
        foreach(var memory in f.RetrievedMemories)AddWrapped(memory.Key+" · "+memory.Text,12);
        AddWrapped($"{_world!.ActiveTalkers}/{_settings.Minds.ActiveTalkers} talking · {_world.WaitingConversations.Count} waiting conversations · {_settings.Minds.InferencePermits} inference permits",12);
        AddWrapped("Senses · hearing 4 tiles across · vision 8 tiles ahead in a 90° cone. Pale blue dashes show hearing; the green sector shows vision.",12);
        _inspectorContents.AddChild(GameUi.Eyebrow("How they feel"));AddWrapped(char.ToUpper(f.Emotions.Dominant[0])+f.Emotions.Dominant[1..]+" · "+f.Emotions.Cause,14);
        _inspectorContents.AddChild(GameUi.Eyebrow("What matters now"));foreach(var motivation in f.Motivations.Take(2))AddWrapped(motivation.Goal+" · "+motivation.Reason,13);
        AddWrapped($"Generosity {f.Personality.Generosity*100:0}  ·  Greed {f.Personality.Greed*100:0}\nCuriosity {f.Personality.Curiosity*100:0}  ·  Sociability {f.Personality.Sociability*100:0}\nEmpathy {f.Personality.Empathy*100:0}  ·  Trust {f.Personality.Trust*100:0}\nAmbition {f.Personality.Ambition*100:0}  ·  Fearfulness {f.Personality.Fearfulness*100:0}",13);
        _inspectorContents.AddChild(GameUi.Eyebrow("Their feelings about you"));AddWrapped($"Affinity {f.ObserverAffinity:0}  ·  Trust {f.ObserverTrust:0}\nDiscomfort {f.ObserverDiscomfort:0}",13);
        _inspectorContents.AddChild(GameUi.Eyebrow("What they noticed"));foreach(var perception in f.Perceptions.TakeLast(3).Reverse())AddWrapped((perception.Direct?"Saw: ":"Heard: ")+perception.Description,12);
    }
    private Label AddWrapped(string text,int size=15){var label=GameUi.Label(text,size);label.CustomMinimumSize=new(365,0);label.AutowrapMode=TextServer.AutowrapMode.WordSmart;_inspectorContents.AddChild(label);return label;}
    private Label? _settlementDetails;
    private string SiteDetails(ConstructionSite site)=>$"Timber: {site.Delivered}/{site.Required}\nWork: {site.Work:0.0}/{site.RequiredWork:0}\nWorkers: "+string.Join(", ",_world.SettlementGoals.Where(g=>g.TargetId==site.Id).Select(g=>_world.Creatures.Find(f=>f.Id==g.ActorId)?.Name));
    private string HallDetails(BuildingState hall)=>"Sleeping places: "+hall.SleepingSlots.Count(id=>id!=null)+"/3\n"+string.Join("\n",hall.SleepingSlots.Select((id,i)=>$"Bed {i+1}: "+(_world.Creatures.Find(f=>f.Id==id)?.Name??"Vacant")))+"\nFood: "+(hall.Stock.Any(kv=>kv.Value>0)?string.Join(", ",hall.Stock.Where(kv=>kv.Value>0).Select(kv=>kv.Value+" "+kv.Key.Replace('_',' '))):"Empty");
    private void BuildSiteInspector(ConstructionSite site)
    {
        _inspectorContents.AddChild(GameUi.Eyebrow("Autonomous construction"));_inspectorContents.AddChild(GameUi.Label(site.Kind=="town_hall"?"Town hall site":"House site",25));
        _settlementDetails=GameUi.Label(SiteDetails(site),15);_settlementDetails.AutowrapMode=TextServer.AutowrapMode.WordSmart;_inspectorContents.AddChild(_settlementDetails);
        AddWrapped("Frongs gather and deliver their own finite timber. Canceling returns the delivered timber to the ground.",13);
        _inspectorContents.AddChild(GameUi.Button("Cancel construction",()=>{if(!_world.CancelConstruction(site.Id))_status.Text="Cannot cancel: no room to refund materials.";RebuildInspector();}));
    }
    private void BuildBuildingInspector(BuildingState b)
    {
        var heading=new HBoxContainer();heading.AddChild(new BuildingGlyph{Kind=b.Kind,CustomMinimumSize=new(62,56)});var title=new VBoxContainer();title.AddChild(GameUi.Eyebrow("Building details"));title.AddChild(GameUi.Label(BuildingCaption(b.Kind),25));heading.AddChild(title);_inspectorContents.AddChild(heading);
        if(b.Kind=="town_hall")
        {
            _settlementDetails=GameUi.Label(HallDetails(b),15);_settlementDetails.AutowrapMode=TextServer.AutowrapMode.WordSmart;_inspectorContents.AddChild(_settlementDetails);
            AddWrapped("A shared shelter with three separate beds. Food is finite and donated from personal inventories.",13);
            var candidates=new OptionButton();var eligible=_world.Creatures.Where(f=>!f.IsDead).ToArray();foreach(var person in eligible)candidates.AddItem(person.Name);_inspectorContents.AddChild(candidates);
            bool full=b.SleepingSlots.All(id=>id!=null);var offer=GameUi.Button(full?"All beds occupied":"Offer a free bed",()=>{if(candidates.Selected>=0&&!_world.AssignHouse(b.Id,eligible[candidates.Selected].Id))_status.Text="All three hall beds are occupied.";RebuildInspector();},true);offer.Disabled=full;_inspectorContents.AddChild(offer);return;
        }
        AddWrapped(b.Kind=="house"?"Resident: "+(_world.Creatures.Find(f=>f.Id==b.ResidentId)?.Name??"a place waiting for someone"):"At work: "+(b.WorkerIds.Count==0?"no one yet":string.Join(", ",b.WorkerIds.Select(id=>_world.Creatures.Find(f=>f.Id==id)?.Name))),14);
        var choices=new OptionButton();var people=_world.Creatures.Where(f=>!f.IsDead).ToArray();foreach(var person in people)choices.AddItem(person.Name);_inspectorContents.AddChild(choices);
        if(b.Kind=="house")_inspectorContents.AddChild(GameUi.Button("Offer this home",()=>{if(choices.Selected>=0)_world.AssignHouse(b.Id,people[choices.Selected].Id);RebuildInspector();},true));
        else
        {
            string[] roles=b.Kind=="restaurant"?["fisher","cook","both"]:["crafter"];var role=new OptionButton();foreach(string r in roles)role.AddItem(r=="both"?"Fisher and cook":char.ToUpper(r[0])+r[1..]);_inspectorContents.AddChild(role);
            _inspectorContents.AddChild(GameUi.Button("Assign this work",()=>{if(choices.Selected>=0&&!_world.AssignWorker(b.Id,people[choices.Selected].Id,roles[role.Selected]))_status.Text="Work assignment unavailable: actor has a committed task, or workplace is full.";RebuildInspector();},true));
            if(b.Kind=="workshop"){var recipe=new OptionButton();foreach(string r in SimulationWorld.WorkshopRecipes)recipe.AddItem(r.Replace('_',' '));recipe.Select(Array.IndexOf(SimulationWorld.WorkshopRecipes,b.Recipe));_inspectorContents.AddChild(recipe);_inspectorContents.AddChild(GameUi.Button("Choose what to make",()=>{_world.SetWorkshopRecipe(b.Id,SimulationWorld.WorkshopRecipes[recipe.Selected]);RebuildInspector();}));}
            else AddWrapped("A fisher needs a rod. A combined worker fishes, returns and cooks, one task at a time.",13);
            if(b.Stock.Any(i=>i.Value>0&&ItemCatalog.Kinds.Contains(i.Key))){_inspectorContents.AddChild(GameUi.Eyebrow("Shared workplace storage"));var grid=new GridContainer{Columns=4};_inspectorContents.AddChild(grid);foreach(var item in b.Stock.Where(i=>i.Value>0&&ItemCatalog.Kinds.Contains(i.Key)))grid.AddChild(new ItemTile{Kind=item.Key,Quantity=item.Value.ToString(),Compact=true,ReadOnly=true});}
        }
    }
    private void UpdateInfo()
    {
        if(_world==null)return;var f=_world.Creatures.Find(f=>f.Id==_selected);_timeIcon.Badge=_paused?"II":_speed+"x";
        if(f!=null&&_inspectorTab=="planning"){var currentPlan=_world.PlanFor(f.Id);var currentHall=_world.HallProvisionFor(f.Id);if(!ReferenceEquals(_shownPlan,currentPlan)||!ReferenceEquals(_shownHallProvision,currentHall)){_shownPlan=currentPlan;_shownHallProvision=currentHall;RebuildInspector();return;}}
        if(f!=null&&(_inspectorTab=="relationships"||_inspectorTab=="journal"))
        {
            string signature=f.Id.ToString()+f.EventJournal.Count+f.EventJournal.LastOrDefault()?.Id+string.Join("|",f.Relationships.Keys.Concat(f.Beliefs.Keys).Distinct().Order().Select(id=>id+_world.BeliefSummary(f,id)+f.Relationships.GetValueOrDefault(id,50)));
            if(_bondSignature!=signature){_bondSignature=signature;RebuildInspector();return;}
        }
        if(_settlementDetails!=null&&_selectedBuilding is {} settlementSelection)
        {
            var site=_world.ConstructionSites.FirstOrDefault(s=>s.Id==settlementSelection&&s.Status=="active");var hall=_world.Buildings.Find(b=>b.Id==settlementSelection&&b.Kind=="town_hall");
            if(site!=null)_settlementDetails.Text=SiteDetails(site);else if(hall!=null&&_settlementDetails.Text.StartsWith("Sleeping places:"))_settlementDetails.Text=HallDetails(hall);else RebuildInspector();
        }
        foreach(var pair in _toolbar){pair.Value.Active=_openTools==pair.Key||(_openTools==""&&(pair.Key=="hand"&&_tool is "hand" or "knife"||pair.Key=="tools"&&_tool=="trees"||pair.Key=="inventory"&&(_food||_tool=="item")||pair.Key=="buildings"&&SimulationWorld.BuildingKinds.Contains(_tool)));}
        if(_status.Text!=_lastNotice){_lastNotice=_status.Text;_status.AccessibilityName=_lastNotice;_status.TooltipText=_lastNotice;_noticeAt=Time.GetTicksMsec();}_noticePanel.Visible=_tool!="hand"||Time.GetTicksMsec()-_noticeAt<6500;
        if(_liveDetails!=null&&f!=null)
        {
            string conversation="";
            if(_world.ConversationFor(f.Id) is {} chat)
            {
                string Name(Guid? id)=>_world.Creatures.Find(c=>c.Id==id)?.Name??"none";
                string role=chat.Phase=="approach"?"Meeting the group":chat.Joining.Contains(f.Id)?"Approaching a seat":chat.ActiveSpeakerId==f.Id?"Speaking":chat.NextSpeakerId==f.Id?"Next responder":chat.Listeners.Contains(f.Id)?"Listening nearby":"Listening";
                conversation=$"\n{role} · {chat.TurnStage}\nSpeaker: {Name(chat.ActiveSpeakerId)} · addressed: {Name(chat.Lines.LastOrDefault()?.RecipientId)}\nNext: {Name(chat.NextSpeakerId)}\nQueue: "+string.Join(" → ",chat.ResponderQueue.Select(id=>Name(id)))+"\nMembers: "+string.Join(", ",chat.Participants.Select(id=>Name(id)));
            }
            _liveDetails.Text=(f.IsDead?f.DeathCause=="crushed"?"Crushed beneath a falling stone.":"Lost to their wounds.":f.Held?"Carried in your hands.":f.LastIntent)+(f.Bleeding>0?$"\nBleeding · {f.Bleeding:0.0} health/s":"")+conversation+$"\nEmotion: {f.Emotions.Dominant} · cognition: {f.CognitionStage}";
        }
        if(f!=null){if(_needHealth!=null)_needHealth.Value=f.Health;if(_needFood!=null)_needFood.Value=100-f.Hunger;if(_needEnergy!=null)_needEnergy.Value=f.Energy;}
        _diagnostics.Text=$"FPS {Engine.GetFramesPerSecond()} · Day {_world.DayNumber} · {_world.ClockMinutes/60:00}:{_world.ClockMinutes%60:00}\n{_settings.Mode} · requests {_cognition?.Active??0} · queued {_cognition?.Pending??0}\n{_world.Chunks.Count} chunks · {_world.Terrain.Plots.Count} plots\nVoices {_voices.ActiveVoices}"+(_provider is LocalInferenceProvider live?$"\nLLM {live.Completed} completed · {live.Failed} failed · last decision {live.LastLatencyMs:0} ms · HTTP {(live.LastHttpLatencyMs?.ToString("0")??"unknown")} ms":"");
    }
    internal static string BuildingCaption(string kind)=>kind switch{"town_hall"=>"Town hall","house"=>"House","workshop"=>"Workshop","restaurant"=>"Restaurant",_=>char.ToUpperInvariant(kind[0])+kind[1..].Replace('_',' ')};
    private string _bondSignature="";
    private void ShowModels(){if(MenuOperationBusy)return;var window=new ModelSettingsWindow();AttachSettingsChild(window);window.Initialize(_profiles,ApplyProfilesFromMenuAsync,_lifetime.Token,validateOnSave:false,openSetups:ShowWorldSetups);GameUi.Popup(window,new(900,690));}
    private BenchmarkWindow? _benchmarkWindow;
    private bool _benchmarkOpen;
    private async void ShowBenchmark()
    {
        if(MenuOperationBusy||!_modelReady||_cognition==null)return;_benchmarkOpen=true;PauseForInterface();
        try{if(_cognition!=null){await _cognition.DisposeAsync();_cognition=null!;}_world.CancelCognition();}
        catch(Exception e){_benchmarkOpen=false;_modelReady=false;_menuMode.Text="Cannot start benchmark until cognition drains: "+e.Message;return;}
        if(_closing){_benchmarkOpen=false;return;}
        var worldId=_entry!.Id;var window=new BenchmarkWindow();_benchmarkWindow=window;AttachSettingsChild(window);
        window.Initialize(_profiles,BenchmarkDirectory,_lifetime.Token,_world.Creatures.Where(f=>!f.IsDead).Select(f=>new BenchmarkParticipant(f.Id,f.Name,f.ModelProfile)).ToArray(),_settings.Minds.InferencePermits,_directLlamaFleet,_settings.Mode=="real");
        window.ClosedAfterDrain=()=>{_benchmarkOpen=false;_benchmarkWindow=null;RestartCognitionAfterTool(worldId);};GameUi.Popup(window,new(940,720));
    }
    private IReadOnlyList<VocalToken> PreviewWords(){var preview=new VocalLanguage(_settings.Seed);preview.Restore(_world.Language.Capture());return preview.Encode("Hello, friend! What have you found?");}
    private void ShowAudioSettings()=>ShowAudioSettings(_settings.VoiceSoundVersion);
    private void ShowAudioSettings(string soundVersion)
    {
        if(MenuOperationBusy)return;PauseForInterface();var dialog=new AcceptDialog{Title="Voice preview",Theme=GameUi.CreateTheme()};AttachSettingsChild(dialog);var box=new VBoxContainer{Position=new(20,20),Size=new(500,220)};box.AddThemeConstantOverride("separation",14);dialog.AddChild(box);
        box.AddChild(GameUi.Label("Every Frong has a voice of its own.",20));box.AddChild(GameUi.Label("Turn Translation on to read the words behind the meows.",12,GameUi.Muted));var originalVolume=_voices.Volume;var volume=new HSlider{MinValue=0,MaxValue=1,Step=0,Value=_voices.Volume,CustomMinimumSize=new(450,28),TooltipText="Creature voice volume"};volume.ValueChanged+=value=>_voices.Volume=(float)value;box.AddChild(volume);
        box.AddChild(GameUi.Button("Listen to this world's words",()=>_voices.TestVoice(_camera.Position,PreviewWords(),soundVersion)));dialog.TreeExiting+=()=>{if(IsInstanceValid(_voices))_voices.Volume=originalVolume;};dialog.Confirmed+=dialog.QueueFree;dialog.CloseRequested+=dialog.QueueFree;GameUi.Popup(dialog,new(580,340));
    }
}

public partial class BuildingGlyph : Control
{
    public string Kind {get;set;}="house";
    public override void _Ready(){TextureFilter=TextureFilterEnum.Nearest;MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        var p=new Vector2(Mathf.Floor((Size.X-48)/2),Mathf.Floor((Size.Y-48)/2));
        DrawTextureRect(GameIcons.Get(Kind),new(p,new(48,48)),false);
    }
}
