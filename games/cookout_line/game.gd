extends "res://scripts/modes/round_mode.gd"
## COOKOUT LINE: a SmuckoDome mini-game (Teams, best of 3). Design: jobs/cookout_line.md.
##
## RED and BLUE each run a burger station. Belts bring buns, toppings and raw patties; the patties cook
## on ONE shared grill in the middle. {use} snaps a held ingredient onto a tray (taped, wobbly), and a
## tray that goes through your team's window is judged against that team's own order board (both start with
## the same orders; a served slot refills on the serving team's board only).
##
## Tuning knobs: the constants block below (COOK_T/BURN_T, BELT_*, JOLT_TOPPLE/TRAY_JOLT, LEAN_*,
## SNAP_*, SWIPE_R, LOOSE_LIFE, MAX_ING, LAST_CALL, STEADY_*, THROW_K). Labs: cookout_judge,
## cookout_grill, cookout_topple, cookout_window, cookout_bots, cookout_crowd, cookout_rules (see META.labs).
## COOKOUT_LOG=1 in the environment prints lab traces (topples, serves, bot resets).
##
## Mode-side helpers the engine doesn't give (see the build notes for the grab overhaul):
## - "Steady hands": a held tray is lifted and levelled with its tower's weight, and given the inertia the
##   carry code assumes; a thrown tray takes its whole tower along (THROW_K).
## - Slaps knock towers over directly (read from the slap button), so carried towers ignore tape jitter.
## - A patty let go at the grill's edge slides onto the grate; empty or grounded trays go home after 6 s;
##   a full belt drops its oldest item.
## Not done (engine asks in the design, all optional): patties brown by swapping the prop (no state
## tint), stock sounds only (jingle/click/steam), every layer plays the tape sound.
## Deviation: cookout_crowd runs 60 s (not 40) before it asks for a burger: 6v6 bots are slow.

const META := {
	"id": "cookout_line",
	"name": "COOKOUT LINE",
	"type": "Teams",
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Build the burgers on your team's order board and serve them through your window.",
		"how": [
			"{grab} buns and toppings off your belt. Cook raw patties on the grill: brown, not black.",
			"Hold a piece over your tray, {use} stacks it: bottom bun first, top bun last (swapped buns don't count).",
			"Carry or throw ({slap}) the tray into your window: exact order 2 points, right stuff in the wrong order 1.",
			"Most points when the clock runs out takes the round. Best of 3.",
		],
		"tip": "Any burger in your window is your burger. Slap their tower, take their patties, throw the burnt ones at their heads.",
		"score": "Most points at the buzzer takes the round: exact 2, wrong order 1, raw or burnt 0. {rounds}.",
		"controls": [["{move}", "Move"], ["{grab}", "Take a bun, topping or patty"], ["{use}", "Stack it on your tray"], ["{slap}", "Throw (the tray into your window)"], ["{jump}", "Jump"]],
		"team": "Teams",
	},
	"settings": [
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,21,20,0,0,0.5",
	"labs": ["cookout_judge", "cookout_grill", "cookout_topple", "cookout_window", "cookout_bots", "cookout_crowd", "cookout_hands", "cookout_rules", "cookout_line_settings"],
}

const Audio = preload("res://scripts/audio.gd")

# ------------------------------------------------------------------ tuning
const COOK_T := 5.0          # s on the grill: raw -> cooked
const BURN_T := 7.0          # more s: cooked -> burnt
const BELT_V := 1.3          # belt speed (m/s)
const JOLT_TOPPLE := 4.0     # dv (m/s) of a stacked layer that topples from it
const TRAY_JOLT := 4.5       # dv of the tray that topples everything
const LEAN_MAX := 0.22       # m off the tray's axis (+0.02 per layer)...
const LEAN_TIME := 0.3       # ...for this long topples from that layer
const TIP_MAX_DEG := 55.0    # a tray tipped this far for LEAN_TIME dumps its tower
const SNAP_R := 0.75         # held piece within this of the tower top (horizontally)...
const SNAP_LO := -0.4        # ...and this far below...
const SNAP_HI := 1.0         # ...to this far above it
const MAX_LAYERS := 8
const SWIPE_R := 1.2
const SWIPE_CD := 0.5
const LOOSE_LIFE := 25.0
const BELT_STALE := 12.0     # a full belt drops its oldest item after it sat this long
const MAX_ING := 90
const PTS_PERFECT := 2
const PTS_SLOPPY := 1
const LAST_CALL := 15.0
const BURNT_LIFE := 4.0      # a burnt patty left on the grill this long turns to ash (review 3.27 S1)
const REFILL_T := 1.5
const TRAY_RESPAWN := 1.0
const TRAY_HOME_T := 6.0     # an empty tray (or one on the grass) left away from its table goes home after this
const FLEX_DEG := 4.0
const TRAY_MASS := 2.0
const STEADY_P := 60.0       # carry assist: pull a held tray to the hands (1/s^2)...
const STEADY_V := 10.0       # ...with this damping (1/s)
const GRAB_GRACE := 0.4      # s after a pickup when jolts don't count
const SNAP_GRACE := 0.3      # ...and after a layer snaps on (the tape settles)
const RELEASE_GRACE := 0.25  # ...and after letting go (a throw yanks the tower)
const THROW_K := 0.8         # a thrown tower flies at this share of a lone tray's throw
const TRAY_JOLT_HELD := 9.0  # tray dv that spills a tower someone is carrying (walking into a wall)
const STEADY_K := 140.0      # levelling spring on a held tray (1/s^2)...
const STEADY_D := 16.0       # ...and its damping (1/s)

# ------------------------------------------------------------------ level (RED = -x, BLUE = +x)
const BELT_X := 11.0
const TABLE_X := 9.5
const TABLE_Z := 0.5
const WIN_X := 14.9
const WIN_Z := 5.0
const GRATE_LO := Vector3(-1.6, 0.95, -0.8)
const GRATE_HI := Vector3(1.6, 1.30, 0.8)
const BUN := Color(0.86, 0.62, 0.32)
const BRICK := Color(0.62, 0.27, 0.2)
const BOARD_DX := 2.2        # each team's order board is centred this far to its side of x = 0

# Ingredients: physics shape height (h), mass, colours.
const ING := {
	"bun_b": {"name": "Bottom bun", "h": 0.10, "mass": 0.4},
	"bun_t": {"name": "Top bun", "h": 0.10, "mass": 0.4},
	"patty": {"name": "Patty", "h": 0.09, "mass": 0.6},
	"cheese": {"name": "Cheese", "h": 0.05, "mass": 0.2},
	"lettuce": {"name": "Lettuce", "h": 0.05, "mass": 0.15},
	"tomato": {"name": "Tomato", "h": 0.05, "mass": 0.2},
	"pickle": {"name": "Pickles", "h": 0.05, "mass": 0.15},
}
const PATTY_COL := [Color(0.95, 0.55, 0.6), Color(0.45, 0.26, 0.12), Color(0.1, 0.08, 0.07)]
const PATTY_NAME := ["Raw patty", "Patty", "BURNT patty"]
const SHORT := {"bun_b": "bun", "bun_t": "bun", "patty": "patty", "cheese": "cheese", "lettuce": "lettuce", "tomato": "tomato", "pickle": "pickles"}

const TIERS := [
	[["PLAIN", ["patty"]], ["CHEESY", ["patty", "cheese"]], ["GREEN ONE", ["lettuce", "patty"]], ["RED ONE", ["patty", "tomato"]]],
	[["CLASSIC", ["lettuce", "tomato", "patty"]], ["BACKYARD", ["patty", "cheese", "pickle"]], ["SALAD DAYS", ["patty", "lettuce", "tomato"]], ["PICKLE PARTY", ["pickle", "patty", "pickle"]]],
	[["DOUBLE TROUBLE", ["patty", "cheese", "patty"]], ["THE HOA", ["patty", "cheese", "lettuce", "tomato"]], ["BLOCK PARTY", ["lettuce", "patty", "cheese", "pickle"]]],
]

# ------------------------------------------------------------------ server state
var clock := 0.0
var stacks := {}            # tray eid -> [layer eids], bottom first
var trays := [[], []]       # team -> slot -> tray eid (-1 while respawning)
var _tray_queue: Array = [] # [time, team, slot]
var cook := {}              # patty eid -> seconds of heat
var _steam_t := {}
var ings := {}              # ingredient eid -> last time it was busy (held, belt, grill, tower)
var boards := [[], []]      # team -> its own order board (review 3.27 S2: serving never takes the other team's order)
var board: Array = []       # the board being worked on (= boards[t], set by _use_board): slot -> {"name", "mid", "born"} or {"wait": time}
var decks := [[], []]
var belt_t := [0.0, 0.0]
var belt_dt := [1.7, 1.7]
var belt_cap := [9, 9]
var team_pts := [0, 0]
var burgers := [0, 0]
var perfect_n := [0, 0]
var t_reached := [0.0, 0.0]
var last_call := false
var _flare_t := 0.0
var _lean := {}             # layer/tray eid -> seconds leaning
var _bprev := {}            # pid -> buttons last tick (empty-handed swipe)
var _swipe_cd := {}
var _board_props := [-1, -1]
var topples := [0, 0]
var rejects := [0, 0]
# awards (peer -> count)
var served := {}
var cooked := {}
var thefts := {}
var wrecks := {}
var alleyoops := {}
var drops := {}
var burnt := {}
var poisoned := {}


func _init() -> void:
	super._init()
	round_time = 70.0
	cam_dist = 12.0
	cam_pitch = -38.0
	spawn_center = Vector3(0, 1, 6)
	allow_tape = true          # so {use} while holding reaches on_use_held (it always returns true)
	tape_flex_deg = FLEX_DEG
	tape_snap_load = 0.0


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


# ------------------------------------------------------------------ level (every peer, deterministic)

func build_static() -> void:
	wall_in(Vector3(-18, -3, -12), Vector3(18, 0, 12))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(36, 1, 24), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(17, 11), 11)
	Build.box(self, Vector3(6, 0.04, 4), Vector3(0, 0.02, 0), Color(0.62, 0.62, 0.6))
	# Fences: back and front, and the side fences with a window gap at z 4.1..5.9.
	Build.fence_wall(self, Vector3(30, 1.2, 0.2), Vector3(0, 0.6, -10))
	Build.fence_wall(self, Vector3(30, 1.2, 0.2), Vector3(0, 0.6, 10))
	for t in 2:
		var s := side(t)
		var tc: Color = TEAM_COLORS[t]
		Build.fence_wall(self, Vector3(0.2, 1.2, 14.1), Vector3(s * 15, 0.6, -2.95))
		Build.fence_wall(self, Vector3(0.2, 1.2, 4.1), Vector3(s * 15, 0.6, 7.95))
		_station(t, s, tc)
	_grill()
	# Order boards behind the grill: RED's half on the RED side, BLUE's on the BLUE side (the live orders
	# hang on each as a label), each framed in its team colour.
	for x in [-BOARD_DX * 2.0, 0.0, BOARD_DX * 2.0]:
		Build.box(self, Vector3(0.15, 3.4, 0.15), Vector3(x, 1.7, -5.1), DARK_WOOD)
	for t in 2:
		var bx := side(t) * BOARD_DX
		Build.box(self, Vector3(BOARD_DX * 2.0 - 0.2, 1.9, 0.12), Vector3(bx, 2.75, -5.1), Color(0.15, 0.2, 0.17))
		Build.box(self, Vector3(BOARD_DX * 2.0, 0.14, 0.2), Vector3(bx, 3.75, -5.1), TEAM_COLORS[t])
		Build.box(self, Vector3(BOARD_DX * 2.0, 0.08, 0.16), Vector3(bx, 1.8, -5.1), TEAM_COLORS[t])
	# Dressing: picnic tables, string lights, lanterns.
	for x in [-4.5, 4.5]:
		Build.model(self, "furniture/table", Vector3(x, 0, 8.4), Vector3(2.2, 0, 0))
		Build.collider(self, Vector3(2.0, 0.8, 1.0), Vector3(x, 0.4, 8.4))
	for x in [-9.0, -3.0, 3.0, 9.0]:
		Build.model(self, "holiday/lights-colored", Vector3(x, 3.2, -9.7), Vector3(5.5, 0, 0), 0.0)
	for x in [-6.5, 6.5]:
		Build.box(self, Vector3(0.1, 2.6, 0.1), Vector3(x, 1.3, -9.6), DARK_WOOD)
		Build.model(self, "holiday/lantern", Vector3(x, 2.6, -9.45), Vector3(0, 0.5, 0))


func _station(t: int, s: float, tc: Color) -> void:
	var name: String = TEAM_NAMES[t]
	# Team mat under the station, so you always know which side is yours.
	Build.box(self, Vector3(7.5, 0.03, 13.0), Vector3(s * 10.6, 0.015, -1.5), tc.lerp(GRASS, 0.72))
	# Window: counter in the fence gap, lintel, awning, label, a catcher behind it.
	Build.box(self, Vector3(1.0, 1.0, 1.8), Vector3(s * WIN_X, 0.5, WIN_Z), WOOD)
	Build.box(self, Vector3(0.3, 0.4, 2.2), Vector3(s * 15, 2.2, WIN_Z), WALL)
	Build.box(self, Vector3(1.0, 0.08, 2.4), Vector3(s * 14.6, 2.5, WIN_Z), tc, Vector3(0, 0, -s * 12), false)
	for z in [4.0, 6.0]:
		Build.box(self, Vector3(0.12, 2.4, 0.12), Vector3(s * 14.95, 1.2, z), WALL, Vector3.ZERO, false)
	# (No SERVE HERE words: the team awning, the burger on the counter and the hungry crowd say it.)
	Build.collider(self, Vector3(0.2, 2.4, 1.8), Vector3(s * 15.6, 1.2, WIN_Z))
	Build.model(self, "food/burger", Vector3(s * 15.2, 1.0, WIN_Z + 0.7), Vector3(0, 0.25, 0))
	var folks := ["characters/character-male-b", "characters/character-female-c", "characters/character-male-e"] if t == 0 else ["characters/character-female-a", "characters/character-male-d", "characters/character-female-f"]
	for i in folks.size():
		Build.model(self, folks[i], Vector3(s * (16.3 + (i % 2) * 0.5), 0, WIN_Z - 0.6 + i * 0.6), Vector3(0, 1.7, 0), -s * 90.0)
	# Conveyor from the kitchen hut to the end stop by the prep table.
	var belt: StaticBody3D = Build.box(self, Vector3(1.0, 0.9, 6.0), Vector3(s * BELT_X, 0.45, -6.0), Color(0.25, 0.25, 0.27))
	belt.constant_linear_velocity = Vector3(0, 0, BELT_V)   # a real conveyor: friction carries things along
	for k in 6:
		Build.box(self, Vector3(0.92, 0.01, 0.12), Vector3(s * BELT_X, 0.905, -8.5 + k), Color(0.45, 0.45, 0.48), Vector3.ZERO, false)
	for dx in [-0.54, 0.54]:
		Build.box(self, Vector3(0.08, 0.08, 6.0), Vector3(s * BELT_X + dx, 0.94, -6.0), Color(0.7, 0.7, 0.72))
	# Low lips only: anything taller traps the end pile and rips things out of your hands.
	Build.box(self, Vector3(1.0, 0.12, 0.1), Vector3(s * BELT_X, 0.96, -2.95), tc)
	Build.box(self, Vector3(2.0, 2.2, 1.2), Vector3(s * BELT_X, 1.1, -9.6), WALL)
	Build.box(self, Vector3(1.0, 0.7, 0.05), Vector3(s * BELT_X, 1.25, -8.98), Color(0.1, 0.1, 0.1), Vector3.ZERO, false)
	Build.box(self, Vector3(2.2, 0.15, 1.4), Vector3(s * BELT_X, 2.25, -9.6), tc)
	Build.hint(self, "%s KITCHEN" % name, Vector3(s * BELT_X, 2.8, -9.3), 32, tc.lightened(0.35), 14.0)
	# Prep table where the trays sit.
	Build.box(self, Vector3(2.8, 0.9, 1.2), Vector3(s * TABLE_X, 0.45, TABLE_Z), WOOD)
	Build.box(self, Vector3(2.9, 0.04, 1.3), Vector3(s * TABLE_X, 0.92, TABLE_Z), Color(0.9, 0.88, 0.82), Vector3.ZERO, false)
	Build.hint(self, "%s PREP" % name, Vector3(s * TABLE_X, 2.0, TABLE_Z - 0.6), 28, tc.lightened(0.35))
	Build.model(self, "furniture/trashcan", Vector3(s * 7.6, 0, -0.3), Vector3(0, 0.9, 0))


