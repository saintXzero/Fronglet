using System.Numerics;

namespace Fronglet.Simulation;

public sealed class BuildingState(Guid id,string kind,Vector2 position)
{
    public Guid Id { get; } = id;
    public string Kind { get; } = kind;
    public Vector2 Position { get; } = position;
    public int WidthPlots { get; } = 3;
    public int HeightPlots { get; } = 3;
    public Guid? ResidentId { get; internal set; }
    public List<Guid> WorkerIds { get; } = [];
    public Dictionary<string,int> Stock { get; } = [];
    public string Recipe { get; internal set; } = "axe";
    public float Progress { get; internal set; }
    public Vector2 Center => Position + new Vector2(20,20);
}

public sealed record BloodMark(Vector2 Position,string Cause,double Time);
public sealed record ConversationLine(Guid SpeakerId,string Text,double Time);
public sealed class ConversationState(Guid id,Guid first,Guid second,double started)
{
    public Guid Id { get; }=id;
    public Guid FirstId { get; }=first;
    public Guid SecondId { get; }=second;
    public double Started { get; }=started;
    public string Phase { get; internal set; }="approach";
    public Guid NextSpeakerId { get; internal set; }=second;
    public double NextTurnAt { get; internal set; }
    public double EndAt { get; internal set; }
    public List<ConversationLine> Lines { get; }=[];
    internal string Opening { get; set; }="";
    public bool Contains(Guid id)=>FirstId==id || SecondId==id;
}

public sealed record FrongGameplaySave(Guid Id,bool IsDead,string DeathCause,float Bleeding,Guid? ConversationPartnerId,float? FaceX,float? FaceY,Guid? HomeId,Guid? WorkplaceId,string WorkRole,string Tool,float WorkProgress,Guid? ActiveTreeId);
public sealed record BuildingGameplaySave(Guid Id,string Kind,float X,float Y,Guid? ResidentId,List<Guid> WorkerIds,Dictionary<string,int> Stock,string Recipe,float Progress);
public sealed record BloodGameplaySave(float X,float Y,string Cause,double Time);
public sealed record ConversationGameplaySave(Guid Id,Guid FirstId,Guid SecondId,double Started,string Phase,Guid NextSpeakerId,double NextTurnAt,double EndAt,List<ConversationLine> Lines,string Opening);
public sealed record GameplaySnapshot(int Version,List<FrongGameplaySave> Frongs,List<BuildingGameplaySave> Buildings,Dictionary<string,int> Inventory,List<Guid> DesignatedTrees,List<BloodGameplaySave> BloodMarks,List<ConversationGameplaySave> Conversations,long SaveRevision);

public sealed partial class SimulationWorld
{
    public static readonly string[] FoodTypes=["apple","berries","mushroom","bread","raw_fish","cooked_fish","stew"];
    public static readonly string[] BuildingKinds=["house","workshop","restaurant"];
    public static readonly string[] WorkshopRecipes=["axe","weapon","fishing_rod"];
    public List<BuildingState> Buildings { get; }=[];
    public Dictionary<string,int> Inventory { get; }=new() { ["timber"]=60,["stone"]=30,["axe"]=1,["fishing_rod"]=1,["weapon"]=0,["apple"]=12,["berries"]=12,["mushroom"]=6,["bread"]=6,["raw_fish"]=0,["cooked_fish"]=0 };
    public HashSet<Guid> DesignatedTrees { get; }=[];
    public List<BloodMark> BloodMarks { get; }=[];
    public List<ConversationState> Conversations { get; }=[];
    public long SaveRevision { get; private set; }
    public double DayPhase=>(Time+120)%360/360;
    public int DayNumber=>1+(int)((Time+120)/360);
    public bool IsNight=>DayPhase<.22 || DayPhase>.78;
    public int ClockMinutes=>(int)(DayPhase*1440);
    private Vector2[] _shore=[];
    private int _shorePlotCount;
    private readonly HashSet<Guid> _resolvedStoneDrops=[];

