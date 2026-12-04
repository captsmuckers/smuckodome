extends "res://scripts/lobby/casino/wing_machine.gd"
## TREEHOUSE CLIMB (casino.md 3.14), in the Rec Room on the east wall: a little treehouse tower of 8 rows of
## boards nailed up a trunk, with a climbing kid on it. Pick EASY / MEDIUM / HARD, type a bet, press CLIMB:
## the kid waits at the foot of the tree. Press a BOARD button (1-4, or 1-3 on MEDIUM) to step onto that
## board of the next row up: a good board and you're a row higher and the multiplier climbs; a rotten one
## snaps and the kid drops into the leaf pile (the stake is gone). CASH OUT any time after the first row;
## the top row cashes out for you.
##   EASY    4 boards a row, 1 rotten    (3 in 4 safe)   top row x9.5
##   MEDIUM  3 boards a row, 1 rotten    (2 in 3 safe)   top row x24
##   HARD    4 boards a row, 2 rotten    (1 in 2 safe)   top row x243
## The maths: the server picks every row's rotten boards when you start (never sent until that row is stepped
## on or the round ends). After k rows the multiplier is 0.95 / safe^k, so a fair game with one 5% cut:
## every way of playing returns 95% (minus rounding down). --lab=casino_climb measures it.

const ROWS := 8
const EDGE := 0.95
const DIFFS := [["EASY", 4, 1], ["MEDIUM", 3, 1], ["HARD", 4, 2]]   # name, boards a row, rotten a row

var diff := 0                 # server: the difficulty picked (kept between rounds)
var force_rot: Array = []     # labs: the rows' rotten boards ([[i, ...], ...]) for the next round


func _init() -> void:
	super()
	id = "climb"
	title = "TREEHOUSE CLIMB"
	spot = L.CLIMB
	yaw = 180.0
	tint = Color(0.05, 0.5, 0.45)


static func boards(d: int) -> int:
	return int(DIFFS[d][1])


static func safe_p(d: int) -> float:
	return float(int(DIFFS[d][1]) - int(DIFFS[d][2])) / float(DIFFS[d][1])


static func mult_at(d: int, rows: int) -> float:
	return EDGE / pow(safe_p(d), rows) if rows > 0 else 1.0


func _roll_rot(d: int) -> Array:
	if not force_rot.is_empty():
		var f: Array = force_rot.duplicate(true)
		force_rot.clear()
		return f
	var out: Array = []
	for r in ROWS:
		var pool: Array = range(boards(d))
		var rot: Array = []
		for k in int(DIFFS[d][2]):
			rot.append(pool.pop_at(_rng.randi_range(0, pool.size() - 1)))
		out.append(rot)
	return out


## Labs: n random rounds (random difficulty, random boards, cash out at a random row 1..8).
static func lab_rtp(n: int, seed_v := 51) -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = seed_v
	var bet := 0
	var paid := 0
	var tops := 0
	for i in n:
		var b := 10 + 5 * r.randi_range(0, 18)
		var d := r.randi_range(0, 2)
		var target := r.randi_range(1, ROWS)
		bet += b
		var rows := 0
		var alive := true
		while alive and rows < target:
			var pool: Array = range(boards(d))
			var rot: Array = []
			for k in int(DIFFS[d][2]):
				rot.append(pool.pop_at(r.randi_range(0, pool.size() - 1)))
			if rot.has(r.randi_range(0, boards(d) - 1)):
				alive = false
			else:
				rows += 1
		if alive:
			paid += pay_of(b, mult_at(d, rows))
			tops += 1 if rows == ROWS else 0
	return {"rounds": n, "rtp": float(paid) / bet, "tops": tops}


# ------------------------------------------------------------------ server

func can(_pid: int, bid: String) -> bool:
	var on := not rnd.is_empty()
	if bid.begins_with("d"):
		return not on
	if bid == "play":
		return not on
	if bid == "cash":
		return on and int(rnd.step) > 0
	if bid.begins_with("b"):
		return on and int(bid.substr(1)) < boards(int(rnd.diff))
	return false


