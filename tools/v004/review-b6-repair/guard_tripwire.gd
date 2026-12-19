extends Node

# This tiny fixture stands in for Main, and deliberately accesses actual user://
# files if run. Before running it we put canaries at the normal synthetic route
# and capture Linux kernel open/read/modify notifications on those canaries.
func record(path: String, data: String) -> void:
    var file := FileAccess.open(path, FileAccess.WRITE)
    if file != null:
        file.store_string(data)
        file.close()

func _ready() -> void:
    var root := OS.get_environment("FRONGLET_B6_TRIPWIRE_ROOT")
    record(root + "/main-entered", OS.get_user_data_dir())
    var read_result := FileAccess.get_file_as_string("user://model-settings.json")
    record("user://model-settings.json", "synthetic tripwire replaced " + read_result)
    var button := Button.new()
    button.text = "Continue"
    add_child(button)
    button.pressed.connect(func(): record(root + "/continue-entered", "yes"))

func _notification(what: int) -> void:
    if what == NOTIFICATION_WM_CLOSE_REQUEST:
        var root := OS.get_environment("FRONGLET_B6_TRIPWIRE_ROOT")
        record(root + "/close-entered", "yes")
        get_tree().quit(0)
