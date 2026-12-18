using Godot;

namespace Fronglet.UI;

// Original cloud matte: one static painted plate and one linear alpha texture.
// No screen read, external images, camera changes, RNG side effects or per-frame CPU work.
public partial class MenuDreamCloud : TextureRect
{
    private const int W=324,H=190;
    private static ImageTexture? _plate,_matte;
    private static Shader? _shader;
    private static Window? _treeRoot;
    private static readonly (float x,float y,float rx,float ry)[] Puffs=[
        (.497f,.535f,.416f,.347f),
        (.149f,.452f,.121f,.127f),(.259f,.303f,.171f,.150f),
        (.432f,.232f,.164f,.144f),(.635f,.278f,.163f,.142f),
        (.784f,.370f,.158f,.151f),(.878f,.500f,.096f,.104f),
        (.743f,.723f,.153f,.123f),(.517f,.799f,.235f,.132f),
        (.259f,.745f,.166f,.113f),(.138f,.597f,.112f,.110f)
    ];

    public override void _Ready()
    {
        Name="DreamCloudMatte";
        MouseFilter=MouseFilterEnum.Ignore;ExpandMode=ExpandModeEnum.IgnoreSize;
        TextureFilter=TextureFilterEnum.Linear;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Ensure();Texture=_plate;
    }
    public override void _ExitTree()=>Texture=null;

    internal static ShaderMaterial CreateAperture()
    {
        Ensure();
        var material=new ShaderMaterial{Shader=_shader};
        material.SetShaderParameter("cloud_alpha",_matte!);
        return material;
    }
    internal static void FitAperture(ShaderMaterial material,Rect2 stage,Vector2 host)
    {
        if(host.X<=0||host.Y<=0)return;
        Vector2 start=stage.Position/host,extent=stage.Size/host;
        material.SetShaderParameter("matte_rect",new Vector4(start.X,start.Y,extent.X,extent.Y));
    }
    private static float Ellipse(float x,float y,float cx,float cy,float rx,float ry)
    {
        float dx=(x-cx)/rx,dy=(y-cy)/ry;
        return (MathF.Sqrt(dx*dx+dy*dy)-1)*Math.Min(rx,ry);
    }
    private static float Union(float a,float b,float blend)
    {
        float h=Math.Max(blend-Math.Abs(a-b),0)/blend;
        return Math.Min(a,b)-h*h*blend*.25f;
    }
    private static float Shape(float x,float y)
    {
        float d=1;
        foreach(var p in Puffs)d=Union(d,Ellipse(x,y,p.x,p.y,p.rx,p.ry),.048f);
        return d;
    }
    private static float Alpha(float d,float softness)=>1-Mathf.SmoothStep(-softness,softness,d);
    private static byte Byte(float value)=>(byte)Mathf.RoundToInt(Math.Clamp(value,0,1)*255);
    private static void Pixel(byte[] target,int i,Color c)
    {
        target[i]=Byte(c.R);target[i+1]=Byte(c.G);target[i+2]=Byte(c.B);target[i+3]=Byte(c.A);
    }
    private static Color Over(Color bottom,Color top)
    {
        float a=top.A+bottom.A*(1-top.A);
        if(a<=0)return Colors.Transparent;
        float b=bottom.A*(1-top.A);
        return new((top.R*top.A+bottom.R*b)/a,(top.G*top.A+bottom.G*b)/a,(top.B*top.A+bottom.B*b)/a,a);
    }
    private static void Ensure()
    {
        if(_plate!=null)return;
        byte[] art=new byte[W*H*4],mask=new byte[W*H*4];
        var high=new Color("#D9F2FC");var low=new Color("#A6D8ED");var light=new Color("#F7FAEF");
        var bank=new Color("#A7CCDD");var shallows=new Color("#97CCDF");var glitter=new Color("#C7E9F0");
        var shadow=new Color("#679FC1");var wisps=new Color("#EAF8F7");
        (float x,float y,float w,float h,float a)[] streaks=[
            (.740f,.151f,.051f,.014f,.82f),(.782f,.133f,.027f,.009f,.62f),
            (.146f,.261f,.035f,.011f,.72f),(.107f,.276f,.025f,.007f,.76f),
            (.880f,.776f,.057f,.014f,.70f),(.921f,.801f,.028f,.008f,.52f),
            (.178f,.855f,.037f,.010f,.65f),(.116f,.822f,.022f,.009f,.65f)
        ];
        for(int j=0;j<H;j++)
        for(int i=0;i<W;i++)
        {
            float x=(i+.5f)/W,y=(j+.5f)/H,d=Shape(x,y),alpha=Alpha(d,.006f);
            var pixel=new Color(shadow,.30f*Alpha(Shape(x-.004f,y-.029f),.020f));
            foreach(var s in streaks)
                pixel=Over(pixel,new(wisps,s.a*Alpha(Ellipse(x,y,s.x,s.y,s.w,s.h),.0025f)));
            float horizon=.608f+MathF.Sin(x*14.75f)*.032f+MathF.Sin(x*37f)*.013f;
            Color plane=high.Lerp(low,Math.Clamp(y*1.25f,0,1));
            if(y>horizon)plane=plane.Lerp(bank,Mathf.SmoothStep(horizon,horizon+.027f,y));
            if(y>.667f)plane=plane.Lerp(shallows,Mathf.SmoothStep(.667f,.711f,y));
            // Warm loose rim, thicker near upper puffs; intentionally not a rule/border.
            float rim=Mathf.SmoothStep(-.068f,-.004f,d);
            plane=plane.Lerp(light,rim*(.57f+.31f*Math.Clamp(1.45f-y*1.35f,0,1)));
            int stripe=j/6,u=i/3,pulse=(u+stripe*11+(stripe*stripe*9)%41)%43;
            if(y>.693f&&d<-.038f&&j%6==0&&pulse>=4&&pulse<=9+stripe%7)plane=plane.Lerp(glitter,.52f);
            pixel=Over(pixel,new(plane,alpha));
            int offset=(j*W+i)*4;
            Pixel(art,offset,pixel);
            // The camera stage may only show within the same lobe silhouette.
            Pixel(mask,offset,new(1,1,1,Alpha(d+.013f,.009f)));
        }
        using var paint=Image.CreateFromData(W,H,false,Image.Format.Rgba8,art);
        using var matte=Image.CreateFromData(W,H,false,Image.Format.Rgba8,mask);
        _plate=ImageTexture.CreateFromImage(paint);_matte=ImageTexture.CreateFromImage(matte);
        _shader=new Shader{Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform sampler2D cloud_alpha : filter_linear, repeat_disable;
            uniform vec4 matte_rect = vec4(0.0, 0.0, 1.0, 1.0);
            void fragment() {
                COLOR.a *= texture(cloud_alpha, matte_rect.xy + UV * matte_rect.zw).a;
            }
            """};
        if(Engine.GetMainLoop() is SceneTree scene)
        {
            _treeRoot=scene.Root;
            _treeRoot.TreeExiting+=Release;
        }
    }
    private static void Release()
    {
        if(_treeRoot!=null&&IsInstanceValid(_treeRoot))_treeRoot.TreeExiting-=Release;
        _treeRoot=null;
        _plate?.Dispose();_matte?.Dispose();_shader?.Dispose();
        _plate=null;_matte=null;_shader=null;
    }
}
