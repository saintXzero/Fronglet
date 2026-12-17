using System.Collections.Immutable;

namespace Fronglet.Props.BuildingShells;

/// <summary>Original, closed, versioned clay-and-timber settlement shells in catalogue source units.
/// Moving, pickable draw groups and fixed physical shadow casters use these very same solids.</summary>
public static class ShellV2
{
    public const string Revision = "fronglet.shell.settlement.v2";
    public const float Skin=3, Sill=2, Height=31, Mullion=1.2f;
    private readonly record struct Style(string Stone,string Joinery,string Plaster,string Roof,string Course,
        float Crest,float Ridge,bool Forge,bool Hall,bool Kitchen);
    private static Style For(string kind)=>kind switch {
        "house"=>new("#847d66","#6e5343","#d6c6a5","#728377","#596e61",28,43,false,false,false),
        "town_hall"=>new("#8a8272","#69513e","#d6be97","#596d71","#485d62",30,45,false,true,false),
        "workshop"=>new("#757b77","#5b5048","#a6aca1","#6f797a","#58696b",21,42,true,false,false),
        "restaurant"=>new("#827368","#704e41","#ddc6a3","#a76b53","#905840",32,44,false,false,true),
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };
    // Lighting probes read this every frame; keep the data immutable and allocation-free.
    static readonly ImmutableArray<Aperture> HomeOpenings=BuildOpenings("house"),HallOpenings=BuildOpenings("town_hall"),
        ShopOpenings=BuildOpenings("workshop"),HearthOpenings=BuildOpenings("restaurant");
    public static ImmutableArray<Aperture> Openings(string kind)=>kind switch {
        "house"=>HomeOpenings,"town_hall"=>HallOpenings,"workshop"=>ShopOpenings,
        "restaurant"=>HearthOpenings,_=>throw new ArgumentOutOfRangeException(nameof(kind)) };
    static ImmutableArray<Aperture> BuildOpenings(string kind)
    {
        var s=For(kind);
        return [new(ShellFace.West,28,18,9,s.Hall?24:22,"window"),
          new(ShellFace.East,s.Kitchen?27:13,s.Forge?17:14,10,23,"window"),
          new(ShellFace.North,s.Forge?22:24,s.Hall?18:14,10,s.Kitchen?23:22,"window"),
          new(ShellFace.South,19,22,0,27.5f,"door")];
    }

