using Fronglet.Simulation;
using System.Text.Json;
using Godot;
namespace Fronglet.UI;

public partial class WorldSettingsWindow : Window
{
    public void Initialize(WorldSettings settings,string path,Action saved)
    {
        Theme=GameUi.CreateTheme();Title="Fronglet · New-world settings";Size=new(670,650);Transient=true;Exclusive=true;CloseRequested+=QueueFree;
        var background=new ColorRect{Color=new(SkyPalette.Sky),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);foreach(var side in new[]{"top","left","right","bottom"})margin.AddThemeConstantOverride("margin_"+side,22);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",13);margin.AddChild(layout);
        var head=new HBoxContainer();head.AddChild(new FieldMark());head.AddChild(GameUi.Label("New-world settings",28));layout.AddChild(head);
        layout.AddChild(new Label{Text="These settings apply on the next launch. The current save is preserved.",AutowrapMode=TextServer.AutowrapMode.WordSmart});
        SpinBox Number(string label,int min,int max,int value)
        {
            var row=new HBoxContainer();row.AddChild(new Label{Text=label,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,CustomMinimumSize=new(165,32)});var field=new SpinBox{AccessibilityName=label,MinValue=min,MaxValue=max,Value=value,Step=1,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};field.GetLineEdit().AccessibilityName=label;row.AddChild(field);layout.AddChild(row);return field;
        }
        var seed=Number("World seed",0,int.MaxValue,settings.Seed);
        var population=Number("Starting Frongs",1,1000,settings.InitialPopulation);
        var cap=Number("Total population limit",1,1000,settings.PopulationCap);
        var columns=Number("Initial chunks across",1,8,settings.InitialChunkColumns);
        var rows=Number("Initial chunks down",1,8,settings.InitialChunkRows);
        var note=new Label{AutowrapMode=TextServer.AutowrapMode.WordSmart};layout.AddChild(note);
        void Refresh()=>note.Text=$"{columns.Value*SimulationWorld.ChunkWidth/PlotTerrain.Size:0} × {rows.Value*SimulationWorld.ChunkHeight/PlotTerrain.Size:0} square plots before the irregular edge cutout.\nMaximum 64 chunks. Per-type population caps are in Model configuration.";
        columns.ValueChanged+=_=>Refresh();rows.ValueChanged+=_=>Refresh();Refresh();
        var error=new Label{AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new(0,42)};error.AddThemeColorOverride("font_color",new Color(PixelForms.ProblemInk));layout.AddChild(error);
        var actions=new HBoxContainer();layout.AddChild(actions);actions.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});
        var close=GameUi.Button("Cancel",QueueFree);actions.AddChild(close);
        var save=GameUi.Button("Save for next launch",()=>
        {
            try
            {
                var updated=settings with{Seed=(int)seed.Value,InitialPopulation=(int)population.Value,PopulationCap=(int)cap.Value,InitialChunkColumns=(int)columns.Value,InitialChunkRows=(int)rows.Value};updated.Validate();
                string temporary=path+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(updated,new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true}));File.Move(temporary,path,true);saved();QueueFree();
            }
            catch(Exception e){error.Text=e.Message;}
        },true);actions.AddChild(save);
    }
}
