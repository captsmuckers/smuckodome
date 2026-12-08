extends "res://scripts/modes/round_mode.gd"
## MOW YOUR STRIPES: a SmuckoDome mini-game (Teams, best of 3). Brief: jobs/mow_your_stripes.md.
##
## RED vs BLUE, everyone on a ride-on mower. The back lawn is a grid of grass cells (NX x NZ). Every cell
## your mower's deck passes over turns your team's colour, the other team's stripes included (and the shade
## follows your heading, so you get real lawn stripes). Biggest share of the lawn when the ~60 s clock runs
## out wins the round. Driving hard into an enemy mower (or a {slap} lunge into it) STALLS it for a couple
## of seconds: it can't move or mow. Twists: the sprinkler pops up on the leading team's stripes and the
## grass grows back around it; the dog bolts across the lawn and stalls anyone it runs into; garden gnomes
## stand around the lawn and stall you if you hit them. Bots fill the teams to at least 2 v 2, even teams.
##
## How the lawn is done: the server owns `grid` (one byte per cell: 0 grass, 1 RED, 2 BLUE, +4 = the other
## stripe shade). It's sent to clients deflate-compressed (_c_lawn, a few hundred bytes, ~7 times a second
## when it changed and once a second anyway for late joiners). Clients draw it with one MultiMesh (one
## instance per cell: tall shaggy tuft = grass, flat coloured stripe = mown) and only touch changed cells.
##
## Tuning knobs: the constants block (NX/NZ/CELL lawn size, CUT_R deck size, RAM_*/STALL_* ramming,
## SPRINK_*, DOG_*, GNOME_*, ROUND_T). MOW_LOG=1 prints a trace (rams, stalls, hazards, bots).
## Labs: mow_paint (mowing paints cells for the right team, repainting moves cells between teams, the counts
## always match a recount, the sprinkler regrows a patch), mow_ram (a ram stalls an enemy and a stalled
## mower can't mow; teammates and slow bumps don't stall; a gnome stalls you), mow_bots (4 v 4 bots play a
## whole match: lawn mown, rams happen, a team wins), mow_rules (cell credit cooldown, tailgating isn't a ram).
## Unfinished / not verified: sounds are stock (kart_hit, splash, oof, kart_horn); no mower engine sound;
## the look of the lawn/gnomes/dog was only checked in screenshots, never in a real networked game.

const META := {
	"id": "mow_your_stripes",
	"name": "MOW YOUR STRIPES",
	"type": "Teams",
	"music": "racing",   # scripts/music.gd
	"quick": true,
	"players": [2, 16],
	"author": "Claude",
	"card": {
		"goal": "Mow the lawn in your team's colour (bots fill the teams to at least 2 a side).",
		"how": [
			"{drive} your mower: grass you cut turns your colour, even the other team's stripes.",
			"Ram an enemy mower at speed, or {slap} to lunge into it: it STALLS. {jump} is a quick boost.",
			"Miss the gnomes and the dog. The sprinkler makes the grass grow back.",
			"Biggest share of the lawn after 60 s takes the round. Best of 3.",
		],
		"tip": "Their stripes look so much better in your colour.",
		"score": "Biggest share of the lawn at 60 s takes the round. {rounds}. A rammed mower stalls.",
		"controls": [["{drive}", "Mow"], ["{jump}", "Quick boost"], ["{slap}", "Lunge into a mower"]],
		"team": "Teams",
	},
	"settings": [
		{"use": "level"},
		{"use": "rounds"},
		{"use": "bots"},
	],
	"shot_cam": "0,21,19,0,0,1.5",
	"labs": ["mow_paint", "mow_ram", "mow_bots", "mow_rules", "mow_spawn", "mow_procgen", "mow_your_stripes_settings"],
}

# ------------------------------------------------------------------ tuning
const ROUND_T := 60.0
const NX := 32                 # lawn cells along x
const NZ := 20                 # lawn cells along z
const CELL := 1.0              # m per cell
const HX := NX * CELL * 0.5    # the lawn is x in [-HX, HX], z in [-HZ, HZ]
const HZ := NZ * CELL * 0.5
const N := NX * NZ
const CUT_R := 0.85            # cells whose centre is this close to the deck get mown
const DECK_FWD := 0.15         # deck centre, m ahead of the mower's centre
const MOWER_SPEED := 5.5       # (the "mower" preset's top speed; kept, set again here to be explicit)
const RAM_R := 2.0             # mowers closer than this (flat, centres) are touching
const RAM_V := 3.2             # closing speed (m/s, along the line between them) that counts as a ram
const HEADON_DV := 0.9         # both ramming within this of each other: both stall
const STALL_T := 2.2           # s a rammed mower is stalled
const STALL_IMMUNE := 1.4      # s after a stall ends when it can't be stalled again
const RAM_KNOCK := 3.5         # m/s shove on the victim
const GNOME_HIT_R := 1.45     # (checked a little before contact: the gnome is solid)
const GNOME_V := 1.4           # m/s toward the gnome to count as hitting it
const GNOME_STALL := 2.0
const SPRINK_FIRST := 12.0
const SPRINK_EVERY := Vector2(13.0, 17.0)
const SPRINK_WARN := 2.0
const SPRINK_T := 4.0
const SPRINK_R := 3.2
const DOG_FIRST := 22.0
const DOG_EVERY := Vector2(17.0, 23.0)
const DOG_WARN := 1.5
const DOG_V := 7.5
const DOG_HIT_R := 1.3
const DOG_STALL := 1.8
const SYNC_DT := 0.15
const CREDIT_CD := 5.0         # a cell credits whoever takes it at most once per this many s (review 3.28 S1)
const MAX_PLAYERS := 16
const BOT_NAMES := ["Chet", "Deb", "Lou", "Kit", "Moe", "Ida", "Sal", "Viv", "Ray", "Fay", "Hal"]
const Audio = preload("res://scripts/audio.gd")
const Fx = preload("res://scripts/fx.gd")
const LAB_SOLO := ["mow_paint", "mow_ram", "mow_rules"]   # scripted labs: no filler bots, no hazards
const Seeded = preload("res://scripts/procgen/seeded.gd")
const LevelSeed = preload("res://scripts/procgen/level_seed.gd")
const GNOME_GAP := 5.0         # m between gnomes
var level_seed := 0            # gnome layouts (LevelSeed prefix "mow"; labs: 0, still mirrored), server only

# ------------------------------------------------------------------ server state
var grid := PackedByteArray()
var counts := [0, 0]
var mowers := {}              # peer -> vehicle
var stall := {}               # peer -> seconds left stalled
var immune := {}              # peer -> seconds left immune
var gnomes: Array = []
var sprinkler = null
var dog = null
var my_bots: Array = []
var _clock := 0.0
var _bt := 0.0
var _sync_t := 0.0
var _full_t := 0.0
var _dirty := true
var _gnome_cd := {}           # peer -> seconds
var _sprink_state := "off"    # off, warn, on
var _sprink_t := SPRINK_FIRST
var _sprink_pos := Vector3.ZERO
var _sprink_on_t := 0.0
var _dog_state := "off"       # off, warn, run
var _dog_t := DOG_FIRST
var _dog_from := Vector3.ZERO
var _dog_to := Vector3.ZERO
var _dog_s := 0.0
var _dog_hit: Array = []
var _bot := {}                # peer -> bot brain
# Stats.
var cells_by := {}
var _credit_t := PackedFloat32Array()   # cell -> _clock when it last credited someone
var rams := {}
var stalled_n := {}
var gnome_hits := {}
var dog_hits := {}
var round_share: Array = []
var sprinkles := 0
var dog_runs := 0
var regrown := 0
# Labs.
var _lab := {}
var _lab_done := false
# Client.
var _mm: MultiMesh = null
var _vis := PackedByteArray()
var _cl_stalled: Array = []


func _init() -> void:
	super._init()
	round_time = ROUND_T
	cam_dist = 10.5
	cam_pitch = -38.0
	spawn_center = Vector3(0, 1.0, 0)
	grid.resize(N)
	grid.fill(0)


static func side(t: int) -> float:
	return -1.0 if t == 0 else 1.0


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game != null else null
	return str(p.pname) if p != null and is_instance_valid(p) else "someone"


static func cell_center(i: int) -> Vector3:
	return Vector3(-HX + (i % NX + 0.5) * CELL, 0.0, -HZ + (i / NX + 0.5) * CELL)


static func cell_at(pos: Vector3) -> int:
	var ix := int(floor((pos.x + HX) / CELL))
	var iz := int(floor((pos.z + HZ) / CELL))
	if ix < 0 or iz < 0 or ix >= NX or iz >= NZ:
		return -1
	return iz * NX + ix


# ------------------------------------------------------------------ level (every computer)

