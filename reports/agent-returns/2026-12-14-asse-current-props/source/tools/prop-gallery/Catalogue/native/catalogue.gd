extends SceneTree
# Standalone import proof. One shared 3D viewport and one reusable 2D sheet.
# All transforms below belong to review fixtures. No game project is loaded.

const H := 1.045083728703112
const SUN := Vector3(1,-0.42,0.12)
const DIAGONAL := 102.0 * 1.45 / 3.0
const SIDE := Vector3(1,0,-1)
const ALONG := Vector3(1,0,1)
const EYE := Vector3(H/2,0.42,H/2)
const ROOM := ["building.house", "building.town_hall", "building.workshop", "building.restaurant"]
const OCCUPIED := ["building.house-assigned", "building.town_hall-mixed", "building.workshop", "building.restaurant-stock"]
const ROOM_NAMES := ["House", "Town hall", "Workshop", "Restaurant"]
const LAYERS := ["building.foundation", "building.wall-opening", "construction.site-posts", "construction.site-frame", "construction.site-planks"]
const LAYER_NAMES := ["Foundation", "Aperture", "Posts", "Frame", "Planks"]
const SHORT := ["Bed", "Chest", "Bed", "Crate", "Table", "Bench", "Anvil", "Crate", "Stove", "Table", "Crate"]
const OWNERS := ["House","House","Hall","Hall","Hall","Workshop","Workshop","Workshop","Restaurant","Restaurant","Restaurant"]
const FOOD := ["Apple","Berries","Mushroom","Bread","Raw fish","Cooked fish","Stew","Timber","Stone","Axe","Knife","Weapon","Fishing rod"]
var folder: String
var out: String
var problems := []
var stage: SubViewport
var sheet: SubViewport
var world: Node3D
var camera: Camera3D
var sun: DirectionalLight3D
var props := {}
var rows := {}
var meshes := {}
var paints := {}
var fixtures := {}
var furniture := []
var items := []
var captures := []
var imported := []
var seat_checks := []
var placements := []
var shown := {}
var marks := []
var magnification := DIAGONAL
var metrics := {}
var deltas := {}
var probes := []

func _init() -> void:
    call_deferred("run")

func check(ok: bool, message: String) -> void:
    if not ok and problems.size() < 30:
        push_error(message)
        problems.append(message)

func point(v: Array) -> Vector3:
    return Vector3(v[0],v[1],v[2])

