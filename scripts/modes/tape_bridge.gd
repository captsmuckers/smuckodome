extends "res://scripts/modes/mode.gd"
## RED vs BLUE bridge race over a storm drain that keeps filling up.
## A WALL splits the yard down the middle: RED's half on the left, BLUE's on the right, each with its own
## junk pile. Every 30 s the wall drops for 15 s (raid time: steal junk, rip their tape); when it comes back
## up, anyone caught on the other team's half is sent home.
## Grab a plank / barn door / ladder and carry it to your lane: a ghost shows where it will go (it snaps to
## your stakes, the pier, and junk you've already taped, and turns with your aim). The Use action tapes it
## down at every contact. Use while holding a taped piece RIPS it off; the Slap action then throws it.
## First team with everyone across, plus its grill and its cooler at its BBQ, wins.
## Review 3.4 (2026-11-29): the bridge is no longer optional. The pier is a thin POST that holds the bridge
## but is too thin to stand on (you slip off), and nobody sails over open water: a body in the air over the
## drain with no deck under it keeps at most OPEN_MAX_V of its forward speed and drops in. The grill and cooler can't be thrown (a throw just drops them), the grill is 30 kg for a
## team of 1-2 and 55 kg for bigger teams, the flood starts at FLOOD_AT s, a timeout is scored by the SHARE
## of each team across (+ half a point each for the grill and cooler), and when the wall closes it sends
## a stolen grill or cooler home too.

const Audio = preload("res://scripts/audio.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)

const CANAL := 3.0                 # canal spans z in [-CANAL, CANAL]
const LANES := [-6.0, 6.0]         # lane centre x per team
const STAKE_DX := [-1.2, 0.0, 1.2] # stakes per bank, per lane
const PIER_DEPTH := 0.3            # the mid-drain post (1.2 m deep pier before: people jumped across on it)
const ROUND := 240.0
const FLOOD_AT := 150.0            # the flash flood starts here (192 s before, review 3.4 S4)
const OPEN_MAX_V := 3.5            # m/s: the most horizontal speed you keep in the air over open water (a sprint
                                   # jump is 8 m/s: it would clear the 6 m drain; capped, with double gravity, you drop in)
const GRILL_BIG := 55.0            # grill kg for a team of 3+ (two carriers)...
const GRILL_SMALL := 30.0          # ...and for a team of 1-2
const WATER_START := -1.6
const ZONE_HALF := Vector3(2.6, 3.0, 2.0)
# The wall down the middle (x = 0). Closed for WALL_CLOSED s, then down for WALL_OPEN s, repeat.
const WALL_CLOSED := 30.0
const WALL_OPEN := 15.0
const WALL_WARN := 5.0             # warnings + countdown ticks this long before it opens / closes
const WALL_H := 5.0                # height above the yard when it's up
const WALL_THICK := 0.4
const WALL_DOWN_Y := -(WALL_H + 0.05)   # entity y when it's sunk into the ground
const WALL_CLEAR := 0.75           # people this close to the wall line get nudged off it before it rises

var water = null
var water_y := WATER_START
var grills := [-1, -1]
var coolers := [-1, -1]
var junk: Array = []               # junk entity ids (server)
var placed_by := {}                # peer -> pieces placed
var rips := {}                     # peer -> tape ripped (enemy pieces)
var self_rips := {}                # peer -> own team's pieces ripped
var dunks := {}                    # peer -> falls into the drain
var snaps := 0
var lost := 0
var across := [0, 0]
var winner := -1
var _junk_t := 35.0
var _t := 0.0
var _sog := {}                     # junk id -> seconds under water
var _wet := {}                     # junk id -> seconds loose in the canal
var _flood_said := false
# the wall (server)
var wall = null
var wall_open := false
var _wall_t := 0.0                 # seconds into the current phase
var _wall_warned := false
var wall_opens := 0                # times it has opened this round
var sent_home := {}                # peer -> times caught on the wrong side when the wall closed

# client-side ghost
var _ghost: MeshInstance3D = null
var _ghost_mat: StandardMaterial3D = null
var _tape_marks: Array = []
var _local_plan := {}
# client-side wall sounds
var _wall_c = null
var _c_left := -1
var _c_open := -1


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -28.0
	title = "DUCT TAPE BRIDGE"
	blurb = "Bridge the drain, get your team and BBQ across first."
	kill_y = -3.0
	time_left = ROUND
	allow_tape = true
	tape_flex_deg = 7.0
	tape_snap_load = 900.0
	tape_snap_time = 0.5
	spawn_center = Vector3(0, 1.3, 6.0)
	cam_offset = Vector3(0, 13, 11)


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


## Team identity (scripts/ui/team_banner.gd): the camera starts turned toward your own BBQ across the drain.
func home_dir(team: int, from: Vector3) -> Vector3:
	return _zone(team) - from


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return Vector3(LANES[t] + ((idx / 2) % 3 - 1) * 1.3, 1.3, 6.0 + (idx / 6) * 1.3)


func _home(t: int) -> Vector3:
	return Vector3(LANES[t] + randf_range(-1.5, 1.5), 1.3, CANAL + 3.0)


func _zone(t: int) -> Vector3:
	return Vector3(LANES[t], 0.0, -CANAL - 5.0)


## Centre x of a team's junk pile: between the wall and its lane.
static func _pile_x(t: int) -> float:
	return signf(LANES[t]) * 2.3


## Which half of the yard a spot is on: 0 = RED (x < 0), 1 = BLUE.
static func side_of(pos: Vector3) -> int:
	return 0 if pos.x < 0.0 else 1


## Wall state for clients, in the wall entity's net_flags: bit 1 = this is the wall, bit 2 = open,
## bits 8+ = whole seconds until it changes. (Bit 0 is the kinematic tint: left alone.)
func _wall_flags() -> void:
	if wall == null or not is_instance_valid(wall):
		return
	var left := ceili(maxf(0.0, (WALL_OPEN if wall_open else WALL_CLOSED) - _wall_t))
	wall.net_flags = 2 | (4 if wall_open else 0) | (left << 8)


func wall_left() -> float:
	return maxf(0.0, (WALL_OPEN if wall_open else WALL_CLOSED) - _wall_t)


func _wall_tick(dt: float) -> void:
	_wall_t += dt
	var left := wall_left()
	if left <= WALL_WARN and not _wall_warned:
		_wall_warned = true
		if wall_open:
			game.announce("WALL CLOSES IN 5", true)
	if left <= 0.0:
		if wall_open:
			_close_wall()
		else:
			_open_wall()
	_wall_flags()
	# Slide it: drops in ~1.3 s, slams back up in ~0.6 s.
	if wall != null and is_instance_valid(wall):
		var want := WALL_DOWN_Y if wall_open else 0.0
		var y: float = wall.global_position.y
		y = move_toward(y, want, dt * (4.0 if wall_open else 9.0))
		wall.global_position = Vector3(0, y, 0)


func _open_wall() -> void:
	wall_open = true
	_wall_t = 0.0
	_wall_warned = false
	wall_opens += 1
	game.announce("WALL DOWN", true)
	for z in [CANAL + 3.0, CANAL + 8.0, -CANAL - 3.0, -CANAL - 8.0]:
		game.fx("poof", Vector3(0, 0.5, z), 1.2)


## Back up. Anyone on the wrong half goes home; anyone standing on the line steps off it first.
func _close_wall() -> void:
	wall_open = false
	_wall_t = 0.0
	_wall_warned = false
	var caught: Array = []
	for p in players():
		var t := int(p.team)
		if t < 0:
			continue
		var s := signf(LANES[t])
		var x: float = p.global_position.x * s   # > 0 = own half
		if x < 0.0:
			caught.append(p.pname)
			sent_home[p.peer_id] = sent_home.get(p.peer_id, 0) + 1
			game.fx("poof", p.global_position, 1.0)
			if p.grab_target != null:
				p._release()
			for q in players():
				if q.grab_target == p:
					q._release()
			respawn(p, _home(t))
		elif x < WALL_CLEAR:
			var gp: Vector3 = p.global_position
			respawn(p, Vector3(s * WALL_CLEAR, maxf(gp.y, 1.0), gp.z) if gp.y > -0.5 else _home(t))
	# Loose junk lying across the line gets pushed off it (to whichever side most of it is on).
	for id in junk:
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e) or _st(e) > 0:
			continue
		var reach: float = absf(e.global_basis.x.x) * (e.data.span as Vector3).x * 0.5 + absf(e.global_basis.z.x) * (e.data.span as Vector3).z * 0.5 + WALL_THICK * 0.5 + 0.05
		var ex: float = e.global_position.x
		if absf(ex) < reach and e.global_position.y > -1.0:
			var sx := signf(ex) if absf(ex) > 0.01 else (1.0 if randf() < 0.5 else -1.0)
			e.global_position = Vector3(sx * (reach + 0.05), e.global_position.y + 0.1, e.global_position.z)
			e.linear_velocity = Vector3.ZERO
	# A grill or cooler on the other team's half goes home too (review 3.4 S6: it was a hostage for a whole
	# wall cycle); one on the line is pushed off it.
	for t in 2:
		for id in [grills[t], coolers[t]]:
			var e = game.entities.get(id)
			if e == null or not is_instance_valid(e):
				continue
			if e.global_position.x * signf(LANES[t]) < 0.0:
				for q in players():
					if q.grab_target == e:
						q._release()
				reset_prop(e, _bbq_home(t, id == coolers[t]))
			elif absf(e.global_position.x) < 0.8:
				e.global_position.x = signf(e.global_position.x if absf(e.global_position.x) > 0.01 else 1.0) * 0.85
	game.announce("WALL UP", true)


