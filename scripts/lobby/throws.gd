extends "res://scripts/lobby/part.gd"
## Casual throw games (NW corner), thrown at from one line with beanbags. Like the hoop and the lane,
## they're how people learn the grab/throw controls without a lesson: tap grab to keep a bag, hold
## slap to wind up (the arc shows where it lands), let go.
##   CORNHOLE  a raised board with a hole: in the hole = 3 points, on the board = 1. First to 21 wins
##             (a personal tally, it just resets).
##   TIN CANS  five cans on a plank. Knock them all down: a little moment, then they stand back up.

const HOLE_PTS := 3
const BOARD_PTS := 1
const WIN_PTS := 21
const BAG_BACK := 2.0         # a thrown bag that's done walks itself back to the line
const CAN_RESET := 2.5        # after all cans are down
const CAN_IDLE := 8.0         # some cans down, nothing happening: stand them back up

var bags: Array = []
var _homes := {}
var _held_by := {}
var _thrown := {}             # bag eid -> {by, t, cans}
var _back := {}
var _idle := {}
var points := {}              # pid -> cornhole points toward 21
var holes := 0
var on_board := 0
var wins := 0
var cans: Array = []
var can_spots: Array = []
var _can_t := 0.0
var _all_down := -1.0         # seconds since every can went down (-1 = not all down)
var _last_by := 0
var _last_t := 99.0
var clears := 0               # times all cans went down
var can_resets := 0
var _sync_t := 0.0
var _sent := {}

# client
var _me := {}


func build() -> void:
	key_hint("Tap {grab} to keep a beanbag. Hold {slap} to throw further, follow the arc", Vector3(-23.5, 1.4, Yard.THROW_LINE_Z + 1.2), 12.0)


func server_start() -> void:
	var cols := [Color(0.9, 0.3, 0.3), Color(0.3, 0.5, 0.9), Color(0.95, 0.75, 0.2), Color(0.4, 0.8, 0.4)]
	var xs := [-28.0, -26.5, -21.0, -19.5]
	for i in 4:
		var at := Vector3(xs[i], 0.2, Yard.THROW_LINE_Z + 0.8)
		var b = game.spawn("prop", at, {"toy": "beanbag", "name": "beanbag", "size": Vector3(0.32, 0.12, 0.32), "color": cols[i],
			"mass": 0.8, "bounce": 0.0, "friction": 1.0, "damp": 0.3, "adamp": 2.0, "fragility": 0.0})
		bags.append(b.eid)
		_homes[b.eid] = at
	for i in Yard.CAN_N:
		can_spots.append(Vector3(Yard.CAN_PLANK.x - 1.0 + i * 0.5, Yard.CAN_PLANK.y + 0.12, Yard.CAN_PLANK.z))
		cans.append(_spawn_can(can_spots[i]).eid)


func _spawn_can(at: Vector3):
	return game.spawn("prop", at, {"toy": "can", "name": "can", "shape": "cyl", "radius": 0.07, "height": 0.22,
		"color": Color(0.8, 0.82, 0.85), "mass": 0.25, "bounce": 0.2, "fragility": 0.0, "model": "food/soda-can"})


func tick(dt: float) -> void:
	_last_t += dt
	_tick_bags(dt)
	_tick_cans(dt)
	_sync(dt)


# ------------------------------------------------------------------ beanbags + cornhole

func _home(id: int) -> void:
	var e = alive(id)
	if e == null:
		return
	drop_all(e)
	game.fx("poof", e.global_position, 0.3)
	put(e, Transform3D(Basis(), _homes[id]))
	_back.erase(id)
	_idle.erase(id)


func _tick_bags(dt: float) -> void:
	for id in _back.keys():
		_back[id] -= dt
		if _back[id] <= 0.0:
			_home(id)
	for id in bags:
		var e = alive(id)
		if e == null:
			continue
		if held(e):
			_held_by[id] = int(e.get_meta("last_toucher", 0))
			_thrown.erase(id)
			_back.erase(id)
			_idle[id] = 0.0
			continue
		if _held_by.has(id):   # just thrown (or dropped)
			var by: int = _held_by[id]
			_held_by.erase(id)
			if by != 0:
				_thrown[id] = {"by": by, "t": 0.0, "cans": _cans_down()}
				_last_by = by
				_last_t = 0.0
		var pos: Vector3 = e.global_position
		if _thrown.has(id):
			var th: Dictionary = _thrown[id]
			th.t += dt
			var in_hole: bool = absf(pos.x - Yard.HOLE.x) < Yard.HOLE_W * 0.5 and absf(pos.z - Yard.HOLE.z) < Yard.HOLE_W * 0.5 and pos.y < Yard.BOARD_H - 0.04
			var resting: bool = th.t > 0.4 and e.linear_velocity.length() < 0.3
			if in_hole or resting or th.t > 5.0:
				_thrown.erase(id)
				_landed(int(th.by), pos, in_hole, int(th.cans))
				if pos.z < Yard.THROW_LINE_Z - 0.5:
					_back[id] = BAG_BACK
			continue
		# Lying around somewhere else: back to the line after a while
		var far: bool = pos.distance_to(_homes[id]) > 1.5
		_idle[id] = float(_idle.get(id, 0.0)) + dt if far else 0.0
		if _idle[id] > 12.0 or pos.y < -3.0:
			_home(id)


