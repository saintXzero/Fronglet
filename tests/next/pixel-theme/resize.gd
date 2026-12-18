extends SceneTree
# Resize the real running embedded Settings twice. There is no separate newly-opened popup between measurements.
func _initialize() -> void: inspect.call_deferred()
func frames(n:int=8) -> void:
    for _i in range(n):await process_frame
func inspect() -> void:
    if DisplayServer.get_name()=="headless":print("SKIP: resize requires a displayed window");quit(2);return
    if change_scene_to_file("res://Main.tscn")!=OK:quit(2);return
    await frames()
    for b in root.find_children("*","Button",true,false):
        if b.text=="Settings" and b.is_visible_in_tree():b.pressed.emit();break
    await frames()
    var dlg:Window=null
    for w in root.find_children("*","Window",true,false):
        if w is Window and w.visible and w.title.contains("Settings"):dlg=w;break
    if dlg==null:push_error("Settings did not open");quit(1);return
    var slider:HSlider=dlg.find_children("*","HSlider",true,false)[0]
    slider.value=1.73
    slider.grab_focus()
    await frames(3)
    var failures:Array[String]=[]
    for target in [Vector2i(1440,900),Vector2i(960,640),Vector2i(1440,900)]:
        root.size=target
        await frames(15)
        var want=clampf(1440.0/target.x,1.0,1.5)
        print("FRONGLET_PIXEL_RESIZED client=",DisplayServer.window_get_size()," scale=",dlg.content_scale_factor," expected=",want," dialog=",dlg.size," root=",root.size," root_stretch=",root.get_stretch_transform().get_scale())
        if DisplayServer.window_get_size()!=target or not is_equal_approx(dlg.content_scale_factor,want) or not is_equal_approx(slider.value,1.73) or dlg.gui_get_focus_owner()!=slider:failures.append(str(target))
    print("FRONGLET_PIXEL_RESIZE_RESULT failures=",failures)
    dlg.close_requested.emit();await frames()
    if not failures.is_empty():quit(1);return
    for b in root.find_children("*","Button",true,false):
        if b.text=="Exit" and b.is_visible_in_tree():
            b.pressed.emit()
            await create_timer(6).timeout
            push_error("Normal menu exit did not complete");quit(1);return
    push_error("Production hub exit missing after resize");quit(1)
