extends Node
var lab
var snapshots:Array[Dictionary]=[]
func install(owner_lab) -> void:lab=owner_lab
func capture(name:String) -> void:
    await lab.frame(name)
    snapshots.append({"name":name,"fogSize":str(lab.fog.size),"fogTransform":str(lab.fog.global_transform),"density":lab.fog.material.density,"volumetricLightEnergy":lab.sun.light_volumetric_fog_energy,"shutter":lab.shutter.visible,"floorLuma":lab.floor_luma()})
func set_fog(mode:String) -> void:
    lab.fog.visible=mode!="off"
    lab.fog.basis=Basis.IDENTITY
    if mode=="candidate":
        lab.fog.shape=RenderingServer.FOG_VOLUME_SHAPE_ELLIPSOID
        lab.fog.position=Vector3(0.16,0.065,0.40);lab.fog.size=Vector3(0.15,0.09,0.33)
        lab.fog.look_at(lab.fog.position+lab.SUN_DIRECTION,Vector3.UP)
        lab.fog.material.density=0.35;lab.sun.light_volumetric_fog_energy=2.0
    else:
        lab.fog.shape=RenderingServer.FOG_VOLUME_SHAPE_BOX
        lab.fog.position=Vector3(0.25,0.085,0.425);lab.fog.size=Vector3(0.55,0.18,0.30)
        lab.fog.material.density=0.45;lab.sun.light_volumetric_fog_energy=3.0
func run_capture() -> void:
    lab.hud.visible=false;DirAccess.make_dir_recursive_absolute("res://captures")
    lab.actor.position=Vector3(0.44,0,0.32)
    lab.sun.shadow_bias=0.02;lab.sun.shadow_normal_bias=2.0
    RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_HARD)
    for scale in ["close","gameplay"]:
        lab.camera_yaw=0.0;lab.update_camera()
        if scale=="gameplay":await lab.tree_review.gameplay_camera()
        for mode in ["off","legacy","candidate"]:
            set_fog(mode)
            for closed in [false,true]:
                lab.set_window(closed)
                await capture(scale+"-"+mode+("-closed" if closed else "-open"))
    var f:=FileAccess.open("res://receipt.json",FileAccess.WRITE)
    f.store_string(JSON.stringify({"captures":lab.captures,"snapshots":snapshots,"failures":lab.failures},"\t"));f.close()
    print("FRONGLET_FOG_DIAG_","OK" if lab.failures.is_empty() else "FAILED")
    get_tree().quit(0 if lab.failures.is_empty() else 1)
