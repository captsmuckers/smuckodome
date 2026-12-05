extends RefCounted
## SENTAI vs KAIJU, what each screen draws (client side only; the host draws too unless it's dedicated):
## the kaiju and DAI-YARDOH models from the synced state, suits, the theme song, the beat ring's sounds, and the
## over-the-top combat feel: hit-stop, impact frames, speed lines, camera shake, the dramatic camera shots and the
## phase look (painted sky and screen tint per phase).
##
## Hit-stop is a picture effect: the models this view draws (kaiju, robot) hold their pose and the animation clock
## stops for a few frames while the screen flashes; physics, the server and other screens are untouched, so it can
## never desync anything. It is triggered by the server's "hit" effects (game.gd _hit), scaled by their strength,
## and only for hits you're involved in or can see up close (12 players: no strobe from across the city).

const Look = preload("res://games/sentai/look.gd")
const SentaiUI = preload("res://games/sentai/ui.gd")
const Interp = preload("res://scripts/interp.gd")
const Audio = preload("res://scripts/audio.gd")
const MusicLib = preload("res://scripts/music.gd")
const FX = preload("res://scripts/fx.gd")

## Painted sky per phase: day, sunset, a red night.
const SKY := [Color(0.55, 0.78, 0.95), Color(0.55, 0.78, 0.95), Color(0.98, 0.6, 0.35), Color(0.42, 0.1, 0.22)]
const BIG_KINDS := ["slam", "claw", "sneeze", "robot_punch", "double", "burst", "robot_hit", "rise", "fall", "final", "stomp", "beam"]

var m   # the mode (game.gd)
var ui = null
var ui_layer: CanvasLayer = null
var kmodels := {}      # pid -> {node, nm, form, st, ...}
var robots := {}       # squad index -> {node, pos, yaw, pc, pt, fin, as, ...}
var suited := {}       # pid -> [colour html, helmet, belt, saved materials, char, aura]
var anim_t := 0.0      # the models' animation clock (stops during hit-stop, slows in slow motion)
var cam_mode := 0      # 0 normal, 1 big (giant / pilot), 2 bigger (final form)
var theme_on := false
var theme_player: AudioStreamPlayer = null
var beat_i := -1
var beat_rt := 0.0
var beat_last_rt := -1.0
var lit_n := 0
var hitstop := 0.0
var shake := 0.0
var fov_kick := 0.0
var slow := 1.0        # animation speed (slow motion on clashes and the finisher)
var slow_t := 0.0
var shot := {}         # the camera shot playing: {kind, t, dur, at, pair}
var sky_phase := 1
var sky_col := Color(0.55, 0.78, 0.95)
var beam_nodes := {}   # pid -> the final form's breath beam mesh
var my_pair := -1      # which kaiju/squad pair this screen belongs to (its squad index)
var my_phase := 1
var n_hitstop := 0     # (labs) hit-stops / impact frames / title cards this screen showed
var n_impact := 0
var n_cards := 0
var n_shots := 0
var frozen := false    # (screenshots) the picture holds: no new effects, the models and camera stay put


func _init(mode) -> void:
	m = mode
	ui_layer = CanvasLayer.new()
	ui_layer.layer = 5
	m.add_child(ui_layer)
	ui = SentaiUI.new()
	if OS.get_cmdline_user_args().has("--no-hud"):
		ui.visible = false   # (the vote-card picture)
	if Net.lab.begins_with("sentai_shot"):
		ui.cap_t = 7.0
	ui_layer.add_child(ui)


func caption(text: String, sub: String, c: Color) -> void:
	ui.caption(text, sub, c)


# ================================================================== effects from the server

func fx(kind: String, a: Vector3, b: Vector3, c: Color, size: float, word: String) -> void:
	if frozen:
		return
	match kind:   # (their sounds come separately: _snd)
		"boom":
			Look.boom(m, a, c, size)
		"poof":
			FX.spawn(m, "poof", a, size)
		"beam":
			Look.beam(m, a, b, c, size)
		"pop":
			Look.pop_word(m, a, word, c, size)
		"spark":
			Look.sparks(m, a, b, c, size)
		"dust":
			Look.dust_ring(m, a, c, size)
		"launch":
			Look.launch_streak(m, a, c)
		"hit":
			_hit(a, int(b.x), int(b.y), c, size, word)
		"card":   # a special's name: a cut-in for the people in that fight, a word in the world for everyone
			if int(b.y) == my_pair or int(b.x) == Net.my_id():
				ui.card(word, c, int(b.x) == Net.my_id())
				n_cards += 1
			else:
				Look.pop_word(m, a, word, c, 0.8 * size)
		"shot":
			if int(b.y) == my_pair or (int(b.x) > 0 and int(b.x) == Net.my_id()):
				_start_shot(word, a, size, int(b.x), int(b.y))


