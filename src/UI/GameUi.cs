using Godot;
namespace Fronglet.UI;

/// <summary>One palette and control language for the in-world HUD and every embedded window.</summary>
public static class GameUi
{
    public static readonly Color Ink=new("#283b35"),Cream=new("#f6ebca"),Muted=new("#a8bfac"),Gold=new("#dcb979"),Teal=new("#81b5a2");
    private static Font? _font;
    public static Font Font=>_font??=new SystemFont{FontNames=["Consolas","Courier New"],FontWeight=600,Antialiasing=TextServer.FontAntialiasing.None};
    public static StyleBoxFlat Box(string color="#233e36",int margin=12)
        =>new(){BgColor=new(color),BorderColor=new("#9cab7b"),BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=3,CornerRadiusTopLeft=6,CornerRadiusTopRight=6,CornerRadiusBottomLeft=6,CornerRadiusBottomRight=6,CornerDetail=1,AntiAliasing=false,ShadowColor=new(0.025f,.06f,.05f,.5f),ShadowSize=4,ShadowOffset=new(0,4),ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin};
    public static Theme CreateTheme()
    {
        var theme=new Theme{DefaultFont=Font,DefaultFontSize=15};
        foreach(string type in new[]{"Label","Button","LineEdit","OptionButton","CheckBox","RichTextLabel","TabContainer","PopupMenu","SpinBox"})
        {theme.SetColor("font_color",type,Cream);theme.SetColor("font_hover_color",type,new("#fff6dd"));theme.SetColor("font_focus_color",type,Cream);theme.SetColor("font_disabled_color",type,new("#71847a"));}
        foreach(string type in new[]{"Button","OptionButton"})
        {theme.SetStylebox("normal",type,Box("#335247",9));theme.SetStylebox("hover",type,Box("#466a57",9));theme.SetStylebox("pressed",type,Box("#233d35",9));theme.SetStylebox("disabled",type,Box("#2b4138",9));theme.SetStylebox("focus",type,new StyleBoxEmpty());}
        theme.SetStylebox("normal","LineEdit",Box("#152e2b",8));theme.SetStylebox("focus","LineEdit",Box("#1f3e34",8));theme.SetColor("caret_color","LineEdit",Gold);theme.SetColor("selection_color","LineEdit",new("#597c60"));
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
        var label=new Label{Text=value,MouseFilter=Control.MouseFilterEnum.Ignore};label.AddThemeFontOverride("font",Font);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color??Cream);return label;
    }
    public static Button Button(string text,Action action,bool light=false)
    {
        var button=new RetroButton{Text=text,CustomMinimumSize=new(0,38),MouseDefaultCursorShape=Control.CursorShape.PointingHand,FocusMode=Control.FocusModeEnum.None};
        button.AddThemeStyleboxOverride("normal",Box(light?"#dfc58f":"#335247",9));button.AddThemeStyleboxOverride("hover",Box(light?"#f3dfae":"#466a57",9));button.AddThemeStyleboxOverride("pressed",Box(light?"#c3a773":"#233d35",9));
        button.AddThemeColorOverride("font_color",light?Ink:Cream);button.AddThemeColorOverride("font_hover_color",light?Ink:Cream);button.AddThemeColorOverride("font_pressed_color",light?Ink:Cream);button.AddThemeFontOverride("font",Font);button.AddThemeFontSizeOverride("font_size",15);button.Pressed+=action;return button;
    }
    public static PanelContainer Panel(Vector2 position,Vector2 size,string color="#233e36")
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
    public new string Icon {get;set;}="hand";
    public string Badge {get;set;}="";
    public bool Active {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=new(70,72);MouseDefaultCursorShape=Control.CursorShape.PointingHand;FocusMode=FocusModeEnum.None;
        AddThemeStyleboxOverride("normal",GameUi.Box("#e4d3a2",3));AddThemeStyleboxOverride("hover",GameUi.Box("#f6e7bc",3));AddThemeStyleboxOverride("pressed",GameUi.Box("#bca675",3));
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;
    }
    public override void _Draw()
    {
        base._Draw();Color ink=new("#344c40"),wood=new("#987446"),metal=new("#8ab1a3"),gold=new("#d5aa54");Vector2 offset=new((Size.X-64)/2,-2);
        void Rect(float x,float y,float w,float h,Color color)=>DrawRect(new(offset+new Vector2(x,y),new(w,h)),color);
        void Line(float x,float y,float xx,float yy,Color color,float width=3)=>DrawLine(offset+new Vector2(x,y),offset+new Vector2(xx,yy),color,width);
        switch(Icon)
        {
            case "time":Rect(18,12,28,4,wood);Rect(18,45,28,4,wood);Line(22,17,42,44,ink,2);Line(42,17,22,44,ink,2);DrawColoredPolygon([offset+new Vector2(24,18),offset+new Vector2(40,18),offset+new Vector2(32,29)],gold);DrawColoredPolygon([offset+new Vector2(24,43),offset+new Vector2(40,43),offset+new Vector2(32,34)],gold);break;
            case "tools":Line(21,44,42,17,wood,5);DrawColoredPolygon([offset+new Vector2(29,14),offset+new Vector2(47,16),offset+new Vector2(49,27),offset+new Vector2(36,26)],metal);Line(16,20,43,45,wood,4);Rect(12,14,15,8,ink);break;
            case "inventory":Rect(16,22,33,25,wood);Rect(19,19,27,6,gold);Line(23,20,23,13,ink);Line(23,13,40,13,ink);Line(40,13,40,20,ink);Rect(16,25,33,7,new("#b48d52"));Rect(30,28,6,10,new("#e3cf8e"));break;
            case "buildings":DrawColoredPolygon([offset+new Vector2(12,28),offset+new Vector2(31,12),offset+new Vector2(51,28)],new Color("#b8754a"));Rect(18,28,28,20,new("#b6b989"));Rect(29,35,8,13,wood);Rect(21,32,5,6,new("#638f89"));break;
            case "knife":Line(22,44,30,33,wood,6);DrawColoredPolygon([offset+new Vector2(27,30),offset+new Vector2(45,11),offset+new Vector2(46,26),offset+new Vector2(34,38)],metal);break;
            default:Rect(25,28,22,16,new("#d8a970"));Rect(25,11,7,27,new("#e8bf83"));Rect(33,23,6,16,new("#e8bf83"));Rect(41,26,6,13,new("#d8a970"));Line(23,34,16,28,new("#d8a970"),6);Rect(29,43,15,6,new("#b68754"));break;
        }
        string caption=Icon switch{"time"=>"TIME","tools"=>"WORLD","hand"=>"HAND","inventory"=>"ITEMS","buildings"=>"BUILD",_=>"KNIFE"};DrawString(GameUi.Font,new(0,Size.Y-8),caption,HorizontalAlignment.Center,Size.X,10,ink);
        if(Badge.Length>0)DrawString(GameUi.Font,new(Size.X-24,16),Badge,HorizontalAlignment.Center,22,11,ink);
        if(Active){DrawRect(new(new Vector2(2,2),Size-new Vector2(4,4)),new("#427b68"),false,3);DrawRect(new(new Vector2(Size.X/2-8,Size.Y-4),new Vector2(16,3)),new("#427b68"));}
    }
}