func _grill() -> void:
	Build.box(self, Vector3(3.2, 0.85, 1.6), Vector3(0, 0.425, 0), BRICK)
	Build.box(self, Vector3(3.2, 0.1, 1.6), Vector3(0, 0.9, 0), Color(0.1, 0.1, 0.1))
	for k in 9:
		Build.box(self, Vector3(0.03, 0.012, 1.36), Vector3(-1.32 + k * 0.33, 0.956, 0), Color(0.3, 0.3, 0.32), Vector3.ZERO, false)
	Build.box(self, Vector3(0.12, 0.012, 1.4), Vector3(0, 0.956, 0.0), Color(0.9, 0.35, 0.1), Vector3(0, 90, 0), false)
	Build.box(self, Vector3(0.4, 1.4, 0.4), Vector3(1.3, 1.55, -1.05), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
	Build.box(self, Vector3(3.2, 0.25, 0.06), Vector3(0, 1.0, -0.83), Color(0.2, 0.2, 0.22), Vector3.ZERO, false)
	Build.model(self, "food/bottle-ketchup", Vector3(-1.45, 0.85, 0.65), Vector3(0, 0.3, 0))
	Build.model(self, "food/soda-can", Vector3(1.45, 0.85, 0.65), Vector3(0, 0.15, 0))


# ------------------------------------------------------------------ spawns

func round_spawn(pid: int, i: int) -> Vector3:
	var t := team_of(pid)
	var k := team_ids(t).find(pid)
	if k < 0:
		k = i
	return Vector3(side(t) * (8.0 + (k % 2) * 0.8), 1, 2.0 + (k / 2) * 0.9)


func spawn_point(pid: int, idx: int) -> Vector3:
	return round_spawn(pid, idx)


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own belt (where the
## buns come from), with your order board in view.
func home_dir(team: int, from: Vector3) -> Vector3:
	return Vector3(side(team) * BELT_X, 0, -6.0) - from


func on_player_fell(p) -> void:
	respawn(p, (bench_spot(p) if p.benched else round_spawn(p.peer_id, 0)) + Vector3.UP * 0.5)


## Someone who joins mid-round sits it out (round machine) behind the front fence, away from the stations.
func bench_spot(_p):
	return Vector3(0.0, 1.0, 11.0)


# ------------------------------------------------------------------ props

func _ing_data(kind: String, stage := 0) -> Dictionary:
	var parts: Array = []
	var nm: String = ING[kind].name
	match kind:
		"bun_b":
			parts = [{"shape": "cyl", "radius": 0.32, "height": 0.10, "color": BUN},
				{"shape": "cyl", "radius": 0.29, "height": 0.01, "offset": Vector3(0, 0.051, 0), "color": Color(0.98, 0.85, 0.6), "nocol": true}]
		"bun_t":
			parts = [{"shape": "cyl", "radius": 0.32, "height": 0.10, "color": BUN},
				{"shape": "cyl", "radius": 0.25, "height": 0.06, "offset": Vector3(0, 0.08, 0), "color": BUN, "nocol": true}]
			for k in 5:
				var a := k * 1.26
				parts.append({"shape": "box", "size": Vector3(0.05, 0.02, 0.03), "offset": Vector3(cos(a) * 0.16, 0.115, sin(a) * 0.16), "color": Color(0.98, 0.96, 0.88), "nocol": true})
		"patty":
			nm = PATTY_NAME[stage]
			parts = [{"shape": "cyl", "radius": 0.30, "height": 0.09, "color": PATTY_COL[stage]}]
		"cheese":
			parts = [{"shape": "box", "size": Vector3(0.58, 0.05, 0.58), "rot": Vector3(0, 45, 0), "color": Color(1.0, 0.8, 0.15)}]
		"lettuce":
			parts = [{"shape": "cyl", "radius": 0.37, "height": 0.05, "color": Color(0.4, 0.8, 0.25)}]
		"tomato":
			parts = [{"shape": "cyl", "radius": 0.26, "height": 0.05, "color": Color(0.9, 0.2, 0.15)}]
		"pickle":
			parts = [{"shape": "cyl", "radius": 0.22, "height": 0.05, "color": Color(0.3, 0.5, 0.15)}]
	var d := {"name": nm, "parts": parts, "mass": ING[kind].mass, "fragility": 0.0, "adamp": 1.5,
		"friction": 0.9, "bounce": 0.05, "kind": kind, "h": ING[kind].h, "stage": stage}
	if kind == "patty":
		d["status"] = ["", "", "BURNT!", "", "", "", "BURNT!", ""]
		d["label_h"] = 0.3
		if stage == 2:
			d["splat"] = true
	return d


func spawn_ing(kind: String, where, stage := 0, from := -1) -> Node3D:
	var e = game.spawn("prop", where, _ing_data(kind, stage))
	e.state = stage
	e.set_meta("from", from)
	ings[e.eid] = clock
	e.set_meta("born", clock)
	return e


func spawn_tray(t: int, slot: int) -> Node3D:
	var tc: Color = TEAM_COLORS[t]
	var parts: Array = [{"shape": "box", "size": Vector3(0.95, 0.06, 0.95), "color": WHITE}]
	for z in [-0.45, 0.45]:
		parts.append({"shape": "box", "size": Vector3(0.95, 0.05, 0.05), "offset": Vector3(0, 0.055, z), "color": tc, "nocol": true})
		parts.append({"shape": "box", "size": Vector3(0.05, 0.05, 0.95), "offset": Vector3(z, 0.055, 0), "color": tc, "nocol": true})
	var e = game.spawn("prop", _slot_pos(t, slot, trays[t].size()), {"name": "%s tray" % TEAM_NAMES[t], "parts": parts,
		"mass": TRAY_MASS, "fragility": 0.0, "friction": 1.0, "bounce": 0.0, "adamp": 1.0, "kind": "tray", "team": t, "slot": slot})
	# The carry code steadies held things assuming inertia ~ 0.35 * mass; a thin tray has far less and
	# would shake itself loose, so give it the inertia the carry expects.
	e.inertia = Vector3.ONE * TRAY_MASS * 0.35
	stacks[e.eid] = []
	trays[t][slot] = e.eid
	return e


func _slot_pos(t: int, slot: int, n: int) -> Vector3:
	return Vector3(side(t) * TABLE_X + (slot - (n - 1) * 0.5) * 0.95, 0.96, TABLE_Z)


func _kind(e) -> String:
	return str(e.data.get("kind", "")) if e != null and is_instance_valid(e) and e.get("data") != null else ""


func _ent(eid):
	var e = game.entities.get(eid)
	return e if e != null and is_instance_valid(e) else null


func _stage(e) -> int:
	return int(e.state) & 3


## Kind as the judge sees it: patties are "raw", "patty" (cooked) or "burnt".
func _jkind(e) -> String:
	var k := _kind(e)
	if k == "patty":
		return ["raw", "patty", "burnt"][_stage(e)]
	return k


func _top_h(tray) -> float:
	var h := 0.0
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e != null:
			h += float(e.data.h)
	return h


func _top_point(tray) -> Vector3:
	return tray.to_global(Vector3(0, 0.03 + _top_h(tray), 0))


# ------------------------------------------------------------------ stacking

func on_use_held(p, held) -> bool:
	if phase != "play" and Net.lab == "":
		return true
	var k := _kind(held)
	if k == "" or k == "tray" or held.has_meta("on_tray"):
		return true
	var tray = _snap_target(held.global_position)
	if tray != null:
		snap(tray, held, p.peer_id)
	return true


## Tap-grab placing (the ghost) moves only the held body: bring the tower along, and a piece set down on
## a tray's top gets stacked, the same as {use}.
func on_placed(p, t) -> void:
	var k := _kind(t)
	if k == "tray":
		_reseat(t)
	elif k != "" and not t.has_meta("on_tray") and (phase == "play" or Net.lab != ""):
		var tray = _snap_target(t.global_position)
		if tray != null:
			snap(tray, t, p.peer_id)


## Caught a flying tray: its tower stops with it.
func on_catch(_p, t) -> void:
	if _kind(t) == "tray":
		t.set_meta("snap_t", clock)
		for id in stacks.get(t.eid, []):
			var e = _ent(id)
			if e != null:
				e.linear_velocity = t.linear_velocity
				e.angular_velocity = Vector3.ZERO
				e.last_v = e.linear_velocity


## Put every layer back on its tray, square and still (after the tray was set down somewhere).
func _reseat(tray) -> void:
	var y := 0.03
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e == null:
			continue
		var h := float(e.data.h)
		e.global_transform = Transform3D(tray.global_basis, tray.to_global(Vector3(0, y + h * 0.5, 0)))
		e.linear_velocity = tray.linear_velocity
		e.angular_velocity = Vector3.ZERO
		e.last_v = e.linear_velocity
		_lean.erase(e.eid)
		y += h
	tray.set_meta("snap_t", clock)


func _snap_target(at: Vector3):
	var best = null
	var bd := 1e9
	for t in 2:
		for id in trays[t]:
			var tr = _ent(id)
			if tr == null:
				continue
			if stacks[tr.eid].size() >= MAX_LAYERS or tr.global_basis.y.dot(Vector3.UP) < cos(deg_to_rad(50)):
				continue
			var top := _top_point(tr)
			var d := Vector2(at.x - top.x, at.z - top.z).length()
			var dy := at.y - top.y
			if d < SNAP_R and dy > SNAP_LO and dy < SNAP_HI and d < bd:
				bd = d
				best = tr
	return best


func snap(tray, piece, by: int) -> void:
	for q in players():
		if q.grab_target == piece:
			q._release()
			q.grab_lock = true
	var list: Array = stacks[tray.eid]
	var below = tray if list.is_empty() else _ent(list[-1])
	if below == null:
		below = tray
	var c := float(piece.data.h) * 0.5
	piece.global_transform = Transform3D(tray.global_basis, tray.to_global(Vector3(0, 0.03 + _top_h(tray) + c, 0)))
	piece.linear_velocity = tray.linear_velocity
	piece.angular_velocity = Vector3.ZERO
	piece.last_v = piece.linear_velocity
	game.tape(piece, below, by)
	tray.set_meta("taped", 0)   # the tray itself counts as untaped, so tap-grab can place the tower with the ghost
	list.append(piece.eid)
	piece.set_meta("on_tray", tray.eid)
	piece.set_meta("nograb", true)
	piece.state = int(piece.state) | 4
	tray.state = list.size()
	tray.set_meta("snap_t", clock)
	cook.erase(piece.eid)


## Remove a layer's tape joints without the tape poof (one poof per topple instead).
func _unjoin(e) -> void:
	for j in game.tape_joints():
		if e.eid in j.get_meta("tape"):
			game._drop_joint(j)
	e.set_meta("taped", 0)


func _free_layer(e) -> void:
	_unjoin(e)
	e.remove_meta("on_tray")
	e.remove_meta("nograb")
	e.state = int(e.state) & 3
	_lean.erase(e.eid)
	ings[e.eid] = clock


## Topple the tower on `tray` from layer k upward. by = who did it (0 = physics).
func topple(tray, k: int, by := 0) -> void:
	var list: Array = stacks.get(tray.eid, [])
	if k >= list.size():
		return
	var n := list.size() - k
	for j in range(list.size() - 1, k - 1, -1):
		var e = _ent(list[j])
		if e == null:
			continue
		_free_layer(e)
		var a := randf() * TAU
		e.linear_velocity += Vector3(cos(a) * 1.8, 2.2, sin(a) * 1.8)
		e.angular_velocity = Vector3(randf_range(-6, 6), randf_range(-3, 3), randf_range(-6, 6))
	list.resize(k)
	tray.state = list.size()
	game.fx("poof", tray.global_position + Vector3.UP * 0.3, 0.6)
	game.fx("impact_light", tray.global_position, 0.2)
	var team := int(tray.data.team)
	topples[team] += 1
	_lab_log("topple %s from %d (%d layers) at %.1f" % [TEAM_NAMES[team], k, n, clock])
	if n >= 3:
		game.announce("%s's tower went over!%s" % [TEAM_NAMES[team], (" (%s)" % pname_of(by)) if by != 0 else ""])
	if by != 0 and teams.has(by):
		if team_of(by) != team:
			wrecks[by] = wrecks.get(by, 0) + 1
		else:
			drops[by] = drops.get(by, 0) + 1


func on_prop_jolt(prop, dv: float) -> void:
	if phase == "done" or prop.dead:
		return
	var tr0 = _ent(int(prop.get_meta("on_tray"))) if prop.has_meta("on_tray") else (prop if _kind(prop) == "tray" else null)
	if tr0 != null and (clock - float(tr0.get_meta("grab_at", -9.0)) < GRAB_GRACE \
			or clock - float(tr0.get_meta("snap_t", -9.0)) < SNAP_GRACE \
			or (int(tr0.get_meta("grabbers", 0)) > 0 and clock - float(tr0.get_meta("held_t", -9.0)) > 0.05) \
			or (int(tr0.get_meta("grabbers", 0)) == 0 and clock - float(tr0.get_meta("held_t", -9.0)) < RELEASE_GRACE)):
		return   # picking a tray up jerks it; that isn't a hit
	if prop.has_meta("on_tray"):
		var tray = tr0
		# Carried towers wobble on their tape (joint jitter shows up as dv), so for those only the lean
		# rule, slaps, pucks and a hard hit on the tray itself count.
		if tray != null and int(tray.get_meta("grabbers", 0)) == 0 and dv > JOLT_TOPPLE:
			var k: int = stacks[tray.eid].find(prop.eid)
			if k >= 0:
				_note_jolt(dv, prop)
				topple(tray, k, int(prop.get_meta("last_toucher", tray.get_meta("last_toucher", 0))))
	elif _kind(prop) == "tray" and dv > (TRAY_JOLT_HELD if int(prop.get_meta("grabbers", 0)) > 0 else TRAY_JOLT) and not stacks.get(prop.eid, []).is_empty():
		_note_jolt(dv, prop)
		topple(prop, 0, int(prop.get_meta("last_toucher", 0)))
	if Net.lab != "" and (prop.has_meta("on_tray") or _kind(prop) == "tray"):
		lab_m["max_dv"] = maxf(float(lab_m.get("max_dv", 0.0)), dv)


func _note_jolt(dv: float, prop = null) -> void:
	if prop != null:
		var tr = _ent(int(prop.get_meta("on_tray"))) if prop.has_meta("on_tray") else prop
		_lab_log("jolt %s dv %.2f at %s tray held %s since %.2f step %s/%.2f" % [_kind(prop), dv, str(prop.global_position.snappedf(0.01)), str(tr.get_meta("grabbers", 0)) if tr else "?", clock - float(tr.get_meta("held_t", -9.0)) if tr else -1.0, _ls, _lt])
	if Net.lab != "":
		lab_m["topple_dv"] = snappedf(dv, 0.01)


func _tick_towers(dt: float) -> void:
	for t in 2:
		for id in trays[t]:
			var tray = _ent(id)
			if tray == null:
				continue
			var list: Array = stacks[tray.eid]
			var up: Vector3 = tray.global_basis.y
			if int(tray.get_meta("grabbers", 0)) > 0:
				if clock - float(tray.get_meta("held_t", -9.0)) > 0.05:
					tray.set_meta("grab_at", clock)
				tray.set_meta("held_t", clock)
				tray.set_meta("was_held", true)
				_steady(tray, list, up)
			elif tray.get_meta("was_held", false):
				tray.set_meta("was_held", false)
				_released(tray, list)
			if list.is_empty():
				continue
			# Tipped tray: dump it all.
			if up.dot(Vector3.UP) < cos(deg_to_rad(TIP_MAX_DEG)):
				_lean[tray.eid] = _lean.get(tray.eid, 0.0) + dt
				if _lean[tray.eid] > LEAN_TIME:
					_lab_log("tipped tray up.y %.2f at %s" % [up.y, str(tray.global_position.snappedf(0.01))])
					_lean.erase(tray.eid)
					topple(tray, 0, int(tray.get_meta("last_toucher", 0)))
					continue
			else:
				_lean.erase(tray.eid)
			for i in list.size():
				var e = _ent(list[i])
				if e == null:
					topple(tray, i)
					break
				var rel: Vector3 = e.global_position - tray.global_position
				var off := (rel - up * rel.dot(up)).length()
				if Net.lab != "":
					lab_m["max_lean"] = maxf(float(lab_m.get("max_lean", 0.0)), off)
				if off > 0.6:
					_lab_log("layer %d off %.2f" % [i, off])
					topple(tray, i)
					break
				if off > LEAN_MAX + 0.02 * i:
					_lean[e.eid] = _lean.get(e.eid, 0.0) + dt
					if _lean[e.eid] > LEAN_TIME:
						_lab_log("layer %d leaning %.2f" % [i, off])
						topple(tray, i, int(tray.get_meta("last_toucher", 0)))
						break
				else:
					_lean.erase(e.eid)


## Steady hands: the carry code only knows the tray's own mass, so a tall tower would sag and tip the
## tray forward. While someone holds a tray, hold up the tower's weight and keep the tray level.
func _steady(tray, list: Array, up: Vector3) -> void:
	var m := 0.0
	var inertia: float = tray.mass * 0.35
	for id in list:
		var e = _ent(id)
		if e != null:
			m += e.mass
			var y: float = (e.global_position - tray.global_position).dot(up)
			inertia += e.mass * (0.03 + y * y)
	var av: Vector3 = tray.angular_velocity
	var tq: Vector3 = (up.cross(Vector3.UP) * STEADY_K - Vector3(av.x, 0, av.z) * STEADY_D) * inertia
	tray.apply_torque(tq)
	# Pull the tray (centre) to where the holder's hands are, level, carrying the tower's weight too.
	var holder = null
	for q in players():
		if q.grab_target == tray:
			holder = q
			break
	if holder == null:
		return
	tray.set_meta("thr", [holder.peer_id, holder.charge, holder.scripted])   # for _released: how it was thrown
	var tm: float = tray.mass + m
	var yb := Basis(Vector3.UP, tray.global_basis.get_euler().y)
	var hold: Vector3 = holder.global_position + holder.facing * 0.9 + Vector3.UP * 0.45
	var want: Vector3 = hold - yb * holder.grab_local
	var f: Vector3 = (want - tray.global_position) * STEADY_P * tm - (tray.linear_velocity - holder.linear_velocity) * STEADY_V * tm
	tray.apply_central_force(f.limit_length(tm * 40.0) + Vector3.UP * m * 9.8)


## Let go of a tray. Thrown (it's moving fast)? The throw pushed only the tray, so share its momentum
## with the layers and the whole tower flies as one.
func _released(tray, list: Array) -> void:
	var v: Vector3 = tray.linear_velocity
	_lab_log("released tray v %s at %s" % [str(v.snappedf(0.01)), str(tray.global_position.snappedf(0.01))])
	if list.is_empty() or v.length() < 2.5:
		return
	var m: float = tray.mass
	var bodies: Array = [tray]
	var p: Vector3 = v * tray.mass
	for id in list:
		var e = _ent(id)
		if e != null:
			m += e.mass
			p += e.linear_velocity * e.mass
			bodies.append(e)
	var vv: Vector3 = p / m
	# A real throw ({slap}): the whole tower flies where the thrower aims, like a lone tray would.
	var th: Array = tray.get_meta("thr", [0, -1.0, true])
	var q = game.players_by_peer.get(int(th[0]))
	if q != null and is_instance_valid(q) and q.slap_anim > 0.0:
		if th[2]:   # bots / lab scripts: the old instant throw, scaled for a tower
			vv = (q.aim_flat * 7.0 + Vector3.UP * (3.5 + clampf(q.aim.y, -0.3, 0.8) * 8.0)) * THROW_K
		else:       # players: the wind-up throw, exactly along the arc their screen showed (sized for the tray)
			vv = q.throw_velocity(clampf(float(th[1]) / q.CHARGE_T, 0.0, 1.0), tray)
	for b in bodies:
		b.linear_velocity = vv
		b.angular_velocity = Vector3.ZERO
		b.last_v = vv


## {use} with empty hands next to a tower knocks its top layer off toward you.
func _tick_swipes(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = game.inputs.get(pid, {}).get("b", 0)
		var pressed: int = b & ~int(_bprev.get(pid, 0))
		_bprev[pid] = b
		_swipe_cd[pid] = maxf(0.0, float(_swipe_cd.get(pid, 0.0)) - dt)
		if (pressed & 4) and p.grab_target == null and p.knocked <= 0.0 and p.vehicle == null:
			_slap_towers(p)
		if not (pressed & 8) or p.grab_target != null or p.knocked > 0.0 or _swipe_cd[pid] > 0.0:
			continue
		var tray = _swipe_target(p)
		if tray == null:
			continue
		_swipe_cd[pid] = SWIPE_CD
		swipe(tray, p)


## A slap knocks over every OTHER-team tower it reaches (the same reach as the player's slap). Your own
## team's towers are safe from your slaps (review 3.27 N1: a slap near your own tower used to topple it).
func _slap_towers(p) -> void:
	var at: Vector3 = p.global_position + p.aim_flat * 0.8
	for t in 2:
		if teams.has(p.peer_id) and team_of(p.peer_id) == t:
			continue
		for id in trays[t]:
			var tr = _ent(id)
			if tr == null or stacks[tr.eid].is_empty():
				continue
			var hit := false
			for lid in [tr.eid] + stacks[tr.eid]:
				var e = _ent(lid)
				if e != null and e.global_position.distance_to(at) < 0.75 + 0.3:
					hit = true
					break
			if hit:
				_note_jolt(0.0, tr)
				topple(tr, 0, p.peer_id)


## A thrown burnt patty (or pie) that splats on a tower knocks it over.
func on_splat(prop, body) -> void:
	if body != null and body.has_meta("on_tray"):
		var tr = _ent(int(body.get_meta("on_tray")))
		if tr != null:
			topple(tr, 0, int(prop.get_meta("last_toucher", 0)))
	elif _kind(body) == "tray" and not stacks.get(body.eid, []).is_empty():
		topple(body, 0, int(prop.get_meta("last_toucher", 0)))


func _swipe_target(p):
	var best = null
	var bd := 1e9
	for t in 2:
		for id in trays[t]:
			var tr = _ent(id)
			if tr == null or stacks[tr.eid].is_empty():
				continue
			var top = _ent(stacks[tr.eid][-1])
			if top == null:
				continue
			var to: Vector3 = top.global_position - p.global_position
			to.y = 0.0
			var d := to.length()
			if d > SWIPE_R or (d > 0.2 and p.aim_flat.angle_to(to / d) > deg_to_rad(60)):
				continue
			if d < bd:
				bd = d
				best = tr
	return best


func swipe(tray, p) -> void:
	var list: Array = stacks[tray.eid]
	var e = _ent(list.pop_back())
	tray.state = list.size()
	if e == null:
		return
	_free_layer(e)
	var to: Vector3 = p.global_position - e.global_position
	to.y = 0.0
	e.linear_velocity = to.normalized() * 2.5 + Vector3.UP * 3.0
	e.set_meta("last_toucher", p.peer_id)
	game.fx("poof", e.global_position, 0.3)


# ------------------------------------------------------------------ orders

func _draw_order(n: int) -> Array:
	var pool: Array = []
	var tier: Array = TIERS[clampi(n, 1, 3) - 1]
	var open := {}
	for o in board:
		if o.has("name"):
			open[o.name] = true
	for o in tier:
		if not open.has(o[0]):
			pool.append(o)
	if n >= 3 and randf() < 1.0 / 3.0:
		var extra: Array = []
		for o in TIERS[1]:
			if not open.has(o[0]):
				extra.append(o)
		if not extra.is_empty():
			pool = extra
	if pool.is_empty():
		for o in TIERS[0]:
			if not open.has(o[0]):
				pool.append(o)
	return pool[randi() % pool.size()]


func _use_board(t: int) -> Array:
	board = boards[t]
	return board


func _fill_slot(t: int, i: int) -> void:
	_use_board(t)
	var o := _draw_order(round_n)
	board[i] = {"name": o[0], "mid": o[1], "born": clock + i * 0.001}
	_board_dirty = true


var _board_dirty := false


func full_of(o: Dictionary) -> Array:
	return ["bun_b"] + o.mid + ["bun_t"]


func _sorted(a: Array) -> Array:
	var b := a.duplicate()
	b.sort()
	return b


## Judge a tower (bottom first, judge kinds: raw/patty/burnt for patties) against the board.
## Returns {"res": empty|poison|burnt|none|perfect|sloppy, "pts", "slot"}.
func judge_kinds(kinds: Array) -> Dictionary:
	if kinds.is_empty():
		return {"res": "empty", "pts": 0, "slot": -1}
	if kinds.has("raw"):
		return {"res": "poison", "pts": 0, "slot": -1}
	if kinds.has("burnt"):
		return {"res": "burnt", "pts": 0, "slot": -1}
	var best := {"res": "none", "pts": 0, "slot": -1}
	var born := 1e9
	for i in board.size():
		var o: Dictionary = board[i]
		if not o.has("name"):
			continue
		var full := full_of(o)
		var pts := 0
		if kinds == full:
			pts = PTS_PERFECT
		elif kinds.size() == full.size() and kinds[0] == "bun_b" and kinds[-1] == "bun_t" \
				and _sorted(kinds.slice(1, kinds.size() - 1)) == _sorted(o.mid):
			pts = PTS_SLOPPY
		if pts > int(best.pts) or (pts > 0 and pts == int(best.pts) and float(o.born) < born):
			best = {"res": "perfect" if pts == PTS_PERFECT else "sloppy", "pts": pts, "slot": i}
			born = float(o.born)
	return best


func tower_kinds(tray) -> Array:
	var out: Array = []
	var keep: Array = []
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e == null:
			continue
		var rel: Vector3 = e.global_position - tray.global_position
		if Vector2(rel.x, rel.z).length() > 0.6:
			continue
		keep.append(id)
		out.append(_jkind(e))
	return out


func _hatch(w: int) -> Array:
	var s := side(w)
	return [Vector3(minf(s * 14.0, s * 15.4), 0.95, 4.1), Vector3(maxf(s * 14.0, s * 15.4), 2.1, 5.9)]


func _tick_windows() -> void:
	for t in 2:
		for id in trays[t]:
			var tray = _ent(id)
			if tray == null or clock < float(tray.get_meta("nojudge", 0.0)):
				continue
			for w in 2:
				var hb := _hatch(w)
				if in_box(tray.global_position, hb[0], hb[1]):
					serve(tray, w)
					break


func serve(tray, w: int) -> Dictionary:
	var hatch := Vector3(side(w) * WIN_X, 1.4, WIN_Z)
	var kinds := tower_kinds(tray)
	_use_board(w)   # judged against the window team's own board
	var r := judge_kinds(kinds)
	if r.res != "empty":
		_lab_log("serve %s at %s: %s %s" % [TEAM_NAMES[int(tray.data.team)], TEAM_NAMES[w], ",".join(PackedStringArray(kinds)), r.res])
	if r.res == "empty":
		return r
	var held_now := int(tray.get_meta("grabbers", 0)) > 0
	for q in players():
		if q.grab_target == tray:
			q._release()
			q.grab_lock = true
	var who: int = int(tray.get_meta("last_toucher", 0))
	var home := int(tray.data.team)
	if r.pts > 0:
		var o: Dictionary = board[r.slot]
		team_pts[w] += r.pts
		burgers[w] += 1
		if r.res == "perfect":
			perfect_n[w] += 1
		t_reached[w] = clock
		var credit := who != 0 and teams.has(who) and team_of(who) == w
		if credit:
			add_points(who, r.pts)
			served[who] = served.get(who, 0) + 1
			if home != w:
				thefts[who] = thefts.get(who, 0) + 1
			if not held_now and Vector2(tray.linear_velocity.x, tray.linear_velocity.z).length() > 3.0:
				alleyoops[who] = alleyoops.get(who, 0) + 1
		board[r.slot] = {"wait": clock + REFILL_T}
		_board_dirty = true
		var txt := "%s: %s, %s! (+%d)" % [TEAM_NAMES[w], o.name, r.res, r.pts]
		if credit:
			txt += "  " + pname_of(who)
		if home != w:
			txt += "  STOLEN from %s!" % TEAM_NAMES[home]
		game.announce(txt, r.res == "perfect")
		game.fx("poof", hatch, 0.5)
		game.fx("jingle" if r.res == "perfect" else "click", hatch, 0.3)
		_despawn_tray(tray)
	else:
		rejects[w] += 1
		var why: String = {"poison": "FOOD POISONING!", "burnt": "BURNT!", "none": "Nobody ordered that."}[r.res]
		if r.res == "poison" and who != 0:
			poisoned[who] = poisoned.get(who, 0) + 1
		game.announce("%s window: REJECTED, %s" % [TEAM_NAMES[w], why])
		game.fx("splat", hatch, 0.6)
		var into := Vector3(-side(w), 0, 0)
		var list: Array = stacks[tray.eid].duplicate()
		topple(tray, 0, 0)
		topples[home] -= 1   # a rejection isn't a topple
		for id in list:
			var e = _ent(id)
			if e != null:
				e.linear_velocity = into * randf_range(3.0, 5.0) + Vector3(0, 3.0, randf_range(-1.5, 1.5))
		tray.linear_velocity = into * 4.0 + Vector3.UP * 3.0
		tray.set_meta("nojudge", clock + 1.0)
	return r


func _despawn_tray(tray) -> void:
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e != null:
			_unjoin(e)
			ings.erase(e.eid)
			cook.erase(e.eid)
			game.despawn(e.eid)
	stacks.erase(tray.eid)
	var t := int(tray.data.team)
	var slot := int(tray.data.slot)
	_tray_queue.append([clock + TRAY_RESPAWN, t, slot])
	trays[t][slot] = -1
	game.despawn(tray.eid)


func _tick_trays() -> void:
	for t in 2:
		for slot in trays[t].size():
			var id: int = trays[t][slot]
			if id >= 0 and _ent(id) == null:
				stacks.erase(id)
				trays[t][slot] = -1
				_tray_queue.append([clock + TRAY_RESPAWN, t, slot])
	# An empty tray left lying away from its table, or any tray left on the grass, goes home after a while
	# (its layers stay where they fell), so a dropped tray isn't lost for the round.
	for t in 2:
		for slot in trays[t].size():
			var tr = _ent(trays[t][slot])
			if tr == null:
				continue
			var home := _slot_pos(t, slot, trays[t].size())
			var on_ground: bool = tr.global_position.y < 0.7
			if (stacks[tr.eid].is_empty() or on_ground) and int(tr.get_meta("grabbers", 0)) == 0 and tr.global_position.distance_to(home) > 1.5:
				tr.set_meta("away_t", float(tr.get_meta("away_t", 0.0)) + 1.0 / 60.0)
				if float(tr.get_meta("away_t")) > TRAY_HOME_T:
					if not stacks[tr.eid].is_empty():
						topple(tr, 0)
						topples[t] -= 1   # not a real topple, just tidying up
					game.fx("poof", tr.global_position, 0.5)
					reset_prop(tr, home)
					tr.set_meta("away_t", 0.0)
					game.fx("poof", home, 0.5)
			else:
				tr.set_meta("away_t", 0.0)
	for q in _tray_queue.duplicate():
		if clock >= float(q[0]):
			_tray_queue.erase(q)
			if trays[q[1]][q[2]] < 0:
				spawn_tray(q[1], q[2])
				game.fx("poof", _slot_pos(q[1], q[2], trays[q[1]].size()), 0.5)


# ------------------------------------------------------------------ belts

func _belt_box(t: int) -> Array:
	var x := side(t) * BELT_X
	return [Vector3(x - 0.5, 0.85, -9.1), Vector3(x + 0.5, 1.7, -2.85)]


func _clear_stale_belt(t: int) -> void:
	var bb := _belt_box(t)
	var oldest := -1
	var ot := 1e9
	for id in ings:
		var e = _ent(id)
		if e == null or e.has_meta("on_tray") or int(e.get_meta("grabbers", 0)) > 0 or not in_box(e.global_position, bb[0], bb[1]):
			continue
		var born := float(e.get_meta("born", 0.0))
		if born < ot:
			ot = born
			oldest = id
	if oldest >= 0 and clock - ot > BELT_STALE:
		_poof_ing(oldest)


## The belt deals one burger at a time from the open orders (patties first: they need the grill), in a
## random order of orders, plus one spare topping.
func _refill_deck(t: int) -> void:
	_use_board(t)
	var groups: Array = []
	for o in board:
		if o.has("name"):
			var g: Array = []
			for k in o.mid:
				if k == "patty":
					g.append(k)
			g.append("bun_b")
			for k in o.mid:
				if k != "patty":
					g.append(k)
			g.append("bun_t")
			groups.append(g)
	groups.shuffle()
	var d: Array = []
	for g in groups:
		d.append_array(g)
	var spares := ["cheese", "lettuce", "tomato"] + (["pickle"] if round_n >= 2 else [])
	d.insert(randi() % (d.size() + 1), spares[randi() % spares.size()])
	d.reverse()   # dealt with pop_back()
	decks[t] = d


func _tick_belts(dt: float) -> void:
	for t in 2:
		var bb := _belt_box(t)
		var on := 0
		for id in ings:
			var e = _ent(id)
			if e == null or e.has_meta("on_tray"):
				continue
			if in_box(e.global_position, bb[0], bb[1]):
				on += 1
				ings[id] = clock
				if int(e.get_meta("grabbers", 0)) == 0:
					var v: Vector3 = e.linear_velocity
					v.x = move_toward(v.x, (side(t) * BELT_X - e.global_position.x) * 2.0, 4.0 * dt)
					e.linear_velocity = v
		belt_t[t] -= dt
		if belt_t[t] <= 0.0:
			belt_t[t] = belt_dt[t] * (0.5 if last_call else 1.0)
			if on >= belt_cap[t]:
				_clear_stale_belt(t)   # a full belt nobody takes from: the kitchen takes back the oldest
				continue
			if ings.size() >= MAX_ING:
				continue
			if decks[t].is_empty():
				_refill_deck(t)
			var k: String = decks[t].pop_back()
			var xf := Transform3D(Basis(Vector3.UP, randf() * TAU), Vector3(side(t) * BELT_X, 1.2, -8.6))
			spawn_ing(k, xf, 0, t)


# ------------------------------------------------------------------ grill

func _on_grill(e) -> bool:
	return in_box(e.global_position, GRATE_LO, GRATE_HI)


func _over_grill(e) -> bool:
	var p: Vector3 = e.global_position
	return p.y < 2.6 and in_box(p, Vector3(GRATE_LO.x, 0.5, GRATE_LO.z), Vector3(GRATE_HI.x, 2.6, GRATE_HI.z))


func _tick_grill(dt: float) -> void:
	for id in ings.keys():
		var e = _ent(id)
		if e == null or _kind(e) != "patty" or e.has_meta("on_tray"):
			continue
		# Let go of a patty at the grill's edge (you can't reach the middle): it slides onto the grate.
		if int(e.get_meta("grabbers", 0)) > 0:
			e.set_meta("held_now", true)
		elif e.get_meta("held_now", false):
			e.remove_meta("held_now")
			var ep: Vector3 = e.global_position
			if ep.y > 0.9 and ep.y < 2.6 and absf(ep.x) < GRATE_HI.x + 0.7 and absf(ep.z) < GRATE_HI.z + 0.7 and not _on_grill(e):
				var to := Vector3(clampf(ep.x, -1.1, 1.1), ep.y, clampf(ep.z, -0.45, 0.45)) - ep
				e.linear_velocity = Vector3(to.x, 0, to.z) * 3.0 + Vector3.UP * 1.5
		if not _on_grill(e):
			continue
		ings[id] = clock
		if int(e.get_meta("grabbers", 0)) > 0:
			continue
		var who: int = int(e.get_meta("last_toucher", 0))
		if who != 0:
			e.set_meta("placed_by", who)
		var st := _stage(e)
		cook[id] = float(cook.get(id, 0.0)) + dt
		if st >= 2:
			if cook[id] >= COOK_T + BURN_T + BURNT_LIFE:
				game.fx("steam", e.global_position, 0.6)
				_poof_ing(id)
			continue
		_steam_t[id] = float(_steam_t.get(id, 0.0)) - dt
		if _steam_t[id] <= 0.0:
			_steam_t[id] = 1.2
			game.fx("steam", e.global_position + Vector3.UP * 0.1, 0.35)
		var want := 2 if cook[id] >= COOK_T + BURN_T else (1 if cook[id] >= COOK_T else 0)
		if want != st:
			_swap_patty(e, want)


func _swap_patty(e, stage: int) -> Node3D:
	var xf: Transform3D = e.global_transform
	var heat: float = cook.get(e.eid, 0.0)
	var from: int = int(e.get_meta("from", -1))
	var by: int = int(e.get_meta("placed_by", e.get_meta("last_toucher", 0)))
	ings.erase(e.eid)
	cook.erase(e.eid)
	_steam_t.erase(e.eid)
	game.despawn(e.eid)
	var n := spawn_ing("patty", xf, stage, from)
	cook[n.eid] = heat
	if by != 0:
		n.set_meta("placed_by", by)
		n.set_meta("last_toucher", by)
	if stage == 1:
		game.fx("click", xf.origin, 0.25)
		if by != 0:
			cooked[by] = cooked.get(by, 0) + 1
	elif stage == 2:
		game.fx("fire", xf.origin, 0.4)
		if by != 0:
			burnt[by] = burnt.get(by, 0) + 1
	return n


func _flare_up() -> void:
	game.fx("fire", Vector3(0, 1, 0), 1.2)
	game.fx("boom", Vector3(0, 1, 0), 0.5)
	game.announce("FLARE-UP!", true)
	for id in ings:
		var e = _ent(id)
		if e != null and _kind(e) == "patty" and not e.has_meta("on_tray") and _on_grill(e) and int(e.get_meta("grabbers", 0)) == 0:
			var a := randf() * TAU
			e.linear_velocity = Vector3(cos(a) * 2.5, 5.0, sin(a) * 2.5)


# ------------------------------------------------------------------ cleanup (prop budget)

var _clean_t := 0.0


func _tick_cleanup(dt: float) -> void:
	_clean_t -= dt
	if _clean_t > 0.0:
		return
	_clean_t = 0.25
	var loose: Array = []
	for id in ings.keys():
		var e = _ent(id)
		if e == null:
			ings.erase(id)
			cook.erase(id)
			continue
		if e.has_meta("on_tray") or int(e.get_meta("grabbers", 0)) > 0:
			ings[id] = clock
			continue
		loose.append(id)
	for id in loose.duplicate():
		if clock - float(ings[id]) > LOOSE_LIFE:
			_poof_ing(id)
			loose.erase(id)
	if ings.size() > MAX_ING:
		loose.sort_custom(func(a, b): return ings[a] < ings[b])
		for id in loose:
			if ings.size() <= MAX_ING:
				break
			_poof_ing(id)


func _poof_ing(id: int) -> void:
	var e = _ent(id)
	ings.erase(id)
	cook.erase(id)
	if e != null:
		game.fx("poof", e.global_position, 0.3)
		game.despawn(id)


func on_prop_fell(prop) -> void:
	ings.erase(prop.eid)
	game.despawn(prop.eid)


# ------------------------------------------------------------------ rounds

func server_start() -> void:
	match Net.lab:
		"cookout_bots", "cookout_topple":
			_lab_bots(3)
		"cookout_rules":
			_lab_bots(1)
		"cookout_crowd":
			_lab_bots(11)
	super.server_start()


## Lab bots fill the teams around the people in the team plan (the host spawns after server_start). They
## used to take teams 0,1,0 before the host was counted, and the host joined RED too: cookout_bots played 3 v 1
## and the lone BLUE bot sometimes never finished a burger (the lab's pass/fail flip).
func _lab_bots(n: int) -> void:
	for pid in team_plan:
		team_of(pid)
	for k in n:
		var pid := 900 + k
		var c := [0, 0]
		for q in teams:
			c[int(teams[q])] += 1
		teams[pid] = 1 if c[1] <= c[0] else 0
		var d := spawn_data(pid)
		d.merge({"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.17, 0.6, 0.9)})
		game.spawn("player", spawn_point(pid, k + 1) + Vector3.UP, d)
		_bots.append(pid)


func setup_round(n: int) -> void:
	for id in ings.keys():
		var e = _ent(id)
		if e != null:
			_unjoin(e)
			game.despawn(id)
	for t in 2:
		for id in trays[t]:
			if _ent(id) != null:
				game.despawn(id)
	ings.clear()
	stacks.clear()
	cook.clear()
	_steam_t.clear()
	_lean.clear()
	_tray_queue.clear()
	decks = [[], []]
	team_pts = [0, 0]
	burgers = [0, 0]
	perfect_n = [0, 0]
	t_reached = [0.0, 0.0]
	last_call = false
	clock = 0.0
	_flare_t = randf_range(10.0, 14.0)
	# Round 1 is set up before the humans spawn (round_mode calls setup_round from server_start), so
	# count the connected players too.
	var np := maxi(players().size(), Net.players.size() + _bots.size())
	# Both teams start on the same orders; each team's served slot then refills on its own board.
	boards = [[], []]
	for i in (4 if np >= 9 else 3):
		boards[0].append({})
	for i in boards[0].size():
		_fill_slot(0, i)
	boards[1] = boards[0].duplicate(true)
	_use_board(0)
	for t in 2:
		var nt := maxi(1, maxi(team_players(t).size(), (np + 1 - t) / 2))
		belt_dt[t] = clampf(2.15 - 0.25 * nt, 1.0, 1.9)
		belt_cap[t] = [8, 8, 9, 10, 12, 14, 14][mini(nt, 6)]
		belt_t[t] = 0.5
		var nt_trays := clampi(ceili(nt / 2.0), 1, 3)
		trays[t] = []
		for k in nt_trays:
			trays[t].append(-1)
		for k in nt_trays:
			spawn_tray(t, k)
	_update_board_prop()


func round_tick(dt: float) -> void:
	clock += dt
	if Net.lab.begins_with("cookout_"):
		_lab_tick(dt)
	var t0 := Time.get_ticks_usec()
	for t in 2:
		for i in boards[t].size():
			if boards[t][i].has("wait") and clock >= float(boards[t][i].wait):
				_fill_slot(t, i)
	_tick_belts(dt)
	_tick_grill(dt)
	_tick_towers(dt)
	_tick_windows()
	_tick_swipes(dt)
	_tick_trays()
	_tick_cleanup(dt)
	if not last_call and round_left <= LAST_CALL:
		last_call = true
		game.announce("LAST CALL!", true)
	if round_n >= 3:
		_flare_t -= dt
		if _flare_t <= 0.0:
			_flare_t = randf_range(10.0, 14.0)
			_flare_up()
	if _board_dirty:
		_board_dirty = false
		_update_board_prop()
	if Net.lab != "":
		lab_m["max_tick_ms"] = maxf(float(lab_m.get("max_tick_ms", 0.0)), (Time.get_ticks_usec() - t0) / 1000.0)


func _board_text(t: int) -> String:
	_use_board(t)
	var lines: Array = []
	for i in board.size():
		var o: Dictionary = board[i]
		var tag := "ABCD"[i]
		if not o.has("name"):
			lines.append("%s  ..." % tag)
			continue
		var parts: Array = []
		for k in full_of(o):
			parts.append(SHORT[k])
		lines.append("%s  %s:  %s" % [tag, o.name, " ".join(PackedStringArray(parts))])
	return "\n".join(PackedStringArray(lines))


## The live boards: a frozen prop on each team's half of the sign whose status label is that team's orders
## (re-spawned when it changes).
func _update_board_prop() -> void:
	for t in 2:
		if _board_props[t] >= 0:
			game.despawn(_board_props[t])
		var e = game.spawn("prop", Vector3(side(t) * BOARD_DX, 2.0, -5.0), {"parts": [{"shape": "box", "size": Vector3(0.1, 0.1, 0.1), "color": Color(0.15, 0.2, 0.17), "nocol": true}],
			"frozen": true, "nograb": true, "mass": 1.0, "fragility": 0.0, "status": [_board_text(t)], "status_far": true, "status_flat": true, "label_h": 0.4})
		_board_props[t] = e.eid


func timeout_winners() -> Array:
	var w := -1
	if team_pts[0] != team_pts[1]:
		w = 0 if team_pts[0] > team_pts[1] else 1
	elif team_pts[0] > 0:
		if perfect_n[0] != perfect_n[1]:
			w = 0 if perfect_n[0] > perfect_n[1] else 1
		elif t_reached[0] != t_reached[1]:
			w = 0 if t_reached[0] < t_reached[1] else 1
	return [] if w < 0 else team_ids(w)


## The burger score goes first, and the base "RED 0  BLUE 0" line says it counts rounds.
func hud() -> Dictionary:
	var h := super.hud()
	var lines: Array = h.get("lines", [])
	if lines.size() >= 3:
		lines[1] = lines[2]
		lines[2] = "Rounds: RED %d  BLUE %d" % team_wins
	return h


func round_lines() -> Array:
	# Only the score: the orders are on each team's board behind the grill (owner: no text lines on screen).
	return ["RED %d  -  %d BLUE" % team_pts]


func extra_results() -> Array:
	var lines: Array = []
	award(lines, served, "Head Chef: %s (%d burgers served)", "fame")
	award(lines, cooked, "Grill Master: %s (%d patties cooked)", "fame")
	award(lines, thefts, "Five-Finger Discount: %s (%d stolen burgers served)", "fame")
	award(lines, wrecks, "Wrecking Ball: %s (%d enemy towers knocked over)", "fame")
	award(lines, alleyoops, "Alley-Oop: %s (%d burgers thrown into the window)", "fame")
	award(lines, drops, "Butterfingers: %s (dropped %d of their own towers)", "shame")
	award(lines, burnt, "Arsonist: %s (%d patties burnt)", "shame")
	award(lines, poisoned, "Health Inspector's Nightmare: %s (%d raw burgers served)", "shame")
	return lines


# ------------------------------------------------------------------ prompts (client side)

func _st_of(e) -> int:
	return (int(e.net_flags) >> 8) if e.puppet else int(e.state)


func prompt_for(p) -> String:
	var fl: int = p.net_flags
	var e = game.entities.get(fl >> 8)
	if e != null and not is_instance_valid(e):
		e = null
	var holding := (fl & 1) != 0 and e != null
	var my_side := "left" if int(p.team) == 0 else "right"
	if holding:
		var k := _kind(e)
		if k == "tray":
			if _st_of(e) > 0:
				return "=%s WINDOW    {slap} throw    {grab} let go: drop" % my_side.to_upper()
			return "=put on a table    {slap} throw"
		if k == "":
			return ""
		var st := _st_of(e) & 3
		var pre := "BURNT    {slap} throw    " if k == "patty" and st == 2 else ""
		if k == "patty" and st == 0:
			if in_box(e.global_position, Vector3(-1.6, 0.5, -0.8), Vector3(1.6, 2.2, 0.8)):
				return "{grab} let go: cook"
			return "RAW: to the GRILL"
		if _client_tray_near(e.global_position, SNAP_R):
			return pre + "{use} stack"
		return pre.strip_edges()
	if (fl & 1) == 0 and _client_tower_near(p):
		return "{use} knock top off    {slap} knock over"
	return ""


func _client_tray_near(at: Vector3, r: float) -> bool:
	for e in game.entities.values():
		if is_instance_valid(e) and e.get("data") != null and str(e.data.get("kind", "")) == "tray":
			var top: Vector3 = e.global_position + Vector3.UP * (0.03 + _st_of(e) * 0.07)
			if Vector2(at.x - top.x, at.z - top.z).length() < r and at.y - top.y > SNAP_LO - 0.1 and at.y - top.y < SNAP_HI + 0.2:
				return true
	return false


func _client_tower_near(p) -> bool:
	for e in game.entities.values():
		if is_instance_valid(e) and e.get("data") != null and str(e.data.get("kind", "")) == "tray" and _st_of(e) > 0:
			var d: Vector3 = e.global_position - p.global_position
			if Vector2(d.x, d.z).length() < SWIPE_R + 0.2:
				return true
	return false


# ------------------------------------------------------------------ bots

var _bm := {}
var _tray_order := {}   # tray eid -> the order name its bot crew is building
var _tray_starve := {}  # tray eid -> seconds its chef has had nothing to fetch
const BOT_TURN := 3.0   # rad/s a bot turns while carrying a tower
var bot_resets := [0, 0]
const OBST := [
	[Vector2(0, 0), Vector2(1.6, 0.8)],             # grill
	[Vector2(-9.5, 0.5), Vector2(1.4, 0.6)], [Vector2(9.5, 0.5), Vector2(1.4, 0.6)],   # prep tables
	[Vector2(-11, -6), Vector2(0.55, 3.05)], [Vector2(11, -6), Vector2(0.55, 3.05)],   # belts
	[Vector2(-14.9, 5), Vector2(0.5, 0.9)], [Vector2(14.9, 5), Vector2(0.5, 0.9)],     # window counters
	[Vector2(0, -5.1), Vector2(4.5, 0.2)],          # order boards
]


static func _seg_hits(a: Vector2, b: Vector2, c: Vector2, h: Vector2) -> bool:
	var lo := c - h
	var hi := c + h
	var t0 := 0.0
	var t1 := 1.0
	var d := b - a
	for ax in 2:
		if absf(d[ax]) < 1e-6:
			if a[ax] < lo[ax] or a[ax] > hi[ax]:
				return false
		else:
			var ta := (lo[ax] - a[ax]) / d[ax]
			var tb := (hi[ax] - a[ax]) / d[ax]
			if ta > tb:
				var tmp := ta
				ta = tb
				tb = tmp
			t0 = maxf(t0, ta)
			t1 = minf(t1, tb)
			if t0 > t1:
				return false
	return true


static func _inside(p: Vector2, c: Vector2, h: Vector2) -> bool:
	return absf(p.x - c.x) <= h.x and absf(p.y - c.y) <= h.y


## Next point to walk to on the way from a to b, going around one box at a time.
func _nav(a: Vector3, b: Vector3) -> Vector3:
	var a2 := Vector2(a.x, a.z)
	var b2 := Vector2(b.x, b.z)
	var best_d := 1e9
	var best := b
	for o in OBST:
		var c: Vector2 = o[0]
		var h: Vector2 = o[1]
		if _inside(b2, c, h + Vector2(0.3, 0.3)) or _inside(a2, c, h + Vector2(0.2, 0.2)):
			continue
		if not _seg_hits(a2, b2, c, h + Vector2(0.3, 0.3)):
			continue
		var d := a2.distance_to(c)
		if d >= best_d:
			continue
		var pick := Vector2.INF
		var pl := 1e9
		var e := h + Vector2(0.85, 0.85)
		var here := a2.distance_to(b2)
		for pass_n in 2:
			for sx in [-1.0, 1.0]:
				for sz in [-1.0, 1.0]:
					var k := c + Vector2(e.x * sx, e.y * sz)
					if a2.distance_to(k) < 0.4 or _seg_hits(a2, k, c, h + Vector2(0.3, 0.3)):
						continue
					if pass_n == 0 and k.distance_to(b2) >= here:
						continue   # first try corners that get us closer
					var l := a2.distance_to(k) + k.distance_to(b2)
					if l < pl:
						pl = l
						pick = k
			if pick != Vector2.INF:
				break
		if pick != Vector2.INF:
			best_d = d
			best = Vector3(pick.x, b.y, pick.y)
	return best


func _bot_tray(pid: int):
	var t := team_of(pid)
	var ids := team_ids(t)
	ids.sort()
	var k := maxi(0, ids.find(pid))
	if trays[t].is_empty():
		return null
	return _ent(trays[t][k % trays[t].size()])


## The order a bot builds: one the tower fits, preferring one whose next layer it can get now (or a
## patty), then the oldest.
func _crew(pid: int, tray) -> Array:
	var crew: Array = []
	for q in team_players(team_of(pid)):
		if _bm.has(q.peer_id) and _bot_tray(q.peer_id) == tray:
			crew.append(q.peer_id)
	crew.sort()
	return crew


func _crew_any(tray) -> int:
	for pid in _bm:
		if _bot_tray(pid) == tray:
			return pid
	return 0


func _crew_role(pid: int, tray) -> int:
	return _crew(pid, tray).find(pid)


func _crew_size(pid: int, tray) -> int:
	return _crew(pid, tray).size()


func _fit_order(tower: Array, p = null) -> Array:
	var best: Array = []
	var bs := 1e9
	if p != null:
		_use_board(team_of(p.peer_id))
	for o in board:
		if not o.has("name"):
			continue
		var full := full_of(o)
		if tower.size() > full.size() or full.slice(0, tower.size()) != tower:
			continue
		var sc := float(o.born)
		if p != null:
			for id in trays[team_of(p.peer_id)]:
				if _tray_order.get(id, "") == o.name and _ent(id) != null and _bot_tray(p.peer_id) != _ent(id):
					sc += 100.0   # a team-mate's tray is already on it
		if p != null and tower.size() < full.size():
			var nk: String = full[tower.size()]
			if nk != "patty" and _nearest_ing(p, nk, -1, _bm.get(p.peer_id, {"ban": {}})) == null:
				sc += 1000.0
		if sc < bs:
			bs = sc
			best = full
	return best


func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or phase != "play":
		return {}
	if not _bm.has(pid):
		_bm[pid] = {"goal": -1, "tries": 0, "prev": 0, "want": "", "sig": "", "sig_t": t, "pos": p.global_position, "pos_t": t, "side_t": 0.0, "hold_t": t, "ban": {}}
	var bm: Dictionary = _bm[pid]
	var r := _bot_think(p, bm, t)
	# Carrying a tower: swing the aim round at a human pace instead of snapping it.
	if is_instance_valid(p.grab_target) and _kind(p.grab_target) == "tray" and r.has("a"):
		var want: Vector3 = r.a
		var yaw: float = bm.get("yaw", atan2(p.aim_flat.x, p.aim_flat.z))
		yaw += clampf(wrapf(atan2(want.x, want.z) - yaw, -PI, PI), -BOT_TURN / 60.0, BOT_TURN / 60.0)
		bm.yaw = yaw
		r.a = Vector3(sin(yaw), want.y, cos(yaw)).normalized()
	else:
		bm.erase("yaw")
	# Edge buttons ({slap}, {use}) only for one call at a time.
	var b: int = r.get("b", 0)
	b &= ~(int(bm.prev) & 12)
	bm.prev = b
	r["b"] = b
	return r


func _bot_think(p, bm: Dictionary, t: float) -> Dictionary:
	var pid: int = p.peer_id
	var team := team_of(pid)
	var s := side(team)
	_use_board(team)
	var held = p.grab_target if is_instance_valid(p.grab_target) else null
	var tray = _bot_tray(pid)
	# Stuck: no progress for 8 s -> drop everything and start over.
	var sig := "%s|%s|%d" % [str(held.eid) if held != null else "-", str(tray.eid) if tray != null else "-", stacks.get(tray.eid, []).size() if tray != null else 0]
	if sig != bm.sig:
		bm.sig = sig
		bm.sig_t = t
	if t - float(bm.sig_t) > 8.0 and bm.want != "wait":
		bm.sig_t = t
		bm.goal = -1
		bm.tries = 0
		bot_resets[team] += 1
		_lab_log("%.0f reset %d (%s) held %s at %s" % [clock, pid, str(bm.want), _jkind(held) if held != null else "-", str(p.global_position.snappedf(0.1))])
		return {"m": Vector2.ZERO, "b": 0}
	# A bit of sabotage: one bot in four goes to slap the other team's tower now and then.
	if held == null and _crew_role(pid, tray) >= 2 and fmod(t + pid, 25.0) < 5.0:
		var et = null
		var ed := 1e9
		for id in trays[1 - team]:
			var e = _ent(id)
			if e != null and not stacks[e.eid].is_empty():
				var d: float = e.global_position.distance_to(p.global_position)
				if d < ed:
					ed = d
					et = e
		if et != null:
			bm.want = "sabotage"
			var to: Vector3 = et.global_position - p.global_position
			if Vector2(to.x, to.z).length() < 1.1:
				return _aim_at(p, et.global_position, 4)
			return _walk(p, bm, t, et.global_position, 0.9)
	if tray == null:
		bm.want = "wait"
		return _walk(p, bm, t, Vector3(s * TABLE_X, 1, TABLE_Z + 1.2), 0.3)
	var tower: Array = []
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e != null:
			tower.append(_jkind(e))
	# The crew on a tray sticks to one order while it's open and the tower still fits it.
	var order: Array = []
	var committed: String = _tray_order.get(tray.eid, "")
	# Starved (the next layer hasn't been gettable for a while): let the crew pick again.
	if float(_tray_starve.get(tray.eid, 0.0)) > 6.0:
		_tray_starve[tray.eid] = 0.0
		committed = ""
	for o in board:
		if o.has("name") and o.name == committed:
			var full := full_of(o)
			if tower.size() <= full.size() and full.slice(0, tower.size()) == tower:
				order = full
	if order.is_empty():
		order = _fit_order(tower, p)
		_tray_order[tray.eid] = ""
		for o in board:
			if o.has("name") and full_of(o) == order:
				_tray_order[tray.eid] = o.name
	# Work the tray from whichever side of the table you're on (the back faces the belt).
	var tray_front: Vector3 = tray.global_position + Vector3(0, 0, 1.0 if p.global_position.z > tray.global_position.z - 0.2 else -1.0)
	if tray.global_position.distance_to(_slot_pos(team, int(tray.data.slot), trays[team].size())) > 1.5 and int(tray.get_meta("grabbers", 0)) == 0:
		tray_front = tray.global_position + (p.global_position - tray.global_position).normalized() * 1.0
	# Wrong layer on top: knock it off.
	if order.is_empty() and not tower.is_empty():
		bm.want = "swipe"
		if held != null and held != tray:
			return {"m": Vector2.ZERO, "b": 0}
		if held == tray:
			return {"m": Vector2.ZERO, "b": 0}
		var d := _flat(tray.global_position - p.global_position)
		if d.length() < 1.15:
			return _aim_at(p, tray.global_position, 8)
		return _walk(p, bm, t, tray_front, 0.15)
	var complete: bool = not order.is_empty() and tower.size() == order.size()
	var remaining: Array = order.slice(tower.size())
	# Roles on a tray (bots only): 0 = chef (fetches the layers in order), 1 = griller (keeps patties
	# cooking and brings them over), more = extra hands. A lone bot does both jobs.
	var role := _crew_role(pid, tray)
	var solo := _crew_size(pid, tray) < 2
	var next: String = order[tower.size()] if not complete else ""
	# ---- holding something
	if held != null:
		var hk := _jkind(held)
		if held == tray:
			if not complete:
				return {"m": Vector2.ZERO, "b": 0}
			bm.want = "serve"
			var win := Vector3(s * (WIN_X - 1.05), 1, WIN_Z)
			var r := _walk(p, bm, t, win, 0.0, Vector3(s, 0.05, 0))
			r.b = int(r.b) | 2
			return r
		if hk == "raw":
			bm.want = "patty"
			var spot := _grill_spot(team)
			var ph: Vector3 = held.global_position
			var at_spot := _flat(p.global_position - spot).length() < 0.6
			if not at_spot:
				bm.spot_t = t
			if at_spot and (in_box(ph, GRATE_LO + Vector3(0.12, -1, 0.1), GRATE_HI + Vector3(-0.12, 1, -0.1)) or t - float(bm.get("spot_t", t)) > 1.5):
				return {"m": Vector2.ZERO, "b": 0, "a": Vector3(-s, 0, 0)}
			var r := _walk(p, bm, t, spot, 0.1, Vector3(-s, 0, 0))
			r.b = int(r.b) | 2
			return r
		if hk == "burnt":
			bm.want = "throw"
			var tgt = null
			var td := 6.0
			for q in players():
				if team_of(q.peer_id) != team:
					var d: float = q.global_position.distance_to(p.global_position)
					if d < td:
						td = d
						tgt = q
			if tgt != null:
				var r := _aim_at(p, tgt.global_position + Vector3.UP * 0.5, 4)
				r.b = int(r.b) | 2
				return r
			return {"m": Vector2.ZERO, "b": 0}
		if hk == next:
			bm.want = hk
			var top := _top_point(tray)
			var ph: Vector3 = held.global_position
			if _flat(ph - top).length() < SNAP_R - 0.05 and ph.y - top.y > SNAP_LO and ph.y - top.y < SNAP_HI:
				var r := _aim_at(p, tray.global_position, 8 | 2)
				return r
			var r := _walk(p, bm, t, tray_front, 0.1, (tray.global_position - p.global_position) * Vector3(1, 0, 1))
			r.b = int(r.b) | 2
			return r
		if remaining.has(hk) and t - float(bm.hold_t) < 14.0:
			bm.want = hk   # a layer for later: hold it by the tray until it's its turn
			var out: Vector3 = (tray_front - tray.global_position).normalized()
			var r := _walk(p, bm, t, tray_front + out * 1.4, 0.3, -out)
			r.b = int(r.b) | 2
			return r
		# Grabbed the wrong thing: toss it away from the tray (so it isn't grabbed again); after a few misses
		# pick another target.
		bm.tries = int(bm.tries) + 30
		var away := _flat(p.global_position - tray.global_position)
		if away.length() < 0.1:
			away = Vector2(-s, 0)
		away = away.normalized()
		return {"m": Vector2.ZERO, "a": Vector3(away.x, 0.2, away.y).normalized(), "b": 2 | 4}
	bm.hold_t = t
	# ---- empty hands
	if complete:
		bm.want = "serve"
		# Pick it up from the window side, so the carry doesn't sweep the tower across the table.
		var front: Vector3 = tray.global_position + Vector3(0, 0, 1.0)
		var d := _flat(tray.global_position - p.global_position)
		if d.length() < 1.15 and p.global_position.z > tray.global_position.z + 0.3:
			return _aim_at(p, tray.global_position, 2)
		return _walk(p, bm, t, front, 0.1)
	# Patties this bot put on the grill (cooking) or has ready (cooked, loose): its own first.
	var cooking := 0
	var ready := 0
	for id in ings:
		var e = _ent(id)
		if e == null or _kind(e) != "patty" or e.has_meta("on_tray") or int(e.get_meta("placed_by", e.get_meta("last_toucher", 0))) != pid:
			continue
		if _stage(e) == 0 and _over_grill(e):
			cooking += 1
		elif _stage(e) == 1:
			ready += 1
	# Griller: a cooked patty is needed (now or later) -> take one off the grill (yours first); keep
	# enough cooking for this burger and the next.
	if role == 1 or (solo and next == "patty"):
		if remaining.has("patty"):
			var cp = _nearest_ing(p, "patty", 1, bm, false, pid)
			if cp == null:
				cp = _nearest_ing(p, "patty", 1, bm)
			if cp != null:
				bm.want = "patty"
				return _fetch(p, bm, t, cp)
		if cooking + ready < remaining.count("patty") + (1 if role == 1 else 0):
			var rp = _nearest_ing(p, "patty", 0, bm, true)
			if rp != null:
				bm.want = "raw"
				return _fetch(p, bm, t, rp)
		if role == 1 or next == "patty":
			bm.want = "wait"
			return _walk(p, bm, t, _grill_spot(team), 0.4, Vector3(-s, 0, 0))
	# Chef (and extra hands): the next layer. While the griller brings the patty, get the layer after it.
	if next == "patty" and not solo:
		for k in remaining.slice(1):
			if k == "patty":
				break
			var later = _nearest_ing(p, k, -1, bm)
			if later != null:
				bm.want = k
				return _fetch(p, bm, t, later)
			break
	if next == "" or (next == "patty" and not solo):
		bm.want = "wait"
		var out: Vector3 = (tray_front - tray.global_position).normalized()
		return _walk(p, bm, t, tray_front + out * 0.6 + Vector3(-s * (1.4 if role % 2 == 0 else -1.4), 0, 0), 0.4)
	var tgt = _nearest_ing(p, next, 1 if next == "patty" else -1, bm)
	_tray_starve[tray.eid] = 0.0 if tgt != null else float(_tray_starve.get(tray.eid, 0.0)) + 1.0 / 60.0
	if tgt != null:
		bm.want = next
		return _fetch(p, bm, t, tgt)
	bm.want = "wait"
	return _walk(p, bm, t, Vector3(s * BELT_X + (0.6 if role >= 2 else 0.0) * -s, 1, -2.4), 0.3, Vector3(0, 0, -1))


func _flat(v: Vector3) -> Vector2:
	return Vector2(v.x, v.z)


func _grill_spot(team: int) -> Vector3:
	var s := side(team)
	var spots := [-0.38, 0.0, 0.38]
	for z in spots:
		var free := true
		for id in ings:
			var e = _ent(id)
			if e != null and _kind(e) == "patty" and _on_grill(e) and Vector2(e.global_position.x - s * 1.25, e.global_position.z - z).length() < 0.4:
				free = false
				break
		if free:
			return Vector3(s * 2.0, 1, z)
	return Vector3(s * 2.0, 1, 0.38)


func _nearest_ing(p, kind: String, stage: int, bm: Dictionary, own_belt := false, mine := 0):
	var best = null
	var bd := 1e9
	var team := team_of(p.peer_id)
	for id in ings:
		var e = _ent(id)
		if e == null or e.has_meta("on_tray") or int(e.get_meta("grabbers", 0)) > 0 or _kind(e) != kind:
			continue
		if stage >= 0 and _stage(e) != stage:
			continue
		if float(bm.ban.get(id, -1.0)) > clock:
			continue
		var pos: Vector3 = e.global_position
		if pos.y < -0.5 or absf(pos.x) > 14.6 or absf(pos.z) > 9.6:
			continue
		if stage == 0 and _over_grill(e):
			continue   # already cooking (or dropping onto the grate)
		if own_belt and int(e.get_meta("from", -1)) != team:
			continue
		if mine != 0 and int(e.get_meta("placed_by", e.get_meta("last_toucher", 0))) != mine:
			continue
		var d: float = pos.distance_to(p.global_position)
		var on_belt: bool = pos.y > 0.8 and absf(absf(pos.x) - BELT_X) < 0.6 and pos.z < -2.8
		if on_belt and (pos.z < -4.2 or pos.x * side(team) < 0.0):
			continue   # wait for it at the end of your own line
		if pos.x * side(team) < 0.0 and d > 4.0:
			continue   # loose on the other team's side: only when it's right there
		if d < bd:
			bd = d
			best = e
	return best


func _fetch(p, bm: Dictionary, t: float, e) -> Dictionary:
	if bm.goal != e.eid:
		bm.goal = e.eid
		bm.tries = 0
	var to := _flat(e.global_position - p.global_position)
	var slow: bool = _flat(p.linear_velocity).length() < 0.4
	if to.length() < 0.8 or (to.length() < 1.3 and slow and t - float(bm.get("near_t", t)) > 0.4):
		var r := _aim_at(p, e.global_position, 2)
		# Bots aim as precisely as a player with a camera: take exactly the item they're reaching for.
		if p.grab_target == null and not p.grab_lock and p.knocked <= 0.0 and e.global_position.distance_to(p.global_position) < 1.6:
			p._grab(e)
			p.grab_mode = 2   # bots hold by the button (the overhaul's _grab keeps it if grab wasn't down last tick)
		bm.tries = int(bm.tries) + 1
		if int(bm.tries) > 90:
			bm.ban[e.eid] = clock + 6.0
			bm.tries = 0
		return r
	if to.length() >= 1.3:
		bm.near_t = t
	return _walk(p, bm, t, e.global_position, 0.0)


func _aim_at(p, at: Vector3, b: int) -> Dictionary:
	var to: Vector3 = at - (p.global_position + Vector3.UP * 0.4)
	var f := _flat(to)
	var a := Vector3(f.x, 0, f.y).normalized()
	if b & 4:
		a = Vector3(f.x, clampf(to.y * 0.1, -0.2, 0.3), f.y).normalized()
	return {"m": Vector2.ZERO, "a": a, "b": b}


func _walk(p, bm: Dictionary, t: float, to: Vector3, stop: float, face := Vector3.ZERO) -> Dictionary:
	var pos: Vector3 = p.global_position
	var way := _nav(pos, to)
	var d := _flat(way - pos)
	var m := Vector2.ZERO
	if d.length() > stop or way != to:
		m = d.normalized() * minf(1.0, maxf(d.length() * 1.5, 0.35))
	# Bumped into something for a while: sidestep.
	if t - float(bm.pos_t) > 1.0:
		var moved: float = _flat(pos - bm.pos).length()
		bm.pos = pos
		bm.pos_t = t
		if moved < 0.25 and m.length() > 0.3:
			bm.side_t = t + 0.6
			bm.side_dir = 1.0 if randf() < 0.5 else -1.0
	if t < float(bm.side_t):
		m = (m.rotated(PI * 0.5 * float(bm.get("side_dir", 1.0))) + m * 0.3).limit_length(1.0)
	var a := Vector3(m.x, 0, m.y).normalized() if m.length() > 0.05 else (p.aim_flat as Vector3)
	if face != Vector3.ZERO:
		a = face.normalized()
	var b := 0
	if p.grab_target == null and d.length() > 4.0:
		b |= 16
	return {"m": m, "a": a, "b": b}


# ------------------------------------------------------------------ labs

var _ls := ""        # lab step
var _lt := 0.0       # time in step
var _lx := {}        # lab scratch


func _lab_log(txt: String) -> void:
	if Net.lab != "" and OS.get_environment("COOKOUT_LOG") != "":
		print("  log: ", txt)


func _lab_go(step: String) -> void:
	_ls = step
	_lt = 0.0


func _lab_tower(t: int, slot: int, kinds: Array) -> Node3D:
	var tray = _ent(trays[t][slot])
	for k in kinds:
		var stage := 1
		var kk: String = k
		if k == "raw":
			kk = "patty"
			stage = 0
		elif k == "burnt":
			kk = "patty"
			stage = 2
		var e := spawn_ing(kk, tray.global_position + Vector3.UP * 2.0, stage)
		snap(tray, e, 0)
	return tray


## Moves a whole tower (tray + layers) rigidly to a new place.
func _move_tower(tray, xf: Transform3D, vel := Vector3.ZERO) -> void:
	var delta: Transform3D = xf * tray.global_transform.affine_inverse()
	var bodies: Array = [tray]
	for id in stacks.get(tray.eid, []):
		var e = _ent(id)
		if e != null:
			bodies.append(e)
	for b in bodies:
		b.global_transform = delta * b.global_transform
		b.linear_velocity = vel
		b.angular_velocity = Vector3.ZERO
		b.last_v = vel


func _set_board(names: Array) -> void:
	var b: Array = []
	for n in names:
		for tier in TIERS:
			for o in tier:
				if o[0] == n:
					b.append({"name": o[0], "mid": o[1], "born": clock + b.size() * 0.01})
	boards = [b, b.duplicate(true)]
	_use_board(0)
	_board_dirty = true


func _host():
	return game.players_by_peer.get(1)


func _lab_tick(dt: float) -> void:
	_lt += dt
	match Net.lab:
		"cookout_judge":
			_lab_judge()
		"cookout_window":
			_lab_window(dt)
		"cookout_grill":
			_lab_grill(dt)
		"cookout_topple":
			_lab_topple(dt)
		"cookout_bots":
			_lab_bots_tick(dt)
		"cookout_crowd":
			_lab_crowd(dt)
		"cookout_hands":
			_lab_hands(dt)
		"cookout_rules":
			_lab_rules()


func _expect(key: String, got, want) -> void:
	lab_m[key] = got if str(got) == str(want) else "FAIL: got %s, want %s" % [str(got), str(want)]


func _lab_judge() -> void:
	if _ls != "":
		return
	_ls = "done"
	_set_board(["CHEESY", "GREEN ONE", "PLAIN"])
	# A real snapped tower, read back the way the window reads it.
	var tray := _lab_tower(0, 0, ["bun_b", "patty", "cheese", "bun_t"])
	var read := tower_kinds(tray)
	_expect("snapped_tower", ",".join(PackedStringArray(read)), "bun_b,patty,cheese,bun_t")
	_expect("stacked_nograb", tray.state == 4 and _ent(stacks[tray.eid][0]).get_meta("nograb", false), true)
	_expect("perfect_cheesy", judge_kinds(read).pts, 2)
	_expect("green_one_reversed", judge_kinds(["bun_b", "patty", "lettuce", "bun_t"]).pts, 1)
	_expect("raw_patty", judge_kinds(["bun_b", "raw", "bun_t"]).res, "poison")
	_expect("burnt_patty", judge_kinds(["bun_b", "burnt", "bun_t"]).res, "burnt")
	_expect("no_top_bun", judge_kinds(["bun_b", "patty", "cheese"]).res, "none")
	_expect("extra_pickle", judge_kinds(["bun_b", "patty", "cheese", "pickle", "bun_t"]).res, "none")
	_expect("empty", judge_kinds([]).res, "empty")
	_expect("plain", judge_kinds(["bun_b", "patty", "bun_t"]).pts, 2)
	_expect("buns_swapped", judge_kinds(["bun_t", "patty", "bun_b"]).res, "none")
	lab_report()


func _lab_window(dt: float) -> void:
	var h = _host()
	if h == null:
		return
	var hatch := Vector3(-WIN_X, 1.35, WIN_Z)
	match _ls:
		"":
			_set_board(["CHEESY", "PLAIN", "RED ONE"])
			# (a) carried: the host grabs a RED tower off the table and walks it into the RED hatch.
			_lab_tower(0, 0, ["bun_b", "patty", "cheese", "bun_t"])
			respawn(h, Vector3(-TABLE_X, 1.0, TABLE_Z + 1.05))
			_lab_go("a_grab")
		"a_grab":
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 2 if _lt > 0.3 else 0}
			if _lt > 0.8:
				_lx.a_held = h.grab_target != null and _kind(h.grab_target) == "tray"
				_lab_go("a_walk")
		"a_walk":
			var to := _flat(Vector3(-WIN_X + 1.05, 0, WIN_Z) - h.global_position)
			game.inputs[1] = {"m": to.normalized() if to.length() > 0.1 else Vector2.ZERO, "a": _lab_turn(Vector3(-1, 0, 0), dt), "b": 2}
			if team_pts[0] > 0 or _lt > 8.0:
				_expect("a_carried_red", team_pts[0], 2)
				lab_m["a_time"] = _lt
				_lx.pts0 = team_pts[0]
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				_lab_go("b")
		"b":
			if _lt < 1.5:
				return
			# (b) a BLUE tray slides into the RED hatch: RED scores, it's a theft, the tray goes home.
			respawn(h, Vector3(-10, 1, 8))
			_set_board(["CHEESY", "PLAIN", "RED ONE"])
			var tray := _lab_tower(1, 0, ["bun_b", "patty", "tomato", "bun_t"])
			tray.set_meta("last_toucher", 1)
			_lx.blue_tray = tray.eid
			_move_tower(tray, Transform3D(Basis(), hatch + Vector3(1.3, 0, 0)), Vector3(-2.0, 1.0, 0))
			_lab_go("b_wait")
		"b_wait":
			if _lt > 2.5:
				_expect("b_stolen_red_pts", team_pts[0] - int(_lx.pts0), 2)
				_expect("b_thefts", thefts.get(1, 0), 1)
				var nt = _ent(trays[1][0])
				_expect("b_blue_tray_home", nt != null and nt.eid != _lx.blue_tray and nt.global_position.distance_to(_slot_pos(1, 0, 1)) < 0.5, true)
				_lx.pts0 = team_pts[0]
				# (c) an empty tray in the hatch does nothing.
				var tray = _ent(trays[0][0])
				_lx.empty_tray = tray.eid
				_move_tower(tray, Transform3D(Basis(), hatch))
				_lab_go("c_wait")
		"c_wait":
			if _lt > 1.0:
				_expect("c_empty_nothing", team_pts[0] - int(_lx.pts0) == 0 and _ent(_lx.empty_tray) != null, true)
				# Put it back and build a perfect PLAIN on it for the throw.
				var tray = _ent(_lx.empty_tray)
				_move_tower(tray, Transform3D(Basis(), _slot_pos(0, 0, 1)))
				_lab_tower(0, 0, ["bun_b", "patty", "bun_t"])
				respawn(h, Vector3(-TABLE_X, 1.0, TABLE_Z + 1.05))
				_lab_go("d_grab")
		"d_grab":
			_lx.yaw = PI
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 2 if _lt > 0.3 else 0}
			if _lt > 0.8:
				_lab_go("d_walk")
		"d_walk":
			# (d) carry it to 4 m from the window, then throw it in with {slap}.
			var spot := Vector3(-WIN_X + 4.0, 0, WIN_Z)
			var to := _flat(spot - h.global_position)
			game.inputs[1] = {"m": to.normalized() * minf(1.0, to.length()) if to.length() > 0.1 else Vector2.ZERO, "a": _lab_turn(Vector3(-1, 0, 0), dt), "b": 2}
			if to.length() < 0.15 or _lt > 6.0:
				_lab_go("d_throw")
		"d_throw":
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(-1, float(_lx.get("aim_y", 0.15)), 0).normalized(), "b": 2 | (4 if _lt > 0.4 else 0)}
			if _lt > 0.5:
				game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
				_lab_go("d_fly")
		"d_fly":
			game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
			var tray = _ent(trays[0][0])
			if tray != null:
				lab_m["d_tray_peak_y"] = maxf(float(lab_m.get("d_tray_peak_y", 0.0)), tray.global_position.y)
				lab_m["d_tray_x"] = tray.global_position.x
			if team_pts[0] > int(_lx.pts0) or _lt > 3.0:
				_expect("d_thrown_scored", team_pts[0] - int(_lx.pts0), 2)
				_expect("d_alleyoop", alleyoops.get(1, 0), 1)
				_lx.pts0 = team_pts[0]
				_lab_go("e")
		"e":
			if _lt < 1.2:
				return
			# (e) a tower with a raw patty is rejected and thrown back into the yard.
			var tray = _ent(trays[0][0])
			if tray == null:
				return
			_lab_tower(0, 0, ["bun_b", "raw", "bun_t"])
			_lx.rej_ids = stacks[tray.eid].duplicate()
			_lx.rej_tray = tray.eid
			_move_tower(tray, Transform3D(Basis(), hatch + Vector3(1.0, 0, 0)), Vector3(-2.0, 0.8, 0))
			_lab_go("e_wait")
		"e_wait":
			if _lt > 2.5:
				_expect("e_reject_pts", team_pts[0] - int(_lx.pts0), 0)
				var ok := true
				for id in _lx.rej_ids + [_lx.rej_tray]:
					var e = _ent(id)
					if e == null or e.global_position.x < -14.0:
						ok = false
				_expect("e_back_in_yard", ok, true)
				_expect("e_rejects", rejects[0], 1)
				lab_report()


func _lab_grill(dt: float) -> void:
	var h = _host()
	if h == null:
		return
	match _ls:
		"":
			for k in 3:
				var e := spawn_ing("patty", Vector3(-0.9 + k * 0.9, 1.0, 0.0), 0, 0)
				_lx["p%d" % k] = e.eid
			_lx.p0_from = 0
			respawn(h, Vector3(-2.0, 1.0, 0.45))
			var held := spawn_ing("patty", Vector3(-1.25, 1.25, 0.45), 0, 1)
			held.gravity_scale = 0.0
			_lx.held = held.eid
			_lx.t0 = clock
			_lab_go("cook")
		"cook":
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(1, 0, 0), "b": 2}
			var hp = _ent(_lx.held)
			if hp != null and int(hp.get_meta("grabbers", 0)) > 0:
				hp.gravity_scale = 1.0
			# Follow patty 0 through its swaps (find the patty at its spot).
			var p0 = _patty_near(Vector3(-0.9, 1.0, 0.0))
			if p0 != null:
				var st := _stage(p0)
				if st >= 1 and not _lx.has("cooked_at"):
					_lx.cooked_at = clock - float(_lx.t0)
					_lx.cook_from = int(p0.get_meta("from", -1))
					_lx.cook_heat = float(cook.get(p0.eid, 0.0))
				if st >= 2 and not _lx.has("burnt_at"):
					_lx.burnt_at = clock - float(_lx.t0)
					_lx.burnt_splat = p0.data.get("splat", false)
			if _lx.has("burnt_at") or clock - float(_lx.t0) > 16.0:
				var ca := float(_lx.get("cooked_at", -1.0))
				var ba := float(_lx.get("burnt_at", -1.0))
				lab_m["cooked_at"] = ca if absf(ca - COOK_T) <= 0.25 else "FAIL: %.2f" % ca
				lab_m["burnt_at"] = ba if absf(ba - COOK_T - BURN_T) <= 0.25 else "FAIL: %.2f" % ba
				_expect("swap_keeps_from", _lx.get("cook_from", -9), 0)
				lab_m["swap_keeps_heat"] = true if float(_lx.get("cook_heat", 0.0)) >= COOK_T - 0.05 else "FAIL: %s" % str(_lx.get("cook_heat"))
				_expect("burnt_is_puck", _lx.get("burnt_splat", false), true)
				var hp2 = _ent(_lx.held)
				_expect("held_still_raw", hp2 != null and _stage(hp2) == 0 and h.grab_target == hp2, true)
				lab_m["patties_on_grill"] = _count_grill()
				lab_report()


func _patty_near(at: Vector3):
	for id in ings:
		var e = _ent(id)
		if e != null and _kind(e) == "patty" and int(e.get_meta("grabbers", 0)) == 0 and e.global_position.distance_to(at) < 0.35:
			return e   # (not the held one: the new carry holds it close to patty 0)
	return null


func _count_grill() -> int:
	var n := 0
	for id in ings:
		var e = _ent(id)
		if e != null and _kind(e) == "patty" and _on_grill(e) and int(e.get_meta("grabbers", 0)) == 0:
			n += 1
	return n


const SIX := ["bun_b", "patty", "cheese", "lettuce", "tomato", "bun_t"]


func _lab_topple(dt: float) -> void:
	var h = _host()
	if h == null:
		return
	# The three bots stand aside (Bot1, on BLUE, is the one who slaps).
	for pid in _bots:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	# So does the host when a step doesn't drive it (round_mode would play it with bot_input, and since
	# the team plan it is on RED, the tray under test: it went and restacked the dropped tower).
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	var tray = _ent(trays[0][0]) if not trays[0].is_empty() else null
	match _ls:
		"":
			if _lt < 0.2:
				return
			for pid in _bots:
				var bp = game.players_by_peer.get(pid)
				if bp != null:
					respawn(bp, Vector3(6 + pid - 900, 1, 8))
			_lab_tower(0, 0, SIX)
			respawn(h, Vector3(-TABLE_X, 1.0, TABLE_Z + 1.05))
			_lab_go("a_grab")
		"a_grab":
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 2 if _lt > 0.3 else 0}
			if _lt > 1.0:
				_lx.max_lean_a = 0.0
				lab_m["max_lean"] = 0.0
				_lab_go("a_carry")
		"a_carry":
			# Carry it 10 m at full speed with two 90 deg turns: from facing the table, turn to +x and walk
			# 5 m, turn to +z and walk 5 m.
			var legs := [[Vector2(1, 0), 5.0 / 3.85], [Vector2(0, 1), 5.0 / 3.85]]
			var tt := _lt
			var mv := Vector2.ZERO
			for leg in legs:
				if tt < leg[1]:
					mv = leg[0]
					break
				tt -= leg[1]
			if mv == Vector2.ZERO:
				game.inputs[1] = {"m": Vector2.ZERO, "a": h.aim_flat, "b": 2}
				if _lt > 3.5:
					_expect("a_carry_survives", stacks.get(tray.eid, []).size() if tray != null else -1, 6)
					lab_m["a_max_lean"] = lab_m.get("max_lean", 0.0)
					lab_m["a_max_dv"] = lab_m.get("max_dv", 0.0)
					_lab_go("d_back")
				return
			# Face where you walk (the camera swings round at ~4 rad/s, like a player turning).
			game.inputs[1] = {"m": mv, "a": _lab_turn(Vector3(mv.x, 0, mv.y), dt), "b": 2}
		"d_back":
			# (d) set it back down on the table from carry height.
			# Turn round on the spot first (+z to -z, two 90 deg turns), then walk back to the table.
			var spot := Vector3(-TABLE_X, 0, TABLE_Z + 1.05)
			var to := _flat(spot - h.global_position)
			var face := Vector3(-1, 0, 0) if _lt < 1.0 else Vector3(0, 0, -1)
			var cur := _lab_turn(face, dt)
			var go := _lt > 1.6
			game.inputs[1] = {"m": to.normalized() * minf(1.0, to.length() * 1.5) if go and to.length() > 0.08 else Vector2.ZERO, "a": cur, "b": 2}
			if (to.length() < 0.12 and _lt > 3.0) or _lt > 9.0:
				lab_m["max_dv"] = 0.0
				_lab_go("d_drop")
		"d_drop":
			game.inputs[1] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 0}
			if _lt > 1.5:
				_expect("d_set_down_survives", stacks.get(tray.eid, []).size() if tray != null else -1, 6)
				lab_m["d_max_dv"] = lab_m.get("max_dv", 0.0)
				var bp = game.players_by_peer.get(901)
				respawn(h, Vector3(-TABLE_X - 2.5, 1, TABLE_Z + 2.5))
				respawn(bp, Vector3(tray.global_position.x, 1.0, TABLE_Z + 1.05))
				_lab_go("b_slap")
		"b_slap":
			# (b) a bot slaps the tower.
			game.inputs[901] = {"m": Vector2.ZERO, "a": Vector3(0, 0, -1), "b": 4 if (_lt > 0.4 and _lt < 0.45) else 0}
			if _lt > 1.5:
				_expect("b_slap_topples", stacks.get(tray.eid, []).size() < 6, true)
				lab_m["b_left"] = stacks.get(tray.eid, []).size()
				lab_m["b_topple_dv"] = lab_m.get("topple_dv", 0.0)
				_lab_go("c_build")
		"c_build":
			if _lt < 1.0:
				return
			# (c) a full tower dropped from 1.5 m onto the grass.
			topple(tray, 0)
			for id in ings.keys():
				_poof_ing(id)
			_lab_tower(0, 0, SIX)
			_move_tower(tray, Transform3D(Basis(), Vector3(-6, 1.5, -3)))
			_lab_go("c_fall")
		"c_fall":
			if _lt > 2.0:
				_expect("c_drop_topples_all", stacks.get(tray.eid, []).size(), 0)
				lab_m["c_topple_dv"] = lab_m.get("topple_dv", 0.0)
				lab_report()


