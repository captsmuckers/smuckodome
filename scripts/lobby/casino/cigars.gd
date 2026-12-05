extends "res://scripts/lobby/casino/table.gd"
## THE HUMIDOR: cigars at Earl's bar (2026-12-03, the owner: "add a way to get cigars in the casino for the
## characters to smoke (including the smoke graphics) so it can match the music in the casino").
## A glass-topped humidor on a stand at the south end of the bar front (where the derby console stood). Machine
## buttons (casino/buttons.gd), like the drink rail: CIGAR 20 (chips) or CIGAR $2 (Smuckbucks), PUT IT OUT, and an
## LED with your own cigar (how long it has left) or the prices. One cigar at a time.
## The cigar is cosmetic and costs no entity: the server keeps who has one and how long it has left, and tells
## everyone when it's lit, each puff and when it's out. Every client draws it in the smoker's mouth (on the head
## bone, so it moves with every animation): a brown cigar with a gold band, an ember tip that glows and pulses,
## a thin curling smoke trail off the tip, and a puff of smoke from the mouth now and then (by itself every 8-14 s,
## or {use} with empty hands, away from any game). It burns down over BURN seconds, shortening, then it's out.
## Fair play: it never touches anyone's game. The smoke is drawn on its own render layer that no machine or table
## camera shows (casino.gd's close camera), so it can't cloud anyone's view of their machine, and it's light.

const Cosmetics = preload("res://scripts/cosmetics.gd")
const PRICE := 20             # chips
const PRICE_BUCKS := 2        # or Smuckbucks
const BURN := 210.0           # seconds a cigar lasts
const PUFF_GAP := 2.0         # a puff at most this often ({use})
const AUTO := Vector2(8.0, 14.0)   # an idle puff every this many seconds
const SMOKE_LAYER := 1 << 18  # render layer 19: cigar smoke (casino.gd's close camera leaves it out)
const STAND_X := 10.88        # casino coordinates: the humidor's middle, at the bar front
const STAND_Z := 6.0          # (just past the drink rail's bell, at the counter's south end; 9.3 on the old 16 m counter)
const TILT := 30.0

var lit := {}                 # server: pid -> {"left": seconds, "seq": puffs, "auto": seconds to the next idle puff, "cd"}
var st := {"sold": 0, "bucks": 0, "puffs": 0, "out": 0, "refused": {}}
var _sync_t := 0.0
var _sent := {}
var led                       # the humidor's LED (a display-only keypad: each viewer sees their own cigar)

# client
var shown := {}               # pid -> [seconds left (as sent), puff seq]
var _got_at := {}             # pid -> msec the state came in
var _vis := {}                # pid -> {"root", "body", "tip", "ash", "trail", "puff", "seq", "anchor", "t"}
var _rng := RandomNumberGenerator.new()


func _init() -> void:
	id = "cigar"
	steps = []


static func stand_c() -> Vector3:
	return L.at(Vector3(STAND_X, 0.98, STAND_Z))


static func desk_n() -> Vector3:   # the lid tilts toward the customer (west)
	return Vector3(-sin(deg_to_rad(TILT)), cos(deg_to_rad(TILT)), 0)


static func desk_d() -> Vector3:   # down the lid, toward the customer
	return Vector3(-cos(deg_to_rad(TILT)), -sin(deg_to_rad(TILT)), 0)


static func on_lid(u: float, a: float) -> Vector3:
	return stand_c() + desk_d() * u + Vector3(0, 0, a)


## Where you stand to buy one.
static func spot() -> Vector3:
	return Vector3(stand_c().x - 0.75, L.C.y, stand_c().z)


# ------------------------------------------------------------------ the humidor (every peer)

