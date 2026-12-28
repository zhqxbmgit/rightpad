extends "res://geometry.gd"
## Fixed camera point at the centre of the lake. No animation clock, camera lag
## or follow code here: the motion model is the only source of angles.
const Motion := preload("res://motion.gd")
const IRON := Color("364354")
const RIM := Color("83919b")
const WOOD := Color("ac6634")
const STONE := Color("c0b9ab")
const CREAM := Color("ffefcb")
const RED := Color("ce5034")
const DARK := Color("243449")
const GOLD := Color("f5b85d")
var camera: Camera3D
var drone: MeshInstance3D
var terrain := FastNoiseLite.new()

func _ready() -> void:
	rng.seed = 9173
	terrain.seed = 123
	terrain.frequency = 0.006
	terrain.fractal_octaves = 5
	mesh_material.shader = preload("res://land.gdshader")
	camera = Camera3D.new()
	camera.keep_aspect = Camera3D.KEEP_WIDTH
	camera.fov = 90.0
	camera.near = 0.12
	camera.far = 910.0
	add_child(camera)
	camera.current = true
	var env := Environment.new()
	env.background_mode = Environment.BG_SKY
	env.sky = Sky.new()
	var sm := ShaderMaterial.new()
	sm.shader = preload("res://sky.gdshader")
	env.sky.sky_material = sm
	camera.environment = env
	mountains()
	shore()
	village()
	batch("Shore", true)
	lake_surface()
	deck()
	batch("Deck")
	beacon()
	preview()

func preview() -> void:
	drone.visible = false
	camera.rotation = Vector3(deg_to_rad(0.5), deg_to_rad(53), 0)

func pose(m) -> void:
	camera.rotation = Vector3(deg_to_rad(m.pitch), -deg_to_rad(fmod(m.yaw,360.0)), 0.0)
	drone.visible = m.mode == Motion.Mode.TRACK
	if drone.visible:
		drone.position = m.target_position()
		drone.rotation.y = -deg_to_rad(fmod(m.target, 360.0))

func mountains() -> void:
	for layer in 3:
		var radius: float = [405.0, 215.0, 122.0][layer]
		var color: Color = [Color("617898"), Color("3e686e"), Color("416957")][layer]
		var slices := 640 if layer < 2 else 300
		var last := PackedVector3Array()
		for i in range(slices+1):
			var a := TAU*(i % slices)/slices
			var direction := ring(a, radius, 0.0)
			var noise := terrain.get_noise_2d(direction.x, direction.z)
			var hi: float = (0.245 + noise*.118 + .048*sin(a*6.0-1.5) + .018*cos(a*13.0)) * [1.0,0.72,0.46][layer]
			var ridge := PackedVector3Array()
			for j in 9:
				var f := j / 8.0
				var r := radius * (0.66+f*0.41+terrain.get_noise_2d(direction.x*3.0+f*50, direction.z*3.0+f*54.0)*0.11)
				var y: float = WATER-0.8 + radius * maxf(hi, 0.025) * (f + 0.046*terrain.get_noise_2d(r*5.0, direction.x*8.0))
				var point := ring(a,r,y)
				ridge.append(point)
				if i and j:
					var paint := color
					if layer == 0:
						var snow := smoothstep(.211, .259, y/radius + 0.064*terrain.get_noise_2d(point.x*7,point.z*9))
						paint = paint.lerp(Color("fcffff"), snow)
					else:
						paint = paint.lerp(Color("97a07e"), maxf(0.0,noise*0.51 + 0.22*f))
					tri(last[j-1], ridge[j-1], point, paint)
					tri(last[j-1], point, last[j], paint)
			last = ridge
	batch("Ridges", true)

func pine(p: Vector3, h: float, distant := false) -> void:
	var bark := Color("624f41")
	var leaves := Color("16423a").lerp(Color("789042"), rng.randf_range(0.0,0.88))
	if distant:
		tube(p, p+UP*h, h*.181, 0, leaves, 5, false)
		return
	post(p, 0, h*.48, h*.035, h*.022, bark, 6)
	for i in 5:
		var start := (0.12 + i*0.16)*h
		var width := h*(.199-i*.029)
		var apex := p+UP*minf(h,start+h*.35)
		var first := p+ring(0,width,start)
		var prev := first
		for j in range(1,13):
			var a := j*TAU/12
			var next := p+ring(a,width*(1-.19*(j%2)),start+h*.04*(j%2)) if j<12 else first
			tri(prev,next,apex,leaves.lightened(.023*i))
			tri(next,prev,p+UP*start,leaves.darkened(.2))
			prev = next

