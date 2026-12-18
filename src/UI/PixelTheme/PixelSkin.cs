using Godot;
namespace Fronglet.UI;

/// <summary>Reusable nine-patches. Each 25 x 25 stamp is drawn once; outside corners stay transparent.</summary>
internal static class PixelSkin
{
    internal const string Pine=SkyPalette.Sky, Panel=SkyPalette.Cloud, Face=SkyPalette.Cloud, Edge=SkyPalette.Outline, Gold=SkyPalette.Honey, Cream=SkyPalette.Paper;
    private static readonly Dictionary<(string,string),(Texture2D Texture,int Slice)> Stamps=[];
    private static readonly Dictionary<(string,string,int,int),StyleBoxTexture> Frames=[];
    private static readonly Dictionary<string,Texture2D> Marks=[];
    private static Theme? _theme;

    internal static StyleBoxTexture Frame(string fill,string role,int horizontal=10,int vertical=7)
    {
        var key=(fill,role,horizontal,vertical);
        if(Frames.TryGetValue(key,out var ready))return ready;
        if(!Stamps.TryGetValue((fill,role),out var stamp))
        {
            stamp=(SkyBorders.Stamp(fill,role),SkyBorders.Slice);
            Stamps[(fill,role)]=stamp;
        }
        var style=new StyleBoxTexture{Texture=stamp.Texture,ContentMarginLeft=horizontal,ContentMarginRight=horizontal,ContentMarginTop=vertical,ContentMarginBottom=vertical};
        foreach(Side side in new[]{Side.Left,Side.Top,Side.Right,Side.Bottom})style.SetTextureMargin(side,stamp.Slice);
        Frames[key]=style;return style;
    }

