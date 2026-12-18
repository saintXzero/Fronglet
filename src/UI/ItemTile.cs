using Godot;
namespace Fronglet.UI;

/// <summary>Paper inventory tickets: a dedicated count row, picture and one/two-line name.</summary>
public partial class ItemTile : Button
{
    private bool _equipped;
    private Label? _count, _name;
    private bool? _wasDisabled;
    private string _kind = "apple", _quantity = "1";
    public string Kind { get => _kind; set { _kind = value; if (_name != null) Synchronize(); } }
    public string Quantity { get => _quantity; set { _quantity = value; if (_name != null) Synchronize(); } }
    public bool Equipped { get => _equipped; set { if (_equipped != value) { _equipped = value; if (_name != null) Synchronize(); } } }
    public bool Compact { get; set; }
    public bool ReadOnly { get; set; }
    private string FullName => Kind.Replace('_', ' ');
    private string _baseTip = "";

    public override void _Ready()
    {
        // Keep four compact columns, but give real labels two lines instead of
        // squeezing ten characters into the old 11px font. No truncated data
        // in the native tooltip / accessibility name, including for future IDs.
        FocusMode = ReadOnly ? FocusModeEnum.None : FocusModeEnum.All;
        MouseDefaultCursorShape = ReadOnly ? CursorShape.Arrow : CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Nearest;
        _count = FieldTilePaint.Text(this, "QuantityLabel", 16, FieldTilePaint.Secondary, 4, 28, HorizontalAlignment.Right);
        _name = FieldTilePaint.Text(this, "ItemNameLabel", 16, FieldTilePaint.Ink, -54, -4, HorizontalAlignment.Center, true);
        _baseTip = TooltipText; Synchronize();
    }
    private void Synchronize()
    {
        const int labelSize = 16;
        float wordWidth = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => GameUi.Font.GetStringSize(w, fontSize: labelSize).X).DefaultIfEmpty(0).Max();
        float nominalWidth = Compact ? 76 : 105;
        CustomMinimumSize = new(Mathf.Max(nominalWidth, Mathf.Min(92, Mathf.Ceil(wordWidth) + 10)), Compact ? 116 : 132);
        FieldTilePaint.Frame(this, Equipped); _count!.Text = Quantity; _name!.Text = FullName;
        AccessibilityName = FullName;
        AccessibilityDescription = "Quantity: " + Quantity + (Equipped ? " · equipped" : "");
        TooltipText = (_baseTip.Length == 0 ? FullName : _baseTip) + "\n" + AccessibilityDescription;
        QueueRedraw();
    }
    public override void _Draw()
    {
        base._Draw();
        if (_name != null && _wasDisabled != Disabled) {
            _wasDisabled = Disabled;
            _name.AddThemeColorOverride("font_color", Disabled ? FieldTilePaint.DisabledInk : FieldTilePaint.Ink);
            _count!.AddThemeColorOverride("font_color", Disabled ? FieldTilePaint.DisabledInk : FieldTilePaint.Secondary);
        }
        int n = Compact ? 32 : 48;
        DrawTextureRect(GameIcons.Get(Kind), new(new Vector2(Mathf.Floor((Size.X - n) / 2f), 29), new(n, n)), false);
        if (Equipped) FieldTilePaint.Check(this);
    }
}

public partial class FrongPortrait : Control
{
    public string Species {get;set;}="ground";
    public bool Hurt {get;set;}
    public override void _Ready(){CustomMinimumSize=new(64,64);MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        DrawRect(new(0,0,64,64),new Color(SkyPalette.Paper));Color fur=new(Species=="sun"?"#edcf67":"#b9966b"),shade=new(Species=="sun"?"#c49b46":"#8e704e");
        DrawRect(new(16,12,32,31),shade);DrawRect(new(12,16,40,21),fur);DrawRect(new(8,23,8,18),shade);DrawRect(new(48,23,8,18),shade);DrawRect(new(19,42,27,12),new Color(SkyPalette.Outline));
        foreach(int x in new[]{21,36}){DrawRect(new(x,20,8,15),new Color("#f6efcf"));DrawRect(new(x+3,25,4,8),new Color("#284239"));}DrawRect(new(29,36,7,2),new Color("#5b5940"));
        if(Hurt)DrawLine(new(16,16),new(21,23),new Color("#b36555"),3);
    }
}