func rock(p: Vector3, r: float) -> void:
	var color := Color("817f7a").lerp(Color("d6c7ac"),rng.randf())
	var ht := r * rng.randf_range(0.52,1.3)
	var axis := rng.randf()*TAU
	var top := p+UP*ht+ring(axis,r*.22,0)
	var pt := p+ring(axis,r,0)
	var up := pt.lerp(top,.43)
	var first := up
	for i in range(1,8):
		var a := axis+TAU*i/7.0
		var nxt := p+ring(a,r,0)
		var mid := nxt.lerp(top,rng.randf_range(.38,.86)) if i != 7 else first
		quad(pt,nxt,mid,up,color)
		tri(up,mid,top,color)
		up = mid
		pt = nxt

func island(p: Vector3, r: float, h: float, trees: int) -> void:
	var count := 32
	var last := PackedVector3Array()
	var phase := rng.randf() * TAU
	for j in range(count+1):
		var a := TAU * j / count
		var bend := .075*sin(3*a+phase) + .064*cos(7*a+phase)
		var row := PackedVector3Array([p+ring(a,r*(1.22+bend),WATER-.18),
				p+ring(a,r*(.98+bend),lerpf(WATER,h,.56+bend)),
				p+ring(a,r*(.87+bend),h-.29+1.7*bend),p+ring(a,r*.81,h)])
		if j:
			for k in 3:
				var color := Color("a59884").lerp(Color("75864c"),.37 if k == 1 else (.95 if k==2 else .05))
				tri(last[k],row[k],row[k+1],color)
				tri(last[k],row[k+1],last[k+1],color)
			tri(last[3],row[3],p+UP*h,Color("9aaa59"))
		last = row
	for i in int(r*5):
		var a := rng.randf()*TAU
		var radius := rng.randf_range(.37,1.67)
		rock(p + ring(a,r*rng.randf_range(1.01,1.32),WATER-.11),radius)
		if i%2 == 0:
			rock(p + ring(a,r*rng.randf_range(.86,1.01),lerpf(WATER,h,.39)),radius*1.08)
	for i in trees:
		var a := rng.randf()*TAU
		pine(p + ring(a,r*sqrt(rng.randf())*.81,h),rng.randf_range(2.2,7.55))

func shore() -> void:
	for i in 192:
		var a := i*TAU/192
		var b := (i+1)*TAU/192
		var y1 := -.42 + .5*sin(18*a)
		var y2 := -.42 + .5*sin(18*b)
		quad(ring(a,70,WATER-.1),ring(b,70,WATER-.1),ring(b,75,y2),ring(a,75,y1),Color("828165"))
		quad(ring(a,75,y1),ring(b,75,y2),ring(b,103,-.6),ring(a,103,-.6),Color("4e7647"))
	for i in 1350:
		var a := rng.randf()*TAU
		var r := rng.randf_range(75.0,98.0)
		var h := rng.randf_range(3.0,8.0) + sin(a*15.0)*1.7
		pine(ring(a,r,-1.02),h,true)
	for i in 23:
		var a := TAU*i/23 + .01
		if i in [0,1,22]:
			continue
		var r := rng.randf_range(56.0,73.0)
		island(ring(a,r,0),rng.randf_range(7,13),rng.randf_range(-1.7,.8),rng.randi_range(8,18))
	for at in [56.0, 80.0, 143.0, 190.0, 239.0, 290.0, 311.0]:
		island(ring(deg_to_rad(at),39.0,0),9.0,.25,15)

func lake_surface() -> void:
	var surface := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(1500,1500)
	surface.mesh = plane
	surface.position.y = WATER
	var mat := ShaderMaterial.new()
	mat.shader = preload("res://water.gdshader")
	surface.material_override = mat
	add_child(surface)

func tower(p: Vector3) -> void:
	post(p,0,.72,1.79,1.75,STONE,24)
	post(p,.72,6.86,1.49,1.07,Color("fff9e7"),32)
	for level in [1.2,3.4,5.6]:
		var radius: float = 1.55-level*.061
		for i in 6:
			var a := i * TAU / 6.0
			var base := p+ring(a,-radius,level)
			box(base+UP*.46,Vector3(.39,.92,.18),STONE,a)
			box(base+UP*.46+ring(a,-.10,0),Vector3(.25,.76,.05),DARK,a)
			box(base,Vector3(.5,.1,.3),CREAM,a)
	post(p,7.12,.47,1.14,1.55,RED,24)
	post(p,7.59,.23,1.58,1.58,IRON,24)
	post(p,7.82,.42,1.03,1.03,RED,24)
	post(p,8.24,1.34,.96,.96,Color("98c9d9"),16)
	post(p,9.57,.15,1.23,1.23,IRON,24)
	post(p,9.72,.88,1.2,.08,RED,24)
	post(p,10.48,.48,.06,.034,IRON,8)
	post(p,10.86,.21,.115,.115,GOLD,8)
	for i in 16:
		var a := i * TAU / 16
		post(p+ring(a,1.46,0),7.77,.83,.033,.033,IRON,6)
		tube(p+ring(a,1.46,8.6),p+ring(a+TAU/16,1.46,8.6),.04,.04,IRON,6)
		post(p+ring(a,.966,0),8.23,1.39,.045,.045,IRON,6)

