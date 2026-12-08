extends Node3D
## DEADLINE: the coworkers (zombies), done the network-review way (docs/briefs/fable_network_review_answer.md,
## "Upcoming features: Zombies"): they are NOT physics bodies and NOT synced entities.
##
## Server: plain dictionaries of position / velocity / state, moved kinematically on a flow field
## (breadth-first distances from every standing player, 4x a second, over the 1 m grid in floor.gd).
## Player contact is a distance check. Hits push them with a knockback velocity and a stagger timer.
## Network: ONE compact packet 10x a second (12 bytes per coworker) + deaths as small events in the
## same packet. Clients interpolate and animate their own copies, and play a cosmetic death tumble
## locally (never synced).
##
## This node exists on every peer (made in build_static), so its RPCs line up everywhere.

const Floor = preload("res://games/deadline/floor.gd")
const Models = preload("res://scripts/models.gd")
const Build = preload("res://scripts/build.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")

enum { INTERN, REPLY, ITGUY, MANAGER, TEMP, CEO }
const KIND_NAMES := ["INFECTED", "BLOATER", "CHARGER", "DRAGGER", "TEST SUBJECT", "PATIENT ZERO"]
## hp multiplier, body radius, visual scale, (old Kenney look, wear: unused since the zombie models, _make_visual)
const KINDS := [
	[1.0, 0.42, 0.95, ["character-male-a", "character-female-a", "character-male-d", "character-female-c"], {}],
	[1.5, 0.55, 1.12, ["character-male-c"], {}],
	[1.2, 0.45, 1.0, ["character-male-e", "character-female-e"], {"face": "glasses"}],
	[4.0, 0.5, 1.25, ["character-male-b", "character-female-b"], {"face": "roundglasses"}],
	[0.5, 0.4, 0.9, ["character-female-d", "character-male-d", "character-female-a"], {}],
	[1.0, 1.1, 2.5, ["character-male-f"], {"face": "sunglasses"}],
]
enum { S_OUT, S_TEAR, S_CLIMB, S_WALK, S_ATTACK, S_STAGGER, S_GRAB, S_CHARGE, S_DROP, S_EAT, S_CRAWL, S_SWIPE }
const SWIPE_R := 2.4           # (CoD) a coworker at a window swipes at anyone this close inside
const WALK := 1.3
const JOG := 2.6
const SPRINT := 4.3
const SEND_HZ := 10.0
const FLOW_HZ := 4.0
const TEAR_T := 1.4
const CRAWL_HP := 0.6          # (CoD crawlers) a blast that leaves an INTERN at or under this share of his health...
const CRAWL_CHANCE := 0.5      # ...takes his legs this often
const CRAWL_SPD := 0.8
const LEAN := 1.25             # client: how far a CRAWLER's model tips forward (radians)...
const LEAN_BACK := 0.6         # ...and slides back (m), so his head is ~0.75 m ahead of him, ~0.45 m up

var mode                       # the game mode (server rules callbacks)
var grid                       # Floor.Grid
var z := {}                    # SERVER: id -> coworker dictionary
var targets: Array = []        # SERVER: [[pid, Vector2 position], ...] standing players (set by the mode)
var flow := PackedInt32Array() # SERVER: distance field to the nearest target
var lures: Array = []          # SERVER: [[Vector2 pos, radius, time left, kind], ...] (cake, laser dot)
var _next_id := 1
var _send_t := 0.0
var _flow_t := 0.0
var _deaths := PackedByteArray()
var _ndeaths := 0
var dance_t := 0.0             # SERVER: the radio secret (everyone spins in place)
var last_packet := 0           # bytes (for the scale lab)
var packets := 0
var crawlers := 0              # CRAWLERS made by blasts (labs)


# ================================================================== server

func spawn(k: int, entry: Dictionary, hp: float, spd: float) -> int:
	var id := _next_id
	_next_id = (_next_id % 60000) + 1
	var p: Vector2 = entry.pos
	var d := {"id": id, "k": k, "x": p.x, "z": p.y, "y": 0.0, "vx": 0.0, "vz": 0.0, "yaw": 0.0, "hp": hp, "max": hp,
		"st": S_WALK, "t": 0.0, "spd": spd, "e": entry, "cd": 0.0, "stun": 0.0, "tgt": 0, "stuck": 0.0,
		"sx": p.x, "sz": p.y, "far": 0.0, "chair": k == ITGUY, "dir": Vector2.ZERO, "hit": {}, "life": 0.0,
		"r": float(KINDS[k][1]), "eat": 0.0, "dmg_grab": 0.0, "boss": {}, "legs": true}
	match str(entry.kind):
		"window":
			d.st = S_OUT
			var g := Floor.window_geo(int(entry.w))
			var out: Vector2 = g[0] + (g[1] as Vector2) * 3.2 + (g[2] as Vector2) * randf_range(-1.6, 1.6)
			d.x = out.x
			d.z = out.y
		"vent":
			d.st = S_DROP
			d.y = 2.6
		_:
			pass
	z[id] = d
	return id


func alive() -> int:
	return z.size()


