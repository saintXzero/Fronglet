using Godot;
namespace Fronglet.World;

public static class PixelArt
{
    public static Dictionary<string,Texture2D> Create()
    {
        var result=new Dictionary<string,Texture2D>();
        foreach(string species in new[]{"ground","sun"})for(int direction=0;direction<8;direction++)
        {
            for(int frame=0;frame<3;frame++)result[$"{species}:{direction}:{frame}"]=Frong(species,direction,frame);
            foreach(string state in new[]{"blink","happy","fear","sad","eat","talk","sleep","hurt","carry","fall","dead"})result[$"{species}:{direction}:{state}"]=Frong(species,direction,0,state);
        }
        result["rock"]=Pattern(["......hhhh........","....hhlllhhh......","...hllldlllldh....","..hllldddlllddh...",".hllddddlllddddh..","hllldddlllldddddh.","hlllddllllddddddh.","hlldddllldddddddh.",".hdddllldddddddh..","..hhhhhhhhhhhhh..."],new(){['h']=new("#4e625b"),['l']=new("#b3ba9a"),['d']=new("#7c8e7d")});
        result["bush"]=Pattern(["...hhhh...",".hhllllhh.","hllllllldh","hllhlllldh",".hddddddh.","..hhhhhh.."],new(){['h']=new("#3f713e"),['l']=new("#8bb45a"),['d']=new("#64934c")});
        result["food"]=Pattern(["...t....","...tll..",".rrrrr..","rrhrrrr.","rrhrrrr.","rrrrrrr.",".rrrrr.."],new(){['t']=new("#6a603a"),['l']=new("#5e873f"),['r']=new("#df8d55"),['h']=new("#f5bd71")});
        for(int variant=0;variant<4;variant++){result[$"tree:{variant}"]=Tree(variant);result[$"rock:{variant}"]=Rock(variant);result[$"bush:{variant}"]=Bush(variant);}
        result["tree"]=result["tree:0"];
        result["apple"]=result["food"];
        result["berries"]=Pattern(["..ll....",".rr.rr..","rrr.rrr.",".rr.rr..","...rr...","..rrrr..","...rr..."],new(){['l']=new("#5f963e"),['r']=new("#a45883")});
        result["mushroom"]=Pattern(["..rrrr..",".rhrhrr.","rrrrrrrr",".rrrrrr.","...tt...","...tt...","..tttt.."],new(){['r']=new("#ba7957"),['h']=new("#f4d7a0"),['t']=new("#ead49c")});
        result["fish"]=Pattern(["...ssss....",".ssllllss.s","sllhellllss",".ssllllss.s","...ssss...."],new(){['s']=new("#587b89"),['l']=new("#a4c2ba"),['h']=new("#e9e5c4"),['e']=new("#364c48")});
        result["raw_fish"]=result["fish"];
        result["cooked_fish"]=Pattern(["...ssss....",".ssllllss.s","sllhlllllss",".ssllllss.s","...ssss...."],new(){['s']=new("#855b3d"),['l']=new("#d9a964"),['h']=new("#f2cb89")});
        result["bread"]=Pattern(["..hhhh..",".hllllh.","hldlldlh","hldlldlh","hllllllh",".hhhhhh."],new(){['h']=new("#b17c41"),['l']=new("#e4bf78"),['d']=new("#f5d792")});
        result["stew"]=Pattern(["..tttt..",".tbbbbb.","tbbhbblt",".llllll.",".lssssl.","..llll.."],new(){['t']=new("#ecdcb2"),['b']=new("#ae8051"),['h']=new("#e6b463"),['l']=new("#dbcc9f"),['s']=new("#9e9977")});
        result["stone"]=result["rock"];
        result["timber"]=Pattern(["..wwwwww..",".hhllllhh.","hllwllwllh",".hllllllh.","..hhhhhh.."],new(){['w']=new("#9a7246"),['h']=new("#684f37"),['l']=new("#d5ad6b")});
        result["axe"]=Pattern(["...mmmm...","..mmllmm..","...mmw....",".....w....","....w.....","...w......","..ww......"],new(){['m']=new("#687d73"),['l']=new("#bac5a7"),['w']=new("#a8804c")});
        result["knife"]=Pattern([".......m..","......mm..",".....mm...","....mm....","...hw.....","..hh......",".hh......."],new(){['m']=new("#d5d8bd"),['h']=new("#705638"),['w']=new("#b89861")});
        result["weapon"]=result["knife"];
        result["fishing_rod"]=Pattern(["......ww..",".....wl...","....w.l...","...w..l...","..w...l...",".w....l...","ww....ll.."],new(){['w']=new("#b89b60"),['l']=new("#bfc9ad")});
        return result;
    }
    private static Texture2D Tree(int variant=0)
    {
        using var image=Image.CreateEmpty(48,64,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        Rect(image,21,32,7,28,"#3d4933");Rect(image,22,33,3,25,"#8e7444");Rect(image,23,34,1,21,"#b5985e");
        Rect(image,18,57,5,4,"#5e5737");Rect(image,26,57,6,3,"#5e5737");Rect(image,20,60,11,2,"#4d5135");
        Rect(image,17,36,5,5,"#75633d");Rect(image,15,31,4,6,"#75633d");Rect(image,27,34,5,4,"#4f4d33");
        (int X,int Y,int Rx,int Ry)[] lobes=variant switch
        {
            1=>[(23,15,12,13),(12,27,10,11),(33,27,11,11),(23,30,15,12)],
            2=>[(23,13,11,11),(12,23,10,12),(35,23,10,11),(18,33,13,10),(31,33,12,10)],
            3=>[(24,13,10,11),(13,24,11,12),(33,26,12,12),(22,32,16,10)],
            _=>[(22,15,12,13),(12,26,10,11),(34,24,11,12),(25,32,15,11)]
        };
        bool Leaf(int x,int y)=>lobes.Any(l=>MathF.Pow((x-l.X)/(float)l.Rx,2)+MathF.Pow((y-l.Y)/(float)l.Ry,2)<=1);
        string[][] palettes=[["#244a35","#315d39","#46783e","#5d9148","#7cac54","#a1c568"],["#2d5039","#3e6940","#578342","#749c49","#90b457","#b2cb75"],["#274c3c","#386746","#4a8051","#659957","#83ae64","#abc77b"],["#2b4a31","#3e6536","#57813d","#749849","#93b356","#b9cc79"]];
        Color[] shades=palettes[variant].Select(h=>new Color(h)).ToArray();
        for(int y=1;y<46;y++)for(int x=1;x<47;x++)
        {
            if(!Leaf(x,y))continue;
            if(!Leaf(x-1,y)||!Leaf(x+1,y)||!Leaf(x,y-1)||!Leaf(x,y+1)){image.SetPixel(x,y,shades[y<15?2:0]);continue;}
            float light=-100;
            foreach(var l in lobes)
            {
                float nx=(x-l.X)/(float)l.Rx,ny=(y-l.Y)/(float)l.Ry;
                if(nx*nx+ny*ny<=1)light=Math.Max(light,.48f-nx*.26f-ny*.32f-Math.Max(0,ny)*.22f);
            }
            uint hash=Fronglet.Simulation.PlotTerrain.Hash(73+variant,x/3,y/3);
            int shade=Math.Clamp(1+(int)(light*4)+(hash%7==0?1:hash%11==0?-1:0),1,5);
            image.SetPixel(x,y,shades[shade]);
        }
        for(int i=0;i<9;i++){int x=9+(i*17+variant*7)%30,y=12+(i*11+variant*5)%23;if(Leaf(x,y)&&Leaf(x+2,y+1))Rect(image,x,y,2,1,palettes[variant][(i%3==0)?4:2]);}
        // A few broad foreground leaf clusters break the lit canopy into readable volumes.
        foreach(var lobe in new[]{(X:13,Y:29,Rx:10,Ry:10),(X:32,Y:31,Rx:10,Ry:10),(X:23,Y:20,Rx:11,Ry:11)})
        for(int y=lobe.Y-lobe.Ry;y<=lobe.Y+lobe.Ry;y++)for(int x=lobe.X-lobe.Rx;x<=lobe.X+lobe.Rx;x++)
        {
            float nx=(x-lobe.X)/(float)lobe.Rx,ny=(y-lobe.Y)/(float)lobe.Ry;if(nx*nx+ny*ny>1||!Leaf(x,y))continue;
            uint fleck=Fronglet.Simulation.PlotTerrain.Hash(173+variant,x/3,y/3);float lighting=.47f-nx*.25f-ny*.3f;
            int shade=Math.Clamp(1+(int)(lighting*4)+(fleck%7==0?1:0),1,5);
            if(nx*nx+ny*ny>.88f&&ny>.2f)shade=1;image.SetPixel(x,y,shades[shade]);
        }
        return ImageTexture.CreateFromImage(image);
    }
    private static Texture2D Rock(int variant)
    {
        using var image=Image.CreateEmpty(23,17,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        for(int y=2;y<16;y++)for(int x=1;x<22;x++)
        {float nx=(x-11)/(9f-(variant%2)),ny=(y-10)/7f;if(nx*nx+ny*ny>1||y<4+Math.Abs(x-10)*.16f)continue;string c=y>12?"#485747":x<8&&y<9?"#c2c2a3":x>14?"#667763":"#8f9c81";Rect(image,x,y,1,1,c);}
        Rect(image,6+variant,5,7,1,"#d6d1ad");Rect(image,5+variant,6,2,2,"#b7b89b");Rect(image,10,11,5,1,"#6b7c65");
        if(variant%2==0){Rect(image,2,12,5,2,"#668651");Rect(image,4,11,3,1,"#85a15f");}
        return ImageTexture.CreateFromImage(image);
    }
    private static Texture2D Bush(int variant)
    {
        using var image=Image.CreateEmpty(21,15,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        for(int y=1;y<14;y++)for(int x=1;x<20;x++)if(MathF.Pow((x-10)/9f,2)+MathF.Pow((y-8)/6f,2)<1)
        {uint hash=Fronglet.Simulation.PlotTerrain.Hash(31+variant,x/2,y/2);Rect(image,x,y,1,1,y>11?"#355b37":hash%4==0?"#8cae58":x+y<15?"#789b4a":"#557d3f");}
        if(variant==1||variant==3)foreach(var p in new[]{new Vector2I(6,6),new(13,5),new(11,10)})Rect(image,p.X,p.Y,2,2,variant==1?"#b86a73":"#e8d390");
        return ImageTexture.CreateFromImage(image);
    }
    private static Texture2D Frong(string species,int direction,int frame,string state="idle")
    {
        using var image=Image.CreateEmpty(23,26,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        bool sun=species=="sun";string fur=sun?"#f4d15b":"#ba9162",shade=sun?"#c38c39":"#856043",light=sun?"#ffe894":"#e2bd82",rim=sun?"#8e7237":"#615239",shirt=sun?"#508e9b":"#618a71";
        bool mirror=direction is 3 or 4 or 5;int view=direction is 2?0:direction is 1 or 3?1:direction is 0 or 4?2:direction is 5 or 7?3:4;
        Rect(image,8,18,8,5,rim);Rect(image,8,17,8,5,shirt);Rect(image,9,17,5,1,sun?"#8bb9b6":"#9ab48b");
        Rect(image,5,5,13,12,rim);Rect(image,4,6,15,9,rim);Rect(image,5,5,12,10,fur);Rect(image,6,4,10,2,fur);Rect(image,7,4,7,1,light);Rect(image,6,6,2,4,light);Rect(image,7,15,9,2,shade);
        Rect(image,2,6,4,4,fur);Rect(image,1,7,3,3,fur);Rect(image,2,10,3,4,shade);Rect(image,2,7,2,2,light);
        Rect(image,18,6,4,4,fur);Rect(image,19,10,2,4,shade);Rect(image,19,7,2,2,sun?"#e8ad56":"#a87751");
        Rect(image,9,2,3,3,fur);Rect(image,12,3,3,2,light);if(!sun)Rect(image,9,3,2,1,light);
        bool shut=state is "sleep" or "blink" or "happy" or "dead",fear=state is "fear" or "fall";
        void Eye(int x,int y,int width=3)
        {
            if(shut){Rect(image,x,y+3,width,1,rim);if(state=="dead"){Rect(image,x,y+2,1,1,rim);Rect(image,x+width-1,y+4,1,1,rim);}return;}
            Rect(image,x,y,width,fear?6:5,"#fff7d8");Rect(image,x+(view==0?1:width-1),y+1,1,state=="sad"?2:3,"#314333");
            if(state=="sad")Rect(image,x,y-1,width,1,shade);
        }
        if(view<=1){int eye=view==0?7:9;Eye(eye,8);Eye(eye+5,8);Rect(image,eye+3,14,2,state is "talk" or "fear"?2:1,rim);if(state=="happy")Rect(image,eye+2,15,4,1,light);}
        if(view==2){Eye(16,8);Rect(image,20,13,1,1,rim);Rect(image,4,7,3,5,fur);}
        if(view==3){Eye(17,8,2);Rect(image,5,6,4,7,fur);Rect(image,6,6,1,4,light);}
        if(view==4){Rect(image,7,7,10,7,fur);Rect(image,8,5,7,2,light);Rect(image,10,13,5,2,shade);}
        int left=frame==1?1:0,right=frame==2?1:0;
        Rect(image,7,22-left,4,2,fur);Rect(image,13,22-right,4,2,fur);Rect(image,7,24-left,4,1,rim);Rect(image,13,24-right,4,1,rim);
        int armY=state is "carry" or "eat" or "fear" or "fall"?14:18;Rect(image,5,armY,3,3,fur);Rect(image,16,armY+(frame==1?1:0),3,3,fur);
        if(state=="eat"){Rect(image,9,15,5,3,"#c8734b");Rect(image,10,15,2,1,"#edb477");}
        if(state=="hurt"){Rect(image,15,17,2,3,"#a75548");Rect(image,16,20,1,2,"#c17057");}
        if(mirror)image.FlipX();return ImageTexture.CreateFromImage(image);
    }
    private static void Block(Image image,int x,int y,int w,int h,string light,string shade)
    {Rect(image,x+2,y,w-4,h,light);Rect(image,x,y+2,w,h-4,light);Rect(image,x+2,y+h-4,w-4,4,shade);Rect(image,x+w-5,y+3,4,h-6,shade);}
    private static void Rect(Image image,int x,int y,int width,int height,string hex)
    {for(int yy=y;yy<y+height;yy++)for(int xx=x;xx<x+width;xx++)if(xx>=0 && yy>=0 && xx<image.GetWidth() && yy<image.GetHeight())image.SetPixel(xx,yy,new Color(hex));}
    private static Texture2D Pattern(string[] pixels,Dictionary<char,Color> colors)
    {
        var image=Image.CreateEmpty(pixels.Max(s=>s.Length),pixels.Length,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        for(int y=0;y<pixels.Length;y++)for(int x=0;x<pixels[y].Length;x++)if(colors.TryGetValue(pixels[y][x],out var color))image.SetPixel(x,y,color);
        return ImageTexture.CreateFromImage(image);
    }
}
