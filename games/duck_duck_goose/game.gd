extends "res://scripts/modes/round_mode.gd"
## DUCK DUCK GOOSE: picnic-blanket races, and the loser gets roasted (best of 3).
## Design: docs/designs/duck_duck_goose.md. Each round = one picnic: 4 goose races, then the roast.
##
## Builder's notes (2026-11-28)
## - Every tunable is in the TUNABLES block right below META (race count, pick timer, roast length,
##   feather rules, the roast scaling table). The labs measure the important ones:
##   ddg_pick (duck/goose taps, flinch, stalling), ddg_race (seat lock, sits, yanks, photo finish, race length),
##   ddg_balance (Goose-home rate, trips), ddg_roast / ddg_roast_big (escape rate per lobby size), ddg_rules.
## - Seated players are frozen (kinematic) on their cushion, so nobody can drag a settled sitter out. Only the
##   0.5 s settle window after someone sits uses a Lawn Chairs style spring (370 N, below a 420 N grab).
## - The blanket is laid out per round (seat count depends on players), so its colliders are made on the
##   server and its looks on each client from the synced state (_cl). The yard, grill and tables are static.
## - Network: one small mode-state dict at <=10 Hz (sent on change), one-shot events (_c_fx / _c_say / _c_leg).
##   Ammo is only an entity while it's in a hand or flying (spawned into your hand at the table, despawned on
##   splat), so the entity count stays low (12 players + at most ~12 ammo).
## - Engine asks with fallbacks in place: "honk" voice preset (uses "helium" until Voice.EFFECTS has it),
##   audio/quack + audio/honk (kart_pop / kart_horn until they exist), the sit pose (sitters stand).
## - Changes from the design (decided while building; see the TUNABLES):
##   * The settle-window yank is a rule, not physics: hold a fresh sitter for TUG_MIN (0.3 s) and they come off
##     (a 370 N spring vs a 420 N grab only moves them ~0.2 m in 0.5 s).
##   * Pile-on guard: after any trip, legs on that blanket can't trip anyone for LEG_GUARD (2 s). GOOSE_RUSH 1.05.
##   * The Final Goose waddles (no sprint, x0.8) and every roaster starts with a bottle in hand; otherwise the
##     Goose reached the pool in ~2 s. A flap only works near the top of a jump (jump + hop + flap stacked
##     into a 9 m/s rocket that cleared any rim).
##   * ROAST_SCALE has a 5th column, extra rim height (the design's "rim 1.0 m at 1-2 roasters"), drawn on
##     every client. Two geese get ONE pool and 14 s (the design said 18 s): either goose escaping wins, so
##     two pools made it 65-95% escapes.
##   * Bots: 30% of roasters block, split evenly over the geese; a lone roaster bot blocks 70% of the time.
##     The ddg_roast numbers mostly measure that bot policy; re-tune ROAST_SCALE after a real playtest.
##   * Lab results at the time of writing: Goose home 50-57% (target 40-55), trips 0.6-0.85 per race,
##     race length 4.0-5.1 s, escape about 20-45% at 2/4/8 players but 40-65% with two geese at 12 (above
##     the 20-35% target; noisy, +-0.1 at 30 roasts). The lab's pass band is a sanity guard (8-60%).
## - Dev env vars (labs only): DDG_DEBUG=1 prints an event trace, DDG_SIZES=12 runs ddg_roast at one size.
## Phase 2 (2026-11-29)
## - 2-16 players (ddg_rules plays a real round at 16: two blankets of 8, two Final Geese, one pool).
## - A round has one winner: the escaped Goose(s), else the top chef (a tie goes to whoever reached the score
##   first), else, if nobody sauced the Goose, the cleanest roaster (fewest strikes, then most races won). So a
##   sudden-death round (n == 4, golden like round 3) always picks someone. There's no clock overtime: the
##   races and the roast are the clock (round_left is held up), so overtime_begin never runs.
## - Benched players (mid-round joiners, everyone outside a sudden death) wait on the strip (bench_spot),
##   can't yank sitters or hold the Goose, and their sauce splats count for nothing.
## - HUD: the round and RACE n/4 (per blanket), the roast clock as the timer; strikes are the feathers,
##   doneness the thermometer, your own strikes/pies are prompt chips. Announcements are short banners.
## - ddg_roast was flaky: its 0.08-0.60 band sat one standard deviation above the 12-player rate (30 roasts =
##   +-0.09), and the 4 sizes took 5-6 min against check_game's 400 s. Now ddg_roast (2, 4, 8) +
##   ddg_roast_big (12, 16), per-size 0 < e < 0.8 plus a pooled band (0.12-0.55; 0.12-0.65 for the two-geese sizes); ROAST_T_TWO 14 -> 12 s.
## Bug hunt (2026-12-03): two geese get their own ROAST_SCALE_TWO, picked by the geese count (9-10 players used
##   the one-goose two-pool row: 83-87% escapes). 18 m pool / rim 1.1 / 9 s up to 11 roasters, 14 m / 0.8 beyond;
##   measured 0.27 (9), 0.33-0.40 (10), 0.30-0.33 (12), 0.27 (14), 0.30 (16); two-geese lab band now 0.10-0.50.

const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
const META := {
	"id": "duck_duck_goose",
	"name": "DUCK DUCK GOOSE",
	"type": "Free-for-all",
	"quick": false,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Don't be the Goose: the most strikes gets roasted on the grill.",
		"how": [
			"Picker: {grab} a head = duck (2 first), {slap} a head = GOOSE! Then race round to the empty seat.",
			"Goosed: {jump} up, run the other way, {use} to sit first (sitters {slap} to trip you). A Picker who loses takes a strike.",
			"Roast: the Goose runs for the pool ({use} honks); everyone else {grab}s sauce at a table and throws it with {slap}.",
			"4 races, then the roast: the Goose escaping wins the round, else the top chef. Best of 3.",
		],
		"tip": "Only the slap is a goose. Your friend's mouth is a liar.",
		"team": "Free-for-all",
	},
	"shot_cam": "0,13,4,0,0,-9",
	"labs": ["ddg_pick", "ddg_race", "ddg_balance", "ddg_roast", "ddg_roast_big", "ddg_rules"],
}

const Audio = preload("res://scripts/audio.gd")
const Fx = preload("res://scripts/fx.gd")
const Voice = preload("res://scripts/voice.gd")

# ================================================================== TUNABLES (all in one place)
# --- the circle
const RACES := 4                 # goose races per round (per blanket)
const RACES_SHORT := 1           # --short (net smoke) rounds
const MIN_DUCKS := 2             # ducks before a slap counts as a goose
const PICK_MAX := 10.0           # pick timer: stalling after this...
const PICK_WARN := 6.0           # ...ticking from here
const FORCE_AUTO := 2.0          # stalled: the nearest head is goosed for you after this
const GETUP_AUTO := 0.7          # goosed: auto-launch if you don't press {jump}
const GOOSE_RUSH := 1.05         # the racing Goose's run speed
const UNLOCK := 0.85             # share of the lap before the empty seat unlocks for you
const SIT_R := 1.4               # {use} this close to the seat point sits
const RACE_MAX := 10.0           # then: photo finish (more lap progress wins)
const SETTLE := 0.5              # a fresh sitter can be yanked off for this long
const TUG_MIN := 0.3             # a throw only yanks after holding this long
const SLAPS_TO_UNSEAT := 3       # ...or this many slaps in the settle window
const GRIP_SETTLE := 370.0       # settle-window grip (N, below a grab's 420)
const K_SEAT := 60.0
const D_SEAT := 12.0
const UNSEAT_DIST := 0.75
const SIT_T := 2.0               # SIT DOWN at the start of a round
const RESULT_T := 1.5            # pause after each race
const FLINCH_R := 4.0            # an early {jump} only counts as a flinch with the Picker this close
const TAP_R := 1.7               # Picker's reach for a duck/goose tap (to the seat point)
const LEG_T := 0.3               # a stuck-out leg lasts this long
const LEG_BASE := 0.4            # leg from seat+0.4 m...
const LEG_LEN := 0.9             # ...this far into the lane
const LEG_HIT := 0.35
const TRIP_KNOCK := 0.7
const LEG_GUARD := 2.0           # after any trip, legs on that blanket can't trip anyone for this long
const WAIT_MAX := 10.0           # two blankets: the first one done waits at most this long
const PIE_MAX := 3               # pie stash cap (one per race won)
const GOLDEN_ROUND := 3          # the last race of this round is the Golden Goose
const GOLDEN_STRIKES := 2
const GOLDEN_PIES := 2
const TWO_BLANKETS_AT := 9       # players for two blankets (and two Final Geese)
const LICK_KNOCK := 0.5          # slapping Biscuit: he licks you
# --- the roast
const REVEAL_T := 3.0
const END_T := 2.5
const ROAST_T := 15.0
const ROAST_T_TWO := 9.0         # two geese (14 -> 12 phase 2; 12 -> 9 bug hunt 2026-12-03: either escaping took ~52%)
const ROAST_T_SHORT := 8.0
const HEAT := 5.0                # doneness per second on the bars
const HOP_EVERY := 0.6           # hot-foot hops on the bars
const HOP_V := 2.0
const HONK_CD := 3.0
const HONK_R := 3.0              # honk shove radius; your mic makes it up to HONK_R_MAX
const HONK_R_MAX := 4.5
const HONK_V := 5.0
const HONK_LOUD := 0.2           # voice_level() for the full radius
const GOOSE_WADDLE := 0.8         # the Final Goose can't sprint and runs at this x walking speed
const FREE_BOTTLE := true        # every roaster starts the roast with a bottle in hand
const SMACK_X := 1.5             # wing smack = slap x1.5
const FLAP_V := 3.0
const FLAP_MAX_VY := 1.5         # a flap only works near the top of a jump (no rocket stacking)
const WRIGGLE_T := 1.2           # any grab on the Goose breaks after this
const REGRAB_CD := 3.0
const BOTTLE_KNOCK := 0.25
const PIE_DN := 10.0
const PIE_KNOCK := 0.8
const BALLOON_DN := -12.0
const BALLOON_V := 9.0
const BOTTLE_PTS := 1.0
const PIE_PTS := 2.0
const THROWBACK_PTS := 3.0
const THROWBACK_WINDOW := 2.5
const TABLE_BOTTLES := 8
const TABLE_BALLOONS := 4
const REFILL_EVERY := 1.0
const AMMO_LIFE := 5.0           # loose ammo nobody holds vanishes after this
# roasters -> [pools, pool distance from the grill centre, bottle doneness, extra rim height (m)]
const ROAST_SCALE := [[2, 1, 13.0, 10.0, 0.6], [5, 2, 12.5, 7.0, 0.0], [8, 2, 11.0, 6.0, 0.0], [99, 1, 15.0, 5.0, 0.8]]
# two geese (9+ players), same columns. Picked by the geese count, not the roasters: at 9-10 players (7-8
# roasters) the one-goose "6-8" row gave two geese two close pools and 83-87% escapes. Bug hunt 2026-12-03:
# 15 m / rim 0.8 / 12 s escaped 50-57% at 12 players; 18 m / 1.1 / 9 s (ROAST_T_TWO) lands in 0.2-0.35 up to 11
# roasters, but 12+ roasters block so well that it fell to 0.10-0.17: 14 m / 0.8 there (0.27-0.30 at 14-16).
const ROAST_SCALE_TWO := [[11, 1, 18.0, 5.0, 1.1], [99, 1, 14.0, 5.0, 0.8]]

# ================================================================== the yard (fixed)
const YARD := 20.0
const SEAT_R := 2.6
const LANE_R := 3.75
const HEDGE_R := 4.9
const CORE_R := 2.1
const SEAT_Y := 0.93
const BLANKET_Z := -9.0
const BLANKET_DX := 7.0
const PICKER_DIR := 1.0          # +angle = clockwise seen from above (the chevrons' way)
const GRILL := Vector3(0, 0, 8)
const GRILL_R := 3.0
const BARS_Y := 1.0
const RIM_H := 0.5
const SAUCE_R := 7.0
const POOL_R := 1.6
const TABLES := [Vector3(-7.5, 0, 12.5), Vector3(7.5, 0, 12.5)]
const TABLE_R := 2.2
const N_CHEV := 18
const FILLERS := ["gnome", "dog"]
const P_SPEED := 5.5             # player.gd SPEED / SPRINT / ACCEL
const P_SPRINT := 1.45
const P_ACCEL := 14.0

var races := RACES
var stage := "pre"               # pre, sit, circle, reveal, roast, end
var stage_t := 0.0
var _now := 0.0
var blankets: Array = []         # one Dictionary per blanket (see _new_blanket)
var seat_of := {}                # pid -> [blanket index, seat index]
var strikes := {}
var strike_t := {}
var pies := {}
var geese: Array = []
var roasted: Array = []
var escaped: Array = []
var doneness := {}
var roast_left := 0.0
var roast_cfg: Array = [2, 12.0, 7.0, 0.0]
var spectators: Array = []
var hold_pos := {}               # pid -> Vector3 (reveal: everyone stands still)
var golden_said := false
var prev_b := {}
var press := {}                  # pid -> buttons pressed this tick
var _last_order: Array = []      # previous round's seat order (neighbours)
var _phys: Array = []            # server-only colliders for this round (pillars, hedges, cores, pools)
var tables: Array = []           # [[bottles, balloons], ...]
var _refill_t := 0.0
var ammo := {}                   # eid -> {"kind", "free_t"}
var honk_cd := {}
var flap_used := {}
var hop_t := {}
var grab_start := {}             # "goose:holder" -> time
var regrab := {}                 # holder -> time they may grab a Goose again
var throwback := {}              # goose -> [thrower, time, was_off_grill]
var _held_by := {}               # goose -> holder last tick
var afk := {}                    # pid -> afk races in a row
var autopilot := {}              # pid -> true: the bot brain runs them (two AFK races in a row)
var race_auto := {}              # pid -> true: autopilot for this race only (didn't get up)
var _roast_said := false
var _end_winners: Array = []
var _st_t := 0.0
var _last_sent := {}
var _sent_t := 0.0
# stats for the awards (whole match)
var race_wins := {}
var chef_pts := {}
var escapes := {}
var quick_draw := {}             # pid -> best get-up time
var roasts := {}
var trips := {}
var flinches := {}
var cools := {}
var stalls := {}
var sandbag := {}
var revenge := {}
var _goosed_by := {}             # pid -> who goosed them last
var _round_chef := {}


func _init() -> void:
	title = META.name   # (round_mode's _init can't see META yet)
	round_time = 160.0  # safety cap only: the races and the roast are the clock
	cam_dist = 9.0
	cam_pitch = -38.0
	spawn_center = Vector3(0, 1, BLANKET_Z + 6.0)
	kill_y = -6.0


# ================================================================== the yard (every peer, deterministic)

func build_static() -> void:
	wall_in(Vector3(-YARD - 2, -3, -YARD - 2), Vector3(YARD + 2, 0, YARD + 2))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(YARD * 2 + 4, 1, YARD * 2 + 4), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(YARD, YARD), 17)
	Build.fence_wall(self, Vector3(YARD * 2, 1.2, 0.2), Vector3(0, 0.6, -YARD))
	Build.fence_wall(self, Vector3(YARD * 2, 1.2, 0.2), Vector3(0, 0.6, YARD))
	Build.fence_wall(self, Vector3(0.2, 1.2, YARD * 2), Vector3(-YARD, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, YARD * 2), Vector3(YARD, 0.6, 0))
	_build_grill()
	for i in TABLES.size():
		_build_table(i, TABLES[i])
	Build.board(self, "PICNIC", Vector3(0, 0, BLANKET_Z - 7.5))
	Build.board(self, "THE GRILL", GRILL + Vector3(-4.5, 0, -4.5), 30.0)
	if not Net.dedicated:
		_build_client_static()


func _build_grill() -> void:
	# Physics: the bars are the top of a solid cylinder; a rim of boxes; the lid stands up behind.
	var sb := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var sh := CylinderShape3D.new()
	sh.radius = GRILL_R
	sh.height = BARS_Y
	cs.shape = sh
	cs.position = Vector3(0, BARS_Y * 0.5, 0)
	sb.add_child(cs)
	sb.position = GRILL
	add_child(sb)
	var segs := 24
	for k in segs:
		var a := TAU * k / segs
		var p := GRILL + Vector3(cos(a), 0, sin(a)) * (GRILL_R - 0.12) + Vector3.UP * (BARS_Y + RIM_H * 0.5)
		Build.collider(self, Vector3(0.24, RIM_H, GRILL_R * TAU / segs + 0.05), p, -rad_to_deg(a))
	Build.collider(self, Vector3(GRILL_R * 2.0, 3.2, 0.3), GRILL + Vector3(0, 1.6 + BARS_Y, GRILL_R + 0.35))
	if Net.dedicated:
		return
	var root := Node3D.new()
	root.position = GRILL
	add_child(root)
	var black := Color(0.1, 0.1, 0.11)
	var bowl := CylinderMesh.new()
	bowl.top_radius = GRILL_R
	bowl.bottom_radius = GRILL_R * 0.72
	bowl.height = BARS_Y + RIM_H
	_mi(root, bowl, Vector3(0, (BARS_Y + RIM_H) * 0.5, 0), black)
	for k in 3:
		var a := TAU * k / 3.0 + 0.5
		var leg := BoxMesh.new()
		leg.size = Vector3(0.18, 0.9, 0.18)
		_mi(root, leg, Vector3(cos(a) * GRILL_R * 0.8, 0.3, sin(a) * GRILL_R * 0.8), black)
	var coals := CylinderMesh.new()
	coals.top_radius = GRILL_R - 0.2
	coals.bottom_radius = GRILL_R - 0.2
	coals.height = 0.04
	var cm := _mi(root, coals, Vector3(0, BARS_Y + 0.01, 0), Color(1.0, 0.45, 0.1))
	var em := StandardMaterial3D.new()
	em.albedo_color = Color(1.0, 0.4, 0.08)
	em.emission_enabled = true
	em.emission = Color(1.0, 0.35, 0.05)
	em.emission_energy_multiplier = 2.2
	cm.material_override = em
	for k in 9:
		var x := -GRILL_R + 0.6 + k * (GRILL_R * 2.0 - 1.2) / 8.0
		var half := sqrt(maxf(0.01, pow(GRILL_R - 0.2, 2) - x * x))
		var bar := BoxMesh.new()
		bar.size = Vector3(0.07, 0.06, half * 2.0)
		_mi(root, bar, Vector3(x, BARS_Y + 0.05, 0), Color(0.18, 0.18, 0.18))
	var lid := CylinderMesh.new()
	lid.top_radius = GRILL_R
	lid.bottom_radius = GRILL_R
	lid.height = 0.3
	var lm := _mi(root, lid, Vector3(0, BARS_Y + GRILL_R * 0.55, GRILL_R + 0.35), black)
	lm.rotation_degrees = Vector3(90, 0, 0)
	var knob := SphereMesh.new()
	knob.radius = 0.25
	knob.height = 0.5
	_mi(root, knob, Vector3(0, BARS_Y + GRILL_R * 0.55, GRILL_R + 0.6), Color(0.5, 0.3, 0.15))
	# the sauce line: a painted ring
	var ring := TorusMesh.new()
	ring.inner_radius = SAUCE_R - 0.08
	ring.outer_radius = SAUCE_R + 0.08
	var rmi := _mi(self, ring, GRILL + Vector3(0, 0.02, 0), Color(1, 0.85, 0.2))
	rmi.scale = Vector3(1, 0.05, 1)


