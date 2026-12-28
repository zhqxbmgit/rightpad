extends Node
## All routes into captured mode pass through begin(). Only the live launcher
## can enter the OS mouse path. Tests use internal calls only.
const Motion := preload("res://motion.gd")
const Recorder := preload("res://recorder.gd")
const TITLES := ["自由运镜", "跟随目标", "理想连续演示", "理想整数演示"]
const PROTECTION_US := 2000000
var motion := Motion.new()
var recorder
var view
var ui
var run_type := ""
var folder := ""
var _guard := preload("res://heartbeat.gd").new()
var _confirmed := -10000000
var _born := 0
var _initialized := false
var _closing := false
var _disk_notice := ""
var _eat_release := false
var _menu_until := -1
var _delta := Vector2.ZERO
var page := "home"
var reason := ""
var choice := Motion.Mode.FREE
var gain := 1
var speed := 1
var direction := 1
var take := 0
var summary := {}
var _test
var lesson := -1
var safety_pass := 0
var segment_start := 0
var safety_x := 0.0
var safety_hint := ""
var _segment_time := 0
var calibration := preload("res://calibration.gd").new()
var trial_tenths := 0

func _ready() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 3 or args[0] not in ["live", "smoke", "stall", "visual"] or args[2].length() != 32 or not args[1].is_absolute_path() or not DirAccess.dir_exists_absolute(args[1]):
		printerr("Please start with Rightpad.CameraLab.exe")
		set_process(false)
		get_tree().quit(2)
		return
	run_type = args[0]
	folder = args[1].replace("\\", "/")
	_born = Time.get_ticks_usec()
	if not _guard.start(folder, args[2]):
		shutdown(3)
		return
	get_tree().auto_accept_quit = false
	Input.use_accumulated_input = false
	if run_type == "live":
		get_window().focus_exited.connect(lost_focus)
		get_window().mode = Window.MODE_FULLSCREEN
	if run_type in ["visual", "live"]:
		RenderingServer.frame_post_draw.connect(_post_draw)
		view = load("res://lake.gd").new()
		add_child(view)
		ui = load("res://interface.gd").new()
		add_child(ui)
		ui.setup(self)
		calibration.setup(self)
		if run_type == "live" and FileAccess.file_exists(folder.path_join("follow-tenths")):
			start_follow_trial(FileAccess.get_file_as_string(folder.path_join("follow-tenths")).to_int())
		elif run_type == "live" and FileAccess.file_exists(folder.path_join("safety")):
			teach(0)
		elif run_type == "live" and FileAccess.file_exists(folder.path_join("calibrate")):
			calibration.open()
		elif run_type == "live" and FileAccess.file_exists(folder.path_join("walkthrough")):
			teach(1)
		else:
			show_page("home")

func write_text(file: String, content: String) -> bool:
	var f := FileAccess.open(folder.path_join(file), FileAccess.WRITE)
	if f == null:
		return false
	f.store_string(content)
	f.close()
	return true

func _post_draw() -> void:
	if motion.running and recorder != null:
		recorder.drawn(Time.get_ticks_usec(), motion.elapsed_us)

func protected_at(now: int) -> bool:
	return now - _confirmed < PROTECTION_US

func _process(_dt: float) -> void:
	if _closing:
		return
	if run_type in ["live","visual"] and (view == null or ui == null or view.camera == null or ui.root == null):
		shutdown(6)
		return
	var now := Time.get_ticks_usec()
	_confirmed = _guard.advance()
	if not protected_at(now):
		if motion.running:
			pause("guard", now)
		if now - maxi(_born, _confirmed) > 8000000:
			shutdown(4)
		return
	if not _initialized:
		_initialized = true
		if run_type == "stall":
			OS.delay_msec(7000)
			shutdown(5)
			return
		if run_type != "live":
			_test = load("res://tests.gd").new()
			_test.run(self)
			return
	if motion.running:
		if run_type == "live" and (not get_window().has_focus() or Input.mouse_mode != Input.MOUSE_MODE_CAPTURED):
			lost_focus()
		elif recorder != null and not recorder.error().is_empty():
			pause("disk", now)
		elif lesson == 0 and now - _segment_time >= 45000000:
			pause("timeout",now)
		else:
			frame(now)
	elif page == "pause" and recorder != null and _disk_notice != recorder.error():
		_disk_notice = recorder.error()
		show_page("pause")

