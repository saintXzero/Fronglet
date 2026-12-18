using Godot;
namespace Fronglet.UI;

/// <summary>One RGBA atlas of original 16px masks. Public Get/Ui keys stay stable.</summary>
public static class GameIcons
{
    private static readonly Dictionary<string, AtlasTexture> Regions = new(StringComparer.Ordinal);
    private static ImageTexture? _atlas;
    private static Window? _treeRoot;
    public static Texture2D Ui(string kind) => Get(kind);

    // All callers construct/draw GUI on the main thread. Unknown keys share one
    // conspicuous fallback, so a typo or new save ID cannot grow the cache.
    public static Texture2D Get(string kind)
    {
        if (_atlas == null) Build();
        string key = FieldNoteGlyphs.Canonical(kind);
        return Regions.TryGetValue(key, out var sprite) ? sprite : Regions["missing"];
    }

    private static void Build()
    {
        const int size = FieldNoteGlyphs.Cell, cols = FieldNoteGlyphs.Columns;
        var ids = FieldNoteGlyphs.Ids;
        int width = cols * size, height = (ids.Length + cols - 1) / cols * size;
        var bytes = new byte[width * height * 4];
        var indices = Convert.FromBase64String(FieldNoteGlyphs.PaletteIndices);
        for (int i = 0; i < ids.Length; i++)
        {
            int ox = i % cols * size, oy = i / cols * size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                uint c = FieldNoteGlyphs.Rgba[indices[(i * size + y) * size + x]];
                int offset = ((oy + y) * width + ox + x) * 4;
                bytes[offset] = (byte)(c >> 24);
                bytes[offset+1] = (byte)(c >> 16);
                bytes[offset+2] = (byte)(c >> 8);
                bytes[offset+3] = (byte)c;
            }
        }
        using var img = Image.CreateFromData(width, height, false, Image.Format.Rgba8, bytes);
        _atlas = ImageTexture.CreateFromImage(img);
        for (int i = 0; i < ids.Length; i++)
            Regions.Add(ids[i], new AtlasTexture {
                Atlas = _atlas, Region = new Rect2(i % cols * size, i / cols * size, size, size), FilterClip = true
            });
        if (Engine.GetMainLoop() is SceneTree scene)
        {
            _treeRoot = scene.Root;
            _treeRoot.TreeExiting += Release;
        }
    }

    private static void Release()
    {
        if (_treeRoot != null && GodotObject.IsInstanceValid(_treeRoot))
            _treeRoot.TreeExiting -= Release;
        _treeRoot = null;
        foreach (var sprite in Regions.Values) sprite.Dispose();
        Regions.Clear();
        _atlas?.Dispose();
        _atlas = null;
    }
}

// A tile uses the shared stepped frame and native text children. A honey tint is
// never the only distinction between a checked item and keyboard focus.
internal static class FieldTilePaint
{
    internal static readonly Color Ink = new(SkyPalette.Ink), Secondary = new(SkyPalette.Secondary);
    internal static readonly Color DisabledInk = new(SkyPalette.DisabledInk), CheckPaper = new(SkyPalette.Paper);

    internal static void Frame(Button b, bool marked)
    {
        b.AddThemeStyleboxOverride("normal", PixelSkin.Frame(marked ? SkyPalette.Honey : SkyPalette.Cloud, "plate", 3, 3));
        b.AddThemeStyleboxOverride("hover", PixelSkin.Frame(marked ? SkyPalette.Honey : SkyPalette.Paper, "active", 3, 3));
        b.AddThemeStyleboxOverride("pressed", PixelSkin.Frame(SkyPalette.Sky, "well", 3, 3));
        b.AddThemeStyleboxOverride("hover_pressed", PixelSkin.Frame(SkyPalette.Sky, "well", 3, 3));
        b.AddThemeStyleboxOverride("disabled", PixelSkin.Frame(SkyPalette.DisabledFill, "muted", 3, 3));
        b.AddThemeStyleboxOverride("focus", PixelSkin.Frame(SkyPalette.Focus, "focus", 3, 3));
    }

