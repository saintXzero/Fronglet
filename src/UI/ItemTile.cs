using Godot;
namespace Fronglet.UI;

/// <summary>Native pixel tiles used by observer offerings and owned inventory.</summary>
public partial class ItemTile : Button
{
    public string Kind {get;set;}="apple";
    public string Quantity {get;set;}="1";
    public bool Equipped {get;set;}
    public bool Compact {get;set;}
    public bool ReadOnly {get;set;}
    private string Label => Kind.Replace('_',' ');
    public override void _Ready()
    {
        CustomMinimumSize=Compact?new(76,68):new(105,91);
        FocusMode=ReadOnly?FocusModeEnum.None:FocusModeEnum.All;
        MouseDefaultCursorShape=ReadOnly?CursorShape.Arrow:CursorShape.PointingHand;
        TextureFilter=TextureFilterEnum.Nearest;
        AddThemeStyleboxOverride("normal",GameUi.Box("#203C34",0));
        AddThemeStyleboxOverride("hover",GameUi.Box("#304F43",0));
        AddThemeStyleboxOverride("pressed",GameUi.Box("#12372F",0));
        AccessibilityName=Label; AccessibilityDescription=$"Quantity: {Quantity}"+(Equipped?" · equipped":"");
        if(string.IsNullOrEmpty(TooltipText))TooltipText=Label+(Equipped?" · equipped":"")+"\nQuantity: "+Quantity;
    }
    public override void _Draw()
    {
        base._Draw();
        int n=Compact?32:48;
        DrawTextureRect(GameIcons.Get(Kind),new(new Vector2(Mathf.Floor((Size.X-n)/2f),Compact?8:9),new(n,n)),false);
        // Keep counts (including infinity) and full item names readable separately from the picture.
        DrawString(GameUi.Font,new(2,Compact?15:19),Quantity,HorizontalAlignment.Right,Size.X-7,Compact?11:13,GameUi.Gold);
        DrawString(GameUi.Font,new(1,Size.Y-9),Label,HorizontalAlignment.Center,Size.X-2,Compact?11:13,GameUi.Cream);
        if(Equipped)DrawRect(new(8,Size.Y-4,Size.X-16,2),GameUi.Teal);
    }
}

public partial class FrongPortrait : Control
{
    public string Species {get;set;}="ground";
    public bool Hurt {get;set;}
    public override void _Ready(){CustomMinimumSize=new(64,64);MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw()
    {
        DrawRect(new(0,0,64,64),new Color("#162f2b"));Color fur=new(Species=="sun"?"#edcf67":"#b9966b"),shade=new(Species=="sun"?"#c49b46":"#8e704e");
        DrawRect(new(16,12,32,31),shade);DrawRect(new(12,16,40,21),fur);DrawRect(new(8,23,8,18),shade);DrawRect(new(48,23,8,18),shade);DrawRect(new(19,42,27,12),new Color("#6da79b"));
        foreach(int x in new[]{21,36}){DrawRect(new(x,20,8,15),new Color("#f6efcf"));DrawRect(new(x+3,25,4,8),new Color("#284239"));}DrawRect(new(29,36,7,2),new Color("#5b5940"));
        if(Hurt)DrawLine(new(16,16),new(21,23),new Color("#b36555"),3);
    }
}
