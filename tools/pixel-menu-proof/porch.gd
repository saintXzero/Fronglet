extends Node
# Real Main.tscn as a child: no substitute textures, scene, actors, or redraw.
# Run in a disposable copy with fresh user data. PNG writes are explicit opt-in.
var errors: Array[String] = []
var screens: Array[String] = []
var evidence := ""
var seen: Array[String] = []
var audible := 0
var max_active := 0
var cycles := 0

func check(ok: bool, message: String) -> void:
	if not ok:
		errors.append(message)

func _ready() -> void:
	if OS.get_cmdline_user_args().has("--porch-layout"):
		call_deferred("probe_layout")
	elif OS.get_cmdline_user_args().has("--porch-exit-active"):
		call_deferred("probe_active_exit")
	else: call_deferred("probe")

func capture(label: String) -> void:
	if evidence.is_empty() or DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	var expected := DisplayServer.window_get_size()
	var im := get_viewport().get_texture().get_image()
	check(im != null and not im.is_empty(), "actual viewport readback")
	if not im:
		return
	if im.get_size() == expected:
		var file := label + ".png"
		check(im.save_png(evidence.path_join(file)) == OK, "native capture " + file)
		screens.append(file)
	else:
		# Godot may return a 960x600 render region for a 960x640 16:10
		# letterboxed window. Never fabricate the surrounding pixels.
		var file := label + "-content-%dx%d.png" % [im.get_width(),im.get_height()]
		check(im.save_png(evidence.path_join(file)) == OK, "content capture " + file)
		screens.append(file)
		if DisplayServer.get_name()=="X11" and OS.get_cmdline_user_args().has("--porch-x11-witness"):
			var wid := DisplayServer.window_get_native_handle(DisplayServer.WINDOW_HANDLE)
			var full := label + ".png"
			var dst := evidence.path_join(full)
			var code := OS.execute("import",["-silent","-window","0x%x"%wid,dst])
			check(code==0 and FileAccess.file_exists(dst),"exact X11 game-window readback")
			if code==0 and FileAccess.file_exists(dst):
				var verify := Image.load_from_file(dst)
				check(verify != null and verify.get_size()==expected,"physical X11 dimensions")
				screens.append(full)

# --fixed-fps is virtual time. A fast headless renderer can advance an
# entire authored beat before a worker even receives real CPU time. Allow a
# small wall-clock slice (only in this fixture) to exercise actual playback.
func give_audio_thread_time() -> void:
	if DisplayServer.get_name()=="headless": OS.delay_msec(6)

func nframes(n: int) -> void:
	for i in n:
		await get_tree().process_frame

func empty_world_dir(path: String) -> bool:
	return not DirAccess.dir_exists_absolute(path) or (DirAccess.get_directories_at(path).is_empty() and DirAccess.get_files_at(path).is_empty())

