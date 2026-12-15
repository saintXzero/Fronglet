extends "res://catalogue.gd"
# Keep the original importer, camera, lights, ground, nearest readback and guide helpers.
# Only these three instances enter the shared scene. The sheet is separate 2D evidence.
const IDS := ["item.apple","item.mushroom","item.mushroom-g2"]
const TITLES := ["Apple","Original mushroom","Revised mushroom"]
const X := [96,240,384]
const ROW := 96
const INK := "#193b32"
const PAPER := "#faf4df"
const GOLD := "#e6b96f"

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 2:
        quit(2)
        return
    folder = args[0]
    out = args[1]
    DirAccess.make_dir_recursive_absolute(out)
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("pair.json")))
    if not data is Dictionary or data.get("schemaVersion") != 2 or data.rows.size() != 3:
        quit(2)
        return
    for i in IDS.size():
        var row: Dictionary = data.rows[i]
        check(row.name == IDS[i] and row.binding.id == ("item.apple" if i == 0 else "item.mushroom"),"pair identity")
        check(row.selection.generatorVersion == (2 if i == 2 else 1),"generator revision")
        import_kit(row)
    check(props.size() == 3 and meshes.size() == 3 and paints.size() == 4,"distinct cream material keys")
    var gpu := DisplayServer.get_name() != "headless"
    if problems.is_empty() and gpu:
        setup()
        for scale in [2,3]:
            for dark in [false,true]: await view_pair(scale,dark)
        check(captures.size() == 4,"four comparisons")
    var receipt := {"engine":Engine.get_version_info()["string"],"gpuRun":gpu,
        "driver":RenderingServer.get_current_rendering_driver_name(),"adapter":RenderingServer.get_video_adapter_name(),
        "renderer":RenderingServer.get_current_rendering_method(),"imported":imported,
        "meshPool":meshes.size(),"materialPool":paints.size(),"captures":captures,"failures":problems,
        "scope":"Isolated native readbacks. Top row is gameplay scale. Insets use the same raw pixels."}
    var log_file := FileAccess.open(out.path_join("native.json"),FileAccess.WRITE)
    log_file.store_string(JSON.stringify(receipt,"  ",true,true))
    log_file.close()
    print("PAIR ",props.size(),"   MESHES ",meshes.size(),"   PAINTS ",paints.size(),"   CAPTURES ",captures.size(),"   ISSUES ",problems.size())
    for prop in props.values(): prop.free()
    if stage: stage.free()
    if sheet: sheet.free()
    quit(0 if problems.is_empty() else 1)

func view_pair(scale: int, dark: bool) -> void:
    var ground := "#557358" if dark else "#b1bf92"
    var field := "dark" if dark else "light"
    var file := "pair-%d-%s" % [480*scale,field]
    begin(DIAGONAL,ground,320 if scale == 2 else 300)
    # Wait for the resized projection before checking the world-to-pixel transform.
    await RenderingServer.frame_post_draw
    for i in IDS.size():
        var node := place(IDS[i],X[i],ROW)
        var source := camera.unproject_position(ground_at(24 if i == 0 else 96,248))
        var projected := camera.unproject_position(node.global_position)
        var delta := projected-source
        var expected := Vector2(X[i],ROW+(stage.size.y-300)*0.5)
        check(projected.distance_to(expected) < .001 and delta.distance_to(delta.round()) < .001,"subpixel phase")
        check(node.position.y == 0 and node.basis == Basis.IDENTITY,"ground registration")
        var rec: Dictionary = placements.back()
        rec["originalPixel"] = [source.x,source.y]
        rec["projectedPixel"] = [projected.x,projected.y]
        rec["wholePixelShift"] = [roundi(delta.x),roundi(delta.y)]
    var img := await capture(file,scale)
    var shot: Dictionary = captures.back()
    shot["ground"] = ground
    shot["guide"] = file+"-guide.png"
    shot["insetOutputMagnification"] = 8
    for p in placements:
        var anchor := Vector2i(roundi(p.projectedPixel[0]),roundi(p.projectedPixel[1]))
        var values := []
        for dy in range(-5,1):
            var line := []
            for dx in range(-2,2): line.append(img.get_pixel(anchor.x+dx,anchor.y+dy).to_html(false))
            values.append(line)
        p["rgbWindowXminus2Yminus5"] = values
    await pair_guide(img,scale,field,file)

