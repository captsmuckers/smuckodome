extends "res://scripts/lobby/part.gd"
## Lobby courts: a basketball half-court (make detector, SWISH, personal streaks, best streak on a
## board) and a 6-pin bowling lane with bumpers (pins reset by themselves; STRIKE / SPARE).

const BALL_R := 0.19
const STREAK_RESET_Y := 0.4   # a shot that hits the ground before going in is a miss
const BALL_IDLE := 8.0        # balls lying off the court go back
const BOWL_SETTLE := 2.2      # after the ball reaches the pins, wait this long, then count
const BOWL_MAX_ROLL := 8.0
const PIN_H := 0.56
const PIN_R := 0.11

var balls: Array = []         # basketball entity ids
var ball_home: Array = []
var _shot := {}               # ball eid -> {by, from_y}  a shot in the air
var _prev_y := {}
var _held_by := {}            # ball eid -> last holder (while held)
var _ball_idle := {}
var streak := {}              # pid -> makes in a row
var best := [0, ""]           # best streak [n, name]
var makes := 0
var swishes := 0

var pins: Array = []          # pin entity ids
var pin_spots: Array = []
var bowl_ball := 0
var bowl_state := "ready"     # ready, rolling, settle
var bowl_t := 0.0
var bowl_roll := 0            # 0 first ball of the frame, 1 second
var bowler := 0
var _knock_t := 0.0           # pins knocked over by someone walking through: reset after a bit
var bowl_log: Array = []      # [what, pins down] per roll (labs)
var resets := 0
var _board_t := 0.0
var _hoop_text := "BEST STREAK\n-"
var _lane_text := "LAST ROLL\n-"

# client
var _hoop_board: Label3D = null
var _lane_board: Label3D = null


func build() -> void:
	# Two chalkboards: best streak by the hoop, last roll by the lane.
	var hb := Build.board(self, "BEST STREAK\n00 by SOMEBODY", Vector3(Yard.COURT.x + 4.6, 0, Yard.BACKBOARD_Z + 0.6), -20.0, 30)
	_hoop_board = _face_label(hb)
	var lb := Build.board(self, "LAST ROLL\nSOMEBODY: STRIKE", Vector3(Yard.LANE_X - 2.4, 0, Yard.FOUL_Z - 2.0), -90.0, 30)
	_lane_board = _face_label(lb)
	_show_boards()
	key_hint("Hold {slap} to throw further, let go when the arc drops into the hoop", Vector3(Yard.HOOP.x, 1.9, Yard.COURT.z + 1.5), 12.0)
	key_hint("Tap {grab} to keep the ball. Aim down the lane, hold {slap} and let go", Vector3(Yard.LANE_X - 1.6, 1.7, Yard.FOUL_Z + 1.2), 11.0)


func _face_label(board: Node3D) -> Label3D:
	var out: Label3D = null
	for c in board.get_children():
		if c is Label3D:
			out = c if out == null else out
	# both faces show the text: keep a list on the board itself
	board.set_meta("faces", board.get_children().filter(func(c): return c is Label3D))
	return out


func server_start() -> void:
	for i in 2:
		var home := Vector3(Yard.COURT.x - 1.0 + i * 2.0, 0.4, Yard.COURT.z + 3.5)
		var b = game.spawn("prop", home, _ball_data())
		balls.append(b.eid)
		ball_home.append(home)
	for i in 3:
		for j in i + 1:
			pin_spots.append(Vector3(Yard.LANE_X + (j - i * 0.5) * Yard.PIN_GAP, PIN_H * 0.5 + 0.06, Yard.PIN_Z - i * Yard.PIN_GAP * 0.87))
	for s in pin_spots:
		pins.append(_spawn_pin(s).eid)
	bowl_ball = _spawn_bowl_ball().eid


static func _ball_data() -> Dictionary:
	return {"toy": "basketball", "name": "basketball", "shape": "sphere", "radius": BALL_R,
		"color": Color(0.95, 0.5, 0.15), "mass": 0.6, "bounce": 0.72, "friction": 0.8, "damp": 0.05, "fragility": 0.0}


func _spawn_pin(at: Vector3):
	return game.spawn("prop", at, {"toy": "pin", "name": "pin", "mass": 1.5, "fragility": 0.0, "bounce": 0.3, "friction": 0.4, "adamp": 0.3, "parts": [
		{"shape": "cyl", "radius": PIN_R, "height": PIN_H, "color": Color(0.97, 0.97, 0.95)},
		{"shape": "cyl", "radius": PIN_R + 0.005, "height": 0.05, "offset": Vector3(0, 0.12, 0), "color": Color(0.85, 0.15, 0.15), "nocol": true},
		{"shape": "sphere", "radius": PIN_R * 0.8, "offset": Vector3(0, PIN_H * 0.5, 0), "color": Color(0.97, 0.97, 0.95), "nocol": true},
	]})


