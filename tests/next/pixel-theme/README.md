# Pixel theme smoke test
After importing with the project's Godot 4.7.2 .NET and building Fronglet.csproj, run the actual hub with the test driver:
```
godot --path . --rendering-method gl_compatibility --resolution 960x640 --audio-driver Dummy --script res://tests/next/pixel-theme/native.gd -- --theme-proof-dir=<empty absolute output directory>
```
Repeat at 1440x900. Use disposable user profiles. The native driver opens the actual Settings, its nested personality editor and the New World form, cancels without saving, and checks categories, opt-outs, typeface/fallback, focus, density, style bindings, accessible field names and footer bounds. It explicitly reads the application window's physical rectangle rather than presenting a stretched 960x600 viewport as 960x640. Run the existing `--capture-p6 --p6-keyboard-review` for actual keyboard navigation, pause/save-exit and back/rollback. The root window must be unobscured. There is no model/network target in this test.
On X11, start `python3 tests/next/pixel-theme/capture_x11.py <same fresh directory>` on the same isolated DISPLAY alongside Godot. This captures only the player’s own drawable, because Godot supports screen_get_image_rect only on macOS and Windows. Omit --theme-proof-dir completely to check layout/interaction without capturing.

For a genuine resize of an **already open** Settings, launch a displayed 1440×900 window with `--script res://tests/next/pixel-theme/resize.gd` (no capture receiver). The driver cycles the same window 1440→960→1440 and verifies reading scale, draft value and keyboard focus rather than closing/reopening. The regular script now also visits the Models connection action without invoking it; a capture run produces six exact window PNGs.

Kitepost: the graphical arm also samples each actual Settings button’s state texture for text contrast, verifies the paired disabled ink/fill, and checks the focus corner thickness and transparent spans before capturing. This is native texture/control evidence; final screenshot review is separate. A headless display reporting a 0×0 window cannot establish either requested physical layout. Use a graphical run for the footer and live-resize acceptance.

The independent, renderless token/contrast test links the production sky palette and integer stencil:
`dotnet run --project tests/next/pixel-theme/shape/SkyRoles.csproj`
It checks all four focus corners, centre, three-cell thickness, cut corners, selection geometry, disabled bevel and relative-luminance contrast. It neither captures a frame nor benchmarks a GPU.
