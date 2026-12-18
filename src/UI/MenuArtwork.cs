using Godot;
namespace Fronglet.UI;

// Deliberately static while the village actors move. No textures allocated and
// no continuous full-window redraw; the menu is a canvas surrounding a diorama.
public partial class MenuBackdrop : Control
{
    public bool ReducedMotion {get;set;}
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);}
    private static Color C(string value)=>new(value);
    public override void _Draw()
    {
        DrawRect(new(Vector2.Zero,Size),C("#173830"));
        var area=new Rect2(401,23,991,586);var pos=area.Position;var sz=area.Size;
        DrawRect(new(pos+new Vector2(0,5),sz),C("#102f29"));DrawRect(area,C("#6f896a"));
        Rect2 sky=new(pos+new Vector2(3,3),sz-new Vector2(6,6));
        DrawPolygon([sky.Position,new(sky.End.X,sky.Position.Y),sky.End,new(sky.Position.X,sky.End.Y)],[C("#395f54"),C("#567f6c"),C("#537e71"),C("#2a5a52")]);
        float x0=sky.Position.X,x1=sky.End.X;var end=sky.End;
        // Stepped mist ridges use a bounded fixed local seed and no game RNG.
        for(int k=0;k<2;k++){
            var pts=new System.Collections.Generic.List<Vector2>();float bottom=sky.Position.Y+172+k*42;
            for(float x=x0;x<x1;x+=8){float a=(x-x0)/sz.X;float y=bottom+Mathf.Round((Mathf.Sin(a*10+k*1.6f)*12+Mathf.Sin(a*19)*12)/4)*4;pts.Add(new(x,y));pts.Add(new(Math.Min(x+8,x1),y));}
            pts.Add(end);pts.Add(new(x0,end.Y));DrawColoredPolygon(pts.ToArray(),C(k==0?"#648572":"#537969"));}
        DrawRect(new(x0,283,sky.Size.X,sky.End.Y-283),C("#47746a"));
        var rand=new Random(774);for(int i=0;i<111;i++){int x=rand.Next((int)x0+5,(int)x1-36),y=rand.Next(290,(int)sky.End.Y-3);DrawRect(new(x,y,rand.Next(4,17)*2,2),C(i%4==0?"#628f7b":"#527e70"));}
        foreach(var p in new[]{new Vector2(466,93),new(1216,117),new(1060,85),new(524,159)}){DrawRect(new(p,new(39,3)),C("#85a18a"));DrawRect(new(p+new Vector2(18,-3),new(34,3)),C("#85a18a"));}
        // Framed title plate and quiet page folio.
        DrawRect(new(42,172,332,2),C("#668269"));DrawRect(new(40,850,1350,2),C("#486657"));
        DrawString(GameUi.Font,new(1230,877),"v"+ProjectSettings.GetSetting("application/config/version","0.01").AsString(),HorizontalAlignment.Right,159,15,GameUi.Muted);
    }
}