func _spawn_bowl_ball():
	return game.spawn("prop", Yard.BALL_HOME, {"toy": "bowling", "name": "bowling ball", "shape": "sphere", "radius": 0.22,
		"color": Color(0.2, 0.25, 0.75), "mass": 6.0, "bounce": 0.05, "friction": 0.4, "damp": 0.02, "fragility": 0.0})


func tick(dt: float) -> void:
	_tick_hoop(dt)
	_tick_lane(dt)
	_board_t -= dt
	if _board_t <= 0.0:
		_board_t = 3.0   # late joiners
		bcast("_c_boards", [_hoop_text, _lane_text])


# ------------------------------------------------------------------ basketball

func _tick_hoop(dt: float) -> void:
	var rim := Yard.HOOP
	for i in balls.size():
		var b = alive(balls[i])
		if b == null:
			balls[i] = game.spawn("prop", ball_home[i], _ball_data()).eid
			continue
		var id: int = b.eid
		var pos: Vector3 = b.global_position
		var py: float = _prev_y.get(id, pos.y)
		_prev_y[id] = pos.y
		if held(b):
			_held_by[id] = int(b.get_meta("last_toucher", 0))
			_shot.erase(id)
			_ball_idle[id] = 0.0
			continue
		if _held_by.has(id):   # just let go: a shot (if they're on the court)
			var by: int = _held_by[id]
			_held_by.erase(id)
			if by != 0 and _on_court(pos) and pos.distance_to(rim) > 1.2:
				_shot[id] = {"by": by}
		# Through the hoop: crossing the rim plane going down, inside the ring.
		var flat := Vector2(pos.x - rim.x, pos.z - rim.z).length()
		if py >= rim.y and pos.y < rim.y and b.linear_velocity.y < 0.0 and flat < Yard.RIM_R - BALL_R * 0.6:
			var by: int = int(_shot[id].by) if _shot.has(id) else int(b.get_meta("last_toucher", 0))
			_shot.erase(id)
			_score(by, flat < 0.16, b)
		elif _shot.has(id) and pos.y < STREAK_RESET_Y:
			var by: int = _shot[id].by
			_shot.erase(id)
			if int(streak.get(by, 0)) >= 2:
				note(by, "Streak over at %d" % streak[by], false)
			streak[by] = 0
		# Lost balls go back
		var lost: bool = not _on_court(pos) or pos.y < -2.0
		_ball_idle[id] = float(_ball_idle.get(id, 0.0)) + dt if lost else 0.0
		if _ball_idle[id] > BALL_IDLE or pos.y < -5.0:
			_ball_idle[id] = 0.0
			game.fx("poof", pos, 0.4)
			put(b, Transform3D(Basis(), ball_home[i]))


func _on_court(p: Vector3) -> bool:
	var c := Yard.COURT
	return absf(p.x - c.x) < Yard.COURT_SIZE.x * 0.5 + 1.0 and absf(p.z - c.z) < Yard.COURT_SIZE.y * 0.5 + 1.0


func _score(by: int, swish: bool, b) -> void:
	makes += 1
	if swish:
		swishes += 1
	game.fx("poof", Yard.HOOP + Vector3.DOWN * 0.3, 0.6)
	sfx("announce_big" if swish else "kart_item", Yard.HOOP, 1.0, 1.0)
	if by == 0 or not game.players_by_peer.has(by):
		return
	var n: int = int(streak.get(by, 0)) + 1
	streak[by] = n
	var who: String = mode.pname_of(by)
	var word := "SWISH!" if swish else "BUCKET!"
	note(by, "%s  %s" % [word, ("%d in a row" % n) if n > 1 else "Keep it going"])
	if n >= 3 or swish:
		game.announce("%s: %s%s" % [who, word, (" (%d in a row)" % n) if n > 1 else ""])
	if n > int(best[0]):
		best = [n, who]
		_hoop_text = "BEST STREAK\n%d by %s" % [n, who]
		bcast("_c_boards", [_hoop_text, _lane_text])


# ------------------------------------------------------------------ bowling

func _pin_down(e, spot: Vector3) -> bool:
	return e == null or e.global_basis.y.dot(Vector3.UP) < 0.75 or Vector2(e.global_position.x - spot.x, e.global_position.z - spot.z).length() > 0.3 \
		or e.global_position.y < 0.0


