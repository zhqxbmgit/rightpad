extends RefCounted
## Pure camera model. Godot and Windows coordinates are positive right/down.
## yaw is positive to the right; pitch is positive up. Units are degrees.
enum Mode { FREE, TRACK, CONTINUOUS, INTEGER }
const SPEEDS := [2.0, 4.0, 8.0]
const SCALES := [0.025, 0.05, 0.10]
const PITCH_LIMIT := 85.0
const TARGET_OFFSET := 5.0
var mode: int
var scale: float
var rate: float
var yaw := 0.0
var pitch := 0.0
var target := 0.0
var elapsed_us := 0
var running := false
var _origin_us := 0

func configure(kind: int, degrees_per_unit: float, signed_speed: float) -> void:
	mode = kind
	scale = degrees_per_unit
	rate = signed_speed
	yaw = 0.0
	pitch = 0.0
	elapsed_us = 0
	target = TARGET_OFFSET * signf(rate) if mode == Mode.TRACK else 0.0
	running = false

func resume(now: int) -> void:
	if not running:
		_origin_us = now - elapsed_us
		running = true

func advance(now: int) -> void:
	if not running:
		return
	elapsed_us = maxi(elapsed_us, now - _origin_us)
	var travel := rate * (elapsed_us / 1000000.0)
	match mode:
		Mode.TRACK:
			target = TARGET_OFFSET * signf(rate) + travel
		Mode.CONTINUOUS:
			yaw = travel
		Mode.INTEGER:
			yaw = roundf(travel / scale) * scale

func pause(now: int) -> void:
	advance(now)
	running = false

func move_by(d: Vector2) -> void:
	if running and mode in [Mode.FREE, Mode.TRACK]:
		yaw += d.x * scale
		pitch = clampf(pitch - d.y * scale, -PITCH_LIMIT, PITCH_LIMIT)

func offset() -> float:
	return wrapf(target - yaw, -180.0, 180.0)

func separation() -> float:
	return rad_to_deg(acos(clampf(cos(deg_to_rad(pitch)) * cos(deg_to_rad(offset())), -1.0, 1.0)))

func target_position() -> Vector3:
	var angle := deg_to_rad(fmod(target, 360.0))
	return Vector3(sin(angle) * 18.0, 0.0, -cos(angle) * 18.0)
