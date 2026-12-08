extends Node3D
## ARTILLERY (working title): everything you see and press (every non-dedicated peer, including the host).
## - Terrain: chunk meshes from terrain_mesh.gd; craters arrive as ordered events and only the touched chunks are
##   rebuilt. After every turn the server's chunk hashes are compared with ours; differing chunks are asked for.
## - Units from the 20 Hz snapshots (smoothed), with a name + HP tag in the squad's colour, a coloured helmet,
##   a grave where they fell. The active unit carries the detonator timer (its dial is the turn clock).
## - Shots: drawn from the server's 30 Hz snapshots (interpolated); a launch event makes the model, the blast or
##   splash event removes it. Nothing is simulated here (no float desync can show).
## - Wind: windsocks on poles behind the land. The tide gauge post at each end counts rotations to sudden death.
## - Camera: side-on, long lens (the rig's close-up camera, override_xf): frames the active unit and its likely
##   targets, follows the shot in flight, holds on the blast for a second. Mouse wheel zooms. Your turn: the mouse aims ({grab} hold/release fires), {slap} opens the case.
## Headless peers (labs, a --bot client) keep only the data side: terrain, events, hash checks.

const Terrain = preload("res://games/artillery/terrain.gd")
const TMesh = preload("res://games/artillery/terrain_mesh.gd")
const Weapons = preload("res://games/artillery/weapons.gd")
const Models = preload("res://scripts/models.gd")
const Looks = preload("res://scripts/looks.gd")
const Build = preload("res://scripts/build.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const UI = preload("res://scripts/ui/theme.gd")

const FOV := 30.0
const DIST_MIN := 16.0
const DIST_MAX := 120.0
const CHUNKS_PER_FRAME := 2   # (a chunk rebuild is ~8-10 ms in GDScript: a 4-chunk blast spreads over 2 frames)

var mode
var terrain = null
var shared := false             # the host: the server's own grid (craters are already stamped)
var visual := true
var _chunks := {}               # cid -> MeshInstance3D
var _dirty := {}
var _roster: Array = []
var _sq_of := {}                # uid -> squad index
var _uv := {}                   # uid -> {"n": Node3D, "m": model, "l": Label3D, "hp": int, ...}
var _upos := {}                 # uid -> Vector2 target
var st := {}                    # last state
var _shots := {}                # sid -> {"s": Shot, "n": Node3D, "acc": float, "stop": float, "trail": float}
var _wind := 0.0
var _sea := Terrain.SEA0
var _sea_node: Node3D = null
var _socks: Array = []
var _gauges: Array = []
var _timer: Node3D = null
var _timer_l: Label3D = null
var _arrow: Node3D = null
var _gun: Node3D = null
var _dots: Array = []
var _reticle: Node3D = null
var _strike: Node3D = null
var _focus := Vector3(60, 20, 0)
var _dist := 55.0
var _user_zoom := false
var _last_shot_t := -10.0
var _t := 0.0
var _beep := -1
var _scenery := false
# input / UI
var _ui: CanvasLayer = null
var _panel: PanelContainer = null
var _wbtns: Array = []
var _fbtns: Array = []
var _prev_slap := false
var _prev_keys := 0
var _block_fire := 0.0
var _my_turn := false
# hash checks (and the art_net lab's client report)
var checks := 0
var mismatched := 0
var healed := 0
var skipped := 0
var gaps := 0
var _pending_fix := {}
var _corrupt_done := false
var _rep_t := 0.0


func _init(m) -> void:
	mode = m
	visual = DisplayServer.get_name() != "headless"
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--art-dist="):
			_shot_dist = float(str(a).get_slice("=", 1))


func _exit_tree() -> void:
	var g = mode.game if mode != null else null
	if g != null and g.rig != null:
		g.rig.override_xf = null
		if g.rig.close_cam != null:
			g.rig.close_cam.fov = 50


# ------------------------------------------------------------------ level

func set_terrain(t, is_shared: bool) -> void:
	terrain = t
	shared = is_shared
	_rebuild_all()


## Practice starts over (game.gd practice_reset): drop every unit, hazard and shot drawn so far.
func reset_match() -> void:
	for v in _uv.values():
		(v.n as Node3D).queue_free()
	_uv.clear()
	_upos.clear()
	_sq_of.clear()
	_roster = []
	for d in _props.values():
		(d.n as Node3D).queue_free()
	_props.clear()
	for sid in _shots.keys():
		_drop_shot(sid)
	_pending_fix.clear()
	_sea = Terrain.SEA0
	st = {}


func on_level(d: Dictionary) -> void:
	if terrain != null and terrain.map_id == str(d.map) and terrain.seed_n == int(d.seed) and terrain.squads == int(d.squads):
		return
	var t := Terrain.new()
	t.generate(str(d.map), int(d.seed), int(d.squads))
	set_terrain(t, false)


func on_grid(p: Dictionary) -> void:
	if shared:
		return
	var t := Terrain.new()
	t.unpack(p)
	set_terrain(t, false)


func _rebuild_all() -> void:
	for c in _chunks.values():
		c.queue_free()
	_chunks.clear()
	_dirty.clear()
	if not visual or terrain == null:
		return
	for cid in terrain.chunks_x() * terrain.chunks_y():
		_dirty[cid] = true
	_build_scenery()
	_focus = Vector3(terrain.width_m() * 0.5, 22.0, 0)


func on_chunks(cids: PackedInt32Array, data: Array, _seq: int) -> void:
	if shared or terrain == null:
		return
	for i in cids.size():
		terrain.set_chunk_bytes(cids[i], data[i])
		_dirty[cids[i]] = true
		if _pending_fix.has(cids[i]):
			_pending_fix.erase(cids[i])
			healed += 1


# ------------------------------------------------------------------ events

func on_ev(ev: Array, local: bool) -> void:
	if terrain == null:
		return
	match str(ev[0]):
		"c":   # crater + blast
			var cids: Array
			if local or shared:
				cids = terrain.chunks_in(int(floor((ev[2] - ev[4]) / 4.0)) - 2, int(floor((ev[3] - ev[4]) / 4.0)) - 2,
					int(ceil((ev[2] + ev[4]) / 4.0)) + 2, int(ceil((ev[3] + ev[4]) / 4.0)) + 2)
			elif int(ev[1]) <= terrain.seq:
				skipped += 1   # (already in the grid we were sent: a late joiner's pack)
				cids = []
			else:
				if int(ev[1]) != terrain.seq + 1:
					gaps += 1   # (the hash check after the turn heals it)
				cids = terrain.crater_q(int(ev[2]), int(ev[3]), int(ev[4]))
				terrain.seq = int(ev[1])
			_mark(cids)
			var p := Vector3(ev[2] / 16.0, ev[3] / 16.0, 0.3)
			_hold_p = p
			_hold_t = HOLD_IMPACT
			_drop_shot(int(ev[5]))
			if visual:
				_boom(p, ev[4] / 16.0)
		"p":   # a steel plate (a terrain event like a crater)
			var cids: Array
			if local or shared:
				cids = terrain.chunks_in(int(floor((ev[2] - ev[4]) / 4.0)) - 2, int(floor((ev[3] - ev[5]) / 4.0)) - 2,
					int(ceil((ev[2] + ev[4]) / 4.0)) + 2, int(ceil((ev[3] + ev[5]) / 4.0)) + 2)
			elif int(ev[1]) <= terrain.seq:
				skipped += 1
				cids = []
			else:
				if int(ev[1]) != terrain.seq + 1:
					gaps += 1
				cids = terrain.plate_q(int(ev[2]), int(ev[3]), int(ev[4]), int(ev[5]))
				terrain.seq = int(ev[1])
			_mark(cids)
			if visual:
				Audio.at("clunk", Vector3(ev[2] / 16.0, ev[3] / 16.0, 0), 1.0)
		"m":
			if visual and _props.has(int(ev[1])):
				Audio.at("kart_beep", (_props[int(ev[1])].n as Node3D).position, 0.9, 1.4)
		"q":
			var pid := int(ev[1])
			if _props.has(pid):
				var pn: Node3D = _props[pid].n
				if visual and int(ev[2]) == 1:
					Fx.spawn(self, "splash", Vector3(pn.position.x, _sea, 0.2), 0.8)
				pn.queue_free()
				_props.erase(pid)
		"l":
			_launch(ev)
		"s":
			var sid := int(ev[1])
			_drop_shot(sid)
			if visual and float(ev[3]) < _sea + 2.0:
				Fx.spawn(self, "splash", Vector3(ev[2], _sea, 0.3), 1.2)
				Audio.at("splash", Vector3(ev[2], _sea, 0), 0.8)
		"g":
			if visual:
				_tracer(Vector2(ev[2], ev[3]), Vector2(ev[4], ev[5]))
		"d":
			_on_death(int(ev[1]), int(ev[2]) == 1)
		"f":
			if visual and _uv.has(int(ev[1])):
				Audio.at("oof", (_uv[int(ev[1])].n as Node3D).position, 0.8)
		"w":
			_sea = float(ev[1])
		"h":
			if not local and not shared:
				_check_hashes(int(ev[1]), ev[3])


## Chunks to redraw after a terrain event: the touched ones and every chunk below them (their cave back walls
## depend on the ground above).
func _mark(cids: Array) -> void:
	var cxn: int = terrain.chunks_x()
	for cid in cids:
		var c := int(cid)
		while c >= 0:
			_dirty[c] = true
			c -= cxn


func _check_hashes(turn: int, theirs: PackedInt32Array) -> void:
	# (lab: corrupt one chunk on purpose after the first check, to prove the heal path)
	if Net.lab == "art_net_client" and str(Net.local_name) == "ArtNet0" and checks == 1 and not _corrupt_done:
		_corrupt_done = true
		var cid := mini(3, terrain.chunks_x() * terrain.chunks_y() - 1)
		var b: PackedByteArray = terrain.chunk_bytes(cid)
		for k in range(0, b.size() / 2, 97):
			b[k] = 255 - b[k]
		terrain.set_chunk_bytes(cid, b)
	checks += 1
	var mine: PackedInt32Array = terrain.all_hashes()
	var bad := PackedInt32Array()
	for cid in mini(mine.size(), theirs.size()):
		if mine[cid] != theirs[cid]:
			bad.append(cid)
			_pending_fix[cid] = true
	if mine.size() != theirs.size():
		bad.append(0)
	if not bad.is_empty():
		mismatched += bad.size()
		mode.rpc_id(1, "_s_fix", bad)
	if Net.lab == "art_net_client":
		mode.rpc_id(1, "_s_lab", {"turn": turn, "checks": checks, "mismatched": mismatched, "healed": healed, "seq": terrain.seq, "skipped": skipped, "gaps": gaps,
			"full": terrain.full_hash(), "units": _upos.size(), "roster": _roster.size(), "seed": terrain.seed_n, "map": terrain.map_id})


# ------------------------------------------------------------------ roster and state

func set_roster(r: Array) -> void:
	_roster = r
	_sq_of.clear()
	for k in r.size():
		for un in r[k].units:
			_sq_of[int(un[0])] = k
			if visual and not _uv.has(int(un[0])):
				_make_unit(int(un[0]), str(un[1]), k)


func on_state(a: PackedFloat32Array, s: Dictionary) -> void:
	var was: int = int(st.get("au", -1))
	st = s
	_wind = float(s.get("wind", 0.0))
	_sea = float(s.get("sea", _sea))
	var i := 0
	while i + 4 < a.size():
		var uid := int(a[i])
		var pos := Vector2(a[i + 1], a[i + 2])
		var hp := int(a[i + 3])
		var fl := int(a[i + 4])
		_upos[uid] = pos
		if visual and _uv.has(uid):
			var v: Dictionary = _uv[uid]
			if int(v.hp) != hp:
				if hp < int(v.hp) and fl & 1:
					_popup(v, int(v.hp) - hp)
				v.hp = hp
				(v.l as Label3D).text = "%s\n%d" % [v.name, hp]
			v.fl = fl
		i += 5
	if visual:
		_props_state(s.get("pr", PackedFloat32Array()))
	var sp: PackedFloat32Array = s.get("sp", PackedFloat32Array())
	var k := 0
	while k + 2 < sp.size():
		var sid := int(sp[k])
		if _shots.has(sid):
			_shots[sid].to = Vector3(sp[k + 1], sp[k + 2], 0.3)
			_shots[sid].seen = _t
		k += 3
	var au := int(s.get("au", -1))
	if au != was and au >= 0 and visual:
		_user_zoom = false
		if int(s.get("pid", 0)) == Net.my_id():
			Audio.ui("announce", 0.7)


# ------------------------------------------------------------------ hazards (mines, fuel drums)

var _props := {}   # id -> {"n": Node3D, "light": MeshInstance3D, "armed": bool}


func _props_state(pr: PackedFloat32Array) -> void:
	var k := 0
	while k + 4 < pr.size():
		var id := int(pr[k])
		if not _props.has(id):
			_props[id] = _make_prop(int(pr[k + 1]))
		var d: Dictionary = _props[id]
		(d.n as Node3D).position = Vector3(pr[k + 2], pr[k + 3], 0)
		d.armed = int(pr[k + 4]) == 1
		k += 5


func _make_prop(kind: int) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	var light: MeshInstance3D = null
	if kind == 0:   # a mine: a dark disc with a red lamp
		var disc := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.28
		cm.bottom_radius = 0.34
		cm.height = 0.14
		disc.mesh = cm
		disc.material_override = _mat(Color(0.2, 0.22, 0.18))
		disc.position.y = 0.06
		root.add_child(disc)
		light = MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.06
		sm.height = 0.12
		light.mesh = sm
		var lm := StandardMaterial3D.new()
		lm.albedo_color = Color(1, 0.1, 0.05)
		lm.emission_enabled = true
		lm.emission = Color(1, 0.1, 0.05)
		light.material_override = lm
		light.position = Vector3(0, 0.16, 0.12)
		root.add_child(light)
	else:   # a fuel drum
		var drum := MeshInstance3D.new()
		var cm2 := CylinderMesh.new()
		cm2.top_radius = 0.33
		cm2.bottom_radius = 0.33
		cm2.height = 0.95
		drum.mesh = cm2
		drum.material_override = _mat(Color(0.75, 0.15, 0.1))
		drum.position.y = 0.47
		root.add_child(drum)
		for y in [0.2, 0.75]:
			var band := MeshInstance3D.new()
			var bm := CylinderMesh.new()
			bm.top_radius = 0.345
			bm.bottom_radius = 0.345
			bm.height = 0.06
			band.mesh = bm
			band.material_override = _mat(Color(0.3, 0.3, 0.3))
			band.position.y = y
			root.add_child(band)
	return {"n": root, "light": light, "armed": false}


func _props_tick() -> void:
	for d in _props.values():
		if d.light != null:
			var on: bool = fmod(_t, 0.25 if d.armed else 1.2) < (0.12 if d.armed else 0.15)
			(d.light as MeshInstance3D).visible = on


# ------------------------------------------------------------------ per frame

func _process(dt: float) -> void:
	_t += dt
	if terrain == null:
		return
	if not visual:
		return
	var n := 0
	for cid in _dirty.keys():
		_dirty.erase(cid)
		_build_chunk(cid)
		n += 1
		if n >= CHUNKS_PER_FRAME:
			break
	_units_tick(dt)
	_props_tick()
	_shots_tick(dt)
	_sea_tick(dt)
	_socks_tick()
	_gauges_tick()
	_active_tick()
	_camera_tick(dt)
	_ui_tick(dt)


func _physics_process(_dt: float) -> void:
	if terrain == null or mode == null:
		return
	_send_input()
	if Net.lab == "art_net_client":
		_rep_t += _dt
		if _rep_t > 2.0 and checks > 0:
			_rep_t = 0.0
			mode.rpc_id(1, "_s_lab", {"checks": checks, "mismatched": mismatched, "healed": healed, "seq": terrain.seq,
				"full": terrain.full_hash(), "units": _upos.size(), "roster": _roster.size(), "seed": terrain.seed_n, "map": terrain.map_id})


func _build_chunk(cid: int) -> void:
	var mesh: ArrayMesh = TMesh.build(terrain, cid)
	var mi: MeshInstance3D = _chunks.get(cid)
	if mesh == null:
		if mi != null:
			mi.queue_free()
			_chunks.erase(cid)
		return
	if mi == null:
		mi = MeshInstance3D.new()
		add_child(mi)
		_chunks[cid] = mi
	mi.mesh = mesh


# ------------------------------------------------------------------ units

func _make_unit(uid: int, uname: String, k: int) -> void:
	var sq: Dictionary = _roster[k]
	var col: Color = sq.color
	var root := Node3D.new()
	add_child(root)
	var look := Looks.resolve(str(sq.get("look", "")), uname + str(sq.name))
	var holder := Models.place(root, "characters/" + look, Vector3.ZERO, Vector3(0, 1.3, 0), 90.0)
	var helmet := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.2
	sm.height = 0.24
	sm.is_hemisphere = true
	helmet.mesh = sm
	var hm := StandardMaterial3D.new()
	hm.albedo_color = col
	helmet.material_override = hm
	helmet.position = Vector3(0, 1.2, 0)
	root.add_child(helmet)
	var l := Build.label(root, "%s\n%d" % [uname, 100], Vector3(0, 1.95, 0.3), 30, col.lightened(0.25))
	l.outline_modulate = Color(0.05, 0.05, 0.08)
	l.no_depth_test = true
	l.render_priority = 2
	var p: Vector2 = _upos.get(uid, Vector2.ZERO)
	root.position = Vector3(p.x, p.y, 0)
	_uv[uid] = {"n": root, "m": holder, "l": l, "hp": -1, "name": uname, "col": col, "fl": 1, "face": 1.0, "dead": false}


func _units_tick(dt: float) -> void:
	for uid in _uv:
		var v: Dictionary = _uv[uid]
		if v.dead:
			continue
		var root: Node3D = v.n
		var target: Vector2 = _upos.get(uid, Vector2(root.position.x, root.position.y))
		var to := Vector3(target.x, target.y, 0)
		root.position = to if root.position.distance_to(to) > 6.0 else root.position.lerp(to, 1.0 - exp(-18.0 * dt))
		var fl := int(v.fl)
		var face := 1.0 if fl & 4 else -1.0
		v.face = lerpf(float(v.face), face, 1.0 - exp(-12.0 * dt))
		if v.m != null:
			(v.m as Node3D).rotation_degrees.y = 90.0 * float(v.face) - 25.0 * absf(float(v.face))
			var anim := "idle"
			if not (fl & 2):
				anim = "fall"
			elif fl & 8:
				anim = "walk"
			Models.play(v.m, anim)
		var active: bool = int(st.get("au", -1)) == uid
		(v.l as Label3D).modulate = (v.col as Color).lightened(0.55) if active else (v.col as Color).lightened(0.2)
		(v.l as Label3D).font_size = 38 if active else 30


func _on_death(uid: int, drowned: bool) -> void:
	if not visual or not _uv.has(uid):
		return
	var v: Dictionary = _uv[uid]
	if v.dead:
		return
	v.dead = true
	var root: Node3D = v.n
	var p := root.position
	if drowned:
		Fx.spawn(self, "splash", Vector3(p.x, _sea, 0.2), 1.4)
		Audio.at("splash", p, 1.0)
		root.visible = false
		return
	Audio.at("oof", p, 1.0)
	# a grave marker with the unit's name (scenery only: it isn't terrain in this core)
	for ch in root.get_children():
		ch.queue_free()
	var stone := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.5, 0.7, 0.2)
	stone.mesh = bm
	var sm := StandardMaterial3D.new()
	sm.albedo_color = Color(0.55, 0.55, 0.58)
	stone.material_override = sm
	stone.position = Vector3(0, 0.3, 0)
	root.add_child(stone)
	var l := Build.label(root, str(v.name), Vector3(0, 0.95, 0.2), 22, (v.col as Color).darkened(0.1))
	l.outline_modulate = Color(0.05, 0.05, 0.08)


