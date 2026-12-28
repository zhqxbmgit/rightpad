extends RefCounted
## The UI never waits for the disk while steering. The worker owns both files.
## Each sealed batch is immutable; overrun stops recording, never overwrites history.
const BATCH := 256
const Motion := preload("res://motion.gd")
const MAX_QUEUED := 80
const HEADER := "kind,host_us,active_us,frame,dx,dy,yaw_deg,pitch_deg,target_deg,error_right_deg,error_up_deg,angular_gap_deg"
var _guard := Mutex.new()
var _wake := Semaphore.new()
var _worker := Thread.new()
var _pending: Array = []
var _current: Array = []
var _error := ""
var _path := ""
var _closed := false
var frames := 0
var events := 0
var drawn_frames := 0
var _last_drawn := -1
var _last_frame_us := -1
var _held_since_us := -1
var longest_us := 0
var _track_us := 0
var _error_area := 0.0
var _previous_error := 0.0
var _sum_x := 0.0
var _sum_y := 0.0
var _abs_pitch_area := 0.0
var _previous_pitch := 0.0
var _meta: Dictionary

func start(path: String, meta: Dictionary) -> bool:
	_path = path
	_meta = meta.duplicate(true)
	if DirAccess.dir_exists_absolute(path) or DirAccess.make_dir_recursive_absolute(path) != OK:
		_fail("无法新建记录目录")
		return false
	var info := FileAccess.open(path.path_join("conditions.json"), FileAccess.WRITE)
	if info == null:
		_fail("无法写入条件记录")
		return false
	info.store_string(JSON.stringify(_meta, "  "))
	info.flush()
	var ok := info.get_error() == OK
	info.close()
	if not ok or _worker.start(_write) != OK:
		_fail("无法启动后台记录")
		return false
	return true

func _fail(why: String) -> void:
	_guard.lock()
	if _error.is_empty():
		_error = why
	_guard.unlock()

func error() -> String:
	_guard.lock()
	var e := _error
	_guard.unlock()
	return e

func _put(row: Array) -> void:
	if _closed or not _worker.is_started():
		return
	_current.append(row)
	if _current.size() >= BATCH:
		_flush_batch()

func _flush_batch() -> void:
	if _current.is_empty():
		return
	_guard.lock()
	if _pending.size() >= MAX_QUEUED:
		_error = "后台写入拥堵，数据不完整"
	elif _error.is_empty():
		_pending.push_back(_current)
		_wake.post()
	_current = []
	_guard.unlock()

func sample(now: int, active: int, d: Vector2) -> void:
	events += 1
	_sum_x += d.x
	_sum_y += d.y
	_put(["motion", now, active, frames + 1, d.x, d.y, "", "", "", "", "", ""])

func drawn(now: int, active: int) -> void:
	if frames > 0 and _last_drawn != frames:
		_last_drawn = frames
		drawn_frames += 1
		_put(["post_draw", now, active, frames, "", "", "", "", "", "", "", ""])

func state(label: String, now: int, m, delta := Vector2.ZERO) -> void:
	var track: bool = m.mode == Motion.Mode.TRACK
	var gap: float = m.separation() if track else 0.0
	# Zero-order hold of the last simulated view until its successor or pause.
	# This includes time spent off target, never any time inside a menu.
	if track and _held_since_us >= 0:
		var dt := maxi(0, now - _held_since_us)
		_error_area += _previous_error * dt
		_abs_pitch_area += _previous_pitch * dt
		_track_us += dt
	_held_since_us = now if m.running else -1
	_previous_error = gap
	_previous_pitch = absf(m.pitch)
	if label == "frame":
		frames += 1
		if _last_frame_us >= 0:
			longest_us = maxi(longest_us, now - _last_frame_us)
		_last_frame_us = now
	else:
		_last_frame_us = -1
	_put([label, now, m.elapsed_us, frames, delta.x, delta.y, m.yaw, m.pitch,
		m.target if track else "", m.offset() if track else "", -m.pitch if track else "", gap if track else ""])
	if label != "frame":
		_flush_batch()

func finish(m, reason: String) -> Dictionary:
	_flush_batch()
	_closed = true
	if _worker.is_started():
		_guard.lock()
		_pending.push_back(null)
		_guard.unlock()
		_wake.post()
		_worker.wait_to_finish()
	var summary := {"folder":_path, "result":reason, "events":events, "frames":frames, "post_draw":drawn_frames,
		"seconds":m.elapsed_us / 1000000.0, "max_frame_gap_ms":longest_us / 1000.0,
		"dx":_sum_x, "dy":_sum_y, "yaw_deg":m.yaw, "pitch_deg":m.pitch,
		"time_weighted_error_deg":_error_area/_track_us if _track_us > 0 else null,
		"mean_abs_pitch_deg":_abs_pitch_area/_track_us if _track_us > 0 else null,
		"tracking_sample_seconds":_track_us / 1000000.0, "error":error()}
	if error().is_empty():
		var out := FileAccess.open(_path.path_join("summary.json"), FileAccess.WRITE)
		if out:
			out.store_string(JSON.stringify(summary, "  "))
			out.flush()
			if out.get_error() != OK:
				_fail("记录摘要未写完")
			out.close()
		else:
			_fail("记录摘要未保存")
	summary.error = error()
	return summary

func _write() -> void:
	var stream := FileAccess.open(_path.path_join("series.csv"), FileAccess.WRITE)
	if stream == null:
		_fail("无法写入运动记录")
		return
	stream.store_line(HEADER)
	while true:
		_wake.wait()
		_guard.lock()
		var item = _pending.pop_front()
		_guard.unlock()
		if item == null:
			break
		var lines := PackedStringArray()
		for row in item:
			lines.append(",".join(row.map(str)))
		stream.store_line("\n".join(lines))
		stream.flush()
		if stream.get_error() != OK:
			_fail("记录写入失败，数据不完整")
			break
	stream.close()