## Pre-match SETTINGS (docs/designs/prematch_screen.md 4.2). Only BOTS: the 4:00 clock and the 2:30 flood are
## tuned together (FLOOD_AT, the wall cycle), so there's no ROUND TIME row.
static func settings() -> Array:
	return [{"use": "bots"}]


# ------------------------------------------------------------------ the yard (every peer)

func build_static() -> void:
	wall_in(Vector3(-15, -10, -13), Vector3(15, 0, 13), 55.0)   # hard walls: nobody leaves the map (playtest 2026-11-28)
	var dirt := Color(0.45, 0.35, 0.25)
	Build.box(self, Vector3(30, 1, 10), Vector3(0, -0.5, CANAL + 5), GRASS)
	Build.box(self, Vector3(30, 1, 10), Vector3(0, -0.5, -CANAL - 5), GRASS)
	# Each team's half of the yard is tinted its colour (RED left, BLUE right): paint only, no collider.
	for t in 2:
		var g: Color = GRASS.lerp(TEAM_COLORS[t], 0.2)
		var hx: float = signf(LANES[t]) * 7.5
		for s in [1.0, -1.0]:
			Build.box(self, Vector3(15, 0.01, 10), Vector3(hx, 0.004, s * (CANAL + 5)), g, Vector3.ZERO, false)
	Build.box(self, Vector3(30, 5, 0.4), Vector3(0, -2.5, CANAL - 0.2), dirt)
	Build.box(self, Vector3(30, 5, 0.4), Vector3(0, -2.5, -CANAL + 0.2), dirt)
	Build.box(self, Vector3(30, 0.3, CANAL * 2), Vector3(0, -5, 0), dirt.darkened(0.3))
	for z in [CANAL + 10.0, -CANAL - 10.0]:
		Build.fence_wall(self, Vector3(30, 1.4, 0.2), Vector3(0, 0.7, z))
	for x in [-15.0, 15.0]:
		for s in [1.0, -1.0]:
			Build.fence_wall(self, Vector3(0.2, 1.4, 10), Vector3(x, 0.7, s * (CANAL + 5)))
	# The wall itself is a server entity (it moves); here: the slot it sinks into, painted hazard yellow.
	for s in [1.0, -1.0]:
		Build.box(self, Vector3(WALL_THICK + 0.3, 0.02, 10), Vector3(0, 0.01, s * (CANAL + 5)), Color(0.95, 0.8, 0.1), Vector3.ZERO, false)
	for t in 2:
		var c: Color = TEAM_COLORS[t]
		var zc := _zone(t)
		Build.box(self, Vector3(ZONE_HALF.x * 2, 0.02, ZONE_HALF.z * 2), zc + Vector3(0, 0.01, 0), Color(c.r, c.g, c.b, 0.45), Vector3.ZERO, false)
		Build.board(self, "%s BBQ" % TEAM_NAMES[t], zc + Vector3(0, 0, -2.3), 0.0, 44, Color(1, 1, 1), c.darkened(0.1), 1.1)
		Build.model(self, "furniture/table", zc + Vector3(0, 0, -1.4), Vector3(1.8, 0.8, 0.9))
		Build.model(self, "food/burger", zc + Vector3(-0.4, 0.8, -1.4), Vector3(0.3, 0.2, 0.3))
		Build.model(self, "food/hot-dog", zc + Vector3(0.4, 0.8, -1.4), Vector3(0.3, 0.15, 0.3))
		Build.paint(self, "%s SIDE" % TEAM_NAMES[t], Vector3(signf(LANES[t]) * 7.5, 0.02, CANAL + 7.5), 110, c)
	var n0 := get_child_count()
	Build.surround(self, Vector3(0, 0, 0), Vector2(15, 13.5), 15, "nwe")
	# surround()'s first child is its big decorative ground plane: sink it so it doesn't cover the drain.
	if get_child_count() > n0:
		(get_child(n0) as Node3D).position.y = -5.4


func server_start() -> void:
	for t in 2:
		for dx in STAKE_DX:
			for s in [1.0, -1.0]:
				var d := {"parts": [
					{"size": Vector3(0.6, 0.3, 0.6), "color": Color(0.55, 0.55, 0.6)},
					{"shape": "cyl", "radius": 0.07, "height": 0.7, "offset": Vector3(0.38, 0.4, 0), "color": TEAM_COLORS[t], "nocol": true},
				], "sock": [Vector3(0, 0.15, -0.3 * s)], "team": t}
				_anchor(d, Vector3(LANES[t] + dx, -0.1, s * (CANAL + 0.25)))
		# A thin concrete post in the middle of the lane: it holds the bridge up, but it's too thin to stand on
		# (_mode_rules shoves anyone standing on it into the drain).
		var socks: Array = []
		for dx in STAKE_DX:
			for s in [1.0, -1.0]:
				socks.append(Vector3(dx, 2.5, s * 0.42))   # (where the old 1.2 m pier's were: same plank spans)
		var post = _anchor({"parts": [
			{"size": Vector3(3.8, 5.0, PIER_DEPTH), "color": Color(0.62, 0.62, 0.65)},
			{"size": Vector3(3.8, 0.04, 0.12), "offset": Vector3(0, 2.51, 0), "color": TEAM_COLORS[t], "nocol": true},
		], "sock": socks, "team": t}, Vector3(LANES[t], -2.45, 0))
		posts.append(post)
	for t in 2:
		var px := _pile_x(t)
		var s := signf(LANES[t])
		for i in 4:
			_junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD.darkened(i * 0.06), 14.0, Vector3(px, 0.08, CANAL + 3.6 + i * 0.62))
		for i in 2:
			_junk("Barn door", Vector3(3.0, 0.1, 1.0), Color(0.62, 0.22, 0.18).lightened(i * 0.1), 18.0, Vector3(s * 1.25, 0.07 + i * 0.12, CANAL + 8.0), PI * 0.5)
		_junk("Ladder", Vector3(3.8, 0.1, 0.58), Color(0.75, 0.75, 0.78), 9.0, Vector3(s * 2.75, 0.07, CANAL + 7.9), PI * 0.5)
	var solo := Net.players.size() <= 2
	for t in 2:
		var tn: String = TEAM_NAMES[t].capitalize()
		var ox: float = LANES[t] + signf(LANES[t]) * 2.7   # the outer edge of your half
		var g = furniture("%s grill" % tn, {"parts": [
			{"size": Vector3(1.0, 0.5, 0.6), "offset": Vector3(0, 0.45, 0), "color": BLACK},
			{"size": Vector3(0.9, 0.45, 0.5), "offset": Vector3(0, -0.05, 0), "color": Color(0.25, 0.25, 0.25)},
			{"shape": "sphere", "radius": 0.12, "offset": Vector3(0, 0.78, 0), "color": TEAM_COLORS[t], "nocol": true},
		], "mass": GRILL_SMALL if solo else GRILL_BIG, "value": 0, "fragility": 0.0, "label_h": 1.4}, Vector3(ox, 0.6, CANAL + 5.5))
		grills[t] = g.eid
		var c = furniture("%s cooler" % tn, {"parts": [
			{"size": Vector3(0.8, 0.5, 0.5), "color": TEAM_COLORS[t].lerp(WHITE, 0.3)},
			{"size": Vector3(0.82, 0.08, 0.52), "offset": Vector3(0, 0.27, 0), "color": WHITE, "nocol": true},
		], "mass": 20.0, "value": 0, "fragility": 0.0, "label_h": 0.9}, Vector3(ox, 0.3, CANAL + 7.8))
		coolers[t] = c.eid
	water = game.spawn("kinematic", Vector3(0, WATER_START, 0), {"parts": [
		{"size": Vector3(30, 0.06, CANAL * 2 - 0.1), "color": Color(0.3, 0.5, 0.6, 0.78), "nocol": true},
	]})
	# The wall: one tall slab the length of the yard, from the drain floor up to WALL_H. It sinks into
	# the ground when it opens. Translucent so you can still watch the other team.
	var span := (CANAL + 10.0) * 2.0
	var hy := (WALL_H + 5.0) * 0.5          # half height: from y = -5 (drain floor) to WALL_H
	var parts: Array = [{"size": Vector3(WALL_THICK, WALL_H + 5.0, span), "offset": Vector3(0, hy - 5.0, 0), "color": Color(1.0, 0.6, 0.15, 0.5)}]
	for k in 2:   # team-coloured faces, top rail, and hazard stripes
		var sx := -1.0 if k == 0 else 1.0
		parts.append({"size": Vector3(0.02, 0.5, span), "offset": Vector3(sx * (WALL_THICK * 0.5 + 0.01), WALL_H - 0.3, 0), "color": TEAM_COLORS[k], "nocol": true})
		parts.append({"size": Vector3(0.02, 0.3, span), "offset": Vector3(sx * (WALL_THICK * 0.5 + 0.01), 0.15, 0), "color": TEAM_COLORS[k], "nocol": true})
	parts.append({"size": Vector3(WALL_THICK + 0.1, 0.15, span), "offset": Vector3(0, WALL_H, 0), "color": Color(0.95, 0.8, 0.1), "nocol": true})
	for i in 13:
		parts.append({"size": Vector3(WALL_THICK + 0.06, WALL_H - 0.6, 0.18), "offset": Vector3(0, (WALL_H - 0.6) * 0.5 + 0.3, -span * 0.5 + 1.0 + i * (span - 2.0) / 12.0), "color": Color(0.15, 0.15, 0.15), "nocol": true})
	wall = game.spawn("kinematic", Vector3.ZERO, {"parts": parts, "friction": 0.1})
	_wall_flags()


