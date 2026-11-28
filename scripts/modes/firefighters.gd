extends "res://scripts/modes/mode.gd"
## Co-op. The house is on fire. Fires grow and spread between windows.
## Grab a hose nozzle and HOLD SLAP to spray. Alone, the hose bucks and shoves you around;
## two people on one nozzle keep it steady. Water knocks people over (you will hose your friends).
## Cats appear in burning windows and jump. Catch them, carry them to the cat lady.

const HOUSE_Z := -6.0
const HOUSE_VALUE := 20000
const SLOTS := [
	Vector3(-4.5, 1.7, HOUSE_Z + 0.3), Vector3(0, 1.7, HOUSE_Z + 0.3), Vector3(4.5, 1.7, HOUSE_Z + 0.3),
	Vector3(-4.5, 4.7, HOUSE_Z + 0.3), Vector3(0, 4.7, HOUSE_Z + 0.3), Vector3(4.5, 4.7, HOUSE_Z + 0.3),
	Vector3(-8.5, 0.7, -2.5), Vector3(8.5, 0.7, -2.0),
]
const NEIGHBORS := [[1, 3, 6], [0, 2, 4], [1, 5, 7], [0, 4], [1, 3, 5], [2, 4], [0], [2]]
const HYDRANTS := [Vector3(-6, 0, 9), Vector3(6, 0, 9)]
const TETHER := 15.0
const CAT_LADY := Vector3(-11, 0, 7)
const SPRAY_R := 1.8

var fire := []        # intensity per slot
var fire_ent := []    # entity id per slot (-1 none)
var _spread_t := []
var hoses: Array = [] # nozzle entities
var cats := {}        # eid -> {"t": seconds alive, "slot": int, "jumped": bool}
var damage := 0.0
var rescued := 0
var lost_cats := 0
var put_out := {}     # peer -> fires extinguished
var hosed := {}       # peer -> friends knocked over with water
var caught := {}      # peer -> cats caught mid-air
var _ignite_t := 3.0
var _cat_t := 18.0
var _t := 0.0
var _soak := {}       # peer -> seconds under the stream
var _burned := false


func _init() -> void:
	cam_dist = 8.5
	cam_pitch = -18.0
	title = "RAGDOLL FIREFIGHTERS"
	blurb = "Grab a hose + HOLD SLAP to spray. Two on a nozzle = steady.\nStep back to reach upstairs. Catch the cats!"
	time_left = 150.0
	spawn_center = Vector3(1.95, 1.3, 7.0)
	cam_offset = Vector3(0, 12, 13)
	cam_fixed = true
	cam_focus = Vector3(0, 1.5, 1.0)


func build_static() -> void:
	Build.box(self, Vector3(40, 1, 34), Vector3(0, -0.5, 2), GRASS)
	Build.box(self, Vector3(40, 0.02, 5), Vector3(0, 0.01, 13), ASPHALT, Vector3.ZERO, false)
	if Build.model(self, "car/firetruck", Vector3(13, 0, 13.2), Vector3(7.5, 0, 0), 90.0) != null:
		Build.collider(self, Vector3(7, 3, 2.6), Vector3(13, 1.5, 13.2))
	# House: two storeys, windows on the front
	Build.box(self, Vector3(14, 7, 8), Vector3(0, 3.5, HOUSE_Z - 4), Color(0.85, 0.8, 0.7))
	Build.box(self, Vector3(15, 0.6, 9), Vector3(0, 7.2, HOUSE_Z - 4), Color(0.45, 0.2, 0.18))
	for i in 6:
		var s: Vector3 = SLOTS[i]
		Build.box(self, Vector3(1.8, 1.4, 0.05), Vector3(s.x, s.y, HOUSE_Z + 0.02), Color(0.2, 0.2, 0.25), Vector3.ZERO, false)
		Build.box(self, Vector3(2.0, 0.12, 0.4), Vector3(s.x, s.y - 0.75, HOUSE_Z + 0.2), WHITE)
	Build.box(self, Vector3(1.4, 2.4, 0.05), Vector3(-2.2, 1.2, HOUSE_Z + 0.02), DARK_WOOD, Vector3.ZERO, false)
	# Yard stuff that can catch fire
	Build.box(self, Vector3(2.0, 1.2, 1.4), Vector3(-8.5, 0.6, -2.5), Color(0.2, 0.45, 0.2))
	Build.cyl(self, 0.5, 0.9, Vector3(8.5, 0.45, -2.0), BLACK)
	# Hydrants
	for h in HYDRANTS:
		Build.cyl(self, 0.25, 0.8, h + Vector3(0, 0.4, 0), Color(0.9, 0.15, 0.1))
		Build.cyl(self, 0.3, 0.12, h + Vector3(0, 0.85, 0), Color(0.9, 0.15, 0.1))
	# Cat lady and her carrier
	Build.box(self, Vector3(2.4, 0.05, 2.4), CAT_LADY + Vector3(0, 0.03, 0), Color(1.0, 0.6, 0.8, 0.6), Vector3.ZERO, false)
	Build.label(self, "CAT LADY\nbring cats here", CAT_LADY + Vector3(0, 2.6, 0), 52, Color(1, 0.7, 0.9))
	var lady := Build.model(self, "characters/character-female-b", CAT_LADY + Vector3(-1.6, 0, 0), Vector3(0, 1.7, 0), 90.0)
	if lady != null:
		Build.Models.play(lady, "idle")
		Build.collider(self, Vector3(0.6, 1.7, 0.6), CAT_LADY + Vector3(-1.6, 0.85, 0))
	else:
		Build.cyl(self, 0.3, 1.1, CAT_LADY + Vector3(-1.6, 0.55, 0), Color(0.6, 0.4, 0.7))
		Build.cyl(self, 0.22, 0.4, CAT_LADY + Vector3(-1.6, 1.3, 0), Color(1.0, 0.82, 0.7))
		Build.cyl(self, 0.26, 0.15, CAT_LADY + Vector3(-1.6, 1.55, 0), Color(0.8, 0.8, 0.85))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 2), Vector2(20, 17), 13, "swe")