func _popup(v: Dictionary, n: int) -> void:
	var root: Node3D = v.n
	var l := Build.label(self, "-%d" % n, root.position + Vector3(0, 2.4, 0.4), 44, Color(1, 0.35, 0.25))
	l.outline_modulate = Color(0.1, 0.02, 0.02)
	l.no_depth_test = true
	var tw := l.create_tween()
	tw.set_parallel(true)
	tw.tween_property(l, "position:y", l.position.y + 1.6, 1.4)
	tw.tween_property(l, "modulate:a", 0.0, 1.4).set_delay(0.6)
	tw.chain().tween_callback(l.queue_free)


# ------------------------------------------------------------------ shots

func _launch(ev: Array) -> void:
	# The server flies every shot and streams it (on_state "sp"); we only draw it between snapshots.
	var sid := int(ev[1])
	var w := Weapons.get_w(int(ev[2]))
	var p := Vector3(float(ev[3]), float(ev[4]), 0.3)
	var node: Node3D = null
	if visual:
		node = Node3D.new()
		add_child(node)
		var mi := MeshInstance3D.new()
		var mat := StandardMaterial3D.new()
		mat.albedo_color = w.get("color", Color(0.3, 0.3, 0.3))
		if w.kind == "thrown":
			var sp := SphereMesh.new()
			sp.radius = 0.16
			sp.height = 0.3
			mi.mesh = sp
		else:
			var cm := CapsuleMesh.new()
			cm.radius = 0.1
			cm.height = 0.6
			mi.mesh = cm
			mi.rotation_degrees.z = -90.0
		mi.material_override = mat
		node.add_child(mi)
		node.position = p
		Audio.at("dl_rocket" if w.kind == "launched" else ("whoosh" if w.kind == "thrown" else "dl_launcher"), p, 0.8)
	_shots[sid] = {"n": node, "to": p, "kind": str(w.kind), "trail": 0.0, "seen": _t}
	_last_shot_t = _t


