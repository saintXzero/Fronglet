using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fronglet.Persistence;
using Fronglet.Simulation;
using Fronglet.Props;
using Fronglet.Props.Catalogue;

namespace Fronglet.PropWorld;

/// <summary>One read per persisted recipe at scene-open; never decode in Sync or on a render tick.</summary>
public sealed class FrozenVisualBindings
{
    internal static readonly FrozenVisualBindings Empty = new(new(),new());
    private readonly FrozenDictionary<SourceIdentity,ManifestEntry> entries;
    private readonly FrozenDictionary<string,Kit> kits;
    internal FrozenVisualBindings(Dictionary<SourceIdentity,ManifestEntry> entries,Dictionary<string,Kit> kits)
    {this.entries=entries.ToFrozenDictionary();this.kits=kits.ToFrozenDictionary(StringComparer.Ordinal);}
    public WorldRecipeBindings? WorldNext {get;internal init;}
    public bool TryKit(SourceIdentity identity,string kind,string stage,out Kit? kit)
    {
        kit=null;
        return entries.TryGetValue(identity,out var e) && e.Kind==kind && e.Stage==stage && e.RecipeHash!=null && kits.TryGetValue(e.RecipeHash,out kit);
    }
}

public sealed class FrozenVisualCheckpoints : IVisualCheckpointCodec
{
    private readonly Lazy<Library> catalogue;
    private readonly bool worldNext;
    // Dot sets the launch predicate before the first app save library. Capture it once per codec,
    // never from a save, and never query it when checkpoint creation is off.
    public static Func<bool>? WorldNextLaunchSelection { get; set; }
    public bool EnableNew {get;}
    public FrozenVisualCheckpoints(Library library,bool enableNew=false) : this(new Lazy<Library>(()=>library),enableNew) {}
    private FrozenVisualCheckpoints(Lazy<Library> catalogue,bool enableNew,bool worldNext=false){this.catalogue=catalogue;EnableNew=enableNew;this.worldNext=worldNext;}
    // Project reads are lazy. Listing a save hub does not instantiate any world or load art.
    public static FrozenVisualCheckpoints Open(Func<string,string> readProjectFile,bool enableNew=false,bool? worldNext=null) =>
        new(new Lazy<Library>(()=>
        {
            static T Good<T>(Result<T> r) where T:class => r.Ok ? r.Value! : throw new InvalidDataException(r.Error!.Code);
            string[] paths=["trees/small-deciduous.v1.json","stones/fieldstone.v1.json","bushes/leafy.v1.json"];
            return Good(Library.Open(readProjectFile("art-src/prop-kits/matte.v2.json"), paths.Select(p=>
                Good(Presets.Parse(readProjectFile("assets/props/presets/"+p)))).ToArray()));
        }),enableNew,enableNew&&(worldNext??WorldNextLaunchSelection?.Invoke()??false));

