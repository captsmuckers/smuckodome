extends Node3D
## FLOOR IS LAVA critters (owner 2026-12-08: "a random chance for an enemy to spawn in the levels... an actual
## model, themed for the floor... ideally a random chance for an enemy per floor").
##
## Who: each floor from the kitchen-level up (k >= 1, not the roof) may get ONE critter. The choice comes from
## the tower seed (plan(): Seeded stream ("enemy", k): one roll against the ENEMIES setting, then a pick from
## the room's kinds), so every peer agrees without sending it; the server still sends the kind in its packet.
## OFF 0 / SOME 35% / LOTS 70% per floor (the same roll, so a LOTS tower has every SOME critter and more).
## What, per room (procgen.gd THEMES): garage rat / raccoon, kitchen rat / wasp, kids' room wind-up robot,
## laundry ghost (a sheet), living room cat / dog, library bat / ghost, attic spider / raccoon (the garage is
## always floor 1, which never gets one: its rat / raccoon are there for a tower that moves it). Real CC0 animated
## models (models/critters, models/lunch; models/CREDITS.txt).
## When: floor k's critter turns up (a puff and its call) when floor k-1's hatches open, with the furniture.
## How it plays: a nuisance, never a kill. It wanders its own floor (ground kinds on the floor and low
## furniture, hopping up to HOP high; fliers anywhere under the ceiling), notices someone dry on its floor
## (NOTICE_R, in sight: its call), chases, winds up in front of you (TELL: the attack clip and a hiss), then
## lunges: a hit knocks you away and up (knock(), off a ladder / out of a mantle), which can drop you off a
## perch. Then it backs off (COOLDOWN) and leaves you alone a while (IMMUNE). It has no collider (it never
## blocks a ledge, a ladder or a hatch) and it won't idle on the way up (its wander goals avoid the route
## waypoints and the hatches; LINGER moves it on). When the lava comes up its floor a ground critter is caught
## (sizzle, it sinks), a flier rises to the ceiling and pops. It never leaves its floor (clamped to the room).
## Network (the Deadline crowd way, games/deadline/crowd.gd): server dictionaries, one 10 Hz packet to the
## audience (11 bytes a critter), clients interpolate and animate their own model and make the sounds from the
## states they see. A late joiner draws it from the next packet. This node is made in build_static on every
## peer (its RPC path lines up); it is the mode's child, so a mode switch frees everything.
## Labs: en_lab.gd (lava_en_plan, lava_en_net, lava_en_off, lava_en_clean, lava_en_bots).

const Models = preload("res://scripts/models.gd")
const Build = preload("res://scripts/build.gd")
const Fx = preload("res://scripts/fx.gd")
const Audio = preload("res://scripts/audio.gd")
const Seeded = preload("res://scripts/procgen/seeded.gd")