func _build_table(i: int, at: Vector3) -> void:
	Build.collider(self, Vector3(2.4, 0.85, 1.0), at + Vector3(0, 0.425, 0))
	if Net.dedicated:
		return
	Build.box(self, Vector3(2.4, 0.08, 1.0), at + Vector3(0, 0.82, 0), Color(0.85, 0.85, 0.8), Vector3.ZERO, false)
	for sx in [-1.0, 1.0]:
		Build.box(self, Vector3(0.1, 0.8, 0.9), at + Vector3(sx * 1.05, 0.4, 0), WOOD, Vector3.ZERO, false)
	var cloth := BoxMesh.new()
	cloth.size = Vector3(2.5, 0.02, 1.1)
	_mi(self, cloth, at + Vector3(0, 0.87, 0), Color(0.85, 0.15, 0.15))
	var b_nodes: Array = []
	for k in TABLE_BOTTLES:
		var p: Vector3 = at + Vector3(-1.05 + (k % 4) * 0.22, 0.88, -0.2 + (k / 4) * 0.3)
		var n: Node3D
		if i == 0:
			n = Build.model(self, "food/bottle-ketchup", p, Vector3(0, 0.4, 0))
		else:
			n = Node3D.new()
			add_child(n)
			n.position = p
			var c := CylinderMesh.new()
			c.top_radius = 0.06
			c.bottom_radius = 0.08
			c.height = 0.32
			_mi(n, c, Vector3(0, 0.16, 0), Color(1.0, 0.82, 0.1))
		if n == null:
			n = Node3D.new()
			add_child(n)
		b_nodes.append(n)
	var w_nodes: Array = []
	var bucket := CylinderMesh.new()
	bucket.top_radius = 0.38
	bucket.bottom_radius = 0.3
	bucket.height = 0.35
	_mi(self, bucket, at + Vector3(0.65, 1.05, 0), Color(0.55, 0.55, 0.6))
	for k in TABLE_BALLOONS:
		var s := SphereMesh.new()
		s.radius = 0.16
		s.height = 0.3
		var n := _mi(self, s, at + Vector3(0.55 + (k % 2) * 0.2, 1.28 + (k / 2) * 0.12, -0.08 + (k % 2) * 0.12), Color(0.3, 0.6, 1.0))
		w_nodes.append(n)
	_table_nodes.append([b_nodes, w_nodes])
	Build.paint(self, "SAUCE", at + Vector3(0, 0.02, -1.0), 48, Color(1, 1, 1))


# ------------------------------------------------------------------ client-side looks

var _table_nodes: Array = []
var _cl := {}
var _bl_vis: Array = []          # per blanket index: {"root", "sig", "cush": [...], "chev": [...]}
var _pool_vis: Array = []
var _rim_vis: Node3D = null
var _rings := {}                 # key -> MeshInstance3D
var _costume := {}               # pid -> [sig, node]
var _legs: Array = []            # [node, until]
var _steam_t := 0.0
var _tick_t := 0.0
var _arrow = null
var _arrow_until := 0.0
var _quack := ""
var _honk := ""


func _build_client_static() -> void:
	for k in 2:
		var root := Node3D.new()
		add_child(root)
		var water := Build.cyl(root, POOL_R, 0.35, Vector3(0, 0.175, 0), Color(0.95, 0.45, 0.7), Vector3.ZERO, false)
		Build.cyl(root, POOL_R - 0.12, 0.05, Vector3(0, 0.3, 0), WATER, Vector3.ZERO, false)
		Build.paint(root, "POOL", Vector3(0, 0.02, POOL_R + 0.5), 56, Color(0.4, 0.8, 1.0))
		root.position = GRILL + Vector3((12.0 if k == 0 else -12.0), 0, 0)
		root.visible = false
		_pool_vis.append(root)
	_quack = "quack" if DirAccess.dir_exists_absolute("res://audio/quack") else "kart_pop"
	_honk = "honk" if DirAccess.dir_exists_absolute("res://audio/honk") else "kart_horn"


static func _mat(c: Color, unshaded := false) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_color = c
	if c.a < 0.99:
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	if unshaded:
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	return m


func _mi(parent: Node, mesh: Mesh, pos: Vector3, c: Color, unshaded := false) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = mesh
	mi.material_override = _mat(c, unshaded) if unshaded or c.a < 0.99 else Build.mat(c)
	mi.position = pos
	parent.add_child(mi)
	return mi


func _checker_tex() -> Texture2D:
	var n := 256
	var img := Image.create(n, n, false, Image.FORMAT_RGBA8)
	var r := n * 0.5
	for y in n:
		for x in n:
			var d := Vector2(x - r + 0.5, y - r + 0.5).length()
			if d > r:
				img.set_pixel(x, y, Color(0, 0, 0, 0))
				continue
			var odd := ((x / 21) + (y / 21)) % 2 == 0
			img.set_pixel(x, y, Color(0.86, 0.14, 0.14) if odd else Color(0.97, 0.95, 0.9))
	return ImageTexture.create_from_image(img)


var _checker: Texture2D = null


func _blanket_visual(c: Vector3) -> Dictionary:
	var root := Node3D.new()
	root.position = c
	add_child(root)
	var lane := CylinderMesh.new()
	lane.top_radius = HEDGE_R
	lane.bottom_radius = HEDGE_R
	lane.height = 0.02
	_mi(root, lane, Vector3(0, 0.01, 0), Color(0.5, 0.75, 0.36))
	if _checker == null:
		_checker = _checker_tex()
	var pm := PlaneMesh.new()
	pm.size = Vector2(SEAT_R * 2.0 + 1.0, SEAT_R * 2.0 + 1.0)
	var bmi := MeshInstance3D.new()
	bmi.mesh = pm
	var bm := StandardMaterial3D.new()
	bm.albedo_texture = _checker
	bm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
	bm.texture_filter = BaseMaterial3D.TEXTURE_FILTER_NEAREST
	bmi.material_override = bm
	bmi.position = Vector3(0, 0.03, 0)
	root.add_child(bmi)
	# the picnic spread in the middle (you can't cut through)
	var cloth := CylinderMesh.new()
	cloth.top_radius = CORE_R
	cloth.bottom_radius = CORE_R
	cloth.height = 0.5
	_mi(root, cloth, Vector3(0, 0.25, 0), Color(0.95, 0.92, 0.85))
	Build.model(root, "food/cake-birthday", Vector3(0, 0.5, 0), Vector3(0, 0.7, 0))
	Build.model(root, "food/watermelon", Vector3(1.0, 0.5, 0.5), Vector3(0, 0.5, 0))
	Build.model(root, "food/pie", Vector3(-0.9, 0.5, 0.6), Vector3(0, 0.25, 0))
	Build.model(root, "food/burger", Vector3(0.3, 0.5, -1.1), Vector3(0, 0.3, 0))
	Build.model(root, "food/hot-dog", Vector3(-0.8, 0.5, -0.8), Vector3(0, 0.25, 0))
	# hedge ring
	for k in 22:
		var a := TAU * k / 22.0
		Build.model(root, "nature/plant_bush", Vector3(cos(a), 0, sin(a)) * (HEDGE_R + 0.25), Vector3(0, 0.6, 0), rad_to_deg(a))
	# chevrons, painted the Picker's way
	var chev: Array = []
	for k in N_CHEV:
		var a := TAU * (k + 0.5) / N_CHEV
		var l := Build.paint(root, ">", Vector3(cos(a), 0.02, sin(a)) * LANE_R, 120, Color(1, 1, 1, 0.75), rad_to_deg(-a - PI * 0.5))
		l.position.y = 0.04
		chev.append([l, a])
	return {"root": root, "sig": "", "cush": [], "chev": chev}


func _seat_visual(parent: Node3D, f: String, col: Color) -> Node3D:
	var n := Node3D.new()
	parent.add_child(n)
	var cush := CylinderMesh.new()
	cush.top_radius = 0.45
	cush.bottom_radius = 0.45
	cush.height = 0.08
	_mi(n, cush, Vector3(0, 0.07, 0), col)
	if f == "gnome":
		var body := CylinderMesh.new()
		body.top_radius = 0.16
		body.bottom_radius = 0.24
		body.height = 0.45
		_mi(n, body, Vector3(0, 0.35, 0), Color(0.2, 0.4, 0.85))
		var head := SphereMesh.new()
		head.radius = 0.15
		head.height = 0.3
		_mi(n, head, Vector3(0, 0.68, 0), Color(1.0, 0.82, 0.7))
		var beard := SphereMesh.new()
		beard.radius = 0.13
		beard.height = 0.22
		_mi(n, beard, Vector3(0, 0.6, 0.08), Color(0.95, 0.95, 0.95))
		var hat := CylinderMesh.new()
		hat.top_radius = 0.0
		hat.bottom_radius = 0.17
		hat.height = 0.4
		_mi(n, hat, Vector3(0, 0.95, 0), Color(0.9, 0.15, 0.15))
	elif f == "dog":
		var bd := BoxMesh.new()
		bd.size = Vector3(0.35, 0.3, 0.6)
		_mi(n, bd, Vector3(0, 0.35, 0), Color(0.72, 0.5, 0.28))
		var hd := BoxMesh.new()
		hd.size = Vector3(0.3, 0.28, 0.3)
		_mi(n, hd, Vector3(0, 0.6, 0.3), Color(0.72, 0.5, 0.28))
		for sx in [-1.0, 1.0]:
			var ear := BoxMesh.new()
			ear.size = Vector3(0.06, 0.18, 0.12)
			_mi(n, ear, Vector3(sx * 0.17, 0.62, 0.28), Color(0.45, 0.3, 0.16))
		var nose := SphereMesh.new()
		nose.radius = 0.05
		nose.height = 0.1
		_mi(n, nose, Vector3(0, 0.6, 0.47), BLACK)
		var tail := BoxMesh.new()
		tail.size = Vector3(0.06, 0.06, 0.3)
		var tm := _mi(n, tail, Vector3(0, 0.5, -0.38), Color(0.72, 0.5, 0.28))
		tm.rotation_degrees.x = -40.0
	return n


# ================================================================== round flow (server)

func round_spawn(_pid: int, i: int) -> Vector3:
	var a := TAU * i / maxf(players().size(), 1.0)
	return Vector3(0, 0, BLANKET_Z) + Vector3(cos(a), 0, sin(a)) * (HEDGE_R + 1.2) + Vector3.UP


func setup_round(n: int) -> void:
	races = RACES_SHORT if Net.short_rounds else RACES
	_unseat_all()
	_clear_phys()
	_clear_ammo()
	stage = "pre"
	stage_t = 0.0
	blankets = []
	geese = []
	roasted = []
	escaped = []
	doneness = {}
	strikes = {}
	strike_t = {}
	pies = {}
	spectators = []
	hold_pos = {}
	honk_cd = {}
	flap_used = {}
	grab_start = {}
	regrab = {}
	throwback = {}
	_held_by = {}
	autopilot = {}
	race_auto = {}
	afk = {}
	_roast_said = false
	_round_chef = {}
	golden_said = false
	tables = []
	for t in TABLES:
		tables.append([TABLE_BOTTLES, TABLE_BALLOONS])
	for p in players():
		p.eliminated = false
		clear_voice_effect(p.peer_id)
	if Net.lab.begins_with("ddg_") and n == 1:
		_lab_setup()
	if not _lab_custom():
		_make_blankets(everyone())


func _begin() -> void:
	# First tick of play: round-1 humans spawn after setup_round, so lay the blanket out again if needed.
	var ids := everyone()
	var have: Array = []
	for bl in blankets:
		have.append_array(bl.members)
	ids.sort()
	have.sort()
	if ids != have:
		_make_blankets(ids)
	stage = "sit"
	stage_t = SIT_T
	game.announce("SIT DOWN", true)


func round_tick(dt: float) -> void:
	_now += dt
	round_left = maxf(round_left, 1.0)   # the stages are the clock; the base timer must never end a round
	if Net.lab.begins_with("ddg_"):
		_lab_tick(dt)
		for pid in _li:
			game.inputs[pid] = _li[pid]
	_autopilot_tick()
	_read_buttons()
	if stage == "pre" and not _lab_custom():
		_begin()
	match stage:
		"sit":
			_seated_tick()
			stage_t -= dt
			if stage_t <= 0.0:
				stage = "circle"
				for bl in blankets:
					_start_pick(bl)
		"circle":
			_circle_tick(dt)
		"reveal":
			_hold_tick()
			stage_t -= dt
			if stage_t <= 0.0:
				_start_roast()
		"roast":
			_roast_tick(dt)
		"end":
			stage_t -= dt
			if stage_t <= 0.0:
				stage = "over"
				end_round(_end_winners)
	_bounds_tick()


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_st_t -= dt
	if _st_t <= 0.0:
		_st_t = 0.1
		_broadcast_state()


## AFK humans: the bot brain plays for them until they move the stick again.
func _autopilot_tick() -> void:
	for pid in race_auto.keys() + autopilot.keys():
		var p = _p(pid)
		if p == null:
			race_auto.erase(pid)
			autopilot.erase(pid)
			continue
		var raw: Dictionary = game.inputs.get(pid, {})
		if not raw.get("auto", false) and (raw.get("r", Vector2.ZERO) != Vector2.ZERO or raw.get("m", Vector2.ZERO) != Vector2.ZERO or int(raw.get("b", 0)) != 0):
			race_auto.erase(pid)   # they're back
			autopilot.erase(pid)
			afk[pid] = 0
			continue
		var bi := bot_input(pid, _now)
		bi["auto"] = true   # (so next tick doesn't mistake our own input for theirs)
		game.inputs[pid] = bi


func _read_buttons() -> void:
	press.clear()
	for p in players():
		var pid: int = p.peer_id
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		press[pid] = b & ~int(prev_b.get(pid, 0))
		prev_b[pid] = b


func _pressed(pid: int, bit: int) -> bool:
	return (int(press.get(pid, 0)) & bit) != 0


func _p(pid: int):
	var p = game.players_by_peer.get(pid)
	return p if p != null and is_instance_valid(p) else null


func _nm(pid: int) -> String:
	var p = _p(pid)
	if p != null and str(p.pname) != "":
		return str(p.pname)
	return pname_of(pid)


func _flat(a: Vector3, b: Vector3) -> float:
	return Vector2(a.x - b.x, a.z - b.z).length()


# ------------------------------------------------------------------ blankets

func _make_blankets(ids: Array) -> void:
	_unseat_all()
	_clear_phys()
	blankets = []
	var pool := ids.duplicate()
	pool.shuffle()
	var groups: Array = []
	if pool.size() >= TWO_BLANKETS_AT:
		var h := pool.size() / 2
		groups = [pool.slice(0, pool.size() - h), pool.slice(pool.size() - h)]
	elif not pool.is_empty():
		groups = [pool]
	for gi in groups.size():
		var c := Vector3(0, 0, BLANKET_Z)
		if groups.size() == 2:
			c.x = -BLANKET_DX if gi == 0 else BLANKET_DX
		blankets.append(_new_blanket(gi, c, groups[gi]))


func _new_blanket(i: int, c: Vector3, members: Array, force_picker := 0, keep_order := false) -> Dictionary:
	var bl := {"i": i, "c": c, "members": members.duplicate(), "seats": [], "picker": 0, "st": "wait", "t": 0.0,
		"race": 0, "ducks": [], "pick_t": 0.0, "stalled": false, "forced": -1.0, "goose": 0, "gseat": -1,
		"up": false, "pop": 0.0, "pop_delay": 0.5, "prog": {}, "last": {}, "dist": {}, "sitter": 0, "settle": 0.0,
		"held_since": -1.0, "slaps": 0, "legs": {}, "tripped": {}, "race_t": 0.0, "flinch": false, "golden": false,
		"wrong": {}, "bot": {}, "phys": [], "yanked": false}
	# Picker: whoever has the fewest round wins (round 1: random)
	var cand := members.duplicate()
	cand.shuffle()
	var best := 0
	var bw := 99
	for pid in cand:
		var w := int(round_wins.get(pid, 0))
		if w < bw:
			bw = w
			best = pid
	bl.picker = force_picker if force_picker != 0 else best
	var sit: Array = members.duplicate()
	sit.erase(bl.picker)
	if not keep_order:
		sit = _arrange(sit)
	var nf := 0
	if members.size() <= 3:
		nf = 2
	elif members.size() == 4:
		nf = 1
	if _shot and members.size() <= 1:
		nf = 6   # the vote-menu picture: a full ring
	var seats: Array = []
	for pid in sit:
		seats.append({"pid": pid, "f": ""})
	for k in nf:
		# fillers spread out between people
		var at := int(round(float(seats.size()) * (k + 1) / (nf + 1))) if seats.size() > 0 else 0
		seats.insert(mini(at + k, seats.size()), {"pid": 0, "f": FILLERS[k % FILLERS.size()]})
	bl.seats = seats
	_respace(bl)
	_build_blanket_phys(bl)
	_place_all(bl)
	return bl


## Random order, but avoid last round's neighbours where we can.
func _arrange(ids: Array) -> Array:
	var best: Array = ids.duplicate()
	var bs := 1e9
	for tries in 24:
		var o := ids.duplicate()
		o.shuffle()
		var bad := 0
		for k in o.size():
			var a: int = o[k]
			var b: int = o[(k + 1) % o.size()]
			var ia := _last_order.find(a)
			var ib := _last_order.find(b)
			if ia >= 0 and ib >= 0 and absi(ia - ib) in [1, _last_order.size() - 1]:
				bad += 1
		if bad < bs:
			bs = bad
			best = o
		if bad == 0:
			break
	_last_order = best.duplicate()
	return best


func _respace(bl: Dictionary) -> void:
	var n: int = bl.seats.size()
	for k in n:
		bl.seats[k]["a"] = TAU * k / maxf(n, 1.0) - PI * 0.5   # seat 0 at the far side (-Z)


func _seat_pt(bl: Dictionary, si: int) -> Vector3:
	var a: float = bl.seats[si].a
	return bl.c + Vector3(cos(a), 0, sin(a)) * SEAT_R + Vector3.UP * SEAT_Y


func _out_dir(bl: Dictionary, si: int) -> Vector3:
	var a: float = bl.seats[si].a
	return Vector3(cos(a), 0, sin(a))


func _ang(bl: Dictionary, pos: Vector3) -> float:
	return atan2(pos.z - bl.c.z, pos.x - bl.c.x)


func _lane_pt(bl: Dictionary, a: float, r := LANE_R) -> Vector3:
	return bl.c + Vector3(cos(a), 0, sin(a)) * r


func _add_phys(node: Node) -> void:
	add_child(node)
	_phys.append(node)


func _box_body(size: Vector3, pos: Vector3, yaw_rad: float, layer := 1) -> StaticBody3D:
	var sb := StaticBody3D.new()
	sb.collision_layer = layer
	var cs := CollisionShape3D.new()
	var sh := BoxShape3D.new()
	sh.size = size
	cs.shape = sh
	sb.add_child(cs)
	sb.position = pos
	sb.rotation.y = yaw_rad
	_add_phys(sb)
	return sb


## Server-only colliders for this blanket: the spread in the middle, the hedge, pillars between the seats.
func _build_blanket_phys(bl: Dictionary) -> void:
	for n in bl.phys:
		if is_instance_valid(n):
			_phys.erase(n)
			n.queue_free()
	bl.phys = []
	var before := _phys.size()
	var core := StaticBody3D.new()
	var cs := CollisionShape3D.new()
	var sh := CylinderShape3D.new()
	sh.radius = CORE_R
	sh.height = 2.4
	cs.shape = sh
	core.add_child(cs)
	core.position = bl.c + Vector3.UP * 1.2
	_add_phys(core)
	var segs := 28
	for k in segs:
		var a := TAU * (k + 0.5) / segs
		var p: Vector3 = bl.c + Vector3(cos(a), 0, sin(a)) * (HEDGE_R + 0.2) + Vector3.UP * 0.3
		_box_body(Vector3(0.4, 0.6, HEDGE_R * TAU / segs + 0.1), p, -a)
	# pillars (invisible, 2 m): the gaps are the seats
	var n: int = bl.seats.size()
	for k in n:
		var a0: float = bl.seats[k].a
		var a1: float = bl.seats[(k + 1) % n].a if n > 1 else a0 + TAU
		if a1 <= a0:
			a1 += TAU
		var gap := 0.45 / SEAT_R
		var s0 := a0 + gap
		var s1 := a1 - gap
		var arc := (s1 - s0) * SEAT_R
		var pieces := maxi(1, ceili(arc / 0.6))
		for j in pieces:
			var aa := s0 + (s1 - s0) * (j + 0.5) / pieces
			var len := arc / pieces + 0.05
			var p: Vector3 = bl.c + Vector3(cos(aa), 0, sin(aa)) * SEAT_R + Vector3.UP * 1.0
			_box_body(Vector3(0.25, 2.0, len), p, -aa)
	for k in range(before, _phys.size()):
		bl.phys.append(_phys[k])


func _clear_phys() -> void:
	for n in _phys:
		if is_instance_valid(n):
			n.queue_free()
	_phys = []
	for bl in blankets:
		bl.phys = []


