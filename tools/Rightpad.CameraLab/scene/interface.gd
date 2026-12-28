extends CanvasLayer
## 1280 x 720 logical canvas. No keyboard, drags, tiny checkboxes or modal dialogs.
const WHITE := Color("f5f9ff")
const DIM := Color("b8c9d8")
const MINT := Color("75ecd2")
const INK := Color("0a2530")
const AMBER := Color("ffbb62")
const PANEL := Color("162f43ec")
var lab
var root: Control
var font := SystemFont.new()
var heavy := SystemFont.new()

func setup(host) -> void:
	lab = host
	for f in [font, heavy]:
		f.font_names = PackedStringArray(["Microsoft YaHei UI","Microsoft YaHei","Noto Sans CJK SC","SimHei"])
		f.allow_system_fallback = true
	heavy.font_weight = 700

func _place(c: Control, x: float, y: float, w: float, h: float) -> void:
	root.add_child(c)
	c.position = Vector2(x,y)
	c.size = Vector2(w,h)
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE

func _type(c: Control, px: int, color: Color, bold: bool) -> void:
	c.add_theme_font_override("font",heavy if bold else font)
	c.add_theme_font_size_override("font_size",px)
	c.add_theme_color_override("font_color",color)

func label(s: String, x: float, y: float, px: int, color := WHITE, bold := false) -> Label:
	var l := Label.new()
	l.text = s
	_type(l,px,color,bold)
	_place(l,x,y,0,0)
	return l

func skin(fill: Color, edge: Color, corner := 12) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = fill
	style.border_color = edge
	style.set_corner_radius_all(corner)
	style.set_border_width_all(1)
	return style

func button(s: String, x: float, y: float, w: float, h: float, action: Callable, primary := false, px := 18) -> Button:
	var b := Button.new()
	b.text = s
	b.focus_mode = Control.FOCUS_NONE
	b.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	_type(b,px,INK if primary else WHITE,true)
	b.add_theme_color_override("font_hover_color", INK if primary else WHITE)
	b.add_theme_color_override("font_pressed_color",INK if primary else MINT)
	b.add_theme_stylebox_override("normal",skin(MINT if primary else PANEL,MINT if primary else Color("58738799")))
	b.add_theme_stylebox_override("hover",skin(Color("a7ffe8") if primary else Color("24475a"),MINT))
	b.add_theme_stylebox_override("pressed",skin(Color("50bea8") if primary else INK,MINT))
	b.pressed.connect(action)
	_place(b,x,y,w,h)
	b.mouse_filter = Control.MOUSE_FILTER_STOP
	return b

func _symbol(p: Vector2, kind: int) -> void:
	var tone := AMBER if kind == 1 else MINT
	var c := Control.new()
	_place(c,p.x,p.y,40,40)
	c.draw.connect(func():
		var o := Vector2(20,20)
		if kind == -1:
			c.draw_polyline(PackedVector2Array([Vector2(1,28),Vector2(13,10),Vector2(24,28),Vector2(35,11)]),MINT,4,true)
			c.draw_circle(Vector2(31,28),3.3,WHITE,true,-1,true)
		elif kind == 0:
			c.draw_arc(o,12,0,TAU,48,tone,2,true)
			for i in 4:
				var d := Vector2.from_angle(i*PI*.5)
				c.draw_line(o+d*8,o+d*18,tone,2,true)
			c.draw_circle(o,2,tone,true,-1,true)
		elif kind == 1:
			c.draw_circle(o,9,tone,false,2.5,true)
			c.draw_circle(o,3.1,tone,true,-1,true)
			for dir in [-1,1]:
				c.draw_line(o+Vector2(12*dir,0),o+Vector2(19*dir,0),tone,3,true)
				c.draw_arc(o,16,PI*dir*.5-.6, PI*dir*.5+.6,24,tone,2,true)
		elif kind == 4:
			c.draw_polyline(PackedVector2Array([Vector2(16,13),Vector2(23,20),Vector2(16,27)]),DIM,2.2,true)
		else:
			var v := PackedVector2Array()
			for i in 5:
				if i and kind == 3:
					v.append(Vector2(4+i*8,36-i*5))
				v.append(Vector2(4+i*8,31-i*5))
			c.draw_polyline(v,tone,2.5,true)
	)

