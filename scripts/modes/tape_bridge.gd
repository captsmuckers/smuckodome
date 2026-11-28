extends "res://scripts/modes/mode.gd"
## Co-op building. A canal between you and the BBQ.
## Tape junk to the orange stakes, the rock, and each other (hold it against something, press Use).
## Press Use on something already taped (with nothing new to stick it to) to RIP the tape off.
## Tape bends a little. A piece taped at only one end can't hold a person: it snaps.
## Get everyone across, plus the grill and the cooler.

const CANAL := 3.5            # canal spans z in [-CANAL, CANAL]
const PARTY_Z := -5.0         # far yard party zone: z < PARTY_Z
const SPRINKLER_PIVOT := Vector3(-12.5, 0.45, 0)

var grill_id := -1
var cooler_id := -1
var junk: Array = []
var sprinkler = null
var _junk_t := 30.0
var _t := 0.0
var _done_early := false
var tapes := {}   # peer -> tape pieces placed
var rips := {}    # peer -> tape ripped
var snaps := 0
var lost := 0
var across := 0


func _init() -> void:
	cam_dist = 9.0
	cam_pitch = -28.0
	title = "DUCT TAPE BRIDGE"
	blurb = "Build a bridge to the BBQ. Hold junk against a stake/rock/other junk + USE = tape.\nGet EVERYONE across, plus the grill and the cooler."
	kill_y = -2.0
	time_left = 210.0
	allow_tape = true
	tape_flex_deg = 7.0
	tape_snap_load = 900.0
	tape_snap_time = 0.5
	spawn_center = Vector3(1.95, 1.3, 7.5)
	cam_offset = Vector3(0, 13, 11)


func build_static() -> void:
	var dirt := Color(0.45, 0.35, 0.25)
	# Near yard and far yard
	Build.box(self, Vector3(30, 1, 12), Vector3(0, -0.5, CANAL + 6), GRASS)
	Build.box(self, Vector3(30, 1, 12), Vector3(0, -0.5, -CANAL - 6), GRASS)
	# Canal walls and floor
	Build.box(self, Vector3(30, 4, 0.4), Vector3(0, -3, CANAL - 0.2), dirt)
	Build.box(self, Vector3(30, 4, 0.4), Vector3(0, -3, -CANAL + 0.2), dirt)
	Build.box(self, Vector3(30, 0.3, CANAL * 2), Vector3(0, -5, 0), dirt.darkened(0.3))
	Build.box(self, Vector3(30, 0.05, CANAL * 2), Vector3(0, -1.8, 0), Color(0.35, 0.55, 0.6, 0.75), Vector3.ZERO, false)
	Build.label(self, "STORM DRAIN\n(do not fall in)", Vector3(9, -1.7, 0), 50, Color(0.8, 0.95, 1.0), false).rotation_degrees.x = -90
	# Fences at the yard ends
	for z in [CANAL + 12.0, -CANAL - 12.0]:
		Build.fence_wall(self, Vector3(30, 1.4, 0.2), Vector3(0, 0.7, z))
	for x in [-15.0, 15.0]:
		Build.fence_wall(self, Vector3(0.2, 1.4, 12), Vector3(x, 0.7, CANAL + 6))
		Build.fence_wall(self, Vector3(0.2, 1.4, 12), Vector3(x, 0.7, -CANAL - 6))
	# The party on the far side
	Build.box(self, Vector3(10, 0.02, 6), Vector3(0, 0.01, PARTY_Z - 4), Color(0.9, 0.5, 0.6, 0.6), Vector3.ZERO, false)
	Build.label(self, "BBQ PARTY\nbring the grill + cooler here", Vector3(0, 3.0, PARTY_Z - 4), 56, Color(1, 0.8, 0.5))
	Build.box(self, Vector3(2.5, 0.8, 1.0), Vector3(-5.5, 0.4, PARTY_Z - 6.0), WHITE)
	# Sprinkler base
	Build.cyl(self, 0.4, 0.5, SPRINKLER_PIVOT + Vector3(0, -0.2, 0), Color(0.3, 0.3, 0.3))
	# Kenney neighbourhood around the play area (visual only)
	Build.surround(self, Vector3(0, 0, 0), Vector2(15, 15.5), 15, "nwe")

