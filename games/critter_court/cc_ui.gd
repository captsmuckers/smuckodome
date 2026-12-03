extends Control
## CRITTER COURT's widgets (client only, a mode-owned CanvasLayer; game.gd feeds it your unpacked state from
## the 10 Hz mode state). No text lines (owner, 2026-11-29: HUD = what you need now):
## - Human: the launcher, bottom centre: MAG rocket pips (lit = loaded, gold = a golden rocket), a thin bar
##   filling toward the next rocket, a red flash when you're dry. A small cone icon = your last life.
## - Turned: a big "YOU'RE A <ANIMAL>" banner for BANNER_T, then nothing on screen (the arrow and the glowing
##   ring edge in the world show the goal; the rules are on the Tab card).
## - Overtime: a NEXT HIT WINS pill under the timer (the hud's centre line shows it too).

const BANNER_T := 2.4
const ROCKET := Color(0.95, 0.62, 0.3)
const GOLD := Color(1.0, 0.82, 0.2)
const DIM := Color(0.18, 0.16, 0.15, 0.75)
const RED := Color(1.0, 0.3, 0.25)

var mag := 4
var human := true
var loaded := 0           # rockets ready (tube + spare)
var golds := 0
var refill := 0.0         # 0..1 toward the next rocket (eased)
var _refill_target := 0.0
var reloading := false
var cone := false
var banner := ""          # "YOU'RE A GOAT" while it shows
var banner_t := 0.0
var _dry_t := 0.0         # red flash when you run dry
var _t := 0.0
var _last_form := -1


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


## st: game.gd _unpack() for me (or [] when I'm not in the state yet). animal: the animal's name.
func feed(st: Array, m: int, animal: String) -> void:
	mag = m
	if st.is_empty():
		human = true
		loaded = 0
		return
	var form := int(st[0])
	human = form == 0
	if form != 0 and _last_form == 0 and animal != "":
		banner = "YOU'RE A %s" % animal
		banner_t = BANNER_T
	_last_form = form
	var before := loaded
	loaded = int(st[4]) + int(st[5])
	golds = int(st[8])
	reloading = bool(st[6])
	cone = bool(st[2])
	_refill_target = clampf(float(st[14]) / 15.0, 0.0, 1.0) if st.size() > 14 else 0.0
	if loaded == 0 and before > 0 and human:
		_dry_t = 0.9
	if loaded >= mag:
		_refill_target = 0.0


func _process(dt: float) -> void:
	_t += dt
	banner_t = maxf(0.0, banner_t - dt)
	_dry_t = maxf(0.0, _dry_t - dt)
	refill = _refill_target if _refill_target < refill else move_toward(refill, _refill_target, dt * 1.2)
	queue_redraw()


func _draw() -> void:
	var sz := get_viewport_rect().size
	var f := ThemeDB.fallback_font
	if banner_t > 0.0:
		var a := clampf(banner_t / 0.4, 0.0, 1.0)
		var fs := 54
		var tw := f.get_string_size(banner, HORIZONTAL_ALIGNMENT_LEFT, -1, fs).x
		var r := Rect2(sz.x * 0.5 - tw * 0.5 - 28, sz.y * 0.3 - 46, tw + 56, 70)
		draw_rect(r, Color(0.05, 0.05, 0.05, 0.6 * a))
		draw_string_outline(f, Vector2(r.position.x + 28, r.position.y + 54), banner, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, 10, Color(0, 0, 0, a))
		draw_string(f, Vector2(r.position.x + 28, r.position.y + 54), banner, HORIZONTAL_ALIGNMENT_LEFT, -1, fs, Color(1, 0.92, 0.35, a))
	if not human:
		return
	# the launcher: MAG pips
	var pw := 26.0
	var ph := 46.0
	var gap := 10.0
	var w := mag * pw + (mag - 1) * gap
	var x0 := sz.x * 0.5 - w * 0.5
	var y0 := sz.y - 160.0   # (above the key chips)
	var back := Rect2(x0 - 12, y0 - 10, w + 24, ph + 30)
	var flash := _dry_t > 0.0 and fmod(_t * 10.0, 1.0) < 0.5
	draw_rect(back, Color(RED, 0.45) if flash else Color(0, 0, 0, 0.45))
	for i in mag:
		var r := Rect2(x0 + i * (pw + gap), y0, pw, ph)
		var c := DIM
		if i < loaded:
			c = GOLD if i < golds else ROCKET
			if i == 0 and reloading:
				c = c.darkened(0.45)
		_draw_rocket(r, c)
	# the bar toward the next rocket
	if loaded < mag:
		var by := y0 + ph + 8
		draw_rect(Rect2(x0, by, w, 6), Color(0, 0, 0, 0.6))
		draw_rect(Rect2(x0, by, w * refill, 6), Color(1, 0.9, 0.5))
	if cone:   # last life: a little cone next to the launcher
		var cx := x0 + w + 30
		var cy := y0 + ph * 0.5
		draw_colored_polygon(PackedVector2Array([Vector2(cx - 11, cy + 16), Vector2(cx + 11, cy + 16), Vector2(cx, cy - 16)]), Color(1, 0.55, 0.15))
		draw_rect(Rect2(cx - 14, cy + 14, 28, 5), Color(1, 0.55, 0.15))


## A foam rocket: body + a nose cone.
func _draw_rocket(r: Rect2, c: Color) -> void:
	var nose := r.size.x * 0.6
	draw_rect(Rect2(r.position.x, r.position.y + nose, r.size.x, r.size.y - nose), c)
	draw_colored_polygon(PackedVector2Array([Vector2(r.position.x, r.position.y + nose), Vector2(r.end.x, r.position.y + nose),
		Vector2(r.position.x + r.size.x * 0.5, r.position.y)]), c.lightened(0.15))
	draw_rect(Rect2(r.position.x, r.end.y - 6, r.size.x, 6), c.darkened(0.3))
