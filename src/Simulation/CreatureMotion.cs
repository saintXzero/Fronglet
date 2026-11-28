using System.Numerics;
namespace Fronglet.Simulation;
public sealed partial class Frong
{
    public Vector2 IntendedDirection {get;internal set;}=Vector2.UnitY;
    public Vector2 FacingDirection {get;internal set;}=Vector2.UnitY;
    public float TurnRemaining {get;internal set;}
}
public sealed partial class SimulationWorld
{
    private void AdvanceMotion(Frong f,Vector2 waypoint,float dt)
    {
        Vector2 delta=waypoint-f.Position;float distance=delta.Length();if(distance<.001f){f.Velocity=Vector2.Zero;return;}
        f.IntendedDirection=delta/distance;
        // Hysteresis keeps tiny route corrections from flickering the facing sprite.
        float agreement=Vector2.Dot(f.FacingDirection,f.IntendedDirection);
        if(agreement<.90f)
        {
            bool starting=f.Velocity.LengthSquared()<.1f;
            f.FacingDirection=f.IntendedDirection;
            if(starting)f.TurnRemaining=.065f;
        }
        // Facing changes on an earlier physical tick than position. Continuing
        // route corners turn immediately, rather than pausing at every waypoint.
        if(f.TurnRemaining>0){f.TurnRemaining=Math.Max(0,f.TurnRemaining-dt);f.Velocity=Vector2.Zero;return;}
        var desired=f.IntendedDirection*Math.Min(32,MathF.Sqrt(220*distance));
        f.Velocity=Vector2.Lerp(f.Velocity,desired,1-MathF.Exp(-dt*9));
        if(f.Velocity.LengthSquared()<.00001f)return;
        Vector2 next=f.Position+Vector2.Normalize(f.Velocity)*Math.Min(distance,f.Velocity.Length()*dt);
        if(CanWalk(next))f.Position=next;else{f.Route.Clear();f.Velocity=Vector2.Zero;}
    }
}
