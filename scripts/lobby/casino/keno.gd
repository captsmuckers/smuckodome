extends "res://scripts/lobby/casino/wing_machine.gd"
## KENO (casino.md 3.13), in the Rec Room on the west wall: a cabinet with a slanted board of 40 number
## buttons. Press numbers to pick them (up to 10; press again to un-pick), or QUICK PICK, CLEAR; type a
## bet, press PLAY. The machine blows 10 numbered balls out of its bubble one by one into the tray; every
## ball you picked lights gold on the board. The pay table on the cabinet follows how many you picked:
## it pays on how many of your numbers came up (x bet; 0 = nothing back).
##
## The maths: 10 of 40 drawn, so the hits on k picks are hypergeometric; PAYS[k] is tuned so every pick count
## returns 92-96% (the exact return per pick count is in lab_exact(); --lab=casino_keno checks it and plays
## 200k simulated rounds). The draw is made on the server when you press PLAY, sent with the event, and paid
## when the last ball lands (the bet's already in escrow; walking away still pays the draw).

const N := 40
const DRAW := 10
const MAX_PICKS := 10
const BALL_T := 0.38           # seconds between balls
const DRAW_T := DRAW * BALL_T + 0.9
## PAYS[k][hits] = x bet for k picks (k = 1..10).
const PAYS := [[], [0, 3.8], [0, 1.2, 8.5], [0, 0.5, 2.6, 30], [0, 0, 2, 8, 85], [0, 0, 1, 4, 25, 300],
	[0, 0, 0.5, 2.5, 12, 80, 500], [0, 0, 0.5, 1.6, 6, 25, 150, 1000], [0, 0, 0, 1.5, 4.6, 12, 60, 400, 2000],
	[0, 0, 0, 1, 3, 8, 40, 200, 1000, 2500], [0, 0, 0, 0.5, 2.3, 5, 25, 120, 500, 1500, 3000]]

var picks: Array = []         # server: the player's numbers (1..40), kept between rounds
var force: Array = []         # labs: the next draw


func _init() -> void:
	super()
	id = "keno"
	title = "KENO"
	spot = L.KENO
	yaw = 0.0
	tint = Color(0.15, 0.3, 0.95)


static func hits(p: Array, drawn: Array) -> int:
	var n := 0
	for x in p:
		if drawn.has(x):
			n += 1
	return n


static func pay_mult(k: int, h: int) -> float:
	if k < 1 or k > MAX_PICKS or h < 0 or h > k:
		return 0.0
	return float(PAYS[k][h])


func roll_draw() -> Array:
	if not force.is_empty():
		var f: Array = force.duplicate()
		force.clear()
		return f
	var pool: Array = range(1, N + 1)
	var out: Array = []
	for i in DRAW:
		var k := _rng.randi_range(0, pool.size() - 1)
		out.append(pool[k])
		pool.remove_at(k)
	return out


## The exact return for each pick count (hypergeometric).
static func lab_exact() -> Dictionary:
	var out := {}
	for k in range(1, MAX_PICKS + 1):
		var r := 0.0
		for h in range(0, k + 1):
			r += _choose(DRAW, h) * _choose(N - DRAW, k - h) / _choose(N, k) * pay_mult(k, h)
		out[k] = snappedf(r, 0.0001)
	return out


static func _choose(n: int, k: int) -> float:
	if k < 0 or k > n:
		return 0.0
	var r := 1.0
	for i in k:
		r = r * (n - i) / (i + 1)
	return r


## Labs: n random rounds (random pick count 1..10, random picks, random draw), paid the server's way.
static func lab_rtp(n: int, seed_v := 41) -> Dictionary:
	var r := RandomNumberGenerator.new()
	r.seed = seed_v
	var bet := 0
	var paid := 0
	var won := 0
	for i in n:
		var b := 10 + 5 * r.randi_range(0, 18)
		var k := r.randi_range(1, MAX_PICKS)
		var pool: Array = range(1, N + 1)
		var p: Array = []
		for j in k:
			p.append(pool.pop_at(r.randi_range(0, pool.size() - 1)))
		pool = range(1, N + 1)
		var d: Array = []
		for j in DRAW:
			d.append(pool.pop_at(r.randi_range(0, pool.size() - 1)))
		var pay := pay_of(b, pay_mult(k, hits(p, d)))
		bet += b
		paid += pay
		won += 1 if pay > 0 else 0
	return {"rounds": n, "rtp": float(paid) / bet, "hit_rate": float(won) / n}


# ------------------------------------------------------------------ server

