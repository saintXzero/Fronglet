using Godot;
namespace Fronglet.UI;

// A still, authored postcard around the real low-resolution island viewport.
// All marks below are canvas primitives; no painting textures or idle _Process.
public partial class MenuBackdrop : Control
{
    public bool ReducedMotion {get;set;}
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);}
    private static Color C(string value)=>new(value);

    // Flat stepped rectangles leave real cut corners, rather than a smoothed outline.
    private void Sheet(Rect2 r, int step, Color ink)
    {
        DrawRect(new(r.Position + new Vector2(step,0),r.Size-new Vector2(step*2,0)),ink);
        DrawRect(new(r.Position + new Vector2(0,step),r.Size-new Vector2(0,step*2)),ink);
    }
    private void Cloud(int x,int y,int u,int length)
    {
        var top=C("#ECF8FE");var shade=C("#C6E9FB");
        DrawRect(new(x+3*u,y+2*u,length*u,3*u),top);
        DrawRect(new(x+7*u,y,u*6,u*4),top);
        DrawRect(new(x+13*u,y+u,u*5,u*4),top);
        DrawRect(new(x,y+5*u,(length+6)*u,u*2),top);
        DrawRect(new(x+3*u,y+7*u,length*u,u),shade);
    }
    public override void _Draw()
    {
        var ink=C(SkyPalette.Ink);var edge=C(SkyPalette.Outline);var secondary=C(SkyPalette.Secondary);
        DrawRect(new(Vector2.Zero,Size),C(SkyPalette.Sky));
        // A two-pixel stitch stops before the title, like a page in the field journal.
        DrawRect(new(42,172,332,3),C("#81B4D3"));DrawRect(new(42,172,46,3),edge);
        // Keep the accepted camera, native actors and screen bounds. Only the static plane behind them changes.
        Sheet(new(401,29,991,586),10,C("#80B0CB"));
        Sheet(new(401,23,991,586),10,edge);
        Sheet(new(404,26,985,580),8,C(SkyPalette.Paper));
        Sheet(new(409,31,975,570),5,C("#ACDFFA"));
        Cloud(490,88,3,14);Cloud(1226,71,3,20);Cloud(1002,84,2,15);
        // Separate distant land/water by value. Flats, not gradients: every seam is a real pixel edge.
        for(int bank=0;bank<2;bank++){
            var pts=new System.Collections.Generic.List<Vector2>();
            for(int x=409;x<1384;x+=12){float t=(x-409)/975f;
                float y=207+bank*38+6*Mathf.Round(Mathf.Sin(t*10+bank*1.6f)*2+Mathf.Sin(t*21)*1.3f);
                pts.Add(new(x,y));pts.Add(new(Math.Min(x+12,1384),y));}
            pts.Add(new(1384,291));pts.Add(new(409,291));
            DrawColoredPolygon(pts.ToArray(),C(bank==0?"#9DCDE1":"#8BBCCF"));
        }
        DrawRect(new(409,282,975,3),C("#D4EDFA"));
        DrawRect(new(409,285,975,309),C("#92CEEB"));
        DrawRect(new(414,594,965,7),C("#92CEEB"));
        var rand=new Random(774);
        for(int i=0;i<48;i++){int x=rand.Next(418,1331),y=rand.Next(292,590);
            DrawRect(new(x,y,rand.Next(3,13)*3,3),C(i%4==0?"#C9EDFA":"#A8DDF3"));}
        // Deliberately spare postal furniture. Keep it away from heads, bubbles, clouds and camera sight lines.
        Sheet(new(428,49,135,32),3,C(SkyPalette.Cloud));
        DrawRect(new(439,61,6,6),edge);
        DrawString(GameUi.Font,new(452,71),"PORCH  /  01",HorizontalAlignment.Left,-1,15,secondary);
        DrawRect(new(42,852,1348,3),C("#81B4D3"));DrawRect(new(42,852,58,3),edge);
        DrawString(GameUi.Font,new(43,881),"FRONGLET   /   FIELD JOURNAL",HorizontalAlignment.Left,-1,15,secondary);
        DrawString(GameUi.Font,new(1230,881),"v"+ProjectSettings.GetSetting("application/config/version","0.01").AsString(),HorizontalAlignment.Right,159,17,ink);
    }
}

