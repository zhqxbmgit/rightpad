extends RefCounted
## Move file I/O off the input/rendering thread. The worker can send only a
## NEW frame number from the main loop. An idle finger never stops this clock.
var _thread := Thread.new()
var _mutex := Mutex.new()
var _done := false
var _seq := 0
var _last_ack := -10000000

func start(folder: String, key: String) -> bool:
	return _thread.start(_exchange.bind(folder, key)) == OK

func advance() -> int:
	_mutex.lock()
	_seq += 1
	var stamp := _last_ack
	_mutex.unlock()
	return stamp

func close() -> void:
	_mutex.lock()
	_done = true
	_mutex.unlock()
	if _thread.is_started():
		_thread.wait_to_finish()

func _exchange(folder: String, key: String) -> void:
	var last := -1
	var confirmed := ""
	var fname := folder.path_join("ack")
	while true:
		_mutex.lock()
		var finished := _done
		var current := _seq
		_mutex.unlock()
		if finished:
			return
		if current != last:
			var pulse := FileAccess.open(folder.path_join("pulse"),FileAccess.WRITE)
			if pulse != null:
				pulse.store_string(key + (" ready " if current >= 4 else " boot ") + str(current) + "!")
				pulse.close()
				last = current
		var ack := FileAccess.open(fname, FileAccess.READ)
		if ack != null:
			var msg := ack.get_as_text()
			ack.close()
			if msg != confirmed and msg.begins_with(key+" ready ") and msg.ends_with("!"):
				confirmed = msg
				_mutex.lock()
				_last_ack = Time.get_ticks_usec()
				_mutex.unlock()
		OS.delay_msec(180)
