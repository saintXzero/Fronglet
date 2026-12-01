using Godot;
namespace Fronglet.UI;

/// <summary>One palette and control language for the in-world HUD and every embedded window.</summary>
public static class GameUi
{
    public static readonly Color Ink=new("#12372f"),Cream=new("#f2e6b9"),Muted=new("#a8bfac"),Gold=new("#d9bc77"),Teal=new("#81b5a2");
    private static Font? _font,_displayFont;
    public static Font Font=>_font??=new SystemFont{FontNames=["Segoe UI","Arial"],FontWeight=550};
    public static Font DisplayFont=>_displayFont??=new SystemFont{FontNames=["Consolas","Courier New"],FontWeight=700,Antialiasing=TextServer.FontAntialiasing.None};
    public static StyleBoxFlat Surface(string color="#17382f",int margin=12,int radius=7,bool border=false)
        =>new(){BgColor=new(color),BorderColor=new("#4e6854"),BorderWidthLeft=border?1:0,BorderWidthRight=border?1:0,BorderWidthTop=border?1:0,BorderWidthBottom=border?1:0,CornerRadiusTopLeft=radius,CornerRadiusTopRight=radius,CornerRadiusBottomLeft=radius,CornerRadiusBottomRight=radius,CornerDetail=5,AntiAliasing=true,ShadowColor=new(.02f,.06f,.05f,.32f),ShadowSize=3,ShadowOffset=new(0,2),ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin};
    public static StyleBoxFlat Box(string color="#17382f",int margin=12)=>Surface(color,margin,5,true);
    public static StyleBoxFlat FocusRing()=>new(){DrawCenter=false,BorderColor=Gold,BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=2};
    public static Theme CreateTheme()
    {
        var theme=new Theme{DefaultFont=Font,DefaultFontSize=15};
        foreach(string type in new[]{"Label","Button","LineEdit","TextEdit","OptionButton","CheckBox","RichTextLabel","TabContainer","PopupMenu","SpinBox"})
        {theme.SetColor("font_color",type,Cream);theme.SetColor("font_hover_color",type,new("#fff6dd"));theme.SetColor("font_focus_color",type,Cream);theme.SetColor("font_disabled_color",type,new("#71847a"));}
        foreach(string type in new[]{"Button","OptionButton"})
        {theme.SetStylebox("normal",type,Box("#304f43",9));theme.SetStylebox("hover",type,Box("#466a57",9));theme.SetStylebox("pressed",type,Box("#233d35",9));theme.SetStylebox("disabled",type,Box("#2b4138",9));theme.SetStylebox("focus",type,FocusRing());}
        theme.SetStylebox("normal","LineEdit",Box("#152e2b",8));theme.SetStylebox("focus","LineEdit",Box("#1f3e34",8));theme.SetColor("caret_color","LineEdit",Gold);theme.SetColor("selection_color","LineEdit",new("#597c60"));
        theme.SetStylebox("normal","TextEdit",Surface("#102c27",10,5,true));theme.SetStylebox("focus","TextEdit",Surface("#16392f",10,5,true));theme.SetColor("caret_color","TextEdit",Gold);theme.SetColor("selection_color","TextEdit",new("#48694d"));theme.SetColor("background_color","TextEdit",new("#102c27"));
        theme.SetStylebox("panel","TabContainer",Box("#213d34",12));theme.SetStylebox("tab_selected","TabContainer",Box("#4b6650",10));theme.SetStylebox("tab_unselected","TabContainer",Box("#2b443b",10));
        theme.SetStylebox("panel","PopupMenu",Box("#233e36",10));theme.SetStylebox("hover","PopupMenu",Box("#4b6b53",5));
        theme.SetStylebox("panel","TooltipPanel",Box("#152d29",10));theme.SetColor("font_color","TooltipLabel",Cream);theme.SetFont("font","TooltipLabel",Font);theme.SetFontSize("font_size","TooltipLabel",13);
        theme.SetStylebox("background","ProgressBar",Box("#142d2a",0));theme.SetStylebox("fill","ProgressBar",Box("#87ac78",0));
        theme.SetStylebox("slider","HSlider",new StyleBoxFlat{BgColor=new("#52694a"),ContentMarginTop=4,ContentMarginBottom=4,CornerRadiusTopLeft=3,CornerRadiusTopRight=3,CornerRadiusBottomLeft=3,CornerRadiusBottomRight=3,AntiAliasing=false});
        theme.SetStylebox("grabber_area","HSlider",new StyleBoxFlat{BgColor=new("#e2c792"),ContentMarginTop=4,ContentMarginBottom=4});theme.SetStylebox("grabber_area_highlight","HSlider",new StyleBoxFlat{BgColor=new("#f3dca9"),ContentMarginTop=4,ContentMarginBottom=4});theme.SetIcon("grabber","HSlider",Knob);theme.SetIcon("grabber_highlight","HSlider",Knob);
        theme.SetIcon("checked","CheckBox",Checked);theme.SetIcon("unchecked","CheckBox",Unchecked);
        foreach(string state in new[]{"normal","hover","pressed","disabled","focus"})theme.SetStylebox(state,"CheckBox",new StyleBoxEmpty{ContentMarginLeft=3,ContentMarginRight=3,ContentMarginTop=4,ContentMarginBottom=4});
        theme.SetConstant("h_separation","GridContainer",8);theme.SetConstant("v_separation","GridContainer",8);return theme;
    }
    public static Label Label(string value,int size=16,Color? color=null)
    {
        var label=new Label{Text=value,MouseFilter=Control.MouseFilterEnum.Ignore};label.AddThemeFontOverride("font",size>=28?DisplayFont:Font);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color??Cream);return label;
    }
    public static Button Button(string text,Action action,bool light=false)
    {
        var button=new RetroButton{Text=text,CustomMinimumSize=new(0,38),MouseDefaultCursorShape=Control.CursorShape.PointingHand,FocusMode=Control.FocusModeEnum.None};
        button.AddThemeStyleboxOverride("normal",Box(light?"#dfc58f":"#304f43",9));button.AddThemeStyleboxOverride("hover",Box(light?"#f3dfae":"#466a57",9));button.AddThemeStyleboxOverride("pressed",Box(light?"#c3a773":"#233d35",9));
        button.AddThemeColorOverride("font_color",light?Ink:Cream);button.AddThemeColorOverride("font_hover_color",light?Ink:Cream);button.AddThemeColorOverride("font_pressed_color",light?Ink:Cream);button.AddThemeColorOverride("font_focus_color",light?Ink:Cream);button.AddThemeFontOverride("font",Font);button.AddThemeFontSizeOverride("font_size",15);button.Pressed+=action;return button;
    }
    public static PanelContainer Panel(Vector2 position,Vector2 size,string color="#203c34")
    {var panel=new PanelContainer{Position=position,Size=size,Theme=CreateTheme()};panel.AddThemeStyleboxOverride("panel",Box(color));return panel;}
    public static Label Eyebrow(string text)=>Label(text.ToUpperInvariant(),12,Gold);
    private static Texture2D? _knob,_checked,_unchecked;
    private static Texture2D Knob=>_knob??=Glyph(false,true);
    private static Texture2D Checked=>_checked??=Glyph(true,false);
    private static Texture2D Unchecked=>_unchecked??=Glyph(false,false);
    private static Texture2D Glyph(bool tick,bool knob)
    {
        int width=knob?15:20,height=20;using var bitmap=Image.CreateEmpty(width,height,false,Image.Format.Rgba8);bitmap.Fill(Colors.Transparent);
        for(int y=1;y<height-1;y++)for(int x=1;x<width-1;x++)bitmap.SetPixel(x,y,new Color(x<=2||x>=width-3||y<=2||y>=height-3?"#799065":"#e5cc98"));
        if(tick)foreach(var point in new[]{new Vector2I(5,9),new(6,10),new(7,11),new(8,12),new(9,11),new(10,10),new(11,9),new(12,8),new(13,7)})for(int dx=0;dx<2;dx++)for(int dy=0;dy<2;dy++)bitmap.SetPixel(point.X+dx,point.Y+dy,Ink);
        return ImageTexture.CreateFromImage(bitmap);
    }
    public static void Popup(Window window,Vector2I preferred)
    {
        window.Borderless=true;
        // Every embedded dialog uses its existing close handler (including busy/drain guards).
        window.WindowInput+=e=>{if(e is InputEventKey{Pressed:true,Echo:false} k&&(k.Keycode==Key.Escape||k.PhysicalKeycode==Key.Escape)){window.SetInputAsHandled();window.EmitSignal(Window.SignalName.CloseRequested);}};
        foreach(var b in window.FindChildren("*","Button",true,false).OfType<Button>()){b.FocusMode=Control.FocusModeEnum.All;b.AddThemeStyleboxOverride("focus",FocusRing());}
        var size=window.GetParent().GetViewport().GetVisibleRect().Size;Vector2I available=new((int)size.X-32,(int)size.Y-48);
        window.MinSize=new(Math.Min(window.MinSize.X,Math.Max(500,available.X)),Math.Min(window.MinSize.Y,Math.Max(400,available.Y)));
        window.PopupCentered(new(Math.Max(500,Math.Min(preferred.X,available.X)),Math.Max(400,Math.Min(preferred.Y,available.Y))));
    }
}