func build_static() -> void:
	if game == null or game.is_server:
		level_seed = level_seed_for("mow")   # (the pre-match LEVEL row, round_mode.gd; here: a practice round's replay_level is still set)
	wall_in(Vector3(-45, -3, -45), Vector3(45, 0, 45))   # hard walls: nobody leaves the map (playtest 2026-11-28)
	Build.box(self, Vector3(90, 1, 90), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(HX + 4.0, HZ + 4.0), 37)
	# A brick-red mulch border round the lawn, then the fence.
	var bc := Color(0.45, 0.3, 0.2)
	Build.box(self, Vector3(HX * 2.0 + 3.0, 0.04, 1.5), Vector3(0, 0.02, -HZ - 0.75), bc, Vector3.ZERO, false)
	Build.box(self, Vector3(HX * 2.0 + 3.0, 0.04, 1.5), Vector3(0, 0.02, HZ + 0.75), bc, Vector3.ZERO, false)
	Build.box(self, Vector3(1.5, 0.04, HZ * 2.0), Vector3(-HX - 0.75, 0.02, 0), bc, Vector3.ZERO, false)
	Build.box(self, Vector3(1.5, 0.04, HZ * 2.0), Vector3(HX + 0.75, 0.02, 0), bc, Vector3.ZERO, false)
	var fx := HX + 1.5
	var fz := HZ + 1.5
	Build.fence_wall(self, Vector3(fx * 2.0, 1.2, 0.2), Vector3(0, 0.6, -fz))
	Build.fence_wall(self, Vector3(fx * 2.0, 1.2, 0.2), Vector3(0, 0.6, fz))
	Build.fence_wall(self, Vector3(0.2, 1.2, fz * 2.0), Vector3(-fx, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, fz * 2.0), Vector3(fx, 0.6, 0))
	# Team sheds at each end: where your mowers start.
	for t in 2:
		var s := side(t)
		var tc: Color = TEAM_COLORS[t]
		Build.box(self, Vector3(2.6, 2.4, 3.2), Vector3(s * (fx + 2.0), 1.2, 0), tc.lerp(Color(0.95, 0.92, 0.85), 0.45))
		Build.box(self, Vector3(3.0, 0.25, 3.6), Vector3(s * (fx + 2.0), 2.5, 0), tc.darkened(0.35))
		Build.banner(self, "%s SHED" % TEAM_NAMES[t], Vector3(s * (fx - 0.3), 0, -HZ + 1.0), tc, -s * 90.0, 64, 2.2)
		Build.banner(self, "%s SHED" % TEAM_NAMES[t], Vector3(s * (fx - 0.3), 0, HZ - 1.0), tc, -s * 90.0, 64, 2.2)
	Build.board(self, "KEEP OFF THE GRASS", Vector3(-6.0, 0, -fz - 0.6), 0.0, 34)
	Build.board(self, "BEWARE OF DOG", Vector3(6.0, 0, -fz - 0.6), 0.0, 34)
	Build.model(self, "suburban/tree-large", Vector3(-HX - 5.0, 0, HZ + 4.5), Vector3(0, 6.5, 0))
	Build.model(self, "suburban/tree-small", Vector3(HX + 5.5, 0, -HZ - 4.0), Vector3(0, 4.0, 0))
	if not Net.dedicated:
		_build_lawn()


## The lawn: one MultiMesh, one box per cell (tall tuft = grass, flat stripe = mown).
func _build_lawn() -> void:
	var bm := BoxMesh.new()
	bm.size = Vector3.ONE
	var m := StandardMaterial3D.new()
	m.vertex_color_use_as_albedo = true
	m.vertex_color_is_srgb = true
	m.albedo_color = Color.WHITE
	m.roughness = 0.9
	Build.toon(m)
	bm.material = m
	_mm = MultiMesh.new()
	_mm.transform_format = MultiMesh.TRANSFORM_3D
	_mm.use_colors = true
	_mm.mesh = bm
	_mm.instance_count = N
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = _mm
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	add_child(mi)
	_vis.resize(N)
	_vis.fill(0)
	for i in N:
		_set_cell(i, 0)


static func _hash(i: int) -> float:
	return fposmod(sin(float(i) * 12.9898 + 78.233) * 43758.5453, 1.0)


func _set_cell(i: int, v: int) -> void:
	var c := cell_center(i)
	var own := v & 3
	var h := 0.03
	var col: Color
	if own == 0:
		var r := _hash(i)
		h = 0.16 + r * 0.1
		col = Color(0.2 + r * 0.06, 0.42 + r * 0.1, 0.13 + r * 0.04)
	else:
		var tc: Color = TEAM_COLORS[own - 1]
		col = Color(0.45, 0.7, 0.3).lerp(tc, 0.8)
		if v & 4:
			col = col.darkened(0.22)
	_mm.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3(CELL, h, CELL)), c + Vector3(0, h * 0.5 + 0.002, 0)))
	_mm.set_instance_color(i, Build.grade(col))


# ------------------------------------------------------------------ the match (server)

func level_key() -> String:
	return LevelSeed.level_key("mow", level_seed)


func server_start() -> void:
	if Net.lab == "mow_procgen":
		_lab_procgen()   # (reports and quits)
	if Net.short_rounds:
		round_time = minf(round_time, 12.0)
	if Net.lab in LAB_SOLO:
		round_time = 999.0
	if Net.lab == "smoke":
		_spawn_bots()
	_balance()
	_next_round()


## Filler bots: at least 2 v 2 and even teams (4 v 4 in mow_bots). Runs at the start and twice a second:
## a human who joins takes a filler bot's place, and a human who leaves is replaced by a bot.
func _balance() -> void:
	if not preload("res://scripts/bots.gd").on():
		return   # BOTS OFF (the yard's BOTS box, scripts/bots.gd): no filler
	if Net.lab in LAB_SOLO:
		return
	var per_team := 4 if Net.lab == "mow_bots" else 2
	if Net.lab == "mow_spawn" and _lab.has("per_team"):
		per_team = int(_lab.per_team)
	for _k in 12:
		var a := [team_ids(0).size(), team_ids(1).size()]
		var big := 0 if a[0] > a[1] else 1
		var small := 1 - big
		if a[0] == a[1] and a[0] >= per_team:
			return
		if a[big] > a[small] and a[big] > per_team:
			var bot := _filler_on(big)
			if bot != 0:
				_remove_bot(bot)
				continue
		if a[0] + a[1] >= MAX_PLAYERS:
			return
		_add_bot(small if a[small] < a[big] else 0)


func _filler_on(t: int) -> int:
	for pid in my_bots:
		if teams.get(pid, -1) == t and game.players_by_peer.has(pid):
			return pid
	return 0


func _add_bot(t: int) -> int:
	var pid := 940
	while game.players_by_peer.has(pid) or my_bots.has(pid):
		pid += 1
	var k := pid - 940
	teams[pid] = t
	var d := spawn_data(pid)
	d.merge({"peer": pid, "name": "Bot " + BOT_NAMES[k % BOT_NAMES.size()], "color": Color.from_hsv(fmod(k * 0.17 + 0.1, 1.0), 0.55, 0.9)})
	var p = game.spawn("player", spawn_point(pid, 0) + Vector3.UP, d)
	my_bots.append(pid)
	game.inputs[pid] = {"b": 1}   # bots are "ready" on the how-to-play card
	_log("bot %s joins %s" % [p.pname, TEAM_NAMES[t]])
	if round_n > 0:
		_seat(p)
	return pid


func _remove_bot(pid: int) -> void:
	var b = game.players_by_peer.get(pid)
	my_bots.erase(pid)
	teams.erase(pid)
	game.inputs.erase(pid)
	_drop_mower(pid)
	if b != null and is_instance_valid(b):
		_log("bot %s leaves" % b.pname)
		game.despawn(b.eid)


## A human who joins while filler bots play takes a bot's team (the bot then leaves).
func spawn_data(pid: int) -> Dictionary:
	if not teams.has(pid) and not my_bots.has(pid) and Net.is_peer(pid):
		for b in my_bots:
			if game.players_by_peer.has(b):
				teams[pid] = teams[b]
				break
	return team_spawn_data(pid)


func on_player_spawned(p) -> void:
	if my_bots.has(p.peer_id) or round_n == 0:
		return
	_balance()
	if in_round(p.peer_id):
		_seat(p)   # (a mid-round joiner gets no mower: benched until the next round)


## A human who joins mid-round sits it out (round machine) on the patio by the house, off the lawn.
func bench_spot(_p):
	return Vector3(0.0, 1.0, HZ + 3.0)


## Where a body or a fresh mower goes: the player's spawn slot if it's clear, else the nearest clear slot on
## the team's start lines. (Owner bug 2026-11-29, "I spawned on top of a bot": round_spawn() counts the team
## as it is NOW, so a player seated later (a joiner before they're in team_ids, a re-seat after a filler bot
## left or arrived, a flipped mower put back) got the slot of a mower already parked there for the old
## head count: two mowers, and two riders, in one spot.)
func spawn_point(pid: int, idx: int) -> Vector3:
	return _free_spot(pid) if round_n > 0 else round_spawn(pid, idx)


const SPOT_GAP := 2.0   # m between parked mowers (they're ~1.2 wide)


func _free_spot(pid: int) -> Vector3:
	var want := round_spawn(pid, 0)
	if _spot_free(want, pid):
		return want
	var t := team_of(pid)
	var best := want
	var bd := INF
	for row in 3:
		for k in 13:
			var c := Vector3(side(t) * (HX - 1.6 - row * 2.4), 0.7, -HZ + 1.5 + k * (HZ * 2.0 - 3.0) / 12.0)
			var d := c.distance_to(want)
			if d < bd and _spot_free(c, pid):
				bd = d
				best = c
	return best


func _spot_free(at: Vector3, pid: int) -> bool:
	for q in mowers:
		var v = mowers[q]
		if q != pid and v != null and is_instance_valid(v) and Vector2(v.global_position.x - at.x, v.global_position.z - at.z).length() < SPOT_GAP:
			return false
	for p in players():
		if p.peer_id != pid and p.vehicle == null and not p.benched and Vector2(p.global_position.x - at.x, p.global_position.z - at.z).length() < 1.2:
			return false
	return true


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward the middle of the lawn.
func home_dir(_team: int, from: Vector3) -> Vector3:
	return Vector3(0, 0, 0) - from


