extends "res://scripts/modes/mode.gd"
## FIRE WARS (teams, mode id "fire"). Red and Blue houses face each other across the street.
## Grab a molotov from your team's crate, aim with the camera, throw: their house catches fire.
## Fires grow and spread room to room (upstairs faster). Hose your own fires out (grab the nozzle,
## hold throw (RMB/RB) to spray where the camera looks; two on a nozzle keep it steady). Water knocks enemies flat and makes them drop things.
## Cats jump out of burning windows: catch them, bring them to the cat lady for a repair bonus.
## Most house value left after 2.5 min wins. A house that burns down loses on the spot.

const HOUSE_VALUE := 20000
const FRONT_Z := 10.0                 # house fronts at z = -10 (RED) and +10 (BLUE)
const DEPTH := 8.0
const WIDTH := 14.0
const WALL_H := 6.6
const ROOM_X := [-4.5, 0.0, 4.5]
const ROOM_Y := [1.7, 4.7]
const NEIGHBORS := [[1, 3], [0, 2, 4], [1, 5], [0, 4], [1, 3, 5], [2, 4]]
const HYDRANT_X := [-8.5, 8.5]
const HYDRANT_Z := 5.6                # distance from the middle of the street
const CRATE_X := 3.0
const CRATE_Z := 7.0
const TETHER := 15.0
const SPRAY_R := 2.0
const CAT_LADY := Vector3(-16, 0, 0)
const CAT_BONUS := 1500
const MOLOTOV_CAP := 3
const GROW := 0.04                   # fire intensity per second
const SPREAD_T := 8.0
const HOUSE_COLORS := [Color(0.74, 0.36, 0.3), Color(0.5, 0.64, 0.82)]

var fire := [[], []]        # [team][room] intensity 0..1
var soot := [[], []]        # [team][room] 0..1, what the fire left on the wall
var igniter := [[], []]     # [team][room] who lit it
var rooms := [[], []]       # [team][room] entity (visual: flames, glow, soot)
var _spread_t := [[], []]
var damage := [0.0, 0.0]
var bonus := [0, 0]
var hoses: Array = []
var _crate_t := [0.0, 0.0]
var ground_fires := {}      # eid -> {"t": life left, "by": peer}
var cats := {}              # eid -> {"t", "team", "jumped", "landed"}
var _burned := -1           # team whose house burned down
var _t := 0.0
var _soak := {}
var _burn_cd := {}
var _neighbor_t := 10.0
var _neighbor_told := false
var _cat_t := 20.0
# awards
var arson := {}             # peer -> dollars of enemy house burned
var put_out := {}
var hosed := {}             # enemies knocked flat with water
var hosed_mates := {}
var torched := {}           # people set on fire
var own_goals := {}
var caught := {}
var rescued_by := {}
var thrown := {}
var hits := [0, 0]          # molotovs that lit a room, by thrower team
var _cam_set := false


func _init() -> void:
	cam_dist = 8.0
	cam_pitch = -16.0
	title = "FIRE WARS"
	blurb = "Grab a molotov, throw it at their house. Grab a hose, hold throw to spray your fires out.\nHose them, too. Most house left wins."
	time_left = 150.0
	cam_focus = Vector3(0, 1.5, 0)
	cam_offset = Vector3(0, 14, 16)


## RED lives at -z and throws toward +z. f = direction toward the enemy.
func _f(t: int) -> float:
	return 1.0 if t == 0 else -1.0


func front_z(t: int) -> float:
	return -_f(t) * FRONT_Z


func slot(t: int, i: int) -> Vector3:
	return Vector3(ROOM_X[i % 3], ROOM_Y[i / 3], front_z(t) + _f(t) * 0.3)


func crate_pos(t: int) -> Vector3:
	return Vector3(CRATE_X, 0.0, -_f(t) * CRATE_Z)


func value_left(t: int) -> int:
	return maxi(0, HOUSE_VALUE + bonus[t] - int(damage[t]))


func spawn_data(pid: int) -> Dictionary:
	return team_spawn_data(pid)


func spawn_point(pid: int, idx: int) -> Vector3:
	var t := team_of(pid)
	return Vector3(-5.5 + (idx % 3) * 2.0, 1.3, -_f(t) * (7.8 - (idx / 3) * 1.2))


# ------------------------------------------------------------------ level

func build_static() -> void:
	Build.box(self, Vector3(48, 1, 52), Vector3(0, -0.5, 0), GRASS)
	Build.box(self, Vector3(48, 0.02, 8), Vector3(0, 0.01, 0), ASPHALT, Vector3.ZERO, false)
	for z in [-4.4, 4.4]:
		Build.box(self, Vector3(48, 0.12, 0.8), Vector3(0, 0.06, z), Color(0.72, 0.72, 0.7), Vector3.ZERO, false)
	for i in 12:
		Build.box(self, Vector3(1.6, 0.03, 0.15), Vector3(-22 + i * 4.0, 0.025, 0), Color(0.95, 0.85, 0.3), Vector3.ZERO, false)
	for t in 2:
		_build_house(t)
	# The cat lady waits at the end of the street.
	Build.box(self, Vector3(2.6, 0.05, 2.6), CAT_LADY + Vector3(0, 0.04, 0), Color(1.0, 0.6, 0.8, 0.6), Vector3.ZERO, false)
	Build.label(self, "CAT LADY\nbring cats here: +$%d" % CAT_BONUS, CAT_LADY + Vector3(0, 2.8, 0), 48, Color(1, 0.7, 0.9))
	var lady := Build.model(self, "characters/character-female-b", CAT_LADY + Vector3(-1.7, 0, 0), Vector3(0, 1.7, 0), 90.0)
	if lady != null:
		Build.Models.play(lady, "idle")
	Build.collider(self, Vector3(0.6, 1.7, 0.6), CAT_LADY + Vector3(-1.7, 0.85, 0))
	# The fire department showed up and decided to watch.
	if Build.model(self, "car/firetruck", Vector3(17.5, 0, 0), Vector3(7.5, 0, 0), 90.0) != null:
		pass
	Build.collider(self, Vector3(7, 3, 2.6), Vector3(17.5, 1.5, 0))
	if not Net.dedicated:
		# Spray hides where it hits the ground or a house (GPU particle collision; visual only).
		var g := GPUParticlesCollisionBox3D.new()
		g.size = Vector3(48, 1, 52)
		g.position = Vector3(0, -0.5, 0)
		add_child(g)
	Build.surround(self, Vector3(0, 0, 0), Vector2(24, 21), 21, "nswe")


