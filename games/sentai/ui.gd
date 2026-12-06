extends Control
## SENTAI vs KAIJU screen layer: big one-word anime title cards (this game's exception to the no-screen-text
## rule: never instructions), a thin city meter + HP bars and a three-step phase strip along the top, sync pips +
## a beat ring while a GATTAI / FINAL ATTACK window is open, and the combat spectacle: impact flashes, impact
## frames with speed lines, a special move's cut-in, the FINAL ATTACK's cut-in and freeze frame, and a tint per
## phase. Fed from the synced state by view.gd (feed()).

var st := {}          # the last synced state
var me := 0
var phase := 1        # my fight's phase (1 street, 2 giant, 3 final form)
var hold := false     # hit-stop: the speed lines hold still
var frozen := false   # (screenshots) everything on this layer holds
var _caps: Array = [] # [text, sub, colour, age]
var _t := 0.0
var font: Font
var cap_t := 2.2      # seconds a caption stays (screenshot labs keep them longer)
var _flash := [Color.WHITE, 0.0]
var _impacts: Array = []   # [screen pos, colour, strength, age]
var _card := {}            # {text, colour, age, mine}
var _final := {}           # {cols, dur, age}
var _freeze := {}          # {dur, age}
var _tint := Color(0, 0, 0, 0)

const PHASES := ["STREET", "GIANT", "FINAL"]
const IMPACT_FRAME := 0.07   # the inverted frame at a big hit, then the speed lines
const LINES_T := 0.32


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	font = ThemeDB.fallback_font


func feed(d: Dictionary, my_id: int, ph := 1) -> void:
	st = d
	me = my_id
	phase = ph
	_fed_at = _t


## One title card on screen at a time, ever (owner 2026-12-05: they stacked). A new caption waits until the one up
## has been readable for CAP_MIN (the newest waiting one wins; the same word again is ignored); it clears a special's
## cut-in band; nothing shows over the FINAL ATTACK's own cut-in, nor once the match is over (the result is the
## game's own big announcement).
const CAP_MIN := 0.8
var _cap_next: Array = []   # a caption waiting for the one on screen


func caption(text: String, sub: String, c: Color) -> void:
	if frozen or not _final.is_empty() or str(st.get("ph", "play")) == "post":
		return
	if not _caps.is_empty() and str(_caps[0][0]) == text and float(_caps[0][3]) < cap_t:
		return
	if not _caps.is_empty() and float(_caps[0][3]) < CAP_MIN:
		_cap_next = [text, sub, c, 0.0]
		return
	_show_cap([text, sub, c, 0.0])


func _show_cap(e: Array) -> void:
	_caps = [e]
	_card = {}


func flash(c: Color, a: float) -> void:
	if a > float(_flash[1]) and not frozen:
		_flash = [c, a]


## A big hit at a point on screen: an impact frame, then speed lines rushing at it.
func impact(at: Vector2, c: Color, s: float) -> void:
	_impacts.append([at, c, s, 0.0])
	if _impacts.size() > 3:
		_impacts.pop_front()


## A special move's name: a slanted band across the lower screen in the hero's colour.
func card(text: String, c: Color, mine: bool) -> void:
	if not _final.is_empty() or (not _caps.is_empty() and float(_caps[0][3]) < cap_t - 0.3) or not _cap_next.is_empty():
		return   # (a title card is up: the cut-in would stack on it)
	_card = {"text": text, "c": c, "age": 0.0, "mine": mine}


## The FINAL ATTACK's cut-in: the squad's colours slash across the screen with the saber's name.
func final_cut(cols: Array, dur: float) -> void:
	_final = {"cols": cols, "dur": dur, "age": 0.0}
	_caps = []
	_cap_next = []
	_card = {}


## The freeze frame before the boom: the screen holds, inverted, with a white slash across it.
func freeze_frame(dur: float) -> void:
	_freeze = {"dur": dur, "age": 0.0}


