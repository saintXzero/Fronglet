using Godot;
using FileAccess = Godot.FileAccess;

namespace Fronglet.UI;

/// <summary>Load the single bundled face on the UI thread. GameUi.Font owns the only application cache.</summary>
internal static class PixelFontLoader
{
    private const string ReedPath = "res://assets/gui/fonts/ReedPixel.ttf";
    // Reed currently occupies about 11 KiB. Bound the raw read without pinning a specific font revision.
    private const ulong MaxSourceBytes = 1024 * 1024;

    internal static Font LoadReed()
    {
        Font fallback = ThemeDB.FallbackFont;

        // PCKs normally contain the imported resource rather than a loose TTF. Resolve remaps first.
        if (ResourceLoader.Exists(ReedPath, "FontFile") &&
            ResourceLoader.Load(ReedPath, "FontFile") is FontFile imported && HasReedGlyphs(imported))
            return Configure(imported, fallback);

        // A fresh source launch has the authored TTF but no importer data. Never search user:// or the OS.
        if (!FileAccess.FileExists(ReedPath)) return fallback;
        using var stream = FileAccess.Open(ReedPath, FileAccess.ModeFlags.Read);
        if (stream == null) return fallback;
        ulong length = stream.GetLength();
        if (length is < 12 or > MaxSourceBytes) return fallback;
        byte[] bytes = stream.GetBuffer((long)length);
        // Reject an incomplete read or a file that cannot be the bundled TrueType face.
        if ((ulong)bytes.Length != length || bytes[0] != 0 || bytes[1] != 1 || bytes[2] != 0 || bytes[3] != 0)
            return fallback;

        var raw = new FontFile { Data = bytes };
        if (HasReedGlyphs(raw)) return Configure(raw, fallback);
        raw.Dispose();
        return fallback;
    }

    // Test actual primary glyphs, not an engine fallback or merely a nonempty data buffer.
    private static bool HasReedGlyphs(FontFile face) =>
        face.GetGlyphIndex(16, 'A', 0) != 0 && face.GetGlyphIndex(16, 'z', 0) != 0;

    private static Font Configure(FontFile face, Font fallback)
    {
        face.Antialiasing = TextServer.FontAntialiasing.Gray;
        face.SubpixelPositioning = TextServer.SubpixelPositioning.Disabled;
        face.Fallbacks = [fallback];
        return face;
    }
}
