using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fronglet.Props.Catalogue;

namespace Fronglet.PropWorld;

// Optional sidecar only. No WorldSave/SQLite changes. Recipe data is deduplicated and
// serialized by the existing catalogue Codec, not by a second geometry format.
public sealed record ManifestEntry(SourceIdentity Identity, string Kind, string Stage,
    string? Incarnation, string? RecipeHash, string? Fallback);
public sealed record ManifestRecipe(string Hash, string FrozenJson);
public sealed record PresentationManifest(int SchemaVersion, string ContractRevision, string LibraryRevision,
    WorldStamp Stamp, ImmutableArray<ManifestEntry> Entries, ImmutableArray<ManifestRecipe> Recipes);
public sealed record Reconciliation(Projection Projection, PresentationManifest? Manifest);

public static class ManifestCodec
{
    public const int Schema = 1;
    public const string ContractRevision = "Fronglet.PropWorld/v1/catalogue-v2-mushroom-v2";
    public const int MaxCharacters = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };
    public static string Write(PresentationManifest manifest) => JsonSerializer.Serialize(manifest, Options);
    // Parsing does not establish compatibility. Reconcile validates the caller's checkpoint
    // identity, versions, library revision, references and all frozen recipes before use.
    public static bool TryRead(string json, out PresentationManifest? manifest, out string? error)
    {
        manifest = null;
        error = null;
        if (string.IsNullOrEmpty(json) || json.Length > MaxCharacters) { error = "manifest_length"; return false; }
        try { manifest = JsonSerializer.Deserialize<PresentationManifest>(json, Options); }
        catch (JsonException) { error = "manifest_json"; return false; }
        if (manifest == null) { error = "manifest_missing"; return false; }
        return true;
    }
}
