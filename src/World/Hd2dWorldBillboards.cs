using Godot;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

// Camera-facing, alpha-cutout geometry: writes to the SAME depth buffer as trees.
// No always-on-top, no transparent sort-only actors, no second 2D body compositing.
internal sealed class Hd2dWorldBillboards : IWorldActorPresenter
{
    private sealed class ActorNodes
    {
        internal readonly Node3D Root = new();
        internal readonly List<Sprite3D> Layers=[];
        internal int Used;
        internal ActorPresentationFrame Current;
        internal Sprite3D Next()
        {
            if(Used>=12)throw new InvalidOperationException("Actor layer budget exceeded.");
            if(Used==Layers.Count){var node=MakeSprite();Layers.Add(node);Root.AddChild(node);}
            return Layers[Used++];
        }
        internal void End()
        {
            for(int i=Used;i<Layers.Count;i++)if(Layers[i].Visible)Layers[i].Visible=false;
        }
        internal ActorNodes(Node3D world)
        {
            world.AddChild(Root);

        }
    }

    private readonly PixelWorld source;
    private readonly Node3D world;
    private readonly Dictionary<Guid,ActorNodes> actors = [];
    private readonly List<Guid> retired=[];
    // CPU masks are cached lazily on the first pick of each original sprite, never read back on a frame tick.
    private readonly Dictionary<string,(int W,int H,byte[] Alpha)> masks=new(StringComparer.Ordinal);
    // One white pixel for legacy procedural bag, hurt, nibble and alarm accents.
    private readonly ImageTexture white;
    public int Count => actors.Count;

    internal Hd2dWorldBillboards(PixelWorld source, Node3D world)
    {
        this.source=source; this.world=world;
        using var img=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        img.Fill(Colors.White); white=ImageTexture.CreateFromImage(img);
    }

    internal static Sprite3D MakeSprite() => new()
    {
        Centered=true, PixelSize=1/Hd2dWorldCamera.PixelsPerMetre, TextureFilter=BaseMaterial3D.TextureFilterEnum.Nearest,
        AlphaCut=SpriteBase3D.AlphaCutMode.Discard, AlphaScissorThreshold=.1f, Shaded=false,
        CastShadow=GeometryInstance3D.ShadowCastingSetting.Off, DoubleSided=true, Visible=false
    };

    internal static void Place(Sprite3D sprite, Texture2D texture, NVector ground, float lift,
        NVector topLeft, NVector size, Color tint, float separation=0, float angle=0)
    {
        if (sprite.Texture != texture) sprite.Texture=texture;
        var pixels=texture.GetSize();
        var basis=Hd2dWorldCamera.CameraBasis.Rotated(Hd2dWorldCamera.Back,-angle);
        // Local scale must preserve aspect ratios of the original 2D stretched sprite rect.
        basis = new Basis(basis.X*(size.X/pixels.X),basis.Y*(size.Y/pixels.Y),basis.Z);
        sprite.Transform=new Transform3D(basis,Hd2dWorldCamera.ArtCentre(ground,lift,topLeft,size,separation));
        sprite.Modulate=tint; sprite.Visible=true;
    }

