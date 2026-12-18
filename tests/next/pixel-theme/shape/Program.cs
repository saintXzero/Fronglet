using Fronglet.UI;
using T = Fronglet.UI.KiteMask.Token;

// Renderless contract proof: these are production stencil tokens and palette values, not screenshots.
int assertions=0;
void Need(bool value,string label){++assertions;if(!value)throw new Exception(label);}
double L(string hex)
{
    double C(int i){double n=Convert.ToInt32(hex.Substring(1+2*i,2),16)/255d;return n<=0.04045?n/12.92:Math.Pow((n+0.055)/1.055,2.4);}
    return 0.2126*C(0)+0.7152*C(1)+0.0722*C(2);
}
double Ratio(string a,string b){double la=L(a),lb=L(b);return (Math.Max(la,lb)+0.05)/(Math.Min(la,lb)+0.05);}
foreach(string bg in new[]{SkyPalette.Cloud,SkyPalette.Sky,SkyPalette.Paper,SkyPalette.Honey})
{
    Need(Ratio(SkyPalette.Ink,bg)>=4.5,"Primary ink on "+bg);
    Need(Ratio(SkyPalette.Secondary,bg)>=4.5,"Secondary ink on "+bg);
    Need(Ratio(SkyPalette.Focus,bg)>=3.0,"Focus on "+bg);
    Need(Ratio(SkyPalette.Outline,bg)>=3.0,"Outline on "+bg);
}
Need(Ratio(SkyPalette.DisabledInk,SkyPalette.DisabledFill)>=4.5,"Disabled text");
Need(Ratio(SkyPalette.Paper,SkyPalette.Outline)>=4.5&&Ratio(SkyPalette.Outline,SkyPalette.Frost)>=3.0,"Text selection and boundary");
int s=KiteMask.Size,h=KiteMask.Slice;
T P(int x,int y,string r="focus")=>KiteMask.At(x,y,r);
for(int x=0;x<s;x++)
    Need(P(x,h)==T.Clear&&P(h,x)==T.Clear,"Focus centre slice stays clear "+x);
foreach(bool right in new[]{false,true})foreach(bool bottom in new[]{false,true}){
    int X(int x)=>right?s-1-x:x;
    int Y(int y)=>bottom?s-1-y:y;
    for(int i=6;i<=11;i++)for(int n=3;n<=5;n++)
        Need(P(X(i),Y(n))==T.Focus&&P(X(n),Y(i))==T.Focus,"Three-cell physical focus arm");
    Need(P(X(0),Y(0),"plate")==T.Clear&&P(X(2),Y(2),"plate")==T.Outline,"Notched outline");
}
for(int i=0;i<3;i++)Need(P(h,i,"plate")==T.Outline,"Straight independent three-cell boundary");
Need(P(h,h,"plate")==T.Field&&P(h,h)==T.Clear,"Focus never replaces the field/label");
Need(P(h,s-6,"selected")==T.Focus&&P(h,s-6,"plate")==T.Field,"Selection underline independent of focus");
Need(P(h,3,"muted")==T.Field&&P(h,3,"plate")==T.Light,"Disabled loses bevel as well as color");
Console.WriteLine($"SKY_ROLE_SHAPE_OK {assertions} checks (renderless, no native pixel/FPS claim)");