func probe() -> void:
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--porch-output="):
			var path := arg.trim_prefix("--porch-output=")
			if not path.is_absolute_path() or DirAccess.dir_exists_absolute(path):
				push_error("Use an unused absolute evidence folder"); get_tree().quit(2); return
			if DirAccess.make_dir_recursive_absolute(path) != OK:
				get_tree().quit(2); return
			evidence = path
	var world_dir := ProjectSettings.globalize_path("user://worlds")
	if not empty_world_dir(world_dir):
		push_error("Fresh fixture required; not testing an owner's world folder"); get_tree().quit(2);return
	await nframes(4)
	var island := find_child("LivingIsland", true, false) as Control
	if island == null:
		push_error("Native hub unavailable"); get_tree().quit(2);return
	var hub := island.get_parent() as Control
	var focused:=get_viewport().gui_get_focus_owner() as Button
	check(focused!=null and focused.text=="New World","initial native keyboard focus")
	var presets_found: Array[String] = []
	for b in hub.find_children("*","Button",true,false):
		if b.accessibility_name in ["Meadow","Woodland","Tiny island"]: presets_found.append(b.accessibility_name)
	check(presets_found.size()==3,"all preset buttons have meaningful accessible names")
	var cloud_matte := island.get_node_or_null("DreamCloudMatte") as TextureRect
	check(cloud_matte!=null and cloud_matte.texture!=null,"native cloud matte")
	var garden := island.get_node("PorchGarden")
	var display := garden.get_node("NearestDisplay") as TextureRect
	check(display.material is ShaderMaterial,"live island viewport has a matte")
	var stage := garden.get_node("PorchStage") as SubViewport
	var ground := stage.get_node("Diorama/Ground") as Node3D
	var sun := stage.get_node("Diorama/Sun") as Node3D
	var bubble := garden.get_node("ScriptBubble") as PanelContainer
	var line := bubble.get_node("AuthoredLine") as Label
	var voice := garden.get_node("PorchMew") as AudioStreamPlayer
	check(stage.size == Vector2i(360,228) and ground.get_child_count()==11 and sun.get_child_count()==11, "exact stage and accepted rigs")
	check(voice.max_polyphony==1 and garden.find_children("*","AudioStreamPlayer",true,false).size()==1,"single local voice slot")
	var start_position := ground.position
	var travel := 0.0
	for i in 354:
		give_audio_thread_time()
		await get_tree().process_frame
		travel=maxf(travel,start_position.distance_to(ground.position))
		if voice.playing:
			audible += 1
			max_active=1
		if bubble.visible and (seen.is_empty() or seen[-1]!=line.text):
			seen.append(line.text)
			check(garden.get_global_rect().encloses(bubble.get_global_rect()),"bubble outside stage: "+line.text)
			if seen.size()==1: await capture("hub-ground")
			if seen.size()==2: await capture("hub-sun")
		if not bubble.visible and i==84: await capture("hub-pause")
	check(seen.size()>=7 and seen[0]==seen[6], "six authored lines followed by an observed loop")
	check(travel>.25 and travel<.7,"bounded real Ground rig movement")
	check(audible>0,"at least one menu cue reached actual audio player (dummy output is OK)")
	# Route the actual hub's Load Save command. No artificial global audio pause:
	# while the exclusive browser is visible the menu's own cue is stopped.
	var clicked := false
	for button in hub.find_children("*","Button",true,false):
		if button.text=="Load Save":
			button.pressed.emit();clicked=true;break
	check(clicked,"real Load Save action")
	await nframes(4)
	var browser:Window
	for child in hub.get_children():
		if child is Window and child.visible:
			browser=child;break
	check(browser!=null,"real save browser opened")
	var before_modal := line.text
	await nframes(52)
	check(not voice.playing and line.text==before_modal,"menu paused under modal")
	if browser:
		browser.close_requested.emit()
	await nframes(3)
	# Temporarily alter only diorama settings: use real preference API rather
	# than writing a new world defaults file. Native slot and poses are observed.
	island.call("Preferences",true,0.0,"2.0")
	await nframes(2)
	var held_position:=ground.position
	var held_pose:Transform3D=(ground.get_child(1) as Node3D).transform
	var still_ok:=true
	for i in 112:
		await get_tree().process_frame
		still_ok=still_ok and ground.position.is_equal_approx(held_position) and not voice.playing
	check(still_ok,"reduced-motion translation or muted sound unexpectedly active")
	check(held_pose.basis.is_finite(),"known reduced-motion pose")
	island.call("Preferences",false,0.6,"2.0")
	var heard_advanced:=false
	for i in 71:
		give_audio_thread_time()
		await get_tree().process_frame
		heard_advanced=heard_advanced or voice.playing
	check(heard_advanced,"Sound 2.0 was not observed on unmute")
	var active_cut := false
	for i in 4:
		if i==0:
			# Retire one real *playing* stream, not just an idle slot.
			for wait_i in 80:
				if voice.playing: break
				give_audio_thread_time()
				await get_tree().process_frame
		var was_playing := i==0 and voice.playing
		var old_id := garden.get_instance_id()
		hub.hide()
		if was_playing: active_cut=not voice.playing and voice.stream==null
		check(not island.has_node("PorchGarden") and island.get_child_count()==1 and island.get_child(0)==cloud_matte,"stage removed synchronously while its one static matte is retained")
		await nframes(2)
		check(not is_instance_id_valid(old_id),"old menu scene did not release")
		hub.show()
		await nframes(2)
		garden=island.get_node("PorchGarden")
		check(garden.get_instance_id()!=old_id and island.get_child_count()==2 and island.get_child(0)==cloud_matte,"exactly one new menu stage and the same static matte")
		var returned:=get_viewport().gui_get_focus_owner() as Button
		check(returned!=null and returned.text=="New World","keyboard focus restored to visible navigation")
		cycles+=1
	check(active_cut,"retiring an active menu cue must stop and detach its stream immediately")
	check(empty_world_dir(world_dir),"menu created a world save")
	var sensor := $TransportObserver
	check(sensor.get_meta("http")==0 and sensor.get_meta("socket")==0 and sensor.get_meta("dns")==0, "observed managed network activity")
	check(sensor.get_meta("samples")>350 and sensor.get_meta("non_lazy")==0,"world, session, cognition, provider, model readiness or backend lease active")
	var receipt := {"managed_http_started":sensor.get_meta("http"),"managed_socket_connect_started":sensor.get_meta("socket"),"managed_dns_started":sensor.get_meta("dns"),"lazy_state_samples":sensor.get_meta("samples"),"non_lazy_samples":sensor.get_meta("non_lazy"),"test":"real menu idle / one loop / four hide-show cycles","engine":Engine.get_version_info().string,"display":DisplayServer.get_name(),"viewport":str(get_viewport().size),"source_rigs":2,"rig_parts_each":11,"stage":str(stage.size) if is_instance_valid(stage) else "360x228","seen":seen,"max_motion_local_m":travel,"frames_meow_playing":audible,"observed_active_voice_limit":max_active,"cycles":cycles,"active_cue_stopped_on_hide":active_cut,"exclusive_load_modal_paused":true,"reduced_motion_and_mute_passed":still_ok,"sound_2_reached_player":heard_advanced,"failures":errors,"captures":screens}
	print("FRONGLET_PORCH_PROOF ",JSON.stringify(receipt))
	if not evidence.is_empty():
		var f := FileAccess.open(evidence.path_join("porch.json"),FileAccess.WRITE)
		if f:
			f.store_string(JSON.stringify(receipt,"  ")+"\n")
	# In fixed-clock/Headless runs explicitly let the real audio-mixing
	# thread retire the final stream before tearing down the SceneTree.
	hub.hide()
	for _drain in 15:
		OS.delay_msec(7)
		await get_tree().process_frame
	get_tree().quit(0 if errors.is_empty() else 1)

