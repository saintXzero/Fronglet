extends SceneTree
# Drive the shipping menu, not the dedicated setup-smoke branch. This script
# refuses to instantiate the app unless Godot resolved user:// to our fixture.
var app: Node
const BAD := "{not a valid machine selection"
func _initialize() -> void:
    call_deferred("_test")
func _test() -> void:
    var expected := OS.get_environment("FRONGLET_B3_USER").replace("\\","/").simplify_path()
    var actual := OS.get_user_data_dir().replace("\\","/").simplify_path()
    if OS.get_name()=="Windows":
        expected=expected.to_lower()
        actual=actual.to_lower()
    if expected.is_empty() or actual!=expected or not FileAccess.file_exists(actual+"/b3-fixture-marker") or FileAccess.get_file_as_string(actual+"/b3-fixture-marker")!="disposable B3 fixture":
        print("B3 REFUSED: non-isolated user root"); quit(3); return
    var folder:=actual+"/direct-backend"
    var damaged:=folder+"/direct-setups-v1.json"
    if FileAccess.get_file_as_string(damaged)!=BAD:
        print("B3 REFUSED: wrong fixture bytes"); quit(3); return
    var scene:=load("res://Main.tscn") as PackedScene
    if not scene: quit(4); return
    app=scene.instantiate(); root.add_child(app); current_scene=app
    for i in range(120):
        await process_frame
        var btn:=button_with("Settings")
        if btn!=null:
            btn.pressed.emit(); break
    await process_frame
    var menu:=app.find_children("*","TabContainer",true,false)
    var selected:=false
    for t in menu:
        if t.is_visible_in_tree():
            for n in range(t.get_tab_count()):
                if t.get_tab_title(n)=="Models & performance":
                    t.current_tab=n;selected=true
    var button=app.find_child("DirectBackendSetup",true,false)
    if not selected or button==null or not button.is_visible_in_tree() or button.disabled:
        print("B3 FAIL: no model-setup control through the ordinary hub");quit(4);return
    button.pressed.emit()
    await process_frame
    var recover=app.find_child("ArchiveUnreadable",true,false)
    var activate=app.find_child("Activate",true,false)
    if recover==null or not recover.is_visible_in_tree() or recover.disabled or activate==null or not activate.disabled or FileAccess.get_file_as_string(damaged)!=BAD:
        print("B3 FAIL: corrupt fixture not visibly recoverable without implicit selection");quit(4);return
    recover.pressed.emit()
    await process_frame
    var copies: PackedStringArray=DirAccess.get_files_at(folder)
    var found:=0
    for name in copies:
        if name.begins_with("direct-setups-unreadable-") and FileAccess.get_file_as_string(folder+"/"+name)==BAD:
            found+=1
    if found!=1 or FileAccess.file_exists(damaged) or recover.is_visible_in_tree():
        print("B3 FAIL: explicit archive failed to preserve original/expose first-run state");quit(4);return
    print("B3_ORDINARY_CORRUPT_SETUP_OK launch_no_write=true reversible=true no_implicit_legacy=true")
    quit(0)
func button_with(label: String) -> Button:
    for n in app.find_children("*","Button",true,false):
        if n.text==label and n.is_visible_in_tree() and not n.disabled:
            return n
    return null