## Everyone on their cushion, the Picker standing in the lane.
func _place_all(bl: Dictionary) -> void:
	for si in bl.seats.size():
		var pid: int = bl.seats[si].pid
		if pid > 0 and _p(pid) != null:
			_seat(bl, si, pid)
	var pk = _p(bl.picker)
	if pk != null:
		_stand(pk)
		var a: float = bl.seats[0].a - 0.5 * PICKER_DIR if not bl.seats.is_empty() else 0.0
		respawn(pk, _lane_pt(bl, a) + Vector3.UP * 1.0)


# ------------------------------------------------------------------ sitting

func _seat(bl: Dictionary, si: int, pid: int) -> void:
	var p = _p(pid)
	if p == null:
		return
	if p.grab_target != null:
		p._release()
	_release_grabbers(p)
	bl.seats[si].pid = pid
	seat_of[pid] = [bl.i, si]
	var pos := _seat_pt(bl, si)
	_freeze_at(p, pos, bl.c)


func _freeze_at(p, pos: Vector3, face_to: Vector3) -> void:
	var f := face_to - pos
	f.y = 0.0
	f = f.normalized() if f.length() > 0.01 else Vector3(0, 0, -1)
	p.freeze_mode = RigidBody3D.FREEZE_MODE_KINEMATIC
	p.freeze = true
	p.global_transform = Transform3D(Basis.looking_at(f, Vector3.UP), pos)
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO
	p.facing = f
	p.knocked = 0.0


func _stand(p) -> void:
	if p == null:
		return
	if p.freeze:
		p.freeze = false
	p.last_v = p.linear_velocity


func _unseat(pid: int) -> void:
	var s = seat_of.get(pid)
	seat_of.erase(pid)
	if s != null and int(s[0]) < blankets.size():
		var bl: Dictionary = blankets[s[0]]
		if int(s[1]) < bl.seats.size() and int(bl.seats[s[1]].pid) == pid:
			bl.seats[s[1]].pid = 0
	_stand(_p(pid))


func _unseat_all() -> void:
	for pid in seat_of.keys():
		_unseat(pid)
	seat_of.clear()
	for p in players():
		_stand(p)


func _release_grabbers(p) -> void:
	for q in players():
		if q.grab_target == p:
			q._release()


## Settled sitters stay put; nobody holds them, they hold nothing.
func _seated_tick() -> void:
	for pid in seat_of.keys():
		var p = _p(pid)
		if p == null:
			seat_of.erase(pid)
			continue
		var s: Array = seat_of[pid]
		var bl: Dictionary = blankets[s[0]]
		if bl.st == "race" and int(bl.sitter) == pid:
			continue   # the settle window has its own spring
		if not p.freeze:
			_freeze_at(p, _seat_pt(bl, s[1]), bl.c)
		var popped: bool = bl.st == "race" and int(bl.goose) == pid and not bl.up
		var want: Vector3 = _seat_pt(bl, s[1]) + (Vector3.UP * 0.3 if popped else Vector3.ZERO)
		if p.global_position.distance_to(want) > 0.02:
			p.global_position = want
		p.knocked = 0.0
		if p.grab_target != null:
			p._release()
		if int(p.get_meta("grabbers", 0)) > 0:
			_release_grabbers(p)


# ------------------------------------------------------------------ the pick

func _start_pick(bl: Dictionary) -> void:
	_prune_blanket(bl)
	if bl.st == "done":
		return
	bl.st = "pick"
	bl.ducks = []
	bl.pick_t = 0.0
	bl.stalled = false
	bl.forced = -1.0
	bl.goose = 0
	bl.gseat = -1
	bl.up = false
	bl.sitter = 0
	bl.legs = {}
	bl.tripped = {}
	bl.prog = {}
	bl.bot = {}
	bl.golden = round_n >= GOLDEN_ROUND and int(bl.race) == races - 1   # (sudden death, n == 4, is golden too)
	if bl.golden and not golden_said:
		golden_said = true
		game.announce("GOLDEN GOOSE!", true)
	var pk = _p(bl.picker)
	if pk != null:
		_stand(pk)


func _tappable(bl: Dictionary) -> int:
	var n := 0
	for s in bl.seats:
		if int(s.pid) > 0:
			n += 1
	return n


## People who left: drop their seats (only between races), find a new Picker if needed.
func _prune_blanket(bl: Dictionary) -> void:
	var changed := false
	for pid in bl.members.duplicate():
		if _p(pid) == null:
			bl.members.erase(pid)
	for si in range(bl.seats.size() - 1, -1, -1):
		var s: Dictionary = bl.seats[si]
		if s.f == "" and (int(s.pid) <= 0 or _p(int(s.pid)) == null):
			if int(s.pid) > 0:
				seat_of.erase(int(s.pid))
			bl.seats.remove_at(si)
			changed = true
	if _p(bl.picker) == null:
		bl.picker = 0
		var cands: Array = []
		for s in bl.seats:
			if int(s.pid) > 0:
				cands.append(int(s.pid))
		if not cands.is_empty():
			var np: int = cands[randi() % cands.size()]
			_unseat(np)
			for si in range(bl.seats.size() - 1, -1, -1):
				if int(bl.seats[si].pid) == 0 and bl.seats[si].f == "":
					bl.seats.remove_at(si)
			bl.picker = np
			changed = true
	if bl.members.size() < 2 or bl.picker == 0 or _tappable(bl) == 0:
		bl.st = "done"
		return
	if changed:
		_respace(bl)
		_build_blanket_phys(bl)
		seat_of_rebuild()
		for si in bl.seats.size():
			var pid: int = bl.seats[si].pid
			if pid > 0:
				_seat(bl, si, pid)


func seat_of_rebuild() -> void:
	seat_of.clear()
	for bl in blankets:
		for si in bl.seats.size():
			var pid: int = bl.seats[si].pid
			if pid > 0:
				seat_of[pid] = [bl.i, si]


func _circle_tick(dt: float) -> void:
	_seated_tick()
	for bl in blankets:
		match bl.st:
			"pick":
				_pick_tick(bl, dt)
			"race":
				_race_tick(bl, dt)
			"result":
				bl.t -= dt
				if bl.t <= 0.0:
					if int(bl.race) >= races and not _lab_endless():
						_left_standing(bl)
					else:
						_start_pick(bl)
	var all_done := true
	var any_done := false
	for bl in blankets:
		if bl.st == "done":
			any_done = true
		else:
			all_done = false
	if any_done and not all_done:
		stage_t += dt
		if stage_t >= WAIT_MAX:
			for bl in blankets:
				if bl.st != "done":
					_abort_race(bl)
					_left_standing(bl)
			all_done = true
	if all_done and not _lab_custom():
		_start_reveal()


func _left_standing(bl: Dictionary) -> void:
	bl.st = "done"
	if _p(bl.picker) != null:
		_strike(bl.picker, 1)
		_say_all("LEFT STANDING: %s +1" % _nm(bl.picker).to_upper())


func _abort_race(bl: Dictionary) -> void:
	if bl.st != "race":
		return
	if int(bl.gseat) >= 0 and int(bl.goose) > 0 and _p(bl.goose) != null:
		_seat(bl, bl.gseat, bl.goose)


func _strike(pid: int, n: int) -> void:
	strikes[pid] = int(strikes.get(pid, 0)) + n
	strike_t[pid] = _now


func _pick_tick(bl: Dictionary, dt: float) -> void:
	var pk = _p(bl.picker)
	if pk == null:
		_start_pick(bl)
		return
	bl.pick_t += dt
	_no_sprint(pk)
	# flinch: an early {jump} with the Picker close
	for si in bl.seats.size():
		var pid: int = bl.seats[si].pid
		if pid > 0 and _pressed(pid, 1):
			var q = _p(pid)
			if q != null and _flat(q.global_position, pk.global_position) <= FLINCH_R:
				flinches[pid] = int(flinches.get(pid, 0)) + 1
				_fx("flinch", q.global_position, pid)
				_say_all("FLINCH: %s" % _nm(pid).to_upper())
				_goose(bl, si, true)
				return
			elif q != null:
				_fx("hop", q.global_position, pid)
	if not bl.stalled and bl.pick_t >= PICK_MAX and not _lab_no_stall():
		bl.stalled = true
		bl.forced = 0.0
		_strike(bl.picker, 1)
		stalls[bl.picker] = int(stalls.get(bl.picker, 0)) + 1
		_say_all("STALLING: %s +1" % _nm(bl.picker).to_upper())
	if bl.stalled:
		bl.forced += dt
		if bl.forced >= FORCE_AUTO:
			var si := _nearest_seat(bl, pk.global_position, 99.0, true)
			if si >= 0:
				_goose(bl, si, false)
				return
	var tap_g := _pressed(bl.picker, 2)
	var tap_s := _pressed(bl.picker, 4)
	if not (tap_g or tap_s):
		return
	var si := _tap_seat(bl, pk)
	if si < 0:
		return
	var s: Dictionary = bl.seats[si]
	var at := _seat_pt(bl, si)
	if tap_g and not (bl.stalled and int(s.pid) > 0):
		if pk.grab_target != null and pk.grab_target.has_meta("is_player"):
			pk._release()
		if not bl.ducks.has(si):
			bl.ducks.append(si)
		_fx("duck", at, int(s.pid), s.f)
		return
	# a slap (or a forced tap)
	if s.f != "":
		_fx("duck", at, 0, s.f)
		if s.f == "dog":
			pk.knock(LICK_KNOCK)
			_say(bl.picker, "LICK!")
		return
	if bl.ducks.size() < MIN_DUCKS and not bl.stalled:
		_fx("wobble", at, int(s.pid))
		_say(bl.picker, "DUCK FIRST  %d/%d" % [bl.ducks.size(), MIN_DUCKS])
		return
	_goose(bl, si, false)


func _no_sprint(pk) -> void:
	var inp: Dictionary = game.inputs.get(pk.peer_id, {})
	if int(inp.get("b", 0)) & 16:
		var c := inp.duplicate()
		c["b"] = int(c["b"]) & ~16
		game.inputs[pk.peer_id] = c
	var hv := Vector3(pk.linear_velocity.x, 0, pk.linear_velocity.z)
	if hv.length() > 5.8 and pk.knocked <= 0.0:
		var keep := hv.normalized() * 5.8
		pk.linear_velocity = Vector3(keep.x, pk.linear_velocity.y, keep.z)


## Which seat a Picker tap is aimed at: the nearest seat point within reach, not behind you.
func _tap_seat(bl: Dictionary, pk) -> int:
	var best := -1
	var bd := TAP_R
	for si in bl.seats.size():
		var s: Dictionary = bl.seats[si]
		if int(s.pid) <= 0 and s.f == "":
			continue
		var sp := _seat_pt(bl, si)
		var d := _flat(sp, pk.global_position)
		if d > bd:
			continue
		var to := Vector3(sp.x - pk.global_position.x, 0, sp.z - pk.global_position.z)
		if to.length() > 0.3 and pk.aim_flat.dot(to.normalized()) < -0.35:
			continue
		bd = d
		best = si
	return best


func _nearest_seat(bl: Dictionary, pos: Vector3, r: float, people_only: bool) -> int:
	var best := -1
	var bd := r
	for si in bl.seats.size():
		var s: Dictionary = bl.seats[si]
		if int(s.pid) <= 0 and (people_only or s.f == ""):
			continue
		var d := _flat(_seat_pt(bl, si), pos)
		if d < bd:
			bd = d
			best = si
	return best


# ------------------------------------------------------------------ the race

func _goose(bl: Dictionary, si: int, flinch: bool) -> void:
	var gid: int = bl.seats[si].pid
	var g = _p(gid)
	if g == null:
		return
	var pk_id: int = bl.picker
	if _goosed_by.get(pk_id, 0) == gid:
		revenge[pk_id] = int(revenge.get(pk_id, 0)) + 1
	_goosed_by[gid] = pk_id
	bl.st = "race"
	bl.goose = gid
	bl.gseat = si
	bl.up = false
	bl.pop = 0.0
	bl.flinch = flinch
	bl.race_t = 0.0
	bl.sitter = 0
	bl.settle = 0.0
	bl.slaps = 0
	bl.yanked = false
	bl.legs = {}
	bl.tripped = {}
	bl.prog = {pk_id: 0.0, gid: 0.0}
	bl.dist = {pk_id: 0.0, gid: 0.0}
	bl.wrong = {}
	var pk = _p(pk_id)
	bl.last = {pk_id: _ang(bl, pk.global_position) if pk != null else 0.0, gid: bl.seats[si].a}
	bl.pop_delay = randf_range(0.25, 0.6)
	_fx("goose", _seat_pt(bl, si), gid, pk_id)
	_say(gid, "GOOSE!  {jump}" if not flinch else "FLINCH!  RUN!", true)
	_say(pk_id, "RUN!", true)
	for pid in bl.members:
		if pid != gid and pid != pk_id:
			_say(pid, "GOOSE: %s" % _nm(gid).to_upper())
	if flinch:
		_launch(bl)


func _launch(bl: Dictionary) -> void:
	var gid: int = bl.goose
	var g = _p(gid)
	bl.up = true
	if not bl.flinch:
		var qd: float = bl.pop
		if not quick_draw.has(gid) or qd < float(quick_draw[gid]):
			quick_draw[gid] = qd
	seat_of.erase(gid)
	bl.seats[bl.gseat].pid = 0
	if g == null:
		return
	_stand(g)
	var out := _out_dir(bl, bl.gseat)
	g.global_position = _seat_pt(bl, bl.gseat) + out * 0.6 + Vector3.UP * 0.1
	g.linear_velocity = out * 1.5 + Vector3.UP * 2.5
	g.last_v = g.linear_velocity
	bl.last[gid] = _ang(bl, g.global_position)
	_fx("getup", g.global_position, gid, int(-PICKER_DIR))


func _runners(bl: Dictionary) -> Array:
	var out: Array = [bl.picker]
	if bl.up and int(bl.goose) > 0:
		out.append(bl.goose)
	return out


func _dir_of(bl: Dictionary, pid: int) -> float:
	return PICKER_DIR if pid == int(bl.picker) else -PICKER_DIR


func _race_tick(bl: Dictionary, dt: float) -> void:
	bl.race_t += dt
	var pk = _p(bl.picker)
	var g = _p(bl.goose)
	if pk == null or g == null:
		if pk == null and g != null:
			if not bl.up:
				_launch(bl)
			_seat(bl, bl.gseat, bl.goose)
			_race_done(bl, bl.goose, "left")
		elif g == null and pk != null:
			_seat(bl, bl.gseat, bl.picker)
			_race_done(bl, bl.picker, "left")
		else:
			bl.st = "done"
		return
	if not bl.up:
		bl.pop += dt
		var bot_jump: bool = _is_driven(bl.goose) and bl.pop >= float(bl.pop_delay)
		if _pressed(bl.goose, 1) or bot_jump or bl.pop >= GETUP_AUTO:
			if bl.pop >= GETUP_AUTO and not _pressed(bl.goose, 1) and not _is_driven(bl.goose):
				afk[bl.goose] = int(afk.get(bl.goose, 0)) + 1
				race_auto[bl.goose] = true   # the bot brain runs this race for them
				_say(bl.goose, "AUTOPILOT  {move}")
			elif not _is_driven(bl.goose):
				afk[bl.goose] = 0
			_launch(bl)
	# lap progress (only your way counts; backwards takes it off again)
	for r in _runners(bl):
		var q = _p(r)
		if r == int(bl.sitter) or q == null:
			continue
		var a := _ang(bl, q.global_position)
		var d := wrapf(a - float(bl.last.get(r, a)), -PI, PI)
		bl.last[r] = a
		var dd := d * _dir_of(bl, r)
		bl.prog[r] = maxf(0.0, float(bl.prog.get(r, 0.0)) + dd)
		bl.dist[r] = float(bl.dist.get(r, 0.0)) + Vector3(q.linear_velocity.x, 0, q.linear_velocity.z).length() * dt
		var w: float = bl.wrong.get(r, 0.0)
		bl.wrong[r] = clampf(w + (dt if dd < -0.0005 else -dt * 2.0), 0.0, 1.0)
	if bl.up:
		_rush(g)
	if _debug and fmod(float(bl.race_t), 1.0) < dt:
		var gi: Dictionary = game.inputs.get(bl.goose, {})
		_dbg("  race t=%.1f goose %s up=%s pos=%s v=%.1f kn=%.1f frz=%s m=%s | picker pos=%s v=%.1f" % [bl.race_t, _nm(bl.goose), bl.up, g.global_position.snapped(Vector3.ONE * 0.1), g.linear_velocity.length(), g.knocked, g.freeze, gi.get("m", "-"), pk.global_position.snapped(Vector3.ONE * 0.1), pk.linear_velocity.length()])
	_legs_tick(bl)
	# sitting
	if int(bl.sitter) == 0:
		var tries: Array = []
		for r in _runners(bl):
			var q = _p(r)
			if q == null or not _pressed(r, 8) or q.knocked > 0.0:
				continue
			var d := _flat(q.global_position, _seat_pt(bl, bl.gseat))
			if d > SIT_R:
				continue
			if float(bl.prog.get(r, 0.0)) < UNLOCK * TAU:
				_say(r, "ALL THE WAY ROUND")
				continue
			tries.append([d, 0 if r == int(bl.picker) else 1, r])
		if not tries.is_empty():
			tries.sort_custom(func(x, y): return x[0] < y[0] - 0.001 or (absf(x[0] - y[0]) <= 0.001 and x[1] < y[1]))
			_sit_down(bl, int(tries[0][2]))
	else:
		_settle_tick(bl, dt)
		if bl.st != "race":
			return
	if bl.race_t >= RACE_MAX and int(bl.sitter) == 0:
		var pp: float = bl.prog.get(bl.picker, 0.0)
		var gp: float = bl.prog.get(bl.goose, 0.0) if bl.up else 0.0
		var w: int = bl.goose if gp > pp else bl.picker
		if not bl.up:
			_launch(bl)
		var other: int = bl.picker if w == int(bl.goose) else bl.goose
		var o = _p(other)
		if o != null:
			_stand(o)
		_seat(bl, bl.gseat, w)
		_race_done(bl, w, "photo")


func _rush(g, mult := GOOSE_RUSH) -> void:
	if g.knocked > 0.0 or g.grab_target != null:
		return
	var inp: Dictionary = game.inputs.get(g.peer_id, {})
	var m: Vector2 = inp.get("m", Vector2.ZERO)
	if m.length() < 0.1:
		return
	var spd: float = P_SPEED * (P_SPRINT if int(inp.get("b", 0)) & 16 else 1.0)
	g.apply_central_force(Vector3(m.x, 0, m.y).limit_length(1.0) * spd * (mult - 1.0) * P_ACCEL * g.mass)


func _sit_down(bl: Dictionary, pid: int) -> void:
	var p = _p(pid)
	if p.grab_target != null:
		p._release()
	bl.sitter = pid
	bl.settle = 0.0
	bl.slaps = 0
	bl.held_since = -1.0
	bl.seats[bl.gseat].pid = pid
	seat_of[pid] = [bl.i, bl.gseat]
	_stand(p)
	p.global_position = _seat_pt(bl, bl.gseat)
	p.linear_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO
	_fx("sit", p.global_position, pid)


## The 0.5 s after someone sits: Lawn Chairs grip, the loser can yank them off.
func _settle_tick(bl: Dictionary, dt: float) -> void:
	var sid: int = bl.sitter
	var p = _p(sid)
	bl.settle += dt
	var tgt := _seat_pt(bl, bl.gseat)
	var holder := 0
	for q in players():
		if q.grab_target == p:
			if not in_round(q.peer_id):
				q._release()   # benched hecklers can't yank a sitter
				continue
			holder = q.peer_id
	if holder != 0:
		if float(bl.held_since) < 0.0:
			bl.held_since = _now
		elif _now - float(bl.held_since) >= TUG_MIN:
			_yank(bl, holder)   # held on long enough: off you come
			return
	else:
		bl.held_since = -1.0
	if p.knocked >= 1.2:
		if float(bl.held_since) < 0.0 or _now - float(bl.held_since) < TUG_MIN:
			p.knocked = 0.0
			p.linear_velocity = Vector3.ZERO
		else:
			_yank(bl, holder)
			return
	if p.global_position.distance_to(tgt) > UNSEAT_DIST:
		_yank(bl, holder)
		return
	# your own feet don't help (or hurt) while you settle in
	var inp: Dictionary = game.inputs.get(sid, {})
	if inp.get("m", Vector2.ZERO) != Vector2.ZERO:
		var c := inp.duplicate()
		c["m"] = Vector2.ZERO
		game.inputs[sid] = c
	var grip: float = GRIP_SETTLE * p.strength() / 420.0
	var f: Vector3 = (tgt - p.global_position) * K_SEAT * p.mass - p.linear_velocity * D_SEAT * p.mass
	p.apply_central_force(f.limit_length(grip))
	if p.grab_target != null:
		p._release()
	if bl.settle >= SETTLE:
		_seat(bl, bl.gseat, sid)
		_fx("safe", tgt, sid)
		_race_done(bl, sid, "sat")