func _process(dt: float) -> void:
	if frozen:
		queue_redraw()
		return
	_t += dt
	for c in _caps:
		c[3] = float(c[3]) + dt
	_caps = _caps.filter(func(c): return float(c[3]) < cap_t)
	if not _cap_next.is_empty() and (_caps.is_empty() or float(_caps[0][3]) >= CAP_MIN):
		_show_cap(_cap_next)
		_cap_next = []
	if str(st.get("ph", "play")) == "post":
		_caps = []
		_cap_next = []
	_flash[1] = maxf(0.0, float(_flash[1]) - dt * 2.5)
	for i in _impacts:
		if not hold:
			i[3] = float(i[3]) + dt
	_impacts = _impacts.filter(func(i): return float(i[3]) < IMPACT_FRAME + LINES_T)
	if not _card.is_empty():
		_card.age = float(_card.age) + dt
		if float(_card.age) > 1.3:
			_card = {}
	if not _final.is_empty():
		_final.age = float(_final.age) + dt
		if float(_final.age) > float(_final.dur) + 0.3:
			_final = {}
	if not _freeze.is_empty():
		_freeze.age = float(_freeze.age) + dt
		if float(_freeze.age) > float(_freeze.dur):
			_freeze = {}
	var want := Color(0, 0, 0, 0)
	if phase == 2:
		want = Color(1.0, 0.5, 0.15, 0.10)
	elif phase >= 3:
		want = Color(0.75, 0.05, 0.25, 0.22)
	_tint = _tint.lerp(want, 1.0 - exp(-2.0 * dt))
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
	var playing: bool = not st.is_empty() and str(st.get("ph", "play")) == "play"
	if playing:
		_draw_tint(vs)
	_draw_impacts(vs)
	if playing:
		_draw_bars(vs)
		_draw_sync(vs)
	_draw_card(vs)
	_draw_final(vs)
	_draw_caps(vs)
	if float(_flash[1]) > 0.0:
		draw_rect(Rect2(Vector2.ZERO, vs), Color(Color(_flash[0]).lightened(0.6), float(_flash[1])))


## The phase's colour at the edges of the screen: warm for the giant battle, a red glow for the final form.
func _draw_tint(vs: Vector2) -> void:
	if _tint.a < 0.01:
		return
	var steps := 6
	for i in steps:
		var a := _tint.a * (1.0 - float(i) / steps)
		var w := vs.x * 0.035 * (i + 1)
		var c := Color(_tint, a * 0.45)
		draw_rect(Rect2(0, 0, w, vs.y), c)
		draw_rect(Rect2(vs.x - w, 0, w, vs.y), c)
		draw_rect(Rect2(0, 0, vs.x, w * 0.6), c)
		draw_rect(Rect2(0, vs.y - w * 0.6, vs.x, w * 0.6), c)


## Impact frames (an inverted, high-contrast frame for a few hundredths of a second) and speed lines.
func _draw_impacts(vs: Vector2) -> void:
	for i in _impacts:
		var at: Vector2 = i[0]
		var c: Color = i[1]
		var s: float = i[2]
		var age: float = i[3]
		if age < IMPACT_FRAME:
			draw_rect(Rect2(Vector2.ZERO, vs), Color(0.02, 0.02, 0.05, 0.55))
			_lines(vs, at, Color(1, 1, 1, 0.95), 26, 1.0, s)
			draw_circle(at, 40.0 * s, Color(1, 1, 1, 0.95))
		else:
			var u := (age - IMPACT_FRAME) / LINES_T
			_lines(vs, at, Color(c.lightened(0.5), 0.75 * (1.0 - u)), 22, 1.0 - u * 0.5, s)