func tile(img: Image, top_left: Vector2i, factor: int) -> void:
    var pic := TextureRect.new()
    pic.texture = ImageTexture.create_from_image(img)
    pic.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
    pic.position = Vector2(top_left)
    pic.size = Vector2(img.get_size()*factor)
    sheet.add_child(pic)

func pair_guide(img: Image, scale: int, field: String, file: String) -> void:
    for child in sheet.get_children(): child.free()
    sheet.size = img.get_size()*scale
    var w := sheet.size.x
    var h := sheet.size.y
    var mid := int((img.get_height()-300)/2)
    var row := ROW+mid
    tile(img,Vector2i.ZERO,scale)
    bar(Vector2.ZERO,Vector2(w,33*scale),INK)
    bar(Vector2(12,11)*scale,Vector2(2,11)*scale,GOLD)
    label_at("Mushroom readability",Vector2(20,16)*scale,11*scale,PAPER)
    label_at("FRONGLET     /     ASSE     /     %s GROUND" % field.to_upper(),Vector2(467,16)*scale,5*scale,"#d4e4cb",2)
    var type_color := "#0f241d" if field == "dark" else INK
    label_at("GAMEPLAY SCALE     /     %d × %d     /     ZOOM 1.45" % [w,h],Vector2(240,51+mid)*scale,6*scale,type_color,1)
    for i in IDS.size():
        label_at(TITLES[i],Vector2(X[i],row+22)*scale,7*scale,type_color,1)
    var y := (143+mid)*scale
    bar(Vector2(0,y),Vector2(w,h-y),PAPER)
    label_at("SAME PIXELS     /     8× DETAIL",Vector2(240,160+mid)*scale,6*scale,INK,1)
    for i in IDS.size():
        var at := Vector2i(X[i]-64,177+mid)
        var patch := img.get_region(Rect2i(X[i]-8,row-7,16,12))
        tile(patch,at*scale,8*scale)
    bar(Vector2(0,h-17*scale),Vector2(w,17*scale),INK)
    label_at("GODOT 4.7.2     /     ISOLATED 3D",Vector2(12*scale,h-8.5*scale),5*scale,PAPER)
    label_at("%d× NEAREST     /     FIXED CAMERA AND LIGHT" % scale,Vector2(w-12*scale,h-8.5*scale),5*scale,PAPER,2)
    sheet.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    var final := await wait_pixels(sheet,3)
    sheet.render_target_update_mode = SubViewport.UPDATE_DISABLED
    check(final.save_png(out.path_join(file+"-guide.png")) == OK,"save pair guide")
    # Confirm the guide preserves the three gameplay-size patches and their enlargements.
    var display := Image.load_from_file(out.path_join(file+"-guide.png"))
    var mismatch := 0
    for x in X:
        var patch := img.get_region(Rect2i(x-8,row-7,16,12))
        for factor in [1,8]:
            var start := Vector2i(x-8,row-7) if factor == 1 else Vector2i(x-64,177+mid)
            var shown_patch := display.get_region(Rect2i(start*scale,patch.get_size()*scale*factor))
            for v in shown_patch.get_height():
                for u in shown_patch.get_width():
                    if shown_patch.get_pixel(u,v) != patch.get_pixel(u/(scale*factor),v/(scale*factor)):
                        mismatch += 1
    captures.back()["guidePixelMismatches"] = mismatch
    check(mismatch == 0,"exact guide pixels")