func _build_house(t: int) -> void:
	var f := _f(t)
	var fz := front_z(t)
	var zc := fz - f * DEPTH * 0.5
	var wall: Color = HOUSE_COLORS[t]
	var trim := WHITE
	var team_c: Color = TEAM_COLORS[t]
	Build.box(self, Vector3(WIDTH, WALL_H, DEPTH), Vector3(0, WALL_H * 0.5, zc), wall)
	# Roof: two slabs and an attic fill.
	var rise := DEPTH * 0.5 * tan(deg_to_rad(30.0))
	var slab_l := DEPTH * 0.5 / cos(deg_to_rad(30.0)) + 0.7
	var roof_c := Color(0.3, 0.22, 0.2) if t == 0 else Color(0.22, 0.25, 0.32)
	for s in [-1.0, 1.0]:
		Build.box(self, Vector3(WIDTH + 1.0, 0.25, slab_l), Vector3(0, WALL_H + rise * 0.5 + 0.1, zc + s * DEPTH * 0.25), roof_c, Vector3(s * 30.0, 0, 0))
	Build.box(self, Vector3(WIDTH - 0.3, rise * 0.55, DEPTH * 0.45), Vector3(0, WALL_H + rise * 0.27, zc), wall.darkened(0.1))
	Build.box(self, Vector3(0.9, 2.2, 0.9), Vector3(4.5, WALL_H + rise + 0.4, zc + f * 1.0), Color(0.55, 0.3, 0.25))
	# Front: floor trim, corner boards, windows with shutters, the door.
	var out := fz + f * 0.06
	Build.box(self, Vector3(WIDTH + 0.1, 0.2, 0.14), Vector3(0, 3.2, out), trim, Vector3.ZERO, false)
	Build.box(self, Vector3(WIDTH + 0.1, 0.2, 0.14), Vector3(0, WALL_H - 0.1, out), trim, Vector3.ZERO, false)
	for x in [-WIDTH * 0.5, WIDTH * 0.5]:
		Build.box(self, Vector3(0.25, WALL_H, 0.14), Vector3(x, WALL_H * 0.5, out), trim, Vector3.ZERO, false)
	for i in 6:
		var s := slot(t, i)
		var y := s.y
		var x := s.x
		Build.box(self, Vector3(1.7, 1.3, 0.04), Vector3(x, y, fz + f * 0.02), Color(0.16, 0.2, 0.28), Vector3.ZERO, false)
		Build.box(self, Vector3(1.9, 0.12, 0.12), Vector3(x, y + 0.7, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(2.1, 0.12, 0.35), Vector3(x, y - 0.72, fz + f * 0.15), trim)
		Build.box(self, Vector3(0.1, 1.4, 0.12), Vector3(x - 0.9, y, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(0.1, 1.4, 0.12), Vector3(x + 0.9, y, out), trim, Vector3.ZERO, false)
		Build.box(self, Vector3(0.06, 1.3, 0.08), Vector3(x, y, out), trim, Vector3.ZERO, false)
		for sx in [-1.25, 1.25]:
			Build.box(self, Vector3(0.5, 1.45, 0.08), Vector3(x + sx, y, out), team_c.darkened(0.15), Vector3.ZERO, false)
	Build.box(self, Vector3(1.2, 2.3, 0.08), Vector3(-2.25, 1.15, out), DARK_WOOD, Vector3.ZERO, false)
	Build.box(self, Vector3(2.0, 0.25, 1.2), Vector3(-2.25, 0.12, fz + f * 0.6), Color(0.6, 0.6, 0.58))
	Build.box(self, Vector3(2.2, 0.12, 1.3), Vector3(-2.25, 2.6, fz + f * 0.62), trim, Vector3(-f * 12.0, 0, 0), false)
	Build.label(self, "%s HOUSE" % TEAM_NAMES[t], Vector3(0, WALL_H + rise + 1.6, fz), 110, team_c)
	# Yard: hydrants, the molotov crate, side fences, bushes.
	for hx in HYDRANT_X:
		var h := Vector3(hx, 0, -f * HYDRANT_Z)
		Build.cyl(self, 0.25, 0.8, h + Vector3(0, 0.4, 0), Color(0.9, 0.15, 0.1))
		Build.cyl(self, 0.3, 0.12, h + Vector3(0, 0.85, 0), Color(0.9, 0.15, 0.1))
		Build.cyl(self, 0.12, 0.3, h + Vector3(0, 0.5, 0), Color(0.85, 0.7, 0.3), Vector3(90, 0, 0), false)
	var c := crate_pos(t)
	if Build.model(self, "survival/box-large", c, Vector3(1.4, 0.5, 1.1), 0.0, true) == null:
		Build.box(self, Vector3(1.4, 0.5, 1.1), c + Vector3(0, 0.25, 0), WOOD, Vector3.ZERO, false)
	Build.collider(self, Vector3(1.4, 0.5, 1.1), c + Vector3(0, 0.25, 0))
	Build.label(self, "MOLOTOVS", c + Vector3(0, 1.5, 0), 44, team_c.lightened(0.3))
	for sx in [-1.0, 1.0]:
		Build.fence_line(self, Vector3(sx * 11.5, 0, -f * 4.9), Vector3(sx * 11.5, 0, fz - f * DEPTH))
	for bx in [-6.2, 6.2]:
		Build.model(self, "nature/plant_bushLarge", Vector3(bx, 0, fz + f * 0.8), Vector3(1.6, 1.0, 1.0))
	if not Net.dedicated:
		var pc := GPUParticlesCollisionBox3D.new()
		pc.size = Vector3(WIDTH, WALL_H + 3.0, DEPTH)
		pc.position = Vector3(0, WALL_H * 0.5, zc)
		add_child(pc)


# ------------------------------------------------------------------ setup

func server_start() -> void:
	for t in 2:
		for i in 6:
			fire[t].append(0.0)
			soot[t].append(0.0)
			igniter[t].append(0)
			_spread_t[t].append(SPREAD_T)
			var r = game.spawn("prop", Transform3D(Basis(Vector3.UP, 0.0 if t == 0 else PI), slot(t, i)), {"parts": [
				{"shape": "sphere", "radius": 0.05, "color": Color(0, 0, 0, 0), "nocol": true},
			], "frozen": true, "nograb": true, "fragility": 0.0, "name": "", "fx": "window"})
			r.health = 0.0
			rooms[t].append(r)
		for hx in HYDRANT_X:
			var h := Vector3(hx, 0, -_f(t) * HYDRANT_Z)
			var n = game.spawn("prop", Transform3D(Basis(Vector3.UP, 0.0 if t == 1 else PI), h + Vector3(0, 1.0, _f(t) * 1.0)), {"parts": [
				{"shape": "cyl", "radius": 0.12, "height": 0.8, "rot": Vector3(90, 0, 0), "color": Color(0.75, 0.2, 0.15)},
				{"shape": "cyl", "radius": 0.08, "height": 0.25, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.5), "color": Color(0.85, 0.7, 0.3)},
			], "mass": 6.0, "fragility": 0.0, "tool": "hose", "anchor": h + Vector3(0, 0.8, 0), "label_h": 0.5,
				"name": "Hose", "status": ["HOSE\n(grab, hold throw to spray)", ""]})
			n.set_meta("team", t)
			hoses.append(n)
		for k in MOLOTOV_CAP:
			_molotov(t)
	if Net.lab != "":
		_cat_t = 1e9 if not Net.lab.begins_with("fire_") else _cat_t


func _molotov(t: int, pos = null, vel = null):
	var at: Vector3 = pos if pos != null else crate_pos(t) + Vector3(randf_range(-0.45, 0.45), 0.75, randf_range(-0.3, 0.3))
	var d := {"name": "Molotov", "parts": [
		{"shape": "cyl", "radius": 0.09, "height": 0.3, "color": Color(0.3, 0.6, 0.32, 0.9)},
		{"shape": "cyl", "radius": 0.04, "height": 0.12, "offset": Vector3(0, 0.21, 0), "color": Color(0.3, 0.6, 0.32, 0.9), "nocol": true},
		{"size": Vector3(0.07, 0.12, 0.07), "offset": Vector3(0, 0.3, 0), "color": Color(0.95, 0.85, 0.6), "nocol": true},
	], "mass": 1.2, "fragility": 0.0, "splat": true, "splat_fx": "molotov", "fx": "wick", "fx_at": Vector3(0, 0.38, 0), "life": 45.0, "adamp": 1.0}
	if vel != null:
		d["vel"] = vel
	var m = game.spawn("prop", at, d)
	m.set_meta("molotov", t)
	return m


# ------------------------------------------------------------------ fire

func _ignite(t: int, i: int, amount: float, by: int) -> void:
	if fire[t][i] > 0.0:
		fire[t][i] = minf(1.0, fire[t][i] + amount * 0.8)
	else:
		fire[t][i] = amount
		_spread_t[t][i] = SPREAD_T
	if by != 0:
		igniter[t][i] = by
	game.fx("fire", slot(t, i), 1.3)


func _extinguish(t: int, i: int, by: int) -> void:
	fire[t][i] = 0.0
	game.fx("steam", slot(t, i) + Vector3(0, 0.4, 0), 1.3)
	if by != 0:
		put_out[by] = put_out.get(by, 0) + 1
		_say("%s put out a fire" % _name(by))


func _fires_tick(dt: float) -> void:
	for t in 2:
		for i in 6:
			var f: float = fire[t][i]
			if f > 0.0:
				f = minf(1.0, f + GROW * dt)
				fire[t][i] = f
				var dmg := (8.0 * f + 42.0 * f * f) * dt
				damage[t] += dmg
				var by: int = igniter[t][i]
				if by != 0 and teams.get(by, -1) != t:
					arson[by] = arson.get(by, 0.0) + dmg
				soot[t][i] = minf(1.0, soot[t][i] + f * dt * 0.04)
				if f >= 0.6:
					_spread_t[t][i] -= dt * (0.5 + f)
					if _spread_t[t][i] <= 0.0:
						_spread_t[t][i] = SPREAD_T
						var ns: Array = NEIGHBORS[i]
						# Fire climbs: upstairs neighbours catch more often.
						var n: int = ns[ns.size() - 1] if i < 3 and randf() < 0.5 else ns[randi() % ns.size()]
						if fire[t][n] <= 0.0:
							fire[t][n] = 0.2
							igniter[t][n] = igniter[t][i]
							game.fx("fire", slot(t, n), 1.0)
							_say("%s HOUSE: the fire is spreading!" % TEAM_NAMES[t])
			var r = rooms[t][i]
			if is_instance_valid(r):
				r.health = f
				r.state = int(soot[t][i] * 100.0)
		if _burned < 0 and value_left(t) <= 0:
			_burned = t
			_say("THE %s HOUSE BURNED DOWN" % TEAM_NAMES[t], true)


func burning(t: int) -> int:
	var n := 0
	for f in fire[t]:
		if f > 0.0:
			n += 1
	return n


## Molotovs: lit on whatever they hit (props splat on contact once thrown).
func on_splat(prop, body) -> void:
	if not prop.has_meta("molotov"):
		return
	var pos: Vector3 = prop.global_position
	var by: int = prop.get_meta("last_toucher", 0)
	var my_t: int = teams.get(by, -1)
	game.fx("fire", pos, 1.0)
	# A window close by? Otherwise the nearest room of a wall it hit, otherwise a puddle of fire.
	var best := [-1, -1]
	var bd := 2.4
	for t in 2:
		for i in 6:
			var d := pos.distance_to(slot(t, i))
			if d < bd:
				bd = d
				best = [t, i]
	if best[0] < 0:
		for t in 2:
			var zc := front_z(t) - _f(t) * DEPTH * 0.5
			if absf(pos.x) < WIDTH * 0.5 + 0.8 and pos.y < WALL_H + 3.0 and absf(pos.z - zc) < DEPTH * 0.5 + 0.8:
				bd = 4.5
				for i in 6:
					var d := pos.distance_to(slot(t, i))
					if d < bd:
						bd = d
						best = [t, i]
	if best[0] >= 0:
		var t: int = best[0]
		_ignite(t, best[1], 0.35 if bd < 2.4 else 0.2, by)
		if my_t >= 0:
			if my_t == t:
				own_goals[by] = own_goals.get(by, 0) + 1
				_say("%s set their OWN house on fire" % _name(by), true)
			else:
				hits[my_t] += 1
				_say("%s hit the %s house!" % [_name(by), TEAM_NAMES[t]])
	elif pos.y < 2.0:
		var g = game.spawn("prop", Vector3(pos.x, 0.08, pos.z), {"parts": [
			{"shape": "sphere", "radius": 0.05, "color": Color(0, 0, 0, 0), "nocol": true},
		], "frozen": true, "nograb": true, "fragility": 0.0, "name": "", "fx": "ground"})
		ground_fires[g.eid] = {"t": 6.0, "by": by}
	# Anyone in the splash catches fire (falls over, flails).
	for p in players():
		if p.global_position.distance_to(pos) < 1.6 and p != body:
			_torch(p, pos, by)
	if body != null and body.has_meta("is_player"):
		_torch(body, pos, by)


func _torch(p, from: Vector3, by: int) -> void:
	if _burn_cd.get(p.peer_id, 0.0) > _t:
		return
	_burn_cd[p.peer_id] = _t + 1.2
	var away: Vector3 = p.global_position - from
	away.y = 0.0
	p.apply_central_impulse((away.normalized() * 2.5 + Vector3.UP * 3.0) * p.mass)
	p.knock(1.3)
	game.fx("fire", p.global_position, 0.7)
	if by != 0 and by != p.peer_id and teams.get(by, -1) != p.team:
		torched[by] = torched.get(by, 0) + 1
		_say("%s torched %s" % [_name(by), p.pname])


func _ground_fires_tick(dt: float) -> void:
	for id in ground_fires.keys():
		var g = game.entities.get(id)
		var info: Dictionary = ground_fires[id]
		info["t"] -= dt
		if g == null or not is_instance_valid(g) or info["t"] <= 0.0:
			ground_fires.erase(id)
			if g != null:
				game.despawn(id)
			continue
		g.health = clampf(info["t"] / 3.0, 0.15, 1.0)
		for p in players():
			var d: Vector3 = p.global_position - g.global_position
			if Vector2(d.x, d.z).length() < 1.3 and d.y < 1.6:
				_torch(p, g.global_position, info["by"])


# ------------------------------------------------------------------ tick

func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	_fires_tick(dt)
	_ground_fires_tick(dt)
	_hoses_tick()
	_crates_tick(dt)
	_cat_tick(dt)
	_neighbor_tick(dt)
	_lab_tick(dt)
	for pid in _soak.keys():
		_soak[pid] = maxf(0.0, _soak[pid] - dt * 0.5)


func _hoses_tick() -> void:
	var now := Time.get_ticks_msec() / 1000.0
	for h in hoses:
		if not is_instance_valid(h):
			continue
		var anchor: Vector3 = h.data["anchor"]
		var d: Vector3 = h.global_position - anchor
		d.y = 0.0
		if d.length() > TETHER:
			h.apply_central_force(-d.normalized() * (d.length() - TETHER) * 900.0)
		var spraying: bool = now - float(h.get_meta("spray_t", -10.0)) < 0.12
		h.state = (1 + int(float(h.get_meta("spray_up", h.SPRAY_UP)) * 40.0)) if spraying else 0


func _crates_tick(dt: float) -> void:
	var near := [0, 0]
	var total := 0
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("molotov"):
			continue
		total += 1
		for t in 2:
			if e.global_position.distance_to(crate_pos(t) + Vector3(0, 0.6, 0)) < 1.4:
				near[t] += 1
	for t in 2:
		if near[t] >= MOLOTOV_CAP or total >= 30:
			continue
		_crate_t[t] -= dt
		if _crate_t[t] <= 0.0:
			# Bigger teams get more bottles; the team that's losing gets them a bit faster.
			var n := maxi(1, team_players(t).size())
			_crate_t[t] = 4.0 / sqrt(n) * (0.7 if value_left(t) < value_left(1 - t) - 3000 else 1.0)
			_molotov(t)
			total += 1


## Nobody on a team (solo practice)? Their neighbour throws for them.
func _neighbor_tick(dt: float) -> void:
	if Net.lab != "" and not Net.lab.begins_with("fire_"):
		return
	if _t < 6.0:
		return   # give everyone time to spawn
	var counts := [team_players(0).size(), team_players(1).size()]
	if counts[0] + counts[1] == 0 or (counts[0] > 0 and counts[1] > 0):
		return
	var empty := 0 if counts[0] == 0 else 1
	var target := 1 - empty
	if not _neighbor_told:
		_neighbor_told = true
		_say("Nobody's on %s, so their neighbour is throwing for them." % TEAM_NAMES[empty], true)
	_neighbor_t -= dt
	if _neighbor_t > 0.0:
		return
	_neighbor_t = randf_range(7.0, 10.0)
	var from := Vector3(randf_range(-5, 5), 3.0, -_f(empty) * 3.0)
	var to := slot(target, randi() % 6) + Vector3(randf_range(-0.6, 0.6), randf_range(-0.3, 0.3), 0)
	var tt := 1.3
	var v := (to - from) / tt + Vector3.UP * 4.9 * tt
	_molotov(empty, from, v)


# ------------------------------------------------------------------ hoses

func on_tool(p, tool, dt: float) -> void:
	if tool.data.get("tool", "") != "hose":
		return
	tool.set_meta("spray_t", Time.get_ticks_msec() / 1000.0)
	var holders := maxi(1, int(tool.get_meta("grabbers", 1)))
	var fwd: Vector3 = -tool.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	# Kickback: pushes back and whips side to side. Two on the nozzle keep it steady.
	if holders == 1:
		var side := Vector3(-fwd.z, 0, fwd.x)
		tool.apply_central_force(-fwd * 200.0 + side * sin(_t * 5.0 + p.peer_id) * 140.0)
	else:
		tool.apply_central_force(-fwd * 100.0)
	# Aim up / down with the camera: from the lawn to the upstairs windows.
	var up := clampf(tool.SPRAY_UP + float(p.aim.y) * 1.6, 0.1, 1.8)
	tool.set_meta("spray_up", up)
	var pts: Array = tool.spray_points(tool.global_transform, 16, 0.07, up)
	var space: PhysicsDirectSpaceState3D = tool.get_world_3d().direct_space_state
	var prev: Vector3 = tool.global_position
	var used: Array = []
	for q in pts:
		var rq := PhysicsRayQueryParameters3D.create(prev, q)
		rq.exclude = [tool.get_rid(), p.get_rid()]
		rq.collision_mask = 1
		var hit: Dictionary = space.intersect_ray(rq)
		if not hit.is_empty() and not (hit["collider"] is RigidBody3D):
			used.append(hit["position"])
			break
		used.append(q)
		prev = q
	var rate := dt * (0.8 if holders == 1 else 1.2)
	for t in 2:
		for i in 6:
			if fire[t][i] <= 0.0:
				continue
			for q in used:
				if (q as Vector3).distance_to(slot(t, i)) < SPRAY_R:
					fire[t][i] -= rate
					if fire[t][i] <= 0.0:
						_extinguish(t, i, p.peer_id)
					break
	for id in ground_fires:
		var g = game.entities.get(id)
		if g == null or not is_instance_valid(g):
			continue
		for q in used:
			if (q as Vector3).distance_to(g.global_position) < 1.5:
				ground_fires[id]["t"] -= dt * 4.0
				break
	# Water shoves whatever it hits. Enemies fall over fast, teammates only if you really mean it.
	var seen := {}
	for q in used:
		var sq := PhysicsShapeQueryParameters3D.new()
		var sh := SphereShape3D.new()
		sh.radius = 0.6
		sq.shape = sh
		sq.transform = Transform3D(Basis(), q)
		sq.exclude = [tool.get_rid(), p.get_rid()]
		for r in space.intersect_shape(sq, 8):
			var c = r["collider"]
			if not (c is RigidBody3D) or seen.has(c) or c.freeze:
				continue
			seen[c] = true
			if c.has_meta("is_player"):
				if c.grab_target == tool:
					continue
				var enemy: bool = c.team != p.team
				c.apply_central_force(fwd * (2600.0 if enemy else 1600.0))
				var s: float = _soak.get(c.peer_id, 0.0) + dt
				_soak[c.peer_id] = s
				if s > (0.3 if enemy else 0.9) and c.knocked <= 0.0:
					c.knock(1.2)
					_soak[c.peer_id] = 0.0
					if enemy:
						hosed[p.peer_id] = hosed.get(p.peer_id, 0) + 1
						_say("%s hosed %s" % [p.pname, c.pname])
					else:
						hosed_mates[p.peer_id] = hosed_mates.get(p.peer_id, 0) + 1
						_say("%s hosed their own teammate %s" % [p.pname, c.pname])
			else:
				c.apply_central_force(fwd * minf(c.mass, 20.0) * 30.0)


# ------------------------------------------------------------------ cats

func _cat_tick(dt: float) -> void:
	_cat_t -= dt
	if _cat_t <= 0.0:
		_cat_t = randf_range(16.0, 22.0)
		var cands: Array = []
		for t in 2:
			for i in 6:
				if fire[t][i] > 0.3:
					cands.append([t, i])
		if not cands.is_empty():
			var c: Array = cands[randi() % cands.size()]
			var t: int = c[0]
			var cat = game.spawn("prop", slot(t, c[1]) + Vector3(0, -0.5, _f(t) * 0.1), {"parts": [
				{"size": Vector3(0.45, 0.28, 0.25), "color": Color(1.0, 0.6, 0.2)},
				{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.15, 0.2), "color": Color(1.0, 0.65, 0.25)},
				{"size": Vector3(0.05, 0.05, 0.35), "offset": Vector3(0, 0.12, -0.25), "rot": Vector3(-40, 0, 0), "color": Color(1.0, 0.6, 0.2), "nocol": true},
			], "mass": 4.0, "fragility": 0.0, "frozen": true, "label_h": 0.6, "status": ["MEOW!!", "*zoomies*"], "name": "Cat"})
			cats[cat.eid] = {"t": 0.0, "team": t, "jumped": false, "landed": false}
			_say("THERE'S A CAT IN THE %s HOUSE WINDOW" % TEAM_NAMES[t], true)
	for id in cats.keys():
		var c = game.entities.get(id)
		if c == null or not is_instance_valid(c):
			cats.erase(id)
			continue
		var info: Dictionary = cats[id]
		info["t"] += dt
		if not info["jumped"] and info["t"] > 4.0:
			info["jumped"] = true
			c.freeze = false
			c.apply_central_impulse(Vector3(randf_range(-1.5, 1.5), 2.0, _f(info["team"]) * 4.0) * c.mass)
			_say("THE CAT JUMPED. CATCH IT!")
		elif info["jumped"] and not info["landed"]:
			if int(c.get_meta("grabbers", 0)) > 0:
				info["landed"] = true
				var who: int = c.get_meta("last_toucher", 0)
				caught[who] = caught.get(who, 0) + 1
				_say("%s CAUGHT THE CAT" % _name(who), true)
			elif c.global_position.y < 0.5 and c.linear_velocity.y > -0.5:
				info["landed"] = true
				c.ai = "hop"
				c.state = 1
				_say("The cat landed. It is FURIOUS. Grab it!")
		if c.global_position.distance_to(CAT_LADY + Vector3(0, 0.3, 0)) < 1.7:
			var who: int = c.get_meta("last_toucher", 0)
			var t: int = teams.get(who, -1)
			if t >= 0:
				bonus[t] += CAT_BONUS
				rescued_by[who] = rescued_by.get(who, 0) + 1
				_say("%s rescued a cat: +$%d for %s" % [_name(who), CAT_BONUS, TEAM_NAMES[t]], true)
			game.fx("poof", c.global_position, 1.0)
			cats.erase(id)
			game.despawn(id)
		elif info["t"] > 50.0:
			_say("A cat ran away. It will remember this.")
			cats.erase(id)
			game.despawn(id)