func server_start() -> void:
	for i in SLOTS.size():
		fire.append(0.0)
		fire_ent.append(-1)
		_spread_t.append(6.0)
	for h in HYDRANTS:
		var n = game.spawn("prop", h + Vector3(0, 1.0, -1.0), {"parts": [
			{"shape": "cyl", "radius": 0.12, "height": 0.8, "rot": Vector3(90, 0, 0), "color": Color(0.75, 0.2, 0.15)},
			{"shape": "cyl", "radius": 0.08, "height": 0.25, "rot": Vector3(90, 0, 0), "offset": Vector3(0, 0, -0.5), "color": Color(0.85, 0.7, 0.3)},
		], "mass": 6.0, "fragility": 0.0, "tool": "hose", "anchor": h + Vector3(0, 0.8, 0), "label_h": 0.5,
			"status": ["HOSE\n(grab, hold slap)", ""]})
		hoses.append(n)
	_ignite(1, 0.5)
	if Net.lab == "hose" or Net.lab == "hose_up":
		_cat_t = 1e9
		_ignite_t = 1e9


func on_player_spawned(p) -> void:
	if Net.lab != "hose" and Net.lab != "hose_up" or p.peer_id != 1:
		return
	# Stand in front of the ground-floor middle window (or back off for upstairs), hose in hand.
	var upstairs := Net.lab == "hose_up"
	if upstairs:
		_ignite(4, 0.8)
		fire[1] = 0.0
		game.despawn(fire_ent[1])
		fire_ent[1] = -1
	var stand := Vector3(0, 1.3, HOUSE_Z + (7.0 if upstairs else 2.2))
	respawn(p, stand)
	p.facing = Vector3(0, 0, -1)
	reset_prop(hoses[1], stand + Vector3(0, -0.3, -0.8))
	lab_m["fire_before"] = fire[4 if upstairs else 1]
	lab_m["_start"] = stand
	var z := Vector2.ZERO
	var up := Vector2(0, -1)
	lab_run([[0.4, z, 0, "idle"], [0.4, up * 0.2, 2, "grab"], [5.0, up * 0.05, 2 | 4, "spray"], [0.5, z, 0, "drop"]])


func _ignite(i: int, amount := 0.15) -> void:
	if fire[i] > 0.0:
		return
	fire[i] = amount
	var f = game.spawn("prop", SLOTS[i], {"parts": [
		{"shape": "sphere", "radius": 0.9, "color": Color(1.0, 0.35, 0.05, 0.85), "nocol": true},
		{"shape": "sphere", "radius": 0.55, "offset": Vector3(0, 0.3, 0.25), "color": Color(1.0, 0.85, 0.2, 0.9), "nocol": true},
	], "frozen": true, "nograb": true, "fragility": 0.0, "hp_scale": true, "name": ""})
	f.health = amount
	fire_ent[i] = f.eid
	game.fx("fire", SLOTS[i], 1.0)