func _hit(at: Vector3, by: int, victim: int, c: Color, s: float, kind: String) -> void:
	var me := Net.my_id()
	var cam: Camera3D = m.get_viewport().get_camera_3d() if m.is_inside_tree() else null
	var d := cam.global_position.distance_to(at) if cam != null else 0.0
	var big := kind in BIG_KINDS
	var mine := by == me or victim == me
	if not mine and d > (60.0 if big else 22.0):
		return
	var near := 1.0 if mine else clampf(1.4 - d / (60.0 if big else 22.0), 0.3, 1.0)
	var hs := (0.07 + 0.1 * s) if big else (0.03 + 0.055 * s)
	hitstop = maxf(hitstop, minf(hs * near, 0.42))
	shake = maxf(shake, (0.12 if big else 0.06) * s * near)
	fov_kick = maxf(fov_kick, (3.0 if big else 2.0) * s * near)
	n_hitstop += 1
	if s >= 0.7:
		ui.flash(c, clampf(0.1 + 0.08 * s, 0.0, 0.4) * near)
	if s >= 1.2 and cam != null and not cam.is_position_behind(at):
		ui.impact(cam.unproject_position(at), c, s)
		n_impact += 1


func _start_shot(kind: String, at: Vector3, dur: float, kid: int, pair: int) -> void:
	shot = {"kind": kind, "t": 0.0, "dur": dur, "at": at, "kid": kid, "pair": pair}
	n_shots += 1
	if kind == "clash":
		slow = 0.3
		slow_t = dur * 0.8
	if kind == "final":
		ui.final_cut(m.PAL[pair % 2], m.FINISH_ANIM)


## Where the shot's camera sits and what it looks at, this frame. null = no shot.
func _shot_xf():
	if shot.is_empty():
		return null
	var kind: String = shot.kind
	var at: Vector3 = shot.at
	var t: float = shot.t
	var rob = robots.get(int(shot.pair), {})
	var rpos: Vector3 = rob.pos if not rob.is_empty() else at
	var ryaw: float = float(rob.yaw) if not rob.is_empty() else 0.0
	var kpos := at
	var km: Dictionary = kmodels.get(int(shot.kid), {})
	if not km.is_empty():
		kpos = (km.node as Node3D).global_position
	var look := Vector3.ZERO
	var center := kpos
	var dir := Vector3.ZERO
	var dist := 0.0
	var y := 0.0
	match kind:
		"grow":   # low, looking up at it as it grows
			dir = _dir_from(kpos)
			dist = 14.0
			y = 1.5
			look = kpos + Vector3.UP * (3.0 + 6.0 * clampf(t / 3.0, 0.0, 1.0))
		"robot":   # the low shot looking up at DAI-YARDOH
			center = rpos
			var f := Vector3(-sin(ryaw), 0, -cos(ryaw))
			dir = (f + Vector3(f.z, 0, -f.x) * 0.4).normalized()
			dist = 11.0
			y = 1.0
			look = rpos + Vector3.UP * 9.5
		"fall", "rise":
			dir = _dir_from(kpos)
			dist = 28.0
			y = 3.0
			look = kpos + Vector3.UP * (4.0 if kind == "fall" and t < 2.5 else 11.0)
		"clash", "final":   # side-on between the two of them, slowly pushing in
			center = (rpos + kpos) * 0.5
			center.y = 0.0
			var ax := (kpos - rpos)
			ax.y = 0.0
			ax = ax.normalized() if ax.length() > 0.1 else Vector3.FORWARD
			dir = Vector3(ax.z, 0, -ax.x)
			if dir.dot(_dir_from(center)) < 0.0:
				dir = -dir
			dist = 26.0
			y = 13.0   # (above the roofs, or a tower stands in the way)
			look = center + Vector3.UP * 7.0
		_:
			return null
	if not shot.has("o"):
		shot["o"] = _clear_spot(center, dir, dist, y)
	var o: Vector3 = shot.o
	if kind in ["clash", "final"]:   # push in slowly
		var push := clampf(t / maxf(float(shot.dur), 0.1), 0.0, 1.0)
		o = o.lerp(Vector3(center.x, o.y, center.z), 0.25 * push)
	return [o, look]


