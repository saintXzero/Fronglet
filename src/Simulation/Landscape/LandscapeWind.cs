using System;

namespace Fronglet.Landscape;

/// <summary>Horizontal direction of travel (+X, +Y in simulation coordinates), not a meteorological 'from' bearing.
/// Dimensionless weather and motion channels are in [0,1]. These are presentation hints, not forces applied to entities.</summary>
public readonly record struct WindSample(float DirectionX, float DirectionY, float Strength01,
    float Gust01, float Cloud01, float Motion01);

/// <summary>Seeded weather fronts and traveling gust bands. The complete input is a world seed,
/// persisted simulation seconds, and absolute horizontal simulation position (100 units = 1 mesh metre).
/// Sampling never depends on frame count, chunk order, wall time, a random stream or renderer state.</summary>
public static class LandscapeWind
{
    // Long enough for a meadow of grass to bend in one direction together instead of pinwheeling.
    private const int FrontSeconds = 128;
    private const int FrontCount = 1 << 20;
    private const double Period = (double)FrontSeconds * FrontCount;

    public static Frame At(int seed, double simSeconds) => new(seed, simSeconds);

    public static WindSample Sample(int seed, double simSeconds, float worldX, float worldY, bool reducedMotion = false)
        => At(seed, simSeconds).SampleAt(worldX, worldY, reducedMotion);

    /// <summary>Prepare this once per simulation timestamp for multiple points. An immutable value, not a global cache.</summary>
    public readonly struct Frame
    {
        private readonly Front previous, next;
        private readonly double age, blend, meanBearing;

        internal Frame(int seed, double seconds)
        {
            if (!double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            // Deliberate circular key space (~1.55k days); adjacent keys/advected phases match at its seam.
            double clock = seconds % Period;
            if (clock < 0) clock += Period;
            int epoch = (int)(clock / FrontSeconds);
            age = clock - epoch * FrontSeconds;
            previous = Front.Make(seed, epoch & (FrontCount - 1));
            next = Front.Make(seed, (epoch + 1) & (FrontCount - 1));
            double u = age / FrontSeconds;
            blend = u * u * u * (10 + u * (-15 + u * 6));
            // Interpolate the short arc rather than an angle through 0 or the length of two opposing vectors.
            meanBearing = previous.Bearing + blend * Math.IEEERemainder(next.Bearing - previous.Bearing, Math.Tau);
        }

        public WindSample SampleAt(float worldX, float worldY, bool reducedMotion = false)
        {
            if (!float.IsFinite(worldX)) throw new ArgumentOutOfRangeException(nameof(worldX));
            if (!float.IsFinite(worldY)) throw new ArgumentOutOfRangeException(nameof(worldY));
            var a = previous.AirAt(worldX, worldY, age);
            var b = next.AirAt(worldX, worldY, age - FrontSeconds);
            float gust = Unit(Mix(a.Gust, b.Gust, blend));
            float cloud = Unit(Mix(a.Cloud, b.Cloud, blend));
            double bearing = meanBearing + Mix(a.Veer, b.Veer, blend);
            float speed = Unit(Mix(previous.Breeze, next.Breeze, blend) * .56 + .09 + .35 * gust);
            return new((float)Math.Cos(bearing), (float)Math.Sin(bearing), speed, gust, cloud, reducedMotion ? 0f : speed);
        }
    }

    private readonly record struct Air(double Gust, double Cloud, double Veer);

    private readonly record struct Front(double Bearing, double Cos, double Sin, double Breeze,
        double Overcast, double OffsetA, double OffsetB, double Speed)
    {
        public static Front Make(int seed, int index)
        {
            uint id = Scramble(unchecked((uint)seed) ^ Scramble((uint)index + 113u));
            double bearing = Draw(id, 1) * Math.Tau;
            double breeze = Draw(id, 2);
            return new(bearing, Math.Cos(bearing), Math.Sin(bearing), breeze, Draw(id, 3),
                Draw(id, 4) * Math.Tau, Draw(id, 5) * Math.Tau, 12 + 30 * breeze);
        }

        public Air AirAt(float x, float y, double t)
        {
            double along = x * Cos + y * Sin;
            double across = -x * Sin + y * Cos;
            double traveling = along - t * Speed;
            // A broad traveling pulse with a curved front plus a nested faster ripple. Each is sampled in world
            // space, not in chunk UVs. Both remain associated with their own front while the regional wind turns.
            double broad = .5 + .5 * Math.Cos(traveling / 68 + .57 * Math.Sin(across / 140 + OffsetB) + OffsetA);
            double detail = .5 + .5 * Math.Sin((along - t * (Speed + 4)) / 21 + across / 91 + OffsetB);
            double gust = broad * broad * (.72 + .28 * detail);
            double veil = Math.Cos(traveling / 530 + .39 * Math.Sin(across / 810 + OffsetA) + OffsetB);
            double cloud = .10 + .78 * Overcast + .10 * veil;
            double veer = .115 * Math.Sin(traveling / 176 + across / 357 + OffsetA) + .038 * (detail - .5);
            return new(gust, cloud, veer);
        }
    }

    private static double Mix(double a, double b, double u) => a + (b - a) * u;
    private static float Unit(double v) => (float)Math.Clamp(v, 0, 1);
    // Fixed integer mixing for decorations; no platform GetHashCode, mutable RNG or cryptographic use.
    private static uint Scramble(uint v)
    {
        unchecked { v = (v ^ (v >> 13)) * 0x6eed0e9du; v = (v ^ (v >> 17)) * 0x5d588b65u; return v ^ (v >> 15); }
    }
    private static double Draw(uint id, uint lane) => (Scramble(unchecked(id + 0x92d68ca3u * lane)) + .5) / 4294967296.0;
}