func _drop_shot(sid: int) -> void:
	if _shots.has(sid):
		var d: Dictionary = _shots[sid]
		if d.n != null:
			(d.n as Node3D).queue_free()
		_shots.erase(sid)


func _shots_tick(dt: float) -> void:
	for sid in _shots.keys():
		var d: Dictionary = _shots[sid]
		if _t - float(d.seen) > 1.5:
			_drop_shot(sid)   # (no longer in the server's snapshots and its end event went missing)
			continue
		_last_shot_t = _t
		var node: Node3D = d.n
		if node == null:
			continue
		var to: Vector3 = d.to
		var was := node.position
		node.position = to if was.distance_to(to) > 12.0 else was.lerp(to, 1.0 - exp(-25.0 * dt))
		var vel := node.position - was
		if d.kind == "thrown":
			node.rotation.z = _t * 9.0
		elif vel.length() > 0.001:
			node.rotation.z = atan2(vel.y, vel.x)
		d.trail = float(d.trail) + dt
		if float(d.trail) > 0.05 and d.kind != "thrown":
			d.trail = 0.0
			_puff(node.position, Color(0.85, 0.85, 0.85, 0.5), 0.25)


func _puff(p: Vector3, c: Color, r: float) -> void:
	var mi := MeshInstance3D.new()
	var sp := SphereMesh.new()
	sp.radius = r
	sp.height = r * 2.0
	sp.radial_segments = 8
	sp.rings = 4
	mi.mesh = sp
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mi.material_override = m
	add_child(mi)
	mi.position = p
	var tw := mi.create_tween()
	tw.set_parallel(true)
	tw.tween_property(mi, "scale", Vector3.ONE * 2.2, 1.0)
	tw.tween_property(m, "albedo_color:a", 0.0, 1.0)
	tw.tween_property(mi, "position", p + Vector3(_wind * 0.3, 0.4, 0), 1.0)
	tw.chain().tween_callback(mi.queue_free)


