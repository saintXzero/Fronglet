extends "res://gallery.gd"
var captures:Array[Dictionary]=[]
var compose:SubViewport
var display:TextureRect
func pair(name:String) -> void:
    var image:=await pixels(stage)
    image.save_png(folder.path_join(name+"-raw.png"))
    if compose==null:
        compose=SubViewport.new();compose.render_target_update_mode=SubViewport.UPDATE_ALWAYS;root.add_child(compose)
        display=TextureRect.new();display.texture_filter=CanvasItem.TEXTURE_FILTER_NEAREST;display.texture=stage.get_texture();compose.add_child(display)
    compose.size=stage.size*3;display.size=Vector2(compose.size)
    var output:=await pixels(compose)
    output.save_png(folder.path_join(name+".png"))
    var hash:=HashingContext.new();hash.start(HashingContext.HASH_SHA256);hash.update(image.get_data())
    captures.append({"name":name,"rawPixelHash":hash.finish().hex_encode(),"internal":str(stage.size),"output":str(compose.size),"cameraTransform":str(camera.global_transform),"cameraSize":camera.size})
func render(rows:Array,cols:int) -> void:
    make_stage()
    RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_HARD)
    for child in stage.get_children():
        if child is DirectionalLight3D:
            child.light_color=Color("#ffe4b2");child.light_energy=2.1;child.shadow_bias=0.02;child.shadow_normal_bias=2.0
            child.directional_shadow_max_distance=1.5;child.look_at(Vector3(1,-0.42,0.12),Vector3.UP)
        if child is WorldEnvironment:
            child.environment.background_color=Color("#152f2b");child.environment.ambient_light_color=Color("#a8b8c5");child.environment.ambient_light_energy=0.32
            child.environment.tonemap_mode=Environment.TONE_MAPPER_FILMIC
    meadow.albedo_color=Color("#677e4e");camera.far=5.0
    var control_path:="res://tree-control.glb"
    check(FileAccess.get_sha256(control_path)=="8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379","approved control pin")
    var doc:=GLTFDocument.new();var state:=GLTFState.new()
    check(doc.append_from_file(control_path,state)==OK,"approved control native import")
    var control:=doc.generate_scene(state) as Node3D
    check(control!=null and control.transform==Transform3D.IDENTITY,"control root")
    stage.size=TILE
    frame(HEIGHT[0],0.189,0.082)
    stage.add_child(control);await pair("close-approved-control");stage.remove_child(control)
    for i in props.size():
        var family:=i/cols
        frame(HEIGHT[family],[0.189,0.033,0.053][family],[0.082,0.014,0.017][family])
        stage.add_child(props[i]);await pair("close-"+rows[i].id+"-"+rows[i].seed);stage.remove_child(props[i])
    stage.size=Vector2i(480,108)
    var density:=49.3/(0.6*sqrt(2.0))
    frame(108.0/density,0.13,0)
    var all:Array[Node3D]=[control];all.append_array(props)
    for i in all.size():
        all[i].position=Vector3(1,0,-1).normalized()*((i-(all.size()-1)*0.5)*40.0/density)
        stage.add_child(all[i])
    await pair("common-scale-control-and-variants")
    for node in all:stage.remove_child(node)
    control.free()
    var f:=FileAccess.open(folder.path_join("matched-receipt.json"),FileAccess.WRITE)
    f.store_string(JSON.stringify({"captures":captures,"controlSha256":"8a641386477f0a4f644565f7edfd1d830476dc5c5f704b22f763d2827f34e379","source":"Sam native matched gallery; original meshes, floor Y=0, identical close framing within each family, 49.3 internal px per diagonal .6 house footprint in common-scale image.","lighting":"Directional/ambient inputs from approved isolated finish, hard filtering; gallery has its own continuous floor/camera and no house/window/fog. This is not a full light-lab reproduction or playable world.","commonScaleOrder":"approved control, trees seed 1/42/12, stones seed 1/42/12, bushes seed 1/42/12"},"\t"));f.close()
