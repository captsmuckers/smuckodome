extends Node
## --lab=walls: can a launched player leave the map? Works in every mode (built-ins and add-ons).
## The host player is flung outward in 16 directions at high speed (and upward), from its spawn and from
## the middle of every walled area (or of the level), and tracked every physics tick (before the game's own fall check).
##   out   flings that got outside the play area: mode.play_areas when the mode has hard walls
##         (Mode.wall_in), else the box around every world collider (layer 1) of the level
##   fell  went under mode.kill_y (deliberate pits count as long as they are inside the walls)
## Prints LAB walls {"mode", "bounds" ("walls" or "geometry"), "out", "fell", "fell_out", "max_d", "esc" [...]}
## and FAIL when anyone got out. Modes with stages: pass their own stage flag (WALLS_ARGS in tools/wall_audit.sh).

const SPEED := 32.0      # m/s outward
const UP := 15.0         # m/s upward (apex ~11 m, a ~90 m throw on open ground)
const FLING_T := 3.2     # seconds tracked per fling
const SETTLE_T := 5.0    # let the mode start (countdowns, seats, spawns)
const DIRS := 16

var game
var _t := 0.0
var _plan: Array = []    # [origin, velocity]
var _i := -1
var _ft := 0.0
var _prev := Vector3.ZERO
var _bounds := AABB()
var _areas: Array = []
var _declared := false
var _res := {"out": 0, "fell": 0, "fell_out": 0, "reset": 0, "max_d": 0.0}
var _esc: Array = []
var _cur := {}
var _mode_id := ""


func _ready() -> void:
	process_physics_priority = -100   # before game.gd's _check_falls respawns a faller


func _physics_process(dt: float) -> void:
	if game == null or game.mode == null:
		return
	var p = game.players_by_peer.get(1)
	if p == null or not is_instance_valid(p):
		return
	_t += dt
	if _t < SETTLE_T:
		_mode_id = game.mode_id
		return
	if game.mode_id != _mode_id:
		_res.ended = true   # the mode ended anyway (should not happen: it's paused below)
		_finish()
		return
	# Pause the mode for the audit: the game only runs the intro (falls still respawn), so no round
	# reset, seat or booth moves us; we test the level, not the rules.
	game._state = "intro"
	game._intro_t = 1e9
	if _i < 0:
		_setup(p)
		_i = 0
		_start(p)
		return
	var pos: Vector3 = p.global_position
	if pos.distance_to(_prev) > 6.0:
		# The mode moved us (fall respawn, new round, elimination booth): this fling is over.
		_res.reset += 1
		_next(p)
		return
	_prev = pos
	if _ft < 0.05:
		p.linear_velocity = _plan[_i][1]   # again for the first ticks: a body that just landed can eat the first push
		p.last_v = p.linear_velocity
	var o: Vector3 = _plan[_i][0]
	_res.max_d = maxf(_res.max_d, Vector2(pos.x - o.x, pos.z - o.z).length())
	var inside := _inside(pos)
	if not inside and not _cur.get("out", false):
		_cur.out = true
		_res.out += 1
		_esc.append("%s->%.0f,%.0f,%.0f" % [_cur.name, pos.x, pos.y, pos.z])
	if pos.y < game.mode.kill_y and not _cur.get("fell", false):
		_cur.fell = true
		_res.fell += 1
		if not inside:
			_res.fell_out += 1
	_ft += dt
	if _ft >= FLING_T:
		_next(p)


func _inside(pos: Vector3) -> bool:
	for a in _areas:
		var b: AABB = a.grow(0.6)
		if pos.x >= b.position.x and pos.x <= b.end.x and pos.z >= b.position.z and pos.z <= b.end.z:
			return true
	return false