func import_kit(row: Dictionary) -> void:
    var start := Time.get_ticks_usec()
    var file := str(row.file)
    if file != file.get_file() or file != str(row.name) + ".glb":
        check(false,"invalid file")
        return
    var path := folder.path_join(file)
    if FileAccess.get_sha256(path) != row.glbSha256:
        check(false,file + " digest")
        return
    var doc := GLTFDocument.new()
    var state := GLTFState.new()
    var t := Time.get_ticks_usec()
    if doc.append_from_file(path,state) != OK:
        check(false,file + " load")
        return
    var prop := doc.generate_scene(state) as Node3D
    var elapsed := Time.get_ticks_usec() - t
    if prop == null or prop.get_child_count() != row.parts.size():
        check(false,file + " node count")
        if prop: prop.free()
        return
    check(prop.name == &"PropRoot" and prop.transform == Transform3D.IDENTITY,file + " root")
    var bounds: AABB
    var vertices := 0
    var triangles := 0
    var surfaces := 0
    for i in prop.get_child_count():
        var node := prop.get_child(i) as MeshInstance3D
        var info: Dictionary = row.parts[i]
        check(node != null and node.name == StringName(info.name),file + " node " + str(i))
        if not node: continue
        check(node.basis == Basis.IDENTITY and node.position.distance_to(point(info.offset)) < 0.000002,file + " transform")
        var mesh := node.mesh
        var box3 := node.transform * mesh.get_aabb()
        bounds = box3 if i == 0 else bounds.merge(box3)
        check(mesh.get_surface_count() == info.materials.size(),file + " materials")
        for s in mesh.get_surface_count():
            var a := mesh.surface_get_arrays(s)
            var v: PackedVector3Array = a[Mesh.ARRAY_VERTEX]
            var n: PackedVector3Array = a[Mesh.ARRAY_NORMAL]
            var idx: PackedInt32Array = a[Mesh.ARRAY_INDEX]
            vertices += v.size()
            triangles += idx.size() / 3
            surfaces += 1
            check(n.size() == v.size(),file + " normals")
            for j in range(0,idx.size(),3):
                var p := idx[j]
                var q := idx[j+1]
                var r := idx[j+2]
                var face := (v[r]-v[p]).cross(v[q]-v[p])
                check(face.dot(n[p]+n[q]+n[r]) > 0,file + " winding")
            var mat := mesh.surface_get_material(s) as StandardMaterial3D
            var expected: Dictionary = info.materials[s]
            check(mat.albedo_color.to_html(false) == expected.color.substr(1).to_lower(),file + " albedo")
            check(mat.albedo_texture == null and mat.transparency == BaseMaterial3D.TRANSPARENCY_DISABLED and not mat.emission_enabled,file + " opaque")
            check(is_equal_approx(mat.roughness,expected.roughnessPermille/1000.0) and mat.metallic == 0,file + " matte")
            var key: String = info.paint[s]
            if not paints.has(key): paints[key] = mat
            mesh.surface_set_material(s,paints[key])
        if not meshes.has(info.render): meshes[info.render] = mesh
        node.mesh = meshes[info.render]
    check(vertices == int(row.cost.vertices) and triangles == int(row.cost.triangles) and surfaces == int(row.cost.surfaces),file + " topology")
    check(bounds.position.distance_to(point(row.bounds.min)) < 0.00001 and bounds.end.distance_to(point(row.bounds.max)) < 0.00001,file + " AABB")
    props[row.name] = prop
    rows[row.name] = row
    if row.name == row.binding.id:
        if row.binding.family == "item": items.append(row.name)
        if row.binding.family == "furniture": furniture.append(row.name)
    imported.append({"name":row.name,"vertices":vertices,"triangles":triangles,"surfaces":surfaces,
        "glbParseAndGenerateUs":elapsed,"withHashAndChecksUs":Time.get_ticks_usec()-start})

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size() != 2:
        quit(2)
        return
    folder = args[0]
    out = args[1]
    DirAccess.make_dir_recursive_absolute(out)
    var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("catalogue.json")))
    if not data is Dictionary or data.get("schemaVersion") != 2:
        quit(2)
        return
    for row in data.rows: import_kit(row)
    check(props.size() == 50 and items.size() == 13 and furniture.size() == 11,"complete inventory")
    check(meshes.size() == int(data.renders) and paints.size() == int(data.paints),"resource pooling")
    var gpu := DisplayServer.get_name() != "headless"
    if problems.is_empty() and gpu:
        await render_all()
    var receipt := {"engine":Engine.get_version_info()["string"],"gpuRun":gpu,"driver":RenderingServer.get_current_rendering_driver_name(),
        "adapter":RenderingServer.get_video_adapter_name(),"renderer":RenderingServer.get_current_rendering_method(),
        "imported":imported,"meshPool":meshes.size(),"materialPool":paints.size(),"proxies":seat_checks,
        "captures":captures,"timing":metrics,"differences":deltas,"probes":probes,"failures":problems,
        "scope":"Native isolated visual fixtures. Positive Y up. Physical approach, motion, game, inference and owner data excluded."}
    var log_file := FileAccess.open(out.path_join("native.json"),FileAccess.WRITE)
    log_file.store_string(JSON.stringify(receipt,"  ",true,true))
    log_file.close()
    print("IMPORTED ",props.size(),"   MESHES ",meshes.size(),"   PAINTS ",paints.size(),"   CAPTURES ",captures.size(),"   ISSUES ",problems.size())
    for prop in props.values(): prop.free()
    if stage: stage.free()
    if sheet: sheet.free()
    quit(0 if problems.is_empty() else 1)