func _boom(p: Vector3, r: float) -> void:
	Fx.spawn(self, "boom", p, maxf(0.6, r * 0.55))
	Audio.at("dl_explosion", p, clampf(r * 0.6, 0.6, 2.0))
	for k in 10:
		var mi := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3.ONE * randf_range(0.12, 0.3)
		mi.mesh = bm
		var m := StandardMaterial3D.new()
		m.albedo_color = TMesh.SOIL_C.darkened(randf_range(0.0, 0.4))
		mi.material_override = m
		add_child(mi)
		mi.position = p - Vector3(0, 0, 0.6)
		var a := randf_range(0.2, PI - 0.2)
		var to := p + Vector3(cos(a) * r, sin(a) * r, -randf_range(0.5, 3.0)) * randf_range(0.8, 1.6)   # (behind the play plane: never between the camera and the units)
		var tw := mi.create_tween()
		tw.set_parallel(true)
		tw.tween_property(mi, "position", to, 0.5).set_ease(Tween.EASE_OUT)
		tw.tween_property(mi, "position:y", to.y - 2.0, 0.35).set_delay(0.5).set_ease(Tween.EASE_IN)
		tw.tween_property(mi, "scale", Vector3.ONE * 0.05, 0.35).set_delay(0.5)
		tw.tween_property(mi, "rotation", Vector3(randf() * 6, randf() * 6, 0), 0.85)
		tw.chain().tween_callback(mi.queue_free)
	for k in 4:
		_puff(p + Vector3(randf_range(-r, r) * 0.4, randf_range(0, r) * 0.4, 0.4), Color(0.3, 0.27, 0.25, 0.6), r * 0.35)