func on_prop_fell(prop) -> void:
	if hoses.has(prop):
		reset_prop(prop, (prop.data["anchor"] as Vector3) + Vector3(0, 0.3, 0))
		return
	cats.erase(prop.eid)
	super.on_prop_fell(prop)


# ------------------------------------------------------------------ client side

## Prompts (run on every client from synced state). A leading "=" replaces the default held-item prompt.
func prompt_for(p) -> String:
	if int(p.net_flags) & 1:
		var held = _held_near(p)
		if held != null and held.data.get("tool", "") == "hose":
			return "=hold {slap} SPRAY where you look (look up for upstairs)    let go of {grab} to drop"
		if held != null and held.data.get("splat_fx", "") == "molotov":
			return "={slap} THROW the molotov where you look (look up = further)    let go of {grab} to drop"
		return ""
	if p.team >= 0 and Vector2(p.global_position.x, p.global_position.z).distance_to(Vector2(CRATE_X, -_f(p.team) * CRATE_Z)) < 2.2:
		return "{grab} take a MOLOTOV"
	return ""


func _held_near(p):
	var best = null
	var bd := 1.6
	for e in game.entities.values():
		if not is_instance_valid(e) or not ("data" in e) or e == p or e.has_meta("is_player"):
			continue
		var d: Dictionary = e.data
		if d.get("tool", "") != "hose" and d.get("splat_fx", "") != "molotov":
			continue
		var dist: float = e.global_position.distance_to(p.global_position + Vector3.UP * 0.3)
		if dist < bd:
			bd = dist
			best = e
	return best


