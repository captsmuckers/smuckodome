extends RefCounted
## A bet's result, shown where it happened (2026-11-29, the owner: "there's no indication if i won or lost. A
## win should be obvious, maybe lights or something"). casino.gd's settle() batches every table's results and
## sends them once a tick (_c_result); each client plays them here, at the table (the table's fx_pos(pid), else
## the button that player pressed last there, else over their head).
##   WIN   flashing gold / pink / green lights, a confetti burst, "+250" rising in gold, the slot-win sound
##         (a BIG win (5x the stake, or 500+): more of everything, longer, and the big-win fanfare). Everyone
##         in the room sees a win.
##   LOSE  only you see yours: "-50" sinking in red, a dim red pulse (and a sad trombone past 100).
##   PUSH  only you: a grey "PUSH".
## No screen text: the number is a 3D label at the table; the wallet widget on the HUD counts too.

const AudioX = preload("res://scripts/audio.gd")
const Chips = preload("res://scripts/lobby/casino/chips.gd")

const WIN_COLS := [Color(1.0, 0.82, 0.2), Color(1.0, 0.35, 0.75), Color(0.35, 1.0, 0.5), Color(0.4, 0.75, 1.0)]


static func big(stake: int, net: int) -> bool:
	return net >= 500 or (stake > 0 and net >= stake * 5)


## parent: a node in the casino (the FX free themselves). mine: it's my result (sounds louder, losses show).
## lights false: no lamps (the copy in front of your own camera: lamps that close wash the table out).
static func play(parent: Node3D, pos: Vector3, stake: int, pay: int, mine: bool, lights := true) -> void:
	var net := pay - stake
	if net > 0:
		_win(parent, pos, stake, net, mine, lights)
	elif mine and net < 0:
		_lose(parent, pos, -net)
	elif mine and stake > 0:
		_number(parent, pos, "PUSH", Color(0.85, 0.85, 0.85), 0.6, 1.6, 0.0)


static func _win(parent: Node3D, pos: Vector3, stake: int, net: int, mine: bool, lights := true) -> void:
	var b := big(stake, net)
	var dur := 3.6 if b else 2.2
	_number(parent, pos, "+" + Chips.fmt(net), Color(1.0, 0.86, 0.25), (1.6 if b else 1.0) * (1.0 if lights else 0.4), dur, 0.9 if lights else 0.25)
	var root := Node3D.new()
	root.name = "WinFx"
	parent.add_child(root)
	root.global_position = pos
	# the lights: three coloured lamps that take turns, fast
	var lamps: Array = []
	for i in (3 if lights else 0):
		var l := OmniLight3D.new()
		l.omni_range = 5.0 if b else 3.0
		l.light_energy = 0.0
		l.shadow_enabled = false
		l.position = Vector3(cos(i * TAU / 3.0) * 0.8, 1.2, sin(i * TAU / 3.0) * 0.8)
		root.add_child(l)
		lamps.append(l)
	var tw := root.create_tween()
	var steps := int(dur * 8.0)
	for k in steps:
		var fade := 1.0 - float(k) / float(steps)
		tw.tween_callback(func():
			for i in lamps.size():
				var l: OmniLight3D = lamps[i]
				var on := (k + i) % 3 == 0
				l.light_color = WIN_COLS[(k + i) % WIN_COLS.size()]
				l.light_energy = (2.6 if b else 1.6) * fade if on else 0.0)
		tw.tween_interval(0.125)
	tw.tween_callback(root.queue_free)
	# the confetti
	root.add_child(_confetti(160 if b else 60, b))
	if b:
		var again := _confetti(120, true)
		again.emitting = false
		root.add_child(again)
		root.get_tree().create_timer(0.7).timeout.connect(func():
			if is_instance_valid(again):
				again.restart())
	if not lights:
		return   # (the in-front copy: the sound came with the table's)
	AudioX.at("slot_bigwin" if b else "slot_win", pos, 1.0 if mine else 0.6, 1.0)
	if b:
		AudioX.at("slot_coins", pos, 0.9, 1.0)


