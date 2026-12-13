extends Node
var lab
var snapshots:Array[Dictionary]=[]
var shadow_16bit:=true
var shadow_filter:=2
func install(owner_lab) -> void:
    lab=owner_lab
func capture(name:String) -> void:
    await lab.frame(name)
    snapshots.append({"name":name,"bias":lab.sun.shadow_bias,"normalBias":lab.sun.shadow_normal_bias,"reverseCull":lab.sun.shadow_reverse_cull_face,"ssao":lab.environment.ssao_enabled,"shadow16Bit":shadow_16bit,"shadowFilter":shadow_filter,"fog":lab.fog.visible,"cameraSize":lab.camera.size,"cameraTransform":str(lab.camera.global_transform),"sun":str(lab.sun.global_transform)})
func run_capture() -> void:
    lab.hud.visible=false
    DirAccess.make_dir_recursive_absolute("res://captures")
    lab.fog.visible=false
    lab.actor.position=Vector3(0.44,0,0.32)
    var variants=[[0.10,1.0,2,false],[0.04,1.0,0,false],[0.02,2.0,0,false],[0.01,4.0,0,false],[0.04,1.0,2,true],[0.02,2.0,0,true],[0.04,1.0,0,true]]
    for i in range(variants.size()):
        lab.sun.shadow_bias=variants[i][0];lab.sun.shadow_normal_bias=variants[i][1]
        lab.sun.shadow_reverse_cull_face=false
        shadow_16bit=true;shadow_filter=variants[i][2]
        RenderingServer.directional_shadow_atlas_set_size(2048,true)
        RenderingServer.directional_soft_shadow_filter_set_quality(shadow_filter)
        lab.environment.ssao_enabled=variants[i][3]
        lab.environment.ssao_radius=0.025;lab.environment.ssao_intensity=1.0
        lab.house_reference.visible=true;lab.actor.visible=true
        lab.camera_yaw=0.0;lab.update_camera()
        await capture("bias-%02d-house"%i)
        lab.house_reference.visible=false;lab.actor.visible=false
        var focus:=Vector3(-0.2,0.115,-0.25)
        var base:=Vector3(0.522541864,0.42,0.522541864).normalized()
        lab.camera.size=0.60
        for angle in [1,3,7]:
            lab.camera.position=focus+base.rotated(Vector3.UP,angle*TAU/8)*1.9
            lab.camera.look_at(focus,Vector3.UP)
            await capture("bias-%02d-tree-%d"%[i,angle])
    var output:=FileAccess.open("res://receipt.json",FileAccess.WRITE)
    output.store_string(JSON.stringify({"captures":lab.captures,"snapshots":snapshots,"failures":lab.failures,"scope":"Bias-only native diagnostic; identical asset/root/light, fog off. No chosen fix yet."},"\t"));output.close()
    print("FRONGLET_LIGHT_DIAG_","OK" if lab.failures.is_empty() else "FAILED")
    get_tree().quit(0 if lab.failures.is_empty() else 1)