func _anchor(d: Dictionary, pos: Vector3):
	d["frozen"] = true
	d["nograb"] = true
	d["fragility"] = 0.0
	d["name"] = ""
	d["mass"] = 500.0
	return game.spawn("prop", pos, d)


## Where a team's grill / cooler starts (and goes back to).
func _bbq_home(t: int, cooler: bool) -> Vector3:
	return Vector3(LANES[t] + signf(LANES[t]) * 2.7, 0.3 if cooler else 0.6, CANAL + (7.8 if cooler else 5.5))


## Grill weight for a team of n (review 3.4 S2: it went by the whole match's size).
static func grill_kg(n: int) -> float:
	return GRILL_SMALL if n <= 2 else GRILL_BIG


func _junk(pname: String, span: Vector3, col: Color, mass: float, pos: Vector3, yaw := 0.0):
	var d := {"name": pname, "size": span, "color": col, "mass": mass, "fragility": 0.0, "span": span, "junk": pname}
	if pname == "Ladder":
		d.erase("size")
		d["parts"] = [
			{"size": Vector3(span.x, 0.1, 0.08), "offset": Vector3(0, 0, -0.25), "color": col},
			{"size": Vector3(span.x, 0.1, 0.08), "offset": Vector3(0, 0, 0.25), "color": col},
			{"size": Vector3(span.x - 0.1, 0.06, 0.46), "color": Color(col.r, col.g, col.b, 0.0)},
		]
		for k in 9:
			d["parts"].append({"size": Vector3(0.06, 0.07, 0.5), "offset": Vector3(-1.6 + k * 0.4, 0.02, 0), "color": col, "nocol": true})
	var j = game.spawn("prop", Transform3D(Basis(Vector3.UP, yaw), pos), d)
	junk.append(j.eid)
	return j


# ------------------------------------------------------------------ snapping (shared by server + client ghost)

## Mode state a client can see: prop.state rides in net_flags. Junk: 0 loose, 1 + team = taped down.
static func _st(e) -> int:
	return (int(e.net_flags) >> 8) if e.puppet else int(e.state)


## Every point something can be taped to: stake tops, the piers, the ends of junk that's taped down.
func sockets(skip) -> Array:
	var out: Array = []
	for e in game.entities.values():
		if not is_instance_valid(e) or e == skip or e.get("data") == null:
			continue
		var d: Dictionary = e.data
		if d.has("sock"):
			for o in d.sock:
				out.append({"p": e.global_position + o, "b": e, "junk": false})
		elif d.has("span") and _st(e) > 0:
			var sp: Vector3 = d.span
			for sx in [-1.0, 1.0]:
				out.append({"p": e.to_global(Vector3(sx * (sp.x * 0.5 - 0.2), sp.y * 0.5, 0)), "b": e, "junk": true})
	return out


## Where the held piece would go if you pressed Use now. {} = nowhere to stick it.
## Picks the support nearest to the spot in front of you, then (if one is in range and roughly where
## you're aiming) a second support for the far end: then the piece spans the two, solid.
func plan(pos: Vector3, aim: Vector3, piece) -> Dictionary:
	if piece == null or not is_instance_valid(piece) or not piece.data.has("span"):
		return {}
	var sp: Vector3 = piece.data.span
	var L := sp.x
	var af := Vector3(aim.x, 0, aim.z)
	if af.length() < 0.1:
		return {}
	af = af.normalized()
	var reach := pos + af * 1.4
	var feet := pos.y - 0.85
	var socks := sockets(piece)
	# Centres of pieces already taped down: don't drop a new one on top of them.
	var taken: Array = []
	for e in game.entities.values():
		if is_instance_valid(e) and e != piece and e.get("data") != null and e.data.has("span") and _st(e) > 0:
			taken.append(e.global_position)
	var best := {}
	var best_s := 1e9
	for a in socks:
		var da := Vector2(a.p.x - reach.x, a.p.z - reach.z).length() + (0.3 if a.junk else 0.0)
		if da > 2.0 or absf(a.p.y - feet) > 1.5:
			continue
		var b = null
		var bs := 1e9
		for s in socks:
			if s.b != null and s.b == a.b:
				continue
			var v: Vector3 = s.p - a.p
			var h := Vector2(v.x, v.z).length()
			if h < 0.45 * L or h > L - 0.25 or absf(v.y) > 0.7:
				continue
			var ang := af.angle_to(Vector3(v.x, 0, v.z) / h)
			if ang > deg_to_rad(35.0):
				continue
			if _taken(taken, (a.p + s.p) * 0.5):
				continue
			# prefer straight across the canal: diagonals leave gaps
			var sc := ang + absf(h - (L - 0.5)) * 0.15 + absf(v.x) / h * 0.4 + (0.2 if s.junk else 0.0)
			if sc < bs:
				bs = sc
				b = s
		if b == null and _taken(taken, a.p + af * (L * 0.5 - 0.25)):
			continue
		var total := da + (bs * 0.5 if b != null else 1.2)
		if total < best_s:
			best_s = total
			best = {"a": a, "b": b}
	if best.is_empty():
		return {}
	var a: Dictionary = best.a
	var dir := af
	var center: Vector3 = a.p + af * (L * 0.5 - 0.25)
	if best.b != null:
		dir = (best.b.p - a.p).normalized()
		center = (a.p + best.b.p) * 0.5
	var z := dir.cross(Vector3.UP).normalized()
	var y := z.cross(dir)
	var basis := Basis(dir, y, z)
	center += y * (sp.y * 0.5 + 0.015)
	best["xf"] = Transform3D(basis, center)
	best["solid"] = best.b != null
	return best


static func _taken(taken: Array, c: Vector3) -> bool:
	for t in taken:
		if Vector2(t.x - c.x, t.z - c.z).length() < 0.45 and absf(t.y - c.y) < 0.5:
			return true
	return false


## The thing a player is holding, as every peer sees it (net_flags carries the held id while holding).
func held_of(p):
	if p == null or not is_instance_valid(p) or not (int(p.net_flags) & 1):
		return null
	var e = game.entities.get(int(p.net_flags) >> 8)
	return e if e != null and is_instance_valid(e) else null


# ------------------------------------------------------------------ Use while holding (server)

## Grab overhaul hook: bridge pieces use this mode's own snap ghost (Use), not the generic place ghost.
func place_plan(_p, t):
	return {} if t.get("data") != null and t.data.has("span") else null


## Called by player.gd when a player presses Use while holding something. true = handled.
func on_use_held(p, t) -> bool:
	if t.get("data") == null or not t.data.has("span"):
		return true   # grills and coolers don't get taped to things here
	if _st(t) > 0 or int(t.get_meta("taped", 0)) > 0:
		var own := _st(t) == 1 + int(p.team)
		game.untape(t, p.peer_id)
		t.state = 0
		if own:
			self_rips[p.peer_id] = self_rips.get(p.peer_id, 0) + 1
		return true
	var pl := plan(p.global_position, p.aim_flat, t)
	if pl.is_empty():
		return true
	place(t, pl, p.peer_id, int(p.team))
	return true


## Put a piece where the plan says and tape it to everything it rests on.
func place(t, pl: Dictionary, by: int, team: int) -> int:
	for q in players():
		if q.grab_target == t:
			q._release()
			q.grab_lock = true
	t.global_transform = pl.xf
	t.linear_velocity = Vector3.ZERO
	t.angular_velocity = Vector3.ZERO
	t.last_v = Vector3.ZERO
	var bodies: Array = []
	var sq := PhysicsShapeQueryParameters3D.new()
	var box := BoxShape3D.new()
	box.size = (t.data.span as Vector3) + Vector3(0.1, 0.12, 0.06)
	sq.shape = box
	sq.transform = pl.xf
	sq.exclude = [t.get_rid()]
	for h in get_world_3d().direct_space_state.intersect_shape(sq, 32):
		var c = h["collider"]
		if c == null or bodies.has(c):
			continue
		if c is RigidBody3D and c.get("data") != null and (c.data.has("sock") or (c.data.has("span") and _st(c) > 0)):
			bodies.append(c)
	for s in [pl.a, pl.b]:
		if s != null and s.b != null and not bodies.has(s.b):
			bodies.append(s.b)
	var n := 0
	for b in bodies:
		game.tape(t, b, by)
		n += 1
	t.state = 1 + team
	if by != 0:
		placed_by[by] = placed_by.get(by, 0) + 1
	return n


# ------------------------------------------------------------------ ghost preview (client, your own player)