## A camera spot dist away from center along dir at height y, turned round it until it's clear of the standing
## buildings and of the giants and robots (low shots in a dense cardboard city otherwise end up inside a tower).
func _clear_spot(center: Vector3, dir: Vector3, dist: float, y: float) -> Vector3:
	for k in 13:
		var ang := (0.0 if k == 0 else 0.35 * ceilf(k / 2.0) * (1.0 if k % 2 == 1 else -1.0))
		var d := dir.rotated(Vector3.UP, ang)
		var o := center + d * dist
		o.y = y
		if _spot_free(o):
			return o
	var hi := center + dir * dist
	hi.y = y + 8.0
	return hi


func _spot_free(o: Vector3) -> bool:
	for i in m.city.size():
		var b: Dictionary = m.city[i]
		if b.up and m._bdist(i, o) < 1.5 and o.y < float((b.s as Vector3).y) + 1.0:
			return false
	for km in kmodels.values():
		var p: Vector3 = (km.node as Node3D).global_position
		if Vector2(o.x - p.x, o.z - p.z).length() < 1.4 * (km.node as Node3D).scale.x:
			return false
	for r in robots.values():
		var p: Vector3 = r.pos
		if Vector2(o.x - p.x, o.z - p.z).length() < 6.0:
			return false
	return true


func _dir_from(at: Vector3) -> Vector3:
	var me = m.game.players_by_peer.get(Net.my_id())
	var from: Vector3 = Interp.drawn_pos(me) if me != null and is_instance_valid(me) else at + Vector3(0, 0, 20)
	var d := from - at
	d.y = 0.0
	if d.length() < 2.0:
		d = Vector3(0.6, 0, 0.8)
	return d.normalized()


func _camera(dt: float) -> void:
	var rig = m.game.get("rig")
	if rig == null or (m.game.get("_shot_cam") as Array).size() == 6:
		return   # (a --cam screenshot holds the camera)
	shake = maxf(0.0, shake - dt * 1.6)
	fov_kick = maxf(0.0, fov_kick - dt * 14.0)
	var jit := Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)) * shake * (6.0 if cam_mode > 0 else 2.0)
	rig.extra_fov = -fov_kick
	var xf = _shot_xf()
	if xf != null:
		shot.t = float(shot.t) + dt
		var o: Vector3 = xf[0] + jit
		var look: Vector3 = xf[1]
		var d := look - o
		if float(shot.t) <= dt * 1.5:   # point the view once; after that you can still look round (not a cutscene)
			rig.yaw = atan2(-d.x, -d.z)
			rig.pitch = rad_to_deg(atan2(d.y, Vector2(d.x, d.z).length()))
		rig.override_xf = Transform3D(Basis.looking_at(d.normalized() if d.length() > 0.1 else Vector3.FORWARD), o)
		rig.override_look = true
		rig.focus_offset = Vector3.ZERO
		if float(shot.t) >= float(shot.dur):
			shot = {}
			rig.override_xf = null
			rig.override_look = false
		if Net.lab == "sentai_net_client":
			m.lab_c["shots"] = n_shots
		return
	rig.focus_offset = jit


# ================================================================== every frame