func _extinguish(i: int, by: int) -> void:
	fire[i] = 0.0
	game.fx("steam", SLOTS[i], 1.5)
	if fire_ent[i] >= 0:
		game.despawn(fire_ent[i])
	fire_ent[i] = -1
	if by != 0:
		put_out[by] = put_out.get(by, 0) + 1
		game.announce("%s put out a fire" % pname_of(by))


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	var now := Time.get_ticks_msec() / 1000.0
	# Fires grow, spread, and burn the house.
	var burning := 0
	for i in SLOTS.size():
		if fire[i] <= 0.0:
			continue
		burning += 1
		fire[i] = minf(1.0, fire[i] + 0.05 * dt)
		var f = game.entities.get(fire_ent[i])
		if f != null and is_instance_valid(f):
			f.health = fire[i]
		damage += fire[i] * fire[i] * 70.0 * dt
		if fire[i] >= 0.7:
			_spread_t[i] -= dt
			if _spread_t[i] <= 0.0:
				_spread_t[i] = 7.0
				var ns: Array = NEIGHBORS[i]
				var n: int = ns[randi() % ns.size()]
				if fire[n] <= 0.0:
					_ignite(n)
					game.announce("The fire is spreading!")
	if damage >= HOUSE_VALUE:
		_burned = true
	_ignite_t -= dt
	if _ignite_t <= 0.0:
		_ignite_t = lerpf(14.0, 7.0, clampf(_t / 120.0, 0.0, 1.0))
		var cands: Array = []
		for i in SLOTS.size():
			if fire[i] <= 0.0:
				cands.append(i)
		if not cands.is_empty():
			_ignite(cands[randi() % cands.size()])
			game.announce("NEW FIRE")
	# Hoses: tether, spray state, and the bucking.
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
	var ph := lab_tick(dt)
	if ph != "":
		var me = game.players_by_peer.get(1)
		var slot := 4 if Net.lab == "hose_up" else 1
		lab_m["fire_now"] = fire[slot]
		lab_m["held"] = me != null and me.grab_target == hoses[1]
		if me != null and ph == "spray":
			lab_m["holder_pushed_m"] = me.global_position.distance_to(lab_m["_start"])
			lab_m["spraying"] = hoses[1].state >= 1
		if fire[slot] <= 0.0 and not lab_m.has("out_after_s"):
			lab_m["out_after_s"] = _t
	if lab_tl.is_empty() and lab_m.has("_start"):
		lab_m.erase("_start")
	_cat_tick(dt)
	# Soaked players dry off slowly.
	for pid in _soak.keys():
		_soak[pid] = maxf(0.0, _soak[pid] - dt * 0.5)


func on_tool(p, tool, dt: float) -> void:
	if tool.data.get("tool", "") != "hose":
		return
	tool.set_meta("spray_t", Time.get_ticks_msec() / 1000.0)
	var holders := maxi(1, int(tool.get_meta("grabbers", 1)))
	var fwd: Vector3 = -tool.global_basis.z
	fwd.y = 0.0
	fwd = fwd.normalized()
	# Kickback: pushes back and whips side to side. One holder can't fully fight it; two can.
	if holders == 1:
		var side := Vector3(-fwd.z, 0, fwd.x)
		var whip := sin(_t * 6.5 + p.peer_id) * 520.0
		tool.apply_central_force(-fwd * 380.0 + side * whip)
	else:
		tool.apply_central_force(-fwd * 120.0)
	# Follow the arc until it hits the house or the ground.
	# Aim up / down with the camera: from the lawn to the upstairs windows.
	var up := clampf(tool.SPRAY_UP + float(p.aim.y) * 1.6, 0.1, 1.8)
	tool.set_meta("spray_up", up)
	var pts: Array = tool.spray_points(tool.global_transform, 14, 0.07, up)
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
	for i in SLOTS.size():
		if fire[i] <= 0.0:
			continue
		for q in used:
			if (q as Vector3).distance_to(SLOTS[i]) < SPRAY_R:
				fire[i] -= dt * (0.4 if holders == 1 else 0.6)
				if fire[i] <= 0.0:
					_extinguish(i, p.peer_id)
				break
	# Water shoves whatever it hits. People fall over.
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
				c.apply_central_force(fwd * 2600.0)
				var s: float = _soak.get(c.peer_id, 0.0) + dt
				_soak[c.peer_id] = s
				if s > 0.35 and c.knocked <= 0.0:
					c.knock(1.0)
					hosed[p.peer_id] = hosed.get(p.peer_id, 0) + 1
					game.announce("%s hosed %s" % [p.pname, c.pname])
					_soak[c.peer_id] = 0.0
			else:
				c.apply_central_force(fwd * minf(c.mass, 20.0) * 30.0)


