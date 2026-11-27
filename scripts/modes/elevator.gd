extends "res://scripts/modes/mode.gd"
## A tiny open elevator drops 20 floors. Every floor, something terrible happens.
## Fall off and you're out. Last one standing wins.

const EVENTS := ["BEES", "PIANO", "TILT", "EARTHQUAKE", "MARIACHI BAND", "GREASED FLOOR", "NO RAILINGS", "BOWLING BALL RAIN"]
const RAILS := [
	[Vector3(5.2, 1.0, 0.15), Vector3(0, 0.65, -2.55)],
	[Vector3(5.2, 1.0, 0.15), Vector3(0, 0.65, 2.55)],
	[Vector3(0.15, 1.0, 5.2), Vector3(-2.55, 0.65, 0)],
	[Vector3(0.15, 1.0, 5.2), Vector3(2.55, 0.65, 0)],
]
const BALCONY := Vector3(0, 3.2, -11.0)
const FLOORS := 20

var floor_n := FLOORS
var floor_t := 5.0
var platform = null
var rails: Array = []
var rail_drop := [0.0, 0.0, 0.0, 0.0]
var rail_gone := -1
var tilt := Vector3.ZERO
var tilt_target := Vector3.ZERO
var tilt_t := 0.0
var grease_t := 0.0
var norail_t := 0.0
var alive := {}
var started_with := 0
var _begun := false
var _t := 0.0
var event_name := ""
var _stripes: Array = []


func _init() -> void:
	title = "ELEVATOR OF DOOM"
	blurb = "Survive %d floors.\nLast one standing wins." % FLOORS
	kill_y = -3.0
	cam_fixed = true
	cam_focus = Vector3(0, 0.5, -1.0)
	cam_offset = Vector3(0, 9.5, 9.0)
	spawn_center = Vector3(0, 1.3, 0)


func spawn_point(_pid: int, idx: int) -> Vector3:
	return Vector3((idx % 3 - 1) * 1.3, 1.3, ((idx / 3) % 3 - 1) * 1.3)


func build_static() -> void:
	var shaft := Color(0.25, 0.25, 0.3)
	Build.box(self, Vector3(0.5, 60, 24), Vector3(-10, 0, -4), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(0.5, 60, 24), Vector3(10, 0, -4), shaft, Vector3.ZERO, false)
	Build.box(self, Vector3(20, 60, 0.5), Vector3(0, 0, -14), shaft.darkened(0.2), Vector3.ZERO, false)
	# Loser balcony
	Build.box(self, Vector3(8, 0.4, 3), BALCONY + Vector3(0, -0.2, 0), Color(0.5, 0.5, 0.55))
	Build.box(self, Vector3(8, 1.0, 0.15), BALCONY + Vector3(0, 0.5, 1.45), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3), BALCONY + Vector3(-4, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.box(self, Vector3(0.15, 1.0, 3), BALCONY + Vector3(4, 0.5, 0), Color(0.6, 0.6, 0.6))
	Build.label(self, "ELIMINATED", BALCONY + Vector3(0, 2.4, -0.5), 64, Color(1, 0.4, 0.4))
	# Floor stripes that scroll upward so it feels like falling (visual only, every peer animates its own)
	if not Net.dedicated:
		for i in 12:
			for x in [-9.7, 9.7]:
				_stripes.append(Build.box(self, Vector3(0.1, 0.3, 24), Vector3(x, -20 + i * 4.0, -4), Color(0.9, 0.75, 0.2), Vector3.ZERO, false))


func _process(dt: float) -> void:
	for s in _stripes:
		s.position.y += dt * 9.0
		if s.position.y > 28.0:
			s.position.y -= 48.0


func server_start() -> void:
	var cable := {"size": Vector3(0.06, 30, 0.06), "color": Color(0.2, 0.2, 0.2), "nocol": true}
	var parts := [{"size": Vector3(5.2, 0.3, 5.2), "color": Color(0.45, 0.45, 0.5)}]
	for x in [-2.4, 2.4]:
		for z in [-2.4, 2.4]:
			var c := cable.duplicate()
			c["offset"] = Vector3(x, 15, z)
			parts.append(c)
	platform = game.spawn("kinematic", Vector3.ZERO, {"parts": parts})
	for r in RAILS:
		rails.append(game.spawn("kinematic", r[1], {"parts": [{"size": r[0], "color": Color(0.85, 0.7, 0.2)}]}))


func on_player_spawned(p) -> void:
	if _begun:
		p.eliminated = true
		respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))
	else:
		alive[p.peer_id] = true


func on_player_fell(p) -> void:
	if p.eliminated:
		respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))
		return
	alive.erase(p.peer_id)
	p.eliminated = true
	game.announce("%s is OUT!" % p.pname)
	respawn(p, BALCONY + Vector3(randf_range(-3, 3), 1.2, 0))