func round_spawn(pid: int, _i: int) -> Vector3:
	var t := team_of(pid)
	var mates := team_ids(t)
	mates.sort()
	var k := maxi(mates.find(pid), 0)
	var n := maxi(mates.size(), 1)
	var z := (k - (n - 1) * 0.5) * minf(2.8, (HZ * 2.0 - 3.0) / n)
	return Vector3(side(t) * (HX - 1.6), 0.7, z)


func _spawn_yaw(t: int) -> float:
	return -PI * 0.5 if t == 0 else PI * 0.5   # facing the middle (mowers drive along -z)


func _mower_deco(t: int) -> Array:
	var c: Color = TEAM_COLORS[t]
	return [
		{"shape": "cyl", "radius": 0.035, "height": 1.7, "offset": Vector3(0.42, 1.1, 0.7), "color": WHITE, "nocol": true},
		{"size": Vector3(0.05, 0.5, 0.75), "offset": Vector3(0.42, 1.75, 1.08), "color": c, "nocol": true},
		{"size": Vector3(1.18, 0.12, 0.5), "offset": Vector3(0, 0.42, -0.62), "color": c, "nocol": true},
		{"size": Vector3(1.18, 0.12, 0.3), "offset": Vector3(0, 0.42, 0.75), "color": c, "nocol": true},
	]


## Put a player on their mower (a fresh one at their spawn if theirs is gone).
func _seat(p) -> void:
	var pid: int = p.peer_id
	var v = mowers.get(pid)
	if p.vehicle != null and is_instance_valid(p.vehicle):
		if p.vehicle == v:
			return
		p.vehicle.remove(p, false)
	if v == null or not is_instance_valid(v) or (v.driver != null and v.driver != p):
		_drop_mower(pid)
		var t := team_of(pid)
		var pos := _free_spot(pid)
		if Net.lab == "mow_spawn":
			_lab_gap(pid, pos)
		v = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, _spawn_yaw(t)), pos), {"kind": "mower",
			"color": TEAM_COLORS[t], "no_exit": true, "deco": _mower_deco(t)})
		v.top_speed = MOWER_SPEED
		mowers[pid] = v
	p.global_transform = Transform3D(Basis(), v.global_position + Vector3.UP)
	v.enter(p)


func _drop_mower(pid: int) -> void:
	var v = mowers.get(pid)
	mowers.erase(pid)
	if v != null and is_instance_valid(v):
		v.eject_all(false)
		game.despawn(v.eid)


func setup_round(_n: int) -> void:
	_clock = 0.0
	grid.fill(0)
	counts = [0, 0]
	_dirty = true
	stall.clear()
	immune.clear()
	_gnome_cd.clear()
	_bot.clear()
	for pid in mowers.keys():
		_drop_mower(pid)
	for p in players():
		_seat(p)
	_setup_gnomes()
	_sprink_stop()
	_sprink_t = SPRINK_FIRST
	_dog_state = "off"
	_dog_t = DOG_FIRST
	if dog == null or not is_instance_valid(dog):
		dog = game.spawn("kinematic", Transform3D(Basis(), _dog_park()), {"parts": _dog_parts()})
	dog.global_position = _dog_park()
	if Net.lab in LAB_SOLO:
		_sprink_t = 1e9
		_dog_t = 1e9
	if round_n == 1:
		game.announce("RED vs BLUE: mow the lawn in your colour!", true)
		if _shot_run():
			_demo_paint()


func _dog_park() -> Vector3:
	return Vector3(HX - 3.0, 0.45, -HZ - 3.2)


func _setup_gnomes() -> void:
	for g in gnomes:
		if is_instance_valid(g):
			game.despawn(g.eid)
	gnomes.clear()
	if Net.lab in LAB_SOLO:
		return
	var want := clampi(3 + players().size() / 4, 3, 6)
	for g in _gnome_spots(level_seed, round_n, want):
		gnomes.append(_spawn_gnome(g[0], g[1]))


## A round's gnomes: [[position, yaw], ...]. Fair: the ones on RED's half (x < 0) are mirrored across the team
## axis (x = 0, Seeded.mirror_x / yaw_mirror_x) onto BLUE's half; an odd one out stands on the axis facing
## along it. GNOME_GAP apart, as far in from the edges as before (they were random and unmirrored until
## 2026-12-05). A draw that can't fit them all keeps the most it placed (still mirrored).
static func _gnome_spots(s: int, rnd: int, want: int) -> Array:
	var best: Array = []
	for attempt in 6:
		var r := Seeded.new(s, ["gnomes", rnd, want, attempt])
		var out: Array = []
		for _k in 60:
			if out.size() >= want / 2 * 2:
				break
			var c := Vector3(r.on_grid(-HX + 5.0, -GNOME_GAP * 0.5, 0.1), 0, r.on_grid(-HZ + 2.0, HZ - 2.0, 0.1))
			var yaw: float = r.f(-PI, PI)
			if out.all(func(g): return (g[0] as Vector3).distance_to(c) >= GNOME_GAP and (g[0] as Vector3).distance_to(Seeded.mirror_x(c)) >= GNOME_GAP):
				out.append([c, yaw])
				out.append([Seeded.mirror_x(c), Seeded.yaw_mirror_x(yaw)])
		if want % 2 == 1:
			for _k in 30:
				var c := Vector3(0, 0, r.on_grid(-HZ + 2.0, HZ - 2.0, 0.1))
				if out.all(func(g): return (g[0] as Vector3).distance_to(c) >= GNOME_GAP):
					out.append([c, 0.0 if r.chance(0.5) else PI])
					break
		if out.size() > best.size():
			best = out
		if best.size() >= want:
			break
	return best


func _spawn_gnome(at: Vector3, yaw := 0.0):
	var g = game.spawn("prop", at + Vector3(0, 0.35, 0), {"name": "", "parts": [
		{"shape": "cyl", "radius": 0.3, "height": 0.7, "color": Color(0.2, 0.35, 0.75)},
		{"size": Vector3(0.62, 0.1, 0.62), "offset": Vector3(0, -0.05, 0), "color": Color(0.35, 0.22, 0.12), "nocol": true},
		{"shape": "sphere", "radius": 0.2, "offset": Vector3(0, 0.5, 0), "color": Color(0.96, 0.78, 0.65), "nocol": true},
		{"size": Vector3(0.32, 0.3, 0.12), "offset": Vector3(0, 0.38, 0.2), "color": WHITE, "nocol": true},
		{"shape": "cyl", "radius": 0.22, "height": 0.14, "offset": Vector3(0, 0.66, 0), "color": Color(0.88, 0.12, 0.1), "nocol": true},
		{"shape": "cyl", "radius": 0.15, "height": 0.14, "offset": Vector3(0, 0.79, 0), "color": Color(0.88, 0.12, 0.1), "nocol": true},
		{"shape": "cyl", "radius": 0.08, "height": 0.14, "offset": Vector3(0, 0.92, 0), "color": Color(0.88, 0.12, 0.1), "nocol": true},
		{"shape": "sphere", "radius": 0.04, "offset": Vector3(0, 0.5, 0.2), "color": Color(0.95, 0.5, 0.5), "nocol": true},
	], "frozen": true, "nograb": true, "fragility": 0.0})
	g.global_basis = Basis(Vector3.UP, yaw)
	return g


func _dog_parts() -> Array:
	var fur := Color(0.78, 0.52, 0.26)
	var dark := Color(0.45, 0.28, 0.15)
	return [
		{"size": Vector3(0.4, 0.38, 0.9), "color": fur, "nocol": true},
		{"shape": "sphere", "radius": 0.24, "offset": Vector3(0, 0.26, -0.55), "color": fur.lightened(0.08), "nocol": true},
		{"size": Vector3(0.14, 0.24, 0.07), "offset": Vector3(-0.15, 0.45, -0.5), "color": dark, "nocol": true},
		{"size": Vector3(0.14, 0.24, 0.07), "offset": Vector3(0.15, 0.45, -0.5), "color": dark, "nocol": true},
		{"shape": "sphere", "radius": 0.07, "offset": Vector3(0, 0.25, -0.8), "color": BLACK, "nocol": true},
		{"size": Vector3(0.07, 0.07, 0.42), "offset": Vector3(0, 0.26, 0.58), "rot": Vector3(-35, 0, 0), "color": fur, "nocol": true},
		{"size": Vector3(0.1, 0.3, 0.1), "offset": Vector3(-0.12, -0.3, -0.33), "color": dark, "nocol": true},
		{"size": Vector3(0.1, 0.3, 0.1), "offset": Vector3(0.12, -0.3, -0.33), "color": dark, "nocol": true},
		{"size": Vector3(0.1, 0.3, 0.1), "offset": Vector3(-0.12, -0.3, 0.33), "color": dark, "nocol": true},
		{"size": Vector3(0.1, 0.3, 0.1), "offset": Vector3(0.12, -0.3, 0.33), "color": dark, "nocol": true},
		{"size": Vector3(0.42, 0.08, 0.1), "offset": Vector3(0, 0.08, -0.36), "color": Color(0.85, 0.15, 0.15), "nocol": true},
	]