func _process(_dt: float) -> void:
	if Net.dedicated or game == null:
		return
	var me = game.players_by_peer.get(Net.my_id())
	var t = held_of(me)
	_local_plan = {}
	if t != null and t.get("data") != null and t.data.has("span") and _st(t) == 0:
		var aim: Vector3 = game.rig.aim() if game.rig != null else me.aim_flat
		_local_plan = plan(Interp.drawn_pos(me), aim, t)   # the ghost sits by the drawn body
	_show_ghost(t)
	_wall_sounds()


## Clients hear the wall: a tick each second of the last 5 before it moves, a thud when it drops,
## a slam when it comes back up. State comes from the wall entity's net_flags (see _wall_flags).
func _wall_sounds() -> void:
	if _wall_c == null or not is_instance_valid(_wall_c):
		_wall_c = null
		for e in game.entities.values():
			if is_instance_valid(e) and e is AnimatableBody3D and (int(e.net_flags) & 2):
				_wall_c = e
				break
		if _wall_c == null:
			return
	var fl := int(_wall_c.net_flags)
	var open := 1 if fl & 4 else 0
	var left := fl >> 8
	if _c_open >= 0 and open != _c_open:
		Audio.ui("impact_heavy", 1.0)
		Audio.ui("boom" if open == 0 else "jingle", 0.5)
	elif _c_left >= 0 and left != _c_left and left >= 1 and left <= int(WALL_WARN):
		Audio.ui("click", 1.0)
	_c_open = open
	_c_left = left


## Grill / cooler entity id. The server knows them; a client finds them by name once.
func _bbq_id(ids: Array, what: String, t: int) -> int:
	if ids[t] < 0 or not game.entities.has(ids[t]):
		var want := "%s %s" % [TEAM_NAMES[t].capitalize(), what]
		for id in game.entities:
			var e = game.entities[id]
			if is_instance_valid(e) and str(e.get("pname")) == want:
				ids[t] = id
				break
	return ids[t]


func _wall_is_open() -> bool:
	return _wall_c != null and is_instance_valid(_wall_c) and (int(_wall_c.net_flags) & 4) != 0


func _show_ghost(t) -> void:
	if _ghost == null:
		_ghost = MeshInstance3D.new()
		_ghost.mesh = BoxMesh.new()
		_ghost_mat = StandardMaterial3D.new()
		_ghost_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		_ghost_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_ghost.material_override = _ghost_mat
		_ghost.top_level = true
		add_child(_ghost)
		for i in 2:
			var m := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.3, 0.05, 0.55)
			m.mesh = bm
			m.material_override = Build.mat(Color(0.85, 0.85, 0.88))
			m.top_level = true
			add_child(m)
			_tape_marks.append(m)
	var on := not _local_plan.is_empty()
	_ghost.visible = on
	for m in _tape_marks:
		m.visible = false
	if not on:
		return
	(_ghost.mesh as BoxMesh).size = (t.data.span as Vector3) + Vector3(0.02, 0.02, 0.02)
	_ghost.global_transform = _local_plan.xf
	_ghost_mat.albedo_color = Color(0.3, 1.0, 0.45, 0.42) if _local_plan.solid else Color(1.0, 0.8, 0.15, 0.42)
	var ends: Array = [_local_plan.a, _local_plan.b]
	for i in 2:
		if ends[i] != null:
			_tape_marks[i].visible = true
			_tape_marks[i].global_transform = Transform3D(_local_plan.xf.basis, ends[i].p + _local_plan.xf.basis.y * 0.15)


func prompt_for(p) -> String:
	var t = held_of(p)
	var team := int(p.team)
	if t == null:
		if team < 0:
			return ""
		if side_of(p.global_position) != team:
			return "WRONG SIDE"
		if p.global_position.z < -CANAL - 0.3:
			if not _in_zone(_bbq_id(grills, "grill", team), team) or not _in_zone(_bbq_id(coolers, "cooler", team), team):
				return "need GRILL + COOLER"
			return "wait for team"
		return ""
	if t.get("data") == null or not t.data.has("span"):
		if t.eid in grills or t.eid in coolers:
			return "carry to BBQ"
		return ""
	var st := _st(t)
	if st > 0:
		return ("{use} rip tape (YOURS)" if st == 1 + int(p.team) else "{use} rip tape") + "    {slap} chuck"
	if _local_plan.is_empty():
		return ""
	if _local_plan.solid:
		return "{use} tape (solid)"
	return "{use} tape (one end)"


# ------------------------------------------------------------------ round

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	_wall_tick(dt)
	_lab_tick(dt)
	# The storm drain fills up. Slowly, then not slowly.
	var k := clampf(_t / ROUND, 0.0, 1.0)
	var kf := FLOOD_AT / ROUND
	water_y = lerpf(WATER_START, -0.25, k / kf) if k < kf else lerpf(-0.25, 0.14, (k - kf) / (1.0 - kf))
	if water:
		water.global_position = Vector3(0, water_y, 0)
	if not _flood_said and k >= kf:
		_flood_said = true
		game.announce("FLASH FLOOD", true)
	_mode_rules()
	# The neighbor keeps throwing junk over the fence onto the pile.
	_junk_t -= dt
	if _junk_t <= 0.0:
		_junk_t = 35.0
		for t in 2:
			var j = _junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD.darkened(randf() * 0.3), 14.0, Vector3(_pile_x(t) + randf_range(-0.4, 0.4), 3.0, CANAL + 6.0))
			j.linear_velocity = Vector3(0, 0, -1)
	# Junk: loose in the drain = swept away; taped but under water = soggy, the tape lets go.
	for id in junk.duplicate():
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e):
			junk.erase(id)
			continue
		if e.state > 0 and int(e.get_meta("taped", 0)) == 0:
			e.state = 0
		var in_canal: bool = absf(e.global_position.z) < CANAL - 0.1
		if e.state == 0 and in_canal and e.global_position.y < water_y + 0.05:
			_wet[id] = _wet.get(id, 0.0) + dt
			if _wet[id] > 1.0:
				lost += 1
				junk.erase(id)
				game.fx("splash", Vector3(e.global_position.x, water_y, e.global_position.z), 0.8)
				game.untape(e)
				game.despawn(id)
			continue
		_wet.erase(id)
		if e.state > 0 and e.global_position.y < water_y + 0.03:
			_sog[id] = _sog.get(id, 0.0) + dt
			if _sog[id] > 2.5:
				_sog.erase(id)
				game.untape(e)
				e.state = 0
		else:
			_sog.erase(id)
	# People and BBQ stuff in the water
	for p in players():
		if absf(p.global_position.z) < CANAL - 0.2 and p.global_position.y < water_y + 0.4:
			on_player_fell(p)
	for t in 2:
		for id in [grills[t], coolers[t]]:
			var e = game.entities.get(id)
			if e != null and is_instance_valid(e) and absf(e.global_position.z) < CANAL - 0.2 and e.global_position.y < water_y + 0.15:
				on_prop_fell(e)
	# Score
	for t in 2:
		across[t] = 0
		var team := team_players(t)
		for p in team:
			if _is_across(p):
				across[t] += 1
		if winner < 0 and not team.is_empty() and across[t] == team.size() and _in_zone(grills[t], t) and _in_zone(coolers[t], t):
			winner = t
			game.announce("%s TEAM IS EATING!" % TEAM_NAMES[t], true)


func _is_across(p) -> bool:
	return p.global_position.z < -CANAL - 0.3 and p.global_position.y > -0.5


func _in_zone(id: int, t: int) -> bool:
	var e = game.entities.get(id)
	if e == null or not is_instance_valid(e):
		return false
	var d: Vector3 = e.global_position - _zone(t)
	return absf(d.x) < ZONE_HALF.x and absf(d.z) < ZONE_HALF.z and e.global_position.y > -0.5


## Timeout score (review 3.4 S3): the SHARE of the team across (0..1), + 0.5 each for the grill and the
## cooler at the BBQ. Heads used to count, so the bigger team won uneven matches.
func _points(t: int) -> float:
	var n := team_players(t).size()
	var share := float(across[t]) / n if n > 0 else 0.0
	return share + (0.5 if _in_zone(grills[t], t) else 0.0) + (0.5 if _in_zone(coolers[t], t) else 0.0)


var _rules_t := 0.0


## Is this spot over (or on) a piece of junk somebody taped down? (with a little margin: seams count)
func _over_deck(pos: Vector3) -> bool:
	for id in junk:
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e) or _st(e) == 0:
			continue
		var l: Vector3 = e.global_transform.affine_inverse() * pos
		var sp: Vector3 = e.data.span
		if absf(l.x) < sp.x * 0.5 + 0.35 and absf(l.z) < sp.z * 0.5 + 0.35 and l.y > -0.5 and l.y < 2.2:
			return true
	return false

var posts: Array = []               # the two mid-drain posts (server)
var _held_bbq := {}                # grill/cooler id -> true while somebody holds it


