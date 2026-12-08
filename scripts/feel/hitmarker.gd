extends Control
## Client: the symbols at the crosshair for the shooters (game_feel_guide.md, "The hit"). No text, ever
## (owner rule): a predicted hit marker from the client's own ray on the frame of the shot, confirmed or
## cancelled by the server; distinct marks + sounds for a hit, a headshot, a kill and a headshot kill; a red
## arc round the crosshair pointing at whoever hit you; optional spread ticks that open with the real spread.
## A mode makes one (attach(parent)), feeds it, and supplies the sounds (sound_cb.call(kind), kind 0 = the
## predicted tick). Runs headless too (labs read `stats`); it just draws nothing there.

enum { PRED = 0, HIT = 1, KILL = 2, HEAD_KILL = 3, HEAD = 4 }

var sound_cb := Callable()       # func(kind: int)
var confirm_window := 0.35       # s: a prediction the server hasn't confirmed by then is cancelled (when the mode
                                 # passes none to predict(); the shooters pass window_for(their round trip))
const MARGIN := 0.08             # s past the round trip a confirmation may take (jitter); window_for adds a tick
const LATE_OK := 0.6             # s: a confirmation this late for a prediction already given up still counts
var ticks_on := false            # draw the four spread ticks (a mode without its own crosshair)
var spread_px := 0.0             # gap of the ticks from the centre (the real spread, projected)
var dim := false                 # ticks greyed (reloading, raising the gun)
var view_cam: Camera3D = null    # for the hurt arcs
var view_me := Vector3.INF
var stats := {"pred": 0, "confirmed": 0, "cancelled": 0, "server": 0, "hurt": 0, "upgraded": 0, "late": 0}
var last_cancel_ms := -1         # (labs) how old the last cancelled prediction was when it went
var _pending: Array = []         # [clock, deadline] of predictions waiting for the server
var _gave_up: Array = []         # clocks of predictions given up on (a late confirmation takes one: no 2nd tick)
var _mk := []                    # [t0, kind, state] state: "pred" (thin, waiting for the server), "ok"
var _arcs: Array = []            # [from, t0]
var _pulse := -10.0
var _layer: CanvasLayer = null
static var _headless: bool = DisplayServer.get_name() == "headless"


static func attach(parent: Node, layer := 3) -> Control:
	var h: Control = load("res://scripts/feel/hitmarker.gd").new()
	h.name = "FeelHitmarker"
	var cl := CanvasLayer.new()
	cl.layer = layer
	cl.name = "FeelHitmarkerLayer"
	parent.add_child(cl)
	cl.add_child(h)
	h._layer = cl
	return h


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func now() -> float:
	return Time.get_ticks_msec() * 0.001


func set_shown(on: bool) -> void:
	if _layer != null:
		_layer.visible = on


## How long to wait for the server's word on a prediction: the measured round trip plus MARGIN and one server
## tick (review 3: a fixed 0.35 s outlived the 0.28 s marker, so a wrong one played to the end).
static func window_for(rtt: float) -> float:
	return maxf(0.0, rtt) + MARGIN + 1.0 / float(Engine.physics_ticks_per_second)


## The client's own ray hit something it may damage: show a marker now (thin and dim until the server confirms
## it; a cancel removes it), tick. window: seconds to wait for the server (< 0: confirm_window).
func predict(window := -1.0) -> void:
	var t := now()
	_pending.append([t, t + (window if window >= 0.0 else confirm_window)])
	_mk = [t, HIT, "pred"]
	stats.pred = int(stats.pred) + 1
	_snd(PRED)


## The server says a shot of mine hit (kind HIT / KILL / HEAD_KILL / HEAD).
func confirm(kind: int) -> void:
	var t := now()
	_expire(t)
	stats.server = int(stats.server) + 1
	var had := not _pending.is_empty()
	if had:
		_pending.pop_front()
		stats.confirmed = int(stats.confirmed) + 1
	else:
		# a prediction given up on a moment ago: this is its confirmation, late (its tick already played)
		while not _gave_up.is_empty() and t - float(_gave_up[0]) > LATE_OK:
			_gave_up.pop_front()
		if not _gave_up.is_empty():
			_gave_up.pop_front()
			stats.late = int(stats.late) + 1
			had = true
	if had:
		_mk = [t, kind, "ok"]   # (the full marker from now: the thin predicted one turns solid)
		if kind != HIT:
			stats.upgraded = int(stats.upgraded) + 1
			_snd(kind)   # (the predicted tick already played; a headshot / kill gets its own sound on top)
		return
	_mk = [t, kind, "ok"]
	_snd(kind)


## The server refused the shot (or a prediction can't have happened): drop any waiting prediction now.
func cancel_pending() -> void:
	if _pending.is_empty():
		return
	stats.cancelled = int(stats.cancelled) + _pending.size()
	last_cancel_ms = int((now() - float(_pending[-1][0])) * 1000.0)
	_pending.clear()
	if not _mk.is_empty() and str(_mk[2]) == "pred":
		_mk = []


## Hit from `from` (world): an arc points at it for a second.
func hurt(from: Vector3) -> void:
	_arcs.append([from, now()])
	if _arcs.size() > 6:
		_arcs.pop_front()
	stats.hurt = int(stats.hurt) + 1


## My own shot: the ticks jump open for a moment.
func pulse() -> void:
	_pulse = now()


func pending() -> int:
	return _pending.size()


func showing() -> String:
	if _mk.is_empty():
		return ""
	return str(_mk[2])


