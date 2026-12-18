extends SceneTree
# Launch with an isolated user directory and --script res://tests/next/pixel-theme/native.gd.
# Do not use a personal user:// or a real profile. Only opens Settings and cancels.
var fails: Array[String] = []
var count := 0
func check(ok: bool, label: String) -> void:
    count += 1
    if not ok:
        fails.append(label)
        push_error(label)

func ratio(a:Color,b:Color)->float:
    var la:=a.srgb_to_linear().get_luminance()
    var lb:=b.srgb_to_linear().get_luminance()
    return (maxf(la,lb)+0.05)/(minf(la,lb)+0.05)

func verify_sky_states(cancel:Button, apply:Button)->void:
    # Inspect the actual styled controls, not project constants. Texture readback requires a display renderer.
    if DisplayServer.get_name()=="headless":return
    for target in [cancel,apply]:
        for pair in [["normal","font_color"],["hover","font_hover_color"],["pressed","font_pressed_color"],["disabled","font_disabled_color"]]:
            var box:=target.get_theme_stylebox(pair[0]) as StyleBoxTexture
            check(box!=null, "Native state nine-slice: "+pair[0])
            if box==null:continue
            var image:=box.texture.get_image()
            if image==null or image.is_empty():check(false,"Readable native stamp");continue
            var w:=image.get_width();var h:=image.get_height()
            var fill:=image.get_pixel(w/2,h/2)
            var ink:Color=target.get_theme_color(pair[1])
            check(ratio(ink,fill)>=4.5, "Text on actual native "+pair[0]+" fill")
            if pair[0]=="disabled":
                check(fill.is_equal_approx(Color("#C6DCE7")) and ink.is_equal_approx(Color("#4B5C69")), "Disabled roles stay paired")
            if pair[0]=="normal" and target==apply:
                check(fill.is_equal_approx(Color("#F5C776")), "Primary action uses the warm accent")
    var stamp:StyleBoxTexture=cancel.get_theme_stylebox("focus")
    var im:=stamp.texture.get_image()
    if im==null or im.is_empty():check(false,"Readable native focus stamp");return
    var cx:=im.get_width()/2
    check(im.get_pixel(cx,cx).a==0.0 and im.get_pixel(cx,3).a==0.0, "Focus has transparent centre and spans; no obscured label")
    var focus:=Color("#154D78")
    check(im.get_pixel(8,3).is_equal_approx(focus) and im.get_pixel(8,4).is_equal_approx(focus) and im.get_pixel(8,5).is_equal_approx(focus), "Focus bracket is three source pixels thick")
    check(ratio(focus,Color("#A8DAFA"))>=3.0 and ratio(focus,Color("#FFF5DF"))>=3.0,"Visible focus on both neighboring fills")

func _initialize() -> void:
    inspect.call_deferred()

func frames(n: int=2) -> void:
    for _i in range(n):
        await process_frame

func by_text(root_node: Node, text: String) -> Button:
    for b in root_node.find_children("*","Button",true,false):
        if b is Button and b.text==text and b.is_visible_in_tree():
            return b
    return null

func shot(name: String) -> void:
    if DisplayServer.get_name()=="headless":
        return
    await RenderingServer.frame_post_draw
    var directory:=""
    for arg in OS.get_cmdline_user_args():
        if arg.begins_with("--theme-proof-dir="): directory=arg.trim_prefix("--theme-proof-dir=")
    if directory.is_empty(): return
    var bounds:=Rect2i(DisplayServer.window_get_position(),DisplayServer.window_get_size())
    DirAccess.make_dir_recursive_absolute(directory)
    var path:=directory.path_join("%s-%dx%d.png"%[name,bounds.size.x,bounds.size.y])
    # screen_get_image_rect is macOS/Windows only. Linux X11 QA uses a receiver that
    # captures only *this* drawable by its supplied ID. Never synthesize letterboxing.
    if OS.get_name()=="Linux" and DisplayServer.get_name()=="X11":
        var ready:=path+".request"
        var ticket=FileAccess.open(ready,FileAccess.WRITE)
        if ticket==null:check(false,"Could not create X11 capture request");return
        ticket.store_string(JSON.stringify({"window":DisplayServer.window_get_native_handle(DisplayServer.WINDOW_HANDLE),"width":bounds.size.x,"height":bounds.size.y}));ticket.close()
        var until:=Time.get_ticks_msec()+8000
        while not FileAccess.file_exists(path+".done") and Time.get_ticks_msec()<until: await process_frame
        var actual:=Image.new()
        check(FileAccess.file_exists(path+".done") and actual.load(path)==OK and actual.get_size()==bounds.size,"X11 captured the exact application window")
        return
    var pixels:=DisplayServer.screen_get_image_rect(bounds)
    if pixels==null or pixels.get_size()!=bounds.size:
        check(false,"Could not read the actual window size; no substituted image")
        return
    check(pixels.save_png(path)==OK, "Write native window image")

