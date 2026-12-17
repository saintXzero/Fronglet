#if FRONGLET_ASSET_KIT_TESTS
using System.Numerics;
using System.Security.Cryptography;
using Fronglet.Actors3D;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;

internal static class AssetChecks
{
    internal static string Hash(FrongSculpt s)
    {
        using var mem=new MemoryStream();using var w=new BinaryWriter(mem);
        w.Write(RigIdentity.Revision);w.Write(s.Species);w.Write(s.Variant);
        foreach(var pigment in s.Rgb)w.Write(pigment);
        foreach(var part in s.Parts){w.Write((int)part.Joint);
            foreach(var f in part.Faces){foreach(var v in new[]{f.A,f.B,f.C}){w.Write(v.X);w.Write(v.Y);w.Write(v.Z);}w.Write((byte)f.Dye);}}
        return Convert.ToHexStringLower(SHA256.HashData(mem.ToArray()));
    }
    internal static void Run()
    {
        int n=0;void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);n++;}
        bool Close(float a,float b,float tolerance=.00005f)=>Math.Abs(a-b)<tolerance;
        var id=Guid.Parse("00112233-4455-6677-8899-aabbccddeeff");
        Check(RigIdentity.CosmeticSeed(id)==0xff138f15u,"RFC 4122 / FNV-1a golden vector");
        var fingerprints=new HashSet<string>();
        foreach(string species in new[]{"ground","sun"})for(int v=0;v<4;v++){
            var s=FrongSculpt.Make(species,v);var k=new RigState(s);string hash=Hash(s);
            Check(hash==Hash(FrongSculpt.Make(species,v))&&fingerprints.Add(hash),"deterministic distinct identity");
            Check(hash==RigIdentity.GeometryDigest(species,v),"frozen mesh and pigment cross-check: version rather than mutate");
            int tri=s.Parts.Sum(p=>p.Faces.Length);Check(tri is >450 and <2600,"bounded mesh complexity");
            foreach(var p in s.Parts){Check(p.Faces.All(f=>V.Dot(V.Normalize(V.Cross(f.B-f.A,f.C-f.A)),f.Normal)>.999f&&Math.Abs(f.Normal.LengthSquared()-1)<.00001f),"unit outward triangle normals");}
            k.Update(new(FrongPoseMode.Idle,0,0));var (min,max)=k.Extents(M.Identity);
            Check(Close(min.Y,0)&&max.Y is >.19f and <=.23f,"sole/door height");
            Check((max.X-min.X)<.21f&&(max.Z-min.Z)>.08f,"door width and actual nonplanar body");
            Check(Close(k.Socket("foot").Y,0)&&k.Socket("head").Y>k.Socket("hand.r").Y,"anatomical anchors");
            Check(k.Socket("hand.l").X<0&&k.Socket("hand.r").X>0,"signed hand sockets");
            var standing=k.Extents(M.Identity);var side=k.Extents(M.CreateRotationY(MathF.PI/2));
            Check(standing.Max.X-standing.Min.X>1.3f*(side.Max.X-side.Min.X),"side and front silhouette differ physically");
            foreach(var posture in Enum.GetValues<FrongPoseMode>()){
                k.Update(new(posture,.9f,.4f));
                var (a,b)=k.Extents(M.Identity);Check(a.X<b.X&&a.Y<b.Y&&a.Z<b.Z,"finite positive extents "+posture);
                Check(a.Y>=-.0002f||posture==FrongPoseMode.Held,$"{posture}: penetrating floor {a.Y}");
                if(RigState.Recumbent(posture)){
                    Check(Close(a.Y,0)&&k.Socket("head").Z<k.Socket("foot").Z,"prone supported with head to -Z");
                    Check(k.Visible[9]&&!k.Visible[8],"eyelid geometry swap");
                }
                if(posture==FrongPoseMode.Sleep)Check(b.X-a.X<=.16f&&b.Z-a.Z<=.24f,"mattress clearance");
                if(posture==FrongPoseMode.Crushed)Check(b.Y-a.Y<.04f,"flattened corpse not standing");
            }
            k.Update(new(FrongPoseMode.Walk,0,0));var zero=k.Matrices[6];k.Update(new(FrongPoseMode.Walk,MathF.Tau,9));var wrapped=k.Matrices[6];
            Check(V.Distance(zero.Translation,wrapped.Translation)<.000001f,"walk phase wraps from physical travel, not time");
            k.Update(new(FrongPoseMode.Walk,MathF.PI/2,0));Check(k.Matrices[6].Translation.Z>k.Matrices[7].Translation.Z,"alternating foot travel");
            k.Update(new(FrongPoseMode.Idle,0,1,true));var locked=k.Matrices.ToArray();k.Update(new(FrongPoseMode.Idle,4,19,true));
            Check(locked.SequenceEqual(k.Matrices),"reduced-motion idle invariant");
            k.Update(new(FrongPoseMode.Talk,0,.2f));var jaw=k.Matrices[10];k.Update(new(FrongPoseMode.Idle,0,.2f));Check(jaw!=k.Matrices[10],"jaw opens for talk");
            k.Update(new(FrongPoseMode.Listen,0,0));Check(k.Matrices[2]!=k.Matrices[3],"listening uses asymmetric ears");
            Console.WriteLine($"recipe={species}/{v} triangle_pool={tri} standing_m={max.X-min.X:F3}x{max.Y-min.Y:F3}x{max.Z-min.Z:F3} sha256={hash}");
        }
        try{FrongSculpt.Make("mascot",0);throw new IOException("unexpected species accepted");}catch(ArgumentOutOfRangeException){n++;}
        Console.WriteLine($"FRONGLET_MOSSBUD_PURE_OK checks={n}");
    }
}
#endif