func build() -> void:
	var n := desk_n()
	var d := desk_d()
	var c := stand_c()
	Build.collider(self, Vector3(0.34, 0.8, 1.2), Vector3(c.x + 0.04, L.C.y + 0.42, c.z))
	btn.add(self, "buy", self, Buttons.face(on_lid(0.02, -0.3), n, -d), {"glyph": str(PRICE), "label": "A CIGAR (%d CHIPS)" % PRICE,
		"color": Color(0.85, 0.55, 0.25), "size": Vector3(0.2, 0.05, 0.12), "glyph_h": 0.06})
	btn.add(self, "bucks", self, Buttons.face(on_lid(0.02, -0.04), n, -d), {"glyph": "$%d" % PRICE_BUCKS, "label": "A CIGAR (%d SMUCKBUCKS)" % PRICE_BUCKS,
		"color": Color(0.45, 0.85, 0.45), "size": Vector3(0.2, 0.05, 0.12), "glyph_h": 0.06})
	btn.add(self, "out", self, Buttons.face(on_lid(0.02, 0.24), n, -d), {"glyph": "OUT", "label": "PUT YOUR CIGAR OUT",
		"color": Color(0.55, 0.55, 0.6), "size": Vector3(0.14, 0.05, 0.12), "glyph_h": 0.045})
	led = Keypad.new(btn, self, "led.", 0, 0, 0)
	led.build_led(self, on_lid(-0.14, -0.1) + n * 0.001, -d, n, 0.3, 0.13)
	if led.lim != null:
		led.lim_text("THE HUMIDOR")
	if Net.dedicated:
		return
	# the stand: a dark wood cabinet, a glass-topped box of cigars on it, a brass trim and its sign
	Build.box(self, Vector3(0.3, 0.8, 1.16), Vector3(c.x + 0.04, L.C.y + 0.4, c.z), L.PANEL.darkened(0.2), Vector3.ZERO, false)
	var top := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(1.2, 0.05, 0.5)
	top.mesh = bm
	top.material_override = Build.mat(Color(0.35, 0.18, 0.1))
	top.transform = Buttons.face(c - n * 0.025, n, -d)
	add_child(top)
	var box := L.at(Vector3(L.BAR_X - 0.05, L.BAR_H, STAND_Z))   # the open box of cigars on the counter behind
	Build.box(self, Vector3(0.36, 0.08, 0.5), box + Vector3(0, 0.04, 0), Color(0.4, 0.2, 0.1), Vector3.ZERO, false)
	for k in 7:
		Build.cyl(self, 0.016, 0.42, box + Vector3(-0.12 + k * 0.04, 0.09, 0), Color(0.45, 0.27, 0.13), Vector3(90, 0, 0), false)
	Build.box(self, Vector3(0.36, 0.3, 0.02), box + Vector3(0.0, 0.2, -0.25), Color(0.55, 0.3, 0.12), Vector3(-20, 0, 0), false)
	var sign := L.neon(self, "CIGARS", Vector3(c.x - 0.05, L.C.y + 0.6, c.z), 40, Color(1.0, 0.6, 0.25), -90.0)
	sign.pixel_size = 0.005


# ------------------------------------------------------------------ server

## Away from any game and any game's seat (a chair, a stool, a booth in the lounge is fine: it's a cigar lounge).
func _free_hands_here(pid: int) -> bool:
	var tid := str(casino.seats.get(pid, {}).get("tid", ""))
	var inside := str(btn.in_of(pid).get("tid", ""))
	return (tid == "" or tid == "lounge") and (inside == "" or inside == "lounge" or inside == "cigar")


func server_start() -> void:
	_rng.seed = hash(Crypto.new().generate_random_bytes(8))


func on_button(pid: int, bid: String) -> void:
	match bid:
		"buy", "bucks":
			buy(pid, bid == "bucks")
		"out":
			if lit.has(pid):
				put_out(pid)


## Buy and light one. "" = lit; else why not (one, chips, bucks).
func buy(pid: int, bucks := false) -> String:
	if lit.has(pid):
		return _no(pid, "one", "ONE AT\nA TIME")
	if bucks:
		var w: Dictionary = casino.wallet(pid)
		if w.is_empty() or int(w.get("coins", 0)) < PRICE_BUCKS:
			return _no(pid, "bucks", "NOT ENOUGH $")
		w.coins = int(w.coins) - PRICE_BUCKS
		casino._touch(pid, true)   # (saves and re-signs the wallet, and sends it to the player)
		st.bucks += 1
	elif not casino.spend(pid, PRICE):
		return _no(pid, "chips", "NOT ENOUGH CHIPS")
	else:
		var bar = casino.tables.get("bar")
		if bar != null:
			bar.tab[pid] = int(bar.tab.get(pid, 0)) + PRICE   # (on your bar tab, like a drink)
	lit[pid] = {"left": BURN, "seq": 0, "auto": _rng.randf_range(2.0, 4.0), "cd": 0.0}
	st.sold += 1
	led.flash(pid, "LIGHT 'ER\nUP", Color(1, 0.7, 0.3), 2.0)
	sfx("fire", stand_c() + Vector3(-0.4, 0.6, 0), 0.4, 1.4)
	_sync_now()
	return ""