## Radial anime speed lines converging on `at`, from outside the screen to `inner` of the way in.
func _lines(vs: Vector2, at: Vector2, c: Color, n: int, reach: float, s: float) -> void:
	var r := vs.length()
	var seed_v := int(_t * 30.0) if not hold else 7
	for k in n:
		var h := absi(hash(Vector2i(k, seed_v))) % 1000 / 1000.0
		var a := TAU * (float(k) + h * 0.8) / n
		var d := Vector2(cos(a), sin(a))
		var inner := lerpf(0.18, 0.42, h) * vs.y * (1.6 - reach * 0.6) / maxf(s, 0.8)
		var w := lerpf(2.0, 7.0, h) * minf(s, 2.0)
		draw_line(at + d * inner, at + d * r, c, w)


func _draw_bars(vs: Vector2) -> void:
	var w := minf(360.0, vs.x * 0.3)
	var x0 := vs.x * 0.5 - w * 0.5
	# the three phases of the fight, the current one lit
	var pw := w / 3.0
	for i in 3:
		var at := Vector2(x0 + i * pw, 86)
		var cur := i + 1 == phase
		var done := i + 1 < phase
		var col: Color = [Color(1.0, 0.85, 0.2), Color(1.0, 0.5, 0.15), Color(0.95, 0.2, 0.5)][i]
		draw_rect(Rect2(at + Vector2(2, 0), Vector2(pw - 4, 18)), Color(0, 0, 0, 0.55))
		if cur or done:
			draw_rect(Rect2(at + Vector2(4, 2), Vector2(pw - 8, 14)), col if cur else col.darkened(0.6))
		var tx: String = PHASES[i]
		var tw := font.get_string_size(tx, HORIZONTAL_ALIGNMENT_LEFT, -1, 13).x
		draw_string(font, at + Vector2(pw * 0.5 - tw * 0.5, 14), tx, HORIZONTAL_ALIGNMENT_LEFT, -1, 13, Color(0.05, 0.05, 0.1) if cur else Color(1, 1, 1, 0.6))
	var ct: float = st.get("ct", 0.0)
	var tg: float = st.get("tg", 0.6)
	_bar(Vector2(x0, 128), w, ct / maxf(tg, 0.01), Color(1.0, 0.3, 0.1) if bool(st.get("bn", false)) else Color(0.95, 0.55, 0.15), "CITY DOWN  %d%% / %d%%" % [roundi(ct * 100.0), roundi(tg * 100.0)])
	var y := 158.0
	for k in st.get("k", []):
		var nm: String = str(k[7]) if k.size() > 7 else "KAIJU"
		var giant: bool = int(k[1]) >= 1
		var col := Color(0.55, 0.9, 0.3) if not giant else (Color(0.95, 0.2, 0.55) if int(k[11]) >= 2 else Color(0.85, 0.25, 0.85))
		_bar(Vector2(x0, y), w * 0.48, float(k[2]), col, nm)
		if int(k[1]) == 0:   # human size: the grow meter beside it
			_bar(Vector2(x0 + w * 0.52, y), w * 0.48, float(k[3]), Color(1.0, 0.35, 0.3), "GROW")
		y += 28.0
	for s in st.get("s", []):
		if int(s[0]) >= 2 and int(s[0]) <= 4:
			var nm := "SUPER DAI-YARDOH" if int(s[12]) == 2 else "DAI-YARDOH"
			_bar(Vector2(x0, y), w * 0.48, float(s[1]), Color(1.0, 0.8, 0.3) if int(s[12]) == 2 else Color(0.3, 0.75, 1.0), nm if st.get("s", []).size() < 2 else "%s %d" % [nm, st.get("s", []).find(s) + 1])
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


