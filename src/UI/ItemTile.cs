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
        base._Draw();Vector2 c=new(Size.X/2,Compact?24:31);float scale=Compact?1.4f:1.7f;
        void R(float x,float y,float w,float h,string color)=>DrawRect(new(c+new Vector2(x,y)*scale,new Vector2(w,h)*scale),new(color));
        void L(float x,float y,float xx,float yy,string color,float width=2)=>DrawLine(c+new Vector2(x,y)*scale,c+new Vector2(xx,yy)*scale,new(color),width*scale);
        switch(Kind)
        {
            case "apple":R(-6,-4,12,10,"#df9360");R(-4,-6,8,13,"#df9360");R(-4,-3,2,4,"#f4c791");R(0,-10,2,4,"#79633d");R(2,-9,5,2,"#7fab60");break;
            case "berries":R(-7,-3,6,6,"#c184a9");R(0,-5,6,6,"#a8648b");R(-2,2,6,6,"#b0719b");R(-3,-8,6,2,"#8ab774");break;
            case "mushroom":R(-8,-4,16,5,"#c47e57");R(-5,-7,10,5,"#c47e57");R(-3,1,6,8,"#e9d5a6");R(-5,-4,3,2,"#f2e6bd");R(2,-5,3,2,"#f2e6bd");break;
            case "bread":R(-8,-4,16,11,"#d9ae68");R(-5,-7,10,3,"#e8c984");R(-4,-3,2,6,"#f2dca1");R(2,-3,2,6,"#f2dca1");break;
            case "raw_fish":case "cooked_fish":R(-8,-3,15,7,Kind=="raw_fish"?"#86b7b3":"#c29b63");R(-4,-5,7,11,Kind=="raw_fish"?"#a8d0c0":"#e1bb7c");R(6,-5,5,11,Kind=="raw_fish"?"#5e979d":"#9d784e");R(-6,-1,2,2,"#304b46");break;
            case "stew":R(-8,-3,16,5,"#b88e5d");R(-8,2,16,3,"#e2ce9e");R(-6,5,12,3,"#9f996e");L(-3,-5,-5,-9,"#cdd4b5",1);L(3,-5,5,-10,"#cdd4b5",1);break;
            case "timber":case "wood":L(-8,6,7,-5,"#b38c52",7);L(-8,4,7,-7,"#d4ab65",2);R(-10,3,5,5,"#e3c386");break;
            case "stone":R(-8,-3,16,10,"#7e9b8e");R(-5,-7,10,15,"#91ad99");R(-4,-5,6,3,"#c5c9a1");break;
            case "axe":L(-6,9,5,-8,"#a98955",3);R(0,-9,10,7,"#9fc1b0");R(6,-8,5,9,"#658f83");break;
            case "weapon":case "knife":L(-6,9,0,2,"#bd9559",4);L(0,2,9,-10,"#accabb",5);L(-3,-1,3,5,"#d3b577",2);break;
            case "fishing_rod":L(-6,9,4,-11,"#d0b477",2);L(4,-11,10,7,"#98b7a7",1);L(10,7,7,10,"#d2d3a9",1);break;
            default:R(-7,-6,14,14,"#b9aa79");R(-4,-3,8,8,"#d3c28b");break;
        }
        DrawString(GameUi.Font,new(0,Size.Y-CompactToInt(20,23)),Quantity,HorizontalAlignment.Center,Size.X,Compact?12:14,GameUi.Gold);
        string label=Kind.Replace("fishing_rod","rod").Replace("cooked_fish","fish meal").Replace("raw_fish","fish").Replace('_',' ');DrawString(GameUi.Font,new(0,Size.Y-7),label,HorizontalAlignment.Center,Size.X,Compact?10:11,GameUi.Cream);
        if(Equipped)DrawRect(new(new Vector2(2,2),Size-new Vector2(4,4)),GameUi.Teal,false,2);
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