    public static ImmutableArray<ShellGroup> Create(string kind)
    {
        var s=For(kind); var groups=ImmutableArray.CreateBuilder<ShellGroup>();
        var sole=ImmutableArray.CreateBuilder<Solid>();var door=ImmutableArray.CreateBuilder<Solid>();
        foreach(var ap in Openings(kind))
        {
            var a=ImmutableArray.CreateBuilder<Solid>(); float lo=ap.Along,hi=lo+ap.Width;
            bool gable=ap.Face is ShellFace.North or ShellFace.South;float start=gable?0:Skin,end=60-start;
            void Bar(ImmutableArray<Solid>.Builder list,float u,float width,float bottom,float top,string paint,float inset=0,float depth=Skin)
            {
                if(width<=0 || top<=bottom || depth<=0)throw new InvalidDataException("Empty shell interval");
                (float x,float z,float w,float d)=ap.Face switch {
                    ShellFace.North=>(u,inset,width,depth),ShellFace.West=>(inset,u,depth,width),
                    ShellFace.East=>(60-inset-depth,u,depth,width),_=>(u,60-inset-depth,width,depth)};
                list.Add(new(x,z,w,d,bottom,bottom,top,top,paint));
            }
            // Stone base and cut-away markers, with no solid across the south threshold.
            Bar(sole,start,lo-1.6f-start,0,Sill,s.Stone);
            Bar(ap.Kind=="door"?door:sole,lo-1.6f,1.6f,0,Sill,ap.Kind=="door"?"#c9a469":s.Joinery);
            if(ap.Kind=="window")Bar(sole,lo,ap.Width,0,Sill,"#a3af9d");
            Bar(ap.Kind=="door"?door:sole,hi,1.6f,0,Sill,ap.Kind=="door"?"#c9a469":s.Joinery);
            Bar(sole,hi+1.6f,end-hi-1.6f,0,Sill,s.Stone);
            // Load-bearing posts, plaster bays and inset jambs. No alpha panels anywhere.
            Bar(a,start,2.4f,Sill,Height,s.Joinery);
            Bar(a,start+2.4f,lo-2-start-2.4f,Sill,Height-2.4f,s.Plaster);
            Bar(a,lo-2,2,Sill,Height-2.4f,s.Joinery);
            Bar(a,hi,2,Sill,Height-2.4f,s.Joinery);
            Bar(a,hi+2,end-2.4f-hi-2,Sill,Height-2.4f,s.Plaster);
            Bar(a,end-2.4f,2.4f,Sill,Height,s.Joinery);
            if(ap.Kind=="window")
            {
                Bar(a,lo,ap.Width,Sill,ap.Bottom-1.4f,s.Plaster);
                Bar(a,lo,ap.Width,ap.Bottom-1.4f,ap.Bottom,s.Joinery,-.6f,Skin+.9f);
                // Face recessed into the reveal, not a dark mark painted on a closed wall.
                Bar(a,lo+ap.Width/2-Mullion/2,Mullion,ap.Bottom,ap.Top,s.Joinery,1,1);
            }
            Bar(a,lo,ap.Width,ap.Top,ap.Top+1.1f,s.Joinery,-.4f,Skin+.6f);
            if(ap.Top+1.1f < Height-2.4f-.001f)Bar(a,lo,ap.Width,ap.Top+1.1f,Height-2.4f,s.Plaster);
            Bar(a,start+2.4f,end-start-4.8f,Height-2.4f,Height,s.Joinery);
            // Short eave corbels give the trade hall, hearth and forge a recognisable elevation.
            foreach(var u in new[]{start+5f,end-7f})
                Bar(a,u,2,Height-4,Height-.6f,s.Joinery,-1,1);
            if(gable)
            {
                float z=ap.Face==ShellFace.North?0:60-Skin;
                a.Add(new(0,z,s.Crest,Skin,Height,Height,Height,s.Ridge,s.Plaster));
                a.Add(new(s.Crest,z,60-s.Crest,Skin,Height,Height,s.Ridge,Height,s.Plaster));
                Bar(a,s.Crest-.65f,1.3f,Height,s.Ridge-1,s.Joinery,-.5f,.5f);
                // A pegged dovetail brace on each bay. Both external and internal faces read as
                // structural trim (not a painted façade or a blocking crossbar over an aperture).
                foreach(float bz in ap.Face==ShellFace.North?new[]{-.38f,3.01f}:new[]{56.62f,60.01f})
                {
                    float reach=Math.Min(8,lo-5);
                    a.Add(new(2.4f,bz,reach,.37f,Height-9,Height-2.7f,Height-7.9f,Height-1.6f,s.Joinery));
                    a.Add(new(60-2.4f-reach,bz,reach,.37f,Height-2.7f,Height-9,Height-1.6f,Height-7.9f,s.Joinery));
                }
            }
            groups.Add(new("wall."+ap.Face,ap.Face,false,a.ToImmutable()));
        }
        groups.Add(new("sills",null,false,sole.ToImmutable()));groups.Add(new("door-mark",null,false,door.ToImmutable()));

        // Complete opaque roof with deep fascia, four broad lapped courses and one little ridge cap.
        // Each roof point has one top plane; no coplanar decorative tile sheets.
        foreach(bool left in new[]{true,false})
        {
            var a=ImmutableArray.CreateBuilder<Solid>();float start=left?-1.5f:s.Crest,end=left?s.Crest:61.5f;
            float Roof(float x)=>left?Height+(s.Ridge-Height)*(x/(s.Crest)):
                s.Ridge+(Height-s.Ridge)*(x-s.Crest)/(60-s.Crest);
            const int bands=4;
            for(int i=0;i<bands;i++)
            {
                float x=start+(end-start)*i/bands,xx=start+(end-start)*(i+1)/bands;
                float y=Roof(x),yy=Roof(xx);
                a.Add(new(x,-1.5f,xx-x,63,y,yy,y+1.6f,yy+1.6f,(i+(left?0:1))%3==1?s.Course:s.Roof));
                // Seams are narrow side faces with explicit thickness, near the eave side of each band.
                if(i>0){float rail=.48f; a.Add(new(x,-1.5f,rail,63,y+1.6f,Roof(x+rail)+1.6f,y+2,Roof(x+rail)+2,s.Course));}
            }
            float capx=left?s.Crest-1:s.Crest;
            a.Add(new(capx,-1.5f,1,63,Roof(capx)+1.6f,Roof(capx+1)+1.6f,s.Ridge+2.6f,s.Ridge+2.6f,s.Joinery));
            if(left&&s.Kitchen)
            {
                // Compact brick chimney with an unlit void; grouped with the actual removable roof.
                float x=10,z=12,b=Roof(x)+1.7f,t=s.Ridge+3.5f;
                void Brick(float xx,float zz,float w,float d)=>a.Add(new(xx,zz,w,d,b,b,t,t,"#936c59"));
                Brick(x,z,6,1.4f);Brick(x,z+4.6f,6,1.4f);Brick(x,z+1.4f,1.4f,3.2f);Brick(x+4.6f,z+1.4f,1.4f,3.2f);
                // Dark solid plug below the cap: a modeled hearth, not an extra skylight.
                a.Add(new(x+1.4f,z+1.4f,3.2f,3.2f,b,b,t-2.4f,t-2.4f,"#544b44"));
            }
            if(s.Hall){
                // Copper ridge-end shoes occur twice, rather than tiny repeated roof patterns.
                foreach(float z in new[]{-.9f,58.4f})a.Add(new(capx,z,1,2.4f,s.Ridge+2.6f,s.Ridge+2.6f,s.Ridge+3.35f,s.Ridge+3.35f,"#a68660"));
            }
            groups.Add(new(left?"roof.left":"roof.right",null,true,a.ToImmutable()));
        }
        return groups.ToImmutable();
    }
}
