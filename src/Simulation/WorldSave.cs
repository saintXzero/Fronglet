using System.Numerics;

namespace Fronglet.Simulation;

public sealed record ChunkCoordinate(int X, int Y);
public sealed record FoodSave(int Id, float X, float Y, float Portions);
public sealed record CreatureSave(Guid Id, string Name, string Species, string ModelProfile, float X, float Y, float TargetX, float TargetY, float Hunger, float Energy, float Health, string Action, string Intent, double NextSocialTime, double ActionUntil, List<MemoryEvent> Memories, Dictionary<Guid, float> Relationships);
public sealed record WorldSave(int Version, WorldSettings Settings, double Time, ulong RandomState, List<ChunkCoordinate> Chunks, List<CreatureSave> Creatures, List<FoodSave> Foods);

public static class WorldSnapshots
{
    public static WorldSave Capture(SimulationWorld world) => new(1, world.Settings, world.Time, world.RandomState, world.Chunks.OrderBy(c => c.X).ThenBy(c => c.Y).ToList(),
        world.Creatures.Select(f => new CreatureSave(f.Id, f.Name, f.Species, f.ModelProfile, f.Position.X, f.Position.Y, f.Target.X, f.Target.Y, f.Hunger, f.Energy, f.Health, f.Action, f.LastIntent, f.NextSocialTime, f.ActionUntil, f.Memories.ToList(), new(f.Relationships))).ToList(),
        world.Foods.Select(f => new FoodSave(f.Id, f.Position.X, f.Position.Y, f.Portions)).ToList());
    public static SimulationWorld Restore(WorldSave save)
    {
        if (save.Version != 1 || !double.IsFinite(save.Time) || save.Time < 0 || save.Chunks.Count is < 1 or > 64 || save.Chunks.Distinct().Count() != save.Chunks.Count || save.Chunks.Any(c => c.X is < 0 or > 63 || c.Y is < 0 or > 63) || !save.Chunks.Contains(new(0,0)) || save.Creatures.Count > save.Settings.PopulationCap || save.Creatures.Select(c => c.Id).Distinct().Count() != save.Creatures.Count || save.Foods.Count > 10000)
            throw new InvalidDataException("Invalid or unsupported world save.");
        var world = new SimulationWorld(save.Settings);
        world.Chunks.Clear(); foreach (var c in save.Chunks) world.Chunks.Add(c);
        world.Creatures.Clear(); world.Foods.Clear(); world.RestoreTime(save.Time); world.RestoreRandom(save.RandomState);
        foreach (var c in save.Creatures)
        {
            if (c.Species is not ("ground" or "sun") || c.ModelProfile != c.Species + "-default" || !world.CanWalk(new(c.X,c.Y)) || !float.IsFinite(c.Hunger) || !float.IsFinite(c.Energy) || !float.IsFinite(c.Health) || c.Hunger is < 0 or > 100 || c.Energy is < 0 or > 100 || c.Health is < 0 or > 100 || c.Action is not ("wait" or "explore" or "eat" or "sleep" or "speak") || c.Memories.Count > 12 || c.Relationships.Values.Any(v => !float.IsFinite(v) || v is < 0 or > 100)) throw new InvalidDataException("Invalid creature state.");
            var creature = new Frong(c.Id, c.Name, c.Species, new(c.X,c.Y)) { Target = world.CanWalk(new(c.TargetX,c.TargetY)) ? new(c.TargetX,c.TargetY) : new(c.X,c.Y), Hunger = c.Hunger, Energy = c.Energy, Health = c.Health, Action = c.Action, LastIntent = c.Intent, NextSocialTime = c.NextSocialTime, ActionUntil = c.ActionUntil };
            creature.Memories.AddRange(c.Memories); foreach (var r in c.Relationships) creature.Relationships[r.Key] = r.Value;
            world.Creatures.Add(creature);
        }
        foreach (var f in save.Foods)
        {
            if (!world.CanWalk(new(f.X,f.Y)) || !float.IsFinite(f.Portions) || f.Portions is < 0 or > 4) throw new InvalidDataException("Invalid food state.");
            world.Foods.Add(new Food(f.Id, new(f.X,f.Y)) { Portions = f.Portions });
        }
        return world;
    }
}
