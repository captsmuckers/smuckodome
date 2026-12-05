extends "res://scripts/modes/mode.gd"
## Shopping cart demolition derby on the roof of a parking garage.
## Car-style driving: RT / W gas, LT / S brake + reverse, stick / A-D steer, Space / A boost,
## RMB / RB ram, E / X get out (or hop into an empty cart).
## Hard crashes throw you out of your cart. One life: fall off the roof and you're out for the round
## (throw pies from the balcony). Last cart rolling wins the round; best of 3 rounds (first to 2).
##
## The roof: a lower deck with two raised MEZZANINES (ramps at both ends), a center LIFT that rises
## to mezzanine height and drops again, a SECURITY CAR patrolling the lane around the lift, and two
## rings of edge slabs that CRUMBLE away over the round so the arena keeps getting smaller.
## Parked cars on the edge are heavy and pushable (and fall with the slabs).
##
## POWER-UP crates: drive through one to hold one ability, fire it with Sprint (Shift / LB by default), which is
## free while driving: OIL SLICK (dropped behind), ROCKET (huge, heavy boost), SHOCKWAVE (blasts
## nearby carts away), PIE CANNON (three pies forward). What you hold floats over your head and shows
## in the HUD.
##
## Mowers are the heavy spares. Wrecked players heckle from the balcony with pies.
## Lab: --lab=derby (8 bots brawl a full round), derby_duel (2), derby_abilities, derby_crumble.
## Screenshot/demo runs: --derby-bots=N adds N AI drivers.

const Audio = preload("res://scripts/audio.gd")
const CAR_HULL := {"slice": 1.0, "band": 0.5, "floor": 0.35}   # prop "hull": parked cars / the cop have their own shape, flat-bottomed (2026-12-05)
const LIVES := 1             # playtest: no extra lives, pure last cart standing
const ROUND_TIME := 120.0    # if several carts are still rolling at the buzzer, most knock-offs wins it
const WINS_NEEDED := 2       # best of 3 (labs play one round)
const BETWEEN := 4.0
const BALCONY := Vector3(0, 3.0, -19.5)
const INNER := 9.0          # the inner deck never crumbles: |x|,|z| < INNER
const MEZZ_H := 1.6         # mezzanine and raised-lift height
const LIFT_HALF := 2.0
const CONCRETE := Color(0.56, 0.56, 0.58)
const PAINT := Color(0.95, 0.85, 0.2)

const ABILITIES := ["", "OIL SLICK", "ROCKET", "SHOCKWAVE", "PIE CANNON"]
const OIL := 1
const ROCKET := 2
const SHOCK := 3
const PIES := 4
const SPRINT := 16

## Security car patrol (a loop around the lift, between it and the mezzanines)
const PATROL := [Vector3(-7.4, 0, 3.7), Vector3(7.4, 0, 3.7), Vector3(7.4, 0, -3.7), Vector3(-7.4, 0, -3.7)]
## Ground-level safe spots (always on the inner deck) for respawns, spares and crates
const SAFE := [Vector3(-7.4, 0, 3.7), Vector3(7.4, 0, 3.7), Vector3(7.4, 0, -3.7), Vector3(-7.4, 0, -3.7),
	Vector3(-3.5, 0, 3.7), Vector3(3.5, 0, 3.7), Vector3(3.5, 0, -3.7), Vector3(-3.5, 0, -3.7),
	Vector3(-7.4, 0, 0), Vector3(7.4, 0, 0)]
const CRATE_SPOTS := [Vector3(0, 0, 3.7), Vector3(0, 0, -3.7), Vector3(-7.4, 0, 0), Vector3(7.4, 0, 0),
	Vector3(-2.5, MEZZ_H, 7.2), Vector3(2.5, MEZZ_H, -7.2), Vector3(-13.5, 0, 0), Vector3(13.5, 0, 0),
	Vector3(0, 0, 13.5), Vector3(-10.5, 0, -6.0), Vector3(10.5, 0, 6.0), Vector3(-6.0, 0, 10.5), Vector3(6.0, 0, -10.5)]

## Crumbling schedule (seconds of play): ring 1 = the outer edge, ring 2 = the next one in.
const RING1_AT := 22.0
const RING2_AT := 76.0
const CRUMBLE_EVERY := 2.6
const WARN_TIME := 2.4

var round_n := 1
var round_wins := {}        # peer -> rounds won
var _round_ko := {}         # peer -> knock-offs this round (buzzer tiebreak)
var _between := -1.0        # >0: pause before the next round
var _match_over := false
var _begun := false
var started_with := 0
var _spare_t := 0.0
var _spares := 0
var _pie_t := 0.0
var _clock := 0.0           # seconds of play

var tiles: Array = []       # {node, ring, state ("solid"/"warn"/"fall"/"gone"), t, base}
var _order: Array = [[], []]  # crumble order per ring (tile indexes)
var _next_crumble := RING1_AT
var _crumble_every := CRUMBLE_EVERY
var _ring_announced := [false, false]
var _ring2_at := RING2_AT

var lift = null
var lift_h := 0.0
var _lift_phase := "down"
var _lift_t := 6.0
var lift_cycles := 0

var cop = null
var _cop_wp := 1
var _cop_respawn := 0.0

var crates: Array = []      # crate props
var _crate_t := 1.0
var _frenzy := false
var held := {}              # peer -> ability index (0 = none)
var badges := {}            # peer -> floating label prop
var _prev_b := {}           # peer -> buttons last tick (edge detection for Sprint)
var slicks: Array = []      # {pos, t, owner, node}
var oiled := {}             # vehicle eid -> {t, grip, spin}
var _oil_immune := {}       # vehicle eid -> clock until it can slip again
var rockets := {}           # vehicle eid -> {t, mass}
var last_hit := {}          # victim peer -> [attacker peer (-1 = security), clock]
var knockoffs := {}         # peer -> players knocked off the roof
var self_falls := {}        # peer -> falls nobody caused
var cannon_hits := {}       # peer -> pie-cannon hits
var used := {}              # ability name -> uses
var crates_taken := 0
var cop_hits := 0
var _cop_touch := {}        # vehicle eid -> last clock touching the security car
var tiles_fallen := 0

# AI drivers (lab, --derby-bots)
var bots := {}              # peer -> {prev, stuck, rev, crate}
const BOT_NAMES := ["Dusty", "Wheelie", "Trolley", "Skid", "Bumper", "Clank", "Rusty", "Squeak"]


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -24.0
	title = "CART DERBY"
	blurb = "Ram everyone off the roof.\nSprint = fire your power-up"
	kill_y = -5.0
	time_left = 150.0
	cam_offset = Vector3(0, 17, 14)


func spawn_point(_pid: int, idx: int) -> Vector3:
	var a := idx * TAU / 8.0 + TAU / 16.0
	return Vector3(cos(a) * 10.4, 1.0, sin(a) * 10.4)


func pname_of(pid: int) -> String:
	if Net.players.has(pid):
		return Net.players[pid].name
	var p = game.players_by_peer.get(pid) if game else null
	if p != null and is_instance_valid(p):
		return p.pname
	return "someone"


# ------------------------------------------------------------------ the roof (every peer)

