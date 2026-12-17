using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text;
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
    public bool TryKit(SourceIdentity identity,string kind,string stage,out Kit? kit)
    {
        kit=null;
        return entries.TryGetValue(identity,out var e) && e.Kind==kind && e.Stage==stage && e.RecipeHash!=null && kits.TryGetValue(e.RecipeHash,out kit);
    }
}

public sealed class FrozenVisualCheckpoints : IVisualCheckpointCodec
{
    private readonly Lazy<Library> catalogue;
    public bool EnableNew {get;}
    public FrozenVisualCheckpoints(Library library,bool enableNew=false) : this(new Lazy<Library>(()=>library),enableNew) {}
    private FrozenVisualCheckpoints(Lazy<Library> catalogue,bool enableNew){this.catalogue=catalogue;EnableNew=enableNew;}
    // Project reads are lazy. Listing a save hub does not instantiate any world or load art.
    public static FrozenVisualCheckpoints Open(Func<string,string> readProjectFile,bool enableNew=false) =>
        new(new Lazy<Library>(()=>
        {
            static T Good<T>(Result<T> r) where T:class => r.Ok ? r.Value! : throw new InvalidDataException(r.Error!.Code);
            string[] paths=["trees/small-deciduous.v1.json","stones/fieldstone.v1.json","bushes/leafy.v1.json"];
            return Good(Library.Open(readProjectFile("art-src/prop-kits/matte.v2.json"), paths.Select(p=>
                Good(Presets.Parse(readProjectFile("assets/props/presets/"+p)))).ToArray()));
        }),enableNew);

    private static PresentationManifest Decode(VisualCheckpoint payload,string id)
    {
        if(!ManifestCodec.TryRead(payload.Unpack(id),out var m,out var reason)||m==null)throw new InvalidDataException(reason);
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
        var manifest=Decode(payload,id);
        var stamp=VisualSourceStamp.For(id,snapshot);
        if(manifest.Stamp!=stamp)throw new InvalidDataException("Visual source/checkpoint fingerprint mismatch.");
        Checked(new WorldBridge(catalogue.Value).Reload(snapshot,stamp,manifest));
        return manifest;
    }
    public void Verify(string worldKey,WorldSave snapshot) => _=VerifiedManifest(worldKey,snapshot);
    public VisualCheckpoint Freeze(string worldKey,WorldSave fresh,WorldSave? committed)
    {
        if(fresh.Version!=3||fresh.Props==null)throw new InvalidDataException("Restore and capture the legacy world before freezing visual recipes.");
        var stamp=VisualSourceStamp.For(worldKey,fresh);
        var old=committed?.Visuals==null ? null : Decode(committed.Visuals,worldKey);
        // Caller VisualCheckpoints.Prepare verifies committed against its own gameplay first.
        var expected=old==null?null:VisualSourceStamp.For(worldKey,committed!);
        var m=Checked(new WorldBridge(catalogue.Value).Reconcile(fresh,stamp,old,expected));
        return VisualCheckpoint.Pack(worldKey,stamp.Fingerprint,ManifestCodec.Write(m));
    }
    public static FrozenVisualBindings ReadBindings(VisualCheckpoint? checkpoint,string worldKey)
    {
        if(checkpoint==null)return FrozenVisualBindings.Empty;
        var m=Decode(checkpoint,worldKey);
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
        return new(entries,kits);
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
