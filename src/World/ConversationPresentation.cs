using Godot;
using Fronglet.Simulation;
namespace Fronglet.World;
public partial class PixelWorld
{
    private static Color ConversationColor(Guid id)=>new Color(new[]{"#e4cc84","#8bcbb6","#dca591","#aebfe1"}[id.ToByteArray()[0]%4]);
    private Vector2 GroundPoint(Frong f)=>ToScreen(_poses.TryGetValue(f.Id,out var pose)?new(pose.Position.X,pose.Position.Y):new(f.Position.X,f.Position.Y));
    private void DrawConversationGround()
    {
        if(Selected is {} selected&&World.Creatures.Find(f=>f.Id==selected&&!f.IsDead&&!f.Held) is {} observer)
        {
            var facing=World.PerceptionFacing(observer);
            float angle=Mathf.Atan2(facing.Y,facing.X);
            Vector2 Project(float direction,float radius)=>ToScreen(new(observer.Position.X+Mathf.Cos(direction)*radius,observer.Position.Y+Mathf.Sin(direction)*radius));
            var arc=Enumerable.Range(0,25).Select(i=>Project(angle-Mathf.Pi/4+i*Mathf.Pi/48,SimulationWorld.VisionRadius)).ToArray();
            var center=GroundPoint(observer);DrawColoredPolygon(new[]{center}.Concat(arc).ToArray(),new Color(.75f,.88f,.65f,.035f));
            DrawPolyline(new[]{center}.Concat(arc).Append(center).ToArray(),new Color(.76f,.87f,.65f,.20f),.8f,true);
            for(int i=0;i<32;i+=2)DrawLine(Project(i*Mathf.Tau/32,SimulationWorld.HearingRadius),Project((i+1)*Mathf.Tau/32,SimulationWorld.HearingRadius),new Color(.65f,.85f,.9f,.45f),1,true);
        }
        foreach(var session in World.Conversations)
        {
            Color color=ConversationColor(session.Id);var center=ToScreen(new(session.Center.X,session.Center.Y));
            foreach(var id in session.Participants)
            {
                var f=World.Creatures.Find(f=>f.Id==id&&!f.IsDead&&!f.Held);if(f==null)continue;
                var point=GroundPoint(f);DrawLine(center,point,new Color(color,.35f),1,true);
                DrawPolyline(Enumerable.Range(0,25).Select(i=>point+new Vector2(Mathf.Cos(i*Mathf.Tau/24)*14,Mathf.Sin(i*Mathf.Tau/24)*6)).ToArray(),new Color(color,session.Joining.Contains(id)||session.Phase=="approach"?.4f:.85f),1.2f,true);
            }
            DrawCircle(center,2,new Color(color,.8f));
        }
    }
    private void DrawConversationActivity()
    {
        foreach(var session in World.Conversations.Where(c=>c.Phase=="talk"))
        {
            var waiting=World.Creatures.Find(f=>f.Id==session.NextSpeakerId&&!session.Joining.Contains(f.Id));if(waiting==null)continue;
            var p=GroundPoint(waiting)-new Vector2(0,36*LifeScale(waiting));Color color=ConversationColor(session.Id);
            DrawColoredPolygon([p+new Vector2(-9,-5),p+new Vector2(9,-5),p+new Vector2(9,5),p+new Vector2(2,5),p+new Vector2(0,8),p+new Vector2(-2,5),p+new Vector2(-9,5)],new Color("#fff2ce"));
            if(waiting.PendingRequest!=null)
            {
                DrawRect(new Rect2(p-new Vector2(6,1),new Vector2(12,2)),new Color("#c2cfab"));
                float offset=ReducedMotion?4:4+4*Mathf.Sin((float)World.Time*3);
                DrawRect(new Rect2(p+new Vector2(-6+offset,-1),new Vector2(4,2)),new Color("#476047"));
            }
            else for(int i=0;i<3;i++)DrawCircle(p+new Vector2((i-1)*4,0),1.15f,new Color("#476047"));
        }
    }
}
