using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class PixelWorld
{
    private static readonly Color[] ConversationPalette=[new("#e4cc84"),new("#8bcbb6"),new("#dca591"),new("#aebfe1")];
    private static Color ConversationColor(Guid id){Span<byte> key=stackalloc byte[16];id.TryWriteBytes(key);return ConversationPalette[key[0]%4];}
    private readonly Vector2[] _conversationRing=new Vector2[25];
    private readonly Vector2[] _visionShape=new Vector2[27];
    private Vector2 GroundPoint(Frong f)=>ToScreen(_poses.TryGetValue(f.Id,out var pose)?new(pose.Position.X,pose.Position.Y):new(f.Position.X,f.Position.Y));
    private void DrawConversationGround()
    {
        if(Selected is {} selected&&World.Creatures.Find(f=>f.Id==selected&&!f.IsDead&&!f.Held) is {} observer)
        {
            var facing=World.PerceptionFacing(observer);
            float angle=Mathf.Atan2(facing.Y,facing.X);
            Vector2 Project(float direction,float radius)=>ToScreen(new(observer.Position.X+Mathf.Cos(direction)*radius,observer.Position.Y+Mathf.Sin(direction)*radius));
            var center=GroundPoint(observer);_visionShape[0]=center;for(int i=0;i<25;i++)_visionShape[i+1]=Project(angle-Mathf.Pi/4+i*Mathf.Pi/48,SimulationWorld.VisionRadius);_visionShape[26]=center;
            DrawColoredPolygon(_visionShape,new Color(.75f,.88f,.65f,.035f));DrawPolyline(_visionShape,new Color(.76f,.87f,.65f,.20f),.8f,true);
            for(int i=0;i<32;i+=2)DrawLine(Project(i*Mathf.Tau/32,SimulationWorld.HearingRadius),Project((i+1)*Mathf.Tau/32,SimulationWorld.HearingRadius),new Color(.65f,.85f,.9f,.45f),1,true);
        }
        foreach(var session in World.Conversations)
        {
            Color color=ConversationColor(session.Id);var center=ToScreen(new(session.Center.X,session.Center.Y));
            foreach(var id in session.Participants)
            {
                var f=World.Creatures.Find(f=>f.Id==id&&!f.IsDead&&!f.Held);if(f==null)continue;
                var point=GroundPoint(f);DrawLine(center,point,new Color(color,.35f),1,true);
                bool speaking=session.ActiveSpeakerId==id;for(int i=0;i<25;i++)_conversationRing[i]=point+new Vector2(Mathf.Cos(i*Mathf.Tau/24)*14,Mathf.Sin(i*Mathf.Tau/24)*6);
                DrawPolyline(_conversationRing,new Color(color,session.Joining.Contains(id)||session.Phase=="approach"?.4f:.85f),speaking?2.8f:1.2f,true);
                if(speaking){DrawColoredPolygon([point+new Vector2(-3,6),point+new Vector2(3,6),point+new Vector2(0,9)],color);}
            }
            DrawCircle(center,2,new Color(color,.8f));
        }
    }
    private void DrawConversationActivity()
    {
        foreach(var actor in World.Creatures)
        {
            if(actor.IsDead||actor.Held)continue;
            var session=World.ConversationFor(actor.Id,false);
            bool speaking=session?.ActiveSpeakerId==actor.Id;
            bool waiting=session is {} group&&group.NextSpeakerId==actor.Id&&group.Phase=="talk"&&!group.Joining.Contains(actor.Id);
            string state=speaking?"speaking":actor.PendingRequest!=null?actor.CognitionStage:waiting?session!.TurnStage=="speaking"?"waiting":session.TurnStage=="comprehending"?"comprehending":"idea":actor.Action=="meditate"?"rest":actor.Emotions.Dominant;
            // Primary cognitive marker wins, but emotions remain independently inspectable.
            if(state is "idle" or "calm")continue;
            var p=GroundPoint(actor)-new Vector2(0,36*LifeScale(actor));
            var wanted=new Rect2(p-new Vector2(8,6),new Vector2(16,12));if(!PlaceOverhead(wanted,out var placed))continue;
            if(placed.Position!=wanted.Position)DrawLine(p+new Vector2(0,5),placed.GetCenter()+new Vector2(0,6),new Color("#d9bc7780"));p=placed.GetCenter();
            Color ink=new("#476047"),paper=new("#fff2ce"),gold=new("#c89b48");
            if(speaking)DrawRect(new Rect2(p-new Vector2(8,6),new Vector2(16,12)),ConversationColor(session!.Id));
            DrawRect(new Rect2(p-new Vector2(7,5),new Vector2(14,10)),paper);
            void Pixel(float x,float y,float w=1,float h=1)=>DrawRect(new Rect2(p+new Vector2(x,y),new Vector2(w,h)),ink);
            switch(state)
            {
                case "generating":
                    DrawRect(new Rect2(p-new Vector2(6,1),new Vector2(12,2)),new Color("#c2cfab"));
                    float offset=ReducedMotion?4:4+4*Mathf.Sin((float)_ambienceTime*3);
                    DrawRect(new Rect2(p+new Vector2(-6+offset,-1),new Vector2(4,2)),ink);break;
                case "planning": Pixel(-4,-3,6,6);DrawRect(new Rect2(p+new Vector2(-3,-2),new Vector2(4,4)),paper);Pixel(-2,-1,2);Pixel(-2,1,3);Pixel(2,-3,1,5);break;
                case "queued": DrawArc(p,3,0,Mathf.Tau,12,ink,1);Pixel(0,-2,1,3);Pixel(0,0,2,1);break;
                case "waiting": Pixel(-4,0,8,1);Pixel(-4,-2,2,2);Pixel(2,-2,2,2);break;
                case "comprehending": for(int i=0;i<3;i++)Pixel(-5+i*4,-1,2,2);break;
                case "idea": DrawCircle(p+new Vector2(0,-1),3,gold);Pixel(-1,2,3,2);Pixel(-2,-4,4);break;
                case "speaking": Pixel(-4,-1,2,2);Pixel(-1,-3,2,6);Pixel(2,-2,2,4);break;
                case "joy": Pixel(-4,-2,2,2);Pixel(2,-2,2,2);Pixel(-3,1);Pixel(-2,2,4);Pixel(2,1);break;
                case "sadness": DrawColoredPolygon([p+new Vector2(0,-4),p+new Vector2(-3,1),p+new Vector2(-2,3),p+new Vector2(2,3),p+new Vector2(3,1)],new Color("#5b87a1"));break;
                case "anger": ink=new Color("#9b4e43");Pixel(-4,-3,2);Pixel(-2,-2,2);Pixel(2,-3,2);Pixel(0,-2,2);Pixel(-3,1,2,2);Pixel(1,1,2,2);break;
                case "curiosity": Pixel(-2,-3,4);Pixel(1,-2,1,2);Pixel(-1,0,2);Pixel(-1,2,2,2);break;
                case "fear": Pixel(-1,-4,2,5);Pixel(-1,2,2,2);break;
                case "rest": DrawCircle(p,3,ink);DrawCircle(p+new Vector2(2,-2),3,paper);break;
                default:break;
            }
        }
    }
}
