using Godot;
namespace Fronglet.UI;

/// <summary>Original illustrated atlas plus small original SVG glyphs for actions. No font-icon dependency.</summary>
public static class GameIcons
{
    private static Texture2D? _atlas;
    private static readonly Dictionary<string,Texture2D> Cache=[];
    private static readonly string[] AtlasOrder=["apple","berries","mushroom","bread","raw_fish","cooked_fish","stew","timber","stone","axe","knife","fishing_rod","house","workshop","restaurant","inventory","time","tools","eye","settings","save","load","conversation","world"];
    // Interface actions use one line weight; inventory keeps the illustrated item atlas.
    public static Texture2D Ui(string kind)=>Get(kind switch{"settings"=>"ui-settings","save"=>"ui-save","load"=>"ui-load","world"=>"ui-world","time"=>"ui-time","tools"=>"ui-tools","inventory"=>"ui-inventory","buildings" or "house"=>"ui-house","lab"=>"ui-lab",_=>kind});
    public static Texture2D Get(string kind)
    {
        kind=kind switch{"buildings"=>"house","food"=>"apple","resources"=>"timber","weapon"=>"knife","models"=>"cube","new"=>"play","continue"=>"enter",_=>kind};
        if(Cache.TryGetValue(kind,out var cached))return cached;
        int index=Array.IndexOf(AtlasOrder,kind);
        if(index>=0&&Godot.FileAccess.FileExists("res://assets/item-gui-atlas.png"))
        {
            if(_atlas==null){using var bitmap=Image.LoadFromFile("res://assets/item-gui-atlas.png");_atlas=ImageTexture.CreateFromImage(bitmap);}
            return Cache[kind]=new AtlasTexture{Atlas=_atlas,Region=new Rect2(index%6*256,index/6*256,256,256),FilterClip=true};
        }
        string paths=kind switch
        {
            "ui-settings"=>"<path d='m10 2 4 0 1 4 3 2 4-1 2 4-3 3v3l-4 1-2 4h-4l-1-4-3-2-4 1-2-4 3-3V7l4-1Z'/><circle cx='12' cy='12' r='3'/>",
            "ui-save"=>"<path d='M4 3h13l4 4v14H3V3Zm3 0v7h10V3M7 21v-7h10v7'/>",
            "ui-load"=>"<path d='M2 7V4h7l3 3h10v13H2Zm0 4h20'/>",
            "ui-world"=>"<path d='m2 5 7-3 6 3 7-3v17l-7 3-6-3-7 3Zm7-3v17m6-14v17'/>",
            "ui-time"=>"<path d='M5 2h14M5 22h14M7 2v5l5 5-5 5v5M17 2v5l-5 5 5 5v5'/>",
            "ui-tools"=>"<path d='m4 3 17 17-2 2L2 5Zm9 1 5-2 4 4-2 5-5 2-4-4Z'/>",
            "ui-inventory"=>"<rect x='4' y='6' width='16' height='16' rx='4'/><path d='M9 6V3h6v3M5 13h14M8 16v3m8-3v3'/>",
            "ui-house"=>"<path d='m2 11 10-9 10 9M5 9v13h14V9M9 22v-8h6v8'/>",
            "ui-lab"=>"<path d='M8 2h8M10 2v7l-7 10a2 2 0 0 0 2 3h14a2 2 0 0 0 2-3L14 9V2M6 16h12'/><circle cx='11' cy='18' r='1'/>",
            "hand"=>"<path d='M8 12V5a1.5 1.5 0 0 1 3 0v6-7a1.5 1.5 0 0 1 3 0v7-5a1.5 1.5 0 0 1 3 0v6-3a1.5 1.5 0 0 1 3 0v6c0 4-2.5 7-6.5 7H12c-2 0-3-1-4-2.5l-4-5a1.5 1.5 0 0 1 2-2Z'/>",
            "play"=>"<path d='m8 4 13 8-13 8Z' fill='#e4cd98' stroke='none'/>",
            "pause"=>"<path d='M8 5v14M16 5v14' stroke-width='3.4'/>",
            "enter"=>"<path d='M10 4H5v16h5M10 12h12m-5-5 5 5-5 5'/>",
            "exit"=>"<path d='M12 2v10M6 5a9 9 0 1 0 12 0'/>",
            "cube"=>"<path d='m12 2 9 5v10l-9 5-9-5V7Zm0 10v10M3 7l9 5 9-5M7 4.8l9 5'/>",
            "menu"=>"<path d='M4 6h16M4 12h16M4 18h16'/>",
            "tree"=>"<path d='m12 2-7 8h3l-5 7h7v5h4v-5h7l-5-7h3Z'/>",
            "grid"=>"<rect x='3' y='3' width='7' height='7' rx='1'/><rect x='14' y='3' width='7' height='7' rx='1'/><rect x='3' y='14' width='7' height='7' rx='1'/><rect x='14' y='14' width='7' height='7' rx='1'/>",
            "focus"=>"<circle cx='12' cy='12' r='6'/><path d='M12 1v6m0 10v6M1 12h6m10 0h6'/>",
            "east"=>"<path d='M3 5h8v14H3Zm11 7h9m-5-5 5 5-5 5'/>",
            "south"=>"<path d='M5 3h14v8H5Zm7 11v9m-5-5 5 5 5-5'/>",
            "translate"=>"<path d='M2 5h12M8 2v3m-3 0c0 6 3 10 8 12M12 5c0 5-4 9-9 12m10 4 4.5-12L22 21m-7-4h5'/>",
            "heart"=>"<path d='M12 21S2 15 2 8a5 5 0 0 1 10-1A5 5 0 0 1 22 8c0 7-10 13-10 13Z'/>",
            "moon"=>"<path d='M20 15A9 9 0 0 1 9 3a9 9 0 1 0 11 12Z'/>",
            "people"=>"<circle cx='8' cy='7' r='3'/><path d='M2 21v-3a6 6 0 0 1 12 0v3M17 4a3 3 0 0 1 0 6m0 5a5 5 0 0 1 5 5'/>",
            "mind"=>"<path d='M9 3a3 3 0 0 0-3 3 4 4 0 0 0-2 7 4 4 0 0 0 3 7 3 3 0 0 0 5 1V4a3 3 0 0 0-3-1Zm6 0a3 3 0 0 1 3 3 4 4 0 0 1 2 7 4 4 0 0 1-3 7 3 3 0 0 1-5 1M7 8l5 3m5 3-5 3'/>",
            "clean"=>"<path d='M12 2S4 11 4 16a8 8 0 0 0 16 0c0-5-8-14-8-14ZM8 15a4 4 0 0 0 4 5'/>",
            "ball"=>"<circle cx='12' cy='12' r='10'/><path d='M3 8c6 1 9 6 10 13M9 3c1 6 6 9 12 10M4 19 19 4'/>",
            "flame"=>"<path d='M13 2c1 6-6 6-5 12 1-2 3-3 5-4-1 4 5 4 4 8-1 4-10 5-13-1C1 10 9 7 13 2Zm3 4c4 4 8 9 4 14'/>",
            "egg"=>"<path d='M20 15c0 5-3.5 8-8 8s-8-3-8-8S8 1 12 1s8 9 8 14Z'/><path d='m9 8 3 3-2 3 4 2'/>",
            "back"=>"<path d='m10 4-8 8 8 8M3 12h19'/>",
            "close"=>"<path d='m5 5 14 14M5 19 19 5'/>",
            "chevron"=>"<path d='m9 5 7 7-7 7'/>",
            "graphics"=>"<rect x='2' y='3' width='20' height='14' rx='2'/><path d='M8 22h8m-4-5v5'/>",
            "audio"=>"<path d='M3 9h5l6-5v16l-6-5H3Zm15-3a9 9 0 0 1 0 12m-1-9a4 4 0 0 1 0 6'/>",
            "accessibility"=>"<circle cx='12' cy='3' r='2'/><path d='M3 8h18M12 5v9m-5 8 5-8 5 8'/>",
            _=>"<circle cx='12' cy='12' r='8'/><path d='M8 12h8m-4-4v8'/>"
        };
        using var image=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        var error=image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='72' height='72' viewBox='0 0 24 24'><g fill='none' stroke='#e4cd98' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'>{paths}</g></svg>");
        if(error!=Error.Ok)throw new InvalidDataException("Cannot rasterize game icon: "+kind);
        return Cache[kind]=ImageTexture.CreateFromImage(image);
    }
}