func _backdrop() -> void:
	var grad := Gradient.new()
	grad.offsets = PackedFloat32Array([0,.36,.48,.65,.96,1])
	grad.colors = PackedColorArray([Color("081826ff"),Color("0b2031f7"),Color("0b2031d6"),Color("081a2b40"),Color("0b203100"),Color("0b203100")])
	var tex := GradientTexture2D.new()
	tex.gradient = grad
	tex.width = 1024
	tex.height = 4
	var bg := TextureRect.new()
	bg.texture = tex
	bg.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	var size := get_viewport().get_visible_rect().size
	_place(bg,0,0,maxf(1280,size.x),size.y)
	_symbol(Vector2(56,36),-1)
	label("rightpad",108,39,22,WHITE,true)
	label("／   输入研究",217,44,16,DIM)

func display() -> void:
	if root:
		root.visible = false
		root.queue_free()
	root = Control.new()
	add_child(root)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	if lab.page == "run":
		root.draw.connect(_reticle)
		if lab.calibration.active:
			_show_cue("%s    ·    先小幅试滑，再像游戏里那样转身    ·    抬指后轻点调速" % lab.calibration.times(lab.calibration.draft))
		elif lab.lesson >= 0:
			_cue()
		return
	_backdrop()
	if lab.lesson >= 0:
		if lab.page == "lesson":
			_lesson()
			return
		if lab.page == "pause" and lab.recorder.error().is_empty():
			_rest()
			return
		if lab.page == "result" and lab.summary.error.is_empty():
			_feedback()
			return
		if lab.page == "done":
			_done()
			return
		lab.lesson = -1
	match lab.page:
		"cal_intro": _cal_intro()
		"cal_adjust": _cal_adjust()
		"cal_done": _cal_done()
		"home": _home()
		"guide": _guide()
		"pause": _pause()
		"result": _results()

func _reticle() -> void:
	var o := get_viewport().get_visible_rect().size * .5
	for i in 4:
		var d := Vector2.from_angle(i*PI*.5)
		root.draw_line(o+d*7,o+d*16,Color("10202a"),4.0,true)
		root.draw_line(o+d*7.7,o+d*15.3,Color.WHITE,1.9,true)
	root.draw_circle(o,2.85,Color("122439"),true,-1,true)
	root.draw_circle(o,1.49,Color.WHITE,true,-1,true)

func _home() -> void:
	label("运镜实验室",57,103,46,WHITE,true)
	label("湖心观景台    /    360°  视角",61,179,18,DIM)
	for i in 2:
		var y := 239 + i*102
		button("",60,y,470,88,lab.choose.bind(i))
		_symbol(Vector2(79,y+24),i)
		label(lab.TITLES[i],140,y+12,22,WHITE,true)
		label(["看远山和近处的栏杆，按自己的节奏转动","跟住橙色无人机，试试慢滑和转身"][i],140,y+49,15,DIM)
		_symbol(Vector2(473,y+24),4)
	label("匀速对照",61,461,17,MINT,true)
	for i in 2:
		var x := 60+i*242
		button("",x,503,228,69,lab.choose.bind(i+2))
		_symbol(Vector2(x+19,517),i+2)
		label(lab.TITLES[i+2],x+74,522,19,WHITE,true)
	button("退出",60,615,118,54,lab.shutdown)
	var cal = lab.calibration
	button("校准鼠标灵敏度" + ("    ·    "+cal.times(cal.saved) if cal.saved else ""),194,615,336,54,cal.open)

func _option(field: String, name_text: String, names: Array, y: int) -> void:
	label(name_text,61,y+14,17,DIM)
	var w := 360.0/names.size()
	for i in names.size():
		var value := i if field != "direction" else 2*i-1
		button(names[i],164+i*w,y,w-8,52,_set_option.bind(field,value),lab.get(field) == value,17)

func _set_option(field: String, value: int) -> void:
	lab.set(field,value)
	display()

