using System.Numerics;
using System.Text.Json;
using Fronglet.Inference;

namespace Fronglet.Simulation;

public sealed record WorldSettings
{
    public int Seed { get; init; } = 4317;
    public int PopulationCap { get; init; } = 40;
    public int InitialPopulation { get; init; } = 2;
    public float FixedStepSeconds { get; init; } = .1f;
    public float DecisionIntervalSeconds { get; init; } = 5;
    public int MockConcurrency { get; init; } = 4;
    public string Mode { get; init; } = "mock";
    public static WorldSettings Load(string path)
    {
        var settings = JsonSerializer.Deserialize<WorldSettings>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Missing world settings.");
        settings.Validate(); return settings;
    }
    public void Validate()
    {
        var settings = this;
        if (settings.PopulationCap is < 1 or > 1000 || settings.InitialPopulation < 1 || settings.InitialPopulation > settings.PopulationCap || !float.IsFinite(settings.FixedStepSeconds) || settings.FixedStepSeconds is < .01f or > 1 || !float.IsFinite(settings.DecisionIntervalSeconds) || settings.DecisionIntervalSeconds < 1 || settings.MockConcurrency is < 1 or > 8 || settings.Mode is not ("mock" or "real"))
            throw new InvalidDataException("Invalid world settings.");
    }
}

public sealed class Frong
{
    public Guid Id { get; }
    public string Name { get; }
    public string Species { get; }
    public string ModelProfile { get; }
    public Vector2 Position { get; internal set; }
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
    public Frong(Guid id, string name, string species, Vector2 position)
    { Id = id; Name = name; Species = species; ModelProfile = species + "-default"; Position = Target = position; }
}
public sealed record MemoryEvent(double Time, Guid OtherId, string Text);

public sealed class Food(int id, Vector2 position)
{
    public int Id { get; } = id;
    public Vector2 Position { get; } = position;
    public float Portions { get; internal set; } = 4;
}

