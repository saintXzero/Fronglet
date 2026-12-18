using System.Numerics;
namespace Fronglet.Props.LandscapeFlora;

/// <summary>RGBA8 root-registered impostor of the exact 3D geometry. Pixel art is baked once per occupied key, not per tree or frame.</summary>
public sealed record FloraStamp(int Width,int Height,int RootX,int RootY,byte[] Rgba)
{
    public bool Contains(int x,int y)=>(uint)x<(uint)Width && (uint)y<(uint)Height && Rgba[(y*Width+x)*4+3]!=0;
    public static FloraStamp Bake(FloraShape form)
    {
        bool tree=form.Key.Tree;int w=tree?56:32,h=tree?66:34,ox=w/2,oy=tree?59:25;
        byte[] pixels=new byte[w*h*4];float[] depth=new float[w*h];Array.Fill(depth,float.NegativeInfinity);
        // Same orthographic basis as PixelWorld and Hd2dWorldCamera; 100 game units/metre.
        const float hScale=(float)Fronglet.Props.Catalogue.Registry.H; // sqrt(2*(.85²-.42²))
        Vector3 Project(Vector3 p)=>new(ox+85*(p.X-p.Z),oy+42*(p.X+p.Z)-100*hScale*p.Y,
            .62f*(p.X+p.Z)+.495f*p.Y);
        static float Edge(Vector3 a,Vector3 b,float x,float y)=>(b.X-a.X)*(y-a.Y)-(b.Y-a.Y)*(x-a.X);
        var keyLight=Vector3.Normalize(new Vector3(-.72f,1.08f,.51f));
        foreach(var s in form.Surfaces){
            int rgb=Convert.ToInt32(form.Materials[s.Material].Color[1..],16);
            for(int j=0;j<s.Indices.Length;j+=3){
                int ia=s.Indices[j],ib=s.Indices[j+1],ic=s.Indices[j+2];
                var a=Project(s.Positions[ia]);var b=Project(s.Positions[ib]);var c=Project(s.Positions[ic]);
                float den=Edge(a,b,c.X,c.Y);if(Math.Abs(den)<.001f)continue;
                int x0=Math.Clamp((int)MathF.Floor(MathF.Min(a.X,MathF.Min(b.X,c.X))),0,w-1);
                int y0=Math.Clamp((int)MathF.Floor(MathF.Min(a.Y,MathF.Min(b.Y,c.Y))),0,h-1);
                int x1=Math.Clamp((int)MathF.Ceiling(MathF.Max(a.X,MathF.Max(b.X,c.X))),0,w-1);
                int y1=Math.Clamp((int)MathF.Ceiling(MathF.Max(a.Y,MathF.Max(b.Y,c.Y))),0,h-1);
                float lambert=Math.Clamp(Vector3.Dot(keyLight,s.Normals[ia])*.5f+.5f,0,1);
                // Quantized bands hold the facet rhythm at the ordinary gameplay zoom.
                float light=.65f+MathF.Round(lambert*4)*.105f;int r=(rgb>>16)&255,g=(rgb>>8)&255,bl=rgb&255;
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                    float wa=Edge(b,c,x+.5f,y+.5f)/den,wb=Edge(c,a,x+.5f,y+.5f)/den,wc=1-wa-wb;
                    if(wa<-.00001f||wb<-.00001f||wc<-.00001f)continue;
                    float z=wa*a.Z+wb*b.Z+wc*c.Z;int d=y*w+x;
                    if(z<=depth[d])continue;
                    depth[d]=z;int p=d*4;pixels[p]=(byte)Math.Clamp((int)(r*light),0,255);pixels[p+1]=(byte)Math.Clamp((int)(g*light),0,255);pixels[p+2]=(byte)Math.Clamp((int)(bl*light),0,255);pixels[p+3]=255;
                }
            }
        }
        return new(w,h,ox,oy,pixels);
    }
}
