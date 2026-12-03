namespace Fronglet.Simulation;

public sealed partial class SimulationWorld
{
    // Session-local counters for opt-in evaluation, not authoritative save fields.
    internal double FoodConsumedForDiagnostics {get;private set;}
    internal double FoodProducedForDiagnostics {get;private set;}
    internal double FoodSupplyForDiagnostics()=>Foods.Sum(f=>(double)f.Portions)
        +Creatures.Sum(f=>f.PersonalInventory.Items.Where(i=>ItemCatalog.IsFood(i.Kind)).Sum(i=>(double)i.Quantity))
        +DroppedItems.Where(i=>ItemCatalog.IsFood(i.Kind)).Sum(i=>(double)i.Quantity)
        +Inventory.Where(i=>ItemCatalog.IsFood(i.Key)).Sum(i=>(double)i.Value)
        +Buildings.Where(b=>b.Kind=="town_hall").Sum(b=>b.Stock.Where(i=>ItemCatalog.IsFood(i.Key)).Sum(i=>(double)i.Value));
}
