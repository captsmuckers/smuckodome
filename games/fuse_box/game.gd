extends "res://scripts/modes/round_mode.gd"
## FUSE BOX: the garage breaker panel has a row of big lever switches and one of them is wired wrong.
## Everyone waits in the bleachers behind the glass. When it's your turn you're sent to a panel: flip a
## switch (aim at it, {grab}). Wrong one = ZAP, blackout, you're out. Flipped switches stay down, so every safe
## flip makes the next one riskier. Pure nerve: nobody can slap, grab or shove. Last one un-zapped wins,
## best of 3. Design: jobs/fuse_box.md.
##
## Builder's notes (2026-11-28, reworked after the first playtest: "not clear whose turn it is",
## "everyone should be behind a wall unless it's their turn", "no need to push, it's a chance game")
## - Up to three panels (back, left, right wall) run turns at the same time so nobody waits long:
##   1 panel for 2-4 players still in, 2 for 5-6, 3 for 7+. A panel shuts off between turns when fewer
##   are needed. Each panel resets after a zap with (players per panel + 2) switches, 4 to 7.
## - The garage is split by a glass wall at z = WALL_Z: the pit (panels) behind it, the bleachers in front.
##   The glass is a low wall + see-through pane + a player-only barrier (layer 2) up to 8 m. The active
##   player is teleported in front of their panel when the turn starts and back to the bleachers
##   when it ends (teleport, not a gate: with three panels running at once a gate would let others slip
##   through). _fence_tick is the safety net: anyone in the pit who isn't mid-turn goes back to the
##   bleachers, a mid-turn player outside the pit goes back to their panel (so nobody stays stuck in the
##   barrier). A zapped player gets ZAP_HOLD seconds of flying before being walked out.
## - No pushing: _filter_inputs strips {grab} and {slap} (bits 2 and 4) from every input each tick, so
##   players can't slap, shove, grab or carry each other. Each lever knob is a world button
##   (scripts/world_buttons.gd, 2026-11-29 phase 2): aim at the switch you mean and press {grab} ({use} works
##   too). Only the player whose turn it is at that panel may press it (button_enabled); the hover outline
##   and chip say which one you're on. No more "nearest knob to your feet".
## - Whose turn (owner, 2026-11-29: "This UI is overwhelming, it just needs a timer and Your Turn"): the
##   round timer, one big YOUR TURN + seconds on your own screen, and the countdown on the panel's own LED
##   (with the lamp blinking). For everyone watching: a glowing ring + spotlight and the bolt marker over the
##   active player. No banner lines, no cards, no turn-order strip, no floating name signs, no floor text.
## - Clients draw all that from a small state dict (_c_state: panels with the player's name and time left,
##   sent on change and twice a second) and a _c_zap event. Sounds: zap.ogg, clunk.ogg (made with ffmpeg,
##   loaded from raw bytes).
## - Overtime (the clock runs out with 2+ in): every panel comes back with OT_SW switches and turns are
##   OT_TURN_T s, so it ends within a few turns; overtime_pick (the machine's 20 s cap) prefers the most
##   safe flips this round.
## - What to tune: TURN_T / SURGE_T / SURGE_AT (turn length), sw_count() (switches per panel),
##   panels_needed(). Labs: fb_zap (bad switch zaps + resets + passes turn), fb_safe (safe switch passes
##   the turn), fb_noslap (slapping/grabbing the active player does nothing), fb_wall (waiting players
##   can't get into the pit), fb_turns (active players reach their panel and come back, two panels at
##   once), fb_match (8 bots), fb_big (16 players, three panels), fb_buttons (presses: only your turn, only
##   unflipped, only at your panel, from the orbit camera), fb_overtime (a timeout with 3 left ends in
##   overtime with one winner), fb_double (two last players zapped in one tick share the round).

