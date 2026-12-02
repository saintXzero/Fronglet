using Fronglet.Simulation;
using Godot;
using Range=Godot.Range;
namespace Fronglet.UI;

/// <summary>Reusable draft controls. Merely moving between tabs never rounds a saved value.</summary>
public partial class PersonalityEditor : VBoxContainer
{
    private readonly Dictionary<string,HSlider> _traits=[];
    private readonly Dictionary<string,SpinBox> _needs=[];
    private readonly Dictionary<Range,(double Shown,float Original)> _originals=[];
    public void Initialize(CreatureDefaultsDraft initial)
    {
        AddThemeConstantOverride("separation",12);
        var note=GameUi.Label("Defaults for new Frongs. Individual variation keeps their personalities distinct.",13,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;AddChild(note);
        AddChild(GameUi.Eyebrow("Personality · 0 to 1"));
        foreach(string name in new[]{"Greed","Generosity","Empathy","Trust","Ambition","Curiosity","Sociability","Fearfulness","Individual variation"})
        {
            var row=new HBoxContainer();row.AddThemeConstantOverride("separation",12);AddChild(row);
            row.AddChild(new Label{Text=name,CustomMinimumSize=new(170,32),VerticalAlignment=VerticalAlignment.Center});
            var slider=new HSlider{Name=name.Replace(" ",""),MinValue=0,MaxValue=1,Step=.01,SizeFlagsHorizontal=SizeFlags.ExpandFill,CustomMinimumSize=new(120,32)};
            _traits[name]=slider;row.AddChild(slider);var value=GameUi.Label("",14,GameUi.Gold);value.CustomMinimumSize=new(45,32);value.VerticalAlignment=VerticalAlignment.Center;row.AddChild(value);
            slider.ValueChanged+=v=>value.Text=v.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture);
        }
        AddChild(new HSeparator());AddChild(GameUi.Eyebrow("Starting needs"));
        foreach(string name in new[]{"Hunger","Energy","Health"})
        {
            var row=new HBoxContainer();row.AddChild(new Label{Text=name=="Hunger"?"Hunger · 100 is starving":name,CustomMinimumSize=new(220,34),VerticalAlignment=VerticalAlignment.Center});
            var field=new SpinBox{Name=name,MinValue=name=="Health"?1:0,MaxValue=100,Step=.01,CustomArrowStep=1,SizeFlagsHorizontal=SizeFlags.ExpandFill};_needs[name]=field;row.AddChild(field);AddChild(row);
        }
        SetDraft(initial);
    }
    public void SetDraft(CreatureDefaultsDraft draft)
    {
        draft.Validate();var p=draft.Personality;
        float[] values=[p.Greed,p.Generosity,p.Empathy,p.Trust,p.Ambition,p.Curiosity,p.Sociability,p.Fearfulness,p.Variation];
        int i=0;foreach(var field in _traits.Values){float value=values[i++];field.Value=value;_originals[field]=(field.Value,value);field.EmitSignal(Range.SignalName.ValueChanged,field.Value);}
        foreach(var pair in new[]{("Hunger",draft.Hunger),("Energy",draft.Energy),("Health",draft.Health)}){var field=_needs[pair.Item1];field.Value=pair.Item2;_originals[field]=(field.Value,pair.Item2);}
    }
    private float Exact(Range field)=>field.Value==_originals[field].Shown?_originals[field].Original:(float)field.Value;
    public CreatureDefaultsDraft ReadDraft()
    {
        float Trait(string key)=>Exact(_traits[key]);
        var result=new CreatureDefaultsDraft(new(){Greed=Trait("Greed"),Generosity=Trait("Generosity"),Empathy=Trait("Empathy"),Trust=Trait("Trust"),Ambition=Trait("Ambition"),Curiosity=Trait("Curiosity"),Sociability=Trait("Sociability"),Fearfulness=Trait("Fearfulness"),Variation=Trait("Individual variation")},Exact(_needs["Hunger"]),Exact(_needs["Energy"]),Exact(_needs["Health"]));
        result.Validate();return result;
    }
}