func can(_pid: int, bid: String) -> bool:
	if not rnd.is_empty():
		return false   # (the balls are flying)
	if bid.begins_with("n"):
		return picks.has(int(bid.substr(1))) or picks.size() < MAX_PICKS
	if bid == "play":
		return not picks.is_empty()
	return bid in ["clear", "quick"]


func act(pid: int, bid: String) -> void:
	if bid.begins_with("n"):
		var x := int(bid.substr(1))
		if picks.has(x):
			picks.erase(x)
		elif picks.size() < MAX_PICKS:
			picks.append(x)
		_dirty = true
	elif bid == "clear":
		picks.clear()
		_dirty = true
	elif bid == "quick":
		var k := picks.size() if picks.size() > 0 else 5
		picks.clear()
		var pool: Array = range(1, N + 1)
		for i in k:
			picks.append(pool.pop_at(_rng.randi_range(0, pool.size() - 1)))
		_dirty = true
	elif bid == "play":
		if picks.is_empty():
			kp.flash(pid, "PICK NUMBERS")
			return
		play(pid)


func on_button(pid: int, bid: String) -> void:
	if player != pid and rnd.is_empty():
		picks.clear()   # (a new player starts with a clean board)
	super(pid, bid)


func begin(_pid: int) -> void:
	var d := roll_draw()
	rnd.picks = picks.duplicate()
	rnd.drawn = d
	rnd.hits = hits(picks, d)
	rnd.t = 0.0
	rnd.step = 1   # (the result is decided: walking away still pays it)
	rnd.mult = pay_mult(picks.size(), int(rnd.hits))
	bcast("_c_draw", [d, picks.duplicate()])


func game_tick(dt: float) -> void:
	if rnd.is_empty():
		return
	rnd.t = float(rnd.t) + dt
	if float(rnd.t) >= DRAW_T:
		_finish()


func _finish() -> void:
	if rnd.is_empty():
		return
	if float(rnd.mult) > 0.0:
		cash_out("draw")
	else:
		bust("draw")


func walk_away() -> void:
	_finish()


func view() -> Dictionary:
	var v := {"picks": picks.duplicate()}
	if not rnd.is_empty():
		v["drawn"] = (rnd.drawn as Array).duplicate()
		v["hits"] = int(rnd.hits)
	return v


func teardown() -> void:
	super()
	picks.clear()


# ------------------------------------------------------------------ the look (every peer builds the buttons)

## The number board: slanted 50 degrees, in front of the cabinet above the console.
const BOARD := Vector3(0.22, 1.43, 0.0)
const BOARD_TILT := 50.0
const COLS := 8
const PITCH := 0.1

var _balls: Array = []        # client: the 10 tray balls (Node3D with a label)
var _pay_l: Label3D = null
var _anim := {}               # client: the draw playing: {"t", "drawn", "picks", "shown"}
var _tones := {}              # bid -> the colour I last painted it
var _mats := {}
var _bubble: Array = []


static func board_n() -> Vector3:
	return Vector3(sin(deg_to_rad(BOARD_TILT)), cos(deg_to_rad(BOARD_TILT)), 0)


static func board_d() -> Vector3:   # down the board, toward the player
	return Vector3(cos(deg_to_rad(BOARD_TILT)), -sin(deg_to_rad(BOARD_TILT)), 0)


static func num_pos(x: int) -> Vector3:
	var i := x - 1
	var col := i % COLS
	var row := i / COLS
	return BOARD + Vector3(0, 0, (COLS - 1) * 0.5 * PITCH - col * PITCH) + board_d() * ((row - 2) * PITCH)