public partial class MenuWordmark : Control
{
    // Original 5x7 capitals: a stepped dark-ink wordmark with a pale raised underprint.
    private static readonly string[] Glyphs=["11111100001000011110100001000010000","11110100011000111110101001001010001","01110100011000110001100011000101110","10001110011010110101100111000110001","01111100001000010111100011000101110","10000100001000010000100001000011111","11111100001000011110100001000011111","11111001000010000100001000010000100"];
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;TextureFilter=TextureFilterEnum.Nearest;}
    public override void _Draw()
    {
        // A folded field-note motif leads into the title; not a substituted icon or borrowed graphic.
        var edge=new Color(SkyPalette.Outline);var paper=new Color(SkyPalette.Paper);
        DrawRect(new(0,11,30,22),edge);DrawRect(new(3,14,24,16),paper);
        foreach(var p in new[]{new Vector2(3,14),new(7,18),new(11,22),new(15,22),new(19,18),new(23,14)})
            DrawRect(new(p,new(4,3)),edge);
        DrawString(GameUi.Font,new(42,30),"THE CLEARING",HorizontalAlignment.Left,-1,18,new Color(SkyPalette.Secondary));
        const int px=7;
        for(int layer=0;layer<2;layer++)for(int g=0;g<Glyphs.Length;g++)for(int j=0;j<35;j++)if(Glyphs[g][j]=='1'){
            float x=(g*6+j%5)*px,y=56+j/5*px;
            DrawRect(new(x+(layer==0?3:0),y+(layer==0?4:0),px,px),
                layer==0?new Color(SkyPalette.Cloud):new Color(SkyPalette.Ink));}
        DrawString(GameUi.Font,new(1,138),"A small world of living things",HorizontalAlignment.Left,-1,17,new Color(SkyPalette.Secondary));
    }
}

public partial class MenuNavButton : RetroButton
{
    public string IconKind {get;set;}="new";public bool Light {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=new(0,55);TextureFilter=TextureFilterEnum.Nearest;FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;Alignment=HorizontalAlignment.Left;
        void Skin(string state,string field,string role) => AddThemeStyleboxOverride(state,PixelSkin.Frame(field,role,66,8));
        Skin("normal",Light?SkyPalette.Honey:SkyPalette.Cloud,Light?"accent":"plate");
        Skin("hover",Light?SkyPalette.Honey:SkyPalette.Paper,"active");
        Skin("pressed",Light?SkyPalette.Honey:SkyPalette.Sky,"well");Skin("hover_pressed",Light?SkyPalette.Honey:SkyPalette.Sky,"well");
        Skin("disabled",SkyPalette.DisabledFill,"muted");Skin("focus",SkyPalette.Focus,"focus");
        foreach(var c in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_hover_pressed_color"})AddThemeColorOverride(c,new(SkyPalette.Ink));
        AddThemeColorOverride("font_disabled_color",new(SkyPalette.DisabledInk));AddThemeFontSizeOverride("font_size",22);AddThemeFontOverride("font",GameUi.Font);
    }
    public override void _Draw(){
        base._Draw();float size=32;
        DrawTextureRect(GameIcons.Ui(IconKind),new(new Vector2(34-size/2,Mathf.Round((Size.Y-size)/2)),new(size,size)),false,Disabled?new Color(.72f,.78f,.82f,1):Colors.White);
        // Selection isn't focus: only the primary action receives a trail of ink steps.
        if(Light){var c=new Color(SkyPalette.Ink);float x=Size.X-28,y=Mathf.Floor(Size.Y/2);
            DrawRect(new(x,y-6,3,3),c);DrawRect(new(x+3,y-3,3,3),c);DrawRect(new(x+6,y,3,3),c);
            DrawRect(new(x+3,y+3,3,3),c);DrawRect(new(x,y+6,3,3),c);}
    }
}
public partial class WorldPresetButton : Button
{
    public string Caption {get;set;}="Meadow";public string Kind {get;set;}="meadow";
    public override void _Ready()
    {
        AccessibilityName=Caption;CustomMinimumSize=new(123,118);FocusMode=FocusModeEnum.All;MouseDefaultCursorShape=CursorShape.PointingHand;TextureFilter=TextureFilterEnum.Nearest;
        AddThemeStyleboxOverride("normal",PixelSkin.Frame(SkyPalette.Cloud,"plate",8,8));
        AddThemeStyleboxOverride("hover",PixelSkin.Frame(SkyPalette.Paper,"active",8,8));
        AddThemeStyleboxOverride("pressed",PixelSkin.Frame(SkyPalette.Sky,"well",8,8));
        AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame(SkyPalette.Sky,"well",8,8));
        AddThemeStyleboxOverride("focus",PixelSkin.Frame(SkyPalette.Focus,"focus",8,8));
    }
    public override void _Draw()
    {
        base._Draw();Color ink=new(SkyPalette.Ink);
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
            foreach(var q in new[]{(5,12),(15,6),(23,11)}){int x=q.Item1,y=q.Item2;Stamp(x+1,y+2,1,18-y,"#607947");Stamp(x-1,y+6,3,2,"#80a04e");Stamp(x,y+1,4,2,"#A75A35");Stamp(x+1,y,2,4,"#9A5937");Stamp(x+1,y+1,2,2,"#F5C776");}
        }
        DrawString(GameUi.Font,new(0,Size.Y-17),Caption,HorizontalAlignment.Center,Size.X,18,ink);
    }
}
public partial class SaveMarker : Control
{
    public int Seed {get;set;}
    public override void _Draw(){Color grass=new("#91af5e");DrawColoredPolygon([new Vector2(1,16),new(9,10),new(15,14),new(21,6),new(27,17)],grass);DrawRect(new(8,3,4,13),grass);DrawRect(new(18,0,4,15),new Color("#70994c"));}
}