# Exercise the PRODUCT Exit button specifically while audio is playing. With
# --verbose also inspect the engine shutdown diagnostics, which follow this
# marker. A fixture calling SceneTree.quit() directly bypasses the real gate.
func probe_active_exit() -> void:
	if not empty_world_dir(ProjectSettings.globalize_path("user://worlds")):
		push_error("Fresh fixture required");get_tree().quit(2);return
	for _i in 220:
		give_audio_thread_time();await get_tree().process_frame
		var player:=find_child("PorchMew",true,false) as AudioStreamPlayer
		if player==null or not player.playing: continue
		for button in find_children("*","Button",true,false):
			if button.text!="Exit": continue
			button.pressed.emit()
			if player.playing or player.stream!=null:
				push_error("Product Exit did not stop and detach its live stream");get_tree().quit(1);return
			print("FRONGLET_PORCH_ACTIVE_EXIT_OK pressed=true stopped=true")
			var deadline:=Time.get_ticks_msec()+5000
			while Time.get_ticks_msec()<deadline:
				give_audio_thread_time();await get_tree().process_frame
			push_error("Real Exit did not finish");get_tree().quit(1);return
	push_error("No active menu cue during Exit probe");get_tree().quit(1)

# Source/engine checks run headless; raster assertions run only on a drawn frame.
# Kept separate from the timed audio/teardown probe so moving focus can't perturb it.
func probe_layout() -> void:
	if not empty_world_dir(ProjectSettings.globalize_path("user://worlds")):
		push_error("Fresh fixture required");get_tree().quit(2);return
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--porch-output="):
			var path:=arg.trim_prefix("--porch-output=")
			if not path.is_absolute_path() or DirAccess.dir_exists_absolute(path) or DirAccess.make_dir_recursive_absolute(path)!=OK:
				push_error("Use an unused absolute evidence folder");get_tree().quit(2);return
			evidence=path
	await nframes(4)
	var island:=find_child("LivingIsland",true,false) as Control
	if island==null:
		push_error("Actual native menu not mounted");get_tree().quit(2);return
	island.call("Preferences",true,0.0,"2.0")
	var hub:=island.get_parent() as Control
	var by_name:={}
	for node in hub.find_children("*","Button",true,false):
		var b:=node as Button
		if b.text!="": by_name[b.text]=b
		if b.accessibility_name in ["Meadow","Woodland","Tiny island"]: by_name[b.accessibility_name]=b
	var previous_bottom:=0.0
	for name_ in ["New World","Continue","Load Save","Model Setups","Benchmark","Settings","Exit","Meadow","Woodland","Tiny island"]:
		var button:=by_name.get(name_) as Button
		check(button!=null,"missing "+name_)
		if button==null: continue
		var r:=button.get_global_rect()
		check(hub.get_global_rect().encloses(r),name_+" out of bounds")
		check(button.focus_mode==Control.FOCUS_ALL,name_+" unavailable to keyboard")
		if name_ not in ["Meadow","Woodland","Tiny island"]:
			check(r.position.y>=previous_bottom and r.size.y>=46,name_+" overlaps or is short")
			previous_bottom=r.end.y
			var sz:=button.get_theme_font("font").get_string_size(button.text,HORIZONTAL_ALIGNMENT_LEFT,-1,button.get_theme_font_size("font_size"))
			var st:=button.get_theme_stylebox("normal"); var usable:=r.size.x-st.get_margin(SIDE_LEFT)-st.get_margin(SIDE_RIGHT)
			check(sz.x<=usable,name_+" text wider than content")
	var start:=by_name.get("New World") as Button
	var cont:=by_name.get("Continue") as Button
	var load_button:=by_name.get("Load Save") as Button
	if start and cont and load_button:
		check(start.has_focus() and cont.disabled,"empty state initial focus and inactive Continue")
		check(start.get_theme_color("font_color").is_equal_approx(Color("#20374A")),"CTA dark ink")
		check(cont.get_theme_color("font_disabled_color").is_equal_approx(Color("#4B5C69")),"disabled copy remains readable")
		# Godot's generic Tab traversal includes disabled BaseButtons in this engine;
		# it is fine to focus disabled Continue to read its tooltip, but it must not activate.
		var e:=InputEventKey.new();e.keycode=KEY_TAB;e.physical_keycode=KEY_TAB;e.pressed=true
		Input.parse_input_event(e);await nframes(2);var up:=e.duplicate() as InputEventKey;up.pressed=false;Input.parse_input_event(up);await nframes(1)
		var tabbed:=get_viewport().gui_get_focus_owner()
		check(tabbed==cont or tabbed==load_button,"native Tab did not reach next navigation action")
		load_button.grab_focus();await nframes(1)
	var sampled:=0;var pale_blue:=0;var warm_roof:=0;var cta:=0
	var display:=DisplayServer.get_name()
	if display!="headless":
		await RenderingServer.frame_post_draw
		var im:=get_viewport().get_texture().get_image()
		if im==null or im.is_empty(): check(false,"no actual framebuffer")
		else:
			# Bounded grid (at most about 34k samples); test color families, not a byte-perfect hardware golden.
			var step:=maxi(2,roundi(im.get_width()/220.0))
			for y in range(0,im.get_height(),step):
				for x in range(0,im.get_width(),step):
					var p:=im.get_pixel(x,y);sampled+=1
					if p.b8>=190 and p.r8>=120 and p.g8>p.r8+5 and p.b8>p.r8+12:pale_blue+=1
					var u:=float(x)/im.get_width();var v:=float(y)/im.get_height()
					if u>.41 and u<.88 and v>.05 and v<.4 and p.r8>p.g8+32 and p.g8>p.b8+12:warm_roof+=1
					if absi(p.r8-245)<=2 and absi(p.g8-199)<=2 and absi(p.b8-118)<=2:cta+=1
			check(pale_blue>sampled*.45,"blue/cloud surfaces do not dominate actual frame")
			check(warm_roof>sampled*.002,"no warm island roof in actual scene")
			check(cta>sampled*.002 and cta<sampled*.06,"missing or excessive honey CTA")
			await capture("sky-load-focus")
	var receipt:={"engine":Engine.get_version_info().string,"display":display,"framebuffer_measured":sampled>0,"frame_samples":sampled,"pale_blue":pale_blue,"warm_roof":warm_roof,"honey":cta,"viewport":str(get_viewport().get_visible_rect().size),"window":str(DisplayServer.window_get_size()),"captures":screens,"failures":errors}
	print("FRONGLET_PORCH_LAYOUT ",JSON.stringify(receipt))
	if not evidence.is_empty():
		var file:=FileAccess.open(evidence.path_join("layout.json"),FileAccess.WRITE)
		if file: file.store_string(JSON.stringify(receipt,"  ")+"\n")
	hub.hide();await nframes(3);get_tree().quit(0 if errors.is_empty() else 1)