func cottage(p: Vector3, a: float, roof: Color) -> void:
	var x := tangent(a)
	var z := ring(a,-1,0)
	box(p+UP*1.17,Vector3(4.5,2.34,3.3),CREAM,a)
	box(p+UP*.19,Vector3(4.6,.38,3.4),STONE,a)
	for side in [-1.0,1.0]:
		var e: Vector3 = p + x*side*2.54
		tri(e-z*1.9+UP*2.27,e+z*1.9+UP*2.27,e+UP*3.55,CREAM)
		var u: Vector3 = p+UP*2.25+z*side*1.97
		var v := p+UP*3.61
		quad(u-x*2.6*side,u+x*2.6*side,v+x*2.6*side,v-x*2.6*side,roof)
		box(u,Vector3(5.23,.15,.12),WOOD,a)
		for j in [-1,0,1]:
			var frame: Vector3 = p+z*side*1.67+x*j*1.45+UP*1.25
			box(frame,Vector3(.79,1.15,.1),WOOD,a)
			box(frame+z*side*.075,Vector3(.58,.92,.08),Color("365566"),a)
			box(frame+z*side*.12,Vector3(.07,.95,.04),CREAM,a)
	box(p+UP*3.45+x*1.32,Vector3(.55,1.28,.56),STONE,a)
	box(p+UP*4.11+x*1.32,Vector3(.69,.16,.71),roof,a)

func bridge(a: float, distance: float) -> void:
	var p := ring(a,distance,0)
	var x := tangent(a)
	var z := ring(a,-1.25,0)
	for i in range(-1,2):
		var at := p+x*i*7.5
		for j in 18:
			var k := PI*j/18.
			var end := PI*(j+1)/18.
			var left := at-x*cos(k)*3.33+UP*(sin(k)*3-1.33)
			var right := at-x*cos(end)*3.33+UP*(sin(end)*3-1.33)
			var color := STONE.lightened(.09*(j%2))
			quad(left-z,left+z,right+z,right-z,STONE)
			for sign_dir in [-1.0,1.0]:
				var l: Vector3 = left + z*sign_dir
				var r: Vector3 = right + z*sign_dir
				quad(l,r,Vector3(r.x,2.19,r.z),Vector3(l.x,2.19,l.z),color)
	for j in 4:
		var at := p+x*(j-1.5)*7.5
		box(at+UP*.19,Vector3(.88,4.8,2.74),STONE,a)
		box(at-UP*1.79,Vector3(1.33,1.26,3.12),STONE,a)
		box(at+UP*2.65,Vector3(1.12,.25,2.95),CREAM,a)
	box(p+UP*2.28,Vector3(23,.24,2.9),CREAM,a)
	for side in [-1,1]:
		for i in range(-16,17):
			box(p+z*side+x*i*.69+UP*2.68,Vector3(.15,.7,.15),STONE,a)
		box(p+z*side+UP*3.05,Vector3(23,.17,.28),STONE,a)
		island(p+x*side*16,6.1,2.25,6)

func sail(a: float, d: float) -> void:
	var p := ring(a,d,WATER+.06)
	var x := tangent(a)
	var z := ring(a,-.54,0)
	box(p,Vector3(3.54,.56,1.05),Color("28435a"),a)
	box(p+UP*.285,Vector3(3.6,.095,1.12),CREAM,a)
	post(p,0,4.75,.042,.042,WOOD,8)
	tri(p-x*1.68+UP*.65,p+UP*.65,p+UP*4.62,Color("fffcde"))
	tri(p+x*.07+UP*.65,p+x*1.6+UP*.65,p+x*.07+UP*3.67,RED)
	tri(p+UP*4.75,p+UP*4.29,p+UP*4.61+x*.93,GOLD)
	tube(p+x*1.72-z,p+x*1.72+z,.065,.065,WOOD,8)