func _input(event: InputEvent) -> void:
	if run_type != "live" or _closing:
		return
	var now := Time.get_ticks_usec()
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		if handle_click(event.pressed, now):
			get_viewport().set_input_as_handled()
	elif motion.running and event is InputEventMouseMotion:
		if get_window().has_focus() and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
			mouse_motion(event, now)
		get_viewport().set_input_as_handled()
	elif event.is_action_pressed("ui_cancel") and motion.running:
		pause("user", now)
		get_viewport().set_input_as_handled()

func handle_click(pressed: bool, now: int) -> bool:
	if motion.running:
		if pressed:
			_eat_release = true
			pause("user", now)
		return true
	# Consume the paired up event, including a long hold. A fresh down can
	# recover if the OS dropped that release during a focus change.
	if _eat_release or now < _menu_until:
		if not pressed:
			_eat_release = false
		elif now >= _menu_until:
			_eat_release = false
			return false
		return true
	return false

func lost_focus() -> void:
	if motion.running:
		pause("focus", Time.get_ticks_usec())

func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST and run_type == "live":
		shutdown()
	if what == NOTIFICATION_APPLICATION_FOCUS_OUT and run_type == "live":
		lost_focus()

func _release_pointer() -> void:
	if run_type == "live" and Input.mouse_mode != Input.MOUSE_MODE_VISIBLE:
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE

func _exit_tree() -> void:
	_release_pointer()
	if recorder != null:
		save("tree_exit")
	_guard.close()

func show_page(next: String) -> void:
	page = next
	if view:
		if next in ["home", "guide","lesson","done","cal_intro","cal_done"]:
			view.preview()
		else:
			view.pose(motion)
	if ui:
		ui.display()

func choose(kind: int) -> void:
	trial_tenths = 0
	lesson = -1
	choice = kind
	reason = ""
	show_page("guide")

func conditions() -> Dictionary:
	return {"run":run_type, "scene":"lake-01", "mode":TITLES[choice], "mode_id":choice,"lesson":lesson,
		"start_local":Time.get_datetime_string_from_system(), "godot":Engine.get_version_info().string,
		"rendering":RenderingServer.get_current_rendering_method(),
		"driver":RenderingServer.get_current_rendering_driver_name(),
		"size_px":[get_window().size.x, get_window().size.y],
		"video_adapter":RenderingServer.get_video_adapter_name(),
		"horizontal_fov_deg":90.0, "pitch_limit":Motion.PITCH_LIMIT,
		"calibration":calibration.active,"initial_yaw":motion.yaw,"initial_pitch":motion.pitch,
		"msaa":get_viewport().msaa_3d, "vsync":DisplayServer.window_get_vsync_mode(),
		"accumulated":Input.use_accumulated_input, "clock":"Time.get_ticks_usec at scene dispatch",
		"degrees_per_count":motion.scale if choice != Motion.Mode.CONTINUOUS else null,
		"rate_deg_s":motion.rate if choice != Motion.Mode.FREE else null,
		"lead_deg":motion.target if choice == Motion.Mode.TRACK else null,
		"input":"screen_relative" if run_type == "live" and choice <= 1 else "none or synthetic"}

