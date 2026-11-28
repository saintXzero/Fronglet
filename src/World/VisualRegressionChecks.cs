using Godot;
using System.Security.Cryptography;
using NVector=System.Numerics.Vector2;
namespace Fronglet.World;

public partial class PixelWorld
{
    /// <summary>Opt-in engine regression checks. Normal gameplay never invokes this.</summary>
    public void VerifyVisualOverhaul()
    {
        void Require(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        string Hash(Texture2D texture){using var bitmap=texture.GetImage();return Convert.ToHexString(SHA256.HashData(bitmap.GetData()));}
        foreach(string species in new[]{"ground","sun"})
        {
            var expressions=new[]{"blink","happy","fear","sad","eat","talk","sleep","hurt","carry","fall","dead"}.Select(s=>Hash(_art[$"{species}:2:{s}"])).Distinct().Count();
            Require(expressions>=9,$"{species} expressions are not visually distinct enough: {expressions}");
            Require(Enumerable.Range(0,8).Select(d=>Hash(_art[$"{species}:{d}:0"])).Distinct().Count()==8,species+" lost a facing");
        }
        var coarse=new Pose(NVector.Zero);var fine=new Pose(NVector.Zero);bool wasAnimating=Animate;Animate=true;
        UpdatePose(Guid.Empty,coarse,new(7,0),.1f,false);UpdatePose(Guid.Empty,coarse,new(14,0),.1f,false);
        for(int i=1;i<=14;i++)UpdatePose(Guid.Empty,fine,new(i,0),.01f,false);
        Require(Math.Abs(coarse.Walk-fine.Walk)<.001f&&WalkFrame(coarse.Walk,true)==WalkFrame(fine.Walk,true),"walk cycle depends on render frequency rather than distance");
        UpdatePose(Guid.Empty,fine,new(14,0),.1f,false);Require(!fine.Moving&&WalkFrame(fine.Walk,fine.Moving)==0,"stationary feet continue walking");
        var actor=World.Creatures.First(f=>!f.IsDead);var before=actor.Position;var facing=actor.FacingDirection;var faceTarget=actor.FaceTarget;
        actor.FaceTarget=null;actor.FacingDirection=NVector.Normalize(new NVector(-1,1));_Process(0);
        Require(actor.Position==before&&_poses[actor.Id].Direction==Direction(actor.FacingDirection),"visual facing waits for displacement");
        actor.FacingDirection=facing;actor.FaceTarget=faceTarget;Animate=wasAnimating;_Process(0);
        GD.Print("FRONGLET_VISUAL_ASSETS_OK expressions=9+ directions=8 distance_walk=True anticipation_facing=True");
    }
}
