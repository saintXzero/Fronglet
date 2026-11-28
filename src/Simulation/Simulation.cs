using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;

namespace Fronglet.Simulation;

public sealed record WorldSettings
{
    public int Seed { get; init; } = 4317;
    public int PopulationCap { get; init; } = 40;
    public int InitialPopulation { get; init; } = 2;
    public float FixedStepSeconds { get; init; } = .05f;
    public float DecisionIntervalSeconds { get; init; } = 3;
    public int MockConcurrency { get; init; } = 4;
    public string Mode { get; init; } = "mock";
    public int InitialChunkColumns { get; init; } = 3;
    public int InitialChunkRows { get; init; } = 3;
    public int GroundPopulationCap { get; init; } = 40;
    public int SunPopulationCap { get; init; } = 40;
    public int InventorySlots { get; init; } = 6;
    public int MaxConversationParticipants { get; init; } = 5;
    public bool StartWithEgg {get;init;}
    public static WorldSettings Load(string path)
    {
        var settings = JsonSerializer.Deserialize<WorldSettings>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Missing world settings.");
        settings.Validate(); return settings;
    }
    public void Validate()
    {
        var settings = this;
        if(InventorySlots is <1 or >24 || MaxConversationParticipants is <2 or >16)throw new InvalidDataException("Invalid inventory or conversation limits.");
        if(InitialChunkColumns is < 1 or > 8 || InitialChunkRows is < 1 or > 8 || InitialChunkColumns*InitialChunkRows>64 || GroundPopulationCap is < 0 or > 1000 || SunPopulationCap is < 0 or > 1000) throw new InvalidDataException("Invalid initial map size or species population limits.");
        if (settings.PopulationCap is < 1 or > 1000 || settings.InitialPopulation < 1 || settings.InitialPopulation > settings.PopulationCap || !float.IsFinite(settings.FixedStepSeconds) || settings.FixedStepSeconds is < .01f or > 1 || !float.IsFinite(settings.DecisionIntervalSeconds) || settings.DecisionIntervalSeconds < 1 || settings.MockConcurrency is < 1 or > 8 || settings.Mode is not ("mock" or "real"))
            throw new InvalidDataException("Invalid world settings.");
    }
}

public sealed partial class Frong
{
    public Guid Id { get; }
    public string Name { get; }
    public string Species { get; }
    public string ModelProfile { get; }
    public Vector2 Position { get; internal set; }
    public Vector2 PreviousPosition { get; internal set; }
    public Vector2 Velocity { get; internal set; }
    public bool Held { get; internal set; }
    public List<Vector2> Route { get; } = [];
    public Vector2 Target { get; internal set; }
    public float Hunger { get; internal set; } = 30;
    public float Energy { get; internal set; } = 80;
    public float Health { get; internal set; } = 100;
    public string Action { get; internal set; } = "wait";
    public string LastIntent { get; internal set; } = "Taking in a new world.";
    public double NextDecision { get; internal set; }
    public Guid? PendingRequest { get; internal set; }
    public int Revision { get; internal set; }
    public double NextSocialTime { get; internal set; }
    public double ActionUntil { get; internal set; }
    public double SpeechUntil { get; internal set; }
    public string? LastSpeech { get; internal set; }
    public List<MemoryEvent> Memories { get; } = [];
    public Dictionary<Guid, float> Relationships { get; } = [];
    public bool IsDead { get; internal set; }
    public string DeathCause { get; internal set; } = "";
    public float Bleeding { get; internal set; }
    public Guid? ConversationPartnerId { get; internal set; }
    public Vector2? FaceTarget { get; internal set; }
    public Guid? HomeId { get; internal set; }
    public Guid? WorkplaceId { get; internal set; }
    public string WorkRole { get; internal set; } = "";
    public string Tool { get; internal set; } = "";
    public float WorkProgress { get; internal set; }
    public Guid? ActiveTreeId { get; internal set; }
    internal double NextBloodMark { get; set; }
    public Frong(Guid id, string name, string species, Vector2 position)
    { Id = id; Name = name; Species = species; ModelProfile = species + "-default"; Position = PreviousPosition = Target = position; }
}
public sealed record MemoryEvent(double Time, Guid OtherId, string Text);

public sealed class Food(int id, Vector2 position, string kind = "apple")
{
    public int Id { get; } = id;
    public Vector2 Position { get; } = position;
    public float Portions { get; internal set; } = 4;
    public string Kind { get; } = kind;
}

