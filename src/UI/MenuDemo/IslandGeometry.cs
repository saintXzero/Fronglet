using Godot;
namespace Fronglet.UI;

// Original low-poly model of the menu stage. All fixed terrain, props, details and
// their painted shadows share one vertex-colour surface. Coordinates are local
// presentation metres; the world RNG, physics, plot catalogue and saves are absent.
internal sealed class IslandGeometry
{
    private readonly List<Vector3> _points=[];
    private readonly List<Color> _ink=[];
    private readonly Random _dice=new(13393);
    private float R()=> (float)_dice.NextDouble();
    private void Tri(Vector3 a,Vector3 b,Vector3 c,Color ink)
    { _points.Add(a);_points.Add(b);_points.Add(c);_ink.Add(ink);_ink.Add(ink);_ink.Add(ink); }
    private void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ink){Tri(a,b,c,ink);Tri(a,c,d,ink);}
    private static Color C(string value)=>new(value);
    // Material is intentionally unlit. Each designed face has a directional value.
    private void Brick(float x,float y,float z,float w,float h,float d,string tint)
    {
        float a=x-w/2,b=x+w/2,c=z-d/2,e=z+d/2,t=y+h;var k=C(tint);
        Quad(new(a,t,c),new(b,t,c),new(b,t,e),new(a,t,e),k);
        Quad(new(a,y,e),new(b,y,e),new(b,t,e),new(a,t,e),k.Darkened(.15f));
        Quad(new(b,y,e),new(b,y,c),new(b,t,c),new(b,t,e),k.Darkened(.32f));
        Quad(new(a,y,c),new(a,y,e),new(a,t,e),new(a,t,c),k.Darkened(.18f));
        Quad(new(b,y,c),new(a,y,c),new(a,t,c),new(b,t,c),k.Darkened(.26f));
    }
    private void Disk(float x,float y,float z,float rx,float rz,Color tone,int sides=12,float phase=.1f)
    {var p=new Vector3(x,y,z);for(int i=0;i<sides;i++){float a=phase+Mathf.Tau*i/sides,b=phase+Mathf.Tau*(i+1)/sides;Tri(p,p+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz),p+new Vector3(Mathf.Cos(b)*rx,0,Mathf.Sin(b)*rz),tone);}}
    private void Canopy(Vector3 bottom,float rx,float rz,float h,string tint,int sides=8)
    {
        Vector3[] Ring(float height,float radius,float shift){return Enumerable.Range(0,sides).Select(i=>{float a=Mathf.Tau*i/sides+.23f;return bottom+new Vector3(shift+rx*radius*Mathf.Cos(a),height,rz*radius*Mathf.Sin(a));}).ToArray();}
        var rim=Ring(h*.16f,.95f,0);var shoulder=Ring(h*.57f,1f,-rx*.035f);var peak=Ring(h*.90f,.58f,-rx*.11f);var top=bottom+new Vector3(-rx*.12f,h,0);var k=C(tint);
        for(int i=0;i<sides;i++){int j=(i+1)%sides;float shade=(1+Mathf.Cos(Mathf.Tau*i/sides+.05f))*.14f;Tri(bottom,rim[i],rim[j],k.Darkened(.34f));Quad(rim[i],rim[j],shoulder[j],shoulder[i],k.Darkened(.14f+shade));Quad(shoulder[i],shoulder[j],peak[j],peak[i],k.Darkened(shade));Tri(peak[i],peak[j],top,k.Lightened(.06f));}
    }
    private void Tree(float x,float z,float s,bool warm=false)
    {
        Disk(x+.15f,.022f,z+.02f,s*.80f,s*.6f,C("#5b784a"));
        Brick(x,0,z,.23f*s,1.52f*s,.25f*s,"#98704e");
        Brick(x+.14f*s,.85f*s,z,.26f*s,.15f*s,.16f*s,"#986f4e");
        Canopy(new(x,.98f*s,z),.75f*s,.64f*s,1.2f*s,warm?"#acbe62":"#719956");
        Canopy(new(x-.19f*s,1.55f*s,z-.10f*s),.61f*s,.55f*s,.96f*s,warm?"#ced175":"#a1bb65");
        Canopy(new(x+.38f*s,1.32f*s,z+.07f*s),.43f*s,.42f*s,.71f*s,warm?"#bdca6d":"#86aa58");
    }
    private void House(float x,float z)
    {
        Vector3 V(float a,float b,float c)=>new(x+a,b,z+c);
        Brick(x,0,z,2.52f,.28f,2,"#8c9080");Brick(x,.24f,z,2.45f,1.38f,1.91f,"#e3cf9d");
        foreach(float a in new[]{-1.17f,0,1.17f})Brick(x+a,.24f,z+.965f,.1f,1.38f,.085f,"#88654a");
        foreach(float j in new[]{-.87f,.80f})Brick(x+1.23f,.25f,z+j,.08f,1.4f,.12f,"#8c694d");
        Brick(x+.05f,.24f,z+.99f,.59f,1.08f,.1f,"#6b503d");Brick(x+.05f,.25f,z+1.065f,.43f,.98f,.055f,"#aa8353");Brick(x+.19f,.72f,z+1.11f,.07f,.07f,.03f,"#f8cb78");
        void Window(float a){Brick(x+a,.78f,z+.99f,.52f,.58f,.10f,"#785a40");Brick(x+a,.85f,z+1.05f,.40f,.43f,.05f,"#f5c46e");Brick(x+a,1.04f,z+1.08f,.4f,.045f,.035f,"#9f7753");Brick(x+a,.85f,z+1.08f,.045f,.43f,.035f,"#9f7753");Brick(x+a,.74f,z+1.06f,.64f,.09f,.18f,"#ab8661");}
        Window(-.72f);Window(.78f);
        Brick(x+1.255f,.80f,z+.06f,.12f,.62f,.72f,"#684b3e");Brick(x+1.33f,.88f,z+.06f,.048f,.45f,.55f,"#efa95c");Brick(x+1.36f,.88f,z+.06f,.024f,.45f,.058f,"#88553f");
        Tri(V(-1.22f,1.62f,.96f),V(1.22f,1.62f,.96f),V(0,2.69f,.96f),C("#d5be88"));
        Brick(x,1.58f,z+.98f,2.48f,.11f,.1f,"#805c46");Brick(x,1.67f,z+.98f,.1f,.91f,.1f,"#926d49");
        // Alternating warm clay shingles are actual quads on both roof pitches.
        for(int side=-1;side<=1;side+=2){float Z0=-1.24f,Z1=1.27f;float X(float t)=>side*1.52f*t;float Y(float t)=>2.82f-1.24f*t;
            Quad(V(0,Y(0),Z0),V(X(1),Y(1),Z0),V(X(1),Y(1),Z1),V(0,Y(0),Z1),C("#7e4c40"));
            string[] colors=side>0?["#c96e50","#c77651","#d48c5e","#bc614a"]:["#d78657","#e79965","#dd9263","#cc8053"];
            for(int row=0;row<5;row++){float t0=row*.2f,t1=(row+1)*.2f-.008f;for(int j=-1;j<8;j++){float za=Math.Max(Z0,Z0+(j+(row%2)*.5f)*.38f),zb=Math.Min(Z1,Z0+(j+1+(row%2)*.5f)*.38f-.014f);if(zb<=za)continue;
                Quad(V(X(t0),Y(t0)+.014f,za),V(X(t1),Y(t1)+.014f,za),V(X(t1),Y(t1)+.014f,zb),V(X(t0),Y(t0)+.014f,zb),C(colors[_dice.Next(colors.Length)]));}}
            Quad(V(X(1),1.58f,Z0),V(X(1),1.46f,Z0),V(X(1),1.46f,Z1),V(X(1),1.58f,Z1),C("#795044"));
            Quad(V(0,2.82f,Z1),V(X(1),1.58f,Z1),V(X(1),1.46f,Z1),V(0,2.69f,Z1),C("#825344"));}
        Brick(x,2.78f,z+.01f,.14f,.09f,2.56f,"#e6a06b");
        Brick(x+.59f,2.19f,z-.55f,.34f,.78f,.36f,"#a47763");Brick(x+.59f,2.92f,z-.55f,.43f,.12f,.44f,"#d1a183");
        Brick(x+.05f,.02f,z+1.22f,.92f,.15f,.34f,"#b6af90");Brick(x+.05f,.0f,z+1.47f,1.08f,.078f,.28f,"#a9a487");
    }
    private void Build()
    {
        // Ring profile includes notches and several secondary points, giving the shore an irregular footprint.
        const int n=36;var ring=new Vector2[n];
        for(int i=0;i<n;i++){float a=Mathf.Tau*i/n;float wob=.94f+.055f*Mathf.Sin(3*a+.4f)+.05f*Mathf.Sin(5*a)-.045f*Mathf.Cos(8*a);ring[i]=new(5.2f*Mathf.Cos(a)*wob,3.55f*Mathf.Sin(a)*wob);}
        var strata=new[]{(-.99f,.84f,"#6e7461"),(-.83f,.94f,"#8f8271"),(-.48f,.985f,"#a78567"),(-.24f,1.003f,"#8f7358"),(-.11f,1f,"#808c50"),(0f,.983f,"#a0b864")};
        for(int i=0;i<n;i++){int j=(i+1)%n;Vector3 P(int k,int l)=>new(ring[k].X*strata[l].Item2,strata[l].Item1,ring[k].Y*strata[l].Item2);
            Tri(Vector3.Zero,P(i,5),P(j,5),C("#9cb562"));
            for(int l=1;l<strata.Length;l++){var tint=C(strata[l-1].Item3).Darkened(.017f*(i%4));Quad(P(i,l-1),P(j,l-1),P(j,l),P(i,l),tint);}
            var a=ring[i];var b=ring[j];Quad(new(a.X,-.87f,a.Y),new(b.X,-.87f,b.Y),new(b.X*1.09f,-.87f,b.Y*1.09f),new(a.X*1.09f,-.87f,a.Y*1.09f),C(i%4==0?"#C9EDFA":"#71AFC7"));}
        // Low repetition at normal size: flowers concentrated in uneven clumps, warm path leads from doorstep to two walkers.
        for(int j=0;j<390;j++){float x=(R()-.5f)*10,z=(R()-.5f)*6.6f;if(x*x/21+z*z/9>.83f)continue;
            if((x+1)*(x+1)<2.5f&&(z+.52f)*(z+.52f)<1.9f)continue;
            Disk(x,.012f,z,.034f+R()*.12f,.025f+R()*.05f,C(j%6==0?"#bfca78":"#819f55"),5);if(j%6==0)Brick(x,0,z,.025f,.09f,.03f,"#728d4a");}
        for(int k=0;k<32;k++){float t=k/31f;float x=-.98f+(Mathf.Sin(t*2.9f)*1.45f)+t*1.14f;float z=.98f+t*1.54f;Disk(x+(R()-.5f)*.47f,.025f,z+(R()-.5f)*.22f,.15f+R()*.16f,.12f,C(k%3==0?"#d1bf8d":"#b3a478"),7);}
        // Grounded footprint on the garden instead of a floating theatre flat.
        Disk(-.94f,.017f,-.30f,1.66f,1.16f,C("#80974f"));
        House(-1f,-.48f);
        Tree(-3.15f,-.9f,1.10f);Tree(-2.24f,-1.98f,.82f,true);Tree(1.74f,-1.81f,1.12f,true);Tree(3.43f,-.72f,.81f);
        foreach(var p in new[]{(2.92f,1.07f,.3f),(-3.13f,1.24f,.32f),(1.6f,-.66f,.30f),(2.87f,-.60f,.23f)})Canopy(new(p.Item1,0,p.Item2),p.Item3*1.4f,p.Item3,.4f,"#83a05f");
        for(int i=0;i<34;i++){float x=(i%2==0?2.16f:-2.40f)+(R()-.5f)*1.18f,z=(i%2==0?.02f:1.04f)+(R()-.5f)*.9f;float h=.12f+R()*.12f;Brick(x,0,z,.030f,h,.03f,"#627c49");Brick(x,h,z,.10f,.045f,.09f,i%3==0?"#df9667":i%3==1?"#efe4b6":"#edc473");}
        // A little red postbox with its flag raised; planting barrels at the door.
        Brick(-2.28f,0,.98f,.10f,.61f,.11f,"#927657");Brick(-2.28f,.54f,.98f,.32f,.23f,.27f,"#c88162");Brick(-2.28f,.76f,.98f,.36f,.055f,.32f,"#cd9266");
        Brick(-2.08f,.62f,.98f,.024f,.19f,.032f,"#8d584e");Brick(-2.08f,.78f,1.02f,.03f,.06f,.11f,"#dba259");
        Brick(-1.90f,0,.72f,.28f,.30f,.29f,"#a27955");Brick(-1.90f,.17f,.72f,.298f,.044f,.30f,"#596356");
        Canopy(new(-1.90f,.27f,.72f),.18f,.18f,.22f,"#81a15b");
        // Hitching rail, lantern on porch, stepping rocks in shallows.
        for(int i=0;i<4;i++){float x=.69f+i*.54f;Brick(x,0,-.96f,.105f,.47f,.10f,"#b29159");if(i<3){Brick(x+.27f,.16f,-.96f,.54f,.07f,.059f,"#b69862");Brick(x+.27f,.34f,-.96f,.54f,.07f,.059f,"#bd9d68");}}
        Brick(.39f,0,.70f,.085f,.94f,.09f,"#896e4b");Brick(.39f,.88f,.70f,.29f,.08f,.14f,"#705a43");Brick(.51f,.69f,.70f,.12f,.17f,.12f,"#f5ce71");
        for(int i=0;i<5;i++){float x=2.61f+i*.43f,z=2.42f+.18f*Mathf.Sin(i);Canopy(new(x,-.91f,z),.31f-i*.025f,.15f,.22f,"#aeb4a3");}
        for(int i=0;i<48;i++){float a=R()*Mathf.Tau,r=1.13f+R()*.36f;float x=Mathf.Cos(a)*5.1f*r,z=Mathf.Sin(a)*3.25f*r;
            Brick(x,-.884f,z,.09f+R()*.35f,.004f,.02f+R()*.05f,i%4==0?"#D3EEF7":"#87BFD5");}
    }
    internal (ArrayMesh Mesh,StandardMaterial3D Material) Bake()
    {
        Build();using var a=new Godot.Collections.Array();a.Resize((int)Mesh.ArrayType.Max);a[(int)Mesh.ArrayType.Vertex]=_points.ToArray();a[(int)Mesh.ArrayType.Color]=_ink.ToArray();
        var mesh=new ArrayMesh{ResourceName="Porch · one baked vertex-colour surface"};mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);
        var mat=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled};
        mesh.SurfaceSetMaterial(0,mat);return(mesh,mat);
    }
}
