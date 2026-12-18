using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;

namespace Fronglet.Props.LandscapeFlora;

/// <summary>Original, finite silhouette library. Coordinates are physical metres, Y up. No simulation or Godot dependency.</summary>
public enum FloraFamily { CrownOak, SilverAlder, RidgeFir, SpindleFan, HeathCushion, Saltbrush }
public readonly record struct FloraKey(FloraFamily Family, int Sibling)
{
    public const int Siblings = 4;
    public const int Capacity = 6 * Siblings;
    public int Index => (int)Family * Siblings + Sibling;
    public bool Tree => Family <= FloraFamily.RidgeFir;
}
public sealed record FloraShape(FloraKey Key, ImmutableArray<Surface> Surfaces,
    ImmutableArray<Material> Materials, Bounds Bounds)
{
    public int TriangleCount => Surfaces.Sum(s => s.Indices.Length / 3);
}
public static class FloraGenerator
{
    // One immutable identity salt per prop, independent of camera, enumeration order and drag.
    public static uint Identity(int seed, Guid id, out int birthX, out int birthY, out bool generated)
    {
        Span<byte> bytes = stackalloc byte[16]; id.TryWriteBytes(bytes);
        uint a = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        birthX = BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]);
        birthY = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        int savedSeed = BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]);
        uint originHash = unchecked((uint)seed ^ (uint)birthX * 374761393u ^ (uint)birthY * 668265263u);
        originHash = unchecked((originHash ^ (originHash >> 13)) * 1274126177u);
        generated = savedSeed == seed && a == (originHash ^ (originHash >> 16))
            && Math.Abs((long)birthX) < 100000 && Math.Abs((long)birthY) < 100000;
        uint key=unchecked(2166136261u ^ (uint)seed);
        foreach (byte value in bytes) key=unchecked((key ^ value) * 16777619u);
        return Mix(key);
    }
    private static uint Mix(uint k)
    {
        k=unchecked((k ^ (k>>16))*0x7feb352du); k=unchecked((k ^ (k>>15))*0x846ca68bu);
        return k ^ (k>>16);
    }
    public static FloraKey Choose(bool tree, uint identity, bool wetEdge, int birthX, int birthY, int seed)
    {
        // A broad soil band encourages neighboring plants to agree; local identity still breaks up single-species stands.
        var patch=Mix(unchecked((uint)seed ^ (uint)((int)Math.Floor(birthX/8d))*173u ^ (uint)((int)Math.Floor(birthY/8d))*0x8dd73u));
        int preferred=wetEdge?1:(int)(patch%3);
        int family=(identity%100 < (wetEdge?77u:64u)) ? preferred : (int)(Mix(identity^19)%3);
        // Low heaths on dry banks; moist scrub spreads horizontally.
        if(!tree) family=wetEdge && family==1?2:family;
        return new((FloraFamily)(family+(tree?0:3)),(int)((identity>>12)%FloraKey.Siblings));
    }

    private sealed class PaintLayer(string role, int slot)
    {
        readonly List<Vector3> v=[], n=[]; readonly List<ushort> ix=[];
        public int Count=>ix.Count;
        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 outside)
        {
            var normal=Vector3.Cross(b-a,c-a); if(normal.LengthSquared()<1e-16f) return;
            if(Vector3.Dot(normal,outside)<0){(b,c)=(c,b);normal=-normal;}
            normal=Vector3.Normalize(normal); ushort start=checked((ushort)v.Count);
            v.AddRange([a,b,c]); n.AddRange([normal,normal,normal]); ix.AddRange([start,(ushort)(start+1),(ushort)(start+2)]);
        }
        public Surface Finish()=>new(role,slot,[..v],[..n],[..ix]);
    }
    private sealed class Draft(FloraKey key)
    {
        readonly PaintLayer[] layers=[new("stem",0),new("leaf-shade",1),new("leaf-body",2),new("leaf-tip",3)];
        uint state=Mix((uint)(key.Index + 1)*34693u);
        float Random(){state=unchecked(state*1664525u+1013904223u);return (state>>8)/16777216f;}
        float Between(float lo,float hi)=>lo+(hi-lo)*Random();
        float turn;
        Vector3 World(Vector3 v)
        {
            float c=MathF.Cos(turn),s=MathF.Sin(turn);
            return new(v.X*c+v.Z*s,v.Y,-v.X*s+v.Z*c);
        }
        void Stem(Vector3 a,Vector3 b,float baseRadius,float tipRadius)
        {
            // Polygon tube around the actual limb axis, closed at both ends; no loose nodes, crossed cards or alpha.
            a=World(a); b=World(b); var axis=Vector3.Normalize(b-a);
            var u=Vector3.Normalize(Vector3.Cross(axis,Math.Abs(axis.Y)>.9f?Vector3.UnitX:Vector3.UnitY));
            var v=Vector3.Cross(axis,u);
            const int count=5;
            for(int i=0;i<count;i++){
                float t=MathF.Tau*i/count,t1=MathF.Tau*(i+1)/count;
                var e=u*MathF.Cos(t)+v*MathF.Sin(t);var f=u*MathF.Cos(t1)+v*MathF.Sin(t1);
                var a0=a+e*baseRadius;var a1=a+f*baseRadius;var b0=b+e*tipRadius;var b1=b+f*tipRadius;
                layers[0].Face(a0,a1,b1,e+f);layers[0].Face(a0,b1,b0,e+f);
                layers[0].Face(a,a1,a0,-axis);layers[0].Face(b,b0,b1,axis);
            }
        }
        // Three unequal, slightly displaced rings around an ellipsoid; a pointed conifer skirt instead has a deep lower brim.
        void Mass(Vector3 local,float w,float h,float d,int coat,bool skirt=false)
        {
            var c=World(local); const int sides=7;float az=Between(-.35f,.35f);
            float[] levels = skirt?[-.82f,-.58f,.08f]:[-.65f,.04f,.62f];
            float[] girths = skirt?[.74f,1f,.57f]:[.67f,1f,.77f];
            var corners=new Vector3[3,sides];var rim=new float[sides];
            for(int i=0;i<sides;i++)rim[i]=Between(.88f,1.12f);
            float lean=Between(-.12f,.12f);
            Vector3 Cap(float y,float z)=>c+World(new(lean*w*y,h*y,z*d));
            var bottom=Cap(-1,0); var top=Cap(1,.03f);
            for(int row=0;row<3;row++)for(int i=0;i<sides;i++){
                float t=az+(i+.16f*(row%2))*MathF.Tau/sides;
                float r=girths[row]*rim[i];float y=levels[row]+Between(-.06f,.06f);
                corners[row,i]=c+World(new((MathF.Cos(t)*r+lean*y)*w,h*y,MathF.Sin(t)*d*r));
            }
            void Tri(Vector3 a,Vector3 b,Vector3 q,int m)=>layers[m].Face(a,b,q,(a+b+q)/3-c);
            for(int i=0;i<sides;i++){int j=(i+1)%sides;
                Tri(bottom,corners[0,j],corners[0,i],1);
                for(int row=0;row<2;row++){
                    var a=corners[row,i];var b=corners[row,j];var q=corners[row+1,i];var r=corners[row+1,j];
                    int ink=row==0?Math.Max(1,coat-1):coat;
                    Tri(a,b,q,ink);Tri(b,r,q,ink);
                }
                Tri(corners[2,i],corners[2,j],top,Math.Min(3,coat+1));
            }
        }
        public FloraShape Build()
        {
            turn=.34f+key.Sibling*.71f;float stretch=Between(.94f,1.04f);
            switch(key.Family){
            case FloraFamily.CrownOak:{
                var crotch=new Vector3(Between(-.015f,.015f),.193f,0);Stem(Vector3.Zero,crotch,.028f,.018f);
                for(int k=0;k<4;k++){float t=(k+.13f)*MathF.Tau/4;var off=new Vector3(MathF.Cos(t),0,MathF.Sin(t))*Between(.067f,.09f);
                    var elbow=crotch+off*.66f+Vector3.UnitY*Between(.018f,.034f);var tip=crotch+off+Vector3.UnitY*Between(.081f,.11f);
                    Stem(crotch,elbow,.014f,.011f);Stem(elbow,tip,.011f,.006f);
                    Mass(tip+Vector3.UnitY*.023f,Between(.084f,.108f),.083f*stretch,.093f,2);}
                Mass(crotch+new Vector3(.008f,.176f,-.004f),.099f,.096f*stretch,.10f,2);break;}
            case FloraFamily.SilverAlder:{
                for(int k=0;k<3;k++){float t=k*MathF.Tau/3+.12f;
                    var off=new Vector3(MathF.Cos(t),0,MathF.Sin(t));var root=off*.007f;var joint=off*Between(.027f,.043f)+Vector3.UnitY*.161f;
                    float h=(k==0?.402f:k==1?.311f:.353f)*stretch;
                    var tip=off*Between(.045f,.061f)+Vector3.UnitY*h;Stem(root,joint,.012f,.008f);Stem(joint,tip,.008f,.004f);
                    var fork=Vector3.Lerp(joint,tip,.36f)+off*.045f;Stem(Vector3.Lerp(joint,tip,.18f),fork,.005f,.002f);
                    Mass(fork,.046f,.064f,.052f,2); Mass(tip,.052f,.098f,.056f,2);}
                break;}
            case FloraFamily.RidgeFir:{
                float h=.465f*stretch;Stem(Vector3.Zero,new(0,h*.93f,0),.018f,.003f);
                for(int k=0;k<4;k++){float r=.12f-k*.022f;float y=.165f+k*.078f;Mass(new((k-1.6f)*.003f,y*stretch,0),r,.095f-k*.006f,r*1.04f,k==0?1:2,true);}
                break;}
            case FloraFamily.SpindleFan:{
                for(int k=0;k<6;k++){float t=k*MathF.Tau/6;var end=new Vector3(MathF.Cos(t)*Between(.04f,.073f),Between(.085f,.133f),MathF.Sin(t)*.05f);
                    Stem(Vector3.Zero,end,.006f,.002f);Mass(end,.027f,.035f,.03f,2);}
                Mass(new(0,.132f,0),.032f,.037f,.031f,2);break;}
            case FloraFamily.HeathCushion:{
                Stem(Vector3.Zero,new(0,.044f,0),.007f,.004f);
                for(int k=0;k<6;k++){float t=k*MathF.Tau/6;Mass(new(MathF.Cos(t)*.057f,Between(.039f,.05f),MathF.Sin(t)*.047f),.051f,.033f,.045f,2);}
                Mass(new(.004f,.064f,0),.06f,.036f,.053f,2);break;}
            case FloraFamily.Saltbrush:{
                for(int k=0;k<4;k++){float t=k*MathF.Tau/4;var end=new Vector3(MathF.Cos(t)*.066f,Between(.053f,.085f),MathF.Sin(t)*.057f);
                    Stem(Vector3.Zero,end,.005f,.003f);Mass(end,.04f,.059f,.036f,2);}
                Mass(new(-.009f,.095f,.005f),.038f,.055f,.036f,2);break;}
            default: throw new ArgumentOutOfRangeException(nameof(key));
            }
            var surfaces=layers.Where(l=>l.Count>0).Select(l=>l.Finish()).ToImmutableArray();
            var lo=new Vector3(float.MaxValue);var hi=new Vector3(float.MinValue);
            foreach(var s in surfaces)foreach(var p in s.Positions){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
            return new(key,surfaces,Palette(key.Family),new(lo,hi));
        }
    }
    static ImmutableArray<Material> Palette(FloraFamily f)
    {
        string[] colors=f switch{
          FloraFamily.CrownOak=>["#715237","#385536","#659044","#95AE54"],
          FloraFamily.SilverAlder=>["#B29D79","#3B6752","#588765","#91AB75"],
          FloraFamily.RidgeFir=>["#785F47","#274D44","#3D705A","#729367"],
          FloraFamily.SpindleFan=>["#765C3D","#506033","#879447","#B4AB5E"],
          FloraFamily.HeathCushion=>["#745548","#5A494E","#916578","#B3878A"],
          _=>["#786B51","#455E52","#719181","#A4AF91"]};
        return colors.Select((c,i)=>new Material("flora-"+(int)f+"-"+i,c,900)).ToImmutableArray();
    }
    public static FloraShape Build(FloraKey key)
    {
        if((uint)(int)key.Family>=6 || (uint)key.Sibling>=4)throw new ArgumentOutOfRangeException(nameof(key));
        return new Draft(key).Build();
    }
}
