using Fronglet.Landscape;
using System.Numerics;

int checks=0;
void Need(bool condition, string label){if(!condition)throw new Exception(label);checks++;}
var dawn=LandscapeSun.At(.25,0); var noon=LandscapeSun.At(.50,0); var dusk=LandscapeSun.At(.75,0); var night=LandscapeSun.At(0,0);
Need(dawn.Towards.X>.9 && dusk.Towards.X<-.9,"east rise and west set");
Need(noon.Towards.Y>.80 && noon.Towards.Z>.5 && night.Towards.Y<0,"high southern noon and night below horizon");
Need(dawn.DirectEnergy>0&&noon.DirectEnergy>dawn.DirectEnergy&&night.DirectEnergy==0,"energy tracks sun; no sun under ground");
Need(dawn.Warmth>noon.Warmth && night.AmbientEnergy>0 && noon.AmbientEnergy>night.AmbientEnergy,"low sun warm, night visible through ambient only");
Need(LandscapeSun.GroundShadow(dawn).X<-.8 && LandscapeSun.GroundShadow(dusk).X>.8,"opposing east/west shadows");
Need((noon.Towards.X*LandscapeSun.GroundShadow(noon).X+noon.Towards.Z*LandscapeSun.GroundShadow(noon).Y)<0,"casts opposite observed sun");
Need(LandscapeSun.GroundShadow(dawn).Length()>LandscapeSun.GroundShadow(noon).Length(),"long morning shadow vs noon");
Need(Vector3.Distance(LandscapeSun.At(.9999999,0).Towards,LandscapeSun.At(.0000001,0).Towards)<.000003,"midnight vector continuous");
var dark=LandscapeSun.At(.50,1);Need(noon.DirectEnergy>5*dark.DirectEnergy&&dark.AmbientEnergy>noon.AmbientEnergy&&dark.Towards==noon.Towards,"overcast redistributes direct/fill, not solar position");
Need(LandscapeSun.At(.5,-3)==noon && LandscapeSun.At(.5,2)==dark && LandscapeSun.At(.5,float.NaN)==noon,"weather bounds and bad-input guard");
Need(LandscapeSun.At(double.NaN,0)==noon && LandscapeSun.At(double.PositiveInfinity,0)==noon,"invalid phase safe");
Need(LandscapeSun.At(.5,0)==LandscapeSun.At(-3.5,0),"negative phase wraps");
for(int i=0;i<1440;i++){
    double phase=i/1440d;var s=LandscapeSun.At(phase,.42f);var next=LandscapeSun.At((i+1)/1440d,.42f);
    Need(Math.Abs(s.Towards.Length()-1)<.000002 && float.IsFinite(s.DirectEnergy)&&s.DirectEnergy>=0&&s.DirectEnergy<=1.18f&&s.Cover==.42f,"bounded unit sample");
    Need(Vector3.Distance(s.Towards,next.Towards)<.0045 && Math.Abs(s.DirectEnergy-next.DirectEnergy)<.06,"no sunrise/sunset seam at one visible minute");
    Need(s.Towards.Y>0||s.DirectEnergy==0,"no falsely lit night");
    Need(LandscapeSun.GroundShadow(s).Length()<=3.031f,"grazing shadow capped");
    var loop=LandscapeSun.At(phase+319,.42f);
    Need(Vector3.Distance(s.Towards,loop.Towards)<.000002 && Math.Abs(s.DirectEnergy-loop.DirectEnergy)<.000002,"wrapped replay");
}
Console.WriteLine($"LANDSCAPE_SUN_MATH_OK checks={checks} morning={dawn.Towards} noon={noon.Towards} dusk={dusk.Towards} clearNoon={noon.DirectEnergy:F4} overcastNoon={dark.DirectEnergy:F4}");
