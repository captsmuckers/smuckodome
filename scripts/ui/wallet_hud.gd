extends Control
## The wallet, top right (2026-11-29, the owner: "make the Casino Currency UI look better than just 2 lines of
## text"). A card in the game's sticker style: a coin and your SMUCKBUCKS; in SMUCKO'S also a poker chip and your
## CHIPS, and (once you've had a drink) the BUZZ meter as four little mugs. Numbers count up and down to the
## new value; every change pops a "+250" / "-50" beside it, and a win (result(), from the casino) flashes the
## chip row gold (a big win: longer, with a shimmer). The HUD owns it (hud.wallet); the casino sets
## chips / buzz / casino each frame while you're inside.

const UI = preload("res://scripts/ui/theme.gd")

const W := 236.0
const ROW_H := 44.0

var coins := -1                # -1 = hidden
var chips := -1                # -1 = no chip row
var casino := false            # inside SMUCKO'S: the chip row (and the buzz) show
var buzz := -1                 # 0..4 mugs (-1 = hidden)
var buzz_name := ""
var hic := false

var _shown := {"coins": 0.0, "chips": 0.0}   # the counting numbers
var _last := {"coins": -1, "chips": -1}
var _pops: Array = []          # [{"row", "text", "col", "t"}]
var _flash := 0.0              # the chip row's win flash (seconds left)
var _flash_big := false
var _bump := 0.0
var shown_pops: Array = []     # (labs) every pop text, newest last


func _ready() -> void:
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	set_anchors_preset(Control.PRESET_TOP_RIGHT)
	offset_left = -W - 16
	offset_right = -16
	offset_top = 12
	offset_bottom = 12 + ROW_H * 3 + 20


## A bet's result from the casino (casino.gd _c_result): the chip row flashes on a win.
func result(net: int, big: bool) -> void:
	if net > 0:
		_flash = 3.2 if big else 1.6
		_flash_big = big
		_bump = 1.0


func _process(dt: float) -> void:
	for k in ["coins", "chips"]:
		var v: int = coins if k == "coins" else chips
		if v < 0:
			_last[k] = -1
			continue
		if int(_last[k]) < 0:
			_shown[k] = float(v)   # (first time: no count, no pop)
		elif v != int(_last[k]):
			var d := v - int(_last[k])
			var t := ("+" if d > 0 else "-") + _fmt(absi(d))
			_pops.append({"row": k, "text": t, "col": UI.GREEN if d > 0 else UI.RED, "t": 0.0})
			shown_pops.append(t)
			if shown_pops.size() > 20:
				shown_pops.pop_front()
			if d > 0:
				_bump = maxf(_bump, 0.6)
		_last[k] = v
		# count: fast for big jumps, never longer than ~0.8 s
		var gap := float(v) - float(_shown[k])
		if absf(gap) < 0.5:
			_shown[k] = float(v)
		else:
			_shown[k] = float(_shown[k]) + gap * minf(1.0, dt * 7.0) + signf(gap) * minf(absf(gap), dt * 20.0)
	for p in _pops:
		p.t = float(p.t) + dt
	_pops = _pops.filter(func(p): return float(p.t) < 1.6)
	_flash = maxf(0.0, _flash - dt)
	_bump = maxf(0.0, _bump - dt * 3.0)
	queue_redraw()


func _rows() -> Array:
	var r: Array = []
	if coins >= 0:
		r.append("coins")
	if casino and chips >= 0:
		r.append("chips")
	if casino and buzz >= 0:
		r.append("buzz")
	return r


func _draw() -> void:
	var rows := _rows()
	if rows.is_empty():
		return
	var font := UI.bold()
	var h := ROW_H * rows.size() + 12.0
	var bump := sin(_bump * PI) * 4.0
	var box := Rect2(Vector2(-bump, -bump * 0.5), Vector2(W + bump * 2.0, h + bump))
	# the card: a soft shadow, ink border, cream face
	draw_style_box(UI.box(UI.CREAM, 14, 3, 5), box)
	var y := 6.0
	for k in rows:
		var row := Rect2(Vector2(8, y), Vector2(W - 16, ROW_H - 4))
		if k == "chips" and _flash > 0.0:
			var a := clampf(_flash, 0.0, 1.0)
			var blink := 0.55 + 0.45 * sin(Time.get_ticks_msec() * 0.025)
			var col := UI.YELLOW.lerp(Color(1, 0.55, 0.85), 0.5 + 0.5 * sin(Time.get_ticks_msec() * 0.012)) if _flash_big else UI.YELLOW
			draw_style_box(UI.box(Color(col, a * blink), 10, 0, 0), row)
		var icon_c := Vector2(30, y + ROW_H * 0.5 - 2)
		match k:
			"coins":
				_coin(icon_c, 14.0)
				_value(font, row, _fmt(roundi(float(_shown.coins))), "SMUCKBUCKS", UI.INK)
			"chips":
				_chip(icon_c, 14.0)
				_value(font, row, _fmt(roundi(float(_shown.chips))), "CHIPS", UI.INK)
			"buzz":
				_mugs(font, row, icon_c)
		# the pops for this row: "+250" rising from the number
		for p in _pops:
			if p.row != k:
				continue
			var t := float(p.t)
			var fs := 22
			var ts := font.get_string_size(str(p.text), HORIZONTAL_ALIGNMENT_LEFT, -1, fs)
			var at := Vector2(-ts.x - 14.0, y + ROW_H * 0.5 + 8.0 - t * 18.0)
			var c: Color = p.col
			c.a = clampf(1.6 - t, 0.0, 1.0)
			draw_string_outline(font, at, str(p.text), HORIZONTAL_ALIGNMENT_LEFT, -1, fs, 6, Color(UI.INK, c.a))
			draw_string(font, at, str(p.text), HORIZONTAL_ALIGNMENT_LEFT, -1, fs, c)
		y += ROW_H


