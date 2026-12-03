using System.Numerics;

namespace Fronglet.Simulation;

public sealed record ItemStack(string Kind,int Quantity);
public static class ItemCatalog
{
    public static readonly string[] Kinds=["apple","berries","mushroom","bread","raw_fish","cooked_fish","stew","timber","stone","axe","knife","weapon","fishing_rod"];
    public static bool IsFood(string kind)=>SimulationWorld.FoodTypes.Contains(kind,StringComparer.Ordinal);
    public static bool IsTool(string kind)=>kind is "axe" or "knife" or "weapon" or "fishing_rod";
    public static int StackLimit(string kind)=>kind switch {"timber" or "stone"=>20,"apple" or "berries" or "mushroom"=>5,"bread" or "raw_fish" or "cooked_fish" or "stew"=>3,"axe" or "knife" or "weapon" or "fishing_rod"=>1,_=>0};
}

/// <summary>Six slots by default. Only engine transfers mutate its immutable, displayable stacks.</summary>
public sealed class InventoryContainer
{
    private readonly Dictionary<string,int> _counts=new(StringComparer.Ordinal);
    public int Capacity {get;}
    public InventoryContainer(int capacity=6){if(capacity is <1 or >24)throw new ArgumentOutOfRangeException(nameof(capacity));Capacity=capacity;}
    public IReadOnlyList<ItemStack> Items=>_counts.OrderBy(p=>Array.IndexOf(ItemCatalog.Kinds,p.Key)).SelectMany(p=>Enumerable.Range(0,(p.Value+ItemCatalog.StackLimit(p.Key)-1)/ItemCatalog.StackLimit(p.Key)).Select(i=>new ItemStack(p.Key,Math.Min(ItemCatalog.StackLimit(p.Key),p.Value-i*ItemCatalog.StackLimit(p.Key))))).ToArray();
    public int UsedSlots=>_counts.Sum(p=>(p.Value+ItemCatalog.StackLimit(p.Key)-1)/ItemCatalog.StackLimit(p.Key));
    public int Count(string kind)=>kind is null?0:_counts.GetValueOrDefault(kind);
    public bool CanAdd(string kind,int quantity)
    {
        int limit=ItemCatalog.StackLimit(kind);if(limit==0 || quantity<=0 || quantity>Capacity*limit)return false;
        int before=Count(kind);return UsedSlots-(before+limit-1)/limit+(before+quantity+limit-1)/limit<=Capacity;
    }
    internal bool TryAdd(string kind,int quantity){if(!CanAdd(kind,quantity))return false;_counts[kind]=Count(kind)+quantity;return true;}
    internal bool TryRemove(string kind,int quantity)
    {if(quantity<=0 || Count(kind)<quantity)return false;int remaining=Count(kind)-quantity;if(remaining==0)_counts.Remove(kind);else _counts[kind]=remaining;return true;}
    internal InventoryContainer Copy(){var result=new InventoryContainer(Capacity);foreach(var p in _counts)result._counts[p.Key]=p.Value;return result;}
    internal void ReplaceWith(InventoryContainer other)
    {if(other.Capacity!=Capacity)throw new InvalidOperationException("Inventory capacities differ.");_counts.Clear();foreach(var pair in other._counts)_counts[pair.Key]=pair.Value;}
    internal static InventoryContainer Restore(int capacity,IEnumerable<ItemStack> stacks)
    {
        var result=new InventoryContainer(capacity);
        foreach(var stack in stacks){if(stack==null || stack.Quantity<=0 || stack.Quantity>ItemCatalog.StackLimit(stack.Kind) || !result.TryAdd(stack.Kind,stack.Quantity))throw new InvalidDataException("Invalid personal inventory stack.");}
        return result;
    }
}