func _setup(p) -> void:
	var pa = game.mode.get("play_areas")
	if pa is Array and not pa.is_empty():
		_areas = pa.duplicate()
		_declared = true
		# the walled area the player starts in (else the first)
		_bounds = _areas[0]
		for a in _areas:
			var g: AABB = a.grow(0.6)
			if g.has_point(Vector3(p.global_position.x, g.get_center().y, p.global_position.z)):
				_bounds = a
	else:
		_bounds = _geometry_box()
		_areas = [_bounds]
	var origins: Array = [p.global_position + Vector3.UP * 0.3]
	var mids: Array = [_bounds]
	for a in _areas:
		if a != _bounds:
			mids.append(a)   # every other walled area too (the lobby's casino, the sumo arenas)
	for a in mids:
		var mid: Vector3 = a.get_center()
		origins.append(_floor_at(a, Vector3(mid.x, 0, mid.z), p.global_position.y))
	for oi in origins.size():
		for k in DIRS:
			var a := TAU * k / DIRS
			var d := Vector3(sin(a), 0, cos(a))
			_plan.append([origins[oi], d * SPEED + Vector3.UP * UP, ("s%d" % k) if oi == 0 else ("m%d" % k) if oi == 1 else ("a%d.%d" % [oi - 1, k])])


## Top of whatever the level has in the middle (a free spot 1.2 m above it), or the spawn height.
func _floor_at(box: AABB, at: Vector3, fallback_y: float) -> Vector3:
	var space = game.mode.get_world_3d().direct_space_state
	var q := PhysicsRayQueryParameters3D.create(Vector3(at.x, minf(box.end.y, box.position.y + 30.0) + 5.0, at.z), Vector3(at.x, box.position.y - 5.0, at.z), 1)
	var hit = space.intersect_ray(q)
	return (hit.position + Vector3.UP * 1.2) if not hit.is_empty() else Vector3(at.x, fallback_y + 0.3, at.z)


## Box around every world collider of the level (skips endless planes and > 600 m slabs).
func _geometry_box() -> AABB:
	var box := AABB()
	var first := true
	var stack: Array = [game.mode]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for c in n.get_children():
			stack.append(c)
		if not (n is CollisionShape3D) or n.shape == null or n.disabled:
			continue
		var body = n.get_parent()
		if not (body is StaticBody3D or body is AnimatableBody3D) or not (body.collision_layer & 1):
			continue
		if n.shape is WorldBoundaryShape3D:
			continue
		var aabb: AABB = n.global_transform * n.shape.get_debug_mesh().get_aabb()
		if aabb.size.x > 600.0 or aabb.size.z > 600.0:
			continue
		box = aabb if first else box.merge(aabb)
		first = false
	return box


func _start(p) -> void:
	var o: Vector3 = _plan[_i][0]
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.remove(p, false)
	p.freeze = false
	p.eliminated = false
	p.knock(FLING_T)   # launched = knocked flat: no air control braking the flight (like a real launch)
	p.global_transform = Transform3D(Basis(), o)
	p.linear_velocity = _plan[_i][1]
	p.angular_velocity = Vector3.ZERO
	p.last_v = p.linear_velocity   # no knock-down from our own push
	_prev = o
	_ft = 0.0
	_cur = {"name": _plan[_i][2]}


func _next(p) -> void:
	if OS.has_environment("WALLS_ALL"):
		print("fling %s end %s ft %.2f" % [_cur.get("name"), p.global_position, _ft])
	_i += 1
	if _i >= _plan.size():
		_finish()
		return
	_start(p)


var _done := false
func _finish() -> void:
	if _done:
		return
	_done = true
	var r := _res.duplicate()
	r.mode = _mode_id
	r.bounds = "walls" if _declared else "geometry"
	r.box = "%.0f,%.0f..%.0f,%.0f" % [_bounds.position.x, _bounds.position.z, _bounds.end.x, _bounds.end.z]
	r.max_d = snappedf(r.max_d, 0.1)
	r.esc = _esc.slice(0, 40 if OS.has_environment("WALLS_ALL") else 6)
	var ok: bool = r.out == 0 and r.fell_out == 0
	print("LAB %s %s%s" % [Net.lab, "" if ok else "FAIL ", JSON.stringify(r)])
	game.get_tree().quit()