func server_start() -> void:
	# Fence posts on both banks and one rock in the middle: things to tape to.
	for x in [-8.0, -4.0, 0.0, 4.0, 8.0]:
		for z in [CANAL + 0.25, -CANAL - 0.25]:
			_anchor("Stake", {"parts": [
				{"size": Vector3(0.6, 0.3, 0.6), "color": Color(0.55, 0.55, 0.6)},
				{"shape": "cyl", "radius": 0.12, "height": 0.5, "offset": Vector3(0, 0.25, 0), "color": Color(1, 0.6, 0.1), "nocol": true},
			]}, Vector3(x, -0.1, z))
	_anchor("Rock", {"shape": "cyl", "radius": 0.9, "height": 4.6, "color": Color(0.5, 0.5, 0.52), "model": "nature/rock_tallA"}, Vector3(0.0, -2.5, 0))
	_anchor("Rock", {"shape": "cyl", "radius": 0.7, "height": 4.4, "color": Color(0.48, 0.47, 0.5), "model": "nature/rock_tallA", "model_yaw": 90.0}, Vector3(-8.0, -2.6, 0.3))
	# The junk pile
	for i in 5:
		_junk("Plank", {"size": Vector3(3.4, 0.12, 0.5), "color": WOOD, "mass": 14.0}, Vector3(-7 + i * 1.0, 0.2 + i * 0.13, 8))
	_junk("Door", {"size": Vector3(2.1, 0.08, 0.9), "color": Color(0.9, 0.9, 0.85), "mass": 18.0}, Vector3(4, 0.15, 7))
	_junk("Door", {"size": Vector3(2.1, 0.08, 0.9), "color": Color(0.6, 0.3, 0.2), "mass": 18.0}, Vector3(4, 0.3, 9))
	_junk("Ladder", {"parts": [
		{"size": Vector3(3.8, 0.1, 0.08), "offset": Vector3(0, 0, -0.25), "color": Color(0.75, 0.75, 0.78)},
		{"size": Vector3(3.8, 0.1, 0.08), "offset": Vector3(0, 0, 0.25), "color": Color(0.75, 0.75, 0.78)},
		{"size": Vector3(3.6, 0.06, 0.46), "color": Color(0.75, 0.75, 0.78, 0.0), "nocol": false},
	], "mass": 10.0}, Vector3(8, 0.2, 7))
	_junk("Pallet", {"size": Vector3(1.2, 0.15, 1.2), "color": Color(0.7, 0.55, 0.35), "mass": 12.0}, Vector3(10, 0.2, 9))
	_junk("Pallet", {"size": Vector3(1.2, 0.15, 1.2), "color": Color(0.7, 0.55, 0.35), "mass": 12.0}, Vector3(10, 0.4, 9))
	_junk("Mattress", {"size": Vector3(2.0, 0.25, 1.4), "color": Color(0.7, 0.8, 0.95), "mass": 20.0, "bounce": 0.6}, Vector3(-10, 0.2, 10))
	for i in 3:
		_junk("Box", {"size": Vector3(0.6, 0.6, 0.6), "color": Color(0.72, 0.56, 0.36), "mass": 4.0}, Vector3(-3 + i * 0.7, 0.35, 11))
	var g = furniture("THE GRILL", {"parts": [
		{"size": Vector3(1.0, 0.5, 0.6), "offset": Vector3(0, 0.45, 0), "color": BLACK},
		{"size": Vector3(0.9, 0.45, 0.5), "offset": Vector3(0, -0.05, 0), "color": Color(0.25, 0.25, 0.25)},
		{"shape": "sphere", "radius": 0.12, "offset": Vector3(0, 0.78, 0), "color": Color(0.4, 0.4, 0.4), "nocol": true},
	], "mass": 60.0, "value": 500, "fragility": 0.5, "label_h": 1.4}, Vector3(-1, 0.6, 10))
	grill_id = g.eid
	var c = furniture("The Cooler", {"size": Vector3(0.8, 0.5, 0.5), "color": Color(0.2, 0.5, 0.9), "mass": 25.0, "value": 200, "fragility": 0.8, "label_h": 0.9}, Vector3(1.5, 0.3, 10))
	cooler_id = c.eid
	sprinkler = game.spawn("kinematic", SPRINKLER_PIVOT, {"parts": [
		{"size": Vector3(9.0, 0.25, 0.25), "offset": Vector3(4.5, 0.3, 0), "color": Color(0.9, 0.85, 0.2)},
		{"shape": "cyl", "radius": 0.2, "height": 0.6, "color": Color(0.3, 0.3, 0.3)},
	]})