func server_tick(dt: float) -> void:
	_bt += dt
	if fmod(_bt, 0.5) < dt:
		_balance()
		_cleanup()
	for pid in my_bots:
		game.inputs[pid] = bot_input(pid, _bt)
	if Net.lab == "mow_bots":
		game.inputs[1] = bot_input(1, _bt)
	if Net.lab in LAB_SOLO and phase in ["play", "post"]:
		_lab_tick(dt)   # before the round tick: it sets inputs for this tick
	if Net.lab == "mow_spawn":
		_lab_spawn(dt)
	super.server_tick(dt)
	_mowers_tick(dt)
	if _log_on and fmod(_bt, 3.0) < dt and phase == "play":
		var parts: Array = []
		for pid in mowers:
			var v = mowers[pid]
			if is_instance_valid(v):
				var br: Dictionary = _bot.get(pid, {})
				parts.append("%d@(%.0f,%.0f) v%.1f c%d r%d%s" % [pid, v.global_position.x, v.global_position.z, v.linear_velocity.length(), int(br.get("cell", -2)), int(br.get("ram", 0)), " S" if stall.has(pid) else ""])
		_log("  ".join(PackedStringArray(parts)))
	_sync_t += dt
	_full_t += dt
	if (_dirty and _sync_t >= SYNC_DT) or _full_t >= 1.0:
		_sync_t = 0.0
		_full_t = 0.0
		_dirty = false
		_send_lawn()
	if phase == "done" and Net.lab == "mow_bots" and not _lab_done:
		_lab_done = true
		var w := match_winners()
		lab_m = {"rounds": round_n, "team_wins": team_wins, "round_share": round_share, "rams": _sum(rams),
			"gnome_hits": _sum(gnome_hits), "dog_hits": _sum(dog_hits), "sprinklers": sprinkles, "regrown": regrown,
			"dog_runs": dog_runs, "players": players().size(), "winner": TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "none"}
		if w.is_empty():
			lab_m["result"] = "FAIL: no winner"
		elif _sum(rams) < 1:
			lab_m["result"] = "FAIL: the bots never rammed anyone"
		elif _lab.get("bad_count", "") != "":
			lab_m["result"] = "FAIL: " + str(_lab.bad_count)
		elif float(round_share[0][0]) + float(round_share[0][1]) < 0.5:
			lab_m["result"] = "FAIL: the bots mowed less than half the lawn in round 1"
		lab_report()


## Mowers forgotten by players who left, players who lost their mower, mowers that left the lawn.
func _cleanup() -> void:
	for pid in mowers.keys():
		if not game.players_by_peer.has(pid):
			_drop_mower(pid)
	if round_n == 0:
		return
	for p in players():
		if p.benched:
			continue   # sitting this round out: no mower (bench_spot)
		var v = mowers.get(p.peer_id)
		if p.vehicle == null or v == null or not is_instance_valid(v) or p.vehicle != v:
			_seat(p)
			continue
		var pos: Vector3 = v.global_position
		if absf(pos.x) > HX + 3.0 or absf(pos.z) > HZ + 3.0 or pos.y < -2.0 or v.global_basis.y.y < 0.3:
			reset_prop(v, _free_spot(p.peer_id))
			v.global_basis = Basis(Vector3.UP, _spawn_yaw(team_of(p.peer_id)))


## Every tick: stall timers, who may drive, and (in play) mowing, rams, gnomes.
func _mowers_tick(dt: float) -> void:
	for pid in mowers:
		var v = mowers[pid]
		if not is_instance_valid(v):
			continue
		var st: float = stall.get(pid, 0.0)
		if st > 0.0:
			st -= dt
			stall[pid] = st
			if st <= 0.0:
				stall.erase(pid)
				immune[pid] = STALL_IMMUNE
			elif fmod(st, 0.45) < dt:
				game.fx("steam", v.global_position + Vector3.UP * 0.8, 0.5)
			v.action_cd = maxf(v.action_cd, 0.2)   # no lunging out of a stall
		if immune.has(pid):
			immune[pid] -= dt
			if immune[pid] <= 0.0:
				immune.erase(pid)
		v.locked = phase != "play" or stall.has(pid)
		_gnome_cd[pid] = maxf(float(_gnome_cd.get(pid, 0.0)) - dt, 0.0)


func round_tick(dt: float) -> void:
	_clock += dt
	for pid in mowers:
		var v = mowers[pid]
		if is_instance_valid(v) and not stall.has(pid) and v.driver != null and not _lab.get("park", []).has(pid):
			_mow(pid, v)
	_rams()
	_gnomes_tick()
	_sprink_tick(dt)
	_dog_tick(dt)


## Paint the cells under the deck.
func _mow(pid: int, v) -> void:
	var t := team_of(pid)
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	if fwd.length() < 0.1:
		return
	fwd = fwd.normalized()
	var deck: Vector3 = v.global_position + fwd * DECK_FWD
	var shade := 4 if absf(fwd.x) > absf(fwd.z) else 0
	var val := (t + 1) | shade
	var ix0 := int(floor((deck.x - CUT_R + HX) / CELL))
	var ix1 := int(floor((deck.x + CUT_R + HX) / CELL))
	var iz0 := int(floor((deck.z - CUT_R + HZ) / CELL))
	var iz1 := int(floor((deck.z + CUT_R + HZ) / CELL))
	for iz in range(maxi(iz0, 0), mini(iz1, NZ - 1) + 1):
		for ix in range(maxi(ix0, 0), mini(ix1, NX - 1) + 1):
			var i := iz * NX + ix
			var c := cell_center(i)
			if Vector2(c.x - deck.x, c.z - deck.z).length() > CUT_R:
				continue
			paint_cell(i, val, pid)


## Set a cell (0 = grass), keeping the team counts right. pid gets credit for cells it takes.
func paint_cell(i: int, val: int, pid := 0) -> void:
	var old := grid[i]
	if old == val:
		return
	var o := old & 3
	var nw := val & 3
	if o != nw:
		if o > 0:
			counts[o - 1] -= 1
		if nw > 0:
			counts[nw - 1] += 1
			if pid != 0:
				# Credit (the Lawn Pro award): taking a cell from the other team always counts; cutting grass
				# counts once per cell per CREDIT_CD, so re-mowing the patch the sprinkler keeps regrowing
				# doesn't farm it.
				if _credit_t.size() != N:
					_credit_t.resize(N)
					_credit_t.fill(-99.0)
				if o > 0 or _clock - _credit_t[i] >= CREDIT_CD:
					_credit_t[i] = _clock
					cells_by[pid] = cells_by.get(pid, 0) + 1
	grid[i] = val
	_dirty = true


func recount() -> Array:
	var c := [0, 0]
	for i in N:
		var o := grid[i] & 3
		if o > 0:
			c[o - 1] += 1
	return c


func share(t: int) -> float:
	return float(counts[t]) / float(N)


func timeout_winners() -> Array:
	if counts[0] == counts[1]:
		return []
	return team_ids(0 if counts[0] > counts[1] else 1)


func end_round(winners: Array) -> void:
	if phase != "play":
		return
	var rc := recount()
	if rc[0] != counts[0] or rc[1] != counts[1]:
		_lab["bad_count"] = "round %d counts %s but a recount says %s" % [round_n, counts, rc]
	round_share.append([snappedf(share(0), 0.01), snappedf(share(1), 0.01)])
	_log("round %d ends: RED %d BLUE %d cells; mowed by: %s; stalls: %s; teams %s; mowers %s" % [round_n, counts[0], counts[1], cells_by, stalled_n, teams, mowers.keys()])
	super.end_round(winners)


# ------------------------------------------------------------------ rams

func _rams() -> void:
	var ids := mowers.keys()
	for a in ids.size():
		for b in range(a + 1, ids.size()):
			var pa: int = ids[a]
			var pb: int = ids[b]
			if team_of(pa) == team_of(pb):
				continue
			var va = mowers[pa]
			var vb = mowers[pb]
			if not is_instance_valid(va) or not is_instance_valid(vb):
				continue
			var d: Vector3 = vb.global_position - va.global_position
			d.y = 0.0
			if d.length() > RAM_R or d.length() < 0.01:
				continue
			var n := d.normalized()
			var sa: float = va.linear_velocity.dot(n)      # a toward b
			var sb: float = -vb.linear_velocity.dot(n)     # b toward a
			# A ram needs a real impact: the two closing on each other at RAM_V (review 3.28 S2: a tailgater at
			# the same speed as the mower ahead used to stall it without touching it). The one coming in
			# faster did the ramming; both fast = head-on, both stall.
			var closing := sa + sb
			var a_hits := closing > RAM_V and sa > sb + HEADON_DV and sa > 0.5
			var b_hits := closing > RAM_V and sb > sa + HEADON_DV and sb > 0.5
			if a_hits:
				_stall_by(pb, pa, n)
			elif b_hits:
				_stall_by(pa, pb, -n)
			elif sa > RAM_V and sb > RAM_V:
				_stall_by(pb, pa, n)
				_stall_by(pa, pb, -n)


## victim's mower stalls (rammed by `by`, pushed along dir). Returns false if it couldn't be stalled.
func _stall_by(victim: int, by: int, dir: Vector3) -> bool:
	if not stall_mower(victim, STALL_T):
		return false
	var v = mowers[victim]
	v.linear_velocity = Vector3(dir.x, 0, dir.z) * RAM_KNOCK + Vector3.UP * 1.5
	v.angular_velocity = Vector3(0, 6.0 if victim % 2 == 0 else -6.0, 0)
	if by != 0:
		rams[by] = rams.get(by, 0) + 1
		game.announce("%s RAMMED %s!" % [pname_of(by), pname_of(victim)])
	game.fx("kart_hit", v.global_position, 1.0)
	game.fx("poof", v.global_position + Vector3.UP * 0.5, 0.9)
	_log("%s rams %s" % [pname_of(by), pname_of(victim)])
	return true


func stall_mower(pid: int, secs: float) -> bool:
	var v = mowers.get(pid)
	if v == null or not is_instance_valid(v) or stall.has(pid) or immune.has(pid):
		return false
	stall[pid] = secs
	stalled_n[pid] = stalled_n.get(pid, 0) + 1
	v.locked = true
	return true


func is_stalled(pid: int) -> bool:
	return stall.has(pid)


