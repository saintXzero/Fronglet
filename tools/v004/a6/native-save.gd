extends SceneTree

var app: Node
var started := false
var close_sent := false
var deadline: int
var sandbox := ""
var mode := ""

func clean_path(value: String) -> String:
    return value.replace("\\", "/").simplify_path().trim_suffix("/")

func comparable(value: String) -> String:
    var cleaned := clean_path(value)
    return cleaned.to_lower() if OS.get_name() == "Windows" else cleaned

func refuse() -> void:
    print("FRONGLET_A6_ISOLATION_REFUSED")
    push_error("A6 refused the user directory or project before opening Fronglet.")
    quit(3)

# The disposable project has no default Main or autoload. This script, not a
# prior process's receipt, authorizes loading Main in each individual launch.
func _initialize() -> void:
    if not verify_user_data():
        refuse()
        return
    if mode == "probe":
        quit()
        return
    deadline = Time.get_ticks_msec() + 55000 if mode == "save" else 0
    call_deferred("_open")

func verify_user_data() -> bool:
    sandbox = clean_path(OS.get_environment("FRONGLET_A6_ROOT"))
    mode = OS.get_environment("FRONGLET_A6_MODE")
    var expected_project := clean_path(OS.get_environment("FRONGLET_A6_PROJECT"))
    var slug := OS.get_environment("FRONGLET_A6_SLUG")
    var version := OS.get_environment("FRONGLET_A6_VERSION")
    var expected_user := OS.get_environment("FRONGLET_A6_USER")
    var slug_format := RegEx.new()
    slug_format.compile("^FgtTest-[a-f0-9]{24}$")
    var data_root := clean_path(OS.get_data_dir())
    var user_root := clean_path(OS.get_user_data_dir())
    if not sandbox.is_absolute_path() or not data_root.is_absolute_path() or not user_root.is_absolute_path() or not expected_project.is_absolute_path():
        return false
    if not slug_format.search(slug) or mode not in ["probe", "route", "save"]:
        return false
    if comparable(expected_project.get_base_dir()) != comparable(sandbox) or comparable(ProjectSettings.globalize_path("res://")) != comparable(expected_project):
        return false
    if ProjectSettings.get_setting("application/config/use_custom_user_dir", false) != true or ProjectSettings.get_setting("application/config/custom_user_dir_name", "") != slug:
        return false
    if user_root.get_file() != slug or comparable(user_root.get_base_dir()) != comparable(data_root) or comparable(ProjectSettings.globalize_path("user://")) != comparable(user_root):
        return false
    if version.is_empty() or str(ProjectSettings.get_setting("application/config/version", "")) != version:
        return false
    if mode == "probe":
        # No user:// contents, save setup or Main access on this path-only probe.
        var proof := FileAccess.open(sandbox + "/path-proof.json", FileAccess.WRITE)
        if not proof:
            return false
        proof.store_string(JSON.stringify({"data": data_root, "user": user_root, "version": version}))
        proof.close()
        print("FRONGLET_A6_PATH_PROBED")
        return true
    if comparable(user_root) != comparable(expected_user):
        return false
    if FileAccess.get_file_as_string(user_root + "/.fronglet-a6-fixture") != slug:
        return false
    print("FRONGLET_A6_USER_DIR_VERIFIED")
    return true

func _open() -> void:
    var scene := load("res://Main.tscn") as PackedScene
    if not scene:
        quit(4)
        return
    app = scene.instantiate()
    if not app:
        quit(4)
        return
    print("FRONGLET_A6_MAIN_STARTED")
    root.add_child(app)
    current_scene = app

func _process(_delta: float) -> bool:
    if mode != "save":
        return false
    if is_instance_valid(app):
        if not started:
            for n in app.find_children("*", "Button", true, false):
                if n.text == "Continue" and n.is_visible_in_tree() and not n.disabled:
                    started = true
                    print("FRONGLET_A6_CONTINUE")
                    n.pressed.emit()
                    break
        elif not close_sent and FileAccess.file_exists(sandbox + "/request-close"):
            close_sent = true
            print("FRONGLET_A6_CLOSE_REQUESTED")
            # Exercise the actual application's WM-close handler, not a synthetic save API.
            app.notification(Node.NOTIFICATION_WM_CLOSE_REQUEST)
    if deadline and Time.get_ticks_msec() > deadline:
        quit(5)
    return false