func tick(dt: float) -> void:
	_flow_t -= dt
	if _flow_t <= 0.0:
		_flow_t = 1.0 / FLOW_HZ
		var src: Array = []
		for t in targets:
			src.append(_walk_cell(t[1]))
		flow = grid.bfs(src)
	for i in range(lures.size() - 1, -1, -1):
		lures[i][2] -= dt
		if lures[i][2] <= 0.0:
			lures.remove_at(i)
	dance_t = maxf(0.0, dance_t - dt)
	var ids := z.keys()
	for id in ids:
		if z.has(id):
			var d: Dictionary = z[id]
			if dance_t > 0.0 and d.st in [S_WALK, S_CRAWL, S_ATTACK, S_EAT]:
				d.yaw = float(d.yaw) + dt * 5.0
				d.st = _on_feet(d)
				continue
			_step(d, dt)
	_separate(dt)
	_send_t -= dt
	if _send_t <= 0.0:
		_send_t = 1.0 / SEND_HZ
		send()


## A target standing on a blocked cell (against a desk) still counts: use an open neighbour.
func _walk_cell(p: Vector2) -> int:
	var c := Floor.cell_at(p.x, p.y)
	if grid.walkable(c):
		return c
	for o in [Vector2(0.6, 0), Vector2(-0.6, 0), Vector2(0, 0.6), Vector2(0, -0.6), Vector2(0.6, 0.6), Vector2(-0.6, -0.6), Vector2(0.6, -0.6), Vector2(-0.6, 0.6)]:
		var c2 := Floor.cell_at(p.x + o.x, p.y + o.y)
		if grid.walkable(c2):
			return c2
	return -1


func _nearest_target(x: float, zz: float) -> Array:
	var best: Array = []
	var bd := 1e9
	for t in targets:
		var d: float = (t[1] as Vector2).distance_squared_to(Vector2(x, zz))
		if d < bd:
			bd = d
			best = t
	return [best, sqrt(bd)]


func _step(d: Dictionary, dt: float) -> void:
	d.t += dt
	d.life += dt
	d.cd = maxf(0.0, d.cd - dt)
	var inside: bool = d.st != S_OUT and d.st != S_TEAR and d.st != S_CLIMB and d.st != S_SWIPE
	# knockback velocity (slides along walls, fades fast)
	var kv := Vector2(d.vx, d.vz)
	if kv.length_squared() > 0.0025:
		var np: Vector2 = grid.slide(d.x, d.z, kv.x * dt, kv.y * dt, d.r * 0.7) if inside else Vector2(d.x + kv.x * dt, d.z + kv.y * dt)
		d.x = np.x
		d.z = np.y
		kv *= exp(-5.0 * dt)
		d.vx = kv.x
		d.vz = kv.y
	match int(d.st):
		S_OUT:
			var g := Floor.window_geo(int(d.e.w))
			var to: Vector2 = g[0] + (g[1] as Vector2) * 0.75
			_move_free(d, to, d.spd * 0.8, dt)
			if Vector2(d.x, d.z).distance_to(to) < 0.5:
				d.st = S_TEAR
				d.t = 0.0
		S_TEAR:
			var g2 := Floor.window_geo(int(d.e.w))
			_face(d, -(g2[1] as Vector2), dt)
			var nt := _nearest_target(d.x, d.z)
			if d.cd <= 0.0 and not (nt[0] as Array).is_empty() and float(nt[1]) < SWIPE_R and d.k != CEO:
				# (CoD) someone's standing at the window: swipe at them through the boards
				d.tgt = int(nt[0][0])
				d.st = S_SWIPE
				d.t = 0.0
			elif mode.boards[int(d.e.w)] <= 0:
				d.st = S_CLIMB
				d.t = 0.0
			elif d.t >= TEAR_T:
				d.t = 0.0
				mode.tear_board(int(d.e.w), d)
		S_CLIMB:
			var g3 := Floor.window_geo(int(d.e.w))
			var a: Vector2 = g3[0] + (g3[1] as Vector2) * 0.75
			var b: Vector2 = g3[0] - (g3[1] as Vector2) * 0.8
			var f := clampf(d.t / 0.9, 0.0, 1.0)
			var p := a.lerp(b, f)
			d.x = p.x
			d.z = p.y
			d.y = sin(f * PI) * 0.5
			_face(d, -(g3[1] as Vector2), dt)
			if f >= 1.0:
				d.y = 0.0
				d.st = S_WALK
				d.t = 0.0
		S_DROP:
			d.y = maxf(0.0, 2.6 * (1.0 - d.t / 0.55))
			if d.t >= 0.55:
				d.y = 0.0
				d.st = S_WALK
				mode.crowd_landed(d)
		S_STAGGER:
			if d.t >= d.stun:
				d.st = _on_feet(d)
				d.t = 0.0
		S_SWIPE:
			if d.t >= 0.5:
				mode.crowd_swipe(d)
				d.st = S_TEAR
				d.cd = 1.4
				d.t = 0.0
		S_ATTACK:
			if d.t >= (0.5 if d.k != CEO else 0.9):
				mode.crowd_attack(d)
				d.st = _on_feet(d)
				d.cd = 1.4
				d.t = 0.0
		S_GRAB:
			if not mode.crowd_grab_tick(d, dt):
				d.st = S_STAGGER
				d.stun = 1.0
				d.t = 0.0
				d.cd = 4.0
		S_CHARGE:
			var dir: Vector2 = d.dir
			var want: Vector2 = dir * 8.0 * dt
			var before := Vector2(d.x, d.z)
			var np2: Vector2 = grid.slide(d.x, d.z, want.x, want.y, d.r * 0.7)
			d.x = np2.x
			d.z = np2.y
			mode.crowd_charge_hits(d)
			if before.distance_to(np2) < want.length() * 0.4:
				# hit a wall or a desk: falls off the chair, crawls from now on
				d.chair = false
				d.st = S_STAGGER
				d.stun = 1.6
				d.t = 0.0
				d.spd = 0.9
				mode.crowd_crash(d)
			elif d.t > 2.2:
				d.st = S_WALK
				d.cd = 3.0
				d.t = 0.0
		S_EAT:
			d.eat -= dt
			if d.eat <= 0.0 or _lure_at(Vector2(d.x, d.z)).is_empty():
				d.st = _on_feet(d)
				d.t = 0.0
		_:
			_pursue(d, dt)