func _yank(bl: Dictionary, by: int) -> void:
	var sid: int = bl.sitter
	bl.sitter = 0
	bl.yanked = true
	bl.seats[bl.gseat].pid = 0
	seat_of.erase(sid)
	var p = _p(sid)
	_stand(p)
	if p != null:
		bl.last[sid] = _ang(bl, p.global_position)
		var y = _p(by)
		if y != null:
			var to: Vector3 = y.global_position - p.global_position
			to.y = 0.0
			if y.grab_target == p:
				y._release()
			p.apply_central_impulse((to.normalized() * 2.5 + Vector3.UP * 2.0) * p.mass)
		p.knock(0.4)
	_say_all("YANKED: %s" % _nm(sid).to_upper())
	if Net.lab == "ddg_race":
		lab_m["_yanks"] = int(lab_m.get("_yanks", 0)) + 1


func _race_done(bl: Dictionary, winner: int, how: String) -> void:
	var pk: int = bl.picker
	var gid: int = bl.goose
	var loser: int = gid if winner == pk else pk
	var gold: bool = bl.golden
	var n_strikes := GOLDEN_STRIKES if gold else 1
	var n_pies := GOLDEN_PIES if gold else 1
	race_wins[winner] = int(race_wins.get(winner, 0)) + 1
	pies[winner] = mini(PIE_MAX, int(pies.get(winner, 0)) + n_pies)
	# Sandbagger: lost a race while walking
	var lt: float = maxf(float(bl.race_t) - (float(bl.pop) if loser == gid else 0.0), 0.5)
	if float(bl.dist.get(loser, 99.0)) / lt < 4.0 and how != "left":
		sandbag[loser] = int(sandbag.get(loser, 0)) + 1
	var txt := ""
	if winner == gid:
		_strike(pk, n_strikes)
		txt = "HOME: %s   %s +%d" % [_nm(gid).to_upper(), _nm(pk).to_upper(), n_strikes]
	else:
		bl.picker = gid
		if gold:
			_strike(gid, n_strikes)
		txt = "SAFE: %s" % _nm(pk).to_upper() + ("   %s +%d" % [_nm(gid).to_upper(), n_strikes] if gold else "")
	if how == "photo":
		txt = "PHOTO!  " + txt
	_say_all(txt)
	_dbg("R%d race %d %s (%s) t=%.1f prog p=%.2f g=%.2f" % [round_n, int(bl.race) + 1, txt, how, float(bl.race_t), float(bl.prog.get(pk, 0.0)) / TAU, float(bl.prog.get(gid, 0.0)) / TAU])
	var lp = _p(loser)
	if lp != null:
		_stand(lp)
		seat_of.erase(loser)
	_lab_race_log(bl, winner, how)
	bl.race += 1
	bl.st = "result"
	bl.t = RESULT_T
	bl.sitter = 0
	bl.goose = 0
	bl.up = false
	race_auto.erase(gid)
	if int(afk.get(gid, 0)) >= 2:
		autopilot[gid] = true


func _legs_tick(bl: Dictionary) -> void:
	for si in bl.seats.size():
		var pid: int = bl.seats[si].pid
		if pid <= 0 or pid == int(bl.sitter) or (pid == int(bl.goose) and not bl.up):
			continue
		if _pressed(pid, 4) and not bl.legs.has(pid):
			bl.legs[pid] = [_now + LEG_T, si]
			var base := _seat_pt(bl, si) + _out_dir(bl, si) * LEG_BASE
			_fx_all("_c_leg", [base, _out_dir(bl, si), pid])
	for pid in bl.legs:
		var lg: Array = bl.legs[pid]
		if _now > float(lg[0]):
			continue
		var si: int = lg[1]
		var a := _seat_pt(bl, si) + _out_dir(bl, si) * LEG_BASE
		var b := a + _out_dir(bl, si) * LEG_LEN
		for r in _runners(bl):
			var q = _p(r)
			if q == null or bl.tripped.has(r) or r == int(bl.sitter) or q.knocked > 0.0 or _now < float(bl.get("leg_guard", 0.0)):
				continue
			var pos: Vector3 = q.global_position
			var ab := Vector2(b.x - a.x, b.z - a.z)
			var ap := Vector2(pos.x - a.x, pos.z - a.z)
			var t := clampf(ap.dot(ab) / ab.length_squared(), 0.0, 1.0)
			if (ap - ab * t).length() <= LEG_HIT:
				bl.tripped[r] = pid
				bl["leg_guard"] = _now + LEG_GUARD
				lg[0] = 0.0
				var hv := Vector3(q.linear_velocity.x, 0, q.linear_velocity.z)
				q.knock(TRIP_KNOCK)
				q.apply_central_impulse((hv.normalized() * 3.0 + Vector3.UP * 1.5) * q.mass)
				trips[pid] = int(trips.get(pid, 0)) + 1
				_fx("trip", pos, r, pid)
				_say_all("TRIP: %s" % _nm(r).to_upper())
				if Net.lab == "ddg_balance":
					lab_m["_trips"] = int(lab_m.get("_trips", 0)) + 1
				break


func on_slap(a, b) -> void:
	if stage == "roast" and geese.has(a.peer_id) and not roasted.has(a.peer_id):
		b.apply_central_impulse((a.facing * 6.0 + Vector3.UP * 2.5) * (SMACK_X - 1.0) * b.mass)
		return
	for bl in blankets:
		if bl.st != "race":
			continue
		var r := _runners(bl)
		if r.has(a.peer_id) and r.has(b.peer_id):
			if Net.lab == "ddg_balance":
				lab_m["_cross_slaps"] = int(lab_m.get("_cross_slaps", 0)) + 1
		if int(bl.sitter) == b.peer_id:
			bl.slaps += 1
			if int(bl.slaps) >= SLAPS_TO_UNSEAT:
				_yank(bl, a.peer_id)
			else:
				b.linear_velocity = Vector3.ZERO
				b.knocked = 0.0
	if seat_of.has(b.peer_id) and b.freeze:
		b.knocked = 0.0


# ================================================================== the roast

func _start_reveal() -> void:
	stage = "reveal"
	stage_t = REVEAL_T
	geese = []
	for bl in blankets:
		var best := 0
		var bs := -1
		var bt := -1.0
		for pid in bl.members:
			if _p(pid) == null:
				continue
			var s := int(strikes.get(pid, 0))
			var t := float(strike_t.get(pid, -1.0))
			if s > bs or (s == bs and t > bt):
				bs = s
				bt = t
				best = pid
		if best != 0 and not geese.has(best):
			geese.append(best)
	_unseat_all()
	_clear_phys_blankets()
	for gid in geese:
		doneness[gid] = 0.0
		roasts[gid] = int(roasts.get(gid, 0)) + 1
	var names: Array = []
	for gid in geese:
		names.append(_nm(gid).to_upper())
	if names.is_empty():
		game.announce("NO GOOSE", true)
		stage = "end"
		stage_t = 0.5
		_end_winners = []
		return
	game.announce("FINAL GOOSE: %s" % " + ".join(PackedStringArray(names)), true)
	_fx("reveal", GRILL + Vector3.UP * 2.0, 0)
	_place_roast()


func _clear_phys_blankets() -> void:
	for bl in blankets:
		for n in bl.phys:
			if is_instance_valid(n):
				_phys.erase(n)
				n.queue_free()
		bl.phys = []


func _roasters() -> Array:
	var out: Array = []
	for pid in everyone():
		if not geese.has(pid):
			out.append(pid)
	return out


func _place_roast() -> void:
	hold_pos = {}
	var k := 0
	for gid in geese:
		var off := Vector3((k - (geese.size() - 1) * 0.5) * 1.4, 0, 0)
		hold_pos[gid] = GRILL + off + Vector3.UP * (BARS_Y + 0.95)
		k += 1
	var rs := _roasters()
	var nr := rs.size()
	roast_cfg = _roast_scale(nr, geese.size())
	for i in nr:
		var a := TAU * (i + 0.5) / maxf(nr, 1.0) - PI * 0.5
		hold_pos[rs[i]] = GRILL + Vector3(cos(a), 0, sin(a)) * (SAUCE_R + 0.4) + Vector3.UP * 1.0
	for pid in hold_pos:
		var p = _p(pid)
		if p != null:
			if p.grab_target != null:
				p._release()
			respawn(p, hold_pos[pid])
	# pools: server colliders (a low solid tub)
	for i in int(roast_cfg[0]):
		var pc := _pool_center(i)
		var sb := StaticBody3D.new()
		var cs := CollisionShape3D.new()
		var sh := CylinderShape3D.new()
		sh.radius = POOL_R
		sh.height = 0.35
		cs.shape = sh
		sb.add_child(cs)
		sb.position = pc + Vector3.UP * 0.175
		_add_phys(sb)
	# a taller rim for small lobbies (and two geese): jump + flap to get out
	var extra := float(roast_cfg[3])
	if extra > 0.0:
		var segs := 24
		for j in segs:
			var ra := TAU * j / segs
			var rp := GRILL + Vector3(cos(ra), 0, sin(ra)) * (GRILL_R - 0.12) + Vector3.UP * (BARS_Y + RIM_H + extra * 0.5)
			_box_body(Vector3(0.24, extra, GRILL_R * TAU / segs + 0.05), rp, -ra)


func _roast_scale(nr: int, n_geese := 1) -> Array:
	var tab: Array = ROAST_SCALE_TWO if n_geese >= 2 else ROAST_SCALE
	for row in tab:
		if nr <= int(row[0]):
			return [row[1], row[2], row[3], row[4]]
	return [2, 10.0, 5.0, 0.0]


func _pool_center(i: int) -> Vector3:
	return GRILL + Vector3(float(roast_cfg[1]) * (1.0 if i == 0 else -1.0), 0, 0)


func _hold_tick() -> void:
	for pid in hold_pos:
		var p = _p(pid)
		if p != null:
			p.global_position = hold_pos[pid]
			p.linear_velocity = Vector3.ZERO
			p.last_v = Vector3.ZERO


func _start_roast() -> void:
	stage = "roast"
	hold_pos = {}
	roast_left = ROAST_T_SHORT if Net.short_rounds else (ROAST_T_TWO if geese.size() >= 2 else ROAST_T)
	if _roast_lab():
		roast_left = ROAST_T_TWO if geese.size() >= 2 else ROAST_T
	_refill_t = 0.0
	var rs := _roasters()
	rs.shuffle()
	var nb := roundi(rs.size() * BOT_BLOCKERS)
	if nb == 0 and randf() < LONE_BLOCKER:
		nb = 1   # a lone roaster bot blocks most of the time
	_blockers = rs.slice(0, nb)
	if FREE_BOTTLE:
		for rid in _roasters():
			var r = _p(rid)
			if r != null and r.grab_target == null:
				_hand_ammo(r, "bottle", randi() % TABLES.size())
	game.announce("ROAST!")


func _on_grill(p) -> bool:
	var pos: Vector3 = p.global_position
	return _flat(pos, GRILL) < GRILL_R - 0.2 and pos.y > BARS_Y + 0.4 and pos.y < BARS_Y + 2.2


func _roast_tick(dt: float) -> void:
	roast_left -= dt
	_refill_t += dt
	if _refill_t >= REFILL_EVERY:
		_refill_t = 0.0
		for t in tables:
			if int(t[0]) < TABLE_BOTTLES:
				t[0] = int(t[0]) + 1
			elif int(t[1]) < TABLE_BALLOONS:
				t[1] = int(t[1]) + 1
	var live: Array = []
	for gid in geese:
		if _p(gid) != null and not roasted.has(gid) and not escaped.has(gid):
			live.append(gid)
	# heat and hot feet (anyone on the bars)
	for p in players():
		if _on_grill(p):
			var pid: int = p.peer_id
			if live.has(pid):
				doneness[pid] = minf(100.0, float(doneness.get(pid, 0.0)) + HEAT * dt)
			hop_t[pid] = float(hop_t.get(pid, 0.0)) + dt
			if float(hop_t[pid]) >= HOP_EVERY:
				hop_t[pid] = 0.0
				if p.knocked <= 0.0 and p._ground() != null and absf(p.linear_velocity.y) < 0.5 and not (_pressed(pid, 1)):
					p.apply_central_impulse(Vector3.UP * HOP_V * p.mass)
					_fx("sizzle", p.global_position + Vector3.DOWN * 0.8, pid)
	for gid in live:
		_goose_moves(gid)
		_wriggle(gid)
		if _debug and fmod(roast_left, 0.5) < dt:
			var gg = _p(gid)
			_dbg("  goose %d pos %s v %s kn %.1f on %s held %s" % [gid, gg.global_position.snapped(Vector3.ONE * 0.1), gg.linear_velocity.snapped(Vector3.ONE * 0.1), gg.knocked, _on_grill(gg), _held_by.get(gid, 0)])
	_ammo_tick()
	# pools and the end
	for gid in live:
		var g = _p(gid)
		for i in int(roast_cfg[0]):
			var pc := _pool_center(i)
			if _flat(g.global_position, pc) < POOL_R + 0.45 and g.global_position.y < 2.2:
				escaped.append(gid)
				escapes[gid] = int(escapes.get(gid, 0)) + 1
				_fx("pool", pc + Vector3.UP * 0.4, gid)
				game.announce("THE GOOSE IS LOOSE!  %s" % _nm(gid).to_upper(), true)
				break
		if not escaped.has(gid) and float(doneness.get(gid, 0.0)) >= 100.0:
			_roast_done(gid, "early")
	var still := 0
	for gid in geese:
		if _p(gid) != null and not roasted.has(gid) and not escaped.has(gid):
			still += 1
	if still > 0 and roast_left <= 0.0:
		for gid in geese:
			if _p(gid) != null and not roasted.has(gid) and not escaped.has(gid):
				_roast_done(gid, "clock")
		still = 0
	if still == 0:
		_finish_roast()


func _roast_done(gid: int, how: String) -> void:
	roasted.append(gid)
	var g = _p(gid)
	if g != null:
		if g.grab_target != null:
			g._release()
		g.knock(3.0)
		_fx("roasted", g.global_position, gid)
	if how == "clock":
		game.announce("DINNER'S READY!", true)
	if _roast_lab() and how == "early":
		lab_m["_early"] = int(lab_m.get("_early", 0)) + 1


func _finish_roast() -> void:
	stage = "end"
	stage_t = END_T
	_clear_ammo()
	var esc: Array = []
	for gid in escaped:
		if _p(gid) != null:
			esc.append(gid)
	# One chef: the most roast points this round, ties to whoever got there first (_round_chef is kept in
	# reach order by bump()). Nobody sauced it: the cleanest roaster (fewest strikes, then most races won)
	# takes the round, so a round (and a sudden death) always has a winner.
	var chef := 0
	var top := 0.0
	for pid in _round_chef:
		if float(_round_chef[pid]) > top and not geese.has(pid) and _p(pid) != null:
			top = float(_round_chef[pid])
			chef = pid
	if not esc.is_empty():
		_end_winners = esc
	elif chef != 0:
		_end_winners = [chef]
		game.announce("ROASTED!  TOP CHEF: %s" % _nm(chef).to_upper(), true)
	else:
		var best := 0
		for pid in _roasters():
			if _p(pid) == null:
				continue
			if best == 0 or int(strikes.get(pid, 0)) < int(strikes.get(best, 0)) \
					or (int(strikes.get(pid, 0)) == int(strikes.get(best, 0)) and int(race_wins.get(pid, 0)) > int(race_wins.get(best, 0))):
				best = pid
		_end_winners = [best] if best != 0 else []
		game.announce("ROASTED!  CLEAN PLATE: %s" % _nm(best).to_upper() if best != 0 else "ROASTED!", true)
	_lab_roast_log(esc)
	_dbg("R%d roast (%d players, left %.1f s): geese %s esc %s roasted %s dn %s pts %s tb %d" % [round_n, everyone().size(), roast_left, geese, esc, roasted, doneness, round_points, int(lab_m.get("_throwbacks", 0))])


func _goose_moves(gid: int) -> void:
	var g = _p(gid)
	if g == null:
		return
	var inp: Dictionary = game.inputs.get(gid, {})
	if int(inp.get("b", 0)) & 16:
		var c := inp.duplicate()
		c["b"] = int(c["b"]) & ~16
		game.inputs[gid] = c   # geese waddle: no sprint...
	_rush(g, GOOSE_WADDLE)     # ...and a bit slower
	var on_ground: bool = g._ground() != null
	if on_ground:
		flap_used[gid] = false
	elif _pressed(gid, 1) and not bool(flap_used.get(gid, false)) and g.knocked <= 0.0 and g.linear_velocity.y < FLAP_MAX_VY:
		flap_used[gid] = true
		g.linear_velocity.y = maxf(g.linear_velocity.y, 0.0) + FLAP_V
		_fx("flap", g.global_position, gid)
	if _pressed(gid, 8) and _now >= float(honk_cd.get(gid, 0.0)):
		honk_cd[gid] = _now + HONK_CD
		_honk_at(g)


func _honk_at(g) -> void:
	var gid: int = g.peer_id
	var loud := clampf(voice_level(gid) / HONK_LOUD, 0.0, 1.0)
	var r := lerpf(HONK_R, HONK_R_MAX, loud)
	_release_grabbers(g)
	for q in players():
		if q == g:
			continue
		var d: Vector3 = q.global_position - g.global_position
		d.y = 0.0
		if d.length() < r:
			var dir := d.normalized() if d.length() > 0.05 else Vector3(1, 0, 0)
			q.apply_central_impulse((dir * HONK_V + Vector3.UP * 1.5) * q.mass)
			q.knock(0.4)
	_fx("honk", g.global_position, gid, r)
	if _roast_lab():
		lab_m["_honks"] = int(lab_m.get("_honks", 0)) + 1


## Any grab on the Goose breaks after WRIGGLE_T; then that roaster can't grab it again for a while.
## Throwing it back onto the grill is worth THROWBACK_PTS.
func _wriggle(gid: int) -> void:
	var g = _p(gid)
	var holder := 0
	for q in players():
		if q.grab_target == g:
			var key := "%d:%d" % [gid, q.peer_id]
			if _now < float(regrab.get(q.peer_id, 0.0)) or not in_round(q.peer_id):
				q._release()
				continue
			if not grab_start.has(key):
				grab_start[key] = _now
			if _now - float(grab_start[key]) >= WRIGGLE_T:
				q._release()
				regrab[q.peer_id] = _now + REGRAB_CD
				grab_start.erase(key)
				_fx("honk", g.global_position, gid, 0.0)
				continue
			holder = q.peer_id
		else:
			grab_start.erase("%d:%d" % [gid, q.peer_id])
	var was: int = _held_by.get(gid, 0)
	if was != 0 and holder == 0 and g.knocked > 1.0:
		throwback[gid] = [was, _now, not _on_grill(g)]
		regrab[was] = _now + REGRAB_CD
	_held_by[gid] = holder
	var tb = throwback.get(gid)
	if tb != null:
		if _now - float(tb[1]) > THROWBACK_WINDOW:
			throwback.erase(gid)
		elif bool(tb[2]) and _on_grill(g):
			throwback.erase(gid)
			var by: int = tb[0]
			_score(by, THROWBACK_PTS)
			doneness[gid] = minf(100.0, float(doneness.get(gid, 0.0)) + 5.0)
			_say_all("BACK ON THE GRILL!  +%d" % int(THROWBACK_PTS))
			if _roast_lab():
				lab_m["_throwbacks"] = int(lab_m.get("_throwbacks", 0)) + 1


# ------------------------------------------------------------------ ammo