## Turn each player's camera toward the enemy house once they appear (RED looks +z).
func _process(_dt: float) -> void:
	if _cam_set or game == null or game.rig == null or not multiplayer.has_multiplayer_peer():
		return
	var me = game.players_by_peer.get(multiplayer.get_unique_id())
	if me != null and is_instance_valid(me):
		_cam_set = true
		game.rig.yaw = PI if me.global_position.z < 0.0 else 0.0


# ------------------------------------------------------------------ round

func is_over() -> bool:
	return time_left == 0.0 or _burned >= 0


func winner() -> int:
	if _burned >= 0:
		return 1 - _burned
	var a := value_left(0)
	var b := value_left(1)
	return 0 if a > b else (1 if b > a else -1)


func hud() -> Dictionary:
	var lines: Array = [
		"RED $%d   -   $%d BLUE" % [value_left(0), value_left(1)],
		"On fire: RED %d rooms   BLUE %d rooms" % [burning(0), burning(1)],
	]
	return {"title": title, "timer": time_left, "lines": lines}


func results_text() -> String:
	var lines: Array = ["FIRE WARS", ""]
	var w := winner()
	if _burned >= 0:
		lines.append("THE %s HOUSE BURNED DOWN." % TEAM_NAMES[_burned])
	if w >= 0:
		var names: Array = []
		for pid in team_ids(w):
			names.append(_name(pid))
		lines.append("%s WINS  ($%d left vs $%d)" % [TEAM_NAMES[w], value_left(w), value_left(1 - w)])
		lines.append(", ".join(PackedStringArray(names)))
		note_all(team_ids(w), "Won Fire Wars")
	else:
		lines.append("A DRAW. Two houses, equally crispy.")
	lines.append("")
	award(lines, arson, "Arsonist: %s ($%d of their house)")
	award(lines, put_out, "Fire chief: %s (%d fires out)")
	award(lines, hosed, "Water cannon: %s (hosed %d enemies flat)")
	award(lines, torched, "Human torch maker: %s (%d)")
	award(lines, rescued_by, "Cat rescuer: %s (%d)")
	award(lines, own_goals, "OWN GOAL: %s (set their own house on fire %d times)", "shame")
	award(lines, hosed_mates, "Friendly fire hose: %s (%d teammates)", "shame")
	return "\n".join(PackedStringArray(lines))


