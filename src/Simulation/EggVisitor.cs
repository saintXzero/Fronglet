using System.Security.Cryptography;

namespace Fronglet.Simulation;
public sealed partial class SimulationWorld
{
    // One observer-requested arrival, not a population controller or reproduction system.
    private Guid? _welcomedGroundVisitorId;
    public bool OffersEggVisitor(Guid hostId)=>Settings.StartWithEgg&&Settings.AllowEggVisitor&&
        _welcomedGroundVisitorId==null&&Creatures.Count==1&&Creatures[0].Id==hostId&&Creatures[0].Species=="ground"&&!Creatures[0].IsDead&&
        Creatures[0].BirthEggId is {} eggId&&_hatchedEggIds.Contains(eggId);

    public string? EggVisitorBlock(Guid hostId)
    {
        if(!OffersEggVisitor(hostId))return "No invitation available.";
        var host=Creatures[0];
        if(host.LifeStage!="adult")return "Your hatchling can welcome a visitor when it grows up.";
        if(host.Held)return "Put your Frong down before inviting a visitor.";
        if(_eggs.Count!=0||Settings.PopulationCap<2||Settings.GroundPopulationCap<2)return "The clearing needs room for two Ground Frongs (world and Ground limits).";
        return null;
    }

    public bool TryWelcomeEggVisitor(Guid hostId,out string message)
    {
        if(EggVisitorBlock(hostId) is {} block){message=block;return false;}
        var host=Creatures[0];
        // Cardinal neighbors only: fresh water masks, solid props, buildings and unfinished sites matter.
        var origin=PlotTerrain.At(host.Position);
        foreach(var (dx,dy) in new[]{(1,0),(0,1),(-1,0),(0,-1)})
        {
            var tile=new Plot(origin.X+dx,origin.Y+dy);
            if(!CanWalk(tile.Center)||Terrain.WaterMask(tile)!=0||SiteOverlaps([tile])||
                Buildings.Any(b=>BuildingPlots(b).Contains(tile))||Props.Any(p=>PlotTerrain.At(p.Position)==tile)||
                !Navigation.Clear(this,host.Position,tile.Center))continue;
            // A rollback to just before the invite yields the same visitor identity.
            var hash=SHA256.HashData(System.Text.Encoding.ASCII.GetBytes("fronglet:egg-visitor:v1:"+host.BirthEggId!.Value.ToString("N")));
            var id=new Guid(hash.AsSpan(0,16));
            if(id==host.Id||id==host.BirthEggId)break;
            var visitor=new Frong(id,"Wop-tik","ground",tile.Center){LastIntent="A new clearing. I wonder who lives here."};
            Creatures.Add(visitor);InitializeEconomy(applyStartingNeeds:true);
            _welcomedGroundVisitorId=id;SaveRevision++;
            message="Wop-tik arrived in the clearing.";PublishEvent("visitor_arrived",tile.Center,id,.3f,message);
            return true;
        }
        message="No clear landing spot nearby. Move to open ground and try again.";return false;
    }
}