func _ammo_tick() -> void:
	for p in players():
		var pid: int = p.peer_id
		if geese.has(pid) or p.knocked > 0.0 or p.grab_target != null:
			continue
		if _pressed(pid, 2):
			for ti in TABLES.size():
				var tp: Vector3 = TABLES[ti]
				if _flat(p.global_position, tp) > TABLE_R:
					continue
				var hand: Vector3 = p.global_position + p.aim_flat * 0.8
				var want_balloon: bool = _flat(hand, tp + Vector3(0.65, 0, 0)) < _flat(hand, tp + Vector3(-0.6, 0, 0))
				if _bot_wants_balloon(pid):
					want_balloon = true
				var t: Array = tables[ti]
				if want_balloon and int(t[1]) > 0:
					t[1] = int(t[1]) - 1
					_hand_ammo(p, "balloon", ti)
				elif int(t[0]) > 0:
					t[0] = int(t[0]) - 1
					_hand_ammo(p, "bottle", ti)
				elif int(t[1]) > 0:
					t[1] = int(t[1]) - 1
					_hand_ammo(p, "balloon", ti)
				break
		elif _pressed(pid, 8) and int(pies.get(pid, 0)) > 0:
			pies[pid] = int(pies[pid]) - 1
			_hand_ammo(p, "pie", 0)
	for eid in ammo.keys():
		var e = game.entities.get(eid)
		if e == null or not is_instance_valid(e):
			ammo.erase(eid)
			continue
		if int(e.get_meta("grabbers", 0)) > 0:
			ammo[eid]["free_t"] = _now
		elif _now - float(ammo[eid]["free_t"]) > AMMO_LIFE:
			ammo.erase(eid)
			game.despawn(eid)


func _hand_ammo(p, kind: String, ti: int) -> void:
	var pos: Vector3 = p.global_position + p.facing * 0.9 + Vector3.UP * 0.45
	var d: Dictionary
	match kind:
		"bottle":
			if ti == 0:
				d = {"name": "", "model": "food/bottle-ketchup", "parts": [{"shape": "box", "size": Vector3(0.14, 0.34, 0.14), "color": Color(0.85, 0.1, 0.08)}]}
			else:
				d = {"name": "", "parts": [{"shape": "cyl", "radius": 0.08, "height": 0.34, "color": Color(1.0, 0.82, 0.1)}]}
			d["mass"] = 0.6
		"pie":
			d = {"name": "", "model": "food/pie", "mass": 1.5, "parts": [{"shape": "cyl", "radius": 0.28, "height": 0.12, "color": Color(0.85, 0.65, 0.35)}]}
		_:
			d = {"name": "", "mass": 0.8, "splat_fx": "splash", "parts": [{"shape": "sphere", "radius": 0.18, "color": Color(0.3, 0.6, 1.0)}]}
	d.merge({"fragility": 0.0, "splat": true, "bounce": 0.0})
	var e = game.spawn("prop", pos, d)
	e.set_meta("ddg", kind)
	e.set_meta("last_toucher", p.peer_id)
	ammo[e.eid] = {"kind": kind, "free_t": _now}
	p._grab(e)


func _clear_ammo() -> void:
	for eid in ammo.keys():
		game.despawn(eid)
	ammo.clear()


func on_splat(prop, body) -> void:
	if stage != "roast" or not body.has_meta("is_player"):
		return
	var gid: int = body.peer_id
	if not geese.has(gid) or roasted.has(gid) or escaped.has(gid):
		return
	var who: int = prop.get_meta("last_toucher", 0)
	if who == 0 or geese.has(who):
		return
	if not in_round(who):
		_fx("sauce", body.global_position, gid, prop.get_meta("ddg", ""))   # a benched heckler: a splat, no say in it
		return
	var kind: String = prop.get_meta("ddg", "")
	var v: Vector3 = prop.last_v
	match kind:
		"bottle":
			doneness[gid] = minf(100.0, float(doneness.get(gid, 0.0)) + float(roast_cfg[2]))
			body.knocked = minf(body.knocked, BOTTLE_KNOCK)
			_score(who, BOTTLE_PTS)
		"pie":
			doneness[gid] = minf(100.0, float(doneness.get(gid, 0.0)) + PIE_DN)
			body.knock(PIE_KNOCK)
			_score(who, PIE_PTS)
		"balloon":
			doneness[gid] = maxf(0.0, float(doneness.get(gid, 0.0)) + BALLOON_DN)
			var dir := Vector3(v.x, 0, v.z).normalized() if Vector3(v.x, 0, v.z).length() > 0.1 else Vector3(1, 0, 0)
			body.linear_velocity = dir * BALLOON_V + Vector3.UP * 4.0
			body.knock(0.6)
			cools[who] = int(cools.get(who, 0)) + 1
	_fx("sauce", body.global_position, gid, kind)


func _score(pid: int, n: float) -> void:
	add_points(pid, n)
	bump(chef_pts, pid, n)
	bump(_round_chef, pid, n)


# ================================================================== joins, leaves, bounds

func on_player_spawned(p) -> void:
	if phase != "play" or stage == "pre":
		return
	var pid: int = p.peer_id
	for bl in blankets:
		if bl.members.has(pid):
			return
	if not spectators.has(pid):
		spectators.append(pid)
	respawn(p, Vector3(randf_range(-3, 3), 1.2, BLANKET_Z + HEDGE_R + 3.0))


## Benched players (a mid-round joiner, or everyone outside a sudden-death round) watch from the strip
## between the blanket and the grill.
func bench_spot(_p):
	return Vector3(randf_range(-3, 3), 1.2, BLANKET_Z + HEDGE_R + 3.0)


func on_player_fell(p) -> void:
	_back_in(p)


func _back_in(p) -> void:
	var pid: int = p.peer_id
	if seat_of.has(pid):
		return
	if stage == "roast" or stage == "reveal":
		respawn(p, GRILL + Vector3(0, 1.0, -SAUCE_R - 1.0))
		return
	for bl in blankets:
		if bl.members.has(pid):
			respawn(p, _lane_pt(bl, _ang(bl, p.global_position)) + Vector3.UP * 1.0)
			return
	respawn(p, Vector3(0, 1.2, BLANKET_Z + HEDGE_R + 3.0))


var _out_t := {}


func _bounds_tick() -> void:
	for p in players():
		var pos: Vector3 = p.global_position
		var out := absf(pos.x) > YARD - 0.3 or absf(pos.z) > YARD - 0.3 or pos.y < -2.0
		if out:
			_out_t[p.peer_id] = float(_out_t.get(p.peer_id, 0.0)) + get_physics_process_delta_time()
			if float(_out_t[p.peer_id]) > 1.5:
				_out_t[p.peer_id] = 0.0
				_back_in(p)
		else:
			_out_t.erase(p.peer_id)


# ================================================================== voice

func _honk_voice() -> String:
	return "honk" if Voice.EFFECTS.has("honk") else "helium"


func voice_fx(pid: int) -> String:
	if phase == "play" or phase == "post":
		if (stage in ["reveal", "roast", "end", "over"]) and geese.has(pid):
			return _honk_voice()
		for bl in blankets:
			if bl.st == "race" and int(bl.goose) == pid:
				return _honk_voice()
	return super(pid)


# ================================================================== HUD, results

func timeout_winners() -> Array:
	return _end_winners


func _round_result_text() -> String:
	if sudden_death or _last_winners.is_empty():
		return super()
	var why := "THE GOOSE ESCAPED" if escaped.has(_last_winners[0]) else ("TOP CHEF" if float(_round_chef.get(_last_winners[0], 0.0)) > 0.0 else "CLEAN PLATE")
	return "ROUND %d: %s  ·  %s" % [round_n, _names(_last_winners), why]


## HUD: only what you need now (owner, 2026-11-29). The round, then one short status: the race count per
## blanket (and GOLDEN), or nothing in the roast (the roast clock is the timer; doneness is the thermometer
## on the Goose, strikes are the feathers on everyone). Your own strikes / pies / key chips: prompt_for().
func round_lines() -> Array:
	var out: Array = []
	if stage in ["sit", "circle"]:
		var parts: Array = []
		for bl in blankets:
			var pre: String = ("%s " % ["A", "B"][int(bl.i)]) if blankets.size() > 1 else ""
			if bl.st == "done":
				parts.append(pre + "DONE")
				continue
			parts.append(pre + "RACE %d/%d%s" % [mini(int(bl.race) + 1, races), races, "  GOLDEN" if bl.golden else ""])
		if not parts.is_empty():
			out.append("   ".join(PackedStringArray(parts)))
	return out


func hud() -> Dictionary:
	var h := super.hud()
	var lines: Array = ["SUDDEN DEATH" if sudden_death else "ROUND %d/%d" % [maxi(round_n, 1), ROUNDS]]
	lines.append_array(round_lines())
	h["lines"] = lines
	h["timer"] = roast_left if stage == "roast" else -1.0
	return h


func extra_results() -> Array:
	var lines: Array = []
	var shown := 0
	var fame: Array = [
		[chef_pts, "Top Chef: %s (%d roast points)", "fame"],
		[escapes, "The Goose Is Loose: %s", "fame"],
		[race_wins, "Lap Legend: %s (%d races won)", "fame"],
		[revenge, "Revenge Goose: %s", "fame"],
		[roasts, "Christmas Dinner: %s (%d roasts)", "shame"],
		[trips, "Leg Day: %s (%d trips)", "shame"],
		[flinches, "Flinched: %s (%d)", "shame"],
		[cools, "Accidental Firefighter: %s (%d)", "shame"],
		[stalls, "Stalling: %s", "shame"],
		[sandbag, "Sandbagger: %s", "shame"],
	]
	for row in fame:
		if shown >= 6:
			break
		var d: Dictionary = row[0]
		var live := {}
		for k in d:
			if float(d[k]) > 0.0:
				live[k] = d[k]
		if live.is_empty():
			continue
		if award(lines, live, row[1], row[2]) != 0:
			shown += 1
		if row[1].begins_with("Top Chef") and not quick_draw.is_empty() and shown < 6:
			var best := 0
			var bt := 99.0
			for pid in quick_draw:
				if float(quick_draw[pid]) < bt:
					bt = float(quick_draw[pid])
					best = pid
			if best != 0:
				lines.append("Quick Draw: %s (%.2f s)" % [_nm(best), bt])
				note(best, "Quick Draw", "fame")
				shown += 1
	lines.append_array(blame_lines())
	return lines


# ================================================================== sync (server -> clients)

func _fx_all(method: String, args: Array) -> void:
	if not Net.dedicated:
		callv(method, args)
	var peers := multiplayer.get_peers() if multiplayer.has_multiplayer_peer() else PackedInt32Array()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			callv("rpc_id", [pid, method] + args)


func _fx(kind: String, pos: Vector3, pid: int, extra = 0) -> void:
	_fx_all("_c_fx", [kind, pos, pid, extra])


func _say(pid: int, text: String, big := false) -> void:
	if pid == _my_id() and not Net.dedicated:
		_c_say(text, big)
	elif Net.players.has(pid) and multiplayer.has_multiplayer_peer() and multiplayer.get_peers().has(pid):
		rpc_id(pid, "_c_say", text, big)


var _debug := OS.has_environment("DDG_DEBUG")



func _dbg(t: String) -> void:
	if _debug:
		print("[ddg %.1f w%.1f] %s" % [_now, Time.get_ticks_msec() / 1000.0, t])


func _say_all(text: String) -> void:
	_dbg(text)
	game.announce(text)


func _my_id() -> int:
	return multiplayer.get_unique_id() if multiplayer.has_multiplayer_peer() else 1


func _broadcast_state() -> void:
	var bls: Array = []
	for bl in blankets:
		var seats: Array = []
		for s in bl.seats:
			seats.append([snappedf(float(s.get("a", 0.0)), 0.001), int(s.pid), str(s.f)])
		var pr := {}
		for pid in bl.prog:
			pr[pid] = snappedf(float(bl.prog[pid]) / TAU, 0.02)
		bls.append({"c": bl.c, "s": seats, "pk": bl.picker, "st": bl.st, "r": bl.race, "g": bl.goose, "gs": bl.gseat,
			"pr": pr, "dk": bl.ducks.size(), "pt": snappedf(maxf(PICK_MAX - float(bl.pick_t), 0.0), 0.5) if bl.st == "pick" else 0.0,
			"stl": bl.stalled, "up": bl.up, "set": bl.sitter, "gold": bl.golden, "used": bl.legs.keys()})
	var dn := {}
	for gid in doneness:
		dn[gid] = int(doneness[gid])
	var d := {"st": stage, "n": round_n, "ph": phase, "bl": bls, "k": strikes.duplicate(), "gz": geese.duplicate(), "dn": dn,
		"pies": pies.duplicate(), "rt": snappedf(roast_left, 0.5), "pools": [int(roast_cfg[0]), float(roast_cfg[1])], "rim": float(roast_cfg[3]),
		"tb": tables.duplicate(true), "esc": escaped.duplicate(), "rst": roasted.duplicate(), "hcd": _honk_ready()}
	_sent_t += 0.1
	if d.hash() == _last_sent.hash() and _sent_t < 2.0:
		return
	_last_sent = d
	_sent_t = 0.0
	_fx_all("_c_state", [d])


func _honk_ready() -> Array:
	var out: Array = []
	for gid in geese:
		if _now >= float(honk_cd.get(gid, 0.0)):
			out.append(gid)
	return out


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_state(d: Dictionary) -> void:
	_cl = d


@rpc("authority", "call_remote", "reliable")
func _c_say(text: String, big: bool) -> void:
	if game != null and game.hud != null:
		game.hud.announce(text, big)


@rpc("authority", "call_remote", "unreliable")
func _c_fx(kind: String, pos: Vector3, pid: int, extra) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var me := _my_id()
	match kind:
		"duck":
			if str(extra) == "gnome":
				Audio.at("impact_light", pos, 0.8, 1.6)
			elif str(extra) == "dog":
				Audio.at("kart_beep", pos, 0.8, 1.4)
			else:
				Audio.at(_quack, pos, 0.8, 1.5)
			_puff(pos + Vector3.UP * 0.9, 6, Color(1, 1, 1), 1.5)
		"wobble":
			Audio.at("slap", pos, 0.5)
		"goose":
			Audio.at(_honk, pos, 1.2, 1.0)
			Audio.at("slap", pos, 1.0)
			_puff(pos + Vector3.UP * 0.9, 26, Color(1, 1, 1), 4.0)
			if pid == me and game.rig != null and game.rig.has_method("shake"):
				game.rig.shake(0.4)
		"getup":
			_puff(pos, 10, Color(1, 1, 1), 2.0)
			if pid == me:
				_show_arrow(pos, int(extra))
		"flinch", "hop":
			_puff(pos + Vector3.DOWN * 0.6, 6, Color(0.75, 0.68, 0.55), 1.2)
			if kind == "flinch":
				Audio.at(_honk, pos, 0.9, 1.3)
		"sit":
			Audio.at("poof", pos, 0.6)
		"safe":
			Audio.at("jingle", pos, 0.7)
			_puff(pos + Vector3.UP * 0.4, 12, Color(0.5, 1.0, 0.5), 2.0)
		"trip":
			Audio.at("oof", pos, 1.0)
			Audio.at("impact", pos, 0.8)
			_puff(pos + Vector3.DOWN * 0.7, 10, Color(0.6, 0.8, 0.4), 2.0)
		"reveal":
			Audio.at("announce_big", pos, 1.0)
			_puff(pos, 40, Color(1, 1, 1), 5.0)
		"sizzle":
			Audio.at("steam", pos, 0.4, 1.4)
		"flap":
			_puff(pos, 8, Color(1, 1, 1), 2.0)
		"honk":
			Audio.at(_honk, pos, 1.2, 0.9)
			if float(extra) > 0.0:
				_shockwave(pos, float(extra))
		"sauce":
			var c := Color(0.85, 0.1, 0.08)
			if str(extra) == "pie":
				c = Color(0.97, 0.93, 0.8)
			elif str(extra) == "balloon":
				c = Color(0.4, 0.7, 1.0)
				Audio.at("steam", pos, 0.8)
			_puff(pos, 14, c, 3.0)
		"pool":
			Audio.at("splash", pos, 1.3)
			Fx.spawn(self, "splash", pos, 1.5)
		"roasted":
			Audio.at("fire", pos, 1.0)
			Fx.spawn(self, "steam", pos, 1.5)


@rpc("authority", "call_remote", "unreliable")
func _c_leg(base: Vector3, out: Vector3, pid: int) -> void:
	if Net.dedicated or not is_inside_tree():
		return
	var n := Node3D.new()
	add_child(n)
	n.global_position = base + Vector3.UP * 0.15
	n.basis = Basis.looking_at(out, Vector3.UP)
	var p = game.players_by_peer.get(pid)
	var col: Color = p.color if p != null and is_instance_valid(p) else Color(0.3, 0.3, 0.8)
	var leg := BoxMesh.new()
	leg.size = Vector3(0.16, 0.16, LEG_LEN * 0.75)
	_mi(n, leg, Vector3(0, 0, -LEG_LEN * 0.375), col)
	var shoe := BoxMesh.new()
	shoe.size = Vector3(0.26, 0.24, 0.42)
	_mi(n, shoe, Vector3(0, 0.02, -LEG_LEN * 0.85), Color(0.95, 0.95, 0.95))
	var sole := BoxMesh.new()
	sole.size = Vector3(0.28, 0.06, 0.44)
	_mi(n, sole, Vector3(0, -0.1, -LEG_LEN * 0.85), Color(0.9, 0.2, 0.2))
	_legs.append([n, Time.get_ticks_msec() / 1000.0 + LEG_T + 0.15])
	Audio.at("kart_skid", base, 0.5, 1.6)


func _puff(pos: Vector3, amount: int, col: Color, speed: float) -> void:
	var o := {"one_shot": true, "burst": 0.95, "life": 0.9, "sphere": 0.3, "spread": 90.0, "grav": Vector3(0, -2.0, 0),
		"damp": 2.0, "amount": amount, "vel": [speed * 0.5, speed], "scale": [0.12, 0.25],
		"colors": [[0.0, Color(col, 0.95)], [1.0, Color(col, 0.0)]]}
	var p := Fx.emitter(o)
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)


func _shockwave(pos: Vector3, r: float) -> void:
	var t := TorusMesh.new()
	t.inner_radius = r - 0.15
	t.outer_radius = r
	var mi := _mi(self, t, Vector3(pos.x, 0.1, pos.z), Color(1, 1, 1, 0.6), true)
	mi.scale = Vector3(0.3, 0.05, 0.3)
	var tw := create_tween()
	tw.tween_property(mi, "scale", Vector3(1, 0.05, 1), 0.25)
	tw.tween_callback(mi.queue_free)


func _show_arrow(pos: Vector3, dir: int) -> void:
	var c := Vector3.ZERO
	var best := 1e9
	for b in _cl.get("bl", []):
		var bc: Vector3 = b.get("c", Vector3.ZERO)
		var d := _flat(bc, pos)
		if d < best:
			best = d
			c = bc
	var a := atan2(pos.z - c.z, pos.x - c.x) + dir * 0.45
	var at := c + Vector3(cos(a), 0, sin(a)) * LANE_R
	var tang := Vector3(-sin(a), 0, cos(a)) * dir
	if _arrow != null and is_instance_valid(_arrow):
		_arrow.queue_free()
	_arrow = Node3D.new()
	add_child(_arrow)
	_arrow.global_position = at + Vector3.UP * 0.05
	_arrow.basis = Basis.looking_at(tang, Vector3.UP)
	var shaft := BoxMesh.new()
	shaft.size = Vector3(0.35, 0.05, 1.2)
	_mi(_arrow, shaft, Vector3(0, 0, 0.2), Color(1, 0.15, 0.1), true)
	var head := PrismMesh.new()
	head.size = Vector3(0.9, 0.7, 0.05)
	var hm := _mi(_arrow, head, Vector3(0, 0, -0.65), Color(1, 0.15, 0.1), true)
	hm.rotation_degrees = Vector3(-90, 0, 0)
	_arrow_until = Time.get_ticks_msec() / 1000.0 + 2.0


# ================================================================== client: prompts and looks

func _cl_bl_of(pid: int):
	for b in _cl.get("bl", []):
		if int(b.get("pk", 0)) == pid or int(b.get("g", 0)) == pid:
			return b
		for s in b.get("s", []):
			if int(s[1]) == pid:
				return b
	return null


func _cl_seat_pt(b: Dictionary, si: int) -> Vector3:
	var a: float = b.s[si][0]
	return b.c + Vector3(cos(a), 0, sin(a)) * SEAT_R + Vector3.UP * SEAT_Y