func _guide() -> void:
	var kind: int = lab.choice
	label(lab.TITLES[kind],58,99,38,WHITE,true)
	var notes := [
		["先望着灯塔或桥，慢慢横滑，看看画面是否连贯。","手指滑到边缘可以抬起换位，再接着滑。","也可以快速转身，减速后轻轻回调。"],
		["开始后，橙色无人机会沿湖面等速绕行。","用中间的白色准星跟住它，落后了就自然追赶。","换位、停下或轻轻回调都可以，不用一直对准。"],
		["镜头会按选定的速度自动转动，手指可以休息。","看看远处山脊和近处栏杆移动得是否均匀。","再试整数演示，保持相同速度和方向作比较。"],
		["镜头会按固定角度一小步一小步地转动。","手指可以休息，留意栏杆和山脊是否有停顿。","选用与连续演示相同的速度和方向，方便对比。"]
	]
	for i in 3:
		label(str(i+1).pad_zeros(2),62,179+i*41,16,MINT,true)
		label(notes[kind][i],103,175+i*41,18)
	var y := 320
	if kind != 2:
		var scales := ["0.025°","0.05°","0.10°"]
		if lab.calibration.saved:
			scales.append("校准值")
		_option("gain","每步转角",scales,y)
		y += 65
	if kind != 0:
		_option("speed","转动速度",["2°/秒","4°/秒","8°/秒"],y)
		_option("direction","方向",["向左","向右"],y+65)
	elif kind == 0:
		label("同样滑一笔，数值越小转得越少。",62,388,17,DIM)
		label("同一组对照请保持相同的转角。",62,425,17,DIM)
	if lab.calibration.saved and kind != 2:
		label("校准值为 %s  ·  每步 %.3f°" % [lab.calibration.times(lab.calibration.saved),lab.calibration.saved*.005],62,497,16,MINT)
	label("轻点普通触控板即可暂停，并恢复鼠标。",62,536,19,AMBER,true)
	label(lab.reason if lab.reason else "不限时。开始后自动记录本次场景内的运动。",62,573,16,AMBER if lab.reason else DIM)
	button("返回",60,620,142,58,lab.show_page.bind("home"))
	button("开始演示" if kind > 1 else "开始",218,620,300,58,lab.begin,true,21)

func _details() -> void:
	label(lab.TITLES[lab.choice],61,179,23,MINT,true)
	var k: int = lab.choice
	var text := "每步 %.3f°" % lab.motion.scale if k != 2 else "连续转角"
	if k != 0:
		text += "     %s   %d°/秒" % ["向右" if lab.direction > 0 else "向左", absf(lab.motion.rate)]
	label(text,62,221,18,DIM)

func _pause() -> void:
	label("已暂停",57,98,40,WHITE,true)
	_details()
	label("已进行 %.1f 秒    ·    %s" % [lab.motion.elapsed_us/1e6, lab.reason],62,276,19,AMBER)
	var error: String = lab.recorder.error()
	if error.is_empty():
		label("继续时保持原来的视角，休息时间不计入记录。",62,322,17,DIM)
		button("继续",60,399,456,66,lab.begin.bind(true),true,22)
		button("保存并重新开始",60,483,219,62,lab.again)
	else:
		label(error,62,323,20,AMBER,true)
	button("结束并保存",297,483,219,62,lab.complete)
	button("退出实验室",60,609,190,56,lab.shutdown)

func _results() -> void:
	var s: Dictionary = lab.summary
	label("本次已保存" if s.error == "" else "记录不完整",57,98,40,WHITE,true)
	_details()
	label("有效时长",62,292,18,DIM)
	label("%.1f 秒" % s.seconds,195,287,23,WHITE,true)
	if s.time_weighted_error_deg != null:
		label("平均偏差",62,351,18,DIM)
		label("%.2f°" % s.time_weighted_error_deg,195,346,23,WHITE,true)
		label("包含偏离和重新跟随的时间，暂停期间除外。",62,406,17,DIM)
	else:
		label("累计水平转角",62,351,18,DIM)
		label("%+.1f°" % s.yaw_deg,195,346,23,WHITE,true)
	label(s.error if s.error else "第 %d 段记录    ·    已保存在本机" % lab.take,62,473,17,AMBER if s.error else MINT)
	button("回到首页",60,533,207,62,lab.show_page.bind("home"))
	button("再试一次",282,533,236,62,lab.choose.bind(lab.choice),true,20)
	button("退出实验室",60,618,207,54,lab.shutdown)

