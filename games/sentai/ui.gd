extends Control
## SENTAI vs KAIJU screen layer: variety-TV captions (this game's exception to the no-screen-text rule),
## a thin city meter + HP bars along the top, and sync pips + a beat ring while a GATTAI / FINAL ATTACK
## window is open. Fed from the synced state by game.gd (feed()).

var st := {}          # the last synced state
var me := 0
var _caps: Array = [] # [text, sub, colour, age]
var _t := 0.0
var font: Font
var cap_t := 2.2      # seconds a caption stays (screenshot labs keep them longer)


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	font = ThemeDB.fallback_font


func feed(d: Dictionary, my_id: int) -> void:
	st = d
	me = my_id
	_fed_at = _t
	queue_redraw()


func caption(text: String, sub: String, c: Color) -> void:
	_caps = [[text, sub, c, 0.0]]   # one telop at a time: the newest replaces the last


func _process(dt: float) -> void:
	_t += dt
	for c in _caps:
		c[3] = float(c[3]) + dt
	_caps = _caps.filter(func(c): return float(c[3]) < cap_t)
	queue_redraw()


func _bar(at: Vector2, w: float, frac: float, col: Color, label: String, mark := -1.0) -> void:
	var h := 12.0
	draw_rect(Rect2(at - Vector2(2, 2), Vector2(w + 4, h + 4)), Color(0, 0, 0, 0.55))
	draw_rect(Rect2(at, Vector2(w * clampf(frac, 0.0, 1.0), h)), col)
	if mark >= 0.0:
		draw_rect(Rect2(at + Vector2(w * mark - 1.5, -4), Vector2(3, h + 8)), Color(1, 1, 1, 0.95))
	draw_string_outline(font, at + Vector2(0, -5), label, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, 5, Color(0, 0, 0, 0.8))
	draw_string(font, at + Vector2(0, -5), label, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, Color(1, 1, 1))


func _draw() -> void:
	var vs := get_viewport_rect().size
	if not st.is_empty() and str(st.get("ph", "play")) == "play":
		_draw_bars(vs)
		_draw_sync(vs)
	_draw_caps(vs)


func _draw_bars(vs: Vector2) -> void:
	var w := minf(360.0, vs.x * 0.3)
	var x0 := vs.x * 0.5 - w * 0.5
	var ct: float = st.get("ct", 0.0)
	var tg: float = st.get("tg", 0.55)
	_bar(Vector2(x0, 118), w, ct / maxf(tg, 0.01), Color(0.95, 0.55, 0.15), "CITY DOWN  %d%% / %d%%" % [roundi(ct * 100.0), roundi(tg * 100.0)])
	var y := 148.0
	for k in st.get("k", []):
		var nm: String = str(k[7]) if k.size() > 7 else "KAIJU"
		var giant: bool = int(k[1]) >= 2
		var grow: float = float(k[3])
		var col := Color(0.55, 0.9, 0.3) if not giant else Color(0.85, 0.25, 0.85)
		_bar(Vector2(x0, y), w * 0.48, float(k[2]), col, nm)
		if int(k[1]) == 0:   # small: the grow meter beside it
			_bar(Vector2(x0 + w * 0.52, y), w * 0.48, grow, Color(1.0, 0.35, 0.3), "GROW")
		y += 28.0
	for s in st.get("s", []):
		if int(s[0]) >= 2 and int(s[0]) <= 4:
			_bar(Vector2(x0, y), w * 0.48, float(s[1]), Color(0.3, 0.75, 1.0), "DAI-YARDOH" if st.get("s", []).size() < 2 else "DAI-YARDOH %d" % (st.get("s", []).find(s) + 1))
			y += 28.0


## The sync window (GATTAI or FINAL ATTACK) for my squad: one pip per pilot, lit when they pressed in time,
## and a ring that closes on the beat.
func _draw_sync(vs: Vector2) -> void:
	var sq := -1
	var hs: Dictionary = st.get("h", {})
	if hs.has(me):
		sq = int(hs[me][0])
	elif hs.has(str(me)):
		sq = int(hs[str(me)][0])
	var ss: Array = st.get("s", [])
	if sq < 0 or sq >= ss.size():
		return
	var s: Array = ss[sq]
	var open: int = int(s[8])   # 0 none, 1 GATTAI, 2 FINAL ATTACK
	if open == 0:
		return
	var pips: Array = s[9]
	var c := Vector2(vs.x * 0.5, vs.y * 0.72)
	var n := pips.size()
	for i in n:
		var p: Array = pips[i]
		var col := Color(p[1])
		var lit := bool(p[2])
		var at := c + Vector2((i - (n - 1) * 0.5) * 46.0, 0)
		draw_circle(at, 17.0, Color(0, 0, 0, 0.6))
		draw_circle(at, 14.0, col if lit else col.darkened(0.7))
		if lit:
			draw_arc(at, 19.0, 0, TAU, 24, Color(1, 1, 1, 0.9), 3.0)
	var beat: float = float(st.get("bt", 1.5))
	var ph := fmod(float(st.get("rt", 0.0)) + _since_feed(), beat) / beat
	var r := lerpf(70.0, 22.0, ph)
	draw_arc(c + Vector2(0, -62), r, 0, TAU, 40, Color(1, 0.9, 0.3, 0.4 + 0.6 * ph), 4.0)
	draw_circle(c + Vector2(0, -62), 20.0, Color(1, 0.9, 0.3, 0.25 + 0.6 * float(ph > 0.85)))


var _fed_at := 0.0
func _since_feed() -> float:
	return _t - _fed_at


func _draw_caps(vs: Vector2) -> void:
	var i := 0
	for c in _caps:
		var age: float = c[3]
		var pop := 1.0 + 0.35 * maxf(0.0, 1.0 - age * 6.0)
		var a := clampf((cap_t - age) * 3.0, 0.0, 1.0)
		var size := int(84 * pop)
		var text: String = c[0]
		var col: Color = c[2]
		var tw := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
		var at := Vector2(vs.x * 0.5, vs.y * 0.36 + i * 120.0)
		draw_set_transform(at, -0.08, Vector2.ONE)
		var o := Vector2(-tw * 0.5, 0)
		draw_string_outline(font, o + Vector2(6, 6), text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 22, Color(0, 0, 0, 0.6 * a))
		draw_string_outline(font, o, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 22, Color(col.darkened(0.55), a))
		draw_string_outline(font, o, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 9, Color(1, 1, 1, a))
		draw_string(font, o, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color(col, a))
		var sub: String = c[1]
		if sub != "":
			var sw := font.get_string_size(sub, HORIZONTAL_ALIGNMENT_LEFT, -1, 30).x
			var so := Vector2(-sw * 0.5, 44)
			draw_rect(Rect2(so + Vector2(-12, -30), Vector2(sw + 24, 40)), Color(0.05, 0.05, 0.15, 0.75 * a))
			draw_string(font, so, sub, HORIZONTAL_ALIGNMENT_LEFT, -1, 30, Color(1, 1, 1, a))
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		i += 1