    internal static Label Text(Button parent, string node, int size, Color ink,
        float top, float bottom, HorizontalAlignment align, bool wrap = false)
    {
        var line = GameUi.Label("", size, ink);
        line.Name = node; line.MouseFilter = Control.MouseFilterEnum.Ignore;
        line.HorizontalAlignment = align; line.VerticalAlignment = VerticalAlignment.Center;
        line.AnchorRight = 1; line.AnchorTop = top < 0 ? 1 : 0; line.AnchorBottom = bottom <= 0 ? 1 : 0;
        line.OffsetLeft = 5; line.OffsetRight = -5; line.OffsetTop = top; line.OffsetBottom = bottom;
        if (wrap) { line.AutowrapMode = TextServer.AutowrapMode.WordSmart; line.MaxLinesVisible = 2; }
        line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        parent.AddChild(line); return line;
    }

    // A solid pixel-cut seal with a light stepped tick survives grayscale; the
    // accessible name/description also carries the state, not this glyph alone.
    internal static void Check(CanvasItem owner)
    {
        owner.DrawRect(new(8, 6, 12, 16), Ink); owner.DrawRect(new(6, 8, 16, 12), Ink);
        owner.DrawRect(new(9, 13, 3, 3), CheckPaper); owner.DrawRect(new(12, 16, 3, 3), CheckPaper);
        owner.DrawRect(new(15, 13, 3, 3), CheckPaper); owner.DrawRect(new(17, 10, 3, 3), CheckPaper);
    }
}

public partial class ActionTile : Button
{
    private bool _selected;
    private Label? _caption, _detail;
    private bool? _wasDisabled;
    private string _glyph = "hand", _captionText = "", _detailText = "", _baseTip = "";
    public string Glyph { get => _glyph; set { _glyph = value; QueueRedraw(); } }
    public string Caption { get => _captionText; set { _captionText = value; if (_caption != null) Synchronize(); } }
    public string Detail { get => _detailText; set { _detailText = value; if (_caption != null) Synchronize(); } }
    public bool Selected { get => _selected; set { if (_selected != value) { _selected = value; if (_caption != null) Synchronize(); } } }

    public override void _Ready()
    {
        CustomMinimumSize = new(116, 106); FocusMode = FocusModeEnum.All;
        MouseDefaultCursorShape = CursorShape.PointingHand; TextureFilter = TextureFilterEnum.Nearest;
        _caption = FieldTilePaint.Text(this, "CaptionLabel", 17, FieldTilePaint.Ink, -51, -26, HorizontalAlignment.Center);
        _detail = FieldTilePaint.Text(this, "DetailLabel", 15, FieldTilePaint.Secondary, -26, -4, HorizontalAlignment.Center);
        _baseTip = TooltipText; Synchronize();
    }
    private void Synchronize()
    {
        FieldTilePaint.Frame(this, Selected);
        AccessibilityName = Caption; AccessibilityDescription = Detail + (Selected ? (Detail.Length != 0 ? " · selected" : "Selected") : "");
        TooltipText = _baseTip.Length == 0 ? Caption + (Detail.Length != 0 ? "\n" + Detail : "") : _baseTip;
        _caption!.Text = Caption; _detail!.Text = Detail; QueueRedraw();
    }
    public override void _Draw()
    {
        base._Draw();
        if (_caption != null && _wasDisabled != Disabled) {
            _wasDisabled = Disabled;
            _caption.AddThemeColorOverride("font_color", Disabled ? FieldTilePaint.DisabledInk : FieldTilePaint.Ink);
            _detail!.AddThemeColorOverride("font_color", Disabled ? FieldTilePaint.DisabledInk : FieldTilePaint.Secondary);
        }
        DrawTextureRect(GameIcons.Ui(Glyph), new(new Vector2(Mathf.Floor((Size.X - 48) / 2f), 5), new(48, 48)), false);
        if (Selected) FieldTilePaint.Check(this);
    }
}