func setup() -> void:
    check(RenderingServer.get_current_rendering_method() == "forward_plus","Forward+ required")
    stage = SubViewport.new()
    stage.own_world_3d = true
    stage.size = Vector2i(480,300)
    stage.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    stage.msaa_3d = Viewport.MSAA_DISABLED
    stage.use_taa = false
    stage.use_debanding = false
    root.add_child(stage)
    sheet = SubViewport.new()
    sheet.disable_3d = true
    sheet.render_target_update_mode = SubViewport.UPDATE_DISABLED
    root.add_child(sheet)
    var env := Environment.new()
    env.background_mode = Environment.BG_COLOR
    env.background_color = Color("#adc8ae")
    env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    env.ambient_light_color = Color("#a8b8c5")
    env.ambient_light_energy = 0.32
    env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
    env.ssao_enabled = false
    env.volumetric_fog_enabled = true
    env.volumetric_fog_density = 0.0
    env.volumetric_fog_length = 2.4
    env.volumetric_fog_temporal_reprojection_enabled = false
    env.volumetric_fog_ambient_inject = 0.0
    env.volumetric_fog_sky_affect = 0
    var ambience := WorldEnvironment.new()
    ambience.environment = env
    stage.add_child(ambience)
    sun = DirectionalLight3D.new()
    stage.add_child(sun)
    sun.look_at(SUN,Vector3.UP)
    sun.light_color = Color("#ffe4b2")
    sun.light_energy = 2.1
    sun.light_volumetric_fog_energy = 2
    sun.shadow_enabled = true
    sun.shadow_bias = 0.02
    sun.shadow_normal_bias = 2.0
    sun.shadow_reverse_cull_face = false
    sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
    sun.light_angular_distance = 0.0
    RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_HARD)
    camera = Camera3D.new()
    stage.add_child(camera)
    camera.projection = Camera3D.PROJECTION_ORTHOGONAL
    camera.near = 0.01
    camera.far = 30
    camera.current = true
    world = Node3D.new()
    stage.add_child(world)
    RenderingServer.viewport_set_measure_render_time(stage.get_viewport_rid(),true)

func box(parent: Node3D, at: Vector3, size: Vector3, color: String) -> MeshInstance3D:
    if not fixtures.has(color):
        var mat := StandardMaterial3D.new()
        mat.albedo_color = Color(color)
        mat.roughness = 0.9
        fixtures[color] = mat
    var cube := BoxMesh.new()
    cube.size = size
    cube.material = fixtures[color]
    var obj := MeshInstance3D.new()
    obj.mesh = cube
    obj.position = at
    parent.add_child(obj)
    return obj

func begin(diag: float, ground: String, height := 300) -> void:
    for child in world.get_children(): child.free()
    marks = []
    placements = []
    magnification = diag
    stage.size = Vector2i(480,height)
    var distance := maxf(1.9,10.5 * DIAGONAL/diag)
    camera.size = height*0.6*sqrt(2.0)/diag
    camera.position = EYE.normalized() * distance
    camera.look_at(Vector3.ZERO,Vector3.UP)
    sun.directional_shadow_max_distance = maxf(2.45,distance*1.72)
    box(world,Vector3(0,-0.05,0),Vector3(32,0.10,32),ground)

func ground_at(x: float, y: float) -> Vector3:
    var px := 0.6 * sqrt(2.0) / magnification
    return SIDE.normalized() * (x-240) * px + ALONG.normalized() * (y-150) * px / EYE.normalized().y

func place(id: String, x: float, y: float, lift := 0.0) -> Node3D:
    var prop: Node3D = props[id].duplicate()
    var binding: Dictionary = rows[id].binding
    var center := Vector3.ZERO
    if binding.origin == "floor-corner":
        center = Vector3(binding.width,0,binding.depth)*0.005
    if binding.family == "room" or id == "building.foundation": lift = 0.045
    prop.position = ground_at(x,y) + Vector3.UP*lift - center
    world.add_child(prop)
    placements.append({"name":id,"root":[prop.position.x,prop.position.y,prop.position.z],"grid":[x,y]})
    shown[id] = true
    return prop

func mist(room: Node3D) -> FogVolume:
    var fog := FogVolume.new()
    fog.shape = RenderingServer.FOG_VOLUME_SHAPE_ELLIPSOID
    fog.size = Vector3(0.15,0.09,0.33)
    fog.position = Vector3(0.16,0.065,0.40)
    var medium := FogMaterial.new()
    medium.albedo = Color("#f0e2bf")
    medium.density = 0.35
    fog.material = medium
    room.add_child(fog)
    fog.look_at(fog.global_position + SUN,Vector3.UP)
    return fog

