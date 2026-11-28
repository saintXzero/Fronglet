using Godot;
namespace Fronglet.UI;

public static class GameUi
{
    public static readonly Color Ink=new("#343e2e"),Cream=new("#efe1b9"),Muted=new("#b7c9a2");
    public static StyleBoxFlat Box(string color="#243e31",int margin=12)
        =>new(){BgColor=new(color),BorderColor=new("#9a9367"),BorderWidthLeft=2,BorderWidthRight=2,BorderWidthTop=2,BorderWidthBottom=3,ContentMarginLeft=margin,ContentMarginRight=margin,ContentMarginTop=margin,ContentMarginBottom=margin};
    public static Label Label(string value,int size=16,Color? color=null)
    {
        var label=new Label{Text=value,MouseFilter=Control.MouseFilterEnum.Ignore};label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color??Cream);return label;
    }
    public static Button Button(string text,Action action,bool light=false)
    {
        var button=new Button{Text=text,CustomMinimumSize=new(0,36),MouseDefaultCursorShape=Control.CursorShape.PointingHand,FocusMode=Control.FocusModeEnum.None};
        button.AddThemeStyleboxOverride("normal",Box(light?"#e1cd9b":"#314a35",8));button.AddThemeStyleboxOverride("hover",Box(light?"#f0dfb4":"#526346",8));button.AddThemeStyleboxOverride("pressed",Box("#a9a16e",8));
        button.AddThemeColorOverride("font_color",light?Ink:Cream);button.AddThemeFontSizeOverride("font_size",15);button.Pressed+=action;return button;
    }
    public static PanelContainer Panel(Vector2 position,Vector2 size,string color="#233d30")
    {var panel=new PanelContainer{Position=position,Size=size};panel.AddThemeStyleboxOverride("panel",Box(color));return panel;}
}

public partial class ToolbarIcon : Button
{
    public new string Icon {get;set;}="hand";
    public string Badge {get;set;}="";
    public override void _Ready()
    {
        CustomMinimumSize=new(64,64);MouseDefaultCursorShape=Control.CursorShape.PointingHand;FocusMode=FocusModeEnum.None;
        AddThemeStyleboxOverride("normal",GameUi.Box("#ddcc9d",3));AddThemeStyleboxOverride("hover",GameUi.Box("#f0dfb4",3));AddThemeStyleboxOverride("pressed",GameUi.Box("#b9b17c",3));
    }
    public override void _Draw()
    {
        base._Draw();Color ink=new("#4b5037"),wood=new("#8f6942"),metal=new("#9ca98a"),gold=new("#d5aa54");
        Vector2 offset=(Size-new Vector2(64,64))/2;
        void Rect(float x,float y,float w,float h,Color color)=>DrawRect(new(offset+new Vector2(x,y),new(w,h)),color);
        void Line(float x,float y,float xx,float yy,Color color,float width=3)=>DrawLine(offset+new Vector2(x,y),offset+new Vector2(xx,yy),color,width);
        switch(Icon)
        {
            case "time":
                Rect(17,13,30,4,wood);Rect(17,46,30,4,wood);Line(21,18,43,45,ink,2);Line(43,18,21,45,ink,2);
                DrawColoredPolygon([offset+new Vector2(23,19),offset+new Vector2(41,19),offset+new Vector2(32,30)],gold);
                DrawColoredPolygon([offset+new Vector2(23,44),offset+new Vector2(41,44),offset+new Vector2(32,35)],gold);break;
            case "tools":
                Line(20,47,42,18,wood,6);DrawColoredPolygon([offset+new Vector2(29,15),offset+new Vector2(47,17),offset+new Vector2(50,28),offset+new Vector2(36,27)],metal);Line(15,20,44,48,wood,5);Rect(11,14,16,9,ink);break;
            case "inventory":
                Rect(16,23,33,26,wood);Rect(19,20,27,6,gold);Line(23,21,23,14,ink);Line(23,14,40,14,ink);Line(40,14,40,21,ink);Rect(16,26,33,7,new("#b48d52"));Rect(30,29,6,10,new("#d6c079"));break;
            case "buildings":
                DrawColoredPolygon([offset+new Vector2(11,29),offset+new Vector2(31,12),offset+new Vector2(52,29)],new Color("#a66d46"));Rect(17,29,29,21,new("#adab7d"));Rect(29,36,8,14,wood);Rect(20,33,6,6,new("#758d78"));break;
            case "knife":Line(21,47,30,35,wood,7);DrawColoredPolygon([offset+new Vector2(27,31),offset+new Vector2(45,12),offset+new Vector2(46,27),offset+new Vector2(34,39)],metal);break;
            default:
                Rect(24,29,23,17,new("#d8a970"));Rect(24,12,7,27,new("#e8bf83"));Rect(32,24,6,16,new("#e8bf83"));Rect(40,27,6,13,new("#d8a970"));Line(22,35,15,29,new("#d8a970"),7);Rect(28,44,16,6,new("#b68754"));break;
        }
        if(Badge.Length>0)DrawString(ThemeDB.FallbackFont,offset+new Vector2(40,59),Badge,HorizontalAlignment.Center,20,11,ink);
    }
}