const LAB_TURN := 3.0


## Turns the lab host's aim toward `want` at a human-ish pace.
func _lab_turn(want: Vector3, dt: float) -> Vector3:
	var yaw: float = _lx.get("yaw", PI)
	var ty := atan2(want.x, want.z)
	yaw += clampf(wrapf(ty - yaw, -PI, PI), -LAB_TURN * dt, LAB_TURN * dt)
	_lx.yaw = yaw
	return Vector3(sin(yaw), 0, cos(yaw))


func _lab_bots_tick(dt: float) -> void:
	lab_m["max_ing"] = maxi(int(lab_m.get("max_ing", 0)), ings.size())
	if int(clock * 60) % 60 == 0:
		for q in players():
			var bm: Dictionary = _bm.get(q.peer_id, {})
			var tr = _bot_tray(q.peer_id)
			_lab_log("%.0f %d T%d want %s held %s at %s tower %s" % [clock, q.peer_id, team_of(q.peer_id), str(bm.get("want", "")), _jkind(q.grab_target) if is_instance_valid(q.grab_target) else "-", str(q.global_position.snappedf(0.1)), str(tower_kinds(tr)) if tr else "none"])
	if round_left > dt * 1.5:
		return
	var tw := timeout_winners()
	lab_m["burgers"] = burgers.duplicate()
	lab_m["points"] = team_pts.duplicate()
	lab_m["topples"] = topples.duplicate()
	lab_m["rejects"] = rejects.duplicate()
	lab_m["stuck_resets"] = bot_resets.duplicate()
	lab_m["round_winner"] = TEAM_NAMES[team_of(tw[0])] if not tw.is_empty() else "FAIL: no winner"
	lab_m["burnt"] = burnt.values().reduce(func(a, b): return a + b, 0)
	lab_m.erase("max_dv")
	lab_m.erase("max_lean")
	lab_m.erase("topple_dv")
	if burgers[0] < 1 or burgers[1] < 1:
		lab_m["result"] = "FAIL: each team must serve a burger"
	else:
		lab_m["result"] = "ok"
	lab_report()