func build_static() -> void:
	wall_in(Vector3(-15, -30, -21), Vector3(15, 0, 15), 75.0)   # hard walls: nobody leaves the map (playtest 2026-11-28)
	var dark := CONCRETE.darkened(0.18)
	# Inner deck (never crumbles), with a hole for the lift
	var h := INNER
	var l := LIFT_HALF
	Build.box(self, Vector3(h * 2, 1, h - l), Vector3(0, -0.5, -(h + l) * 0.5), CONCRETE)
	Build.box(self, Vector3(h * 2, 1, h - l), Vector3(0, -0.5, (h + l) * 0.5), CONCRETE)
	Build.box(self, Vector3(h - l, 1, l * 2), Vector3(-(h + l) * 0.5, -0.5, 0), CONCRETE)
	Build.box(self, Vector3(h - l, 1, l * 2), Vector3((h + l) * 0.5, -0.5, 0), CONCRETE)
	# Painted lane around the lift (the security car's loop) and arrows
	for z in [3.7, -3.7]:
		Build.box(self, Vector3(16.8, 0.02, 0.12), Vector3(0, 0.01, z + 1.5), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(16.8, 0.02, 0.12), Vector3(0, 0.01, z - 1.5), WHITE, Vector3.ZERO, false)
	for x in [7.4, -7.4]:
		Build.box(self, Vector3(0.12, 0.02, 4.4), Vector3(x + 1.5, 0.01, 0), WHITE, Vector3.ZERO, false)
		Build.box(self, Vector3(0.12, 0.02, 4.4), Vector3(x - 1.5, 0.01, 0), WHITE, Vector3.ZERO, false)
	# Hazard frame round the lift hole
	for i in 8:
		var c := PAINT if i % 2 == 0 else BLACK
		var t := -l + (i + 0.5) * (l * 2 / 8.0)
		Build.box(self, Vector3(0.5, 0.03, 0.3), Vector3(t, 0.015, -l - 0.15), c, Vector3.ZERO, false)
		Build.box(self, Vector3(0.5, 0.03, 0.3), Vector3(t, 0.015, l + 0.15), c, Vector3.ZERO, false)
		Build.box(self, Vector3(0.3, 0.03, 0.5), Vector3(-l - 0.15, 0.015, t), c, Vector3.ZERO, false)
		Build.box(self, Vector3(0.3, 0.03, 0.5), Vector3(l + 0.15, 0.015, t), c, Vector3.ZERO, false)
	# Mezzanines north and south, a ramp up at each end
	for s in [-1.0, 1.0]:
		var zc: float = s * 7.25
		Build.box(self, Vector3(10, MEZZ_H, 3.5), Vector3(0, MEZZ_H * 0.5, zc), CONCRETE.lightened(0.06))
		Build.box(self, Vector3(10, 0.25, 0.25), Vector3(0, MEZZ_H + 0.12, s * 8.85), PAINT)  # back curb
		Build.ramp(self, 3.5, 3.6, MEZZ_H, Vector3(6.8, MEZZ_H * 0.5, zc), 90, Color(0.75, 0.42, 0.2))
		Build.ramp(self, 3.5, 3.6, MEZZ_H, Vector3(-6.8, MEZZ_H * 0.5, zc), -90, Color(0.75, 0.42, 0.2))
		for i in 4:
			Build.box(self, Vector3(0.12, 0.02, 2.6), Vector3(-3.75 + i * 2.5, MEZZ_H + 0.01, zc), WHITE, Vector3.ZERO, false)
		Build.paint(self, "LEVEL 6", Vector3(0, MEZZ_H + 0.005, zc + s * 1.2), 90, PAINT)
	# Concrete pillars beside the lift (something to bounce off)
	for x in [-5.0, 5.0]:
		Build.box(self, Vector3(0.9, 3.2, 0.9), Vector3(x, 1.6, 0), dark)
		Build.box(self, Vector3(0.95, 0.4, 0.95), Vector3(x, 0.2, 0), PAINT)
	# The garage below the roof (visual), and the street far below for a sense of doom
	Build.box(self, Vector3(18, 26, 18), Vector3(0, -14.0, 0), dark, Vector3.ZERO, false)
	for i in 4:
		Build.box(self, Vector3(18.3, 1.1, 18.3), Vector3(0, -3.2 - i * 3.0, 0), Color(0.12, 0.13, 0.15), Vector3.ZERO, false)
		Build.box(self, Vector3(18.5, 0.25, 18.5), Vector3(0, -2.5 - i * 3.0, 0), CONCRETE, Vector3.ZERO, false)
	Build.box(self, Vector3(140, 0.2, 140), Vector3(0, -27, 0), ASPHALT, Vector3.ZERO, false)
	# Wrecked-carts balcony (hecklers throw pies from here)
	Build.box(self, Vector3(10, 0.4, 3), BALCONY + Vector3(0, -0.2, 0), CONCRETE)
	Build.box(self, Vector3(10, 1.0, 0.15), BALCONY + Vector3(0, 0.5, 1.45), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.6, 30, 0.6), BALCONY + Vector3(0, -15.4, -1.0), dark, Vector3.ZERO, false)
	Build.hint(self, "WRECKED\n(throw pies!)", BALCONY + Vector3(0, 2.2, -0.5), 32, Color(1, 0.5, 0.3), 14.0)
	Build.barrier(self, Vector3(10, 6, 0.2), BALCONY + Vector3(0, 3.0, 1.6))
	Build.box(self, Vector3(4.6, 1.5, 0.1), Vector3(0, 6.0, -16.58), Color(0.12, 0.2, 0.4), Vector3.ZERO, false)   # garage sign board
	Build.label(self, "P  ROOF", Vector3(0, 6.0, -16.5), 110, PAINT, false).outline_size = 0
	# Kenney neighbourhood around the garage (visual only), and a few cars parked down on the street
	Build.surround(self, Vector3(0, -27.0, 0), Vector2(30, 30), 14)
	var street := ["car/sedan", "car/taxi", "car/van", "car/suv", "car/delivery", "car/hatchback-sports"]
	for i in street.size():
		Build.model(self, street[i], Vector3(-15 + i * 6.0, -26.9, 22), Vector3(1.9, 0, 0), 90)


# ------------------------------------------------------------------ setup (server)

func _ring_tiles() -> Array:
	# [ring, center, size, outer side normal]
	var out: Array = []
	for ring in 2:
		var r0: float = 12.0 if ring == 0 else INNER
		var r1: float = 15.0 if ring == 0 else 12.0
		var n_ns := 6
		var n_ew: int = 3 if ring == 1 else 4
		var mid := (r0 + r1) * 0.5
		var dep := r1 - r0
		for s in [-1.0, 1.0]:
			for i in n_ns:
				var w := r1 * 2.0 / n_ns
				out.append([ring, Vector3(-r1 + (i + 0.5) * w, -0.5, s * mid), Vector3(w, 1, dep), Vector3(0, 0, s)])
			for i in n_ew:
				var w := r0 * 2.0 / n_ew
				out.append([ring, Vector3(s * mid, -0.5, -r0 + (i + 0.5) * w), Vector3(dep, 1, w), Vector3(s, 0, 0)])
	return out


func server_start() -> void:
	_build_tiles()
	_server_start_rest()


## The two crumbling rings of roof slabs (rebuilt every round).
func _build_tiles() -> void:
	for tl in tiles:
		if tl.node != null and is_instance_valid(tl.node):
			game.despawn(tl.node.eid)
	tiles.clear()
	_order = [[], []]
	var k := 0
	for t in _ring_tiles():
		var ring: int = t[0]
		var c: Vector3 = t[1]
		var sz: Vector3 = t[2]
		var n: Vector3 = t[3]
		var shade := CONCRETE.darkened(0.04 if ring == 0 else 0.0).lerp(Color(0.6, 0.55, 0.5), 0.08 * (k % 2))
		var parts: Array = [{"size": sz, "color": shade}]
		# parking-bay lines across the slab
		var along_x := absf(n.z) > 0.5
		var length: float = sz.x if along_x else sz.z
		var nl := int(length / 2.5)
		for i in nl + 1:
			var o := -length * 0.5 + i * (length / maxf(nl, 1))
			parts.append({"size": Vector3(0.12, 0.02, sz.z * 0.6) if along_x else Vector3(sz.x * 0.6, 0.02, 0.12),
				"offset": Vector3(o, 0.51, -n.z * sz.z * 0.15) if along_x else Vector3(-n.x * sz.x * 0.15, 0.51, o),
				"color": WHITE, "nocol": true})
		if ring == 0 and k % 3 != 1:
			# a low curb on most outer slabs: you need a real shove to go over
			parts.append({"size": Vector3(sz.x, 0.3, 0.3) if along_x else Vector3(0.3, 0.3, sz.z),
				"offset": n * ((sz.z if along_x else sz.x) * 0.5 - 0.15) + Vector3(0, 0.65, 0), "color": PAINT})
		var node = game.spawn("kinematic", c, {"parts": parts})
		tiles.append({"node": node, "ring": ring, "state": "solid", "t": 0.0, "base": c})
		_order[ring].append(tiles.size() - 1)
		k += 1
	for r in 2:
		_order[r].shuffle()
	_next_crumble = _clock + RING1_AT
	_ring2_at = _clock + RING2_AT
	_crumble_every = CRUMBLE_EVERY
	_ring_announced = [false, false]


