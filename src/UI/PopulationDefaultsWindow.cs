using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record CreatureDefaultsDraft(PersonalityDefaults Personality,float Hunger=30,float Energy=80,float Health=100)
{
    public void Validate(){Personality.Validate();if(!float.IsFinite(Hunger)||Hunger is <0 or >100||!float.IsFinite(Energy)||Energy is <0 or >100||!float.IsFinite(Health)||Health is <1 or >100)throw new InvalidDataException("Starting needs are outside their valid ranges.");}
}
public partial class PopulationDefaultsWindow : Window
{
    public void Initialize(CreatureDefaultsDraft initial,Action<CreatureDefaultsDraft> apply)
    {
        initial.Validate();Title="Fronglet · New creature defaults";Theme=GameUi.CreateTheme();Size=new(760,760);Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var frame=GameUi.Panel(Vector2.Zero,Vector2.Zero,"#15392f");AddChild(frame);frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",10);frame.AddChild(box);
        box.AddChild(GameUi.Label("New lives",30));box.AddChild(GameUi.Label("Defaults affect future Frongs. Existing individuals keep their traits.",14,GameUi.Muted));
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};box.AddChild(scroll);var fields=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};fields.AddThemeConstantOverride("separation",10);scroll.AddChild(fields);
        var originals=new Dictionary<SpinBox,(double Shown,float Original)>();
        float Exact(SpinBox field)=>field.Value==originals[field].Shown?originals[field].Original:(float)field.Value;
        SpinBox Row(string name,float value,float minimum=0,float maximum=1,float step=.05f){var row=new HBoxContainer();var label=GameUi.Label(name,15);label.CustomMinimumSize=new(300,32);row.AddChild(label);var number=new SpinBox{MinValue=minimum,MaxValue=maximum,Step=.01,CustomArrowStep=step,Value=value,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};originals[number]=(number.Value,value);row.AddChild(number);fields.AddChild(row);return number;}
        fields.AddChild(GameUi.Eyebrow("Personality means · 0 to 1"));var p=initial.Personality;
        var greed=Row("Greed",p.Greed);var generosity=Row("Generosity",p.Generosity);var empathy=Row("Empathy",p.Empathy);var trust=Row("Trust",p.Trust);var ambition=Row("Ambition",p.Ambition);var curiosity=Row("Curiosity",p.Curiosity);var sociability=Row("Sociability",p.Sociability);var fearfulness=Row("Fearfulness",p.Fearfulness);var variation=Row("Individual variation",p.Variation);
        fields.AddChild(GameUi.Eyebrow("Starting needs"));var hunger=Row("Hunger · 100 is starving",initial.Hunger,0,100,1);var energy=Row("Energy",initial.Energy,0,100,1);var health=Row("Health",initial.Health,1,100,1);
        var error=GameUi.Label("",13,GameUi.Gold);error.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(error);var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",10);box.AddChild(footer);footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});footer.AddChild(GameUi.Button("Cancel",QueueFree));footer.AddChild(GameUi.Button("Use these defaults",()=>
        {
            try{var draft=new CreatureDefaultsDraft(new PersonalityDefaults{Greed=Exact(greed),Generosity=Exact(generosity),Empathy=Exact(empathy),Trust=Exact(trust),Ambition=Exact(ambition),Curiosity=Exact(curiosity),Sociability=Exact(sociability),Fearfulness=Exact(fearfulness),Variation=Exact(variation)},Exact(hunger),Exact(energy),Exact(health));draft.Validate();apply(draft);QueueFree();}catch(Exception e){error.Text=e.Message;}
        },true));
    }
}