## Back up after a stagger or a swing: walk, or crawl (IT GUY off his chair, a CRAWLER).
func _on_feet(d: Dictionary) -> int:
	return S_CRAWL if (not d.legs or (d.k == ITGUY and not d.chair)) else S_WALK


func _lure_at(p: Vector2) -> Array:
	for l in lures:
		if (l[0] as Vector2).distance_to(p) < float(l[1]):
			return l
	return []


func _pursue(d: Dictionary, dt: float) -> void:
	var p := Vector2(d.x, d.z)
	var spd: float = d.spd
	# lured (birthday cake, laser pointer): go there instead of the players
	var lure := _lure_at(p) if d.k != CEO else []
	if not lure.is_empty():
		var lp: Vector2 = lure[0]
		if p.distance_to(lp) < 1.0 and str(lure[3]) == "cake":
			d.st = S_EAT
			d.eat = float(lure[2])
			d.t = 0.0
			return
		_move_grid(d, (lp - p).normalized(), spd * 1.15, dt)
		return
	var nt := _nearest_target(d.x, d.z)
	var tgt: Array = nt[0]
	var td: float = nt[1]
	if tgt.is_empty():
		d.far += dt
		_idle(d, dt)
		return
	d.far = d.far + dt if td > 30.0 else 0.0
	d.tgt = int(tgt[0])
	var tp: Vector2 = tgt[1]
	var reach: float = 1.05 + (d.r - 0.42)
	if td < reach + 0.15 and d.cd <= 0.0:
		match int(d.k):
			REPLY:
				mode.crowd_pop(d, d.tgt)
				return
			MANAGER:
				if mode.crowd_grab_start(d, d.tgt):
					d.st = S_GRAB
					d.t = 0.0
					return
			CEO:
				pass
		d.st = S_ATTACK
		d.t = 0.0
		_face(d, tp - p, 1.0)
		return
	if d.k == ITGUY and d.chair and d.cd <= 0.0 and td < 12.0 and td > 2.5 and mode.crowd_sees(d, tgt):
		d.st = S_CHARGE
		d.dir = (tp - p).normalized()
		d.t = 0.0
		d.hit = {}
		_face(d, d.dir, 1.0)
		mode.crowd_charge_start(d)
		return
	if d.k == CEO:
		mode.crowd_boss(d, tgt, td, dt)
	# close (a couple of cells along the flow field, so not just behind a wall): straight at them
	var dir := Vector2.ZERO
	var c := Floor.cell_at(d.x, d.z)
	var fd: int = flow[c] if c >= 0 and c < flow.size() else (1 << 20)
	if fd <= 2 and td < 3.0:
		dir = (tp - p).normalized()
	else:
		dir = grid.downhill(flow, d.x, d.z)
		if dir == Vector2.ZERO and fd == 0:
			dir = (tp - p).normalized()
	if td < reach - 0.2:
		dir = Vector2.ZERO   # personal space: don't stand inside the player
	_move_grid(d, dir, spd, dt)
	# stuck check: not getting anywhere for 6 s
	if Vector2(d.sx, d.sz).distance_to(p) > 0.8:
		d.sx = d.x
		d.sz = d.z
		d.stuck = 0.0
	elif td > 2.5:
		d.stuck += dt


func _idle(d: Dictionary, dt: float) -> void:
	var r := Floor.room_at(d.x, d.z)
	if r < 0:
		return
	var c := Floor.room_center(r)
	if c.distance_to(Vector2(d.x, d.z)) > 2.0:
		_move_grid(d, (c - Vector2(d.x, d.z)).normalized(), d.spd * 0.5, dt)


func _move_grid(d: Dictionary, dir: Vector2, spd: float, dt: float) -> void:
	if dir == Vector2.ZERO:
		return
	var mv := dir * spd * dt
	var np: Vector2 = grid.slide(d.x, d.z, mv.x, mv.y, d.r * 0.7)
	d.x = np.x
	d.z = np.y
	_face(d, dir, dt)


func _move_free(d: Dictionary, to: Vector2, spd: float, dt: float) -> void:
	var p := Vector2(d.x, d.z)
	var dir := (to - p)
	if dir.length() < 0.01:
		return
	dir = dir.normalized()
	p += dir * minf(spd * dt, p.distance_to(to))
	d.x = p.x
	d.z = p.y
	_face(d, dir, dt)


func _face(d: Dictionary, dir: Vector2, dt: float) -> void:
	if dir.length_squared() < 0.0001:
		return
	var want := atan2(-dir.x, -dir.y)
	d.yaw = lerp_angle(float(d.yaw), want, clampf(dt * 10.0, 0.0, 1.0))