var _lab_planks: Array = []
var _anchors: Array = []


func on_player_spawned(p) -> void:
	if p.peer_id != 1 or not Net.lab.begins_with("bridge"):
		return
	_junk_t = 1e9
	# Pre-built bridge at x=0: plank near-post -> rock -> plank -> far-post (or one cantilever plank).
	var y := 0.08
	var p1 = game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(0, y, 2.0)), {"size": Vector3(3.4, 0.12, 0.5), "color": WOOD, "mass": 14.0, "fragility": 0.0})
	_lab_planks.append(p1)
	var post_near = _anchor_at(Vector3(0, -0.1, CANAL + 0.25))
	var post_far = _anchor_at(Vector3(0, -0.1, -CANAL - 0.25))
	var rock = _anchor_at(Vector3(0, -2.5, 0))
	game.tape(p1, post_near, 1)
	if Net.lab == "bridge":
		game.tape(p1, rock, 1)
		var p2 = game.spawn("prop", Transform3D(Basis(Vector3.UP, PI * 0.5), Vector3(0, y, -2.0)), {"size": Vector3(3.4, 0.12, 0.5), "color": WOOD, "mass": 14.0, "fragility": 0.0})
		_lab_planks.append(p2)
		game.tape(p2, rock, 1)
		game.tape(p2, post_far, 1)
	respawn(p, Vector3(0, 1.3, 6.0))
	var up := Vector2(0, -1)
	if Net.lab == "bridge_idle":
		lab_run([[6.0, Vector2.ZERO, 0, "idle"]])
	else:
		lab_run([[0.5, Vector2.ZERO, 0, "idle"], [4.0, up * 0.6, 0, "walk"], [1.5, Vector2.ZERO, 0, "stand"]])


func _anchor_at(pos: Vector3):
	for e in game.entities.values():
		if is_instance_valid(e) and e is RigidBody3D and e.freeze and e.global_position.distance_to(pos) < 0.3:
			return e
	return null


func _lab_measure(dt: float) -> void:
	var ph := lab_tick(dt)
	if ph == "":
		return
	var me = game.players_by_peer.get(1)
	lab_m["snaps"] = snaps
	lab_m["joints"] = game.tape_joints().size()
	for jt in game.tape_joints():
		lab_m["max_load"] = maxf(lab_m.get("max_load", 0.0), float(jt.get_meta("load", 0.0)))
	if me:
		lab_m["min_z"] = minf(lab_m.get("min_z", 99.0), me.global_position.z)
		lab_m["fell"] = lab_m.get("fell", false) or me.global_position.y < -0.5
	for i in _lab_planks.size():
		var pl = _lab_planks[i]
		if is_instance_valid(pl):
			var k := "plank%d_max_tilt" % i
			lab_m[k] = maxf(lab_m.get(k, 0.0), rad_to_deg(pl.global_basis.y.angle_to(Vector3.UP)))
			lab_m["plank%d_min_y" % i] = minf(lab_m.get("plank%d_min_y" % i, 9.0), pl.global_position.y)


func _anchor(pname: String, d: Dictionary, pos: Vector3) -> void:
	d["frozen"] = true
	d["nograb"] = true
	d["fragility"] = 0.0
	d["name"] = ""
	d["mass"] = 500.0
	game.spawn("prop", pos, d)


func _junk(pname: String, d: Dictionary, pos: Vector3) -> void:
	d["fragility"] = 0.0
	var j = game.spawn("prop", pos, d)
	j.set_meta("junk", pname)
	junk.append(j.eid)