# ------------------------------------------------------------------ headless labs
## --lab=hose      RED host, hose in hand, in front of a burning ground-floor window
## --lab=hose_up   same, stepped back for an upstairs window
## --lab=molotov   RED host throws a molotov at the BLUE house; a BLUE dummy hoses it out
## --lab=fire_1v1 / fire_3v3   bots play a whole round (throw, hose, fight)
## --lab=fire_demo  3v3 bots with both houses kept burning, never ends (for screenshots)

var _lab_dummies: Array = []
var _bots := {}
var _hose_s := [0.0, 0.0]


func on_player_spawned(p) -> void:
	if p.peer_id != 1 or not (Net.lab == "hose" or Net.lab == "hose_up"):
		return
	var upstairs := Net.lab == "hose_up"
	var room := 4 if upstairs else 1
	_ignite(0, room, 0.8, 0)
	var stand := Vector3(0, 1.3, front_z(0) + (7.0 if upstairs else 2.2))
	respawn(p, stand)
	p.facing = Vector3(0, 0, -1)
	reset_prop(hoses[0], stand + Vector3(0, -0.3, -0.8))
	hoses[0].global_basis = Basis()
	lab_m["fire_before"] = fire[0][room]
	lab_m["_start"] = stand
	var z := Vector2.ZERO
	var fw := Vector2(0, -1)
	lab_run([[0.4, z, 0, "idle"], [0.4, fw * 0.2, 2, "grab"], [5.0, fw * 0.05, 2 | 4, "spray"], [0.5, z, 0, "drop"]])