func _cue() -> void:
	var hint: String = ["向右轻滑一小段，抬指后轻点一次", "手指放松，观察栏杆和远山", "看同样的景物，和刚才比较", "自然慢滑、换位，再试转身和轻回", "跟住橙色目标，落后了再自然追上"][lab.lesson]
	if lab.lesson == 0 and lab.safety_pass == 1:
		hint = "向左轻滑一小段，抬指后轻点一次"
	if lab.lesson > 0:
		hint += "    ·    轻点暂停"
	if lab.trial_tenths:
		hint = lab.calibration.times(lab.trial_tenths) + "    ·    " + hint
	_show_cue(hint)

func _show_cue(hint: String) -> void:
	var note := label(hint,0,0,17,WHITE,true)
	var w := note.get_combined_minimum_size().x+44
	var x := (get_viewport().get_visible_rect().size.x-w)*.5
	var panel := Panel.new()
	panel.add_theme_stylebox_override("panel",skin(Color("071d2cdc"),Color("b3d4e636"),20))
	_place(panel,x,22,w,44)
	note.move_to_front()
	note.position = Vector2(x+22,31)

func _lesson() -> void:
	var step: int = lab.lesson
	if lab.trial_tenths:
		label("单项体验    /    已保存的灵敏度保持不变",61,112,18,MINT,true)
		label("跟随目标    "+lab.calibration.times(lab.trial_tenths),58,149,36,WHITE,true)
		var tips := ["点开始后，橙色无人机会向右匀速飞行。","用白色准星跟住它，像平时玩游戏一样滑动。","滑到边缘可以抬指换位，落后就自然追上。","留意追赶是否省力，会不会冲过头或上下偏。"]
		for i in 4:
			label(str(i+1).pad_zeros(2),62,235+i*57,17,MINT,true)
			label(tips[i],103,231+i*57,18)
		label("目标向右 4°/秒    ·    每步 %.3f°" % (lab.trial_tenths*.005),62,477,17,DIM)
		label("抬指后原地轻点一次，即可暂停。",62,531,19,AMBER,true)
		label("不限时。暂停后可继续、重试或结束并点选感受。",62,573,16,DIM)
		button("退出",60,617,134,61,lab.shutdown)
		button("开始跟随",210,617,336,61,lab.begin,true,20)
		return
	var heading: String = ["先检查鼠标安全","理想连续演示","理想整数演示","自由运镜","跟随目标"][step]
	label("输入安全检查" if step == 0 else "体验   %d   /   4" % step,61,112,18,MINT,true)
	label(heading,58,149,37,WHITE,true)
	var lines := [
		["点下方按钮后，光标会暂时隐藏，出现白色准星。","用小米普通触控板向右轻滑，看看画面有没有转。","抬起手指，再原地轻点一次。","看见暂停页和光标后，跟着新提示继续。"],
		["安全检查窗口已退出。移动光标，正常再点开始。","镜头自己向右转，手指可以放松。","先看近处栏杆，再看远山，感受移动是否平稳。","和你想要的电影云台手感相比，还差多少？"],
		["这次方向和速度相同，镜头按最小步长转动。","先放松手指，看和上一项相同的栏杆和远山。","留意哪一项更顺，感觉一样也可以。","不用刻意找差异，按第一感受判断。"],
		["这次由你来转动镜头。先试最舒服的慢滑。","滑到边缘就抬手换位，再接着滑。","想象游戏里突然需要转身，快转后轻轻回调。","感受慢滑是否连贯，改变方向是否自然。"],
		["橙色无人机会向右绕湖飞行。","用白色准星跟它走，尽量保持舒服的手速。","允许抬指换位。落后就追赶，超过就轻轻回调。","感受是否需要频繁修正，手指会不会累。"]
	]
	for i in 4:
		label(str(i+1).pad_zeros(2),62,235+i*57,17,MINT,true)
		label(lines[step][i],103,231+i*57,18)
	var spec: String = ["每次最多 45 秒，超时自动暂停，可继续检查。","向右 4°/秒    ·    连续转角","向右 4°/秒    ·    每步 0.05°","每步 0.05°    ·    使用当前触控板手感","目标向右 4°/秒    ·    每步 0.05°"][step]
	if lab.gain == 3:
		spec = spec.replace("0.05°","%.3f°" % lab.calibration.scale_for(3))
	label(spec,62,477,17,DIM)
	label("只用普通触控板，轻点一次即可暂停。",62,531,19,AMBER,true)
	label("自动保存本段记录，后续步骤都在这里提示。" if step==0 else "不限时，轻点后可继续、重来或进入下一项。",62,573,16,DIM)
	button("退出",60,617,134,61,lab.shutdown)
	button("开始安全检查" if step==0 else ("光标正常，开始体验" if step==1 else "开始这一项"),210,617,336,61,lab.begin,true,20)