const CROWD_T := 60.0   # the design said 40 s; 6v6 bots need ~45 s for a first burger


func _lab_crowd(dt: float) -> void:
	lab_m["max_ing"] = maxi(int(lab_m.get("max_ing", 0)), ings.size())
	if int(clock * 60) % 300 == 0:
		for t in 2:
			for id in trays[t]:
				var tr = _ent(id)
				if tr != null:
					_lab_log("%.0f %s tray %d: %s order %s crew %s" % [clock, TEAM_NAMES[t], int(tr.data.slot), str(tower_kinds(tr)), _tray_order.get(tr.eid, "?"), str(_crew(_crew_any(tr), tr))])
	lab_m["max_physics_ms"] = maxf(float(lab_m.get("max_physics_ms", 0.0)), Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0)
	if clock < CROWD_T:
		return
	lab_m["players"] = players().size()
	lab_m["teams"] = [team_players(0).size(), team_players(1).size()]
	lab_m["trays"] = [trays[0].size(), trays[1].size()]
	lab_m["orders"] = board.size()
	lab_m["burgers"] = burgers.duplicate()
	lab_m["stuck_resets"] = bot_resets.duplicate()
	lab_m.erase("max_dv")
	lab_m.erase("max_lean")
	lab_m.erase("topple_dv")
	var bad: Array = []
	if int(lab_m.max_ing) > MAX_ING:
		bad.append("too many ingredients")
	if float(lab_m.max_tick_ms) > 30.0:
		bad.append("slow mode tick")
	if burgers[0] + burgers[1] < 1:
		bad.append("no burger served")
	lab_m["result"] = "ok" if bad.is_empty() else "FAIL: " + ", ".join(PackedStringArray(bad))
	lab_report()