func _no(pid: int, why: String, txt: String) -> String:
	st.refused[why] = int(st.refused.get(why, 0)) + 1
	led.flash(pid, txt)
	return why


func put_out(pid: int) -> void:
	lit.erase(pid)
	st.out += 1
	_sync_now()


func puff(pid: int) -> void:
	var c: Dictionary = lit.get(pid, {})
	if c.is_empty():
		return
	c.seq = int(c.seq) + 1
	c.cd = PUFF_GAP
	c.auto = _rng.randf_range(AUTO.x, AUTO.y)
	st.puffs += 1
	_sync_now()


func tick(dt: float) -> void:
	for pid in lit.keys():
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			lit.erase(pid)
			_sync_now()
			continue
		var c: Dictionary = lit[pid]
		c.left = float(c.left) - dt
		c.cd = maxf(0.0, float(c.cd) - dt)
		c.auto = float(c.auto) - dt
		if float(c.left) <= 0.0:
			put_out(pid)
			continue
		# {use} with empty hands, away from any game, the exit and a seat: a puff
		if (pressed(pid) & 8) and float(c.cd) <= 0.0 and p.grab_target == null and p.knocked <= 0.0 and p.vehicle == null \
				and _free_hands_here(pid) and not L.at_exit(p.global_position) and not L.on_door(p.global_position):
			puff(pid)
		elif float(c.auto) <= 0.0:
			puff(pid)
	_sync_t -= dt
	if _sync_t <= 0.0:
		_sync_t = 5.0   # (a slow refresh of the time left; lighting, puffs and putting out go at once)
		_sync_now()


func _sync_now() -> void:
	var all := {}
	for pid in lit:
		all[pid] = [int(ceilf(float(lit[pid].left))), int(lit[pid].seq)]
	if all != _sent:
		_sent = all
		bcast("_c_cigars", [all])


func on_join(pid: int) -> void:
	to_peer(pid, "_c_cigars", [_sent])


func on_gone(pid: int) -> bool:
	lit.erase(pid)
	return true


func teardown() -> void:
	lit.clear()


# ------------------------------------------------------------------ client

@rpc("authority", "call_remote", "reliable")
func _c_cigars(all: Dictionary) -> void:
	var now := Time.get_ticks_msec()
	for pid in all:
		_got_at[pid] = now
	shown = all


## My own cigar: seconds left (0 = none).
func my_left() -> float:
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	return _left_of(me)


func _left_of(pid: int) -> float:
	var s = shown.get(pid)
	if s == null:
		return 0.0
	return maxf(0.0, float(s[0]) - (Time.get_ticks_msec() - int(_got_at.get(pid, 0))) / 1000.0)


func _process(dt: float) -> void:
	if Net.dedicated or game == null:
		return
	# the smoke never shows in a machine's or a table's camera (casino.gd's close camera), only the room's
	if game.rig != null and game.rig.close_cam != null:
		var cc: Camera3D = game.rig.close_cam
		var want: bool = not bool(casino.get("_cam_owned"))
		if bool(cc.cull_mask & SMOKE_LAYER) != want:
			cc.cull_mask = (cc.cull_mask | SMOKE_LAYER) if want else (cc.cull_mask & ~SMOKE_LAYER)
	for pid in _vis.keys():
		if not shown.has(pid) or not game.players_by_peer.has(pid) or not is_instance_valid(game.players_by_peer[pid]):
			_drop_vis(pid)
	for pid in shown:
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p):
			continue
		var v: Dictionary = _vis.get(pid, {})
		if v.is_empty() or not is_instance_valid(v.root):
			v = _make_vis(p)
			if v.is_empty():
				continue
			v.seq = int(shown[pid][1])
			_vis[pid] = v
		_animate(pid, v, dt)
	_draw_led()


func _draw_led() -> void:
	if led == null:
		return
	var left := my_left()
	if left > 0.0:
		led.status = "YOUR CIGAR\n%d:%02d" % [int(left) / 60, int(left) % 60]
		led.status_col = Color(1, 0.7, 0.3)
	else:
		led.status = "CIGAR %d\nOR $%d" % [PRICE, PRICE_BUCKS]
		led.status_col = Color(0.5, 1.0, 0.5)
	led.redraw(0)