## Neighbours push apart (24 x 24 checks is nothing).
func _separate(dt: float) -> void:
	var list := z.values()
	for i in list.size():
		var a: Dictionary = list[i]
		if a.st == S_CLIMB or a.st == S_DROP:
			continue
		for j in range(i + 1, list.size()):
			var b: Dictionary = list[j]
			if b.st == S_CLIMB or b.st == S_DROP:
				continue
			var dx: float = b.x - a.x
			var dz: float = b.z - a.z
			var want: float = (a.r + b.r) * 0.85
			var d2 := dx * dx + dz * dz
			if d2 >= want * want or d2 < 0.000001:
				continue
			var dd := sqrt(d2)
			var push := (want - dd) * 0.5 * minf(1.0, dt * 12.0)
			var nx := dx / dd
			var nz := dz / dd
			var wa := 0.15 if a.k == CEO else 1.0
			var wb := 0.15 if b.k == CEO else 1.0
			_nudge(a, -nx * push * wa, -nz * push * wa)
			_nudge(b, nx * push * wb, nz * push * wb)


func _nudge(d: Dictionary, dx: float, dz: float) -> void:
	if d.st == S_OUT or d.st == S_TEAR or d.st == S_SWIPE:
		d.x += dx
		d.z += dz
		return
	var np: Vector2 = grid.slide(d.x, d.z, dx, dz, d.r * 0.7)
	d.x = np.x
	d.z = np.y


## Damage a coworker. push = knockback velocity (m/s). Returns 0 (nothing), 1 (hit) or 2 (killed).
func damage(id: int, dmg: float, push: Vector2, by: int, how: String, stun := 0.0) -> int:
	var d: Dictionary = z.get(id, {})
	if d.is_empty():
		return 0
	d.hp -= dmg
	if d.st == S_GRAB:
		d.dmg_grab += dmg
	var weight := 0.25 if d.k == CEO else (0.6 if d.k == MANAGER else 1.0)
	d.vx += push.x * weight
	d.vz += push.y * weight
	if stun > 0.0 and d.k != CEO and d.st in [S_WALK, S_ATTACK, S_CRAWL, S_EAT, S_STAGGER]:
		d.st = S_STAGGER
		d.stun = maxf(stun * weight, d.stun if d.st == S_STAGGER else 0.0)
		d.t = 0.0
	if d.hp <= 0.0:
		kill(id, push, by, how)
		return 2
	# (CoD) a blast that doesn't kill an INTERN can take his legs: he crawls from now on, slow and low
	if how == "boom" and dmg > 0.0 and by > 0 and d.legs and d.k == INTERN and d.hp <= d.max * CRAWL_HP \
			and d.st in [S_WALK, S_ATTACK, S_STAGGER, S_EAT] and randf() < CRAWL_CHANCE:
		d.legs = false
		d.spd = minf(float(d.spd), CRAWL_SPD)
		d.st = S_STAGGER
		d.stun = maxf(float(d.stun), 0.8)
		d.t = 0.0
		crawlers += 1
		mode.crowd_legless(d)
	return 1


func kill(id: int, push: Vector2, by: int, how: String, quiet := false) -> void:
	var d: Dictionary = z.get(id, {})
	if d.is_empty():
		return
	z.erase(id)
	if not quiet:
		var b := PackedByteArray()
		b.resize(4)
		b.encode_u16(0, id)
		b.encode_u8(2, int(fposmod(atan2(push.x, push.y), TAU) / TAU * 255.0))
		b.encode_u8(3, clampi(int(push.length() * 10.0), 0, 255))
		_deaths.append_array(b)
		_ndeaths += 1
		mode.crowd_died(d, by, how, push)
	else:
		var b2 := PackedByteArray()
		b2.resize(4)
		b2.encode_u16(0, id)
		b2.encode_u8(2, 0)
		b2.encode_u8(3, 255)   # 255 = vanish quietly (re-queued)
		_deaths.append_array(b2)
		_ndeaths += 1


## Everyone within r of p takes a hit and is pushed out from p. Returns the ids it touched.
func blast(p: Vector2, r: float, dmg: float, push: float, by: int, how: String, stun := 0.6) -> Array:
	var hit: Array = []
	for id in z.keys():
		var d: Dictionary = z[id]
		var q := Vector2(d.x, d.z)
		var dd := q.distance_to(p)
		if dd < r + d.r:
			var dir := (q - p).normalized() if dd > 0.01 else Vector2(1, 0)
			hit.append(id)
			damage(id, dmg, dir * push * (1.0 - 0.5 * dd / (r + d.r)), by, how, stun)
	return hit


## Packet: u16 count, then 12 bytes each (id u16, kind u8, x s16 cm, z s16 cm, y u8 dm, yaw u8, hp u8,
## state u8, speed u8 dm/s), then u16 deaths and 4 bytes each (id u16, dir u8, force u8).
func send() -> void:
	var n := z.size()
	var buf := PackedByteArray()
	buf.resize(2 + n * 12 + 2)
	buf.encode_u16(0, n)
	var o := 2
	for id in z:
		var d: Dictionary = z[id]
		buf.encode_u16(o, id)
		buf.encode_u8(o + 2, d.k)
		buf.encode_s16(o + 3, clampi(int(d.x * 100.0), -32000, 32000))
		buf.encode_s16(o + 5, clampi(int(d.z * 100.0), -32000, 32000))
		buf.encode_u8(o + 7, clampi(int(d.y * 10.0), 0, 255))
		buf.encode_u8(o + 8, int(fposmod(float(d.yaw), TAU) / TAU * 255.0))
		buf.encode_u8(o + 9, clampi(int(d.hp / d.max * 255.0), 1, 255))
		buf.encode_u8(o + 10, int(d.st) | (16 if d.chair else 0) | (32 if not d.legs else 0))
		buf.encode_u8(o + 11, clampi(int(float(d.spd) * 10.0), 0, 255))
		o += 12
	buf.encode_u16(o, _ndeaths)
	buf.append_array(_deaths)
	_deaths = PackedByteArray()
	_ndeaths = 0
	last_packet = buf.size()
	packets += 1
	if not Net.dedicated:
		_c_crowd(buf)
	for pid in Net.players.keys():
		if pid != 1 and multiplayer.get_peers().has(pid):
			rpc_id(pid, "_c_crowd", buf)