func _expire(t: float) -> void:
	while not _pending.is_empty() and t > float(_pending[0][1]):
		var p: Array = _pending.pop_front()
		stats.cancelled = int(stats.cancelled) + 1
		last_cancel_ms = int((t - float(p[0])) * 1000.0)
		_gave_up.append(t)
		if _gave_up.size() > 8:
			_gave_up.pop_front()
		if _pending.is_empty() and not _mk.is_empty() and str(_mk[2]) == "pred":
			_mk = []   # (no hit on the server: the marker goes)


func _snd(kind: int) -> void:
	if sound_cb.is_valid():
		sound_cb.call(kind)


## Screenshots: --feel-demo=hit|head|kill|headkill|pred|hurt keeps that symbol up (a muted --screenshot run).
var _demo := ""
var _demo_t := 0.0


func _process(dt: float) -> void:
	if _demo == "" and _demo_t == 0.0:
		_demo_t = -1.0
		for a in OS.get_cmdline_user_args():
			if str(a).begins_with("--feel-demo="):
				_demo = str(a).get_slice("=", 1)
	if _demo != "":
		_demo_t -= dt
		if _demo_t <= 0.0:
			_demo_t = 0.2
			_pulse = now()
			match _demo:
				"pred":
					_mk = [now(), HIT, "pred"]
				"hit":
					_mk = [now(), HIT, "ok"]
				"head":
					_mk = [now(), HEAD, "ok"]
				"kill":
					_mk = [now(), KILL, "ok"]
				"headkill":
					_mk = [now(), HEAD_KILL, "ok"]
			if _demo.contains("hurt") and view_me.is_finite() and view_cam != null:
				var r := view_cam.global_basis.x
				_arcs = [[view_me + r * 4.0 - view_cam.global_basis.z * 2.0, now()], [view_me - view_cam.global_basis.z * -5.0, now() - 0.5]]
				_mk = [now(), HEAD, "ok"]
	_expire(now())
	if not _headless and is_visible_in_tree():
		queue_redraw()


func _draw() -> void:
	var vs := get_viewport_rect().size   # (under a CanvasLayer the anchors don't size us: the screen does)
	var c := vs * 0.5
	var t := now()
	var sh := Color(0, 0, 0, 0.55)
	if ticks_on:
		var gap := clampf(spread_px, 3.0, 120.0) + 4.0 + clampf(1.0 - (t - _pulse) / 0.09, 0.0, 1.0) * 4.0
		var col := Color(1, 1, 1, 0.45 if dim else 0.9)
		for d in [Vector2(1, 0), Vector2(-1, 0), Vector2(0, 1), Vector2(0, -1)]:
			draw_line(c + d * gap, c + d * (gap + 9.0), sh, 5.0, true)
			draw_line(c + d * gap, c + d * (gap + 9.0), col, 2.5, true)
	if not _mk.is_empty():
		var age: float = t - float(_mk[0])
		var kind: int = _mk[1]
		var st: String = _mk[2]
		var kill := kind == KILL or kind == HEAD_KILL
		var head := kind == HEAD or kind == HEAD_KILL
		var dur := 0.45 if kill else (0.38 if head else 0.28)
		if st == "pred":
			dur = LATE_OK   # (it stays, thin, until the server's word: confirmed, or gone at the window's end)
		if age < dur:
			var a := 1.0 - age / dur
			var col := Color(1.0, 0.22, 0.18) if kill else (Color(1.0, 0.82, 0.2) if head else Color.WHITE)
			var w := 3.0 if kill else 2.4
			var r0 := 7.0 + (3.0 if kill else 0.0)
			var r1 := r0 + (15.0 if kill else 10.0)
			if st == "pred":
				col = Color(1, 1, 1)
				w = 1.2
				a = 0.5   # (thin and dim: only the server's confirmation makes it solid)
				r1 = r0 + 7.0
			col.a = a
			for k in 4:
				var d := Vector2.from_angle(PI * 0.25 + k * PI * 0.5)
				draw_line(c + d * r0, c + d * r1, Color(0, 0, 0, a * 0.5), w + 2.5, true)
				draw_line(c + d * r0, c + d * r1, col, w, true)
			if head and st == "ok":   # a gold diamond in the middle
				var q := 4.5
				draw_colored_polygon(PackedVector2Array([c + Vector2(0, -q), c + Vector2(q, 0), c + Vector2(0, q), c + Vector2(-q, 0)]), Color(1.0, 0.82, 0.2, a))
	if not _arcs.is_empty() and view_cam != null and is_instance_valid(view_cam) and view_me.is_finite():
		var keep: Array = []
		var R := minf(vs.y * 0.2, 150.0)
		for ar in _arcs:
			var age: float = t - float(ar[1])
			if age > 1.1:
				continue
			keep.append(ar)
			var to: Vector3 = (ar[0] as Vector3) - view_me
			var fwd := -view_cam.global_basis.z
			fwd = Vector3(fwd.x, 0, fwd.z).normalized()
			var right := view_cam.global_basis.x
			var ang := atan2(to.dot(right), to.dot(fwd))   # 0 = ahead, + = to the right
			var mid := ang - PI * 0.5                       # (screen angle: up is -PI/2)
			var a := clampf(1.0 - age / 1.1, 0.0, 1.0)
			draw_arc(c, R, mid - 0.38, mid + 0.38, 24, Color(0, 0, 0, 0.45 * a), 10.0, true)
			draw_arc(c, R, mid - 0.38, mid + 0.38, 24, Color(0.95, 0.12, 0.08, 0.9 * a), 6.0, true)
			var tip := c + Vector2.from_angle(mid) * (R + 11.0)
			var bl := c + Vector2.from_angle(mid - 0.09) * (R + 2.0)
			var br := c + Vector2.from_angle(mid + 0.09) * (R + 2.0)
			draw_colored_polygon(PackedVector2Array([tip, bl, br]), Color(0.95, 0.12, 0.08, 0.9 * a))
		_arcs = keep
