using System.Collections.Immutable;
using System.Numerics;
using V=System.Numerics.Vector3;

namespace Fronglet.Actors3D;

internal enum Joint { Vest, Head, EarL, EarR, ArmL, ArmR, LegL, LegR, OpenEyes, ShutEyes, Jaw }
internal enum Dye : byte { Ink, Shadow, Fur, Light, ShirtDark, Shirt, ShirtLight, Cream }
internal readonly record struct Facet(V A,V B,V C,V Normal,Dye Dye);
internal sealed record Section(Joint Joint, ImmutableArray<Facet> Faces, ImmutableArray<V> HullSamples, V Min,V Max);
internal sealed record FrongSculpt(string Species,int Variant,ImmutableArray<Section> Parts,ImmutableArray<uint> Rgb)
{
    internal static readonly ImmutableArray<V> Pivots = [
        new(0,74,0),new(0,112,0),new(-47,163,0),new(47,163,0),
        new(-33,91,0),new(33,91,0),new(-18,50,0),new(18,50,0),
        new(0,112,0),new(0,112,0),new(0,126,37)];
    internal static readonly ImmutableArray<int> Parents=[-1,0,1,1,0,0,-1,-1,1,1,1];

    // Author in integer millimetres. Production coordinates are local to the anatomical pivot in metres.
    private readonly record struct Ring(float Y,float X,float Z,float Rx,float Rz);
    private sealed class Clay(Joint joint)
    {
        internal readonly List<Facet> Faces=[];
        private static readonly (float x,float z)[] Oct=[(-.64f,-1),(.64f,-1),(1,-.60f),(1,.58f),(.63f,1),(-.63f,1),(-1,.58f),(-1,-.60f)];
        private V Local(V v)=>(v-Pivots[(int)joint])*.001f;
        private void Tri(V a,V b,V c,V outwards,Dye d)
        {
            V n=V.Cross(b-a,c-a); if(n.LengthSquared()<1e-8f)return;
            if(V.Dot(n,outwards)<0){(b,c)=(c,b);n=-n;}
            Faces.Add(new(Local(a),Local(b),Local(c),V.Normalize(n),d));
        }
        // Layered clipped profiles share edges instead of overlapping stacks of boxes.
        internal void Loaf(Dye d,params Ring[] rings)
        {
            var layers=rings.Select(r=>Oct.Select(p=>new V(r.X+p.x*r.Rx,r.Y,r.Z+p.z*r.Rz)).ToArray()).ToArray();
            for(int j=0;j<layers.Length-1;j++)for(int i=0;i<8;i++){
                int k=(i+1)&7;var a=layers[j][i];var b=layers[j][k];var c=layers[j+1][k];var e=layers[j+1][i];
                var outwards=new V(Oct[i].x+Oct[k].x,0,Oct[i].z+Oct[k].z);
                Tri(a,b,c,outwards,d);Tri(a,c,e,outwards,d);
            }
            for(int i=1;i<7;i++){Tri(layers[0][0],layers[0][i],layers[0][i+1],-V.UnitY,d);
                Tri(layers[^1][0],layers[^1][i],layers[^1][i+1],V.UnitY,d);}
        }
        // A stepped, bevelled raised inlay in the *front* surface; no textures or camera-facing cards.
        internal void Inlay(float x,float y,float z,float w,float h,float depth,float bevel,Dye d)
        {
            V[] ring=[new(x-w+bevel,y-h,z),new(x+w-bevel,y-h,z),new(x+w,y-h+bevel,z),new(x+w,y+h-bevel,z),
                new(x+w-bevel,y+h,z),new(x-w+bevel,y+h,z),new(x-w,y+h-bevel,z),new(x-w,y-h+bevel,z)];
            for(int i=1;i<7;i++) {Tri(ring[0],ring[i],ring[i+1],-V.UnitZ,d);
                Tri(ring[0]+V.UnitZ*depth,ring[i]+V.UnitZ*depth,ring[i+1]+V.UnitZ*depth,V.UnitZ,d);}
            for(int i=0;i<8;i++){var a=ring[i];var b=ring[(i+1)&7];var n=(a+b)*.5f-new V(x,y,z);
                Tri(a,b,b+V.UnitZ*depth,n,d);Tri(a,b+V.UnitZ*depth,a+V.UnitZ*depth,n,d);}
        }
        internal Section Finish()
        {
            var samples=Faces.SelectMany(f=>new[]{f.A,f.B,f.C}).Distinct().ToImmutableArray();
            return new(joint,Faces.ToImmutableArray(),samples,samples.Aggregate(V.Min),samples.Aggregate(V.Max));
        }
    }
    internal static FrongSculpt Make(string species,int variant)
    {
        if(species is not ("ground" or "sun") || (uint)variant>=4)throw new ArgumentOutOfRangeException(nameof(species),"Unknown immutable recipe.");
        bool sun=species=="sun";
        ImmutableArray<uint> swatches=sun
            ?[0x393d38,0xbd863e,0xe7b849,0xffdb77,0x44696d,0x57939a,0x97c6b5,0xfff0cc]
            :[0x393c35,0x876142,0xb98c5d,0xddb780,0x476853,0x698969,0xb2bf88,0xfff0ce];
        var p=Enumerable.Range(0,11).Select(i=>new Clay((Joint)i)).ToArray();
        var body=p[0]; // small belted, pear-shaped moss coat. Low contrast back; bright stitched heart-side fastener.
        body.Loaf(Dye.ShirtDark,new(39,0,-2,21,17),new(48,0,-2,30,22),new(89,0,-2,31,21),new(101,0,0,21,15));
        body.Loaf(Dye.Shirt,new(48,0,0,30,23),new(56,0,0,33,25),new(88,0,0,33,23),new(102,0,0,21,16));
        body.Inlay(-8,77,21,12,8,2,3,Dye.ShirtLight);
        body.Loaf(Dye.Shadow,new(95,0,0,20,16),new(110,0,1,22,18),new(117,0,0,21,15));
        var head=p[1]; // continuous cheek, jaw, brow and tapered back of skull.
        head.Loaf(Dye.Fur,new(100,0,5,23,18),new(111,0,4,43,32),new(127,0,0,54,39),
            new(151,0,-2,55,43),new(171,0,-3,49,39),new(181,0,-6,32,28),new(185,0,-5,20,18));
        head.Loaf(Dye.Light,new(109,0,28,21,8),new(117,0,35,28,7),new(124,0,34,27,9),new(128,0,31,18,8));
        head.Loaf(Dye.Ink,new(123,0,40,4,3),new(128,0,42,6,3),new(131,0,40,4,3));
        // Broad pointed tufts, offset by identity but with the same frontal fit.
        int flick=(variant&1)==0?-1:1, bend=sun?8:6;
        head.Loaf(Dye.Fur,new(175,-3,-9,16,13),new(191,0,-10,11,8),new(sun?208:198,flick*bend,-13,2,3));
        head.Loaf(Dye.Light,new(178,10,1,9,10),new(188,12,1,7,7),new(sun?200:193,18,-2,2,3));
        if(sun)head.Loaf(Dye.Shadow,new(179,-13,-3,9,9),new(190,-17,-5,7,5),new(199,-20,-7,2,2));
        for(int side=0;side<2;side++){
            int s=side==0?-1:1;var ear=p[2+side];int spread=s*(59+((variant>>1)&1)*2);
            ear.Loaf(Dye.Shadow,new(112,spread,-2,4,7),new(122,s*65,0,10,13),new(144,s*66,0,13,16),
                new(156,s*59,-1,14,18),new(165,s*49,-2,7,10));
            ear.Loaf(Dye.Fur,new(123,spread,4,5,6),new(137,s*65,4,11,13),new(154,s*59,4,13,16),new(162,s*50,2,6,9));
            ear.Loaf(Dye.Light,new(139,s*64,15,3,2),new(148,s*62,18,5,2),new(154,s*57,15,2,2));
            var arm=p[4+side];
            arm.Loaf(Dye.ShirtDark,new(67,s*36,1,8,10),new(81,s*35,1,11,11),new(93,s*29,0,9,10));
            arm.Loaf(Dye.Fur,new(47,s*38,4,5,7),new(52,s*39,5,10,10),
                new(65,s*38,4,11,10),new(74,s*36,0,7,8));
            var leg=p[6+side];
            leg.Loaf(Dye.Shadow,new(9,s*18,0,10,10),new(38,s*17,-2,11,10),new(52,s*17,0,9,9));
            leg.Loaf(Dye.Fur,new(0,s*18,9,13,18),new(6,s*18,11,16,20),new(16,s*18,8,15,17),new(20,s*18,3,10,10));
            var open=p[8];var shut=p[9];float ex=s*19;
            open.Inlay(ex,149,35,12,19,7,5,Dye.Ink);
            open.Inlay(ex,149,40,10,17,4,4,Dye.Cream);
            open.Inlay(ex-s,147,44,4,10,2,2,Dye.Ink);
            // The lid is physically distinct markup, not an alpha mask.
            shut.Inlay(ex,144,36,11,3,8,2,Dye.Shadow);
        }
        p[10].Inlay(0,118,39,7,3,4,2,Dye.Ink);
        return new(species,variant,p.Select(x=>x.Finish()).ToImmutableArray(),swatches);
    }
}