func clear_all() -> void:
	for id in z.keys():
		kill(id, Vector2.ZERO, 0, "", true)


# ================================================================== client

static var _headless: bool = DisplayServer.get_name() == "headless"
var _v := {}            # id -> visual {"n": Node3D, "ap": AnimationPlayer, "p0", "p1", "t0", "k", "st", "hp", ...}
var _ragdolls := 0
static var _tints := {}   # kind -> its skin overlay


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_crowd(buf: PackedByteArray) -> void:
	if _headless and Net.lab in ["deadline_human_client", "deadline_gunfeel_client"] and buf.size() >= 4:
		_lab_track(buf)   # (the real-client lab: where a drawing client would draw them, nothing drawn)
	if Net.dedicated or buf.size() < 4 or _headless:
		return   # (headless hosts, e.g. the labs, draw nothing)
	var now := Time.get_ticks_msec() * 0.001
	var n := buf.decode_u16(0)
	var seen := {}
	var o := 2
	for j in n:
		if o + 12 > buf.size():
			break
		var id := buf.decode_u16(o)
		var k := buf.decode_u8(o + 2)
		var x := buf.decode_s16(o + 3) / 100.0
		var zz := buf.decode_s16(o + 5) / 100.0
		var y := buf.decode_u8(o + 7) / 10.0
		var yaw := buf.decode_u8(o + 8) / 255.0 * TAU
		var hp := buf.decode_u8(o + 9) / 255.0
		var st := buf.decode_u8(o + 10)
		var spd := buf.decode_u8(o + 11) / 10.0
		o += 12
		seen[id] = true
		var to := Vector3(x, y, zz)
		var v: Dictionary = _v.get(id, {})
		if v.is_empty() or int(v.k) != k:
			if not v.is_empty():
				(v.n as Node3D).queue_free()
			v = _make_visual(id, k)
			(v.n as Node3D).position = to
			v.p0 = to
			_v[id] = v
			if st == S_DROP:
				Fx.spawn(self, "poof", to + Vector3.UP * 2.4, 0.6)
			if (st & 15) in [S_OUT, S_TEAR, S_CLIMB, S_DROP]:   # a new one coming in (not the ones already inside on a late join)
				Audio.at("dl_spawn", to + Vector3.UP, 0.8, randf_range(0.85, 1.1))
		else:
			v.p0 = (v.n as Node3D).position - (v.get("off", Vector3.ZERO) as Vector3)   # (minus a crawler's slide back)
		v.p1 = to
		v.t0 = now
		v.yaw = yaw
		if hp < float(v.get("hp", 1.0)) - 0.001:
			v.flash = 0.12
		v.hp = hp
		v.st = st & 15
		v.chair = (st & 16) != 0
		v.legless = (st & 32) != 0
		v.spd = spd
	var nd := buf.decode_u16(o) if o + 2 <= buf.size() else 0
	o += 2
	for j in nd:
		if o + 4 > buf.size():
			break
		var id := buf.decode_u16(o)
		var dir := buf.decode_u8(o + 2) / 255.0 * TAU
		var force := buf.decode_u8(o + 3)
		o += 4
		seen.erase(id)
		var v: Dictionary = _v.get(id, {})
		if v.is_empty():
			continue
		_v.erase(id)
		if force == 255:
			(v.n as Node3D).queue_free()
		else:
			_tumble(v, Vector2(sin(dir), cos(dir)), force / 10.0)
	for id in _v.keys():
		if not seen.has(id):
			(_v[id].n as Node3D).queue_free()
			_v.erase(id)


## (labs) A headless --join client draws nothing, but deadline_human_lag aims at coworkers where a person would
## see them: the same lerp as _process (from where it was drawn to the newest packet over one packet period).
var lab_pos := {}   # id -> [p0, p1, t0 (s)]


func _lab_track(buf: PackedByteArray) -> void:
	var now := Time.get_ticks_msec() * 0.001
	var n := buf.decode_u16(0)
	var o := 2
	var seen := {}
	for j in n:
		if o + 12 > buf.size():
			break
		var id := buf.decode_u16(o)
		var to := Vector3(buf.decode_s16(o + 3) / 100.0, buf.decode_u8(o + 7) / 10.0, buf.decode_s16(o + 5) / 100.0)
		o += 12
		seen[id] = true
		lab_pos[id] = [lab_drawn(id) if lab_pos.has(id) else to, to, now]
	for id in lab_pos.keys():
		if not seen.has(id):
			lab_pos.erase(id)