func begin(resuming := false) -> void:
	var now := Time.get_ticks_usec()
	if _closing or motion.running or not protected_at(now):
		return
	if run_type == "live" and (not get_window().has_focus() or _eat_release or now < _menu_until):
		return
	if resuming and (recorder == null or not recorder.error().is_empty()):
		return
	if not resuming:
		if recorder != null:
			save("restart")
			if not summary.error.is_empty():
				show_page("result")
				return
		var scale_deg: float = trial_tenths * 0.005 if trial_tenths and lesson == 4 else calibration.scale_for(gain)
		motion.configure(choice, scale_deg, Motion.SPEEDS[speed] * direction)
		if calibration.active and calibration.keep_view:
			motion.yaw = calibration.yaw
			motion.pitch = calibration.pitch
		_disk_notice = ""
		take += 1
		recorder = Recorder.new()
		if not recorder.start(folder.path_join("take-%03d" % take), conditions()):
			reason = recorder.error()
			recorder = null
			show_page("cal_adjust" if calibration.active else "guide")
			return
	reason = ""
	_delta = Vector2.ZERO
	segment_start = recorder.events
	safety_x = 0.0
	show_page("run")
	now = Time.get_ticks_usec()
	if run_type == "live":
		if not protected_at(now) or not get_window().has_focus():
			reason = "保护或焦点未就绪"
			if calibration.active:
				save("unavailable")
				show_page("cal_adjust")
			else:
				show_page("pause")
			return
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	_segment_time = now
	motion.resume(now)
	recorder.state("resume" if resuming else "begin", now, motion)

func mouse_motion(event: InputEventMouseMotion, now: int) -> void:
	motion_event(event.screen_relative, now)

func motion_event(d: Vector2, now: int) -> void:
	if not motion.running or choice > Motion.Mode.TRACK or d == Vector2.ZERO:
		return
	motion.advance(now)
	motion.move_by(d)
	if lesson == 0:
		safety_x += d.x
	_delta += d
	recorder.sample(now, motion.elapsed_us, d)

func frame(now: int) -> void:
	motion.advance(now)
	if view:
		view.pose(motion)
	if recorder:
		recorder.state("frame", now, motion, _delta)
	_delta = Vector2.ZERO

func pause(why: String, now: int) -> void:
	if not motion.running:
		return
	motion.pause(now)
	_release_pointer()
	_menu_until = now + 220000
	reason = {"user":"轻点暂停", "focus":"窗口失去焦点，已暂停", "guard":"保护暂时没有响应", "disk":"数据写入异常"}.get(why, why)
	recorder.state("pause_" + why, now, motion, _delta)
	if lesson == 0:
		var moved := safety_x > 0 if safety_pass == 0 else safety_x < 0
		if why == "user" and recorder.events > segment_start and moved:
			safety_pass = mini(safety_pass+1,2)
			safety_hint = ""
		else:
			safety_hint = "已自动暂停" if why == "timeout" else reason
			if why == "user":
				safety_hint = "还没检测到指定方向的移动"
	_delta = Vector2.ZERO
	if calibration.active:
		save("calibration")
		calibration.after_trial(why)
	else:
		show_page("pause")

func save(why := "finish") -> void:
	if motion.running:
		pause("user", Time.get_ticks_usec())
	if recorder != null:
		recorder.state("end_" + why, Time.get_ticks_usec(), motion)
		summary = recorder.finish(motion, why)
		recorder = null

func complete() -> void:
	save()
	show_page("result")

func again() -> void:
	save("restart")
	if summary.error.is_empty():
		if lesson >= 0:
			teach(lesson)
		else:
			choose(choice)
	else:
		show_page("result")

func start_follow_trial(tenths: int) -> void:
	if tenths < 5 or tenths > 200:
		shutdown(2)
		return
	trial_tenths = tenths
	teach(4)

func teach(step: int) -> void:
	lesson = step
	reason = ""
	safety_pass = 0
	safety_hint = ""
	if step == 5:
		show_page("done")
		return
	choice = [0,2,3,0,1][step]
	gain = 3 if step > 0 and calibration.saved > 0 else 1
	speed = 1
	direction = 1
	show_page("lesson")

func passed_safety() -> void:
	if lesson != 0 or safety_pass != 2 or motion.running:
		return
	save("safety")
	if not summary.error.is_empty():
		show_page("result")
		return
	if run_type == "live":
		if not write_text("next","ok"):
			shutdown(9)
			return
		shutdown()
	else:
		teach(1)

func response(answer: String) -> void:
	if not write_text("take-%03d/feedback.txt" % take, answer):
		summary.error = "感受未保存"
		show_page("result")
		return
	teach(lesson+1)

func shutdown(code := 0) -> void:
	if _closing:
		return
	_closing = true
	_release_pointer()
	save("exit")
	if not summary.is_empty() and not summary.error.is_empty():
		code = 9
	get_tree().quit(code)
