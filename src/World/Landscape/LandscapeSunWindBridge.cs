namespace Fronglet.Landscape;

internal static partial class LandscapeSun
{
    // One world-wide synoptic cover sample. Lighting must not change on camera cuts or as
    // chunks load. In a saved simulation the same seed/time yields the same direct/sky balance.
    static partial void SampleWeather(int seed, double simSeconds, ref float cover)
        => cover = LandscapeWind.Sample(seed, simSeconds, 0, 0).Cloud01;
}