func process(dt: float) -> void:
	if frozen:
		return
	var cl: Dictionary = m._cl
	var game = m.game
	hitstop = maxf(0.0, hitstop - dt)
	slow_t = maxf(0.0, slow_t - dt)
	if slow_t <= 0.0:
		slow = 1.0
	var adt := 0.0 if hitstop > 0.0 else dt * slow
	anim_t += adt
	var me := Net.my_id()
	_find_pair(cl, me)
	ui.feed(cl, me, my_phase)
	ui.hold = hitstop > 0.0
	_sync_sounds(dt, me)
	var hide := {}
	var play: bool = str(cl.get("ph", "")) in ["play", "countdown"]
	# ---- kaiju
	var seen := {}
	for k in cl.get("k", []):
		var pid: int = int(k[0])
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or not play:
			continue
		seen[pid] = true
		hide[pid] = true
		_draw_kaiju(pid, p, k, dt, adt)
	for pid in kmodels.keys():
		if not seen.has(pid):
			(kmodels[pid].node as Node3D).queue_free()
			kmodels.erase(pid)
			_beam(pid, null, 0.0, 0.0)
	# ---- robots
	var ss: Array = cl.get("s", [])
	var hs: Dictionary = cl.get("h", {})
	for i in ss.size():
		var s: Array = ss[i]
		var st: int = int(s[0])
		var r: Dictionary = robots.get(i, {})
		if st in [1, 2, 3] and play:
			r = _draw_robot(i, s, r, dt, adt)
			for q in s[5]:
				if int(q) != 0:
					hide[int(q)] = true
		elif not r.is_empty():
			(r.node as Node3D).queue_free()
			robots.erase(i)
	for i in robots.keys():
		if i >= ss.size():
			(robots[i].node as Node3D).queue_free()
			robots.erase(i)
	# ---- bodies: hide the ones inside a costume / giant / robot, suit up the heroes
	for p in m.players():
		var pid: int = p.peer_id
		var vis = p.get("_visual")
		var h: bool = hide.has(pid)
		if vis is Node3D:
			(vis as Node3D).visible = not h
		var lab = p.get("_label")
		if lab is Label3D:
			(lab as Label3D).transparency = 1.0 if h else 0.0
		var hd = hs.get(pid, hs.get(str(pid), null))
		if hd != null and play:
			_suit(p, m.PAL[int(hd[0]) % 2][int(hd[1])], bool(hd[2]), bool(hd[3]))
		else:
			_unsuit(p)
	# ---- camera: pull out while you're a giant or inside the robot (further for the final form)
	var want := 0
	if hide.has(me) and not _small_kaiju(cl, me):
		want = 2 if my_phase >= 3 else 1
	if want != cam_mode and game.get("rig") != null:
		cam_mode = want
		game.rig.dist_max = [16.0, 40.0, 50.0][want]
		game.rig.dist = [m.cam_dist, 24.0, 30.0][want]
	if Net.lab == "sentai_net_client" and want > 0:
		m.lab_c["cam_big"] = true
		m.lab_c["cam_dist"] = game.rig.dist if game.get("rig") != null else 0.0
	_camera(dt)
	_sky(dt, play)
	# ---- the theme song plays while a robot is out
	var robot_out := false
	for s in ss:
		if int(s[0]) in [1, 2, 3]:
			robot_out = true
	if robot_out != theme_on and play:
		_theme(robot_out)
	elif not play and theme_on:
		_theme(false)


## My fight: my squad (a hero) or the squad my kaiju faces; its phase drives the sky, the tint and the phase strip.
func _find_pair(cl: Dictionary, me: int) -> void:
	var hs: Dictionary = cl.get("h", {})
	var hd = hs.get(me, hs.get(str(me), null))
	var pair := 0
	if hd != null:
		pair = int(hd[0])
	for k in cl.get("k", []):
		if int(k[0]) == me:
			pair = int(k[17])
	my_pair = pair
	var ph := 1
	for k in cl.get("k", []):
		if int(k[17]) == pair:
			ph = int(k[16])
	if cl.get("k", []).size() > 0:
		my_phase = ph


