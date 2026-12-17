using Godot;
using Fronglet.Props.Catalogue;
using NVector = System.Numerics.Vector2;

namespace Fronglet.World;

internal static class Hd2dWorldCamera
{
    internal static readonly float PixelsPerMetre = 100 * MathF.Sqrt(2) * .85f;
    internal static readonly float Pitch = MathF.Asin(.42f/.85f);
    internal static readonly Vector3 Back = new(MathF.Cos(Pitch)/MathF.Sqrt(2), MathF.Sin(Pitch), MathF.Cos(Pitch)/MathF.Sqrt(2));
    internal static readonly Basis CameraBasis = Basis.LookingAt(-Back, Vector3.Up);

    internal static Vector3 Physical(NVector ground, float rise = 0)
    {
        var p = Registry.Local(ground.X, rise, ground.Y);
        return new(p.X,p.Y,p.Z);
    }

    internal static void Bind(Camera3D camera, Transform2D canvas, Rect2 viewport)
    {
        // Use the effective smoothed canvas, not Camera2D.Position or target zoom.
        // This is the same inverse/projection used by the existing input path.
        var centre = PixelWorld.ToGround(canvas.AffineInverse() * viewport.GetCenter());
        float zoom = canvas.X.Length();
        if (!float.IsFinite(zoom) || zoom <= 0 || !Mathf.IsEqualApprox(canvas.Y.Length(),zoom)
            || Math.Abs(canvas.X.Dot(canvas.Y)) > .001f)
            throw new InvalidOperationException("Preview needs an unskewed uniform canvas camera.");
        camera.Transform = new Transform3D(CameraBasis, Physical(new(centre.X,centre.Y)) + Back*24);
        camera.Size = viewport.Size.Y / (zoom * PixelsPerMetre);
    }

    // Camera-plane art dimensions are NOT divided by Registry.H. Only physical elevation is.
    internal static Vector3 ArtCentre(NVector ground, float lift, NVector topLeft, NVector size, float towardCamera = 0)
    {
        var centre = topLeft + size/2 + new NVector(0,lift);
        return Physical(ground,lift) + CameraBasis.X*(centre.X/PixelsPerMetre)
            - CameraBasis.Y*(centre.Y/PixelsPerMetre) + Back*towardCamera;
    }
}