public partial class ActionTile : Button
{
    public string Glyph {get;set;}="hand";
    public string Caption {get;set;}="";
    public string Detail {get;set;}="";
    public bool Selected {get;set;}
    public override void _Ready(){CustomMinimumSize=new(116,100);FocusMode=FocusModeEnum.None;MouseDefaultCursorShape=CursorShape.PointingHand;TextureFilter=TextureFilterEnum.Linear;foreach(string state in new[]{"normal","hover","pressed"})AddThemeStyleboxOverride(state,GameUi.Surface(state=="normal"?"#1a3730":state=="hover"?"#2d5142":"#355b48",8,6));MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;}
    public override void _Draw(){base._Draw();float lift=IsHovered()?-2:0;DrawTextureRect(GameIcons.Ui(Glyph),new(new Vector2(Size.X/2-23,9+lift),new(46,46)),false);DrawString(GameUi.Font,new(5,Size.Y-24),Caption,HorizontalAlignment.Center,Size.X-10,14,GameUi.Cream);if(Detail.Length>0)DrawString(GameUi.Font,new(5,Size.Y-8),Detail,HorizontalAlignment.Center,Size.X-10,11,GameUi.Muted);if(Selected)DrawLine(new(12,Size.Y-2),new(Size.X-12,Size.Y-2),GameUi.Gold,3);}
}