public sealed class SimulationWorld
{
    public const int Width = 1120, Height = 760;
    public const int ChunkWidth = 560, ChunkHeight = 380;
    public HashSet<ChunkCoordinate> Chunks { get; } = [new(0, 0), new(1, 0), new(0, 1), new(1, 1)];
    public int MapWidth => (Chunks.Max(c => c.X) + 1) * ChunkWidth;
    public int MapHeight => (Chunks.Max(c => c.Y) + 1) * ChunkHeight;
    public WorldSettings Settings { get; }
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
        for (int i = 0; i < settings.InitialPopulation; i++)
        {
            Vector2 spawn = i < 2 ? new(420 + i * 38, 380) : new(300 + i % 8 * 32, 340 + i / 8 * 28);
            if (!CanWalk(spawn)) spawn = new(180 + i % 8 * 22, 260 + i / 8 * 22);
            Creatures.Add(new Frong(Guid.NewGuid(), i == 0 ? "Bii-kru-pi" : i == 1 ? "Wop-tik" : $"Mrr-{i + 1}-bii", i % 2 == 0 ? "ground" : "sun", spawn));
        }
        PlaceFood(new Vector2(370, 320)); PlaceFood(new Vector2(580, 440)); PlaceFood(new Vector2(780, 350));
    }
    public static float RiverX(float y, int seed = 4317) => 704 + MathF.Sin((y + (seed % 101 - 43)) / 105) * 70 + (seed % 41 - 12) * 2;
    public static bool IsWater(Vector2 p, int seed = 4317) => MathF.Abs(p.X - RiverX(p.Y, seed)) < 29;
    public static bool IsBridge(Vector2 p) => p.Y is > 390 and < 432;
    public static bool Walkable(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && p.X >= 40 && p.Y >= 55 && p.X <= Width - 40 && p.Y <= Height - 40 && (!IsWater(p) || IsBridge(p));
    public bool CanWalk(Vector2 p) => float.IsFinite(p.X) && float.IsFinite(p.Y) && p.X >= 20 && p.Y >= 20 && p.X < MapWidth - 20 && p.Y < MapHeight - 20 && Chunks.Contains(new((int)(p.X / ChunkWidth), (int)(p.Y / ChunkHeight))) && (!IsWater(p, Settings.Seed) || IsBridge(p));
    public ChunkCoordinate? Expand(bool east)
    {
        if (Chunks.Count >= 64) return null;
        var candidates = Chunks.Select(c => east ? new ChunkCoordinate(c.X + 1, c.Y) : new(c.X, c.Y + 1)).Where(c => !Chunks.Contains(c)).OrderBy(c => east ? c.X : c.Y).ThenBy(c => east ? c.Y : c.X);
        var added = candidates.First(); Chunks.Add(added); return added;
    }
    public static int ChunkSeed(int seed, int x, int y) => unchecked(seed * 73856093 ^ x * 19349663 ^ y * 83492791);
    public bool PlaceFood(Vector2 position)
    {
        if (!CanWalk(position) || Foods.Count(f => f.Portions > 0) >= 100) return false;
        Foods.Add(new Food(Foods.Count, position)); return true;
    }
    public DecisionContext Capture(Frong creature)
    {
        var food = Foods.Where(f => f.Portions > 0).OrderBy(f => Vector2.DistanceSquared(f.Position, creature.Position)).FirstOrDefault();
        Vector2 target = creature.Position;
        for (int i = 0; i < 12; i++)
        {
            var proposal = creature.Position + new Vector2(_random.Next(-130, 131), _random.Next(-110, 111));
            if (CanWalk(proposal)) { target = proposal; break; }
        }
        var nearby = Creatures.Where(f => f.Id != creature.Id && Vector2.DistanceSquared(f.Position, creature.Position) < 85 * 85).OrderBy(f => Vector2.DistanceSquared(f.Position, creature.Position)).FirstOrDefault();
        return new(creature.Id, Guid.NewGuid(), creature.Revision, creature.Hunger, creature.Energy, creature.Position, food?.Position, target,
            nearby == null ? null : new PerceivedFrong(nearby.Id, nearby.Name, nearby.Species), Time >= creature.NextSocialTime, creature.Memories.LastOrDefault()?.Text, creature.ModelProfile, creature.Name, creature.Species);
    }
    public bool Apply(DecisionResult response)
    {
        var f = Creatures.Find(c => c.Id == response.Context.CreatureId);
        if (f == null || f.PendingRequest != response.Context.RequestId) return false;
        f.PendingRequest = null;
        if (f.Revision != response.Context.Revision) return false;
        if (response.Error != null) { f.LastIntent = "Cognition request failed (" + response.Error + "). Continuing current action; retrying later."; f.NextDecision = Time + 2; return false; }
        var d = response.Decision;
        bool valid = d.Action is "wait" or "sleep" || (d.Action is "explore" or "eat" && CanWalk(d.Target));
        if (d.Action == "sleep") valid = f.Energy < 95;
        if (d.Action == "eat") valid &= Foods.Any(food => food.Portions > 0 && Vector2.Distance(food.Position, d.Target) < 2);
        Frong? recipient = null;
        if (d.Action == "speak")
        {
            recipient = Creatures.Find(c => c.Id == d.RecipientId && c.Id != f.Id);
            valid = recipient != null && Vector2.Distance(recipient.Position, f.Position) < 85 && Time >= f.NextSocialTime && d.Message is { Length: > 0 and <= 120 };
        }
        if (!valid) { RejectedActions++; f.NextDecision = Time + 1; return false; }
        f.Action = d.Action; f.Target = d.Target; f.LastIntent = d.Intent; f.Revision++;
        f.NextDecision = Time + Settings.DecisionIntervalSeconds;
        if (recipient != null)
        {
            f.LastSpeech = d.Message; f.SpeechUntil = Time + 4; f.ActionUntil = Time + 2;
            f.NextSocialTime = Time + 20;
            Remember(f, recipient, "Spoke to " + recipient.Name + ": " + d.Message);
            Remember(recipient, f, "Heard " + f.Name + ": " + d.Message);
            recipient.NextDecision = Math.Min(recipient.NextDecision, Time + 1);
        }
        return true;
    }
    private void Remember(Frong self, Frong other, string text)
    {
        self.Memories.Add(new(Time, other.Id, text));
        if (self.Memories.Count > 12) self.Memories.RemoveAt(0);
        self.Relationships[other.Id] = Math.Clamp(self.Relationships.GetValueOrDefault(other.Id, 50) + 1, 0, 100);
    }
    public int QueueDecisions(CognitionScheduler scheduler)
    {
        int count = 0;
        foreach (var f in Creatures)
        {
            if (f.PendingRequest != null || f.NextDecision > Time || f.Action == "sleep" || (f.Action == "eat" && f.Hunger > 5)) continue;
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
        foreach (var f in Creatures)
        {
            f.Hunger = Math.Clamp(f.Hunger + dt * .32f, 0, 100);
            f.Energy = Math.Clamp(f.Energy + dt * (f.Action == "sleep" ? 3 : -.14f), 0, 100);
            if (f.Action == "sleep" && f.Energy >= 95) Finish(f);
            if (f.Action == "speak" && Time >= f.ActionUntil) Finish(f);
            if (f.Action is not ("explore" or "eat")) continue;
            float distance = Vector2.Distance(f.Position, f.Target);
            if (distance > 5)
            {
                Vector2 next = f.Position + Vector2.Normalize(f.Target - f.Position) * Math.Min(distance, dt * 24);
                if (CanWalk(next)) f.Position = next;
                else { f.LastIntent = "The stream is in the way. Trying another route."; Finish(f); }
            }
            else if (f.Action == "eat")
            {
                var food = Foods.Find(food => food.Portions > 0 && Vector2.Distance(food.Position, f.Position) < 12);
                if (food != null)
                {
                    float consumed = Math.Min(food.Portions, dt * .4f);
                    food.Portions -= consumed; f.Hunger = Math.Max(0, f.Hunger - consumed * 24);
                }
                if (food == null || food.Portions <= 0 || f.Hunger <= 5) Finish(f);
            }
            else Finish(f);
        }
    }
    private void Finish(Frong f) { f.Action = "wait"; f.Revision++; f.NextDecision = Time + .5; }
}
internal sealed class DeterministicRandom(ulong state)
{
    public ulong State { get; set; } = state;
    public int Next(int min,int max) { State = unchecked(State * 6364136223846793005UL + 1442695040888963407UL); return min + (int)((State >> 32) % (uint)(max-min)); }
}