func ray(mesh_node: MeshInstance3D, start: Vector3, direction: Vector3, length: float) -> bool:
    # Work in the parent frame of the imported mesh. No gameplay physics shapes.
    var vertices := mesh_node.mesh.get_faces()
    var t := mesh_node.transform
    for i in range(0,vertices.size(),3):
        var q: Variant = Geometry3D.ray_intersects_triangle(start,direction,t*vertices[i],t*vertices[i+1],t*vertices[i+2])
        if q != null and start.distance_to(q) <= length: return true
    return false

func contact(node: MeshInstance3D, position: Vector3) -> bool:
    return ray(node,position + Vector3.UP*0.00005,Vector3.DOWN,0.0001)

func proxy(room: Node3D, id: String, at: Vector3, pose: String, slot := -1) -> void:
    # Plain calibration blocks. A lying proxy rests on a bed. Both standing poses
    # keep their feet on the floor, including the work sample next to the bench.
    var sleeper := pose == "sleep"
    var puppet := Node3D.new()
    room.add_child(puppet)
    puppet.position = at
    if sleeper:
        # The socket is the bed center. The mannequin's local origin is at its feet.
        # Align the head to the pillow of the shorter hall bed or the long house bed.
        var head_x := .057 if "town_hall" in id else .062
        var half_length := .125 if "town_hall" in id else .15
        puppet.position += Vector3(head_x+.165-half_length,.041,0)
        puppet.basis = Basis(Vector3.FORWARD,Vector3.LEFT,Vector3.UP)
    elif pose == "work":
        puppet.rotation.y = PI
    var shade := "#336b6a" if pose != "work" else "#bd6244"
    for side in [-1,1]:
        box(puppet,Vector3(0.024*side,0.014,0.005),Vector3(0.032,0.028,0.043),"#4c4434")
    box(puppet,Vector3(0,0.074,0),Vector3(0.086,0.098,0.063),shade)
    box(puppet,Vector3(0,0.165,0),Vector3(0.096,0.084,0.082),"#e6cc93")
    for side in [-1,1]:
        box(puppet,Vector3(0.053*side,0.087,0.017),Vector3(0.019,0.064,0.031),shade)
    var valid := true
    var occupied := AABB()
    for i in puppet.get_child_count():
        var c := puppet.get_child(i) as MeshInstance3D
        var bounds := (puppet.transform*c.transform)*c.mesh.get_aabb()
        occupied = bounds if i == 0 else occupied.merge(bounds)
    if sleeper:
        var bed := room.get_node("slot-%d-bed" % slot) as MeshInstance3D
        var b := bed.transform*bed.mesh.get_aabb()
        valid = absf(b.end.y-occupied.position.y) < 0.000002 and occupied.position.x >= b.position.x and occupied.end.x <= b.end.x and occupied.position.z >= b.position.z and occupied.end.z <= b.end.z
        var head_contact := puppet.transform*Vector3(0,.165,-.041)
        valid = valid and contact(bed,at) and contact(bed,head_contact)
    else:
        valid = absf(occupied.position.y) < 0.000002
        for side in [-1,1]:
            var sole := puppet.transform*Vector3(.024*side,0,.005)
            valid = valid and contact(room.get_node("floor"),sole)
        for p in rows[id].parts:
            if p.index == null: continue
            var piece := room.get_node(p.name) as MeshInstance3D
            if (piece.transform*piece.mesh.get_aabb()).intersects(occupied): valid = false
    check(valid,id + " " + pose + " contact")
    seat_checks.append({"room":id,"mode":pose,"slot":slot,"anchor":str(at),"occupied":str(occupied),"pass":valid})

func socket(id: String, key: String) -> Vector3:
    for s in rows[id].sockets:
        if s.name == key: return point(s.position)
    check(false,"missing " + key)
    return Vector3.ZERO

func wait_pixels(view: SubViewport, frames := 5) -> Image:
    for i in frames: await RenderingServer.frame_post_draw
    var img := view.get_texture().get_image()
    check(img != null and img.get_size() == view.size,"native readback")
    return img

func mark(x: float, y: float, text: String, note := "") -> void:
    marks.append([x,y,text,note])

func bar(at: Vector2, size: Vector2, color: String) -> void:
    var rect := ColorRect.new()
    rect.position = at
    rect.size = size
    rect.color = Color(color)
    sheet.add_child(rect)

