using System.Numerics;
using System.Text.Json;
using Fronglet.Simulation;
using Fronglet.Inference;
public static class GameplayChecks
{
public static void Run(Action<bool,string> Check)
{
void Tick(SimulationWorld w,float seconds){for(int i=0;i<(int)(seconds/.05f);i++)w.Step(.05f);}
SimulationWorld World()=>new(new WorldSettings());
var injury=World();var stabbed=injury.Creatures[0];var untouched=injury.Creatures[1];
Check(injury.Stab(stabbed.Id) && stabbed.Bleeding>0 && stabbed.Health==72,"stab is immediate injury with ongoing bleeding");
Tick(injury,22);
Check(stabbed.IsDead && stabbed.DeathCause=="stabbed" && stabbed.Action=="dead" && !untouched.IsDead && !injury.BeginPickup(stabbed.Id),"bleeding creates persistent stabbed corpse and leaves neighbor alive");
var crush=World();var rock=crush.Props.First(p=>p.Kind=="rock");var victim=crush.Creatures[0];victim.Position=rock.Position;
Check(crush.ResolveStoneImpact(rock.Id,5)==0 && !victim.IsDead,"low stone drop does not kill");
Check(crush.ResolveStoneImpact(rock.Id,35)==1 && victim.IsDead && victim.DeathCause=="crushed" && crush.ResolveStoneImpact(rock.Id,35)==0,"physical stone landing crushes once");
crush.BeginPickup(rock.Id);crush.ReleasePickup(rock.Id,crush.Creatures[1].Position);crush.Creatures[1].Position=rock.Position;
Check(crush.ResolveStoneImpact(rock.Id,35)==1,"picked up stone can cause another independent landing impact");
var day=World();double phase=day.DayPhase;Tick(day,360);
Check(Math.Abs(day.DayPhase-phase)<.001 && day.DayNumber==2,"day clock completes one cycle in six simulated minutes");
var food=World();int apples=food.Inventory["apple"];
Check(food.OfferFood(food.Creatures[0].Position,"apple") && food.Inventory["apple"]==apples && food.Foods[^1].Portions==1 && !food.OfferFood(food.Creatures[0].Position,"bogus"),"player food offerings are unlimited and do not consume creature stock");
var work=World();var worker=work.Creatures[0];var tree=work.Props.First(p=>p.Kind=="tree");worker.Position=worker.PreviousPosition=tree.Position;worker.NextDecision=0;
Check(work.DesignateTree(tree.Id),"tree designation accepted");int timber=work.Inventory["timber"];work.Step(.05f);Check(worker.Action!="cut_tree","unassigned Frong receives a work affordance rather than a forced job");var workChoice=work.Capture(worker);worker.PendingRequest=workChoice.RequestId;work.Apply(new(workChoice,new("work",worker.Position,"I choose to gather timber.")));Tick(work,9);
Check(!work.Props.Contains(tree) && work.Inventory["timber"]>timber && !work.DesignatedTrees.Contains(tree.Id),"worker actually cuts designated tree and produces timber");
BuildingState Place(SimulationWorld w,string kind){foreach(var p in w.Terrain.Plots.OrderBy(p=>Vector2.DistanceSquared(p.Center,w.Creatures[0].Position))){var b=w.PlaceBuilding(kind,p.Center);if(b!=null)return b;}throw new Exception("No footprint found");}
var jobs=World();var shop=Place(jobs,"workshop");var crafter=jobs.Creatures[0];crafter.Position=crafter.PreviousPosition=shop.Center;
Check(jobs.AssignWorker(shop.Id,crafter.Id,"crafter") && jobs.SetWorkshopRecipe(shop.Id,"fishing_rod"),"workshop job and recipe commands validate");int rods=jobs.Inventory["fishing_rod"];Tick(jobs,9);
Check(jobs.Inventory["fishing_rod"]>rods && jobs.Inventory["timber"]<60,"workshop consumes materials and crafts requested item");
var restaurant=Place(jobs,"restaurant");var fisher=jobs.Creatures[1];var shore=jobs.Terrain.Plots.Select(p=>p.Center).First(p=>jobs.CanWalk(p) && new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Any(d=>jobs.Terrain.IsWater(p+d)));
fisher.Position=fisher.PreviousPosition=shore;
Check(jobs.AssignWorker(restaurant.Id,fisher.Id,"both"),"restaurant accepts a combined fisher and cook employee");Tick(jobs,7);
Check(restaurant.Stock.GetValueOrDefault("raw_fish")==1 && fisher.Action=="cook","one employee catches fish then switches to cooking");
fisher.Position=fisher.PreviousPosition=restaurant.Center;Tick(jobs,6);
Check(restaurant.Stock.GetValueOrDefault("meals_served")>=1 && jobs.Foods.Any(f=>f.Kind=="cooked_fish") && fisher.Action=="fish","restaurant cooks caught fish and switches employee back to fishing");
fisher.Position=fisher.PreviousPosition=shore;fisher.WorkProgress=0;fisher.Route.Clear();Tick(jobs,7);
int mealsBeforeOffer=restaurant.Stock.GetValueOrDefault("meals_served");
Check(jobs.OfferFood(restaurant.Center,"raw_fish") && jobs.Inventory.GetValueOrDefault("raw_fish")==1 && restaurant.Stock.GetValueOrDefault("raw_fish")==1,"creative player fish offering leaves finite restaurant fish ownership unchanged");
fisher.Position=fisher.PreviousPosition=restaurant.Center;fisher.WorkProgress=0;fisher.Route.Clear();Tick(jobs,6);
Check(restaurant.Stock.GetValueOrDefault("meals_served")==mealsBeforeOffer+1&&restaurant.Stock.GetValueOrDefault("raw_fish")==0,"cook consumes its own caught fish separately from creative player offerings");
var home=Place(jobs,"house");jobs.AssignHouse(home.Id,crafter.Id);while(!jobs.IsNight)jobs.Step(.05f);crafter.Position=crafter.PreviousPosition=home.Center;crafter.Action="wait";crafter.Energy=50;Tick(jobs,1);
Check(crafter.Action=="sleep" && crafter.HomeId==home.Id,"resident goes home and sleeps at night");
var social=World();var first=social.Creatures[0];var second=social.Creatures[1];first.FaceTarget=second.Position;var context=social.Capture(first);first.PendingRequest=context.RequestId;
Check(social.Apply(new(context,new("speak",first.Position,"Greeting",second.Id,"Hello friend, I found berries."))) && first.ConversationPartnerId==second.Id,"validated speech begins a two creature conversation");
Tick(social,2);Check(social.Conversations.Single().Phase=="talk" && first.FaceTarget!=null && second.FaceTarget!=null,"participants rendezvous and face one another");
ConversationFixture.UntilReady(social,social.Conversations.Single());var turn=social.Capture(second);second.PendingRequest=turn.RequestId;
Check(turn.ConversationMode && social.Apply(new(turn,new("speak",second.Position,"Reply",first.Id,"Thank you, I will look near the trees."))),"conversation turn accepts partner reply");
var mid=JsonSerializer.Deserialize<GameplaySnapshot>(JsonSerializer.Serialize(social.CaptureGameplay()))!;
var saved=Fronglet.Simulation.WorldSnapshots.Capture(social);var restored=Fronglet.Simulation.WorldSnapshots.Restore(saved);
Check(restored.Conversations.Count==1 && restored.Conversations[0].Lines.Count==2 && restored.Creatures[0].FaceTarget!=null,"save roundtrip preserves active conversation and facing state");
long revision=social.SaveRevision;ConversationFixture.UntilReady(social,social.Conversations.Single());Tick(social,21);
Check(social.Conversations.Count==0 && first.ConversationPartnerId==null && second.ConversationPartnerId==null && first.Memories[^1].Text.Contains("Thank you") && second.Memories[^1].Text.Contains("berries") && first.Relationships[second.Id]>51 && social.SaveRevision>revision,"finished conversation stores both perspectives, updates bonds and requests save");
var deadRestored=WorldSnapshots.Restore(WorldSnapshots.Capture(crush));
Check(deadRestored.Creatures.All(f=>f.IsDead && f.DeathCause=="crushed") && deadRestored.BloodMarks.Count>0,"corpse causes and blood persist through save");
Check(LocalModelSetup.UsesManagedEndpoint("http://127.0.0.1:1244/v1/") && !LocalModelSetup.UsesManagedEndpoint("http://127.0.0.1:1245/v1") && !LocalModelSetup.UsesManagedEndpoint("https://127.0.0.1:1244/v1") && !LocalModelSetup.UsesManagedEndpoint("http://localhost:1244/v1"),"automatic CLI loading is restricted to the known exact local endpoint");
var loadedIds=LocalModelSetup.ParseLoadedIdentifiers("[{\"identifier\":\"chosen-id\",\"modelKey\":\"other-model\"},{\"identifier\":\"unrelated\"}]");
Check(loadedIds.SetEquals(new[]{"chosen-id","unrelated"}) && !loadedIds.Contains("other-model") && !loadedIds.Contains("CHOSEN-ID"),"loaded model parser uses exact runtime identifiers and ignores model key aliases");
bool invalidLoadedList=false;try{LocalModelSetup.ParseLoadedIdentifiers("{\"identifier\":\"chosen-id\"}");}catch(InvalidDataException){invalidLoadedList=true;}
Check(invalidLoadedList && LocalModelSetup.ParseLoadedIdentifiers("[]").Count==0,"loaded model parser accepts an empty host and rejects malformed list structure");
}
}