    // Controls' semantic marks are intentionally separate from the item/action catalogue.
    internal static Texture2D Mark(string which)
    {
        if(Marks.TryGetValue(which,out var saved))return saved;
        string[] pixels=which switch {
            "checked" or "checkOff" or "checkedDisabled" or "offDisabled"=>[
                "..eeeeeeeeee..",".eiiiiiiiiiie.","eiffffffffffie","eifffffffcffie","eiffffffccffie","eifffffccfffie","eiffcfccffffie","eiffcccfffffie","eiffffcfffffie","eiffffffffffie",".eiiiiiiiiiie.","..eeeeeeeeee.."],
            "radio"=>["..eeeeee..",".eiffffie.","eiffffffie","eiffccffie","eiffccffie","eiffffffie",".eiffffie.","..eeeeee.."],
            "radioOff"=>["..eeeeee..",".eiffffie.","eiffffffie","eiffffffie","eiffffffie","eiffffffie",".eiffffie.","..eeeeee.."],
            "clear" or "close"=>["..........",".ee....ee.",".eee..eee.","..eeeeee..","...eeee...","...eeee...","..eeeeee..",".eee..eee.",".ee....ee.",".........."],
            "right"=>["ee....","eee...","ieee..",".ieee.","ieee..","eee...","ee...."],
            "down"=>["........","e......e","ie....ei",".ie..ei.","..ieei..","...ii..."],
            "up"=>["...ii...","..ieei..",".ie..ei.","ie....ei","e......e","........"],
            "spin"=>["...ee...","..eeee..",".eeeeee.","........","........",".eeeeee.","..eeee..","...ee..."],
            _=>["..eeeeee..",".eiiiiiie.","eiffffffie","eiffiiffie","eiffiiffie","eiffiiffie","eiffiiffie","eiffffffie",".eiiiiiie.","..eeeeee.."]};
        bool off=which is "checkOff" or "offDisabled",disabled=which is "checkedDisabled" or "offDisabled" or "grabDisabled";
        using var img=Image.CreateEmpty(pixels.Max(l=>l.Length),pixels.Length,false,Image.Format.Rgba8);img.Fill(Colors.Transparent);
        for(int y=0;y<pixels.Length;y++)for(int x=0;x<pixels[y].Length;x++){
            char c=pixels[y][x];if(c=='.')continue;
            bool arrow=which is "down" or "up" or "right" or "spin";
            string color=which=="clear"?"#ffffff":c switch {
                'e'=>disabled?SkyPalette.DisabledInk:arrow?SkyPalette.Ink:Edge,
                'i'=>disabled?SkyPalette.DisabledInk:arrow?SkyPalette.Ink:which=="grabHi"?SkyPalette.Focus:Edge,
                'c' when !off=>disabled?SkyPalette.DisabledInk:SkyPalette.Ink,
                _=>disabled?SkyPalette.DisabledFill:which=="grabHi"?SkyPalette.Honey:which.StartsWith("grab")?SkyPalette.Sky:SkyPalette.Frost};
            img.SetPixel(x,y,new(color));}
        return Marks[which]=ImageTexture.CreateFromImage(img);
    }
    private static StyleBoxFlat Strip(string fill,int x,int y)=>new(){BgColor=new(fill),AntiAliasing=false,ContentMarginLeft=x,ContentMarginRight=x,ContentMarginTop=y,ContentMarginBottom=y};
    internal static Theme Shared=>_theme??=Create();
    private static Theme Create()
    {
        var t=new Theme{DefaultFont=GameUi.Font,DefaultFontSize=16};
        foreach(string cls in new[]{"Label","Button","OptionButton","CheckButton","CheckBox","LineEdit","TextEdit","TabBar","TabContainer","PopupMenu","RichTextLabel","TooltipLabel","SpinBox","Tree","ItemList"}){
            void C(string key,string hex)=>t.SetColor(key,cls,new(hex));
            C("font_color",SkyPalette.Ink);C("font_hover_color",SkyPalette.Ink);C("font_focus_color",SkyPalette.Ink);C("font_pressed_color",SkyPalette.Ink);C("font_hover_pressed_color",SkyPalette.Ink);C("font_disabled_color",SkyPalette.DisabledInk);C("font_readonly_color",SkyPalette.Secondary);
            C("font_selected_color",SkyPalette.Ink);C("font_placeholder_color",SkyPalette.Secondary);C("font_separator_color",SkyPalette.Secondary);

        }
        foreach(string cls in new[]{"Button","OptionButton","MenuButton"})
        {
            t.SetStylebox("normal",cls,Frame(Face,"plate"));t.SetStylebox("hover",cls,Frame(SkyPalette.Sky,"active"));
            t.SetStylebox("pressed",cls,Frame(SkyPalette.Press,"well"));t.SetStylebox("hover_pressed",cls,Frame(SkyPalette.Press,"well"));
            t.SetStylebox("disabled",cls,Frame(SkyPalette.DisabledFill,"muted"));t.SetStylebox("focus",cls,Frame(Pine,"focus"));
        }
        foreach(string cls in new[]{"CheckBox","CheckButton"}){
            foreach(string k in new[]{"normal","hover","pressed","hover_pressed","disabled"})t.SetStylebox(k,cls,new StyleBoxEmpty{ContentMarginLeft=4,ContentMarginTop=6,ContentMarginRight=4,ContentMarginBottom=6});
            t.SetStylebox("focus",cls,Frame(Pine,"focus",4,6));t.SetConstant("h_separation",cls,8);
            foreach(var pair in new[]{("checked","checked"),("unchecked","checkOff"),("checked_disabled","checkedDisabled"),("unchecked_disabled","offDisabled"),("radio_checked","radio"),("radio_unchecked","radioOff")})
                t.SetIcon(pair.Item1,cls,Mark(pair.Item2));
        }
        foreach(string cls in new[]{"LineEdit","TextEdit"}){
            t.SetStylebox("normal",cls,Frame(SkyPalette.Frost,"well",9,7));t.SetStylebox("read_only",cls,Frame(SkyPalette.DisabledFill,"muted",9,7));t.SetStylebox("focus",cls,Frame(Pine,"focus",9,7));
            t.SetColor("caret_color",cls,new(SkyPalette.Focus));t.SetColor("selection_color",cls,new(SkyPalette.Outline));t.SetColor("font_selected_color",cls,new(SkyPalette.Paper));t.SetColor("background_color",cls,new(SkyPalette.Frost));
        }
        // LineEdit uses "uneditable"; TextEdit calls its corresponding role "readonly". Do not conflate them.
        t.SetColor("font_uneditable_color","LineEdit",new(SkyPalette.DisabledInk));
        t.SetIcon("clear","LineEdit",Mark("clear"));t.SetColor("clear_button_color","LineEdit",new(SkyPalette.Secondary));t.SetColor("clear_button_color_pressed","LineEdit",new(SkyPalette.Focus));
        foreach(string cls in new[]{"TabContainer","TabBar"}){
            t.SetStylebox("panel",cls,Frame(Panel,"plate",10,8));t.SetStylebox("tab_selected",cls,Frame(SkyPalette.Paper,"selected",9,7));t.SetStylebox("tab_unselected",cls,Frame(SkyPalette.Cloud,"plate",9,7));
            t.SetStylebox("tab_hovered",cls,Frame(SkyPalette.Sky,"active",9,7));t.SetStylebox("tab_disabled",cls,Frame(SkyPalette.DisabledFill,"muted",9,7));
            t.SetStylebox("tab_focus",cls,Frame(Pine,"focus"));t.SetColor("font_selected_color",cls,new(SkyPalette.Ink));t.SetColor("font_unselected_color",cls,new(SkyPalette.Secondary));t.SetColor("font_hovered_color",cls,new(SkyPalette.Ink));
        }
        t.SetStylebox("panel","PanelContainer",Frame(Panel,"plate"));t.SetStylebox("panel","Panel",Frame(Panel,"plate"));
        foreach(string cls in new[]{"Tree","ItemList"}){
            t.SetStylebox("panel",cls,Frame(SkyPalette.Frost,"well",6,6));
            t.SetStylebox("focus",cls,Frame(Pine,"focus",6,6));
            t.SetStylebox("hovered",cls,Frame(SkyPalette.Cloud,"active",4,3));
            t.SetStylebox("selected",cls,Frame(SkyPalette.Sky,"selected",4,3));
            t.SetStylebox("selected_focus",cls,Frame(SkyPalette.Sky,"selected",4,3));
            t.SetStylebox("hovered_selected",cls,Frame(SkyPalette.Sky,"selected",4,3));
            t.SetStylebox("hovered_selected_focus",cls,Frame(SkyPalette.Sky,"selected",4,3));
            t.SetColor("font_hovered_color",cls,new(SkyPalette.Ink));t.SetColor("font_hovered_selected_color",cls,new(SkyPalette.Ink));
            t.SetColor("guide_color",cls,new(SkyPalette.Outline));
        }
        t.SetStylebox("title_button_normal","Tree",Frame(Panel,"plate",5,4));t.SetStylebox("title_button_pressed","Tree",Frame(SkyPalette.Press,"well",5,4));
        t.SetStylebox("title_button_hover","Tree",Frame(SkyPalette.Sky,"active",5,4));t.SetColor("title_button_color","Tree",new(SkyPalette.Ink));
        t.SetIcon("close","Window",Mark("close"));t.SetIcon("close_pressed","Window",Mark("close"));
        t.SetIcon("arrow","Tree",Mark("down"));t.SetIcon("arrow_collapsed","Tree",Mark("right"));
        t.SetColor("relationship_line_color","Tree",new(SkyPalette.Outline));t.SetColor("children_hl_line_color","Tree",new(SkyPalette.Focus));
        t.SetStylebox("panel","AcceptDialog",Frame(Panel,"plate",12,10));
        t.SetStylebox("panel","PopupPanel",Frame(Panel,"plate",8,6));
        t.SetStylebox("embedded_border","Window",Frame(SkyPalette.Sky,"plate",6,5));
        t.SetStylebox("embedded_unfocused_border","Window",Frame(SkyPalette.DisabledFill,"muted",6,5));
        t.SetColor("title_color","Window",new(SkyPalette.Ink));t.SetColor("title_outline_modulate","Window",Colors.Transparent);
        t.SetColor("default_color","RichTextLabel",new(SkyPalette.Ink));
        t.SetStylebox("panel","PopupMenu",Frame(Panel,"plate"));t.SetStylebox("hover","PopupMenu",Frame(SkyPalette.Sky,"active",5,4));
        t.SetIcon("arrow","OptionButton",Mark("down"));t.SetConstant("arrow_margin","OptionButton",6);
        t.SetIcon("updown","SpinBox",Mark("spin"));t.SetIcon("up","SpinBox",Mark("up"));t.SetIcon("down","SpinBox",Mark("down"));
        t.SetStylebox("panel","TooltipPanel",Frame(SkyPalette.Paper,"plate",8,5));t.SetFontSize("font_size","TooltipLabel",15);
        t.SetStylebox("background","ProgressBar",Strip(SkyPalette.DisabledFill,0,3));t.SetStylebox("fill","ProgressBar",Strip(SkyPalette.Focus,0,3));
        t.SetStylebox("separator","HSeparator",Strip(Edge,0,1));t.SetStylebox("separator","VSeparator",Strip(Edge,1,0));
        foreach(string cls in new[]{"HSlider","VSlider"}){
            int x=cls=="HSlider"?0:2,y=cls=="HSlider"?2:0;t.SetStylebox("slider",cls,Strip(SkyPalette.Outline,x,y));t.SetStylebox("grabber_area",cls,Strip(SkyPalette.Focus,x,y));t.SetStylebox("grabber_area_highlight",cls,Strip(SkyPalette.Ink,x,y));
            t.SetIcon("grabber",cls,Mark("grab"));t.SetIcon("grabber_highlight",cls,Mark("grabHi"));t.SetIcon("grabber_disabled",cls,Mark("grabDisabled"));}
        foreach(string cls in new[]{"HScrollBar","VScrollBar"}){
            t.SetStylebox("scroll",cls,Strip(SkyPalette.Rim,4,4));t.SetStylebox("scroll_focus",cls,Strip(SkyPalette.Focus,4,4));
            t.SetStylebox("grabber",cls,Strip(SkyPalette.Outline,4,4));t.SetStylebox("grabber_highlight",cls,Strip(SkyPalette.Focus,4,4));t.SetStylebox("grabber_pressed",cls,Strip(SkyPalette.Ink,4,4));}

        t.SetConstant("h_separation","GridContainer",8);t.SetConstant("v_separation","GridContainer",8);return t;
    }
}
