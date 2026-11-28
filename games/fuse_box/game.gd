extends "res://scripts/modes/round_mode.gd"
## FUSE BOX: the garage breaker panel has a row of big lever switches and one of them is wired wrong.
## Turns rotate: when it's yours, walk up and flip a switch with {use}. Wrong one = ZAP, blackout,
## you're out. Flipped switches stay down, so every safe flip makes the next one riskier. Others can
## shove you into the panel: whatever lever you bump, you flipped. Last one un-zapped wins, best of 3.
## Design: jobs/fuse_box.md.
##
## Builder's notes (2026-11-28)
## - Up to three panels (back, left, right wall) run turns at the same time so nobody waits long:
##   1 panel for 2-4 players still in, 2 for 5-6, 3 for 7+. A panel shuts off between turns when fewer
##   are needed. Each panel resets after a zap with (players per panel + 2) switches, 4 to 7.
## - Hits and bumps are worked out in code: the levers have no colliders. A knocked (slapped) player whose
##   body comes within BUMP_R of an unflipped knob flips it. The active player bumping counts as their flip
##   (blamed on whoever shoved them); anyone else alive bumping one flips it too, and eats the zap if it's
##   the bad one. Zapped players stay in the garage as hecklers; their bodies don't flip anything.
## - Clients draw the levers, lamps, the turn marker, the bolt and the blackout from a small state dict
##   (_c_state, sent on change and twice a second) and a _c_zap event. Sounds: zap.ogg, clunk.ogg (made
##   with ffmpeg, loaded from raw bytes).
## - What to tune: TURN_T / SURGE_T / SURGE_AT (turn length), sw_count() (switches per panel),
##   panels_needed(). Labs: fb_zap (bad switch zaps + resets + passes turn), fb_safe (safe switch passes
##   the turn), fb_bump (a slap into the panel flips a lever and blames the shover), fb_match (8 bots),
##   fb_big (12 bots, three panels).

