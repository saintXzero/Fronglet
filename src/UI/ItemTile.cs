using Godot;
namespace Fronglet.UI;

/// <summary>Original tiny item illustrations shared by the observer palette and personal inventories.</summary>
public partial class ItemTile : Button
{
    public string Kind {get;set;}="apple";
    public string Quantity {get;set;}="1";
    public bool Equipped {get;set;}
    public bool Compact {get;set;}
    public bool ReadOnly {get;set;}
    public override void _Ready()
    {
        CustomMinimumSize=Compact?new(76,68):new(105,91);FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=ReadOnly?CursorShape.Arrow:CursorShape.PointingHand;
        AddThemeStyleboxOverride("normal",GameUi.Box("#1b352f",5));AddThemeStyleboxOverride("hover",GameUi.Box("#345948",5));AddThemeStyleboxOverride("pressed",GameUi.Box("#122d28",5));if(string.IsNullOrEmpty(TooltipText))TooltipText=Kind.Replace('_',' ')+(Equipped?" · equipped":"")+"\nQuantity: "+Quantity;
    }
    public override void _Draw()
    {
        base._Draw();TextureFilter=TextureFilterEnum.Linear;float iconSize=Compact?42:58;DrawTextureRect(GameIcons.Get(Kind),new(new Vector2((Size.X-iconSize)/2,Compact?2:4),new(iconSize,iconSize)),false);
        DrawString(GameUi.Font,new(Size.X-28,Compact?17:21),Quantity,HorizontalAlignment.Center,25,Compact?12:14,GameUi.Gold);
        string label=Kind.Replace("fishing_rod","rod").Replace("cooked_fish","fish meal").Replace("raw_fish","fish").Replace('_',' ');DrawString(GameUi.Font,new(0,Size.Y-8),label,HorizontalAlignment.Center,Size.X,Compact?11:13,GameUi.Cream);
        if(Equipped)DrawLine(new(12,Size.Y-2),new(Size.X-12,Size.Y-2),GameUi.Teal,3);
    }
    private int CompactToInt(int compact,int normal)=>Compact?compact:normal;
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
