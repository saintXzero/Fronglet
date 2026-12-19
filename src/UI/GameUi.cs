using Godot;
namespace Fronglet.UI;

/// <summary>Native, export-safe pixel controls. Theme resources are built once, outside the render loop.</summary>
public static class GameUi
{
    public static readonly Color Ink=new(SkyPalette.Ink),Cream=new(SkyPalette.Paper),Muted=new(SkyPalette.Secondary),Gold=new(SkyPalette.Honey),Teal=new(SkyPalette.Focus);
    private static Font? _font;
    private static FontVariation? _heading;
    public static Font Font=>_font??=LoadReed();
    // Keep diagnostic/CRT callers on their established face. Headings get one extra logical pixel of tracking.
    public static Font DisplayFont=>Font;
    private static Font Heading=>_heading??=new FontVariation{BaseFont=Font,SpacingGlyph=1};
    private static Font LoadReed()=>PixelFontLoader.LoadReed();
    // Public factories return caller-owned overrides: existing callers adjust individual margins.
    public static StyleBoxFlat Surface(string color=SkyPalette.Cloud,int margin=12,int radius=7,bool border=false)
    {
        int notch=radius>0?4:0,w=border?3:0;
        return new(){BgColor=new(color),BorderColor=new(PixelSkin.Edge),BorderWidthLeft=w,BorderWidthRight=w,BorderWidthTop=w,BorderWidthBottom=w,
            CornerRadiusTopLeft=notch,CornerRadiusTopRight=notch,CornerRadiusBottomLeft=notch,CornerRadiusBottomRight=notch,CornerDetail=1,
            AntiAliasing=false,ShadowSize=0,ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin};
    }
    public static StyleBoxFlat Box(string color=SkyPalette.Cloud,int margin=12)=>Surface(color,margin,2,true);
    public static StyleBoxFlat FocusRing()=>new(){DrawCenter=false,AntiAliasing=false,BorderColor=new(SkyPalette.Focus),BorderWidthLeft=3,BorderWidthRight=3,BorderWidthTop=3,BorderWidthBottom=3,CornerRadiusTopLeft=4,CornerRadiusTopRight=4,CornerRadiusBottomLeft=4,CornerRadiusBottomRight=4,CornerDetail=1};
    // A few specialised windows customise their Theme after construction. Share fonts/styles,
    // but give callers a shallow Theme copy so font overrides cannot affect unrelated windows.
    public static Theme CreateTheme()=>(Theme)PixelSkin.Shared.Duplicate(false);

    public static Label Label(string value,int size=16,Color? color=null)
    {
        var label=new Label{Text=value,MouseFilter=Control.MouseFilterEnum.Ignore,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        label.AddThemeFontOverride("font",size>=28?Heading:Font);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color??Ink);return label;
    }
    public static Button Button(string text,Action action,bool light=false)
    {
        var b=new RetroButton{Text=text,CustomMinimumSize=new(0,36),MouseDefaultCursorShape=Control.CursorShape.PointingHand,FocusMode=Control.FocusModeEnum.All,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        if(light){
            b.AddThemeStyleboxOverride("normal",PixelSkin.Frame(SkyPalette.Honey,"accent"));b.AddThemeStyleboxOverride("hover",PixelSkin.Frame(SkyPalette.HoneyLight,"accent"));
            b.AddThemeStyleboxOverride("pressed",PixelSkin.Frame(SkyPalette.HoneyShade,"well"));b.AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame(SkyPalette.HoneyShade,"well"));
        }else{
            b.AddThemeStyleboxOverride("normal",PixelSkin.Frame(PixelSkin.Face,"plate"));b.AddThemeStyleboxOverride("hover",PixelSkin.Frame(SkyPalette.Sky,"active"));
            b.AddThemeStyleboxOverride("pressed",PixelSkin.Frame(SkyPalette.Press,"well"));b.AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame(SkyPalette.Press,"well"));
        }
        b.AddThemeStyleboxOverride("disabled",PixelSkin.Frame(SkyPalette.DisabledFill,"muted"));b.AddThemeStyleboxOverride("focus",PixelSkin.Frame(PixelSkin.Pine,"focus"));
        foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_hover_pressed_color","font_focus_color"})b.AddThemeColorOverride(state,Ink);
        b.AddThemeColorOverride("font_disabled_color",new Color(SkyPalette.DisabledInk));b.AddThemeFontOverride("font",Font);b.AddThemeFontSizeOverride("font_size",16);b.Pressed+=action;return b;
    }
    public static PanelContainer Panel(Vector2 position,Vector2 size,string color=SkyPalette.Cloud)
    {
        var panel=new PanelContainer{Position=position,Size=size,Theme=PixelSkin.Shared,TextureFilter=CanvasItem.TextureFilterEnum.Nearest};
        panel.AddThemeStyleboxOverride("panel",PixelSkin.Frame(color=="#18392f"?SkyPalette.Cloud:color,"plate",12,10));return panel;
    }
    public static Label Eyebrow(string text)=>Label(text.ToUpperInvariant(),15,Teal);

    private static void AllowTransparentBackground(Window window)
    {
        window.TransparentBg=true;
        window.Transparent=true;
    }

    public static void Popup(Window window,Vector2I preferred)
    {
        window.Borderless=true;
        // A stepped StyleBox has intentional alpha at its corners. Do not clear
        // the embedded viewport to the project's opaque 3D background behind it.
        AllowTransparentBackground(window);
        foreach(var option in window.FindChildren("*","OptionButton",true,false).OfType<OptionButton>())
            AllowTransparentBackground(option.GetPopup());
        foreach(var menu in window.FindChildren("*","MenuButton",true,false).OfType<MenuButton>())
            AllowTransparentBackground(menu.GetPopup());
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
        bool readable=window is SettingsWindow or CreateWorldWindow or PopulationDefaultsWindow or NamedSetupWindow or ModelSettingsWindow or DirectBackendSetupWindow;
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
        AddThemeStyleboxOverride("normal",PixelSkin.Frame(SkyPalette.Cloud,"plate",2,2));AddThemeStyleboxOverride("hover",PixelSkin.Frame(SkyPalette.Sky,"active",2,2));
        AddThemeStyleboxOverride("pressed",PixelSkin.Frame(SkyPalette.Press,"well",2,2));AddThemeStyleboxOverride("focus",PixelSkin.Frame(PixelSkin.Pine,"focus",2,2));
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
    }
    public override void _Draw()
    {
        base._Draw();float center=Mathf.Floor(Size.X/2);
        if(Active){
            // A notched underbar reads as selected independently of the focus corner brackets.
            DrawRect(new(9,Size.Y-8,Size.X-18,3),GameUi.Teal);
            DrawRect(new(9,Size.Y-10,3,2),GameUi.Teal);DrawRect(new(Size.X-12,Size.Y-10,3,2),GameUi.Teal);
        }
        DrawTextureRect(GameIcons.Ui(Icon),new(center-16,6,32,32),false);
        DrawString(GameUi.Font,new(0,Size.Y-12),Icon switch{"time"=>"Time","tools"=>"World","hand"=>"Hand","inventory"=>"Items",_=>"Build"},HorizontalAlignment.Center,Mathf.Floor(Size.X),16,Active?GameUi.Ink:GameUi.Muted);
        if(Badge.Length>0){DrawRect(new(Size.X-19,2,17,13),GameUi.Ink);DrawString(GameUi.Font,new(Size.X-19,13),Badge,HorizontalAlignment.Center,17,12,GameUi.Gold);}
    }
}
