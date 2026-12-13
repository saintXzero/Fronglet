extends SceneTree
# Standalone import and preview of the C# exports. No project assets or game startup.
const TILE := Vector2i(192, 144)
const ELEV := 29.61
const ROWS := ["small-deciduous", "fieldstone", "leafy"]
const LABELS := ["Deciduous tree", "Fieldstone", "Leafy bush"]
const GROUND := ["#acb39a", "#849471", "#acb39a"]
const HEIGHT := [0.475, 0.175, 0.207]
var folder: String
var issue := false
var pooled := {}
var props: Array[Node3D] = []
var stage: SubViewport
var camera: Camera3D
var meadow: StandardMaterial3D

func _init() -> void:
    call_deferred("run")

func check(ok: bool, message: String) -> void:
    if not ok:
        issue = true
        push_error(message)

func point(v: Array) -> Vector3:
    return Vector3(v[0], v[1], v[2])

func import_prop(row: Dictionary) -> Node3D:
    var name_in: String = row.file
    if name_in != name_in.get_file() or name_in != row.id + "-" + row.seed + ".glb" or not str(row.seed).is_valid_int():
        return null
    var path := folder.path_join(name_in)
    if FileAccess.get_sha256(path) != row.glbSha256:
        return null
    var doc := GLTFDocument.new()
    var state := GLTFState.new()
    if doc.append_from_file(path, state) != OK:
        return null
    var prop := doc.generate_scene(state) as Node3D
    if prop == null:
        return null
    check(prop.name == &"PropRoot" and prop.transform == Transform3D.IDENTITY, "root")
    var count := 0
    var vertices := 0
    var triangles := 0
    var bounds := AABB()
    for part in prop.get_children():
        var instance := part as MeshInstance3D
        if instance == null:
            check(false, "unexpected child")
            continue
        check(instance.transform == Transform3D.IDENTITY, "unapplied basis")
        var mesh := instance.mesh
        bounds = bounds.merge(mesh.get_aabb())
        for s in mesh.get_surface_count():
            var a := mesh.surface_get_arrays(s)
            var points: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
            var normals: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
            var indices: PackedInt32Array = a[Mesh.ARRAY_INDEX]
            vertices += points.size()
            triangles += indices.size() / 3
            check(normals.size() == points.size(), "vertex normals")
            for j in range(0, indices.size(), 3):
                var p := indices[j]
                var q := indices[j + 1]
                var r := indices[j + 2]
                var face := (points[r] - points[p]).cross(points[q] - points[p])
                check(face.dot(normals[p] + normals[q] + normals[r]) > 0, "Godot winding")
            var mat := mesh.surface_get_material(s) as StandardMaterial3D
            var expected: Dictionary = row.materials[count]
            check(mat.resource_name == expected.id and mat.albedo_color.to_html(false) == expected.color.substr(1).to_lower(), "albedo")
            check(mat.albedo_texture == null and mat.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED and not mat.emission_enabled, "opaque")
            check(is_equal_approx(mat.roughness, expected.roughnessPermille / 1000.0) and mat.metallic == 0, "matte")
            if not pooled.has(mat.resource_name):
                pooled[mat.resource_name] = mat
            mesh.surface_set_material(s, pooled[mat.resource_name])
            count += 1
    check(count == int(row.surfaces) and vertices == int(row.vertices) and triangles == int(row.triangles), "counts")
    check(bounds.position.distance_to(point(row.min)) < 0.00001 and bounds.end.distance_to(point(row.max)) < 0.00001, "bounds")
    print("IMPORTED ", name_in, "  ", vertices, " vertices  ", triangles, " triangles")
    return prop

func make_stage() -> void:
    stage = SubViewport.new()
    stage.own_world_3d = true
    stage.size = TILE
    stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    stage.msaa_3d = Viewport.MSAA_DISABLED
    stage.use_taa = false
    stage.use_debanding = false
    root.add_child(stage)
    var world := WorldEnvironment.new()
    var env := Environment.new()
    env.background_mode = Environment.BG_COLOR
    env.background_color = Color("#d0d6b7")
    env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    env.ambient_light_color = Color("#cfdef1")
    env.ambient_light_energy = 0.57
    world.environment = env
    stage.add_child(world)
    var sun := DirectionalLight3D.new()
    sun.light_color = Color("#fff1da")
    sun.light_energy = 1.55
    sun.shadow_enabled = true
    sun.directional_shadow_max_distance = 3.0
    sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
    sun.shadow_bias = 0.025
    sun.shadow_normal_bias = 0.38
    stage.add_child(sun)
    sun.look_at(Vector3(0.24, -1.0, -0.75))
    var ground := MeshInstance3D.new()
    var box := BoxMesh.new()
    box.size = Vector3(30, 0.02, 30)
    meadow = StandardMaterial3D.new()
    meadow.roughness = 1.0
    box.material = meadow
    ground.mesh = box
    ground.position.y = -0.01
    stage.add_child(ground)
    camera = Camera3D.new()
    camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    camera.near = 0.01
    camera.far = 8.0
    stage.add_child(camera)
    camera.current = true