    private static PresentationManifest Decode(VisualCheckpoint payload,string id,out WorldRecipeBindings? bindings)
    {
        var text=payload.Unpack(id);bindings=null;
        if(payload.Version==VisualCheckpoint.WorldNextSchema)
        {
            var next=WorldRecipeBindings.Read(text);
            bindings=next.Registrations;text=next.LegacyManifest;
        }
        if(!ManifestCodec.TryRead(text,out var m,out var reason)||m==null)throw new InvalidDataException(reason);
        if(m.SchemaVersion!=ManifestCodec.Schema||m.ContractRevision!=ManifestCodec.ContractRevision||
            string.IsNullOrEmpty(m.LibraryRevision)||m.Stamp!=new WorldStamp(id,payload.Fingerprint)||
            m.Entries.IsDefault||m.Entries.Length>120000||m.Recipes.IsDefault||m.Recipes.Length>128)
            throw new InvalidDataException("Incompatible visual manifest contract, stamp or count.");
        return m;
    }
    private static PresentationManifest Checked(Reconciliation result)
    {
        if(result.Manifest==null||result.Projection.Issues.Length!=0)
            throw new InvalidDataException("Visual reconciliation refused: "+string.Join(",",result.Projection.Issues));
        // Unknown future content must go through an explicit migration. Never certify a
        // missing/invalid recipe as a complete authoritative manifest by hiding the object.
        if(result.Projection.Instances.Any(x=>!x.Supported))
            throw new InvalidDataException("Visual checkpoint contains an unsupported or inconsistent entity.");
        return result.Manifest;
    }
    private PresentationManifest VerifiedManifest(string id,WorldSave snapshot)
    {
        var payload=snapshot.Visuals ?? throw new InvalidDataException("Missing visual checkpoint.");
        var manifest=Decode(payload,id,out var registrations);
        var stamp=VisualSourceStamp.For(id,snapshot);
        if(registrations!=null)
        {
            var actual=WorldRecipeBindings.Create(snapshot);
            if(!registrations.Equivalent(actual))throw new InvalidDataException("World recipe bindings do not match the authoritative source.");
            stamp=actual.Bind(stamp);
        }
        if(manifest.Stamp!=stamp)throw new InvalidDataException("Visual source/checkpoint fingerprint mismatch.");
        Checked(new WorldBridge(catalogue.Value).Reload(snapshot,stamp,manifest));
        return manifest;
    }
    public void Verify(string worldKey,WorldSave snapshot) => _=VerifiedManifest(worldKey,snapshot);
    public VisualCheckpoint Freeze(string worldKey,WorldSave fresh,WorldSave? committed)
    {
        if(fresh.Version!=3||fresh.Props==null)throw new InvalidDataException("Restore and capture the legacy world before freezing visual recipes.");
        var stamp=VisualSourceStamp.For(worldKey,fresh);
        var old=committed?.Visuals==null ? null : Decode(committed.Visuals,worldKey,out _);
        // No migration in either direction: an existing pilot keeps its exact format.
        bool extend=committed?.Visuals?.Version is int stored ? stored==VisualCheckpoint.WorldNextSchema : worldNext;
        var registrations=extend?WorldRecipeBindings.Create(fresh):null;
        if(registrations!=null)stamp=registrations.Bind(stamp);
        // Caller VisualCheckpoints.Prepare verifies committed against its own gameplay first.
        var expected=old==null?null:VisualSourceStamp.For(worldKey,committed!);
        if(expected!=null&&extend)expected=WorldRecipeBindings.Create(committed!).Bind(expected);
        var m=Checked(new WorldBridge(catalogue.Value).Reconcile(fresh,stamp,old,expected));
        string descriptor=ManifestCodec.Write(m);
        if(registrations!=null)descriptor=JsonSerializer.Serialize(new WorldRecipeBindings.Transport(registrations,descriptor));
        return VisualCheckpoint.Pack(worldKey,stamp.Fingerprint,descriptor,extend?VisualCheckpoint.WorldNextSchema:VisualCheckpoint.Schema);
    }
    public static FrozenVisualBindings ReadBindings(VisualCheckpoint? checkpoint,string worldKey)
    {
        if(checkpoint==null)return FrozenVisualBindings.Empty;
        var m=Decode(checkpoint,worldKey,out var registrations);
        var kits=new Dictionary<string,Kit>(StringComparer.Ordinal);
        foreach(var r in m.Recipes)
        {
            if(r==null||string.IsNullOrEmpty(r.Hash)||string.IsNullOrEmpty(r.FrozenJson))
                throw new InvalidDataException("Invalid frozen recipe reference.");
            var kit=Codec.Restore(r.FrozenJson);
            if(!kit.Ok||Codec.Key(kit.Value!)!=r.Hash||!kits.TryAdd(r.Hash,kit.Value!))throw new InvalidDataException("Invalid/duplicate frozen kit.");
        }
        var entries=new Dictionary<SourceIdentity,ManifestEntry>();
        foreach(var e in m.Entries)
            if(e==null||e.Identity==null||e.Identity.WorldKey!=worldKey||string.IsNullOrEmpty(e.Identity.Id)||
                e.RecipeHash==null||e.Fallback!=null||!kits.TryGetValue(e.RecipeHash,out var k)||
                !WorldBridge.PersistenceBindingMatches(e,k.Selection)||!entries.TryAdd(e.Identity,e))
                throw new InvalidDataException("Invalid persisted visual binding.");
        return new(entries,kits){WorldNext=registrations};
    }
}

public sealed partial class WorldBridge
{
    internal static bool PersistenceBindingMatches(ManifestEntry e,Selection s) => EntryMatches(e,s);
}