func inspect() -> void:
    if change_scene_to_file("res://Main.tscn")!=OK:
        push_error("Could not start the actual main scene");quit(2);return
    await frames(6)
    var open:=by_text(root,"Settings")
    check(open!=null, "Hub has an actual visible Settings control")
    if open==null: quit(1);return
    open.pressed.emit();await frames(4)
    var dialog: Window
    for node in root.find_children("*","Window",true,false):
        if node is Window and node.title.contains("Settings") and node.visible: dialog=node;break
    check(dialog!=null,"Settings modal opened");if dialog==null:quit(1);return
    var tabs:TabContainer=dialog.find_children("*","TabContainer",true,false)[0]
    var expected=["Gameplay","Graphics & interface","Audio","Models & performance","Developer"]
    for i in range(5):check(tabs.get_tab_title(i)==expected[i],"Settings tab %d"%i)
    check(tabs.is_tab_hidden(4),"Developer controls hidden by default")
    var label:Label=dialog.find_children("*","Label",true,false)[0]
    var font:Font=label.get_theme_font("font")
    check(font.get_font_name()=="Reed Pixel","Bundled Reed loads through the ordinary source or imported path")
    check(font.has_char(65) and font.has_char(122),"Original alphabet")
    check(font.fallbacks.size()>0 and font.fallbacks[0].has_char(0xe9),"Accented names fall back when not in Reed")
    var cancel:=by_text(dialog,"Cancel")
    var apply:=by_text(dialog,"Save new-world defaults")
    check(cancel!=null and apply!=null,"Actual cancel/apply actions")
    if cancel==null or apply==null:quit(1);return
    check(cancel.get_theme_stylebox("normal") is StyleBoxTexture,"Native nine-patch button")
    check(cancel.get_theme_stylebox("focus")!=cancel.get_theme_stylebox("normal"),"Focus not identical to idle")
    check(apply.get_theme_color("font_color").get_luminance()<0.3,"Readable dark accent label")
    verify_sky_states(cancel,apply)
    cancel.grab_focus();await frames()
    check(dialog.gui_get_focus_owner()==cancel,"Keyboard can focus cancel")
    for cls in ["HSlider","SpinBox","OptionButton"]:
        for field in dialog.find_children("*",cls,true,false):
            check(not field.accessibility_name.is_empty(),"Settings field describes itself: "+cls)
            if field is SpinBox:check(not field.get_line_edit().accessibility_name.is_empty(),"Numeric text entry describes itself")
    await shot("gameplay-settings")
    var edit:=by_text(dialog,"Personality")
    check(edit!=null,"Settings offers nested Personality")
    if edit!=null:
        edit.pressed.emit();await frames(4)
        var nested:Window=null
        for w in dialog.find_children("*","Window",true,false):
            if w is Window and w.visible and w.title.contains("Personality"):nested=w;break
        check(nested!=null,"Nested actual Personality modal")
        if nested!=null:
            var leave:=by_text(nested,"Cancel")
            check(leave!=null and nested.get_visible_rect().encloses(leave.get_global_rect()),"Nested footer fits")
            await shot("nested-personality")
            nested.close_requested.emit();await frames(4)
        check(dialog.visible and dialog.get_parent()!=null,"Closing a child retains the parent")

    tabs.current_tab=1;await frames(3)
    var memory:CheckBox=dialog.find_child("ShowGraphicsMemory",true,false)
    check(memory!=null and memory.is_visible_in_tree() and not memory.button_pressed,"Real default memory overlay opt-out")
    check(memory!=null and memory.get_theme_icon("checked")!=memory.get_theme_icon("unchecked"),"Distinct check states")
    for cls in ["HSlider","VSlider","HScrollBar","VScrollBar"]:
        check(dialog.theme.has_stylebox("slider" if cls.ends_with("Slider") else "scroll",cls),"Styled "+cls)
    await shot("graphics-settings")
    var bounded:Rect2=dialog.get_visible_rect()
    for b in [apply,cancel]:
        var rect:Rect2=b.get_global_rect()
        check(bounded.encloses(rect),"Settings footer in content bounds: "+b.text)
    tabs.current_tab=2;await frames(3)
    await shot("audio-settings")
    tabs.current_tab=3;await frames(3)
    var connection:=by_text(dialog,"Test API connection")
    check(connection!=null and connection.icon!=null and not connection.expand_icon,"Actual connection action reserves width for its glyph")
    if connection!=null:
        connection.grab_focus();await frames(4)
    await shot("model-connection")
    cancel.pressed.emit();await frames(4)
    check(not is_instance_valid(dialog) or not dialog.visible,"Cancel closed settings")
    var create:=by_text(root,"New World")
    check(create!=null,"Creation is reachable from the real hub")
    if create!=null:
        create.pressed.emit();await frames(6)
        var creation:Window=null
        for w in root.find_children("*","Window",true,false):
            if w is Window and w.visible and w.title=="New world":creation=w;break
        check(creation!=null,"Real creation modal shown")
        if creation!=null:
            var launch:=by_text(creation,"Create world")
            check(launch!=null and creation.get_visible_rect().encloses(launch.get_global_rect()),"Creation footer fits")
            var uneditable:LineEdit=null
            for field in creation.find_children("*","SpinBox",true,false):
                if not field.get_line_edit().editable: uneditable=field.get_line_edit();break
            check(uneditable!=null,"Egg-start creation exposes the actual read-only numeric field")
            if uneditable!=null:
                check(uneditable.get_theme_color("font_uneditable_color").is_equal_approx(Color("#4B5C69")),"Read-only LineEdit text uses the actual Godot uneditable key")
                check(ratio(uneditable.get_theme_color("font_uneditable_color"),Color("#C6DCE7"))>=4.5,"Read-only numeric value remains legible")
                check(ratio(uneditable.get_theme_color("clear_button_color"),Color("#F9FDFF"))>=3.0,"LineEdit clear affordance contrasts against field")
            await shot("creation")
            creation.close_requested.emit();await frames(5)
    var exit_action:=by_text(root,"Exit")
    check(exit_action!=null,"Production hub exit is available after cancelling embedded windows")
    print("FRONGLET_PIXEL_THEME_RESULT "+JSON.stringify({"assertions":count,"failures":fails,"window":str(DisplayServer.window_get_size()),"renderer":RenderingServer.get_current_rendering_method()}))
    if not fails.is_empty():quit(1);return
    # Use the product's coordinated teardown; an abrupt test-only quit can race an active porch cue.
    exit_action.pressed.emit()
    await create_timer(6).timeout
    push_error("Normal menu exit did not complete");quit(1)
