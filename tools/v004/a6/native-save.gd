extends SceneTree

var app: Node
var started := false
var close_sent := false
var deadline: int
var sandbox := ""

# No live project scene is instantiated until user:// is verified under this run's fresh fixture.
func _initialize() -> void:
    sandbox = OS.get_environment("FRONGLET_A6_ROOT").replace("\\", "/").simplify_path()
    var user_root := OS.get_user_data_dir().replace("\\", "/").simplify_path()
    var expected := OS.get_environment("FRONGLET_A6_USER").replace("\\", "/").simplify_path()
    if OS.get_name() == "Windows":
        sandbox = sandbox.to_lower()
        user_root = user_root.to_lower()
        expected = expected.to_lower()
    if sandbox.is_empty() or user_root != expected or not user_root.begins_with(sandbox + "/") or not FileAccess.file_exists(sandbox + "/a6-native-fixture"):
        push_error("A6 refused non-isolated user directory before opening Fronglet.")
        quit(3)
        return
    var observed := FileAccess.open(sandbox + "/loaded-version", FileAccess.WRITE)
    if not observed:
        quit(3)
        return
    observed.store_string(str(ProjectSettings.get_setting("application/config/version", "")))
    observed.close()
    deadline = Time.get_ticks_msec() + 55000
    call_deferred("_open")

func _open() -> void:
    var scene := load("res://Main.tscn") as PackedScene
    if not scene:
        quit(4)
        return
    app = scene.instantiate()
    root.add_child(app)
    current_scene = app

func _process(_delta: float) -> bool:
    if is_instance_valid(app):
        if not started:
            for n in app.find_children("*", "Button", true, false):
                if n.text == "Continue" and n.is_visible_in_tree() and not n.disabled:
                    started = true
                    n.pressed.emit()
                    break
        elif not close_sent and FileAccess.file_exists(sandbox + "/request-close"):
            close_sent = true
            # Same WM close notification as the shipping game and its native exit fixture.
            app.notification(Node.NOTIFICATION_WM_CLOSE_REQUEST)
    if deadline and Time.get_ticks_msec() > deadline:
        quit(5)
    return false
