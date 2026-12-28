extends RefCounted
var app
var test

# Deliver synthetic clicks to Godot's local UI tree only, never to the desktop.
func click_at(x: float, y: float) -> void:
	for down in [true,false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.button_mask = MOUSE_BUTTON_MASK_LEFT if down else 0
		event.pressed = down
		event.position = Vector2(x,y)
		event.global_position = event.position
		app.get_viewport().push_input(event,true)

func shot(name: String) -> void:
	for i in 3:
		await app.get_tree().process_frame
	await RenderingServer.frame_post_draw
	var img: Image = app.get_viewport().get_texture().get_image()
	var ok := img.save_png(app.folder.path_join(name+".png")) == OK
	var sky := img.get_pixel(img.get_width()*3/4,img.get_height()/9)
	var lake := img.get_pixel(img.get_width()*3/4,img.get_height()*3/5)
	test.check(ok and img.get_width() >= 1280 and sky != lake, name+" rendered")
	print("shot ", name," ", img.get_size())

func run(host, suite) -> void:
	app = host
	test = suite
	print("visual ", app.get_window().size," ",RenderingServer.get_video_adapter_name())
	test.check(not Input.use_accumulated_input and app.view.camera.fov == 90.0,"fixed input and horizontal field of view")
	verify_clearance()
	await shot("home")
	click_at(324,372)
	test.check(app.page == "guide" and app.choice == 1, "follow button by left click")
	click_at(213,470)
	test.check(app.direction == -1, "left direction by click")
	click_at(414,470)
	test.check(app.direction == 1, "right direction by click")
	await shot("guide")
	click_at(362,648)
	test.check(app.motion.running,"start by click")
	await shot("tracking")
	var camera: Camera3D = app.view.camera
	var ndc := camera.unproject_position(app.view.drone.position)
	var size: Vector2 = app.get_viewport().get_visible_rect().size
	test.check(ndc.x > size.x * .5 and absf(ndc.y - size.y*.5) < .1, "target right of centre")
	test.check(absf(ndc.x-size.x*.5*(1+tan(deg_to_rad(app.motion.target)))) < 0.05, "horizontal projection")
	test.check(app.handle_click(true,Time.get_ticks_usec()) and app.handle_click(false,Time.get_ticks_usec()), "pause consumes press and release")
	await shot("pause")
	click_at(280,430)
	test.check(app.motion.running, "resume by click")
	app.lost_focus()
	test.check(app.page == "pause", "focus stops")
	click_at(388,514)
	test.check(app.page == "result" and app.recorder == null,"finish by click")
	await shot("result")
	app.choose(0)
	app.begin()
	await shot("free")
	app.motion_event(Vector2(2700.0,0.0),Time.get_ticks_usec())
	await shot("turn")
	app.complete()
	app.choose(3)
	app.begin()
	await shot("integer")
	app.complete()
	app.choose(2)
	app.begin()
	await shot("continuous")
	app.complete()
	var original: Rect2 = app.get_viewport().get_visible_rect()
	app.get_window().size = Vector2i(3840,2160)
	for i in 16:
		await RenderingServer.frame_post_draw
	var actual: Vector2i = app.get_viewport().get_texture().get_image().get_size()
	print("benchmark readback ", actual, " window ",DisplayServer.window_get_size()," canvas ",original," -> ",app.get_viewport().get_visible_rect())
	test.check(actual == Vector2i(3840,2160) and actual == DisplayServer.window_get_size(), "4K readback")
	var perf := {"width":actual.x,"height":actual.y,"source":"isolated frame_post_draw intervals, not display"}
	for pass_name in ["off","on","on_repeat","off_repeat"]:
		perf[pass_name] = await sweep(pass_name.begins_with("on"))
	test.check(app.write_text("timing.json",JSON.stringify(perf,"  ")), "timing file")
	if FileAccess.file_exists(app.folder.path_join("endurance")):
		await endurance()
	app.get_window().size = Vector2i(1920,1080)
	for i in 6:
		await RenderingServer.frame_post_draw
	await walkthrough()
	await calibration_check()
	app.start_follow_trial(18)
	await shot("follow_trial")
	click_at(320,648)
	await RenderingServer.frame_post_draw
	app.motion_event(Vector2(100,0),Time.get_ticks_usec())
	test.check(app.motion.mode==1 and app.motion.rate==4 and is_equal_approx(app.motion.yaw,9.0),"temporary 1.8x tracking")
	app.handle_click(true,Time.get_ticks_usec())
	app.handle_click(false,Time.get_ticks_usec())
	await RenderingServer.frame_post_draw
	click_at(345,445)
	await RenderingServer.frame_post_draw
	click_at(325,395)
	test.check(app.page=="done" and app.calibration.read_saved()==31 and app.recorder==null,"trial leaves calibration unchanged")

func calibration_check() -> void:
	var cal = app.calibration
	app.lesson = -1
	app.show_page("home")
	await RenderingServer.frame_post_draw
	click_at(354,641)
	await shot("calibrate")
	test.check(app.page=="cal_intro" and cal.draft==20, "calibration entry")
	click_at(430,645)
	await RenderingServer.frame_post_draw
	test.check(app.motion.running and app.motion.scale==.1, "try 2x")
	app.motion_event(Vector2(300,-20),Time.get_ticks_usec())
	await shot("cal_run")
	app.handle_click(true,Time.get_ticks_usec())
	app.handle_click(false,Time.get_ticks_usec())
	await shot("cal_pause")
	test.check(app.page=="cal_adjust" and cal.can_confirm() and app.recorder==null,"safe tuning screen")
	click_at(414,281)
	click_at(372,416)
	test.check(cal.draft==31 and not cal.can_confirm() and cal.saved==0,"coarse plus fine adjustment")
	await shot("cal_draft")
	click_at(180,550)
	await RenderingServer.frame_post_draw
	test.check(is_equal_approx(app.motion.yaw,30) and is_equal_approx(app.motion.pitch,2),"carry view across changes")
	app.motion_event(Vector2(100,-100),Time.get_ticks_usec())
	test.check(is_equal_approx(app.motion.yaw,45.5) and is_equal_approx(app.motion.pitch,17.5),"new scale only on new input")
	app.lost_focus()
	test.check(not cal.can_confirm() and app.page=="cal_adjust","focus cannot confirm")
	await RenderingServer.frame_post_draw
	click_at(424,557)
	await RenderingServer.frame_post_draw
	test.check(app.motion.yaw==0 and app.motion.pitch==0,"explicit reset")
	app.motion_event(Vector2(50,0),Time.get_ticks_usec())
	app.handle_click(true,Time.get_ticks_usec())
	app.handle_click(false,Time.get_ticks_usec())
	await RenderingServer.frame_post_draw
	click_at(397,641)
	await shot("cal_done")
	test.check(app.page=="cal_done" and cal.saved==31 and cal.read_saved()==31,"confirm persisted")
	test.check(app.gain==3 and is_equal_approx(cal.scale_for(app.gain),.155),"saved value selected")
	app.teach(0)
	test.check(app.gain==1, "safety always at original speed")
	app.teach(4)
	test.check(app.gain==3 and app.speed==1,"calibrated follow still at 4 degrees/sec")
	cal.open()
	cal.adjust(0)
	test.check(cal.draft==5, "lower bound")
	cal.adjust(202)
	test.check(cal.draft==200, "upper bound")
	cal.home()
	test.check(cal.read_saved()==31 and cal.saved==31 and not cal.active,"cancel preserves saved")

func walkthrough() -> void:
	app.teach(0)
	await shot("safety")
	click_at(380,644)
	await shot("cue")
	for sign_dir in [1,-1]:
		app.motion_event(Vector2(sign_dir*5,0),Time.get_ticks_usec())
		await RenderingServer.frame_post_draw
		app.handle_click(true,Time.get_ticks_usec())
		app.handle_click(false,Time.get_ticks_usec())
		test.check(app.page=="pause" and app.safety_pass==(1 if sign_dir==1 else 2),"guided pause")
		await RenderingServer.frame_post_draw
		click_at(320,490)
	for step in range(1,5):
		test.check(app.lesson == step and app.page=="lesson","guided intro")
		await RenderingServer.frame_post_draw
		click_at(325,649)
		await RenderingServer.frame_post_draw
		test.check(app.motion.running, "guided start")
		app.handle_click(true,Time.get_ticks_usec())
		app.handle_click(false,Time.get_ticks_usec())
		await RenderingServer.frame_post_draw
		click_at(350,449)
		await RenderingServer.frame_post_draw
		test.check(app.page=="result","guided feedback")
		click_at(354,564)
	test.check(app.page=="done" and app.recorder==null,"guided completion")

func verify_clearance() -> void:
	# Conservative horizontal bound for every triangle intersecting the entire
	# height of the drone. Include the near rim, shore, masts and village.
	var nearest := 1000.0
	for id in ["Ridges","Shore","Deck"]:
		var mesh: ArrayMesh = app.view.get_node(id).mesh
		var points: PackedVector3Array = mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
		for i in range(0,points.size(),3):
			var a := points[i]
			var b := points[i+1]
			var c := points[i+2]
			if maxf(maxf(a.y,b.y),c.y) < -.33 or minf(minf(a.y,b.y),c.y) > .33:
				continue
			# The minimum projection on this triangle's horizontal radial
			# axis is a lower bound on every point's distance to the orbit axis.
			var middle := a+b+c
			var axis := Vector3(middle.x,0,middle.z).normalized()
			nearest = minf(nearest,minf(minf(axis.dot(a),axis.dot(b)),axis.dot(c)))
	print("minimum obstacle clearance radius bound ",nearest)
	test.check(nearest>18.7,"full 360 degree line of sight")

func endurance() -> void:
	app.choose(1)
	app.begin()
	var start := Time.get_ticks_usec()
	var sent := 0
	var event := InputEventMouseMotion.new()
	var worst := 0.0
	while app.motion.running:
		await app.get_tree().process_frame
		var t := Time.get_ticks_usec()
		var due := 100 + roundi((t-start)*.000080)
		if due != sent:
			event.screen_relative = Vector2(due-sent,0)
			app.mouse_motion(event,t)
			sent = due
		await RenderingServer.frame_post_draw
		worst = maxf(worst,app.motion.separation())
		if app.motion.elapsed_us >= 90000000:
			break
	app.complete()
	var s: Dictionary = app.summary
	print("90s orbit ", s, " worst_gap_deg=",worst)
	test.check(s.error == "" and s.seconds>=90 and s.dx==sent and s.post_draw==s.frames,"90 s frame coverage")
	test.check(worst < 0.1 and s.yaw_deg >= 365,"integer 4 deg/s follow")

func sweep(record: bool) -> Dictionary:
	app.choose(0)
	if record:
		app.begin()
	else:
		app.motion.configure(0,.05,4)
		app.motion.resume(Time.get_ticks_usec())
		app.show_page("run")
	for i in 32:
		await RenderingServer.frame_post_draw
	var gaps := PackedInt64Array()
	var last := Time.get_ticks_usec()
	var over := 0
	var streak := 0
	var longest := 0
	for i in 360:
		await app.get_tree().process_frame
		for sample in 2:
			if record:
				app.motion_event(Vector2(10,0),Time.get_ticks_usec())
			else:
				app.motion.move_by(Vector2(10,0))
		await RenderingServer.frame_post_draw
		var now := Time.get_ticks_usec()
		gaps.append(now - last)
		if now-last > 8333:
			streak += 1
			over += 1
			longest = maxi(streak,longest)
		else:
			streak = 0
		last = now
	test.check(is_equal_approx(app.motion.yaw,360),"full rotation")
	if record:
		app.complete()
		test.check(app.summary.error.is_empty() and app.summary.events == 720,"recorded entire sweep")
	else:
		app.motion.pause(last)
	var raw := Array(gaps)
	gaps.sort()
	var stats := {"p50_us":gaps[179],"p95_us":gaps[341],"p99_us":gaps[356],"max_us":gaps[359],
		"over_8333_us":over,"longest_run":longest}
	print("recording=",record," ",stats)
	stats.samples_us = raw
	return stats