func build_game() -> void:
	var n := board_n()
	for x in range(1, N + 1):
		btn.add(self, "n%d" % x, root, Buttons.face(num_pos(x), n, -board_d()), {"glyph": str(x), "label": "NUMBER %d" % x,
			"color": Color(0.95, 0.93, 0.86), "size": Vector3(0.082, 0.03, 0.082), "glyph_h": 0.042})
	desk_btn("play", 0.05, -0.04, {"glyph": "PLAY", "label": "PLAY BUTTON", "color": Color(0.35, 0.9, 0.3), "size": Vector3(0.3, 0.05, 0.24), "glyph_h": 0.08})
	desk_btn("quick", -0.1, -0.44, {"glyph": "QUICK PICK", "label": "QUICK PICK", "color": Color(1.0, 0.75, 0.15), "size": Vector3(0.36, 0.045, 0.12), "glyph_h": 0.045})
	desk_btn("clear", 0.12, -0.44, {"glyph": "CLEAR", "label": "CLEAR PICKS", "color": Color(0.92, 0.22, 0.2), "size": Vector3(0.36, 0.045, 0.12), "glyph_h": 0.05})
	# Colliders the shape of the cabinet you see: the console, then the narrow upper body behind the board.
	# (One 0.8 m deep box used to stick out in front of the tilted board, and the crosshair's wall check
	# refused the top two rows of numbers, 2026-12-03.)
	Build.collider(self, Vector3(0.8, 1.05, 1.6), w(Vector3(0, 0.525, 0)), yaw)
	Build.collider(self, Vector3(0.45, 1.75, 1.6), w(Vector3(-0.18, 1.9, 0)), yaw)
	if Net.dedicated:
		return
	var body := tint
	Build.box(root, Vector3(0.8, 1.05, 1.6), Vector3(0, 0.52, 0), body.darkened(0.25), Vector3.ZERO, false)
	Build.box(root, Vector3(0.45, 1.75, 1.6), Vector3(-0.18, 1.9, 0), body.darkened(0.25), Vector3.ZERO, false)
	# the board's backing: a thick slab under the buttons
	var slab := MeshInstance3D.new()
	var bm := BoxMesh.new()
	bm.size = Vector3(0.95, 0.4, 0.62)
	slab.mesh = bm
	slab.material_override = Build.mat(Color(0.06, 0.05, 0.12))
	slab.transform = Buttons.face(BOARD - n * 0.2, n, -board_d())
	root.add_child(slab)
	var rim := MeshInstance3D.new()
	var rm := BoxMesh.new()
	rm.size = Vector3(0.99, 0.02, 0.66)
	rim.mesh = rm
	rim.material_override = Build.mat(L.BRASS)
	rim.transform = Buttons.face(BOARD - n * 0.012, n, -board_d())
	root.add_child(rim)
	# the marquee, the status LED, the ball tray and the bubble on top
	Build.box(root, Vector3(0.6, 0.45, 1.7), Vector3(-0.1, 3.0, 0), Color(0.08, 0.06, 0.14), Vector3.ZERO, false)
	L.neon(root, "KENO", Vector3(0.21, 3.0, 0), 120, Color(0.45, 0.85, 1.0), 90.0)
	build_led(Vector3(0.08, 2.3, 0), 1.2, 0.26)
	Build.box(root, Vector3(0.12, 0.05, 1.5), Vector3(0.1, 1.86, 0), L.BRASS, Vector3.ZERO, false)   # the tray's lip
	for i in DRAW:
		var b := Node3D.new()
		b.position = _tray(i)
		root.add_child(b)
		var mi := MeshInstance3D.new()
		var sm := SphereMesh.new()
		sm.radius = 0.062
		sm.height = 0.124
		mi.mesh = sm
		mi.material_override = Build.mat(Color(0.97, 0.95, 0.9))
		b.add_child(mi)
		var l := Label3D.new()
		l.font_size = 48
		l.pixel_size = 0.0013
		l.outline_size = 0
		l.modulate = Color(0.1, 0.08, 0.1)
		l.rotation_degrees.y = 90
		l.position = Vector3(0.064, 0, 0)
		l.double_sided = false
		b.add_child(l)
		b.visible = false
		_balls.append([b, mi, l])
	# the bubble: a glass dome with balls tumbling in it (left of the marquee, on the cabinet top)
	var dome := MeshInstance3D.new()
	var ds := SphereMesh.new()
	ds.radius = 0.32
	ds.height = 0.64
	dome.mesh = ds
	var gm := StandardMaterial3D.new()
	gm.albedo_color = Color(0.75, 0.9, 1.0, 0.22)
	gm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	gm.roughness = 0.05
	gm.metallic_specular = 0.9
	dome.material_override = gm
	dome.position = Vector3(-0.1, 2.88, 0.58)
	dome.visible = false   # (a tumble only during the draw: see _process)
	root.add_child(dome)
	for k in 9:
		var bb := MeshInstance3D.new()
		var s2 := SphereMesh.new()
		s2.radius = 0.05
		s2.height = 0.1
		bb.mesh = s2
		bb.material_override = Build.mat([Color(1, 0.4, 0.4), Color(1, 0.85, 0.3), Color(0.4, 0.75, 1.0)][k % 3])
		dome.add_child(bb)
		_bubble.append(bb)
	_bubble.append(dome)
	# the pay table: a sign on the cabinet's right
	Build.box(root, Vector3(0.04, 0.9, 0.36), Vector3(0.06, 1.0 + 0.45 + 0.05, -0.62), Color(0.05, 0.04, 0.08), Vector3.ZERO, false)
	_pay_l = Label3D.new()
	_pay_l.font_size = 40
	_pay_l.pixel_size = 0.001
	_pay_l.outline_size = 0
	_pay_l.modulate = Color(1, 0.9, 0.5)
	_pay_l.double_sided = false
	_pay_l.rotation_degrees.y = 90
	_pay_l.position = Vector3(0.085, 1.5, -0.65)
	root.add_child(_pay_l)
	# (no "PICK UP TO 10" printed on the desk: the LED says it while you pick; 2026-12-03 no how-to lines on consoles)