public sealed record Personality(float Greed,float Generosity,float Empathy,float Trust,float Ambition,float Curiosity,float Sociability,float Fearfulness=.5f)
{
    public static Personality FromIdentity(Guid id,int seed,PersonalityDefaults? defaults=null)
    {
        defaults??=PersonalityDefaults.Standard;defaults.Validate();
        uint state=unchecked((uint)seed+2166136261);foreach(byte b in id.ToByteArray())state=unchecked((state^b)*16777619);
        float Next(float mean){state=unchecked(state*1664525+1013904223);return Math.Clamp(mean+((((state>>8)&65535)/65535f)-.5f)*defaults.Variation,0,1);}
        return new(Next(defaults.Greed),Next(defaults.Generosity),Next(defaults.Empathy),Next(defaults.Trust),Next(defaults.Ambition),Next(defaults.Curiosity),Next(defaults.Sociability),Next(defaults.Fearfulness));
    }
    public void Validate(){if(new[]{Greed,Generosity,Empathy,Trust,Ambition,Curiosity,Sociability,Fearfulness}.Any(v=>!float.IsFinite(v)||v is <0 or >1))throw new InvalidDataException("Invalid personality traits.");}
}
public sealed partial class Frong
{
    private Personality? _personality;
    public Personality Personality {get=>_personality??=Fronglet.Simulation.Personality.FromIdentity(Id,0);internal set=>_personality=value;}
    public InventoryContainer PersonalInventory {get;internal set;}=new();
    public Dictionary<Guid,float> TradeTrust {get;}=[];
    internal bool EconomyInitialized {get;set;}
}
public sealed class DroppedItem(Guid id,string kind,int quantity,Vector2 position)
{
    public Guid Id {get;}=id;
    public string Kind {get;}=kind;
    public int Quantity {get;internal set;}=quantity;
    public Vector2 Position {get;}=position;
}
public sealed class TradeOffer(Guid id,Guid senderId,Guid recipientId,string giveKind,int giveQuantity,string wantKind,int wantQuantity,double created,double expires)
{
    public Guid Id {get;}=id;
    public Guid SenderId {get;}=senderId;
    public Guid RecipientId {get;}=recipientId;
    public string GiveKind {get;}=giveKind;
    public int GiveQuantity {get;}=giveQuantity;
    public string WantKind {get;}=wantKind;
    public int WantQuantity {get;}=wantQuantity;
    public double Created {get;}=created;
    public double Expires {get;}=expires;
    public string Status {get;internal set;}="pending";
    public string Description=>$"{(GiveQuantity==0?"a request":GiveQuantity+" "+GiveKind)} for {(WantQuantity==0?"a gift":WantQuantity+" "+WantKind)}";
}
public sealed record TradeEvaluation(bool Accept,float NetValue,string Reason);
public sealed record EconomyOption(string Key,string Label,string Action,Guid? TargetId=null,int FoodId=-1,string Kind="",int Quantity=1,string WantKind="",int WantQuantity=0);
public sealed record PersonalEconomySave(Guid Id,int Capacity,List<ItemStack> Items,Personality Personality,Dictionary<Guid,float> TradeTrust,string EquippedTool);
public sealed record DroppedItemSave(Guid Id,string Kind,int Quantity,float X,float Y);
public sealed record TradeOfferSave(Guid Id,Guid SenderId,Guid RecipientId,string GiveKind,int GiveQuantity,string WantKind,int WantQuantity,double Created,double Expires,string Status);
public sealed record EconomySnapshot(int Version,List<PersonalEconomySave> Creatures,List<DroppedItemSave> DroppedItems,List<TradeOfferSave> Offers);

