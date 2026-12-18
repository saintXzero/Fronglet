using Godot;

namespace Fronglet.UI;

/// <summary>A static cloud aperture drawn over the transparent diorama. It never owns the scene or input.</summary>
public partial class MenuDreamFrame : Control
{
    internal Rect2 SceneRect { get; set; } = new(401,23,991,586);
    internal Color Surround { get; set; } = new("#173830");
    internal Color CloudLight { get; set; } = new("#effaff");
    internal Color CloudShade { get; set; } = new("#bddff1");
    internal const float Radius = 62;

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _Draw()
    {
        var r=SceneRect;
        // Real rounded silhouette without changing the existing actor projection or viewport.
        MaskCorner(r.Position,new(1,1));
        MaskCorner(new(r.End.X,r.Position.Y),new(-1,1));
        MaskCorner(r.End,new(-1,-1));
        MaskCorner(new(r.Position.X,r.End.Y),new(1,-1));

        var random=new Random(2731);
        for(int edge=0;edge<4;edge++){
            bool horizontal=edge<2;float length=horizontal?r.Size.X:r.Size.Y;
            int count=horizontal?13:9;
            for(int i=0;i<count;i++){
                float u=Radius+5+(length-2*(Radius+5))*i/(count-1)+random.Next(-7,8);
                float drift=random.Next(-6,7);
                Vector2 c=edge switch{
                    0=>new(r.Position.X+u,r.Position.Y+drift+4),
                    1=>new(r.Position.X+u,r.End.Y+drift-4),
                    2=>new(r.Position.X+drift+3,r.Position.Y+u),
                    _=>new(r.End.X+drift-3,r.Position.Y+u)};
                // Top/bottom wisps stretch along the horizon; shorter stacked wisps turn up the sides.
                Wisp(c,horizontal?random.Next(84,123):random.Next(42,73),horizontal?random.Next(10,20):random.Next(13,23),i);
            }
        }
        foreach(var (position,sign) in new (Vector2,Vector2)[]{
            (r.Position,new(1,1)),(new(r.End.X,r.Position.Y),new(-1,1)),(r.End,new(-1,-1)),(new(r.Position.X,r.End.Y),new(1,-1))})
            for(int i=0;i<4;i++){
                float angle=(i+.5f)*Mathf.Pi/8;
                var arc=new Vector2(Radius-Radius*Mathf.Cos(angle),Radius-Radius*Mathf.Sin(angle));
                Wisp(position+sign*arc,54+i*6,13+(i%2)*4,i);
            }
    }

    private void MaskCorner(Vector2 corner,Vector2 sign)
    {
        var points=new Vector2[18];points[0]=corner;
        for(int i=0;i<=16;i++){
            float a=i*Mathf.Pi/32;
            points[i+1]=corner+sign*new Vector2(Radius-Radius*Mathf.Cos(a),Radius-Radius*Mathf.Sin(a));
        }
        DrawColoredPolygon(points,Surround);
    }

    private void Wisp(Vector2 c,float width,float height,int shape)
    {
        var shadow=new Color(CloudShade,.72f);
        var fill=new Color(CloudLight,.90f);
        // Long, fine cloud outlines with shallow uneven lobes; no rectangular perimeter.
        Vector2 Q(float x,float y)=>c+new Vector2(x*width,y*height);
        DrawColoredPolygon([Q(-.53f,.13f),Q(-.39f,-.08f),Q(-.25f,-.21f),Q(.22f,-.17f),Q(.42f,-.02f),
            Q(.54f,.14f),Q(.36f,.42f),Q(-.25f,.49f),Q(-.48f,.33f)],shadow);
        float crest=(shape%3-1)*.07f;
        DrawColoredPolygon([Q(-.50f,.04f),Q(-.34f,-.20f),Q(-.23f,-.20f),Q(-.15f,-.52f),Q(.03f,-.56f+crest),
            Q(.15f,-.36f),Q(.29f,-.40f),Q(.40f,-.19f),Q(.53f,.07f),Q(.29f,.30f),Q(-.33f,.32f),Q(-.47f,.20f)],fill);
    }
}