func _gnomes_tick() -> void:
	for pid in mowers:
		var v = mowers[pid]
		if not is_instance_valid(v) or _gnome_cd.get(pid, 0.0) > 0.0:
			continue
		for g in gnomes:
			if not is_instance_valid(g):
				continue
			var d: Vector3 = g.global_position - v.global_position
			d.y = 0.0
			if d.length() > GNOME_HIT_R:
				continue
			if v.linear_velocity.dot(d.normalized()) < GNOME_V:
				continue
			_gnome_cd[pid] = 3.0
			if stall_mower(pid, GNOME_STALL):
				gnome_hits[pid] = gnome_hits.get(pid, 0) + 1
				v.linear_velocity = -d.normalized() * 2.5 + Vector3.UP * 1.0
				game.announce("%s hit a garden gnome!" % pname_of(pid))
				game.fx("impact", g.global_position, 1.0)
				game.fx("oof", g.global_position, 0.6)
			break


# ------------------------------------------------------------------ the sprinkler

func _sprink_tick(dt: float) -> void:
	_sprink_t -= dt
	match _sprink_state:
		"off":
			if _sprink_t <= 0.0:
				start_sprinkler(_sprink_spot(), false)
		"warn":
			if _sprink_t <= 0.0:
				_sprink_state = "on"
				_sprink_on_t = 0.0
				_sprink_t = SPRINK_T
				if sprinkler != null and is_instance_valid(sprinkler):
					sprinkler.state = 1
				game.fx("splash", _sprink_pos + Vector3.UP * 0.5, 1.5)
		"on":
			_sprink_on_t += dt
			var r := SPRINK_R * clampf(_sprink_on_t / 1.0, 0.25, 1.0)
			for i in N:
				if grid[i] == 0:
					continue
				var c := cell_center(i)
				if Vector2(c.x - _sprink_pos.x, c.z - _sprink_pos.z).length() <= r:
					paint_cell(i, 0)
					regrown += 1
			if fmod(_sprink_on_t, 0.3) < dt:
				var a := _sprink_on_t * 4.0
				game.fx("splash", _sprink_pos + Vector3(cos(a), 0, sin(a)) * r * 0.7 + Vector3.UP * 0.3, 0.8)
			if _sprink_t <= 0.0:
				_sprink_stop()
				_sprink_t = randf_range(SPRINK_EVERY.x, SPRINK_EVERY.y)


## The sprinkler likes the leading team's stripes (a random cell of theirs), else anywhere.
func _sprink_spot() -> Vector3:
	var lead := 0 if counts[0] > counts[1] else 1
	var pick: Array = []
	if absi(counts[0] - counts[1]) > N / 40:
		for i in N:
			if (grid[i] & 3) == lead + 1:
				pick.append(i)
	var c: Vector3
	if pick.is_empty():
		c = Vector3(randf_range(-HX, HX), 0, randf_range(-HZ, HZ))
	else:
		c = cell_center(pick[randi() % pick.size()])
	return Vector3(clampf(c.x, -HX + 3.0, HX - 3.0), 0, clampf(c.z, -HZ + 2.5, HZ - 2.5))


func start_sprinkler(at: Vector3, now: bool) -> void:
	_sprink_stop()
	_sprink_pos = at
	sprinkles += 1
	sprinkler = game.spawn("prop", at + Vector3(0, 0.15, 0), {"name": "", "parts": [
		{"shape": "cyl", "radius": 0.14, "height": 0.3, "color": Color(0.25, 0.6, 0.3)},
		{"shape": "cyl", "radius": 0.06, "height": 0.2, "offset": Vector3(0, 0.22, 0), "color": Color(0.75, 0.75, 0.78), "nocol": true},
		{"size": Vector3(0.5, 0.05, 0.06), "offset": Vector3(0, 0.33, 0), "color": Color(0.75, 0.75, 0.78), "nocol": true},
		{"shape": "cyl", "radius": SPRINK_R, "height": 0.02, "offset": Vector3(0, 0.08, 0), "color": Color(0.35, 0.65, 1.0, 0.35), "nocol": true},
	], "frozen": true, "nograb": true, "fragility": 0.0, "status": ["sprinkler", "!! SPRINKLER: the grass grows back !!"],
		"status_near": 40.0})
	if now:
		_sprink_state = "on"
		_sprink_on_t = 0.0
		_sprink_t = SPRINK_T
		sprinkler.state = 1
	else:
		_sprink_state = "warn"
		_sprink_t = SPRINK_WARN
		game.announce("SPRINKLER! The grass is growing back!", true)
	_log("sprinkler at %s" % at)


func _sprink_stop() -> void:
	_sprink_state = "off"
	if sprinkler != null and is_instance_valid(sprinkler):
		game.despawn(sprinkler.eid)
	sprinkler = null


# ------------------------------------------------------------------ the dog

func _dog_tick(dt: float) -> void:
	if dog == null or not is_instance_valid(dog):
		return
	_dog_t -= dt
	match _dog_state:
		"off":
			if _dog_t <= DOG_WARN:
				_dog_state = "warn"
				var x0 := randf_range(-HX + 3.0, HX - 3.0)
				var x1 := clampf(x0 + randf_range(-8.0, 8.0), -HX + 2.0, HX - 2.0)
				var s := 1.0 if randf() < 0.5 else -1.0
				_dog_from = Vector3(x0, 0.45, -s * (HZ + 3.0))
				_dog_to = Vector3(x1, 0.45, s * (HZ + 3.0))
				dog.global_transform = Transform3D(Basis.looking_at(_dog_to - _dog_from), _dog_from)
				game.announce("WOOF! The dog got out!", true)
				game.fx("kart_horn", _dog_from, 0.6)
		"warn":
			if _dog_t <= 0.0:
				_dog_state = "run"
				_dog_s = 0.0
				_dog_hit.clear()
				dog_runs += 1
		"run":
			var len := _dog_from.distance_to(_dog_to)
			_dog_s += DOG_V * dt
			var k := clampf(_dog_s / len, 0.0, 1.0)
			var dir := (_dog_to - _dog_from).normalized()
			var side_v := Vector3(-dir.z, 0, dir.x)
			var p := _dog_from.lerp(_dog_to, k) + side_v * sin(_dog_s * 0.9) * 1.6 + Vector3.UP * absf(sin(_dog_s * 3.0)) * 0.15
			var look := dir + side_v * cos(_dog_s * 0.9) * 1.4
			dog.global_transform = Transform3D(Basis.looking_at(look.normalized()), p)
			for pid in mowers:
				var v = mowers[pid]
				if not is_instance_valid(v) or _dog_hit.has(pid):
					continue
				var d: Vector3 = v.global_position - p
				d.y = 0.0
				if d.length() < DOG_HIT_R:
					_dog_hit.append(pid)
					if stall_mower(pid, DOG_STALL):
						dog_hits[pid] = dog_hits.get(pid, 0) + 1
						v.linear_velocity = d.normalized() * 3.0 + Vector3.UP * 1.0
						game.announce("%s swerved for the dog!" % pname_of(pid))
						game.fx("poof", v.global_position, 0.8)
			if k >= 1.0:
				_dog_state = "off"
				_dog_t = randf_range(DOG_EVERY.x, DOG_EVERY.y)
				dog.global_position = _dog_park()


# ------------------------------------------------------------------ lawn sync + client drawing

func _send_lawn() -> void:
	var data := grid.compress(FileAccess.COMPRESSION_DEFLATE)
	var st: Array = stall.keys()
	var peers := multiplayer.get_peers()
	for pid in Net.audience():   # (spectators too)
		if pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_lawn", data, st)
	if not Net.dedicated:
		_apply_lawn(grid, st)


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_lawn(data: PackedByteArray, st: Array) -> void:
	var g := data.decompress(N, FileAccess.COMPRESSION_DEFLATE)
	if g.size() == N:
		_apply_lawn(g, st)


func _apply_lawn(g: PackedByteArray, st: Array) -> void:
	_cl_stalled = st
	if _mm == null:
		return
	var puffs := 0
	for i in N:
		if g[i] != _vis[i]:
			if _vis[i] == 0 and puffs < 4 and game != null and game.mode == self:
				puffs += 1
				Fx.spawn(self, "poof", cell_center(i) + Vector3.UP * 0.2, 0.25)
			_vis[i] = g[i]
			_set_cell(i, g[i])


## Screenshot runs (the vote picture): paint some stripes so the picture shows the idea.
func _shot_run() -> bool:
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--screenshot"):
			return true
	return false


func _demo_paint() -> void:
	for i in N:
		var ix := i % NX
		var iz := i / NX
		var w := sin(iz * 0.5) * 3.0
		if ix < NX * 0.42 + w:
			paint_cell(i, 1 | (4 if (ix / 2) % 2 == 0 else 0))
		elif ix > NX * 0.62 + w:
			paint_cell(i, 2 | (4 if (iz / 2) % 2 == 0 else 0))


# ------------------------------------------------------------------ HUD, prompts, results

func hud() -> Dictionary:
	var h := super.hud()
	h["bars"] = [
		{"text": "RED %d%%" % roundi(share(0) * 100.0), "v": share(0), "c": TEAM_COLORS[0]},
		{"text": "BLUE %d%%" % roundi(share(1) * 100.0), "v": share(1), "c": TEAM_COLORS[1]},
	]
	return h


func round_lines() -> Array:
	return []   # the two lawn bars say it; the sprinkler and the dog show themselves (owner: no text lines)