public sealed partial class SimulationWorld
{
    private readonly List<DroppedItem> _droppedItems=[];
    private readonly List<TradeOffer> _tradeOffers=[];
    public IReadOnlyList<DroppedItem> DroppedItems=>_droppedItems.AsReadOnly();
    public IReadOnlyList<TradeOffer> TradeOffers=>_tradeOffers.AsReadOnly();
    public void InitializeEconomy(bool applyStartingNeeds=false)
    {
        foreach(var f in Creatures.Where(f=>!f.EconomyInitialized))
        {
            var defaults=Settings.DefaultsForType(f.Species);f.Personality=Personality.FromIdentity(f.Id,Settings.Seed,defaults.Personality);
            if(applyStartingNeeds){f.Hunger=defaults.Hunger;f.Energy=defaults.Energy;f.Health=defaults.Health;}
            f.PersonalInventory=new(Settings.InventorySlots);if(ItemCatalog.IsTool(f.Tool))f.PersonalInventory.TryAdd(f.Tool,1);f.EconomyInitialized=true;
        }
    }
    private Frong? AvailableOwner(Guid id)=>Creatures.Find(f=>f.Id==id&&!f.IsDead&&!f.Held);
    private static bool NearOwners(Frong a,Frong b,float distance=85)=>a.Id!=b.Id&&Vector2.DistanceSquared(a.Position,b.Position)<=distance*distance;
    private void OwnershipChanged(params Frong[] owners)
    {foreach(var f in owners){if(ItemCatalog.IsTool(f.Tool)&&f.PersonalInventory.Count(f.Tool)==0)f.Tool="";f.PendingRequest=null;f.Revision++;}SaveRevision++;}
    public bool PlayerGiveItem(Guid creatureId,string kind,int quantity=1)
    {InitializeEconomy();var f=AvailableOwner(creatureId);if(f==null||!f.PersonalInventory.TryAdd(kind,quantity))return false;OwnershipChanged(f);return true;}
    public Guid? SpawnWorldItem(string kind,int quantity,Vector2 position)
    {
        if(_droppedItems.Count>=4096 || quantity<=0 || quantity>ItemCatalog.StackLimit(kind) || !CanWalk(position))return null;
        var item=new DroppedItem(Guid.NewGuid(),kind,quantity,position);_droppedItems.Add(item);SaveRevision++;return item.Id;
    }
    public bool PickupItem(Guid creatureId,Guid itemId,int quantity=1)
    {
        InitializeEconomy();var f=AvailableOwner(creatureId);var item=_droppedItems.Find(i=>i.Id==itemId);
        if(f==null||item==null||quantity<=0||quantity>item.Quantity||Vector2.DistanceSquared(f.Position,item.Position)>24*24||!f.PersonalInventory.TryAdd(item.Kind,quantity))return false;
        item.Quantity-=quantity;if(item.Quantity==0)_droppedItems.Remove(item);OwnershipChanged(f);return true;
    }
    public bool TakeFood(Guid creatureId,int foodId,int quantity=1)
    {
        InitializeEconomy();var f=AvailableOwner(creatureId);var food=Foods.Find(food=>food.Id==foodId);
        if(f==null||food==null||quantity<=0||food.Portions<quantity||Vector2.DistanceSquared(f.Position,food.Position)>24*24||!f.PersonalInventory.TryAdd(food.Kind,quantity))return false;
        food.Portions-=quantity;OwnershipChanged(f);return true;
    }
    public bool TakeStoredItem(Guid creatureId,Guid buildingId,string kind,int quantity=1)
    {
        InitializeEconomy();var f=AvailableOwner(creatureId);var building=Buildings.Find(b=>b.Id==buildingId);
        if(f==null||building==null||quantity<=0||building.Stock.GetValueOrDefault(kind)<quantity||building.Kind!="town_hall"&&Inventory.GetValueOrDefault(kind)<quantity||Vector2.DistanceSquared(f.Position,building.Center)>50*50||!f.PersonalInventory.CanAdd(kind,quantity))return false;
        if(!DebitBuildingStock(building,kind,quantity))return false;f.PersonalInventory.TryAdd(kind,quantity);OwnershipChanged(f);return true;
    }
    public bool TakeSharedItem(Guid creatureId,string kind,int quantity=1)
    {
        InitializeEconomy();var f=AvailableOwner(creatureId);
        if(f==null||quantity<=0||!f.PersonalInventory.CanAdd(kind,quantity)||!DebitSharedAt(f.Position,kind,quantity))return false;
        f.PersonalInventory.TryAdd(kind,quantity);OwnershipChanged(f);return true;
    }
    public bool DepositItem(Guid creatureId,Guid buildingId,string kind,int quantity=1)
    {
        var f=AvailableOwner(creatureId);var building=Buildings.Find(b=>b.Id==buildingId);
        if(f==null||building==null||quantity<=0||Vector2.DistanceSquared(f.Position,building.Center)>50*50||building.Kind=="town_hall"&&(!ItemCatalog.IsFood(kind)||quantity>1000-building.Stock.GetValueOrDefault(kind))||!f.PersonalInventory.TryRemove(kind,quantity))return false;
        CreditBuildingStock(building,kind,quantity);if(building.Kind=="town_hall")TraceSettlement("hall_food_deposited",f.Id,building.Id,kind,quantity);OwnershipChanged(f);return true;
    }
    public bool DropItem(Guid creatureId,string kind,int quantity=1)
    {
        var f=AvailableOwner(creatureId);
        if(f==null||_droppedItems.Count>=4096||quantity<=0||quantity>ItemCatalog.StackLimit(kind)||f.PersonalInventory.Count(kind)<quantity||!CanWalk(f.Position))return false;
        f.PersonalInventory.TryRemove(kind,quantity);_droppedItems.Add(new(Guid.NewGuid(),kind,quantity,f.Position));OwnershipChanged(f);return true;
    }
    public bool ConsumeCarriedFood(Guid creatureId,string kind)
    {
        var f=AvailableOwner(creatureId);if(f==null||!ItemCatalog.IsFood(kind)||f.Hunger<=0||!f.PersonalInventory.TryRemove(kind,1))return false;
        FoodConsumedForDiagnostics++;f.Hunger=Math.Max(0,f.Hunger-FoodNutrition(kind));f.LastIntent="Eating the "+kind.Replace('_',' ')+" I carried.";OwnershipChanged(f);return true;
    }
    public bool EquipTool(Guid creatureId,string kind)
    {var f=AvailableOwner(creatureId);if(f==null||!ItemCatalog.IsTool(kind)||f.PersonalInventory.Count(kind)<1)return false;f.Tool=kind;OwnershipChanged(f);return true;}
    /// <summary>Possessions stay with dead owners; looting is an explicit nearby transfer, never an automatic duplication.</summary>
    public bool LootCorpse(Guid looterId,Guid corpseId,string kind,int quantity=1)
    {
        var looter=AvailableOwner(looterId);var corpse=Creatures.Find(f=>f.Id==corpseId&&f.IsDead);
        if(looter==null||corpse==null||!NearOwners(looter,corpse,24))return false;return TransferItems(corpse,looter,kind,quantity);
    }
    private bool TransferItems(Frong sender,Frong recipient,string kind,int quantity)
    {
        if(quantity<=0||sender.PersonalInventory.Count(kind)<quantity)return false;
        var receiving=recipient.PersonalInventory.Copy();if(!receiving.TryAdd(kind,quantity))return false;
        sender.PersonalInventory.TryRemove(kind,quantity);recipient.PersonalInventory.ReplaceWith(receiving);OwnershipChanged(sender,recipient);return true;
    }
    public bool GiveItem(Guid senderId,Guid recipientId,string kind,int quantity=1)
    {
        var sender=AvailableOwner(senderId);var recipient=AvailableOwner(recipientId);
        if(sender==null||recipient==null||!NearOwners(sender,recipient)||!TransferItems(sender,recipient,kind,quantity))return false;
        ChangeTradeBond(sender,recipient,1+recipient.Personality.Empathy,2);RememberExchange(sender,recipient,"I gave "+quantity+" "+kind+" to "+recipient.Name+".","I received "+quantity+" "+kind+" from "+sender.Name+".");PublishEvent("gift",recipient.Position,recipient.Id,.3f,sender.Name+" gave "+quantity+" "+kind+" to "+recipient.Name+".",sender.Id);return true;
    }
    public TradeOffer? RequestItem(Guid requesterId,Guid recipientId,string kind,int quantity=1)=>ProposeTrade(requesterId,recipientId,"",0,kind,quantity);
    public TradeOffer? ProposeTrade(Guid senderId,Guid recipientId,string giveKind,int giveQuantity,string wantKind,int wantQuantity,double duration=20)
    {
        InitializeEconomy();var sender=AvailableOwner(senderId);var recipient=AvailableOwner(recipientId);
        if(sender==null||recipient==null||!NearOwners(sender,recipient)||!ValidAmount(giveKind,giveQuantity)||!ValidAmount(wantKind,wantQuantity)||giveQuantity+wantQuantity==0||!double.IsFinite(duration)||duration is <1 or >120||_tradeOffers.Count(o=>o.Status=="pending")>=128||_tradeOffers.Any(o=>o.Status=="pending"&&o.SenderId==senderId&&o.RecipientId==recipientId))return null;
        if(sender.PersonalInventory.Count(giveKind)<giveQuantity||recipient.PersonalInventory.Count(wantKind)<wantQuantity)return null;
        var offer=new TradeOffer(Guid.NewGuid(),senderId,recipientId,giveKind,giveQuantity,wantKind,wantQuantity,Time,Time+duration);_tradeOffers.Add(offer);TrimTradeHistory();SaveRevision++;return offer;
    }
    private static bool ValidAmount(string kind,int quantity)=>quantity==0?kind=="":quantity>0&&ItemCatalog.StackLimit(kind)>0&&quantity<=ItemCatalog.StackLimit(kind)*24;
    private bool OfferAvailable(TradeOffer offer,out Frong sender,out Frong recipient)
    {
        sender=AvailableOwner(offer.SenderId)!;recipient=AvailableOwner(offer.RecipientId)!;
        return offer.Status=="pending"&&Time<offer.Expires&&sender!=null&&recipient!=null&&NearOwners(sender,recipient);
    }
    public bool AcceptTrade(Guid recipientId,Guid offerId)
    {
        var offer=_tradeOffers.Find(o=>o.Id==offerId);if(offer==null||offer.RecipientId!=recipientId||!OfferAvailable(offer,out var sender,out var recipient))return false;
        var from=sender.PersonalInventory.Copy();var to=recipient.PersonalInventory.Copy();
        if((offer.GiveQuantity>0&&!from.TryRemove(offer.GiveKind,offer.GiveQuantity))||(offer.WantQuantity>0&&!to.TryRemove(offer.WantKind,offer.WantQuantity))||(offer.WantQuantity>0&&!from.TryAdd(offer.WantKind,offer.WantQuantity))||(offer.GiveQuantity>0&&!to.TryAdd(offer.GiveKind,offer.GiveQuantity)))return false;
        sender.PersonalInventory.ReplaceWith(from);recipient.PersonalInventory.ReplaceWith(to);offer.Status="accepted";TrimTradeHistory();OwnershipChanged(sender,recipient);
        ChangeTradeBond(sender,recipient,1,1);RememberExchange(sender,recipient,"I exchanged "+offer.Description+" with "+recipient.Name+".","I accepted "+sender.Name+"'s "+offer.Description+".");PublishEvent("trade",sender.Position,sender.Id,.2f,sender.Name+" completed an exchange with "+recipient.Name+".",sender.Id);return true;
    }
    public bool RejectTrade(Guid recipientId,Guid offerId)
    {
        var offer=_tradeOffers.Find(o=>o.Id==offerId);if(offer==null||offer.RecipientId!=recipientId||offer.Status!="pending")return false;
        offer.Status="rejected";TrimTradeHistory();SaveRevision++;
        var sender=Creatures.Find(f=>f.Id==offer.SenderId);var recipient=Creatures.Find(f=>f.Id==recipientId);
        if(sender!=null&&recipient!=null)
        {sender.Memories.Add(new(Time,recipient.Id,recipient.Name+" declined my exchange. Nothing changed hands."));TrimMemories(sender);if(sender.Personality.Greed>.7f)sender.TradeTrust[recipient.Id]=Math.Clamp(sender.TradeTrust.GetValueOrDefault(recipient.Id,50)-.5f,0,100);}
        return true;
    }
    public bool CancelOffer(Guid senderId,Guid offerId)
    {var offer=_tradeOffers.Find(o=>o.Id==offerId);if(offer==null||offer.SenderId!=senderId||offer.Status!="pending")return false;offer.Status="cancelled";TrimTradeHistory();SaveRevision++;return true;}
    public TradeEvaluation EvaluateTrade(Guid recipientId,Guid offerId)
    {
        var offer=_tradeOffers.Find(o=>o.Id==offerId);if(offer==null||offer.RecipientId!=recipientId||!OfferAvailable(offer,out var sender,out var recipient))return new(false,0,"Offer is unavailable.");
        if(sender.PersonalInventory.Count(offer.GiveKind)<offer.GiveQuantity||recipient.PersonalInventory.Count(offer.WantKind)<offer.WantQuantity)return new(false,0,"The offered possessions are no longer available.");
        float gain=ItemValue(recipient,offer.GiveKind)*offer.GiveQuantity-ItemValue(recipient,offer.WantKind)*offer.WantQuantity;
        float friendship=(recipient.Relationships.GetValueOrDefault(sender.Id,50)-50)/50;
        float goodwill=recipient.Personality.Generosity*(1-recipient.Personality.Greed)*(friendship+1)*4;
        float unease=recipient.Personality.Trust<.35f&&friendship<.1f?2:0;
        bool accepted=gain+goodwill-unease>=recipient.Personality.Greed*2;
        var receiving=recipient.PersonalInventory.Copy();if(offer.WantQuantity>0)receiving.TryRemove(offer.WantKind,offer.WantQuantity);
        if(offer.GiveQuantity>0&&!receiving.CanAdd(offer.GiveKind,offer.GiveQuantity))return new(false,gain,"I cannot carry the offered items.");
        return new(accepted,gain,accepted?"This exchange suits my needs and our relationship.":"I value what I would give up more.");
    }
    public static float ItemValue(Frong owner,string kind)
    {
        if(ItemCatalog.IsFood(kind))return 2+owner.Hunger/12+FoodNutrition(kind)/12;
        if(ItemCatalog.IsTool(kind))return 6+(1+owner.Personality.Ambition)*2;
        return kind is "timber" or "stone"?1+owner.Personality.Ambition*2:0;
    }
    private static void ChangeTradeBond(Frong a,Frong b,float affinity,float trust)
    {foreach(var pair in new[]{(a,b),(b,a)}){pair.Item1.Relationships[pair.Item2.Id]=Math.Clamp(pair.Item1.Relationships.GetValueOrDefault(pair.Item2.Id,50)+affinity,0,100);pair.Item1.TradeTrust[pair.Item2.Id]=Math.Clamp(pair.Item1.TradeTrust.GetValueOrDefault(pair.Item2.Id,50)+trust,0,100);}}
    private void RememberExchange(Frong a,Frong b,string first,string second)
    {a.Memories.Add(new(Time,b.Id,first));b.Memories.Add(new(Time,a.Id,second));TrimMemories(a);TrimMemories(b);}
    public void StepEconomy(float dt)
    {
        InitializeEconomy();
        foreach(var offer in _tradeOffers.Where(o=>o.Status=="pending"))
            if(Time>=offer.Expires||AvailableOwner(offer.SenderId) is not {} sender||AvailableOwner(offer.RecipientId) is not {} recipient||!NearOwners(sender,recipient)){offer.Status=Time>=offer.Expires?"expired":"cancelled";SaveRevision++;}
        TrimTradeHistory();
    }
    private void TrimTradeHistory()
    {
        if(_tradeOffers.Count<=256)return;
        var discard=_tradeOffers.Where(o=>o.Status!="pending").OrderBy(o=>o.Created).Take(_tradeOffers.Count-256).Select(o=>o.Id).ToHashSet();
        _tradeOffers.RemoveAll(o=>discard.Contains(o.Id));
    }
    public string EconomySummary(Frong f)=>$"Carrying ({f.PersonalInventory.UsedSlots}/{f.PersonalInventory.Capacity} slots): "+(f.PersonalInventory.Items.Count==0?"nothing":string.Join(", ",f.PersonalInventory.Items.Select(i=>i.Quantity+" "+i.Kind)))+$". Greed {f.Personality.Greed:0.0}, generosity {f.Personality.Generosity:0.0}, trust {f.Personality.Trust:0.0}.";
    public IReadOnlyList<EconomyOption> GetEconomyOptions(Frong f)
    {
        if(f.IsDead||f.Held)return [];var options=new List<EconomyOption>();
        if(f.Hunger>15&&f.PersonalInventory.Items.FirstOrDefault(i=>ItemCatalog.IsFood(i.Kind)) is {} meal)options.Add(new("eat_carried","Eat carried "+meal.Kind,"consume",Kind:meal.Kind));
        foreach(var item in _droppedItems.Where(i=>Vector2.DistanceSquared(i.Position,f.Position)<=24*24&&f.PersonalInventory.CanAdd(i.Kind,1)).Take(2))options.Add(new("pickup:"+item.Id,"Pick up "+item.Kind,"pickup",item.Id,Kind:item.Kind));
        if(Foods.FirstOrDefault(food=>food.Portions>=1&&Vector2.DistanceSquared(food.Position,f.Position)<=24*24&&f.PersonalInventory.CanAdd(food.Kind,1)) is {} food)options.Add(new("carry_food:"+food.Id,"Carry one "+food.Kind,"take_food",FoodId:food.Id,Kind:food.Kind));
        if(f.PersonalInventory.UsedSlots>=f.PersonalInventory.Capacity && f.PersonalInventory.Items.FirstOrDefault(i=>!ItemCatalog.IsFood(i.Kind)||f.Hunger<35) is {} surplus)
            options.Add(new("drop:"+surplus.Kind,"Make room by dropping "+surplus.Quantity+" "+surplus.Kind,"drop",Kind:surplus.Kind,Quantity:surplus.Quantity));
        var storage=Buildings.Where(b=>Vector2.DistanceSquared(b.Center,f.Position)<=50*50).OrderBy(b=>Vector2.DistanceSquared(b.Center,f.Position)).FirstOrDefault();
        if(storage!=null)
        {
            var stocked=storage.Stock.FirstOrDefault(p=>p.Value>0&&Inventory.GetValueOrDefault(p.Key)>0&&(ItemCatalog.IsTool(p.Key)||p.Key is "timber" or "stone")&&f.PersonalInventory.CanAdd(p.Key,1));
            if(stocked.Key!=null)options.Add(new("store:"+storage.Id+":"+stocked.Key,"Take stored "+stocked.Key,"stored",storage.Id,Kind:stocked.Key));
            if(f.PersonalInventory.Items.FirstOrDefault(i=>storage.Kind=="town_hall"?ItemCatalog.IsFood(i.Kind):i.Kind is "timber" or "stone") is {} material)
                options.Add(new("deposit:"+storage.Id,"Deposit "+material.Quantity+" "+material.Kind+" in "+storage.Kind,"deposit",storage.Id,Kind:material.Kind,Quantity:material.Quantity));
        }
        var corpse=Creatures.FirstOrDefault(c=>c.IsDead&&Vector2.DistanceSquared(c.Position,f.Position)<=24*24&&c.PersonalInventory.Items.Any(i=>f.PersonalInventory.CanAdd(i.Kind,1)));
        if(corpse!=null && corpse.PersonalInventory.Items.FirstOrDefault(i=>f.PersonalInventory.CanAdd(i.Kind,1)) is {} possession)
            options.Add(new("loot:"+corpse.Id,"Take "+possession.Kind+" from "+corpse.Name+"'s belongings","loot",corpse.Id,Kind:possession.Kind));
        foreach(var offer in _tradeOffers.Where(o=>o.Status=="pending"&&o.RecipientId==f.Id).Take(1))
        {var evaluation=EvaluateTrade(f.Id,offer.Id);options.Add(new("accept:"+offer.Id,"Accept "+offer.Description+". Assessment: "+(evaluation.Accept?"acceptable. ":"unfavorable. ")+evaluation.Reason,"accept",offer.Id));options.Add(new("reject:"+offer.Id,"Decline exchange","reject",offer.Id));}
        if(f.PersonalInventory.Items.FirstOrDefault(i=>ItemCatalog.IsTool(i.Kind)&&f.Tool!=i.Kind) is {} tool)options.Add(new("equip:"+tool.Kind,"Equip "+tool.Kind,"equip",Kind:tool.Kind));
        var neighbor=Creatures.Where(c=>!c.IsDead&&!c.Held&&NearOwners(f,c)).OrderBy(c=>Vector2.DistanceSquared(c.Position,f.Position)).FirstOrDefault();
        if(neighbor!=null)
        {
            if(f.PersonalInventory.Items.FirstOrDefault(i=>ItemCatalog.IsFood(i.Kind)) is {} carried)
                options.Add(new("gift:"+neighbor.Id,"Give "+carried.Kind+" to "+neighbor.Name,"gift",neighbor.Id,Kind:carried.Kind));
            if(f.Hunger>40&&neighbor.PersonalInventory.Items.FirstOrDefault(i=>ItemCatalog.IsFood(i.Kind)) is {} wanted)
            {
                if(f.PersonalInventory.Count("timber")>=2)options.Add(new("trade:"+neighbor.Id,"Offer two timber for "+neighbor.Name+"'s "+wanted.Kind,"trade",neighbor.Id,Kind:"timber",Quantity:2,WantKind:wanted.Kind,WantQuantity:1));
                else options.Add(new("request:"+neighbor.Id,"Ask "+neighbor.Name+" for "+wanted.Kind,"request",neighbor.Id,WantKind:wanted.Kind,WantQuantity:1));
            }
        }
        return options.OrderBy(o=>o.Action switch{"consume"=>0,"accept"=>1,"reject"=>2,"drop"=>3,"equip"=>4,"gift" or "trade" or "request"=>5,"take_food"=>6,"stored"=>7,"pickup"=>8,"deposit"=>9,_=>10}).ToArray();
    }
    public bool ApplyEconomyOption(Guid creatureId,string key)
    {
        var f=AvailableOwner(creatureId);if(f==null)return false;var option=GetEconomyOptions(f).FirstOrDefault(o=>o.Key==key);
        return option!=null&&ApplyEconomyOption(creatureId,option);
    }
    public bool ApplyEconomyOption(Guid creatureId,EconomyOption captured)
    {
        var f=AvailableOwner(creatureId);if(f==null||captured==null)return false;
        // Labels are presentation; the offered transaction's complete meaning must
        // still exist. A stable key alone can silently select a different item/qty.
        var option=GetEconomyOptions(f).FirstOrDefault(o=>o.Key==captured.Key&&o.Action==captured.Action&&o.TargetId==captured.TargetId&&o.FoodId==captured.FoodId&&o.Kind==captured.Kind&&o.Quantity==captured.Quantity&&o.WantKind==captured.WantKind&&o.WantQuantity==captured.WantQuantity);
        if(option==null)return false;
        return option.Action switch
        {"consume"=>ConsumeCarriedFood(f.Id,option.Kind),"pickup"=>PickupItem(f.Id,option.TargetId!.Value),"take_food"=>TakeFood(f.Id,option.FoodId),"equip"=>EquipTool(f.Id,option.Kind),"drop"=>DropItem(f.Id,option.Kind,option.Quantity),"stored"=>TakeStoredItem(f.Id,option.TargetId!.Value,option.Kind),"deposit"=>DepositItem(f.Id,option.TargetId!.Value,option.Kind,option.Quantity),"loot"=>LootCorpse(f.Id,option.TargetId!.Value,option.Kind),"gift"=>GiveItem(f.Id,option.TargetId!.Value,option.Kind),"request"=>RequestItem(f.Id,option.TargetId!.Value,option.WantKind,option.WantQuantity)!=null,"trade"=>ProposeTrade(f.Id,option.TargetId!.Value,option.Kind,option.Quantity,option.WantKind,option.WantQuantity)!=null,"accept"=>AcceptTrade(f.Id,option.TargetId!.Value),"reject"=>RejectTrade(f.Id,option.TargetId!.Value),_=>false};
    }
    public EconomySnapshot CaptureEconomy()=>new(1,Creatures.Select(f=>new PersonalEconomySave(f.Id,f.PersonalInventory.Capacity,f.PersonalInventory.Items.ToList(),f.Personality,new(f.TradeTrust),f.Tool)).ToList(),_droppedItems.Select(i=>new DroppedItemSave(i.Id,i.Kind,i.Quantity,i.Position.X,i.Position.Y)).ToList(),_tradeOffers.TakeLast(256).Select(o=>new TradeOfferSave(o.Id,o.SenderId,o.RecipientId,o.GiveKind,o.GiveQuantity,o.WantKind,o.WantQuantity,o.Created,o.Expires,o.Status)).ToList());
    public void RestoreEconomy(EconomySnapshot? snapshot)
    {
        if(snapshot==null){InitializeEconomy();return;}
        if(snapshot.Version!=1||snapshot.Creatures==null||snapshot.DroppedItems==null||snapshot.Offers==null||snapshot.Creatures.Count!=Creatures.Count||snapshot.DroppedItems.Count>4096||snapshot.Offers.Count>256||snapshot.Creatures.Any(f=>f==null)||snapshot.Creatures.Select(f=>f.Id).Distinct().Count()!=snapshot.Creatures.Count||snapshot.DroppedItems.Any(i=>i==null)||snapshot.DroppedItems.Select(i=>i.Id).Distinct().Count()!=snapshot.DroppedItems.Count||snapshot.Offers.Any(o=>o==null)||snapshot.Offers.Select(o=>o.Id).Distinct().Count()!=snapshot.Offers.Count||snapshot.Offers.Count(o=>o.Status=="pending")>128)throw new InvalidDataException("Invalid economy snapshot.");
        var owners=new List<(Frong Owner,InventoryContainer Inventory,PersonalEconomySave Saved)>();
        foreach(var state in snapshot.Creatures)
        {
            var owner=Creatures.Find(f=>f.Id==state.Id)??throw new InvalidDataException("Unknown inventory owner.");
            if(state.Items==null||state.Personality==null||state.TradeTrust==null||state.Capacity is <1 or >24||state.Items.Count>24||state.TradeTrust.Count>10000||state.TradeTrust.Values.Any(v=>!float.IsFinite(v)||v is <0 or >100)||state.EquippedTool==null)throw new InvalidDataException("Invalid owner possessions.");
            state.Personality.Validate();var restored=InventoryContainer.Restore(state.Capacity,state.Items);
            if(state.EquippedTool!=""&&(!ItemCatalog.IsTool(state.EquippedTool)||restored.Count(state.EquippedTool)<1))throw new InvalidDataException("Equipped tool is not owned.");
            owners.Add((owner,restored,state));
        }
        var dropped=new List<DroppedItem>();
        foreach(var item in snapshot.DroppedItems)
        {if(item.Id==Guid.Empty||item.Quantity<=0||item.Quantity>ItemCatalog.StackLimit(item.Kind)||!float.IsFinite(item.X)||!float.IsFinite(item.Y)||!CanWalk(new(item.X,item.Y)))throw new InvalidDataException("Invalid loose item.");dropped.Add(new(item.Id,item.Kind,item.Quantity,new(item.X,item.Y)));}
        var offers=new List<TradeOffer>();
        foreach(var offer in snapshot.Offers)
        {
            if(offer.Id==Guid.Empty||offer.SenderId==offer.RecipientId||!Creatures.Any(f=>f.Id==offer.SenderId)||!Creatures.Any(f=>f.Id==offer.RecipientId)||!ValidAmount(offer.GiveKind,offer.GiveQuantity)||!ValidAmount(offer.WantKind,offer.WantQuantity)||offer.GiveQuantity+offer.WantQuantity==0||!double.IsFinite(offer.Created)||!double.IsFinite(offer.Expires)||offer.Created<0||offer.Expires<=offer.Created||offer.Expires-offer.Created>120||offer.Status is not("pending" or "accepted" or "rejected" or "cancelled" or "expired"))throw new InvalidDataException("Invalid exchange offer.");
            offers.Add(new(offer.Id,offer.SenderId,offer.RecipientId,offer.GiveKind,offer.GiveQuantity,offer.WantKind,offer.WantQuantity,offer.Created,offer.Expires){Status=offer.Status});
        }
        foreach(var entry in owners){entry.Owner.PersonalInventory=entry.Inventory;entry.Owner.Personality=entry.Saved.Personality;entry.Owner.TradeTrust.Clear();foreach(var p in entry.Saved.TradeTrust)entry.Owner.TradeTrust[p.Key]=p.Value;entry.Owner.Tool=entry.Saved.EquippedTool;entry.Owner.EconomyInitialized=true;}
        _droppedItems.Clear();_droppedItems.AddRange(dropped);_tradeOffers.Clear();_tradeOffers.AddRange(offers);StepEconomy(0);
    }
}