## Every tick: no jumping the drain, no standing on the post, team-sized grills, and no throwing the grill or
## cooler (a throw just drops it).
func _mode_rules() -> void:
	var space := get_world_3d().direct_space_state
	for p in players():
		var pp: Vector3 = p.global_position
		# Over open water with nothing under you (a jump across, a running leap): your forward speed is capped
		# and you drop in. Over the deck (taped junk), the banks or the post, nothing happens.
		if absf(pp.z) < CANAL - 0.25 and pp.y > -0.4 and p.vehicle == null and p.grab_target == null and p._ground() == null:
			var dq := PhysicsRayQueryParameters3D.create(pp, pp + Vector3.DOWN * 3.0)
			dq.exclude = [p.get_rid()]
			dq.collision_mask = 1
			var under := space.intersect_ray(dq)
			var deck: bool = _over_deck(pp) or (not under.is_empty() and (under.collider is RigidBody3D) and not under.collider.has_meta("is_player"))
			if not deck:
				var hv := Vector3(p.linear_velocity.x, 0, p.linear_velocity.z)
				if hv.length() > OPEN_MAX_V:
					var keep := hv.normalized() * OPEN_MAX_V
					p.linear_velocity = Vector3(keep.x, p.linear_velocity.y, keep.z)
				p.apply_central_force(Vector3.DOWN * 9.8 * p.mass)   # (and it drops twice as fast)
		# standing on a post (not on a plank over it): too thin, you slip off into the drain
		if absf(pp.z) < 0.6 and pp.y > -0.6 and pp.y < 1.6:
			var q := PhysicsRayQueryParameters3D.create(pp, pp + Vector3.DOWN * 1.4)
			q.exclude = [p.get_rid()]
			q.collision_mask = 1
			var hit := space.intersect_ray(q)
			if not hit.is_empty() and posts.has(hit.collider) and not _over_deck(pp):
				var side := signf(pp.z) if absf(pp.z) > 0.02 else (1.0 if randf() < 0.5 else -1.0)
				p.apply_central_impulse(Vector3(0, -1.0, side * 3.5) * p.mass)
				p.knock(0.6)
	for t in 2:
		for id in [grills[t], coolers[t]]:
			var e = game.entities.get(id)
			if e == null or not is_instance_valid(e):
				continue
			var held := int(e.get_meta("grabbers", 0)) > 0
			if not held and _held_bbq.has(id):
				# just let go: whatever speed a throw gave it, it only drops (review 3.4 N1)
				e.linear_velocity = Vector3(0, minf(e.linear_velocity.y, 0.0), 0)
			if held:
				_held_bbq[id] = true
			else:
				_held_bbq.erase(id)
	_rules_t -= get_physics_process_delta_time()
	if _rules_t <= 0.0:
		_rules_t = 1.0
		for t in 2:
			var g = game.entities.get(grills[t])
			var kg := grill_kg(team_players(t).size())
			if g != null and is_instance_valid(g) and absf(g.mass - kg) > 0.1:
				g.mass = kg


func on_player_fell(p) -> void:
	game.fx("splash", Vector3(p.global_position.x, water_y, p.global_position.z), 1.2)
	dunks[p.peer_id] = dunks.get(p.peer_id, 0) + 1
	respawn(p, _home(maxi(0, int(p.team))))


func on_prop_fell(prop) -> void:
	for t in 2:
		if prop.eid == grills[t] or prop.eid == coolers[t]:
			game.untape(prop)
			for q in players():
				if q.grab_target == prop:
					q._release()
			reset_prop(prop, Vector3(LANES[t] + randf_range(-1, 1), 0.8, CANAL + 6.0))
			game.fx("splash", Vector3(prop.global_position.x, water_y, prop.global_position.z), 0.8)
			return
	if junk.has(prop.eid):
		lost += 1
		junk.erase(prop.eid)
		game.untape(prop)
	super.on_prop_fell(prop)


func on_untape(a, by: int) -> void:
	var st := int(a.state)
	var tn := ""
	if st > 0:
		tn = TEAM_NAMES[st - 1] + "'s "
	if st > 0 and game.players_by_peer.has(by) and int(game.players_by_peer[by].team) != st - 1:
		rips[by] = rips.get(by, 0) + 1


func on_tape_snap(_a, _b) -> void:
	snaps += 1


func is_over() -> bool:
	if Net.lab in ["bridge_1v1", "bridge_3v3", "bridge_bots"]:
		_lab_sim_end()
	return time_left == 0.0 or winner >= 0


## Owner HUD rule: the clock, one chip (the wall and who's across), the wall's last 5 s in the centre.
func hud() -> Dictionary:
	var left := wall_left()
	var center := ""
	if left <= WALL_WARN:
		center = ("WALL UP IN %d" if wall_open else "WALL DOWN IN %d") % ceili(left)
	var chips: Array = [("WALL DOWN %d" if wall_open else "WALL UP %d") % ceili(left)]
	for t in 2:
		var bbq := (1 if _in_zone(grills[t], t) else 0) + (1 if _in_zone(coolers[t], t) else 0)
		chips.append("%s %d/%d%s" % [TEAM_NAMES[t], across[t], team_players(t).size(), " +BBQ" if bbq == 2 else (" +½" if bbq == 1 else "")])
	return {"title": title, "timer": time_left, "lines": [], "center": center, "chips": "  ·  ".join(PackedStringArray(chips))}