## The driving line while you're on your mower (player.gd asks the mode for it).
func drive_prompt_for(p) -> String:
	if int(p.team) < 0 or int(p.team) > 1:
		return ""
	if _cl_stalled.has(p.peer_id):
		return "STALLED!"
	return "{drive}    {jump} boost    {slap} ram"


func extra_results() -> Array:
	var lines: Array = []
	for k in round_share.size():
		lines.append("Round %d lawn: RED %d%%, BLUE %d%%" % [k + 1, roundi(round_share[k][0] * 100.0), roundi(round_share[k][1] * 100.0)])
	award(lines, cells_by, "Lawn Pro: %s (%d cells mowed)")
	award(lines, rams, "Road Rage: %s (%d rams)")
	award(lines, gnome_hits, "Gnome Crusher: %s (hit %d gnomes)", "shame")
	award(lines, stalled_n, "Speed Bump: %s (stalled %d times)", "shame")
	return lines


static var _log_on := OS.has_environment("MOW_LOG")


func _log(msg: String) -> void:
	if _log_on:
		print("[mow %.1f] %s" % [_bt, msg])


func _sum(d: Dictionary) -> int:
	var n := 0
	for k in d:
		n += int(d[k])
	return n


# ------------------------------------------------------------------ bots

## Bots mow the nearest cell that isn't theirs (enemy stripes a bit preferred, cells ahead much preferred),
## spread out from teammates, steer round gnomes and the dog, and now and then go and ram an enemy mower.
func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	var v = mowers.get(pid)
	if p == null or not is_instance_valid(p) or v == null or not is_instance_valid(v) or phase != "play":
		return {"b": 1}
	var br: Dictionary = _bot.get(pid, {})
	if br.is_empty():
		br = {"cell": -1, "re": 0.0, "ram": 0, "ram_until": 0.0, "ram_check": t + randf_range(1.0, 3.0), "stuck": 0.0,
			"rev_until": 0.0, "last_t": t, "aggr": randf_range(0.15, 0.35), "chk_t": t, "chk_p": v.global_position}
		_bot[pid] = br
	var dt := clampf(t - float(br.last_t), 0.0, 0.2)
	br.last_t = t
	if stall.has(pid):
		return {"m": Vector2.ZERO, "b": 0}
	var tm := team_of(pid)
	var pos: Vector3 = v.global_position
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	# Stuck on a fence, a gnome or a teammate (moved under 1 m in 1.3 s): back up for a moment.
	if t - float(br.chk_t) > 1.3:
		if pos.distance_to(br.chk_p) < 1.0 and t > br.rev_until + 0.5:
			br.rev_until = t + 0.9
			br.cell = -1
			br.ram = 0
		br.chk_t = t
		br.chk_p = pos
	if t < br.rev_until:
		return {"m": -Vector2(fwd.x, fwd.z), "r": Vector2(0.6, 1.0), "b": 0}
	var b := 0
	var tgt := Vector3.ZERO
	# Ramming: sometimes pick an enemy mower that's ahead and close.
	if t >= br.ram_check:
		br.ram_check = t + randf_range(1.2, 2.2)
		if br.ram == 0 and randf() < br.aggr:
			var best := 0
			var bd := 8.0
			for q in mowers:
				if team_of(q) == tm or stall.has(q) or immune.has(q) or not is_instance_valid(mowers[q]):
					continue
				var d: Vector3 = mowers[q].global_position - pos
				d.y = 0.0
				if d.length() < bd and fwd.dot(d.normalized()) > 0.2:
					bd = d.length()
					best = q
			if best != 0:
				br.ram = best
				br.ram_until = t + 2.6
	if br.ram != 0 and (t > br.ram_until or not mowers.has(br.ram) or stall.has(br.ram) or not is_instance_valid(mowers.get(br.ram))):
		br.ram = 0
	if br.ram != 0:
		var e = mowers[br.ram]
		tgt = e.global_position + e.linear_velocity * 0.35
		var d: Vector3 = tgt - pos
		d.y = 0.0
		if d.length() < 3.2 and fwd.dot(d.normalized()) > 0.8 and int(t * 8.0) % 2 == 0:
			b |= 4
		elif d.length() > 4.0 and int(t * 4.0) % 6 == 0:
			b |= 1
	else:
		if br.cell < 0 or (grid[br.cell] & 3) == tm + 1 or t > br.re:
			br.cell = _bot_pick(pid, pos, fwd, tm)
			br.re = t + randf_range(1.6, 2.6)
		tgt = cell_center(br.cell) if br.cell >= 0 else Vector3.ZERO
	var to := tgt - pos
	to.y = 0.0
	var dir := to.normalized() if to.length() > 0.05 else fwd
	# Steer round gnomes (and away from the dog).
	for g in gnomes:
		if not is_instance_valid(g):
			continue
		var gd: Vector3 = g.global_position - pos
		gd.y = 0.0
		if gd.length() < 3.4 and dir.dot(gd.normalized()) > 0.35:
			var side_v := Vector3(-gd.z, 0, gd.x).normalized()
			if side_v.dot(dir) < 0.0:
				side_v = -side_v
			dir = (dir + side_v * 1.6).normalized()
	if _dog_state != "off" and dog != null and is_instance_valid(dog):
		var dd: Vector3 = pos - dog.global_position
		dd.y = 0.0
		if dd.length() < 4.0:
			dir = (dir + dd.normalized() * 1.5).normalized()
	if br.ram == 0 and to.length() > 7.0 and fwd.dot(dir) > 0.95 and int(t * 3.0 + pid) % 5 == 0:
		b |= 1
	return {"m": Vector2(dir.x, dir.z), "b": b}


func _bot_pick(pid: int, pos: Vector3, fwd: Vector3, tm: int) -> int:
	var mates: Array = []
	for q in _bot:
		if q != pid and team_of(q) == tm and int(_bot[q].get("cell", -1)) >= 0:
			mates.append(cell_center(_bot[q].cell))
	for q in mowers:
		if q != pid and team_of(q) == tm and is_instance_valid(mowers[q]):
			mates.append(mowers[q].global_position)
	# Each bot has a home lane (a band of z) so a team spreads over the lawn instead of driving in a convoy.
	var ids := team_ids(tm)
	ids.sort()
	var lane_z := ((maxi(ids.find(pid), 0) + 0.5) / maxf(ids.size(), 1.0)) * HZ * 2.0 - HZ
	var best := -1
	var bs := 1e9
	for i in N:
		var o := grid[i] & 3
		if o == tm + 1:
			continue
		var c := cell_center(i)
		var d := Vector2(c.x - pos.x, c.z - pos.z)
		var dl := d.length()
		if dl < 1.0:
			continue
		var ang := Vector2(fwd.x, fwd.z).angle_to(d)
		var s := dl + absf(ang) * 3.0 + _hash(i * 7 + pid) * 1.5 + absf(c.z - lane_z) * 0.5
		if o != 0:
			s -= 1.5
		for m in mates:
			if Vector2(c.x - m.x, c.z - m.z).length() < 3.5:
				s += 5.0
		for g in gnomes:
			if is_instance_valid(g) and Vector2(c.x - g.global_position.x, c.z - g.global_position.z).length() < 1.4:
				s += 8.0
		if _sprink_state != "off" and Vector2(c.x - _sprink_pos.x, c.z - _sprink_pos.z).length() < SPRINK_R + 0.5:
			s += 10.0
		if s < bs:
			bs = s
			best = i
	return best


# ------------------------------------------------------------------ labs (mow_paint, mow_ram)

func _lab_tick(dt: float) -> void:
	if _lab_done:
		return
	var host = game.players_by_peer.get(1)
	if host == null or not mowers.has(1):
		return
	if not _lab.has("step"):
		_lab = {"step": 0, "t": 0.0}
		lab_m = {}
		_lab["blue"] = _add_bot(1)
		if Net.lab == "mow_ram":
			_lab["mate"] = _add_bot(0)
	_lab.t += dt
	for pid in my_bots:
		game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	if not mowers.has(_lab.blue):
		return
	if Net.lab == "mow_paint":
		_lab_paint()
	elif Net.lab == "mow_rules":
		_lab_rules()
	else:
		_lab_ram()


func _place(pid: int, pos: Vector3, yaw: float) -> void:
	var v = mowers[pid]
	reset_prop(v, pos)
	v.global_basis = Basis(Vector3.UP, yaw)
	stall.erase(pid)
	immune.erase(pid)


func _row_owner(iz: int, x0: float, x1: float, want: int) -> float:
	var n := 0
	var ok := 0
	for ix in NX:
		var cx := -HX + (ix + 0.5) * CELL
		if cx < minf(x0, x1) or cx > maxf(x0, x1):
			continue
		n += 1
		if (grid[iz * NX + ix] & 3) == want:
			ok += 1
	return float(ok) / maxf(n, 1.0)


func _check_counts(tag: String) -> void:
	var rc := recount()
	if rc[0] != counts[0] or rc[1] != counts[1]:
		lab_m["result"] = "FAIL: %s counts %s, recount %s" % [tag, counts, rc]


