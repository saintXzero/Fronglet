using Godot;
namespace Fronglet.UI;

/// <summary>Native, export-safe pixel controls. Theme resources are built once, outside the render loop.</summary>
public static class GameUi
{
    public static readonly Color Ink=new(PixelSkin.Pine),Cream=new(PixelSkin.Cream),Muted=new("#b8c5a8"),Gold=new(PixelSkin.Gold),Teal=new("#81b5a2");
    private static Font? _font;
    public static Font Font=>_font??=LoadReed();
    public static Font DisplayFont=>Font;
    private static Font LoadReed()
    {
        const string path="res://assets/gui/fonts/ReedPixel.ttf";
        var fallback=ThemeDB.FallbackFont;
        if(!ResourceLoader.Exists(path))return fallback;
        var reed=ResourceLoader.Load<FontFile>(path);
        if(reed==null)return fallback;
        reed.Antialiasing=TextServer.FontAntialiasing.Gray;
        reed.SubpixelPositioning=TextServer.SubpixelPositioning.Disabled;
        reed.Fallbacks=[fallback];return reed;
    }
    // Public factories return caller-owned overrides: existing callers adjust individual margins.
    public static StyleBoxFlat Surface(string color="#17382f",int margin=12,int radius=7,bool border=false)
    {
        int notch=radius>0?2:0,w=border?1:0;
        return new(){BgColor=new(color),BorderColor=new(PixelSkin.Edge),BorderWidthLeft=w,BorderWidthRight=w,BorderWidthTop=w,BorderWidthBottom=w,
            CornerRadiusTopLeft=notch,CornerRadiusTopRight=notch,CornerRadiusBottomLeft=notch,CornerRadiusBottomRight=notch,CornerDetail=1,
            AntiAliasing=false,ShadowSize=0,ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin};
    }
    public static StyleBoxFlat Box(string color="#17382f",int margin=12)=>Surface(color,margin,2,true);
    public static StyleBoxFlat FocusRing()=>new(){DrawCenter=false,AntiAliasing=false,BorderColor=new("#ffdf86"),BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=2};
    // A few specialised windows customise their Theme after construction. Share fonts/styles,
    // but give callers a shallow Theme copy so font overrides cannot affect unrelated windows.
    public static Theme CreateTheme()=>(Theme)PixelSkin.Shared.Duplicate(false);