func act(pid: int, bid: String) -> void:
	if bid.begins_with("d"):
		diff = clampi(int(bid.substr(1)), 0, 2)
		_dirty = true
	elif bid == "play":
		play(pid)
	elif bid == "cash":
		cash_out()
	elif bid.begins_with("b"):
		step(int(bid.substr(1)))


func begin(_pid: int) -> void:
	rnd.diff = diff
	rnd.rot = _roll_rot(diff)
	rnd.path = []             # the board stepped on at each row


## Step onto board i of the next row.
func step(i: int) -> void:
	if rnd.is_empty() or i < 0 or i >= boards(int(rnd.diff)):
		return
	var row := int(rnd.step)
	(rnd.path as Array).append(i)
	if (rnd.rot[row] as Array).has(i):
		rnd.fell = true
		bcast("_c_st", [state()])   # (the snap shows before the round ends)
		bust("fell")
		return
	rnd.step = row + 1
	rnd.mult = mult_at(int(rnd.diff), int(rnd.step))
	_dirty = true
	if int(rnd.step) >= ROWS:
		cash_out("top")


func view() -> Dictionary:
	var v := {"diff": diff}
	if not rnd.is_empty():
		v["diff"] = int(rnd.diff)
		v["path"] = (rnd.path as Array).duplicate()
		# the rotten boards of the rows already stepped on (the rest stay secret)
		var shown: Array = []
		for r in (rnd.path as Array).size():
			shown.append((rnd.rot[r] as Array).duplicate())
		v["rot"] = shown
		v["fell"] = bool(rnd.get("fell", false))
	return v


# ------------------------------------------------------------------ the look

const TOWER := Vector3(-0.05, 0.0, 0.0)   # the trunk's foot (machine space)
const ROW_Y0 := 1.75
const ROW_DY := 0.33
const ROW_X := 0.35                        # the boards stand out from the trunk toward the player
const BOARD_W := 0.24

var _planks: Array = []       # client: [row][board] -> MeshInstance3D
var _kid: Node3D = null
var _kid_at := Vector3.ZERO
var _row_l: Array = []
var _mats := {}
var _last_path := -1
var _fall_t := -1.0


static func board_btn(i: int) -> Vector3:
	return Vector3(0.42, 1.17, 0.36 - i * 0.24)


static func plank_pos(d: int, row: int, i: int) -> Vector3:
	var n := boards(d)
	return TOWER + Vector3(ROW_X, ROW_Y0 + row * ROW_DY, (float(n - 1) * 0.5 - i) * (BOARD_W + 0.06))


