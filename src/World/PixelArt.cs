using Godot;
namespace Fronglet.World;

public static class PixelArt
{
    public static Dictionary<string,Texture2D> Create()
    {
        var result=new Dictionary<string,Texture2D>();
        foreach(string species in new[]{"ground","sun"})for(int direction=0;direction<8;direction++)for(int frame=0;frame<3;frame++)result[$"{species}:{direction}:{frame}"]=Frong(species,direction,frame);
        result["rock"]=Pattern(["......hhhh........","....hhlllhhh......","...hllldlllldh....","..hllldddlllddh...",".hllddddlllddddh..","hllldddlllldddddh.","hlllddllllddddddh.","hlldddllldddddddh.",".hdddllldddddddh..","..hhhhhhhhhhhhh..."],new(){['h']=new("#4e625b"),['l']=new("#b3ba9a"),['d']=new("#7c8e7d")});
        result["bush"]=Pattern(["...hhhh...",".hhllllhh.","hllllllldh","hllhlllldh",".hddddddh.","..hhhhhh.."],new(){['h']=new("#3f713e"),['l']=new("#8bb45a"),['d']=new("#64934c")});
        result["food"]=Pattern(["...t....","...tll..",".rrrrr..","rrhrrrr.","rrhrrrr.","rrrrrrr.",".rrrrr.."],new(){['t']=new("#6a603a"),['l']=new("#5e873f"),['r']=new("#df8d55"),['h']=new("#f5bd71")});
        result["tree"]=Tree();
        result["apple"]=result["food"];
        result["berries"]=Pattern(["..ll....",".rr.rr..","rrr.rrr.",".rr.rr..","...rr...","..rrrr..","...rr..."],new(){['l']=new("#5f963e"),['r']=new("#a45883")});
        result["mushroom"]=Pattern(["..rrrr..",".rhrhrr.","rrrrrrrr",".rrrrrr.","...tt...","...tt...","..tttt.."],new(){['r']=new("#ba7957"),['h']=new("#f4d7a0"),['t']=new("#ead49c")});
        result["fish"]=Pattern(["...ssss....",".ssllllss.s","sllhellllss",".ssllllss.s","...ssss...."],new(){['s']=new("#587b89"),['l']=new("#a4c2ba"),['h']=new("#e9e5c4"),['e']=new("#364c48")});
        result["raw_fish"]=result["fish"];
        result["cooked_fish"]=Pattern(["...ssss....",".ssllllss.s","sllhlllllss",".ssllllss.s","...ssss...."],new(){['s']=new("#855b3d"),['l']=new("#d9a964"),['h']=new("#f2cb89")});
        result["bread"]=Pattern(["..hhhh..",".hllllh.","hldlldlh","hldlldlh","hllllllh",".hhhhhh."],new(){['h']=new("#b17c41"),['l']=new("#e4bf78"),['d']=new("#f5d792")});
        result["stew"]=Pattern(["..tttt..",".tbbbbb.","tbbhbblt",".llllll.",".lssssl.","..llll.."],new(){['t']=new("#ecdcb2"),['b']=new("#ae8051"),['h']=new("#e6b463"),['l']=new("#dbcc9f"),['s']=new("#9e9977")});
        return result;
    }
    private static Texture2D Tree()
    {
        var image=Image.CreateEmpty(44,57,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        Rect(image,20,30,6,24,"#625739");Rect(image,20,32,2,20,"#a48a50");
        Rect(image,17,51,12,3,"#625739");Rect(image,15,53,17,2,"#625739");
        Rect(image,17,34,5,4,"#786340");Rect(image,15,30,4,5,"#786340");Rect(image,25,32,5,4,"#625739");
        // Rounded, overlapping foliage volumes: original pixel clusters, shaded from above-left.
        (int X,int Y,int Rx,int Ry)[] lobes=[(22,14,10,12),(13,23,10,11),(31,25,10,11),(13,33,11,9),(29,34,12,10),(22,26,13,14)];
        bool Leaf(int x,int y)=>lobes.Any(l=>MathF.Pow((x-l.X)/(float)l.Rx,2)+MathF.Pow((y-l.Y)/(float)l.Ry,2)<=1);
        Color[] shades=[new("#315c34"),new("#41773b"),new("#568c43"),new("#6b9d4c"),new("#82b15a"),new("#9bc56d")];
        for(int y=1;y<46;y++)for(int x=1;x<43;x++)
        {
            if(!Leaf(x,y))continue;
            if(!Leaf(x-1,y)||!Leaf(x+1,y)||!Leaf(x,y-1)||!Leaf(x,y+1)){image.SetPixel(x,y,shades[0]);continue;}
            float light=-100;
            foreach(var l in lobes)
            {
                float nx=(x-l.X)/(float)l.Rx,ny=(y-l.Y)/(float)l.Ry;
                if(nx*nx+ny*ny<=1)light=Math.Max(light,.45f-nx*.24f-ny*.35f-Math.Max(0,ny)*.2f);
            }
            uint hash=Fronglet.Simulation.PlotTerrain.Hash(73,x/3,y/3);
            int shade=Math.Clamp(1+(int)(light*4)+(hash%9==0?1:0),1,5);
            image.SetPixel(x,y,shades[shade]);
        }
        return ImageTexture.CreateFromImage(image);
    }
    private static Texture2D Frong(string species,int direction,int frame)
    {
        var image=Image.CreateEmpty(17,19,false,Image.Format.Rgba8);image.Fill(Colors.Transparent);
        string fur=species=="sun"?"#f8d85f":"#b68c5c",shade=species=="sun"?"#cf9b40":"#876342",light=species=="sun"?"#ffec8c":"#d3ad78";
        bool mirror=direction is 3 or 4 or 5;int view=direction is 2?0:direction is 1 or 3?1:direction is 0 or 4?2:direction is 5 or 7?3:4;
        Rect(image,5,12,7,4,species=="sun"?"#4c9baa":"#658b86");Rect(image,6,12,4,1,species=="sun"?"#8ac5c5":"#8eaaa0");
        Rect(image,4,3,10,9,shade);Rect(image,4,2,9,8,fur);Rect(image,6,1,5,2,fur);Rect(image,5,2,6,1,light);
        Rect(image,1,3,4,4,fur);Rect(image,1,6,3,3,shade);Rect(image,2,4,2,2,species=="sun"?"#e7a458":"#997047");Rect(image,13,3,3,4,fur);Rect(image,14,6,2,3,shade);
        if(view<=1)
        {
            int eye=view==0?5:7;Rect(image,eye,5,2,4,"#fff9da");Rect(image,eye+4,5,2,4,"#fff9da");Rect(image,eye+1,6,1,2,"#35463b");Rect(image,eye+5,6,1,2,"#35463b");Rect(image,eye+2,10,2,1,shade);
        }
        if(view==2){Rect(image,12,5,3,4,"#fff9da");Rect(image,14,6,1,2,"#35463b");Rect(image,15,9,1,1,shade);}
        if(view==3){Rect(image,13,5,2,3,"#fff9da");Rect(image,14,6,1,1,"#35463b");Rect(image,3,3,3,5,fur);}
        if(view==4){Rect(image,5,8,7,3,fur);Rect(image,6,3,6,2,light);}
        int left=frame==1?1:0,right=frame==2?1:0;
        Rect(image,5,16-left,3,2,fur);Rect(image,10,16-right,3,2,fur);Rect(image,5,18-left,3,1,shade);Rect(image,10,18-right,3,1,shade);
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