func prompt_for(player) -> String:
	if _cl.is_empty() or _cl.get("ph", "") != "play":
		return ""
	var pid: int = player.peer_id
	var st: String = _cl.get("st", "")
	var pos: Vector3 = player.global_position
	var nk := int(_cl.get("k", {}).get(pid, 0))
	var np := int(_cl.get("pies", {}).get(pid, 0))
	var mine := ("STRIKES %d" % nk if nk > 0 else "") + ("    PIES %d" % np if np > 0 else "")
	mine = "=" + mine.strip_edges() if mine != "" else ""
	if st == "sit":
		return mine
	if st == "circle":
		var b = _cl_bl_of(pid)
		if b == null:
			return "=watching"
		var bst: String = b.get("st", "")
		if bst == "done":
			return mine
		if bst == "result":
			return ""
		if int(b.pk) == pid:
			if bst == "pick":
				var pt := float(b.get("pt", 10.0))
				if b.get("stl", false):
					return "=STALLED: next tap = GOOSE"
				if pt <= PICK_MAX - PICK_WARN:
					return "={slap} GOOSE!    %d s" % ceili(pt)
				if int(b.dk) < MIN_DUCKS:
					return "={grab} duck    %d first" % MIN_DUCKS
				return "={grab} duck    {slap} GOOSE!"
			return _runner_prompt(b, pid, pos)
		if int(b.g) == pid and bst == "race":
			if not b.get("up", false):
				return "={jump} GET UP!"
			return _runner_prompt(b, pid, pos)
		# seated
		if bst == "race":
			if (b.get("used", []) as Array).has(pid):
				return "=leg used"
			for r in [int(b.pk), int(b.g)]:
				var rp = game.players_by_peer.get(r)
				if rp != null and is_instance_valid(rp) and _flat(rp.global_position, pos) < 2.2:
					return "={slap} stick a leg out"
			return ""
		return mine
	if st == "reveal":
		return "=RUN TO THE POOL" if (_cl.get("gz", []) as Array).has(pid) else "=SAUCE TIME"
	if st == "roast":
		if (_cl.get("gz", []) as Array).has(pid):
			if (_cl.get("rst", []) as Array).has(pid):
				return "=ROASTED"
			if (_cl.get("esc", []) as Array).has(pid):
				return "=LOOSE!"
			var honk := "{use} honk" if (_cl.get("hcd", []) as Array).has(pid) else "honk recharging"
			return "=%s    {slap} smack    {jump} flap" % honk
		if int(player.net_flags) & 1:
			var eid := int(player.net_flags) >> 8
			var e = game.entities.get(eid)
			if e != null and is_instance_valid(e) and e.has_meta("is_player"):
				return "={slap} throw on the GRILL"
			return "={slap} throw"
		var near_t := false
		for t in TABLES:
			if _flat(pos, t) < TABLE_R:
				near_t = true
		var pie := int(_cl.get("pies", {}).get(pid, 0))
		var pie_txt := ("    {use} pie %d" % pie) if pie > 0 else ""
		if near_t:
			return "={grab} sauce" + pie_txt
		return ("=" + pie_txt.strip_edges()) if pie > 0 else ""
	return ""


func _runner_prompt(b: Dictionary, pid: int, pos: Vector3) -> String:
	var gs := int(b.get("gs", -1))
	var prog := float(b.get("pr", {}).get(pid, 0.0))
	var sitter := int(b.get("set", 0))
	if gs < 0:
		return ""
	var sp := _cl_seat_pt(b, gs)
	if sitter != 0 and sitter != pid and _flat(pos, sp) < 2.5:
		return "={grab} yank off"
	if sitter == pid:
		return "=hold on..."
	if prog >= UNLOCK and _flat(pos, sp) < SIT_R + 0.6:
		return "={use} SIT!"
	var way := "" if int(b.pk) == pid else "OTHER WAY    "
	var p = game.players_by_peer.get(pid)
	if p != null and _wrong_way(b, pid, p):
		return "=WRONG WAY"
	return "=RUN!    %s%d%%" % [way, int(prog * 100.0)]


var _cl_last_ang := {}
var _cl_wrong := {}


func _wrong_way(b: Dictionary, pid: int, p) -> bool:
	var c: Vector3 = b.c
	var a := atan2(p.global_position.z - c.z, p.global_position.x - c.x)
	var d := wrapf(a - float(_cl_last_ang.get(pid, a)), -PI, PI)
	_cl_last_ang[pid] = a
	var dir := PICKER_DIR if int(b.pk) == pid else -PICKER_DIR
	var w := float(_cl_wrong.get(pid, 0.0))
	w = clampf(w + (0.1 if d * dir < -0.003 else (-0.1 if d * dir > 0.003 else 0.0)), 0.0, 0.6)
	_cl_wrong[pid] = w
	return w >= 0.4


func _process(dt: float) -> void:
	if game == null or Net.dedicated or _cl.is_empty():
		return
	var now := Time.get_ticks_msec() / 1000.0
	var st: String = _cl.get("st", "")
	var circle: bool = st in ["sit", "circle"]
	var bls: Array = _cl.get("bl", []) if circle else []
	# blankets
	for i in maxi(bls.size(), _bl_vis.size()):
		if i >= bls.size():
			_bl_vis[i].root.visible = false
			continue
		var b: Dictionary = bls[i]
		while _bl_vis.size() <= i:
			_bl_vis.append(_blanket_visual(b.c))
		var v: Dictionary = _bl_vis[i]
		v.root.visible = true
		v.root.position = b.c
		_update_seats(v, b)
		_update_chevrons(v, b)
	# rings, costume, finger
	var want_rings := {}
	for b in bls:
		var pk = game.players_by_peer.get(int(b.pk))
		if b.st in ["pick", "race", "result"]:
			want_rings["pk%d" % int(b.pk)] = [pk, Color(1.0, 0.85, 0.1), 0.6]
		if b.st == "race" and int(b.g) > 0:
			want_rings["g%d" % int(b.g)] = [game.players_by_peer.get(int(b.g)), Color(1.0, 0.15, 0.1), 0.6]
			var gs := int(b.gs)
			if gs >= 0 and gs < (b.s as Array).size():
				var me := _my_id()
				var ok := false
				if me == int(b.pk) or me == int(b.g):
					ok = float(b.pr.get(me, 0.0)) >= UNLOCK
				else:
					ok = float(b.pr.get(int(b.pk), 0.0)) >= UNLOCK or float(b.pr.get(int(b.g), 0.0)) >= UNLOCK
				var pulse := 0.75 + 0.25 * sin(now * 8.0)
				want_rings["seat%d" % i_of(b)] = [_cl_seat_pt(b, gs) + Vector3.DOWN * (SEAT_Y - 0.05), Color(0.2, 1.0, 0.3) if ok else Color(1.0, 0.1, 0.1, pulse), 0.55]
	if st in ["reveal", "roast", "end"]:
		for gid in _cl.get("gz", []):
			want_rings["g%d" % int(gid)] = [game.players_by_peer.get(int(gid)), Color(1.0, 0.15, 0.1), 0.7]
	_update_rings(want_rings)
	_update_costumes()
	# pools, tables
	var pools: Array = _cl.get("pools", [2, 12.0])
	var show_pools: bool = st in ["reveal", "roast", "end"] or circle
	for k in _pool_vis.size():
		var pv: Node3D = _pool_vis[k]
		pv.visible = show_pools and k < int(pools[0])
		pv.position = GRILL + Vector3(float(pools[1]) * (1.0 if k == 0 else -1.0), 0, 0)
	var rim := float(_cl.get("rim", 0.0)) if show_pools else 0.0
	if rim > 0.0 and _rim_vis == null:
		_rim_vis = Node3D.new()
		add_child(_rim_vis)
		var rm := CylinderMesh.new()
		rm.top_radius = GRILL_R
		rm.bottom_radius = GRILL_R
		rm.height = 1.0
		rm.cap_top = false
		rm.cap_bottom = false
		var mi := _mi(_rim_vis, rm, Vector3(0, 0.5, 0), Color(0.12, 0.12, 0.13))
		(mi.material_override as BaseMaterial3D).cull_mode = BaseMaterial3D.CULL_DISABLED
	if _rim_vis != null:
		_rim_vis.visible = rim > 0.0
		_rim_vis.position = GRILL + Vector3.UP * (BARS_Y + RIM_H)
		_rim_vis.scale = Vector3(1, maxf(rim, 0.01), 1)
	var tb: Array = _cl.get("tb", [])
	for ti in mini(tb.size(), _table_nodes.size()):
		var tn: Array = _table_nodes[ti]
		for k in (tn[0] as Array).size():
			tn[0][k].visible = k < int(tb[ti][0])
		for k in (tn[1] as Array).size():
			tn[1][k].visible = k < int(tb[ti][1])
	# grill smoke during the roast
	_steam_t -= dt
	if _steam_t <= 0.0 and st in ["reveal", "roast", "end"]:
		_steam_t = 0.7
		Fx.spawn(self, "steam", GRILL + Vector3(randf_range(-2, 2), BARS_Y + 0.3, randf_range(-2, 2)), 0.8)
	# pick timer tick for the Picker
	var me := _my_id()
	for b in bls:
		if int(b.pk) == me and b.st == "pick" and float(b.get("pt", 10.0)) <= PICK_MAX - PICK_WARN:
			_tick_t -= dt
			if _tick_t <= 0.0:
				_tick_t = 1.0
				Audio.at("click", game.players_by_peer[me].global_position if game.players_by_peer.has(me) else Vector3.ZERO, 0.8)
	for lg in _legs.duplicate():
		if now > float(lg[1]):
			if is_instance_valid(lg[0]):
				lg[0].queue_free()
			_legs.erase(lg)
	if _arrow != null and is_instance_valid(_arrow) and now > _arrow_until:
		_arrow.queue_free()
		_arrow = null


func i_of(b: Dictionary) -> int:
	return (_cl.get("bl", []) as Array).find(b)


func _update_seats(v: Dictionary, b: Dictionary) -> void:
	var seats: Array = b.s
	var sig := str(seats)
	if sig == v.sig:
		return
	v.sig = sig
	for n in v.cush:
		if is_instance_valid(n):
			n.queue_free()
	v.cush = []
	for si in seats.size():
		var pid := int(seats[si][1])
		var f := str(seats[si][2])
		var col := Color(0.6, 0.6, 0.6)
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			col = p.color
		elif f != "":
			col = Color(0.4, 0.75, 0.3) if f == "gnome" else Color(0.55, 0.35, 0.2)
		var a: float = seats[si][0]
		var n := _seat_visual(v.root, f, col)
		n.position = Vector3(cos(a), 0, sin(a)) * SEAT_R
		n.basis = Basis.looking_at(Vector3(cos(a), 0, sin(a)), Vector3.UP)
		v.cush.append(n)


func _update_chevrons(v: Dictionary, b: Dictionary) -> void:
	var lit := {}
	if b.st == "race":
		for r in [int(b.pk), int(b.g)]:
			var p = game.players_by_peer.get(r)
			if p == null or not is_instance_valid(p) or (r == int(b.g) and not b.get("up", false)):
				continue
			var a := atan2(p.global_position.z - b.c.z, p.global_position.x - b.c.x)
			var dir := PICKER_DIR if r == int(b.pk) else -PICKER_DIR
			for k in N_CHEV:
				var ca: float = v.chev[k][1]
				var d := wrapf((ca - a) * dir, 0.0, TAU)
				if d < 1.3:
					lit[k] = r == int(b.pk)
	for k in N_CHEV:
		var l: Label3D = v.chev[k][0]
		if lit.has(k):
			l.modulate = Color(1.0, 0.85, 0.1) if lit[k] else Color(1.0, 0.15, 0.1)
			l.text = ">" if lit[k] else "<"
			l.font_size = 150
		else:
			l.modulate = Color(1, 1, 1, 0.75)
			l.text = ">"
			l.font_size = 120


func _update_rings(want: Dictionary) -> void:
	for key in _rings.keys():
		if not want.has(key):
			if is_instance_valid(_rings[key]):
				_rings[key].queue_free()
			_rings.erase(key)
	for key in want:
		var w: Array = want[key]
		var at := Vector3.ZERO
		if w[0] is Vector3:
			at = w[0]
		elif w[0] != null and is_instance_valid(w[0]):
			at = Interp.drawn_pos(w[0]) + Vector3.DOWN * 0.82
		else:
			continue
		if not _rings.has(key) or not is_instance_valid(_rings[key]):
			var t := TorusMesh.new()
			t.inner_radius = float(w[2]) - 0.1
			t.outer_radius = float(w[2])
			var mi := _mi(self, t, at, w[1], true)
			mi.scale = Vector3(1, 0.15, 1)
			_rings[key] = mi
		var mi: MeshInstance3D = _rings[key]
		mi.global_position = at
		(mi.material_override as StandardMaterial3D).albedo_color = w[1]


## Feathers for strikes, the full goose for the Final Goose, a foam finger for Pickers.
func _update_costumes() -> void:
	var k: Dictionary = _cl.get("k", {})
	var gz: Array = _cl.get("gz", [])
	var st: String = _cl.get("st", "")
	var roast_on: bool = st in ["reveal", "roast", "end"]
	var pickers := {}
	if st in ["sit", "circle"]:
		for b in _cl.get("bl", []):
			pickers[int(b.pk)] = b.get("gold", false)
	var dn: Dictionary = _cl.get("dn", {})
	var rst: Array = _cl.get("rst", [])
	for pid in game.players_by_peer:
		var p = game.players_by_peer[pid]
		if p == null or not is_instance_valid(p):
			continue
		var s := mini(int(k.get(pid, 0)), 3)
		var goose: bool = roast_on and gz.has(pid)
		var sig := "%d|%s|%s|%s" % [s, goose, pickers.get(pid, "-"), rst.has(pid)]
		var cur = _costume.get(pid)
		if cur == null or cur[0] != sig or not is_instance_valid(cur[1]):
			if cur != null and is_instance_valid(cur[1]):
				cur[1].queue_free()
			var n := _make_costume(s, goose, pickers.has(pid), bool(pickers.get(pid, false)), rst.has(pid))
			Interp.off(n)   # its thermometer moves every frame; it rides the drawn body
			p.add_child(n)
			cur = [sig, n]
			_costume[pid] = cur
		if goose:
			var col = cur[1].get_node_or_null("Therm/Col")
			if col != null:
				var f := clampf(float(dn.get(pid, 0)) / 100.0, 0.02, 1.0)
				col.scale = Vector3(1, f, 1)
				col.position.y = -0.3 + 0.3 * f
	for pid in _costume.keys():
		if not game.players_by_peer.has(pid):
			if is_instance_valid(_costume[pid][1]):
				_costume[pid][1].queue_free()
			_costume.erase(pid)


func _make_costume(s: int, goose: bool, picker: bool, gold: bool, cooked: bool) -> Node3D:
	var n := Node3D.new()
	n.name = "DDGCostume"
	var white := Color(0.97, 0.97, 0.95)
	var orange := Color(1.0, 0.55, 0.1)
	if cooked:
		white = Color(0.78, 0.5, 0.2)
	if s >= 1 or goose:
		for j in (1 if s < 3 and not goose else 3):
			var fb := BoxMesh.new()
			fb.size = Vector3(0.05, 0.32, 0.12)
			var fm := _mi(n, fb, Vector3(-0.08 + j * 0.08, 1.0, 0.05), white)
			fm.rotation_degrees = Vector3(0, 0, -18 + j * 18)
	if s >= 2 or goose:
		var bill := BoxMesh.new()
		bill.size = Vector3(0.22, 0.07, 0.24)
		_mi(n, bill, Vector3(0, 0.55, -0.42), orange)
	if s >= 3 or goose:
		for sx in [-1.0, 1.0]:
			var w := BoxMesh.new()
			w.size = Vector3(0.06, 0.45, 0.4)
			var wm := _mi(n, w, Vector3(sx * 0.45, 0.1, 0.05), white)
			wm.rotation_degrees = Vector3(0, 0, sx * 20.0)
	if goose:
		var body := SphereMesh.new()
		body.radius = 0.48
		body.height = 0.8
		_mi(n, body, Vector3(0, -0.05, 0.05), white)
		var tail := BoxMesh.new()
		tail.size = Vector3(0.3, 0.2, 0.25)
		var tm := _mi(n, tail, Vector3(0, 0.05, 0.5), white)
		tm.rotation_degrees.x = 30.0
		for sx in [-1.0, 1.0]:
			var foot := BoxMesh.new()
			foot.size = Vector3(0.22, 0.04, 0.34)
			_mi(n, foot, Vector3(sx * 0.15, -0.83, -0.08), orange)
		# the meat thermometer in the back
		var th := Node3D.new()
		th.name = "Therm"
		th.position = Vector3(0.15, 0.55, 0.45)
		th.rotation_degrees = Vector3(35, 0, -10)
		n.add_child(th)
		var tube := CylinderMesh.new()
		tube.top_radius = 0.05
		tube.bottom_radius = 0.05
		tube.height = 0.65
		_mi(th, tube, Vector3.ZERO, Color(0.9, 0.95, 1.0, 0.5))
		var col := CylinderMesh.new()
		col.top_radius = 0.035
		col.bottom_radius = 0.035
		col.height = 0.6
		var cm := _mi(th, col, Vector3(0, -0.3, 0), Color(1.0, 0.1, 0.05), true)
		cm.name = "Col"
		var dial := CylinderMesh.new()
		dial.top_radius = 0.14
		dial.bottom_radius = 0.14
		dial.height = 0.05
		_mi(th, dial, Vector3(0, 0.35, 0), Color(0.95, 0.95, 0.95))
		if cooked:
			var apple := SphereMesh.new()
			apple.radius = 0.12
			apple.height = 0.24
			_mi(n, apple, Vector3(0, 0.5, -0.55), Color(0.9, 0.1, 0.1))
	if picker:
		var fc := Color(1.0, 0.8, 0.1) if not gold else Color(1.0, 0.7, 0.0)
		var hand := BoxMesh.new()
		hand.size = Vector3(0.28, 0.3, 0.16)
		_mi(n, hand, Vector3(0.48, 0.25, -0.25), fc)
		var finger := CylinderMesh.new()
		finger.top_radius = 0.05
		finger.bottom_radius = 0.06
		finger.height = 0.45
		_mi(n, finger, Vector3(0.48, 0.6, -0.25), fc)
		if gold:
			var shine := SphereMesh.new()
			shine.radius = 0.08
			shine.height = 0.16
			_mi(n, shine, Vector3(0.48, 0.85, -0.25), Color(1, 1, 0.7), true)
	return n


# ================================================================== bots

var _bm := {}   # bot memory
var _blockers: Array = []   # roast: which roasters (if bots) play blocker
const BOT_BLOCKERS := 0.3   # share of bot roasters that block the Goose's way to the pool
const LONE_BLOCKER := 0.7  # ...and a lone roaster bot blocks this often


func _is_driven(pid: int) -> bool:
	return _bots.has(pid) or Net.is_bot(pid) or _lab_bots.has(pid) or autopilot.has(pid) or race_auto.has(pid) or (pid == 1 and Net.lab != "")


func _edge(mem: Dictionary, key: String, want: bool) -> bool:
	var was: bool = mem.get(key, false)
	mem[key] = want and not was
	return mem[key]


func _go(p, target: Vector3, b: int, aim := Vector3.ZERO, stop := 0.25) -> Dictionary:
	var to := Vector3(target.x - p.global_position.x, 0, target.z - p.global_position.z)
	var m := Vector2(to.x, to.z)
	m = Vector2.ZERO if m.length() < stop else m.limit_length(1.0)
	var a := aim if aim != Vector3.ZERO else Vector3(to.x, 0, to.z)
	if a.length() < 0.05:
		a = p.facing
	return {"m": m, "a": a.normalized(), "b": b}


func bot_input(pid: int, t: float) -> Dictionary:
	var p = _p(pid)
	if p == null:
		return {}
	if not _bm.has(pid):
		_bm[pid] = {}
	var mem: Dictionary = _bm[pid]
	if stage in ["sit", "circle"]:
		for bl in blankets:
			if int(bl.picker) == pid and bl.st == "pick":
				return _bot_picker(bl, p, mem)
			if bl.st == "race" and (int(bl.picker) == pid or (int(bl.goose) == pid and bl.up)):
				return _bot_runner(bl, p, mem)
			if seat_of.has(pid) and int(seat_of[pid][0]) == int(bl.i):
				return _bot_seated(bl, p, mem)
		return {"m": Vector2.ZERO, "b": 0}
	if stage == "roast":
		if geese.has(pid):
			return _bot_goose(p, mem, t)
		return _bot_roaster(p, mem, t)
	return {"m": Vector2.ZERO, "b": 0}