func _tracer(a: Vector2, b: Vector2) -> void:
	var mi := MeshInstance3D.new()
	var bm := BoxMesh.new()
	var ln := a.distance_to(b)
	bm.size = Vector3(ln, 0.05, 0.05)
	mi.mesh = bm
	var m := StandardMaterial3D.new()
	m.albedo_color = Color(1.0, 0.9, 0.5)
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mi.material_override = m
	add_child(mi)
	mi.position = Vector3((a.x + b.x) * 0.5, (a.y + b.y) * 0.5, 0.35)
	mi.rotation.z = (b - a).angle()
	var tw := mi.create_tween()
	tw.tween_property(m, "albedo_color:a", 0.0, 0.3)
	tw.tween_callback(mi.queue_free)
	Audio.at("dl_shotgun", Vector3(a.x, a.y, 0), 1.0)


# ------------------------------------------------------------------ scenery: sea, windsocks, tide gauges

func _build_scenery() -> void:
	if _scenery:
		return
	_scenery = true
	var wm: float = terrain.width_m()
	# the sea
	_sea_node = Node3D.new()
	add_child(_sea_node)
	var water := MeshInstance3D.new()
	var pm := PlaneMesh.new()
	pm.size = Vector2(wm + 600.0, 260.0)
	water.mesh = pm
	var wmat := StandardMaterial3D.new()
	wmat.albedo_color = Color(0.1, 0.28, 0.4)
	wmat.roughness = 0.4
	water.material_override = wmat
	water.position = Vector3(wm * 0.5, 0, -60.0)
	_sea_node.add_child(water)
	var deep := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(wm + 600.0, 30.0, 260.0)
	deep.mesh = bm
	var dm := StandardMaterial3D.new()
	dm.albedo_color = Color(0.06, 0.16, 0.24)
	deep.material_override = dm
	deep.position = Vector3(wm * 0.5, -15.5, -60.0)
	_sea_node.add_child(deep)
	_sea_node.position.y = _sea
	# far hills for depth (looks only; seeded by the map)
	var rng := RandomNumberGenerator.new()
	rng.seed = terrain.seed_n * 7 + 3
	for k in 9:
		var hill := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = rng.randf_range(2.0, 8.0)
		cm.bottom_radius = rng.randf_range(30.0, 55.0)
		cm.height = rng.randf_range(18.0, 38.0)
		cm.radial_segments = 7
		hill.mesh = cm
		var hm := StandardMaterial3D.new()
		hm.albedo_color = Color(0.36, 0.45, 0.5).lerp(Color(0.5, 0.6, 0.66), rng.randf())
		hill.material_override = hm
		hill.position = Vector3(-80.0 + k * (wm + 160.0) / 8.0 + rng.randf_range(-15, 15), cm.height * 0.5 - 2.0, -150.0 - rng.randf_range(0, 60))
		add_child(hill)
	# windsocks: poles behind the land, one every ~35 m
	var x := 18.0
	while x < wm - 10.0:
		var base := _top_at(x)
		if base > Terrain.SEA0 + 1.0:
			_socks.append(_make_sock(Vector3(x, base - 1.0, -6.0)))
		x += 35.0
	# tide gauges at both ends
	for gx in [5.0, wm - 5.0]:
		_gauges.append(_make_gauge(Vector3(gx, 0, -1.0)))


func _top_at(x: float) -> float:
	var y: float = terrain.height_m() - 0.5
	while y > 0.0 and not terrain.solid(x, y):
		y -= 0.25
	return y


func _mat(c: Color) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	return m


func _make_sock(at: Vector3) -> Node3D:
	var root := Node3D.new()
	add_child(root)
	root.position = at
	var pole := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.07
	cm.bottom_radius = 0.09
	cm.height = 7.0
	pole.mesh = cm
	pole.material_override = _mat(Color(0.75, 0.75, 0.78))
	pole.position.y = 3.5
	root.add_child(pole)
	var pivot := Node3D.new()
	pivot.position = Vector3(0, 6.9, 0)
	root.add_child(pivot)
	for k in 4:   # four stripes, wide to narrow
		var seg := MeshInstance3D.new()
		var sc := CylinderMesh.new()
		sc.bottom_radius = 0.34 - k * 0.06
		sc.top_radius = 0.34 - (k + 1) * 0.06
		sc.height = 0.62
		sc.radial_segments = 12
		seg.mesh = sc
		seg.material_override = _mat(Color(0.95, 0.35, 0.1) if k % 2 == 0 else Color(0.96, 0.95, 0.92))
		seg.rotation_degrees.z = -90.0
		seg.position = Vector3(0.31 + k * 0.62, 0, 0)
		pivot.add_child(seg)
	return pivot


