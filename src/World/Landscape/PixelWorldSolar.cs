using Godot;
using Fronglet.Simulation;
using Fronglet.Landscape;
using SolarSample = Fronglet.Landscape.LandscapeSun.Sample;

namespace Fronglet.World;

public partial class PixelWorld
{
    // Per world/view, not a global editor setting. No scene allocations for the legacy arm.
    internal bool LandscapeSunEnabled { get; } = OS.GetCmdlineUserArgs().Contains("--landscape-next");
    private SimulationWorld? solarWorld;
    private double solarTime = double.NaN, solarDay = double.NaN;
    private SolarSample solarSample;
    internal SolarSample SolarFor(SimulationWorld world)
    {
        double phase = world.DayPhase;
        if (!ReferenceEquals(world, solarWorld) || world.Time != solarTime || phase != solarDay)
        {
            solarWorld = world;
            solarTime = world.Time;
            solarDay = phase;
            solarSample = LandscapeSun.AtWorld(world.Settings.Seed, solarTime, solarDay);
        }
        return solarSample;
    }

    private static readonly Color CanvasNight = new(.61f,.66f,.78f), CanvasDay = new(.99f,1,.97f),
        SunHigh = new("#fff0cf"), SunLow = new("#ffaf77"), SkyNight = new("#687d9b"),
        SkyDay = new("#c3d6e0"), SkyDusk = new("#dfb69d"), SkyCloud = new("#afbbc9"),
        VoidNight = new("#192833"), VoidDay = new("#536d70"), VoidDusk = new("#96796e");

    internal static Color LandscapeCanvasTint(SolarSample s)
    {
        var c = CanvasNight.Lerp(CanvasDay, s.DayFill);
        c = c.Lerp(new Color(.96f,.80f,.76f), .46f*s.Twilight*(1-.64f*s.Cover));
        return c.Lerp(new Color(.76f,.81f,.86f), .37f*s.Cover*s.DayFill);
    }

    internal static void ApplySolarLighting(SolarSample s, DirectionalLight3D sun, Godot.Environment environment)
    {
        var toSun = new Vector3(s.Towards.X, s.Towards.Y, s.Towards.Z);
        // Godot emits along local -Z; towards-sun is +Z. This basis drives actual shadow maps
        // and aperture projection. A fixed-latitude orbit never passes the look-at up-vector pole.
        sun.Basis = Basis.LookingAt(-toSun, Vector3.Up);
        sun.LightEnergy = s.DirectEnergy;
        sun.LightColor = SunHigh.Lerp(SunLow, s.Warmth);
        environment.AmbientLightEnergy = s.AmbientEnergy;
        environment.AmbientLightColor = SkyNight.Lerp(SkyDay, s.DayFill)
            .Lerp(SkyDusk, s.Twilight*(1-.68f*s.Cover))
            .Lerp(SkyCloud, .62f*s.Cover*s.DayFill);
        environment.BackgroundColor = VoidNight.Lerp(VoidDay,s.DayFill)
            .Lerp(VoidDusk,.66f*s.Twilight*(1-.7f*s.Cover));
    }

    internal static Color SolarFog(SolarSample s) =>
        SkyNight.Lerp(SkyDay, s.DayFill).Lerp(SkyDusk,.72f*s.Twilight*(1-.65f*s.Cover))
            .Lerp(SkyCloud, .68f*s.Cover*s.DayFill);

    private Rect2 solarVisible;
    private int solarCastRemaining;
    private void BeginSolarShadowPass()
    {
        solarVisible = (GetGlobalTransformWithCanvas().AffineInverse()*GetViewportRect()).Grow(110);
        solarCastRemaining = 768; // only the additional optical lobe; real contact shadows are never removed
    }

    private void DrawSolarShadow(Vector2 p, Vector2 radius, float opacity)
    {
        if (solarCastRemaining == 0 || !solarVisible.HasPoint(p)) return;
        var s = SolarFor(World);
        if (s.BeamShare < .015f) return; // the contact remains; no false nocturnal cast shadow
        var g = LandscapeSun.GroundShadow(s);
        var end = new Vector2(.85f*(g.X-g.Y), .42f*(g.X+g.Y)) * radius.X * .96f;
        float reach = end.Length();
        if (reach < .25f) return;
        solarCastRemaining--;
        var along = end / reach;
        // As the source drops, the shadow elastic stretches away from the ground contact;
        // the additional dark lobe is softened by cloud cover. Reuse the owned polygon buffer.
        Vector2 cross = new(-along.Y, along.X);
        var mid = p + end*.5f;
        for (int i = 0; i < _shadowPoints.Length; i++)
        {
            float a = i * Mathf.Tau / _shadowPoints.Length;
            _shadowPoints[i] = mid + along*(MathF.Cos(a)*(reach*.52f+radius.Y*.6f))
                + cross*(MathF.Sin(a)*radius.Y*.93f);
        }
        DrawColoredPolygon(_shadowPoints, new Color(.06f,.095f,.13f,opacity*(.50f+.54f*s.BeamShare)*Math.Min(1,s.BeamShare*5)));
    }
}