const META := {
	"id": "fuse_box",
	"name": "FUSE BOX",
	"type": "Free-for-all",
	"quick": true,
	"players": [3, 16],
	"author": "Claude",
	"card": {
		"goal": "Flip a breaker switch on your turn. One is wired wrong: ZAP, you're out. Last one un-zapped wins the round.",
		"how": [
			"Wait behind the glass. On YOUR TURN you're sent to a panel (its light counts down).",
			"Aim at a switch and press {grab}. Wait %d s and the panel flips one for you." % TURN_T,
			"Flipped switches stay down, so every safe flip makes the next one riskier.",
			"Best of 3. Clock out with 2+ left: OVERTIME, panels come back with %d switches." % OT_SW,
		],
		"tip": "Heckling through the glass is encouraged. It's the only thing you can do.",
		"score": "Last one un-zapped takes the round. {rounds}. Wait 5 s and the panel flips one for you.",
		"controls": [["{grab}", "Flip the switch you look at"], ["{move}", "Move (behind the glass)"]],
		"team": "Free-for-all",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,8.5,11,0,1,-2",
	"labs": ["fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_turns", "fb_match", "fb_big", "fb_buttons", "fb_overtime", "fb_double", "fuse_box_settings"],
}

const Audio = preload("res://scripts/audio.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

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
const WALL_Z := 2.4           # the glass: panels behind it (z < WALL_Z), bleachers in front
const TURN_T := 5.0           # seconds to flip on your turn
const BIG_TURN_T := 4.0       # ...with BIG_AT or more players still in (review 3.18 N1: less waiting at 12-16)
const BIG_AT := 7
const OT_SW := 2              # overtime: every fresh panel has this many switches (a coin flip)
const OT_TURN_T := 3.0        # overtime: seconds per turn
const SURGE_T := 3.5          # ...once the round clock gets low
const SURGE_AT := 30.0        # round_left below this = SURGE
const RESOLVE_T := 0.45       # lever clunks down... then we find out
const SAFE_T := 0.25          # pause before the next turn
const ZAP_T := 1.5            # zap + blackout, then the panel resets
const ZAP_HOLD := 1.2         # a zapped player flies this long before being walked back out
const LAB_SOLO := ["fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_buttons"]   # one panel, host goes first
const LAB_ENDLESS := ["fb_zap", "fb_safe", "fb_noslap", "fb_wall", "fb_turns", "fb_buttons"]   # rounds never end
const PANELS := [
	{"o": Vector3(0, 0, -HALF_Z), "n": Vector3(0, 0, 1), "name": "BACK", "col": Color(1.0, 0.8, 0.1)},
	{"o": Vector3(-HALF_X, 0, -0.8), "n": Vector3(1, 0, 0), "name": "LEFT", "col": Color(0.2, 0.8, 1.0)},
	{"o": Vector3(HALF_X, 0, -0.8), "n": Vector3(-1, 0, 0), "name": "RIGHT", "col": Color(1.0, 0.4, 0.65)},
]
enum St { OFF, WAIT, TURN, RESOLVE, ZAP }
const BOT_NAMES := ["Sparky", "Volt", "Fuse", "Amp", "Ohm", "Watt", "Breaker", "Socket", "Dimmer", "Relay", "Coil", "Diode",
	"Joule", "Spark", "Tesla"]

# ------------------------------------------------------------------ server state
var panels: Array = []        # per panel: {on, n, bad, flipped[], pid, t, stage, st, lever, by}
var queue: Array = []         # turn rotation (peer ids)
var out := {}                 # pid -> true (zapped this round)
var prev_b := {}
var _last_turn := {}          # pid -> _clock when last seen mid-turn
var hold := {}                # pid -> seconds before _fence_tick walks them out (zap flight)
var bot_target := {}
var bot_think := {}
var _clock := 0.0
var _send_t := 0.0
var _zap_n := 0
var _first_zap_done := false
# stats (whole match)
var safe_flips := {}
var fried := {}
var first_out := {}
var too_slow := {}
var _round_lens: Array = []
var _turns := 0
var _fenced := 0              # times _fence_tick had to move a waiting player out of the pit
var _slaps := 0               # on_slap calls (must stay 0: slap is filtered out)
var _zaps := 0
var round_safe := {}          # pid -> safe flips this round (overtime_pick)
var _zapped_tick: Array = []  # zapped since this tick began (a double zap of the last two shares the round)
var _doubles := 0
var _ot_rounds := 0
var _presses := 0             # switch buttons pressed
var _refused := {}            # bot/lab presses refused, by reason
# labs
var my_bots: Array = []
var _bt := 0.0
var _fl_t := 0.0
var _lab_phase := 0
var _lab_free := {}           # lab: pids _fence_tick leaves alone
var _lab_v := {}              # lab measurements
var _lt_act := {}             # fb_turns: panel -> {pid, t0, reach}
var _lt_back: Array = []      # fb_turns: [pid, ended_at]

# ------------------------------------------------------------------ client state
var _cs: Dictionary = {}
var _cs_at := 0.0
var _now := 0.0
var _slots: Array = []        # [panel][i] -> {pivot, arm, mat, angle}
var _lamps: Array = []        # [panel] -> material
var _markers: Array = []      # [panel] -> Node3D
var _rings: Array = []        # [panel] -> MeshInstance3D (glowing ring under the active player)
var _spots: Array = []        # [panel] -> SpotLight3D (follows the active player)
var _piv: Array = []          # [panel][i] -> Node3D lever pivot (every computer: it carries the switch's button)
var _was_mine := false
var _my_turn_t := 9.0         # seconds since your turn started (the banner pops)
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
	wall_in(Vector3(-25, -3, -25), Vector3(25, 0, 25))   # hard walls: nobody leaves the map (playtest 2026-11-28)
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
	_build_glass()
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


## The glass wall between the pit (panels) and the bleachers: a low wall, a see-through pane on posts,
## a rail, and a player-only barrier much taller than anyone can jump.
func _build_glass() -> void:
	var w := HALF_X * 2.0
	var metal := Color(0.32, 0.33, 0.36)
	Build.box(self, Vector3(w, 0.9, 0.22), Vector3(0, 0.45, WALL_Z), Color(0.55, 0.52, 0.48))
	Build.box(self, Vector3(w, 0.06, 0.3), Vector3(0, 0.93, WALL_Z), metal, Vector3.ZERO, false)
	Build.box(self, Vector3(w, 1.5, 0.05), Vector3(0, 1.7, WALL_Z), Color(0.7, 0.9, 1.0, 0.22), Vector3.ZERO, false)
	Build.box(self, Vector3(w, 0.09, 0.12), Vector3(0, 2.48, WALL_Z), metal, Vector3.ZERO, false)
	for j in 9:
		Build.box(self, Vector3(0.08, 1.6, 0.1), Vector3(-HALF_X + j * 2.0, 1.7, WALL_Z), metal, Vector3.ZERO, false)
	Build.barrier(self, Vector3(w + 0.6, 8.0, 0.3), Vector3(0, 4.0, WALL_Z))
	# Yellow line on the pit side and two benches at the back of the bleachers (no words on the floor).
	Build.box(self, Vector3(w, 0.02, 0.18), Vector3(0, 0.012, WALL_Z - 0.3), Color(0.95, 0.78, 0.1), Vector3.ZERO, false)
	for x in [-3.6, 3.6]:
		Build.box(self, Vector3(5.0, 0.45, 0.6), Vector3(x, 0.225, 6.65), WOOD)


func _build_panel(k: int) -> void:
	var o: Vector3 = PANELS[k].o
	var n := p_n(k)
	var yaw := p_yaw(k)
	var col: Color = PANELS[k].col
	Build.box(self, Vector3(PANEL_W, 1.7, FACE), o + n * (FACE * 0.5) + Vector3.UP * 1.35, Color(0.5, 0.53, 0.56), Vector3(0, yaw, 0))
	Build.box(self, Vector3(PANEL_W - 0.2, 0.14, 0.05), o + n * (FACE + 0.02) + Vector3.UP * 2.08, col, Vector3(0, yaw, 0), false)
	Build.box(self, Vector3(PANEL_W - 0.2, 0.06, 0.05), o + n * (FACE + 0.02) + Vector3.UP * 0.62, col, Vector3(0, yaw, 0), false)
	Build.cyl(self, 0.07, WALL_H - 2.2, o + n * 0.12 + Vector3.UP * (2.2 + (WALL_H - 2.2) * 0.5), Color(0.4, 0.4, 0.42), Vector3.ZERO, false)   # conduit
	# (No hazard-stripe zone on the floor any more: it read as a pad. The ring + spotlight mark the active
	# player; the switches themselves are the buttons.)
	# The countdown LED on the panel (its own light: the turn's seconds, ZAP, ...): led_text() draws it.
	buttons.led(self, "led.%d" % k, self, WorldButtons.face(o + n * (FACE + 0.005) + Vector3.UP * 1.82, n, Vector3.UP),
		{"size": Vector2(0.9, 0.36), "text_h": 0.32})
	# Levers: a pivot per slot on every computer (it carries the switch's world button, a ball picker on the
	# knob); the meshes only where there's a screen. _place_slots() moves unused slots out of the way.
	var row: Array = []
	var prow: Array = []
	for i in MAX_SW:
		var pivot := Node3D.new()
		pivot.rotation_degrees.y = yaw
		pivot.position = Vector3(0, -50, 0)
		add_child(pivot)
		prow.append(pivot)
		buttons.add(self, "sw.%d.%d" % [k, i], pivot, Transform3D(Basis(), Vector3(0, 0.12, 0.27)),
			{"visual": false, "sphere": true, "size": Vector3(0.36, 0.36, 0.36), "label": "SWITCH %d" % (i + 1)})
		if Net.dedicated:
			continue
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
	_piv.append(prow)
	if Net.dedicated:
		return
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
	# Glowing ring + spotlight that follow the active player, and the name sign over the panel.
	var ring := MeshInstance3D.new()
	var tm := TorusMesh.new()
	tm.inner_radius = 0.5
	tm.outer_radius = 0.66
	ring.mesh = tm
	var rm := StandardMaterial3D.new()
	rm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	rm.albedo_color = col
	ring.material_override = rm
	ring.visible = false
	add_child(ring)
	_rings.append(ring)
	var sp := SpotLight3D.new()
	sp.spot_range = 7.0
	sp.spot_angle = 22.0
	sp.light_energy = 5.0
	sp.light_color = col.lerp(Color.WHITE, 0.5)
	sp.rotation_degrees = Vector3(-90, 0, 0)
	sp.visible = false
	add_child(sp)
	_spots.append(sp)


# ------------------------------------------------------------------ rounds (server)

## Everyone starts (and waits) in the bleachers: two rows of eight (16 players) in front of the glass.
func round_spawn(_pid: int, i: int) -> Vector3:
	return bleacher_spot(i)


func spawn_point(_pid: int, idx: int) -> Vector3:
	return bleacher_spot(idx)


static func bleacher_spot(i: int) -> Vector3:
	var row := (i / 8) % 2
	return Vector3(-5.95 + (i % 8) * 1.7 + row * 0.4, 1.0, 3.6 + row * 1.7)


## Where the active player stands for panel k: the middle of its hazard stripe.
static func stand_spot(k: int) -> Vector3:
	return PANELS[k].o + p_n(k) * (FACE + 0.75) + Vector3.UP * 1.0


static func in_pit(pos: Vector3) -> bool:
	return pos.z < WALL_Z


func panels_needed(alive: int) -> int:
	if Net.lab in LAB_SOLO:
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
	if overtime:
		return OT_SW
	var sw := clampi(per + 2, 4, 5 if on >= 3 else MAX_SW)   # three panels at once: keep them short
	if phase == "play" and round_left < SURGE_AT:
		sw = maxi(sw - 2, 3)   # POWER SURGE: fresh panels come back with fewer switches
	return sw


func setup_round(n: int) -> void:
	if Net.lab == "fb_match" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(7)
	elif Net.lab == "fb_big" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(15)   # 16 players: the lobby cap
	elif Net.lab == "fb_overtime" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(2)
	elif Net.lab == "fb_double" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(1)
	elif Net.lab in LAB_SOLO and n == 1 and my_bots.is_empty():
		_spawn_my_bots(2)
	elif Net.lab == "fb_turns" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(4)
	elif Net.lab == "" and _arg("fb-bots") != "" and n == 1 and my_bots.is_empty():
		_spawn_my_bots(clampi(int(_arg("fb-bots")), 1, 15))   # screenshots: --fb-bots=N (the host plays as a bot too)
	_clock = 0.0
	out.clear()
	prev_b.clear()
	hold.clear()
	bot_target.clear()
	_first_zap_done = false
	round_safe.clear()
	for pid in everyone():
		var p = game.players_by_peer.get(pid)
		if p != null:
			p.eliminated = false
	queue = everyone()
	queue.shuffle()
	if Net.lab in LAB_SOLO or _arg("fb-me-first") != "":   # (--fb-me-first: screenshots of your turn)
		queue.erase(1)
		queue.push_front(1)
	if Net.lab in LAB_ENDLESS:
		round_time = 999.0
	elif Net.lab == "fb_overtime":
		round_time = 4.0   # the clock runs out with all three in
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
	P["msg"] = ""
	P.stage = St.WAIT
	P.st = SAFE_T
	_place_slots()


## Still un-zapped and playing this round (benched sudden-death onlookers and mid-round joiners aren't).
func alive_ids() -> Array:
	var ids: Array = []
	for pid in everyone():
		if not out.has(pid) and game.players_by_peer.has(pid):
			ids.append(pid)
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
	if overtime:
		return OT_TURN_T
	var t := BIG_TURN_T if alive_ids().size() >= BIG_AT else TURN_T
	return minf(t, SURGE_T) if round_left < SURGE_AT else t


## The clock ran out with 2+ still in: every panel comes back with OT_SW switches (a coin flip, then a sure
## zap) and turns get short, so it's over in a few turns. Panels mid-turn finish that turn first.
func overtime_begin(_tied: Array) -> bool:
	_ot_rounds += 1
	for k in panels.size():
		if panels[k].on and panels[k].stage == St.WAIT:
			_reset_panel(k)
	_send_state()
	return true


## The machine's 20 s cap (or nobody left of the tied): the steadiest hand this round, then turn order.
func overtime_pick(tied: Array) -> Array:
	var best := 0
	var bs := -1
	for pid in tied:
		if not game.players_by_peer.has(pid):
			continue
		var sc := int(round_safe.get(pid, 0))
		if sc > bs:
			bs = sc
			best = pid
	return [best] if best != 0 else []


func server_tick(dt: float) -> void:
	_bt += dt
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab in ["fb_match", "fb_big", "fb_turns", "fb_overtime"] or (Net.lab == "" and not my_bots.is_empty()):
		game.inputs[1] = bot_input(1, _bt)
	elif Net.lab in LAB_SOLO:
		_lab_inputs()
	super.server_tick(dt)   # (smoke-test bots write their inputs in here)
	_filter_inputs()
	_fence_tick(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_state()
	if Net.lab in ["fb_overtime", "fb_double"] and phase == "post" and not lab_m.has("_done"):
		_lab_round_report()


## Labs: who won, and whether overtime ended it (not the machine's 20 s pick).
var _ended_in_ot := false
var _ot_len := 0.0


func end_round(winners: Array) -> void:
	if phase == "play":
		_ended_in_ot = overtime
		_ot_len = overtime_t if overtime else 0.0
	super.end_round(winners)


func _lab_round_report() -> void:
	lab_m = {"_done": true, "winners": _last_winners.size(), "overtimes": _ot_rounds, "ended_in_overtime": _ended_in_ot,
		"overtime_s": snappedf(_ot_len, 0.1), "doubles": _doubles, "zaps": _zaps, "refused": _refused}
	if Net.lab == "fb_overtime":
		if _ot_rounds < 1 or not _ended_in_ot or _last_winners.size() != 1 or _ot_len >= OVERTIME_MAX - 0.5:
			lab_m["FAIL"] = "a timeout with three in didn't end in overtime with one winner (before the 20 s cap)"
	elif _last_winners.size() != 2 or _doubles != 1:
		lab_m["FAIL"] = "the last two zapped in one tick didn't share the round"
	lab_report()


## fb_double: the last two are each mid-click at their own panel on the bad switch; both zap in one tick.
func _double_lab() -> void:
	if _lab_phase != 0 or _clock < 0.3:
		return
	_lab_phase = 1
	var ids := alive_ids()
	for k in 2:
		var P: Dictionary = panels[k]
		if not P.on:
			P.on = true
			_reset_panel(k)
		P.pid = ids[k]
		P.by = ids[k]
		P.lever = P.bad
		P.flipped[P.bad] = true
		P.stage = St.RESOLVE
		P.st = 0.0


func round_tick(dt: float) -> void:
	_clock += dt
	_zapped_tick.clear()
	_wake_panels()
	for k in panels.size():
		_panel_tick(k, dt)
	_lab_tick(dt)
	if Net.lab == "fb_double":
		_double_lab()
	if Net.lab in LAB_ENDLESS:
		return
	var alive := alive_ids()
	var n := everyone().size()
	if (n >= 2 and alive.size() <= 1) or (n == 1 and alive.is_empty()):
		_round_lens.append(snappedf(_clock, 0.1))
		if alive.is_empty() and n >= 2:
			_doubles += 1
			end_round(_zapped_tick.duplicate())   # the last ones zapped in the same tick share it (review 3.18 S4)
		else:
			end_round(alive)
	_zapped_tick.clear()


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
				_send_state()
				return
			var pid := _next_player()
			if pid == 0:
				return
			P.pid = pid
			P.t = turn_len()
			P["tt"] = P.t
			P["msg"] = ""
			P.stage = St.TURN
			_turns += 1
			bot_think[pid] = 0.0 if Net.lab in LAB_SOLO else (randf_range(0.5, 2.3) if randf() > 0.08 else 9.0)
			if pid == 1 and _arg("fb-me-first") != "":
				bot_think[pid] = 99.0
			bot_target.erase(pid)
			_send_to_panel(k, pid)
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
					P["msg"] = "TOO SLOW! The panel picked one"
					_flip(k, left[randi() % left.size()], P.pid)
		St.RESOLVE:
			P.st -= dt
			if P.st > 0.0:
				return
			if P.lever == P.bad:
				_zap(k, P.by)
			else:
				bump(safe_flips, P.by)
				round_safe[P.by] = int(round_safe.get(P.by, 0)) + 1
				var left := _unflipped(k).size()
				P.stage = St.WAIT
				P.st = SAFE_T
				P.pid = 0
				_send_state()
		St.ZAP:
			P.st -= dt
			if P.st <= 0.0:
				_reset_panel(k)
				_send_state()


## More panels when more players are in than the round started with (people still loading in when
## the round was set up). Panels only shut off between turns, in _panel_tick.
func _wake_panels() -> void:
	var on := 0
	for P in panels:
		if P.on:
			on += 1
	var need := panels_needed(alive_ids().size())
	for k in panels.size():
		if on >= need:
			return
		if not panels[k].on:
			panels[k].on = true
			on += 1
			_reset_panel(k)
			panels[k].st = 0.4
			_send_state()


## The next player in the rotation who is still in and not busy at another panel. Anyone who joined
## after the round was set up (and isn't out) goes to the back of the line.
func _next_player() -> int:
	for pid in everyone():
		if not queue.has(pid) and not out.has(pid):
			queue.append(pid)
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


## Flip lever i on panel k (only ever the active player's): it clunks down, then RESOLVE_T of suspense.
func _flip(k: int, i: int, by: int) -> void:
	var P: Dictionary = panels[k]
	if P.stage != St.TURN or by != P.pid:
		return
	P.flipped[i] = true
	P.lever = i
	P.by = by
	P.stage = St.RESOLVE
	P.st = RESOLVE_T
	_send_state()


# ------------------------------------------------------------------ the switches (world buttons)

func _slot_pos(k: int, i: int, n: int, on: bool) -> Vector3:
	return lever_pos(k, i, n) - p_n(k) * KNOB_OUT if on and i < n else Vector3(k * 3.0, -50.0, i)


## Server: put every lever pivot (and so its button) where the panel's current row has it; unused slots
## go under the floor so nobody can aim at them.
func _place_slots() -> void:
	for k in mini(panels.size(), _piv.size()):
		var P: Dictionary = panels[k]
		for i in MAX_SW:
			(_piv[k][i] as Node3D).position = _slot_pos(k, i, int(P.n), bool(P.on))


static func _sw_of(bid: String) -> Vector2i:
	var parts := bid.split(".")
	if parts.size() != 3 or parts[0] != "sw":
		return Vector2i(-1, -1)
	return Vector2i(int(parts[1]), int(parts[2]))


## Server: may pid flip this switch now? Only on their own turn at that panel, and only one still up.
func button_enabled(pid: int, bid: String) -> bool:
	var s := _sw_of(bid)
	if s.x < 0 or s.x >= panels.size() or phase != "play" or out.has(pid):
		return false
	var P: Dictionary = panels[s.x]
	return bool(P.on) and P.stage == St.TURN and int(P.pid) == pid and s.y < int(P.n) and not P.flipped[s.y]


func on_button(pid: int, bid: String) -> void:
	var s := _sw_of(bid)
	if s.x >= 0 and button_enabled(pid, bid):
		_presses += 1
		_flip(s.x, s.y, pid)


## Server: a bot (or a lab) flips switch i on panel k the way a client does: aimed at it, then pressed.
func _press_switch(pid: int, k: int, i: int) -> String:
	var bid := "sw.%d.%d" % [k, i]
	buttons.aim_at(pid, "m|" + bid)
	var why: String = buttons.press(pid, "m", bid)
	buttons.aim_at(pid, "")
	if why != "":
		_refused[why] = int(_refused.get(why, 0)) + 1
	return why


## Client: lit = mine to press now (my turn at that panel, still up).
func button_lit(bid: String) -> bool:
	var s := _sw_of(bid)
	var mine := _my_panel()
	if s.x < 0 or s.x != mine:
		return false
	var st: Array = (_cs.get("p", []) as Array)[mine]
	return s.y < int(st[1]) and (int(st[2]) & (1 << s.y)) == 0


## Client: the panel's own light: the turn's seconds (red when short), then the click, the zap.
func led_text(lid: String):
	if not lid.begins_with("led."):
		return null
	var k := int(lid.substr(4))
	var ps: Array = _cs.get("p", [])
	if k >= ps.size() or not bool(_cs.get("play", false)):
		return ""
	var st: Array = ps[k]
	if int(st[0]) != 1:
		return ""
	match int(st[5]):
		St.TURN:
			var tl := maxf(float(st[4]) - (_now - _cs_at), 0.0)
			return [str(ceili(tl)), Color(0.4, 1.0, 0.45) if tl > 2.0 else Color(1.0, 0.3, 0.2)]
		St.RESOLVE:
			return ["...", Color(1.0, 0.85, 0.2)]
		St.ZAP:
			return ["ZAP", Color(1.0, 0.25, 0.15) if fmod(_now, 0.16) < 0.1 else Color(1.0, 0.95, 0.4)]
	return ""


## No pushing in this game: {grab} and {slap} (bits 2 and 4) never reach player.gd, so nobody can slap,
## shove, grab or carry anyone. Runs after every input writer (host, clients, lab and smoke bots).
func _filter_inputs() -> void:
	for pid in game.inputs:
		var inp: Dictionary = game.inputs[pid]
		var b: int = int(inp.get("b", 0))
		if b & 6:
			inp["b"] = b & ~6


## The active player goes to their panel's stripe when the turn starts...
func _send_to_panel(k: int, pid: int) -> void:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p):
		return
	respawn(p, stand_spot(k))
	p.facing = -p_n(k)


## ...and everyone else stays in the bleachers. Anyone in the pit who isn't mid-turn is sent back (a
## finished turn, a zap after its flight, a fall, a glitch through the glass); a mid-turn player who
## somehow ends up outside the pit is put back on their stripe. Nobody can stay stuck in the barrier.
func _fence_tick(dt: float) -> void:
	if panels.is_empty():
		return
	for p in players():
		var pid: int = p.peer_id
		if hold.has(pid):
			hold[pid] = float(hold[pid]) - dt
			if float(hold[pid]) > 0.0:
				continue
			hold.erase(pid)
			_last_turn[pid] = _clock   # (walking a zap victim out isn't a fence catch)
		if _lab_free.has(pid):
			continue
		var pos: Vector3 = p.global_position
		var k := _turn_panel(pid) if phase == "play" else -1
		if k >= 0:
			_last_turn[pid] = _clock
			if not in_pit(pos + Vector3(0, 0, 0.2)) or pos.y < -1.0:
				respawn(p, stand_spot(k))
		elif in_pit(pos - Vector3(0, 0, 0.05)) or pos.y < -1.0:
			if pos.y > -1.0 and _clock - float(_last_turn.get(pid, -99.0)) > 1.0:
				_fenced += 1   # a waiting player got into the pit (shouldn't happen: the glass holds)
			respawn(p, _bleacher_for(pid))


func _bleacher_for(pid: int) -> Vector3:
	var i := maxi(everyone().find(pid), 0)
	return bleacher_spot(i) + Vector3(randf_range(-0.3, 0.3), 0, randf_range(-0.2, 0.2))


## The panel where pid is mid-turn (choosing or waiting for the click), or -1.
func _turn_panel(pid: int) -> int:
	for k in panels.size():
		var P: Dictionary = panels[k]
		if P.on and P.pid == pid and P.stage in [St.TURN, St.RESOLVE]:
			return k
	return -1


func _zap(k: int, victim: int) -> void:
	var P: Dictionary = panels[k]
	P.stage = St.ZAP
	P.st = ZAP_T
	_zaps += 1
	_zap_n += 1
	var lp := lever_pos(k, P.lever if P.lever >= 0 else P.bad, P.n)
	game.fx("boom", lp, 0.35)
	var p = game.players_by_peer.get(victim)
	if p != null and is_instance_valid(p) and not out.has(victim):
		out[victim] = true
		_zapped_tick.append(victim)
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
		hold[victim] = ZAP_HOLD   # fly, then _fence_tick walks them back to the bleachers
		game.fx("steam", p.global_position + Vector3.UP * 0.6, 1.2)
		var left := alive_ids().size()
		P["msg"] = "%s is out%s" % [_nm(victim), ("  ·  %d left" % left) if left > 1 else ""]   # (on the panel's card: no big announce over the screen)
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


## Never called: _filter_inputs strips slap. Counted so fb_noslap can prove it.
func on_slap(_a, _b) -> void:
	_slaps += 1


func on_player_fell(p) -> void:
	var k := _turn_panel(p.peer_id) if phase == "play" else -1
	respawn(p, stand_spot(k) if k >= 0 else _bleacher_for(p.peer_id))


func on_player_spawned(p) -> void:
	if round_n > 0 and phase == "play":
		out[p.peer_id] = true
		p.eliminated = true   # joined mid-round: heckle until the next round


# ------------------------------------------------------------------ net: state + zap events

func _send_state() -> void:
	_send_t = 0.5
	_place_slots()
	var ps: Array = []
	for k in panels.size():
		var P: Dictionary = panels[k]
		var mask := 0
		for i in (P.flipped as Array).size():
			if P.flipped[i]:
				mask |= 1 << i
		ps.append([1 if P.on else 0, int(P.n), mask, int(P.pid), snappedf(float(P.t), 0.01), int(P.stage),
			int(P.bad) if P.stage == St.ZAP else -1, _nm(int(P.pid)) if int(P.pid) != 0 else "", snappedf(float(P.get("tt", TURN_T)), 0.01),
			str(P.get("msg", ""))])
	var xs: Array = []
	for pid in out:
		if game.players_by_peer.get(pid) != null:
			xs.append([pid, _nm(pid)])
	var d := {"p": ps, "play": phase == "play", "q": _upcoming(), "x": xs, "surge": phase == "play" and round_left < SURGE_AT}
	if not Net.dedicated:
		_c_state(d)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_state", d)


## Who goes next, in order: [[pid, name], ...] (still in, not mid-turn).
func _upcoming() -> Array:
	var l: Array = []
	for pid in queue:
		if out.has(pid) or game.players_by_peer.get(pid) == null or _turn_panel(pid) >= 0:
			continue
		l.append([pid, _nm(pid)])
	return l


@rpc("authority", "call_remote", "reliable")
func _c_state(d: Dictionary) -> void:
	_cs = d
	_cs_at = _now
	# Your turn just started: a big local announce (with its sound) on top of the banner and spotlight.
	var mine := _my_panel() >= 0
	if mine and not _was_mine:
		Audio.ui("announce_big", 0.9)
		_my_turn_t = 0.0
	_was_mine = mine


## Client: the panel where this computer's player has a live turn (TURN stage), or -1.
func _my_panel() -> int:
	if not bool(_cs.get("play", false)) or multiplayer.multiplayer_peer == null:
		return -1
	var me := Net.my_id()
	var ps: Array = _cs.get("p", [])
	for k in ps.size():
		var st: Array = ps[k]
		if int(st[0]) == 1 and int(st[3]) == me and int(st[5]) == St.TURN:
			return k
	return -1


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
		var st: Array = ps[k] if k < ps.size() else [0, 3, 0, 0, 0.0, St.OFF, -1, ""]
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
			piv.position = _slot_pos(k, i, n, on)
			if not piv.visible:
				continue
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
			mk.global_position = Interp.drawn_pos(who) + Vector3.UP * (1.55 + sin(_now * 4.0) * 0.08)
			mk.rotation.y = _now * 3.0
			mk.scale = Vector3.ONE * (1.6 if tl < 2.0 and stage == St.TURN and fmod(_now, 0.3) < 0.15 else 1.3)
		var ring: MeshInstance3D = _rings[k]
		var sp: SpotLight3D = _spots[k]
		ring.visible = mk.visible
		sp.visible = mk.visible
		if mk.visible:
			var feet: Vector3 = Interp.drawn_pos(who)
			feet.y = 0.05
			ring.global_position = feet
			ring.scale = Vector3.ONE * (1.0 + 0.08 * sin(_now * 6.0))
			sp.global_position = feet + Vector3.UP * 4.5
	_ui_tick()
	_bolts_tick(dt)
	_blackout_tick(dt)


# ------------------------------------------------------------------ the Fuse Box screen (client)
## The owner (2026-11-29): "This UI is overwhelming, it just needs a timer and Your Turn." So the screen has
## the round timer (the HUD's) and, only on your turn, one big YOUR TURN with the seconds left. Everything
## else is in the garage: the countdown on the panel's LED, its lamp, the ring + spotlight on the active
## player. The kit's corner lines are cut (see hud()).

var _ui: Control
var _ui_banner: Label


func _ui_build() -> void:
	var cl := CanvasLayer.new()
	add_child(cl)
	_ui = Control.new()
	_ui.set_anchors_preset(Control.PRESET_FULL_RECT)
	_ui.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cl.add_child(_ui)
	_ui_banner = Label.new()
	_ui_banner.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_ui_banner.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_ui_banner.add_theme_constant_override("outline_size", 10)
	_ui_banner.add_theme_color_override("font_outline_color", Color.BLACK)
	_ui.add_child(_ui_banner)
	_ui_banner.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	_ui_banner.offset_top = 94


func _ui_tick() -> void:
	_my_turn_t += get_process_delta_time()
	if _ui == null:
		_ui_build()
	var vis: bool = bool(_cs.get("play", false)) and game != null and game.hud != null and game.hud.visible and not game.hud.blocking()   # (hidden with the HUD: --no-hud vote pictures)
	var mine := _my_panel()
	_ui.visible = vis and mine >= 0
	if not _ui.visible:
		return
	var ps: Array = _cs.get("p", [])
	var tl := maxf(float(ps[mine][4]) - (_now - _cs_at), 0.0)
	_ui_banner.text = "YOUR TURN  %d" % ceili(tl)
	_ui_banner.add_theme_font_size_override("font_size", 46 + int(18.0 * maxf(0.6 - _my_turn_t, 0.0) / 0.6))   # pops in
	_ui_banner.modulate = Color(1.0, 0.9, 0.2) if tl > 2.0 or fmod(_now, 0.3) < 0.18 else Color(1.0, 0.35, 0.2)


## The kit's corner lines are cut: the timer (and the YOUR TURN above) is all the screen shows.
func hud() -> Dictionary:
	var h := super.hud()
	h["lines"] = []
	return h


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
			to = Interp.drawn_pos(e) + Vector3.UP * 0.3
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

## No bottom-line prompt (the switches are world buttons: their hover chip is the prompt). "=" with nothing
## after it clears the default one, so nobody is offered a grab that wouldn't work.
func prompt_for(_player) -> String:
	return "=" if bool(_cs.get("play", false)) else ""


func extra_results() -> Array:
	var lines: Array = []
	award(lines, safe_flips, "Steady hands: %s (%d safe flips)")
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
			if Net.lab == "fb_turns" and left.size() > 1:
				left.erase(int(P.bad))   # keep everyone in so the lab sees lots of turns
			tgt = left[randi() % left.size()] if not left.is_empty() else 0
			bot_target[pid] = tgt
		# Every switch is in reach from where the turn puts you: look at the one you mean, think, click it.
		var to := lever_pos(k, tgt, P.n) - (pos + Vector3.UP * 0.65)
		var waited := float(P.get("tt", TURN_T)) - float(P.t)
		if waited >= float(bot_think.get(pid, 0.0)) and tick % 2 == 0:
			_press_switch(pid, k, tgt)
		return {"m": Vector2.ZERO, "a": to.normalized(), "b": 0}
	# Not my turn: mill about the bleachers (and now and then lean on the glass for a better look).
	var home := Vector3(sin(t * 0.3 + pid * 1.7) * 4.5, 0, 4.4 + cos(t * 0.25 + pid) * 1.5)
	var to2 := home - pos
	to2.y = 0.0
	var mv2 := to2.normalized() * clampf(to2.length() * 0.6, 0.0, 0.8)
	return {"m": Vector2(mv2.x, mv2.z), "a": mv2, "b": 0}


func _arg(name: String) -> String:
	for a in OS.get_cmdline_user_args():
		if a == "--" + name:
			return "1"
		if a.begins_with("--" + name + "="):
			return a.substr(name.length() + 3)
	return ""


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

## Lab bots stand still in the bleachers unless the lab drives them.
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
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	match Net.lab:
		"fb_zap", "fb_safe":
			if _lab_phase == 0 and P.stage == St.TURN and P.pid == 1:
				bot_target[1] = int(P.bad) if Net.lab == "fb_zap" else (int(P.bad) + 1) % int(P.n)
				game.inputs[1] = bot_input(1, _bt)
		"fb_noslap":
			# Bot 940 is dropped right behind the active host and spams slap, grab and use at them.
			var bot = game.players_by_peer.get(940)
			if _lab_phase == 1 and bot != null:
				var to: Vector3 = host.global_position - bot.global_position
				to.y = 0.0
				var mv := to.normalized() * 0.6 if to.length() > 0.8 else Vector3.ZERO
				var b := (4 if tick % 2 == 0 else 0) | (2 if tick % 40 < 20 else 0) | (8 if tick % 30 == 0 else 0)
				game.inputs[940] = {"m": Vector2(mv.x, mv.z), "a": to.normalized() if to.length() > 0.01 else -p_n(0), "b": b}
		"fb_wall":
			# Both waiting bots charge the glass toward a panel: sprinting, jumping, and getting big shoves.
			if _lab_phase == 1:
				for j in 2:
					var bot = game.players_by_peer.get(940 + j)
					if bot == null:
						continue
					var to: Vector3 = stand_spot(j) - bot.global_position
					to.y = 0.0
					var d := to.normalized()
					game.inputs[940 + j] = {"m": Vector2(d.x, d.z), "a": d, "b": 16 | (1 if (tick + j * 20) % 40 == 0 else 0)}
					if (tick + j * 24) % 48 == 0:
						bot.apply_central_impulse((d * 7.0 + Vector3.UP * 1.5) * bot.mass)
						_lab_v["shoves"] = int(_lab_v.get("shoves", 0)) + 1


func _lab_tick(dt: float) -> void:
	if not Net.lab in LAB_ENDLESS:
		return
	_fl_t += dt
	var P: Dictionary = panels[0]
	var host = game.players_by_peer.get(1)
	match Net.lab:
		"fb_zap":
			if _lab_phase == 0 and out.has(1):
				_lab_phase = 1
				lab_m = {"zapped_at": _fl_t, "knocked": host.knocked > 0.0, "eliminated": host.eliminated, "zaps": _zaps}
				_fl_t = 0.0
			elif _lab_phase == 1 and P.stage == St.TURN:
				lab_m["reset_switches"] = int(P.n)
				lab_m["all_up"] = _unflipped(0).size() == int(P.n)
				lab_m["next_turn"] = _nm(int(P.pid))
				lab_m["zapped_back_behind_glass"] = not in_pit(host.global_position)
				if not (lab_m.knocked and lab_m.eliminated and lab_m.all_up and int(P.pid) != 1 and lab_m.zapped_back_behind_glass):
					lab_m["FAIL"] = "the bad switch didn't zap, reset, send the victim back and pass the turn"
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
				var nxt = game.players_by_peer.get(int(P.pid))
				lab_m["host_behind_glass"] = not in_pit(host.global_position)
				lab_m["next_at_panel"] = nxt != null and _flat(nxt.global_position, stand_spot(0)) < 1.3
				if out.has(1) or int(P.pid) == 1 or int(lab_m.safe_flips) != 1 or not lab_m.host_behind_glass or not lab_m.next_at_panel:
					lab_m["FAIL"] = "a safe switch didn't pass the turn (and swap who's at the panel)"
				lab_report()
			elif _fl_t > 15.0:
				lab_m["FAIL"] = "timeout (phase %d)" % _lab_phase
				lab_report()
		"fb_noslap":
			var bot = game.players_by_peer.get(940)
			if _lab_phase == 0 and P.stage == St.TURN and P.pid == 1 and _flat(host.global_position, stand_spot(0)) < 0.3:
				_lab_phase = 1
				P.t = 30.0   # no auto-pick during the test
				_fl_t = 0.0
				_lab_v = {"start": host.global_position, "moved": 0.0, "knocked": false, "slap_anim": false, "grabbed": false}
				_lab_free[940] = true
				respawn(bot, host.global_position + p_n(0) * 0.85)
			elif _lab_phase == 1:
				_lab_v.moved = maxf(float(_lab_v.moved), _flat(host.global_position, _lab_v.start))
				_lab_v.knocked = bool(_lab_v.knocked) or host.knocked > 0.0
				_lab_v.slap_anim = bool(_lab_v.slap_anim) or bot.slap_anim > 0.0
				_lab_v.grabbed = bool(_lab_v.grabbed) or bot.grab_target != null
				if _fl_t > 3.0:
					_lab_phase = 2
					_fl_t = 0.0
					_lab_free.erase(940)
			elif _lab_phase == 2 and _fl_t > 0.3:
				var flipped := int(P.n) - _unflipped(0).size()
				lab_m = {"flipped": flipped, "host_moved": float(_lab_v.moved), "host_knocked": _lab_v.knocked, "slapped": _lab_v.slap_anim,
					"on_slap": _slaps, "grabbed": _lab_v.grabbed, "still_host_turn": P.stage == St.TURN and int(P.pid) == 1,
					"slapper_back_behind_glass": not in_pit(bot.global_position)}
				if flipped != 0 or float(_lab_v.moved) > 0.5 or _lab_v.knocked or _lab_v.slap_anim or _slaps != 0 or _lab_v.grabbed \
						or not lab_m.still_host_turn or not lab_m.slapper_back_behind_glass:
					lab_m["FAIL"] = "slapping/grabbing the active player did something"
				lab_report()
			elif _fl_t > 15.0:
				lab_m["FAIL"] = "timeout (phase %d)" % _lab_phase
				lab_report()
		"fb_wall":
			if _lab_phase == 0 and P.stage == St.TURN and P.pid == 1:
				_lab_phase = 1
				P.t = 30.0
				_fl_t = 0.0
				_lab_v = {"min_z": [99.0, 99.0], "shoves": 0, "fenced0": _fenced}
			elif _lab_phase == 1:
				for j in 2:
					var bot = game.players_by_peer.get(940 + j)
					_lab_v.min_z[j] = minf(float(_lab_v.min_z[j]), bot.global_position.z)
				if _fl_t > 5.0:
					var mz: Array = _lab_v.min_z
					lab_m = {"min_z": [snappedf(mz[0], 0.01), snappedf(mz[1], 0.01)], "glass_z": WALL_Z, "shoves": _lab_v.shoves,
						"fenced": _fenced - int(_lab_v.fenced0), "host_in_pit": in_pit(host.global_position), "flipped": int(P.n) - _unflipped(0).size()}
					var reached := float(mz[0]) < WALL_Z + 0.9 and float(mz[1]) < WALL_Z + 0.9   # they really leaned on it
					if float(mz[0]) <= WALL_Z or float(mz[1]) <= WALL_Z or lab_m.fenced != 0 or not reached or not lab_m.host_in_pit or lab_m.flipped != 0:
						lab_m["FAIL"] = "a waiting player got through the glass (or never reached it)"
					lab_report()
			elif _fl_t > 15.0:
				lab_m["FAIL"] = "timeout (phase %d)" % _lab_phase
				lab_report()
		"fb_turns":
			_turns_lab()
		"fb_buttons":
			_buttons_lab(host, P)


## fb_buttons: the switches are world buttons. Only the active player at that panel, only switches still up,
## only the panel's current row (hidden slots and a dark panel are out of reach under the floor); the orbit
## camera's crosshair picks the knob; a press flips exactly that switch.
func _buttons_lab(host, P: Dictionary) -> void:
	if _lab_phase != 0 or P.stage != St.TURN or int(P.pid) != 1 or _flat(host.global_position, stand_spot(0)) > 0.3:
		if _fl_t > 15.0:
			lab_m["FAIL"] = "timeout"
			lab_report()
		return
	_lab_phase = 1
	P.t = 30.0
	var n := int(P.n)
	var r := {}
	var bot = game.players_by_peer.get(940)
	_lab_free[940] = true
	respawn(bot, stand_spot(0) + p_r(0) * 1.0)
	bot.global_position = stand_spot(0) + p_r(0) * 1.0
	r["not_your_turn"] = buttons.press(940, "m", "sw.0.0")
	r["hidden_slot"] = buttons.press(1, "m", "sw.0.%d" % (MAX_SW - 1)) if n < MAX_SW else "range"
	r["dark_panel"] = buttons.press(1, "m", "sw.1.0")
	var safe := (int(P.bad) + 1) % n
	var other := (int(P.bad) + 2) % n
	P.flipped[other] = true
	r["already_down"] = buttons.press(1, "m", "sw.0.%d" % other)
	P.flipped[other] = false
	# The crosshair from where the orbit camera sits (behind and above you), through the knob.
	var space := get_world_3d().direct_space_state
	var body: Vector3 = host.global_position
	var cam: Vector3 = body + p_n(0) * 4.5 + Vector3.UP * 3.2
	var key := "m|sw.0.%d" % safe
	r["pick"] = str(WorldButtons.pick(space, cam, buttons.pos_of(key) - cam, body, [host.get_rid()]).get("key", "")) == key
	var edge := "m|sw.0.%d" % (n - 1)
	r["pick_edge"] = str(WorldButtons.pick(space, cam, buttons.pos_of(edge) - cam, body, [host.get_rid()]).get("key", "")) == edge
	r["edge_reach"] = buttons.pos_of("m|sw.0.0").distance_to(body) <= WorldButtons.REACH
	r["press"] = buttons.press(1, "m", "sw.0.%d" % safe)
	r["flipped_that_one"] = P.flipped[safe] and P.stage == St.RESOLVE and _unflipped(0).size() == n - 1
	r["press_again"] = buttons.press(1, "m", "sw.0.%d" % ((safe + 1) % n))
	r["n"] = n
	lab_m = r
	if r.not_your_turn != "disabled" or r.hidden_slot != "range" or r.dark_panel != "range" or r.already_down != "disabled" \
			or not r.pick or not r.pick_edge or r.press != "" or not r.flipped_that_one or r.press_again != "disabled":
		lab_m["FAIL"] = "a switch button let the wrong press through (or refused the right one)"
	lab_report()


## fb_turns: every turn, the active player is at their panel's stripe right away, and back behind the
## glass soon after the turn ends (zap victims after their flight). Needs 10 finished turns, two panels at once.
func _turns_lab() -> void:
	if _lab_v.is_empty():
		_lab_v = {"max_reach": 0.0, "max_back": 0.0, "max_on": 0, "done": 0, "repicked": 0, "zap_backs": 0}
	var on := 0
	for k in panels.size():
		var P: Dictionary = panels[k]
		var cur: int = int(P.pid) if P.on and P.stage in [St.TURN, St.RESOLVE] else 0
		var prev = _lt_act.get(k)
		if prev != null and int(prev.pid) != cur:
			if float(prev.reach) < 0.0:
				lab_m = {"FAIL": "%s never reached the %s panel" % [_nm(int(prev.pid)), PANELS[k].name]}
				lab_report()
				return
			_lt_back.append([int(prev.pid), _fl_t, P.stage == St.ZAP])
			_lt_act.erase(k)
		if cur == 0:
			continue
		on += 1
		if not _lt_act.has(k):
			_lt_act[k] = {"pid": cur, "t0": _fl_t, "reach": -1.0}
		var a: Dictionary = _lt_act[k]
		var p = game.players_by_peer.get(cur)
		if float(a.reach) < 0.0 and p != null and _flat(p.global_position, stand_spot(k)) < 1.3 and in_pit(p.global_position):
			a.reach = _fl_t - float(a.t0)
			_lab_v.max_reach = maxf(float(_lab_v.max_reach), float(a.reach))
	_lab_v.max_on = maxi(int(_lab_v.max_on), on)
	for j in range(_lt_back.size() - 1, -1, -1):
		var e: Array = _lt_back[j]
		var p = game.players_by_peer.get(int(e[0]))
		if p == null:
			_lt_back.remove_at(j)
		elif _turn_panel(int(e[0])) >= 0:
			_lab_v.repicked = int(_lab_v.repicked) + 1
			_lt_back.remove_at(j)
		elif not in_pit(p.global_position - Vector3(0, 0, 0.1)):
			_lab_v.max_back = maxf(float(_lab_v.max_back), _fl_t - float(e[1]))
			_lab_v.done = int(_lab_v.done) + 1
			if e[2]:
				_lab_v.zap_backs = int(_lab_v.zap_backs) + 1
			_lt_back.remove_at(j)
		elif _fl_t - float(e[1]) > 2.5:
			lab_m = {"FAIL": "%s was still in the pit %.1f s after their turn" % [_nm(int(e[0])), _fl_t - float(e[1])]}
			lab_report()
			return
	if int(_lab_v.done) >= 10:
		lab_m = _lab_v.duplicate()
		lab_m["turns"] = _turns
		lab_m["fenced"] = _fenced
		lab_m["auto_picks"] = _sum(too_slow)
		if float(_lab_v.max_reach) > 0.1 or float(_lab_v.max_back) > ZAP_HOLD + 0.3 or int(_lab_v.max_on) < 2 or _fenced != 0:
			lab_m["FAIL"] = "turn hand-over too slow, or never two panels at once"
		lab_report()
	elif _fl_t > 90.0:
		lab_m = {"FAIL": "timeout (%d turns done)" % int(_lab_v.done)}
		lab_report()


func is_over() -> bool:
	var over := super.is_over()
	if over and Net.lab in ["fb_match", "fb_big"] and not lab_m.has("_done"):
		lab_m = {"_done": true, "rounds": round_n, "winners": match_winners().size(), "round_lens": _round_lens, "turns": _turns,
			"zaps": _zaps, "too_slow": _sum(too_slow), "fenced": _fenced, "slaps": _slaps, "players": players().size(),
			"presses": _presses, "refused": _refused, "overtimes": _ot_rounds}
		if match_winners().size() != 1:
			lab_m["FAIL"] = "the match should end with one winner"
		if _fenced != 0 or _slaps != 0:
			lab_m["FAIL"] = "someone got into the pit out of turn, or a slap landed"
		if _presses < 5 or not _refused.is_empty():
			lab_m["FAIL"] = "the bots' switch presses didn't go through the buttons"
		for l in _round_lens:
			if float(l) < 2.0 or float(l) > round_time + OVERTIME_MAX:
				lab_m["FAIL"] = "round length %.1f s out of range" % l
		lab_report()
	return over


func _sum(d: Dictionary) -> int:
	var s := 0
	for k in d:
		s += int(d[k])
	return s


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Behind the glass on your bleacher spot. Not mid-turn (your panel is waiting) or in a zap flight.
func unstuck_point(p) -> Vector3:
	return safe_spot(p, [_bleacher_for(p.peer_id), bleacher_spot(0)])


func unstuck_allowed(p) -> String:
	if phase == "play" and _turn_panel(p.peer_id) >= 0:
		return "It's your turn: pick a switch first!"
	if hold.has(p.peer_id):
		return "Zap! Wait until you land."
	return ""