func _server_start_rest() -> void:
	time_left = ROUND_TIME
	lift = game.spawn("kinematic", Vector3(0, -3.0, 0), {"parts": _lift_parts()})
	_spawn_cop(0)
	# Junk to plough through
	for i in 8:
		var a := i * TAU / 8.0
		game.spawn("prop", Vector3(cos(a) * 5.8, 0.4, sin(a) * 2.4 + signf(sin(a)) * 3.7), {
			"shape": "cyl", "radius": 0.2, "height": 0.7, "mass": 2.0, "fragility": 0.0, "color": Color(1, 0.45, 0.1), "model": "car/cone"})
	for i in 4:
		game.spawn("prop", Vector3(-3.0 + (i % 2) * 0.7, MEZZ_H + 0.5 + (i / 2) * 0.6, -7.4), {
			"size": Vector3(0.55, 0.55, 0.55), "mass": 5.0, "fragility": 0.0, "color": Color(0.7, 0.55, 0.35), "model": "survival/box"})
	for x in [-13.6, 13.6]:
		for z in [-2.0, 2.0]:
			game.spawn("prop", Vector3(x, 0.5, z), {"shape": "cyl", "radius": 0.35, "height": 0.9, "mass": 12.0, "fragility": 0.0,
				"color": Color(0.3, 0.45, 0.7), "model": "survival/barrel"})
	# Parked cars on the edge slabs: heavy, pushable, and they go down with the slab
	var parked := [["car/sedan", Vector3(13.5, 0.7, -7.5), 0.0], ["car/taxi", Vector3(-13.5, 0.7, 7.5), 0.0],
		["car/van", Vector3(7.5, 0.7, 13.5), 90.0], ["car/hatchback-sports", Vector3(-7.5, 0.7, -13.5), 90.0]]
	for pc in parked:
		game.spawn("prop", Transform3D(Basis(Vector3.UP, deg_to_rad(pc[2])), pc[1]), {
			"size": Vector3(1.8, 1.3, 3.8), "mass": 260.0, "fragility": 0.0, "friction": 0.5, "color": Color(0.5, 0.5, 0.6),
			"model": pc[0], "model_yaw": 180.0, "nograb": true, "hull": true, "hull_opts": CAR_HULL})
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(-3.0, MEZZ_H + 0.8, 7.2)), {"kind": "mower"})
	# AI drivers (lab / demo)
	var n_bots := 0
	if Net.lab == "derby":
		n_bots = 7
	elif Net.lab == "derby_duel" or Net.lab == "derby_rounds":
		n_bots = 1
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--derby-bots="):
			n_bots = clampi(int(a.get_slice("=", 1)), 0, 7)
	for i in n_bots:
		var pid := 900 + i
		var pos := spawn_point(pid, i + 1)
		var p = game.spawn("player", pos, {"peer": pid, "name": BOT_NAMES[i], "color": Color.from_hsv(fmod(i * 0.13 + 0.05, 1.0), 0.7, 0.95)})
		bots[pid] = {"prev": 0, "stuck": 0.0, "rev": 0.0}
		on_player_spawned(p)
	if Net.lab in ["derby", "derby_duel", "derby_rounds"]:
		bots[1] = {"prev": 0, "stuck": 0.0, "rev": 0.0}
	_lab_setup()


func _lift_parts() -> Array:
	var parts: Array = [{"size": Vector3(LIFT_HALF * 2, 6, LIFT_HALF * 2), "color": Color(0.45, 0.45, 0.5)}]
	for i in 8:
		var c := PAINT if i % 2 == 0 else BLACK
		var t := -LIFT_HALF + (i + 0.5) * (LIFT_HALF * 2 / 8.0)
		parts.append({"size": Vector3(0.5, 0.03, 0.25), "offset": Vector3(t, 3.01, -LIFT_HALF + 0.13), "color": c, "nocol": true})
		parts.append({"size": Vector3(0.5, 0.03, 0.25), "offset": Vector3(t, 3.01, LIFT_HALF - 0.13), "color": c, "nocol": true})
	parts.append({"shape": "cyl", "radius": 0.9, "height": 0.03, "offset": Vector3(0, 3.01, 0), "color": PAINT, "nocol": true})
	return parts


func _spawn_cop(wp: int) -> void:
	var pos: Vector3 = PATROL[wp]
	var nxt: Vector3 = PATROL[(wp + 1) % PATROL.size()]
	var d := nxt - pos
	cop = game.spawn("prop", Transform3D(Basis(Vector3.UP, atan2(-d.x, -d.z)), pos + Vector3.UP * 0.75), {
		"size": Vector3(1.8, 1.3, 3.6), "mass": 380.0, "fragility": 0.0, "friction": 0.2, "color": Color(0.2, 0.25, 0.6),
		"model": "car/police", "model_yaw": 180.0, "hull": true, "hull_opts": CAR_HULL, "nograb": true, "lock_tilt": true, "damp": 0.2, "adamp": 3.0,
		"status": ["SECURITY"], "label_h": 1.3})
	_cop_wp = (wp + 1) % PATROL.size()


# ------------------------------------------------------------------ players

func _face_center(pos: Vector3) -> float:
	return atan2(pos.x, pos.z)  # yaw so local -Z points at the origin


func on_player_spawned(p) -> void:
	held[p.peer_id] = 0
	badges[p.peer_id] = game.spawn("prop", p.global_position, {
		"parts": [{"shape": "sphere", "radius": 0.05, "color": Color(1, 1, 1, 0.0), "nocol": true}],
		"frozen": true, "nograb": true, "fragility": 0.0, "mass": 1.0, "label_h": 1.55,
		"status": ["", "OIL SLICK\n(Sprint to fire)", "ROCKET\n(Sprint to fire)", "SHOCKWAVE\n(Sprint to fire)", "PIE CANNON\n(Sprint to fire)"]})
	if _begun:
		lives[p.peer_id] = 0
		_bench(p)
		return
	lives[p.peer_id] = LIVES if Net.lab != "derby_abilities" else 3   # (the abilities lab tumbles the host around)
	var pos: Vector3 = p.global_position
	give_vehicle(p, "cart", Vector3(pos.x, 0.7, pos.z), _face_center(pos))


func _bench(p) -> void:
	p.eliminated = true
	_set_held(p.peer_id, 0)
	respawn(p, BALCONY + Vector3(randf_range(-4, 4), 0.8, 0))


func on_player_fell(p) -> void:
	if p.eliminated:
		_bench(p)
		return
	var pid: int = p.peer_id
	lives[pid] = maxi(0, lives.get(pid, 1) - 1)
	_set_held(pid, 0)
	var hit: Array = last_hit.get(pid, [0, -100.0])
	last_hit.erase(pid)
	var by := ""
	if _clock - float(hit[1]) < 5.0 and int(hit[0]) != 0 and int(hit[0]) != pid:
		if int(hit[0]) == -1:
			by = " (Security says no)"
		else:
			knockoffs[hit[0]] = knockoffs.get(hit[0], 0) + 1
			_round_ko[hit[0]] = _round_ko.get(hit[0], 0) + 1
			by = " (thanks to %s)" % pname_of(hit[0])
	else:
		self_falls[pid] = self_falls.get(pid, 0) + 1
	if lives[pid] <= 0:
		game.announce("%s is OUT%s" % [p.pname, by], true)
		_bench(p)
		return
	game.announce("%s fell off the roof%s! %d left" % [p.pname, by, lives[pid]])
	var pos := _safe_spot(true)
	respawn(p, pos + Vector3.UP * 1.0)
	give_vehicle(p, "cart", pos + Vector3.UP * 0.8, _face_center(pos) + randf_range(-0.4, 0.4))


func _set_held(pid: int, a: int) -> void:
	held[pid] = a
	var b = badges.get(pid)
	if b != null and is_instance_valid(b):
		b.state = a


