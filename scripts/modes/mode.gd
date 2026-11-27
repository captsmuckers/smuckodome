extends Node3D
## Base for all modes. build_static() runs on every peer (must be deterministic);
## everything else runs on the server only.

const Build = preload("res://scripts/build.gd")
const GRASS := Color(0.36, 0.62, 0.28)
const ASPHALT := Color(0.22, 0.22, 0.24)
const WALL := Color(0.93, 0.88, 0.78)
const WALL_SEE := Color(0.93, 0.88, 0.78, 0.45)
const WOOD := Color(0.55, 0.38, 0.22)
const DARK_WOOD := Color(0.32, 0.2, 0.12)
const WHITE := Color(0.95, 0.95, 0.95)
const BLACK := Color(0.08, 0.08, 0.08)

var game
var title := "MODE"
var blurb := ""
var kill_y := -12.0
var cam_offset := Vector3(0, 11, 10)
var cam_fixed := false
var cam_focus := Vector3.ZERO
var spawn_center := Vector3(0, 1.5, 0)
var time_left := -1.0
var damage_by := {}  # peer -> dollars of damage caused
var credit_by := {}  # peer -> dollars of good work
var scores := {}     # peer -> points (competitive modes)
var lives := {}      # peer -> lives left (elimination modes)
var allow_tape := false


func build_static() -> void:
	pass


func server_start() -> void:
	pass


func server_tick(dt: float) -> void:
	if time_left > 0.0:
		time_left = maxf(0.0, time_left - dt)


func is_over() -> bool:
	return time_left == 0.0


func results_text() -> String:
	return ""


func hud() -> Dictionary:
	return {"title": title, "timer": time_left, "lines": []}


func spawn_point(_pid: int, idx: int) -> Vector3:
	return spawn_center + Vector3((idx % 4) * 1.3 - 1.95, 0, (idx / 4) * 1.3)


func on_player_spawned(_p) -> void:
	pass


func on_player_fell(p) -> void:
	respawn(p)


func on_prop_fell(prop) -> void:
	game.despawn(prop.eid)


func on_prop_damaged(_prop, dollars: float, who: int) -> void:
	if who != 0:
		damage_by[who] = damage_by.get(who, 0.0) + dollars


func on_prop_jolt(_prop, _dv: float) -> void:
	pass


func on_slap(_a, _b) -> void:
	pass


func on_tape(_a, _b) -> void:
	pass


# ------------------------------------------------------------------ helpers

func respawn(p, where = null) -> void:
	if p.vehicle != null and is_instance_valid(p.vehicle):
		p.vehicle.eject(false)
	var pos: Vector3 = where if where != null else spawn_point(p.peer_id, randi() % 4) + Vector3.UP * 0.5
	p.global_transform = Transform3D(Basis(), pos)
	p.linear_velocity = Vector3.ZERO
	p.angular_velocity = Vector3.ZERO
	p.last_v = Vector3.ZERO


func reset_prop(prop, pos: Vector3) -> void:
	prop.global_transform = Transform3D(Basis(), pos)
	prop.linear_velocity = Vector3.ZERO
	prop.angular_velocity = Vector3.ZERO
	prop.last_v = Vector3.ZERO


func pname_of(pid: int) -> String:
	return Net.players[pid].name if Net.players.has(pid) else "someone"


func players() -> Array:
	var out: Array = []
	for p in game.players_by_peer.values():
		if is_instance_valid(p):
			out.append(p)
	return out


func in_box(pos: Vector3, lo: Vector3, hi: Vector3) -> bool:
	return pos.x >= lo.x and pos.x <= hi.x and pos.y >= lo.y and pos.y <= hi.y and pos.z >= lo.z and pos.z <= hi.z


func blame_lines() -> Array:
	var out: Array = []
	var ids := damage_by.keys()
	ids.sort_custom(func(a, b): return damage_by[a] > damage_by[b])
	for pid in ids:
		if damage_by[pid] >= 1.0:
			out.append("%s: $%d in damages" % [pname_of(pid), int(damage_by[pid])])
	return out


func top_of(d: Dictionary) -> int:
	var best := 0
	var bv := -1.0
	for k in d:
		if d[k] > bv:
			bv = d[k]
			best = k
	return best


## Spawns a valuable prop. Furniture helper used by several modes.
func furniture(pname: String, d: Dictionary, pos: Vector3, yaw := 0.0) -> Node3D:
	d["name"] = pname
	return game.spawn("prop", Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), pos), d)


# ------------------------------------------------------------------ competitive helpers

func add_score(pid: int, n: float) -> void:
	scores[pid] = scores.get(pid, 0.0) + n


## Lines like "1. Alex  12" sorted high to low.
func ranking(d: Dictionary, fmt := "%d") -> Array:
	var ids := d.keys()
	ids.sort_custom(func(a, b): return d[a] > d[b])
	var out: Array = []
	for i in ids.size():
		out.append(("%d. %s  " + fmt) % [i + 1, pname_of(ids[i]), d[ids[i]]])
	return out


func alive_count() -> int:
	var n := 0
	for pid in lives:
		if lives[pid] > 0 and game.players_by_peer.has(pid):
			n += 1
	return n


func lives_text() -> String:
	var parts: Array = []
	for pid in lives:
		if game.players_by_peer.has(pid):
			parts.append("%s %s" % [pname_of(pid), "x".repeat(lives[pid]) if lives[pid] > 0 else "OUT"])
	return "   ".join(PackedStringArray(parts))


## Seat a player in a fresh vehicle at pos.
func give_vehicle(p, kind: String, pos: Vector3, yaw := 0.0):
	var v = game.spawn("vehicle", Transform3D(Basis(Vector3.UP, yaw), pos), {"kind": kind, "color": p.color})
	v.enter(p)
	return v