func _lab_tick(dt: float) -> void:
	if Net.lab == "hose" or Net.lab == "hose_up":
		var ph := lab_tick(dt)
		if ph != "":
			var me = game.players_by_peer.get(1)
			var room := 4 if Net.lab == "hose_up" else 1
			lab_m["fire_now"] = fire[0][room]
			lab_m["held"] = me != null and me.grab_target == hoses[0]
			if me != null and ph == "spray":
				lab_m["holder_pushed_m"] = me.global_position.distance_to(lab_m["_start"])
				lab_m["spraying"] = hoses[0].state >= 1
			if fire[0][room] <= 0.0 and not lab_m.has("out_after_s"):
				lab_m["out_after_s"] = _t
	elif Net.lab == "molotov":
		_lab_molotov(dt)
	elif Net.lab == "fire_1v1" or Net.lab == "fire_3v3" or Net.lab == "fire_demo":
		_lab_war(dt)


func _dummy(pid: int, t: int, pos: Vector3):
	teams[pid] = t
	var d = game.spawn("player", pos, {"peer": pid, "name": "D%d" % (pid - 900), "color": Color.GRAY, "team": t, "hat": TEAM_COLORS[t]})
	_lab_dummies.append(d)
	return d


var _lab_m = null
var _lab_phase := ""


func _lab_molotov(_dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _lab_phase == "":
		_lab_phase = "throw"
		teams[1] = 0
		me.team = 0
		respawn(me, Vector3(0, 1.3, -1.0))
		_lab_m = _molotov(0, Vector3(0, 1.75, -0.1))
		_dummy(900, 1, Vector3(0, 1.3, front_z(1) - 2.2))
		lab_m["target_room"] = 1
	var dummy = _lab_dummies[0]
	var a := _throw_aim(me.global_position, slot(1, 1))
	match _lab_phase:
		"throw":
			var b := 2
			if _t > 1.2:
				b |= 4
				if me.grab_target == null:
					_lab_phase = "fly"
					lab_m["thrown_at_s"] = snappedf(_t, 0.01)
			lab_m["grabbed"] = lab_m.get("grabbed", false) or me.grab_target == _lab_m
			game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": b}
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 0}
		"fly":
			game.inputs[1] = {"m": Vector2.ZERO, "a": a, "b": 0}
			if fire[1][1] > 0.0:
				lab_m["lit_room"] = 1
				lab_m["lit_after_s"] = snappedf(_t - float(lab_m["thrown_at_s"]), 0.01)
				_lab_phase = "hose"
				# The BLUE dummy takes a hose and puts it out.
				var h = hoses[2]
				reset_prop(h, dummy.global_position + Vector3(0, -0.3, 0.8))
				h.global_basis = Basis(Vector3.UP, PI)
			elif _t > 6.0:
				lab_m["lit_room"] = -1
				for t in 2:
					for i in 6:
						if fire[t][i] > 0.0:
							lab_m["lit_room"] = t * 10 + i
				lab_report()
		"hose":
			game.inputs[900] = {"m": Vector2.ZERO, "a": Vector3(0, 0, 1), "b": 2 | (4 if _t > float(lab_m["thrown_at_s"]) + float(lab_m["lit_after_s"]) + 1.5 else 0)}
			lab_m["peak_fire"] = maxf(lab_m.get("peak_fire", 0.0), fire[1][1])
			if fire[1][1] <= 0.0:
				lab_m["out_after_s"] = snappedf(_t - float(lab_m["thrown_at_s"]) - float(lab_m["lit_after_s"]), 0.01)
				lab_m["blue_damage"] = int(damage[1])
				lab_m["put_out_by_dummy"] = put_out.get(900, 0)
				lab_report()
			elif _t > 20.0:
				lab_m["blue_damage"] = int(damage[1])
				lab_report()