func build_game() -> void:
	for k in 3:
		var dd: Array = DIFFS[k]
		desk_btn("d%d" % k, -0.17, 0.08 - k * 0.27, {"glyph": str(dd[0]), "label": "%s (%d BOARDS, %d ROTTEN)" % [dd[0], dd[1], dd[2]],
			"color": [Color(0.45, 0.9, 0.4), Color(1.0, 0.78, 0.2), Color(0.95, 0.3, 0.25)][k], "size": Vector3(0.24, 0.035, 0.08), "glyph_h": 0.04})
	for i in 4:   # the BOARD buttons: a row of big plank-coloured buttons on a sign under the deck, facing you
		btn.add(self, "b%d" % i, root, Buttons.face(board_btn(i), Vector3(1, 0, 0), Vector3(0, 1, 0)), {"glyph": "BOARD %d" % (i + 1),
			"label": "BOARD %d" % (i + 1), "color": Color(0.85, 0.6, 0.32), "size": Vector3(0.21, 0.05, 0.17), "glyph_h": 0.04})
	desk_btn("play", 0.06, -0.02, {"glyph": "CLIMB", "label": "CLIMB BUTTON", "color": Color(0.35, 0.9, 0.3), "size": Vector3(0.3, 0.055, 0.18), "glyph_h": 0.075})
	desk_btn("cash", 0.06, -0.42, {"glyph": "CASH OUT", "label": "CASH OUT", "color": Color(1.0, 0.75, 0.15), "size": Vector3(0.36, 0.055, 0.18), "glyph_h": 0.06})
	Build.collider(self, Vector3(0.5, 5.6, 2.1), w(Vector3(-0.2, 2.8, 0)), yaw)
	if Net.dedicated:
		return
	# the backdrop: a sky-blue board with clouds, a tree trunk, leaves on top, a treehouse hut at the top
	Build.box(root, Vector3(0.1, 5.6, 2.2), Vector3(-0.38, 2.8, 0), Color(0.6, 0.8, 1.0), Vector3.ZERO, false)
	Build.box(root, Vector3(0.45, 0.12, 1.4), Vector3(0.12, ROW_Y0 - ROW_DY - 0.06, 0), Color(0.55, 0.36, 0.2), Vector3.ZERO, false)   # the deck at the foot
	Build.box(root, Vector3(0.5, ROW_Y0 - ROW_DY - 0.12, 1.4), Vector3(0.0, (ROW_Y0 - ROW_DY - 0.12) * 0.5, 0), tint.darkened(0.45), Vector3.ZERO, false)
	for cl in [Vector3(-0.32, 3.5, 0.45), Vector3(-0.32, 2.4, -0.6), Vector3(-0.32, 4.2, -0.3)]:
		Build.box(root, Vector3(0.02, 0.16, 0.42), cl, Color(1, 1, 1), Vector3.ZERO, false)
	Build.cyl(root, 0.16, 3.8, TOWER + Vector3(0, 3.0, 0), Color(0.42, 0.27, 0.13), Vector3.ZERO, false)
	for lv in [Vector3(-0.1, 5.0, 0), Vector3(-0.05, 4.85, 0.5), Vector3(-0.05, 4.9, -0.5), Vector3(-0.15, 5.2, 0.2)]:
		var leaf := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.42
		sm.height = 0.7
		leaf.mesh = sm
		leaf.material_override = Build.mat(Color(0.2, 0.6, 0.18))
		leaf.position = lv
		root.add_child(leaf)
	# the hut at the top: walls, a red roof, a door
	Build.box(root, Vector3(0.5, 0.42, 0.7), Vector3(0.05, ROW_Y0 + ROWS * ROW_DY + 0.12, 0), Color(0.75, 0.5, 0.28), Vector3.ZERO, false)
	Build.box(root, Vector3(0.6, 0.06, 0.82), Vector3(0.05, ROW_Y0 + ROWS * ROW_DY + 0.38, 0.0), Color(0.85, 0.15, 0.12), Vector3(0, 0, 0), false)
	Build.box(root, Vector3(0.02, 0.26, 0.16), Vector3(0.31, ROW_Y0 + ROWS * ROW_DY + 0.08, 0), Color(0.3, 0.18, 0.1), Vector3.ZERO, false)
	L.neon(root, "TREEHOUSE CLIMB", Vector3(-0.3, 5.75, 0), 64, Color(0.6, 1.0, 0.45), 90.0)
	# the leaf pile at the foot (where a faller lands)
	var pile := MeshInstance3D.new()
	var ps := SphereMesh.new()
	ps.radius = 0.24
	ps.height = 0.2
	pile.mesh = ps
	pile.material_override = Build.mat(Color(0.85, 0.45, 0.12))
	pile.position = _pile()
	root.add_child(pile)
	build_led(Vector3(-0.32, 2.0, 0.84), 0.42, 0.9)
	Build.box(root, Vector3(0.06, 0.26, 1.06), Vector3(0.39, 1.17, 0), Color(0.3, 0.18, 0.1), Vector3.ZERO, false)   # the BOARD buttons' sign
	# rows of planks (all 4 built; a MEDIUM row hides one) and the multiplier by each row
	for r in ROWS:
		var row: Array = []
		for i in 4:
			var mi := MeshInstance3D.new()
			var bm := BoxMesh.new()
			bm.size = Vector3(0.36, 0.05, BOARD_W)
			mi.mesh = bm
			root.add_child(mi)
			row.append(mi)
		_planks.append(row)
		var l := Label3D.new()
		l.font_size = 40
		l.pixel_size = 0.0022
		l.outline_size = 8
		l.outline_modulate = Color(0.05, 0.1, 0.2)
		l.modulate = Color(1, 1, 0.85)
		l.double_sided = false
		l.rotation_degrees.y = 90
		l.position = Vector3(ROW_X - 0.08, ROW_Y0 + r * ROW_DY - 0.02, -0.66)   # (by its row of boards: on the backdrop it sat in a cloud and drifted off its row)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT
		root.add_child(l)
		_row_l.append(l)
	_kid = make_kid()
	root.add_child(_kid)
	_kid_at = _foot()
	_kid.position = _kid_at