## A spot on solid ground, preferably away from everyone.
func _safe_spot(far := true) -> Vector3:
	var best: Vector3 = SAFE[randi() % SAFE.size()]
	if not far:
		return best
	var bd := -1.0
	for s in SAFE:
		var md := 1e9
		for v in game.vehicles():
			md = minf(md, (v.global_position - s).length())
		if cop != null and is_instance_valid(cop):
			md = minf(md, (cop.global_position - s).length() * 1.5)
		md += randf() * 2.0
		if md > bd:
			bd = md
			best = s
	return best


func _ground_at(pos: Vector3) -> bool:
	var q := PhysicsRayQueryParameters3D.create(pos + Vector3.UP * 1.5, pos + Vector3.DOWN * 2.0)
	return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()


# ------------------------------------------------------------------ round (server)

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	if not _begun:
		if lives.is_empty():
			return
		_begun = true
		started_with = lives.size()
	if _match_over:
		return
	if _between > 0.0:
		_between -= dt
		if _between <= 0.0:
			_next_round()
		return
	_clock += dt
	if _round_decided() and not Net.lab in ["derby_crumble", "derby_abilities"]:   # (single-player labs report themselves)
		_end_round()
		return
	_lab_tick(dt)
	_bots_tick(dt)
	_crumble_tick(dt)
	_lift_tick(dt)
	_cop_tick(dt)
	_crates_tick(dt)
	_abilities_tick(dt)
	_contacts_tick()
	# Keep a couple of empty carts around for people who got thrown out.
	_spare_t -= dt
	if _spare_t <= 0.0:
		_spare_t = 4.0
		var empty := 0
		for v in game.vehicles():
			if v.driver == null:
				empty += 1
		if empty < 2:
			var pos := _safe_spot() + Vector3.UP * 1.6
			_spares += 1
			game.spawn("vehicle", Transform3D(Basis(Vector3.UP, _face_center(pos)), pos), {"kind": "mower" if _spares % 2 == 0 else "cart"})
	_pie_t -= dt
	if _pie_t <= 0.0:
		_pie_t = 2.5
		if alive_count() < started_with:
			stock_pies(BALCONY + Vector3(0, 0.1, 0.4), 5, 4.0)


## Edge slabs: warn (shake, flash yellow), then drop away.
func _crumble_tick(dt: float) -> void:
	if _clock >= _next_crumble:
		var ring := 0 if not _order[0].is_empty() else 1
		if ring == 1 and _clock < _ring2_at:
			_next_crumble = _ring2_at
		elif not _order[ring].is_empty():
			if not _ring_announced[ring]:
				_ring_announced[ring] = true
				game.announce("THE EDGE IS CRUMBLING!" if ring == 0 else "MORE OF THE ROOF IS GOING!", true)
			var ti: int = _order[ring].pop_front()
			var tl: Dictionary = tiles[ti]
			if tl.state == "solid":
				tl.state = "warn"
				tl.t = WARN_TIME
				_tint(tl.node, true)
			_next_crumble = _clock + _crumble_every
		else:
			_next_crumble = 1e9
	for tl in tiles:
		var n = tl.node
		if tl.state == "gone":
			continue
		if n == null or not is_instance_valid(n):
			if tl.state != "solid":
				tl.state = "gone"
			continue
		match tl.state:
			"warn":
				tl.t -= dt
				var j := 0.05 if int(_clock * 20.0) % 2 == 0 else -0.05
				n.global_position = tl.base + Vector3(j, 0, -j)
				if tl.t <= 0.0:
					tl.state = "fall"
					tl.t = 0.0
					tiles_fallen += 1
					game.fx("poof", tl.base + Vector3.UP * 0.5, 2.0)
			"fall":
				tl.t += dt
				var drop: float = 0.5 * 14.0 * tl.t * tl.t
				var out: Vector3 = Vector3(signf(tl.base.x), 0, 0) if absf(tl.base.x) > absf(tl.base.z) else Vector3(0, 0, signf(tl.base.z))
				n.global_transform = Transform3D(Basis(out.cross(Vector3.UP).normalized(), -tl.t * 0.6), tl.base + Vector3.DOWN * drop)
				if drop > 30.0:
					tl.state = "gone"
					game.despawn(n.eid)


func _tint(n, on: bool) -> void:
	if n == null or not is_instance_valid(n):
		return
	n.net_flags = 1 if on else 0
	n._tint()


## The center lift: down, warning flash, rises to mezzanine height, holds, then drops fast.
func _lift_tick(dt: float) -> void:
	if lift == null or not is_instance_valid(lift):
		return
	_lift_t -= dt
	match _lift_phase:
		"down":
			lift_h = 0.0
			if _lift_t <= 0.0:
				_lift_phase = "warn"
				_lift_t = 1.2
				_tint(lift, true)
		"warn":
			if _lift_t <= 0.0:
				_lift_phase = "up"
				_lift_t = 1.6
		"up":
			lift_h = MEZZ_H * clampf(1.0 - _lift_t / 1.6, 0.0, 1.0)
			if _lift_t <= 0.0:
				_lift_phase = "top"
				_lift_t = 5.0
				_tint(lift, false)
		"top":
			lift_h = MEZZ_H
			if _lift_t <= 0.0:
				_lift_phase = "drop"
				_lift_t = 0.45
				_tint(lift, true)
		"drop":
			lift_h = MEZZ_H * clampf(_lift_t / 0.45, 0.0, 1.0)
			if _lift_t <= 0.0:
				_lift_phase = "down"
				_lift_t = randf_range(5.0, 7.0)
				lift_cycles += 1
				_tint(lift, false)
				game.fx("poof", Vector3(0, 0.2, 0), 1.5)
	lift.global_position = Vector3(0, lift_h - 3.0, 0)


## Security car: drives its loop round the lift and doesn't stop for anyone.
func _cop_tick(dt: float) -> void:
	if cop == null or not is_instance_valid(cop):
		_cop_respawn -= dt
		if _cop_respawn <= 0.0:
			_cop_respawn = 6.0
			_spawn_cop(randi() % PATROL.size())
			game.announce("Security is back on patrol")
		return
	var pos: Vector3 = cop.global_position
	var tgt: Vector3 = PATROL[_cop_wp]
	var to := Vector3(tgt.x - pos.x, 0, tgt.z - pos.z)
	if to.length() < 2.2:
		_cop_wp = (_cop_wp + 1) % PATROL.size()
	var fwd: Vector3 = -cop.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var err: float = fwd.signed_angle_to(to.normalized(), Vector3.UP)
	var av: Vector3 = cop.angular_velocity
	cop.angular_velocity = Vector3(av.x, clampf(err * 3.0, -2.2, 2.2), av.z)
	var speed := 5.0 * clampf(cos(err), 0.3, 1.0)
	var v: Vector3 = cop.linear_velocity
	var flat := Vector3(v.x, 0, v.z)
	var right := Vector3(-fwd.z, 0, fwd.x)
	cop.apply_central_force(fwd * (speed - flat.dot(fwd)) * 4.0 * cop.mass - right * flat.dot(right) * 6.0 * cop.mass)