func lab_drawn(id: int) -> Vector3:
	var v: Array = lab_pos.get(id, [])
	if v.is_empty():
		return Vector3.INF
	var a := clampf((Time.get_ticks_msec() * 0.001 - float(v[2])) * SEND_HZ, 0.0, 1.25)
	return (v[0] as Vector3).lerp(v[1], a)


## Client ambience (no network: every peer picks its own): coworkers near your camera groan and mutter now and
## then (one random one each AMB_T, more likely the more there are; Audio caps the overlap), and a moving crowd
## shuffles its feet (one sound at the middle of the nearest few, louder the more of them).
const AMB_T := 0.45
const AMB_R := 22.0
var _amb_t := 0.0


func _ambience(dt: float) -> void:
	_amb_t -= dt
	if _amb_t > 0.0:
		return
	_amb_t = AMB_T * randf_range(0.8, 1.2)
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return
	var eye := cam.global_position
	var near: Array = []
	for id in _v:
		var v: Dictionary = _v[id]
		var d := (v.n as Node3D).position.distance_to(eye)
		if d < AMB_R:
			near.append([d, v])
	if near.is_empty():
		return
	if randf() < minf(0.55, 0.12 + 0.05 * near.size()):
		var v: Dictionary = near[randi() % near.size()][1]
		var k := int(v.get("k", INTERN))
		var sc: float = KINDS[k][2]
		Audio.at("dl_groan", (v.n as Node3D).position + Vector3.UP * 1.5 * sc, 0.55 + 0.35 * sc, clampf(1.3 - 0.3 * sc, 0.6, 1.25) * randf_range(0.9, 1.1))
	near.sort_custom(func(a, b): return a[0] < b[0])
	var mid := Vector3.ZERO
	var n := 0
	for e in near.slice(0, 6):
		var v: Dictionary = e[1]
		if float(v.get("spd", 0.0)) > 0.3 and int(v.get("st", 0)) in [S_WALK, S_CRAWL, S_CHARGE]:
			mid += (v.n as Node3D).position
			n += 1
	if n >= 2:
		Audio.at("dl_shuffle", mid / n, clampf(0.25 + 0.12 * n, 0.3, 1.0), randf_range(0.85, 1.1))


func _process(dt: float) -> void:
	if _v.is_empty():
		return
	_ambience(dt)
	var now := Time.get_ticks_msec() * 0.001
	for id in _v:
		var v: Dictionary = _v[id]
		var n: Node3D = v.n
		var a := clampf((now - float(v.t0)) * SEND_HZ, 0.0, 1.25)
		var p: Vector3 = (v.p0 as Vector3).lerp(v.p1, a)
		var moved: float = n.position.distance_to(p)
		n.position = p
		n.rotation.y = lerp_angle(n.rotation.y, float(v.yaw), clampf(dt * 12.0, 0.0, 1.0))
		# a CRAWLER (legs gone to a blast) drags himself along face down
		# (the model faces -Z: a forward lean is -x; slid back so his middle stays where he is on the server)
		var lean := -LEAN if bool(v.get("legless", false)) and int(v.st) != S_STAGGER else 0.0
		if absf(n.rotation.x - lean) > 0.01:
			n.rotation.x = lerpf(n.rotation.x, lean, clampf(dt * 8.0, 0.0, 1.0))
		var off := Vector3.ZERO
		if n.rotation.x < -0.01:
			off = Vector3(sin(n.rotation.y), 0.0, cos(n.rotation.y)) * LEAN_BACK * (-n.rotation.x / LEAN)
			n.position += off
		v.off = off
		_anim(v, moved / maxf(dt, 0.001))
		if float(v.get("flash", 0.0)) > 0.0:
			v.flash = float(v.flash) - dt
			_set_flash(v, float(v.flash) > 0.0)
		if v.has("env"):
			(v.env as Node3D).scale = Vector3.ONE * (1.0 + 0.08 * sin(Time.get_ticks_msec() * 0.008))   # (the pustules throb)


func _anim(v: Dictionary, speed: float) -> void:
	var ap: AnimationPlayer = v.get("ap")
	if ap == null:
		return
	var st := int(v.st)
	var anim := "walk"
	var rate := 1.0
	match st:
		S_ATTACK, S_SWIPE:
			anim = "attack"
			rate = 1.3
		S_TEAR:
			anim = "attack"
			rate = 0.8
		S_STAGGER:
			anim = "hit"
		S_GRAB:
			anim = "grab"
		S_CHARGE:
			anim = "sit"
		S_EAT:
			anim = "eat"
		S_CRAWL:
			anim = "crawl"
			rate = 0.8
		S_DROP, S_CLIMB:
			anim = "idle"
		_:
			if bool(v.get("chair", false)):
				anim = "sit"
			elif speed > 3.0:
				anim = "run"
				rate = clampf(speed / 4.3, 0.8, 1.5)
			elif speed > 0.3:
				rate = clampf(speed / 1.3, 0.6, 2.2)
			else:
				anim = "idle"
	rate *= float(v.get("rate", 1.0))
	var clip := _clip(v, anim)
	ap.speed_scale = rate
	if clip != "" and ap.current_animation != clip:
		ap.play(clip, 0.2)
	if v.has("chair_n"):
		(v.chair_n as Node3D).visible = bool(v.get("chair", false))