public partial class RetroButton : Button
{
    private float _hover;
    public override void _Process(double delta){float next=Mathf.MoveToward(_hover,IsHovered()?1:0,(float)delta*9);if(next!=_hover){_hover=next;QueueRedraw();}}
    public override void _Draw(){base._Draw();if(_hover>0)DrawLine(new(3,3),new(Size.X-3,3),new Color(.96f,.89f,.65f,.4f*_hover),2);}
}

public partial class ToolbarIcon : Button
{
    private StyleBoxFlat? _activeSurface;
    public new string Icon {get;set;}="hand";public string Badge {get;set;}="";public bool Active {get;set;}
    public override void _Ready(){_activeSurface=GameUi.Surface("#355645",0,8);CustomMinimumSize=new(70,64);FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=CursorShape.PointingHand;TextureFilter=TextureFilterEnum.Linear;foreach(var state in new[]{"normal","hover","pressed"})AddThemeStyleboxOverride(state,GameUi.Surface(state=="normal"?"#112f2900":state=="hover"?"#365543":"#49634a",4,8));MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;}
    public override void _ExitTree(){_activeSurface?.Dispose();}
    public override void _Draw()
    {
        base._Draw();if(Active&&_activeSurface!=null)DrawStyleBox(_activeSurface,new(Vector2.Zero,Size));float iconSize=32;Vector2 at=new((Size.X-iconSize)/2,8);if(IsHovered())at.Y-=2;DrawTextureRect(GameIcons.Ui(Icon),new(at,new(iconSize,iconSize)),false);
        DrawString(GameUi.Font,new(0,Size.Y-7),Icon switch{"time"=>"Time","tools"=>"World","hand"=>"Hand","inventory"=>"Items",_=>"Build"},HorizontalAlignment.Center,Size.X,12,Active?GameUi.Cream:GameUi.Muted);
        if(Badge.Length>0)DrawString(GameUi.Font,new(Size.X-25,15),Badge,HorizontalAlignment.Center,23,11,GameUi.Gold);if(Active)DrawLine(new(Size.X/2-8,Size.Y-1),new(Size.X/2+8,Size.Y-1),GameUi.Gold,2);
    }
}