func _draw_kaiju(pid: int, p, k: Array, dt: float, adt: float) -> void:
	var st: int = int(k[1])
	var form: int = int(k[11])
	var rising := st == 5
	var u := 0.0   # (rising) 0 -> 1
	if rising:
		u = clampf(1.0 - float(k[9]) / m.RISE_T, 0.0, 1.0)
	var look_form := 2 if form >= 2 or (rising and u > 0.5) else 0
	var km: Dictionary = kmodels.get(pid, {})
	if km.is_empty() or int(km.nm) != int(k[10]) or int(km.lf) != look_form:
		var old_at := Vector3.ZERO
		if not km.is_empty():
			old_at = (km.node as Node3D).global_position
			(km.node as Node3D).queue_free()
		var kd: Array = m.KAIJU[int(k[10])]
		var node := Look.kaiju(kd[1], kd[2], kd[3]) if look_form == 0 else Look.kaiju_final(kd[1], kd[2], kd[3])
		m.add_child(node)
		if not km.is_empty():
			node.global_position = old_at
			if look_form == 2:
				Look.boom(m, old_at + Vector3.UP * 6.0, Color(0.95, 0.25, 0.7), 6.0)
		var keep_sw: int = int(k[5]) if km.is_empty() else int(km.sw)
		km = {"node": node, "nm": int(k[10]), "lf": look_form, "st": -1, "sw": keep_sw, "br": int(k[6]), "sw_t": 9.0, "br_t": 9.0,
			"last": Vector3.ZERO, "walk": 0.0, "g_t": 0.0, "wind": 0, "spin": 0.0, "lift": 0.0, "wreck": false}
		kmodels[pid] = km
	var node: Node3D = km.node
	if st != int(km.st):
		if st == 1:
			km.g_t = 0.0
		if st == 4:
			Look.boom(m, node.global_position + Vector3.UP * 7.0, Color(1, 0.5, 0.1), 7.0)
		if st == 5:
			km.wreck = false
		km.st = st
	var wind: int = int(k[12])
	var wp: float = float(k[13])
	if int(km.wind) != wind:
		if int(km.wind) == 1:
			km.sw_t = 0.0   # the claw comes down
		if int(km.wind) == 2:
			km.br_t = 0.0   # CHOO
		km.wind = wind
	km.sw_t = float(km.sw_t) + adt
	km.br_t = float(km.br_t) + adt
	km.g_t = float(km.g_t) + adt
	if hitstop > 0.0 and st != 0:
		node.position += Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)) * 0.06 * node.scale.x   # (the held frame shudders)
		return
	var dp: Vector3 = Interp.drawn_pos(p)
	var at := Vector3(dp.x, 0.0, dp.z)
	var scl := 1.0
	var yaw := float(k[4])
	var tilt := 0.0
	if st == 0:
		at = dp - Vector3(0, 0.85, 0)
		var vis = p.get("_visual")
		if vis is Node3D:
			var f: Vector3 = -(vis as Node3D).global_basis.z
			yaw = atan2(-f.x, -f.z) + PI
		if bool(k[15]):   # launched: it tumbles
			tilt = sin(anim_t * 9.0) * 0.6 - 0.4
	elif st == 1:
		scl = lerpf(1.0, m.GIANT_SCALE, smoothstep(0.0, m.GROW_ANIM, float(km.g_t)))
	elif rising:   # it topples back, lies there while the wreckage flies into it, then rises bigger
		var down := smoothstep(0.0, 0.25, u) * (1.0 - smoothstep(0.6, 0.85, u))
		tilt = down * 1.35
		at.y = -down * 2.0
		scl = lerpf(m.GIANT_SCALE, m.FINAL_SCALE, smoothstep(0.55, 0.95, u))
		if u > 0.25 and not bool(km.wreck):
			km.wreck = true
			Look.wreckage_in(m, m.city, m._cl_flat.keys(), node.global_position + Vector3.UP * 4.0, m.RISE_T * 0.4)
	elif form >= 2:
		scl = m.FINAL_SCALE
	else:
		scl = m.GIANT_SCALE
	var moved := Vector2(at.x - (km.last as Vector3).x, at.z - (km.last as Vector3).z).length() / maxf(dt, 0.001)
	km.last = at
	km.walk = lerpf(float(km.walk), clampf(moved / (5.0 if st == 0 else m.GIANT_SPEED), 0.0, 1.0), 1.0 - exp(-8.0 * dt))
	# wind-ups: the telegraph
	var lift := 0.0
	var spin := 0.0
	var cock := 0.0
	var charge := 0.0
	match wind:
		1:
			cock = wp
		2:
			charge = wp * 0.7
		3:
			lift = sin(clampf(wp, 0.0, 1.0) * PI * 0.5) * 0.45 * scl
		4:
			charge = wp if float(k[14]) < -8.0 else 1.0
		5:
			spin = wp * TAU
	km.spin = lerpf(float(km.spin), spin, 0.5) if spin > 0.0 else 0.0
	at.y += lift
	node.visible = st != 4
	node.global_position = at
	node.rotation = Vector3(tilt, lerp_angle(node.rotation.y, yaw, 1.0 - exp(-12.0 * dt)) if spin == 0.0 else yaw + float(km.spin), 0)
	node.scale = Vector3.ONE * scl
	if st in [0, 2] and float(km.walk) > 0.3 and wind == 0:
		var stp := int(floor(anim_t * 7.0 / PI))   # (Look.pose_kaiju's stride: sin(t * 7))
		if stp != int(km.get("stp", -1)):
			m._play("st_kaiju_step", at, 0.55 if st == 0 else (2.0 if form < 2 else 2.4), 1.3 if st == 0 else (0.85 if form < 2 else 0.72))
		km["stp"] = stp
	var swipe := clampf(1.0 - absf(float(km.sw_t) - 0.2) / 0.25, 0.0, 1.0) - cock * 0.6
	var breath := clampf(1.0 - absf(float(km.br_t) - 0.3) / 0.4, 0.0, 1.0) + charge
	Look.pose_kaiju(node, float(km.walk), anim_t, swipe, breath, 1.0 if st == 3 else 0.0)
	Look.glow_kaiju(node, charge, anim_t)
	# the final form's breath beam, sweeping
	var ba := float(k[14])
	if ba > -8.0 and st == 2:
		var y := yaw + ba
		var dir := Vector3(-sin(y), 0, -cos(y))
		_beam(pid, node.global_position + Vector3.UP * 2.3 * scl + dir * 2.0, y, scl)
	else:
		_beam(pid, null, 0.0, 0.0)


