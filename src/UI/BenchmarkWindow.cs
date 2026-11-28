using System.Text.Json;
using Fronglet.Inference;
using Godot;
namespace Fronglet.UI;

public partial class BenchmarkWindow : Window
{
    private RichTextLabel _results=null!;
    private Button _run=null!,_cancel=null!;
    private ModelProfile[] _profiles=[];
    private string _directory="";
    private CancellationTokenSource? _runStop;
    private CancellationTokenSource _life=null!;
    private bool _closed;
    public void Initialize(ModelProfile[] profiles,string resultDirectory,CancellationToken token)
    {
        _profiles=profiles;_directory=resultDirectory;_life=CancellationTokenSource.CreateLinkedTokenSource(token);
        Theme=GameUi.CreateTheme();Title="Fronglet · Communication field test";Size=new(940,720);MinSize=new(800,600);Transient=true;Exclusive=true;
        var background=new ColorRect{Color=new("#1d3932"),MouseFilter=Control.MouseFilterEnum.Ignore};AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach(var edge in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+edge,22);
        var layout=new VBoxContainer();layout.AddThemeConstantOverride("separation",12);margin.AddChild(layout);
        var heading=new Label{Text="Can 50 Frongs hold a conversation?"};heading.AddThemeFontSizeOverride("font_size",27);layout.AddChild(heading);
        var intro=new Label{Text="50 independent minds · 25 pairs · two message rounds · 100 real requests\nThe world pauses. No creatures or model load settings are changed.",AutowrapMode=TextServer.AutowrapMode.WordSmart};layout.AddChild(intro);
        _results=new RichTextLabel{Text="This test measures actual provider token usage, request latency, failures, peak client load and NVIDIA GPU activity.\n\n50 concurrent HTTP requests can still queue behind Bionic's loaded prediction slots. The report shows both limits. Device-wide GPU activity alone does not establish model weight placement or exclusive GPU use.\n\nStart the test while Bionic and the configured API endpoints are running.",SizeFlagsVertical=Control.SizeFlags.ExpandFill,SelectionEnabled=true};
        _results.AddThemeFontSizeOverride("normal_font_size",15);layout.AddChild(_results);
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",12);layout.AddChild(row);
        _run=new Button{Text="Run 50-Frong test",CustomMinimumSize=new(210,42)};_run.Pressed+=Run;
        _cancel=new Button{Text="Cancel test",Disabled=true,CustomMinimumSize=new(140,42)};_cancel.Pressed+=()=>_runStop?.Cancel();
        var close=new Button{Text="Close",CustomMinimumSize=new(110,42)};close.Pressed+=Close;
        row.AddChild(_run);row.AddChild(_cancel);row.AddChild(new Control{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});row.AddChild(close);CloseRequested+=Close;
    }
    private async void Run()
    {
        _run.Disabled=true;_cancel.Disabled=false;_runStop=CancellationTokenSource.CreateLinkedTokenSource(_life.Token);
        var progress=new Progress<BenchmarkProgress>(p=>{if(!_closed)_results.Text=$"{p.Phase}\nRequests finished: {p.Completed}/{p.Total}\nActive HTTP requests: {p.ActiveRequests}\nReported prompt tokens: {p.KnownPromptTokens}\nReported output tokens: {p.KnownOutputTokens}\n\nWaiting for the local models…";});
        try
        {
            var result=await CommunicationBenchmark.RunAsync(_profiles,50,progress,_runStop.Token);
            string file=Path.Combine(_directory,$"communication-50-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.json");
            await Task.Run(()=>{Directory.CreateDirectory(_directory);File.WriteAllText(file,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));});
            if(!_closed)_results.Text=result.ToSummary()+"\n\nDetailed JSON saved:\n"+file;
        }
        catch(Exception error){if(!_closed)_results.Text=error is OperationCanceledException?"Test canceled.":"Test failed: "+error.Message;}
        finally{if(!_closed){_run.Disabled=false;_cancel.Disabled=true;}_runStop.Dispose();_runStop=null;}
    }
    private void Close(){_closed=true;_life.Cancel();_runStop?.Cancel();QueueFree();}
    public override void _ExitTree(){_closed=true;_life?.Cancel();_runStop?.Cancel();}
}
