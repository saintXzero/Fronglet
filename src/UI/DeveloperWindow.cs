using Godot;
using Fronglet.Simulation;
namespace Fronglet.UI;

/// <summary>Explicit development edits; feelings continue to derive from remembered events and needs.</summary>
public partial class DeveloperWindow : Window
{
    private readonly Dictionary<string,SpinBox> _values=[];
    private Label _message=null!;
    private Button _applyButton=null!;
    private Func<CreatureEdit,Task> _apply=null!;
    private bool _busy;
    public void Initialize(Frong creature,Func<CreatureEdit,Task> apply,IReadOnlyList<Frong>? peers=null,Func<Guid,Task>? visit=null)
    {
        _apply=apply;Theme=GameUi.CreateTheme();Title="Development · "+creature.Name;Size=new(720,650);MinSize=new(580,500);Transient=true;Exclusive=true;CloseRequested+=Close;
        var panel=GameUi.Panel(Vector2.Zero,Vector2.Zero);AddChild(panel);panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",12);panel.AddChild(layout);
        layout.AddChild(PixelForms.Section("Developer mode"));layout.AddChild(PixelForms.Heading(creature.Name,"tools"));
        var note=GameUi.Label("Edit this individual's traits and needs. Feelings are recalculated from their experiences.",13,GameUi.Muted);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(note);
        var scroll=new ScrollContainer{SizeFlagsVertical=Control.SizeFlags.ExpandFill,FollowFocus=true,HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled};layout.AddChild(scroll);
        var grid=new GridContainer{Columns=2,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};grid.AddThemeConstantOverride("h_separation",18);grid.AddThemeConstantOverride("v_separation",8);scroll.AddChild(grid);
        Add(grid,"Health",creature.Health,1,100);Add(grid,"Hunger",creature.Hunger,0,100);Add(grid,"Energy",creature.Energy,0,100);
        Add(grid,"Observer affinity",creature.ObserverAffinity,0,100);Add(grid,"Observer trust",creature.ObserverTrust,0,100);
        foreach(var trait in new[]{("Greed",creature.Personality.Greed),("Generosity",creature.Personality.Generosity),("Empathy",creature.Personality.Empathy),("Trust",creature.Personality.Trust),("Ambition",creature.Personality.Ambition),("Curiosity",creature.Personality.Curiosity),("Sociability",creature.Personality.Sociability),("Fearfulness",creature.Personality.Fearfulness)})Add(grid,trait.Item1,trait.Item2,0,1,.01);
        if(peers is {Count:>0}&&visit!=null)
        {
            var meeting=new HBoxContainer();meeting.AddThemeConstantOverride("separation",10);layout.AddChild(meeting);
            var target=new OptionButton{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};foreach(var peer in peers)target.AddItem(peer.Name+" · "+peer.Species);meeting.AddChild(target);
            Button? walk=null;
            walk=GameUi.Button("Walk over & talk",async()=>
            {
                if(_busy)return;_busy=true;_applyButton.Disabled=true;walk!.Disabled=true;
                try{await visit(peers[target.Selected].Id);QueueFree();}
                catch(Exception error){_message.Text=error.Message;}
                finally{_busy=false;if(IsInstanceValid(_applyButton))_applyButton.Disabled=false;if(IsInstanceValid(walk))walk!.Disabled=false;}
            });
            walk.TooltipText="Resume to walk to this Frong and start a model-driven conversation. No teleportation.";meeting.AddChild(walk);
        }
        _message=GameUi.Label("",13,GameUi.Teal);_message.AutowrapMode=TextServer.AutowrapMode.WordSmart;layout.AddChild(_message);
        var actions=new HBoxContainer();actions.AddThemeConstantOverride("separation",10);layout.AddChild(actions);actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});actions.AddChild(GameUi.Button("Cancel",Close));_applyButton=GameUi.Button("Apply & save",Apply,true);actions.AddChild(_applyButton);
    }
    private void Add(GridContainer grid,string name,float value,float minimum,float maximum,double step=1)
    {grid.AddChild(GameUi.Label(name,14));var field=new SpinBox{MinValue=minimum,MaxValue=maximum,Step=step,Value=value,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};grid.AddChild(field);_values[name]=field;}
    private float Value(string key)=>(float)_values[key].Value;
    private async void Apply()
    {
        if(_busy)return;_busy=true;_applyButton.Disabled=true;
        try
        {
            await _apply(new(){Health=Value("Health"),Hunger=Value("Hunger"),Energy=Value("Energy"),ObserverAffinity=Value("Observer affinity"),ObserverTrust=Value("Observer trust"),Personality=new(Value("Greed"),Value("Generosity"),Value("Empathy"),Value("Trust"),Value("Ambition"),Value("Curiosity"),Value("Sociability"),Value("Fearfulness"))});
            QueueFree();
        }
        catch(Exception error){_message.Text=error.Message;}
        finally{_busy=false;if(IsInstanceValid(_applyButton))_applyButton.Disabled=false;}
    }
    private void Close(){if(!_busy)QueueFree();}
}