## The infected's models (adult re-theme, owner 2026-12-05: "they still look like kids, use zombie models"):
## rigged, animated zombies, CC-BY 3.0 on poly.pizza (models/CREDITS.txt). Logical clip -> the clip names
## to look for (the first the model has; matched on the end of the name: Godot keeps "Armature|Walk").
const ZMODELS := {
	"office": {"path": "zombies/zombie-office", "h": 1.78,
		"walk": ["Walk", "Walk2"], "run": ["Walk2", "Walk"], "attack": ["Attack"], "hit": ["Hit_reaction"],
		"idle": ["Idle"], "crawl": ["Crawl"], "die": ["Die", "Die2"], "grab": ["Headbutt", "Attack"],
		"eat": ["Bite_ground"], "sit": ["Idle"]},
	"walker": {"path": "zombies/zombie-walker", "h": 1.75,
		"walk": ["ZombieWalk"], "run": ["ZombieRun"], "attack": ["ZombieBite"], "hit": ["ZombieIdle"],
		"idle": ["ZombieIdle"], "crawl": ["ZombieCrawl"], "die": [], "grab": ["ZombieBite"],
		"eat": ["ZombieBite"], "sit": ["ZombieIdle"]},
}
static var _clips := {}   # model key -> {logical clip: the AnimationPlayer's name ("" = none)}


func _clip(v: Dictionary, anim: String) -> String:
	var mk := str(v.get("model", ""))
	if mk == "" or not ZMODELS.has(mk) or not v.has("ap"):
		return ""
	var table: Dictionary = _clips.get(mk, {})
	if not table.has(anim):
		var ap: AnimationPlayer = v.ap
		var found := ""
		for want in ZMODELS[mk].get(anim, []):
			for nm in ap.get_animation_list():
				if str(nm) == want or str(nm).ends_with("|" + want):
					found = str(nm)
					break
			if found != "":
				break
		table[anim] = found
		_clips[mk] = table
	return str(table[anim])


