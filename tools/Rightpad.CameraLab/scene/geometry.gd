extends Node3D
## A few static meshes, with deterministic face lighting. Coordinates in metres.
const UP := Vector3.UP
const SUN := Vector3(-0.57, 0.76, 0.3)
const WATER := -2.28
var vertices := PackedVector3Array()
var colors := PackedColorArray()
var rng := RandomNumberGenerator.new()
var mesh_material := ShaderMaterial.new()

func ring(a: float, r: float, y: float) -> Vector3:
	return Vector3(sin(a) * r, y, -cos(a) * r)

func tangent(a: float) -> Vector3:
	return Vector3(cos(a), 0, sin(a))

func shade(n: Vector3, c: Color) -> Color:
	var s := maxf(0.0, n.dot(SUN))
	return Color(c.r * (0.68 + s * 0.47), c.g * (0.73 + s * 0.39), c.b * (0.81 + s * 0.27))

func faces(a: Vector3, b: Vector3, c: Vector3, tone: Color) -> void:
	vertices.append(a)
	vertices.append(b)
	vertices.append(c)
	colors.append(tone)
	colors.append(tone)
	colors.append(tone)

func tri(a: Vector3, b: Vector3, c: Vector3, tone: Color) -> void:
	faces(a, b, c, shade((b-a).cross(c-a).normalized(), tone))

func quad(a: Vector3, b: Vector3, c: Vector3, d: Vector3, tone: Color) -> void:
	var paint := shade((b-a).cross(c-a).normalized(), tone)
	faces(a, b, c, paint)
	faces(a, c, d, paint)

func box(p: Vector3, size: Vector3, tone: Color, angle := 0.0) -> void:
	var x := tangent(angle)*size.x*0.5
	var y := UP*size.y*0.5
	var z := ring(angle,-size.z*0.5,0)
	quad(p-x-y+z, p+x-y+z, p+x+y+z, p-x+y+z, tone)
	quad(p+x-y-z, p-x-y-z, p-x+y-z, p+x+y-z, tone)
	quad(p+x-y+z, p+x-y-z, p+x+y-z, p+x+y+z, tone)
	quad(p-x-y-z, p-x-y+z, p-x+y+z, p-x+y-z, tone)
	quad(p-x+y+z, p+x+y+z, p+x+y-z, p-x+y-z, tone)
	quad(p+x-y+z, p-x-y+z, p-x-y-z, p+x-y-z, tone)

func tube(a: Vector3, b: Vector3, r: float, end: float, tone: Color, sides := 12, caps := true) -> void:
	var axis := (b-a).normalized()
	var x := axis.cross(Vector3.BACK if absf(axis.z) < 0.94 else UP).normalized()
	var z := x.cross(axis)
	var last := x
	for i in range(1, sides + 1):
		var k := i * TAU / sides
		var v := x * cos(k) + z * sin(k)
		if end == 0.0:
			tri(a+last*r, b, a+v*r, tone)
		else:
			quad(a+last*r, b+last*end, b+v*end, a+v*r, tone)
			if caps:
				tri(b, b+v*end, b+last*end, tone)
		if caps:
			tri(a, a+last*r, a+v*r, tone)
		last = v

func post(p: Vector3, y: float, h: float, r: float, end: float, color: Color, sides := 12) -> void:
	tube(p+UP*y, p+UP*(y+h), r, end, color, sides)

func batch(label: String, reflect := false) -> MeshInstance3D:
	var data := []
	data.resize(Mesh.ARRAY_MAX)
	data[Mesh.ARRAY_VERTEX] = vertices
	data[Mesh.ARRAY_COLOR] = colors
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, data)
	mesh.surface_set_material(0, mesh_material)
	vertices = PackedVector3Array()
	colors = PackedColorArray()
	var obj := MeshInstance3D.new()
	obj.name = label
	obj.mesh = mesh
	obj.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(obj)
	if reflect:
		var mirror := MeshInstance3D.new()
		mirror.mesh = mesh
		mirror.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		mirror.scale = Vector3(1,-1,1)
		mirror.position.y = 2 * WATER
		add_child(mirror)
	return obj
