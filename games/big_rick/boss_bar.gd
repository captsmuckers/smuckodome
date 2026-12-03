extends Control
## BIG RICK's boss bar (client only, a mode-owned CanvasLayer; games/big_rick/game.gd feeds it the synced
## status). Under the kit's timer: "BIG RICK", a thick orange AWAKE bar with notches at 66% and 33% (a
## notch flashes when the bar passes it, a refill shows as a green sliver), the course on the right, and a
## thin yellow WOBBLE bar from MAIN COURSE (it pulses when nearly full). Under it, only when it's you: a red
## MAD AT YOU pill (he's coming for you). No text lines (owner, 2026-11-29: HUD = what you need now).

const COURSES := ["APPETIZERS", "MAIN COURSE", "DESSERT: LAST CALL"]
const NOTCHES := [0.66, 0.33]
const ORANGE := Color(1.0, 0.55, 0.12)
const GREEN := Color(0.45, 0.95, 0.4)
const YELLOW := Color(1.0, 0.86, 0.25)

var aw := 1.0            # AWAKE shown (eases toward the target)
var aw_target := 1.0
var wb := 0.0
var course := 0
var mad := false         # Rick's aggro is on me
var show_wobble := false
var phase := ""
var _refill := 0.0       # green sliver (fraction of the bar) fading out
var _refill_t := 0.0
var _flash := [0.0, 0.0] # notch flash timers
var _t := 0.0


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func feed(d: Dictionary, me: int) -> void:
	var a := float(d.get("aw", aw_target))
	if a > aw_target + 0.004:
		_refill = a - aw_target
		_refill_t = 1.6
	for i in 2:
		if aw_target > NOTCHES[i] and a <= NOTCHES[i]:
			_flash[i] = 1.5
	aw_target = a
	wb = float(d.get("wb", 0.0))
	course = int(d.get("c", 0))
	show_wobble = course >= 1
	mad = int(d.get("ag", 0)) == me and me != 0
	phase = str(d.get("ph", ""))


func _process(dt: float) -> void:
	_t += dt
	aw = move_toward(aw, aw_target, dt * maxf(0.15, absf(aw - aw_target) * 3.0))
	_refill_t = maxf(0.0, _refill_t - dt)
	for i in 2:
		_flash[i] = maxf(0.0, _flash[i] - dt)
	queue_redraw()


func _draw() -> void:
	var sz := get_viewport_rect().size
	var f := ThemeDB.fallback_font
	var w := minf(620.0, sz.x * 0.5)
	var x0 := (sz.x - w) * 0.5
	var y0 := 108.0
	var h := 26.0
	draw_string(f, Vector2(x0, y0 - 8), "%s  %d/3" % [COURSES[clampi(course, 0, 2)], course + 1], HORIZONTAL_ALIGNMENT_RIGHT, w, 18, Color(1, 0.9, 0.75))
	draw_rect(Rect2(x0 - 3, y0 - 3, w + 6, h + 6), Color(0, 0, 0, 0.6))
	draw_rect(Rect2(x0, y0, w * clampf(aw, 0.0, 1.0), h), ORANGE)
	draw_rect(Rect2(x0, y0, w * clampf(aw, 0.0, 1.0), h * 0.35), ORANGE.lightened(0.3))
	if _refill_t > 0.0:
		var a := clampf(_refill_t / 1.6, 0.0, 1.0)
		draw_rect(Rect2(x0 + w * clampf(aw - _refill, 0.0, 1.0), y0, w * _refill, h), Color(GREEN, a))
	for i in 2:
		var nx: float = x0 + w * NOTCHES[i]
		var c := Color(1, 1, 1, 0.9)
		if _flash[i] > 0.0:
			c = Color(1, 1, 0.3) if fmod(_t * 8.0, 1.0) < 0.5 else Color(1, 1, 1)
		draw_rect(Rect2(nx - 2, y0 - 6, 4, h + 12), c)
	draw_string(f, Vector2(x0, y0 + h - 6), "  AWAKE %d%%" % ceili(aw_target * 100.0), HORIZONTAL_ALIGNMENT_LEFT, -1, 16, Color(0.1, 0.05, 0.0))
	if show_wobble:
		var wy := y0 + h + 8
		var pulse := 0.5 + 0.5 * sin(_t * 14.0) if wb > 0.8 else 1.0
		draw_rect(Rect2(x0 - 2, wy - 2, w + 4, 12), Color(0, 0, 0, 0.55))
		draw_rect(Rect2(x0, wy, w * clampf(wb, 0.0, 1.0), 8), Color(YELLOW, 0.6 + 0.4 * pulse))
		draw_string(f, Vector2(x0 + w + 8, wy + 9), "WOBBLE", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(YELLOW, 0.9))
	if mad and phase == "play":
		var txt := "MAD AT YOU"
		var fs := 20
		var tw := f.get_string_size(txt, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		var py := y0 + h + (30.0 if show_wobble else 14.0)
		var pr := Rect2(sz.x * 0.5 - tw * 0.5 - 14, py, tw + 28, 30)
		var a := 0.75 + 0.25 * sin(_t * 9.0)
		draw_rect(pr, Color(0.75, 0.08, 0.05, 0.85 * a))
		draw_rect(pr, Color(1, 0.6, 0.5, a), false, 2.0)
		draw_string(f, Vector2(pr.position.x + 14, py + 22), txt, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, Color(1, 0.95, 0.9))