## The final form's breath beam: one long glowing box from its mouth, along the sweep.
func _beam(pid: int, from, yaw: float, scl: float) -> void:
	var b = beam_nodes.get(pid)
	if from == null:
		if b != null and is_instance_valid(b):
			(b as Node3D).queue_free()
		beam_nodes.erase(pid)
		return
	if b == null or not is_instance_valid(b):
		b = Look.breath_beam(m.BEAM_SWEEP_R)
		m.add_child(b)
		beam_nodes[pid] = b
	var n: Node3D = b
	n.global_position = from
	n.rotation = Vector3(-0.12, yaw, 0)
	n.scale = Vector3.ONE * (0.9 + 0.15 * sin(anim_t * 40.0)) * maxf(scl / 6.5, 0.8)


func _draw_robot(i: int, s: Array, r: Dictionary, dt: float, adt: float) -> Dictionary:
	var st: int = int(s[0])
	if r.is_empty():
		var cols := {}
		for j in m.SLOTS.size():
			cols[m.SLOTS[j]] = m.PAL[i % 2][j]
		var node := Look.robot(cols)
		m.add_child(node)
		r = {"node": node, "pos": s[2], "yaw": float(s[3]), "pc": (s[6] as Array).duplicate(), "pt": {}, "fin": 0.0, "as": 0.0 if st == 1 else m.ASSEMBLE_T,
			"fl": 0 if st == 1 else 6, "lk": 0 if st == 1 else 6, "fan": st != 1, "stp": -1, "fs": 0, "sup": 0, "sfl": false, "slk": false}
		robots[i] = r
		Look.boom(m, (s[2] as Vector3) + Vector3.UP * 6.0, Color(0.3, 0.8, 1.0), 4.0)
	var node: Node3D = r.node
	if hitstop > 0.0:
		node.position = (r.pos as Vector3) + Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)) * 0.08
		return r
	r.pos = (r.pos as Vector3).lerp(s[2], 1.0 - exp(-10.0 * dt))
	r.yaw = lerp_angle(float(r.yaw), float(s[3]), 1.0 - exp(-10.0 * dt))
	node.global_position = r.pos
	node.rotation = Vector3(0, float(r.yaw), 0)
	var pc: Array = s[6]
	var punch := {}
	for j in m.SLOTS.size():
		var slot: String = m.SLOTS[j]
		if int(pc[j]) != int((r.pc as Array)[j]):
			(r.pc as Array)[j] = int(pc[j])
			r.pt[slot] = 0.0
		r.pt[slot] = float(r.pt.get(slot, 9.0)) + adt
		var t: float = r.pt[slot]
		if slot.begins_with("arm"):   # wind back (ARM_WIND), then the punch shoots out
			punch[slot] = -0.45 * smoothstep(0.0, m.ARM_WIND, t) if t < m.ARM_WIND else sin(clampf((t - m.ARM_WIND) / 0.32, 0.0, 1.0) * PI)
		else:
			punch[slot] = clampf(t / 0.35, 0.0, 1.0) if t < 0.35 else 0.0
	var blk: Array = s[7]
	var block := {"arm_r": 1.0 if bool(blk[1]) else 0.0, "arm_l": 1.0 if bool(blk[2]) else 0.0}
	r.as = float(r.as) + adt
	var assemble := clampf(float(r.as) / m.ASSEMBLE_T, 0.0, 1.0)
	r.fin = float(r.fin) + adt if st == 3 else 0.0
	var sup: int = int(s[12])
	var sp := 1.0 if sup == 2 else (float(s[13]) if sup == 1 else 0.0)
	_robot_sounds(r, st, float(r.as) / m.ASSEMBLE_T, float(s[11]), sup, sp)
	Look.pose_robot(node, float(s[11]), anim_t, punch, block, float(s[4]), float(r.fin) if st == 3 else 0.0, assemble, sp if sup > 0 else -1.0)
	return r