func _on_board(p: Vector3) -> bool:
	var c := Yard.HOLE_BOARD
	return absf(p.x - c.x) < Yard.BOARD_SIZE.x * 0.5 and absf(p.z - c.z) < Yard.BOARD_SIZE.y * 0.5 and p.y > Yard.BOARD_H - 0.05 and p.y < Yard.BOARD_H + 0.35


func _landed(by: int, pos: Vector3, in_hole: bool, cans_before: int) -> void:
	var pts := 0
	if in_hole:
		pts = HOLE_PTS
		holes += 1
		game.fx("poof", Yard.HOLE + Vector3.UP * 0.3, 0.6)
		sfx("kart_item", Yard.HOLE, 1.0, 1.1)
	elif _on_board(pos):
		pts = BOARD_PTS
		on_board += 1
		sfx("click", pos, 0.8, 1.0)
	if pts > 0 and game.players_by_peer.has(by):
		var total: int = int(points.get(by, 0)) + pts
		if total >= WIN_PTS:
			wins += 1
			points[by] = 0
			note(by, "21! CORNHOLE CHAMP")
			game.announce("%s won a game of cornhole" % mode.pname_of(by))
			sfx("jingle", Yard.HOLE, 1.0, 1.0)
		else:
			points[by] = total
			note(by, "%s  +%d   (%d / %d)" % ["CORNHOLE!" if in_hole else "On the board", pts, total, WIN_PTS], in_hole)
		return
	# Near the cans? Say how many it got.
	var got := _cans_down() - cans_before
	if got > 0 and game.players_by_peer.has(by) and _all_down < 0.0:
		note(by, "%d can%s!" % [got, "" if got == 1 else "s"], false)


# ------------------------------------------------------------------ tin cans

func _can_down(e, spot: Vector3) -> bool:
	return e == null or e.global_position.y < spot.y - 0.12 or e.global_basis.y.dot(Vector3.UP) < 0.6 \
		or Vector2(e.global_position.x - spot.x, e.global_position.z - spot.z).length() > 0.35


func _cans_down() -> int:
	var n := 0
	for i in cans.size():
		if _can_down(alive(cans[i]), can_spots[i]):
			n += 1
	return n


func _tick_cans(dt: float) -> void:
	var down := _cans_down()
	if _all_down >= 0.0:
		_all_down += dt
		if _all_down > CAN_RESET:
			_reset_cans()
		return
	if down == cans.size():
		_all_down = 0.0
		clears += 1
		var by: int = _last_by if _last_t < 5.0 else 0
		game.fx("boom", Yard.CAN_PLANK + Vector3.UP * 0.3, 0.5)
		sfx("announce_big", Yard.CAN_PLANK, 1.0, 1.2)
		if by != 0 and game.players_by_peer.has(by):
			note(by, "ALL CANS DOWN!")
			game.announce("%s cleared the tin cans" % mode.pname_of(by))
		return
	_can_t = _can_t + dt if down > 0 and _thrown.is_empty() else 0.0
	if _can_t > CAN_IDLE:
		_reset_cans()


func _reset_cans() -> void:
	can_resets += 1
	_all_down = -1.0
	_can_t = 0.0
	for i in cans.size():
		var e = alive(cans[i])
		if e == null:
			cans[i] = _spawn_can(can_spots[i]).eid
			continue
		drop_all(e)
		put(e, Transform3D(Basis(), can_spots[i]))
	game.fx("poof", Yard.CAN_PLANK + Vector3.UP * 0.2, 0.5)


# ------------------------------------------------------------------ prompt

func _sync(dt: float) -> void:
	_sync_t += dt
	if _sync_t < 0.3:
		return
	_sync_t = 0.0
	for p in mode.players():
		var d := {"pts": int(points.get(p.peer_id, 0))}
		if _sent.get(p.peer_id, {}) != d:
			_sent[p.peer_id] = d
			to_peer(p.peer_id, "_c_me", [d])


@rpc("authority", "call_remote", "reliable")
func _c_me(d: Dictionary) -> void:
	_me = d


func prompt(p) -> String:
	if toy_of(held_by(p)) != "beanbag":
		return ""
	var pos: Vector3 = p.global_position
	if pos.x < -23.5:
		return "Cornhole %d/%d: in the hole +3, on the board +1" % [int(_me.get("pts", 0)), WIN_PTS]
	return "Knock all the cans off the plank"