func frame(size: float, lift: float, shift: float) -> void:
    var angle := deg_to_rad(ELEV)
    var target := Vector3.UP * lift + Vector3(1, 0, -1).normalized() * shift
    camera.size = size
    camera.position = target + (Vector3(1, 0, 1).normalized() * cos(angle) + Vector3.UP * sin(angle)) * 1.9
    camera.look_at(target, Vector3.UP)

func pixels(view: SubViewport) -> Image:
    for i in 4:
        await RenderingServer.frame_post_draw
    var image := view.get_texture().get_image()
    check(image != null and image.get_size() == view.size, "readback")
    return image

func text_at(sheet: SubViewport, value: String, x: int, y: int, size: int, color: String) -> void:
    var label := Label.new()
    label.text = value
    label.add_theme_font_size_override("font_size", size)
    label.add_theme_color_override("font_color", Color(color))
    label.position = Vector2(x, y)
    sheet.add_child(label)

func place(sheet: SubViewport, image: Image, x: int, y: int, zoom: int) -> void:
    var tile := TextureRect.new()
    tile.texture = ImageTexture.create_from_image(image)
    tile.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
    tile.position = Vector2(x, y)
    tile.size = Vector2(image.get_size() * zoom)
    sheet.add_child(tile)

func render(rows: Array, cols: int) -> void:
    make_stage()
    var sheet := SubViewport.new()
    sheet.size = Vector2i(maxi(796, cols * 396 + 44), 1158)
    sheet.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    root.add_child(sheet)
    var bg := ColorRect.new()
    bg.color = Color("#f6f5eb")
    bg.size = Vector2(sheet.size)
    sheet.add_child(bg)
    text_at(sheet, "Woodland props", 28, 12, 31, "#183d32")
    text_at(sheet, "FRONGLET     /     GODOT  3D     /     ISOLATED  GALLERY", sheet.size.x - 414, 26, 13, "#3a6351")
    for col in cols:
        text_at(sheet, "SEED   " + rows[col].seed, 28 + col * 396, 65, 16, "#4c6c47")
    for i in rows.size():
        var r := i / cols
        var c := i % cols
        if c == 0:
            text_at(sheet, LABELS[r] + "    /    " + str(int(rows[i].triangles)) + " triangles", 28, 96 + 340*r, 17, "#244638")
        stage.add_child(props[i])
        meadow.albedo_color = Color(GROUND[r])
        frame(HEIGHT[r], [0.189, 0.033, 0.053][r], [0.082, 0.014, 0.017][r])
        var shot := await pixels(stage)
        place(sheet, shot, 28 + 396*c, 126 + 340*r, 2)
        stage.remove_child(props[i])
    text_at(sheet, "Orthographic views at different magnifications    /    45° azimuth    ·    29.61° elevation    /    2× nearest", 28, 1114, 14, "#3a6351")
    var final := await pixels(sheet)
    check(final.save_png(folder.path_join("gallery.png")) == OK, "gallery PNG")
    stage.size = Vector2i(480, 108)
    meadow.albedo_color = Color("#718c59")
    # Isolated scale test at 49.5 internal pixels per diagonal house footprint.
    var density := 49.5 / (0.6 * sqrt(2.0))
    frame(108.0 / density, 0.13, 0)
    for i in rows.size():
        var family := i / cols
        var off := (i % cols - (cols - 1) * 0.5) * 110.0
        props[i].position = Vector3(1, 0, -1).normalized() * (off + (family - 1) * 27.0) / density
        stage.add_child(props[i])
    var scaled := await pixels(stage)
    check(scaled.save_png(folder.path_join("scale-raw.png")) == OK, "scale PNG")
    scaled.resize(1440, 324, Image.INTERPOLATE_NEAREST)
    check(scaled.save_png(folder.path_join("scale-3x.png")) == OK, "nearest PNG")
    for node in props:
        stage.remove_child(node)

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 1:
        quit(2)
        return
    folder = args[0]
    var manifest: Variant = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("catalog.json")))
    if not manifest is Dictionary or manifest.get("schemaVersion") != 1:
        quit(2)
        return
    var cols := int(manifest.columns)
    var rows: Array = manifest.rows
    if cols < 1 or cols > 4 or rows.size() != cols * 3:
        quit(2)
        return
    for i in rows.size():
        var row: Dictionary = rows[i]
        check(row.id == ROWS[i / cols] and row.seed == rows[i % cols].seed, "catalog order")
        var instance := import_prop(row)
        check(instance != null, "GLB pin or import failed")
        if instance != null:
            props.append(instance)
    check(pooled.size() == 7, "palette pool")
    var draw := DisplayServer.get_name() != "headless"
    if not issue and draw:
        await render(rows, cols)
    for node in props:
        node.free()
    var receipt := {"engine": Engine.get_version_info().string, "renderer": RenderingServer.get_current_rendering_method(),
        "imported": props.size(), "sharedMaterials": pooled.size(), "rendered": draw and not issue, "passed": not issue}
    var file := FileAccess.open(folder.path_join("native.json"), FileAccess.WRITE)
    file.store_string(JSON.stringify(receipt, "  ") + "\n")
    file.close()
    print("PROP_GALLERY ", JSON.stringify(receipt))
    quit(1 if issue else 0)