func _bot_picker(bl: Dictionary, p, mem: Dictionary) -> Dictionary:
	var key := "%d:%d" % [int(bl.race), int(round_n)]
	if mem.get("pick_key", "") != key:
		mem["pick_key"] = key
		var spots := 0
		for s in bl.seats:
			spots += 1
		mem["k"] = mini(randi_range(MIN_DUCKS, 5), maxi(spots - 1, MIN_DUCKS))
		var people: Array = []
		var humans: Array = []
		for si in bl.seats.size():
			var sp: int = bl.seats[si].pid
			if sp > 0:
				people.append(si)
				if not _is_driven(sp):
					humans.append(si)
		mem["target"] = humans[randi() % humans.size()] if not humans.is_empty() and randf() < 0.6 else (people[randi() % people.size()] if not people.is_empty() else -1)
		mem["stall"] = randf_range(3.0, 6.0) if randf() < 0.15 and Net.lab != "ddg_balance" and Net.lab != "ddg_race" else 0.0
	if float(bl.pick_t) < float(mem.stall):
		return {"m": Vector2.ZERO, "b": 0}
	if float(bl.pick_t) > 7.5 and float(mem.stall) <= 0.0:
		mem["k"] = 0          # taking too long: goose the next person in reach
		mem["target"] = -1
	var b := 0
	var a := _ang(bl, p.global_position)
	var want := _lane_pt(bl, a + PICKER_DIR * 0.6, SEAT_R + 0.95)
	var rr := _flat(p.global_position, bl.c)
	if rr < SEAT_R + 0.6 or rr > HEDGE_R - 0.3:
		want = _lane_pt(bl, a + PICKER_DIR * 0.2, LANE_R)   # back into the lane first
		if rr > HEDGE_R - 0.1 and _edge(mem, "hj", p._ground() != null):
			b |= 1
	var si := _tap_seat(bl, p)
	var aim := Vector3.ZERO
	if si >= 0:
		var sp := _seat_pt(bl, si)
		aim = Vector3(sp.x - p.global_position.x, 0, sp.z - p.global_position.z)
		var tgt: int = mem.target
		var person: bool = int(bl.seats[si].pid) > 0
		if (bl.ducks.size() >= int(mem.k) or bl.stalled) and si == tgt and person:
			if _edge(mem, "s", true):
				b |= 4
		elif not bl.ducks.has(si):
			if _edge(mem, "g", true):
				b |= 2
		else:
			mem["g"] = false
			mem["s"] = false
		if int(mem.target) < 0 or int(mem.target) >= bl.seats.size() or int(bl.seats[int(mem.target)].pid) <= 0:
			mem["target"] = si if person else -1
	var d := _go(p, want, b, aim)
	if bl.ducks.size() >= bl.seats.size() and int(mem.target) < 0:
		mem["k"] = 0
	return d


func _bot_runner(bl: Dictionary, p, mem: Dictionary) -> Dictionary:
	var pid: int = p.peer_id
	var key := "%d:%d:%d" % [int(round_n), int(bl.race), pid]
	if mem.get("race_key", "") != key:
		mem["race_key"] = key
		mem["slapper"] = randf() < 0.5
	var dir := _dir_of(bl, pid)
	var prog: float = float(bl.prog.get(pid, 0.0)) / TAU
	var sp := _seat_pt(bl, bl.gseat)
	var a := _ang(bl, p.global_position)
	var b := 16
	var aim := Vector3.ZERO
	var target: Vector3
	var sitter: int = bl.sitter
	if sitter != 0 and sitter != pid:
		# beaten at the seat: yank them off
		var sq = _p(sitter)
		target = sp + _out_dir(bl, bl.gseat) * 1.6
		if sq != null:
			aim = sq.global_position - p.global_position
			if _flat(p.global_position, sq.global_position) < 1.6 or p.grab_target == sq:
				b |= 2
		if p.grab_target == sq:
			target = sp + _out_dir(bl, bl.gseat) * 3.0
		return _go(p, target, b & ~16, aim, 0.1)
	var left := wrapf((float(bl.seats[bl.gseat].a) - a) * dir, 0.0, TAU)
	var r := _flat(p.global_position, bl.c)
	if r < SEAT_R + 0.75:
		target = _lane_pt(bl, a + dir * 0.25, LANE_R + 0.3)   # get out into the lane first
	elif r > HEDGE_R - 0.1:
		target = _lane_pt(bl, a + dir * 0.2, LANE_R)          # over the hedge, back in
		if _edge(mem, "hj", p._ground() != null):
			b |= 1
	elif prog >= 0.8 and (left < 0.35 or left > TAU - 0.3):
		target = sp + _out_dir(bl, bl.gseat) * 0.9
		if _flat(p.global_position, sp) < SIT_R - 0.15 and prog >= UNLOCK:
			if _edge(mem, "u", true):
				b |= 8
		else:
			mem["u"] = false
	else:
		target = _lane_pt(bl, a + dir * minf(0.7, maxf(left, 0.2)))
	var other: int = int(bl.goose) if pid == int(bl.picker) else int(bl.picker)
	var o = _p(other)
	if o != null and mem.slapper and _flat(o.global_position, p.global_position) < 1.3 and p.slap_cd <= 0.0 and o.knocked <= 0.0 and other != sitter:
		aim = o.global_position - p.global_position
		if _edge(mem, "s", true):
			b |= 4
	else:
		mem["s"] = false
	return _go(p, target, b, aim, 0.05)


func _bot_seated(bl: Dictionary, p, mem: Dictionary) -> Dictionary:
	var pid: int = p.peer_id
	var b := 0
	if bl.st == "pick":
		var pk = _p(bl.picker)
		var key := "%d:%d" % [int(round_n), int(bl.race)]
		if pk != null and _flat(pk.global_position, p.global_position) < 1.6:
			if mem.get("flinch_key", "") != key:
				mem["flinch_key"] = key
				if randf() < 0.03 and Net.lab != "ddg_balance":
					b |= 1
	elif bl.st == "race":
		var key := "%d:%d" % [int(round_n), int(bl.race)]
		if mem.get("leg_key", "") != key:
			mem["leg_key"] = key
			mem["leg_roll"] = {}
		for r in _runners(bl):
			var q = _p(r)
			if q == null or (mem.leg_roll as Dictionary).has(r):
				continue
			var sp: Vector3 = p.global_position
			if _flat(q.global_position, sp) < 1.4:
				mem.leg_roll[r] = true
				if randf() < 0.4 and _edge(mem, "leg", true):
					b |= 4
	return {"m": Vector2.ZERO, "b": b}


func _bot_goose(p, mem: Dictionary, _t: float) -> Dictionary:
	var pid: int = p.peer_id
	if roasted.has(pid) or escaped.has(pid):
		return {"m": Vector2.ZERO, "b": 0}
	if not mem.has("pool") or mem.get("pool_round", -1) != round_n:
		mem["pool_round"] = round_n
		var best := 0
		var bc := 99
		for i in int(roast_cfg[0]):
			var pc := _pool_center(i)
			var c := 0
			for rid in _roasters():
				var r = _p(rid)
				if r != null and _flat(r.global_position, pc) < _flat(r.global_position, GRILL + (GRILL - pc)):
					c += 1
			if c < bc or (c == bc and randf() < 0.5):
				bc = c
				best = i
		mem["pool"] = best
	var pc := _pool_center(int(mem.pool))
	var b := 16
	var on := _on_grill(p)
	var dg := _flat(p.global_position, GRILL)
	if on and dg > GRILL_R - 1.2 and p._ground() != null:
		if _edge(mem, "j", true):
			b |= 1
	elif not on and p._ground() == null and p.linear_velocity.y < 0.5 and dg < GRILL_R + 0.5:
		if _edge(mem, "j", true):
			b |= 1
	else:
		mem["j"] = false
	var near := 0
	var nearest = null
	var nd := 99.0
	for rid in _roasters():
		var r = _p(rid)
		if r == null:
			continue
		var d := _flat(r.global_position, p.global_position)
		if d < 3.0:
			near += 1
		if d < nd:
			nd = d
			nearest = r
	if (near >= 2 or int(p.get_meta("grabbers", 0)) > 0) and _now >= float(honk_cd.get(pid, 0.0)):
		if _edge(mem, "h", true):
			b |= 8
	else:
		mem["h"] = false
	var aim := Vector3.ZERO
	if nearest != null and nd < 1.2 and p.slap_cd <= 0.0:
		var to: Vector3 = nearest.global_position - p.global_position
		var path: Vector3 = pc - p.global_position
		if Vector2(to.x, to.z).normalized().dot(Vector2(path.x, path.z).normalized()) > 0.3:
			aim = to
			if _edge(mem, "s", true):
				b |= 4
	return _go(p, pc, b, aim, 0.0)


func _bot_wants_balloon(pid: int) -> bool:
	return _is_driven(pid) and bool(_bm.get(pid, {}).get("balloon", false))


func _bot_roaster(p, mem: Dictionary, _t: float) -> Dictionary:
	var pid: int = p.peer_id
	if not mem.has("role") or mem.get("role_round", -1) != round_n:
		mem["role_round"] = round_n
		mem["role"] = "block" if _blockers.has(pid) else "throw"
		mem["balloon"] = false
		mem["table"] = randi() % TABLES.size()
	var live: Array = []
	for gid in geese:
		if _p(gid) != null and not roasted.has(gid) and not escaped.has(gid):
			live.append(gid)
	if live.is_empty():
		return {"m": Vector2.ZERO, "b": 0}
	# split the roasters (and the blockers) evenly over the geese
	var order: Array = _blockers if _blockers.has(pid) else _roasters()
	var gi := maxi(order.find(pid), 0)
	if not _blockers.has(pid):
		gi += _blockers.size()
	var g = _p(live[gi % live.size()])
	var gp: Vector3 = g.global_position
	var held = p.grab_target
	if held != null and is_instance_valid(held):
		if held.has_meta("is_player"):
			# got the Goose: throw it at the grill centre
			if p.grab_time > 0.2:
				p.throw_at(GRILL + Vector3.UP * (BARS_Y + 0.5))
				return {"m": Vector2.ZERO, "b": 0}
			return {"m": Vector2.ZERO, "a": (GRILL - p.global_position).normalized(), "b": 2}
		var d := _flat(p.global_position, gp)
		if d < 9.5 and d > 2.0 and p.grab_time > 0.25:
			p.throw_at(gp + g.linear_velocity * 0.35 + Vector3.UP * 0.2)
			return {"m": Vector2.ZERO, "b": 0}
		return _go(p, gp, 2 | 16, gp - p.global_position, 6.0)
	if _flat(p.global_position, gp) < 1.4 and _now >= float(regrab.get(pid, 0.0)) and not _on_grill(g):
		return _go(p, gp, 2 | 16, gp - p.global_position, 0.0)   # it's right here: grab it
	if mem.role == "block":
		var pi := 0
		var pd := 1e9
		for i in int(roast_cfg[0]):
			var dd := _flat(gp, _pool_center(i))
			if dd < pd:
				pd = dd
				pi = i
		var spot := gp.lerp(_pool_center(pi), 0.35)
		var b := 16
		if _flat(p.global_position, gp) < 1.6 and _now >= float(regrab.get(pid, 0.0)):
			b |= 2
		return _go(p, spot if _flat(p.global_position, gp) > 1.6 else gp, b, gp - p.global_position, 0.1)
	if int(pies.get(pid, 0)) > 0:
		if _edge(mem, "u", true):
			return {"m": Vector2.ZERO, "a": (gp - p.global_position).normalized(), "b": 8}
		return {"m": Vector2.ZERO, "b": 0}
	var ti: int = mem.table
	var tp: Vector3 = TABLES[ti]
	if int(tables[ti][0]) + int(tables[ti][1]) <= 0:
		mem["table"] = (ti + 1) % TABLES.size()
	mem["balloon"] = randf() < 0.08
	var spot2: Vector3 = tp + Vector3(0, 0, -1.1)
	if _flat(p.global_position, tp) < TABLE_R - 0.3:
		var b2 := 0
		if _edge(mem, "g", true):
			b2 = 2
		return {"m": Vector2.ZERO, "a": (tp - p.global_position).normalized(), "b": b2}
	return _go(p, spot2, 16, Vector3.ZERO, 0.1)


# ================================================================== labs (tools/check_game.sh)

var _lab_bots: Array = []
var _shot: bool = Array(OS.get_cmdline_user_args()).any(func(a): return str(a).begins_with("--screenshot"))
var _li := {}
var _ls := 0
var _lt := 0.0
var _l := {}


func _lab_custom() -> bool:
	return Net.lab in ["ddg_pick", "ddg_race", "ddg_balance", "ddg_roast", "ddg_roast_big"]


func _lab_endless() -> bool:
	return Net.lab == "ddg_balance" or Net.lab == "ddg_race"


func _lab_setup() -> void:
	if Net.lab == "ddg_rules":
		_lab_spawn(15)   # 16 people: two blankets of 8, two Final Geese
	# (the other labs build their own blankets in _lab_tick)


## ddg_rules (phase 2, 2026-11-29): a real round at 16 people (two blankets of 8, two geese, it ends with
## a winner), then: the card's numbers are the constants, and a roast always has ONE winner (a chef tie goes
## to whoever got there first, a gone player never wins, nobody sauced = the cleanest roaster).
func _lab_rules_unit() -> void:
	var how: Array = META.card.how
	lab_m["card_ducks"] = str(how[0]).contains("(%d first)" % MIN_DUCKS)
	lab_m["card_races"] = str(how[3]).begins_with("%d races" % RACES)
	lab_m["card_lines"] = how.size()
	lab_m["players_max"] = int(META.players[1])
	var ids := everyone()
	var b: int = ids[1]
	var c: int = ids[2]
	geese = [ids[0]]
	escaped = []
	roasted = []
	_round_chef = {}
	bump(_round_chef, b, 4.0)    # b gets to 4 first...
	bump(_round_chef, c, 2.0)
	bump(_round_chef, c, 2.0)    # ...then c ties
	bump(_round_chef, -3, 9.0)   # (not a body: never picked)
	_finish_roast()
	lab_m["chef_tie_first"] = _end_winners == [b]
	_round_chef = {}
	strikes = {}
	for pid in ids:
		strikes[pid] = 2
	strikes[c] = 0
	_finish_roast()
	lab_m["clean_plate"] = _end_winners == [c]


func _lab_rules_tick() -> void:
	_li.clear()
	for pid in everyone():
		_li[pid] = bot_input(pid, _now)
	if stage == "circle" and not lab_m.has("blankets"):
		lab_m["blankets"] = blankets.size()
		var sz: Array = []
		for bl in blankets:
			sz.append(bl.members.size())
		lab_m["blanket_sizes"] = sz
		lab_m["people"] = everyone().size()
	if stage == "roast" and not lab_m.has("geese"):
		lab_m["geese"] = geese.size()
		lab_m["pools"] = int(roast_cfg[0])
	if stage == "end" and not lab_m.has("winners"):   # (_finish_roast just picked the round's winners)
		lab_m["winners"] = _end_winners.size()
		lab_m["t"] = _now
		_lab_rules_unit()
		var ok: bool = lab_m.card_ducks and lab_m.card_races and int(lab_m.card_lines) <= 4 and lab_m.chef_tie_first \
			and lab_m.clean_plate and int(lab_m.get("blankets", 0)) == 2 and int(lab_m.get("people", 0)) == 16 \
			and int(lab_m.get("geese", 0)) == 2 and int(lab_m.winners) in [1, 2] and int(lab_m.players_max) == 16
		lab_m["result"] = "ok" if ok else "FAIL"
		lab_report()
	elif _now > 400.0:
		lab_m["result"] = "FAIL: the 16-player round never ended (stage %s)" % stage
		lab_report()


func _lab_bot(k: int):
	return _p(910 + k)


func _lab_spawn(n: int) -> void:
	# n lab bots (910..); the host (peer 1) is always there too
	for pid in _lab_bots.duplicate():
		var p = _p(pid)
		if p != null:
			game.despawn(p.eid)
	_lab_bots = []
	_l["gen"] = int(_l.get("gen", 0)) + 1
	for k in n:
		var pid := 910 + k if int(_l.gen) == 1 else 1000 + int(_l.gen) * 20 + k
		game.spawn("player", Vector3(-6 + (k % 6) * 1.5, 1.0, 4.0 + (k / 6) * 1.5), {"peer": pid, "name": "Bot%d" % k, "color": Color.from_hsv(k * 0.09, 0.6, 0.9)})
		_lab_bots.append(pid)
	_bm.clear()
	prev_b.clear()


func _lab_step(next_after: float) -> bool:
	if _lt >= next_after:
		_ls += 1
		_lt = 0.0
		return true
	return false


func _press_in(pid: int, bits: int, m := Vector2.ZERO, aim := Vector3.ZERO) -> void:
	var d := {"m": m, "b": bits}
	if aim != Vector3.ZERO:
		d["a"] = aim.normalized()
	_li[pid] = d


func _put(p, pos: Vector3, face := Vector3.ZERO) -> void:
	_stand(p)
	respawn(p, pos)
	if face != Vector3.ZERO:
		var f := Vector3(face.x, 0, face.z).normalized()
		p.facing = f
		p.aim_flat = f
		p.aim = f
		p.global_transform = Transform3D(Basis.looking_at(f, Vector3.UP), pos)


func _lab_tick(dt: float) -> void:
	_lt += dt
	match Net.lab:
		"ddg_pick":
			_lab_pick()
		"ddg_race":
			_lab_race()
		"ddg_balance":
			_lab_sim_circle([4, 8, 12], 40, "balance")
		"ddg_roast", "ddg_roast_big":
			_lab_sim_roast()
		"ddg_rules":
			_lab_rules_tick()
	if _now > 4000.0:
		lab_m["result"] = "FAIL: lab timed out at step %d" % _ls
		lab_report()


## A blanket with a fixed Picker and seat order (labs).
func _lab_blanket(picker: int, seated: Array) -> Dictionary:
	_unseat_all()
	_clear_phys()
	var members: Array = [picker] + seated
	blankets = [_new_blanket(0, Vector3(0, 0, BLANKET_Z), members, picker, true)]
	stage = "circle"
	_start_pick(blankets[0])
	return blankets[0]


func _seat_idx(bl: Dictionary, pid: int) -> int:
	for si in bl.seats.size():
		if int(bl.seats[si].pid) == pid:
			return si
	return -1


func _next_to(bl: Dictionary, si: int, r := SEAT_R + 0.9, da := 0.0) -> Vector3:
	return _lane_pt(bl, float(bl.seats[si].a) + da, r) + Vector3.UP * 1.0


func _lab_idle_all() -> void:
	_li.clear()
	for pid in everyone():
		_li[pid] = {"m": Vector2.ZERO, "b": 0}


