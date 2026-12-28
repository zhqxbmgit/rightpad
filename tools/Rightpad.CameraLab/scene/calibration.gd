extends RefCounted
## Tenths of the original 0.05°/count. One immutable scale per recorded trial.
const Motion := preload("res://motion.gd")
const PRESETS := [10,15,20,30,40,50,60,80,100,120]
const MINIMUM := 5
const MAXIMUM := 200
var saved := 0
var draft := 20
var tested := 0
var active := false
var yaw := 0.0
var pitch := 0.0
var keep_view := false
var archive := ""
var note := ""
var attempt := 0
var _host: WeakRef

func setup(host) -> void:
	_host = weakref(host)
	var parent: String = host.folder
	if host.run_type == "live":
		if parent.get_file() == "experience":
			parent = parent.get_base_dir()
		parent = parent.get_base_dir()
	archive = parent.path_join("calibrations")
	saved = read_saved()
	if saved > 0:
		host.gain = 3

func read_saved() -> int:
	if not DirAccess.dir_exists_absolute(archive):
		return 0
	var names := DirAccess.get_files_at(archive)
	names.sort()
	names.reverse()
	for name in names:
		if not name.begins_with("speed-") or not name.ends_with(".json"):
			continue
		var data = JSON.parse_string(FileAccess.get_file_as_string(archive.path_join(name)))
		if data is Dictionary and data.get("schema") == 1 and typeof(data.get("tenths")) in [TYPE_INT,TYPE_FLOAT]:
			var value := int(data.tenths)
			if value >= MINIMUM and value <= MAXIMUM and value == data.tenths:
				return value
	return 0

func scale_for(index: int) -> float:
	if active:
		return draft * 0.005
	if index == 3 and saved:
		return saved * 0.005
	return Motion.SCALES[clampi(index,0,2)]

func times(value: int) -> String:
	return ("%.1f" % (value/10.0)).trim_suffix(".0") + " 倍"

func open() -> void:
	var lab = _host.get_ref()
	if lab.motion.running or lab.recorder != null:
		return
	lab.lesson = -1
	lab.choice = Motion.Mode.FREE
	lab.reason = ""
	active = true
	draft = saved if saved else 20
	tested = 0
	attempt = 0
	note = ""
	keep_view = false
	lab.show_page("cal_intro")

func adjust(value: int) -> void:
	var lab = _host.get_ref()
	if not active or lab.motion.running:
		return
	draft = clampi(value, MINIMUM, MAXIMUM)
	note = ""
	lab.reason = ""
	if draft == MAXIMUM:
		note = "已经到 20 倍上限。先小幅轻滑，注意转动幅度。"
	elif draft == MINIMUM:
		note = "已经到 0.5 倍下限。"
	lab.show_page("cal_adjust")

func trial(forward := false) -> void:
	var lab = _host.get_ref()
	if not active or lab.motion.running or lab.recorder != null:
		return
	keep_view = attempt > 0 and not forward
	note = ""
	lab.begin()

func after_trial(why: String) -> void:
	var lab = _host.get_ref()
	attempt += 1
	yaw = lab.motion.yaw
	pitch = lab.motion.pitch
	tested = 0
	if not lab.summary.error.is_empty():
		note = lab.summary.error
	elif lab.summary.events == 0:
		note = "没有检测到移动。再试一次，先滑动再轻点。"
	elif why != "user":
		note = lab.reason + "。请重新试转，轻点暂停后再确认。"
	else:
		tested = draft
	lab.reason = ""
	lab.show_page("cal_adjust")

func can_confirm() -> bool:
	return active and tested != 0 and draft == tested and not _host.get_ref().motion.running

func confirm() -> void:
	if not can_confirm():
		return
	var lab = _host.get_ref()
	var stamp := Time.get_datetime_string_from_system()
	var data := {"schema":1,"tenths":draft,"multiplier":draft/10.0,"degrees_per_count":draft*0.005,
		"saved_local":stamp,"source_take":lab.summary.folder,"horizontal_fov_deg":90.0}
	var file := "speed-%d-%d.json" % [int(Time.get_unix_time_from_system()*1000000), OS.get_process_id()]
	var dest := archive.path_join(file)
	if DirAccess.make_dir_recursive_absolute(archive) == OK and not FileAccess.file_exists(dest):
		var f := FileAccess.open(dest+".tmp",FileAccess.WRITE)
		if f:
			f.store_string(JSON.stringify(data,"  "))
			f.flush()
			var valid := f.get_error() == OK
			f.close()
			if valid and FileAccess.get_file_as_string(dest+".tmp") == JSON.stringify(data,"  ") and DirAccess.rename_absolute(dest+".tmp",dest) == OK:
				saved = draft
				lab.gain = 3
				active = false
				lab.show_page("cal_done")
				return
	note = "保存失败。原设置未变，请重试或退出。"
	lab.show_page("cal_adjust")

func home() -> void:
	var lab = _host.get_ref()
	if not lab.motion.running:
		active = false
		lab.show_page("home")