func _value(font: Font, row: Rect2, num: String, cap: String, col: Color) -> void:
	var fs := 25
	var ts := font.get_string_size(num, HORIZONTAL_ALIGNMENT_LEFT, -1, fs)
	var x := row.position.x + row.size.x - ts.x - 6.0
	var base := row.position.y + row.size.y * 0.5 + 9.0
	draw_string(font, Vector2(x, base), num, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, col)
	draw_string(font, Vector2(row.position.x + 44.0, base - 1.0), cap, HORIZONTAL_ALIGNMENT_LEFT, -1, 12, UI.MUTED)


## A gold coin with a $.
func _coin(c: Vector2, r: float) -> void:
	draw_circle(c + Vector2(1.5, 2), r, Color(0, 0, 0, 0.25))
	draw_circle(c, r, UI.INK)
	draw_circle(c, r - 2.5, Color("f5b82e"))
	draw_circle(c, r - 5.5, Color("ffd76a"))
	var f := UI.bold()
	var ts := f.get_string_size("$", HORIZONTAL_ALIGNMENT_LEFT, -1, 17)
	draw_string(f, c + Vector2(-ts.x * 0.5, 6.0), "$", HORIZONTAL_ALIGNMENT_LEFT, -1, 17, Color("8a5a00"))


## A red poker chip: white edge spots, an inner ring.
func _chip(c: Vector2, r: float) -> void:
	draw_circle(c + Vector2(1.5, 2), r, Color(0, 0, 0, 0.25))
	draw_circle(c, r, UI.INK)
	draw_circle(c, r - 2.5, UI.RED)
	for i in 6:
		var a := i * TAU / 6.0 + 0.26
		var d := Vector2(cos(a), sin(a))
		var pts := PackedVector2Array([c + d.rotated(-0.22) * (r - 2.5), c + d.rotated(0.22) * (r - 2.5), c + d.rotated(0.18) * (r - 6.5), c + d.rotated(-0.18) * (r - 6.5)])
		draw_colored_polygon(pts, Color.WHITE)
	draw_circle(c, r - 7.0, Color("ff8fab"))
	draw_circle(c, r - 8.5, UI.RED)


## The buzz: four little mugs, filled up to your level, and the level's name.
func _mugs(font: Font, row: Rect2, icon_c: Vector2) -> void:
	draw_string(font, Vector2(icon_c.x - 16.0, row.position.y + row.size.y * 0.5 + 5.0), "BUZZ", HORIZONTAL_ALIGNMENT_LEFT, -1, 13, UI.MUTED)
	var x0 := row.position.x + 58.0
	for i in 4:
		var r := Rect2(Vector2(x0 + i * 22.0, row.position.y + 9.0), Vector2(14, 20))
		var full := i < buzz
		draw_rect(r.grow(2.0), UI.INK)
		draw_rect(r, Color("ffc94a") if full else Color(1, 1, 1, 0.6))
		if full:
			draw_rect(Rect2(r.position, Vector2(r.size.x, 5)), Color.WHITE)   # the foam
		draw_arc(r.position + Vector2(r.size.x + 2.0, r.size.y * 0.5), 5.0, -PI * 0.5, PI * 0.5, 8, UI.INK, 2.5)
	var nm := buzz_name.to_upper() + ("  HIC!" if hic else "")
	var ts := font.get_string_size(nm, HORIZONTAL_ALIGNMENT_LEFT, -1, 14)
	var col := UI.INK if buzz < 3 else UI.RED
	draw_string(font, Vector2(row.position.x + row.size.x - ts.x - 6.0, row.position.y + row.size.y * 0.5 + 6.0), nm, HORIZONTAL_ALIGNMENT_LEFT, -1, 14, col)


static func _fmt(n: int) -> String:
	var s := str(absi(n))
	var out := ""
	while s.length() > 3:
		out = "," + s.substr(s.length() - 3) + out
		s = s.substr(0, s.length() - 3)
	return ("-" if n < 0 else "") + s + out
