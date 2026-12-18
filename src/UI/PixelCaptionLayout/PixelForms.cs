using Godot;
namespace Fronglet.UI;

/// <summary>Compact field-guide headings. The shared GameUi owns all actual styles and textures.</summary>
internal static class PixelForms
{
    // Semantic inks are for small, text-labelled states, not substitute panel colors.
    internal const string ProblemInk="#834333", MossInk="#26583f", UmberInk="#705024";
    internal static HBoxContainer Heading(string title,string icon)
    {
        var row=new HBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};
        row.AddThemeConstantOverride("separation",10);
        row.AddChild(new TextureRect{Texture=GameIcons.Ui(icon),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,TextureFilter=CanvasItem.TextureFilterEnum.Nearest,
            SizeFlagsVertical=Control.SizeFlags.ShrinkCenter,CustomMinimumSize=new(32,32),MouseFilter=Control.MouseFilterEnum.Ignore});
        var text=GameUi.Label(title,26);text.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;
        text.TextOverrunBehavior=TextServer.OverrunBehavior.TrimEllipsis;text.TooltipText=title;row.AddChild(text);
        return row;
    }
    internal static HBoxContainer Section(string title)
    {
        var row=new HBoxContainer{MouseFilter=Control.MouseFilterEnum.Ignore};row.AddThemeConstantOverride("separation",8);
        row.AddChild(new ColorRect{Color=new(SkyPalette.Focus),CustomMinimumSize=new(4,9),SizeFlagsVertical=Control.SizeFlags.ShrinkCenter,MouseFilter=Control.MouseFilterEnum.Ignore});
        row.AddChild(GameUi.Eyebrow(title));
        row.AddChild(new ColorRect{Color=new Color(SkyPalette.Outline),CustomMinimumSize=new(0,2),SizeFlagsVertical=Control.SizeFlags.ShrinkCenter,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,MouseFilter=Control.MouseFilterEnum.Ignore});
        return row;
    }
    internal static Label FieldLabel(string title,float width)
    {
        var l=GameUi.Label(title,14);l.CustomMinimumSize=new(width,30);l.VerticalAlignment=VerticalAlignment.Center;l.AutowrapMode=TextServer.AutowrapMode.WordSmart;return l;
    }
    // Existing command buttons retain their callbacks/keyboard behavior. A selected
    // filter/page gets the same notched underline as native tabs, even while focused.
    internal static Button Current(Button button,bool current)
    {
        if(!current)return button;
        button.AddThemeStyleboxOverride("normal",PixelSkin.Frame(SkyPalette.Honey,"selected"));
        button.AddThemeStyleboxOverride("hover",PixelSkin.Frame(SkyPalette.Paper,"selected"));
        button.AddThemeStyleboxOverride("pressed",PixelSkin.Frame(SkyPalette.Honey,"selected"));
        button.AddThemeStyleboxOverride("hover_pressed",PixelSkin.Frame(SkyPalette.Honey,"selected"));
        button.AccessibilityDescription="Current selection.";return button;
    }
    internal static void Identify(Control c,string label)
    {
        c.AccessibilityName=label;
        if(c is SpinBox spinner)spinner.GetLineEdit().AccessibilityName=label;
    }
    // A transcript row, not a chat card. A narrow pixel spine distinguishes species without relying on colour alone.
    internal static (HBoxContainer Row,VBoxContainer Lines) TranscriptRow(Color edge)
    {
        var row=new HBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};row.AddThemeConstantOverride("separation",8);
        row.AddChild(new ColorRect{Color=edge,CustomMinimumSize=new(3,0),MouseFilter=Control.MouseFilterEnum.Ignore});
        var lines=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};lines.AddThemeConstantOverride("separation",2);
        row.AddChild(lines);return (row,lines);
    }
}