func _crates_tick(dt: float) -> void:
	var live: Array = []
	for c in crates:
		if c != null and is_instance_valid(c):
			live.append(c)
	crates = live
	_crate_t -= dt
	var want := clampi(1 + (alive_count() + 1) / 2, 2, 5)
	var frenzy := time_left > 0.0 and time_left <= 30.0
	if frenzy:
		want *= 2
		if not _frenzy:
			_frenzy = true
			game.announce("FINAL 30 SECONDS: CRATE FRENZY!", true)
	if _crate_t <= 0.0 and crates.size() < want:
		_crate_t = (1.2 if frenzy else 4.0) if crates.size() > 0 else 0.0
		var spots := CRATE_SPOTS.duplicate()
		spots.shuffle()
		for s in spots:
			var free := _ground_at(s)
			for c in crates:
				if c.global_position.distance_to(s) < 3.0:
					free = false
			if free:
				crates.append(game.spawn("prop", s + Vector3.UP * 0.75, {
					"parts": [{"size": Vector3(0.75, 0.75, 0.75), "color": Color(0.95, 0.7, 0.2), "nocol": true}],
					"model": "car/box", "frozen": true, "nograb": true, "fragility": 0.0, "mass": 1.0,
					"status": ["? POWER-UP"], "label_h": 0.8}))
				break
	for c in crates:
		var base: Vector3 = c.global_position
		c.global_transform = Transform3D(Basis(Vector3.UP, _clock * 2.0) * Basis(Vector3.RIGHT, 0.35), base)
		if not _ground_at(Vector3(base.x, base.y - 0.75, base.z)):
			game.despawn(c.eid)   # its slab fell away
			continue
		for v in game.vehicles():
			if v.driver == null or not is_instance_valid(v.driver):
				continue
			var pid: int = v.driver.peer_id
			if held.get(pid, 0) != 0:
				continue
			var d: Vector3 = v.global_position - base
			if Vector2(d.x, d.z).length() < 1.6 and absf(d.y) < 1.6:
				var a := 1 + randi() % 4
				_set_held(pid, a)
				crates_taken += 1
				game.fx("poof", base, 1.2)
				game.announce("%s got %s" % [v.driver.pname, ABILITIES[a]])
				game.despawn(c.eid)
				break


## Sprint while driving fires what you hold. Also runs oil, rockets and badges.
func _abilities_tick(dt: float) -> void:
	for p in players():
		var pid: int = p.peer_id
		var b: int = int(game.inputs.get(pid, {}).get("b", 0))
		var pressed: bool = (b & SPRINT) != 0 and (int(_prev_b.get(pid, 0)) & SPRINT) == 0
		_prev_b[pid] = b
		var v = p.vehicle
		if pressed and held.get(pid, 0) != 0 and v != null and is_instance_valid(v) and v.driver == p:
			_fire(p, v, held[pid])
		var badge = badges.get(pid)
		if badge != null and is_instance_valid(badge):
			badge.global_position = p.global_position + Vector3.UP * 0.4
	for pid in badges.keys():
		if not game.players_by_peer.has(pid):
			if is_instance_valid(badges[pid]):
				game.despawn(badges[pid].eid)
			badges.erase(pid)
	# Oil slicks
	var keep: Array = []
	for s in slicks:
		s.t -= dt
		if s.t > 0.0:
			keep.append(s)
			for v in game.vehicles():
				var d: Vector3 = v.global_position - s.pos
				if Vector2(d.x, d.z).length() < 1.7 and absf(d.y) < 1.3:
					if v.driver == s.owner_p and s.t > 9.0:
						continue   # just dropped it
					if not oiled.has(v.eid) and float(_oil_immune.get(v.eid, -1e12)) < _clock:
						oiled[v.eid] = {"t": 1.3, "grip": v.grip, "spin": (1.0 if randf() < 0.5 else -1.0) * 7.0, "v": v}
						if v.driver != null and is_instance_valid(v.driver) and s.owner_p != null and is_instance_valid(s.owner_p) and v.driver != s.owner_p:
							last_hit[v.driver.peer_id] = [s.owner_p.peer_id, _clock]
						game.fx("splash", v.global_position, 0.6)
	slicks = keep
	for id in oiled.keys():
		var o: Dictionary = oiled[id]
		var v = o.v
		o.t -= dt
		if not is_instance_valid(v):
			oiled.erase(id)
			continue
		if o.t <= 0.0:
			v.grip = o.grip
			oiled.erase(id)
			_oil_immune[id] = _clock + 1.0
			continue
		v.grip = 0.25
		var av: Vector3 = v.angular_velocity
		v.angular_velocity = Vector3(av.x, o.spin * clampf(o.t, 0.3, 1.0), av.z)
	# Rockets: heavy and fast for a moment
	for id in rockets.keys():
		var r: Dictionary = rockets[id]
		var v = r.v
		r.t -= dt
		if not is_instance_valid(v):
			rockets.erase(id)
			continue
		if r.t <= 0.0:
			v.mass = r.mass
			rockets.erase(id)
			continue
		var fwd: Vector3 = -v.global_basis.z
		v.apply_central_force(Vector3(fwd.x, 0, fwd.z).normalized() * 14.0 * v.mass)
		r.fx -= dt
		if r.fx <= 0.0:
			r.fx = 0.08
			game.fx("fire", v.global_position - fwd * 0.9 + Vector3.UP * 0.2, 0.35)


func _fire(p, v, a: int) -> void:
	var pid: int = p.peer_id
	_set_held(pid, 0)
	used[ABILITIES[a]] = used.get(ABILITIES[a], 0) + 1
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var pos: Vector3 = v.global_position
	match a:
		OIL:
			var at := pos - fwd * 1.8
			at.y = pos.y - v.ride_h + 0.03
			var node = game.spawn("prop", at, {"parts": [
				{"shape": "cyl", "radius": 1.6, "height": 0.03, "color": Color(0.06, 0.05, 0.09, 0.92), "nocol": true},
				{"shape": "cyl", "radius": 0.9, "height": 0.035, "offset": Vector3(0.5, 0, 0.3), "color": Color(0.25, 0.15, 0.4, 0.8), "nocol": true}],
				"frozen": true, "nograb": true, "fragility": 0.0, "mass": 1.0, "life": 10.0})
			slicks.append({"pos": at, "t": 10.0, "owner_p": p, "node": node})
			game.fx("splash", at, 1.0)
		ROCKET:
			if not rockets.has(v.eid):
				rockets[v.eid] = {"t": 1.6, "mass": v.mass, "v": v, "fx": 0.0}
				v.mass = v.mass * 2.5
			else:
				rockets[v.eid].t = 1.6
			v.boost_t = 1.6
			v.apply_central_impulse(fwd * 7.0 * v.mass + Vector3.UP * 0.5 * v.mass)
			game.fx("boom", pos - fwd * 1.0, 0.5)
		SHOCK:
			game.fx("boom", pos, 1.3)
			for o in game.vehicles():
				if o == v:
					continue
				var d: Vector3 = o.global_position - pos
				d.y = 0.0
				var dist := d.length()
				if dist < 6.5:
					var k := 1.0 - dist / 6.5 * 0.5
					var dir := d.normalized() if dist > 0.1 else -fwd
					o.apply_central_impulse((dir * 10.5 * k + Vector3.UP * 4.5 * k) * o.mass)
					if o.driver != null and is_instance_valid(o.driver):
						last_hit[o.driver.peer_id] = [pid, _clock]
			for q in players():
				if q.vehicle != null or q == p or q.eliminated:
					continue
				var d2: Vector3 = q.global_position - pos
				if d2.length() < 6.0:
					q.apply_central_impulse((Vector3(d2.x, 0, d2.z).normalized() * 7.0 + Vector3.UP * 4.0) * q.mass)
					q.knock(1.0)
					last_hit[q.peer_id] = [pid, _clock]
		PIES:
			var right := Vector3(-fwd.z, 0, fwd.x)
			for i in 3:
				var dir := (fwd + right * (i - 1) * 0.07).normalized()
				var at2 := pos + dir * 1.6 + right * (i - 1) * 0.4 + Vector3.UP * 0.25
				var vel := dir * 21.0 + Vector3(v.linear_velocity.x, 0, v.linear_velocity.z) * 0.5 + Vector3.UP * 0.8
				var pie = game.spawn("prop", at2, {"parts": [
					{"shape": "cyl", "radius": 0.28, "height": 0.1, "color": Color(0.8, 0.6, 0.3)},
					{"shape": "cyl", "radius": 0.24, "height": 0.1, "offset": Vector3(0, 0.08, 0), "color": Color(1, 0.97, 0.9), "nocol": true},
				], "mass": 1.5, "fragility": 0.0, "splat": true, "name": "", "bounce": 0.0, "vel": vel, "life": 3.0, "cannon": true})
				pie.set_meta("cannon_by", pid)
				pie.add_collision_exception_with(v)
			game.fx("poof", pos + fwd * 1.4 + Vector3.UP * 0.6, 0.8)
	game.announce("%s: %s!" % [p.pname, ABILITIES[a]])


