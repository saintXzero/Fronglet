using System.Numerics;

namespace Fronglet.Props.GroundCover;

// Read-only visual recipe. Fields are evaluated in absolute world space; the tile index is only an
// address for a jittered sample. No chunk seed, allocation order, camera, GUID or simulation RNG.
public static class SwardV2
{
    public const int Cell = 20, Version = 2;
    public const string Id = "landscape.sward.v2";
    // One possible root per cell: a 560 x 380 standard chunk can never exceed 532.
    public const int MaxPerStandardChunk = (560 / Cell) * (380 / Cell);
    public enum Habit { Carpet, Meadow, Straw, Bank }
    // Hash only cosmetic coordinates. Negative input coordinates are preserved by bit conversion.
    private static uint Bits(int seed, int x, int z, uint tag)
    {
        unchecked {
            uint a = (uint)x * 0x85ebca6bu + (uint)z * 0xc2b2ae35u + (uint)seed * 0x27d4eb2du + tag;
            a ^= a >> 15; a *= 0x2c1b3c6du; a ^= a >> 12; a *= 0x297a2d39u; return a ^ (a >> 15);
        }
    }
    private static float Unit(uint v) => (v >> 8) * (1f / 16777216);
    private static float Ease(float x) { x = Math.Clamp(x, 0, 1); return x*x*(3-2*x); }
    private static float Field(int seed, float x, float z, uint tag)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z);
        float sx = Ease(x-i), sz = Ease(z-j);
        return float.Lerp(float.Lerp(Unit(Bits(seed,i,j,tag)), Unit(Bits(seed,i+1,j,tag)), sx),
                          float.Lerp(Unit(Bits(seed,i,j+1,tag)), Unit(Bits(seed,i+1,j+1,tag)), sx), sz);
    }
    // Slow elongated swaths overlaid with shorter lobes, rather than a new independent colour per tuft.
    public static float Density(int seed, Vector2 p)
    {
        float warp = (Field(seed,p.X/112,p.Y/112,0xa99e71u)-.5f)*69;
        float bed = Field(seed,(p.X+.39f*p.Y+warp)/186,(p.Y-.21f*p.X-warp)/82,0x9107fdu);
        float tuft = Field(seed,(p.X+warp)/48,(p.Y-warp)/37,0x59d315u);
        return Ease((.70f*bed + .30f*tuft - .29f)/.46f);
    }
    public static float Dryness(int seed, Vector2 p)
        => Field(seed,(p.X-.42f*p.Y)/159,(p.Y+.20f*p.X)/103,0x65fe19u);
    public static Habit Type(in Sprig s)=>(Habit)(s.Tint/2);
    public static float Clearance(in Sprig s)=>(Type(s) switch {Habit.Carpet=>5.9f,Habit.Meadow=>5.5f,Habit.Straw=>4.8f,_=>4.9f})*s.Scale100*.01f;
    // Absolute rank makes low detail a true subset, even when the visible chunk list or pads change.
    public static uint Score(in Sprig s)=>Bits(0,s.X4,s.Z4,0xa25fb6d3u);
    public static bool KeepFar(in Sprig s)=>Score(s)<0x76000000u;
    public static Sprig[] Generate(int seed, int chunkX, int chunkZ, int width, int depth, IMeadowSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        int x0=checked(chunkX*width),z0=checked(chunkZ*depth);
        if(width<=0 || depth<=0 || width>800 || depth>800)throw new ArgumentOutOfRangeException(nameof(width));
        return Window(seed,x0,z0,width,depth,surface);
    }
    public static Sprig[] Window(int seed,int x0,int z0,int width,int depth,IMeadowSurface surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if(width<=0||depth<=0||width>800||depth>800)throw new ArgumentOutOfRangeException(nameof(width));
        int x1=checked(x0+width),z1=checked(z0+depth);
        List<Sprig> list=[];
        for(int z=(int)Math.Floor((double)z0/Cell);z<=(int)Math.Floor((double)(z1-1)/Cell);z++)
        for(int x=(int)Math.Floor((double)x0/Cell);x<=(int)Math.Floor((double)(x1-1)/Cell);x++){
            uint u = Bits(seed,x,z,0x7b2e31u),v=Bits(seed,x,z,0x38f361u);
            int qx=checked(x*Cell*4+(int)(u%(Cell*4))),qz=checked(z*Cell*4+(int)(v%(Cell*4)));
            var p=new Vector2(qx*.25f,qz*.25f);
            if(p.X<x0||p.X>=x1||p.Y<z0||p.Y>=z1)continue;
            float density=Density(seed,p);
            if(Unit(Bits(seed,x,z,0x5f626du))>.035f+.82f*density)continue;
            if(!surface.Supports(p,1,false))continue;
            // "Bank" is evidence of water on the same loaded authoritative surface, not proximity to
            // an absent neighbouring chunk or the renderer’s edge. Actual soil remains flat in Fronglet.
            const float edge=20;
            bool moist=surface.Supports(p+new Vector2(edge,0),0,true)||surface.Supports(p-new Vector2(edge,0),0,true)
                      ||surface.Supports(p+new Vector2(0,edge),0,true)||surface.Supports(p-new Vector2(0,edge),0,true);
            float dry=Dryness(seed,p);
            var habit=moist?Habit.Bank:dry>.61f?Habit.Straw:(density<.38f||dry<.32f)?Habit.Carpet:Habit.Meadow;
            byte scale=(byte)(74+(int)(32*density)+(int)(v>>26)%20);
            float tilt=Field(seed,p.X/71,p.Y/83,0x481ef1u)*1.8f+.28f*(Unit(v)-.5f);
            float turns=tilt/MathF.Tau;ushort heading=(ushort)((turns-MathF.Floor(turns))*65535);
            var sprig=new Sprig(qx,qz,heading,scale,(byte)((int)habit*2+(int)((u>>22)&1)),false);
            if(surface.Supports(p,Clearance(sprig),false))list.Add(sprig);
        }
        // Sorted front of the same buffer can be shown at far zoom; origin, shape and tint never reroll.
        list.Sort((a,b)=>{int i=Score(a).CompareTo(Score(b)); if(i!=0)return i;
            i=a.Z4.CompareTo(b.Z4);return i!=0?i:a.X4.CompareTo(b.X4);});
        return list.ToArray();
    }
}