## Real-player hands (input with an "r" stick, so the tap-to-keep grab, the ghost and wind-up throws):
## (a) tap-grab a tower and carry it, (b) tap again to set it down on the table with the ghost,
## (c) tap-grab a cheese and ghost-place it on the tower = stacked, (d) ghost-place a raw patty on the
## grill, (e) carry the tower to 4 m from the window and wind up a throw into it.
func _pin(m: Vector2, a: Vector3, b: int) -> Dictionary:
	return {"m": m, "r": Vector2.ZERO, "a": a.normalized(), "b": b}


func _look_at(h, at: Vector3) -> Vector3:
	return at - (h.global_position + Vector3.UP * 0.5)


func _lab_hands(dt: float) -> void:
	var h = _host()
	if h == null:
		return
	var tray = _ent(trays[0][0])
	match _ls:
		"":
			_set_board(["CHEESY", "PLAIN", "RED ONE"])
			_lab_tower(0, 0, ["bun_b", "patty"])
			respawn(h, Vector3(-TABLE_X, 1.0, TABLE_Z + 1.6))
			_lab_go("a_tap")
		"a_tap":
			# Tap grab (0.1 s) looking at the tray from 1.6 m.
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, tray.global_position), 2 if _lt > 0.2 and _lt < 0.3 else 0)
			if _lt > 0.9:
				_expect("a_kept", h.grab_target == tray and h.grab_mode == 3, true)
				_lab_go("a_walk")
		"a_walk":
			# Walk away with it, then back to the table (no respawn: that would pull it out of your hands).
			var goal := Vector3(-TABLE_X - 2.5, 0, TABLE_Z + 3.0) if _lt < 2.0 else Vector3(-TABLE_X, 0, TABLE_Z + 1.5)
			var to := _flat(goal - h.global_position)
			game.inputs[1] = _pin(to.normalized() * minf(1.0, to.length() * 1.5) if to.length() > 0.1 else Vector2.ZERO, _lab_turn(Vector3(0, 0, -1), dt), 0)
			if _lt > 4.5:
				_expect("a_carried_layers", stacks[tray.eid].size(), 2)
				_lab_go("b_aim")
		"b_aim":
			# Point at the table and tap: the ghost sets the tower down there.
			var spot := Vector3(-TABLE_X + 0.4, 0.94, TABLE_Z)
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, spot), 2 if _lt > 0.8 and _lt < 0.9 else 0)
			if _lt > 0.8 and h.grab_target == null and not _lx.has("b_at"):
				_lx.b_at = _lt
			if _lt > 2.5:
				_expect("b_placed_on_table", h.grab_target == null and absf(tray.global_position.y - 0.96) < 0.1 \
						and _flat(tray.global_position - Vector3(-TABLE_X, 0, TABLE_Z)).length() < 1.5, true)
				_expect("b_layers_kept", stacks[tray.eid].size(), 2)
				var c := spawn_ing("cheese", h.global_position + h.aim_flat * 0.9 + Vector3.UP * 0.2, 0)
				c.gravity_scale = 0.0
				_lx.cheese = c.eid
				_lab_go("c_tap")
		"c_tap":
			var c = _ent(_lx.cheese)
			if c == null:
				return
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, c.global_position), 2 if _lt > 0.2 and _lt < 0.3 else 0)
			if c.get_meta("grabbers", 0) > 0:
				c.gravity_scale = 1.0
			if _lt > 0.8:
				_lab_go("c_place")
		"c_place":
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, _top_point(tray)), 2 if _lt > 0.6 and _lt < 0.7 else 0)
			if _lt > 1.6:
				_expect("c_stacked_by_ghost", stacks[tray.eid].size(), 3)
				respawn(h, Vector3(-2.3, 1.0, 1.4))
				var pt := spawn_ing("patty", Vector3(-1.5, 1.4, 1.4), 0)
				pt.gravity_scale = 0.0
				_lx.patty = pt.eid
				_lab_go("d_tap")
		"d_tap":
			var pt = _ent(_lx.patty)
			if pt == null:
				return
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, pt.global_position), 2 if _lt > 0.2 and _lt < 0.3 else 0)
			if pt.get_meta("grabbers", 0) > 0:
				pt.gravity_scale = 1.0
			if _lt > 0.8:
				_lab_go("d_place")
		"d_place":
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, Vector3(-0.9, 0.95, 0.2)), 2 if _lt > 0.6 and _lt < 0.7 else 0)
			if _lt > 1.6:
				var pt = _patty_near(Vector3(-0.9, 1.0, 0.2))
				_expect("d_patty_on_grill", pt != null and _on_grill(pt), true)
				_lab_tower(0, 0, ["bun_t"])   # finish a PLAIN for the throw
				respawn(h, Vector3(-TABLE_X, 1.0, TABLE_Z + 1.6))
				_lx.pts0 = team_pts[0]
				_lab_go("e_tap")
		"e_tap":
			game.inputs[1] = _pin(Vector2.ZERO, _look_at(h, tray.global_position), 2 if _lt > 0.2 and _lt < 0.3 else 0)
			if _lt > 0.9:
				_lab_log("e_tap holds %s mode %d tray at %s host %s" % [_kind(h.grab_target) if h.grab_target else "nothing", h.grab_mode, str(tray.global_position.snappedf(0.01)), str(h.global_position.snappedf(0.01))])
				_lab_go("e_walk")
		"e_walk":
			var to := _flat(Vector3(-WIN_X + 4.0, 0, WIN_Z) - h.global_position)
			game.inputs[1] = _pin(to.normalized() * minf(1.0, to.length()) if to.length() > 0.1 else Vector2.ZERO, _lab_turn(Vector3(-1, 0, 0), dt), 0)
			if to.length() < 0.15 or _lt > 6.0:
				_lab_go("e_wind")
		"e_wind":
			# Wind up (hold {slap}) for the charge the arc says lands in the hatch, then let go.
			game.inputs[1] = _pin(Vector2.ZERO, Vector3(-1, 0, 0), 0)
			if _lt < 0.1:
				return
			if not _lx.has("e_c"):
				var best := 0.0
				var be := 1e9
				for ci in 21:
					var cc := ci / 20.0
					var land: Vector3 = h.throw_landing(tray.global_position, h.throw_velocity(cc, tray), tray)
					var e := _flat(land - Vector3(-WIN_X, 0, WIN_Z)).length() + absf(land.y - 1.2)
					if e < be:
						be = e
						best = cc
				_lx.e_c = best
			var hold_t: float = float(_lx.e_c) * 0.6   # player.gd CHARGE_T
			game.inputs[1] = _pin(Vector2.ZERO, Vector3(-1, 0, 0), 4 if _lt > 0.15 and _lt < 0.15 + hold_t + 0.03 else 0)
			if _lt > 0.4 + hold_t:
				_lab_go("e_fly")
		"e_fly":
			game.inputs[1] = _pin(Vector2.ZERO, Vector3(-1, 0, 0), 0)
			if tray != null:
				lab_m["e_tray_x"] = snappedf(tray.global_position.x, 0.01)
			if team_pts[0] > int(_lx.pts0) or _lt > 3.0:
				_expect("e_thrown_scored", team_pts[0] - int(_lx.pts0), 2)
				lab_m["e_charge"] = snappedf(float(_lx.e_c), 0.01)
				lab_report()


