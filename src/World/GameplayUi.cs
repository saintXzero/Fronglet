using Godot;
using Fronglet.UI;
using Fronglet.Inference;
using Fronglet.Simulation;
namespace Fronglet.World;

public partial class FrongletApp
{
    private PanelContainer _toolPanel=null!,_inspector=null!;
    private VBoxContainer _toolContents=null!,_inspectorContents=null!;
    private Guid? _selectedBuilding,_relationship;
    private string _inspectorTab="overview",_openTools="";
    private Label? _liveDetails;
    private ToolbarIcon _timeIcon=null!;
    private static void Clear(Control parent){foreach(Node child in parent.GetChildren()){parent.RemoveChild(child);child.QueueFree();}}
    private void BuildGameUi()
    {
        _gameUi=new Control{MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false};_hud.AddChild(_gameUi);_gameUi.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var menu=GameUi.Button("Menu",ToggleMenu);menu.Position=new(1320,20);menu.Size=new(96,40);_gameUi.AddChild(menu);
        var row=new HBoxContainer{Position=new(548,804),Size=new(344,64)};row.AddThemeConstantOverride("separation",6);_gameUi.AddChild(row);
        foreach(var pair in new[]{("time","Time and speed"),("tools","World tools"),("hand","Hand and knife"),("inventory","Inventory and food"),("buildings","Buildings")})
        {string name=pair.Item1;var icon=new ToolbarIcon{Icon=name,TooltipText=pair.Item2};if(name=="time")_timeIcon=icon;icon.Pressed+=()=>ShowTools(name);row.AddChild(icon);}
        _status=GameUi.Label("",14);_status.Position=new(470,770);_status.Size=new(950,28);_status.ClipText=true;_gameUi.AddChild(_status);
        _toolPanel=GameUi.Panel(new(548,450),new(344,340));_toolPanel.Visible=false;_gameUi.AddChild(_toolPanel);_toolContents=new VBoxContainer();_toolContents.AddThemeConstantOverride("separation",6);_toolPanel.AddChild(_toolContents);
        _inspector=GameUi.Panel(new(20,450),new(420,425));_inspector.Visible=false;_gameUi.AddChild(_inspector);
        var scroll=new ScrollContainer{CustomMinimumSize=new(390,390)};_inspector.AddChild(scroll);_inspectorContents=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};_inspectorContents.AddThemeConstantOverride("separation",8);scroll.AddChild(_inspectorContents);
        _diagnostics=GameUi.Label("",13);_diagnostics.Position=new(20,80);_diagnostics.Visible=false;_gameUi.AddChild(_diagnostics);
        BuildPauseMenu();
    }
    private void BuildPauseMenu()
    {
        var shade=new ColorRect{Color=new(.02f,.05f,.035f,.82f)};shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);_gameUi.AddChild(shade);_menu=shade;
        var panel=GameUi.Panel(new(460,80),new(520,730));shade.AddChild(panel);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",10);panel.AddChild(box);
        box.AddChild(GameUi.Label("fronglet",44));_menuMode=GameUi.Label("",14,GameUi.Muted);_menuMode.AutowrapMode=TextServer.AutowrapMode.WordSmart;_menuMode.CustomMinimumSize=new(460,58);box.AddChild(_menuMode);
        _enterButton=GameUi.Button("Return to world",StartWorld,true);box.AddChild(_enterButton);
        box.AddChild(GameUi.Button("Save game now",SaveWorld));box.AddChild(GameUi.Button("Rollback · last three saves",()=>{if(_entry!=null)ShowBackups(_entry.Id);}));
        box.AddChild(GameUi.Button("This world's model settings",ShowModels));box.AddChild(GameUi.Button("Creature voices",ShowAudioSettings));
        box.AddChild(GameUi.Button("50-Frong GPU communication test",ShowBenchmark));box.AddChild(GameUi.Button("Save and return to main menu",ReturnToHub));
        box.AddChild(GameUi.Button("Save and exit",async()=>{if(await SaveCurrentAsync())GetTree().Quit();}));
        box.AddChild(GameUi.Label("Game time pauses while this menu is open.",13,GameUi.Muted));
    }
    private void CloseTools(){_toolPanel.Visible=false;_openTools="";}
    private void ShowTools(string name)
    {
        if(_menu.Visible)return;if(_openTools==name){CloseTools();return;}_openTools=name;_toolPanel.Visible=true;Clear(_toolContents);
        void Choice(string text,Action action)=>_toolContents.AddChild(GameUi.Button(text,()=>{action();CloseTools();}));
        _toolContents.AddChild(GameUi.Label(name switch{"time"=>"Time","hand"=>"The observer",_=>char.ToUpper(name[0])+name[1..]},23));
        switch(name)
        {
            case "time":
                _toolContents.AddChild(GameUi.Label($"Day {_world.DayNumber} · {_world.ClockMinutes/60:00}:{_world.ClockMinutes%60:00}",16));
                Choice(_paused?"Resume":"Pause",()=>_paused=!_paused);foreach(float speed in new[]{1f,2f,4f})Choice(speed+"×",()=>{_speed=speed;_paused=false;});break;
            case "tools":
                Choice("Mark trees for timber",()=>SetTool("trees"));Choice("Add land east",()=>ExpandWorld(true));Choice("Add land south",()=>ExpandWorld(false));
                Choice(_view.ShowGrid?"Hide plots":"Show plots",()=>_view.ShowGrid=!_view.ShowGrid);
                Choice(_translation?"Translation: on":"Translation: off",()=>{_translation=!_translation;_view.TranslationEnabled=_translation;RebuildInspector();});Choice("Find the Frongs",FocusFrongs);break;
            case "hand":Choice("Hand · lift and drop",()=>SetTool("hand"));Choice("Knife · stab",()=>SetTool("knife"));break;
            case "inventory":
                var resources=GameUi.Label($"Timber {_world.Inventory.GetValueOrDefault("timber")}  ·  Stone {_world.Inventory.GetValueOrDefault("stone")}\nAxes {_world.Inventory.GetValueOrDefault("axe")}  ·  Rods {_world.Inventory.GetValueOrDefault("fishing_rod")}  ·  Weapons {_world.Inventory.GetValueOrDefault("weapon")}",14);_toolContents.AddChild(resources);
                foreach(string food in SimulationWorld.FoodTypes){string kind=food;Choice(kind.Replace('_',' ')+" · "+_world.Inventory.GetValueOrDefault(kind),()=>{_foodKind=kind;SetTool("food");});}break;
            case "buildings":foreach(string building in SimulationWorld.BuildingKinds){string kind=building;Choice(kind+" · "+SimulationWorld.BuildingTimberCost(kind)+" timber",()=>SetTool(kind));}break;
        }
        _toolPanel.ResetSize();_toolPanel.Position=new(548,Math.Max(150,790-_toolPanel.Size.Y));
    }
    private void RebuildInspector()
    {
        Clear(_inspectorContents);_liveDetails=null;
        var f=_world?.Creatures.Find(f=>f.Id==_selected);var b=_world?.Buildings.Find(b=>b.Id==_selectedBuilding);
        _inspector.Visible=f!=null||b!=null;if(!_inspector.Visible)return;
        if(b!=null){BuildBuildingInspector(b);return;}
        _inspectorContents.AddChild(GameUi.Label(f!.Name,26));
        var tabs=new HBoxContainer();_inspectorContents.AddChild(tabs);
        foreach(var tab in new[]{"overview","relationships","work"}){string current=tab;var button=GameUi.Button(char.ToUpper(tab[0])+tab[1..],()=>{_inspectorTab=current;RebuildInspector();});button.AddThemeFontSizeOverride("font_size",12);tabs.AddChild(button);}
        if(_inspectorTab=="overview")
        {
            _liveDetails=GameUi.Label("",15);_liveDetails.AutowrapMode=TextServer.AutowrapMode.WordSmart;_liveDetails.CustomMinimumSize=new(365,130);_inspectorContents.AddChild(_liveDetails);
            _inspectorContents.AddChild(GameUi.Label("Recent memories",16,GameUi.Muted));
            foreach(var memory in f.Memories.TakeLast(3).Reverse())AddWrapped(_translation?memory.Text:"A memory · enable Translation to read",14);
        }
        else if(_inspectorTab=="relationships")
        {
            if(f.Relationships.Count==0)AddWrapped("No relationships yet. Conversations form memories and change affinity.");
            foreach(var pair in f.Relationships.OrderByDescending(p=>p.Value))
            {
                var other=_world!.Creatures.Find(o=>o.Id==pair.Key);Guid id=pair.Key;
                _inspectorContents.AddChild(GameUi.Button((other?.Name??"Lost companion")+$" · {pair.Value:+0;-0;0}",()=>{_relationship=id;RebuildInspector();}));
            }
            if(_relationship is {} partner)
            {foreach(var memory in f.Memories.Where(m=>m.OtherId==partner).TakeLast(8).Reverse())AddWrapped(_translation?memory.Text:"A shared memory · enable Translation to read",14);}
        }
        else
        {
            AddWrapped("Home: "+(_world!.Buildings.Find(b=>b.Id==f.HomeId)?.Kind??"unassigned")+"\nWork: "+(string.IsNullOrEmpty(f.WorkRole)?"unassigned":f.WorkRole)+"\nTool: "+(string.IsNullOrEmpty(f.Tool)?"none":f.Tool));
            AddWrapped("Click a house, workshop or restaurant to assign residents and work. Unassigned Frongs can harvest marked trees.",14);
        }
        UpdateInfo();
    }
    private void AddWrapped(string text,int size=15){var label=GameUi.Label(text,size);label.CustomMinimumSize=new(365,0);label.AutowrapMode=TextServer.AutowrapMode.WordSmart;_inspectorContents.AddChild(label);}
    private void BuildBuildingInspector(BuildingState b)
    {
        _inspectorContents.AddChild(GameUi.Label(char.ToUpper(b.Kind[0])+b.Kind[1..],25));
        AddWrapped(b.Kind=="house"?"Resident: "+(_world.Creatures.Find(f=>f.Id==b.ResidentId)?.Name??"none"):"Workers: "+string.Join(", ",b.WorkerIds.Select(id=>_world.Creatures.Find(f=>f.Id==id)?.Name)));
        var choices=new OptionButton();var people=_world.Creatures.Where(f=>!f.IsDead).ToArray();foreach(var person in people)choices.AddItem(person.Name);_inspectorContents.AddChild(choices);
        if(b.Kind=="house")_inspectorContents.AddChild(GameUi.Button("Assign resident",()=>{if(choices.Selected>=0)_world.AssignHouse(b.Id,people[choices.Selected].Id);RebuildInspector();}));
        else
        {
            string[] roles=b.Kind=="restaurant"?["fisher","cook","both"]:["crafter"];var role=new OptionButton();foreach(string r in roles)role.AddItem(r);_inspectorContents.AddChild(role);
            _inspectorContents.AddChild(GameUi.Button("Assign work",()=>{if(choices.Selected>=0)_world.AssignWorker(b.Id,people[choices.Selected].Id,roles[role.Selected]);RebuildInspector();}));
            if(b.Kind=="workshop")
            {
                var recipe=new OptionButton();foreach(string r in SimulationWorld.WorkshopRecipes)recipe.AddItem(r.Replace('_',' '));recipe.Select(Array.IndexOf(SimulationWorld.WorkshopRecipes,b.Recipe));_inspectorContents.AddChild(recipe);
                _inspectorContents.AddChild(GameUi.Button("Set crafting recipe",()=>{_world.SetWorkshopRecipe(b.Id,SimulationWorld.WorkshopRecipes[recipe.Selected]);RebuildInspector();}));
            }
            else AddWrapped("A combined worker fishes, then cooks; each task happens separately. Fishing needs a rod.",14);
        }
    }
    private void UpdateInfo()
    {
        if(_world==null)return;var f=_world.Creatures.Find(f=>f.Id==_selected);
        _timeIcon.Badge=_paused?"II":_speed+"x";_timeIcon.QueueRedraw();
        if(_liveDetails!=null&&f!=null)_liveDetails.Text=$"{f.Species} · {(f.IsDead?f.DeathCause:f.Action)}\nHealth {f.Health:0} · Hunger {f.Hunger:0} · Energy {f.Energy:0}"+(f.Bleeding>0?$"\nBleeding {f.Bleeding:0.0}/s":"")+"\n"+f.LastIntent;
        _diagnostics.Text=$"FPS {Engine.GetFramesPerSecond()} · Day {_world.DayNumber} · {_world.ClockMinutes/60:00}:{_world.ClockMinutes%60:00}\n{_settings.Mode} · requests {_cognition?.Active??0} · queued {_cognition?.Pending??0}\n{_world.Chunks.Count} chunks · {_world.Terrain.Plots.Count} plots\nVoices {_voices.ActiveVoices}"+(_provider is LocalInferenceProvider live?$"\nLLM {live.Completed} completed · {live.Failed} failed · last {live.LastLatencyMs:0} ms":"");
    }
    private void ShowModels(){var window=new ModelSettingsWindow();AddChild(window);window.Initialize(_profiles,ApplyProfilesAsync,_lifetime.Token);window.PopupCentered(new(900,690));}
    private void ShowBenchmark(){var window=new BenchmarkWindow();AddChild(window);window.Initialize(_profiles,ProjectSettings.GlobalizePath("user://benchmarks"),_lifetime.Token);window.PopupCentered(new(940,720));}
    private void ShowAudioSettings()
    {
        var dialog=new AcceptDialog{Title="Creature voices"};AddChild(dialog);var box=new VBoxContainer{Position=new(20,20),Size=new(500,220)};dialog.AddChild(box);
        box.AddChild(GameUi.Label("Sentence-shaped meows · use Translation to read speech.",14));var volume=new HSlider{MinValue=0,MaxValue=1,Step=.05,Value=_voices.Volume,CustomMinimumSize=new(450,28)};volume.ValueChanged+=value=>_voices.Volume=(float)value;box.AddChild(volume);
        box.AddChild(GameUi.Button("Preview meow",()=>_voices.TestVoice(_camera.Position)));dialog.Confirmed+=dialog.QueueFree;dialog.CloseRequested+=dialog.QueueFree;dialog.PopupCentered(new(560,300));
    }
}