const META := {
	"id": "fuse_box",
	"name": "FUSE BOX",
	"type": "Free-for-all",
	"quick": true,
	"players": [2, 12],
	"author": "Claude",
	"card": {
		"goal": "Flip a breaker switch on your turn. One is wired wrong: ZAP, you're out. Last one un-zapped wins. Best of 3.",
		"how": [
			"Your turn (the bolt over your head): walk to your panel and press {use} at a switch. Be quick, or it picks one for you.",
			"Flipped switches stay down, so each safe flip leaves fewer to pick from.",
			"{slap} the person at the panel into the switches: whatever they bump, they flipped.",
		],
		"tip": "It's not sabotage if you call it 'helping them decide'.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,8.5,11,0,1,-2",
	"labs": ["fb_zap", "fb_safe", "fb_bump", "fb_match", "fb_big"],
}

const Audio = preload("res://scripts/audio.gd")

# ------------------------------------------------------------------ tuning
const HALF_X := 8.0           # garage half width (x)
const HALF_Z := 7.0           # garage half depth (z); the front (+z) is the open door
const WALL_H := 3.2
const MAX_SW := 7
const SPACING := 0.6         # between levers
const LEVER_Y := 1.25         # knob height (up position)
const FACE := 0.22            # panel box depth from the wall
const PANEL_W := 4.8
const KNOB_OUT := 0.3         # knob sticks out this far past the panel face
const REACH := 1.0            # {use} works this close to a knob (horizontal)
const BUMP_R := 0.62          # a knocked body this close to a knob flips it
const BUMP_CD := 1.0
const TURN_T := 5.0           # seconds to flip on your turn
const SURGE_T := 3.5          # ...once the round clock gets low
const SURGE_AT := 30.0        # round_left below this = SURGE
const RESOLVE_T := 0.45       # lever clunks down... then we find out
const SAFE_T := 0.25          # pause before the next turn
const ZAP_T := 1.5            # zap + blackout, then the panel resets
const BLAME_T := 2.0          # a shove this recent gets the blame for a bump
const PANELS := [
	{"o": Vector3(0, 0, -HALF_Z), "n": Vector3(0, 0, 1), "name": "BACK", "col": Color(1.0, 0.8, 0.1)},
	{"o": Vector3(-HALF_X, 0, -0.8), "n": Vector3(1, 0, 0), "name": "LEFT", "col": Color(0.2, 0.8, 1.0)},
	{"o": Vector3(HALF_X, 0, -0.8), "n": Vector3(-1, 0, 0), "name": "RIGHT", "col": Color(1.0, 0.4, 0.65)},
]
enum St { OFF, WAIT, TURN, RESOLVE, ZAP }
const BOT_NAMES := ["Sparky", "Volt", "Fuse", "Amp", "Ohm", "Watt", "Breaker", "Socket", "Dimmer", "Relay", "Coil"]

# ------------------------------------------------------------------ server state
var panels: Array = []        # per panel: {on, n, bad, flipped[], pid, t, stage, st, lever, by, bump}
var queue: Array = []         # turn rotation (peer ids)
var out := {}                 # pid -> true (zapped this round)
var prev_b := {}
var bump_cd := {}
var last_shove := {}          # victim -> [shover, clock]
var bot_target := {}
var bot_think := {}
var _clock := 0.0
var _send_t := 0.0
var _zap_n := 0
var _first_zap_done := false
# stats (whole match)
var safe_flips := {}
var framed := {}              # shover -> people bumped into the bad switch
var fried := {}
var first_out := {}
var too_slow := {}
var _round_lens: Array = []
var _turns := 0
var _bumps := 0
var _zaps := 0
# labs
var my_bots: Array = []
var _bt := 0.0
var _fl_t := 0.0
var _lab_phase := 0

# ------------------------------------------------------------------ client state
var _cs: Dictionary = {}
var _cs_at := 0.0
var _now := 0.0
var _slots: Array = []        # [panel][i] -> {pivot, arm, mat, angle}
var _lamps: Array = []        # [panel] -> material
var _markers: Array = []      # [panel] -> Node3D
var _shown_mask: Array = [0, 0, 0]
var _bulb: OmniLight3D
var _bulb_e := 1.4
var _dark: ColorRect
var _dark_t := 0.0
var _bolts: Array = []        # [node, life, from, to_pid]
var _snd := {}


func _init() -> void:
	super._init()
	round_time = 75.0
	cam_dist = 11.5
	cam_pitch = -40.0
	spawn_center = Vector3(0, 1.0, 2.0)
	kill_y = -6.0


# ------------------------------------------------------------------ geometry helpers (everyone)

static func p_n(k: int) -> Vector3:
	return PANELS[k].n


static func p_r(k: int) -> Vector3:
	return Vector3.UP.cross(PANELS[k].n)


static func p_yaw(k: int) -> float:
	var r := p_r(k)
	return rad_to_deg(atan2(-r.z, r.x))


## The knob of lever i (of n) on panel k, in the up position.
static func lever_pos(k: int, i: int, n: int) -> Vector3:
	var o: Vector3 = PANELS[k].o
	return o + p_n(k) * (FACE + KNOB_OUT) + p_r(k) * ((i - (n - 1) * 0.5) * SPACING) + Vector3.UP * LEVER_Y


static func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	var concrete := Color(0.6, 0.6, 0.58)
	Build.box(self, Vector3(50, 1, 50), Vector3(0, -0.53, 0), GRASS)
	Build.box(self, Vector3(HALF_X * 2 + 0.6, 1, HALF_Z * 2 + 0.6), Vector3(0, -0.5, 0), concrete)
	Build.box(self, Vector3(6, 0.04, 9), Vector3(0, 0.0, HALF_Z + 4.8), ASPHALT, Vector3.ZERO, false)
	# Walls (back, left, right); the front is the open garage door. An invisible barrier keeps players in.
	Build.box(self, Vector3(HALF_X * 2 + 0.6, WALL_H, 0.3), Vector3(0, WALL_H * 0.5, -HALF_Z - 0.15), WALL)
	Build.box(self, Vector3(0.3, WALL_H, HALF_Z * 2 + 0.6), Vector3(-HALF_X - 0.15, WALL_H * 0.5, 0), WALL)
	Build.box(self, Vector3(0.3, WALL_H, HALF_Z * 2 + 0.6), Vector3(HALF_X + 0.15, WALL_H * 0.5, 0), WALL)
	Build.box(self, Vector3(HALF_X * 2 + 0.6, 0.5, 0.35), Vector3(0, WALL_H - 0.25, HALF_Z + 0.15), Color(0.85, 0.85, 0.82), Vector3.ZERO, false)   # rolled-up door
	Build.barrier(self, Vector3(HALF_X * 2 + 0.6, 4.0, 0.3), Vector3(0, 2.0, HALF_Z + 0.25))
	echo_zone(Vector3(0, WALL_H * 0.5, 0), Vector3(HALF_X * 2, WALL_H + 0.6, HALF_Z * 2), 0.5)   # voices echo in the garage
	# The breaker panels.
	for k in PANELS.size():
		_build_panel(k)
	# Garage clutter (looks) with simple colliders.
	Build.box(self, Vector3(2.4, 0.9, 0.8), Vector3(-5.6, 0.45, -HALF_Z + 0.4), WOOD)               # workbench
	Build.box(self, Vector3(2.6, 1.3, 0.05), Vector3(-5.6, 1.75, -HALF_Z + 0.03), Color(0.62, 0.45, 0.28), Vector3.ZERO, false)   # pegboard
	Build.model(self, "survival/bucket", Vector3(-6.3, 0.9, -HALF_Z + 0.4), Vector3(0, 0.35, 0))
	Build.model(self, "furniture/bookcaseOpen", Vector3(5.6, 0, -HALF_Z + 0.35), Vector3(2.0, 0, 0))
	Build.collider(self, Vector3(2.0, 2.0, 0.6), Vector3(5.6, 1.0, -HALF_Z + 0.35))
	Build.model(self, "furniture/washer", Vector3(HALF_X - 0.45, 0, 4.4), Vector3(0.8, 0, 0), -90.0)
	Build.model(self, "furniture/dryer", Vector3(HALF_X - 0.45, 0, 5.4), Vector3(0.8, 0, 0), -90.0)
	Build.collider(self, Vector3(0.8, 1.0, 2.0), Vector3(HALF_X - 0.45, 0.5, 4.9))
	Build.model(self, "survival/barrel", Vector3(-HALF_X + 0.6, 0, 5.6), Vector3(0, 1.0, 0))
	Build.collider(self, Vector3(0.8, 1.0, 0.8), Vector3(-HALF_X + 0.6, 0.5, 5.6))
	for b in [[4.2, 0.0, 0.0], [3.4, 0.0, 12.0], [3.8, 0.6, -8.0]]:
		Build.model(self, "furniture/cardboardBoxClosed", Vector3(-HALF_X + 0.6, b[1], b[0]), Vector3(0.7, 0, 0), b[2])
	Build.collider(self, Vector3(0.8, 1.2, 1.7), Vector3(-HALF_X + 0.6, 0.6, 3.8))
	Build.model(self, "car/sedan", Vector3(0, 0, HALF_Z + 6.0), Vector3(0, 0, 4.2), 180.0)
	Build.board(self, "FUSE BOX", Vector3(-4.5, 0, HALF_Z + 2.5), 0.0, 56)
	# Ceiling bulb (the blackout turns it off).
	Build.cyl(self, 0.02, 0.6, Vector3(0, WALL_H + 0.2, -0.5), BLACK, Vector3.ZERO, false)
	Build.box(self, Vector3(0.3, 0.25, 0.3), Vector3(0, WALL_H - 0.15, -0.5), Color(1, 0.97, 0.8), Vector3.ZERO, false)
	if not Net.dedicated:
		_bulb = OmniLight3D.new()
		_bulb.position = Vector3(0, WALL_H - 0.4, -0.5)
		_bulb.omni_range = 14.0
		_bulb.light_energy = _bulb_e
		_bulb.light_color = Color(1.0, 0.93, 0.8)
		add_child(_bulb)


func _build_panel(k: int) -> void:
	var o: Vector3 = PANELS[k].o
	var n := p_n(k)
	var r := p_r(k)
	var yaw := p_yaw(k)
	var col: Color = PANELS[k].col
	Build.box(self, Vector3(PANEL_W, 1.7, FACE), o + n * (FACE * 0.5) + Vector3.UP * 1.35, Color(0.5, 0.53, 0.56), Vector3(0, yaw, 0))
	Build.box(self, Vector3(PANEL_W - 0.2, 0.14, 0.05), o + n * (FACE + 0.02) + Vector3.UP * 2.08, col, Vector3(0, yaw, 0), false)
	Build.box(self, Vector3(PANEL_W - 0.2, 0.06, 0.05), o + n * (FACE + 0.02) + Vector3.UP * 0.62, col, Vector3(0, yaw, 0), false)
	Build.cyl(self, 0.07, WALL_H - 2.2, o + n * 0.12 + Vector3.UP * (2.2 + (WALL_H - 2.2) * 0.5), Color(0.4, 0.4, 0.42), Vector3.ZERO, false)   # conduit
	# Hazard stripes on the floor in front: where you stand to flip.
	var fz := o + n * (FACE + 0.75) + Vector3.UP * 0.012
	Build.box(self, Vector3(PANEL_W, 0.02, 1.1), fz, Color(0.95, 0.78, 0.1), Vector3(0, yaw, 0), false)
	for j in 8:
		var off := (j - 3.5) * 0.62
		Build.box(self, Vector3(0.16, 0.024, 1.1), fz + r * off, Color(0.1, 0.1, 0.1), Vector3(0, yaw + 35.0, 0), false)
	if Net.dedicated:
		return
	# Levers (visual only; the server tracks them in code).
	var row: Array = []
	for i in MAX_SW:
		var pivot := Node3D.new()
		pivot.rotation_degrees.y = yaw
		add_child(pivot)
		var plate := MeshInstance3D.new()
		var pm := BoxMesh.new()
		pm.size = Vector3(0.34, 0.62, 0.05)
		plate.mesh = pm
		plate.material_override = Build.mat(Color(0.2, 0.2, 0.22))
		plate.position = Vector3(0, 0, 0.02)
		pivot.add_child(plate)
		var arm := Node3D.new()
		arm.position = Vector3(0, 0, 0.04)
		pivot.add_child(arm)
		var rod := MeshInstance3D.new()
		var cm := CylinderMesh.new()
		cm.top_radius = 0.045
		cm.bottom_radius = 0.045
		cm.height = 0.28
		rod.mesh = cm
		rod.material_override = Build.mat(Color(0.78, 0.78, 0.8))
		rod.rotation_degrees = Vector3(90, 0, 0)
		rod.position = Vector3(0, 0, 0.14)
		arm.add_child(rod)
		var knob := MeshInstance3D.new()
		var km := CapsuleMesh.new()
		km.radius = 0.09
		km.height = 0.36
		knob.mesh = km
		var mt: StandardMaterial3D = Build.mat(Color(0.9, 0.15, 0.1)).duplicate()
		knob.material_override = mt
		knob.rotation_degrees = Vector3(0, 0, 90)
		knob.position = Vector3(0, 0, 0.29)
		arm.add_child(knob)
		Build.ink(knob)
		pivot.visible = false
		row.append({"pivot": pivot, "arm": arm, "mat": mt, "ang": -0.75})
	_slots.append(row)
	# Status lamp over the panel, and the turn marker that floats over whoever's turn it is.
	var lamp := MeshInstance3D.new()
	var sm := SphereMesh.new()
	sm.radius = 0.16
	sm.height = 0.32
	lamp.mesh = sm
	var lm := StandardMaterial3D.new()
	lm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	lm.albedo_color = Color(0.3, 0.3, 0.3)
	lamp.material_override = lm
	add_child(lamp)
	lamp.position = o + n * (FACE + 0.1) + Vector3.UP * 2.45
	_lamps.append(lm)
	var mk := Node3D.new()
	add_child(mk)
	var bm := StandardMaterial3D.new()
	bm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	bm.albedo_color = col
	for s in [[Vector3(0.09, 0.3, 0.07), Vector3(0.05, 0.16, 0), 20.0], [Vector3(0.24, 0.07, 0.07), Vector3(0, 0.02, 0), 0.0],
			[Vector3(0.09, 0.3, 0.07), Vector3(-0.05, -0.13, 0), 20.0]]:
		var seg := MeshInstance3D.new()
		var sb := BoxMesh.new()
		sb.size = s[0]
		seg.mesh = sb
		seg.material_override = bm
		seg.position = s[1]
		seg.rotation_degrees.z = s[2]
		mk.add_child(seg)
	mk.visible = false
	_markers.append(mk)


# ------------------------------------------------------------------ rounds (server)

func round_spawn(_pid: int, i: int) -> Vector3:
	var n := maxi(players().size(), 1)
	var a := TAU * i / n + 0.4
	var r := 2.6 if n <= 6 else (2.0 if i % 2 == 0 else 3.6)
	return Vector3(cos(a) * r, 1.0, 1.5 + sin(a) * r * 0.8)


func panels_needed(alive: int) -> int:
	if Net.lab in ["fb_zap", "fb_safe", "fb_bump"]:
		return 1
	if alive >= 7:
		return 3
	if alive >= 5:
		return 2
	return 1


## Switches on a fresh panel: one per player it serves, plus two (4 to 7; at most 5 while three panels run).
func sw_count() -> int:
	var on := 0
	for P in panels:
		if P.on:
			on += 1
	var per := ceili(float(alive_ids().size()) / float(maxi(on, 1)))
	var sw := clampi(per + 2, 4, 5 if on >= 3 else MAX_SW)   # three panels at once: keep them short
	if phase == "play" and round_left < SURGE_AT:
		sw = maxi(sw - 2, 3)   # POWER SURGE: fresh panels come back with fewer switches
	return sw


func setup_round(n: int) -> void:
	if Net.lab == "fb_match" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(7)
	elif Net.lab == "fb_big" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(11)
	elif Net.lab in ["fb_zap", "fb_safe", "fb_bump"] and n == 1 and my_bots.is_empty():
		_spawn_my_bots(2)
	_clock = 0.0
	out.clear()
	prev_b.clear()
	bump_cd.clear()
	last_shove.clear()
	bot_target.clear()
	_first_zap_done = false
	for p in players():
		p.eliminated = false
	queue = everyone()
	queue.shuffle()
	if Net.lab in ["fb_zap", "fb_safe", "fb_bump"]:
		queue.erase(1)
		queue.push_front(1)
		round_time = 999.0
	panels.clear()
	var need := panels_needed(queue.size())
	for k in PANELS.size():
		panels.append({"on": k < need, "n": 3, "bad": 0, "flipped": [], "pid": 0, "t": 0.0, "stage": St.WAIT if k < need else St.OFF,
			"st": 0.2 + k * 0.5, "lever": -1, "by": 0})
	for k in PANELS.size():
		if panels[k].on:
			_reset_panel(k)
			panels[k].st = 0.1 + k * 0.6
	_send_state()


func _reset_panel(k: int) -> void:
	var P: Dictionary = panels[k]
	P.n = sw_count()
	P.flipped = []
	for i in P.n:
		P.flipped.append(false)
	P.bad = randi() % int(P.n)
	P.pid = 0
	P.lever = -1
	P.by = 0
	P.stage = St.WAIT
	P.st = SAFE_T


func alive_ids() -> Array:
	var ids: Array = []
	for p in players():
		if not out.has(p.peer_id):
			ids.append(p.peer_id)
	return ids


## Zapped players heckle with a fried, robotic voice for the rest of the round.
func voice_fx(pid: int) -> String:
	if out.has(pid) and phase in ["play", "post"]:
		return "zapped"
	return super(pid)


func timeout_winners() -> Array:
	_round_lens.append(snappedf(_clock, 0.1))
	return alive_ids()


func turn_len() -> float:
	return SURGE_T if round_left < SURGE_AT else TURN_T


func server_tick(dt: float) -> void:
	_bt += dt
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab in ["fb_match", "fb_big"]:
		game.inputs[1] = bot_input(1, _bt)
	elif Net.lab in ["fb_zap", "fb_safe", "fb_bump"]:
		_lab_inputs()
	super.server_tick(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_state()


func round_tick(dt: float) -> void:
	_clock += dt
	for pid in bump_cd.keys():
		bump_cd[pid] -= dt
	_inputs_tick()
	_bumps_tick()
	for k in panels.size():
		_panel_tick(k, dt)
	_lab_tick(dt)
	if Net.lab in ["fb_zap", "fb_safe", "fb_bump"]:
		return
	var alive := alive_ids()
	var n := players().size()
	if (n >= 2 and alive.size() <= 1) or (n == 1 and alive.is_empty()):
		_round_lens.append(snappedf(_clock, 0.1))
		end_round(alive)


func _panel_tick(k: int, dt: float) -> void:
	var P: Dictionary = panels[k]
	match P.stage:
		St.WAIT:
			P.st -= dt
			if P.st > 0.0:
				return
			var on := 0
			for Q in panels:
				if Q.on:
					on += 1
			if k != 0 and on > panels_needed(alive_ids().size()):
				P.on = false
				P.stage = St.OFF
				game.announce("The %s panel shuts off." % PANELS[k].name)
				_send_state()
				return
			var pid := _next_player()
			if pid == 0:
				return
			P.pid = pid
			P.t = turn_len()
			P.stage = St.TURN
			_turns += 1
			bot_think[pid] = 0.0 if Net.lab in ["fb_zap", "fb_safe", "fb_bump"] else (randf_range(0.5, 2.3) if randf() > 0.08 else 9.0)
			bot_target.erase(pid)
			_send_state()
		St.TURN:
			if out.has(P.pid) or game.players_by_peer.get(P.pid) == null:
				P.stage = St.WAIT
				P.st = SAFE_T
				_send_state()
				return
			P.t -= dt
			if P.t <= 0.0:
				var left := _unflipped(k)
				if not left.is_empty():
					too_slow[P.pid] = too_slow.get(P.pid, 0) + 1
					game.announce("TOO SLOW, %s! The panel picks one for you..." % _nm(P.pid))
					P["blame"] = 0
					_flip(k, left[randi() % left.size()], P.pid)
		St.RESOLVE:
			P.st -= dt
			if P.st > 0.0:
				return
			if P.lever == P.bad:
				_zap(k, P.by)
			else:
				safe_flips[P.by] = safe_flips.get(P.by, 0) + 1
				var left := _unflipped(k).size()
				P.stage = St.WAIT
				P.st = SAFE_T
				P.pid = 0
				if left == 1:
					game.announce("%s panel: ONE switch left. Guess which one." % PANELS[k].name)
				_send_state()
		St.ZAP:
			P.st -= dt
			if P.st <= 0.0:
				_reset_panel(k)
				_send_state()


## The next player in the rotation who is still in and not busy at another panel.
func _next_player() -> int:
	for j in queue.size():
		var pid: int = queue[j]
		if out.has(pid) or game.players_by_peer.get(pid) == null:
			continue
		var busy := false
		for Q in panels:
			if Q.on and Q.pid == pid and Q.stage in [St.TURN, St.RESOLVE]:
				busy = true
		if busy:
			continue
		queue.remove_at(j)
		queue.append(pid)
		return pid
	return 0


func _unflipped(k: int) -> Array:
	var l: Array = []
	var P: Dictionary = panels[k]
	for i in int(P.n):
		if not P.flipped[i]:
			l.append(i)
	return l


## Flip lever i on panel k. The active player's flip waits RESOLVE_T for suspense; a bystander's
## bump resolves on the spot.
func _flip(k: int, i: int, by: int) -> void:
	var P: Dictionary = panels[k]
	P.flipped[i] = true
	if P.stage == St.TURN and by == P.pid:
		P.lever = i
		P.by = by
		P.stage = St.RESOLVE
		P.st = RESOLVE_T
	elif i == P.bad:
		P.lever = i
		_zap(k, by)
	_send_state()


func _inputs_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pr: int = b & ~int(prev_b.get(pid, 0))
		prev_b[pid] = b
		if (pr & (8 | 2)) == 0 or out.has(pid) or p.knocked > 0.0:
			continue
		for k in panels.size():
			var P: Dictionary = panels[k]
			if not P.on or P.stage != St.TURN or P.pid != pid:
				continue
			var best := -1
			var bd := REACH
			for i in _unflipped(k):
				var d := _flat(lever_pos(k, i, P.n), p.global_position)
				if d < bd:
					bd = d
					best = i
			if best >= 0:
				P["blame"] = 0
				_flip(k, best, pid)


func _bumps_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		if out.has(pid) or p.knocked <= 0.0 or float(bump_cd.get(pid, 0.0)) > 0.0:
			continue
		var pos: Vector3 = p.global_position
		for k in panels.size():
			var P: Dictionary = panels[k]
			if not P.on or not (P.stage in [St.TURN, St.WAIT]):
				continue
			for i in _unflipped(k):
				var lp := lever_pos(k, i, P.n)
				if _flat(lp, pos) < BUMP_R and absf(pos.y - lp.y) < 1.3:
					bump_cd[pid] = BUMP_CD
					_bumps += 1
					var sh: Array = last_shove.get(pid, [0, -100.0])
					var who := ""
					if _clock - float(sh[1]) < BLAME_T and int(sh[0]) != pid:
						who = _nm(int(sh[0]))
						P["blame"] = int(sh[0])
					else:
						P["blame"] = 0
					game.announce("BUMP! %s hit a switch%s" % [_nm(pid), (" (thanks, %s)" % who) if who != "" else ""])
					_flip(k, i, pid)
					break
			if float(bump_cd.get(pid, 0.0)) > 0.0:
				break


func _zap(k: int, victim: int) -> void:
	var P: Dictionary = panels[k]
	P.stage = St.ZAP
	P.st = ZAP_T
	_zaps += 1
	_zap_n += 1
	var lp := lever_pos(k, P.lever if P.lever >= 0 else P.bad, P.n)
	game.fx("boom", lp, 0.35)
	var p = game.players_by_peer.get(victim)
	var blame: int = int(P.get("blame", 0))
	P["blame"] = 0
	if p != null and is_instance_valid(p) and not out.has(victim):
		out[victim] = true
		p.eliminated = true
		fried[victim] = fried.get(victim, 0) + 1
		if not _first_zap_done and players().size() >= 3:
			first_out[victim] = first_out.get(victim, 0) + 1
		_first_zap_done = true
		var away := p_n(k)
		var to: Vector3 = p.global_position - lp
		to.y = 0.0
		if to.length() > 0.3:
			away = (away + to.normalized()).normalized()
		p.knock(2.2)
		p.apply_central_impulse((away * 6.5 + Vector3.UP * 5.0) * p.mass)
		game.fx("steam", p.global_position + Vector3.UP * 0.6, 1.2)
		if blame != 0 and blame != victim:
			framed[blame] = framed.get(blame, 0) + 1
		var left := alive_ids().size()
		game.announce("ZAP! %s got fried%s%s" % [_nm(victim), (" (shoved by %s!)" % _nm(blame)) if blame != 0 and blame != victim else "",
			("  ·  %d left" % left) if left > 1 else ""], true)
		# Their turn at any other panel is over.
		for j in panels.size():
			var Q: Dictionary = panels[j]
			if j != k and Q.on and Q.pid == victim and Q.stage == St.TURN:
				Q.stage = St.WAIT
				Q.st = SAFE_T
				Q.pid = 0
	_send_state()
	var vic_eid: int = p.eid if p != null and is_instance_valid(p) else 0
	_broadcast_zap(k, P.lever if P.lever >= 0 else P.bad, vic_eid)


## A player's name (test bots aren't in Net.players, so fall back to the body's name).
func _nm(pid: int) -> String:
	if Net.players.has(pid):
		return pname_of(pid)
	var p = game.players_by_peer.get(pid)
	return str(p.pname) if p != null and is_instance_valid(p) else "someone"


func on_slap(a, b) -> void:
	if a != null and b != null and b.get("peer_id") != null and a.get("peer_id") != null:
		last_shove[b.peer_id] = [a.peer_id, _clock]


func on_player_fell(p) -> void:
	respawn(p, Vector3(0, 1.5, 2.0))


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		out[p.peer_id] = true
		p.eliminated = true   # joined mid-round: heckle until the next round


# ------------------------------------------------------------------ net: state + zap events

func _send_state() -> void:
	_send_t = 0.5
	var ps: Array = []
	for k in panels.size():
		var P: Dictionary = panels[k]
		var mask := 0
		for i in (P.flipped as Array).size():
			if P.flipped[i]:
				mask |= 1 << i
		ps.append([1 if P.on else 0, int(P.n), mask, int(P.pid), snappedf(float(P.t), 0.01), int(P.stage),
			int(P.bad) if P.stage == St.ZAP else -1])
	var d := {"p": ps, "play": phase == "play"}
	if not Net.dedicated:
		_c_state(d)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_state", d)


@rpc("authority", "call_remote", "reliable")
func _c_state(d: Dictionary) -> void:
	_cs = d
	_cs_at = _now


func _broadcast_zap(k: int, i: int, eid: int) -> void:
	if not Net.dedicated:
		_c_zap(k, i, eid)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_zap", k, i, eid)


@rpc("authority", "call_remote", "reliable")
func _c_zap(k: int, i: int, eid: int) -> void:
	if Net.dedicated or _slots.is_empty():
		return
	var n := 3
	var ps: Array = _cs.get("p", [])
	if k < ps.size():
		n = int(ps[k][1])
	var from := lever_pos(k, i, n)
	_sound("zap", from, 4.0)
	_dark_t = 0.8
	var bolt := Node3D.new()
	add_child(bolt)
	_bolts.append([bolt, 0.45, from, eid])


# ------------------------------------------------------------------ client visuals

func _process(dt: float) -> void:
	_now += dt
	if Net.dedicated or _slots.is_empty():
		return
	var ps: Array = _cs.get("p", [])
	for k in _slots.size():
		var row: Array = _slots[k]
		var st: Array = ps[k] if k < ps.size() else [0, 3, 0, 0, 0.0, St.OFF, -1]
		var on: bool = int(st[0]) == 1
		var n: int = int(st[1])
		var mask: int = int(st[2])
		var stage: int = int(st[5])
		var bad: int = int(st[6])
		var newly: int = mask & ~int(_shown_mask[k])
		_shown_mask[k] = mask
		for i in row.size():
			var s: Dictionary = row[i]
			var piv: Node3D = s.pivot
			piv.visible = on and i < n
			if not piv.visible:
				continue
			piv.position = lever_pos(k, i, n) - p_n(k) * KNOB_OUT
			if newly & (1 << i):
				_sound("clunk", piv.global_position, 0.0)
			var down := (mask & (1 << i)) != 0
			var want := 0.8 if down else -0.75
			s.ang = lerpf(float(s.ang), want, 1.0 - exp(-18.0 * dt))
			var shake := 0.0
			if stage == St.ZAP and i == bad:
				shake = sin(_now * 70.0) * 0.12
			(s.arm as Node3D).rotation.x = float(s.ang) + shake
			var mt: StandardMaterial3D = s.mat
			if stage == St.ZAP and i == bad:
				mt.albedo_color = Color(0.1, 0.08, 0.06) if fmod(_now, 0.12) < 0.06 else Color(1.0, 0.95, 0.4)
			elif down:
				mt.albedo_color = Color(0.45, 0.45, 0.47)
			else:
				mt.albedo_color = Color(0.9, 0.15, 0.1)
		# Lamp: grey off, green live turn (blinks when time is short), yellow deciding, red zap.
		var lm: StandardMaterial3D = _lamps[k]
		var tl: float = float(st[4]) - (_now - _cs_at) if stage == St.TURN else 0.0
		match stage:
			St.TURN:
				lm.albedo_color = Color(0.2, 1.0, 0.3) if tl > 2.0 or fmod(_now, 0.3) < 0.18 else Color(0.1, 0.3, 0.1)
			St.RESOLVE:
				lm.albedo_color = Color(1.0, 0.85, 0.1)
			St.ZAP:
				lm.albedo_color = Color(1.0, 0.1, 0.05) if fmod(_now, 0.16) < 0.1 else Color(0.2, 0.02, 0.0)
			St.WAIT:
				lm.albedo_color = Color(0.25, 0.55, 0.3) if on else Color(0.25, 0.25, 0.25)
			_:
				lm.albedo_color = Color(0.25, 0.25, 0.25)
		var mk: Node3D = _markers[k]
		var who = game.players_by_peer.get(int(st[3])) if game != null else null
		mk.visible = on and stage in [St.TURN, St.RESOLVE] and who != null and is_instance_valid(who)
		if mk.visible:
			mk.global_position = who.global_position + Vector3.UP * (1.55 + sin(_now * 4.0) * 0.08)
			mk.rotation.y = _now * 3.0
			mk.scale = Vector3.ONE * (1.6 if tl < 2.0 and stage == St.TURN and fmod(_now, 0.3) < 0.15 else 1.3)
	_bolts_tick(dt)
	_blackout_tick(dt)


func _bolts_tick(dt: float) -> void:
	for j in range(_bolts.size() - 1, -1, -1):
		var b: Array = _bolts[j]
		b[1] = float(b[1]) - dt
		var node: Node3D = b[0]
		if float(b[1]) <= 0.0:
			node.queue_free()
			_bolts.remove_at(j)
			continue
		for c in node.get_children():
			c.queue_free()
		var to: Vector3 = b[2] + Vector3(0, -0.4, 1.0)
		var e = game.entities.get(int(b[3])) if int(b[3]) > 0 else null
		if e != null and is_instance_valid(e):
			to = e.global_position + Vector3.UP * 0.3
		var from: Vector3 = b[2]
		var segs := 7
		var prev := from
		var m := StandardMaterial3D.new()
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		m.albedo_color = Color(1.0, 1.0, 0.6) if fmod(_now, 0.1) < 0.05 else Color(0.6, 0.85, 1.0)
		for s in segs:
			var t := float(s + 1) / segs
			var pt := from.lerp(to, t)
			if s < segs - 1:
				pt += Vector3(randf_range(-0.25, 0.25), randf_range(-0.25, 0.25), randf_range(-0.25, 0.25))
			var len := prev.distance_to(pt)
			if len > 0.01:
				var seg := MeshInstance3D.new()
				var bm := BoxMesh.new()
				bm.size = Vector3(0.05, 0.05, len)
				seg.mesh = bm
				seg.material_override = m
				node.add_child(seg)
				seg.global_position = (prev + pt) * 0.5
				if absf((pt - prev).normalized().dot(Vector3.UP)) < 0.99:
					seg.look_at(pt, Vector3.UP)
			prev = pt


func _blackout_tick(dt: float) -> void:
	if _dark_t <= 0.0:
		return
	if _dark == null:
		var cl := CanvasLayer.new()
		cl.layer = -1   # under the HUD
		add_child(cl)
		_dark = ColorRect.new()
		_dark.set_anchors_preset(Control.PRESET_FULL_RECT)
		_dark.mouse_filter = Control.MOUSE_FILTER_IGNORE
		cl.add_child(_dark)
	_dark_t = maxf(_dark_t - dt, 0.0)
	var k := 0.8 - _dark_t
	var c := Color(0, 0, 0, 0)
	var e := _bulb_e
	if k < 0.07:
		c = Color(1, 1, 0.85, 0.55)    # the flash
		e = _bulb_e * 3.0
	elif k < 0.5:
		var flick := fmod(k, 0.13) < 0.03
		c = Color(0, 0, 0.02, 0.35 if flick else 0.82)
		e = _bulb_e * (0.6 if flick else 0.0)
	else:
		var f := (0.8 - k) / 0.3
		c = Color(0, 0, 0.02, 0.82 * f)
		e = _bulb_e * (1.0 - f)
	_dark.color = c
	if _bulb != null:
		_bulb.light_energy = e


func _sound(nm: String, pos: Vector3, vol_db: float) -> void:
	if Audio.i == null:
		return
	if not _snd.has(nm):
		var bytes := FileAccess.get_file_as_bytes("res://games/fuse_box/%s.ogg" % nm)
		_snd[nm] = AudioStreamOggVorbis.load_from_buffer(bytes) if bytes.size() > 0 else null
	if _snd[nm] == null:
		return
	var pl := AudioStreamPlayer3D.new()
	pl.stream = _snd[nm]
	pl.bus = "SFX"
	pl.unit_size = 7.0
	pl.volume_db = vol_db
	pl.pitch_scale = randf_range(0.92, 1.08)
	add_child(pl)
	pl.global_position = pos
	pl.finished.connect(pl.queue_free)
	pl.play()


# ------------------------------------------------------------------ HUD, prompts, results

func round_lines() -> Array:
	if phase != "play":
		return []
	var lines: Array = ["Un-zapped: %d of %d" % [alive_ids().size(), players().size()]]
	for k in panels.size():
		var P: Dictionary = panels[k]
		if not P.on:
			continue
		var left := _unflipped(k).size()
		var who := "..."
		match P.stage:
			St.TURN:
				who = "%s  %ds" % [_nm(P.pid), ceili(P.t)]
			St.RESOLVE:
				who = "%s  ...click" % _nm(P.pid)
			St.ZAP:
				who = "ZAP!"
		lines.append("%s panel: %s  ·  %d switch%s up" % [PANELS[k].name, who, left, "" if left == 1 else "es"])
	if round_left < SURGE_AT:
		lines.append("POWER SURGE: short turns, fewer switches!")
	return lines


func prompt_for(player) -> String:
	if int(player.net_flags) & 8:
		return "Fried! {slap} people into the switches. You're back next round."
	var ps: Array = _cs.get("p", [])
	var me: int = player.peer_id
	for k in ps.size():
		var st: Array = ps[k]
		if int(st[0]) == 1 and int(st[3]) == me and int(st[5]) == St.TURN:
			var tl := maxf(float(st[4]) - (_now - _cs_at), 0.0)
			var near := false
			for i in int(st[1]):
				if (int(st[2]) & (1 << i)) == 0 and _flat(lever_pos(k, i, int(st[1])), player.global_position) < REACH:
					near = true
			if near:
				return "=YOUR TURN: {use} flip this switch! (%d)" % ceili(tl)
			return "=YOUR TURN: go to the %s panel and {use} a switch! (%d)" % [PANELS[k].name, ceili(tl)]
		if int(st[0]) == 1 and int(st[3]) == me and int(st[5]) == St.RESOLVE:
			return "=...click..."
	for k in ps.size():
		var st: Array = ps[k]
		if int(st[0]) == 1 and _flat(PANELS[k].o, player.global_position) < 3.0:
			return "Not your turn. {slap} whoever's at the panel into a switch."
	return ""


func extra_results() -> Array:
	var lines: Array = []
	award(lines, safe_flips, "Steady hands: %s (%d safe flips)")
	award(lines, framed, "Electrician from hell: %s (%d people shoved into the bad switch)")
	award(lines, too_slow, "Paralysed by choice: %s (%d turns timed out)", "shame")
	award(lines, first_out, "First one fried: %s (%d times)", "shame")
	return lines


# ------------------------------------------------------------------ bots

func _active_panel(pid: int) -> int:
	for k in panels.size():
		var P: Dictionary = panels[k]
		if P.on and P.pid == pid and P.stage == St.TURN:
			return k
	return -1


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or panels.is_empty():
		return {}
	var pos: Vector3 = p.global_position
	if phase != "play":
		return {"m": Vector2(sin(t * 0.5 + pid), cos(t * 0.4 + pid)) * 0.2, "b": 0}
	var tick := int(t * 60.0)
	var k := _active_panel(pid)
	if k >= 0:
		var P: Dictionary = panels[k]
		var tgt: int = int(bot_target.get(pid, -1))
		if tgt < 0 or tgt >= int(P.n) or P.flipped[tgt]:
			var left := _unflipped(k)
			tgt = left[randi() % left.size()] if not left.is_empty() else 0
			bot_target[pid] = tgt
		var lp := lever_pos(k, tgt, P.n)
		var stand := lp + p_n(k) * 0.4
		var to := stand - pos
		to.y = 0.0
		var mv := to.normalized() * clampf(to.length() * 2.0, 0.0, 1.0) if to.length() > 0.05 else Vector3.ZERO
		var b := 0
		var waited := turn_len() - float(P.t)
		if _flat(lp, pos) < REACH * 0.85 and waited >= float(bot_think.get(pid, 0.0)) and tick % 2 == 0:
			b = 8
		return {"m": Vector2(mv.x, mv.z), "a": -p_n(k), "b": b}
	# Not my turn: sometimes go shove whoever is at a panel into it, else mill about the middle.
	var shover := fmod(t * 0.19 + pid * 0.37, 1.0) < (0.45 if out.has(pid) else 0.3)
	if shover:
		for j in panels.size():
			var Q: Dictionary = panels[j]
			if not Q.on or Q.stage != St.TURN or Q.pid == pid:
				continue
			var v = game.players_by_peer.get(Q.pid)
			if v == null or not is_instance_valid(v):
				continue
			var vp: Vector3 = v.global_position
			if _flat(vp, _face_point(j, vp)) > 1.6:
				continue
			var behind := vp + p_n(j) * 0.85
			var to := behind - pos
			to.y = 0.0
			var b := 0
			var into := -p_n(j)
			if to.length() < 0.45 and _flat(vp, pos) < 1.3 and p.slap_cd <= 0.0 and tick % 2 == 0:
				b = 4
				into = (vp - pos)
				into.y = 0.0
				into = (into.normalized() - p_n(j)).normalized()
			var mv := to.normalized() * clampf(to.length() * 2.0, 0.0, 1.0)
			return {"m": Vector2(mv.x, mv.z), "a": into if b else mv, "b": b}
	var home := Vector3(sin(t * 0.3 + pid * 1.7) * 3.0, 0, 1.6 + cos(t * 0.25 + pid) * 2.4)
	var to2 := home - pos
	to2.y = 0.0
	var mv2 := to2.normalized() * clampf(to2.length() * 0.6, 0.0, 0.8)
	return {"m": Vector2(mv2.x, mv2.z), "a": mv2, "b": 0}


## The point on panel j's face line closest to pos (for "is someone standing at that panel").
func _face_point(j: int, pos: Vector3) -> Vector3:
	var o: Vector3 = PANELS[j].o + p_n(j) * FACE
	var r := p_r(j)
	var along := clampf((pos - o).dot(r), -PANEL_W * 0.5, PANEL_W * 0.5)
	return o + r * along


func _spawn_my_bots(count: int) -> void:
	for k in count:
		var pid := 940 + k
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": BOT_NAMES[k], "color": Color.from_hsv(fmod(k * 0.14 + 0.05, 1.0), 0.65, 0.95)})
		game.spawn("player", round_spawn(pid, k + 1), d)
		my_bots.append(pid)
	var i := 0
	for p in players():
		respawn(p, round_spawn(p.peer_id, i) + Vector3.UP * 0.5)
		i += 1


# ------------------------------------------------------------------ labs

## Lab bots stand still in the middle (fb_bump: bot 940 does the shoving).
func _lab_inputs() -> void:
	for pid in my_bots:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	if panels.is_empty() or phase != "play":
		game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
		return
	var host = game.players_by_peer.get(1)
	var P: Dictionary = panels[0]
	if host == null:
		return
	var tick := int(_bt * 60.0)
	match Net.lab:
		"fb_zap", "fb_safe":
			if _lab_phase == 0 and P.stage == St.TURN and P.pid == 1:
				bot_target[1] = int(P.bad) if Net.lab == "fb_zap" else (int(P.bad) + 1) % int(P.n)
				var inp := bot_input(1, _bt)
				game.inputs[1] = inp
			else:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
		"fb_bump":
			var safe_i := (int(P.bad) + 1) % int(P.n)
			var lp := lever_pos(0, safe_i, P.n)
			var stand := lp + p_n(0) * 0.75
			var hp: Vector3 = host.global_position
			var to := stand - hp
			to.y = 0.0
			var mv := to.normalized() * clampf(to.length() * 2.0, 0.0, 1.0) if to.length() > 0.05 else Vector3.ZERO
			game.inputs[1] = {"m": Vector2(mv.x, mv.z) if _lab_phase == 0 else Vector2.ZERO, "b": 0}
			var bot = game.players_by_peer.get(940)
			if bot != null:
				var bp: Vector3 = bot.global_position
				var behind := hp + p_n(0) * 0.9
				var tb := behind - bp
				tb.y = 0.0
				var mb := tb.normalized() * clampf(tb.length() * 2.0, 0.0, 1.0) if tb.length() > 0.05 else Vector3.ZERO
				var b := 0
				if _lab_phase == 1 and tb.length() < 0.35 and bot.slap_cd <= 0.0 and tick % 2 == 0:
					b = 4
				game.inputs[940] = {"m": Vector2(mb.x, mb.z), "a": -p_n(0), "b": b}


func _lab_tick(dt: float) -> void:
	if not Net.lab in ["fb_zap", "fb_safe", "fb_bump"]:
		return
	_fl_t += dt
	var P: Dictionary = panels[0]
	match Net.lab:
		"fb_zap":
			if _lab_phase == 0 and out.has(1):
				_lab_phase = 1
				var host = game.players_by_peer.get(1)
				lab_m = {"zapped_at": _fl_t, "knocked": host.knocked > 0.0, "eliminated": host.eliminated, "zaps": _zaps}
				_fl_t = 0.0
			elif _lab_phase == 1 and P.stage == St.TURN:
				lab_m["reset_switches"] = int(P.n)
				lab_m["all_up"] = _unflipped(0).size() == int(P.n)
				lab_m["next_turn"] = _nm(int(P.pid))
				if not (lab_m.knocked and lab_m.eliminated and lab_m.all_up and int(P.pid) != 1):
					lab_m["FAIL"] = "the bad switch didn't zap, reset and pass the turn"
				lab_report()
			elif _fl_t > 15.0:
				lab_m["FAIL"] = "timeout (phase %d)" % _lab_phase
				lab_report()
		"fb_safe":
			if _lab_phase == 0 and P.stage == St.WAIT and _unflipped(0).size() == int(P.n) - 1:
				_lab_phase = 1
				lab_m = {"flipped_at": _fl_t, "out": out.has(1), "safe_flips": safe_flips.get(1, 0)}
			elif _lab_phase == 1 and P.stage == St.TURN:
				lab_m["next_turn"] = _nm(int(P.pid))
				lab_m["switches_up"] = _unflipped(0).size()
				if out.has(1) or int(P.pid) == 1 or int(lab_m.safe_flips) != 1:
					lab_m["FAIL"] = "a safe switch didn't pass the turn"
				lab_report()
			elif _fl_t > 15.0:
				lab_m["FAIL"] = "timeout (phase %d)" % _lab_phase
				lab_report()
		"fb_bump":
			var host = game.players_by_peer.get(1)
			var lp := lever_pos(0, (int(P.bad) + 1) % int(P.n), P.n)
			if _lab_phase == 0 and P.stage == St.TURN and P.pid == 1 and _flat(host.global_position, lp + p_n(0) * 0.75) < 0.2:
				_lab_phase = 1
				P.t = 30.0   # plenty of time: the shove has to do it
			elif _lab_phase == 1 and _bumps > 0:
				_lab_phase = 2
				lab_m = {"bumped_at": _fl_t, "flipped": int(P.n) - _unflipped(0).size(), "by_host": int(P.by) == 1,
					"shove": last_shove.has(1) and int(last_shove[1][0]) == 940}
				if not (lab_m.flipped == 1 and lab_m.shove):
					lab_m["FAIL"] = "the shove didn't flip a lever"
				lab_report()
			elif _fl_t > 20.0:
				lab_m["FAIL"] = "timeout (phase %d, bumps %d)" % [_lab_phase, _bumps]
				lab_report()


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab in ["fb_match", "fb_big"] and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_lens": _round_lens, "turns": _turns,
			"zaps": _zaps, "bumps": _bumps, "framed": _sum(framed), "too_slow": _sum(too_slow), "players": players().size()}
		if match_winners().is_empty():
			lab_m["FAIL"] = "no match winner"
		for l in _round_lens:
			if float(l) < 10.0 or float(l) > 75.0:
				lab_m["FAIL"] = "round length %.1f s out of range" % l
		lab_report()
	return over


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s