func label_at(text: String, at: Vector2, size: int, color: String, align := 0) -> void:
    var caption := Label.new()
    caption.text = text
    caption.add_theme_color_override("font_color",Color(color))
    caption.add_theme_font_size_override("font_size",size)
    sheet.add_child(caption)
    var dim := caption.get_minimum_size()
    caption.position = (at - Vector2(dim.x * align / 2.0,dim.y*0.5)).round()

func plate(img: Image, scale: int, title: String, caption: String, file: String) -> void:
    for child in sheet.get_children(): child.free()
    sheet.size = img.get_size()*scale
    var w := float(sheet.size.x)
    var h := float(sheet.size.y)
    var pic := TextureRect.new()
    pic.texture = ImageTexture.create_from_image(img)
    pic.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
    pic.size = Vector2(sheet.size)
    sheet.add_child(pic)
    var pine := "#193b32"
    var mint := "#cfddbb"
    var paper := "#ffefd1"
    bar(Vector2.ZERO,Vector2(w,25*scale),pine)
    bar(Vector2(10,9)*scale,Vector2(2,7)*scale,"#deb66e")
    label_at(title,Vector2(18,12.5)*scale,10*scale,paper)
    label_at("FRONGLET     /     ASSE     +     GODOT  3D",Vector2(469,12.5)*scale,5*scale,mint,2)
    bar(Vector2(0,h-15*scale),Vector2(w,15*scale),pine)
    label_at(caption,Vector2(11*scale,h-7.5*scale),5*scale,paper)
    label_at("ISOLATED   /   P0",Vector2(w-11*scale,h-7.5*scale),5*scale,mint,2)
    for m in marks:
        var loc := Vector2(m[0]*scale,m[1]*scale+(h-300*scale)*0.5)
        label_at(m[2],loc,6*scale,"#18332a",1)
        if m[3] != "": label_at(m[3],loc+Vector2(0,7.5*scale),5*scale,"#345143",1)
    sheet.render_target_update_mode = SubViewport.UPDATE_ALWAYS
    var final := await wait_pixels(sheet,3)
    sheet.render_target_update_mode = SubViewport.UPDATE_DISABLED
    check(final.save_png(out.path_join(file+"-guide.png")) == OK,"save plate")

func capture(file: String, scale: int, title := "", caption := "") -> Image:
    var img := await wait_pixels(stage,7)
    var size := img.get_size()
    var span := absf(camera.unproject_position(Vector3(.6,0,0)).x-camera.unproject_position(Vector3(0,0,.6)).x)*scale
    check(absf(span-magnification*scale) < 0.1,"calibration " + file)
    var native_scale := absf(magnification-DIAGONAL) < 0.001
    if native_scale: check(absf(span-147.9*size.x*scale/1440.0) < .1,"zoom 1.45")
    check(img.save_png(out.path_join(file+"-raw.png")) == OK,"save native pixels")
    var expanded := img.duplicate() as Image
    expanded.resize(size.x*scale,size.y*scale,Image.INTERPOLATE_NEAREST)
    check(expanded.save_png(out.path_join(file+".png")) == OK,"save nearest")
    var mismatch := 0
    if native_scale:
        var saved := Image.load_from_file(out.path_join(file+".png"))
        var raw := Image.load_from_file(out.path_join(file+"-raw.png"))
        for y in size.y:
            for x in size.x:
                var sample := raw.get_pixel(x,y)
                for yy in scale:
                    for xx in scale:
                        if saved.get_pixel(x*scale+xx,y*scale+yy) != sample: mismatch += 1
        check(mismatch == 0,"nearest expansion " + file)
    captures.append({"file":file,"output":[size.x*scale,size.y*scale],"raw":[size.x,size.y],
        "readbackPixelMismatches":mismatch if native_scale else null,
        "nearest":scale,"zoom":1.45 if native_scale else null,"houseFootprintPx":span,
        "orthoSize":camera.size,"camera":str(camera.transform),"sun":str(-sun.global_basis.z),
        "shadowDistance":sun.directional_shadow_max_distance,"shadows":sun.shadow_enabled,
        "placements":placements,"guide":title,"caption":caption})
    if title != "": await plate(img,scale,title,caption,file)
    return img