## Who shoved whom (for "knocked off by" credit): fast contact between carts.
func _contacts_tick() -> void:
	var vs: Array = game.vehicles()
	for i in vs.size():
		var a = vs[i]
		for j in range(i + 1, vs.size()):
			var b = vs[j]
			var d: Vector3 = b.global_position - a.global_position
			if d.length() > a.radius + b.radius + 0.3:
				continue
			var rel: float = (a.linear_velocity - b.linear_velocity).dot(d.normalized())
			if rel < 2.5:
				continue
			# the faster one did the shoving
			var hitter = a if a.linear_velocity.length() >= b.linear_velocity.length() else b
			var victim = b if hitter == a else a
			if hitter.driver != null and victim.driver != null and is_instance_valid(hitter.driver) and is_instance_valid(victim.driver):
				last_hit[victim.driver.peer_id] = [hitter.driver.peer_id, _clock]
	if cop != null and is_instance_valid(cop):
		for v in vs:
			if v.driver == null or not is_instance_valid(v.driver):
				continue
			if v.global_position.distance_to(cop.global_position) < 2.8:
				if _clock - float(_cop_touch.get(v.eid, -1e12)) > 2.0:
					cop_hits += 1
				_cop_touch[v.eid] = _clock
				last_hit[v.driver.peer_id] = [-1, _clock]


func is_over() -> bool:
	return _match_over


func _round_decided() -> bool:
	if time_left == 0.0:
		return true
	if started_with >= 2:
		return alive_count() <= 1
	return alive_count() == 0


## Someone is the last cart rolling (or the buzzer went): score it, then next round or the end.
func _end_round() -> void:
	var standing: Array = []
	for pid in lives:
		if lives[pid] > 0 and game.players_by_peer.has(pid):
			standing.append(pid)
	var won: Array = standing
	if standing.size() > 1:
		# Buzzer: the survivor with the most knock-offs this round takes it (ties share).
		var best := -1
		for pid in standing:
			best = maxi(best, int(_round_ko.get(pid, 0)))
		won = standing.filter(func(x): return int(_round_ko.get(x, 0)) == best)
	for pid in won:
		round_wins[pid] = round_wins.get(pid, 0) + 1
	var names := ", ".join(PackedStringArray(won.map(func(x): return pname_of(x))))
	if Net.lab.begins_with("derby"):
		lab_m["round_winners"] = won.size()
	var need := 1 if Net.lab.begins_with("derby") and Net.lab != "derby_rounds" else WINS_NEEDED
	var top := 0
	for pid in round_wins:
		top = maxi(top, round_wins[pid])
	if top >= need or round_n >= 3 or started_with < 2:
		_match_over = true
		return
	game.announce(("ROUND %d: %s!" % [round_n, names]) if not won.is_empty() else "ROUND %d: nobody survived!" % round_n, true)
	_between = BETWEEN


## Fresh roof, fresh carts, everyone back in.
func _next_round() -> void:
	round_n += 1
	_round_ko.clear()
	for v in game.vehicles():
		for q in v.passengers.duplicate():
			if q != null and is_instance_valid(q):
				v.remove(q, false)
		if v.driver != null and is_instance_valid(v.driver):
			v.remove(v.driver, false)
		game.despawn(v.eid)
	_build_tiles()
	time_left = ROUND_TIME
	var i := 0
	for p in players():
		p.eliminated = false
		lives[p.peer_id] = LIVES
		_set_held(p.peer_id, 0)
		var pos := spawn_point(p.peer_id, i)
		respawn(p, pos + Vector3.UP * 0.6)
		give_vehicle(p, "cart", Vector3(pos.x, 0.7, pos.z), _face_center(pos))
		i += 1
	started_with = alive_count()
	game.spawn("vehicle", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(-3.0, MEZZ_H + 0.8, 7.2)), {"kind": "mower"})
	game.announce("ROUND %d  ·  one life, last cart rolling" % round_n, true)


func on_splat(prop, body) -> void:
	if prop.data.get("cannon", false):
		var by: int = prop.get_meta("cannon_by", 0)
		var tgt = body.driver if body.has_meta("is_vehicle") else body
		if body.has_meta("is_vehicle"):
			body.apply_central_impulse((prop.last_v.normalized() * 5.5 + Vector3.UP * 2.0) * body.mass)
		if tgt != null and is_instance_valid(tgt) and tgt.has_meta("is_player") and tgt.peer_id != by:
			cannon_hits[by] = cannon_hits.get(by, 0) + 1
			last_hit[tgt.peer_id] = [by, _clock]
			game.announce("%s got pie-cannoned by %s" % [tgt.pname, pname_of(by)])
		elif body.has_meta("is_vehicle"):
			lab_m["cannon_cart_hits"] = lab_m.get("cannon_cart_hits", 0) + 1
		return
	if body.has_meta("is_vehicle") and body.driver != null:
		count_pie_hit(prop, body.driver)
	else:
		count_pie_hit(prop, body)


## Benched players (client side): what to do up there.
## While you hold a power-up: the driving chips + "{sprint} ROCKET" (otherwise the default prompt).
func drive_prompt_for(p) -> String:
	var h = game.hud
	if h == null:
		return ""
	var nm := str((h.last_hud.get("pu", {}) as Dictionary).get(p.peer_id, ""))
	if nm == "":
		return ""
	return "{drive}    {sprint} %s    {jump} boost    {slap} ram" % nm


func prompt_for(p) -> String:
	if int(p.net_flags) & 8:
		return "{grab} pie    {slap} throw"
	return ""


func hud() -> Dictionary:
	var parts: Array = []
	for pid in lives:
		if game.players_by_peer.has(pid):
			var s := "%s %s" % [pname_of(pid), ("rolling" if lives[pid] > 0 else "OUT") + ("  (%d won)" % round_wins[pid] if round_wins.get(pid, 0) > 0 else "")]
			if held.get(pid, 0) != 0 and lives[pid] > 0:
				s += " [%s]" % ABILITIES[held[pid]]
			parts.append(s)
	var lines: Array = []
	for i in range(0, parts.size(), 3):
		lines.append("   ".join(PackedStringArray(parts.slice(i, i + 3))))
	if _clock < RING1_AT:
		lines.append("The edge crumbles in %d s" % ceili(RING1_AT - _clock))
	elif not _order[0].is_empty():
		lines.append("THE EDGE IS CRUMBLING")
	elif _clock < _ring2_at:
		lines.append("More of the roof goes in %d s" % ceili(_ring2_at - _clock))
	elif not _order[1].is_empty():
		lines.append("THE ROOF IS CRUMBLING")
	var h := {"title": "%s  ·  ROUND %d of 3" % [title, round_n], "timer": time_left if _between <= 0.0 else -1.0, "lines": lines}
	var pu := {}   # who holds which power-up, for each driver's own prompt chip (drive_prompt_for)
	for pid in held:
		if int(held[pid]) != 0 and lives.get(pid, 0) > 0:
			pu[pid] = ABILITIES[held[pid]]
	h["pu"] = pu
	if _between > 0.0:
		h["center"] = "NEXT ROUND IN %d" % ceili(_between)
	return h