func _socks_tick() -> void:
	var f := clampf(absf(_wind) / 7.0, 0.0, 1.0)
	for p in _socks:
		var ang := lerpf(-82.0, -4.0, f) + sin(_t * (4.0 + 6.0 * f) + p.get_instance_id() % 7) * (2.0 + 5.0 * f)
		var pv: Node3D = p
		pv.rotation_degrees = Vector3(0, 0 if _wind >= 0.0 else 180.0, ang)


func _make_gauge(at: Vector3) -> Dictionary:
	var root := Node3D.new()
	add_child(root)
	root.position = at
	var sdr := 6
	var h := Terrain.SEA0 + sdr + 8.0
	var post := MeshInstance3D.new()
	var cm := CylinderMesh.new()
	cm.top_radius = 0.22
	cm.bottom_radius = 0.22
	cm.height = h
	post.mesh = cm
	post.material_override = _mat(Color(0.92, 0.92, 0.88))
	post.position.y = h * 0.5
	root.add_child(post)
	var notches: Array = []
	for k in 12:
		var nm := MeshInstance3D.new()
		var bm := BoxMesh.new()
		bm.size = Vector3(0.6, 0.12, 0.6)
		nm.mesh = bm
		nm.material_override = _mat(Color(0.15, 0.15, 0.18))
		nm.position.y = Terrain.SEA0 + 1.0 + k
		root.add_child(nm)
		notches.append(nm)
	var ptr := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.26
	tm.outer_radius = 0.5
	ptr.mesh = tm
	ptr.material_override = _mat(Color(1.0, 0.75, 0.1))
	root.add_child(ptr)
	return {"root": root, "notches": notches, "ptr": ptr, "sdr": -1}


func _gauges_tick() -> void:
	var sdr := int(st.get("sdr", 6))
	var rot := int(st.get("rot", 0))
	for g in _gauges:
		if int(g.sdr) != sdr:
			g.sdr = sdr
			for k in (g.notches as Array).size():
				var nm: MeshInstance3D = g.notches[k]
				nm.visible = k <= sdr
				(nm.material_override as StandardMaterial3D).albedo_color = Color(0.9, 0.1, 0.1) if k == sdr else Color(0.15, 0.15, 0.18)
		var ptr: Node3D = g.ptr
		var want := Terrain.SEA0 + 1.0 + mini(rot, sdr)
		ptr.position.y = lerpf(ptr.position.y, want, 0.05)


func _sea_tick(dt: float) -> void:
	if _sea_node != null:
		_sea_node.position.y = lerpf(_sea_node.position.y, _sea, 1.0 - exp(-1.5 * dt))


# ------------------------------------------------------------------ the active unit: timer, gun, aim

func _ensure_active_nodes() -> void:
	if _timer != null:
		return
	_timer = Node3D.new()
	add_child(_timer)
	var box := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.42, 0.26, 0.14)
	box.mesh = bm
	box.material_override = _mat(Color(0.12, 0.13, 0.12))
	_timer.add_child(box)
	var face := MeshInstance3D.new()
	var fm := BoxMesh.new()
	fm.size = Vector3(0.34, 0.18, 0.02)
	face.mesh = fm
	var em := StandardMaterial3D.new()
	em.albedo_color = Color(0.05, 0.02, 0.02)
	face.material_override = em
	face.position.z = 0.075
	_timer.add_child(face)
	for sx in [-1, 1]:   # the wires
		var wire := MeshInstance3D.new()
		var wm := CylinderMesh.new()
		wm.top_radius = 0.015
		wm.bottom_radius = 0.015
		wm.height = 0.3
		wire.mesh = wm
		wire.material_override = _mat(Color(0.9, 0.15, 0.1) if sx < 0 else Color(0.15, 0.35, 0.9))
		wire.position = Vector3(sx * 0.12, -0.25, 0)
		_timer.add_child(wire)
	_timer_l = Label3D.new()
	_timer_l.font_size = 64
	_timer_l.pixel_size = 0.0042
	_timer_l.modulate = Color(1.0, 0.18, 0.12)
	_timer_l.outline_size = 0
	_timer_l.position.z = 0.09
	_timer_l.shaded = false
	_timer.add_child(_timer_l)
	_arrow = MeshInstance3D.new()
	var am := CylinderMesh.new()
	am.top_radius = 0.28
	am.bottom_radius = 0.0
	am.height = 0.5
	(_arrow as MeshInstance3D).mesh = am
	add_child(_arrow)
	_gun = Node3D.new()
	add_child(_gun)
	var tube := MeshInstance3D.new()
	var tb := BoxMesh.new()
	tb.size = Vector3(0.8, 0.13, 0.13)
	tube.mesh = tb
	tube.position.x = 0.25
	tube.name = "Tube"
	_gun.add_child(tube)
	for k in 9:
		var d := MeshInstance3D.new()
		var sp := SphereMesh.new()
		sp.radius = 0.06 + k * 0.012
		sp.height = sp.radius * 2.0
		d.mesh = sp
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(1.0, 0.9, 0.2).lerp(Color(1.0, 0.15, 0.1), k / 8.0)
		d.material_override = m
		add_child(d)
		_dots.append(d)
	_reticle = MeshInstance3D.new()
	var rt := TorusMesh.new()
	rt.inner_radius = 0.18
	rt.outer_radius = 0.26
	(_reticle as MeshInstance3D).mesh = rt
	var rm := StandardMaterial3D.new()
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rm.albedo_color = Color(1, 1, 1, 0.85)
	rm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	(_reticle as MeshInstance3D).material_override = rm
	_reticle.rotation_degrees.x = 90.0
	add_child(_reticle)
	_strike = MeshInstance3D.new()
	var sc := CylinderMesh.new()
	sc.top_radius = 0.6
	sc.bottom_radius = 0.6
	sc.height = 60.0
	(_strike as MeshInstance3D).mesh = sc
	var smat := StandardMaterial3D.new()
	smat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	smat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	smat.albedo_color = Color(1.0, 0.2, 0.1, 0.22)
	(_strike as MeshInstance3D).material_override = smat
	add_child(_strike)


