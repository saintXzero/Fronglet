using Godot;
namespace Fronglet.UI;

public partial class MenuBackdrop : Control
{
    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero,Size),new Color("#153c35"));
        for(int i=0;i<5;i++){float x=790+i*178;DrawColoredPolygon([new Vector2(x,0),new(x+80,0),new(x-180,630),new(x-270,630)],new Color(.81f,.78f,.45f,.025f));}
        foreach(var p in new[]{new Vector2(470,60),new(1280,130),new(425,530),new(1360,520)})
        {Color mist=new(.68f,.78f,.70f,.045f);DrawRect(new(p,new(135,25)),mist);DrawRect(new(p+new Vector2(21,-18),new(91,22)),mist);DrawRect(new(p+new Vector2(44,-29),new(46,20)),mist);}
        for(int i=0;i<35;i++)DrawRect(new(new Vector2(25+i*173%1400,21+i*97%850),new(2,2)),new Color(.85f,.83f,.58f,.11f));
    }
}
public partial class MenuIsland : Control
{
    private Texture2D? _hero;
    public override void _Ready(){if(Godot.FileAccess.FileExists("res://assets/menu-island.png")){using var picture=Image.LoadFromFile("res://assets/menu-island.png");_hero=ImageTexture.CreateFromImage(picture);}TextureFilter=TextureFilterEnum.Nearest;QueueRedraw();}
    public override void _ExitTree(){_hero?.Dispose();}
    public override void _Draw()
    {
        if(_hero==null){DrawColoredPolygon([new Vector2(70,280),new(480,85),new(900,280),new(480,500)],new Color("#60854c"));return;}
        Vector2 imageSize=_hero.GetSize();float fit=Math.Min(Size.X/imageSize.X,Size.Y/imageSize.Y);Vector2 drawing=imageSize*fit;DrawTextureRect(_hero,new((Size-drawing)/2,drawing),false);
    }
}
public partial class MenuWordmark : Control
{
    public override void _Draw()
    {
        Color pine=new("#234b32"),edge=new("#95ac68"),leaf=new("#729a4c");var shape=new[]{new Vector2(12,54),new(135,54),new(145,41),new(187,41),new(200,54),new(323,54),new(332,65),new(332,127),new(320,139),new(14,139),new(3,127),new(3,66)};DrawColoredPolygon(shape,pine);DrawPolyline(shape.Concat(new[]{shape[0]}).ToArray(),edge,2);
        foreach(var point in new[]{new Vector2(10,89),new(30,125),new(308,88),new(287,128)})DrawColoredPolygon([point,point+new Vector2(10,-16),point+new Vector2(25,-18),point+new Vector2(21,-2),point+new Vector2(8,5)],leaf);
        Color fur=new("#f4d477"),shade=new("#b9934e");DrawRect(new(145,11,43,35),shade);DrawRect(new(140,16,53,27),fur);DrawRect(new(134,22,8,17),fur);DrawRect(new(192,22,8,17),fur);DrawRect(new(149,22,7,10),new Color("#fff4d1"));DrawRect(new(178,22,7,10),new Color("#fff4d1"));DrawRect(new(152,25,4,6),pine);DrawRect(new(178,25,4,6),pine);DrawRect(new(163,36,10,3),pine);DrawLine(new(122,12),new(115,5),edge,3);DrawLine(new(211,12),new(219,4),edge,3);
        DrawString(GameUi.Font,new(22,114),"Fronglet",HorizontalAlignment.Center,290,49,GameUi.Cream);
    }
}
public partial class MenuNavButton : RetroButton
{
    public string IconKind {get;set;}="new";public bool Light {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=new(0,66);FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=CursorShape.PointingHand;Alignment=HorizontalAlignment.Left;
        foreach(var state in new[]{"normal","hover","pressed","disabled"}){var box=GameUi.Box(state=="disabled"?"#244136":Light?state=="hover"?"#f5dfaa":"#e8d09a":state=="hover"?"#385f43":"#214b36",10);box.ContentMarginLeft=71;AddThemeStyleboxOverride(state,box);}
        AddThemeColorOverride("font_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_hover_color",Light?GameUi.Ink:GameUi.Cream);AddThemeFontSizeOverride("font_size",21);AddThemeFontOverride("font",GameUi.Font);
    }
    public override void _Draw()
    {
        base._Draw();var c=Disabled?GameUi.Muted:Light?GameUi.Ink:GameUi.Gold;Vector2 p=new(29,Size.Y/2);
        void L(float x,float y,float xx,float yy,float width=3)=>DrawLine(p+new Vector2(x,y),p+new Vector2(xx,yy),c,width);
        switch(IconKind)
        {
            case "new":DrawColoredPolygon([p+new Vector2(-6,-12),p+new Vector2(12,0),p+new Vector2(-6,12)],c);break;
            case "continue":L(-10,-13,-3,-13);L(-10,-13,-10,13);L(-10,13,-3,13);L(-3,0,13,0);L(6,-8,14,0);L(14,0,6,8);break;
            case "load":DrawRect(new(p-new Vector2(12,12),new(24,25)),c,false,3);DrawRect(new(p+new Vector2(-5,2),new(11,10)),c,false,2);L(-5,-11,-5,-4);L(-5,-4,7,-4);L(7,-4,7,-11);break;
            case "models":DrawPolyline([p+new Vector2(0,-13),p+new Vector2(13,-6),p+new Vector2(13,8),p+new Vector2(0,15),p+new Vector2(-13,8),p+new Vector2(-13,-6),p+new Vector2(0,-13)],c,2);L(-13,-6,0,1,2);L(13,-6,0,1,2);L(0,1,0,15,2);break;
            case "settings":for(int i=0;i<8;i++){float a=i*Mathf.Pi/4;Vector2 v=new(MathF.Cos(a)*11,MathF.Sin(a)*11);DrawRect(new(p+v-new Vector2(4,4),new(8,8)),c);}DrawCircle(p,10,c);DrawCircle(p,4,Light?GameUi.Cream:new Color("#214b36"));break;
            case "exit":DrawArc(p+new Vector2(0,2),12,-Mathf.Pi*.2f,Mathf.Pi*1.2f,24,c,3);L(0,-14,0,1);break;
        }
    }
}
public partial class WorldPresetButton : Button
{
    public string Caption {get;set;}="Meadow";public string Kind {get;set;}="meadow";
    public override void _Ready(){CustomMinimumSize=new(129,123);FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=CursorShape.PointingHand;AddThemeStyleboxOverride("normal",GameUi.Box(Kind=="meadow"?"#dcc68f":"#244c36",8));AddThemeStyleboxOverride("hover",GameUi.Box("#54744c",8));}
    public override void _Draw()
    {
        base._Draw();Color ink=Kind=="meadow"?GameUi.Ink:GameUi.Cream;Vector2 mid=new(Size.X/2,39);
        int count=Kind=="woodland"?4:Kind=="small"?1:2;for(int i=0;i<count;i++){Vector2 p=mid+new Vector2((i-(count-1)/2f)*18,Math.Abs(i-(count-1)/2f)*4);DrawRect(new(p+new Vector2(-2,3),new(5,25)),new Color("#a28b50"));DrawRect(new(p+new Vector2(-11,-9),new(22,25)),new Color("#72974d"));DrawRect(new(p+new Vector2(-8,-14),new(16,29)),new Color("#8bad58"));DrawRect(new(p+new Vector2(-4,-17),new(8,10)),new Color("#9cbc6c"));}
        DrawString(GameUi.Font,new(0,Size.Y-17),Caption,HorizontalAlignment.Center,Size.X,15,ink);
    }
}
public partial class SaveMarker : Control
{
    public int Seed {get;set;}
    public override void _Draw(){Color grass=new("#91af5e");DrawColoredPolygon([new Vector2(1,16),new(9,10),new(15,14),new(21,6),new(27,17)],grass);DrawRect(new(8,3,4,13),grass);DrawRect(new(18,0,4,15),new Color("#70994c"));}
}