public sealed partial class SimulationWorld
{
    public const int Width = 1120, Height = 760;
    public const int ChunkWidth = 560, ChunkHeight = 380;
    public HashSet<ChunkCoordinate> Chunks { get; } = [];
    public PlotTerrain Terrain { get; }
    public List<WorldProp> Props { get; } = [];
    public int MapWidth => (Chunks.Max(c => c.X) + 1) * ChunkWidth;
    public int MapHeight => (Chunks.Max(c => c.Y) + 1) * ChunkHeight;
    public WorldSettings Settings { get; private set; }
    public List<Frong> Creatures { get; } = [];
    public List<Food> Foods { get; } = [];
    public double Time { get; private set; }
    internal void RestoreTime(double time) => Time = time;
    public int RejectedActions { get; private set; }
    private readonly DeterministicRandom _random;
    public ulong RandomState => _random.State;
    internal void RestoreRandom(ulong state) => _random.State = state;
    public SimulationWorld(WorldSettings settings)
    {
        settings.Validate(); Settings = settings; _random = new DeterministicRandom(unchecked((uint)settings.Seed) + 1UL);
        Terrain=new(settings.Seed);
        for(int cy=0;cy<settings.InitialChunkRows;cy++) for(int cx=0;cx<settings.InitialChunkColumns;cx++) Chunks.Add(new(cx,cy));
        foreach(var chunk in Chunks) Terrain.GenerateChunk(chunk,Chunks);
        for (int i = 0; i < settings.InitialPopulation; i++)
        {
            if(i>=settings.GroundPopulationCap+settings.SunPopulationCap)break;
            string species=i%2==0?"ground":"sun";
            if(Creatures.Count(f=>f.Species==species)>=(species=="ground"?settings.GroundPopulationCap:settings.SunPopulationCap)) species=species=="ground"?"sun":"ground";
            Vector2 spawn = FindLand(new(760 + i % 8 * 30, 490 + i / 8 * 26));
            Creatures.Add(new Frong(Guid.NewGuid(), i == 0 ? "Bii-kru-pi" : i == 1 ? "Wop-tik" : $"Mrr-{i + 1}-bii", species, spawn));
        }
        PlaceFood(new Vector2(370, 320)); PlaceFood(new Vector2(580, 440)); PlaceFood(new Vector2(780, 350));
        PlaceFood(FindLand(new(730,530)),"berries"); PlaceFood(FindLand(new(850,460)),"mushroom"); GenerateProps();InitializeEconomy();InitializeLifecycle();
    }
    public bool CanWalk(Vector2 p) => Terrain.CanWalk(p);
    public Vector2 FindLand(Vector2 near)
    {
        if(CanWalk(near)) return near;
        return Terrain.Plots.Select(p=>p.Center).Where(CanWalk).MinBy(p=>Vector2.DistanceSquared(p,near));
    }
    public void UpdateSpeciesLimits(int ground,int sun)
    {
        var updated=Settings with {GroundPopulationCap=ground,SunPopulationCap=sun};updated.Validate();Settings=updated;
    }
    public void RebuildTerrain(IEnumerable<Plot>? plots=null)
    {
        Terrain.Plots.Clear();
        if(plots!=null) foreach(var plot in plots) Terrain.Plots.Add(plot);
        else foreach(var chunk in Chunks) Terrain.GenerateChunk(chunk,Chunks);
    }
    public void GenerateProps(ChunkCoordinate? onlyChunk=null)
    {
        var existing=Props.Select(p=>PlotTerrain.At(p.Position)).ToHashSet();
        foreach(var tile in Terrain.Plots)
        {
            if(onlyChunk!=null && (tile.X*PlotTerrain.Size/ChunkWidth!=onlyChunk.X || tile.Y*PlotTerrain.Size/ChunkHeight!=onlyChunk.Y))continue;
            if(existing.Contains(tile) || !CanWalk(tile.Center) || Vector2.DistanceSquared(tile.Center,new(790,500))<120*120) continue;
            uint hash=PlotTerrain.Hash(Settings.Seed,tile.X,tile.Y), forest=PlotTerrain.Hash(Settings.Seed,tile.X/6,tile.Y/6);
            string? kind=hash%83==0?"rock":hash%53==0?"bush":forest%5<2 && hash%13==0?"tree":null;
            if(kind==null) continue;
            byte[] id=new byte[16]; BitConverter.GetBytes(hash).CopyTo(id,0);BitConverter.GetBytes(tile.X).CopyTo(id,4);BitConverter.GetBytes(tile.Y).CopyTo(id,8);BitConverter.GetBytes(Settings.Seed).CopyTo(id,12);
            Props.Add(new(new Guid(id),kind,tile));
        }
    }
    public void CancelCognition()
    {
        foreach(var f in Creatures) { f.PendingRequest=null;f.Revision++;f.NextDecision=Time+.5; }
    }
    public bool BeginPickup(Guid id)
    {
        var f=Creatures.Find(c=>c.Id==id);
        if(f!=null) { if(f.IsDead)return false; if(f.ConversationPartnerId!=null) EndConversationFor(f.Id,"interrupted when I was picked up"); f.ObserverDiscomfort=Math.Min(100,f.ObserverDiscomfort+2);PublishEvent("pickup",f.Position,f.Id,.2f,"The observer lifted a Frong.",Guid.Empty);f.Held=true;f.PendingRequest=null;f.Revision++;f.Route.Clear();f.Velocity=Vector2.Zero;f.Action="wait";return true; }
        var prop=Props.Find(p=>p.Id==id && p.Kind=="rock"); if(prop==null)return false;_resolvedStoneDrops.Remove(id);prop.Held=true;return true;
    }
    public Vector2 ReleasePickup(Guid id,Vector2 desired)
    {
        var f=Creatures.Find(c=>c.Id==id);
        if(f!=null) { f.Held=false;var target=CanWalk(desired)?desired:f.Position;f.Position=f.PreviousPosition=f.Target=target;f.Revision++;f.NextDecision=Time+.7;return target; }
        var prop=Props.Find(p=>p.Id==id);
        if(prop==null) return desired;
        var location=PlotTerrain.At(desired).Center;if(CanWalk(location))prop.Position=location;prop.Held=false;PublishEvent("dropped_item",prop.Position,prop.Id,.2f,"The observer dropped a stone.",Guid.Empty);return prop.Position;
    }
    public ChunkCoordinate? Expand(bool east)
    {
        if (Chunks.Count >= 64) return null;
        var candidates = Chunks.Select(c => east ? new ChunkCoordinate(c.X + 1, c.Y) : new(c.X, c.Y + 1)).Where(c => !Chunks.Contains(c)).OrderBy(c => east ? c.X : c.Y).ThenBy(c => east ? c.Y : c.X);
        var added = candidates.First(); Chunks.Add(added); Terrain.GenerateChunk(added,Chunks);
        // Fill only former void at joining coastlines so new land connects without replacing existing plots.
        foreach(var neighbor in new[]{new ChunkCoordinate(added.X-1,added.Y),new(added.X+1,added.Y),new(added.X,added.Y-1),new(added.X,added.Y+1)})
            if(Chunks.Contains(neighbor))Terrain.GenerateChunk(neighbor,Chunks);
        GenerateProps(added);return added;
    }
    public static int ChunkSeed(int seed, int x, int y) => unchecked(seed * 73856093 ^ x * 19349663 ^ y * 83492791);
    public bool PlaceFood(Vector2 position, string kind = "apple")
    {
        if (!CanWalk(position) || !FoodTypes.Contains(kind) || Foods.Count(f => f.Portions > 0) >= 200) return false;
        Foods.Add(new Food(Foods.Count, position,kind)); return true;
    }
    public DecisionContext Capture(Frong creature)
    {
        var food = Foods.Where(f => f.Portions > 0 && Vector2.DistanceSquared(f.Position,creature.Position)<170*170).OrderBy(f => Vector2.DistanceSquared(f.Position, creature.Position)).FirstOrDefault();
        Vector2 target = creature.Position;
        for (int i = 0; i < 12; i++)
        {
            var proposal = creature.Position + new Vector2(_random.Next(-130, 131), _random.Next(-110, 111));
            if (CanWalk(proposal)) { target = proposal; break; }
        }
        var nearby = Creatures.Where(f => f.Id != creature.Id && !f.IsDead && !f.Held && (f.ConversationPartnerId==null || f.ConversationPartnerId==creature.Id) && Vector2.DistanceSquared(f.Position, creature.Position) < 100 * 100).OrderBy(f => Vector2.DistanceSquared(f.Position, creature.Position)).FirstOrDefault();
        if(creature.ConversationPartnerId is {} partnerId) nearby=Creatures.Find(f=>f.Id==partnerId && !f.IsDead);
        var session=Conversations.Find(c=>c.Contains(creature.Id));
        return new(creature.Id, Guid.NewGuid(), creature.Revision, creature.Hunger, creature.Energy, creature.Position, food?.Position, target,
            nearby == null ? null : new PerceivedFrong(nearby.Id, nearby.Name, nearby.Species), Time >= creature.NextSocialTime, creature.Memories.LastOrDefault()?.Text, creature.ModelProfile, creature.Name, creature.Species,
            session?.Phase=="talk", session?.Lines.LastOrDefault()?.Text, WorkAvailable(creature), IsNight,AwarenessSummary(creature),$"Greed {creature.Personality.Greed:0.0}; empathy {creature.Personality.Empathy:0.0}; trust {creature.Personality.Trust:0.0}; mood {creature.Mood:0}; fear {creature.Fear:0}; sadness {creature.Sadness:0}",GetEconomyOptions(creature).Take(6).ToArray(),EconomySummary(creature));
    }
    public bool Apply(DecisionResult response)
    {
        var f = Creatures.Find(c => c.Id == response.Context.CreatureId);
        if (f == null || f.IsDead || f.Held || f.PendingRequest != response.Context.RequestId) return false;
        f.PendingRequest = null;
        if (f.Revision != response.Context.Revision) return false;
        if (response.Error != null) { f.LastIntent = "Cognition request failed (" + response.Error + "). Continuing current action; retrying later."; f.NextDecision = Time + 2;var session=Conversations.Find(c=>c.Contains(f.Id));if(session!=null)session.NextTurnAt=Time+2; return false; }
        var d = response.Decision;
        if(d.Action.StartsWith("item")&&int.TryParse(d.Action[4..],out int choice)&&response.Context.Economy is {} options&&choice>=0&&choice<options.Count)
        {
            bool applied=ApplyEconomyOption(f.Id,options[choice].Key);f.NextDecision=Time+Settings.DecisionIntervalSeconds;if(!applied)RejectedActions++;return applied;
        }
        if(f.ConversationPartnerId!=null)
            return ApplyConversationSpeech(f,d);
        if(d.Action=="work")
        {
            if(!TryStartWork(f)){RejectedActions++;f.NextDecision=Time+1;return false;}
            f.LastIntent=d.Intent;f.Revision++;return true;
        }
        bool valid = d.Action is "wait" or "sleep" || (d.Action is "explore" or "eat" && CanWalk(d.Target));
        if (d.Action == "sleep") valid = f.Energy < 95;
        if (d.Action == "eat") valid &= Foods.Any(food => food.Portions > 0 && Vector2.Distance(food.Position, d.Target) < 2);
        Frong? recipient = null;
        if (d.Action == "speak")
        {
            recipient = Creatures.Find(c => c.Id == d.RecipientId && c.Id != f.Id);
            valid = recipient != null && !recipient.IsDead && !recipient.Held && recipient.ConversationPartnerId==null && Vector2.Distance(recipient.Position, f.Position) < 100 && Time >= f.NextSocialTime && d.Message is { Length: > 0 and <= 120 };
        }
        if (!valid) { RejectedActions++; f.NextDecision = Time + 1; return false; }
        f.Route.Clear();
        if(d.Action is "eat" or "explore")
        {
            var route=Navigation.Route(this,f.Position,d.Target);
            if(route.Count==0) { RejectedActions++;f.NextDecision=Time+1;return false; }
            f.Route.AddRange(route);
        }
        f.Action = d.Action; f.Target = d.Target; f.LastIntent = d.Intent; f.Revision++;
        f.NextDecision = Time + Settings.DecisionIntervalSeconds;
        if (recipient != null)
        {
            BeginConversation(f,recipient,d.Message!);
        }
        return true;
    }
    private void Remember(Frong self, Frong other, string text)
    {
        self.Memories.Add(new(Time, other.Id, text));
        if (self.Memories.Count > 32) self.Memories.RemoveAt(0);
        self.Relationships[other.Id] = Math.Clamp(self.Relationships.GetValueOrDefault(other.Id, 50) + 1, 0, 100);
    }
    public int QueueDecisions(CognitionScheduler scheduler)
    {
        int count = 0;
        foreach (var f in Creatures)
        {
            if(f.IsDead || f.Held)continue;
            var conversation=Conversations.Find(c=>c.Contains(f.Id));
            if(conversation!=null)
            {
                if(conversation.Phase!="talk" || conversation.NextSpeakerId!=f.Id || Time<conversation.NextTurnAt || f.PendingRequest!=null)continue;
                var turn=Capture(f);
                if(scheduler.TryEnqueue(turn)){f.PendingRequest=turn.RequestId;count++;}
                continue;
            }
            if(IsWorkingAction(f.Action))continue;
            if (f.Held || f.PendingRequest != null || f.NextDecision > Time || f.Action == "sleep" || (f.Action == "eat" && f.Hunger > 5) || (f.Action=="explore" && f.Route.Count>0 && f.Hunger<65)) continue;
            var context = Capture(f);
            if (!scheduler.TryEnqueue(context)) break;
            f.PendingRequest = context.RequestId;
            f.NextDecision = Time + Settings.DecisionIntervalSeconds; count++;
        }
        return count;
    }
    public void Step(float dt)
    {
        if (!float.IsFinite(dt) || dt <= 0 || dt > 1) throw new ArgumentOutOfRangeException(nameof(dt));
        Time += dt;
        StepEconomy(dt);
        StepLifecycle(dt);
        StepAwareness(dt);
        foreach(var f in Creatures)f.PreviousPosition=f.Position;
        StepConversations(dt);
        foreach (var f in Creatures)
        {
            if(f.IsDead)continue;
            if(f.Bleeding>0)
            {
                f.Health=Math.Max(0,f.Health-f.Bleeding*dt);
                if(Time>=f.NextBloodMark){BloodMarks.Add(new(f.Position,"stabbed",Time));f.NextBloodMark=Time+2;if(BloodMarks.Count>256)BloodMarks.RemoveAt(0);}
                if(f.Health<=0){Kill(f,"stabbed");continue;}
            }
            if(f.Held) continue;
            f.Hunger = Math.Clamp(f.Hunger + dt * .32f, 0, 100);
            f.Energy = Math.Clamp(f.Energy + dt * (f.Action == "sleep" ? 3 : -.14f), 0, 100);
            if (f.Action == "sleep" && f.Energy >= 95) Finish(f);
            if (f.Action == "speak" && Time >= f.ActionUntil) Finish(f);
            if(f.ConversationPartnerId!=null)continue;
            if(StepWork(f,dt))continue;
            if(f.Action=="wait" && f.PendingRequest==null && IsNight && f.HomeId!=null && f.Energy<85){StartHomeRest(f);continue;}
            if (f.Action is not ("explore" or "eat")) continue;
            float distance = Vector2.Distance(f.Position, f.Target);
            if (distance > 5)
            {
                if(f.Route.Count==0) f.Route.AddRange(Navigation.Route(this,f.Position,f.Target));
                if(f.Route.Count==0) { Finish(f);continue; }
                var waypoint=f.Route[0];float leg=Vector2.Distance(f.Position,waypoint);
                if(leg<2) {f.Route.RemoveAt(0);continue;}
                AdvanceMotion(f,waypoint,dt);
            }
            else if (f.Action == "eat")
            {
                var food = Foods.Find(food => food.Portions > 0 && Vector2.Distance(food.Position, f.Position) < 12);
                if (food != null)
                {
                    float consumed = Math.Min(food.Portions, dt * .4f);
                    food.Portions -= consumed; f.Hunger = Math.Max(0, f.Hunger - consumed * FoodNutrition(food.Kind));
                }
                if (food == null || food.Portions <= 0 || f.Hunger <= 5) Finish(f);
            }
            else Finish(f);
        }
    }
    private void Finish(Frong f) { f.Action = "wait";f.Route.Clear();f.Velocity=Vector2.Zero; f.Revision++; f.NextDecision = Time + .5; }
}
internal sealed class DeterministicRandom(ulong state)
{
    public ulong State { get; set; } = state;
    public int Next(int min,int max) { State = unchecked(State * 6364136223846793005UL + 1442695040888963407UL); return min + (int)((State >> 32) % (uint)(max-min)); }
}
