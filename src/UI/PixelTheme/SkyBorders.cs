using Godot;
namespace Fronglet.UI;

/// <summary>Build native nine-slices once; the pure KiteMask stencil also drives the portable geometry proof.</summary>
internal static class SkyBorders
{
    internal const int Slice=KiteMask.Slice;
    internal static Texture2D Stamp(string fill,string role)
    {
        using var img=Image.CreateEmpty(KiteMask.Size,KiteMask.Size,false,Image.Format.Rgba8);
        Color field=new(fill),edge=new(SkyPalette.Outline),light=new(SkyPalette.Frost),shade=new(SkyPalette.Rim),focus=new(SkyPalette.Focus);
        if(role=="accent"){light=new(SkyPalette.HoneyLight);shade=new(SkyPalette.HoneyShade);}
        if(role=="well"){light=new(SkyPalette.Rim);shade=new(SkyPalette.Frost);}
        if(role=="active"){light=new(SkyPalette.Paper);shade=new(SkyPalette.Rim);}
        for(int y=0;y<KiteMask.Size;y++)for(int x=0;x<KiteMask.Size;x++)
            img.SetPixel(x,y,KiteMask.At(x,y,role) switch {
                KiteMask.Token.Clear=>Colors.Transparent,KiteMask.Token.Outline=>edge,KiteMask.Token.Light=>light,
                KiteMask.Token.Shade=>shade,KiteMask.Token.Focus=>focus,_=>field});
        return ImageTexture.CreateFromImage(img);
    }
}