func server_tick(dt: float) -> void:
	super.server_tick(dt)
	_t += dt
	_lab_measure(dt)
	# The sprinkler wakes up after a while and sweeps the left side of the canal.
	if sprinkler:
		var on := _t > 40.0 and fmod(_t, 20.0) < 12.0
		var ang := sin(_t * 0.9) * deg_to_rad(55.0) if on else 0.0
		sprinkler.global_transform = Transform3D(Basis(Vector3.UP, ang), SPRINKLER_PIVOT + (Vector3.ZERO if on else Vector3.DOWN * 2.0))
	# The neighbor keeps throwing junk over the fence.
	_junk_t -= dt
	if _junk_t <= 0.0:
		_junk_t = 30.0
		game.announce("The neighbor threw more junk over the fence")
		for i in 2:
			var j = game.spawn("prop", Vector3(randf_range(-8, 8), 4.0, CANAL + 10.5), {"size": Vector3(3.4, 0.12, 0.5),
				"color": WOOD.darkened(randf() * 0.3), "mass": 14.0, "fragility": 0.0, "vel": Vector3(0, 1, -4)})
			junk.append(j.eid)
	# Anything that sinks into the storm drain is swept away.
	for id in junk.duplicate():
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and e.global_position.y < -2.6:
			on_prop_fell(e)
	for id in [grill_id, cooler_id]:
		var e = game.entities.get(id)
		if e != null and is_instance_valid(e) and e.global_position.y < -2.6:
			on_prop_fell(e)
	# Win check
	across = 0
	var all_across := true
	for p in players():
		if p.global_position.z < -CANAL - 0.5 and p.global_position.y > -0.5:
			across += 1
		else:
			all_across = false
	if all_across and across > 0 and _in_party(grill_id) and _in_party(cooler_id):
		_done_early = true


func _in_party(id: int) -> bool:
	var e = game.entities.get(id)
	return e != null and is_instance_valid(e) and e.global_position.z < PARTY_Z and e.global_position.y > -0.5


func on_player_fell(p) -> void:
	game.fx("splash", Vector3(p.global_position.x, -1.8, p.global_position.z), 1.2)
	game.announce("%s fell in the storm drain" % p.pname)
	respawn(p, Vector3(randf_range(-4, 4), 1.3, CANAL + 4.0))


func on_prop_fell(prop) -> void:
	if prop.eid == grill_id or prop.eid == cooler_id:
		game.untape(prop)
		reset_prop(prop, Vector3(randf_range(-2, 2), 0.8, CANAL + 6.0))
		game.announce("%s fell in. Fished it out." % prop.pname)
		return
	if junk.has(prop.eid):
		lost += 1
		junk.erase(prop.eid)
		game.untape(prop)
		game.fx("splash", Vector3(prop.global_position.x, -1.8, prop.global_position.z), 0.8)
	super.on_prop_fell(prop)


func on_tape(_a, _b, by := 0) -> void:
	if by != 0:
		tapes[by] = tapes.get(by, 0) + 1


func on_untape(a, by: int) -> void:
	rips[by] = rips.get(by, 0) + 1
	game.announce("%s ripped the tape off the %s" % [pname_of(by), a.get_meta("junk", "thing").to_lower()])


func on_tape_snap(_a, _b) -> void:
	snaps += 1


func is_over() -> bool:
	return time_left == 0.0 or _done_early


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": [
		"Across: %d / %d" % [across, players().size()],
		"Grill: %s   Cooler: %s" % ["AT PARTY" if _in_party(grill_id) else "not yet", "AT PARTY" if _in_party(cooler_id) else "not yet"],
		"Tape snapped: %d   Junk lost: %d" % [snaps, lost],
	]}


func results_text() -> String:
	var lines: Array = ["DUCT TAPE BRIDGE", ""]
	if _done_early:
		lines.append("EVERYONE MADE IT with %ds to spare!" % int(time_left))
		lines.append("The burgers are on. Nobody asks about the bridge.")
		note_all(everyone(), "Bridge crew")
	else:
		lines.append("%d of %d made it across." % [across, players().size()])
		lines.append("Grill: %s   Cooler: %s" % ["delivered" if _in_party(grill_id) else "MISSING", "delivered" if _in_party(cooler_id) else "MISSING"])
		lines.append("The party ate chips. Just chips.")
	lines.append("Tape snapped %d times, %d pieces of junk lost to the drain." % [snaps, lost])
	lines.append("")
	award(lines, tapes, "Master builder: %s (%d tapes)")
	award(lines, rips, "Saboteur: %s (ripped %d)", "shame")
	return "\n".join(PackedStringArray(lines))
