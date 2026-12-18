# Reed Pixel in a fresh source checkout

The UI has one fixed font location, `res://assets/gui/fonts/ReedPixel.ttf`. The external name of an actor, a save path, a setting or a user-supplied font does not select a face.

`GameUi.Font` owns the existing process-lifetime cache. Its private `LoadReed()` must delegate to `Fronglet.UI.PixelFontLoader.LoadReed()`. A look-up in `GameUi.DisplayFont` or later controls then reuses that same resource. There is no font directory scan, editor launch, import write, per-control read or second static cache.

1. Prefer the `FontFile` returned by Godot’s [ResourceLoader](https://docs.godotengine.org/en/stable/classes/class_resourceloader.html). In an export this allows engine remaps to work even when the loose TTF is absent. Do not globalize the resource path into a filesystem location.
2. On a cold **source** launch only the authored TTF may be present. Read that exact path with [FileAccess](https://docs.godotengine.org/en/stable/classes/class_fileaccess.html). Check length before allocating (12 bytes to 1 MiB), exact read and TrueType signature, then hand the bytes to [FontFile.Data](https://docs.godotengine.org/en/stable/classes/class_fontfile.html#class-fontfile-property-data). Godot, not an application font parser, decodes the face. Nothing pins the font to one file digest.
3. Accept either face only if its own A/z glyph indices are nonzero. Set grayscale antialiasing and disable subpixel positioning, matching the original UI. Attach a single `ThemeDB.FallbackFont` to shape characters Reed lacks. If neither source yields a usable face, return the engine default itself, with no cycle. Nearest filtering remains a control property.

## Reproduce

Test an **integrated, committed** HEAD including the wrapper above. Use the same Godot **4.7.2 .NET** and .NET **11** SDK used for the game. For example, from the checkout:

```text
python tools/pixel-font-proof/run.py --godot <absolute-path-to-Godot-.NET-executable> --out font-result.json
python tools/pixel-font-proof/run.py --godot <absolute-path-to-Godot-.NET-executable> --displayed --theme --out font-window-result.json
```

If necessary, add `--dotnet <path-to-dotnet>`. The second command opens disposable 1440×900 game windows and also runs the existing real Settings/New World route. Headless is suitable for the font tests, **not** for window geometry. The test does not capture the desktop, publish anything, create a playable release or contact a model.

The standard-library runner reads only committed current application/tool/probe sources, never the existing build cache or owner’s config. Both arms build the ordinary app with isolated synthetic mock settings, user data and Godot’s bundled local NuGet feed. The cold copy runs without an editor import. The independent warm directory imports *only Reed* in a tiny headless staging project at the same resource path before receiving the app sources. No imported cache is copied from another build or shipped. The probe opens the actual main scene and Settings, and uses the font consumed by both. It checks primary A/z, spacing/filter settings, instance reuse, and that an accented glyph missing from Reed shapes with the engine fallback. The warm arm also removes the raw TTF and verifies that the primary is precisely the imported object. Three cold controls (missing, invalid, oversized) require that the live UI recover to the usable default font.

A warm/remap test without a raw source is not an exported executable or a Windows run. Validate the real Windows package separately.
