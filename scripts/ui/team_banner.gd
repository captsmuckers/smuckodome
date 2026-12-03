extends Control
## Team identity at the start of every team game (with scripts/teams.gd's body tint): a 3 s YOU ARE RED banner
## in the team colour, and the camera turns toward your own goal or base (mode.home_dir(team, from); a mode
## that returns Vector3.ZERO, the default, keeps the camera where it is).
## Client side, once per mode: it waits until this mode's first HUD update has arrived and the how-to-play
## card is gone, then fires as soon as your own body has a team (spawn data "team" >= 0).

const UI = preload("res://scripts/ui/theme.gd")
const Teams = preload("res://scripts/teams.gd")
const SHOW := 3.0          # seconds on screen (fades in and out inside this)
const TURN := 0.8          # seconds the camera takes to swing round

var hud
var team := -1             # the team last shown (labs read these)
var shown := 0             # banners shown since start
var turned_yaw = null      # the yaw the camera was turned to (null = no turn)
var _mode = null
var _stale = null
var _done := false
var _t := 0.0
var _turn_t := 0.0
var _panel: PanelContainer
var _big: Label
var _small: Label


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	var c := CenterContainer.new()
	c.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	c.offset_top = 110
	c.offset_bottom = 290
	c.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(c)
	_panel = PanelContainer.new()
	_panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	c.add_child(_panel)
	var v := VBoxContainer.new()
	v.alignment = BoxContainer.ALIGNMENT_CENTER
	v.add_theme_constant_override("separation", -6)
	_panel.add_child(v)
	_small = _text(26)
	_small.text = "YOU ARE"
	v.add_child(_small)
	_big = _text(84)
	v.add_child(_big)
	_panel.visible = false


func _text(size: int) -> Label:
	var l := Label.new()
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", Color.WHITE)
	l.add_theme_constant_override("outline_size", 12)
	l.add_theme_color_override("font_outline_color", UI.INK)
	return l


## Show YOU ARE <name> in colour c (also used directly by labs and screenshots).
func show_team(t: int, tname: String, c: Color) -> void:
	team = t
	shown += 1
	_big.text = tname
	var sb := UI.box(c, 18, 4, 6)
	sb.content_margin_left = 48
	sb.content_margin_right = 48
	sb.content_margin_top = 10
	sb.content_margin_bottom = 14
	_panel.add_theme_stylebox_override("panel", sb)
	_panel.visible = true
	_t = SHOW


func _process(dt: float) -> void:
	if _t > 0.0:
		_t -= dt
		# in over 0.25 s, out over the last 0.5 s, a small pop as it lands
		var a := clampf((SHOW - _t) / 0.25, 0.0, 1.0) * clampf(_t / 0.5, 0.0, 1.0)
		_panel.modulate.a = a
		_panel.pivot_offset = _panel.size * 0.5
		_panel.scale = Vector2.ONE * lerpf(1.15, 1.0, clampf((SHOW - _t) / 0.25, 0.0, 1.0))
		_panel.visible = _t > 0.0
	var g = get_node_or_null("/root/Main/Game")
	if g == null or g.mode == null:
		return
	if _turn_t > 0.0 and turned_yaw != null and g.rig != null:
		_turn_t -= dt
		g.rig.yaw = lerp_angle(g.rig.yaw, float(turned_yaw), 1.0 - exp(-7.0 * dt)) if _turn_t > 0.0 else float(turned_yaw)
	if g.mode != _mode:
		_mode = g.mode
		_done = false
		_stale = hud.last_hud if hud != null else null
		_t = 0.0
		_turn_t = 0.0
		turned_yaw = null
		_panel.visible = false
	if _done or g.mode_id == "lobby" or hud == null:
		return
	if is_same(hud.last_hud, _stale) or hud.last_hud.has("intro") or hud.last_hud.has("pregame") or hud._intro_from_server or hud._results.visible:
		return   # no HUD from this mode yet, or the how-to-play card / results are up
	if g.rig != null and g.rig.watch_peer != 0:
		return   # spectating someone
	var me = g.players_by_peer.get(multiplayer.get_unique_id()) if multiplayer.has_multiplayer_peer() else null
	if me == null or not is_instance_valid(me) or int(me.team) < 0:
		return
	_done = true
	var t := int(me.team)
	show_team(t, str(g.mode.team_name(t)), Teams.color_of(t, me.hat))
	var d: Vector3 = g.mode.home_dir(t, me.global_position)
	d.y = 0.0
	turned_yaw = null
	if d.length() > 0.1 and g.rig != null:
		turned_yaw = atan2(-d.x, -d.z)   # (camera_rig: yaw 0 looks toward -Z)
		_turn_t = TURN