func _active_tick() -> void:
	_ensure_active_nodes()
	var au := int(st.get("au", -1))
	var show: bool = au >= 0 and _uv.has(au) and not _uv[au].dead
	_timer.visible = show
	_arrow.visible = show
	_gun.visible = show and str(st.get("ph", "")) == "aim"
	_reticle.visible = false
	_strike.visible = false
	for d in _dots:
		d.visible = false
	if not show:
		_beep = -1
		return
	var v: Dictionary = _uv[au]
	var root: Node3D = v.n
	var col: Color = v.col
	var face := 1.0 if int(v.fl) & 4 else -1.0
	_timer.position = root.position + Vector3(-face * 0.45, 0.75, 0.32)
	var tl := float(st.get("tl", 0.0))
	var ph := str(st.get("ph", ""))
	var secs := ceili(tl) if ph in ["aim", "retreat"] else ceili(tl + 0.0)
	_timer_l.text = "%02d" % clampi(secs, 0, 99)
	_timer_l.modulate = Color(1.0, 0.18, 0.12) if ph != "retreat" else Color(1.0, 0.7, 0.1)
	if ph in ["aim", "retreat"] and secs <= 5 and secs != _beep and secs >= 0:
		_beep = secs
		Audio.at("dl_tick", _timer.position, 0.7, 1.0 + (5 - secs) * 0.06)
	(_arrow as MeshInstance3D).material_override = _mat(col)
	_arrow.position = root.position + Vector3(0, 2.75 + sin(_t * 4.0) * 0.12, 0.3)
	_arrow.rotation_degrees.y = _t * 120.0
	var wi := int(st.get("wp", 0))
	var w := Weapons.get_w(wi)
	var a: Vector2 = st.get("aim", Vector2(face, 0))
	var mz := root.position + Vector3(0, 0.85, 0.35)
	_gun.position = mz
	_gun.rotation.z = a.angle()
	(_gun.get_node("Tube") as MeshInstance3D).material_override = _mat(w.get("color", Color(0.3, 0.3, 0.3)))
	if ph != "aim" or bool(st.get("fd", false)) and int(st.get("sh", 0)) <= 0:
		return
	match str(w.kind):
		"launched", "thrown", "hitscan":
			_reticle.visible = true
			_reticle.position = mz + Vector3(a.x, a.y, 0) * 3.2
			var pw := float(st.get("pw", -1.0))
			if pw >= 0.0:
				var nshow := int(ceil(pw * _dots.size()))
				for k in _dots.size():
					var dd: MeshInstance3D = _dots[k]
					dd.visible = k < nshow
					dd.position = mz + Vector3(a.x, a.y, 0) * (0.8 + k * 0.32)
		"strike":
			var ap: Vector2 = st.get("ap", Vector2.ZERO)
			_strike.visible = true
			_strike.position = Vector3(ap.x, 30.0, 0.0)


# ------------------------------------------------------------------ camera

## The camera: follow the newest shot in flight; hold on a blast for HOLD_IMPACT s; otherwise frame the active
## unit with its likely targets (the nearest enemies in range), close enough that names and HP read at 1080p.
func _camera_tick(dt: float) -> void:
	var g = mode.game
	if g == null or g.rig == null:
		return
	if (g.get("_shot_cam") as Array).size() == 6:
		return   # (a --cam screenshot owns the view)
	_hold_t -= dt
	var want := _focus
	var want_d := _dist
	var newest = null
	for d in _shots.values():
		newest = d
	if newest != null and newest.n != null:
		want = (newest.n as Node3D).position
		want_d = maxf(_dist, 36.0)
	elif newest != null:
		want = newest.to
	elif _hold_t > 0.0:
		want = _hold_p
	else:
		var au := int(st.get("au", -1))
		if au >= 0 and _uv.has(au):
			var me: Vector3 = (_uv[au].n as Node3D).position
			var lo := me
			var hi := me
			var sq := int(_sq_of.get(au, -1))
			var near: Array = []
			for uid in _uv:
				if _uv[uid].dead or int(_sq_of.get(uid, -1)) == sq:
					continue
				var p: Vector3 = (_uv[uid].n as Node3D).position
				if absf(p.x - me.x) < FRAME_RANGE:
					near.append(p)
			near.sort_custom(func(a, b): return absf(a.x - me.x) < absf(b.x - me.x))
			for p in near.slice(0, 2):
				lo = Vector3(minf(lo.x, p.x), minf(lo.y, p.y), 0)
				hi = Vector3(maxf(hi.x, p.x), maxf(hi.y, p.y), 0)
			want = (lo + hi) * 0.5 + Vector3(0, 1.5, 0)
			if _shot_dist > 0.0 and _shot_dist < 100.0:
				want = me + Vector3(0, 1.2, 0)   # (a close screenshot: the shooter in the middle)
			var aspect := get_viewport().get_visible_rect().size.aspect() if get_viewport() != null else 1.78
			var half_w := (hi.x - lo.x) * 0.5 + 6.0
			var half_h := (hi.y - lo.y) * 0.5 + 5.0
			var tv := tan(deg_to_rad(FOV * 0.5))
			want_d = clampf(maxf(half_w / (tv * maxf(aspect, 0.5)), half_h / tv), 26.0, 62.0)
	if _shot_dist > 0.0:
		want_d = _shot_dist
		if _shot_dist >= 100.0:
			want = Vector3(terrain.width_m() * 0.5, 24.0, 0)
	if not _user_zoom or _shot_dist > 0.0:
		_dist = lerpf(_dist, want_d, 1.0 - exp(-2.0 * dt))
	want.x = clampf(want.x, 8.0, terrain.width_m() - 8.0)
	want.y = clampf(want.y, _sea + 5.0, terrain.height_m())
	_focus = _focus.lerp(want, 1.0 - exp(-3.5 * dt))
	var pos := _focus + Vector3(0, _dist * 0.14, _dist)
	g.rig.override_xf = Transform3D(Basis(), pos).looking_at(_focus + Vector3(0, 0.5, 0), Vector3.UP)
	if g.rig.close_cam != null:
		g.rig.close_cam.fov = FOV
		g.rig.close_cam.far = 900.0