public partial class MenuWordmark : Control
{
    // Original 5x7 capitals. Wide cap line, hand-set spacing, stepped shadow.
    private static readonly string[] Glyphs=["11111100001000011110100001000010000","11110100011000111110101001001010001","01110100011000110001100011000101110","10001110011010110101100111000110001","01111100001000010111100011000101110","10000100001000010000100001000011111","11111100001000011110100001000011111","11111001000010000100001000010000100"];
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        DrawString(GameUi.Font,new(2,36),"T H E   C L E A R I N G",HorizontalAlignment.Left,-1,15,GameUi.Gold);
        const int px=7;for(int g=0;g<Glyphs.Length;g++)for(int j=0;j<35;j++)if(Glyphs[g][j]=='1'){float x=(g*6+j%5)*px,y=57+j/5*px;DrawRect(new(x+2,y+5,px,px),new Color("#183128"));}
        for(int g=0;g<Glyphs.Length;g++)for(int j=0;j<35;j++)if(Glyphs[g][j]=='1'){float x=(g*6+j%5)*px,y=57+j/5*px;DrawRect(new(x,y,px,px),new Color(j/5<5?"#f2e6b9":"#d9bc77"));}
        DrawString(GameUi.Font,new(2,137),"A small world of living things",HorizontalAlignment.Left,-1,16,GameUi.Muted);
    }
}
public partial class MenuNavButton : RetroButton
{
    public string IconKind {get;set;}="new";public bool Light {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=new(0,66);TextureFilter=TextureFilterEnum.Nearest;FocusMode=FocusModeEnum.All;AddThemeStyleboxOverride("focus",GameUi.FocusRing());MouseDefaultCursorShape=CursorShape.PointingHand;Alignment=HorizontalAlignment.Left;
        foreach(var state in new[]{"normal","hover","pressed","disabled"}){var box=GameUi.Surface(state=="disabled"?"#24413620":Light?state=="hover"?"#f5dfaa":"#e8d09a":state=="hover"?"#355843":"#14382e00",10,8);box.ContentMarginLeft=71;AddThemeStyleboxOverride(state,box);}
        AddThemeColorOverride("font_focus_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_pressed_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_hover_pressed_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_color",Light?GameUi.Ink:GameUi.Cream);AddThemeColorOverride("font_hover_color",Light?GameUi.Ink:GameUi.Cream);AddThemeFontSizeOverride("font_size",22);AddThemeFontOverride("font",GameUi.Font);
    }
    public override void _Draw(){base._Draw();float size=32;DrawTextureRect(GameIcons.Ui(IconKind),new(new Vector2(32-size/2,Mathf.Round((Size.Y-size)/2)),new(size,size)),false,Disabled?new Color(.6f,.7f,.6f,.55f):Colors.White);if(IsHovered()&&!Light)DrawLine(new(1,16),new(1,Size.Y-16),GameUi.Gold,2);}
}
public partial class WorldPresetButton : Button
{
    public string Caption {get;set;}="Meadow";public string Kind {get;set;}="meadow";
    public override void _Ready(){AccessibilityName=Caption;CustomMinimumSize=new(129,123);FocusMode=FocusModeEnum.All;AddThemeStyleboxOverride("focus",GameUi.FocusRing());MouseDefaultCursorShape=CursorShape.PointingHand;AddThemeStyleboxOverride("normal",GameUi.Box(Kind=="meadow"?"#dcc68f":"#244c36",8));AddThemeStyleboxOverride("hover",GameUi.Box("#54744c",8));}
    public override void _Draw()
    {
        base._Draw();Color ink=Kind=="meadow"&&!IsHovered()&&!ButtonPressed?GameUi.Ink:GameUi.Cream;
        var o=new Vector2(Mathf.Round((Size.X-64)/2),13);
        void Stamp(int x,int y,int w,int h,string tint)=>DrawRect(new(o+new Vector2(2*x,2*y),new Vector2(2*w,2*h)),new Color(tint));
        void Pine(int x,int y){Stamp(x+3,y+11,3,7,"#725d40");Stamp(x+2,y,4,4,"#9fbd70");Stamp(x,y+3,8,6,"#85a65e");Stamp(x-2,y+7,12,5,"#5d894f");Stamp(x-1,y+10,9,3,"#628a50");Stamp(x+1,y+6,3,2,"#a4bf6c");}
        if(Kind=="small"){
            Stamp(3,19,25,4,"#608e8a");Stamp(0,17,30,4,"#89b9a2");Stamp(5,15,20,5,"#ad8256");Stamp(7,12,16,6,"#9eb660");Stamp(3,15,23,2,"#a7c373");
            Stamp(11,10,9,4,"#5c8956");Stamp(14,7,5,5,"#85a95d");Stamp(16,6,2,2,"#b8c76f");Stamp(5,23,7,1,"#b8d2b2");Stamp(22,21,6,1,"#b8d2b2");
        }else if(Kind=="woodland"){
            Stamp(2,20,29,3,"#547446");Pine(3,6);Pine(19,5);Pine(11,0);
        }else{
            Stamp(2,21,27,3,"#8d9f51");Stamp(5,19,19,3,"#88a655");
            foreach(var q in new[]{(5,12),(15,6),(23,11)}){int x=q.Item1,y=q.Item2;Stamp(x+1,y+2,1,18-y,"#607947");Stamp(x-1,y+6,3,2,"#80a04e");Stamp(x,y+1,4,2,"#f2e6b9");Stamp(x+1,y,2,4,"#f4df9b");Stamp(x+1,y+1,2,2,"#c27e4b");}
        }
        DrawString(GameUi.Font,new(0,Size.Y-17),Caption,HorizontalAlignment.Center,Size.X,15,ink);
    }
}
public partial class SaveMarker : Control
{
    public int Seed {get;set;}
    public override void _Draw(){Color grass=new("#91af5e");DrawColoredPolygon([new Vector2(1,16),new(9,10),new(15,14),new(21,6),new(27,17)],grass);DrawRect(new(8,3,4,13),grass);DrawRect(new(18,0,4,15),new Color("#70994c"));}
}