## Aim (camera direction) that lobs a held molotov from a player at `from` onto `to`.
## Throws: velocity = aim_flat * 7 + up * (3.5 + aim.y * 8), from the hands (~0.9 ahead, +0.45 up).
func _throw_aim(from: Vector3, to: Vector3) -> Vector3:
	var flat := Vector3(to.x - from.x, 0, to.z - from.z)
	var d := flat.length()
	flat = flat / maxf(d, 0.01)
	var hand := from + flat * 0.9 + Vector3.UP * 0.45
	var dist := Vector2(to.x - hand.x, to.z - hand.z).length()
	var tt := dist / 7.0
	var vy := (to.y - hand.y + 4.9 * tt * tt) / maxf(tt, 0.05)
	var ay := clampf((vy - 3.5) / 8.0, -0.3, 0.8)
	var k := sqrt(1.0 - ay * ay)
	return Vector3(flat.x * k, ay, flat.z * k)


# ---- bots for the round labs

func _lab_war(dt: float) -> void:
	var me = game.players_by_peer.get(1)
	if me == null or _t < 0.3:
		return
	if _bots.is_empty():
		teams[1] = 0
		me.team = 0
		var per := 1 if Net.lab == "fire_1v1" else 3
		if Net.lab == "fire_demo":
			time_left = 1e6
		var all: Array = [me]
		for k in per * 2 - 1:
			var pid := 901 + k
			var t := 1 if k % 2 == 0 else 0
			all.append(_dummy(pid, t, spawn_point(pid, k) + Vector3.UP * 0.3))
		var n := [0, 0]
		for p in all:
			_bots[p.peer_id] = {"p": p, "k": n[p.team], "state": "", "t": 0.0, "target": [-1, -1], "aim_err": randf_range(-0.04, 0.04)}
			n[p.team] += 1
		lab_m["players"] = all.size()
	for pid in _bots:
		var bot: Dictionary = _bots[pid]
		if is_instance_valid(bot.p) and not (Net.lab == "fire_demo" and pid == 1):
			game.inputs[pid] = _bot_input(bot, dt)
	if Net.lab == "fire_demo":
		# The host stands in the yard and hoses the upstairs middle window (screenshots of the stream).
		if not hoses[1].has_meta("demo"):
			hoses[1].set_meta("demo", true)
			respawn(me, Vector3(-1.5, 1.3, front_z(0) + 5.0))
			me.facing = Vector3(0, 0, -1)
			reset_prop(hoses[1], me.global_position + Vector3(0, -0.3, -0.8))
		var aim: Vector3 = _hose_aim(me, hoses[1], slot(0, 4)) if me.grab_target == hoses[1] else Vector3(0, 0, -1)
		game.inputs[1] = {"m": Vector2.ZERO, "a": aim, "b": 2 | (4 if _t > 1.0 else 0)}
	lab_m["red_value"] = value_left(0)
	lab_m["blue_value"] = value_left(1)
	if Net.lab == "fire_demo":
		for r in [[0, 0], [0, 1], [0, 4], [1, 2], [1, 3], [1, 5]]:
			fire[r[0]][r[1]] = maxf(fire[r[0]][r[1]], 0.75)
			soot[r[0]][r[1]] = maxf(soot[r[0]][r[1]], 0.6)
		damage = [0.0, 0.0]
		return
	if is_over() or _t > 152.0:
		lab_m["t"] = snappedf(_t, 0.1)
		lab_m["winner"] = TEAM_NAMES[winner()] if winner() >= 0 else "DRAW"
		lab_m["burned"] = TEAM_NAMES[_burned] if _burned >= 0 else "none"
		var per_team := func(d: Dictionary, t: int) -> int:
			var n := 0
			for k in d:
				if teams.get(k, -1) == t:
					n += int(d[k])
			return n
		lab_m["thrown_red"] = per_team.call(thrown, 0)
		lab_m["thrown_blue"] = per_team.call(thrown, 1)
		lab_m["out_red"] = per_team.call(put_out, 0)
		lab_m["out_blue"] = per_team.call(put_out, 1)
		lab_m["hose_s_red"] = snappedf(_hose_s[0], 0.1)
		lab_m["hose_s_blue"] = snappedf(_hose_s[1], 0.1)
		lab_m["hits_red"] = hits[0]
		lab_m["hits_blue"] = hits[1]
		lab_m["fires_out"] = put_out.values().reduce(func(a, c): return a + c, 0)
		lab_m["hosed_flat"] = hosed.values().reduce(func(a, c): return a + c, 0)
		lab_m["torched"] = torched.values().reduce(func(a, c): return a + c, 0)
		lab_m["cats_saved"] = rescued_by.values().reduce(func(a, c): return a + c, 0)
		lab_report()


