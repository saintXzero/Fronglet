using Godot;
using Fronglet.Simulation;
using NVector=System.Numerics.Vector2;

namespace Fronglet.World;

/// <summary>All lifecycle visuals participate in the same depth pass as actors.
/// Eggs are keyed by identity; persistent ground stains have no game ID, so use a bounded slot array.</summary>
internal sealed class Hd2dWorldLifeDetails : IDisposable
{
    private sealed class EggNodes(Node3D owner)
    {
        internal NVector Ground;internal float Wiggle;
        internal readonly Node3D Group = new();
        internal readonly Sprite3D Nest=Hd2dWorldBillboards.MakeSprite(), Shell=Hd2dWorldBillboards.MakeSprite(),
            Outline=Hd2dWorldBillboards.MakeSprite();
        internal EggNodes Attach()
        {
            owner.AddChild(Group);Group.AddChild(Nest);Group.AddChild(Outline);Group.AddChild(Shell);
            Shell.CastShadow=GeometryInstance3D.ShadowCastingSetting.On;return this;
        }
    }
    private sealed record MarkNode(Sprite3D Sprite, NVector Ground);
    private readonly PixelWorld source;
    private readonly Node3D root;
    private readonly Dictionary<Guid,EggNodes> eggs=[];
    private readonly HashSet<Guid> seen=[];
    private readonly Dictionary<Texture2D,byte[]> masks=[];
    private readonly List<Guid> removed=[];
    private readonly List<MarkNode> marks=[];
    private readonly ImageTexture nest, stain;
    internal int EggCount=>eggs.Count;
    internal int BloodCount=>marks.Count;
    internal Hd2dWorldLifeDetails(PixelWorld source,Node3D root)
    {
        this.source=source;this.root=root;
        using var img=Image.CreateEmpty(29,11,false,Image.Format.Rgba8);
        img.Fill(Colors.Transparent);
        for(int y=0;y<11;y++)for(int x=0;x<29;x++)
        {
            float a=(x-14)/14f,b=(y-5)/5f;
            if(a*a+b*b<=1)img.SetPixel(x,y,new Color(y>4&&((x+y)%8 is 0 or 1)?"#b99c61":"#8a754c"));
        }
        nest=ImageTexture.CreateFromImage(img);
        using var spot=Image.CreateEmpty(7,3,false,Image.Format.Rgba8);spot.Fill(Colors.Transparent);
        for(int y=0;y<2;y++)for(int x=0;x<3;x++)spot.SetPixel(x,y,new Color("#995b51"));
        spot.SetPixel(5,1,new Color("#a56556"));spot.SetPixel(6,1,new Color("#a56556"));
        stain=ImageTexture.CreateFromImage(spot);
    }
    internal void Sync(IReadOnlyList<EggState> current, IReadOnlyList<BloodMark> groundMarks, Color tint)
    {
        seen.Clear();
        foreach(var egg in current)
        {
            if(!seen.Add(egg.Id))throw new InvalidDataException("Duplicate live egg ID.");
            if(!eggs.TryGetValue(egg.Id,out var n))eggs.Add(egg.Id,n=new EggNodes(root).Attach());
            var art=source.PreviewEggArt(egg);float x=source.EggWiggle(egg);n.Ground=egg.Position;n.Wiggle=x;
            // Flatten the nest onto the terrain rather than standing a card in front of the shell.
            PlaceOnGround(n.Nest,nest,egg.Position,new(29,11),tint,.003f);
            Hd2dWorldBillboards.Place(n.Shell,art,egg.Position,0,new(-11.5f+x,-29),new(23,29),tint);
            if(source.SelectedEgg==egg.Id)
                Hd2dWorldBillboards.Place(n.Outline,source.PreviewOutlineTexture(art),egg.Position,0,new(-13.5f+x,-31),new(27,33),Colors.White,-.001f);
            else n.Outline.Visible=false;
        }
        removed.Clear();foreach(var id in eggs.Keys)if(!seen.Contains(id))removed.Add(id);
        foreach(var id in removed){eggs[id].Group.Free();eggs.Remove(id);}
        for(int i=marks.Count-1;i>=groundMarks.Count;i--){marks[i].Sprite.Free();marks.RemoveAt(i);}
        for(int i=0;i<groundMarks.Count;i++)
        {
            var p=groundMarks[i].Position;
            if(i==marks.Count){var node=Hd2dWorldBillboards.MakeSprite();root.AddChild(node);marks.Add(new(node,p));PlaceOnGround(node,stain,p,new(7,3),tint,.002f);}
            else if(marks[i].Ground!=p){var node=marks[i].Sprite;PlaceOnGround(node,stain,p,new(7,3),tint,.002f);marks[i]=new(node,p);}
            else marks[i].Sprite.Modulate=tint;
        }
    }
    // Camera right lies in the ground plane. Scale the depth dimension so its on-screen
    // extent equals the source's legacy footprint under the fixed orthographic pitch.
    private static void PlaceOnGround(Sprite3D s,Texture2D texture,NVector p,NVector size,Color tint,float rise)
    {
        var right=Hd2dWorldCamera.CameraBasis.X;
        var north=new Vector3(-1,0,-1).Normalized();var tex=texture.GetSize();
        s.Transform=new Transform3D(new Basis(right*size.X/tex.X,north*size.Y/tex.Y/MathF.Sin(Hd2dWorldCamera.Pitch),Vector3.Up),
            Hd2dWorldCamera.Physical(p)+Vector3.Up*rise);
        s.Texture=texture;s.Modulate=tint;s.Visible=true;
    }
    internal bool TryHit(Vector2 projected,out Guid id,out Vector3 physicalHit)
    {
        id=Guid.Empty;physicalHit=default;float front=float.NegativeInfinity;
        foreach(var (candidate,n) in eggs)
        {
            var a=PixelWorld.ToScreen(new(n.Ground.X,n.Ground.Y));
            float x=projected.X-a.X+11.5f-n.Wiggle,y=projected.Y-a.Y+29;
            if(x<0||x>=23||y<0||y>=29)continue;
            var tex=n.Shell.Texture;
            if(!masks.TryGetValue(tex,out var mask))
            {
                using var im=tex.GetImage();mask=new byte[23*29];for(int j=0;j<29;j++)for(int i=0;i<23;i++)
                    mask[j*23+i]=(byte)(im.GetPixel(i,j).A>.1f?1:0);
                masks.Add(tex,mask);
            }
            if(mask[(int)y*23+(int)x]==0)continue;
            var hit=Hd2dWorldCamera.ArtCentre(n.Ground,0,new(projected.X-a.X,projected.Y-a.Y),NVector.Zero);
            float depth=hit.Dot(Hd2dWorldCamera.Back);
            if(depth>front||(depth==front&&candidate.CompareTo(id)<0)){front=depth;id=candidate;physicalHit=hit;}
        }
        return id!=Guid.Empty;
    }
    internal void ReleaseAfterOwnerExit(){eggs.Clear();marks.Clear();masks.Clear();nest.Dispose();stain.Dispose();}
    public void Dispose()
    {
        foreach(var n in eggs.Values)if(GodotObject.IsInstanceValid(n.Group))n.Group.Free();
        foreach(var m in marks)if(GodotObject.IsInstanceValid(m.Sprite))m.Sprite.Free();
        ReleaseAfterOwnerExit();
    }
}