// Independent, version-tagged binding between manifest and the *authoritative* visual inputs.
// Metadata, owner/model setup, conversation text, wall-clock timestamps and simulation RNG
// are intentionally excluded. Coordinates and fixture state are included; do not hash a
// stale caller-supplied manifest stamp. Keys are sorted; fields use framed BinaryWriter encodings.
internal static class VisualSourceStamp
{
    internal static WorldStamp For(string id,WorldSave s)
    {
        if(s.Props==null || s.Foods==null || s.Chunks==null || s.Plots==null)
            throw new InvalidDataException("Incomplete v3 visual inputs.");
        using var sha=SHA256.Create();
        using var cs=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write);
        using var w=new BinaryWriter(cs,Encoding.UTF8,true);
        void G(Guid value)=>w.Write(value.ToByteArray());
        void NG(Guid? value){w.Write(value.HasValue);if(value.HasValue)G(value.Value);}
        w.Write("Fronglet.VisualSource/v1");w.Write(id);w.Write(s.Version);w.Write(s.Settings.Seed);w.Write(s.TerrainVersion);
        w.Write(s.Chunks.Count);foreach(var c in s.Chunks.OrderBy(c=>c.X).ThenBy(c=>c.Y)){w.Write(c.X);w.Write(c.Y);}
        w.Write(s.Plots.Count);foreach(var p in s.Plots.OrderBy(p=>p.X).ThenBy(p=>p.Y)){w.Write(p.X);w.Write(p.Y);}
        w.Write(s.Props.Count);foreach(var p in s.Props.OrderBy(p=>p.Id)){G(p.Id);w.Write(p.Kind);w.Write(p.X);w.Write(p.Y);}
        w.Write(s.Foods.Count);foreach(var f in s.Foods.OrderBy(f=>f.Id)){w.Write(f.Id);w.Write(f.Kind);w.Write(f.X);w.Write(f.Y);w.Write(f.Portions);}
        var drops=s.Economy?.DroppedItems??[];w.Write(drops.Count);
        foreach(var d in drops.OrderBy(d=>d.Id)){G(d.Id);w.Write(d.Kind);w.Write(d.Quantity);w.Write(d.X);w.Write(d.Y);}
        var rooms=s.Gameplay?.Buildings??[];w.Write(rooms.Count);
        foreach(var b in rooms.OrderBy(b=>b.Id))
        {
            G(b.Id);w.Write(b.Kind);w.Write(b.X);w.Write(b.Y);NG(b.ResidentId);
            var slots=b.SleepingSlots??[];w.Write(slots.Length);foreach(var slot in slots)NG(slot);
            w.Write(b.Stock.Any(k=>k.Value>0 && ItemCatalog.IsFood(k.Key)));
        }
        var sites=s.Settlements?.Sites??[];w.Write(sites.Count);
        foreach(var p in sites.OrderBy(p=>p.Id)){G(p.Id);w.Write(p.Kind);w.Write(p.PlotX);w.Write(p.PlotY);w.Write(p.Status);w.Write(p.Delivered);w.Write(p.Work);}
        var styles=s.RoomStyles??[];w.Write(styles.Length);foreach(var e in styles.OrderBy(e=>e.RoomId)){G(e.RoomId);w.Write(e.Accent);}
        w.Flush();cs.FlushFinalBlock();return new(id,Convert.ToHexStringLower(sha.Hash!));
    }
}

