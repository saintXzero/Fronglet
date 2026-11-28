using System.Numerics;
using System.Text.Json;
using Fronglet.Simulation;

public static class EconomyChecks
{
    public static void Run(Action<bool,string> Check)
    {
        SimulationWorld World(int slots=6)
        {
            var world=new SimulationWorld(new WorldSettings{InventorySlots=slots});
            var first=world.Creatures[0];var second=world.Creatures[1];second.Position=second.PreviousPosition=world.FindLand(first.Position+new Vector2(12,0));
            world.InitializeEconomy();return world;
        }
        int Count(SimulationWorld world,string kind)=>world.Creatures.Sum(f=>f.PersonalInventory.Count(kind))+world.DroppedItems.Where(i=>i.Kind==kind).Sum(i=>i.Quantity);
        void Tick(SimulationWorld world,float seconds){for(int i=0;i<(int)Math.Ceiling(seconds/.05f);i++)world.Step(.05f);}
        bool Rejects(Action action){try{action();return false;}catch(InvalidDataException){return true;}}

        var capacity=World(2);var a=capacity.Creatures[0];var b=capacity.Creatures[1];
        Check(a.PersonalInventory.Capacity==2 && capacity.PlayerGiveItem(a.Id,"apple",10) && a.PersonalInventory.Items.Count==2 && a.PersonalInventory.Items.All(i=>i.Quantity==5),"personal inventory packs category-limited stacks into configurable slots");
        Check(!capacity.PlayerGiveItem(a.Id,"apple",1) && !capacity.PlayerGiveItem(a.Id,"stone",1) && !capacity.PlayerGiveItem(a.Id,"invented",1) && !capacity.PlayerGiveItem(a.Id,"apple",-1),"inventory rejects overflow, unknown items and negative quantities");
        Check(!capacity.EquipTool(a.Id,"axe") && capacity.ConsumeCarriedFood(a.Id,"apple") && a.PersonalInventory.Count("apple")==9 && a.Hunger<30,"only owned food can be consumed and nonexistent tools cannot equip");
        Check(capacity.DropItem(a.Id,"apple",4) && Count(capacity,"apple")==9 && a.PersonalInventory.Count("apple")==5,"dropping personal possessions preserves total quantity");
        var loose=capacity.DroppedItems.Single();
        Check(capacity.PickupItem(b.Id,loose.Id,4) && !capacity.PickupItem(a.Id,loose.Id,1) && Count(capacity,"apple")==9,"world pickup atomically consumes the unique available stack");
        var bounded=capacity.SpawnWorldItem("stone",20,a.Position);b.Position=capacity.FindLand(a.Position+new Vector2(150,0));
        Check(bounded!=null && !capacity.PickupItem(b.Id,bounded.Value) && capacity.DroppedItems.Any(i=>i.Id==bounded),"items cannot be picked up from outside local reach");

        var foodWorld=World();a=foodWorld.Creatures[0];var meal=foodWorld.Foods.First();a.Position=meal.Position;float portions=meal.Portions;
        Check(foodWorld.TakeFood(a.Id,meal.Id,2) && meal.Portions==portions-2 && a.PersonalInventory.Count(meal.Kind)==2 && !foodWorld.TakeFood(a.Id,meal.Id,99),"carried food leaves the finite world source exactly once");
        var tools=World();a=tools.Creatures[0];int sharedAxes=tools.Inventory["axe"];
        Check(tools.TakeSharedItem(a.Id,"axe") && tools.Inventory["axe"]==sharedAxes-1 && tools.EquipTool(a.Id,"axe") && a.Tool=="axe" && !tools.TakeSharedItem(a.Id,"axe"),"equipped tools are actual personal possessions transferred from shared stock");
        Check(tools.DropItem(a.Id,"axe") && a.Tool=="" && a.PersonalInventory.Count("axe")==0 && tools.DroppedItems.Count==1,"dropping an equipped tool clears equipment without duplication");

        var tradeWorld=World();a=tradeWorld.Creatures[0];b=tradeWorld.Creatures[1];tradeWorld.PlayerGiveItem(a.Id,"timber",2);tradeWorld.PlayerGiveItem(b.Id,"raw_fish",1);
        var trade=tradeWorld.ProposeTrade(a.Id,b.Id,"timber",2,"raw_fish",1)!;
        Check(trade!=null && a.PersonalInventory.Count("timber")==2 && b.PersonalInventory.Count("raw_fish")==1,"proposing barter does not prematurely remove or duplicate possessions");
        Check(tradeWorld.AcceptTrade(b.Id,trade!.Id) && a.PersonalInventory.Count("raw_fish")==1 && b.PersonalInventory.Count("timber")==2 && a.PersonalInventory.Count("timber")==0 && b.PersonalInventory.Count("raw_fish")==0 && !tradeWorld.AcceptTrade(b.Id,trade.Id),"barter commits both sides atomically and cannot be accepted twice");
        Check(a.Relationships[b.Id]>50 && a.TradeTrust[b.Id]>50 && a.Memories.Any(m=>m.OtherId==b.Id),"successful barter creates local trust, affinity and exchange memories");
        var gift=tradeWorld.GiveItem(a.Id,b.Id,"raw_fish");
        Check(gift && !tradeWorld.GiveItem(a.Id,b.Id,"raw_fish") && Count(tradeWorld,"raw_fish")==1,"gifts transfer owned quantities once without creating food");
        var request=tradeWorld.RequestItem(a.Id,b.Id,"raw_fish")!;
        Check(request!=null && tradeWorld.RejectTrade(b.Id,request.Id) && b.PersonalInventory.Count("raw_fish")==1 && a.PersonalInventory.Count("raw_fish")==0 && a.Relationships[b.Id]>50,"rejected request transfers nothing and does not automatically create hostility");
        var cancelled=tradeWorld.RequestItem(a.Id,b.Id,"raw_fish")!;
        Check(tradeWorld.CancelOffer(a.Id,cancelled.Id) && !tradeWorld.AcceptTrade(b.Id,cancelled.Id),"cancelled offers cannot subsequently complete");
        var expiring=tradeWorld.ProposeTrade(a.Id,b.Id,"",0,"raw_fish",1,1)!;Tick(tradeWorld,1.1f);tradeWorld.StepEconomy(0);
        Check(expiring.Status=="expired" && !tradeWorld.AcceptTrade(b.Id,expiring.Id),"expired offers retain ownership and cannot complete");

        var noSpace=World(1);a=noSpace.Creatures[0];b=noSpace.Creatures[1];noSpace.PlayerGiveItem(a.Id,"axe");noSpace.PlayerGiveItem(b.Id,"knife");var spaceOffer=noSpace.ProposeTrade(a.Id,b.Id,"axe",1,"",0)!;
        Check(!noSpace.AcceptTrade(b.Id,spaceOffer.Id) && a.PersonalInventory.Count("axe")==1 && b.PersonalInventory.Count("knife")==1 && Count(noSpace,"axe")==1,"capacity failure leaves both inventories wholly unchanged");
        var swap=noSpace.ProposeTrade(b.Id,a.Id,"knife",1,"axe",1)!;
        Check(noSpace.AcceptTrade(a.Id,swap.Id) && a.PersonalInventory.Count("knife")==1 && b.PersonalInventory.Count("axe")==1,"full inventories can barter when each outgoing item frees a slot");
        var spent=World();a=spent.Creatures[0];b=spent.Creatures[1];spent.PlayerGiveItem(a.Id,"apple");spent.PlayerGiveItem(b.Id,"timber");var spentOffer=spent.ProposeTrade(a.Id,b.Id,"apple",1,"timber",1)!;spent.ConsumeCarriedFood(a.Id,"apple");
        Check(!spent.AcceptTrade(b.Id,spentOffer.Id) && a.PersonalInventory.Count("timber")==0 && b.PersonalInventory.Count("timber")==1,"trade revalidates ownership after consumption or another simultaneous request");

        var unavailable=World();a=unavailable.Creatures[0];b=unavailable.Creatures[1];unavailable.PlayerGiveItem(a.Id,"bread");var unavailableOffer=unavailable.ProposeTrade(a.Id,b.Id,"bread",1,"",0)!;unavailable.BeginPickup(a.Id);unavailable.StepEconomy(0);
        Check(unavailableOffer.Status=="cancelled" && !unavailable.AcceptTrade(b.Id,unavailableOffer.Id) && a.PersonalInventory.Count("bread")==1,"unavailable held participants cancel pending transfers");
        var death=World();a=death.Creatures[0];b=death.Creatures[1];death.PlayerGiveItem(a.Id,"stone",3);for(int i=0;i<4;i++)death.Stab(a.Id);death.StepEconomy(0);
        Check(a.IsDead && a.PersonalInventory.Count("stone")==3 && death.LootCorpse(b.Id,a.Id,"stone",3) && a.PersonalInventory.Count("stone")==0 && b.PersonalInventory.Count("stone")==3 && !death.LootCorpse(b.Id,a.Id,"stone"),"death retains a lootable owned inventory and corpse looting remains atomic");

        var traits=World();a=traits.Creatures[0];b=traits.Creatures[1];
        Check(a.Personality==Personality.FromIdentity(a.Id,traits.Settings.Seed) && a.Personality!=b.Personality && a.Personality.Greed is >=0 and <=1,"individual personality and greed are deterministic, bounded and distinct");
        traits.PlayerGiveItem(a.Id,"timber",2);traits.PlayerGiveItem(b.Id,"raw_fish",1);a.Hunger=85;b.Personality=new(.9f,.1f,.4f,.1f,.8f,.5f,.3f);var poor=traits.ProposeTrade(a.Id,b.Id,"timber",2,"raw_fish",1)!;
        Check(!traits.EvaluateTrade(b.Id,poor.Id).Accept && SimulationWorld.ItemValue(a,"raw_fish")>SimulationWorld.ItemValue(b,"raw_fish"),"subjective valuation considers hunger, greed and generosity without forcing every exchange");
        var snapshot=JsonSerializer.Deserialize<EconomySnapshot>(JsonSerializer.Serialize(traits.CaptureEconomy()))!;var restored=WorldSnapshots.Restore(WorldSnapshots.Capture(traits));restored.RestoreEconomy(snapshot);
        Check(restored.Creatures[0].PersonalInventory.Count("timber")==2 && restored.Creatures[1].PersonalInventory.Count("raw_fish")==1 && restored.Creatures[1].Personality==b.Personality && restored.TradeOffers.Single().Id==poor.Id,"inventory, traits, trust and active offers round-trip through economy snapshots");
        var rootSnapshot=traits.CaptureEconomy();var badCapacity=rootSnapshot with{Creatures=rootSnapshot.Creatures.Select((f,i)=>i==0?f with{Capacity=0}:f).ToList()};
        Check(Rejects(()=>restored.RestoreEconomy(rootSnapshot with{Creatures=rootSnapshot.Creatures.Select((f,i)=>i==0?f with{Items=[new("apple",-1)]}:f).ToList()})) && Rejects(()=>restored.RestoreEconomy(rootSnapshot with{DroppedItems=[new(Guid.NewGuid(),"invented",1,760,490)]})) && Rejects(()=>restored.RestoreEconomy(badCapacity)),"save validation rejects invalid item quantities, capacity and unknown ownership items");
        Check(Rejects(()=>restored.RestoreEconomy(rootSnapshot with{Creatures=rootSnapshot.Creatures.Select((f,i)=>i==0?f with{EquippedTool="axe"}:f).ToList()})) && Rejects(()=>restored.RestoreEconomy(rootSnapshot with{Creatures=[rootSnapshot.Creatures[0],rootSnapshot.Creatures[0]]})),"save validation rejects unowned equipment and duplicate inventory owners");
        Check(traits.GetEconomyOptions(a).Any(o=>o.Action=="trade") && traits.ApplyEconomyOption(a.Id,"not_a_real_option")==false,"compact economy affordances expose valid exchanges without accepting invented actions");
        var history=World();a=history.Creatures[0];b=history.Creatures[1];history.PlayerGiveItem(b.Id,"apple");var pending=history.RequestItem(a.Id,b.Id,"apple")!;
        for(int i=0;i<300;i++){var offer=history.ProposeTrade(b.Id,a.Id,"apple",1,"",0)!;history.RejectTrade(a.Id,offer.Id);}
        Check(history.TradeOffers.Count<=256 && history.TradeOffers.Any(o=>o.Id==pending.Id&&o.Status=="pending") && history.CaptureEconomy().Offers.Any(o=>o.Id==pending.Id),"bounded exchange history never evicts still-pending ownership offers");
        var storageWorld=World(1);a=storageWorld.Creatures[0];storageWorld.PlayerGiveItem(a.Id,"timber",20);
        var dropOption=storageWorld.GetEconomyOptions(a).First(o=>o.Action=="drop");
        Check(storageWorld.ApplyEconomyOption(a.Id,dropOption.Key)&&a.PersonalInventory.UsedSlots==0&&storageWorld.DroppedItems.Single().Quantity==20,"full personal inventories expose a validated drop affordance");
        var anchor=storageWorld.Terrain.Plots.First(p=>storageWorld.CanPlaceBuilding("workshop",p.Center));var building=storageWorld.PlaceBuilding("workshop",anchor.Center)!;a.Position=building.Center;building.Stock["stone"]=3;storageWorld.Inventory["stone"]=3;
        var storedOption=storageWorld.GetEconomyOptions(a).First(o=>o.Action=="stored");
        Check(storageWorld.ApplyEconomyOption(a.Id,storedOption.Key)&&a.PersonalInventory.Count("stone")==1&&building.Stock["stone"]==2&&storageWorld.Inventory["stone"]==2,"nearby building pickup removes stock from both its storage and aggregate view");
        var depositOption=storageWorld.GetEconomyOptions(a).First(o=>o.Action=="deposit");
        Check(storageWorld.ApplyEconomyOption(a.Id,depositOption.Key)&&a.PersonalInventory.Count("stone")==0&&building.Stock["stone"]==3&&storageWorld.Inventory["stone"]==3,"deposit affordance transfers carried resources into shared storage once");
        a.Position=storageWorld.FindLand(building.Center+new Vector2(150,0));
        Check(!storageWorld.GetEconomyOptions(a).Any(o=>o.Action is "stored" or "deposit")&&!storageWorld.TakeStoredItem(a.Id,building.Id,"stone"),"storage interactions require nearby physical access");

        var conservation=World(8);a=conservation.Creatures[0];b=conservation.Creatures[1];conservation.PlayerGiveItem(a.Id,"apple",8);conservation.PlayerGiveItem(a.Id,"timber",25);conservation.PlayerGiveItem(a.Id,"axe");conservation.PlayerGiveItem(b.Id,"berries",7);conservation.PlayerGiveItem(b.Id,"stone",18);
        var initialTotals=ItemCatalog.Kinds.ToDictionary(k=>k,k=>Count(conservation,k));var random=new Random(9175);bool conserved=true;
        for(int i=0;i<100;i++)
        {
            var sender=conservation.Creatures[random.Next(2)];var recipient=conservation.Creatures.First(c=>c.Id!=sender.Id);var first=sender.PersonalInventory.Items.FirstOrDefault();
            switch(i%5)
            {
                case 0:if(first!=null)conservation.GiveItem(sender.Id,recipient.Id,first.Kind);break;
                case 1:if(first!=null)conservation.DropItem(sender.Id,first.Kind);break;
                case 2:if(conservation.DroppedItems.FirstOrDefault() is {} item)conservation.PickupItem(sender.Id,item.Id);break;
                case 3:var other=recipient.PersonalInventory.Items.FirstOrDefault();if(first!=null&&other!=null){var offer=conservation.ProposeTrade(sender.Id,recipient.Id,first.Kind,1,other.Kind,1);if(offer!=null)conservation.AcceptTrade(recipient.Id,offer.Id);}break;
                case 4:if(first!=null){var offer=conservation.ProposeTrade(sender.Id,recipient.Id,first.Kind,1,"",0);if(offer!=null)conservation.RejectTrade(recipient.Id,offer.Id);}break;
            }
            if(i%25==24)conservation=WorldSnapshots.Restore(WorldSnapshots.Capture(conservation));
            conserved&=initialTotals.All(kv=>Count(conservation,kv.Key)==kv.Value)&&conservation.Creatures.All(c=>c.PersonalInventory.UsedSlots<=c.PersonalInventory.Capacity)&&conservation.DroppedItems.Select(item=>item.Id).Distinct().Count()==conservation.DroppedItems.Count;
        }
        Check(conserved,"100 mixed transfers, interrupted exchanges and save/load cycles conserve every item category");
        var attention=World();a=attention.Creatures[0];b=attention.Creatures[1];attention.PlayerGiveItem(a.Id,"apple");attention.SpawnWorldItem("stone",3,b.Position);attention.SpawnWorldItem("timber",3,b.Position);attention.PlaceFood(b.Position,"berries");var addressed=attention.ProposeTrade(a.Id,b.Id,"apple",1,"",0)!;
        Check(attention.GetEconomyOptions(b).Take(6).Any(o=>o.Action=="accept"&&o.Label.Contains("acceptable",StringComparison.Ordinal)) && attention.GetEconomyOptions(b).Take(6).Any(o=>o.Action=="reject"),"addressed exchange responses stay in compact cognition ahead of incidental nearby objects");
    }
}
