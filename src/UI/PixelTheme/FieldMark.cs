using Godot;
namespace Fronglet.UI;

/// <summary>Original fern-and-sun printer's mark; drawn on integer cells without allocations in _Draw.</summary>
internal partial class FieldMark : Control
{
    private static readonly string[] Rows={
        "......gg........",".....goog...ll..",".....goog..lhl..","......gg..lhll..",
        ".........lhll...","...ll...lls.....","..lhll..ls..ll..","...lll.ls..lhhl.",
        ".....s.ls.lhhl..","......ssslll....",".......ss.......","....ss.s........",
        "...lhhss........","....llss........","......s.........","....eeeee......."};
    private static readonly Color Leaf=new("#88a95b"),Highlight=new("#bdcd7f"),Stem=new("#537750"),Sun=new("#d9bc77"),Glow=new("#f2e6b9"),Earth=new("#8c6646");
    public override void _Ready(){CustomMinimumSize=new(42,40);MouseFilter=MouseFilterEnum.Ignore;}
    public override void _Draw(){int ox=(int)(Size.X-32)/2,oy=(int)(Size.Y-32)/2;
        for(int y=0;y<Rows.Length;y++)for(int x=0;x<Rows[y].Length;x++){char c=Rows[y][x];if(c!='.')DrawRect(new(ox+x*2,oy+y*2,2,2),c switch{'l'=>Leaf,'h'=>Highlight,'s'=>Stem,'g'=>Sun,'o'=>Glow,_=>Earth});}}
}