func compare(a: Image, b: Image, key: String) -> void:
    var n := 0
    var delta := 0.0
    var lit := 0
    for y in a.get_height():
        for x in a.get_width():
            var diff := a.get_pixel(x,y).get_luminance()-b.get_pixel(x,y).get_luminance()
            if absf(diff) > 0.01:
                n += 1
                delta += diff
                if diff > 0.01: lit += 1
    deltas[key] = {"threshold":0.01,"changed":n,"brighterInFirst":lit,"sumLumaDelta":delta}
    check(n > 0,key + " has a visible change")

func measure() -> void:
    var rid := stage.get_viewport_rid()
    var cpu := []
    var gpu := []
    var wall := []
    for i in 12: await RenderingServer.frame_post_draw
    var start := Time.get_ticks_usec()
    for i in 60:
        await RenderingServer.frame_post_draw
        var now := Time.get_ticks_usec()
        wall.append((now-start)/1000.0)
        start = now
        cpu.append(RenderingServer.viewport_get_measured_render_time_cpu(rid))
        gpu.append(RenderingServer.viewport_get_measured_render_time_gpu(rid))
    metrics = {"case":"1440 scale, 480x300 shared 3D viewport only, no readback during sample","warm":12,
        "cpuMs":cpu,"gpuMs":gpu,"frameIntervalMs":wall,
        "visibleDraws":stage.get_render_info(Viewport.RENDER_INFO_TYPE_VISIBLE,Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME),
        "visiblePrimitives":stage.get_render_info(Viewport.RENDER_INFO_TYPE_VISIBLE,Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME),
        "shadowDraws":stage.get_render_info(Viewport.RENDER_INFO_TYPE_SHADOW,Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME),
        "engineVideoBytes":RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_VIDEO_MEM_USED),
        "engineTextureBytes":RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TEXTURE_MEM_USED),
        "engineBufferBytes":RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_BUFFER_MEM_USED)}

func overview(scale: int, occupied: bool, dark: bool) -> void:
    begin(DIAGONAL,"#557358" if dark else "#b1bf92",320 if scale == 2 else 300)
    var names := OCCUPIED if occupied else ROOM
    for i in 4:
        var x := 60+i*120
        var house := place(names[i],x,61)
        mark(x,84,ROOM_NAMES[i])
        if occupied:
            if i == 0:
                proxy(house,names[i],socket(names[i],"sleep"),"sleep",0)
                proxy(house,names[i],Vector3(.205,0,.395),"standing")
            if i == 1: proxy(house,names[i],socket(names[i],"sleep.2"),"sleep",2)
            if i == 2: proxy(house,names[i],Vector3(.192,0,.307),"work")
    for i in 5:
        place(LAYERS[i],40+70*i,127)
        mark(40+70*i,150,LAYER_NAMES[i])
    for i in 3:
        var x := 370+34*i
        var suffix := "-"+str([1,42,12][i])
        place("small-deciduous"+suffix,x-4,120)
        place("leafy"+suffix,x+5,130)
        place("fieldstone"+suffix,x-5,133)
        mark(x,150,"Seed "+suffix.substr(1))
    for i in furniture.size():
        var x: float = 25.0+i*43
        var key: String = furniture[i]
        if occupied and ".bed." in key: key += "-assigned"
        if occupied and ".table." in key: key += "-stock"
        place(key,x,192)
        mark(x,208,SHORT[i],OWNERS[i])
    for i in items.size():
        var x: float = 24.0+i*36
        place(items[i],x,248)
        mark(x,263,FOOD[i])
    var width := 480*scale
    var file := ("fixtures-" if occupied else "scale-")+str(width)
    var caption := "%d × %d     /     Zoom 1.45     /     House %.1f px     /     %d× nearest" % [width,stage.size.y*scale,DIAGONAL*scale,scale]
    await capture(file,scale,"" if dark else "Current props",caption)
    if not occupied and scale == 3: await measure()