## DAI-YARDOH's sounds that follow its drawing: each limb whooshes in and CLUNKs on (Look.limb_*_at), the combine
## fanfare once it's whole, a servo footstep per stride, GOLD's cannon docking, the saber's shing and slash during
## the FINAL ATTACK.
func _robot_sounds(r: Dictionary, st: int, asm: float, walk: float, sup: int, sp: float) -> void:
	var at: Vector3 = (r.pos as Vector3) + Vector3.UP * 7.0
	while int(r.fl) < 6 and asm >= Look.limb_fly_at(int(r.fl)):
		m._play("st_limb_fly", at + Vector3.UP * 4.0, 1.4, 0.9 + 0.08 * int(r.fl))
		r.fl = int(r.fl) + 1
	while int(r.lk) < 6 and asm >= Look.limb_lock_at(int(r.lk)):
		m._play("st_limb_lock", at, 1.8, [0.8, 0.85, 0.95, 1.0, 1.15, 1.25][int(r.lk)])
		r.lk = int(r.lk) + 1
	if not bool(r.fan) and asm >= 1.05:
		r.fan = true
		m._play("st_gattai_hit", at, 2.0)
	if sup == 1 and not bool(r.sfl):
		r.sfl = true
		m._play("st_limb_fly", at + Vector3.UP * 8.0, 2.0, 0.7)
	if sup >= 1 and sp >= Look.SUPER_LOCK and not bool(r.slk):
		r.slk = true
		m._play("st_limb_lock", at + Vector3.UP * 3.0, 2.2, 0.7)
		m._play("st_gattai_hit", at, 2.2, 0.9)
		Look.boom(m, at + Vector3.UP * 3.0, Color(1.0, 0.8, 0.3), 3.0)
	if sup == 0:
		r.sfl = false
		r.slk = false
	if st in [2, 3] and walk > 0.25:
		var stp := int(floor(anim_t * 3.2 / PI))   # (Look.pose_robot's stride: sin(t * 3.2))
		if stp != int(r.stp):
			m._play("st_robot_step", r.pos as Vector3, 2.0, randf_range(0.9, 1.05))
		r.stp = stp
	if st == 3:
		var f := float(r.fin)
		if int(r.fs) == 0 and f > 0.05:
			r.fs = 1
			m._play("st_saber_shing", at + Vector3.UP * 3.0, 2.0)
		elif int(r.fs) == 1 and f >= Look.FIN_SLASH:
			r.fs = 2
			m._play("st_slash", at, 2.0)
		elif int(r.fs) == 2 and f >= Look.FIN_FREEZE:
			r.fs = 3
			ui.freeze_frame(m.FINISH_ANIM - Look.FIN_FREEZE)
			n_impact += 1
			hitstop = maxf(hitstop, m.FINISH_ANIM - Look.FIN_FREEZE - 0.05)   # the freeze frame
	else:
		r.fs = 0


## The sync window's beat (a tick per beat) and a chime for each pip that lights, for my squad only.
func _sync_sounds(dt: float, me: int) -> void:
	var cl: Dictionary = m._cl
	var hs: Dictionary = cl.get("h", {})
	var hd = hs.get(me, hs.get(str(me), null))
	var ss: Array = cl.get("s", [])
	if hd == null or int(hd[0]) >= ss.size() or int(ss[int(hd[0])][8]) == 0:
		beat_i = -1
		lit_n = 0
		return
	var s: Array = ss[int(hd[0])]
	var rt := float(cl.get("rt", 0.0))
	if rt != beat_last_rt:
		beat_last_rt = rt
		beat_rt = rt
	else:
		beat_rt += dt
	var bt := maxf(0.2, float(cl.get("bt", m.BEAT)))
	var bi := int(floor(beat_rt / bt))
	if beat_i >= 0 and bi != beat_i:
		m._play("st_beat", null, 0.8)
	beat_i = bi
	var lit := 0
	for pip in s[9]:
		if bool(pip[2]):
			lit += 1
	if lit > lit_n:
		m._play("st_sync", null, 0.8)
	lit_n = lit