func results_text() -> String:
	var lines: Array = ["DUCT TAPE BRIDGE", ""]
	var w := winner
	if w < 0:
		var p0 := _points(0)
		var p1 := _points(1)
		w = 0 if p0 > p1 + 0.001 else (1 if p1 > p0 + 0.001 else -1)
		lines.append("Time! RED %.1f - %.1f BLUE (share of the team across + half a point each for the grill and cooler)" % [p0, p1])
	else:
		lines.append("%s TEAM got everyone and the BBQ across with %ds to spare!" % [TEAM_NAMES[w], int(time_left)])
	if w >= 0:
		lines.append("%s WINS. The other team eats chips. Just chips." % TEAM_NAMES[w])
		note_all(team_ids(w), "Bridge winners")
	else:
		lines.append("A draw. Everyone eats chips.")
	lines.append("Tape snapped %d times, %d pieces of junk swept away. The wall dropped %d times." % [snaps, lost, wall_opens])
	lines.append("")
	award(lines, placed_by, "Master builder: %s (%d pieces taped)")
	award(lines, rips, "Saboteur: %s (ripped %d of theirs)")
	award(lines, self_rips, "Own goal: %s (ripped %d of their own team's)", "shame")
	award(lines, dunks, "Swimmer: %s (fell in %d times)", "shame")
	award(lines, sent_home, "Left behind enemy lines: %s (sent home %d times)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ labs (headless)
## bridge / bridge_cantilever / bridge_idle: a pre-built span, walk on it (tape holds / snaps / stays put).
## bridge_place: carry a plank to the bank, Use = it snaps stake->pier; a second one pier->far bank; walk over.
## bridge_1v1 / bridge_3v3: dummy bots play a whole round (fetch junk, build, carry the BBQ across).
## bridge_wall: the wall is up; RED runs and jumps at it and never gets onto BLUE's half.
## bridge_wall_open: 2 s before it drops: it drops on time, sinks into the ground, RED walks across.
## bridge_wall_home: 3 s before it closes, RED is on BLUE's half holding a plank, a BLUE bot stands on
##   the line, a RED bot stays home: RED is sent home (and lets go), BLUE gets nudged off the line, the
##   wall is back up and RED can't get through it again.

var _lab_planks: Array = []
var _lt := 0.0
var _lab_step := 0
var _bots := {}   # peer -> brain dict


func on_player_spawned(p) -> void:
	if p.peer_id != 1 or not Net.lab.begins_with("bridge"):
		return
	_junk_t = 1e9
	teams[1] = 0
	p.team = 0
	var lab := Net.lab
	if lab in ["bridge", "bridge_cantilever", "bridge_idle"]:
		var x: float = LANES[0]
		var near = _stake_at(Vector3(x, 0, CANAL + 0.25))
		var far = _stake_at(Vector3(x, 0, -CANAL - 0.25))
		var p1 = _junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD, 14.0, Vector3(x, 3, 8))
		_lab_planks.append(p1)
		if lab == "bridge_cantilever":
			# One plank taped only at the bank, sticking out over the water.
			var pl := plan(Vector3(x, 0.95, CANAL + 1.2), Vector3(0, 0, -1), p1)
			pl.b = null
			var dir := Vector3(0, 0, -1)
			var z := dir.cross(Vector3.UP)
			pl.xf = Transform3D(Basis(dir, z.cross(dir), z), near.global_position + near.data.sock[0] + dir * 1.45 + Vector3.UP * 0.075)
			place(p1, pl, 0, 0)
		else:
			place(p1, plan(Vector3(x, 0.95, CANAL + 1.2), Vector3(0, 0, -1), p1), 0, 0)
			var p2 = _junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD, 14.0, Vector3(x, 3, 9))
			_lab_planks.append(p2)
			place(p2, plan(Vector3(x, 0.95, 1.0), Vector3(0, 0, -1), p2), 0, 0)
		lab_m["tapes"] = game.tape_joints().size()
		lab_m["far_ok"] = far != null
		respawn(p, Vector3(x, 1.3, CANAL + 2.5))
		if lab == "bridge_idle":
			lab_run([[6.0, Vector2.ZERO, 0, "idle"]])
		else:
			lab_run([[0.5, Vector2.ZERO, 0, "idle"], [4.0, Vector2(0, -0.6), 0, "walk"], [1.5, Vector2.ZERO, 0, "stand"]])
	elif lab == "bridge_place":
		respawn(p, Vector3(LANES[0], 1.3, CANAL + 1.6))
	elif lab == "bridge_wall":
		respawn(p, Vector3(-2.0, 1.3, CANAL + 4.5))
	elif lab == "bridge_wall_open":
		_wall_t = WALL_CLOSED - 2.0
		respawn(p, Vector3(-2.0, 1.3, CANAL + 4.5))
	elif lab == "bridge_wall_home":
		_wall_t = WALL_OPEN - 3.0
		wall_open = true
		wall.global_position = Vector3(0, WALL_DOWN_Y, 0)
		respawn(p, Vector3(3.0, 1.3, CANAL + 1.8))
		_lab_planks.append(_junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD, 14.0, p.global_position + Vector3(0, -0.6, -0.9), 0.4))
		for i in 2:
			var pid := 900 + i
			var bt := 1 - i   # Bot0 BLUE on the line, Bot1 RED at home
			teams[pid] = bt
			var at := Vector3(0.3, 1.3, CANAL + 6.0) if bt == 1 else Vector3(-3.0, 1.3, CANAL + 6.0)
			game.spawn("player", at, {"peer": pid, "name": "Bot%d" % i, "color": Color.GRAY, "team": bt, "hat": TEAM_COLORS[bt]})
	elif lab == "bridge_1v1" or lab == "bridge_3v3" or lab == "bridge_bots":
		time_left = ROUND
		var n := 1 if lab == "bridge_1v1" else 3
		_bots[1] = {"i": 0}
		for i in n * 2 - 1:
			var pid := 900 + i
			var t := 1 if i % 2 == 0 else 0
			teams[pid] = t
			var d = game.spawn("player", spawn_point(pid, i + 1), {"peer": pid, "name": "Bot%d" % i, "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]})
			_bots[pid] = {"i": team_ids(t).size() - 1}
		for t in 2:
			var g = game.entities.get(grills[t])
			g.mass = 30.0 if n == 1 else 55.0


func _stake_at(pos: Vector3):
	for e in game.entities.values():
		if is_instance_valid(e) and e.get("data") != null and e.data.has("sock") and Vector2(e.global_position.x - pos.x, e.global_position.z - pos.z).length() < 0.3:
			return e
	return null


func _lab_tick(dt: float) -> void:
	if not Net.lab.begins_with("bridge"):
		return
	_lt += dt
	match Net.lab:
		"bridge_place":
			_lab_place(dt)
		"bridge_1v1", "bridge_3v3", "bridge_bots":
			_lab_sim(dt)
		"bridge_wall", "bridge_wall_open", "bridge_wall_home":
			_lab_wall(dt)
		"bridge_rules":
			_lab_rules()
		_:
			_lab_measure(dt)


## bridge_rules (review 3.4): a player dropped on the mid-drain post falls through into the drain; a jump
## sprinting off the bank to jump it lands you in the drain; a thrown cooler only drops; a team of 2 gets the 30 kg grill; the wall closing
## sends a stolen grill home; the timeout score is the share across.
var _rd = null


func _lab_rules() -> void:
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	if _rd == null:
		teams[950] = 0
		_rd = game.spawn("player", Vector3(LANES[0] + 1.5, 1.3, CANAL + 6.0), {"peer": 950, "name": "Jumper", "color": Color.GRAY, "team": 0, "hat": TEAM_COLORS[0]})
		respawn(me, Vector3(LANES[0], 1.2, 0.0))   # standing on top of RED's post
		_rd.global_position = Vector3(LANES[0] + 1.5, 1.0, CANAL + 3.5)
		return
	# the jumper sprints at the drain from 3.5 m back and jumps at the edge: lands in the drain
	var jz: float = _rd.global_position.z
	game.inputs[950] = {"m": Vector2(0, -1), "a": Vector3(0, 0, -1), "b": 16 | (1 if jz < CANAL + 0.4 and jz > CANAL - 0.2 else 0)}
	lab_m["jump_min_z"] = minf(float(lab_m.get("jump_min_z", 99.0)), jz if _rd.global_position.y > -0.5 else 99.0)
	lab_m["jumper_dunked"] = int(dunks.get(950, 0)) > 0
	if _lt > 1.2 and not lab_m.has("post_fell"):
		lab_m["post_fell"] = int(dunks.get(1, 0)) > 0 or me.global_position.y < -0.5 or me.global_position.z > CANAL
	var c = game.entities.get(coolers[0])
	if _lt > 0.5 and _lt < 0.55:
		c.set_meta("grabbers", 1)   # (as if held for a moment...)
	elif _lt >= 0.55 and not lab_m.has("_thrown"):
		lab_m["_thrown"] = true
		c.set_meta("grabbers", 0)   # (...then thrown hard across the drain)
		c.linear_velocity = Vector3(0, 3.0, -9.0)
	elif lab_m.has("_thrown") and not lab_m.has("cooler_v_after"):
		lab_m["cooler_v_after"] = Vector2(c.linear_velocity.x, c.linear_velocity.z).length()
	if _lt > 1.5 and not lab_m.has("grill_kg"):
		lab_m["grill_kg"] = game.entities[grills[0]].mass
		var g = game.entities[grills[0]]
		g.global_position = Vector3(5.0, 0.6, CANAL + 5.0)   # on BLUE's half
		_close_wall()
		lab_m["grill_home_x"] = g.global_position.x
	if _lt > 2.6:
		across[0] = 1
		lab_m["points_half_across"] = _points(0)
		lab_m["ok"] = bool(lab_m["post_fell"]) and bool(lab_m["jumper_dunked"]) and float(lab_m["jump_min_z"]) > -CANAL \
			and float(lab_m["cooler_v_after"]) < 0.5 and absf(float(lab_m["grill_kg"]) - GRILL_SMALL) < 0.1 \
			and float(lab_m["grill_home_x"]) < 0.0 and absf(float(lab_m["points_half_across"]) - 0.5) < 0.01
		lab_report()


func _lab_measure(dt: float) -> void:
	var ph := lab_tick(dt)
	if ph == "":
		return
	var me = game.players_by_peer.get(1)
	lab_m["snaps"] = snaps
	for jt in game.tape_joints():
		lab_m["max_load"] = maxf(lab_m.get("max_load", 0.0), float(jt.get_meta("load", 0.0)))
	if me:
		lab_m["min_z"] = minf(lab_m.get("min_z", 99.0), me.global_position.z)
		lab_m["fell"] = lab_m.get("fell", false) or dunks.size() > 0
	for i in _lab_planks.size():
		var pl = _lab_planks[i]
		if is_instance_valid(pl):
			var k := "plank%d_max_tilt" % i
			lab_m[k] = maxf(lab_m.get(k, 0.0), rad_to_deg(pl.global_basis.y.angle_to(Vector3.UP)))
			lab_m["plank%d_min_y" % i] = minf(lab_m.get("plank%d_min_y" % i, 9.0), pl.global_position.y)


## Snapping placement, as a player would do it: grab a plank lying at your feet, aim over the canal, Use.
func _lab_place(_dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	var x: float = LANES[0]
	# First piece: aimed a bit off-axis on purpose (it should still snap straight). Second: from the pier.
	var aim := Vector3(0.25, -0.3, -1).normalized() if _lab_step < 4 else Vector3(0.05, -0.3, -1).normalized()
	var inp := {"m": Vector2.ZERO, "a": aim, "b": 0}
	match _lab_step:
		0:
			if _lt > 0.5:
				_lab_planks.append(_junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD, 14.0, me.global_position + Vector3(0, -0.6, -0.9), 0.4))
				_lab_step = 1
				_lt = 0
		1, 4:
			inp.b = 2
			if _lt > 1.0:
				lab_m["held%d" % (_lab_step / 3)] = me.grab_target == _lab_planks[-1]
				lab_m["ghost%d_solid" % (_lab_step / 3)] = plan(me.global_position, aim, me.grab_target).get("solid", false)
				_lab_step += 1
				_lt = 0
		2, 5:
			inp.b = 2 | 8
			_lab_step += 1
			_lt = 0
		3:
			var pl = _lab_planks[0]
			lab_m["p0_tapes"] = int(pl.get_meta("taped", 0))
			lab_m["p0_z"] = pl.global_position.z
			lab_m["p0_x_off"] = pl.global_position.x - x
			lab_m["p0_yaw_err"] = rad_to_deg(pl.global_basis.x.angle_to(Vector3(0, 0, -1)))
			lab_m["p0_released"] = me.grab_target == null
			# walk out onto it, to the pier
			inp.m = Vector2(0, -0.6)
			if me.global_position.z < 1.0:
				respawn(me, Vector3(x, me.global_position.y, me.global_position.z))
				_lab_planks.append(_junk("Plank", Vector3(3.4, 0.12, 0.5), WOOD, 14.0, me.global_position + Vector3(0, -0.6, -0.9), 0.0))
				_lab_step = 4
				_lt = 0
			elif _lt > 6.0:
				_lab_done()
		6:
			if _lt > 0.2 and lab_m.get("p1_tapes", -1) < 0:
				var pl = _lab_planks[1]
				lab_m["p1_tapes"] = int(pl.get_meta("taped", 0))
				lab_m["p1_z"] = pl.global_position.z
				lab_m["p1_x_off"] = pl.global_position.x - x
				lab_m["p1_yaw_err"] = rad_to_deg(pl.global_basis.x.angle_to(Vector3(0, 0, -1)))
			if dunks.size() > 0 and not lab_m.has("fell_at"):
				lab_m["fell_at"] = str(me.global_position)
			inp.m = Vector2(0, -0.6)
			lab_m["max_x_drift"] = maxf(lab_m.get("max_x_drift", 0.0), absf(me.global_position.x - x))
			lab_m["min_z"] = minf(lab_m.get("min_z", 99.0), me.global_position.z)
			if me.global_position.z < -CANAL - 1.0 or _lt > 5.0:
				_lab_done()
	game.inputs[1] = inp


func _lab_wall(_dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null:
		return
	var inp := {"m": Vector2.ZERO, "a": Vector3(1, -0.2, 0).normalized(), "b": 0}
	var mx: float = me.global_position.x
	match Net.lab:
		"bridge_wall":
			# Run at it, jumping, for 5 s.
			inp.m = Vector2(1, 0)
			inp.b = 1 if fmod(_lt, 0.8) < 0.4 else 0
			lab_m["max_x"] = maxf(lab_m.get("max_x", -99.0), mx)
			lab_m["open"] = wall_open
			lab_m["wall_y"] = wall.global_position.y
			if _lt > 5.0:
				_lab_done()
		"bridge_wall_open":
			if wall_open and not lab_m.has("opened_at"):
				lab_m["opened_at"] = _lt
			if lab_m.has("opened_at"):
				inp.m = Vector2(1, 0)
				lab_m["max_x"] = maxf(lab_m.get("max_x", -99.0), mx)
				if _lt > lab_m.opened_at + 1.5 and not lab_m.has("wall_y_1_5s"):
					lab_m["wall_y_1_5s"] = wall.global_position.y
					lab_m["flags_left_s"] = wall.net_flags >> 8
			if _lt > 7.0:
				_lab_done()
		"bridge_wall_home":
			var b0 = game.players_by_peer.get(900)
			var b1 = game.players_by_peer.get(901)
			if not wall_open and not lab_m.has("closed_at"):
				lab_m["closed_at"] = _lt
			if not lab_m.has("closed_at"):
				inp.b = 2   # holding the plank on BLUE's half
				lab_m["me_holding"] = me.grab_target != null
			else:
				var since: float = _lt - lab_m.closed_at
				if not lab_m.has("me_x"):
					lab_m["me_x"] = mx
					lab_m["me_z"] = me.global_position.z
					lab_m["me_holding_after"] = me.grab_target != null
					lab_m["blue_bot_x"] = b0.global_position.x
					lab_m["red_bot_x"] = b1.global_position.x
					lab_m["sent_home"] = sent_home.size()
				elif since > 1.0:
					# Back to the wall: try to get through again.
					inp.m = Vector2(1, 0)
					inp.b = 1 if fmod(_lt, 0.8) < 0.4 else 0
					lab_m["max_x_after"] = maxf(lab_m.get("max_x_after", -99.0), mx)
					if not lab_m.has("wall_y_after"):
						lab_m["wall_y_after"] = wall.global_position.y
				if since > 6.0:
					_lab_done()
			if _lt > 12.0:
				_lab_done()
	game.inputs[1] = inp


func _lab_done() -> void:
	lab_m["snaps"] = snaps
	lab_m["fell"] = dunks.size() > 0
	lab_m["joints"] = game.tape_joints().size()
	lab_report()


# ---- bot round: every player is a simple bot. Fetch, build, then haul the BBQ over.

const SLOTS := [[0.0, 1], [0.0, -1], [1.2, 1], [1.2, -1], [-1.2, 1], [-1.2, -1]]


func _slot_filled(t: int, s: Array) -> bool:
	var want := Vector3(LANES[t] + s[0], 0.1, s[1] * (CANAL * 0.5 + 0.05))
	for id in junk:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and _st(e) > 0 and Vector2(e.global_position.x - want.x, e.global_position.z - want.z).length() < 0.6:
			return true
	return false


func _lab_sim(dt: float) -> void:
	for t in 2:
		var need := 2 if team_players(t).size() == 1 else 4
		var built := 0
		for i in need:
			if _slot_filled(t, SLOTS[i]):
				built += 1
		var key := "t%d_built_at" % t
		if built >= need and not lab_m.has(key):
			lab_m[key] = _t
	for pid in _bots:
		var p = game.players_by_peer.get(pid)
		if p != null and is_instance_valid(p):
			game.inputs[pid] = bot_input(pid, _t) if Net.lab == "bridge_bots" else _bot_think(p, _bots[pid], dt)
			if OS.has_environment("BRIDGE_DEBUG") and Engine.get_physics_frames() % 120 == 0:
				var h = p.grab_target
				print("t=%.0f pid=%d team=%d pos=%s held=%s in=%s" % [_t, pid, p.team, str(p.global_position.snapped(Vector3.ONE * 0.1)),
					str(h.data.get("name", "?")) if h != null and h.get("data") != null else "-", str(game.inputs[pid])])
	_lab_sim_end()


func _lab_sim_end() -> void:
	if winner >= 0 or time_left == 0.0 or _t > ROUND - 0.1:
		lab_m["winner"] = winner
		lab_m["time"] = _t
		for t in 2:
			lab_m["t%d_points" % t] = _points(t)
			lab_m["t%d_across" % t] = across[t]
			var n := 0
			for id in junk:
				var e = game.entities.get(id)
				if e != null and is_instance_valid(e) and _st(e) == 1 + t:
					n += 1
			lab_m["t%d_placed" % t] = n
		lab_m["snaps"] = snaps
		lab_m["lost"] = lost
		var falls := 0
		for k in dunks:
			falls += dunks[k]
		lab_m["falls"] = falls
		if OS.has_environment("BRIDGE_DEBUG"):
			for id in junk:
				var e = game.entities.get(id)
				if e != null and is_instance_valid(e) and _st(e) > 0:
					print("placed team=%d %s at %s rot %s" % [_st(e) - 1, str(e.data.get("name", "?")), str(e.global_position.snapped(Vector3.ONE * 0.1)), str(e.global_rotation_degrees.snapped(Vector3.ONE))])
		if Net.lab == "bridge_bots":
			# networked-bot brain (bot_input): both teams build, someone gets across, and a team wins outright
			lab_m["rips"] = _lab_rips
			lab_m["ok"] = winner >= 0 and lab_m.has("t0_built_at") and lab_m.has("t1_built_at") and across[0] + across[1] >= 3
		lab_report()


func _steer(p, to: Vector3) -> Vector2:
	var d: Vector3 = to - p.global_position
	d.y = 0
	if d.length() < 0.15:
		return Vector2.ZERO
	return Vector2(d.x, d.z).normalized() * clampf(d.length() * 1.5, 0.35, 1.0)


## Where one body walks across: the middle of a strip of slots taped on both halves (slot x = c, then
## c +- 1.2). (Lone walkers used c + 0.6, between the two strips: a gap, the planks are 0.5 m wide.)
func _deck_x(t: int, c: float, _need: int) -> float:
	for dx in [0.0, 1.2, -1.2]:
		if _slot_filled(t, [dx, 1]) and _slot_filled(t, [dx, -1]):
			return c + dx
	return c


func _bot_think(p, br: Dictionary, dt: float) -> Dictionary:
	var t := int(p.team)
	var c: float = LANES[t]
	var need := 2 if team_players(t).size() == 1 else 4
	var deck_x := c + (0.6 if need == 4 else 0.0)   # two grill carriers: one on each strip
	var strip_x := _deck_x(t, c, need)               # one walker: the middle of a whole strip
	var held = p.grab_target
	var inp := {"m": Vector2.ZERO, "a": Vector3(0, -0.3, -1).normalized(), "b": 0}
	br["cd"] = maxf(0.0, br.get("cd", 0.0) - dt)
	var slot = null
	for i in need:
		if not _slot_filled(t, SLOTS[i]):
			slot = SLOTS[i]
			break
	if held != null and held.get("data") != null and held.data.has("span") and _st(held) == 0 and slot == null:
		return inp   # let go: the bridge is done
	if held != null and held.get("data") != null and held.data.has("span") and _st(held) == 0:
		# Carry it to the slot's standing spot, then Use.
		var sx: float = c + slot[0]
		var stand := Vector3(sx, 0, CANAL + 1.3) if slot[1] > 0 else Vector3(sx, 0, 1.15)
		var via := Vector3(sx, 0, CANAL + 1.3)
		inp.b = 2
		var pos: Vector3 = p.global_position
		var target := stand
		if slot[1] < 0 and pos.z > CANAL + 0.4 and absf(pos.x - sx) > 0.25:
			target = via
		inp.m = _steer(p, target)
		if Vector2(pos.x - stand.x, pos.z - stand.z).length() < 0.45:
			br["at"] = br.get("at", 0.0) + dt
			if br.at > 0.5 and br.cd <= 0.0:
				inp.b = 2 | 8
				br["at"] = 0.0
				br["cd"] = 0.6
		else:
			br["at"] = maxf(0.0, br.get("at", 0.0) - dt)
		return inp
	if slot != null:
		# Fetch the nearest loose junk on our side of the canal.
		var best = null
		var bd := 1e9
		for id in junk:
			var e = game.entities.get(id)
			if e == null or not is_instance_valid(e) or _st(e) > 0 or e.global_position.z < CANAL + 0.5:
				continue
			if side_of(e.global_position) != t:
				continue   # the other team's pile (behind the wall)
			if int(e.get_meta("grabbers", 0)) > 0 and e != held:
				continue
			var d: float = e.global_position.distance_to(p.global_position)
			if d < bd:
				bd = d
				best = e
		if best == null:
			return inp
		var tp: Vector3 = best.global_position
		var dd: Vector3 = tp - p.global_position
		dd.y = 0
		inp.a = (dd.normalized() + Vector3(0, -0.3, 0)).normalized() if dd.length() > 0.1 else inp.a
		inp.m = _steer(p, tp) if dd.length() > 0.9 else Vector2.ZERO
		# Grab it (let go first if we're holding the wrong thing or still locked from the last piece).
		if dd.length() < 1.3 and held == null and not p.grab_lock:
			inp.b = 2
		return inp
	# Bridge done: haul the BBQ stuff. Two on the grill (if there are two), the rest on the cooler.
	var items := [grills[t], coolers[t]]
	var mine = null
	var idx := int(br.i)
	var team_n := team_players(t).size()
	var order: Array = []
	for id in items:
		if not _in_zone(id, t):
			order.append(id)
	if order.is_empty():
		inp.m = _steer(p, _zone(t) + Vector3((idx - 1) * 0.8, 0, 0.5))
		return inp
	if team_n >= 3:
		mine = order[0] if idx < 2 or order.size() == 1 else order[1]
	else:
		mine = order[0]
	var item = game.entities.get(mine)
	if item == null:
		return inp
	var pos: Vector3 = p.global_position
	var side := (-0.55 if idx % 2 == 0 else 0.55) if (team_n >= 2 and mine == grills[t]) else 0.0
	if held == item:
		inp.b = 2
		# Stuck (e.g. can't get up onto the end of the plank with the grill)? Hop.
		if pos.distance_to(br.get("sp", pos)) > 0.25:
			br["sp"] = pos
			br["st"] = 0.0
		br["st"] = br.get("st", 0.0) + dt
		if br.st > 2.0:
			inp.b = 2 | 1
			if br.st > 2.3:
				br["st"] = 0.0
				br["sp"] = pos
		var goal := _zone(t)
		var ip: Vector3 = item.global_position
		var lane := Vector3(deck_x + side if side != 0.0 else strip_x, 0, 0)
		if ip.z > CANAL + 0.3 and absf(ip.x - (deck_x if side != 0.0 else strip_x)) > 0.4:
			inp.m = _steer(p, Vector3(lane.x, 0, CANAL + 1.8))
		elif p.global_position.z > -CANAL - 0.8:
			# On the bridge: hold the deck line, slowly.
			inp.m = Vector2((lane.x - p.global_position.x) * 2.5, -1.0).limit_length(1.0) * 0.6
		else:
			inp.m = _steer(p, goal + Vector3(side, 0, 0))
			if Vector2(ip.x - goal.x, ip.z - goal.z).length() < 1.0:
				inp.b = 0
		inp.a = Vector3(0, -0.2, -1).normalized()
		return inp
	if held != null:
		return inp   # holding something else: drop it
	# Walk back over if we're on the far side
	if pos.z < CANAL + 0.6 and item.global_position.z > 0:
		if pos.z > -CANAL - 0.9:
			inp.m = Vector2((strip_x - pos.x) * 2.5, 1.0).limit_length(1.0) * 0.7
		elif absf(pos.x - strip_x) > 0.25:
			inp.m = _steer(p, Vector3(strip_x, 0, -CANAL - 1.4))
		else:
			inp.m = Vector2(0, 0.7)
		return inp
	var ip2: Vector3 = item.global_position
	var grab_at := ip2 + Vector3(side, 0, 0.9)
	var dd2: Vector3 = ip2 - pos
	dd2.y = 0
	# Come at it from behind (the side away from the canal), going round it rather than through it.
	if pos.z < ip2.z + 0.4 and Vector2(pos.x - ip2.x, pos.z - ip2.z).length() < 1.6:
		inp.m = _steer(p, ip2 + Vector3(1.4 if pos.x >= ip2.x else -1.4, 0, 0.6))
	else:
		inp.m = _steer(p, grab_at)
	if Vector2(pos.x - grab_at.x, pos.z - grab_at.z).length() < 0.5 and not p.grab_lock:
		inp.a = (dd2.normalized() + Vector3(0, -0.3, 0)).normalized()
		inp.b = 2
	return inp


# ------------------------------------------------------------------ bots (docs/designs/bots.md)
## Networked / filler bots play the lab brain above (fetch junk from your pile, tape a 2- or 4-piece bridge,
## then haul the grill and cooler over), with skill (hesitation), a stuck check (sidestep, hop, UNSTUCK in
## the end), and a raider: while the wall is down, one sharp bot of a crew of 2+ runs to the other team's
## bridge, rips a taped piece off and gets home before the wall slams back up.
const BotBrain = preload("res://scripts/bot_brain.gd")
var _lab_rips := 0


func bot_input(pid: int, _t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or p.team < 0 or winner >= 0:
		return {}
	var br := BotBrain.mem(self, pid)
	var sk: float = br._sk
	br["i"] = maxi(0, team_players(p.team).find(p))
	var dt := 1.0 / float(Engine.physics_ticks_per_second)
	# Sloppy bots stand around now and then (a person looking at the wall, the water...).
	br["idle"] = maxf(0.0, float(br.get("idle", 0.0)) - dt)
	if float(br.idle) > 0.0:
		return {"m": Vector2.ZERO, "b": 2 if p.grab_target != null else 0}
	if randf() < (1.1 - sk) * 0.006 and p.grab_target == null:
		br["idle"] = randf_range(0.4, 1.5)
	var raid := _bot_raid(p, br, sk)
	if not raid.is_empty():
		return raid
	var inp := _bot_think(p, br, dt)
	# People are slower than the lab brain (a whole bridge and the BBQ over in ~25 s was too quick to beat):
	# bots walk at 75-95% of the stick by skill.
	inp["m"] = (inp.get("m", Vector2.ZERO) as Vector2) * lerpf(0.75, 0.95, sk)
	# Stuck walking somewhere: the shared check sidesteps, hops, and in the end UNSTUCKs.
	var mv: Vector2 = inp.get("m", Vector2.ZERO)
	if mv.length() > 0.3:
		var st := BotBrain.steer(self, p, p.global_position + Vector3(mv.x, 0, mv.y) * 3.0, 0.1)
		if int(st.b) & 1:
			inp["b"] = int(inp.get("b", 0)) | 1
			inp["m"] = st.m
	return inp


func _bot_raid(p, br: Dictionary, sk: float) -> Dictionary:
	var t := int(p.team)
	var mates := team_players(t)
	var bots := BotBrain.driven(self, mates)
	var raider: bool = mates.size() >= 2 and sk > 0.55 and not bots.is_empty() and bots.back() == p and not _is_across(p) and p.grab_target == null or br.has("raid")
	var pos: Vector3 = p.global_position
	var home_side := side_of(pos) == t
	if not raider or (not wall_open and home_side):
		br.erase("raid")
		br.erase("raid_done")
		return {}
	var held = p.grab_target
	# Wall closing soon (or the rip is done): let go and run home.
	if not wall_open or wall_left() < 5.0 or bool(br.get("raid_done", false)):
		if home_side and absf(pos.x - LANES[t]) < 4.0:
			br.erase("raid")
			return {"m": Vector2.ZERO, "b": 0}
		var st := BotBrain.steer(self, p, Vector3(LANES[t], 0, CANAL + 4.0), 1.0)
		return {"m": st.m, "b": int(st.b)}
	if held != null and held.get("data") != null and held.data.has("span"):
		if _st(held) == 2 - t:
			br["raid_done"] = true
			_lab_rips += 1
			return {"m": Vector2.ZERO, "b": 2 | 8}
		return {"m": Vector2.ZERO, "b": 0}
	# The nearest enemy piece taped down at their bank.
	var best = null
	var bd := 1e9
	for id in junk:
		var e = game.entities.get(id)
		if e == null or not is_instance_valid(e) or _st(e) != 2 - t or e.global_position.z < 0.0:
			continue
		var d: float = e.global_position.distance_to(pos)
		if d < bd:
			bd = d
			best = e
	if best == null or (wall_left() < 8.0 and not br.has("raid")):
		br.erase("raid")
		return {}
	br["raid"] = true
	var stand := Vector3(best.global_position.x, 0, CANAL + 1.1)
	var to := stand - pos
	to.y = 0.0
	if to.length() > 0.5:
		var st2 := BotBrain.steer(self, p, stand, 0.3)
		return {"m": st2.m, "b": int(st2.b)}
	var look: Vector3 = best.global_position - pos
	look.y = 0.0
	return {"m": Vector2.ZERO, "a": (look.normalized() + Vector3(0, -0.3, 0)).normalized(), "b": 2}


# ------------------------------------------------------------------ unstuck (mode.gd hooks, scripts/bugs.gd)
## Your own bank (spawn). Already across: the far bank by your lane, so nobody loses their crossing.
func unstuck_point(p) -> Vector3:
	var t: int = team_of(p.peer_id)
	if _is_across(p):
		return safe_spot(p, [Vector3(LANES[t], 1.3, -CANAL - 1.6), Vector3(LANES[t] + 1.5, 1.3, -CANAL - 1.6), _home(t)])
	return safe_spot(p, [_home(t), _home(t), spawn_point(p.peer_id, 0)])