    public static float FoodNutrition(string kind)=>kind switch {"berries"=>18,"mushroom"=>26,"bread"=>30,"raw_fish"=>16,"cooked_fish"=>36,"stew"=>42,_=>24};
    public bool OfferFood(Vector2 position,string kind)
    {
        if(!FoodTypes.Contains(kind) || Inventory.GetValueOrDefault(kind)<=0 || !PlaceFood(position,kind))return false;
        if(kind=="raw_fish" && Buildings.FirstOrDefault(b=>b.Stock.GetValueOrDefault("raw_fish")>0) is {} restaurant)restaurant.Stock["raw_fish"]--;
        Inventory[kind]--;Foods[^1].Portions=1;SaveRevision++;return true;
    }
    public static int BuildingTimberCost(string kind)=>kind switch {"house"=>8,"workshop"=>12,"restaurant"=>10,_=>int.MaxValue};
    public static IReadOnlyDictionary<string,int> RecipeCost(string recipe)=>recipe switch
    {
        "axe"=>new Dictionary<string,int>{{"timber",4},{"stone",1}},
        "weapon"=>new Dictionary<string,int>{{"timber",5},{"stone",2}},
        "fishing_rod"=>new Dictionary<string,int>{{"timber",3}},
        _=>new Dictionary<string,int>{{"invalid",int.MaxValue}}
    };