func _small_kaiju(cl: Dictionary, pid: int) -> bool:
	for k in cl.get("k", []):
		if int(k[0]) == pid:
			return int(k[1]) == 0
	return false


## The painted sky follows my fight's phase: day (street), sunset (giant), a red night (final form).
func _sky(dt: float, play: bool) -> void:
	var want: Color = SKY[clampi(my_phase if play else 1, 0, 3)]
	if m.labs != null and Net.lab.begins_with("sentai_shot"):
		sky_col = want
	sky_col = sky_col.lerp(want, 1.0 - exp(-1.5 * dt))
	for mat in m.sky_mats:
		(mat as StandardMaterial3D).albedo_color = sky_col


func _suit(p, c: Color, armed: bool, mx: bool) -> void:
	var pid: int = p.peer_id
	var cur: Array = suited.get(pid, [])
	var key := c.to_html()
	if cur.is_empty() or str(cur[0]) != key or not is_instance_valid(cur[1]) or not is_same(cur[4], p.get("_char")):
		_unsuit(p)
		var vis = p.get("_visual")
		var ch = p.get("_char")
		if not (vis is Node3D):
			return
		var saved := []
		if ch is Node:
			var mt := Look.mat(c)
			for mi in (ch as Node).find_children("*", "MeshInstance3D", true, false):
				saved.append([mi, (mi as MeshInstance3D).material_override])
				(mi as MeshInstance3D).material_override = mt
		var hel := Look.helmet(c)
		(vis as Node3D).add_child(hel)
		hel.position = Vector3(0, 0.63, 0)
		var belt := Look.belt()
		(vis as Node3D).add_child(belt)
		belt.position = Vector3(0, -0.08, 0)
		var aura := Look.aura(c)
		(vis as Node3D).add_child(aura)
		aura.position = Vector3(0, -0.85, 0)
		cur = [key, hel, belt, saved, ch, aura]
		suited[pid] = cur
	# the special is armed: a ring of the hero's colour spins at their feet (MAX: bigger, brighter)
	var au: Node3D = cur[5]
	au.visible = armed
	if armed:
		au.rotation.y = anim_t * 6.0
		au.scale = Vector3.ONE * ((1.5 if mx else 1.0) + 0.08 * sin(anim_t * 12.0))


func _unsuit(p) -> void:
	var pid: int = p.peer_id if p != null else 0
	if not suited.has(pid):
		return
	var cur: Array = suited[pid]
	suited.erase(pid)
	for n in [cur[1], cur[2], cur[5]]:
		if is_instance_valid(n):
			(n as Node).queue_free()
	for e in cur[3]:
		if is_instance_valid(e[0]):
			(e[0] as MeshInstance3D).material_override = e[1]


func cleanup() -> void:
	if m.game == null:
		return
	for p in m.players():
		var vis = p.get("_visual")
		if vis is Node3D:
			(vis as Node3D).visible = true
		var lab = p.get("_label")
		if lab is Label3D:
			(lab as Label3D).transparency = 0.0
		_unsuit(p)
	var rig = m.game.get("rig")
	if rig != null:
		if cam_mode > 0:
			rig.dist_max = 16.0
			rig.dist = 7.5
		rig.override_xf = null
		rig.override_look = false
		rig.focus_offset = Vector3.ZERO
		rig.extra_fov = 0.0
	if theme_on:
		_theme(false)


func _theme(on: bool) -> void:
	theme_on = on
	if Audio.i == null:
		return
	if on:
		if theme_player == null:
			theme_player = AudioStreamPlayer.new()
			theme_player.bus = "Music" if AudioServer.get_bus_index("Music") >= 0 else "Master"
			var bytes := FileAccess.get_file_as_bytes("res://games/sentai/theme.ogg")
			if not bytes.is_empty():
				var st := AudioStreamOggVorbis.load_from_buffer(bytes)
				st.loop = true
				theme_player.stream = st
			m.add_child(theme_player)
		Audio.music("")
		if theme_player.stream != null:
			theme_player.play()
	else:
		if theme_player != null:
			theme_player.stop()
		if m.is_inside_tree():
			Audio.music(MusicLib.set_for("sentai", m))