func server_tick(dt: float) -> void:
	_t += dt
	if not _begun:
		if alive.is_empty():
			return  # wait for someone to ride
		_begun = true
		started_with = alive.size()
	for pid in alive.keys():
		if not game.players_by_peer.has(pid):
			alive.erase(pid)  # disconnected

	# Platform motion: constant rattle plus event tilts
	tilt_t -= dt
	if tilt_t <= 0.0:
		tilt_target = Vector3.ZERO
	tilt = tilt.lerp(tilt_target, 1.0 - exp(-3.0 * dt))
	var shake := Vector3(sin(_t * 37.0) * 0.02, sin(_t * 23.0) * 0.03, cos(_t * 31.0) * 0.02)
	var xf := Transform3D(Basis.from_euler(tilt), shake)
	platform.global_transform = xf
	norail_t = maxf(0.0, norail_t - dt)
	for i in 4:
		var want := 3.0 if (norail_t > 0.0 or i == rail_gone) else 0.0
		rail_drop[i] = move_toward(rail_drop[i], want, dt * 6.0)
		rails[i].global_transform = xf * Transform3D(Basis(), RAILS[i][1] + Vector3.DOWN * rail_drop[i])
	if grease_t > 0.0:
		grease_t -= dt
		if grease_t <= 0.0:
			platform.set_slippery(false)

	floor_t -= dt
	if floor_t <= 0.0 and floor_n > 0:
		floor_n -= 1
		floor_t = maxf(3.0, 5.0 - (FLOORS - floor_n) * 0.1)
		if floor_n == 10:
			rail_gone = randi() % 4
			game.announce("THE DOORS ARE STUCK OPEN", true)
		elif floor_n > 0:
			_event()


func _event() -> void:
	var e: String = EVENTS[randi() % EVENTS.size()]
	event_name = e
	game.announce(e, true)
	match e:
		"BEES":
			for i in 8:
				game.spawn("prop", Vector3(randf_range(-2, 2), 3.0 + randf() * 2.0, randf_range(-2, 2)), {
					"shape": "sphere", "radius": 0.15, "color": Color(1, 0.85, 0.1), "mass": 0.5,
					"ai": "bee", "gravity": 0.0, "damp": 2.0, "life": 9.0, "fragility": 0.0})
		"PIANO":
			game.spawn("prop", Vector3(randf_range(-1.5, 1.5), 12, randf_range(-1.5, 1.5)), {"parts": [
				{"size": Vector3(1.5, 1.2, 0.6), "color": BLACK},
				{"size": Vector3(1.5, 0.06, 0.25), "offset": Vector3(0, 0.1, -0.42), "color": WHITE},
			], "mass": 200.0, "life": 9.0, "fragility": 0.0})
		"TILT":
			tilt_target = Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized() * deg_to_rad(17.0)
			tilt_t = 3.5
		"EARTHQUAKE":
			var dir := Vector3(randf_range(-1, 1), 0, randf_range(-1, 1)).normalized()
			for p in players():
				if not p.eliminated:
					p.apply_central_impulse((dir * 5.5 + Vector3.UP * 2.0) * p.mass)
					p.knock(0.9)
		"MARIACHI BAND":
			var cols := [Color(0.9, 0.2, 0.2), Color(0.2, 0.6, 0.9), Color(0.9, 0.8, 0.2), Color(0.3, 0.8, 0.3)]
			for i in 4:
				game.spawn("prop", Vector3(randf_range(-1.8, 1.8), 2.5, randf_range(-1.8, 1.8)), {"parts": [
					{"size": Vector3(0.45, 1.1, 0.35), "color": cols[i]},
					{"shape": "cyl", "radius": 0.45, "height": 0.08, "offset": Vector3(0, 0.62, 0), "color": Color(0.85, 0.7, 0.3)},
					{"shape": "cyl", "radius": 0.15, "height": 0.2, "offset": Vector3(0, 0.72, 0), "color": Color(0.85, 0.7, 0.3), "nocol": true},
				], "mass": 15.0, "ai": "hop", "life": 12.0, "bounce": 0.3, "fragility": 0.0})
		"GREASED FLOOR":
			grease_t = 6.0
			platform.set_slippery(true)
		"NO RAILINGS":
			norail_t = 6.0
		"BOWLING BALL RAIN":
			for i in 6:
				game.spawn("prop", Vector3(randf_range(-2, 2), 8.0 + i * 1.5, randf_range(-2, 2)), {
					"shape": "sphere", "radius": 0.3, "color": Color(0.15, 0.1, 0.3), "mass": 25.0,
					"life": 8.0, "bounce": 0.2, "fragility": 0.0})


func is_over() -> bool:
	if floor_n <= 0:
		return true
	if started_with >= 2 and alive.size() <= 1:
		return true
	return started_with >= 1 and alive.is_empty()


func hud() -> Dictionary:
	var names: Array = []
	for pid in alive:
		names.append(pname_of(pid))
	return {"title": title, "timer": -1.0, "lines": [
		"Floor: %d" % floor_n,
		"Still standing: %s" % ", ".join(PackedStringArray(names)),
	], "center": ""}


func results_text() -> String:
	var names: Array = []
	for pid in alive:
		names.append(pname_of(pid))
	if names.size() == 1 and started_with >= 2:
		return "LAST ONE STANDING:\n%s\n\nThe elevator inspector has been notified." % names[0]
	if names.size() > 0:
		return "GROUND FLOOR!\n\nSurvivors: %s\n\nPlease exit the elevator in an orderly fashion." % ", ".join(PackedStringArray(names))
	return "NOBODY SURVIVED THE ELEVATOR.\n\nThe building is up for sale."
