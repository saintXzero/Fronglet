using System.Numerics;

namespace Fronglet.Props.GroundCover;

// A cosmetic field, deliberately unable to mutate terrain, invent items or consume the simulation RNG.
public interface IMeadowSurface
{
    // Entire disc must lie on the physical surface, not cross a diagonal shore or a void.
    bool Supports(Vector2 p, float radius, bool water);
}
public readonly record struct Sprig(int X4,int Z4,ushort Heading,byte Scale100,byte Tint,bool Water)
{
    public Vector2 Position=>new(X4*.25f,Z4*.25f);
}
public readonly record struct MeadowPad(float X0,float Z0,float X1,float Z1)
{
    public bool Contains(Vector2 p)=>p.X>=X0&&p.X<=X1&&p.Y>=Z0&&p.Y<=Z1;
    public static MeadowPad At(Vector2 p,float r)=>new(p.X-r,p.Y-r,p.X+r,p.Y+r);
}
public static class MeadowV1
{
    public const int Version=1, MaxTuftsPerChunk=208,MaxRipplesPerChunk=18;
    public const string Id="meadow.woven.v1";
    private const int Step=17;
    private static uint Mix(uint h){h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;return h^(h>>16);}
    private static uint Hash(int seed,int x,int z,uint salt)=>Mix(unchecked((uint)seed^(uint)x*0x9e3779b9u^(uint)z*0xc2b2ae35u)^salt);
    private static float Unit(uint h)=>(h>>8)*(1f/16777216);
    private static float Smooth(float x)=>x*x*(3-2*x);
    private static float Field(int seed,Vector2 p,int spacing,uint salt)
    {
        float fx=p.X/spacing,fz=p.Y/spacing;int x=(int)MathF.Floor(fx),z=(int)MathF.Floor(fz);
        float u=Smooth(fx-x),v=Smooth(fz-z);
        float a=float.Lerp(Unit(Hash(seed,x,z,salt)),Unit(Hash(seed,x+1,z,salt)),u);
        float b=float.Lerp(Unit(Hash(seed,x,z+1,salt)),Unit(Hash(seed,x+1,z+1,salt)),u);
        return float.Lerp(a,b,v);
    }
    // Continuous across all chunk borders; the same field drives the soil's dry hue and tuft density.
    public static float MeadowWeight(int seed,Vector2 p)=>.69f*Field(seed,p,103,0x106ed833u)+.31f*Field(seed,p,257,0x6a12fe41u);
    private static int DivFloor(int x,int d)=>(int)Math.Floor((double)x/d);
    public static Sprig[] Generate(int seed,int chunkX,int chunkZ,int width,int depth,IMeadowSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        int x0=checked(chunkX*width),z0=checked(chunkZ*depth),x1=checked(x0+width),z1=checked(z0+depth);
        if(width<=0||depth<=0||width>800||depth>800)throw new ArgumentOutOfRangeException(nameof(width));
        List<(uint Rank,Sprig S)> grass=[],water=[];
        for(int z=DivFloor(z0,Step);z<=DivFloor(z1-1,Step);z++)for(int x=DivFloor(x0,Step);x<=DivFloor(x1-1,Step);x++){
            // Centimetre coordinates quantized to quarters. Fixed absolute source lattice;
            // no chunk-local resets at the non-multiple-of-17 width/depth border.
            int qx=checked(x*Step*4+(int)(Hash(seed,x,z,0x834f1bu)%(Step*4))),
                qz=checked(z*Step*4+(int)(Hash(seed,x,z,0x4ff8a2u)%(Step*4)));
            if(qx<x0*4||qz<z0*4||qx>=x1*4||qz>=z1*4)continue;
            Vector2 p=new(qx*.25f,qz*.25f);float w=MeadowWeight(seed,p);
            float threshold=.024f+.50f*Smooth(Math.Clamp((w-.34f)/.35f,0f,1f));
            float choice=Unit(Hash(seed,x,z,0x98f113ac));
            bool wet=choice<.11f&&surface.Supports(p,6.1f,true);
            if(!wet&&(choice>=threshold||!surface.Supports(p,5.9f,false)))continue;
            uint h=Hash(seed,x,z,0x435dec11);byte scale=(byte)(77+(h>>16)%37);
            var s=new Sprig(qx,qz,(ushort)h,scale,(byte)((h>>24)&7),wet);
            (wet?water:grass).Add((Hash(seed,x,z,0x08d40ffau),s));
        }
        // Select a spatially distributed cap, not just first rows of dense chunks.
        static void Clip(List<(uint Rank,Sprig S)> a,int max){
            a.Sort((l,r)=>{int i=l.Rank.CompareTo(r.Rank);if(i!=0)return i;
                i=l.S.X4.CompareTo(r.S.X4);return i!=0?i:l.S.Z4.CompareTo(r.S.Z4);});
            if(a.Count>max)a.RemoveRange(max,a.Count-max);
        }
        Clip(grass,MaxTuftsPerChunk);Clip(water,MaxRipplesPerChunk);
        var result=new Sprig[grass.Count+water.Count];int j=0;
        foreach(var a in grass)result[j++]=a.S;foreach(var a in water)result[j++]=a.S;
        return result;
    }
    // Binary, culture-free, visual-only binding fingerprint. Not an authentication primitive.
    public static ulong Fold(ulong h,uint v)=>unchecked((h^v)*1099511628211UL);
    public static ulong Begin(int x,int z)=>Fold(Fold(Fold(14695981039346656037UL,Version),unchecked((uint)x)),unchecked((uint)z));
    public static ulong Fold(ulong h,Sprig s)=>Fold(Fold(Fold(Fold(h,unchecked((uint)s.X4)),unchecked((uint)s.Z4)),(uint)s.Heading|((uint)s.Scale100<<16)),(uint)s.Tint|(s.Water?256u:0u));
}