static func _tray(i: int) -> Vector3:
	return Vector3(0.12, 1.96, 0.63 - i * 0.14)


func _mat(col: Color) -> Array:
	var k := col.to_html()
	if not _mats.has(k):
		_mats[k] = [Buttons._lit_mat(col), Buttons._lit_mat(col.lightened(0.3)), Buttons._lit_mat(col.lightened(0.45), 0.9),
			Buttons._flat(col.darkened(0.25)), Buttons._flat(col.darkened(0.15))]
	return _mats[k]


## Paint a number button (its cap's lit look) without fighting the framework: it uses e.on / e.hot.
func _tone(x: int, col: Color) -> void:
	var bid := "n%d" % x
	if _tones.get(bid) == col:
		return
	_tones[bid] = col
	var e: Dictionary = btn.all.get(id + "|" + bid, {})
	if e.is_empty() or e.mesh == null:
		return
	var m := _mat(col)
	e.on = [m[0], m[1]]
	e.hot = m[2]
	e.off = [m[3], m[4]]   # (while the balls fly the board is dark to presses, but keeps its colours)
	if e.lit:
		(e.mesh as MeshInstance3D).material_override = m[0]
		(e.top as MeshInstance3D).material_override = m[2] if btn.hover == id + "|" + bid else m[1]
	else:
		(e.mesh as MeshInstance3D).material_override = m[3]
		(e.top as MeshInstance3D).material_override = m[4]


const C_FREE := Color(0.95, 0.93, 0.86)
const C_PICK := Color(0.35, 0.65, 1.0)
const C_HIT := Color(1.0, 0.78, 0.1)
const C_DRAWN := Color(0.85, 0.5, 0.95)


func lit(bid: String) -> bool:
	var on: bool = cs.get("on", false) or not _anim.is_empty()
	if bid.begins_with("n"):
		var p: Array = cs.get("picks", [])
		return not on and (p.has(int(bid.substr(1))) or p.size() < MAX_PICKS)
	if bid == "play":
		return not on and not (cs.get("picks", []) as Array).is_empty()
	return not on


func button_label(bid: String) -> String:
	if bid.begins_with("n"):
		var x := int(bid.substr(1))
		var mine := (cs.get("picks", []) as Array).has(x) if _anim.is_empty() else (_anim.picks as Array).has(x)
		if not _anim.is_empty():
			return "%d · %s" % [x, ("HIT!" if mine else "DRAWN") if _shown_drawn().has(x) else ("YOUR PICK" if mine else "NOT PICKED")]
		return ("UN-PICK %d" if mine else "PICK %d") % x
	if bid == "play":
		var k := (cs.get("picks", []) as Array).size()
		return "PLAY %d NUMBER%s" % [k, "" if k == 1 else "S"] if k > 0 else "PICK NUMBERS FIRST"
	return ""


## The balls out so far (the draw playing), or the last draw while your picks haven't changed since.
func _shown_drawn() -> Array:
	if _anim.is_empty():
		var p: Array = cs.get("picks", [])
		return _last_drawn if not _last_drawn.is_empty() and p.size() == _last_picks.size() and p.all(func(x): return _last_picks.has(x)) else []
	return (_anim.drawn as Array).slice(0, int(_anim.shown))