const CHANCE := {"off": 0.0, "some": 0.35, "lots": 0.7}
## Per room (procgen.gd THEMES order: garage, kitchen, kids, laundry, living, library, attic).
const THEME_KINDS := [["rat", "raccoon"], ["rat", "wasp"], ["robot"], ["ghost"], ["cat", "dog"], ["bat", "ghost"], ["spider", "raccoon"]]
const KIND_IDS := ["rat", "raccoon", "wasp", "robot", "ghost", "cat", "dog", "bat", "spider"]
## model: the .glb; fit: its box (m; 0 = free); fly; spd: [wander, chase] m/s; hop: highest step up (ground);
## push: [away m/s, up m/s, knock s]; voice: its call (audio/<voice>); pitch; yaw: the model's turn (deg) so it
## faces +z; lift: a flier's body over its point; clips: logical -> clip names (the first the model has).
const KINDS := {
	"rat": {"model": "critters/rat", "fit": Vector3(0, 0, 0.85), "fly": false, "spd": [1.5, 3.8], "hop": 1.6,
		"push": [5.0, 2.8, 0.35], "voice": "fil_en_squeak", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Rat_Idle"], "walk": ["Rat_Walk"], "run": ["Rat_Run"], "attack": ["Rat_Attack"], "jump": ["Rat_Jump"], "die": ["Rat_Death"]}},
	"raccoon": {"model": "critters/raccoon", "fit": Vector3(0, 0, 1.7), "fly": false, "spd": [1.3, 3.5], "hop": 2.0,
		"push": [6.0, 3.0, 0.45], "voice": "fil_en_hiss", "pitch": 1.1, "yaw": 0.0,
		"clips": {"idle": ["Idle", "Idle_Eating"], "walk": ["Walk"], "run": ["Run"], "attack": ["Headbutt"], "jump": ["Jump_Loop"], "die": ["Death"]}},
	"wasp": {"model": "critters/wasp", "fit": Vector3(0.75, 0, 0.75), "fly": true, "spd": [1.8, 3.4], "lift": 0.0,
		"push": [4.5, 2.6, 0.55], "voice": "fil_en_buzz", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Wasp_Flying"], "walk": ["Wasp_Flying"], "run": ["Wasp_Flying"], "attack": ["Wasp_Attack"], "die": ["Wasp_Death"]}},
	"robot": {"model": "lunch/windup-robot", "fit": Vector3(0, 0.95, 0), "fly": false, "spd": [1.0, 2.5], "hop": 1.0,
		"push": [6.5, 3.0, 0.4], "voice": "fil_en_whir", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Robot_Idle"], "walk": ["Robot_Walking"], "run": ["Robot_Running"], "attack": ["Robot_Punch"], "jump": ["Robot_Jump"], "die": ["Robot_Death"]}},
	"ghost": {"model": "critters/ghost", "fit": Vector3(0, 1.3, 0), "fly": true, "spd": [1.0, 2.7], "lift": 0.0,
		"tint": {"Ghost_Main": Color(0.9, 0.92, 0.97)},   # (a pale sheet, not the model's purple)
		"push": [5.0, 4.0, 0.6], "voice": "fil_en_boo", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Flying_Idle"], "walk": ["Flying_Idle"], "run": ["Fast_Flying"], "attack": ["Headbutt", "Punch"], "die": ["Death"]}},
	"cat": {"model": "lunch/alley-cat", "fit": Vector3(0, 0, 0.95), "fly": false, "spd": [1.4, 4.0], "hop": 2.4,
		"push": [5.5, 3.0, 0.4], "voice": "fil_en_hiss", "pitch": 1.35, "yaw": 0.0,
		"clips": {"idle": ["Idle", "Idle_Eating"], "walk": ["Walk"], "run": ["Run"], "attack": ["Headbutt"], "jump": ["Jump_Loop"], "die": ["Death"]}},
	"dog": {"model": "lunch/pup", "fit": Vector3(0, 0, 1.05), "fly": false, "spd": [1.6, 3.8], "hop": 1.6,
		"push": [7.0, 3.0, 0.45], "voice": "fil_en_bark", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Idle", "Idle_Eating"], "walk": ["Walk"], "run": ["Run"], "attack": ["Headbutt"], "jump": ["Jump_Loop"], "die": ["Death"]}},
	"bat": {"model": "critters/bat", "fit": Vector3(0, 0.9, 0), "fly": true, "spd": [2.2, 3.6], "lift": 0.0,
		"push": [4.5, 2.5, 0.4], "voice": "fil_en_screech", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Bat_Flying"], "walk": ["Bat_Flying"], "run": ["Bat_Flying"], "attack": ["Bat_Attack", "Bat_Attack2"], "die": ["Bat_Death"]}},
	"spider": {"model": "critters/spider", "fit": Vector3(1.25, 0, 0), "fly": false, "spd": [1.2, 3.3], "hop": 2.2,
		"push": [5.5, 3.0, 0.6], "voice": "fil_en_skitter", "pitch": 1.0, "yaw": 0.0,
		"clips": {"idle": ["Spider_Idle"], "walk": ["Spider_Walk"], "run": ["Spider_Walk"], "attack": ["Spider_Attack"], "jump": ["Spider_Jump"], "die": ["Spider_Death"]}},
}

enum { S_WANDER, S_NOTICE, S_CHASE, S_TELL, S_STRIKE, S_BACK, S_HOP, S_DIE, S_SPAWN }
const SEND_HZ := 10.0
const NOTICE_R := 7.0          # m: someone dry on its floor this close and in sight
const LOSE_R := 11.0
const NOTICE_T := 0.6          # s: it stops and stares (its call) before it goes for you
const CHASE_MAX := 9.0         # s: then it gives up and backs off
const TELL_R := 1.35           # m (flat) from you: it winds up...
const TELL_T := 0.55           # s: ...this long (the attack clip starts, a hiss)...
const STRIKE_T := 0.35         # s: ...then lunges...
const LUNGE := 5.5             # m/s
const HIT_R := 1.15            # m (flat, from your middle) during the lunge: hit
const COOLDOWN := 4.5          # s: after a strike (hit or miss) it backs off, no chasing
const IMMUNE := 7.0            # s: and leaves the one it hit alone this long
const STEP := 0.45             # m: a ground critter walks up this without a hop
const HOP_T := 0.5             # s per hop
const LINGER := 2.5            # s near a route waypoint / hatch while wandering, then it moves on
const ROUTE_CLEAR := 1.4       # m (flat) its wander goals keep from route waypoints and hatches
const R := 0.35                # body radius (walls)
const WALL_IN := 0.5           # m it keeps from the room's walls
const ROOF_GAP := 0.7          # m a flier keeps under the ceiling

var mode                       # the Floor Is Lava mode
var level := "some"            # SERVER: the ENEMIES setting this round
var plan_kinds: Array = []     # per floor (0..NF-1): "" or the kind (plan())
var en := {}                   # SERVER: id -> critter
var _next := 1
var _send_t := 0.0
var _tail := 0.0               # keep sending this long after the last one goes (clients clear)
var _space: PhysicsDirectSpaceState3D = null
var _ex: Array = []            # RIDs the rays skip (players)
var hits := 0                  # SERVER: (labs) knockbacks so far
var hit_log: Array = []        # SERVER: (labs) [pid, kind, floor, clock]
var spawned: Array = []        # SERVER: (labs) [floor, kind] in spawn order
var gone: Array = []           # SERVER: (labs) [floor, kind, how]
var hold := false              # SERVER: (labs) nobody moves (still sent)
var lab_post := Callable()     # SERVER: (labs) called every tick, every phase
var lab_rep := {}              # SERVER: (labs) the --join client's newest report


## Which floors get a critter, and which: the same on every peer for (seed, rooms, setting).
static func plan(seed: int, order: Array, lvl: String, nf: int) -> Array:
	var out: Array = []
	var ch: float = CHANCE.get(lvl, CHANCE.some)
	for k in nf:
		var kind := ""
		if k >= 1 and k < order.size():
			var s := Seeded.new(seed, ["enemy", k])
			var roll := s.f(0.0, 1.0)
			var kinds: Array = THEME_KINDS[clampi(int(order[k]), 0, THEME_KINDS.size() - 1)]
			var pick: String = s.pick(kinds)
			if roll < ch:
				kind = pick
		out.append(kind)
	return out


# ================================================================== server

## A new round: everything goes, the plan for this tower and setting is made.
func reset(lvl: String) -> void:
	clear_all()
	level = lvl if CHANCE.has(lvl) else "some"
	plan_kinds = plan(mode.tower_seed, mode.order, level, mode.NF)
	hits = 0
	hit_log.clear()
	spawned.clear()
	gone.clear()


func clear_all() -> void:
	if not en.is_empty():
		_tail = 1.0
	en.clear()


func alive() -> int:
	return en.size()


## Floor f's hatches opened: floor f + 1's critter (if it has one) turns up.
func floor_opened(f: int) -> void:
	var k := f + 1
	if k < 1 or k >= plan_kinds.size() or str(plan_kinds[k]) == "":
		return
	for e in en.values():
		if int(e.k) == k:
			return
	spawn(str(plan_kinds[k]), k)


## A critter of `kind` on floor k (at `at`, or a free spot away from where people come up).
func spawn(kind: String, k: int, at = null) -> int:
	if not KINDS.has(kind):
		return 0
	_prep()
	var d: Dictionary = KINDS[kind]
	var fly: bool = d.fly
	var pos: Vector3 = at if at != null else _spawn_spot(k, fly)
	var id := _next
	_next = _next % 250 + 1
	var e := {"id": id, "kind": kind, "k": k, "pos": pos, "yaw": randf() * TAU, "st": S_SPAWN, "st_t": 0.0,
		"vy": 0.0, "goal": pos, "tgt": 0, "t_chase": 0.0, "imm": {}, "linger": 0.0, "stuck_t": 0.0,
		"stuck_p": pos, "detour": Vector3.ZERO, "detour_t": 0.0, "hop": {}, "fly": fly, "bob": randf() * TAU}
	en[id] = e
	spawned.append([k, kind])
	_goal(e)
	return id


func tick(dt: float) -> void:
	if lab_post.is_valid():
		lab_post.call(dt)
	if mode.phase != "play":
		if not en.is_empty():
			clear_all()
	else:
		_prep()
		for id in (en.keys() if not hold else []):
			var e: Dictionary = en[id]
			_step(e, dt)
			if e.get("dead", false):
				en.erase(id)
	_send_t -= dt
	_tail -= dt
	if _send_t <= 0.0 and (not en.is_empty() or _tail > 0.0):
		_send_t = 1.0 / SEND_HZ
		send()


func _prep() -> void:
	_space = mode.get_world_3d().direct_space_state
	_ex.clear()
	for p in mode.players():
		_ex.append(p.get_rid())


func _B(k: int) -> float:
	return k * mode.FH


func _state(e: Dictionary, st: int) -> void:
	e.st = st
	e.st_t = 0.0


func _step(e: Dictionary, dt: float) -> void:
	e.st_t = float(e.st_t) + dt
	for pid in (e.imm as Dictionary).keys():
		e.imm[pid] = float(e.imm[pid]) - dt
		if float(e.imm[pid]) <= 0.0:
			e.imm.erase(pid)
	var k := int(e.k)
	var d: Dictionary = KINDS[e.kind]
	var pos: Vector3 = e.pos
	# the lava
	if int(e.st) != S_DIE:
		var caught: bool = mode.lava_y > pos.y - 0.05 if not e.fly else mode.lava_y > _B(k) + 0.2
		if caught:
			_state(e, S_DIE)
			e.tgt = 0
			if not e.fly:
				mode.game.sfx("fil_sizzle", pos + Vector3.UP * 0.3, 0.9)
				mode.game.fx("steam", pos + Vector3.UP * 0.4, 0.6)
	match int(e.st):
		S_SPAWN:
			if float(e.st_t) > 0.8:
				_state(e, S_WANDER)
		S_WANDER:
			_wander(e, d, dt)
		S_NOTICE:
			var p = _target(e)
			if p == null:
				_state(e, S_WANDER)
			else:
				_face(e, p.global_position - pos, dt)
				if float(e.st_t) > NOTICE_T:
					_state(e, S_CHASE)
					e.t_chase = 0.0
		S_CHASE:
			_chase(e, d, dt)
		S_TELL:
			var p = _target(e)
			if p == null:
				_state(e, S_BACK)
				_back_goal(e, null)
			else:
				_face(e, p.global_position - pos, dt * 2.0)
				if e.fly:   # a flier hangs at your chest height, drawing back a little
					var want: float = p.global_position.y + 0.1
					e.pos = _fly_move(e, Vector3(0, want - pos.y, 0) - _flat_dir(p.global_position - pos) * 0.4, 1.5, dt)
				if float(e.st_t) > TELL_T:
					_state(e, S_STRIKE)
					var to: Vector3 = p.global_position - pos
					e["lunge"] = _flat_dir(to) if not e.fly else (to + Vector3.DOWN * 0.2).normalized()
		S_STRIKE:
			var dir: Vector3 = e.get("lunge", Vector3.FORWARD)
			if e.fly:
				e.pos = _fly_move(e, dir, LUNGE, dt)
			else:
				e.pos = _ground_move(e, d, dir, LUNGE, dt, false)
			var p = _target(e)
			if p != null and _touching(e, p):
				_hit(e, p, d)
				_state(e, S_BACK)
				_back_goal(e, p)
			elif float(e.st_t) > STRIKE_T:
				_state(e, S_BACK)
				_back_goal(e, p)
		S_BACK:
			var to: Vector3 = (e.goal as Vector3) - pos
			if to.length() > 0.4:
				var sp: float = float(d.spd[0]) * 1.4
				e.pos = _fly_move(e, to.normalized(), sp, dt) if e.fly else _ground_move(e, d, _flat_dir(to), sp, dt, true)
				_face(e, to, dt)
			if float(e.st_t) > COOLDOWN:
				e.tgt = 0
				_state(e, S_WANDER)
				_goal(e)
		S_HOP:
			_hop_tick(e, dt)
		S_DIE:
			if e.fly:
				var top: float = _B(k) + mode.CLEAR - ROOF_GAP
				e.pos = Vector3(pos.x, minf(top, pos.y + 2.5 * dt), pos.z)
				if pos.y >= top - 0.05 or float(e.st_t) > 3.0:
					mode.game.fx("poof", pos, 0.7)
					gone.append([k, e.kind, "fled"])
					e["dead"] = true
			else:
				e.pos = pos + Vector3.DOWN * 0.35 * dt
				if float(e.st_t) > 1.6:
					mode.game.fx("steam", pos + Vector3.UP * 0.2, 0.5)
					gone.append([k, e.kind, "sank"])
					e["dead"] = true
	_keep_in(e)


func _keep_in(e: Dictionary) -> void:
	var k := int(e.k)
	var p: Vector3 = e.pos
	p.x = clampf(p.x, -mode.HX + WALL_IN, mode.HX - WALL_IN)
	p.z = clampf(p.z, -mode.HZ + WALL_IN, mode.HZ - WALL_IN)
	var lo: float = _B(k) - (2.0 if int(e.st) == S_DIE else 0.0)
	p.y = clampf(p.y, lo, _B(k) + mode.CLEAR - ROOF_GAP)
	e.pos = p


# ------------------------------------------------------------------ behaviour

func _wander(e: Dictionary, d: Dictionary, dt: float) -> void:
	var pos: Vector3 = e.pos
	# someone to bother?
	var p = _spot(e)
	if p != null:
		e.tgt = p.peer_id
		_state(e, S_NOTICE)
		return
	var to: Vector3 = (e.goal as Vector3) - pos
	var flat := Vector3(to.x, 0, to.z)
	var arrived: bool = flat.length() < 0.5 and (not e.fly or absf(to.y) < 0.6)
	if arrived:
		# a beat there (idle), then somewhere else
		e["rest"] = float(e.get("rest", randf_range(1.0, 3.0))) - dt
		if float(e.rest) <= 0.0:
			e.erase("rest")
			_goal(e)
	else:
		var sp: float = float(d.spd[0])
		if e.fly:
			e.pos = _fly_move(e, to.normalized(), sp, dt)
		else:
			e.pos = _ground_move(e, d, _flat_dir(to), sp, dt, true)
		_face(e, to, dt)
	# don't hang about on the way up
	if _near_route(e.k, e.pos):
		e.linger = float(e.linger) + dt
		if float(e.linger) > LINGER:
			e.linger = 0.0
			e.erase("rest")
			_goal(e)
	else:
		e.linger = 0.0
	_stuck_check(e, dt)


func _chase(e: Dictionary, d: Dictionary, dt: float) -> void:
	var p = _target(e)
	e.t_chase = float(e.t_chase) + dt
	if p == null or float(e.t_chase) > CHASE_MAX:
		_state(e, S_BACK)
		_back_goal(e, p)
		return
	var pos: Vector3 = e.pos
	var pp: Vector3 = p.global_position
	var to := pp - pos
	var flat := Vector3(to.x, 0, to.z)
	var feet := pp.y - 0.85
	if flat.length() < TELL_R and (e.fly or (feet - pos.y) < 1.0 and (feet - pos.y) > -0.6):
		_state(e, S_TELL)
		return
	var sp: float = float(d.spd[1])
	if e.fly:
		var aim := pp + Vector3.UP * 0.1 - pos
		e.pos = _fly_move(e, aim.normalized(), sp, dt)
	else:
		# you're up on something it can hop onto, near: hop at you
		if feet - pos.y > STEP and feet - pos.y <= float(d.hop) and flat.length() < 2.6 and _ground_ok(e) and int(e.st) == S_CHASE:
			var land := _landing(e, pp)
			if land != Vector3.INF:
				_start_hop(e, land)
				return
		e.pos = _ground_move(e, d, _flat_dir(to), sp, dt, false)
	_face(e, to, dt)
	_stuck_check(e, dt)


## Someone it would go for: dry, on its floor, near, in sight, not one it just hit.
func _spot(e: Dictionary):
	var best = null
	var bd := NOTICE_R
	var pos: Vector3 = e.pos
	for p in mode.players():
		if not _fair_game(e, p):
			continue
		var dd: float = (p.global_position as Vector3).distance_to(pos)
		if dd < bd and _sees(e, p):
			bd = dd
			best = p
	return best


func _fair_game(e: Dictionary, p) -> bool:
	var pid: int = p.peer_id
	if mode.toast.has(pid) or p.eliminated or p.collision_layer == mode.LURK_LAYER or (e.imm as Dictionary).has(pid):
		return false
	var feet: float = p.global_position.y - 0.85
	if mode.floor_of(feet) != int(e.k) or feet < mode.lava_y + 0.05:
		return false
	return absf(p.global_position.x) < mode.HX + 0.5 and absf(p.global_position.z) < mode.HZ + 0.5


## The current target if it's still fair game and near enough, else null.
func _target(e: Dictionary):
	var pid := int(e.tgt)
	if pid == 0:
		return null
	var p = mode.game.players_by_peer.get(pid)
	if p == null or not is_instance_valid(p) or not _fair_game(e, p):
		return null
	if (p.global_position as Vector3).distance_to(e.pos) > LOSE_R:
		return null
	return p


func _sees(e: Dictionary, p) -> bool:
	var eye: Vector3 = (e.pos as Vector3) + Vector3.UP * (0.0 if e.fly else 0.4)
	var hit := _ray(eye, p.global_position + Vector3.UP * 0.3)
	return hit.is_empty()


func _touching(e: Dictionary, p) -> bool:
	var pos: Vector3 = e.pos
	var pp: Vector3 = p.global_position
	var flat := Vector2(pp.x - pos.x, pp.z - pos.z).length()
	var feet := pp.y - 0.85
	var y: float = pos.y
	return flat < HIT_R and y > feet - 0.5 and y < feet + 1.9


func _hit(e: Dictionary, p, d: Dictionary) -> void:
	var pid: int = p.peer_id
	var pos: Vector3 = e.pos
	var away := Vector3(p.global_position.x - pos.x, 0, p.global_position.z - pos.z)
	away = away.normalized() if away.length() > 0.05 else Vector3(sin(float(e.yaw)), 0, cos(float(e.yaw)))
	var push: Array = d.push
	if p.get("parkour") != null:
		p._parkour_off()   # (off a ladder / rope, out of a mantle)
	var v: Vector3 = p.linear_velocity
	p.linear_velocity = Vector3(away.x * float(push[0]), maxf(v.y, 0.0) + float(push[1]), away.z * float(push[0]))
	p.knock(float(push[2]))
	e.imm[pid] = IMMUNE
	hits += 1
	hit_log.append([pid, e.kind, int(e.k), snappedf(mode._clock, 0.1)])
	var at: Vector3 = p.global_position
	mode.game.sfx("slap", at, 0.9, randf_range(0.9, 1.1))
	mode.game.sfx(str(d.voice), pos + Vector3.UP * 0.3, 0.8, float(d.pitch) * 1.25)
	mode.game.sfx("oof", at, 0.7)
	# a bot knocked off its route starts it again from wherever it lands (it skips ahead if it's still up)
	var pl: Dictionary = mode._bot_plan.get(pid, {})
	if not pl.is_empty():
		pl.i = 0
		pl.t = 0.0


# ------------------------------------------------------------------ goals

## A new wander goal: fliers somewhere in the air over the room (often over a perch), ground critters a spot
## on the floor or low furniture; never by a route waypoint or a hatch.
func _goal(e: Dictionary) -> void:
	var k := int(e.k)
	var B := _B(k)
	var pos: Vector3 = e.pos
	for tries in 12:
		var c: Vector3
		if e.fly:
			c = Vector3(randf_range(-mode.HX + 1.5, mode.HX - 1.5), B + randf_range(1.6, mode.CLEAR - 1.4), randf_range(-mode.HZ + 1.5, mode.HZ - 1.5))
			if not _ray(pos, c).is_empty() and tries < 10:
				continue   # (somewhere it can fly to straight)
		else:
			c = Vector3(clampf(pos.x + randf_range(-7.0, 7.0), -mode.HX + 1.0, mode.HX - 1.0), B, clampf(pos.z + randf_range(-5.0, 5.0), -mode.HZ + 1.0, mode.HZ - 1.0))
			var g := _ground_at(c.x, c.z, B + 1.2, B - 0.2)
			if g < B - 0.1:
				continue   # (an open hatch)
			c.y = g
		if _near_route(k, c) and tries < 11:
			continue
		e.goal = c
		return
	e.goal = pos


## Somewhere to back off to: away from whoever it went for.
func _back_goal(e: Dictionary, p) -> void:
	var pos: Vector3 = e.pos
	var away := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1))
	if p != null and is_instance_valid(p):
		away = Vector3(pos.x - p.global_position.x, 0, pos.z - p.global_position.z)
	away = away.normalized() if away.length() > 0.05 else Vector3.RIGHT
	var g := pos + away * 4.0
	if e.fly:
		g.y = pos.y + randf_range(0.5, 1.5)
	else:
		var gy := _ground_at(g.x, g.z, pos.y + 0.5, _B(int(e.k)) - 0.2)
		g.y = gy if gy > _B(int(e.k)) - 0.1 else pos.y
	e.goal = g


func _near_route(k: int, at: Vector3) -> bool:
	if k < mode.routes.size():
		for r in mode.routes[k]:
			for w in r:
				var wp: Vector3 = w.p
				if absf(wp.y - at.y) < 1.6 and Vector2(wp.x - at.x, wp.z - at.z).length() < ROUTE_CLEAR:
					return true
	for kk in [k - 1, k]:
		if kk >= 0 and kk < mode.holes.size():
			for h in mode.holes[kk]:
				if absf(float(h[0]) - at.x) < float(h[2]) * 0.5 + ROUTE_CLEAR and absf(float(h[1]) - at.z) < float(h[3]) * 0.5 + ROUTE_CLEAR:
					return true
	return false


func _spawn_spot(k: int, fly: bool) -> Vector3:
	var B := _B(k)
	var best := Vector3(0, B, 0)
	var best_d := -1.0
	for tries in 24:
		var c := Vector3(randf_range(-mode.HX + 1.5, mode.HX - 1.5), B, randf_range(-mode.HZ + 1.5, mode.HZ - 1.5))
		var g := _ground_at(c.x, c.z, B + 1.0, B - 0.2)
		if g < B - 0.1 or g > B + 0.6:
			continue
		c.y = g if not fly else B + randf_range(2.5, 4.5)
		if _near_route(k, c):
			continue
		# as far as it can from where people come up (floor k-1's hatches)
		var dmin := 99.0
		if k - 1 >= 0 and k - 1 < mode.holes.size():
			for h in mode.holes[k - 1]:
				dmin = minf(dmin, Vector2(float(h[0]) - c.x, float(h[1]) - c.z).length())
		if dmin > best_d:
			best_d = dmin
			best = c
	return best


# ------------------------------------------------------------------ moving

func _flat_dir(v: Vector3) -> Vector3:
	var f := Vector3(v.x, 0, v.z)
	return f.normalized() if f.length() > 0.001 else Vector3.ZERO


func _face(e: Dictionary, v: Vector3, dt: float) -> void:
	var f := Vector3(v.x, 0, v.z)
	if f.length() < 0.05:
		return
	e.yaw = lerp_angle(float(e.yaw), atan2(f.x, f.z), clampf(dt * 8.0, 0.0, 1.0))


func _ray(a: Vector3, b: Vector3) -> Dictionary:
	if _space == null:
		return {}
	var q := PhysicsRayQueryParameters3D.create(a, b, 1)
	q.exclude = _ex
	return _space.intersect_ray(q)


## The top of whatever's under (x, z) between from_y and to_y (a floor-ish face), or -INF.
func _ground_at(x: float, z: float, from_y: float, to_y: float) -> float:
	var h := _ray(Vector3(x, from_y, z), Vector3(x, to_y, z))
	if h.is_empty() or (h.normal as Vector3).y < 0.6:
		return -INF
	return (h.position as Vector3).y


func _ground_ok(e: Dictionary) -> bool:
	return absf(float(e.vy)) < 0.01


## A ground critter's step: walk dir * spd, up small steps, down edges (it falls), round what's in the way.
## `wander`: a blocked step picks a new goal; else (chasing) it hops onto what's in the way when it can.
func _ground_move(e: Dictionary, d: Dictionary, dir: Vector3, spd: float, dt: float, wander: bool) -> Vector3:
	var pos: Vector3 = e.pos
	var k := int(e.k)
	var B := _B(k)
	# falling (walked off something)
	var under := _ground_at(pos.x, pos.z, pos.y + 0.1, B - 0.3)
	if under < pos.y - 0.03:
		e.vy = float(e.vy) - 18.0 * dt
		var ny := pos.y + float(e.vy) * dt
		if ny <= under:
			ny = under
			e.vy = 0.0
		pos.y = maxf(ny, B)
		if pos.y <= B + 0.001:
			e.vy = 0.0
	else:
		e.vy = 0.0
		if under > -INF:
			pos.y = maxf(under, pos.y)
	if dir == Vector3.ZERO:
		return pos
	if float(e.detour_t) > 0.0:
		e.detour_t = float(e.detour_t) - dt
		dir = e.detour
	for turn in [0.0, 0.8, -0.8, 1.6, -1.6, 2.4, -2.4]:
		var dd: Vector3 = dir.rotated(Vector3.UP, turn)
		var nxt := pos + dd * spd * dt
		var blocked := not _ray(pos + Vector3.UP * 0.25, pos + Vector3.UP * 0.25 + dd * (spd * dt + R)).is_empty()
		var g := -INF
		if not blocked:
			g = _ground_at(nxt.x, nxt.z, pos.y + STEP, B - 0.3)
			if g < B - 0.1:
				blocked = true   # an open hatch or the edge of nothing: no
			elif g > pos.y + STEP:
				blocked = true
		if blocked:
			if turn == 0.0 and not wander and _ground_ok(e):
				# chasing: hop up onto what's in the way if it's low enough
				var top := _ground_at(pos.x + dd.x * (R + 0.4), pos.z + dd.z * (R + 0.4), pos.y + float(d.hop) + 0.1, pos.y)
				if top > pos.y + STEP and top <= pos.y + float(d.hop):
					var land := Vector3(pos.x + dd.x * (R + 0.6), top, pos.z + dd.z * (R + 0.6))
					var lg := _ground_at(land.x, land.z, top + 0.3, top - 0.3)
					if lg > -INF:
						land.y = lg
						_start_hop(e, land)
						return pos
			continue
		if turn != 0.0:
			e.detour = dd
			e.detour_t = 0.6
		return Vector3(nxt.x, g if g >= pos.y - 0.03 else pos.y, nxt.z)   # (lower: it falls next tick)
	# boxed in
	if wander:
		_goal(e)
	return pos


## A flier's step: straight at dir, sliding along what it meets, kept under the ceiling.
func _fly_move(e: Dictionary, dir: Vector3, spd: float, dt: float) -> Vector3:
	var pos: Vector3 = e.pos
	if dir.length() < 0.001:
		return pos
	var step := dir.normalized() * minf(spd * dt, dir.length() if dir.length() < 1.0 else spd * dt)
	if dir.length() >= 1.0:
		step = dir.normalized() * spd * dt
	var h := _ray(pos, pos + step + step.normalized() * R)
	if not h.is_empty():
		var n: Vector3 = h.normal
		step = (step - n * step.dot(n)) + Vector3.UP * spd * dt * 0.5
		if not _ray(pos, pos + step + step.normalized() * R).is_empty():
			return pos
	return pos + step


func _landing(e: Dictionary, pp: Vector3) -> Vector3:
	var pos: Vector3 = e.pos
	var toward := _flat_dir(pp - pos)
	var at := Vector3(pp.x, 0, pp.z) - toward * 0.5
	var g := _ground_at(at.x, at.z, pp.y + 0.2, pos.y - 0.2)
	if g == -INF or g <= pos.y + STEP:
		return Vector3.INF
	return Vector3(at.x, g, at.z)


func _start_hop(e: Dictionary, land: Vector3) -> void:
	e.hop = {"from": e.pos, "to": land, "back": int(e.st)}
	_state(e, S_HOP)


func _hop_tick(e: Dictionary, _dt: float) -> void:
	var hp: Dictionary = e.hop
	var a := clampf(float(e.st_t) / HOP_T, 0.0, 1.0)
	var f: Vector3 = hp.from
	var t: Vector3 = hp.to
	var p := f.lerp(t, a)
	p.y += sin(a * PI) * (0.6 + maxf(0.0, t.y - f.y) * 0.35)
	e.pos = p
	_face(e, t - f, 1.0 / 60.0)
	if a >= 1.0:
		e.pos = t
		var back := int(hp.back)
		_state(e, back if back in [S_CHASE, S_WANDER, S_BACK] else S_WANDER)
		if back == S_WANDER:
			_goal(e)


func _stuck_check(e: Dictionary, dt: float) -> void:
	e.stuck_t = float(e.stuck_t) + dt
	if float(e.stuck_t) < 3.0:
		return
	e.stuck_t = 0.0
	var moved := (e.pos as Vector3).distance_to(e.stuck_p)
	e.stuck_p = e.pos
	if moved < 0.4 and not e.has("rest"):
		if int(e.st) == S_CHASE:
			_state(e, S_BACK)
			_back_goal(e, _target(e))
		else:
			_goal(e)


# ------------------------------------------------------------------ network

func send() -> void:
	var buf := PackedByteArray()
	buf.resize(1 + en.size() * 11)
	buf.encode_u8(0, en.size())
	var o := 1
	for id in en:
		var e: Dictionary = en[id]
		var p: Vector3 = e.pos
		buf.encode_u8(o, int(id))
		buf.encode_u8(o + 1, KIND_IDS.find(e.kind))
		buf.encode_u8(o + 2, int(e.st))
		buf.encode_s16(o + 3, clampi(int(round(p.x * 100.0)), -32000, 32000))
		buf.encode_u16(o + 5, clampi(int(round((p.y + 5.0) * 100.0)), 0, 65000))
		buf.encode_s16(o + 7, clampi(int(round(p.z * 100.0)), -32000, 32000))
		buf.encode_u8(o + 9, int(fposmod(float(e.yaw), TAU) / TAU * 255.0))
		buf.encode_u8(o + 10, int(e.k))
		o += 11
	if not Net.dedicated:
		_c_en(buf)
	var peers := multiplayer.get_peers()
	for pid in Net.audience():
		if pid != 1 and peers.has(pid):
			rpc_id(pid, "_c_en", buf)


# ================================================================== client

static var _headless: bool = DisplayServer.get_name() == "headless"
var _v := {}           # id -> {"n", "ap", "kind", "p0", "p1", "t0", "yaw", "st", "fly", "amb"}
var seen := {}         # (labs, every peer) id -> [kind, floor, Vector3 newest, state, packets]
var packets := 0


@rpc("authority", "call_remote", "unreliable_ordered")
func _c_en(buf: PackedByteArray) -> void:
	if buf.size() < 1:
		return
	packets += 1
	var n := buf.decode_u8(0)
	var now := Time.get_ticks_msec() * 0.001
	var here := {}
	var o := 1
	for j in n:
		if o + 11 > buf.size():
			break
		var id := buf.decode_u8(o)
		var ki := buf.decode_u8(o + 1)
		var st := buf.decode_u8(o + 2)
		var to := Vector3(buf.decode_s16(o + 3) / 100.0, buf.decode_u16(o + 5) / 100.0 - 5.0, buf.decode_s16(o + 7) / 100.0)
		var yaw := buf.decode_u8(o + 9) / 255.0 * TAU
		var k := buf.decode_u8(o + 10)
		o += 11
		if ki >= KIND_IDS.size():
			continue
		var kind: String = KIND_IDS[ki]
		here[id] = true
		var sn: Array = seen.get(id, [kind, k, to, st, 0])
		seen[id] = [kind, k, to, st, int(sn[4]) + 1]
		if Net.dedicated or _headless:
			continue
		var v: Dictionary = _v.get(id, {})
		if v.is_empty() or str(v.kind) != kind:
			if not v.is_empty():
				(v.n as Node3D).queue_free()
			v = _make(kind)
			(v.n as Node3D).position = to
			v.p0 = to
			v.st = -1
			_v[id] = v
			if st == S_SPAWN:
				Fx.spawn(self, "poof", to + Vector3.UP * 0.4, 0.7)
		else:
			v.p0 = (v.n as Node3D).position - Vector3.UP * float(v.get("bob_y", 0.0))
		v.p1 = to
		v.t0 = now
		v.yaw = yaw
		if int(v.st) != st:
			_on_state(v, int(v.st), st, to)
			v.st = st
	for id in _v.keys():
		if not here.has(id):
			var v: Dictionary = _v[id]
			if int(v.st) != S_DIE:
				Fx.spawn(self, "poof", (v.n as Node3D).position + Vector3.UP * 0.3, 0.5)
			(v.n as Node3D).queue_free()
			_v.erase(id)
	for id in seen.keys():
		if not here.has(id):
			seen.erase(id)


## The sounds come from what it's doing (no network events of their own): its call when it turns up and when
## it notices you, a hiss / wind-up with the attack clip (TELL), the lava's sizzle when it's caught.
func _on_state(v: Dictionary, _from: int, st: int, at: Vector3) -> void:
	var d: Dictionary = KINDS[v.kind]
	var voice: String = d.voice
	var pitch: float = float(d.pitch)
	match st:
		S_SPAWN:
			Audio.at(voice, at + Vector3.UP * 0.3, 0.9, pitch)
		S_NOTICE:
			Audio.at(voice, at + Vector3.UP * 0.3, 1.0, pitch * randf_range(0.95, 1.08))
		S_TELL:
			Audio.at("fil_en_tell", at + Vector3.UP * 0.3, 0.9, pitch)
		S_DIE:
			if d.fly:
				Audio.at(voice, at, 0.8, pitch * 1.3)


func _make(kind: String) -> Dictionary:
	var d: Dictionary = KINDS[kind]
	var n := Node3D.new()
	add_child(n)
	var body := Node3D.new()
	n.add_child(body)
	body.rotation_degrees.y = float(d.yaw)
	var v := {"n": n, "body": body, "kind": kind, "fly": d.fly, "st": S_WANDER, "amb": randf_range(3.0, 7.0), "phase": randf() * TAU}
	var holder := Models.place(body, str(d.model), Vector3.ZERO, d.fit)
	if holder != null:
		for mat in (d.get("tint", {}) as Dictionary):
			Models.tint(holder, [mat], d.tint[mat])
		if d.fly:   # (its middle on the point: fliers hover round where the server has them)
			var b := Models.bounds(holder)
			holder.position.y = -(b.position.y + b.size.y * 0.5)
		var aps := holder.find_children("*", "AnimationPlayer", true, false)
		if not aps.is_empty():
			var ap: AnimationPlayer = aps[0]
			v.ap = ap
			for lg in ["idle", "walk", "run"]:
				var c := _clip(v, lg)
				if c != "" and ap.get_animation(c).loop_mode == Animation.LOOP_NONE:
					ap.get_animation(c).loop_mode = Animation.LOOP_LINEAR
			var c0 := _clip(v, "idle")
			if c0 != "":
				ap.play(c0)
				ap.seek(randf() * 0.5, true)
		for mi in holder.find_children("*", "MeshInstance3D", true, false):
			(mi as MeshInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
	return v


static var _clips := {}   # kind -> {logical: AnimationPlayer clip name ("" = none)}


func _clip(v: Dictionary, logical: String) -> String:
	var kind: String = v.kind
	var table: Dictionary = _clips.get(kind, {})
	if not table.has(logical):
		var found := ""
		if v.has("ap"):
			var ap: AnimationPlayer = v.ap
			for want in KINDS[kind].clips.get(logical, []):
				for nm in ap.get_animation_list():
					if str(nm) == want or str(nm).ends_with("|" + want) or str(nm).ends_with("/" + want):
						found = str(nm)
						break
				if found != "":
					break
		table[logical] = found
		_clips[kind] = table
	return str(table[logical])


@rpc("any_peer", "call_remote", "reliable")
func _lab_rep(d: Dictionary) -> void:
	if multiplayer.is_server():
		lab_rep = d


func _process(dt: float) -> void:
	if Net.lab == "lava_en_client" and mode != null:
		mode._en_lab().client(dt)
	if _v.is_empty():
		return
	var now := Time.get_ticks_msec() * 0.001
	for id in _v:
		var v: Dictionary = _v[id]
		var n: Node3D = v.n
		var a := clampf((now - float(v.t0)) * SEND_HZ, 0.0, 1.25)
		var p: Vector3 = (v.p0 as Vector3).lerp(v.p1, a)
		var moved: float = Vector2(p.x - n.position.x, p.z - n.position.z).length() + absf(p.y + float(v.get("bob_y", 0.0)) - n.position.y) * 0.3
		var st := int(v.st)
		var bob := 0.0
		if v.fly and st != S_DIE:
			bob = sin(now * 3.1 + float(v.phase)) * 0.12
		v.bob_y = bob
		n.position = p + Vector3.UP * bob
		n.rotation.y = lerp_angle(n.rotation.y, float(v.yaw), clampf(dt * 12.0, 0.0, 1.0))
		_anim(v, moved / maxf(dt, 0.001))
		# now and then its call while it's about (quietly), so you hear it before you see it
		if st == S_WANDER:
			v.amb = float(v.amb) - dt
			if float(v.amb) <= 0.0:
				v.amb = randf_range(5.0, 10.0)
				var d: Dictionary = KINDS[v.kind]
				Audio.at(str(d.voice), n.position + Vector3.UP * 0.3, 0.45, float(d.pitch) * randf_range(0.9, 1.1))


func _anim(v: Dictionary, speed: float) -> void:
	var ap: AnimationPlayer = v.get("ap")
	if ap == null:
		return
	var st := int(v.st)
	var lg := "idle"
	var rate := 1.0
	match st:
		S_TELL, S_STRIKE:
			lg = "attack"
			rate = 0.6 if st == S_TELL else 1.6   # (a slow wind-up, then the snap)
		S_HOP:
			lg = "jump"
		S_DIE:
			lg = "die"
		S_NOTICE, S_SPAWN:
			lg = "idle"
			rate = 1.4
		_:
			if speed > 2.6:
				lg = "run"
				rate = clampf(speed / 3.6, 0.8, 1.6)
			elif speed > 0.25:
				lg = "walk"
				rate = clampf(speed / 1.4, 0.7, 2.0)
	var clip := _clip(v, lg)
	if clip == "" and lg == "jump":
		clip = _clip(v, "run")
	if clip == "":
		clip = _clip(v, "idle")
	ap.speed_scale = rate
	if clip != "" and ap.current_animation != clip:
		if lg == "die" or lg == "attack":
			ap.get_animation(clip).loop_mode = Animation.LOOP_NONE
		ap.play(clip, 0.15)
