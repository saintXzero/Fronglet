extends SceneTree
# Drive the production hub, not a second implementation of its font loader.
const FACE := "res://assets/gui/fonts/ReedPixel.ttf"
var failed: Array[String] = []
var count := 0

func check(ok: bool, label: String) -> void:
    count += 1
    if not ok: failed.append(label)

func arg(prefix: String) -> String:
    for s in OS.get_cmdline_user_args():
        if s.begins_with(prefix): return s.trim_prefix(prefix)
    return ""

func wait_frames(n: int) -> void:
    for _i in range(n): await process_frame

func _initialize() -> void:
    inspect.call_deferred()

func inspect() -> void:
    var profile := arg("--font-proof-profile=")
    var arm := arg("--font-proof-arm=")
    if not profile.begins_with("Fronglet-FontProof-") or OS.get_user_data_dir().replace("\\","/").get_file() != profile:
        push_error("Font proof requires a disposable, named user directory."); quit(2); return
    if arm not in ["cold", "warm", "warm-no-source", "missing", "corrupt", "oversize"]:
        push_error("Unknown proof arm."); quit(2); return
    if change_scene_to_file("res://Main.tscn") != OK:
        push_error("Could not start production entry point."); quit(2); return
    await wait_frames(8)
    var button: Button
    for b in root.find_children("*","Button",true,false):
        if b.text == "Settings" and b.is_visible_in_tree(): button = b; break
    if not button:
        push_error("Real hub has no visible Settings action."); quit(2); return
    var hub_font := button.get_theme_font("font")
    button.pressed.emit()
    await wait_frames(4)
    var modal: Window
    for w in root.find_children("*","Window",true,false):
        if w.visible and w.title.contains("Settings"): modal = w; break
    if not modal:
        push_error("Real Settings did not open."); quit(2); return
    var labels := modal.find_children("*","Label",true,false)
    if labels.is_empty():
        push_error("Real Settings has no label."); quit(2); return
    var face: Font = labels[0].get_theme_font("font")
    var warm := arm.begins_with("warm")
    var healthy := warm or arm == "cold"
    var loose := FileAccess.file_exists(FACE)
    var imported := ResourceLoader.exists(FACE, "FontFile")
    check(face == hub_font, "Hub and Settings reuse one cached font instance")
    check(imported == warm, "Imported resource available only in the two warm arms")
    check(loose == (arm not in ["missing","warm-no-source"]), "Loose source presence matches arm")
    check(button.texture_filter == CanvasItem.TEXTURE_FILTER_NEAREST, "Hub control retains nearest texture filtering")
    var line := TextLine.new()
    var added := line.add_string("é", face, 16)
    var shaped := TextServerManager.get_primary_interface().shaped_text_get_glyphs(line.get_rid())
    var real_glyph := shaped.size() == 1 and int(shaped[0].get("index", 0)) > 0
    check(added and real_glyph, "Accented text shapes to a real glyph")
    if healthy:
        check(face is FontFile and face != ThemeDB.fallback_font, "Primary face is not the engine fallback")
        check(face.get_font_name() == "Reed Pixel", "Native engine resolves Reed family")
        if face is FontFile:
            check(face.get_glyph_index(16, 65, 0) != 0 and face.get_glyph_index(16, 122, 0) != 0, "Primary A/z glyphs exist")
            if face.get_glyph_index(16, 0xe9, 0) == 0:
                check(real_glyph and shaped[0].get("font_rid") in ThemeDB.fallback_font.get_rids(), "A missing accented primary glyph shapes with the fallback face")
            check(face.antialiasing == TextServer.FONT_ANTIALIASING_GRAY, "Gray antialiasing preserved")
            check(face.subpixel_positioning == TextServer.SUBPIXEL_POSITIONING_DISABLED, "Disabled subpixel positioning preserved")
        check(face.fallbacks.size() == 1 and face.fallbacks[0] == ThemeDB.fallback_font and face.fallbacks[0].has_char(0xe9), "Accented-name fallback preserved")
        if warm:
            check(ResourceLoader.load(FACE, "FontFile") == face, "Primary is the engine-imported object, not the loose file")
        else:
            check(face.resource_path.is_empty(), "Cold primary is the in-memory font resource")
    else:
        check(face == ThemeDB.fallback_font and face.has_char(0xe9), "Missing/unusable source recovers to usable default")
    modal.close_requested.emit()
    await wait_frames(4)
    print("FRONGLET_FONT_PROOF " + JSON.stringify({"arm":arm, "assertions":count, "failures":failed,
        "family":face.get_font_name(), "loose_source":loose, "imported_available":imported,
        "display":DisplayServer.get_name()}))
    quit(0 if failed.is_empty() else 1)
