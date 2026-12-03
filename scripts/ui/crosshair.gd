extends Control
## The dot in the middle of the screen: where your camera aims, which is where grab, place and throw
## aim (player.gd runs its aim rays along the camera ray, input "o" + "a").
## - a small dot; a ring around it while there is something to grab,
## - green / red (with an X, for colour-blind players) while a placing ghost shows,
## - a ring that fills while you hold grab to drop what's kept in your hands (HOLD_DROP),
## - a one-word reason when a placement didn't happen ("Blocked") or you lost your grip,
## - MASH + a bar while someone holds you.
## Reads the local player's synced state only (net_flags, hand, feedback); draws nothing on a server.

const PlayerScript = preload("res://scripts/entities/player.gd")

var hud = null
var debug_drop := -1.0       # screenshots: force the hold-to-drop ring to this fill (0..1)
var _drop_t0 := -1.0         # local: when the current grab press started while something was kept in hand
var _was_grab := false
var _state := {}


func _ready() -> void:
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE


func _process(_dt: float) -> void:
	_state = _read()
	queue_redraw()


func _read() -> Dictionary:
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null or Net.spectating or g.mode.get("cam_fixed") == true or g.mode.get("cursor_mode") == true:
		return {}
	if hud != null and (hud.blocking() or not hud.visible or hud._results.visible or hud._pregame_on):
		return {}
	if not multiplayer.has_multiplayer_peer():
		return {}
	var me = g.players_by_peer.get(multiplayer.get_unique_id())
	if me == null or not is_instance_valid(me) or (int(me.net_flags) & 16) != 0:
		return {}
	var fl := int(me.net_flags)
	var h: Dictionary = me.hand
	var holding := (fl & 1) != 0
	var st := {"cand": not holding and (fl >> 8) > 0, "holding": holding}
	var gh: Array = h.get("ghost", []) if holding else []
	if not gh.is_empty() and h.get("arc", []).is_empty():
		st["ghost"] = bool(gh[2])
	# Hold-to-drop ring: timed right here, from the moment you pressed grab with it kept in your hands.
	var grab: bool = Input.is_action_pressed("grab") and get_window().has_focus()
	var kept: bool = holding and int(h.get("gm", 0)) == 3 and h.get("arc", []).is_empty()
	var now := Time.get_ticks_msec() * 0.001
	if grab and not _was_grab:
		_drop_t0 = now if kept and not Input.is_action_pressed("slap") else -1.0
	if not grab or not holding:
		_drop_t0 = -1.0
	_was_grab = grab
	if debug_drop >= 0.0:
		st["drop"] = debug_drop
	elif _drop_t0 >= 0.0 and now - _drop_t0 > 0.1 and st.has("ghost"):   # (not for a quick tap)
		st["drop"] = clampf((now - _drop_t0) / PlayerScript.HOLD_DROP, 0.0, 1.0)
	if Time.get_ticks_msec() < int(me._fb_until) and str(me._fb_word) != "":
		st["word"] = str(me._fb_word)
		st["word_a"] = clampf((int(me._fb_until) - Time.get_ticks_msec()) / 400.0, 0.0, 1.0)
	if h.has("mash") and not holding:
		st["mash"] = float(h["mash"])
	return st


func _draw() -> void:
	if _state.is_empty():
		return
	var c := get_viewport_rect().size * 0.5
	var shadow := Color(0, 0, 0, 0.55)
	var col := Color(1, 1, 1, 0.9)
	if _state.has("ghost"):
		col = Color(0.4, 1.0, 0.5, 0.95) if _state.ghost else Color(1.0, 0.32, 0.25, 0.95)
	draw_circle(c, 3.5, shadow)
	draw_circle(c, 2.2, col)
	if _state.get("cand", false):
		draw_arc(c, 8.0, 0.0, TAU, 32, shadow, 3.5, true)
		draw_arc(c, 8.0, 0.0, TAU, 32, Color(1, 0.9, 0.2, 0.95), 2.0, true)
	if _state.has("ghost") and not _state.ghost:
		# An X as well as the colour.
		for s in [Vector2(1, 1), Vector2(1, -1)]:
			draw_line(c - s * 7.0, c + s * 7.0, shadow, 4.0, true)
			draw_line(c - s * 7.0, c + s * 7.0, col, 2.0, true)
	if _state.has("drop"):
		var f: float = _state.drop
		draw_arc(c, 13.0, 0.0, TAU, 40, Color(0, 0, 0, 0.35), 4.0, true)
		if f > 0.0:
			draw_arc(c, 13.0, -PI * 0.5, -PI * 0.5 + TAU * f, 40, Color(1.0, 0.75 - f * 0.35, 0.25, 0.95), 3.0, true)
		_text(c + Vector2(0, 34), "Drop" if f >= 1.0 else "hold: Drop", 15, Color(1, 0.95, 0.8, 0.9))
	if _state.has("word"):
		var a: float = _state.word_a
		_text(c + Vector2(0, 52 if _state.has("drop") else 34), str(_state.word), 20, Color(1.0, 0.45, 0.35, a))
	if _state.has("mash"):
		var w := 140.0
		var r := Rect2(c + Vector2(-w * 0.5, 40), Vector2(w, 10))
		draw_rect(r.grow(2), shadow)
		draw_rect(Rect2(r.position, Vector2(w * clampf(_state.mash, 0.0, 1.0), 10)), Color(1.0, 0.8, 0.2, 0.95))
		var k: String = hud.key_of("jump") if hud != null else "Jump"
		_text(c + Vector2(0, 32), "MASH %s!" % k, 20, Color(1, 0.95, 0.7))


func _text(at: Vector2, s: String, size: int, col: Color) -> void:
	var font := ThemeDB.fallback_font
	var w := font.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x
	var p := at - Vector2(w * 0.5, 0)
	draw_string_outline(font, p, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, 4, Color(0, 0, 0, 0.6 * col.a))
	draw_string(font, p, s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, col)
