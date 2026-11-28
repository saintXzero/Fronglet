using System.Numerics;
namespace Fronglet.Simulation;

public static class Navigation
{
    public static bool Clear(SimulationWorld world,Vector2 a,Vector2 b)
    {
        int steps=Math.Max(1,(int)MathF.Ceiling(Vector2.Distance(a,b)/5));
        for(int i=0;i<=steps;i++)if(!world.CanWalk(Vector2.Lerp(a,b,i/(float)steps)))return false;
        return true;
    }
    public static List<Vector2> Route(SimulationWorld world,Vector2 start,Vector2 target)
    {
        if(!world.CanWalk(target))return [];
        if(Clear(world,start,target))return [target];
        Plot origin=PlotTerrain.At(start),goal=PlotTerrain.At(target);
        var queue=new PriorityQueue<Plot,float>();queue.Enqueue(origin,0);
        var previous=new Dictionary<Plot,Plot>();var costs=new Dictionary<Plot,float>{{origin,0}};
        int visited=0;
        while(queue.TryDequeue(out var at,out _) && visited++<4096)
        {
            if(at==goal)
            {
                var points=new List<Vector2>{target};var cursor=at;
                while(cursor!=origin) { points.Add(cursor.Center);cursor=previous[cursor]; }
                points.Reverse();
                var smooth=new List<Vector2>();Vector2 from=start;
                for(int i=0;i<points.Count;)
                {
                    int last=i;for(int j=i;j<points.Count && Clear(world,from,points[j]);j++)last=j;
                    if(!Clear(world,from,points[last]))return [];
                    smooth.Add(points[last]);from=points[last];i=last+1;
                }
                return smooth;
            }
            for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
            {
                if(dx==0 && dy==0)continue;var next=new Plot(at.X+dx,at.Y+dy);
                if(!world.CanWalk(next.Center) || !Clear(world,at==origin?start:at.Center,next.Center))continue;
                float cost=costs[at]+(dx!=0 && dy!=0?1.4142f:1);
                if(costs.TryGetValue(next,out float old) && old<=cost)continue;
                costs[next]=cost;previous[next]=at;
                queue.Enqueue(next,cost+Vector2.Distance(next.Center,target)/PlotTerrain.Size);
            }
        }
        return [];
    }
}
