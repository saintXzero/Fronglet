using System.Numerics;

namespace Fronglet.Landscape;

/// <summary>Fixed temperate locale, not the player's GPS or wall clock. X=east, Y=up, -Z=north.
/// No engine types, clock updates, save fields or RNG. Cloud is optical cover, not a time offset.</summary>
internal static partial class LandscapeSun
{
    internal readonly record struct Sample(
        Vector3 Towards, float DirectEnergy, float AmbientEnergy, float DayFill,
        float Warmth, float Twilight, float Cover)
    {
        internal float BeamShare => Math.Clamp(DirectEnergy / 1.18f, 0, 1);
    }

    // Optical coverage at a fixed world anchor. A combined build supplies a weather bridge.
    // The isolated solar lane has clear sky; missing integration must never affect save state.
    static partial void SampleWeather(int seed, double simSeconds, ref float cover);

    internal static Sample AtWorld(int seed, double simSeconds, double dayPhase)
    {
        float cover = 0;
        SampleWeather(seed, simSeconds, ref cover);
        return At(dayPhase, cover);
    }

    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    private const double Lat = 44 * Math.PI / 180, Decl = 10 * Math.PI / 180;
    private static readonly double SinLat = Math.Sin(Lat), CosLat = Math.Cos(Lat);
    private static readonly double SinDecl = Math.Sin(Decl), CosDecl = Math.Cos(Decl);

    internal static Sample At(double dayPhase, float cover)
    {
        // Spherical rotation of a fixed declination vector about the local polar axis.
        // Never rotate a sunset vector by interpolating wrapped Euler angles.
        double phase = double.IsFinite(dayPhase) ? dayPhase - Math.Floor(dayPhase) : .5;
        double hour = Math.Tau * (phase - .5);
        var (sinHour, cosHour) = Math.SinCos(hour);
        double east = -CosDecl * sinHour;
        double up = SinLat * SinDecl + CosLat * CosDecl * cosHour;
        double north = CosLat * SinDecl - SinLat * CosDecl * cosHour;
        var toSun = Vector3.Normalize(new Vector3((float)east, (float)up, (float)-north));
        cover = float.IsFinite(cover) ? Math.Clamp(cover, 0, 1) : 0;
        // A short soft onset avoids a light flashing on exactly at sunrise. Below the
        // geometric horizon there is no direct light. Twilight lives only in the sky fill.
        double elevation = Math.Max(0, up);
        double beam = 1.18 * Smooth(0, .13, up) * (.38 + .62 * Math.Sqrt(elevation));
        double daylight = Smooth(-.155, .32, up);
        double warm = 1 - Smooth(.025, .57, up);
        double twilight = Smooth(-.19, -.02, up) * (1-Smooth(.045, .36, up));
        return new(toSun, (float)(beam * (1-.84 * cover*cover)),
            (float)(.36 + .23*daylight + .09*daylight*cover), (float)daylight,
            (float)warm, (float)twilight, cover);
    }

    // Planimetric offset per unit object height. The capped optical penumbra is an
    // illustration at this pixel scale, not a second infinite shadow at the horizon.
    internal static Vector2 GroundShadow(Sample s)
    {
        float length = MathF.Max(.33f, s.Towards.Y);
        return new(-s.Towards.X / length, -s.Towards.Z / length);
    }
}