## cookout_rules (review 3.27): (a) serving at RED's window takes the order off RED's board only (one board
## per team); (b) a slap from your own team leaves your tower standing, an enemy slap topples it; (c) a burnt
## patty left on the grill is gone after BURNT_LIFE; (d) the card's points are PTS_PERFECT / PTS_SLOPPY;
## (e) the lab bot was seated on the other team (no 2 v 0 / 3 v 1 lab teams).
func _lab_rules() -> void:
	var h = _host()
	if h == null:
		return
	for pid in _bots:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	match _ls:
		"":
			if _lt < 0.3:
				return
			lab_m["teams"] = [team_ids(0).size(), team_ids(1).size()]
			if lab_m.teams[0] != lab_m.teams[1]:
				lab_m["result"] = "FAIL: lab teams uneven"
			_set_board(["CHEESY", "PLAIN", "RED ONE"])
			var tr := _lab_tower(0, 0, ["bun_b", "patty", "bun_t"])
			var r := serve(tr, 0)
			lab_m["a_pts"] = int(r.pts)
			lab_m["a_red_slot_wait"] = boards[0][1].has("wait")
			lab_m["a_blue_still_plain"] = str(boards[1][1].get("name", "")) == "PLAIN"
			if int(r.pts) != PTS_PERFECT or not lab_m.a_red_slot_wait or not lab_m.a_blue_still_plain:
				lab_m["result"] = "FAIL: boards aren't per team"
			_lab_go("b_own")
		"b_own":
			if _lt < TRAY_RESPAWN + 0.3:
				return
			var tr = _ent(trays[0][0]) if not trays[0].is_empty() else null
			if tr == null:
				return
			if stacks[tr.eid].is_empty():
				_lab_tower(0, 0, SIX)
			respawn(h, Vector3(tr.global_position.x, 1.0, tr.global_position.z + 1.0))
			h.aim_flat = Vector3(0, 0, -1)
			_lx["slap_at"] = 0.3
			_lab_go("b_own_slap")
		"b_own_slap":
			var tr = _ent(trays[0][0])
			if _lt > 0.3 and not _lx.has("own_done"):
				_lx["own_done"] = true
				_slap_towers(h)
			if _lt > 0.8:
				lab_m["b_own_slap_left"] = stacks[tr.eid].size()
				var bp = game.players_by_peer.get(_bots[0])
				lab_m["b_bot_team"] = team_of(_bots[0])
				respawn(bp, Vector3(tr.global_position.x, 1.0, tr.global_position.z + 1.0))
				bp.aim_flat = Vector3(0, 0, -1)
				respawn(h, Vector3(-TABLE_X - 2.5, 1, TABLE_Z + 2.5))
				_lab_go("b_enemy_slap")
		"b_enemy_slap":
			var tr = _ent(trays[0][0])
			if _lt > 0.3 and not _lx.has("enemy_done"):
				_lx["enemy_done"] = true
				_slap_towers(game.players_by_peer.get(_bots[0]))
			if _lt > 0.8:
				lab_m["b_enemy_slap_left"] = stacks[tr.eid].size()
				if int(lab_m.b_own_slap_left) < SIX.size() or int(lab_m.b_enemy_slap_left) >= SIX.size():
					lab_m["result"] = "FAIL: slap topple rule"
				var e := spawn_ing("patty", Vector3(0.5, 1.05, 0.0), 2)
				cook[e.eid] = COOK_T + BURN_T
				_lx["burnt_id"] = e.eid
				_lab_go("c_burnt")
		"c_burnt":
			var id: int = _lx.burnt_id
			if _lt > BURNT_LIFE - 1.0 and not _lx.has("early"):
				_lx["early"] = true
				lab_m["c_burnt_there_before"] = ings.has(id)
			if _lt > BURNT_LIFE + 0.6:
				lab_m["c_burnt_gone_after"] = not ings.has(id) and _ent(id) == null
				if not lab_m.c_burnt_there_before or not lab_m.c_burnt_gone_after:
					lab_m["result"] = "FAIL: burnt patty life"
				var how: Array = META.card.how
				lab_m["d_card_points"] = str(how[2]).contains("order %d points" % PTS_PERFECT) and str(how[2]).contains("order %d." % PTS_SLOPPY)
				if not lab_m.d_card_points:
					lab_m["result"] = "FAIL: card points"
				if not lab_m.has("result"):
					lab_m["result"] = "ok"
				lab_report()
				_lab_go("done")