## mow_paint: (0) the RED host drives east along z=0: the two rows it drove over turn RED; (1) a BLUE mower
## drives back west over them: they turn BLUE and RED loses exactly those cells; (2) the team with more lawn
## is the timeout winner; (3) with the whole lawn RED, the sprinkler regrows grass inside its circle only.
## The counts must match a recount after every step.
func _lab_paint() -> void:
	var blue: int = _lab.blue
	match int(_lab.step):
		0:
			if _lab.t < 0.05:
				_place(1, Vector3(-12.0, 0.7, 0.0), -PI * 0.5)
				_place(blue, Vector3(12.0, 0.7, 7.0), PI * 0.5)
				grid.fill(0)
				counts = [0, 0]
				_lab["park"] = [blue]
			game.inputs[1] = {"m": Vector2(1, 0), "b": 0}
			if _lab.t > 2.2:
				var x1: float = mowers[1].global_position.x
				var red_rows := minf(_row_owner(9, -11.0, x1 - 1.0, 1), _row_owner(10, -11.0, x1 - 1.0, 1))
				lab_m["red_drove_m"] = snappedf(x1 + 12.0, 0.1)
				lab_m["red_rows_painted"] = snappedf(red_rows, 0.01)
				lab_m["red_cells"] = counts[0]
				lab_m["red_far_rows_clean"] = _row_owner(5, -12.0, 12.0, 0) == 1.0 and _row_owner(14, -12.0, 12.0, 0) == 1.0
				if red_rows < 0.99 or counts[0] < 10 or counts[1] != 0 or not lab_m.red_far_rows_clean:
					lab_m["result"] = "FAIL: the red mower's path isn't all RED (or paint leaked)"
				_lab["x1"] = x1
				_lab["red0"] = counts[0]
				_check_counts("step 0")
				_lab.step = 1
				_lab.t = 0.0
		1:
			if _lab.t < 0.05:
				_place(1, Vector3(-12.0, 0.7, -8.0), -PI * 0.5)
				_place(blue, Vector3(float(_lab.x1) + 1.0, 0.7, 0.0), PI * 0.5)
				_lab["park"] = [1]
			game.inputs[blue] = {"m": Vector2(-1, 0), "b": 0}
			if _lab.t > 2.2:
				var bx: float = mowers[blue].global_position.x
				var blue_rows := minf(_row_owner(9, bx + 1.0, float(_lab.x1) - 0.5, 2), _row_owner(10, bx + 1.0, float(_lab.x1) - 0.5, 2))
				lab_m["blue_rows_repainted"] = snappedf(blue_rows, 0.01)
				lab_m["blue_cells"] = counts[1]
				lab_m["red_left"] = counts[0]
				var red_lost: int = int(_lab.red0) - counts[0]
				lab_m["red_lost"] = red_lost
				if blue_rows < 0.99 or counts[1] < 8 or red_lost < counts[1] - 4:
					lab_m["result"] = "FAIL: the blue mower didn't take the red stripes"
				_check_counts("step 1")
				_lab.step = 2
				_lab.t = 0.0
		2:
			var w := timeout_winners()
			var want := 0 if counts[0] > counts[1] else 1
			lab_m["timeout_winner"] = TEAM_NAMES[team_of(w[0])] if not w.is_empty() else "none"
			if w.is_empty() or team_of(w[0]) != want:
				lab_m["result"] = "FAIL: timeout winner isn't the team with more lawn"
			_lab.step = 3
			_lab.t = 0.0
		3:
			if _lab.t < 0.05:
				_place(1, Vector3(-14.0, 0.7, -9.0), -PI * 0.5)
				_place(blue, Vector3(14.0, 0.7, 9.0), PI * 0.5)
				_lab["park"] = [1, blue]
				for i in N:
					paint_cell(i, 1)
				start_sprinkler(Vector3(0, 0, 0), true)
			if _sprink_state == "off" and _lab.t > 0.5:
				var inside := 0
				var inside_grass := 0
				var outside_red := 0
				var outside := 0
				for i in N:
					var c := cell_center(i)
					var d := Vector2(c.x, c.z).length()
					if d < SPRINK_R - 0.3:
						inside += 1
						inside_grass += 1 if grid[i] == 0 else 0
					elif d > SPRINK_R + 0.3 and Vector2(c.x + 14.0, c.z + 9.0).length() > 2.0 and Vector2(c.x - 14.0, c.z - 9.0).length() > 2.0:
						outside += 1
						outside_red += 1 if (grid[i] & 3) == 1 else 0
				lab_m["sprinkler_regrown"] = "%d/%d" % [inside_grass, inside]
				lab_m["outside_kept"] = "%d/%d" % [outside_red, outside]
				if inside_grass != inside or outside_red != outside or inside < 20:
					lab_m["result"] = "FAIL: the sprinkler didn't regrow exactly its patch"
				_check_counts("sprinkler")
				_finish()
			elif _lab.t > 8.0:
				lab_m["result"] = "FAIL: the sprinkler never finished"
				_finish()


## mow_ram: (0) the RED host drives into a parked BLUE mower and lunges: BLUE stalls, the host doesn't, and the
## stalled BLUE mower can't mow even with the gas down; (1) driving into a RED teammate stalls nobody;
## (2) creeping slowly into BLUE stalls nobody; (3) driving into a garden gnome stalls the host.
func _lab_ram() -> void:
	var blue: int = _lab.blue
	var mate: int = _lab.mate
	match int(_lab.step):
		0:
			if _lab.t < 0.05:
				_place(1, Vector3(-8.0, 0.7, 0.0), -PI * 0.5)
				_place(blue, Vector3(0.0, 0.7, 0.0), 0.0)
				_place(mate, Vector3(-8.0, 0.7, 8.0), -PI * 0.5)
			var d: float = mowers[blue].global_position.x - mowers[1].global_position.x
			game.inputs[1] = {"m": Vector2(1, 0), "b": 4 if d < 2.8 and not _lab.has("lunged") else 0}
			if d < 2.8:
				_lab["lunged"] = true
			if stall.has(blue):
				# Stalled: BLUE floors it, but mustn't mow a single new cell.
				game.inputs[blue] = {"m": Vector2(0, 1), "b": 2}
				if not _lab.has("b0"):
					_lab["b0"] = cells_by.get(blue, 0)
					_lab["bt"] = _lab.t
				elif _lab.t - float(_lab.bt) > STALL_T - 0.3 and not _lab.has("b1"):
					_lab["b1"] = cells_by.get(blue, 0)
			if _lab.has("b1") or _lab.t > 6.0:
				lab_m["ram_stalled_blue"] = _lab.has("b0")
				lab_m["host_stalled"] = stalled_n.get(1, 0)
				lab_m["rams_by_host"] = rams.get(1, 0)
				lab_m["stalled_mowed"] = int(_lab.get("b1", 0)) - int(_lab.get("b0", 0))
				if not _lab.has("b1") or rams.get(1, 0) != 1 or stalled_n.get(1, 0) != 0 or lab_m.stalled_mowed != 0:
					lab_m["result"] = "FAIL: the ram didn't stall BLUE (or the host stalled, or a stalled mower mowed)"
				_lab.step = 1
				_lab.t = 0.0
		1:
			if _lab.t < 0.05:
				_place(1, Vector3(-8.0, 0.7, 5.0), -PI * 0.5)
				_place(mate, Vector3(0.0, 0.7, 5.0), 0.0)
				_place(blue, Vector3(10.0, 0.7, -7.0), 0.0)
			var d: float = mowers[mate].global_position.x - mowers[1].global_position.x
			game.inputs[1] = {"m": Vector2(1, 0), "b": 4 if d < 2.8 and _lab.t < 3.0 and int(_lab.t * 10.0) % 4 == 0 else 0}
			if _lab.t > 3.0:
				lab_m["teammate_stalled"] = stalled_n.get(mate, 0)
				if stalled_n.get(mate, 0) != 0 or stalled_n.get(1, 0) != 0:
					lab_m["result"] = "FAIL: a teammate bump stalled someone"
				_lab.step = 2
				_lab.t = 0.0
		2:
			if _lab.t < 0.05:
				_place(1, Vector3(-6.0, 0.7, -4.0), -PI * 0.5)
				_place(blue, Vector3(-2.5, 0.7, -4.0), 0.0)
				_place(mate, Vector3(-8.0, 0.7, 8.0), 0.0)
			game.inputs[1] = {"m": Vector2(0.3, 0), "b": 0}
			if _lab.t > 3.0:
				var gap: float = mowers[blue].global_position.x - mowers[1].global_position.x
				lab_m["slow_bump_gap_m"] = snappedf(gap, 0.01)
				lab_m["slow_bump_stalls"] = stalled_n.get(blue, 0) - 1
				if stalled_n.get(blue, 0) != 1 or gap > 2.2:
					lab_m["result"] = "FAIL: a slow bump stalled BLUE (or never touched it)"
				_lab.step = 3
				_lab.t = 0.0
		3:
			if _lab.t < 0.05:
				gnomes.append(_spawn_gnome(Vector3(2.0, 0, -6.0)))
				_place(1, Vector3(-6.0, 0.7, -6.0), -PI * 0.5)
				_place(blue, Vector3(10.0, 0.7, 7.0), 0.0)
			game.inputs[1] = {"m": Vector2(1, 0), "b": 0}
			if stall.has(1) or _lab.t > 4.0:
				lab_m["gnome_stalled_host"] = stall.has(1)
				lab_m["gnome_hits"] = gnome_hits.get(1, 0)
				if not stall.has(1) or gnome_hits.get(1, 0) != 1:
					lab_m["result"] = "FAIL: hitting a gnome didn't stall the host"
				_finish()


func _finish() -> void:
	if not lab_m.has("result"):
		lab_m["result"] = "ok"
	_lab_done = true
	lab_report()


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## You and your mower, back at your team's edge (the same reset as a flipped mower).
func unstuck(p, at: Vector3) -> void:
	var v = mowers.get(p.peer_id)
	if v != null and is_instance_valid(v):
		reset_prop(v, round_spawn(p.peer_id, 0))
		v.global_basis = Basis(Vector3.UP, _spawn_yaw(team_of(p.peer_id)))
		if p.vehicle != v:
			respawn(p, at)
			_seat(p)
		return
	respawn(p, at)


