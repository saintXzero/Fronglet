using Godot;
using Fronglet.UI;
using System.Globalization;

namespace Fronglet.World;

/// <summary>Engine-accounted graphics allocations, not device/process residency or free VRAM.</summary>
public partial class GraphicsMemoryOverlay : PanelContainer
{
    public readonly record struct Reading(bool Available,ulong TotalBytes,ulong TextureBytes,ulong BufferBytes,string Renderer);
    private Label _text=null!;
    private double _untilSample;
    public Reading Current {get;private set;}
    public ulong PeakBytes {get;private set;}
    public int Samples {get;private set;}
    public string Readout=>_text.Text;
    public bool Enabled
    {
        get=>Visible;
        set {if(Visible==value)return;Visible=value;if(value)ResetPeak();}
    }
    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        var panel=new StyleBoxFlat{BgColor=new Color("#12372fe8"),CornerRadiusTopLeft=5,CornerRadiusTopRight=5,CornerRadiusBottomLeft=5,CornerRadiusBottomRight=5,ContentMarginLeft=10,ContentMarginRight=10,ContentMarginTop=7,ContentMarginBottom=7};
        AddThemeStyleboxOverride("panel",panel);
        _text=GameUi.Label("Graphics memory · waiting for renderer",13);_text.MouseFilter=MouseFilterEnum.Ignore;AddChild(_text);
    }
    public void ResetPeak(){PeakBytes=0;Current=default;_untilSample=0;}
    public override void _Process(double delta)
    {
        if(!IsVisibleInTree())return;
        _untilSample-=delta;if(_untilSample>0)return;
        SampleNow();
    }
    public Reading SampleNow()
    {
        _untilSample=1;
        bool available=DisplayServer.GetName()!="headless"&&Engine.GetFramesDrawn()>=2;
        Current=available?new(true,RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed),RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed),RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed),RenderingServer.GetCurrentRenderingMethod().ToString()):new(false,0,0,0,"unavailable");
        Samples++;
        if(!available){_text.Text="Graphics memory unavailable";return Current;}
        PeakBytes=Math.Max(PeakBytes,Current.TotalBytes);
        static string MiB(ulong bytes)=>(bytes/1048576d).ToString("0.0",CultureInfo.InvariantCulture)+" MiB";
        _text.Text=$"Graphics VRAM · tracked\nNow {MiB(Current.TotalBytes)}  ·  Peak {MiB(PeakBytes)}\nTextures {MiB(Current.TextureBytes)}  ·  Buffers {MiB(Current.BufferBytes)}\nGodot estimate · external LLM excluded";
        return Current;
    }
}
