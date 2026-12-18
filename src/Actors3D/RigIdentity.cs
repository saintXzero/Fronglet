namespace Fronglet.Actors3D;

/// <summary>Stable cross-runtime seed. A presentation ID never draws from a world's RNG.</summary>
public static class RigIdentity
{
    public const string Revision = "fronglet.frong-rig.mossbud.v1";
    public static uint CosmeticSeed(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        uint hash=2166136261;
        foreach(byte b in bytes) hash=unchecked((hash^b)*16777619u);
        return hash;
    }
    public static int Variant(Guid id) => (int)(CosmeticSeed(id)&3);
    /// <summary>Frozen authored triangle/colour catalogue; not a pose, framebuffer, or game-state hash.</summary>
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
        _=>throw new ArgumentOutOfRangeException(nameof(variant),"Unsupported immutable rig identity.")
    };
}