## mow_rules (review 3.28): (0) re-cutting a cell the sprinkler regrew within CREDIT_CD credits nobody, taking
## it from the other team does; (1) a mower tailgating an enemy at the same speed doesn't stall it, a real
## hit (closing at more than RAM_V) does; (2) the card's round time is ROUND_T.
func _lab_rules() -> void:
	var blue: int = _lab.blue
	match int(_lab.step):
		0:
			var i := 5 * NX + 5
			paint_cell(i, 0)
			var c0: int = cells_by.get(1, 0)
			paint_cell(i, 1, 1)            # RED cuts it: credit
			paint_cell(i, 0)               # the sprinkler regrows it
			paint_cell(i, 1, 1)            # RED cuts it again at once: no credit
			var c1: int = cells_by.get(1, 0)
			paint_cell(i, 2, blue)         # BLUE takes it from RED: credit
			lab_m["recut_credit"] = c1 - c0
			lab_m["take_credit"] = int(cells_by.get(blue, 0))
			if c1 - c0 != 1 or int(cells_by.get(blue, 0)) != 1:
				lab_m["result"] = "FAIL: cell credit"
			_lab.step = 1
			_lab.t = 0.0
		1:
			_place(1, Vector3(-4.0, 0.7, 0.0), -PI * 0.5)
			_place(blue, Vector3(-2.5, 0.7, 0.0), -PI * 0.5)
			mowers[1].linear_velocity = Vector3(5.0, 0, 0)
			mowers[blue].linear_velocity = Vector3(5.0, 0, 0)
			_rams()
			lab_m["tailgate_stalls"] = stall.size()
			_place(1, Vector3(-4.0, 0.7, 0.0), -PI * 0.5)
			_place(blue, Vector3(-2.5, 0.7, 0.0), -PI * 0.5)
			mowers[1].linear_velocity = Vector3(5.0, 0, 0)
			mowers[blue].linear_velocity = Vector3.ZERO
			_rams()
			lab_m["hit_stalls_blue"] = stall.has(blue) and not stall.has(1)
			if int(lab_m.tailgate_stalls) != 0 or not lab_m.hit_stalls_blue:
				lab_m["result"] = "FAIL: ram rule"
			var how: Array = META.card.how
			lab_m["card_round_time"] = str(how[3]).contains("%d s" % int(ROUND_T))
			if not lab_m.card_round_time:
				lab_m["result"] = "FAIL: card round time"
			if not lab_m.has("result"):
				lab_m["result"] = "ok"
			_lab_done = true
			lab_report()


## mow_spawn (owner bug: two riders on one mower): the host plus filler bots, then people join one by one
## (in the countdown and in play), the filler bots come and go as the teams change (2 a side, then 3, then
## 1), one joiner leaves, a mower is flipped and put back, and round 2 starts. Every fresh mower must land
## SPOT_GAP clear of every other mower, no mower ever has two riders, nobody shares a mower, and every
## player in the round sits on their own mower.
func _lab_gap(pid: int, pos: Vector3) -> void:
	for q in mowers:
		var v = mowers[q]
		if q != pid and v != null and is_instance_valid(v):
			var g: float = Vector2(v.global_position.x - pos.x, v.global_position.z - pos.z).length()
			lab_m["min_seat_gap"] = snappedf(minf(float(lab_m.get("min_seat_gap", 99.0)), g), 0.01)
	lab_m["seats"] = int(lab_m.get("seats", 0)) + 1


func _lab_join(k: int) -> void:
	var pid := 2 + k
	var d := {"peer": pid, "name": "Late%d" % k, "color": Color.from_hsv(k * 0.21, 0.6, 0.9)}
	d.merge(spawn_data(pid), true)
	var p = game.spawn("player", spawn_point(pid, k), d)
	on_player_spawned(p)
	lab_m["joins"] = int(lab_m.get("joins", 0)) + 1


func _lab_spawn(dt: float) -> void:
	if _lab_done:
		return
	if not _lab.has("t"):
		_lab = {"t": 0.0, "step": 0, "per_team": 2}
		lab_m = {}
		round_time = 14.0
	_lab.t += dt
	var t: float = _lab.t
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	# The script: [time, action]
	var steps := [[0.5, "join"], [1.2, "join"], [2.0, "join"], [5.0, "join"], [6.0, "per3"], [8.0, "leave"],
		[9.0, "flip"], [10.0, "per1"], [11.0, "join"]]
	var i: int = _lab.step
	if i < steps.size() and t >= float(steps[i][0]):
		match str(steps[i][1]):
			"join":
				_lab_join(int(lab_m.get("joins", 0)))
			"per3":
				_lab.per_team = 3
				_balance()
			"per1":
				_lab.per_team = 1
				_balance()
			"leave":
				var q = game.players_by_peer.get(3)
				if q != null:
					_drop_mower(3)
					game.despawn(q.eid)
					on_player_left(3)
			"flip":
				var v = mowers.get(1)
				if v != null and is_instance_valid(v):
					v.global_basis = Basis(Vector3.RIGHT, PI)
		_lab.step = i + 1
	# Checks: never two riders on one mower, never one mower for two players; parked mowers apart.
	var by_v := {}
	for p in players():
		if p.vehicle != null and is_instance_valid(p.vehicle):
			var id: int = p.vehicle.eid
			by_v[id] = int(by_v.get(id, 0)) + 1
			if by_v[id] > 1:
				lab_m["shared_mower"] = "%d at %.1f s" % [p.peer_id, t]
	for p in players():
		var v = mowers.get(p.peer_id)
		if v != null and is_instance_valid(v) and v.driver != null and v.driver != p:
			lab_m["wrong_driver"] = "%d at %.1f s" % [p.peer_id, t]
	if phase == "countdown" and _phase_t < 0.3:
		var ids := mowers.keys()
		for a in ids.size():
			for b in range(a + 1, ids.size()):
				var va = mowers[ids[a]]
				var vb = mowers[ids[b]]
				if is_instance_valid(va) and is_instance_valid(vb):
					var g: float = Vector2(va.global_position.x - vb.global_position.x, va.global_position.z - vb.global_position.z).length()
					lab_m["min_parked_gap"] = snappedf(minf(float(lab_m.get("min_parked_gap", 99.0)), g), 0.01)
	if round_n >= 2 and phase == "play" and not _lab.has("end"):
		_lab["end"] = t + 1.5
	if _lab.has("end") and t >= float(_lab.end):
		var unseated: Array = []
		for p in players():
			if not p.benched and (p.vehicle == null or p.vehicle != mowers.get(p.peer_id)):
				unseated.append(p.peer_id)
		lab_m["unseated"] = unseated
		lab_m["players"] = players().size()
		lab_m["teams"] = [team_ids(0).size(), team_ids(1).size()]
		var bad: Array = []
		if float(lab_m.get("min_seat_gap", 99.0)) < SPOT_GAP - 0.05:
			bad.append("a mower spawned on another")
		if float(lab_m.get("min_parked_gap", 99.0)) < SPOT_GAP - 0.3:
			bad.append("parked mowers overlap")
		if lab_m.has("shared_mower") or lab_m.has("wrong_driver"):
			bad.append("two riders on one mower")
		if not unseated.is_empty():
			bad.append("someone without their mower")
		if int(lab_m.get("joins", 0)) < 5:
			bad.append("joins didn't run")
		lab_m["result"] = "ok" if bad.is_empty() else "FAIL: " + ", ".join(PackedStringArray(bad))
		_lab_done = true
		lab_report()


## lab mow_procgen: 200 seeds x 3..6 gnomes x rounds 1..3 through _gnome_spots(), twice each (determinism), each
## layout checked for its mirror (every gnome's mirror_x is a gnome facing the mirrored way), spacing, the
## lawn bounds and the start lines. Fails on any of those or on a layout short of gnomes.
func _lab_procgen() -> void:
	var t0 := Time.get_ticks_usec()
	var runs := 0
	var nondet := 0
	var unmirrored := 0
	var close := 0
	var outside := 0
	var short := 0
	var seen := {}
	var min_gap := 99.0
	for s in range(1, 201):
		for want in range(3, 7):
			var rnd := 1 + (s + want) % 3
			var a := _gnome_spots(s, rnd, want)
			var b := _gnome_spots(s, rnd, want)
			runs += 1
			var h := Seeded.layout_hash(a)
			if h != Seeded.layout_hash(b):
				nondet += 1
			seen[h] = true
			if a.size() < want:
				short += 1
			for i in a.size():
				var p: Vector3 = a[i][0]
				var m: Vector3 = Seeded.mirror_x(p)
				var my := Seeded.yaw_mirror_x(float(a[i][1]))
				if not a.any(func(g): return (g[0] as Vector3).distance_to(m) < 0.001 and absf(angle_difference(float(g[1]), my)) < 0.001):
					unmirrored += 1
				if absf(p.x) > HX - 5.0 + 0.001 or absf(p.z) > HZ - 2.0 + 0.001:
					outside += 1
				for j in range(i + 1, a.size()):
					var d := p.distance_to(a[j][0])
					min_gap = minf(min_gap, d)
					if d < GNOME_GAP - 0.001:
						close += 1
	lab_m = {"layouts": runs, "distinct": seen.size(), "nondeterministic": nondet, "unmirrored": unmirrored, "too_close": close,
		"off_the_lawn": outside, "short_of_gnomes": short, "min_gap_m": min_gap, "ms": (Time.get_ticks_usec() - t0) / 1000.0}
	if nondet + unmirrored + close + outside + short > 0:
		lab_m["FAIL"] = "a gnome layout isn't deterministic, mirrored, spaced and on the lawn with every gnome"
	lab_report()
