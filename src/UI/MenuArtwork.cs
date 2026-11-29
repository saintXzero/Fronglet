using Godot;
namespace Fronglet.UI;

public partial class MenuBackdrop : Control
{
    public bool ReducedMotion {get;set;}
    private Texture2D? _cloud;private float _time;
    public override void _Ready()
    {
        TextureFilter=TextureFilterEnum.Linear;using var bitmap=Image.CreateEmpty(320,144,false,Image.Format.Rgba8);
        (float X,float Y,float Rx,float Ry)[] puffs=[(.22f,.58f,.18f,.25f),(.39f,.43f,.2f,.29f),(.56f,.48f,.2f,.25f),(.72f,.6f,.2f,.2f)];
        for(int y=0;y<144;y++)for(int x=0;x<320;x++){float density=0;foreach(var p in puffs){float a=(x/320f-p.X)/p.Rx,b=(y/144f-p.Y)/p.Ry;density+=MathF.Exp(-(a*a+b*b)*2.8f);}bitmap.SetPixel(x,y,new Color(.67f,.79f,.73f,Math.Clamp((density-.035f)*.28f,0,.34f)));}
        _cloud=ImageTexture.CreateFromImage(bitmap);QueueRedraw();
    }
    public override void _ExitTree(){_cloud?.Dispose();}
    public override void _Process(double delta){if(!ReducedMotion){_time+=(float)delta;QueueRedraw();}}
    public override void _Draw()
    {
        DrawPolygon([Vector2.Zero,new(Size.X,0),Size,new(0,Size.Y)],[new Color("#173e37"),new("#284b3e"),new("#102e2c"),new("#102e2c")]);
        if(_cloud==null)return;
        foreach(var layer in new[]{(new Vector2(320,-30),new Vector2(590,250),.8f),(new Vector2(1010,0),new Vector2(600,250),.7f),(new Vector2(1180,320),new Vector2(500,230),.5f),(new Vector2(270,370),new Vector2(450,200),.3f),(new Vector2(700,570),new Vector2(650,190),.22f)})
        {Vector2 drift=new(MathF.Sin(_time*.035f+layer.Item1.X)*18,MathF.Sin(_time*.025f+layer.Item1.Y)*7);DrawTextureRect(_cloud,new(layer.Item1+drift,layer.Item2),false,new Color(1,1,1,layer.Item3));}
        DrawString(GameUi.Font,new(Size.X-90,Size.Y-18),"v"+ProjectSettings.GetSetting("application/config/version","0.01").AsString(),HorizontalAlignment.Right,70,12,GameUi.Muted);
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
        DrawString(GameUi.DisplayFont,new(22,114),"Fronglet",HorizontalAlignment.Center,290,49,GameUi.Cream);
    }
}
public partial class MenuNavButton : RetroButton
{
    public string IconKind {get;set;}="new";public bool Light {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=new(0,66);TextureFilter=TextureFilterEnum.Linear;FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=CursorShape.PointingHand;Alignment=HorizontalAlignment.Left;
        foreach(var state in new[]{"normal","hover","pressed","disabled"}){var box=GameUi.Surface(state=="disabled"?"#24413620":Light?state=="hover"?"#f5dfaa":"#e8d09a":state=="hover"?"#355843":"#14382e00",10,8);box.ContentMarginLeft=71;AddThemeStyleboxOverride(state,box);}
        AddThemeColorOverride("font_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_hover_color",Light?GameUi.Ink:GameUi.Cream);AddThemeFontSizeOverride("font_size",22);AddThemeFontOverride("font",GameUi.Font);
    }
    public override void _Draw(){base._Draw();float size=IconKind is "settings" or "load"?38:27;DrawTextureRect(GameIcons.Get(IconKind),new(new Vector2(31-size/2,(Size.Y-size)/2),new(size,size)),false,Disabled?new Color(.6f,.7f,.6f,.55f):Light?new Color(.2f,.3f,.24f):Colors.White);if(IsHovered()&&!Light)DrawLine(new(1,16),new(1,Size.Y-16),GameUi.Gold,2);}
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
