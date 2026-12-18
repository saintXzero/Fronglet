using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;

public partial class PixelWorld
{
    private void DrawWaterAndSettlement()
    {
        var canvas=GetViewport().GetCanvasTransform();Vector2 size=GetViewportRect().Size;float time=(float)_ambienceTime;
        for(int i=0;!LandscapeWaterSurface.Requested&&i<_waterGlints.Count;i++)
        {
            var p=_waterGlints[i];var screen=canvas*p;if(screen.X<0||screen.Y<0||screen.X>size.X||screen.Y>size.Y)continue;
            float cycle=MathF.Sin(time*.8f+i*1.71f),alpha=.09f+Math.Max(0,cycle)*.3f;
            Vector2 drift=new(MathF.Sin(time*.5f+i)*2,MathF.Cos(time*.4f+i)*.4f);
            DrawLine(p+drift,p+drift+new Vector2(3+Math.Max(0,cycle)*5,0),new Color(.67f,.88f,.82f,alpha));
            if(i%7==0)DrawLine(p+drift+new Vector2(-2,2),p+drift+new Vector2(2,2),new Color(.54f,.79f,.78f,alpha*.6f));
        }
        // Footpaths are presentation only. Exact simulation plots and navigation remain unchanged.
        for(int i=1;i<World.Buildings.Count;i++)
        {
            var building=World.Buildings[i];var near=World.Buildings.Take(i).MinBy(b=>System.Numerics.Vector2.DistanceSquared(b.Center,building.Center));
            if(near==null||System.Numerics.Vector2.DistanceSquared(near.Center,building.Center)>280*280)continue;
            var a=building.Center;var b=near.Center;int steps=Math.Max(1,(int)System.Numerics.Vector2.Distance(a,b)/6);
            for(int step=0;step<steps;step++)
            {
                var ground=System.Numerics.Vector2.Lerp(a,b,step/(float)steps);var next=System.Numerics.Vector2.Lerp(a,b,(step+1)/(float)steps);
                if(!World.CanWalk(ground)||!World.CanWalk(next))continue;
                Vector2 p=ToScreen(new(ground.X,ground.Y)),q=ToScreen(new(next.X,next.Y));
                DrawLine(p+new Vector2(0,1),q+new Vector2(0,1),new Color("#6b7f49"),11);DrawLine(p,q,new Color("#a2a36a"),8);
                if(step%3==0)DrawLine(p+new Vector2(-1,-1),p+new Vector2(2,0),new Color("#b8b67f"));
            }
        }
    }
    private void DrawAtmosphere()
    {
        float time=(float)_ambienceTime;var canvas=GetViewport().GetCanvasTransform();Vector2 size=GetViewportRect().Size;
        // Original style stays untouched unless the experimental landscape view is requested.
        var wind = LandscapeWindEffectsEnabled ? Fronglet.Landscape.LandscapeWind.At(World.Settings.Seed,World.Time) : default;
        if(LandscapeWindEffectsEnabled) DrawLandscapeMotes(wind,canvas,size);
        else for(int i=0;i<28&&!ReducedMotion;i++)
        {
            uint hash=PlotTerrain.Hash(World.Settings.Seed,16+i*7,29+i*3);
            Vector2 ground=new(hash%(uint)World.MapWidth,(hash/101)%(uint)World.MapHeight);
            if(!World.CanWalk(new(ground.X,ground.Y)))continue;
            Vector2 p=ToScreen(ground)+new Vector2(MathF.Sin(time*.18f+i)*18,-12-(time*3+i*7)%32);
            Vector2 screen=canvas*p;if(screen.X<0||screen.Y<0||screen.X>size.X||screen.Y>size.Y)continue;
            float glow=Math.Max(0,MathF.Sin(time*.7f+i*5));Color color=World.IsNight?new(1,.91f,.5f,glow*.6f):new(.99f,.96f,.68f,glow*.35f);
            DrawRect(new(p,new(1,1)),color);if(World.IsNight)DrawCircle(p,3,new Color(color.R,color.G,color.B,color.A*.06f));
        }
        foreach(var building in World.Buildings.Where(b=>b.Kind=="restaurant"))
        {
            Vector2 stove=ToScreen(new(building.Position.X+9,building.Position.Y+4))-new Vector2(0,15);
            float flicker=LandscapeWindEffectsEnabled
                ? (ReducedMotion?.5f:.5f+.5f*(float)Math.Sin(World.Time*11+building.Id.GetHashCode()%17))
                : .5f+.5f*MathF.Sin(time*11+building.Id.GetHashCode()%17);
            DrawCircle(stove+new Vector2(1,-1),7+flicker*2,new Color(1,.66f,.25f,.07f));
            DrawRect(new(stove+new Vector2(-3,-1),new(6,2)),new Color("#655137"));
            DrawRect(new(stove+new Vector2(-2,-4-flicker*2),new(4,4+flicker*2)),new Color("#cf7a40"));
            DrawRect(new(stove+new Vector2(-1,-3),new(2,3)),new Color("#f3ce73"));
            Vector2 draft=Vector2.Zero;
            if(LandscapeWindEffectsEnabled && !ReducedMotion){
                var air=wind.SampleAt(building.Position.X,building.Position.Y);
                draft=ProjectLandscapeWind(air)*air.Motion01;
            }
            for(int i=0;i<3;i++)
            {
                float phase=LandscapeWindEffectsEnabled
                    ? (float)(((ReducedMotion?0.0:World.Time)*.16+i/3.0)%1)
                    : (time*.16f+i*.33f)%1;
                Vector2 smoke=stove+new Vector2(MathF.Sin(phase*5+i)*3,-7-phase*24);
                if(LandscapeWindEffectsEnabled)smoke+=draft*(phase*phase*30);
                DrawRect(new(smoke,new(3+phase*4,3+phase*4)),new Color(.78f,.79f,.68f,(1-phase)*.16f));
            }
        }
    }
    private void InteriorDetail(BuildingState b,Vector2 origin,Vector2[] floor)
    {
        Color beam=new("#766443"),cap=new("#b99d66");Vector2 rise=new(0,-22);
        foreach(int i in new[]{0,1,3})
        {DrawLine(floor[i],floor[i]+rise,beam,3);DrawLine(floor[i]+new Vector2(-1,0),floor[i]+rise+new Vector2(-1,0),cap);}
        for(int i=1;i<3;i++)
        {
            Vector2 p=floor[0].Lerp(floor[1],i/3f),q=floor[0].Lerp(floor[3],i/3f);
            DrawLine(p,p+rise,beam,2);DrawLine(q,q+rise,beam,2);
        }
        DrawLine(floor[0]+new Vector2(0,-2),floor[1]+new Vector2(0,-2),new Color("#8d7951"),2);
        DrawLine(floor[0]+new Vector2(0,-2),floor[3]+new Vector2(0,-2),new Color("#a88b59"),2);
        Vector2 left=floor[0].Lerp(floor[3],.52f),right=floor[0].Lerp(floor[3],.76f);
        DrawColoredPolygon([left+new Vector2(0,-7),right+new Vector2(0,-7),right+new Vector2(0,-18),left+new Vector2(0,-18)],new Color("#637f70"));
        DrawLine(left+new Vector2(0,-18),right+new Vector2(0,-18),new Color("#e0c99a"),2);DrawLine((left+right)*.5f+new Vector2(0,-7),(left+right)*.5f+new Vector2(0,-18),beam);
        if(b.Kind=="house")
        {
            Vector2 blanket=origin+new Vector2(17,11);DrawColoredPolygon(Footprint(blanket,19,12),new Color("#719990"));
            for(int i=0;i<3;i++)DrawLine(ToScreen(blanket+new Vector2(2+i*6,0)),ToScreen(blanket+new Vector2(2+i*6,12)),new Color("#a5bcb0"));
            Vector2 rug=origin+new Vector2(31,32);DrawColoredPolygon(Footprint(rug,19,15),new Color("#a86d52"));DrawClosed(Footprint(rug+new Vector2(2,2),15,11),new Color("#d3b47c"));
            Vector2 plant=ToScreen(origin+new Vector2(45,8));DrawRect(new(plant-new Vector2(3,7),new(6,7)),new Color("#b58451"));DrawRect(new(plant-new Vector2(5,11),new(10,5)),new Color("#66924b"));DrawRect(new(plant-new Vector2(1,15),new(4,7)),new Color("#8fb15a"));
        }
        if(b.Kind=="workshop")
        {
            for(int i=0;i<3;i++)Furniture(origin+new Vector2(40,36+i*4),12,3,3+i,new Color(i==2?"#b99b61":"#8d7548"));
            Vector2 rack=ToScreen(origin+new Vector2(42,13))-new Vector2(0,20);DrawLine(rack,rack+new Vector2(12,5),beam,2);
            for(int i=0;i<3;i++){Vector2 t=rack+new Vector2(i*4,3+i);DrawLine(t,t+new Vector2(-2,7),new Color("#c8b37d"));DrawRect(new(t+new Vector2(-2,0),new(4,3)),new Color("#929b86"));}
        }
        if(b.Kind=="restaurant")
        {
            Vector2 rug=origin+new Vector2(28,30);DrawColoredPolygon(Footprint(rug,27,22),new Color("#7a8d76"));
            Furniture(origin+new Vector2(32,32),18,14,8,new Color("#bd9c68"));Vector2 cup=ToScreen(origin+new Vector2(39,37))-new Vector2(0,11);DrawRect(new(cup,new(3,4)),new Color("#ecdbaf"));
            Furniture(origin+new Vector2(29,48),8,8,5,new Color("#9b7951"));Furniture(origin+new Vector2(49,32),8,8,5,new Color("#9b7951"));
            Vector2 awning=floor[0].Lerp(floor[1],.5f)+new Vector2(0,-23);DrawRect(new(awning-new Vector2(12,6),new(24,8)),new Color("#b77155"));DrawRect(new(awning-new Vector2(8,6),new(4,8)),new Color("#e2c995"));DrawRect(new(awning+new Vector2(1,-6),new(4,8)),new Color("#e2c995"));
        }
    }
}
