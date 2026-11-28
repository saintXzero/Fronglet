using System.Numerics;

namespace Fronglet.Simulation;

public sealed record ChunkCoordinate(int X, int Y);
public sealed record FoodSave(int Id, float X, float Y, float Portions);
public sealed record CreatureSave(Guid Id, string Name, string Species, string ModelProfile, float X, float Y, float TargetX, float TargetY, float Hunger, float Energy, float Health, string Action, string Intent, double NextSocialTime, double ActionUntil, List<MemoryEvent> Memories, Dictionary<Guid, float> Relationships, float VelocityX=0, float VelocityY=0,string? LastSpeech=null,double SpeechUntil=0);
public sealed record PropSave(Guid Id,string Kind,float X,float Y);
public sealed record WorldSave(int Version, WorldSettings Settings, double Time, ulong RandomState, List<ChunkCoordinate> Chunks, List<CreatureSave> Creatures, List<FoodSave> Foods,List<Plot>? Plots=null,List<PropSave>? Props=null);

public static class WorldSnapshots
{
    public static WorldSave Capture(SimulationWorld world) => new(2, world.Settings, world.Time, world.RandomState, world.Chunks.OrderBy(c => c.X).ThenBy(c => c.Y).ToList(),
        world.Creatures.Select(f => new CreatureSave(f.Id, f.Name, f.Species, f.ModelProfile, f.Position.X, f.Position.Y, f.Target.X, f.Target.Y, f.Hunger, f.Energy, f.Health, f.Held?"wait":f.Action, f.LastIntent, f.NextSocialTime, f.ActionUntil, f.Memories.ToList(), new(f.Relationships),f.Velocity.X,f.Velocity.Y,f.LastSpeech,f.SpeechUntil)).ToList(),
        world.Foods.Select(f => new FoodSave(f.Id, f.Position.X, f.Position.Y, f.Portions)).ToList(),world.Terrain.Plots.OrderBy(p=>p.X).ThenBy(p=>p.Y).ToList(),world.Props.Select(p=>new PropSave(p.Id,p.Kind,p.Position.X,p.Position.Y)).ToList());
    public static SimulationWorld Restore(WorldSave save)
    {
        if (save.Version is not (1 or 2) || !double.IsFinite(save.Time) || save.Time < 0 || save.Chunks.Count is < 1 or > 64 || save.Chunks.Distinct().Count() != save.Chunks.Count || save.Chunks.Any(c => c.X is < 0 or > 63 || c.Y is < 0 or > 63) || !save.Chunks.Contains(new(0,0)) || save.Creatures.Count > save.Settings.PopulationCap || save.Creatures.Select(c => c.Id).Distinct().Count() != save.Creatures.Count || save.Foods.Count > 10000 || save.Plots?.Count>100000 || save.Props?.Count>100000 || (save.Version==2 && (save.Plots is null || save.Plots.Count==0 || save.Plots.Any(p=>p.X<0 || p.Y<0 || !save.Chunks.Contains(new(p.X*PlotTerrain.Size/SimulationWorld.ChunkWidth,p.Y*PlotTerrain.Size/SimulationWorld.ChunkHeight))))))
            throw new InvalidDataException("Invalid or unsupported world save.");
        var world = new SimulationWorld(save.Settings);
        world.Chunks.Clear(); foreach (var c in save.Chunks) world.Chunks.Add(c);
        world.RebuildTerrain(save.Version==2?save.Plots:null);world.Props.Clear();
        world.Creatures.Clear(); world.Foods.Clear(); world.RestoreTime(save.Time); world.RestoreRandom(save.RandomState);
        foreach (var c in save.Creatures)
        {
            if (c.Species is not ("ground" or "sun") || c.ModelProfile != c.Species + "-default" || !float.IsFinite(c.X) || !float.IsFinite(c.Y) || (save.Version==2 && !world.CanWalk(new(c.X,c.Y))) || !float.IsFinite(c.Hunger) || !float.IsFinite(c.Energy) || !float.IsFinite(c.Health) || c.Hunger is < 0 or > 100 || c.Energy is < 0 or > 100 || c.Health is < 0 or > 100 || c.Action is not ("wait" or "explore" or "eat" or "sleep" or "speak") || c.Memories.Count > 12 || c.Relationships.Values.Any(v => !float.IsFinite(v) || v is < 0 or > 100)) throw new InvalidDataException("Invalid creature state.");
            Vector2 location=save.Version==1?world.FindLand(new(c.X,c.Y)):new(c.X,c.Y);
            var creature = new Frong(c.Id, c.Name, c.Species, location) { Target = world.CanWalk(new(c.TargetX,c.TargetY)) ? new(c.TargetX,c.TargetY) : location, Hunger = c.Hunger, Energy = c.Energy, Health = c.Health, Action = c.Action, LastIntent = c.Intent, NextSocialTime = c.NextSocialTime, ActionUntil = c.ActionUntil,Velocity=new(c.VelocityX,c.VelocityY),LastSpeech=c.LastSpeech,SpeechUntil=c.SpeechUntil };
            creature.Memories.AddRange(c.Memories); foreach (var r in c.Relationships) creature.Relationships[r.Key] = r.Value;
            world.Creatures.Add(creature);
        }
        foreach (var f in save.Foods)
        {
            if (!float.IsFinite(f.X) || !float.IsFinite(f.Y) || (save.Version==2 && !world.CanWalk(new(f.X,f.Y))) || !float.IsFinite(f.Portions) || f.Portions is < 0 or > 4) throw new InvalidDataException("Invalid food state.");
            world.Foods.Add(new Food(f.Id, save.Version==1?world.FindLand(new(f.X,f.Y)):new(f.X,f.Y)) { Portions = f.Portions });
        }
        if(save.Props!=null)
            foreach(var prop in save.Props)
            {
                if(prop.Kind is not ("tree" or "rock" or "bush") || !world.CanWalk(new(prop.X,prop.Y)))throw new InvalidDataException("Invalid prop state.");
                world.Props.Add(new(prop.Id,prop.Kind,PlotTerrain.At(new(prop.X,prop.Y))){Position=new(prop.X,prop.Y)});
            }
        else world.GenerateProps();
        return world;
    }
}