func village() -> void:
	var p := ring(deg_to_rad(-31),34.5,0)
	island(p,7.32,.66,0)
	tower(p+UP*.68)
	cottage(p+Vector3(-4,.66,-1.46),-.38,RED)
	for i in 8:
		pine(p+ring(i*.27-1.62,5.41,.66),rng.randf_range(3.0,6.6))
	bridge(deg_to_rad(36),48)
	# Both masts and sails must stay outside the entire target orbit.
	sail(deg_to_rad(93),21.4)
	sail(deg_to_rad(-86),22.7)
	sail(deg_to_rad(203),25.5)
	for i in 7:
		var a := deg_to_rad(109+i*7.0)
		var loc := ring(a,48.5 + sin(i*2.0)*3.0,0)
		island(loc,4.4,.05,0)
		cottage(loc+UP*.08,a+.38*sin(i*1.5),RED if i%3 else Color("435969"))
	var far := ring(deg_to_rad(172),32,0)
	island(far,7.2,.24,3)
	tower(far+UP*.26)
	for i in 3:
		var a := deg_to_rad(-125+i*6.5)
		var loc := ring(a,13.6,WATER)
		post(loc,0,1.17,.18,.15,RED)
		post(loc,1.17,.34,.15,.15,CREAM)
		post(loc,1.51,.38,.15,.03,RED)

func deck() -> void:
	const R := 3.25
	const FLOOR := -1.63
	const TOP := -.67
	const STEP := TAU/32
	post(Vector3.ZERO,FLOOR-.23,.21,R+.16,R+.16,Color("544f4c"),64)
	for row in 7:
		var inner := row * .48
		var outer := inner + .475
		var tiles := 8*(row+1)
		for j in tiles:
			var a := (j + (row%2)*.5) * TAU/tiles
			var end := a+TAU/tiles-.002
			var tone := Color("89877f").lerp(Color("d3c8ae"),rng.randf())
			quad(ring(a,inner,FLOOR),ring(a,outer,FLOOR),ring(end,outer,FLOOR),ring(end,inner,FLOOR),tone)
	for i in 32:
		var a := (i+.5)*STEP
		var end := a+STEP
		var base := ring(a,R,0)
		var shadow := Vector3(.6,0,-.34)
		var edge := Vector3(.02,0,.065)
		var foot := base+UP*(FLOOR+.004)
		if (base+shadow).length() < R:
			quad(foot-edge,foot+edge,foot+shadow+edge,foot+shadow-edge,Color("686970"))
		box(base+UP*(FLOOR+.46),Vector3(.089,.93,.106),IRON,a)
		for y in [FLOOR+.055,FLOOR+.16,TOP-.133,TOP]:
			box(base+UP*y,Vector3(.128,.067,.138),IRON,a)
			box(base+UP*(y+.035),Vector3(.13,.009,.14),RIM,a)
			tube(base+UP*y,ring(a,R-.079,y),.021,.016,GOLD,10)
		for j in 4:
			var b := a+STEP*j*.25
			var c := b+STEP*.25
			tube(ring(b,R,TOP),ring(c,R,TOP),.049,.049,WOOD,12,false)
			tube(ring(b,R,TOP+.045),ring(c,R,TOP+.045),.009,.009,Color("eab47a"),8,false)
			for h in [TOP-.136,FLOOR+.16]:
				tube(ring(b,R,h),ring(c,R,h),.019,.019,IRON,8,false)
		for j in 10:
			var b := j * PI/10
			var c := (j+1)*PI/10
			var u := ring(a+(.5-.5*cos(b))*STEP,R,TOP-.46+.32*sin(b))
			var v := ring(a+(.5-.5*cos(c))*STEP,R,TOP-.46+.32*sin(c))
			tube(u,v,.015,.015,IRON,8,false)
		var f := ring(end,R,FLOOR+.04)
		box(f,Vector3(.19,.07,.19),IRON,end)

func beacon() -> void:
	# 1.26 m wing span, 0.628 m core diameter at a radius of 18 m.
	var orange := Color("ff7314")
	var light := Color("ffb526")
	var front := Vector3.BACK
	for side in [-1,1]:
		var x: Vector3 = Vector3.RIGHT*side
		tube(x*.187,x*.594,.117,.052,orange,12)
		tube(x*.292,x*.349,.101,.093,DARK,12)
		tube(x*.573,x*.630,.061,.047,DARK,12)
		box(x*.464+front*.075,Vector3(.153,.033,.022),Color.WHITE)
	for j in 12:
		var a := -PI*.5 + PI*j/12
		var b := a+PI/12
		tube(front*(sin(a)*.249),front*(sin(b)*.249),cos(a)*.314,cos(b)*.314,orange if j>2 and j<9 else DARK,32,false)
	tube(front*.19,front*.21,.212,.212,light,32)
	tube(front*.21,front*.24,.197,.177,DARK,32)
	tube(front*.24,front*.25,.111,.103,light,32)
	tube(front*.25,front*.26,.068,.065,Color.WHITE,20)
	drone = batch("Beacon")