/// <summary>Exact immutable presentation selectors only. Positions, occupancy and pose remain gameplay truth.
/// No meshes, shader inputs, textures, actor names, model settings or RNG state are serialized here.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorldRecipeBindings(string Revision,string Rig,string Cover,string Shell,string Furniture,int WorldSeed,
    WorldRecipeBindings.ActorRecipe[] Actors,WorldRecipeBindings.ChunkRecipe[] Chunks,WorldRecipeBindings.RoomRecipe[] Rooms)
{
    public const string Id="Fronglet.VisualWorld/v2",RigId="fronglet.frong-rig.mossbud.v1",CoverId="meadow.woven.v1",
        ShellId="fronglet.shell.settlement.v2",FurnitureId="fronglet.rooms.worked.v2";
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)] public sealed record ActorRecipe(Guid Id,string Species,int Variant,string Geometry);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)] public sealed record ChunkRecipe(int X,int Z);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)] public sealed record RoomRecipe(Guid Id,string Kind,string Accent);
    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)] public sealed record Transport(WorldRecipeBindings Registrations,string LegacyManifest);
    // Exact RigIdentity v1 selection, canonical RFC4122 bytes; tested against runtime presenter in the integrated proof.
    public static int Variant(Guid id)
    {Span<byte> b=stackalloc byte[16];id.TryWriteBytes(b,true,out _);uint h=2166136261;foreach(byte v in b)h=unchecked((h^v)*16777619u);return (int)(h&3);}
    // Immutable data contract independent of Godot. Never auto-refresh pins.
    public static string GeometryDigest(string species,int variant) => (species,variant) switch
    {
        ("ground",0)=>"880d692bb1674e6272511cdf3deed62d8cd065663d4afc8535c2addf0bd58bb9",
        ("ground",1)=>"f6be00f8c46f0da64f2b6e2ce68d482b750ed8eec9aa0af9ebae8aa45c530d50",
        ("ground",2)=>"61952e5465faa7769d5bb86d8b5ed742b0ec903d89e4994c0b680b0fc65540d1",
        ("ground",3)=>"b515dc058ab01a100688ed92a86cba3e37995e9eb791da93b33c1a133db5b26d",
        ("sun",0)=>"11ae821133302054164e9247c1070bd2242cf7d6a2996162dd809820f5eafcf9",
        ("sun",1)=>"9acf1fff4df4754cd29a993c22beca42aee059a179e374b9272ca1ea03f29514",
        ("sun",2)=>"38dd545769d47459ad885e7cd3a7efd3295e408d42d001c91e54754da6ef2b22",
        ("sun",3)=>"c91af862caa9370ed66e5872a621be34ee73140df6110450b1d638dc4dfc29ea",
        _=>throw new InvalidDataException("Unsupported immutable rig identity.")
    };
    internal static WorldRecipeBindings Create(WorldSave s)
    {
        if(s.Creatures.Count>512||s.Chunks.Count>64||(s.Gameplay?.Buildings.Count??0)>4096)throw new InvalidDataException("World recipe count limit exceeded.");
        var accents=(s.RoomStyles??[]).ToDictionary(r=>r.RoomId,r=>r.Accent);
        var m=new WorldRecipeBindings(Id,RigId,CoverId,ShellId,FurnitureId,s.Settings.Seed,
            s.Creatures.OrderBy(v=>v.Id).Select(v=>new ActorRecipe(v.Id,v.Species,Variant(v.Id),GeometryDigest(v.Species,Variant(v.Id)))).ToArray(),
            s.Chunks.OrderBy(v=>v.X).ThenBy(v=>v.Y).Select(v=>new ChunkRecipe(v.X,v.Y)).ToArray(),
            (s.Gameplay?.Buildings??[]).OrderBy(v=>v.Id).Select(v=>new RoomRecipe(v.Id,v.Kind,accents.GetValueOrDefault(v.Id,"original"))).ToArray());
        m.Validate();return m;
    }
    private void Validate()
    {
        if(Revision!=Id||Rig!=RigId||Cover!=CoverId||Shell!=ShellId||Furniture!=FurnitureId||
          Actors is not {Length:<=512}||Chunks is not {Length:>0 and <=64}||Rooms is not {Length:<=4096}||
          Actors.Any(a=>a==null||a.Id==Guid.Empty||a.Species is not("ground" or "sun")||a.Variant!=Variant(a.Id)||a.Geometry!=GeometryDigest(a.Species,a.Variant))||
          Rooms.Any(a=>a==null||a.Id==Guid.Empty||a.Kind is not("house" or "workshop" or "restaurant" or "town_hall")||a.Accent is not("original" or "sage" or "ochre" or "indigo"))||
          Chunks.Any(c=>c==null)||Actors.DistinctBy(a=>a.Id).Count()!=Actors.Length||Rooms.DistinctBy(a=>a.Id).Count()!=Rooms.Length||
          Chunks.Distinct().Count()!=Chunks.Length||!Actors.SequenceEqual(Actors.OrderBy(a=>a.Id))||!Rooms.SequenceEqual(Rooms.OrderBy(a=>a.Id))||
          !Chunks.SequenceEqual(Chunks.OrderBy(c=>c.X).ThenBy(c=>c.Z)))throw new InvalidDataException("Unknown, noncanonical or inconsistent world recipe registration.");
    }
    internal bool Equivalent(WorldRecipeBindings other)=>WorldSeed==other.WorldSeed&&Actors.SequenceEqual(other.Actors)&&Chunks.SequenceEqual(other.Chunks)&&Rooms.SequenceEqual(other.Rooms);
    internal WorldStamp Bind(WorldStamp stamp)
    {
        // Canonical record order+strict recipe catalogue; existing fingerprint still binds moving props, furnishings, occupants and stock states.
        using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.ASCII.GetBytes(stamp.Fingerprint));sha.AppendData(JsonSerializer.SerializeToUtf8Bytes(this));
        return new(stamp.WorldKey,Convert.ToHexStringLower(sha.GetHashAndReset()));
    }
    internal static Transport Read(string text)
    {
        try{
            var t=JsonSerializer.Deserialize<Transport>(text,new JsonSerializerOptions{MaxDepth=12,AllowDuplicateProperties=false});
            if(t?.Registrations==null||string.IsNullOrEmpty(t.LegacyManifest))throw new InvalidDataException("Missing world recipe descriptor.");
            t.Registrations.Validate();return t;
        }catch(JsonException e){throw new InvalidDataException("Invalid world recipe descriptor.",e);}
    }
}
