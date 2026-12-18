using System;

namespace Fronglet.UI;

/// <summary>Source-of-truth integer geometry used by native StyleBoxTexture, independent of any renderer.</summary>
internal static class KiteMask
{
    internal const int Slice=12, Size=2*Slice+1;
    internal enum Token { Clear, Field, Outline, Light, Shade, Focus }

    // A cut corner with distinct two-cell stairs. No corner smoothing or triangulation.
    private static bool Inside(int x,int y,int inset)
    {
        int dx=Math.Min(x,Size-1-x)-inset,dy=Math.Min(y,Size-1-y)-inset;
        return dx>=0 && dy>=0 && !(dx<2 && dy<4 || dx<4 && dy<2);
    }
    private static bool Bracket(int dx,int dy,int inset)
    {
        dx-=inset;dy-=inset;
        return dx>=0 && dy>=0 && (
             dy<3 && dx>=3 && dx<9 || dx<3 && dy>=3 && dy<9 || dx>=1 && dx<=3 && dy>=1 && dy<=3);
    }
    internal static Token At(int x,int y,string role)
    {
        int dx=Math.Min(x,Size-1-x),dy=Math.Min(y,Size-1-y);
        if(role=="focus")
        {
            // Centre texel, middle row and column stay clear. Four short brackets never stretch into a solid ring.
            if(dx==Slice || dy==Slice)return Token.Clear;
            if(Bracket(dx,dy,3))return Token.Focus;
            return Bracket(dx,dy,2)?Token.Light:Token.Clear;
        }
        if(!Inside(x,y,0))return Token.Clear;
        if(!Inside(x,y,3))return Token.Outline;
        if(role=="selected" && y>=Size-7 && y<Size-4 && dx>=7)return Token.Focus;
        if(!Inside(x,y,5) && role!="muted")
            return (x+y<Size-1 || x+y==Size-1 && y<x)?Token.Light:Token.Shade;
        return Token.Field;
    }
}