func _make_visual(id: int, k: int) -> Dictionary:
	var n := Node3D.new()
	add_child(n)
	var kd: Array = KINDS[k]
	var sc: float = kd[2]
	var v := {"n": n, "k": k, "st": S_WALK, "hp": 1.0, "meshes": []}
	# which zombie: the office worker (shirt and tie) for the shamblers, the draggers and Patient Zero; the
	# T-shirt one (it can run) for the fast ones; plain infected are a mix of both
	var mk := "office"
	if k in [ITGUY, TEMP, REPLY] or (k == INTERN and id % 2 == 1):
		mk = "walker"
	var zm: Dictionary = ZMODELS[mk]
	var holder := Models.place(n, str(zm.path), Vector3.ZERO, Vector3(0, float(zm.h) * sc, 0), 180.0)
	if holder == null:
		var cap := MeshInstance3D.new()
		var cm := CapsuleMesh.new()
		cm.radius = 0.35 * sc
		cm.height = 1.7 * sc
		cap.mesh = cm
		cap.material_override = Build.mat(Color(0.45, 0.6, 0.4))
		cap.position.y = 0.85 * sc
		n.add_child(cap)
		v.meshes = [cap]
	else:
		v.model = mk
		# body shape per type: a bloated BLOATER, a hulking PATIENT ZERO, a lean TEST SUBJECT
		match k:
			REPLY:
				holder.scale *= Vector3(1.45, 1.0, 1.4)
			CEO:
				holder.scale *= Vector3(1.25, 1.0, 1.2)
			TEMP:
				holder.scale *= Vector3(0.9, 1.0, 0.9)
		# each one a little different in pace (a crowd that doesn't march in step)
		v.rate = [1.0, 0.85, 1.25, 0.75, 1.3, 0.6][k] * (0.9 + 0.2 * float(id % 5) / 4.0)
		var aps := holder.find_children("*", "AnimationPlayer", true, false)
		if not aps.is_empty():
			v.ap = aps[0]
			var ap: AnimationPlayer = v.ap
			strip_root(ap)
			for logical in ["walk", "run", "idle", "crawl"]:
				var c := _clip(v, logical)
				if c != "" and ap.get_animation(c).loop_mode == Animation.LOOP_NONE:
					ap.get_animation(c).loop_mode = Animation.LOOP_LINEAR
			var w := _clip(v, "walk")
			if w != "":
				ap.play(w)
				ap.seek(float(id % 7) * 0.13, true)
		var tint := _tint_mat(k)
		for mi in holder.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).material_overlay = tint
			(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if k == CEO else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			v.meshes.append(mi)
	if k == ITGUY:
		var ch := Models.place(n, "furniture/chairDesk", Vector3(0, 0, 0.1), Vector3(0, 0.95, 0), 180.0)
		if ch != null:
			v.chair_n = ch
	if k == REPLY:
		var env := Node3D.new()
		n.add_child(env)
		env.position.y = 1.3
		for q in 5:   # (adult re-theme: swollen, glowing pustules on the BLOATER's body, not orbiting envelopes)
			var b := MeshInstance3D.new()
			b.mesh = _sphere(0.07 + 0.025 * (q % 3))
			if _pus_mat == null:
				_pus_mat = StandardMaterial3D.new()
				_pus_mat.albedo_color = Color(0.42, 0.5, 0.12)
				_pus_mat.emission_enabled = true
				_pus_mat.emission = Color(0.5, 0.8, 0.1)
				_pus_mat.emission_energy_multiplier = 0.3
			b.material_override = _pus_mat
			var a := q * TAU / 5.0
			b.position = Vector3(cos(a) * 0.36, -0.35 + 0.18 * (q % 3), sin(a) * 0.3)
			env.add_child(b)
		v.env = env
	return v


## The zombie clips carry root motion in the hips (the office worker's Walk drifts up to 1.3 m forward, then
## snaps back; Crawl 2 m): the model wandered ahead of where the coworker IS on the server, so a person aiming at
## the body they see missed (owner 2026-12-06: "bullets aren't going where I aim"). Flatten the hips' x / z to
## their first key in every clip but the deaths (once per Animation resource; the models share them).
static func strip_root(ap: AnimationPlayer) -> void:
	for nm in ap.get_animation_list():
		var a: Animation = ap.get_animation(nm)
		if a == null or a.has_meta("dl_rooted") or str(nm).to_lower().contains("die"):
			continue
		a.set_meta("dl_rooted", true)
		for t in a.get_track_count():
			if a.track_get_type(t) != Animation.TYPE_POSITION_3D or not str(a.track_get_path(t)).to_lower().ends_with("hips"):
				continue
			if a.track_get_key_count(t) == 0:
				continue
			var k0: Vector3 = a.track_get_key_value(t, 0)
			for k in a.track_get_key_count(t):
				var v: Vector3 = a.track_get_key_value(t, k)
				a.track_set_key_value(t, k, Vector3(k0.x, v.y, k0.z))


## Shared meshes / materials for the per-coworker bits (eyes, pustules): new ones per coworker were new GPU
## resources in the frame a wave arrived (2026-12-05 perf pass: Deadline's 41 ms p99 spikes on the PC).
static var _spheres := {}
static var _pus_mat: StandardMaterial3D = null


static func _sphere(r: float) -> SphereMesh:
	var key := snappedf(r, 0.001)
	if not _spheres.has(key):
		var sm := SphereMesh.new()
		sm.radius = r
		sm.height = r * 2.0
		sm.radial_segments = 12
		sm.rings = 6
		_spheres[key] = sm
	return _spheres[key]


static func _tint_mat(k: int) -> StandardMaterial3D:
	# a light wash per type over the zombie's own colours: the BLOATER sickly yellow-green, the TEST SUBJECT
	# hospital-pale, the DRAGGER bruised dark, PATIENT ZERO blood red; plain infected none
	var col: Color = [Color(0, 0, 0, 0.0), Color(0.55, 0.65, 0.1, 0.35), Color(0.15, 0.1, 0.1, 0.18),
		Color(0.12, 0.08, 0.16, 0.35), Color(0.85, 0.9, 0.95, 0.3), Color(0.5, 0.03, 0.02, 0.35)][k]
	if col.a <= 0.0:
		return null
	if not _tints.has(k):
		var m := StandardMaterial3D.new()
		m.albedo_color = col
		m.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		_tints[k] = m
	return _tints[k]


## A hit makes the coworker puff up for a moment (cheap, readable feedback).
func _set_flash(v: Dictionary, on: bool) -> void:
	var n: Node3D = v.n
	n.scale = Vector3.ONE * (1.06 if on else 1.0)


## Cosmetic death: thrown along the hit, falls over, then a burst of blood. Local only.
func _tumble(v: Dictionary, dir: Vector2, force: float) -> void:
	var n: Node3D = v.n
	if _ragdolls >= 12 or not is_inside_tree():
		Fx.spawn(self, "poof", n.position + Vector3.UP, 0.8)
		n.queue_free()
		return
	_ragdolls += 1
	var ap: AnimationPlayer = v.get("ap")
	var die := _clip(v, "die") if ap != null else ""
	if die != "":
		ap.speed_scale = 1.3
		ap.play(die, 0.05)
	var fly := clampf(1.0 + force * 0.35, 1.0, 7.0)
	var end: Vector3 = n.position + Vector3(dir.x, 0, dir.y) * fly
	end.y = 0.0
	var tw := n.create_tween()
	tw.set_parallel(true)
	tw.tween_property(n, "position:x", end.x, 0.55).set_ease(Tween.EASE_OUT)
	tw.tween_property(n, "position:z", end.z, 0.55).set_ease(Tween.EASE_OUT)
	var up := minf(0.4 + force * 0.08, 2.2)
	tw.tween_property(n, "position:y", up, 0.25).set_ease(Tween.EASE_OUT)
	tw.chain().tween_property(n, "position:y", 0.0, 0.3).set_ease(Tween.EASE_IN)
	tw.chain().tween_interval(0.9)
	tw.chain().tween_callback(func():
		_paper(n.position + Vector3.UP * 0.5)
		_ragdolls -= 1
		n.queue_free())
	if force > 3.0:
		Audio.at("impact", n.position, 0.6, 1.2)


func _paper(pos: Vector3) -> void:
	if not is_inside_tree():
		return
	# (adult re-theme: a dark blood burst, not paperwork)
	var cols := [[0.0, Color(0.55, 0.03, 0.02, 1.0)], [0.6, Color(0.35, 0.02, 0.02, 0.9)], [1.0, Color(0.2, 0.02, 0.02, 0.0)]]
	var p := Fx.emitter({"one_shot": true, "burst": 0.95, "life": 0.9, "sphere": 0.3, "spread": 80.0, "grav": Vector3(0, -9.0, 0),
		"damp": 1.0, "amount": 22, "vel": [1.5, 4.0], "scale": [0.08, 0.2], "colors": cols})
	add_child(p)
	p.global_position = pos
	p.emitting = true
	p.finished.connect(p.queue_free)
	Audio.at("splat", pos, 0.5, 0.8)
