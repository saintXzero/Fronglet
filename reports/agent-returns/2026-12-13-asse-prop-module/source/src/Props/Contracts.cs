using System.Collections.Immutable;
using System.Numerics;

namespace Fronglet.Props;

public sealed record Problem(string Code, string Field, string Reason);

public sealed record Result<T> where T : class
{
    public T? Value { get; }
    public Problem? Error { get; }
    public bool Ok => Error is null;
    internal Result(T value) => Value = value;
    internal Result(Problem error) => Error = error;
}

// Fail at the first invalid field. Public input boundaries return structured errors.
internal sealed class Invalid(Problem problem) : Exception(problem.Reason)
{
    internal Problem Problem => problem;
    internal static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool valid,
        string code, string field, string reason)
    {
        if (!valid) throw new Invalid(new(code, field, reason));
    }

    internal static Result<T> Try<T>(Func<T> action) where T : class
    {
        try { return new(action()); }
        catch (Invalid e) { return new(e.Problem); }
    }
}

public static class Space
{
    public const int PlotSize = 20;
    public const float Scale = .01f;
    // Simulation (X,Y) -> horizontal (X,Z). Elevation is already in export units.
    public static Vector3 FromPlot(float x, float y, float elevation = 0) => new(x * Scale, elevation, y * Scale);
}

public sealed record Request(string PresetId, int PresetVersion, int GeneratorVersion, ulong Seed,
    DesignIntent? Intent = null);
public sealed record Material(string Id, string Color, int RoughnessPermille);
public sealed record Budget(int Vertices, int Triangles, int Materials);
public sealed record Footprint(int Width, int Depth); // logical simulation units only
public sealed record Interval(int Min, int Max);
public sealed record ShapeRanges(Interval Width, Interval Height, Interval Depth,
    Interval Turn, Interval Slope, Interval Profile);
public sealed record Shape(int Width, int Height, int Depth, int Turn, int Slope, int Profile);

public sealed record Preset(int SchemaVersion, string Id, int PresetVersion, string Generator,
    int GeneratorVersion, string Status, string Units, string Origin, Footprint Footprint,
    ImmutableArray<string> Roles, Budget Budget, ImmutableArray<Material> Materials,
    ShapeRanges? Parameters, Template? Template);

// A descriptor is the complete, resolved input to one version of a generator.
// Regeneration reads these values directly, without consulting seed streams or presets.
public sealed record Descriptor(int SchemaVersion, string PresetId, int PresetVersion, string Generator,
    int GeneratorVersion, ulong Seed, Footprint Footprint, Budget Budget,
    ImmutableArray<Material> Materials, Shape Choices);

public readonly record struct Bounds(Vector3 Min, Vector3 Max);
public readonly record struct Socket(string Name, string Role, Vector3 Position);
public sealed record Surface(string Role, int Material, ImmutableArray<Vector3> Positions,
    ImmutableArray<Vector3> Normals, ImmutableArray<ushort> Indices);

public sealed record Recipe(Descriptor Descriptor, Bounds Bounds, ImmutableArray<Socket> Sockets,
    ImmutableArray<Surface> Surfaces)
{
    public Footprint Footprint => Descriptor.Footprint;
    public int Vertices => Surfaces.Sum(s => s.Positions.Length);
    public int Triangles => Surfaces.Sum(s => s.Indices.Length / 3);
    public int AttributeBytes => Vertices * 24;
    public int IndexBytes => Triangles * 6;
}

// Local X/Z rectangles in simulation units. Interior anchors retain source precision.
public sealed record Rect(int X, int Z, int Width, int Depth)
{
    internal bool Inside(int size) => X >= 0 && Z >= 0 && Width > 0 && Depth > 0 &&
        Width <= size && Depth <= size && X <= size - Width && Z <= size - Depth;
    internal bool Intersects(Rect other) => X < other.X + other.Width && X + Width > other.X &&
        Z < other.Z + other.Depth && Z + Depth > other.Z;
}
public sealed record Anchor(string Role, Rect Occupied, string Socket, decimal X, decimal Height, decimal Z);
public sealed record Slot(string Id, Rect Area);
public sealed record Layout(string Id, ImmutableArray<string> Slots);
public sealed record Template(ImmutableArray<Anchor> Anchors, ImmutableArray<Rect> Clearances,
    ImmutableArray<string> Palettes, ImmutableArray<Layout> Layouts, ImmutableArray<Slot> Slots,
    ImmutableArray<string> Decorations, int MaxDecorations);
public sealed record Decoration(string Slot, string Item);
public sealed record DesignIntent(string PaletteId, string LayoutId, ImmutableArray<Decoration> Decorations);
public sealed record Placement(string Slot, string Item, Rect Area);
public sealed record InteriorRecipe(int SchemaVersion, string PresetId, int PresetVersion, int GeneratorVersion,
    ulong Seed, Footprint Footprint, Template Template,
    string PaletteId, string LayoutId, ImmutableArray<Placement> Decorations);