func _cat_tick(dt: float) -> void:
	_cat_t -= dt
	if _cat_t <= 0.0:
		_cat_t = randf_range(14.0, 20.0)
		var cands: Array = []
		for i in 6:
			if fire[i] > 0.2:
				cands.append(i)
		if not cands.is_empty():
			var i: int = cands[randi() % cands.size()]
			var cat = game.spawn("prop", SLOTS[i] + Vector3(0, -0.5, 0.35), {"parts": [
				{"size": Vector3(0.45, 0.28, 0.25), "color": Color(1.0, 0.6, 0.2)},
				{"shape": "sphere", "radius": 0.16, "offset": Vector3(0, 0.15, 0.2), "color": Color(1.0, 0.65, 0.25)},
				{"size": Vector3(0.05, 0.05, 0.35), "offset": Vector3(0, 0.12, -0.25), "rot": Vector3(-40, 0, 0), "color": Color(1.0, 0.6, 0.2), "nocol": true},
			], "mass": 4.0, "fragility": 0.0, "frozen": true, "label_h": 0.6, "status": ["MEOW!!", "*zoomies*"], "name": ""})
			cats[cat.eid] = {"t": 0.0, "slot": i, "jumped": false, "landed": false}
			game.announce("THERE'S A CAT IN THE WINDOW", true)
	for id in cats.keys():
		var c = game.entities.get(id)
		if c == null or not is_instance_valid(c):
			cats.erase(id)
			continue
		var info: Dictionary = cats[id]
		info["t"] += dt
		if not info["jumped"] and info["t"] > 5.0:
			info["jumped"] = true
			c.freeze = false
			c.apply_central_impulse(Vector3(randf_range(-1.5, 1.5), 2.0, 4.0) * c.mass)
			game.announce("THE CAT JUMPED. CATCH IT!")
		elif info["jumped"] and not info["landed"]:
			if int(c.get_meta("grabbers", 0)) > 0:
				info["landed"] = true
				var who: int = c.get_meta("last_toucher", 0)
				caught[who] = caught.get(who, 0) + 1
				game.announce("%s CAUGHT THE CAT" % pname_of(who), true)
			elif c.global_position.y < 0.5 and c.linear_velocity.y > -0.5:
				info["landed"] = true
				c.ai = "hop"
				c.state = 1
				game.announce("The cat landed. It is FURIOUS. Grab it!")
		if c.global_position.distance_to(CAT_LADY + Vector3(0, 0.3, 0)) < 1.6:
			rescued += 1
			game.fx("poof", c.global_position, 1.0)
			game.announce("CAT RESCUED (%d)" % rescued, true)
			cats.erase(id)
			game.despawn(id)
		elif info["t"] > 50.0:
			lost_cats += 1
			game.announce("A cat ran away. It will remember this.")
			cats.erase(id)
			game.despawn(id)


func on_prop_fell(prop) -> void:
	if hoses.has(prop):
		reset_prop(prop, (prop.data["anchor"] as Vector3) + Vector3(0, 0.3, -1.0))
		return
	cats.erase(prop.eid)
	super.on_prop_fell(prop)


func is_over() -> bool:
	return time_left == 0.0 or _burned


func _saved() -> int:
	return maxi(0, HOUSE_VALUE - int(damage))


func hud() -> Dictionary:
	var burning := 0
	for f in fire:
		if f > 0.0:
			burning += 1
	return {"title": title, "timer": time_left, "lines": [
		"House: $%d / $%d" % [_saved(), HOUSE_VALUE],
		"Fires: %d   Cats rescued: %d" % [burning, rescued],
	]}


func results_text() -> String:
	var lines: Array = ["RAGDOLL FIREFIGHTERS", ""]
	if _burned:
		lines.append("THE HOUSE BURNED DOWN.")
		lines.append("On the bright side, the cats are fine. Mostly.")
	else:
		lines.append("House saved: $%d of $%d" % [_saved(), HOUSE_VALUE])
		note_all(everyone(), "Saved the house")
	lines.append("Cats rescued: %d   Cats lost: %d" % [rescued, lost_cats])
	lines.append("")
	award(lines, put_out, "Fire chief: %s (%d fires out)")
	award(lines, caught, "Cat catcher: %s")
	award(lines, hosed, "Hosed the most friends: %s (%d)", "shame")
	return "\n".join(PackedStringArray(lines))