func _foot() -> Vector3:
	return Vector3(0.25, ROW_Y0 - ROW_DY, 0.2)


static func _pile() -> Vector3:
	return Vector3(0.22, ROW_Y0 - ROW_DY + 0.02, -0.45)


func _pmat(col: Color) -> StandardMaterial3D:
	var k := col.to_html()
	if not _mats.has(k):
		_mats[k] = Build.mat(col)
	return _mats[k]


func lit(bid: String) -> bool:
	var on: bool = cs.get("on", false)
	if bid.begins_with("d") or bid == "play":
		return not on
	if bid == "cash":
		return on and int(cs.get("step", 0)) > 0
	if bid.begins_with("b"):
		return on and int(bid.substr(1)) < boards(int(cs.get("diff", 0)))
	return false


func button_label(bid: String) -> String:
	if bid.begins_with("b") and cs.get("on", false):
		var d := int(cs.get("diff", 0))
		var nx := int(cs.get("step", 0)) + 1
		return "BOARD %d · ROW %d %s" % [int(bid.substr(1)) + 1, nx, mult_s(mult_at(d, nx)).replace("x", "×")]
	if bid == "cash" and cs.get("on", false) and int(cs.get("step", 0)) > 0:
		return "CASH OUT %s" % Chips.fmt(pay_of(int(cs.bet), float(cs.mult)))
	return ""