## The cigar on a head (the head bone, so it moves with every animation), its tip and its smoke.
func _make_vis(p) -> Dictionary:
	var holder = p.get("_char")
	var anchor: Node3D = null
	if holder != null and is_instance_valid(holder):
		anchor = Cosmetics.mount(holder, "head", "cigar_att")
	var root := Node3D.new()
	root.name = "Cigar"
	if anchor != null:
		anchor.add_child(root)
		root.position = Vector3(0.02, 0.09, 0.165)   # (the mouth, a little to the right: a face item sits about here)
	else:
		p.add_child(root)   # (no rigged body: in front of the face)
		root.position = Vector3(0.05, 0.62, 0.22)
	root.rotation_degrees = Vector3(12, 18, 0)   # (pointing out and a little down and to the side)
	var body := Node3D.new()
	root.add_child(body)
	var stick := MeshInstance3D.new()   # (a unit-long cylinder along z, scaled as it burns down)
	stick.name = "Stick"
	var cm := CylinderMesh.new()
	cm.top_radius = 0.013
	cm.bottom_radius = 0.014
	cm.height = 1.0
	cm.radial_segments = 10
	cm.rings = 1
	stick.mesh = cm
	stick.material_override = Build.mat(Color(0.42, 0.25, 0.12))
	stick.rotation_degrees = Vector3(90, 0, 0)
	body.add_child(stick)
	Build.cyl(body, 0.0145, 0.012, Vector3(0, 0, 0.02), Color(0.9, 0.7, 0.2), Vector3(90, 0, 0), false)   # the gold band
	var ash := Build.cyl(root, 0.0128, 0.012, Vector3.ZERO, Color(0.55, 0.55, 0.55), Vector3(90, 0, 0), false)
	var tip := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.012
	sm.height = 0.02
	tip.mesh = sm
	var tm := StandardMaterial3D.new()
	tm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	tm.albedo_color = Color(1.0, 0.45, 0.12)
	tm.emission_enabled = true
	tm.emission = Color(1.0, 0.35, 0.08)
	tm.emission_energy_multiplier = 2.0
	tip.material_override = tm
	root.add_child(tip)
	var trail := _smoke(false)
	tip.add_child(trail)
	var pf := _smoke(true)
	root.add_child(pf)
	return {"root": root, "body": body, "stick": stick, "ash": ash, "tip": tip, "tip_mat": tm, "trail": trail, "puff": pf,
		"seq": 0, "anchor": anchor.get_parent() if anchor != null else null, "t": _rng.randf() * 10.0, "flare": 0.0, "puff_in": -1.0}


## Smoke: a thin trail off the tip (curls as the emitter circles), or a puff from the mouth (a one-shot burst).
## Light on purpose: small, mostly see-through, gone in a couple of seconds.
func _smoke(burst: bool) -> CPUParticles3D:
	var ps := CPUParticles3D.new()
	ps.name = "Puff" if burst else "Trail"
	ps.local_coords = false
	ps.layers = SMOKE_LAYER
	ps.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var q := QuadMesh.new()
	q.size = Vector2(0.09, 0.09) if burst else Vector2(0.035, 0.035)
	var m := StandardMaterial3D.new()
	m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	m.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
	m.vertex_color_use_as_albedo = true
	m.albedo_texture = _puff_tex()
	m.depth_draw_mode = BaseMaterial3D.DEPTH_DRAW_DISABLED
	q.material = m
	ps.mesh = q
	var ramp := Gradient.new()
	ramp.set_color(0, Color(0.85, 0.85, 0.88, 0.0))
	ramp.set_color(1, Color(0.7, 0.7, 0.75, 0.0))
	ramp.add_point(0.15, Color(0.9, 0.9, 0.92, 0.38 if burst else 0.3))
	ramp.add_point(0.6, Color(0.8, 0.8, 0.84, 0.18 if burst else 0.14))
	ps.color_ramp = ramp
	var sc := Curve.new()
	sc.add_point(Vector2(0, 0.35))
	sc.add_point(Vector2(1, 2.2 if burst else 3.2))
	ps.scale_amount_curve = sc
	if burst:
		ps.one_shot = true
		ps.emitting = false
		ps.amount = 12
		ps.lifetime = 2.2
		ps.explosiveness = 0.75
		ps.direction = Vector3(0, 0.15, 1)
		ps.spread = 22.0
		ps.initial_velocity_min = 0.35
		ps.initial_velocity_max = 0.7
		ps.damping_min = 0.4
		ps.damping_max = 0.6
		ps.gravity = Vector3(0, 0.14, 0)
	else:
		ps.amount = 26
		ps.lifetime = 2.6
		ps.direction = Vector3.UP
		ps.spread = 8.0
		ps.initial_velocity_min = 0.03
		ps.initial_velocity_max = 0.08
		ps.gravity = Vector3(0, 0.16, 0)
		ps.damping_min = 0.02
		ps.damping_max = 0.05
		ps.emitting = true
	return ps