## A special's cut-in: a slanted band in the hero's colour slides in, the name punches out, it slides away.
func _draw_card(vs: Vector2) -> void:
	if _card.is_empty():
		return
	var age: float = _card.age
	var c: Color = _card.c
	var slide := 1.0 - pow(1.0 - clampf(age / 0.14, 0.0, 1.0), 3.0)
	var out := clampf((age - 1.0) / 0.3, 0.0, 1.0)
	var y := vs.y * (0.6 if bool(_card.mine) else 0.66)
	var h := 70.0 if bool(_card.mine) else 48.0
	var x := lerpf(-vs.x, 0.0, slide) + out * vs.x
	draw_set_transform(Vector2(x, y), -0.06, Vector2.ONE)
	draw_rect(Rect2(-20, -h * 0.5 - 6, vs.x + 40, h + 12), Color(0.03, 0.03, 0.06, 0.85))
	draw_rect(Rect2(-20, -h * 0.5, vs.x + 40, h), Color(c, 0.92))
	for k in 6:   # speed stripes in the band
		var sx := fmod(k * 197.0 + age * 2400.0, vs.x + 200.0) - 100.0
		draw_line(Vector2(sx, -h * 0.4), Vector2(sx + 140, -h * 0.4), Color(1, 1, 1, 0.35), 3.0)
	var size := int(h * 0.8)
	var text: String = _card.text
	var tw := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
	var o := Vector2(vs.x * 0.5 - tw * 0.5, size * 0.36)
	draw_string_outline(font, o, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 14, Color(0.05, 0.05, 0.1))
	draw_string(font, o, text, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color(1, 1, 1))
	draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


## The FINAL ATTACK, TV style: the squad's colour stripes cut across with the saber's name (0-1 s), then the
## freeze frame (inverted, a white slash across the screen) just before the boom.
func _draw_final(vs: Vector2) -> void:
	if not _final.is_empty():
		var age: float = _final.age
		var cols: Array = _final.cols
		var a := clampf(1.0 - (age - 1.3) / 0.3, 0.0, 1.0)
		if a > 0.0:
			var slide := 1.0 - pow(1.0 - clampf(age / 0.25, 0.0, 1.0), 3.0)
			draw_set_transform(Vector2(vs.x * 0.5, vs.y * 0.45), -0.35, Vector2.ONE)
			var bw := vs.x * 1.6
			for i in cols.size():
				var off := (i - (cols.size() - 1) * 0.5) * 26.0
				var x := lerpf(bw * (1.0 if i % 2 == 0 else -1.0), 0.0, slide)
				draw_rect(Rect2(x - bw * 0.5, off - 11, bw, 22), Color(cols[i], a))
			var text := "HEDGE-CLIPPER SABER!!"
			var tw := font.get_string_size(text, HORIZONTAL_ALIGNMENT_LEFT, -1, 64).x
			draw_string_outline(font, Vector2(-tw * 0.5, 120), text, HORIZONTAL_ALIGNMENT_LEFT, -1, 64, 18, Color(0.05, 0.05, 0.1, a))
			draw_string(font, Vector2(-tw * 0.5, 120), text, HORIZONTAL_ALIGNMENT_LEFT, -1, 64, Color(1.0, 0.9, 0.3, a))
			draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	if not _freeze.is_empty():
		var age: float = _freeze.age
		draw_rect(Rect2(Vector2.ZERO, vs), Color(0.97, 0.95, 0.9, 0.35 if int(age * 20.0) % 2 == 0 else 0.2))
		var cut := clampf(age / 0.12, 0.0, 1.0)
		var a0 := Vector2(-40, vs.y * 0.85)
		var a1 := Vector2(vs.x + 40, vs.y * 0.15)
		draw_line(a0, a0.lerp(a1, cut), Color(0.05, 0.05, 0.08), 30.0)
		draw_line(a0, a0.lerp(a1, cut), Color(1, 1, 1), 14.0)


func _draw_caps(vs: Vector2) -> void:
	var i := 0
	for c in _caps:
		var age: float = c[3]
		var pop := 1.0 + 0.35 * maxf(0.0, 1.0 - age * 6.0)
		var a := clampf((cap_t - age) * 3.0, 0.0, 1.0)
		var size := int(96 * pop)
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