    public static Label Label(string value,int size=16,Color? color=null)
    {
        var label=new Label{Text=value,MouseFilter=Control.MouseFilterEnum.Ignore,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        label.AddThemeFontOverride("font",size>=28?DisplayFont:Font);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color??Cream);return label;
    }
    public static Button Button(string text,Action action,bool light=false)
    {
        var b=new RetroButton{Text=text,CustomMinimumSize=new(0,36),MouseDefaultCursorShape=Control.CursorShape.PointingHand,FocusMode=Control.FocusModeEnum.All,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        if(light){
            b.AddThemeStyleboxOverride("normal",PixelSkin.Frame("#ddc788","accent"));b.AddThemeStyleboxOverride("hover",PixelSkin.Frame("#efe0a5","accent"));
            b.AddThemeStyleboxOverride("pressed",PixelSkin.Frame("#c1a766","accent"));b.AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame("#d9bd79","accent"));
        }else{
            b.AddThemeStyleboxOverride("normal",PixelSkin.Frame(PixelSkin.Face,"plate"));b.AddThemeStyleboxOverride("hover",PixelSkin.Frame("#41634e","active"));
            b.AddThemeStyleboxOverride("pressed",PixelSkin.Frame("#203e32","well"));b.AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame("#294c3c","active"));
        }
        b.AddThemeStyleboxOverride("disabled",PixelSkin.Frame("#2b3b34","muted"));b.AddThemeStyleboxOverride("focus",PixelSkin.Frame(PixelSkin.Pine,"focus"));
        foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_hover_pressed_color","font_focus_color"})b.AddThemeColorOverride(state,light?Ink:Cream);
        b.AddThemeColorOverride("font_disabled_color",Muted);b.AddThemeFontOverride("font",Font);b.AddThemeFontSizeOverride("font_size",16);b.Pressed+=action;return b;
    }
    public static PanelContainer Panel(Vector2 position,Vector2 size,string color="#203c34")
    {
        var panel=new PanelContainer{Position=position,Size=size,Theme=PixelSkin.Shared,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        panel.AddThemeStyleboxOverride("panel",PixelSkin.Frame(color,"plate",12,10));return panel;
    }
    public static Label Eyebrow(string text)=>Label(text.ToUpperInvariant(),13,Gold);

    public static void Popup(Window window,Vector2I preferred)
    {
        window.Borderless=true;
        // Enter and Esc stay with the native modal, including the owner's busy/drain guard.
        if(!window.HasMeta("pixel_popup_bound")){
            window.SetMeta("pixel_popup_bound",true);
            window.WindowInput+=e=>{
                if(e is not InputEventKey{Pressed:true,Echo:false} k||(k.Keycode!=Key.Escape&&k.PhysicalKeycode!=Key.Escape))return;
                if(window.GetChildren().OfType<Window>().Any(w=>w.Visible&&w.Exclusive))return;
                window.SetInputAsHandled();window.EmitSignal(Window.SignalName.CloseRequested);
            };
        }
        foreach(var b in window.FindChildren("*","Button",true,false).OfType<Button>()){
            b.FocusMode=Control.FocusModeEnum.All;if(!b.HasThemeStyleboxOverride("focus"))b.AddThemeStyleboxOverride("focus",PixelSkin.Frame(PixelSkin.Pine,"focus"));}
        bool readable=window is SettingsWindow or CreateWorldWindow or PopulationDefaultsWindow or NamedSetupWindow or ModelSettingsWindow;
        var root=window.GetTree().Root;
        if(!window.HasMeta("pixel_popup_minimum"))window.SetMeta("pixel_popup_minimum",window.MinSize);
        window.SetMeta("pixel_popup_size",preferred);
        Vector2I Fit(out Vector2 viewport)
        {
            var host=window.GetParent().GetViewport();viewport=host.GetVisibleRect().Size;
            var target=window.GetMeta("pixel_popup_size").AsVector2I();
            // The nearest viewport with embedding enabled owns layout coordinates. The
            // immediate parent Window owns lifetime but need not itself embed windows.
            if(readable){
                Viewport? embedder=host;
                while(embedder!=null&&!embedder.GuiEmbedSubwindows)embedder=embedder.GetParent()?.GetViewport();
                float canvas=root.GetStretchTransform().Scale.X;
                if(embedder!=null){viewport=embedder.GetVisibleRect().Size;if(embedder!=root)canvas=embedder.GetScreenTransform().Scale.X;}
                float lift=canvas>0?Math.Clamp(1/canvas,1,1.5f):1;
                window.ContentScaleFactor=lift;
                target=new(Mathf.RoundToInt(target.X*lift),Mathf.RoundToInt(target.Y*lift));
            }
            Vector2I room=new(Math.Max(1,(int)viewport.X-32),Math.Max(1,(int)viewport.Y-40));
            var original=window.GetMeta("pixel_popup_minimum").AsVector2I();
            window.MinSize=new(Math.Min(original.X,room.X),Math.Min(original.Y,room.Y));
            return new(Math.Clamp(target.X,1,room.X),Math.Clamp(target.Y,1,room.Y));
        }
        window.PopupCentered(Fit(out _));
        if(readable&&!window.HasMeta("pixel_resize_bound")){
            window.SetMeta("pixel_resize_bound",true);
            bool pending=false;
            void FitOpenModal(){
                pending=false;
                if(!GodotObject.IsInstanceValid(window)||!window.IsInsideTree()||!window.Visible||!window.IsEmbedded())return;
                var size=Fit(out var viewport);window.Size=size;
                // Do not reopen, reconstruct, or steal focus from a nested form.
                window.Position=(Vector2I)((viewport-size)/2).Floor();
            }
            var update=Callable.From(FitOpenModal);
            void Resized(){if(!pending&&window.Visible){pending=true;update.CallDeferred();}}
            root.SizeChanged+=Resized;
            window.TreeExiting+=()=>{root.SizeChanged-=Resized;};
        }
    }
}

// Existing scene/type contract. The native button states handle hover without 1 callback per frame.
public partial class RetroButton : Button { }

public partial class ToolbarIcon : Button
{
    public new string Icon {get;set;}="hand";
    private string _badge="";private bool _active;
    public string Badge{get=>_badge;set{if(_badge==value)return;_badge=value;QueueRedraw();}}
    public bool Active{get=>_active;set{if(_active==value)return;_active=value;QueueRedraw();}}
    public override void _Ready(){
        CustomMinimumSize=new(62,60);FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;TextureFilter=TextureFilterEnum.Nearest;
        AccessibilityName=TooltipText;
        AddThemeStyleboxOverride("normal",PixelSkin.Frame("#213c33","plate",2,2));AddThemeStyleboxOverride("hover",PixelSkin.Frame("#3a5845","active",2,2));
        AddThemeStyleboxOverride("pressed",PixelSkin.Frame("#203528","well",2,2));AddThemeStyleboxOverride("focus",PixelSkin.Frame(PixelSkin.Pine,"focus",2,2));
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
    }
    public override void _Draw()
    {
        base._Draw();float center=Mathf.Floor(Size.X/2);
        if(Active)DrawRect(new(5,Size.Y-5,Size.X-10,2),GameUi.Gold);
        DrawTextureRect(GameIcons.Ui(Icon),new(center-16,6,32,32),false);
        DrawString(GameUi.Font,new(0,Size.Y-9),Icon switch{"time"=>"Time","tools"=>"World","hand"=>"Hand","inventory"=>"Items",_=>"Build"},HorizontalAlignment.Center,Mathf.Floor(Size.X),16,Active?GameUi.Cream:GameUi.Muted);
        if(Badge.Length>0){DrawRect(new(Size.X-19,2,17,13),GameUi.Ink);DrawString(GameUi.Font,new(Size.X-19,13),Badge,HorizontalAlignment.Center,17,12,GameUi.Gold);}
    }
}