func _rest() -> void:
	var step: int = lab.lesson
	var checked: int = lab.safety_pass
	var caption := "安全检查" if step==0 else "体验   %d   /   4     ·     %s" % [step,lab.TITLES[lab.choice]]
	if lab.trial_tenths:
		caption = "跟随目标    ·    " + lab.calibration.times(lab.trial_tenths)
	label(caption,62,115,18,MINT,true)
	if step == 0:
		label("两次暂停已完成" if checked==2 else "已暂停，试试光标",60,162,34,WHITE,true)
		if checked == 2:
			label("如果光标正常，请点下方的「退出检查，继续体验」。",61,264,18)
			label("检查窗口会关闭，随后自动打开第一项体验。",61,318,18)
			label("看到新说明后，再移动光标并点开始。",61,372,18,AMBER)
			button("退出检查，继续体验",60,462,470,66,lab.passed_safety,true,21)
		else:
			label(lab.safety_hint if lab.safety_hint else "刚才的轻点已生效，光标现在应该可以移动。",61,254,18,AMBER)
			label("移动光标，点下方的「继续检查」。",61,310,19)
			label("接着向左轻滑，抬指后再原地轻点一次。" if checked else "向右轻滑，抬指后再原地轻点一次。",61,366,19)
			button("继续检查",60,462,470,66,lab.begin.bind(true),true,21)
		button("重新检查",270,606,260,58,lab.again)
	else:
		label("已暂停",60,158,36,WHITE,true)
		label("本段 %.1f 秒    ·    %s" % [lab.motion.elapsed_us/1e6,lab.reason],61,242,18,AMBER)
		label("想继续感受就点「原位继续」，休息时间不计入。",61,302,18)
		label("体验够了就结束这一项，下一页可点选感受。",61,350,18)
		button("结束这一项，保存记录",60,412,470,65,lab.complete,true,20)
		button("原位继续",60,495,222,59,lab.begin.bind(true))
		button("保存并重来",298,495,232,59,lab.again)
	button("保存并退出",60,606,190,58,lab.shutdown)

func _feedback() -> void:
	var step: int = lab.lesson
	if step < 1:
		return
	label("已保存    ·    %s    ·    %.1f 秒" % [lab.TITLES[lab.choice],lab.summary.seconds],61,117,18,MINT,true)
	label(["","像你想要的云台吗？","两种演示哪种更顺？","慢滑和转身感觉如何？","跟随起来费力吗？"][step],60,165,32,WHITE,true)
	label("按第一感受点选即可。可以跳过，也可以再试一次。",62,237,17,DIM)
	var answers: Array = [[],["很接近","还差一点","差得较远"],["连续更顺","差不多","整数更顺"],["两者都舒服","慢滑费力","转身或轻回费力"],["很轻松","偶尔要修正","经常要追赶"]][step]
	for i in 3:
		button(answers[i],60,298+i*73,464,59,lab.response.bind(answers[i]),false,19)
	button("再试一次",60,537,170,58,lab.again)
	button("跳过，完成体验" if step == 4 else "跳过，进入下一项",246,537,278,58,lab.response.bind("跳过"),true)
	button("退出实验室",60,619,170,54,lab.shutdown)

func _done() -> void:
	label("本次跟随已完成" if lab.trial_tenths else "四项体验已完成",60,157,37,WHITE,true)
	label("本次场景记录和你点选的感受已保存在电脑上。",61,255,18)
	label("点下方按钮退出，光标恢复后就可以休息。",61,317,18)
	label("无需手动导出，我会核对记录。",61,378,18,MINT)
	button("退出实验室",60,474,456,65,lab.shutdown,true,21)