static var _tex: Texture2D = null
static func _puff_tex() -> Texture2D:
	if _tex == null:   # a soft round blob
		var g := Gradient.new()
		g.set_color(0, Color(1, 1, 1, 1))
		g.set_color(1, Color(1, 1, 1, 0))
		var gt := GradientTexture2D.new()
		gt.gradient = g
		gt.fill = GradientTexture2D.FILL_RADIAL
		gt.fill_from = Vector2(0.5, 0.5)
		gt.fill_to = Vector2(1.0, 0.5)
		gt.width = 32
		gt.height = 32
		_tex = gt
	return _tex


func _animate(pid: int, v: Dictionary, dt: float) -> void:
	v.t = float(v.t) + dt
	var left := _left_of(pid)
	var u := clampf(left / BURN, 0.0, 1.0)
	var ln := lerpf(0.045, 0.13, u)   # burns down
	var stick: Node3D = v.stick
	stick.scale = Vector3(1, ln, 1)   # (the cylinder lies along z: its height is its length)
	stick.position = Vector3(0, 0, ln * 0.5)
	(v.ash as Node3D).position = Vector3(0, 0, ln + 0.004)
	(v.tip as Node3D).position = Vector3(0, 0, ln + 0.01)
	# the trail curls: its emitter circles the tip a little
	var tr: Node3D = v.trail
	tr.position = Vector3(cos(float(v.t) * 3.1) * 0.012, 0.008, sin(float(v.t) * 2.3) * 0.012)
	# a puff came in: the ember flares (a draw on it), then the smoke comes out of the mouth
	var seq := int(shown[pid][1])
	if seq != int(v.seq):
		v.seq = seq
		v.flare = 0.9
		v.puff_in = 0.55
	if float(v.puff_in) >= 0.0:
		v.puff_in = float(v.puff_in) - dt
		if float(v.puff_in) < 0.0:
			var pf: CPUParticles3D = v.puff
			pf.restart()
			pf.emitting = true
			AudioS.at("puff", (v.root as Node3D).global_position, 0.25, _rng.randf_range(0.8, 1.0))
	v.flare = maxf(0.0, float(v.flare) - dt)
	var pulse := 1.6 + 0.6 * sin(float(v.t) * 2.2) + float(v.flare) * 6.0
	(v.tip_mat as StandardMaterial3D).emission_energy_multiplier = pulse


func _drop_vis(pid: int) -> void:
	var v: Dictionary = _vis.get(pid, {})
	_vis.erase(pid)
	if v.is_empty():
		return
	if is_instance_valid(v.root) and not Net.dedicated:
		AudioS.at("poof", (v.root as Node3D).global_position, 0.2, 1.4)
	var host = v.get("anchor")
	if host != null and is_instance_valid(host):
		host.queue_free()   # (the BoneAttachment3D the cigar rode on)
	elif is_instance_valid(v.root):
		(v.root as Node).queue_free()


## (No card. Holding nothing with a cigar lit: one key chip.)
func panel(_p) -> Dictionary:
	return {}


func prompt(_p) -> String:
	return "{use} puff" if my_left() > 0.0 and btn.at.is_empty() and str(btn.hover) == "" else ""


func button_lit(bid: String) -> bool:
	if bid == "out":
		return my_left() > 0.0
	return my_left() <= 0.0


func button_enabled(pid: int, bid: String) -> bool:
	if bid == "out":
		return lit.has(pid)
	return true
