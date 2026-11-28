using System.Numerics;
using Fronglet.Simulation;
internal static class MotionChecks
{
    public static void Run(Action<bool,string> check)
    {
        foreach(var delta in new[]{new Vector2(1,0),new(1,1),new(0,1),new(-1,1),new(-1,0),new(-1,-1),new(0,-1),new(1,-1)})
        {
            var world=new SimulationWorld(new());var f=world.Creatures[0];f.FacingDirection=-Vector2.Normalize(delta);var start=f.Position;
            f.Action="explore";f.Target=world.FindLand(start+delta*25);f.Route.Add(f.Target);bool anticipation=false,moved=false;
            for(int i=0;i<20;i++)
            {
                world.Step(.05f);
                if(f.Position==start&&Vector2.Dot(f.FacingDirection,Vector2.Normalize(f.Target-start))>.95f)anticipation=true;
                if(f.Position!=start){moved=true;check(anticipation&&Vector2.Dot(f.FacingDirection,Vector2.Normalize(f.Position-start))>.89f,"direction faces before first movement "+delta);break;}
            }
            check(moved,"direction begins promptly "+delta);
        }
        var w=new SimulationWorld(new());var walker=w.Creatures[0];walker.Action="explore";walker.Target=walker.Position+new Vector2(50,0);walker.FacingDirection=Vector2.UnitX;
        for(int i=0;i<10;i++)w.Step(.05f);var facing=walker.FacingDirection;walker.Route.Clear();walker.Route.Add(walker.Position+new Vector2(40,1));w.Step(.05f);
        check(walker.FacingDirection==facing&&walker.TurnRemaining==0,"minor waypoint correction does not oscillate facing or restart anticipation");
    }
}
