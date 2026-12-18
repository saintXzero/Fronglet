using Godot;
using Fronglet.UI;
namespace Fronglet.World;
public partial class FrongletApp
{
    private Guid? _selectedEgg;
    private void SyncEggSelection()
    {
        if(_selectedEgg is not {} id||_world.Eggs.Any(e=>e.Id==id))return;
        _selectedEgg=null;_view.SelectedEgg=null;var child=_world.Creatures.Find(f=>f.BirthEggId==id);_selected=child?.Id;_view.Selected=_selected;RebuildInspector();if(child!=null)_status.Text=child.Name+" has hatched. Keep them fed, clean and entertained as they grow.";
    }
    private bool TryBuildEggInspector()
    {
        var egg=_world?.Eggs.FirstOrDefault(e=>e.Id==_selectedEgg);if(egg==null)return false;
        _inspector.Visible=true;_inspectorContents.AddChild(GameUi.Eyebrow("A small beginning"));_inspectorContents.AddChild(GameUi.Label("An egg",28));AddWrapped(egg.Status);
        AddWrapped($"Fed {egg.Nourishment:0}  ·  Clean {egg.Cleanliness:0}\nPlay {egg.Stimulation:0}  ·  Warmth {egg.Warmth:0}\nHatching {egg.Incubation/75*100:0}%",14);
        foreach(var pair in new[]{("feed","Offer food"),("clean","Clean gently"),("play","Play a little"),("warm","Keep warm")}){string kind=pair.Item1;var care=GameUi.Button(pair.Item2,()=>{_world!.CareEgg(egg.Id,kind);RebuildInspector();});care.Icon=GameIcons.Get(kind);care.ExpandIcon=true;care.AddThemeConstantOverride("icon_max_width",16);_inspectorContents.AddChild(care);}
        return true;
    }
}
