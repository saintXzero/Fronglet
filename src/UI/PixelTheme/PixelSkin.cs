using Godot;
namespace Fronglet.UI;

/// <summary>Reusable nine-patches. Each 13 x 13 stamp is drawn once; outside corners stay transparent.</summary>
internal static class PixelSkin
{
    internal const string Pine="#12372f", Panel="#203c34", Face="#304f43", Edge="#4e6854", Gold="#d9bc77", Cream="#f2e6b9";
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
            using var image=Image.CreateEmpty(13,13,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
            Color field=new(fill), outer=new("#102720"), light=new(Edge), inset=new("#28493d");
            if(role=="accent"){light=new("#f2e6b9");outer=new("#6c5938");inset=new("#b39056");}
            if(role=="active"){light=new(Gold);inset=new("#668352");}
            if(role=="well"){light=new("#172e28");inset=new("#52705a");}
            if(role=="muted"){light=new("#536257");inset=new("#344a3d");}
            if(role=="focus"){outer=new("#302316");light=new("#ffdf86");inset=new("#ffdf86");}
            for(int y=0;y<13;y++)for(int x=0;x<13;x++)
            {
                int dx=Math.Min(x,12-x),dy=Math.Min(y,12-y),edge=Math.Min(dx,dy);
                if(dx+dy<3)continue;
                Color ink=edge==0||dx+dy==3?outer:
                    edge==1||dx+dy==4?((x<=1||y<=1)?light:inset):field;
                if(role=="focus"&&edge>=2&&dx+dy>4)continue;
                image.SetPixel(x,y,ink);
            }
            stamp=(ImageTexture.CreateFromImage(image),5);Stamps[(fill,role)]=stamp;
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
            "down"=>["........","e......e","ie....ei",".ie..ei.","..ieei..","...ii..."],
            "up"=>["...ii...","..ieei..",".ie..ei.","ie....ei","e......e","........"],
            "spin"=>["...ee...","..eeee..",".eeeeee.","........","........",".eeeeee.","..eeee..","...ee..."],
            _=>["..eeeeee..",".eiiiiiie.","eiffffffie","eiffiiffie","eiffiiffie","eiffiiffie","eiffiiffie","eiffffffie",".eiiiiiie.","..eeeeee.."]};
        bool off=which is "checkOff" or "offDisabled",disabled=which is "checkedDisabled" or "offDisabled" or "grabDisabled";
        using var img=Image.CreateEmpty(pixels.Max(l=>l.Length),pixels.Length,false,Image.Format.Rgba8);img.Fill(Colors.Transparent);
        for(int y=0;y<pixels.Length;y++)for(int x=0;x<pixels[y].Length;x++){
            char c=pixels[y][x];if(c=='.')continue;
            string color=c switch {'e'=>(which is "down" or "up" or "spin"?Cream:disabled?"#667669":Edge),'i'=>disabled?"#45574d":which=="grabHi"?"#fff0bd":Gold,'c' when !off=>disabled?"#a8b5a5":"#e6e9a1",_=>disabled?"#34423a":which.StartsWith("grab")?"#9c7d4b":"#294b3b"};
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
            C("font_color",Cream);C("font_hover_color","#fff8d8");C("font_focus_color",Cream);C("font_pressed_color","#fff3cd");C("font_hover_pressed_color","#fff3cd");C("font_disabled_color","#a4b2a1");C("font_readonly_color","#c0c6aa");
        }
        foreach(string cls in new[]{"Button","OptionButton","MenuButton"})
        {
            t.SetStylebox("normal",cls,Frame(Face,"plate"));t.SetStylebox("hover",cls,Frame("#41634e","active"));
            t.SetStylebox("pressed",cls,Frame("#203e32","well"));t.SetStylebox("hover_pressed",cls,Frame("#294c3c","active"));
            t.SetStylebox("disabled",cls,Frame("#2b3b34","muted"));t.SetStylebox("focus",cls,Frame(Pine,"focus"));
        }
        foreach(string cls in new[]{"CheckBox","CheckButton"}){
            foreach(string k in new[]{"normal","hover","pressed","hover_pressed","disabled"})t.SetStylebox(k,cls,new StyleBoxEmpty{ContentMarginLeft=4,ContentMarginTop=6,ContentMarginRight=4,ContentMarginBottom=6});
            t.SetStylebox("focus",cls,Frame(Pine,"focus",4,6));t.SetConstant("h_separation",cls,8);
            foreach(var pair in new[]{("checked","checked"),("unchecked","checkOff"),("checked_disabled","checkedDisabled"),("unchecked_disabled","offDisabled"),("radio_checked","radio"),("radio_unchecked","radioOff")})
                t.SetIcon(pair.Item1,cls,Mark(pair.Item2));
        }
        foreach(string cls in new[]{"LineEdit","TextEdit"}){
            t.SetStylebox("normal",cls,Frame("#162f28","well",9,7));t.SetStylebox("read_only",cls,Frame("#243a31","muted",9,7));t.SetStylebox("focus",cls,Frame(Pine,"focus",9,7));
            t.SetColor("caret_color",cls,new(Gold));t.SetColor("selection_color",cls,new("#566e49"));t.SetColor("background_color",cls,new("#162f28"));
        }
        foreach(string cls in new[]{"TabContainer","TabBar"}){
            t.SetStylebox("panel",cls,Frame(Panel,"plate",10,8));t.SetStylebox("tab_selected",cls,Frame("#405c47","active",9,7));t.SetStylebox("tab_unselected",cls,Frame("#264337","plate",9,7));
            t.SetStylebox("tab_hovered",cls,Frame("#385640","active",9,7));t.SetStylebox("tab_disabled",cls,Frame("#283d34","muted",9,7));
            t.SetStylebox("tab_focus",cls,Frame(Pine,"focus"));t.SetColor("font_selected_color",cls,new("#fff2bd"));t.SetColor("font_unselected_color",cls,new("#c5d0ae"));
        }
        t.SetStylebox("panel","PanelContainer",Frame(Panel,"plate"));t.SetStylebox("panel","Panel",Frame(Panel,"plate"));
        t.SetStylebox("panel","PopupMenu",Frame(Panel,"plate"));t.SetStylebox("hover","PopupMenu",Frame("#385640","active",5,4));
        t.SetIcon("arrow","OptionButton",Mark("down"));t.SetConstant("arrow_margin","OptionButton",6);
        t.SetIcon("updown","SpinBox",Mark("spin"));t.SetIcon("up","SpinBox",Mark("up"));t.SetIcon("down","SpinBox",Mark("down"));
        t.SetStylebox("panel","TooltipPanel",Frame("#172b25","active",8,5));t.SetFontSize("font_size","TooltipLabel",14);
        t.SetStylebox("background","ProgressBar",Strip("#162c23",0,3));t.SetStylebox("fill","ProgressBar",Strip("#88a95b",0,3));
        t.SetStylebox("separator","HSeparator",Strip(Edge,0,1));t.SetStylebox("separator","VSeparator",Strip(Edge,1,0));
        foreach(string cls in new[]{"HSlider","VSlider"}){
            int x=cls=="HSlider"?0:2,y=cls=="HSlider"?2:0;t.SetStylebox("slider",cls,Strip("#61775d",x,y));t.SetStylebox("grabber_area",cls,Strip(Gold,x,y));t.SetStylebox("grabber_area_highlight",cls,Strip("#f3dfa1",x,y));
            t.SetIcon("grabber",cls,Mark("grab"));t.SetIcon("grabber_highlight",cls,Mark("grabHi"));t.SetIcon("grabber_disabled",cls,Mark("grabDisabled"));}
        foreach(string cls in new[]{"HScrollBar","VScrollBar"}){
            t.SetStylebox("scroll",cls,Strip("#173329",4,4));t.SetStylebox("scroll_focus",cls,Strip("#687f5c",4,4));
            t.SetStylebox("grabber",cls,Frame("#799065","plate",4,4));t.SetStylebox("grabber_highlight",cls,Frame("#aaba78","active",4,4));t.SetStylebox("grabber_pressed",cls,Frame(Gold,"well",4,4));}
        t.SetConstant("h_separation","GridContainer",8);t.SetConstant("v_separation","GridContainer",8);return t;
    }
}
