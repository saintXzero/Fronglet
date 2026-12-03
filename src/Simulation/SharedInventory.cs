using System.Numerics;
namespace Fronglet.Simulation;

public sealed partial class SimulationWorld
{
    // Inventory is authoritative aggregate stock: unallocated observer supplies
    // plus allocations held by non-hall buildings. Hall food is separate ownership.
    public long SharedAllocationRepairs {get;private set;}
    private long AllocatedShared(string kind)=>Buildings.Where(b=>b.Kind!="town_hall").Sum(b=>(long)b.Stock.GetValueOrDefault(kind));
    private int SharedAvailableAt(Vector2 at,string kind)
    {
        long aggregate=Inventory.GetValueOrDefault(kind),unallocated=Math.Max(0,aggregate-AllocatedShared(kind));
        long nearby=Buildings.Where(b=>b.Kind!="town_hall"&&Vector2.DistanceSquared(at,b.Center)<=50*50).Sum(b=>(long)b.Stock.GetValueOrDefault(kind));
        return (int)Math.Min(aggregate,unallocated+nearby);
    }
    private bool DebitSharedAt(Vector2 at,string kind,int quantity)
    {
        if(quantity<=0||SharedAvailableAt(at,kind)<quantity)return false;
        int remaining=quantity;
        foreach(var b in Buildings.Where(b=>b.Kind!="town_hall"&&Vector2.DistanceSquared(at,b.Center)<=50*50).OrderBy(b=>Vector2.DistanceSquared(at,b.Center)).ThenBy(b=>b.Id))
        {
            int take=Math.Min(remaining,b.Stock.GetValueOrDefault(kind));if(take<=0)continue;
            b.Stock[kind]-=take;remaining-=take;if(remaining==0)break;
        }
        Inventory[kind]-=quantity;return true;
    }
    private void CreditBuildingStock(BuildingState building,string kind,int quantity)
    {
        building.Stock[kind]=building.Stock.GetValueOrDefault(kind)+quantity;
        if(building.Kind!="town_hall")Inventory[kind]=Inventory.GetValueOrDefault(kind)+quantity;
    }
    private bool DebitBuildingStock(BuildingState building,string kind,int quantity)
    {
        if(quantity<=0||building.Stock.GetValueOrDefault(kind)<quantity||building.Kind!="town_hall"&&Inventory.GetValueOrDefault(kind)<quantity)return false;
        building.Stock[kind]-=quantity;if(building.Kind!="town_hall")Inventory[kind]-=quantity;return true;
    }
    private void ReconcileSharedAllocations()
    {
        SharedAllocationRepairs=0;
        // Older workshop debits could leave impossible allocation claims. Retain
        // actual aggregate balances and cap those claims in saved building order;
        // never mint replacement resources or alter independent hall food.
        foreach(string kind in ItemCatalog.Kinds)
        {
            int remaining=Inventory.GetValueOrDefault(kind);
            foreach(var b in Buildings.Where(b=>b.Kind!="town_hall"))
            {
                int claimed=b.Stock.GetValueOrDefault(kind),retained=Math.Min(claimed,remaining);
                if(retained!=claimed){b.Stock[kind]=retained;SharedAllocationRepairs+=claimed-retained;}
                remaining-=retained;
            }
        }
    }
}
