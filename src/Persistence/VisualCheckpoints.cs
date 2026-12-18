using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Fronglet.Simulation;

namespace Fronglet.Persistence;

/// <summary>Opaque, bounded, immutable Core envelope; no rendering engine/catalogue dependency.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record VisualCheckpoint(int Version, string WorldKey, string Fingerprint,
    int PlainBytes, string PackedSha256, string PackedBase64)
{
    public const int Schema = 1, WorldNextSchema = 2, MaxPacked = 2 * 1024 * 1024, MaxPlain = 16 * 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static bool IsDigest(string? v) => v is {Length:64} && v.All(ch=>ch is >= '0' and <= '9' or >= 'a' and <= 'f');
    public void ValidateEnvelope(string? expectedKey)
    {
        if (Version is not (Schema or WorldNextSchema) || !Guid.TryParseExact(WorldKey, "N", out var key) || key == Guid.Empty ||
            (expectedKey != null && WorldKey != expectedKey) || !IsDigest(Fingerprint) || !IsDigest(PackedSha256) ||
            PlainBytes is <= 0 or > MaxPlain || string.IsNullOrEmpty(PackedBase64) || PackedBase64.Length > (MaxPacked+2)/3*4)
            throw new InvalidDataException("Invalid or incompatible visual checkpoint envelope.");
        _ = Packed();
    }
    private byte[] Packed()
    {
        byte[] packed;
        try { packed = Convert.FromBase64String(PackedBase64); }
        catch (FormatException e) { throw new InvalidDataException("Malformed visual checkpoint encoding.", e); }
        if(packed.Length is <=0 or > MaxPacked || Convert.ToHexStringLower(SHA256.HashData(packed)) != PackedSha256)
            throw new InvalidDataException("Invalid visual checkpoint bytes or digest.");
        return packed;
    }
    public string Unpack(string expectedKey)
    {
        ValidateEnvelope(expectedKey);
        var packed = Packed();
        byte[] raw = new byte[PlainBytes];
        using var decoder = new BrotliDecoder();
        if (decoder.Decompress(packed, raw, out var consumed, out var written) != OperationStatus.Done ||
            consumed != packed.Length || written != raw.Length)
            throw new InvalidDataException("Visual descriptor length does not match bounded decompression.");
        try { return Utf8.GetString(raw); } catch (DecoderFallbackException e) { throw new InvalidDataException("Visual descriptor is not UTF-8.", e); }
    }
    public static VisualCheckpoint Pack(string worldKey,string fingerprint,string json,int schema=Schema)
    {
        int count=Utf8.GetByteCount(json);
        if(count is <=0 or >MaxPlain) throw new InvalidDataException("Visual descriptor exceeds plain byte limit.");
        var plain=Utf8.GetBytes(json);
        byte[] packed=new byte[Math.Min(MaxPacked,BrotliEncoder.GetMaxCompressedLength(plain.Length))];
        if(!BrotliEncoder.TryCompress(plain,packed,out int used,quality:4,window:20))
            throw new InvalidDataException("Visual descriptor exceeds packed byte limit.");
        var data=packed.AsSpan(0,used);
        var result=new VisualCheckpoint(schema,worldKey,fingerprint,count,Convert.ToHexStringLower(SHA256.HashData(data)),Convert.ToBase64String(data));
        result.ValidateEnvelope(worldKey);return result;
    }
}

// One independently validated transaction payload, not a second file or mutable renderer cache.
public interface IVisualCheckpointCodec
{
    bool EnableNew { get; }
    void Verify(string worldKey, WorldSave snapshot);
    VisualCheckpoint Freeze(string worldKey, WorldSave fresh, WorldSave? committed);
}

public static class VisualCheckpoints
{
    public static void Verify(IVisualCheckpointCodec? codec,string id,WorldSave snapshot)
    {
        if(snapshot.Visuals == null) return;
        if(snapshot.Version != 3 || (snapshot.SaveId is {} target && target!=id))
            throw new InvalidDataException("Visual checkpoint belongs to a different world.");
        snapshot.Visuals.ValidateEnvelope(id);
        (codec ?? throw new InvalidDataException("A compatible visual catalogue is required to open this checkpoint.")).Verify(id,snapshot);
    }

    public static WorldSave Prepare(IVisualCheckpointCodec? codec,string id,WorldSave fresh,WorldSave? committed)
    {
        if((committed?.SaveId is {} oldKey && oldKey!=id)||(fresh.SaveId is {} newKey && newKey!=id))
            throw new InvalidDataException("Visual checkpoint world mismatch.");
        if(committed!=null) Verify(codec,id,committed);
        // Pre-frozen unsaved roll-forward captures are permitted only if bound to their actual world state.
        if(fresh.Visuals!=null){Verify(codec,id,fresh);return fresh;}
        if(codec?.EnableNew!=true && committed?.Visuals==null && fresh.RoomStyles==null) return fresh;
        if(fresh.Version!=3||codec==null)throw new InvalidDataException("A compatible v3 visual checkpoint codec is required.");
        return fresh with { Visuals=codec.Freeze(id,fresh,committed) };
    }
}
