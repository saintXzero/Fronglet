using System.Numerics;
using System.Text.Json;
using Fronglet.Landscape;
using Fronglet.Simulation;

// Run the production implementation, never another-language model of the algorithm.
static class WindChecks
{
    static int checks;
    static void Check(bool ok,string detail) { checks++; if(!ok)throw new InvalidOperationException(detail); }
    static Vector2 Direction(WindSample s)=>new(s.DirectionX,s.DirectionY);
    static bool Unit(float v)=>float.IsFinite(v)&&v>=0&&v<=1;
    static double Diff(WindSample a,WindSample b)=>new[]{Math.Abs(a.DirectionX-b.DirectionX),Math.Abs(a.DirectionY-b.DirectionY),
        Math.Abs(a.Strength01-b.Strength01),Math.Abs(a.Gust01-b.Gust01),Math.Abs(a.Cloud01-b.Cloud01)}.Max();
    static void Bad(Action x){try{x();}catch(ArgumentOutOfRangeException){Check(true,"invalid rejected");return;}Check(false,"invalid accepted");}
    public static void Main()
    {
        foreach(var seed in new[]{int.MinValue,-331,0,9,4317,int.MaxValue})
        foreach(var t in new[]{-129.0,-.00001,0,31.25,127.9999,128,128.0001,512.5,827.125,36000,1E18,double.MaxValue})
        foreach(var pos in new[]{(-560f,-380f),(0f,0f),(23.05f,-7f),(559.999f,379.999f),(560f,380f),(1431f,802f),(float.MaxValue,-float.MaxValue)}){
            var s=LandscapeWind.Sample(seed,t,pos.Item1,pos.Item2);
            Check(s==LandscapeWind.At(seed,t).SampleAt(pos.Item1,pos.Item2),"batch/direct mismatch");
            var quiet=LandscapeWind.Sample(seed,t,pos.Item1,pos.Item2,true);
            Check(s with {Motion01=0}==quiet,"reduced motion affected atmospheric state");
            Check(s.Motion01==s.Strength01&&Unit(s.Gust01)&&Unit(s.Strength01)&&Unit(s.Cloud01),"unbounded");
            Check(Math.Abs(Direction(s).Length()-1)<2e-6,"invalid bearing");
        }
        foreach(double t in new[]{-128.0,0,128,256,1024,134217728}){
            var a=LandscapeWind.Sample(4317,t-.0001,720,435);
            var b=LandscapeWind.Sample(4317,t+.0001,720,435);
            Check(Diff(a,b)<.00014,"jump at front handoff/wrap");
        }
        foreach(float t in new[]{0,40,95,128,134,435})
        foreach(int multiple in new[]{-4,-1,0,1,7}){
            var x=560f*multiple;var y=380f*multiple;
            var a=LandscapeWind.Sample(39,t,x-.005f,y); var b=LandscapeWind.Sample(39,t,x+.005f,y);
            var c=LandscapeWind.Sample(39,t,x,y-.005f); var d=LandscapeWind.Sample(39,t,x,y+.005f);
            Check(Diff(a,b)<.001&&Diff(c,d)<.001,"chunk seam");
        }
        double down=0,up=0;double cloudMin=1,cloudMax=0,gustMin=1,gustMax=0,bearingTotal=0,worstTurn=0;
        var dirs=new HashSet<int>();int advectionSamples=0;
        for(int i=0;i<24;i++)for(int x=0;x<11;x++)for(int y=0;y<7;y++){
            float px=x*53f,py=y*71f;const float dt=.65f;
            var a=LandscapeWind.Sample(i,0,px,py);
            var direction=Direction(a);float distance=dt*(12+30*(a.Strength01-.09f-.35f*a.Gust01)/.56f);
            var d=direction*distance;var b=LandscapeWind.Sample(i,dt,px+d.X,py+d.Y);
            var c=LandscapeWind.Sample(i,dt,px-d.X,py-d.Y);
            down+=Math.Pow(a.Gust01-b.Gust01,2);up+=Math.Pow(a.Gust01-c.Gust01,2);advectionSamples++;
        }
        Check(down<up*.15&&up>1,"gust patterns travel downwind, not backwards or everywhere at once");
        var previous=LandscapeWind.Sample(4317,0,650,389);
        for(int s=1;s<=4096;s++){
            var a=LandscapeWind.Sample(4317,s,650,389);
            double turn=Math.Abs(Math.Atan2(previous.DirectionX*a.DirectionY-previous.DirectionY*a.DirectionX,Vector2.Dot(Direction(previous),Direction(a))));
            worstTurn=Math.Max(turn,worstTurn);bearingTotal+=turn;
            cloudMin=Math.Min(cloudMin,a.Cloud01);cloudMax=Math.Max(cloudMax,a.Cloud01);
            gustMin=Math.Min(gustMin,a.Gust01);gustMax=Math.Max(gustMax,a.Gust01);
            dirs.Add((int)((Math.Atan2(a.DirectionY,a.DirectionX)+Math.PI)*4/Math.PI)%8);
            previous=a;
        }
        Check(dirs.Count==8&&bearingTotal>4*Math.PI&&worstTurn<.12,"bearing did not veer realistically or jumped");
        Check(cloudMax-cloudMin>.5&&gustMax-gustMin>.8,"weather stuck in one condition");
        // Schedule/order and irrelevant neighbouring worlds must not mutate a sample.
        var fixedTimes=Enumerable.Range(0,129).Select(i=>LandscapeWind.Sample(11,i*2.15,78,99)).ToArray();
        for(int i=128;i>=0;i--){
            _=LandscapeWind.Sample(-21,i*492,420,-618);
            Check(fixedTimes[i]==LandscapeWind.Sample(11,i*2.15,78,99),"order or other-world dependence");
        }
        foreach(int hz in new[]{24,30,60,120}){
            var f=LandscapeWind.Sample(11,90,78,99);
            for(int frame=0;frame<90*hz;frame++)_=LandscapeWind.Sample(11,frame/(double)hz,78,99);
            Check(LandscapeWind.Sample(11,(90*hz)/(double)hz,78,99)==f,"frame-rate dependent");
        }
        var world=new SimulationWorld(new(){Mode="mock",Seed=4317,InitialPopulation=2});
        for(int i=0;i<83;i++)world.Step(.05f,false);
        var persisted=WorldSnapshots.Capture(world);double savedTime=world.Time;ulong rng=world.RandomState;long revision=world.SaveRevision;
        var f0=LandscapeWind.Sample(world.Settings.Seed,savedTime,77,592);
        for(int i=0;i<768;i++)_ = LandscapeWind.Sample(world.Settings.Seed,world.Time,801-i,i+122);
        Check(world.RandomState==rng&&world.SaveRevision==revision&&world.Time==savedTime,"read-only sampler mutated world");
        world.Step(.5f,false);var restored=WorldSnapshots.Restore(persisted);
        Check(restored.Time==savedTime&&restored.RandomState==rng&&LandscapeWind.Sample(restored.Settings.Seed,restored.Time,77,592)==f0,"restored weather changed");
        Bad(()=>LandscapeWind.At(0,double.NaN));Bad(()=>LandscapeWind.At(0,double.PositiveInfinity));
        Bad(()=>LandscapeWind.Sample(0,0,float.NegativeInfinity,0));Bad(()=>LandscapeWind.Sample(0,0,0,float.NaN));
        var batch=LandscapeWind.At(4317,89.3);float preventElision=0;
        for(int i=0;i<512;i++)preventElision+=batch.SampleAt(3*i,5*i).Gust01;
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<40000;i++)preventElision+=batch.SampleAt(3*i,5*i).Gust01;
        long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Check(allocated==0&&float.IsFinite(preventElision),"warmed sampler allocated or invalid");
        Console.WriteLine(JsonSerializer.Serialize(new{checks,advectionSamples,meanSquaredDownwindError=down/advectionSamples,
            meanSquaredUpwindError=up/advectionSamples,maxObservedBearingTurnDegreesPerSimSecond=worstTurn*180/Math.PI,
            octants=dirs.Count,cloudMin,cloudMax,gustMin,gustMax,warmSampleCount=40000,warmSampleManagedBytes=allocated,
            snapshotRestored=true,gameRngUnchanged=true,integrations="sampling only; renderer is a separate native test"}));
    }
}
