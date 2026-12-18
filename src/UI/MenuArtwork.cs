using Godot;
namespace Fronglet.UI;

// A still, authored postcard around the real low-resolution island viewport.
// All marks below are canvas primitives; no painting textures or idle _Process.
public partial class MenuBackdrop : Control
{
    public bool ReducedMotion {get;set;}
    public override void _Ready(){MouseFilter=MouseFilterEnum.Ignore;SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);}
    private static Color C(string value)=>new(value);

    public override void _Draw()
    {
        var ink=C(SkyPalette.Ink);var edge=C(SkyPalette.Outline);var secondary=C(SkyPalette.Secondary);
        DrawRect(new(Vector2.Zero,Size),C(SkyPalette.Sky));
        // A two-pixel stitch stops before the title, like a page in the field journal.
        DrawRect(new(42,172,332,3),C("#81B4D3"));DrawRect(new(42,172,46,3),edge);
        DrawRect(new(42,852,1348,3),C("#81B4D3"));DrawRect(new(42,852,58,3),edge);
        DrawString(GameUi.Font,new(43,881),"FRONGLET - LANDSCAPE UPDATE",HorizontalAlignment.Left,-1,15,secondary);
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
        var icon=Kind switch{"woodland"=>GameIcons.Ui("preset_woodland"),"small"=>GameIcons.Ui("preset_island"),_=>GameIcons.Ui("preset_meadow")};
        DrawTextureRect(icon,new(new Vector2(Mathf.Round((Size.X-64)/2),10),new Vector2(64,64)),false);
        DrawString(GameUi.Font,new(0,Size.Y-17),Caption,HorizontalAlignment.Center,Size.X,18,ink);
    }
}
public partial class SaveMarker : Control
{
    public int Seed {get;set;}
    public override void _Draw(){Color grass=new("#91af5e");DrawColoredPolygon([new Vector2(1,16),new(9,10),new(15,14),new(21,6),new(27,17)],grass);DrawRect(new(8,3,4,13),grass);DrawRect(new(18,0,4,15),new Color("#70994c"));}
}
