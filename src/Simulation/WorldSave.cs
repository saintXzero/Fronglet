using System.Text.Json.Serialization;
using Fronglet.Persistence;
using System.Numerics;
using Fronglet.Inference;

namespace Fronglet.Simulation;

public sealed record ChunkCoordinate(int X, int Y);
public sealed record FoodSave(int Id, float X, float Y, float Portions, string Kind = "apple");
public sealed record CreatureSave(Guid Id, string Name, string Species, string ModelProfile,
    float X, float Y, float TargetX, float TargetY, float Hunger, float Energy, float Health,
    string Action, string Intent, double NextSocialTime, double ActionUntil,
    List<MemoryEvent> Memories, Dictionary<Guid, float> Relationships,
    float VelocityX = 0, float VelocityY = 0, string? LastSpeech = null, double SpeechUntil = 0);
public sealed record PropSave(Guid Id, string Kind, float X, float Y);
public sealed record WorldSave(int Version, WorldSettings Settings, double Time, ulong RandomState,
    List<ChunkCoordinate> Chunks, List<CreatureSave> Creatures, List<FoodSave> Foods,
    List<Plot>? Plots = null, List<PropSave>? Props = null, GameplaySnapshot? Gameplay = null,
    ModelProfile[]? ModelProfiles = null, string? SaveId = null, string? SaveName = null,
    DateTimeOffset? CreatedUtc = null, DateTimeOffset? SavedUtc = null, int TerrainVersion = 1,
    string? LegacyImportKey = null, AwarenessSnapshot? Awareness = null,EconomySnapshot? Economy=null,LifecycleSnapshot? Lifecycle=null,VocalLanguageSnapshot? VocalLanguage=null,SettlementSnapshot? Settlements=null,List<HallProvisionPlan>? HallProvisions=null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public VisualCheckpoint? Visuals { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RoomStyle[]? RoomStyles { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RoomStyle(Guid RoomId,string Accent);

public sealed partial class SimulationWorld
{
    // This immutable reference belongs to the loaded checkpoint. Future captures never copy a
    // stale checkpoint onto changed gameplay; the save worker reconciles with the committed row.
    public VisualCheckpoint? RestoredVisualCheckpoint {get;internal set;}
    private readonly Dictionary<Guid,string> _roomAccents=[];
    public string RoomAccent(Guid roomId) => _roomAccents.GetValueOrDefault(roomId,"original");
    public bool TrySetRoomAccent(Guid roomId,string accent)
    {
        if(!IsApprovedAccent(accent)||!Buildings.Any(b=>b.Id==roomId))return false;
        if(RoomAccent(roomId)==accent)return true;
        if(accent=="original")_roomAccents.Remove(roomId);
        else if(_roomAccents.ContainsKey(roomId)||_roomAccents.Count<128)_roomAccents[roomId]=accent;
        else return false;
        SaveRevision++;return true;
    }
    internal static bool IsApprovedAccent(string? accent) => accent is "original" or "sage" or "ochre" or "indigo";
    internal RoomStyle[]? CaptureRoomStyles()
    {
        if(_roomAccents.Count==0)return null;
        var ids=Buildings.Select(b=>b.Id).ToHashSet();
        var result=_roomAccents.Where(p=>ids.Contains(p.Key)).OrderBy(p=>p.Key).Select(p=>new RoomStyle(p.Key,p.Value)).ToArray();
        return result.Length==0?null:result;
    }
    internal void RestoreRoomStyles(RoomStyle[]? styles)
    {
        foreach(var style in styles??[])_roomAccents.Add(style.RoomId,style.Accent);
    }
}

public static class WorldSnapshots
{
    private static readonly HashSet<string> Actions = [
        "wait", "explore", "eat", "sleep", "speak", "move", "converse", "cut_tree", "work",
        "fish", "cook", "dead", "go_home", "craft", "panic", "investigate", "meditate", "settle", "plan", "provision"
    ];

    /// <summary>Call on the simulation thread; the resulting snapshot contains no live collections.</summary>
    public static WorldSave Capture(SimulationWorld world) => new(
        3, world.Settings, world.Time, world.RandomState,
        world.Chunks.OrderBy(c => c.X).ThenBy(c => c.Y).ToList(),
        world.Creatures.Select(f => new CreatureSave(
            f.Id, f.Name, f.Species, f.ModelProfile, f.Position.X, f.Position.Y, f.Target.X, f.Target.Y,
            f.Hunger, f.Energy, f.Health, f.Held ? "wait" : f.Action, f.LastIntent,
            f.NextSocialTime, f.ActionUntil, f.Memories.ToList(), new(f.Relationships),
            f.Velocity.X, f.Velocity.Y, f.LastSpeech, f.SpeechUntil)).ToList(),
        world.Foods.Select(f => new FoodSave(f.Id, f.Position.X, f.Position.Y, f.Portions, f.Kind)).ToList(),
        world.Terrain.Plots.OrderBy(p => p.X).ThenBy(p => p.Y).ToList(),
        world.Props.Select(p => new PropSave(p.Id, p.Kind, p.Position.X, p.Position.Y)).ToList(),
        world.CaptureGameplay(), TerrainVersion: world.Terrain.AlgorithmVersion, Awareness:world.CaptureAwareness(),Economy:world.CaptureEconomy(),Lifecycle:world.CaptureLifecycle(),VocalLanguage:world.Language.Capture(),Settlements:world.CaptureSettlements(),HallProvisions:world.CaptureHallProvisions()) { RoomStyles=world.CaptureRoomStyles() };

    public static SimulationWorld Restore(WorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        ValidateEnvelope(save);
        var world = new SimulationWorld(save.Settings);
        world.Terrain.AlgorithmVersion = save.Version < 3 ? 1 : save.TerrainVersion;
        world.Chunks.Clear();
        foreach (var chunk in save.Chunks) world.Chunks.Add(chunk);
        world.RebuildTerrain(save.Version >= 2 ? save.Plots : null);
        world.Props.Clear(); world.Creatures.Clear(); world.Foods.Clear();
        world.RestoreTime(save.Time); world.RestoreRandom(save.RandomState);

        foreach (var state in save.Creatures)
        {
            ValidateCreature(state, save.Version, world);
            Vector2 position = save.Version == 1 ? world.FindLand(new(state.X, state.Y)) : new(state.X, state.Y);
            var creature = new Frong(state.Id, state.Name, state.Species, position)
            {
                Target = world.CanWalk(new(state.TargetX, state.TargetY)) ? new(state.TargetX, state.TargetY) : position,
                Hunger = state.Hunger, Energy = state.Energy, Health = state.Health,
                Action = state.Action, LastIntent = state.Intent, NextSocialTime = state.NextSocialTime,
                ActionUntil = state.ActionUntil, Velocity = new(state.VelocityX, state.VelocityY),
                LastSpeech = state.LastSpeech, SpeechUntil = state.SpeechUntil
            };
            creature.Memories.AddRange(state.Memories);
            foreach (var relationship in state.Relationships) creature.Relationships[relationship.Key] = relationship.Value;
            world.Creatures.Add(creature);
        }

        foreach (var food in save.Foods)
        {
            if (!Finite(food.X, food.Y, food.Portions) || food.Portions is < 0 or > 100
                || string.IsNullOrWhiteSpace(food.Kind) || food.Kind.Length > 40
                || (save.Version >= 2 && !world.CanWalk(new(food.X, food.Y))))
                throw new InvalidDataException("Invalid food state.");
            Vector2 position = save.Version == 1 ? world.FindLand(new(food.X, food.Y)) : new(food.X, food.Y);
            world.Foods.Add(new Food(food.Id, position, food.Kind) { Portions = food.Portions });
        }

        if (save.Props is not null)
        {
            if (save.Props.Select(p => p.Id).Distinct().Count() != save.Props.Count)
                throw new InvalidDataException("Duplicate prop identities.");
            foreach (var prop in save.Props)
            {
                if (prop.Kind is not ("tree" or "rock" or "bush") || !world.CanWalk(new(prop.X, prop.Y)))
                    throw new InvalidDataException("Invalid prop state.");
                world.Props.Add(new(prop.Id, prop.Kind, PlotTerrain.At(new(prop.X, prop.Y))) { Position = new(prop.X, prop.Y) });
            }
        }
        else world.GenerateProps();

        if (save.Gameplay is not null) world.RestoreGameplay(save.Gameplay);
        world.RestoreEconomy(save.Version>=3?save.Economy:null);
        world.ValidatePracticalOffersAfterLoad();
        if(save.Version>=3)world.RestoreAwareness(save.Awareness);
        world.RestoreLifecycle(save.Version>=3?save.Lifecycle:null);
        world.Language.Restore(save.Version>=3?save.VocalLanguage:null);
        world.RestoreSettlements(save.Version>=3?save.Settlements:null);
        world.RestoreHallProvisions(save.Version>=3?save.HallProvisions:null);
        world.RestoreRoomStyles(save.RoomStyles);
        world.RestoredVisualCheckpoint=save.Visuals;
        return world;
    }

    internal static void ValidateEnvelope(WorldSave save)
    {
        if (save.Settings is null || save.Chunks is null || save.Creatures is null || save.Foods is null)
            throw new InvalidDataException("World save is missing required state.");
        if(save.Visuals!=null || save.RoomStyles!=null)
        {
            if(save.Version!=3)throw new InvalidDataException("Visual descriptors require a v3 snapshot.");
            save.Visuals?.ValidateEnvelope(save.SaveId);
            if(save.RoomStyles is {} styles)
            {
                if(styles.Length>128 || save.Gameplay?.Buildings==null)throw new InvalidDataException("Invalid cosmetic room list.");
                var ids=save.Gameplay.Buildings.Where(b=>b!=null).Select(b=>b.Id).ToHashSet();
                var seen=new HashSet<Guid>();
                foreach(var e in styles)
                    if(e==null||e.RoomId==Guid.Empty||!ids.Contains(e.RoomId)||!seen.Add(e.RoomId)||
                        !SimulationWorld.IsApprovedAccent(e.Accent)||e.Accent=="original")
                        throw new InvalidDataException("Invalid, duplicated, or unbound cosmetic room accent.");
            }
        }
        save.Settings.Validate();
        VocalLanguage.Validate(save.VocalLanguage);
        if (save.Version is not (1 or 2 or 3) || !double.IsFinite(save.Time) || save.Time < 0
            || save.Chunks.Any(c => c is null) || save.Creatures.Any(c => c is null) || save.Foods.Any(f => f is null)
            || save.Chunks.Count is < 1 or > 64 || save.Chunks.Distinct().Count() != save.Chunks.Count
            || save.Chunks.Any(c => c.X is < 0 or > 63 || c.Y is < 0 or > 63) || !save.Chunks.Contains(new(0, 0))
            || save.Creatures.Count > 10000 || save.Creatures.Count(c => c.Health > 0) > save.Settings.PopulationCap
            || save.Creatures.Select(c => c.Id).Distinct().Count() != save.Creatures.Count
            || save.Foods.Count > 10000 || save.Foods.Select(f => f.Id).Distinct().Count() != save.Foods.Count
            || save.Plots?.Count > 100000 || save.Props?.Count > 100000 || save.Props?.Any(p => p is null) == true
            || save.TerrainVersion is < 1 or > PlotTerrain.NaturalWaterVersion)
            throw new InvalidDataException("Invalid or unsupported world save.");
        if (save.Version >= 2 && (save.Plots is null || save.Plots.Count == 0
            || save.Plots.Distinct().Count() != save.Plots.Count
            || save.Plots.Any(p => p.X < 0 || p.Y < 0
                || (long)p.X * PlotTerrain.Size / SimulationWorld.ChunkWidth > 63
                || (long)p.Y * PlotTerrain.Size / SimulationWorld.ChunkHeight > 63
                || !save.Chunks.Contains(new(p.X * PlotTerrain.Size / SimulationWorld.ChunkWidth,
                    p.Y * PlotTerrain.Size / SimulationWorld.ChunkHeight)))))
            throw new InvalidDataException("Invalid plot footprint.");
        if (save.ModelProfiles is not null)
        {
            if (save.ModelProfiles.Any(profile => profile is null || profile.ApiModelId is null
                || profile.Endpoint is null || profile.DisplayName is null))
                throw new InvalidDataException("Saved model assignments are incomplete.");
            ModelConfigurationStore.NormalizeAndValidate(save.ModelProfiles);
        }
    }

    private static void ValidateCreature(CreatureSave state, int version, SimulationWorld world)
    {
        if (state.Id == Guid.Empty || string.IsNullOrWhiteSpace(state.Name) || state.Name.Length > 100
            || state.Species is not ("ground" or "sun") || state.ModelProfile != state.Species + "-default"
            || !Finite(state.X, state.Y, state.TargetX, state.TargetY, state.Hunger, state.Energy,
                state.Health, state.VelocityX, state.VelocityY)
            || !double.IsFinite(state.NextSocialTime) || !double.IsFinite(state.ActionUntil) || !double.IsFinite(state.SpeechUntil)
            || (version >= 2 && !world.CanWalk(new(state.X, state.Y)))
            || state.Hunger is < 0 or > 100 || state.Energy is < 0 or > 100 || state.Health is < 0 or > 100
            || !Actions.Contains(state.Action) || state.Memories is null || state.Memories.Count > 256
            || state.Relationships is null || state.Relationships.Count > 10000
            || state.Relationships.Values.Any(value => !float.IsFinite(value) || value is < 0 or > 100)
            || state.Memories.Any(memory => memory is null || !double.IsFinite(memory.Time) || memory.Text is null || memory.Text.Length > 2000))
            throw new InvalidDataException("Invalid creature state.");
    }

    private static bool Finite(params float[] values) => values.All(float.IsFinite);
}