func close_catalogue() -> void:
    begin(413,"#d4c398")
    for i in items.size():
        var row := int(i >= 7)
        var x := 39+67*i if row == 0 else 72+67*(i-7)
        var y := 96 if row == 0 else 215
        place(items[i],x,y)
        mark(x,y+32,FOOD[i])
    await capture("items",3,"Food, materials and tools","13 inventory IDs     /     Shared physical scale     /     Enlarged detail")
    begin(212,"#b5c29a")
    var order := [0,2,1,3,5,6,8,4,9,7,10]
    for i in order.size():
        var j: int = order[i]
        var x := [64,189,304,412,109,263,386,64,179,294,407][i] as int
        var y := [71,155,239][0 if i < 4 else (1 if i < 7 else 2)] as int
        var key: String = furniture[j]
        if j == 0: key += "-assigned"
        if j == 9: key += "-stock"
        place(key,x,y)
        mark(x,y+26,SHORT[j],OWNERS[j])
    await capture("furniture",3,"Room pieces","11 reusable bindings     /     13 registered placements     /     Enlarged detail")
    begin(122,"#aec294")
    for i in 5:
        var x := 151+i*178 if i < 2 else 81+(i-2)*159
        var y := 88 if i < 2 else 218
        place(LAYERS[i],x,y)
        mark(x,y+46,LAYER_NAMES[i])
    await capture("layers",3,"Shell and construction","Two shared subkits     /     Three externally selected site phases     /     Enlarged detail")

func grove(x: float, y: float, seed: String) -> void:
    place("small-deciduous-"+seed,x,y)
    place("leafy-"+seed,x-14,y+11)
    place("fieldstone-"+seed,x+18,y+12)

func rooms() -> void:
    begin(139,"#93ae77")
    for i in 4:
        var x := 121 if i%2 == 0 else 359
        var y := 102 if i < 2 else 229
        var building := place(OCCUPIED[i],x,y)
        mark(x,y+46,ROOM_NAMES[i])
        mist(building)
    grove(231,92,"42")
    grove(30,148,"1")
    grove(444,161,"12")
    grove(231,237,"1")
    place("leafy-12",65,132)
    place("fieldstone-1",404,255)
    await capture("rooms",3,"Timber rooms","Four fixed layouts     /     Assigned beds and meal markers     /     Enlarged detail")
    for i in 4:
        begin(354,"#9db583")
        var building := place(OCCUPIED[i],240,184)
        mist(building)
        await capture("room-"+str(i+1),3)
    begin(139,"#acbc8e")
    for i in 3:
        var id: String = OCCUPIED[i] if i != 1 else "building.town_hall-full"
        var x := 119+242*i if i < 2 else 240
        var y := 102 if i < 2 else 229
        var building := place(id,x,y)
        if i == 0:
            proxy(building,id,socket(id,"sleep"),"sleep",0)
            proxy(building,id,Vector3(.205,0,.395),"standing")
            mark(x,y+45,"Standing and resting")
        elif i == 1:
            for j in 3: proxy(building,id,socket(id,"sleep."+str(j)),"sleep",j)
            mark(x,y+45,"Three sleep sockets")
        else:
            proxy(building,id,Vector3(.192,0,.307),"work")
            mark(x,y+45,"Work beside the bench")
    await capture("contact",3,"Contact checks","Calibration blocks only     /     Floor and bed contact     /     Enlarged detail")

func window_pair() -> void:
    begin(358,"#9db583")
    var building := place(ROOM[0],240,184)
    var fog := mist(building)
    var shutter := box(building,Vector3(.005,.12,.38),Vector3(.008,.11,.16),"#987049")
    for z in [.34,.415,.375]:
        var start := Vector3(-.08,.14,z)
        var direction := SUN.normalized()
        var stop := ray(building.get_node("wall"),start,direction,.22) or ray(building.get_node("opening"),start,direction,.22)
        var closed := ray(shutter,start,direction,.22)
        check(stop == (z == .375) and closed,"beam through window")
        probes.append({"start":str(start),"sun":str(direction),"length":.22,"blockedWithoutShutter":stop,"blockedByShutter":closed})
    shutter.visible = false
    var a := await capture("window-open",3)
    shutter.visible = true
    var b := await capture("window-closed",3)
    shutter.visible = false
    fog.visible = false
    var c := await capture("window-no-mist",3)
    sun.shadow_enabled = false
    var d := await capture("window-no-shadows",3)
    sun.shadow_enabled = true
    compare(a,b,"open_minus_closed")
    compare(a,c,"open_minus_mist_off")
    compare(c,d,"shadows_minus_unshadowed")

func render_all() -> void:
    setup()
    for scale in [3,2]:
        await overview(scale,false,false)
        await overview(scale,true,true)
    await close_catalogue()
    await rooms()
    await window_pair()
    check(shown.size() == props.size(),"all variations shown")