    public bool Stab(Guid creatureId)
    {
        var victim=Creatures.Find(f=>f.Id==creatureId && !f.IsDead && !f.Held);
        if(victim==null)return false;
        EndConversationFor(victim.Id,"ended when I was hurt");
        victim.Health=Math.Max(0,victim.Health-28);victim.Bleeding=Math.Min(12,victim.Bleeding+3.5f);
        victim.PendingRequest=null;victim.Revision++;victim.Route.Clear();victim.Action="wait";victim.Velocity=Vector2.Zero;
        victim.LastIntent="I was stabbed. I am bleeding and afraid.";
        victim.Memories.Add(new(Time,Guid.Empty,"The observer stabbed me. I was hurt and frightened."));
        TrimMemories(victim);BloodMarks.Add(new(victim.Position,"stabbed",Time));if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);
        if(victim.Health<=0)Kill(victim,"stabbed");
        SaveRevision++;return true;
    }

    /// <summary>Called once by the renderer when a physically dropped stone reaches the ground.</summary>
    public int ResolveStoneImpact(Guid stoneId,float dropHeight)
    {
        var stone=Props.Find(p=>p.Id==stoneId && p.Kind=="rock" && !p.Held);
        if(stone==null || !float.IsFinite(dropHeight) || dropHeight<12 || !_resolvedStoneDrops.Add(stoneId))return 0;
        int killed=0;
        foreach(var victim in Creatures.Where(f=>!f.IsDead && !f.Held && (PlotTerrain.At(f.Position)==PlotTerrain.At(stone.Position) || Vector2.DistanceSquared(f.Position,stone.Position)<11*11)).ToArray())
        {Kill(victim,"crushed");killed++;}
        return killed;
    }

    private void Kill(Frong victim,string cause)
    {
        if(victim.IsDead)return;
        EndConversationFor(victim.Id,"ended when my companion was lost");
        victim.IsDead=true;victim.Health=0;victim.DeathCause=cause;victim.Bleeding=0;victim.Action="dead";
        victim.Held=false;victim.Velocity=Vector2.Zero;victim.Route.Clear();victim.PendingRequest=null;victim.Revision++;
        victim.ConversationPartnerId=null;victim.FaceTarget=null;victim.LastIntent=cause=="crushed"?"Crushed beneath a falling stone.":"Died from stab wounds and bleeding.";
        victim.WorkProgress=0;victim.ActiveTreeId=null;
        foreach(var building in Buildings){building.WorkerIds.Remove(victim.Id);if(building.ResidentId==victim.Id)building.ResidentId=null;}
        BloodMarks.Add(new(victim.Position,cause,Time));if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);
        foreach(var witness in Creatures.Where(f=>f.Id!=victim.Id && !f.IsDead && Vector2.DistanceSquared(f.Position,victim.Position)<110*110))
        { witness.Memories.Add(new(Time,victim.Id,"I saw "+victim.Name+" die. I felt frightened."));TrimMemories(witness); }
        SaveRevision++;
    }

    public bool DesignateTree(Guid id)
    {
        if(!Props.Any(p=>p.Id==id && p.Kind=="tree"))return false;
        if(!DesignatedTrees.Add(id))DesignatedTrees.Remove(id);
        SaveRevision++;return true;
    }

    public bool CanPlaceBuilding(string kind,Vector2 requested)
    {
        if(!BuildingKinds.Contains(kind) || !float.IsFinite(requested.X) || !float.IsFinite(requested.Y))return false;
        Plot anchor=PlotTerrain.At(requested);int cost=BuildingTimberCost(kind);
        if(Inventory.GetValueOrDefault("timber")<cost)return false;
        var plots=Enumerable.Range(0,3).SelectMany(x=>Enumerable.Range(0,3).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
        return !plots.Any(p=>!CanWalk(p.Center)) && !Buildings.Any(b=>BuildingPlots(b).Overlaps(plots)) && !Props.Any(p=>p.Kind=="rock" && plots.Contains(PlotTerrain.At(p.Position)));
    }
    public BuildingState? PlaceBuilding(string kind,Vector2 requested)
    {
        if(!CanPlaceBuilding(kind,requested))return null;
        Plot anchor=PlotTerrain.At(requested);int cost=BuildingTimberCost(kind);
        var plots=Enumerable.Range(0,3).SelectMany(x=>Enumerable.Range(0,3).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
        Inventory["timber"]-=cost;
        foreach(var removed in Props.Where(p=>plots.Contains(PlotTerrain.At(p.Position))).ToArray()){Props.Remove(removed);DesignatedTrees.Remove(removed.Id);}
        var building=new BuildingState(Guid.NewGuid(),kind,anchor.Center);Buildings.Add(building);SaveRevision++;return building;
    }

    private static HashSet<Plot> BuildingPlots(BuildingState building)
    {
        var anchor=PlotTerrain.At(building.Position);
        return Enumerable.Range(0,building.WidthPlots).SelectMany(x=>Enumerable.Range(0,building.HeightPlots).Select(y=>new Plot(anchor.X+x,anchor.Y+y))).ToHashSet();
    }

    public bool AssignHouse(Guid buildingId,Guid creatureId)
    {
        var home=Buildings.Find(b=>b.Id==buildingId && b.Kind=="house");var f=Creatures.Find(c=>c.Id==creatureId && !c.IsDead);
        if(home==null || f==null)return false;
        foreach(var old in Buildings.Where(b=>b.ResidentId==f.Id))old.ResidentId=null;
        if(home.ResidentId is {} previous && Creatures.Find(c=>c.Id==previous) is {} oldResident)oldResident.HomeId=null;
        home.ResidentId=f.Id;f.HomeId=home.Id;SaveRevision++;return true;
    }

    public bool AssignWorker(Guid buildingId,Guid creatureId,string role)
    {
        var building=Buildings.Find(b=>b.Id==buildingId && b.Kind is "workshop" or "restaurant");var f=Creatures.Find(c=>c.Id==creatureId && !c.IsDead && !c.Held);
        if(building==null || f==null)return false;
        role=role.ToLowerInvariant();
        if(building.Kind=="workshop") {if(role is not ("craft" or "crafter" or "worker"))return false;role="craft";}
        else {if(role=="fisher_cook" || role=="worker")role="both";if(role is not ("fisher" or "cook" or "both"))return false;}
        EndConversationFor(f.Id,"ended because I started work");
        foreach(var old in Buildings)old.WorkerIds.Remove(f.Id);
        building.WorkerIds.Add(f.Id);f.WorkplaceId=building.Id;f.WorkRole=role;f.WorkProgress=0;f.PendingRequest=null;f.Revision++;f.Route.Clear();
        TryStartWork(f);SaveRevision++;return true;
    }

    public bool SetWorkshopRecipe(Guid buildingId,string recipe)
    {
        var building=Buildings.Find(b=>b.Id==buildingId && b.Kind=="workshop");
        if(building==null || !WorkshopRecipes.Contains(recipe))return false;
        building.Recipe=recipe;building.Progress=0;
        foreach(var f in Creatures.Where(f=>f.WorkplaceId==buildingId))f.WorkProgress=0;
        SaveRevision++;return true;
    }

    private bool WorkAvailable(Frong f)=>!f.IsDead && (f.WorkplaceId!=null || DesignatedTrees.Any(id=>Props.Any(p=>p.Id==id)) || Buildings.Any(b=>b.Kind!="house" && b.WorkerIds.Count<(b.Kind=="workshop"?2:3)));
    private static bool IsWorkingAction(string action)=>action is "cut_tree" or "craft" or "work" or "fish" or "cook" or "go_home";
    private bool TryStartHarvest(Frong f)
    {
        var claimed=Creatures.Where(c=>c.Id!=f.Id && !c.IsDead).Select(c=>c.ActiveTreeId).ToHashSet();
        var tree=Props.Where(p=>p.Kind=="tree" && DesignatedTrees.Contains(p.Id) && !claimed.Contains(p.Id)).OrderBy(p=>Vector2.DistanceSquared(p.Position,f.Position)).FirstOrDefault();
        if(tree==null)return false;
        f.ActiveTreeId=tree.Id;f.Action="cut_tree";f.Target=tree.Position;f.Route.Clear();f.WorkProgress=0;
        if(f.Tool!="axe" && Inventory.GetValueOrDefault("axe")>0){Inventory["axe"]--;f.Tool="axe";}
        f.LastIntent="Cutting a designated tree for timber.";return true;
    }
    private bool TryStartWork(Frong f)
    {
        if(f.IsDead || f.Held || f.ConversationPartnerId!=null || (IsNight && f.HomeId!=null))return false;
        var assigned=Buildings.Find(b=>b.Id==f.WorkplaceId);
        if(assigned==null)
        {
            if(TryStartHarvest(f))return true;
            var vacancy=Buildings.Where(b=>b.Kind!="house" && b.WorkerIds.Count<(b.Kind=="workshop"?2:3)).OrderBy(b=>Vector2.DistanceSquared(b.Position,f.Position)).FirstOrDefault();
            if(vacancy==null)return false;
            vacancy.WorkerIds.Add(f.Id);f.WorkplaceId=vacancy.Id;f.WorkRole=vacancy.Kind=="workshop"?"craft":"both";assigned=vacancy;SaveRevision++;
        }
        f.WorkProgress=0;f.Route.Clear();f.ActiveTreeId=null;
        if(assigned.Kind=="workshop")f.Action="craft";
        else f.Action=f.WorkRole=="cook" || (f.WorkRole=="both" && assigned.Stock.GetValueOrDefault("raw_fish")>0)?"cook":"fish";
        f.Target=assigned.Center;f.LastIntent=f.Action=="craft"?"Working at the workshop.":f.Action=="cook"?"Cooking a meal at the restaurant.":"Fishing for the restaurant.";
        return true;
    }

    private bool StepWork(Frong f,float dt)
    {
        if(f.Action=="go_home")
        {
            var home=Buildings.Find(b=>b.Id==f.HomeId);
            if(home==null){Finish(f);return true;}
            if(MoveTo(f,home.Center,dt)){f.Action="sleep";f.Velocity=Vector2.Zero;f.Route.Clear();f.LastIntent="Sleeping in my own home.";}
            return true;
        }
        if(!IsWorkingAction(f.Action))
        {
            if(f.Action=="wait" && f.PendingRequest==null && f.Hunger<60 && f.Energy>30 && Time>=f.NextDecision && !(IsNight && f.HomeId!=null))TryStartWork(f);
            else return false;
            if(!IsWorkingAction(f.Action))return false;
        }
        if((IsNight && f.HomeId!=null) || f.Energy<15 || f.Hunger>70)
        {
            f.WorkProgress=0;f.ActiveTreeId=null;f.Route.Clear();
            if(IsNight && f.HomeId!=null)StartHomeRest(f);else{Finish(f);f.NextDecision=Time+.5;}
            return true;
        }
        if(f.Action=="cut_tree")
        {
            var tree=Props.Find(p=>p.Id==f.ActiveTreeId && DesignatedTrees.Contains(p.Id));
            if(tree==null){f.ActiveTreeId=null;Finish(f);return true;}
            if(!MoveTo(f,tree.Position,dt))return true;
            f.FaceTarget=tree.Position;f.WorkProgress+=dt;f.Energy=Math.Max(0,f.Energy-dt*.35f);
            if(f.WorkProgress>=(f.Tool=="axe"?7:14))
            {
                Props.Remove(tree);DesignatedTrees.Remove(tree.Id);Inventory["timber"]=Inventory.GetValueOrDefault("timber")+(f.Tool=="axe"?10:6);
                f.LastIntent="Gathered timber from the tree.";f.ActiveTreeId=null;f.WorkProgress=0;SaveRevision++;Finish(f);
            }
            return true;
        }
        var workplace=Buildings.Find(b=>b.Id==f.WorkplaceId && b.WorkerIds.Contains(f.Id));
        if(workplace==null){f.WorkplaceId=null;f.WorkRole="";Finish(f);return true;}
        if(f.Action=="fish")
        {
            if(f.Tool!="fishing_rod")
            {
                if(Inventory.GetValueOrDefault("fishing_rod")<=0){f.LastIntent="Waiting for a fishing rod from the workshop.";return true;}
                Inventory["fishing_rod"]--;f.Tool="fishing_rod";
            }
            var shore=NearestShore(f.Position);
            if(shore==null){f.LastIntent="I cannot find a reachable fishing shore.";return true;}
            if(!MoveTo(f,shore.Value,dt))return true;
            f.FaceTarget=WaterDirection(shore.Value);f.WorkProgress+=dt;
            if(f.WorkProgress>=6)
            {
                Inventory["raw_fish"]=Inventory.GetValueOrDefault("raw_fish")+1;workplace.Stock["raw_fish"]=workplace.Stock.GetValueOrDefault("raw_fish")+1;
                f.WorkProgress=0;SaveRevision++;
                if(f.WorkRole=="both"){f.Action="cook";f.Route.Clear();}
            }
            return true;
        }
        if(!MoveTo(f,workplace.Center,dt))return true;
        f.FaceTarget=workplace.Position;
        if(f.Action=="cook")
        {
            if(workplace.Stock.GetValueOrDefault("raw_fish")<=0 || Inventory.GetValueOrDefault("raw_fish")<=0)
            {
                f.WorkProgress=0;f.LastIntent="Waiting for fish to cook.";
                if(f.WorkRole=="both"){f.Action="fish";f.Route.Clear();}
                return true;
            }
            if(Foods.Count(food=>food.Portions>0)>=200){f.LastIntent="The serving tables are full. Waiting for diners.";return true;}
            f.WorkProgress+=dt;workplace.Progress=f.WorkProgress/5;
            if(f.WorkProgress>=5)
            {
                workplace.Stock["raw_fish"]--;Inventory["raw_fish"]=Math.Max(0,Inventory.GetValueOrDefault("raw_fish")-1);
                var meal=new Food(Foods.Count,FindLand(workplace.Center+new Vector2(0,30)),"cooked_fish"){Portions=1};Foods.Add(meal);
                workplace.Stock["meals_served"]=workplace.Stock.GetValueOrDefault("meals_served")+1;
                f.WorkProgress=0;workplace.Progress=0;SaveRevision++;
                if(f.WorkRole=="both"){f.Action="fish";f.Route.Clear();}
            }
            return true;
        }
        if(f.Action is "craft" or "work")
        {
            var cost=RecipeCost(workplace.Recipe);
            if(cost.Any(kv=>Inventory.GetValueOrDefault(kv.Key)<kv.Value))
            {f.LastIntent="The workshop needs more materials.";f.WorkProgress=0;TryStartHarvest(f);return true;}
            f.WorkProgress+=dt;workplace.Progress=f.WorkProgress/8;
            if(f.WorkProgress>=8)
            {
                foreach(var item in cost)Inventory[item.Key]-=item.Value;
                Inventory[workplace.Recipe]=Inventory.GetValueOrDefault(workplace.Recipe)+1;workplace.Stock[workplace.Recipe]=workplace.Stock.GetValueOrDefault(workplace.Recipe)+1;
                f.WorkProgress=0;workplace.Progress=0;SaveRevision++;
            }
            return true;
        }
        return true;
    }

    private void StartHomeRest(Frong f)
    {f.Action="go_home";f.WorkProgress=0;f.ActiveTreeId=null;f.Route.Clear();f.LastIntent="Going home for the night.";}

    private bool MoveTo(Frong f,Vector2 target,float dt)
    {
        if(Vector2.DistanceSquared(f.Position,target)<6*6){f.Velocity=Vector2.Zero;f.Route.Clear();return true;}
        if(Vector2.DistanceSquared(f.Target,target)>1 || f.Route.Count==0){f.Target=target;f.Route.Clear();f.Route.AddRange(Navigation.Route(this,f.Position,target));}
        while(f.Route.Count>0 && Vector2.DistanceSquared(f.Position,f.Route[0])<2*2)f.Route.RemoveAt(0);
        if(f.Route.Count==0)return false;
        var waypoint=f.Route[0];float distance=Vector2.Distance(f.Position,waypoint);
        var desired=Vector2.Normalize(waypoint-f.Position)*Math.Min(32,MathF.Sqrt(220*distance));
        f.Velocity=Vector2.Lerp(f.Velocity,desired,1-MathF.Exp(-dt*9));
        var next=f.Position+Vector2.Normalize(f.Velocity)*Math.Min(distance,f.Velocity.Length()*dt);
        if(CanWalk(next))f.Position=next;else{f.Route.Clear();f.Velocity=Vector2.Zero;}
        return false;
    }
    private Vector2? NearestShore(Vector2 from)
    {
        if(_shorePlotCount!=Terrain.Plots.Count)
        {
            _shorePlotCount=Terrain.Plots.Count;
            _shore=Terrain.Plots.Select(p=>p.Center).Where(p=>CanWalk(p) && new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Any(d=>Terrain.IsWater(p+d))).ToArray();
        }
        return _shore.Length==0?null:_shore.MinBy(p=>Vector2.DistanceSquared(p,from));
    }
    private Vector2 WaterDirection(Vector2 shore)=>new[]{new Vector2(20,0),new(0,20),new(-20,0),new(0,-20)}.Where(d=>Terrain.IsWater(shore+d)).Select(d=>shore+d).FirstOrDefault(shore);

    private void BeginConversation(Frong first,Frong second,string opening)
    {
        var session=new ConversationState(Guid.NewGuid(),first.Id,second.Id,Time){Opening=opening,NextTurnAt=Time+2,EndAt=Time+32};
        Conversations.Add(session);
        first.ConversationPartnerId=second.Id;second.ConversationPartnerId=first.Id;
        first.Action=second.Action="converse";first.WorkProgress=second.WorkProgress=0;first.ActiveTreeId=second.ActiveTreeId=null;
        first.Route.Clear();second.Route.Clear();first.PendingRequest=second.PendingRequest=null;
        first.Revision++;second.Revision++;first.NextSocialTime=second.NextSocialTime=Time+35;
        first.FaceTarget=second.Position;second.FaceTarget=first.Position;
        Remember(first,second,"I greeted "+second.Name+": "+opening);
        Remember(second,first,"I heard "+first.Name+" greet me: "+opening);
        SayInSession(first,session,opening);
        SaveRevision++;
    }
    private void StepConversations(float dt)
    {
        foreach(var session in Conversations.ToArray())
        {
            var first=Creatures.Find(f=>f.Id==session.FirstId);var second=Creatures.Find(f=>f.Id==session.SecondId);
            if(first==null || second==null || first.IsDead || second.IsDead || first.Held || second.Held){EndConversation(session,"was interrupted");continue;}
            first.FaceTarget=second.Position;second.FaceTarget=first.Position;
            if(session.Phase=="approach")
            {
                if(Vector2.Distance(first.Position,second.Position)>34)
                {
                    var mid=(first.Position+second.Position)*.5f;var direction=Vector2.Normalize(second.Position-first.Position);
                    MoveTo(first,FindLand(mid-direction*11),dt);MoveTo(second,FindLand(mid+direction*11),dt);
                    if(Time-session.Started>12)EndConversation(session,"could not find a comfortable meeting place");
                    continue;
                }
                session.Phase="talk";session.EndAt=Time+20;session.NextSpeakerId=second.Id;session.NextTurnAt=Time+2.5;
                first.Route.Clear();second.Route.Clear();first.Velocity=second.Velocity=Vector2.Zero;
            }
            if(Time>=session.EndAt || session.Lines.Count>=6 || first.Hunger>85 || second.Hunger>85)EndConversation(session,"finished and parted ways");
        }
    }
    private bool ApplyConversationSpeech(Frong speaker,Fronglet.Inference.Decision decision)
    {
        var session=Conversations.Find(c=>c.Contains(speaker.Id));
        if(session==null || session.Phase!="talk" || session.NextSpeakerId!=speaker.Id || decision.Action!="speak" || decision.RecipientId!=speaker.ConversationPartnerId || decision.Message is not {Length:>0 and <=120})
        {RejectedActions++;return false;}
        SayInSession(speaker,session,decision.Message);speaker.Revision++;
        session.NextSpeakerId=speaker.Id==session.FirstId?session.SecondId:session.FirstId;session.NextTurnAt=Time+2.5;
        return true;
    }
    private void SayInSession(Frong speaker,ConversationState session,string speech)
    {speaker.LastSpeech=speech;speaker.SpeechUntil=Time+4.5;speaker.Action="converse";session.Lines.Add(new(speaker.Id,speech,Time));}
    private void EndConversationFor(Guid id,string reason)
    {var session=Conversations.Find(c=>c.Contains(id));if(session!=null)EndConversation(session,reason);}
    private void EndConversation(ConversationState session,string reason)
    {
        if(!Conversations.Remove(session))return;
        var first=Creatures.Find(f=>f.Id==session.FirstId);var second=Creatures.Find(f=>f.Id==session.SecondId);
        foreach(var pair in new[]{(Self:first,Other:second),(Self:second,Other:first)})
        {
            if(pair.Self is not {} self || pair.Other is not {} other)continue;
            string mine=session.Lines.FirstOrDefault(l=>l.SpeakerId==self.Id)?.Text??"I listened";
            string theirs=session.Lines.LastOrDefault(l=>l.SpeakerId==other.Id)?.Text??"we exchanged greetings";
            string memory=$"I talked with {other.Name}. I said: {mine}. They told me: {theirs}. Our conversation {reason}.";
            self.Memories.Add(new(Time,other.Id,memory));TrimMemories(self);
            int delta=SessionTone(theirs)+ (self.Hunger>70?-1:1);
            self.Relationships[other.Id]=Math.Clamp(self.Relationships.GetValueOrDefault(other.Id,50)+delta,0,100);
            self.ConversationPartnerId=null;self.FaceTarget=null;self.PendingRequest=null;self.Revision++;self.NextSocialTime=Time+25;
            if(!self.IsDead && !self.Held)
            {
                var away=self.Position-other.Position;if(away.LengthSquared()<1)away=self.Id==session.FirstId?Vector2.UnitX:-Vector2.UnitX;
                var target=FindLand(self.Position+Vector2.Normalize(away)*65);
                self.Target=target;self.Route.Clear();self.Route.AddRange(Navigation.Route(this,self.Position,target));self.Action="explore";self.NextDecision=Time+3;self.LastIntent="Leaving the conversation to continue my day.";
            }
        }
        SaveRevision++;
    }
    private static int SessionTone(string text)
    {
        string lower=text.ToLowerInvariant();
        if(new[]{"hate","stupid","idiot","go away","angry"}.Any(lower.Contains))return -3;
        if(new[]{"friend","thank","hello","help","nice","good"}.Any(lower.Contains))return 2;
        return 1;
    }
    private static void TrimMemories(Frong f){while(f.Memories.Count>32)f.Memories.RemoveAt(0);}

    public GameplaySnapshot CaptureGameplay()=>new(1,
        Creatures.Select(f=>new FrongGameplaySave(f.Id,f.IsDead,f.DeathCause,f.Bleeding,f.ConversationPartnerId,f.FaceTarget?.X,f.FaceTarget?.Y,f.HomeId,f.WorkplaceId,f.WorkRole,f.Tool,f.WorkProgress,f.ActiveTreeId)).ToList(),
        Buildings.Select(b=>new BuildingGameplaySave(b.Id,b.Kind,b.Position.X,b.Position.Y,b.ResidentId,b.WorkerIds.ToList(),new(b.Stock),b.Recipe,b.Progress)).ToList(),new(Inventory),DesignatedTrees.ToList(),
        BloodMarks.Select(b=>new BloodGameplaySave(b.Position.X,b.Position.Y,b.Cause,b.Time)).ToList(),
        Conversations.Select(c=>new ConversationGameplaySave(c.Id,c.FirstId,c.SecondId,c.Started,c.Phase,c.NextSpeakerId,c.NextTurnAt,c.EndAt,c.Lines.ToList(),c.Opening)).ToList(),SaveRevision);

    public void RestoreGameplay(GameplaySnapshot snapshot)
    {
        if(snapshot==null || snapshot.Version!=1 || snapshot.Buildings==null || snapshot.Frongs==null || snapshot.BloodMarks==null || snapshot.Conversations==null || snapshot.Inventory==null || snapshot.DesignatedTrees==null || snapshot.Buildings.Count>1000 || snapshot.Frongs.Count>10000 || snapshot.BloodMarks.Count>256 || snapshot.Conversations.Count>500 || snapshot.SaveRevision<0 || snapshot.Inventory.Any(kv=>kv.Value<0 || kv.Value>1000000))throw new InvalidDataException("Invalid gameplay snapshot.");
        Inventory.Clear();foreach(var item in snapshot.Inventory)Inventory[item.Key]=item.Value;
        Buildings.Clear();
        foreach(var b in snapshot.Buildings)
        {
            if(b==null || b.WorkerIds==null || b.Stock==null || !BuildingKinds.Contains(b.Kind) || !CanWalk(new(b.X,b.Y)) || !float.IsFinite(b.Progress))throw new InvalidDataException("Invalid building snapshot.");
            var building=new BuildingState(b.Id,b.Kind,new(b.X,b.Y)){ResidentId=b.ResidentId,Recipe=WorkshopRecipes.Contains(b.Recipe)?b.Recipe:"axe",Progress=b.Progress};
            building.WorkerIds.AddRange(b.WorkerIds.Where(id=>Creatures.Any(f=>f.Id==id)));foreach(var stock in b.Stock){if(stock.Value<0)throw new InvalidDataException("Invalid stock.");building.Stock[stock.Key]=stock.Value;}Buildings.Add(building);
        }
        DesignatedTrees.Clear();foreach(var id in snapshot.DesignatedTrees)if(Props.Any(p=>p.Id==id && p.Kind=="tree"))DesignatedTrees.Add(id);
        foreach(var extra in snapshot.Frongs)
        {
            if(extra==null)throw new InvalidDataException("Invalid creature gameplay state.");
            var f=Creatures.Find(c=>c.Id==extra.Id);if(f==null)continue;
            if(!float.IsFinite(extra.Bleeding) || extra.Bleeding is <0 or >12 || !float.IsFinite(extra.WorkProgress) || extra.WorkProgress<0 || (extra.IsDead && extra.DeathCause is not ("crushed" or "stabbed")))throw new InvalidDataException("Invalid creature gameplay state.");
            f.IsDead=extra.IsDead;f.DeathCause=extra.DeathCause;f.Bleeding=extra.Bleeding;f.ConversationPartnerId=extra.ConversationPartnerId;
            f.FaceTarget=extra.FaceX.HasValue && extra.FaceY.HasValue && float.IsFinite(extra.FaceX.Value) && float.IsFinite(extra.FaceY.Value)?new(extra.FaceX.Value,extra.FaceY.Value):null;
            f.HomeId=Buildings.Any(b=>b.Id==extra.HomeId && b.Kind=="house")?extra.HomeId:null;f.WorkplaceId=Buildings.Any(b=>b.Id==extra.WorkplaceId)?extra.WorkplaceId:null;
            f.WorkRole=extra.WorkRole;f.Tool=extra.Tool;f.WorkProgress=extra.WorkProgress;f.ActiveTreeId=Props.Any(p=>p.Id==extra.ActiveTreeId)?extra.ActiveTreeId:null;
            if(f.IsDead){f.Health=0;f.Action="dead";f.Velocity=Vector2.Zero;f.Held=false;f.Route.Clear();f.PendingRequest=null;}
        }
        BloodMarks.Clear();foreach(var b in snapshot.BloodMarks)if(b!=null && float.IsFinite(b.X) && float.IsFinite(b.Y) && double.IsFinite(b.Time))BloodMarks.Add(new(new(b.X,b.Y),b.Cause,b.Time));
        Conversations.Clear();
        foreach(var c in snapshot.Conversations)
        {
            if(c==null || c.Lines==null)throw new InvalidDataException("Invalid conversation snapshot.");
            var first=Creatures.Find(f=>f.Id==c.FirstId && !f.IsDead);var second=Creatures.Find(f=>f.Id==c.SecondId && !f.IsDead);
            if(first==null || second==null || first.Id==second.Id || Conversations.Any(session=>session.Contains(first.Id) || session.Contains(second.Id)) || c.Phase is not ("approach" or "talk") || !double.IsFinite(c.Started) || !double.IsFinite(c.NextTurnAt) || !double.IsFinite(c.EndAt) || (c.NextSpeakerId!=first.Id && c.NextSpeakerId!=second.Id) || c.Opening is not {Length:>0 and <=120} || c.Lines.Count>12 || c.Lines.Any(l=>l==null || !double.IsFinite(l.Time) || l.Text is not {Length:>0 and <=120} || (l.SpeakerId!=first.Id && l.SpeakerId!=second.Id)))continue;
            var session=new ConversationState(c.Id,c.FirstId,c.SecondId,c.Started){Phase=c.Phase,NextSpeakerId=c.NextSpeakerId,NextTurnAt=Math.Max(Time,c.NextTurnAt),EndAt=Math.Max(Time+1,c.EndAt),Opening=c.Opening};session.Lines.AddRange(c.Lines);Conversations.Add(session);
            first.ConversationPartnerId=second.Id;second.ConversationPartnerId=first.Id;first.Action=second.Action="converse";
        }
        foreach(var f in Creatures.Where(f=>f.ConversationPartnerId!=null && !Conversations.Any(c=>c.Contains(f.Id)))){f.ConversationPartnerId=null;f.FaceTarget=null;if(!f.IsDead)f.Action="wait";}
        SaveRevision=snapshot.SaveRevision;
    }
}
