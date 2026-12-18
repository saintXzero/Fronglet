# Pixel theme smoke test
After importing with the project's Godot 4.7.2 .NET and building Fronglet.csproj, run the actual hub with the test driver:
```
godot --path . --rendering-method gl_compatibility --resolution 960x640 --audio-driver Dummy --script res://tests/next/pixel-theme/native.gd -- --theme-proof-dir=<empty absolute output directory>
```
Repeat at 1440x900. Use disposable user profiles. The native driver opens the actual Settings, its nested personality editor and the New World form, cancels without saving, and checks categories, opt-outs, typeface/fallback, focus, density, style bindings, accessible field names and footer bounds. It explicitly reads the application window's physical rectangle rather than presenting a stretched 960x600 viewport as 960x640. Run the existing `--capture-p6 --p6-keyboard-review` for actual keyboard navigation, pause/save-exit and back/rollback. The root window must be unobscured. There is no model/network target in this test.
On X11, start `python3 tests/next/pixel-theme/capture_x11.py <same fresh directory>` on the same isolated DISPLAY alongside Godot. This captures only the player’s own drawable, because Godot supports screen_get_image_rect only on macOS and Windows. Omit --theme-proof-dir completely to check layout/interaction without capturing.