func _bot_input(bot: Dictionary, dt: float) -> Dictionary:
	var p = bot.p
	var t: int = p.team
	var f := _f(t)
	bot.t += dt
	var held = p.grab_target if is_instance_valid(p.grab_target) else null
	if held != null and not ("data" in held):
		return {"m": Vector2.ZERO, "b": 0}   # grabbed a person: let go
	var worst := -1
	var wf := 0.0
	for i in 6:
		if fire[t][i] > wf:
			wf = fire[t][i]
			worst = i
	# Bot k hoses once more than k rooms burn, and always finishes the throw it's holding.
	var holding_molotov: bool = held != null and held.data.get("splat_fx", "") == "molotov"
	var want_hose: bool = worst >= 0 and burning(t) > bot.k and not holding_molotov
	if p.knocked > 0.0:
		return {"m": Vector2.ZERO, "b": 0}
	# Holding a hose and an enemy wanders into range: hose them.
	if held != null and held.data.get("tool", "") == "hose":
		for q in players():
			if q.team != t and q.knocked <= 0.0 and q.global_position.distance_to(p.global_position) < 8.0 and (q.global_position.z - p.global_position.z) * f > 1.0:
				return {"m": Vector2.ZERO, "a": _hose_aim(p, held, q.global_position), "b": 2 | 4}
	if want_hose:
		if held != null and held.data.get("tool", "") != "hose":
			return {"m": Vector2.ZERO, "b": 0}   # drop it
		var target := slot(t, worst)
		if held == null:
			var h = _nearest_hose(p, t)
			if h == null:
				return {"m": Vector2.ZERO, "b": 0}
			return _walk_to(p, h.global_position, 2, 1.4)
		var spot := Vector3(clampf(target.x, -4.0, 4.0), float(p.global_position.y), front_z(t) + f * (3.2 if worst < 3 else 5.0))
		var to: Vector3 = spot - p.global_position
		to.y = 0.0
		var face := Vector3(0, 0, -f)
		if to.length() > 0.8:
			return {"m": _steer(p.global_position, to), "a": face, "b": 2}
		_hose_s[t] += dt
		return {"m": Vector2.ZERO, "a": _hose_aim(p, held, target), "b": 2 | 4}
	# Throwing.
	if held != null and held.data.get("splat_fx", "") != "molotov":
		return {"m": Vector2.ZERO, "b": 0}
	if held == null:
		bot.state = ""
		if p.grab_lock:
			return {"m": Vector2.ZERO, "b": 0}
		var m = _nearest_molotov(p, t)
		if m == null:
			return _walk_to(p, crate_pos(t) + Vector3(0, 0, f * 1.2), 0, 0.5)
		return _walk_to(p, m.global_position, 2, 1.4)
	if bot.state != "aim":
		bot.state = "aim"
		bot.t = 0.0
		var cands: Array = []
		for i in 6:
			if fire[1 - t][i] <= 0.0:
				cands.append(i)
		bot.target = [1 - t, cands[randi() % cands.size()] if not cands.is_empty() else randi() % 6]
		bot.aim_err = randf_range(-0.09, 0.09)
		bot["yaw_err"] = randf_range(-0.12, 0.12)
	var tgt := slot(bot.target[0], bot.target[1])
	var stand := Vector3(clampf(tgt.x, -3.0, 3.0), float(p.global_position.y), f * (1.0 if bot.target[1] < 3 else -1.5))
	var go: Vector3 = stand - p.global_position
	go.y = 0.0
	var a := _throw_aim(p.global_position, tgt).rotated(Vector3.UP, bot.get("yaw_err", 0.0))
	a.y += bot.aim_err
	if go.length() > 0.7 and bot.t < 6.0:
		return {"m": _steer(p.global_position, go), "a": a.normalized(), "b": 2}
	bot["still"] = bot.get("still", 0.0) + dt if p.linear_velocity.length() < 0.8 else 0.0
	if bot["still"] > 0.4:
		bot["still"] = 0.0
		thrown[p.peer_id] = thrown.get(p.peer_id, 0) + 1
		bot.state = "thrown"
		return {"m": Vector2.ZERO, "a": a.normalized(), "b": 2 | 4}
	return {"m": Vector2.ZERO, "a": a.normalized(), "b": 2}


func _walk_to(p, pos: Vector3, b_near: int, r: float) -> Dictionary:
	var to: Vector3 = pos - p.global_position
	to.y = 0.0
	var a: Vector3 = to.normalized() if to.length() > 0.05 else p.facing
	if to.length() < r:
		return {"m": Vector2(to.x, to.z) * 0.3, "a": a, "b": b_near}
	return {"m": _steer(p.global_position, to), "a": a, "b": 0}


## Walk direction that slides around the crates and hydrants.
func _steer(pos: Vector3, dir: Vector3) -> Vector2:
	dir.y = 0.0
	var want := dir.normalized()
	var out := want
	var obstacles: Array = []
	for t in 2:
		obstacles.append([crate_pos(t), 0.9])
		for hx in HYDRANT_X:
			obstacles.append([Vector3(hx, 0, -_f(t) * HYDRANT_Z), 0.45])
	for o in obstacles:
		var off: Vector3 = pos - (o[0] as Vector3)
		off.y = 0.0
		var d := off.length()
		var r: float = o[1] + 0.7
		if d < r and d > 0.01 and want.dot(-off / d) > -0.2 and dir.length() > d - 0.3:
			var tang := Vector3(-off.z, 0, off.x) / d
			if tang.dot(want) < 0.0:
				tang = -tang
			out = (tang * 1.5 + off / d * (r - d) * 2.0 + want * 0.3).normalized()
	return Vector2(out.x, out.z)


func _nearest_hose(p, t: int):
	var best = null
	var bd := 1e9
	for h in hoses:
		if not is_instance_valid(h) or int(h.get_meta("team", -1)) != t or h.has_meta("demo"):
			continue
		var d: float = h.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = h
	return best


func _nearest_molotov(p, t: int):
	var best = null
	var bd := 1e9
	for e in game.entities.values():
		if not is_instance_valid(e) or not e.has_meta("molotov") or int(e.get_meta("grabbers", 0)) > 0:
			continue
		if e.global_position.distance_to(crate_pos(t)) > 2.5:
			continue
		var d: float = e.global_position.distance_to(p.global_position)
		if d < bd:
			bd = d
			best = e
	return best


## Camera pitch that brings the spray arc closest to the target.
func _hose_aim(p, hose, target: Vector3) -> Vector3:
	var flat := Vector3(target.x - p.global_position.x, 0, target.z - p.global_position.z).normalized()
	var xf := Transform3D(Basis.looking_at(flat, Vector3.UP), hose.global_position)
	var best_y := 0.0
	var bd := 1e9
	for k in 22:
		var ay := -0.4 + k * 0.05
		var up := clampf(hose.SPRAY_UP + ay * 1.6, 0.1, 1.8)
		for q in hose.spray_points(xf, 16, 0.07, up):
			var d: float = (q as Vector3).distance_to(target)
			if d < bd:
				bd = d
				best_y = ay
	var k := sqrt(1.0 - best_y * best_y)
	return Vector3(flat.x * k, best_y, flat.z * k)


func _name(pid: int) -> String:
	var p = game.players_by_peer.get(pid)
	return p.pname if p != null and is_instance_valid(p) else pname_of(pid)


func _say(text: String, big := false) -> void:
	if OS.has_environment("FW_DEBUG"):
		print("t=%d SAY %s" % [_t, text])
	game.announce(text, big)