## ddg_pick: duck, early slap, real goose, flinch, stalling.
func _lab_pick() -> void:
	var bl: Dictionary = blankets[0] if not blankets.is_empty() else {}
	var a = _lab_bot(0)
	_lab_idle_all()
	match _ls:
		0:
			_lab_spawn(3)
			_ls = 1
		1:
			if _lt > 0.3:
				_lab_blanket(910, [911, 1, 912])
				_ls = 2
				_lt = 0.0
		2:   # duck 911
			var si := _seat_idx(bl, 911)
			if _lt < 0.05:
				_put(a, _next_to(bl, si), _seat_pt(bl, si) - _next_to(bl, si))
			elif _lt < 0.25:
				_press_in(910, 2 if _lt < 0.15 else 0, Vector2.ZERO, _seat_pt(bl, si) - a.global_position)
			elif _lab_step(0.4):
				lab_m["duck_counts"] = bl.ducks.size() == 1
				lab_m["duck_nobody_grabbed"] = a.grab_target == null and seat_of.has(911)
		3:   # slap 912 with only one duck: not a goose
			var si := _seat_idx(bl, 912)
			if _lt < 0.05:
				_put(a, _next_to(bl, si), _seat_pt(bl, si) - _next_to(bl, si))
			elif _lt < 0.25:
				_press_in(910, 4 if _lt < 0.15 else 0, Vector2.ZERO, _seat_pt(bl, si) - a.global_position)
			elif _lab_step(0.4):
				lab_m["early_slap_no_goose"] = bl.st == "pick"
		4:   # duck 912 (2 ducks), then slap it: GOOSE
			var si := _seat_idx(bl, 912)
			var aim: Vector3 = _seat_pt(bl, si) - a.global_position
			if _lt < 0.12:
				_press_in(910, 2, Vector2.ZERO, aim)
			elif _lt < 0.6:
				_press_in(910, 0, Vector2.ZERO, aim)
			elif _lt < 0.72:
				_press_in(910, 4, Vector2.ZERO, aim)
			elif _lab_step(0.9):
				lab_m["goose_after_2_ducks"] = bl.st == "race" and int(bl.goose) == 912
				_lab_reset_pick(bl, 910)
		5:   # flinch: 911 jumps early with the Picker 2 m away
			var si := _seat_idx(bl, 911)
			if _lt < 0.05:
				_put(a, _next_to(bl, si, SEAT_R + 2.0, 0.0))
			elif _lt > 0.3 and _lt < 0.42:
				_press_in(911, 1)
			elif _lab_step(0.7):
				lab_m["flinch_makes_goose"] = bl.st == "race" and int(bl.goose) == 911 and bool(bl.flinch)
				lab_m["flinches"] = int(flinches.get(911, 0))
				_lab_reset_pick(bl, 910)
				_l["s0"] = int(strikes.get(910, 0))
		6:   # idle Picker: stalling strike, then the auto-goose
			if bl.st == "race" or _lt > 13.0:
				lab_m["stall_strike"] = int(strikes.get(910, 0)) - int(_l.s0) == 1
				lab_m["auto_goose"] = bl.st == "race"
				lab_m["stall_t"] = _lt
				var ok := true
				for k in ["duck_counts", "duck_nobody_grabbed", "early_slap_no_goose", "goose_after_2_ducks", "flinch_makes_goose", "stall_strike", "auto_goose"]:
					ok = ok and bool(lab_m.get(k, false))
				ok = ok and float(lab_m.stall_t) < PICK_MAX + FORCE_AUTO + 0.5
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()


## Back to a fresh pick with everyone seated again (labs).
func _lab_reset_pick(bl: Dictionary, picker: int) -> void:
	if bl.st == "race" or bl.st == "result":
		var g := int(bl.goose)
		bl.sitter = 0
		if g != 0 and g != picker and int(bl.gseat) >= 0:
			_seat(bl, bl.gseat, g)
	# whoever isn't the Picker goes back on a free seat
	for pid in bl.members:
		if pid == picker or _seat_idx(bl, pid) >= 0:
			continue
		for si in bl.seats.size():
			if int(bl.seats[si].pid) == 0 and bl.seats[si].f == "":
				_seat(bl, si, pid)
				break
	for si in bl.seats.size():
		if int(bl.seats[si].pid) == picker:
			bl.seats[si].pid = 0
	bl.picker = picker
	seat_of_rebuild()
	for si in bl.seats.size():
		var pid: int = bl.seats[si].pid
		if pid > 0:
			_seat(bl, si, pid)
	_start_pick(bl)
	var pk = _p(picker)
	if pk != null and not bl.seats.is_empty():
		_put(pk, _next_to(bl, 0, LANE_R, 0.5))


func _lab_no_stall() -> bool:
	return (Net.lab == "ddg_race" and _ls < 30) or (Net.lab == "ddg_pick" and _ls < 6)


## Start a race on blanket bl with `g` as the Goose (already up), with given lap progress.
func _lab_race_start(bl: Dictionary, g: int, pp: float, gp: float) -> void:
	_lab_reset_pick(bl, 910)
	_goose(bl, _seat_idx(bl, g), true)
	bl.prog[910] = pp * TAU
	bl.prog[g] = gp * TAU


func _lab_sync_ang(bl: Dictionary) -> void:
	for r in _runners(bl):
		var q = _p(r)
		if q != null:
			bl.last[r] = _ang(bl, q.global_position)


func _sat(bl: Dictionary, pid: int) -> bool:
	return int(bl.sitter) == pid or (bl.st == "result" and seat_of.has(pid))


## ddg_race: the seat lock, wrong way, double sits, yanks, settled seats, the photo finish, race lengths.
func _lab_race() -> void:
	var bl: Dictionary = blankets[0] if not blankets.is_empty() else {}
	var a = _lab_bot(0)
	var g = _lab_bot(1)
	if _ls < 30:
		_lab_idle_all()
	var gs: int = int(bl.get("gseat", -1)) if not bl.is_empty() else -1
	var sp := _seat_pt(bl, gs) if gs >= 0 else Vector3.ZERO
	var out := _out_dir(bl, gs) if gs >= 0 else Vector3.ZERO
	var tan := Vector3(-out.z, 0, out.x)
	match _ls:
		0:
			_lab_spawn(3)
			_ls = 1
		1:
			if _lt > 0.3:
				_lab_blanket(910, [911, 1, 912])
				_lab_race_start(blankets[0], 911, 0.5, 0.5)
				_ls = 2
				_lt = 0.0
		2:   # locked under 85%
			if _lt < 0.05:
				_put(g, sp + out * 0.7 + Vector3.UP * 0.1)
				_put(a, _next_to(bl, 0, LANE_R, 1.0))
				_lab_sync_ang(bl)
			elif _lt > 0.15 and _lt < 0.27:
				_press_in(911, 8)
			elif _lab_step(0.5):
				lab_m["locked_under_85"] = int(bl.sitter) == 0 and bl.st == "race"
		3:   # wrong way: the Goose runs the Picker's way for a second
			if _lt < 0.05:
				_put(g, _lane_pt(bl, float(bl.seats[gs].a) + 1.5) + Vector3.UP * 1.0)
				_lab_sync_ang(bl)
				bl.prog[911] = 0.0
			else:
				var ga := _ang(bl, g.global_position)
				var tgt := _lane_pt(bl, ga + PICKER_DIR * 0.6)
				var to: Vector3 = tgt - g.global_position
				_press_in(911, 0, Vector2(to.x, to.z).normalized())
				if _lab_step(1.2):
					lab_m["wrong_way_progress"] = float(bl.prog.get(911, 0.0)) / TAU
					lab_m["wrong_way_ok"] = float(lab_m.wrong_way_progress) < 0.02
					_lab_race_start(bl, 911, 0.9, 0.9)
		4:   # same-tick double sit: the closer one sits
			if _lt < 0.05:
				_put(g, sp + out * 0.75 + Vector3.UP * 0.05)
				_put(a, sp + out * 0.75 + tan * 0.75 + Vector3.UP * 0.05)
				_lab_sync_ang(bl)
			elif _lt > 0.15 and _lt < 0.27:
				_press_in(911, 8)
				_press_in(910, 8)
			elif _lab_step(0.4):
				lab_m["double_sit_closer"] = _sat(bl, 911)
				_lab_race_start(bl, 911, 0.9, 0.9)
		5:   # equal distance: tie goes to the Picker
			if _lt < 0.05:
				_put(g, sp + out * 0.75 - tan * 0.6 + Vector3.UP * 0.05)
				_put(a, sp + out * 0.75 + tan * 0.6 + Vector3.UP * 0.05)
				_lab_sync_ang(bl)
			elif _lt > 0.15 and _lt < 0.27:
				_press_in(911, 8)
				_press_in(910, 8)
			elif _lab_step(0.4):
				lab_m["tie_to_picker"] = _sat(bl, 910)
				_lab_race_start(bl, 911, 0.9, 0.9)
				_l["y0"] = int(lab_m.get("_yanks", 0))
		6:   # yank in the settle window, then the yanker sits
			if _lt < 0.05:
				_put(g, sp + out * 0.6 + Vector3.UP * 0.05)
				_put(a, sp + out * 1.45 + Vector3.UP * 0.05, -out)
				_lab_sync_ang(bl)
			elif _lt < 0.17:
				_press_in(911, 8)
				_press_in(910, 2, Vector2.ZERO, -out)
			elif _lt < 0.75:
				var tgt: Vector3 = g.global_position
				_press_in(910, 2, Vector2(out.x, out.z) if a.grab_target != null else Vector2.ZERO, tgt - a.global_position)
			elif _lt < 1.4:
				var to: Vector3 = sp + out * 0.8 - a.global_position
				var pr := 8 if fmod(_lt, 0.2) < 0.1 else 0
				_press_in(910, pr, Vector2(to.x, to.z).limit_length(1.0))
				if _sat(bl, 910):
					_lt = 1.5
			elif _lab_step(1.5):
				lab_m["yank_unseats"] = int(lab_m.get("_yanks", 0)) > int(_l.y0)
				lab_m["yanker_sits"] = _sat(bl, 910) or seat_of.has(910)
				_lab_race_start(bl, 911, 0.9, 0.9)
				_l["y0"] = int(lab_m.get("_yanks", 0))
		7:   # settled (after 0.5 s): can't be yanked
			if _lt < 0.05:
				_put(g, sp + out * 0.6 + Vector3.UP * 0.05)
				_put(a, sp + out * 1.45 + Vector3.UP * 0.05, -out)
				_lab_sync_ang(bl)
			elif _lt < 0.17:
				_press_in(911, 8)
			elif _lt < 0.8:
				pass
			elif _lt < 1.6:
				_press_in(910, 2, Vector2(out.x, out.z) if a.grab_target != null else Vector2.ZERO, g.global_position - a.global_position)
			elif _lab_step(1.7):
				lab_m["settled_safe"] = seat_of.has(911) and int(lab_m.get("_yanks", 0)) == int(_l.y0)
				_lab_race_start(bl, 911, 0.6, 0.6)
				bl.prog[910] = 0.4 * TAU
				_put(g, _lane_pt(bl, 0.3) + Vector3.UP * 1.0)
				_put(a, _lane_pt(bl, 2.5) + Vector3.UP * 1.0)
				_lab_sync_ang(bl)
		8:   # nobody sits: the 10 s photo finish goes to more progress
			if bl.st == "result" or _lt > RACE_MAX + 1.0:
				lab_m["photo_finish_to_progress"] = seat_of.has(911) and not seat_of.has(910)
				lab_m["photo_t"] = _lt
				_ls = 30
				_lt = 0.0
		_:
			_lab_sim_circle([4, 8, 12], 6, "race")


## Bot races at several sizes. kind "race": lengths; "balance": Goose-home rate, trips, slaps at the crossing.
func _lab_sim_circle(sizes: Array, per: int, kind: String) -> void:
	if not _l.has("sim_i"):
		_l["sim_i"] = -1
	if int(_l.sim_i) < 0 or int(_l.get("sim_races", 0)) >= per:
		if int(_l.sim_i) >= 0:
			var n: int = sizes[int(_l.sim_i)]
			var races_n := maxi(int(_l.sim_races), 1)
			if kind == "race":
				lab_m["race_len_%d" % n] = float(_l.sim_len) / races_n
			else:
				lab_m["goose_home_%d" % n] = float(_l.sim_goose) / races_n
				lab_m["trips_per_race_%d" % n] = float(int(lab_m.get("_trips", 0)) - int(_l.trips0)) / races_n
				lab_m["cross_slaps_per_race_%d" % n] = float(int(lab_m.get("_cross_slaps", 0)) - int(_l.slaps0)) / races_n
				lab_m["photo_%d" % n] = float(_l.sim_photo) / races_n
				lab_m["race_len_%d" % n] = float(_l.sim_len) / races_n
		_l.sim_i = int(_l.sim_i) + 1
		if int(_l.sim_i) >= sizes.size():
			_lab_finish_circle(kind, sizes)
			return
		var n2: int = sizes[int(_l.sim_i)]
		_unseat_all()
		_clear_phys()
		blankets = []
		_lab_spawn(n2 - 1)
		_l["sim_races"] = 0
		_l["sim_goose"] = 0
		_l["sim_len"] = 0.0
		_l["sim_photo"] = 0
		_l["trips0"] = int(lab_m.get("_trips", 0))
		_l["slaps0"] = int(lab_m.get("_cross_slaps", 0))
		_l["sim_wait"] = 0.3
		stage = "lab"
		return
	if stage == "lab":
		_l.sim_wait = float(_l.sim_wait) - get_physics_process_delta_time()
		if float(_l.sim_wait) <= 0.0:
			_make_blankets(everyone())
			stage = "circle"
			for bl in blankets:
				_start_pick(bl)
		return
	_li.clear()
	for pid in everyone():
		_li[pid] = bot_input(pid, _now)


func _lab_finish_circle(kind: String, sizes: Array) -> void:
	var ok := true
	if kind == "race":
		for k in ["locked_under_85", "wrong_way_ok", "double_sit_closer", "tie_to_picker", "yank_unseats", "yanker_sits", "settled_safe", "photo_finish_to_progress"]:
			ok = ok and bool(lab_m.get(k, false))
		for n in sizes:
			var l := float(lab_m.get("race_len_%d" % n, 0.0))
			ok = ok and l > 2.0 and l < 9.0
	else:
		for n in sizes:
			var gh := float(lab_m.get("goose_home_%d" % n, 0.0))
			ok = ok and gh >= 0.25 and gh <= 0.75 and float(lab_m.get("trips_per_race_%d" % n, 9.0)) < 1.2
	lab_m["result"] = "ok" if ok else "FAIL"
	lab_report()


func _lab_race_log(bl: Dictionary, winner: int, how: String) -> void:
	if not _l.has("sim_races") or stage != "circle":
		return
	_l.sim_races = int(_l.sim_races) + 1
	_dbg("sim race %d (size %d)" % [int(_l.sim_races), everyone().size()])
	if winner == int(bl.goose):
		_l.sim_goose = int(_l.sim_goose) + 1
	if how == "photo":
		_l.sim_photo = int(_l.sim_photo) + 1
	_l.sim_len = float(_l.sim_len) + float(bl.race_t)


## ddg_roast: bot roasts at 2, 4 and 8 players; ddg_roast_big: 12 and 16 (two geese). Split in two (phase 2,
## 2026-11-29) so each fits check_game.sh's 400 s per lab on a loaded machine (the four sizes in one lab took
## 5-6 min alone, more under the parallel suite).
var ROAST_SIZES: Array = []


func _roast_lab() -> bool:
	return Net.lab == "ddg_roast" or Net.lab == "ddg_roast_big"
const ROASTS_PER := 30


func _lab_sim_roast() -> void:
	if not _l.has("r_i"):
		_l["r_i"] = -1
		_l["r_n"] = ROASTS_PER
		ROAST_SIZES = [12, 16] if Net.lab == "ddg_roast_big" else [2, 4, 8]
		if OS.has_environment("DDG_SIZES"):
			ROAST_SIZES = Array(OS.get_environment("DDG_SIZES").split_floats(",")).map(func(x): return int(x))
	if stage in ["end", "over"] or int(_l.r_i) < 0:
		if int(_l.r_n) >= ROASTS_PER:
			if int(_l.r_i) >= 0:
				var n: int = ROAST_SIZES[int(_l.r_i)]
				var m := float(maxi(int(_l.r_n), 1))
				lab_m["escape_%d" % n] = float(_l.r_esc) / m
				lab_m["early_roasted_%d" % n] = float(_l.r_early) / m
				lab_m["points_per_roaster_%d" % n] = float(_l.r_pts) / m / float(maxi(n - (2 if n >= TWO_BLANKETS_AT else 1), 1))
				lab_m["throwbacks_%d" % n] = float(_l.r_tb) / m
				lab_m["honks_%d" % n] = float(_l.r_honk) / m
			_l.r_i = int(_l.r_i) + 1
			if int(_l.r_i) >= ROAST_SIZES.size():
				# Sanity guards, sized for the noise (phase 2, 2026-11-29). 30 roasts per size is a binomial sample:
				# at a true rate of 0.3-0.5 one size's rate has a standard deviation of about 0.09, so the old
				# per-size band (0.08-0.60) failed a correct game about one run in 8 (12 players sat at ~0.5, one
				# sd under the cap). Now: every size escapes sometimes and not almost always (0 < e < 0.8, over
				# 3 sd), and the pooled rate over all sizes (120 roasts, sd ~0.045) sits in 0.12-0.55: that's the
				# guard that catches a real balance break. The design target is 0.2-0.35 per size.
				var ok := bool(_l.get("winner_ok", true))
				var pooled := 0.0
				for n in ROAST_SIZES:
					var e := float(lab_m.get("escape_%d" % n, 0.0))
					pooled += e / float(ROAST_SIZES.size())
					ok = ok and e > 0.0 and e < 0.8
				lab_m["escape_pooled"] = pooled
				# (two geese: either one escaping counts. ROAST_SCALE_TWO + ROAST_T_TWO were re-tuned 2026-12-03 from
				# ~0.52 to ~0.2-0.35 at 9-16 players, so the big lab's band is 0.10-0.50: 60 roasts, sd ~0.06)
				if ROAST_SIZES.size() >= 2:
					if ROAST_SIZES.min() >= TWO_BLANKETS_AT:
						ok = ok and pooled >= 0.10 and pooled <= 0.50
					else:
						ok = ok and pooled >= 0.12 and pooled <= 0.55
				lab_m["pool_ends_with_goose_winner"] = bool(_l.get("winner_ok", true))
				if ROAST_SIZES.max() >= TWO_BLANKETS_AT:
					lab_m["two_geese"] = bool(_l.get("two_geese", false))
					ok = ok and bool(_l.get("two_geese", false))
				lab_m["result"] = "ok" if ok else "FAIL"
				lab_report()
				return
			_lab_spawn(int(ROAST_SIZES[int(_l.r_i)]) - 1)
			_l["r_n"] = 0
			_l["r_esc"] = 0
			_l["r_early"] = 0
			_l["r_pts"] = 0.0
			_l["r_tb"] = 0
			_l["r_honk"] = 0
		_lab_new_roast()
		return
	_li.clear()
	for pid in everyone():
		_li[pid] = bot_input(pid, _now)


func _lab_new_roast() -> void:
	_clear_ammo()
	_clear_phys()
	var ids := everyone()
	ids.shuffle()
	geese = ids.slice(0, 2 if ids.size() >= TWO_BLANKETS_AT else 1)
	if geese.size() == 2:
		_l["two_geese"] = true
	roasted = []
	escaped = []
	doneness = {}
	round_points.clear()
	_round_chef = {}
	pies = {}
	for pid in ids:
		pies[pid] = randi_range(0, 2)
	tables = []
	for t in TABLES:
		tables.append([TABLE_BOTTLES, TABLE_BALLOONS])
	for gid in geese:
		doneness[gid] = 0.0
	lab_m["_early"] = 0
	lab_m["_throwbacks"] = 0
	lab_m["_honks"] = 0
	_bm.clear()
	for p in players():
		p.knocked = 0.0
	_place_roast()
	stage = "reveal"
	stage_t = 0.5


func _lab_roast_log(esc: Array) -> void:
	if not _roast_lab() or not _l.has("r_n"):
		return
	_l.r_n = int(_l.r_n) + 1
	if not esc.is_empty():
		_l.r_esc = int(_l.r_esc) + 1
		var w := _end_winners.duplicate()
		w.sort()
		var e := esc.duplicate()
		e.sort()
		if w != e:
			_l["winner_ok"] = false
	var tot := 0.0
	for pid in round_points:
		tot += float(round_points[pid])
	_l.r_pts = float(_l.r_pts) + tot
	_l.r_early = int(_l.r_early) + int(lab_m.get("_early", 0))
	_l.r_tb = int(_l.r_tb) + int(lab_m.get("_throwbacks", 0))
	_l.r_honk = int(_l.r_honk) + int(lab_m.get("_honks", 0))


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Where falling puts you: your lane round your blanket, the grill (roast / reveal), or the spectator strip.
func unstuck_point(p) -> Vector3:
	var pid: int = p.peer_id
	if stage == "roast" or stage == "reveal":
		return GRILL + Vector3(0, 1.0, -SAUCE_R - 1.0)
	for bl in blankets:
		if bl.members.has(pid):
			return _lane_pt(bl, _ang(bl, p.global_position)) + Vector3.UP * 1.0
	return Vector3(0, 1.2, BLANKET_Z + HEDGE_R + 3.0)


func unstuck_allowed(p) -> String:
	var pid: int = p.peer_id
	if seat_of.has(pid):
		return "You're sitting: you're not stuck!"
	if stage == "reveal":
		return "Wait for the reveal."
	if stage == "circle":
		for bl in blankets:
			if bl.members.has(pid):
				return "Not during the chase!"
	if stage == "roast" and geese.has(pid):
		return "No escaping the roast!"
	return ""
