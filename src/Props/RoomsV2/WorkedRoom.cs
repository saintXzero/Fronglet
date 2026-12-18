using System.Collections.Immutable;
using Fronglet.Props.BuildingShells;
using Fronglet.Props.Catalogue;

namespace Fronglet.Props.RoomsV2;

/// <summary>Presentation only. The original catalogue owns every indexed furnishing and socket.
/// Solids in furniture groups are relative to the original piece's floor-corner transform.</summary>
public static class WorkedRoom
{
    public const string Revision="fronglet.rooms.worked.v2";
    static Solid Box(float x,float z,float w,float d,float low,float high,string p)=>
        new(x,z,w,d,low,low,high,high,p);
    public static ShellGroup Floor(string kind)
    {
        if(!ShellV1.Supports(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        var s=ImmutableArray.CreateBuilder<Solid>();
        string stone=kind=="workshop"?"#717a71":"#817b69";
        // Closed base, no elevated pad to make standing feet sink.
        s.Add(Box(0,0,60,60,-2.8f,-.5f,stone));
        if(kind is "house" or "town_hall")
        {
            // Alternating broad wood courses; stagger a single joint on three boards, not a noisy texture.
            for(int j=0;j<6;j++){
                string paint=j%3==1?"#a48b61":"#ae956e";
                if(j%2==0){
                    float seam=18+(j*7)%28;
                    s.Add(Box(0,j*10,seam,10,-.5f,0,paint));
                    s.Add(Box(seam,j*10,60-seam,10,-.5f,0,"#ab9169"));
                }else s.Add(Box(0,j*10,60,10,-.5f,0,paint));
            }
        }
        else{
            string a=kind=="workshop"?"#8b9284":"#b58d71", b=kind=="workshop"?"#959888":"#bd957b";
            for(int z=0;z<3;z++){
                float[] xs=z==1?[0,11,38,60]:[0,25,48,60];
                for(int i=1;i<xs.Length;i++)s.Add(Box(xs[i-1],z*20,xs[i]-xs[i-1],20,-.5f,0,i+z==3?b:a));
            }
        }
        return new("floor",null,false,s.ToImmutable());
    }

    /// <summary>Variant is normalized only by the caller's actual slot occupancy/stock.
    /// No visual implies more capacity, food, or action than the source piece supplies.</summary>
    public static ShellGroup PieceMesh(string room,Piece p,bool active)
    {
        var registered=Registry.Rooms.FirstOrDefault(r=>r.Kind==room);
        if(registered==null||!registered.Pieces.Contains(p))throw new InvalidDataException("Unregistered room piece");
        var s=ImmutableArray.CreateBuilder<Solid>();float w=p.Rect.Width,d=p.Rect.Depth,h=p.Rise;
        const string dark="#685544",oak="#99754f",honey="#b69667",iron="#68716a",steel="#9aa49a";
        void Add(float x,float z,float W,float D,float a,float b,string paint)=>s.Add(Box(x,z,W,D,a,b,paint));
        void Legs(float x,float z,float W,float D,float top,float bw){
            foreach(float xx in new[]{x,x+W-bw})foreach(float zz in new[]{z,z+D-bw})Add(xx,zz,bw,bw,0,top,dark);
        }
        if(p.Id.Contains(".bed.",StringComparison.Ordinal))
        {
            // Sleep axis is X. Keep the centre socket and exact registered top unchanged.
            // Hall beds extend only sideways by 1 unit: adjacent 18-unit centres still leave a gap.
            float z=room=="town_hall"?-1:0;d-=2*z;
            Legs(.5f,z+.4f,w-1,d-.8f,h-1,1.4f);
            Add(.4f,z+.35f,w-.8f,d-.7f,h-2.2f,h-.85f,oak);
            float head=4.2f, hem=active?w*.69f:w*.37f;
            Add(.55f,z+.7f,head-.55f,d-1.4f,h-.85f,h,"#e1d6b3");
            Add(head,z+.7f,hem-head,d-1.4f,h-.85f,h,active?"#c5bf9e":"#a8b19b");
            Add(hem,z+.7f,w-.55f-hem,d-1.4f,h-.85f,h,room=="house"?"#738b7c":"#878c78");
            // Short head rail touches the perimeter only. Feet of standing actors never snap here.
            Add(0,z+.55f,.55f,d-1.1f,h-1.8f,h+2.25f,dark);
            Add(.05f,z+.75f,.45f,d-1.5f,h+2.25f,h+2.8f,honey);
            string blanket=room=="house"?"#738b7c":"#878c78";
            // Woven cover drops over the side rails; only two broad hems, no sparkle at distance.
            foreach(float zz in new[]{z+.1f,z+d-.7f}){
                Add(hem,zz,w-.55f-hem,.6f,h-2.1f,h,blanket);
                Add(w-2.75f,zz-.025f,1.15f,.65f,h-2.1f,h,room=="house"?"#a4ba9e":"#acaa85");
            }
            // The bed centre retains exactly the historical top at p.Rise.
            Add(.7f,z+1.25f,1.7f,d-2.5f,h,h+.28f,"#e7daba");
        }
        else if(p.Id.Contains(".crate.")||p.Id.Contains(".chest."))
        {
            Add(.4f,.4f,w-.8f,d-.8f,.3f,h-1.35f,oak);
            foreach(float x in new[]{.7f,w-2.1f})Add(x,0,1.4f,d,h-1.35f,h,dark);
            Add(0,.35f,.7f,d-.7f,h-1.35f,h,honey);
            Add(2.1f,.35f,w-4.2f,d-.7f,h-1.35f,h,honey);
            Add(w-.7f,.35f,.7f,d-.7f,h-1.35f,h,honey);
            Add(w*.5f-.85f,d-.4f,1.7f,.55f,h-3,h-1.45f,iron);
        }
        else if(p.Id.Contains(".table."))
        {
            Legs(.8f,.8f,w-1.6f,d-1.6f,h-1.5f,1.6f);
            Add(0,0,w,d*.52f,h-1.5f,h,honey);Add(0,d*.52f,w,d*.48f,h-1.5f,h,"#af895c");
            if(active){
                // Communal platter is purely an occupancy/stock cue, not another meal instance.
                Add(w*.36f,d*.34f,6.1f,4.6f,h,h+.65f,"#e4d7b6");
                Add(w*.36f+1,d*.34f+.85f,4.1f,2.9f,h+.65f,h+1.25f,"#b17750");
            }
        }
        else if(p.Id.Contains(".bench."))
        {
            Legs(1,.8f,w-2,d-1.6f,h-1.9f,2.2f);
            Add(0,0,w,d,h-1.9f,h,oak);Add(w*.16f,.2f,w*.38f,1.3f,h,h+.75f,honey);
            // Jaw of the fixed workbench vice; no extra tool or usable inventory.
            Add(w-9,d-4,5.6f,3.8f,h,h+.95f,iron);Add(w-8.3f,d-1.3f,4.4f,1.1f,h+.95f,h+2.35f,steel);
        }
        else if(p.Id.Contains(".anvil."))
        {
            Add(1,1.5f,w-2,d-3,0,2.1f,"#696858");Add(3.1f,2.6f,w-6.2f,d-5.2f,2.1f,h-2,iron);
            s.Add(new(.15f,2.1f,3.2f,d-4.2f,h-.75f,h-2,h-.05f,h,steel));
            Add(3.35f,1.5f,w-3.5f,d-3,h-2,h,steel);
        }
        else if(p.Id.Contains(".stove."))
        {
            Add(.4f,.4f,w-.8f,d-.8f,0,2.2f,"#716a5b");
            // Recessed, unlit firebox: a back plate lies behind the front pillars and lintel.
            Add(.4f,.4f,w-.8f,d-3.2f,2.2f,h-1.5f,"#706e60");
            Add(.4f,d-2.8f,w*.23f,2.4f,2.2f,h-1.5f,"#9c8b73");
            Add(w*.72f,d-2.8f,w*.28f-.4f,2.4f,2.2f,h-1.5f,"#9c8b73");
            Add(0,0,w,d,h-1.5f,h,iron);
            // Faceted cast-iron hob in three closed bands and a raised rear lip.
            const string charred="#535a54";
            Add(w*.23f,d*.18f,w*.19f,d*.10f,h,h+.5f,charred);
            Add(w*.18f,d*.28f,w*.29f,d*.24f,h,h+.5f,charred);
            Add(w*.23f,d*.52f,w*.19f,d*.10f,h,h+.5f,charred);
            Add(w*.55f,0,w*.35f,1.1f,h,h+1.25f,steel);
        }else throw new InvalidDataException("Unsupported worked-room furnishing");
        return new(p.Detail,null,false,s.ToImmutable());
    }
}