func results_text() -> String:
	if Net.lab == "derby" or Net.lab == "derby_duel":
		_lab_brawl(true)
	if Net.lab == "derby_rounds":
		var top := 0
		for pid in round_wins:
			top = maxi(top, round_wins[pid])
		lab_m["rounds"] = round_n
		lab_m["top_wins"] = top
		lab_m["tiles_now"] = tiles.size()
		lab_m["ok"] = round_n >= 2 and (top >= WINS_NEEDED or round_n == 3)
		lab_report()
	var lines: Array = ["CART DERBY", ""]
	var best := 0
	for pid in round_wins:
		best = maxi(best, round_wins[pid])
	var champs: Array = []
	for pid in round_wins:
		if round_wins[pid] == best and best > 0:
			champs.append(pid)
			note(pid, "Last cart rolling", "win")
	if not champs.is_empty():
		lines.append("DERBY CHAMPION: %s  (%d round%s)" % [", ".join(PackedStringArray(champs.map(func(x): return pname_of(x)))), best, "" if best == 1 else "s"])
		lines.append("")
		lines.append("Rounds won:")
		lines.append_array(ranking(round_wins))
	else:
		lines.append("Nobody survived a single round. Impressive.")
	lines.append("")
	award(lines, knockoffs, "Wrecking ball: %s (%d knocked off)")
	award(lines, cannon_hits, "Pie cannoneer: %s (%d hits)")
	award(lines, pie_hits, "Best heckler: %s (%d pies)")
	award(lines, self_falls, "Drove off all by themself: %s (%d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ AI drivers (lab / --derby-bots)

func _bots_tick(dt: float) -> void:
	for pid in bots:
		var p = game.players_by_peer.get(pid)
		if p == null or not is_instance_valid(p) or p.eliminated:
			game.inputs[pid] = {"m": Vector2.ZERO, "b": 0}
			continue
		var st: Dictionary = bots[pid]
		var want := 0
		var inp := {}
		var v = p.vehicle
		if v == null or not is_instance_valid(v):
			# on foot: run to the nearest empty ride and hop in
			var best = null
			var bd := 1e9
			for o in game.vehicles():
				if o.driver == null:
					var d: float = o.global_position.distance_to(p.global_position)
					if d < bd:
						bd = d
						best = o
			var m := Vector2.ZERO
			if best != null:
				var to: Vector3 = best.global_position - p.global_position
				m = Vector2(to.x, to.z).normalized()
				if bd < 2.2:
					want |= 8
			inp = {"m": m}
		else:
			inp = _bot_drive(pid, p, v, st, dt)
			want = inp.b
		var b: int = want & ~(int(st.prev) & (1 | 4 | 8 | SPRINT))
		st.prev = b
		inp["b"] = b
		game.inputs[pid] = inp


func _bot_drive(pid: int, p, v, st: Dictionary, dt: float) -> Dictionary:
	var me: Vector3 = v.global_position
	var fwd: Vector3 = -v.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	var b := 0
	var spd: float = Vector2(v.linear_velocity.x, v.linear_velocity.z).length()
	# stuck against something: back up and turn
	st.stuck = st.stuck + dt if spd < 1.0 else 0.0
	if st.stuck > 1.3:
		st.stuck = 0.0
		st.rev = 0.9
	if st.rev > 0.0:
		st.rev -= dt
		return {"r": Vector2(1.0 if pid % 2 == 0 else -1.0, 1.0), "b": 0}
	var tgt := Vector3.ZERO
	var tgt_v = null
	var have: int = held.get(pid, 0)
	if have == 0:
		var cd := 10.0
		for c in crates:
			if is_instance_valid(c):
				var d: float = c.global_position.distance_to(me)
				if d < cd:
					cd = d
					tgt = c.global_position
					tgt_v = c
	var td := 1e9
	if tgt_v == null:
		for o in game.vehicles():
			if o == v or o.driver == null:
				continue
			var d: float = o.global_position.distance_to(me)
			if d < td:
				td = d
				tgt_v = o
		if tgt_v != null:
			tgt = tgt_v.global_position + tgt_v.linear_velocity * 0.3
	var dir := Vector3(tgt.x - me.x, 0, tgt.z - me.z)
	var dist := dir.length()
	dir = dir.normalized() if dist > 0.1 else fwd
	# don't drive off the edge: no ground ahead -> head for the middle
	var ahead := me + fwd * clampf(spd * 0.45, 1.6, 4.0)
	if not _ground_at(Vector3(ahead.x, me.y - 0.5, ahead.z)):
		dir = Vector3(-me.x, 0, -me.z).normalized()
		dir = (dir + Vector3(-fwd.z, 0, fwd.x) * 0.3).normalized()
	var facing := fwd.dot(dir)
	if tgt_v != null and tgt_v.has_meta("is_vehicle"):
		if dist < 3.4 and facing > 0.8:
			b |= 4
		if dist > 4.0 and dist < 11.0 and facing > 0.92 and randf() < 0.03:
			b |= 1
		match have:
			ROCKET, PIES:
				if dist < 12.0 and facing > 0.93:
					b |= SPRINT
			SHOCK:
				if dist < 4.0:
					b |= SPRINT
			OIL:
				if randf() < 0.01:
					b |= SPRINT
	return {"m": Vector2(dir.x, dir.z), "b": b}


# ------------------------------------------------------------------ headless labs

var _dl_t := 0.0
var _lab_phase := 0
var _lab_pos := {}
var _lab_dummy = null
var _lab_carts: Array = []
var _lab_me = null
var _lab_lost := 0.0


func _lab_setup() -> void:
	match Net.lab:
		"derby_crumble":
			_clock = RING1_AT - 1.0
			_crumble_every = 0.35
			_ring2_at = RING1_AT + 8.0
		"derby_abilities":
			_clock = -1000.0   # no crumbling, lift parked
			_next_crumble = 1e9
			_lift_t = 1e9
			if cop != null:
				game.despawn(cop.eid)
				cop = null
			_cop_respawn = 1e9
			_crate_t = 1e9
			_spare_t = 1e9


func _lab_tick(dt: float) -> void:
	if Net.lab == "":
		return
	_dl_t += dt
	match Net.lab:
		"derby", "derby_duel":
			_lab_brawl()
		"derby_crumble":
			_lab_crumble()
		"derby_abilities":
			_lab_abilities(dt)


func _lab_brawl(final := false) -> void:
	lab_m["t"] = _dl_t
	var mx := 0.0
	for v in game.vehicles():
		mx = maxf(mx, v.linear_velocity.length())
	lab_m["max_speed"] = maxf(lab_m.get("max_speed", 0.0), mx)
	if lab_m.has("drivers"):
		return   # already reported
	if final or is_over() or _dl_t > 150.0:
		lab_m["drivers"] = started_with
		lab_m["alive"] = alive_count()
		var falls := 0
		for pid in lives:
			falls += LIVES - lives[pid]
		lab_m["falls"] = falls
		lab_m["knockoffs"] = knockoffs.values().reduce(func(a, c): return a + c, 0)
		lab_m["self_falls"] = self_falls.values().reduce(func(a, c): return a + c, 0)
		lab_m["crates_taken"] = crates_taken
		lab_m["used"] = used
		lab_m["tiles_fallen"] = tiles_fallen
		lab_m["lift_cycles"] = lift_cycles
		lab_m["cop_hits"] = cop_hits
		lab_m["cannon_hits"] = cannon_hits.values().reduce(func(a, c): return a + c, 0)
		# Rams and crashes are heard (vehicle.gd: crash sounds by kind, sent by the server to every peer).
		lab_m["crash_sfx"] = int(Audio.tally.get("veh_crash_cart", 0)) + int(Audio.tally.get("veh_crash_metal", 0))
		lab_m["ok"] = lab_m.crash_sfx > 0
		lab_report()


func _lab_crumble() -> void:
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	if _lab_phase == 0:
		# park the host's cart on the first slab to go
		var ti: int = _order[0][0]
		var c: Vector3 = tiles[ti].base
		if me.vehicle != null:
			me.vehicle.global_transform = Transform3D(Basis(), Vector3(c.x * 0.97, 0.7, c.z * 0.97))
			me.vehicle.linear_velocity = Vector3.ZERO
		_lab_phase = 1
	game.inputs[1] = {"m": Vector2.ZERO, "b": 0}
	lab_m["max_lift_h"] = maxf(lab_m.get("max_lift_h", 0.0), lift_h)
	if cop != null and is_instance_valid(cop):
		if not _lab_pos.has("cop"):
			_lab_pos["cop"] = cop.global_position
		lab_m["cop_moved"] = maxf(lab_m.get("cop_moved", 0.0), (cop.global_position - _lab_pos["cop"]).length())
	if lives.get(1, 3) < LIVES and not lab_m.has("fell_at"):
		lab_m["fell_at"] = _dl_t
	if lab_m.has("fell_at") and _dl_t > float(lab_m["fell_at"]) + 2.0 and not lab_m.has("respawn_ok"):
		# One life: after a fall you're out for the round, up on the balcony with the pies.
		lab_m["respawn_ok"] = me.eliminated and me.vehicle == null
	if _dl_t > 24.0:
		lab_m["tiles"] = tiles.size()
		lab_m["tiles_fallen"] = tiles_fallen
		lab_m["lives"] = lives.get(1, 0)
		var inner_ok := _ground_at(Vector3(7.4, 0, 3.7)) and _ground_at(Vector3(-7.4, 0, -3.7)) and _ground_at(Vector3(0, MEZZ_H, 7.2))
		lab_m["inner_ok"] = inner_ok
		lab_m["edge_gone"] = not _ground_at(Vector3(13.5, 0, 0)) and not _ground_at(Vector3(0, 0, -10.5))
		lab_m["lift_cycles"] = lift_cycles
		lab_m["crates"] = crates.size()
		lab_report()


## Each ability once, measured: shockwave shoves, pie cannon hits, rocket speed, oil spins a cart.
func _lab_abilities(dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or me.vehicle == null:
		# Never wait forever: losing the cart (a crash ejects you) ends the lab with a failure.
		_lab_lost += dt
		if _lab_lost > 3.0 and _lab_phase > 0:
			lab_m["lost_cart_in_phase"] = _lab_phase
			lab_m["ok"] = false
			lab_report()
		return
	_lab_lost = 0.0
	var v = me.vehicle
	var inp := {"m": Vector2.ZERO, "b": 0}
	match _lab_phase:
		0:
			v.global_transform = Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(-6.0, 0.7, 3.7))  # facing +X
			v.linear_velocity = Vector3.ZERO
			for o in [Vector3(-8.2, 0.7, 3.7), Vector3(-4.2, 0.7, 3.7)]:
				_lab_carts.append(game.spawn("vehicle", Transform3D(Basis(), o), {"kind": "cart"}))
			_lab_phase = 1
			_dl_t = 0.0
		1:
			if _dl_t > 1.0:
				_lab_pos["c0"] = _lab_carts[0].global_position
				_lab_pos["c1"] = _lab_carts[1].global_position
				_set_held(1, SHOCK)
				inp.b = SPRINT
				_lab_phase = 2
				_dl_t = 0.0
		2:
			if _dl_t < 0.1:
				lab_m["shock_v"] = maxf(lab_m.get("shock_v", 0.0), _lab_carts[0].linear_velocity.length())
			if _dl_t > 1.2:
				lab_m["shock_push"] = minf((_lab_carts[0].global_position - _lab_pos["c0"]).length(), (_lab_carts[1].global_position - _lab_pos["c1"]).length())
				lab_m["shock_c0"] = str(_lab_pos["c0"]) + "->" + str(_lab_carts[0].global_position)
				lab_m["shock_c1"] = str(_lab_pos["c1"]) + "->" + str(_lab_carts[1].global_position)
				for c in _lab_carts:
					game.despawn(c.eid)
				_lab_carts = [game.spawn("vehicle", Transform3D(Basis(), Vector3(2.0, 0.7, 3.7)), {"kind": "cart"})]
				v.global_transform = Transform3D(Basis(Vector3.UP, -PI * 0.5), Vector3(-6.0, 0.7, 3.7))
				v.linear_velocity = Vector3.ZERO
				_lab_phase = 3
				_dl_t = 0.0
		3:
			if _dl_t > 1.0:
				_lab_pos["c0"] = _lab_carts[0].global_position
				_set_held(1, PIES)
				inp.b = SPRINT
				_lab_phase = 4
				_dl_t = 0.0
		4:
			if _dl_t > 1.5:
				lab_m["pie_push"] = (_lab_carts[0].global_position - _lab_pos["c0"]).length()
				game.despawn(_lab_carts[0].eid)
				_lab_carts.clear()
				# (start far west: a rocketing cart covers ~20 m and must stop short of the hard wall at x = 15,
				# or the crash ejects you and there's no cart left to test the oil with)
				v.global_transform = Transform3D(Basis(Vector3.UP, -PI * 0.5), Vector3(-12.0, 0.7, 3.7))
				v.linear_velocity = Vector3.ZERO
				_lab_phase = 5
				_dl_t = 0.0
		5:
			# drive east along the lane, rocket after a moment; let go of the gas once it's measured
			inp = {"m": Vector2(1, 0) if _dl_t < 1.4 else Vector2.ZERO, "b": 0}
			if _dl_t < 0.8:
				lab_m["drive_speed"] = maxf(lab_m.get("drive_speed", 0.0), v.linear_velocity.length())
			if _dl_t > 0.8 and not lab_m.has("_rocketed"):
				lab_m["_rocketed"] = true
				_set_held(1, ROCKET)
				inp.b = SPRINT
			if _dl_t > 0.8:
				lab_m["rocket_speed"] = maxf(lab_m.get("rocket_speed", 0.0), v.linear_velocity.length())
				lab_m["rocket_mass"] = maxf(lab_m.get("rocket_mass", 0.0), v.mass)
			if _dl_t > 2.0:
				v.global_transform = Transform3D(Basis(Vector3.UP, -PI * 0.5), Vector3(-7.0, 0.7, -3.7))
				v.linear_velocity = Vector3.ZERO
				v.angular_velocity = Vector3.ZERO
				_lab_phase = 6
				_dl_t = 0.0
		6:
			# oil: drop a slick, a dummy driver follows through it
			if _dl_t > 0.6 and _lab_dummy == null:
				lab_m["mass_restored"] = is_equal_approx(v.mass, 40.0)
				_set_held(1, OIL)
				inp.b = SPRINT
				_lab_dummy = game.spawn("player", Vector3(-12, 1.3, -3.7), {"peer": 950, "name": "Dummy", "color": Color.GRAY})
				var dc = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, -PI * 0.5), Vector3(-12.5, 0.7, -3.7)), {"kind": "cart"})
				dc.enter(_lab_dummy)
				_lab_carts = [dc]
			if _dl_t > 0.7 and _dl_t < 1.2:
				inp = {"m": Vector2(1, 0), "b": 0}   # get out of the way
			if _lab_dummy != null and _lab_carts.size() > 0 and is_instance_valid(_lab_carts[0]):
				var dc = _lab_carts[0]
				game.inputs[950] = {"m": Vector2(1, 0), "b": 0}
				if oiled.has(dc.eid):
					lab_m["oiled"] = true
					lab_m["oil_spin"] = maxf(lab_m.get("oil_spin", 0.0), absf(dc.angular_velocity.y))
					lab_m["oil_grip"] = dc.grip
			if _dl_t > 4.5:
				if _lab_carts.size() > 0 and is_instance_valid(_lab_carts[0]):
					lab_m["grip_restored"] = _lab_carts[0].grip
				lab_m["used"] = used
				lab_m["ok"] = used.size() == 4 and float(lab_m.get("shock_push", 0.0)) > 1.5 and float(lab_m.get("pie_push", 0.0)) > 0.5 \
					and float(lab_m.get("rocket_speed", 0.0)) > float(lab_m.get("drive_speed", 0.0)) * 1.4 and lab_m.get("mass_restored", false) \
					and lab_m.get("oiled", false) and is_equal_approx(float(lab_m.get("grip_restored", 0.0)), 5.0)   # (the cart preset grip)
				lab_report()
				return
	game.inputs[1] = inp


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## On the roof's safe middle (never the crumbling rings), with your cart. Benched: the balcony.
func unstuck_point(p) -> Vector3:
	if p.eliminated:
		return BALCONY + Vector3(randf_range(-4, 4), 0.8, 0)
	return _safe_spot(true) + Vector3.UP * 1.0


func unstuck_allowed(p) -> String:
	if not _begun or _between > 0.0 or _match_over:
		return "Wait for the round to start."
	var hit: Array = last_hit.get(p.peer_id, [0, -100.0])
	if not p.eliminated and _clock - float(hit[1]) < 3.0:
		return "You just got rammed: no escaping a knock-off!"
	return ""


func unstuck(p, at: Vector3) -> void:
	var v = p.vehicle
	respawn(p, at)
	if p.eliminated:
		return
	var pos := at - Vector3.UP * 0.2
	if v != null and is_instance_valid(v) and v.driver == null:
		reset_prop(v, pos)
		v.global_transform = Transform3D(Basis(Vector3.UP, _face_center(pos)), pos)
		v.enter(p)
	else:
		give_vehicle(p, "cart", pos, _face_center(pos))