const HOLD_IMPACT := 1.0
const FRAME_RANGE := 40.0
var _hold_t := 0.0
var _hold_p := Vector3.ZERO
var _shot_dist := 0.0   # (screenshots: --art-dist=N fixes the camera distance)


func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseButton and e.pressed:
		if e.button_index == MOUSE_BUTTON_WHEEL_UP:
			_dist = clampf(_dist * 0.9, DIST_MIN, DIST_MAX)
			_user_zoom = true
		elif e.button_index == MOUSE_BUTTON_WHEEL_DOWN:
			_dist = clampf(_dist * 1.1, DIST_MIN, DIST_MAX)
			_user_zoom = true


# ------------------------------------------------------------------ input (your turn) and the weapons case

func _send_input() -> void:
	var me := Net.my_id()
	_my_turn = me != 0 and int(st.get("pid", 0)) == me and str(st.get("ph", "")) in ["aim", "retreat"] and int(st.get("au", -1)) >= 0
	if not _my_turn or not visual:
		if _panel != null and _panel.visible and not _my_turn:
			_panel.visible = false
		return
	var g = mode.game
	var focus_ok: bool = get_window().has_focus() and not (g.hud != null and g.hud.blocking())
	var dir := 0
	var b := 0
	var ap: Vector2 = st.get("ap", Vector2.ZERO)
	if focus_ok:
		dir = int(round(Input.get_axis("move_left", "move_right")))
		if Input.is_action_pressed("jump"):
			b |= 1
		if Input.is_action_pressed("grab") and _block_fire <= 0.0 and not (_panel != null and _panel.visible):
			b |= 2
		var cam: Camera3D = g.rig.close_cam if g.rig != null else null
		if cam != null and cam.current:
			var mp := get_viewport().get_mouse_position()
			var o := cam.project_ray_origin(mp)
			var n := cam.project_ray_normal(mp)
			if absf(n.z) > 0.001:
				var tt := -o.z / n.z
				var hit := o + n * tt
				ap = Vector2(hit.x, hit.y)
		var slap := Input.is_action_pressed("slap")
		if slap and not _prev_slap:
			_toggle_panel()
		_prev_slap = slap
		var keys := 0
		for k in 5:
			if Input.is_key_pressed(KEY_1 + k):
				keys |= 1 << k
		var kp := keys & ~_prev_keys
		_prev_keys = keys
		for k in 5:
			if kp & (1 << k):
				_pick(int(st.get("wp", 0)), k + 1)
	if Net.am_server():
		mode._take_ctl(me, dir, b, ap)
	else:
		mode.rpc_id(1, "_s_ctl", dir, b, ap)


func _pick(wi: int, fz: int) -> void:
	if Net.am_server():
		mode._take_pick(Net.my_id(), wi, fz)
	else:
		mode.rpc_id(1, "_s_pick", wi, fz)


func _toggle_panel() -> void:
	_ensure_ui()
	_panel.visible = not _panel.visible
	_block_fire = 0.25


func _ensure_ui() -> void:
	if _ui != null:
		return
	_ui = CanvasLayer.new()
	_ui.layer = 6
	add_child(_ui)
	_panel = PanelContainer.new()
	_panel.add_theme_stylebox_override("panel", UI.box(Color(0.12, 0.13, 0.12, 0.94), 10, 3, 4))
	_panel.anchor_left = 0.5
	_panel.anchor_right = 0.5
	_panel.anchor_top = 1.0
	_panel.anchor_bottom = 1.0
	_panel.grow_horizontal = Control.GROW_DIRECTION_BOTH
	_panel.grow_vertical = Control.GROW_DIRECTION_BEGIN
	_panel.offset_bottom = -90
	_panel.visible = false
	_ui.add_child(_panel)
	var vb := VBoxContainer.new()
	vb.add_theme_constant_override("separation", 8)
	_panel.add_child(vb)
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	vb.add_child(row)
	for i in Weapons.LIST.size():
		var bt := Button.new()
		bt.custom_minimum_size = Vector2(132, 66)
		bt.focus_mode = Control.FOCUS_NONE
		bt.pressed.connect(func(): _pick(i, int(st.get("fz", 3))); _panel.visible = false; _block_fire = 0.3)
		row.add_child(bt)
		_wbtns.append(bt)
	var frow := HBoxContainer.new()
	frow.add_theme_constant_override("separation", 6)
	frow.alignment = BoxContainer.ALIGNMENT_CENTER
	vb.add_child(frow)
	var fl := Label.new()
	fl.text = "FUSE"
	fl.add_theme_color_override("font_color", Color(0.85, 0.85, 0.8))
	frow.add_child(fl)
	for k in 5:
		var fb := Button.new()
		fb.text = "%d" % (k + 1)
		fb.custom_minimum_size = Vector2(44, 36)
		fb.focus_mode = Control.FOCUS_NONE
		fb.pressed.connect(func(): _pick(int(st.get("wp", 0)), k + 1); _block_fire = 0.3)
		frow.add_child(fb)
		_fbtns.append(fb)


func _ui_tick(dt: float) -> void:
	_block_fire = maxf(0.0, _block_fire - dt)
	if _panel == null or not _panel.visible:
		return
	var lk: Array = st.get("lk", [])
	var wp := int(st.get("wp", 0))
	for i in _wbtns.size():
		var bt: Button = _wbtns[i]
		var w := Weapons.get_w(i)
		var ammo: int = int(lk[i]) if i < lk.size() else -1
		bt.text = "%s\n%s" % [str(w.name), "∞" if ammo < 0 else "x%d" % ammo]
		bt.disabled = ammo == 0
		bt.modulate = Color(1.0, 0.85, 0.3) if i == wp else Color.WHITE
	var fz := int(st.get("fz", 3))
	for k in _fbtns.size():
		(_fbtns[k] as Button).modulate = Color(1.0, 0.85, 0.3) if k + 1 == fz else Color.WHITE