static func _lose(parent: Node3D, pos: Vector3, lost: int) -> void:
	_number(parent, pos, "-" + Chips.fmt(lost), Color(1.0, 0.35, 0.3), 0.85, 1.8, -0.35)
	var l := OmniLight3D.new()
	l.omni_range = 3.0
	l.light_color = Color(1.0, 0.15, 0.1)
	l.light_energy = 0.0
	l.shadow_enabled = false
	parent.add_child(l)
	l.global_position = pos
	var tw := l.create_tween()
	tw.tween_property(l, "light_energy", 1.6, 0.15)
	tw.tween_property(l, "light_energy", 0.0, 0.9)
	tw.tween_callback(l.queue_free)
	if lost >= 100:
		AudioX.at("trombone", pos, 0.45, 1.0)
	else:
		AudioX.at("clunk", pos, 0.35, 0.8)


## A word or two that pops up in the room instead of a line on the screen (casino.gd pop()): rises and fades.
static func word(parent: Node3D, pos: Vector3, text: String, col: Color, size := 1.0) -> void:
	_number(parent, pos, text, col, 0.75 * size, 2.6, 0.45)


## A number that pops up, drifts (rise metres up, negative = down) and fades.
static func _number(parent: Node3D, pos: Vector3, text: String, col: Color, scale: float, dur: float, rise: float) -> void:
	var lb := Label3D.new()
	lb.name = "ResultNumber"
	lb.text = text
	lb.font_size = 96
	lb.pixel_size = 0.0035 * scale
	lb.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	lb.no_depth_test = true
	lb.fixed_size = false
	lb.modulate = col
	lb.outline_size = 22
	lb.outline_modulate = Color(0.12, 0.05, 0.0, 0.95)
	lb.render_priority = 10
	lb.outline_render_priority = 9
	parent.add_child(lb)
	lb.global_position = pos + Vector3.UP * 0.25
	lb.scale = Vector3.ONE * 0.3
	var tw := lb.create_tween()
	tw.tween_property(lb, "scale", Vector3.ONE * 1.15, 0.16).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
	tw.tween_property(lb, "scale", Vector3.ONE, 0.1)
	tw.parallel().tween_property(lb, "global_position", lb.global_position + Vector3.UP * rise, dur).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)
	tw.parallel().tween_property(lb, "modulate:a", 0.0, dur * 0.35).set_delay(dur * 0.65)
	tw.tween_callback(lb.queue_free)


static func _confetti(n: int, b: bool) -> CPUParticles3D:
	var p := CPUParticles3D.new()
	p.amount = n
	p.one_shot = true
	p.explosiveness = 0.92
	p.lifetime = 2.6 if b else 1.8
	p.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
	p.emission_sphere_radius = 0.25
	p.direction = Vector3.UP
	p.spread = 55.0
	p.initial_velocity_min = 2.4 if b else 1.8
	p.initial_velocity_max = 4.2 if b else 3.0
	p.gravity = Vector3(0, -5.5, 0)
	p.damping_min = 1.0
	p.damping_max = 2.0
	p.angular_velocity_min = -540.0
	p.angular_velocity_max = 540.0
	p.angle_min = 0.0
	p.angle_max = 360.0
	var q := QuadMesh.new()
	q.size = Vector2(0.035, 0.022)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.vertex_color_use_as_albedo = true
	m.cull_mode = BaseMaterial3D.CULL_DISABLED
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	q.material = m
	p.mesh = q
	var g := Gradient.new()
	g.offsets = PackedFloat32Array([0.0, 0.25, 0.5, 0.75, 1.0])
	g.colors = PackedColorArray([WIN_COLS[0], WIN_COLS[1], WIN_COLS[2], WIN_COLS[3], Color(1, 1, 1)])
	p.color_initial_ramp = g
	p.emitting = true
	p.finished.connect(p.queue_free)
	return p
