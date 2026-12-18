using Fronglet.Simulation;
using Godot;
namespace Fronglet.UI;

public sealed record CreatureDefaultsDraft(PersonalityDefaults Personality,float Hunger=30,float Energy=80,float Health=100)
{
    public void Validate(){Personality.Validate();if(!float.IsFinite(Hunger)||Hunger is <0 or >100||!float.IsFinite(Energy)||Energy is <0 or >100||!float.IsFinite(Health)||Health is <1 or >100)throw new InvalidDataException("Starting needs are outside their valid ranges.");}
}
public partial class PopulationDefaultsWindow : Window
{
    public void Initialize(CreatureDefaultsDraft initial,Action<CreatureDefaultsDraft> apply,IReadOnlyDictionary<string,CreatureTypeDefaults>? types=null,Action<Dictionary<string,CreatureTypeDefaults>>? applyTypes=null)
    {
        initial.Validate();Title="Fronglet · Personality";Theme=GameUi.CreateTheme();Size=new(760,760);Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var frame=GameUi.Panel(Vector2.Zero,Vector2.Zero,SkyPalette.Sky);AddChild(frame);frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);var box=new VBoxContainer();box.AddThemeConstantOverride("separation",10);frame.AddChild(box);
        box.AddChild(PixelForms.Heading("Personality","people"));box.AddChild(GameUi.Label("Defaults affect future Frongs. Existing individuals keep their traits.",14,GameUi.Muted));
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};box.AddChild(scroll);var fields=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};fields.AddThemeConstantOverride("separation",10);scroll.AddChild(fields);
        var editor=new PersonalityTypeEditor();fields.AddChild(editor);editor.CustomMinimumSize=new(0,400);editor.Initialize(initial,types);
        var error=GameUi.Label("",13,GameUi.Teal);error.AutowrapMode=TextServer.AutowrapMode.WordSmart;box.AddChild(error);var footer=new HBoxContainer();footer.AddThemeConstantOverride("separation",10);box.AddChild(footer);footer.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});footer.AddChild(GameUi.Button("Cancel",QueueFree));footer.AddChild(GameUi.Button("Use these defaults",()=>
        {
            try{var all=editor.ReadDraft();var ground=all["ground"];var draft=new CreatureDefaultsDraft(ground.Personality,ground.Hunger,ground.Energy,ground.Health);applyTypes?.Invoke(all);apply(draft);QueueFree();}catch(Exception e){error.Text=e.Message;}
        },true));
    }
}