func draw() -> void:
	if _pay_l == null:
		return
	var p: Array = cs.get("picks", []) if _anim.is_empty() else _anim.picks
	var dn := _shown_drawn()
	for x in range(1, N + 1):
		var col := C_FREE
		if p.has(x):
			col = C_HIT if dn.has(x) else C_PICK
		elif dn.has(x):
			col = C_DRAWN
		_tone(x, col)
	var k := p.size()
	var txt := "PAYS (x BET)\n"
	if k == 0:
		txt += "\nPICK 1-10\nNUMBERS\n\n1 PICK:\n1 HIT x3.8\n\n10 PICKS:\n10 HITS\nx3000"
	else:
		txt += "%d PICK%s\n" % [k, "" if k == 1 else "S"]
		for h in range(k, -1, -1):
			var m := pay_mult(k, h)
			if m > 0.0:
				txt += "%d HIT%s  x%s\n" % [h, " " if h == 1 else "S", str(m) if m != floorf(m) else str(int(m))]
	_pay_l.text = txt
	if not _anim.is_empty():
		var h := hits(p, dn)
		led_text("BET %s   %d PICKS\nHITS %d" % [Chips.fmt(int(cs.get("bet", _anim.get("bet", 0)))), k, h], Color(0.45, 1.0, 0.55))
	elif k > 0:
		led_idle("%d PICK%s" % [k, "" if k == 1 else "S"], Color(1.0, 0.85, 0.35))
	else:
		led_idle("PICK UP TO 10\nNUMBERS", Color(1.0, 0.85, 0.35))


@rpc("authority", "call_remote", "reliable")
func _c_draw(drawn: Array, p: Array) -> void:
	_anim = {"t": 0.0, "drawn": drawn, "picks": p, "shown": 0, "bet": int(cs.get("bet", 0))}
	for b in _balls:
		(b[0] as Node3D).visible = false
	AudioS.at("slot_spin", w(Vector3(0, 2.9, 0.58)), 0.6, 1.3)
	draw()


func _process(dt: float) -> void:
	if _anim.is_empty() or _balls.is_empty():
		if not _bubble.is_empty():
			(_bubble[-1] as Node3D).visible = false
		return
	_anim.t = float(_anim.t) + dt
	var dome: Node3D = _bubble[-1]
	dome.visible = true
	for k in _bubble.size() - 1:
		var a := float(_anim.t) * (6.0 + k) + k * 1.7
		(_bubble[k] as Node3D).position = Vector3(sin(a * 1.3) * 0.18, cos(a) * 0.17, cos(a * 0.7 + k) * 0.18)
	var shown := mini(DRAW, int(float(_anim.t) / BALL_T))
	if shown != int(_anim.shown):
		for i in range(int(_anim.shown), shown):
			var x := int(_anim.drawn[i])
			var b: Array = _balls[i]
			var hit := (_anim.picks as Array).has(x)
			(b[2] as Label3D).text = str(x)
			(b[1] as MeshInstance3D).material_override = L.glow_mat(C_HIT, 1.2) if hit else Build.mat(Color(0.97, 0.95, 0.9))
			var n: Node3D = b[0]
			n.visible = true
			n.position = Vector3(-0.1, 2.88, 0.58)
			var tw := n.create_tween()
			tw.tween_property(n, "position", _tray(i), 0.25).set_trans(Tween.TRANS_QUAD).set_ease(Tween.EASE_IN)
			tw.tween_property(n, "scale", Vector3.ONE * (1.4 if hit else 1.0), 0.08)
			tw.tween_property(n, "scale", Vector3.ONE, 0.12)
			AudioS.at("bell" if hit else "clink", w(_tray(i)), 0.5 if hit else 0.4, 1.0 + 0.04 * i)
		_anim.shown = shown
		draw()
	if float(_anim.t) > DRAW_T + 0.6 and cs.get("on", false) == false:
		var keep: Array = _anim.drawn
		var kp2: Array = _anim.picks
		_anim = {}
		_last_drawn = keep
		_last_picks = kp2
		draw()


var _last_drawn: Array = []
var _last_picks: Array = []


func ended(why: String, pay: int, mult: float) -> void:
	get_tree().create_timer(maxf(0.0, DRAW_T - float(_anim.get("t", DRAW_T)))).timeout.connect(_end_show.bind(why, pay, mult))


func _end_show(why: String, pay: int, mult: float) -> void:
	var h := hits(_anim.get("picks", _last_picks), _anim.get("drawn", _last_drawn))
	show_end(why, pay, mult, "%d HIT%s" % [h, "" if h == 1 else "S"])
	if pay > 0:
		led_hold("%d HITS  WIN %s\n%s" % [h, Chips.fmt(pay), mult_s(mult).replace("x", "×")], Color(1.0, 0.9, 0.3))
	else:
		led_hold("%d HIT%s\nNO WIN" % [h, "" if h == 1 else "S"], Color(1.0, 0.45, 0.35))


func cam_from() -> Vector3:
	return Vector3(2.8, 1.95, 0.0)   # (2026-12-03: back and higher, so PLAY and CLEAR clear the key chips)


func cam_to() -> Vector3:
	return Vector3(0.25, 1.45, 0.0)