func _tick_lane(dt: float) -> void:
	var ball = alive(bowl_ball)
	if ball == null:
		bowl_ball = _spawn_bowl_ball().eid
		return
	var bp: Vector3 = ball.global_position
	var in_lane := absf(bp.x - Yard.LANE_X) < Yard.LANE_W * 0.5 + 0.1 and bp.z < Yard.FOUL_Z and bp.z > Yard.BACKSTOP_Z
	bowl_t += dt
	match bowl_state:
		"ready":
			if not held(ball) and in_lane and ball.linear_velocity.z < -1.0:
				bowl_state = "rolling"
				bowl_t = 0.0
				bowler = int(ball.get_meta("last_toucher", 0))
				_knock_t = 0.0
				return
			# Somebody knocked the pins over by hand (or walked through them): put them back.
			var down := 0
			for i in pins.size():
				var e = alive(pins[i])
				if e == null or (not e.freeze and _pin_down(e, pin_spots[i])):
					down += 1
			_knock_t = _knock_t + dt if down > 0 else 0.0
			if _knock_t > 4.0:
				_knock_t = 0.0
				_reset_pins(true)
			# A ball lying off the approach goes back to the ball return.
			if not held(ball) and bp.distance_to(Yard.BALL_HOME) > 1.0 and ball.linear_velocity.length() < 0.2:
				_ball_idle[bowl_ball] = float(_ball_idle.get(bowl_ball, 0.0)) + dt
				if _ball_idle[bowl_ball] > 6.0:
					_ball_back(ball)
			else:
				_ball_idle[bowl_ball] = 0.0
		"rolling":
			var at_pins: bool = bp.z < Yard.PIN_Z + 0.6
			var stopped: bool = ball.linear_velocity.length() < 0.3 and bowl_t > 1.0
			if at_pins or stopped or bowl_t > BOWL_MAX_ROLL or held(ball):
				bowl_state = "settle"
				bowl_t = 0.0
		"settle":
			if bowl_t > BOWL_SETTLE:
				_count()


func _count() -> void:
	var standing := 0
	var fell: Array = []
	for i in pins.size():
		var e = alive(pins[i])
		if e != null and e.freeze:
			continue   # swept after the first ball
		if _pin_down(e, pin_spots[i]):
			fell.append(i)
		else:
			standing += 1
	var who: String = mode.pname_of(bowler) if bowler != 0 else "Somebody"
	var what := ""
	if standing == 0 and bowl_roll == 0:
		what = "STRIKE!"
	elif standing == 0:
		what = "SPARE!"
	elif fell.is_empty():
		what = "Gutter ball. (There are no gutters.)" if bowl_roll == 0 else "Missed them all"
	else:
		what = "%d pin%s" % [fell.size(), "" if fell.size() == 1 else "s"]
	bowl_log.append([what, fell.size()])
	if bowler != 0:
		note(bowler, what, standing == 0)
	if standing == 0:
		game.announce("%s bowled a %s" % [who, what.trim_suffix("!")])
		game.fx("boom", Vector3(Yard.LANE_X, 0.8, Yard.PIN_Z - 0.5), 0.6)
	_lane_text = "LAST ROLL\n%s: %s" % [who, what.trim_suffix(" (There are no gutters.)")]
	bcast("_c_boards", [_hoop_text, _lane_text])
	var ball = alive(bowl_ball)
	if ball != null:
		_ball_back(ball)
	if standing == 0 or bowl_roll == 1:
		bowl_roll = 0
		_reset_pins(false)
	else:
		bowl_roll = 1
		# Sweep the fallen pins onto the rack by the lane for the second ball.
		for k in fell.size():
			var e = alive(pins[fell[k]])
			if e == null:
				continue
			drop_all(e)
			put(e, Transform3D(Basis(Vector3.RIGHT, PI * 0.5), Vector3(Yard.LANE_X + 2.0, 0.2, Yard.PIN_Z - 1.4 + k * 0.4)))
			e.freeze_mode = RigidBody3D.FREEZE_MODE_STATIC
			e.freeze = true
	bowl_state = "ready"
	bowl_t = 0.0


func _reset_pins(quiet: bool) -> void:
	resets += 1
	for i in pins.size():
		var e = alive(pins[i])
		if e == null:
			pins[i] = _spawn_pin(pin_spots[i]).eid
			continue
		drop_all(e)
		e.freeze = false
		put(e, Transform3D(Basis(), pin_spots[i]))
	bowl_roll = 0
	if not quiet:
		game.fx("poof", Vector3(Yard.LANE_X, 0.4, Yard.PIN_Z - 0.4), 0.8)


func _ball_back(ball) -> void:
	_ball_idle[bowl_ball] = 0.0
	drop_all(ball)
	game.fx("poof", ball.global_position, 0.4)
	put(ball, Transform3D(Basis(), Yard.BALL_HOME))


# ------------------------------------------------------------------ prompts + boards (client)

func prompt(p) -> String:
	var h = held_by(p)
	match toy_of(h):
		"basketball":
			return "Shoot: hold {slap}, let go when the arc drops into the hoop"
		"bowling":
			return "Bowl: aim down the lane, hold {slap} and let go"
	return ""


@rpc("authority", "call_remote", "reliable")
func _c_boards(hoop: String, lane: String) -> void:
	_hoop_text = hoop
	_lane_text = lane
	_show_boards()


func _show_boards() -> void:
	for b in [[_hoop_board, _hoop_text], [_lane_board, _lane_text]]:
		if b[0] == null or not is_instance_valid(b[0]):
			continue
		for l in (b[0].get_parent().get_meta("faces", []) as Array):
			if is_instance_valid(l):
				(l as Label3D).text = b[1]
