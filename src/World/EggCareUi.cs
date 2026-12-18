using Godot;
using Fronglet.UI;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class FrongletApp
{
    private Guid? _selectedEgg;
    private Label? _eggStatus,_eggStats;
    private readonly List<Button> _eggCareButtons=[];
    private Button? _inviteEggVisitor;
    private void SyncEggSelection()
    {
        if(_selectedEgg is not {} id){RefreshEggVisitorControl();return;}
        var egg=_world.Eggs.FirstOrDefault(e=>e.Id==id);
        if(egg!=null){RefreshEggInspector(egg);return;}
        _selectedEgg=null;_view.SelectedEgg=null;var child=_world.Creatures.Find(f=>f.BirthEggId==id);_selected=child?.Id;_view.Selected=_selected;RebuildInspector();if(child!=null)_status.Text=child.Name+" has hatched. Keep them fed, clean and entertained as they grow.";
    }
    private void RefreshEggInspector(EggState egg)
    {
        if(_eggStatus==null||_eggStats==null)return;
        var stats=$"Fed {egg.Nourishment:0}  ·  Clean {egg.Cleanliness:0}\nPlay {egg.Stimulation:0}  ·  Warmth {egg.Warmth:0}\nHatching {egg.Incubation/SimulationWorld.EggIncubationSeconds*100:0}%";
        if(_eggStatus.Text!=egg.Status)_eggStatus.Text=egg.Status;
        if(_eggStats.Text!=stats)_eggStats.Text=stats;
        foreach(var button in _eggCareButtons)button.Disabled=egg.Health<=0;
    }
    private bool TryBuildEggInspector()
    {
        _eggStatus=_eggStats=null;_inviteEggVisitor=null;_eggCareButtons.Clear();
        var egg=_world?.Eggs.FirstOrDefault(e=>e.Id==_selectedEgg);if(egg==null)return false;
        _inspector.Visible=true;_inspectorContents.AddChild(GameUi.Eyebrow("A small beginning"));_inspectorContents.AddChild(GameUi.Label("An egg",28));
        _eggStatus=AddWrapped("");_eggStats=AddWrapped("",14);
        foreach(var (kind,title) in new[]{("feed","Offer food"),("clean","Clean gently"),("play","Play a little"),("warm","Keep warm")})
        {
            var care=GameUi.Button(title,()=>{if(_world!.CareEgg(egg.Id,kind))RefreshEggInspector(egg);});care.Icon=GameIcons.Get(kind);care.ExpandIcon=true;care.AddThemeConstantOverride("icon_max_width",16);_inspectorContents.AddChild(care);_eggCareButtons.Add(care);
        }
        RefreshEggInspector(egg);return true;
    }
    private void AddEggVisitorControl(Frong host)
    {
        if(!_world.OffersEggVisitor(host.Id))return;
        _inviteEggVisitor=GameUi.Button("Invite a Ground visitor",()=>
        {
            var welcomed=_world.TryWelcomeEggVisitor(host.Id,out var note);_status.Text=note;
            if(welcomed)RebuildInspector();else RefreshEggVisitorControl();
        });
        _inspectorContents.AddChild(_inviteEggVisitor);RefreshEggVisitorControl();
    }
    private void RefreshEggVisitorControl()
    {
        if(_inviteEggVisitor==null||_selected is not {} id)return;
        var reason=_world.EggVisitorBlock(id);
        _inviteEggVisitor.Disabled=reason!=null;
        _inviteEggVisitor.TooltipText=reason??"Welcome one adult Ground Frong nearby. They decide for themselves whether to socialize.";
    }
}
