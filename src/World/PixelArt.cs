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
        var tree=Image.CreateEmpty(40,48,false,Image.Format.Rgba8);tree.Fill(Colors.Transparent);
        Rect(tree,18,27,6,17,"#76623e");Rect(tree,18,29,2,15,"#a58a4f");Rect(tree,15,43,12,3,"#6a653c");
        Block(tree,11,3,19,12,"#9fc769","#77a34f");Block(tree,5,11,29,13,"#8bb859","#628e43");Block(tree,2,20,35,12,"#7dab50","#517e3d");Block(tree,7,29,26,8,"#72a04b","#48753a");
        Rect(tree,10,12,6,3,"#abd37b");Rect(tree,5,21,5,3,"#9bc568");Rect(tree,19,4,7,2,"#bedb8a");Rect(tree,20,15,5,3,"#9ac667");Rect(tree,15,26,7,2,"#92b760");
        result["tree"]=ImageTexture.CreateFromImage(tree);return result;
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
