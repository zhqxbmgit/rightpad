extends RefCounted
## Synthetic checks only. There are no Input.parse_input_event calls.
const Motion := preload("res://motion.gd")
const Recorder := preload("res://recorder.gd")
var lab
var failed := 0
var checks := 0

func check(ok: bool, name: String) -> void:
	checks += 1
	if not ok:
		failed += 1
		printerr("FAILED ", name)

func run(host) -> void:
	lab = host
	check(lab.protected_at(Time.get_ticks_usec()), "guard handshake")
	if lab.run_type == "visual":
		var script := load("res://visual.gd")
		if script and script.can_instantiate():
			var render = script.new()
			await render.run(lab, self)
		check(lab.take >= 4 and lab.recorder == null and checks >= 12, "completed full render suite")
	else:
		angles()
		controls()
		long_trace()
	print("checks=", checks, " failures=", failed)
	if failed == 0:
		lab.write_text("passed", str(checks))
	lab.shutdown(failed)

func angles() -> void:
	var m := Motion.new()
	for k in Motion.SCALES:
		m.configure(Motion.Mode.FREE, k, 4)
		m.resume(1000)
		m.move_by(Vector2(300, -16))
		check(absf(m.yaw - k * 300) < 0.00001 and m.pitch > 0, "gain and sign")
		m.move_by(Vector2(36000, -8000))
		m.move_by(Vector2(0, 2))
		check(m.yaw > 720 and is_equal_approx(m.pitch, 85 - 2 * k), "multiple turns and ordered clamp")
		m.pause(1000000)
		var heading := m.yaw
		m.move_by(Vector2(500, 10))
		m.advance(50000000)
		check(heading == m.yaw and m.elapsed_us == 999000, "pause")
	for sign_dir in [-1.0, 1.0]:
		for s in Motion.SPEEDS:
			for mode in [Motion.Mode.CONTINUOUS, Motion.Mode.INTEGER]:
				m.configure(mode, 0.05, s * sign_dir)
				m.resume(0)
				var largest := 0.0
				for t in [500, 8500, 25200, 1500700, 78000300, 180003500]:
					m.move_by(Vector2(100, 20))
					m.advance(t)
					var expected: float = t / 1e6 * sign_dir * s
					largest = maxf(largest, absf(m.yaw - expected))
				check(largest <= (0.025001 if mode == Motion.Mode.INTEGER else 1e-8) and m.pitch == 0, "time reference")
	m.configure(Motion.Mode.TRACK, 0.05, -4)
	m.resume(0)
	m.advance(90000000)
	check(m.yaw == 0 and is_equal_approx(m.offset(), -5) and is_equal_approx(m.target_position().length(),18), "world orbit across wrap")
	m.move_by(Vector2(-100, 40))
	check(absf(m.separation() - 2) < 0.0001, "angular error")
	m.pause(90000000)
	m.resume(200000000)
	m.advance(201000000)
	check(m.target == -369 and m.elapsed_us == 91000000, "resume clock")

func controls() -> void:
	lab.choose(Motion.Mode.FREE)
	lab.begin()
	var now := Time.get_ticks_usec()
	var raw := InputEventMouseMotion.new()
	raw.relative = Vector2(2, 9)
	raw.screen_relative = Vector2(10, -2)
	lab.mouse_motion(raw, now)
	check(lab.motion.yaw == 0.5 and is_equal_approx(lab.motion.pitch,0.1), "unscaled screen_relative")
	lab.frame(now)
	lab.motion_event(Vector2(4, 0), now)
	check(lab.handle_click(true, now) and not lab.motion.running and lab.page == "pause", "left down pauses")
	check(lab.handle_click(false, now + 300000), "up consumed even after long hold")
	check(not lab.handle_click(true, now + 400000), "next press works")
	lab.begin(true)
	check(is_equal_approx(lab.motion.yaw, 0.7) and lab.motion.running, "resume heading")
	lab.lost_focus()
	check(not lab.motion.running and lab.page == "pause", "focus pause")
	lab.again()
	check(lab.page == "guide" and lab.recorder == null, "restart returns to instructions before capture")
	lab.begin()
	check(lab.motion.yaw == 0 and lab.summary.events == 2 and lab.take == 2, "restart keeps previous")
	lab.complete()
	check(lab.recorder == null and lab.summary.error == "" and lab.page == "result", "finish")

func long_trace() -> void:
	var m := Motion.new()
	m.configure(Motion.Mode.TRACK, 0.05, 4.0)
	var rec := Recorder.new()
	var path: String = lab.folder.path_join("long")
	if not rec.start(path, {"synthetic":true}):
		check(false, "writer startup")
		return
	m.resume(0)
	rec.state("begin", 0, m)
	# 70 seconds at 120 Hz with two independent event timestamps per frame.
	for i in range(1, 8401):
		var t := roundi(i / 120.0 * 1e6)
		for at in [t - 4200, t - 300]:
			m.advance(at)
			m.move_by(Vector2(1, 0))
			rec.sample(at, at, Vector2(1, 0))
		m.advance(t)
		rec.state("frame", t, m, Vector2(2, 0))
		if i % 1200 == 0:
			OS.delay_msec(5)
	m.pause(70000000)
	rec.state("end", 70000000, m)
	var result := rec.finish(m, "synthetic")
	print("trace=", result)
	check(result.error == "" and result.seconds == 70 and result.events == 16800 and result.frames == 8400, "long recording")
	var lines := FileAccess.get_file_as_string(path.path_join("series.csv")).split("\n", false)
	check(lines.size() == 25203, "CSV coverage")
	if lines.size() == 25203:
		var end := lines[-1].split(",")
		check(end[0] == "end" and end[2] == "70000000" and absf(end[6].to_float() - 840.0) < 1e-8 and end[8].to_float() == 285.0, "CSV numeric precision")
		var rows_ok := true
		var last := -1
		for line in lines.slice(1):
			var cols := line.split(",")
			rows_ok = rows_ok and cols.size() == 12 and cols[1].to_int() >= last
			last = cols[1].to_int()
		check(rows_ok, "all rows valid and monotonic")
	var duplicate := Recorder.new()
	check(not duplicate.start(path, {}) and not duplicate.error().is_empty(), "do not overwrite")
	var full := Recorder.new()
	full._pending.resize(Recorder.MAX_QUEUED)
	full._current = [[1]]
	full._flush_batch()
	check(full.error() != "" and full._pending.size() == Recorder.MAX_QUEUED, "queue limit and visible error")