    public void Show(in ActorPresentationFrame frame, System.Numerics.Vector3 light)
    {
        var f=frame; // value copy only; presenter owns no simulation entity
        var tint=new Color(light.X,light.Y,light.Z,1);
        if (!actors.TryGetValue(f.Id,out var actor)) actors[f.Id]=actor=new(world);
        actor.Current=f;actor.Used=0;
        void Art(Texture2D tex,NVector xy,NVector size,Color color,float separation,float angle=0)
        {
            var layer=actor.Next();layer.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            Place(layer,tex,f.Ground,f.LiftPixels,xy,size,color,separation,angle);
        }
        void Rect(float x,float y,float w,float h,string color)
            => Art(white,new(x,y-f.LiftPixels),new(w,h),new Color(color)*tint,.004f);
        void Line(float x,float y,float x2,float y2,float width,string color)
        {
            var start=new NVector(x,y-f.LiftPixels);var end=new NVector(x2,y2-f.LiftPixels);
            var centre=(start+end)/2;var size=new NVector(NVector.Distance(start,end),width);
            Art(white,centre-size/2,size,new Color(color)*tint,.005f,MathF.Atan2(y2-y,x2-x));
        }

        var body=source.PreviewArt(f.BodyArt);
        if(f.Selected)
        {
            var px=body.GetSize();var pad=new NVector(2*f.Size.X/px.X,2*f.Size.Y/px.Y);
            Art(source.PreviewOutline(f.BodyArt),f.TopLeft-pad,f.Size+2*pad,Colors.White,-.001f);
        }
        Art(body,f.TopLeft,f.Size,f.Dead?new Color("#c6bd9e")*tint:tint,0);
        actor.Layers[actor.Used-1].CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
        if(f.Dead)
        {
            if(f.Crushed){Rect(-11,-1,4,2,"#a24f46");Rect(9,0,3,1,"#a24f46");Line(-5,-5,-2,-2,1,"#675c42");Line(-5,-2,-2,-5,1,"#675c42");}
            else {Line(1,-7,4,-3,2,"#a24f46");Line(6,-6,8,-3,1,"#a24f46");Rect(4,0,4,1,"#a24f46");}
            actor.End();return;
        }
        if(f.Tool.Length>0) Art(source.PreviewArt(f.Tool),new(6,-14-f.LiftPixels),new(9,8),tint,.003f);
        else if(f.Bag){Rect(7,-9,4,5,"#ae8b55");Rect(8,-10,2,1,"#d2b377");}
        if(f.Bleeding){Line(2,-8,4,-5,2,"#a94e48");Rect(3,-3,2,2,"#b9584b");}
        if(f.Action=="eat"&&!f.Moving)Rect(f.NibbleOffset,-11,1,1,"#e6c594");
        if(f.Alarm)
        {
            float y=-(f.Action=="sleep"?17:f.Action=="meditate"?20:26)*f.LifeScale-4;
            Line(-7,y+2,-10,y-1,1,"#f5da8f");Line(7,y+2,10,y-1,1,"#f5da8f");Line(0,y,0,y-4,1,"#f5da8f");
        }
        actor.End();
        // Sleep 'z' and meditation rings are legacy projected status annotations, drawn by PixelWorld.
    }

    public bool TryHit(Vector2 projected,out Guid id,out Vector3 physicalHit)
    {
        id=Guid.Empty;physicalHit=default;float front=float.NegativeInfinity;
        foreach(var actor in actors.Values)
        {
            var f=actor.Current;var at=PixelWorld.ToScreen(new(f.Ground.X,f.Ground.Y));
            float u=(projected.X-at.X-f.TopLeft.X)/f.Size.X, v=(projected.Y-at.Y-f.TopLeft.Y)/f.Size.Y;
            if(u<0||u>=1||v<0||v>=1)continue;
            if(!masks.TryGetValue(f.BodyArt,out var mask))
            {
                using var im=source.PreviewArt(f.BodyArt).GetImage();int width=im.GetWidth(),height=im.GetHeight();
                var alpha=new byte[width*height];for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                    alpha[y*width+x]=(byte)(im.GetPixel(x,y).A>.1f?1:0);
                mask=(width,height,alpha);masks.Add(f.BodyArt,mask);
            }
            if(mask.Alpha[(int)(v*mask.H)*mask.W+(int)(u*mask.W)]==0)continue;
            // All billboard pixels are coplanar in the same fixed camera basis as Place().
            var hit=Hd2dWorldCamera.ArtCentre(f.Ground,f.LiftPixels,new(projected.X-at.X,projected.Y-at.Y),NVector.Zero);
            float depth=hit.Dot(Hd2dWorldCamera.Back);
            if(depth>front||(depth==front&&f.Id.CompareTo(id)<0)){front=depth;id=f.Id;physicalHit=hit;}
        }
        return id!=Guid.Empty;
    }

    public void RetireMissing(IReadOnlySet<Guid> live)
    {
        retired.Clear();foreach(var id in actors.Keys)if(!live.Contains(id))retired.Add(id);
        foreach(var id in retired)
        { actors[id].Root.Free(); actors.Remove(id); }
    }

    public void ReleaseAfterOwnerExit(){actors.Clear();masks.Clear();white.Dispose();}

    public void Dispose()
    {
        foreach(var actor in actors.Values) if(GodotObject.IsInstanceValid(actor.Root)) actor.Root.Free();
        actors.Clear();masks.Clear();white.Dispose();
    }
}