func _cal_intro() -> void:
	var cal = lab.calibration
	label("鼠标灵敏度校准",58,101,38,WHITE,true)
	label("目标是找到你平时玩游戏的转身速度。",62,173,19,MINT,true)
	var lines := ["点下方试转，光标会隐藏，中间出现白色准星。",
		"先小幅滑动，再按平时的距离和速度横滑一笔。",
		"试试快速回头，再轻轻往回调，看转角是否熟悉。",
		"抬起手指，原地轻点一次，随时回来调快或调慢。"]
	for i in 4:
		label(str(i+1).pad_zeros(2),62,238+i*54,17,MINT,true)
		label(lines[i],100,234+i*54,18)
	label("1 倍是上次实验室的速度，每步转动 0.05°。",62,468,17,DIM)
	label("上次保存了 %s，可以接着试。" % cal.times(cal.saved) if cal.saved else "上次觉得慢，可以先试 2 倍，不用预估。",62,511,19,AMBER,true)
	label("试转不限时，自动记录。只改实验室，日常鼠标不变。",62,564,16,DIM)
	button("退出",60,616,108,60,lab.shutdown)
	button("自己选速度",181,616,158,60,cal.adjust.bind(cal.draft))
	button("试转  ·  "+cal.times(cal.draft),352,616,208,60,cal.trial,true,20)

func _cal_adjust() -> void:
	var cal = lab.calibration
	var n: int = cal.draft
	var tested: bool = cal.can_confirm()
	label("鼠标灵敏度校准    /    " + ("已暂停" if cal.attempt else "选择速度"),60,97,18,MINT,true)
	label(cal.times(n),57,130,40,WHITE,true)
	label("每步 %.3f°" % (n*.005),266,149,19,DIM)
	label("一笔转得太少就调快，转过头就调慢。接近后微调。",60,207,18)
	for i in cal.PRESETS.size():
		var value: int = cal.PRESETS[i]
		button(cal.times(value),60+104*(i%5),252+64*floori(i/5.0),94,54,cal.adjust.bind(value),value==n,17)
	for i in 4:
		var change: int = [-10,-1,1,10][i]
		button(["慢 1 倍","慢 0.1 倍","快 0.1 倍","快 1 倍"][i],60+i*130,395,120,56,cal.adjust.bind(n+change),false,17)
	var note: String = "选好后点试转，抬指轻点一次回到这里。"
	if cal.attempt:
		note = "刚试过 %s。换了速度，先试转再保存。" % cal.times(cal.tested) if cal.tested else "先试转，轻点暂停后再确认。"
	if tested:
		note = "感觉像平时玩游戏了，就点「保存这个速度」。"
	if cal.note:
		note = cal.note
	if lab.reason:
		note = lab.reason
	label(note,60,475,17,AMBER,true)
	button(("继续试转" if tested else "试转") + "  ·  " + cal.times(n),60,525,260,62,cal.trial,true,19)
	if cal.attempt:
		button("从正前方试转",334,525,236,62,cal.trial.bind(true))
	else:
		button("查看操作说明",334,525,236,62,lab.show_page.bind("cal_intro"))
	button("退出",60,615,96,55,lab.shutdown)
	button("回首页",166,615,108,55,cal.home)
	if tested:
		button("保存这个速度",288,615,282,55,cal.confirm,true,18)
	elif cal.tested:
		button("调回刚才的 "+cal.times(cal.tested),288,615,282,55,cal.adjust.bind(cal.tested))
	else:
		label("试转后可以保存",316,630,17,DIM)

func _cal_done() -> void:
	var cal = lab.calibration
	label("灵敏度已保存",59,116,37,WHITE,true)
	label(cal.times(cal.saved),57,207,46,MINT,true)
	label("每个鼠标计数转动 %.3f°" % (cal.saved*.005),61,299,20)
	label("下次打开这份实验室会记住你的选择。",61,363,18,DIM)
	label("日常鼠标、游戏和无人机的飞行速度保持原样。",61,403,18,DIM)
	label("可以退出休息，或再试试这个速度。",61,472,18,AMBER)
	button("完成并退出",60,529,466,62,lab.shutdown,true,21)
	button("继续校准",60,614,225,57,cal.open)
	button("回到首页",300,614,226,57,cal.home)