func draw() -> void:
	if _kid == null:
		return
	var on: bool = cs.get("on", false)
	var d := int(cs.get("diff", 0))
	var path: Array = cs.get("path", [])
	var rot: Array = cs.get("rot", [])
	var fell: bool = cs.get("fell", false)
	for r in ROWS:
		for i in 4:
			var mi: MeshInstance3D = _planks[r][i]
			mi.visible = i < boards(d)
			if not mi.visible:
				continue
			mi.position = plank_pos(d, r, i)
			mi.rotation = Vector3.ZERO
			var col := Color(0.72, 0.5, 0.28)
			if r < rot.size():
				if (rot[r] as Array).has(i):
					col = Color(0.35, 0.3, 0.12)   # rotten (shown once that row's stepped on)
					if r < path.size() and int(path[r]) == i:
						mi.rotation_degrees = Vector3(0, 0, -35)   # snapped
						mi.position += Vector3(0.05, -0.1, 0)
				elif r < path.size() and int(path[r]) == i:
					col = Color(0.95, 0.8, 0.35)
			elif on and r == int(cs.get("step", 0)):
				col = Color(0.9, 0.65, 0.35)   # the row you're choosing on
			mi.material_override = _pmat(col)
		var l: Label3D = _row_l[r]
		l.text = mult_s(mult_at(d, r + 1)).replace("x", "×")
		l.modulate = Color(0.5, 1.0, 0.5) if on and r < int(cs.get("step", 0)) else (Color(1, 0.9, 0.3) if on and r == int(cs.get("step", 0)) else Color(1, 1, 0.85, 0.8))
	# the kid: at the foot, on the last good board, or falling
	var target := _foot()
	if on and not fell and int(cs.get("step", 0)) > 0:
		var row := int(cs.step) - 1
		target = plank_pos(d, row, int(path[row])) + Vector3(0.02, 0.03, 0)
	if fell and not path.is_empty():
		var row2 := path.size() - 1
		_kid_at = plank_pos(d, row2, int(path[row2])) + Vector3(0.02, 0.03, 0)
		_kid.position = _kid_at
		_fall_t = 0.0
		AudioS.at("clunk", w(_kid_at), 0.8, 0.7)
	elif path.size() != _last_path or not on:
		if target != _kid_at:
			var tw := _kid.create_tween()
			var mid := (_kid_at + target) * 0.5 + Vector3(0, 0.25, 0)
			tw.tween_property(_kid, "position", mid, 0.14).set_ease(Tween.EASE_OUT)
			tw.tween_property(_kid, "position", target, 0.14).set_ease(Tween.EASE_IN)
			_kid_at = target
			if on and path.size() > 0:
				AudioS.at("jump", w(target), 0.5, 1.3)
	_last_path = path.size()
	if on:
		var m := float(cs.get("mult", 1.0))
		led_text("%s\nBET %s\nROW %d/%d\n%s\nCASH %s" % [DIFFS[d][0], Chips.fmt(int(cs.bet)), int(cs.get("step", 0)), ROWS,
			mult_s(m).replace("x", "×"), Chips.fmt(pay_of(int(cs.bet), m)) if int(cs.get("step", 0)) > 0 else "-"], Color(0.45, 1.0, 0.55))
	else:
		led_idle("%s\n%d BOARDS\n%d ROTTEN" % [DIFFS[d][0], DIFFS[d][1], DIFFS[d][2]], Color(1.0, 0.85, 0.35))
	# the difficulty buttons: the picked one stays bright
	for k in 3:
		var e: Dictionary = btn.all.get(id + "|d%d" % k, {})
		if e.get("glyph") != null:
			(e.glyph as Label3D).text = ("> %s <" if k == d else "%s") % DIFFS[k][0]


func _process(dt: float) -> void:
	if _fall_t < 0.0 or _kid == null:
		return
	_fall_t += dt
	var k := minf(1.0, _fall_t / 0.7)
	var pile := _pile() + Vector3(0, 0.08, 0)
	_kid.position = _kid_at.lerp(pile, k) + Vector3(0.25 * sin(k * PI), 0, 0)
	_kid.rotation.z = k * TAU * 1.5
	if k >= 1.0:
		_fall_t = -1.0
		_kid.rotation = Vector3.ZERO
		_kid_at = pile
		Fx.spawn(root, "poof", w(pile), 0.6)
		AudioS.at("splat", w(pile), 0.7, 1.0)


func ended(why: String, pay: int, mult: float) -> void:
	get_tree().create_timer(0.75 if why == "fell" else 0.2).timeout.connect(_end_show.bind(why, pay, mult))


func _end_show(why: String, pay: int, mult: float) -> void:
	show_end(why, pay, mult, "ROTTEN BOARD!")
	if pay > 0:
		led_hold(("THE TOP!\n" if why == "top" else "CASHED\nOUT\n") + "WIN\n+%s\n%s" % [Chips.fmt(pay), mult_s(mult).replace("x", "×")], Color(1.0, 0.9, 0.3))
	else:
		led_hold("CRACK!\nINTO\nTHE\nLEAVES", Color(1.0, 0.45, 0.35))
	if _kid != null:
		get_tree().create_timer(1.6).timeout.connect(func() -> void:
			if is_instance_valid(_kid) and not cs.get("on", false):
				_kid_at = _foot()
				_kid.position = _kid_at)


func cam_from() -> Vector3:
	return Vector3(3.4, 1.85, 0.0)   # (2026-12-03: back and up: CLIMB / ALL sat under the key chips, the top rows off the screen)


func cam_to() -> Vector3:
	return Vector3(0.3, 1.69, 0.0)
