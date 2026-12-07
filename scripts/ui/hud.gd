extends CanvasLayer
const Audio = preload("res://scripts/audio.gd")
const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const SettingsScript = preload("res://scripts/ui/settings.gd")
const VoicePlayers = preload("res://scripts/ui/voice_players.gd")
const BugReport = preload("res://scripts/ui/bug_report.gd")
var _report: Control = null   # the bug report window while it's open (scripts/ui/bug_report.gd)
var _bug_toast: Label = null
var _bug_toast_t := 0.0
## Fired when the player switches between keyboard/mouse and a controller (menus re-word their hints).
signal device_changed

var _pause: Control
var _settings: Control = null
const Intros = preload("res://scripts/intros.gd")
const PrematchHud = preload("res://scripts/ui/prematch_hud.gd")
var prematch_hud: Control   # the pre-match screen and the practice badge (scripts/ui/prematch_hud.gd)
var _pregame_on := false      # the pre-match screen is up (HUD key "prematch"; modes read this name)
var _practice_on := false     # a practice warm-up runs (HUD key "practice", scripts/prematch.gd): {vote} = back to the pre-match
var _practice_h := {}
var _intro: Control
var _intro_title: Label
var _intro_team: Label
var _intro_goal: Label
var _intro_steps: VBoxContainer
var _intro_tip: Label
var _intro_foot: Label
var _intro_id := ""
var _intro_custom := {}        # the card when a mode built it itself (mode.tab_card(): the casino, per table)
var title_override := ""       # the top title, set by the client (SMUCKO'S while you're in the casino)
var _intro_manual := false
var _prompt: Label
const CrosshairScript = preload("res://scripts/ui/crosshair.gd")
const Interp = preload("res://scripts/interp.gd")   # where bodies are drawn (physics interpolation)
var crosshair: Control = null
var _tab_card := false
var _intro_from_server := false
var _no_capture: bool = Array(OS.get_cmdline_user_args()).any(func(a): return str(a).begins_with("--screenshot"))
const Looks = preload("res://scripts/looks.gd")
var _picker: Control
var _shop: Control
var _endvote_on := false   # an end-match vote is running (from the server's HUD update)
var wallet: Control            # the wallet card, top right (scripts/ui/wallet_hud.gd; the casino adds chips)
var _picker_l: Label
const VoteMenu = preload("res://scripts/ui/vote_menu.gd")
const Shop = preload("res://scripts/ui/shop.gd")
var _vote: Control
var _pick_i := 0
var _pick_gone := 0.0   # seconds the mirror has had no body of yours (a look / outfit change respawns it)
## In-game HUD. The server sends HUD dictionaries; this just draws them.

var _title: Label
var _timer: Label
var _lines: Label
var _center: Label
var _ann: Label
var _players: Label
var _hint: Label
var _results: Control          # the results screen: the card (results_card.gd) or, for a plain text, _results_box
var _results_box: CenterContainer
var _results_layer: CanvasLayer
var results_card: Control      # scripts/ui/results_card.gd
var _toast_earn := 0           # a "+N Smuckbucks" waiting to see if a results card shows it instead
var _toast_t := 0.0
var _kick_l: Label
var _results_l: Label
var _ann_t := 0.0
var _esc_t := 0.0
var _bars: Array = []   # [[bg, fill, label], ...]: optional team bars beside the timer (hud key "bars")


func _ready() -> void:
	_title = _label(30, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)
	_title.offset_top = 8
	_timer = _label(42, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)
	_timer.offset_top = 44
	_make_bars()
	_lines = _label(22, HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_TOP)
	_lines.offset_left = 16
	_lines.offset_top = 12
	_center = _label(48, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_CENTER)
	_ann = _label(34, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_CENTER)
	_ann.offset_bottom = -260
	_players = _label(20, HORIZONTAL_ALIGNMENT_LEFT, VERTICAL_ALIGNMENT_BOTTOM)
	_players.offset_left = 16
	_players.offset_bottom = -12
	# (2026-12-05 PC run: with 12 players the one-line list ran under the key hints at the bottom right. Each
	# keeps its own half now: the names wrap to a second line, then end in "...".)
	_players.anchor_right = 0.4   # (clear of the centred key-chip pill)
	_players.offset_right = -12
	_players.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_players.max_lines_visible = 2
	_players.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	_hint = _label(16, HORIZONTAL_ALIGNMENT_RIGHT, VERTICAL_ALIGNMENT_BOTTOM)
	_hint.anchor_left = 0.5
	_hint.offset_left = 12
	_hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_hint.offset_right = -16
	_hint.offset_bottom = -12
	_hint.modulate = Color(1, 1, 1, 0.65)
	refresh_hint()
	# A running vote kick (scripts/kick.gd): one red line under the timer.
	_kick_l = _label(22, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_TOP)
	_kick_l.offset_top = 96
	_kick_l.add_theme_color_override("font_color", Color("ff6b6b"))

	# Its own layer, over the modes' own HUD layers (2, 5): their meters drew over the card. It steps aside
	# while the pause menu / settings / bug report (on this HUD layer) are open.
	_results_layer = CanvasLayer.new()
	_results_layer.name = "ResultsLayer"
	_results_layer.layer = 8
	add_child(_results_layer)
	_results = Control.new()
	_results.name = "Results"
	_results.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_results.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_results_layer.add_child(_results)
	results_card = preload("res://scripts/ui/results_card.gd").new()
	results_card.hud = self
	_results.add_child(results_card)
	_results_box = CenterContainer.new()
	_results_box.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_results_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_results.add_child(_results_box)
	var panel := PanelContainer.new()
	_results_box.add_child(panel)
	var m := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 30)
	panel.add_child(m)
	_results_l = Label.new()
	_results_l.add_theme_font_size_override("font_size", 26)
	_results_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	m.add_child(_results_l)
	_results.visible = false

	Net.players_updated.connect(_refresh_players)
	_refresh_players()
	_build_pause()
	prematch_hud = PrematchHud.new()
	prematch_hud.hud = self
	add_child(prematch_hud)
	move_child(prematch_hud, _pause.get_index())   # under the pause menu
	_build_intro()
	_build_picker()
	# Smuckbucks: shown in the lobby; a toast when a game pays out.
	wallet = preload("res://scripts/ui/wallet_hud.gd").new()
	wallet.name = "Wallet"
	add_child(wallet)
	Net.wallet_changed.connect(func(earned: int, _msg: String):
		if earned > 0:
			# The pay arrives just before the results card, which counts it up itself: wait a moment
			# and only toast it if no card came (playtest 2026-11-28: the toast drew over the results).
			_toast_earn = earned
			_toast_t = 0.6)
	team_banner = preload("res://scripts/ui/team_banner.gd").new()   # YOU ARE RED + camera turn (team games)
	team_banner.name = "TeamBanner"
	team_banner.hud = self
	add_child(team_banner)
	_vote = VoteMenu.new()
	add_child(_vote)
	_prompt = _label(20, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_BOTTOM)
	_prompt.offset_bottom = -44
	_prompt.add_theme_color_override("font_color", Color(1, 0.95, 0.7))
	crosshair = CrosshairScript.new()   # the aim dot (grab / place / throw aim at the screen centre)
	crosshair.hud = self
	add_child(crosshair)
	if OS.get_cmdline_user_args().has("--no-hud"):   # clean screenshots (vote-card pictures)
		visible = false
		for c in get_children():
			if c is CanvasItem:
				c.visible = false
	if OS.get_cmdline_user_args().has("--open-vote"):   # screenshots
		get_tree().create_timer(1.5).timeout.connect(_vote.open)
	if OS.get_cmdline_user_args().has("--open-picker"):   # screenshots
		get_tree().create_timer(1.5).timeout.connect(_open_picker)
	if OS.get_cmdline_user_args().has("--open-pause"):   # screenshots
		_set_paused.call_deferred(true)
	if OS.get_cmdline_user_args().has("--open-bug-report"):   # screenshots
		get_tree().create_timer(1.5).timeout.connect(func():
			open_bug_report()
			if _report != null:
				_report._text.text = "I got wedged between the slot machines after a throw and couldn't jump out."
				_report._on_text())


func set_prompt(text: String) -> void:
	if _prompt == null:
		return
	if _chips == null:
		# The prompt Label keeps the text (mode HUDs mirror _prompt.text, and their modulate.a = 0
		# still hides it) but draws nothing itself: a row of key-cap chips under it shows it instead.
		_prompt.self_modulate = Color(1, 1, 1, 0)
		var cc := CenterContainer.new()
		cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
		cc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
		cc.offset_left = -640
		cc.offset_right = 640
		cc.offset_top = -40
		cc.offset_bottom = 0
		_prompt.add_child(cc)
		_chips = PanelContainer.new()
		_chips.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_chips.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.72), 12, 0, 0), 12, 5))
		cc.add_child(_chips)
		var row := HBoxContainer.new()
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.add_theme_constant_override("separation", 18)
		_chips.add_child(row)
	var on := text.strip_edges() != ""
	if _prompt.text == text and _chips.visible == on:
		return
	_prompt.text = text
	_chips.visible = on
	fill_chips(_chips.get_child(0), text)


var _chips: PanelContainer = null   # the bottom prompt, drawn as key caps + short verbs (set_prompt)


## Draws a prompt line into `row` as chips: "[E] build GRILL $45    [RMB] battery" becomes a key cap
## "E" + "build GRILL $45", then a key cap "RMB" + "battery". Parts split on 3+ spaces or " · ";
## text without [..] is a plain status chip. Mode HUDs that mirror the prompt can call this too.
func fill_chips(row: HBoxContainer, text: String, size := 18) -> void:
	for c in row.get_children():
		row.remove_child(c)
		c.queue_free()
	var re := RegEx.create_from_string("\\s{3,}|\\s+·\\s+")
	var key := RegEx.create_from_string("\\[([^\\]]+)\\]")
	var last := 0
	var parts: Array = []
	for m in re.search_all(text):
		parts.append(text.substr(last, m.get_start() - last))
		last = m.get_end()
	parts.append(text.substr(last))
	for p in parts:
		var seg := str(p).strip_edges()
		if seg == "":
			continue
		var chip := HBoxContainer.new()
		chip.mouse_filter = Control.MOUSE_FILTER_IGNORE
		chip.add_theme_constant_override("separation", 6)
		row.add_child(chip)
		var at := 0
		for m in key.search_all(seg):
			var before := seg.substr(at, m.get_start() - at).strip_edges()
			if before != "":
				chip.add_child(_chip_text(before, size))
			chip.add_child(_key_cap(m.get_string(1), size))
			at = m.get_end()
		var rest := seg.substr(at).strip_edges()
		if rest != "":
			chip.add_child(_chip_text(rest, size))


func _chip_text(t: String, size: int) -> Label:
	var l := Label.new()
	l.text = t
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", Color(1, 0.95, 0.7))
	l.add_theme_constant_override("outline_size", 6)
	l.add_theme_color_override("font_outline_color", Color(0, 0, 0, 0.8))
	return l


func _key_cap(k: String, size: int) -> PanelContainer:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_theme_stylebox_override("panel", UI._pad(UI.box(UI.CREAM, 6, 2, 3), 7, 1))
	var l := Label.new()
	l.text = k
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_size_override("font_size", size - 3)
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_color_override("font_color", UI.INK)
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.custom_minimum_size.x = size
	p.add_child(l)
	return p


## A key cap name for prompts: short mouse names ("LMB"), otherwise key_of().
func cap_of(action: String) -> String:
	var t := key_of(action)
	return {"Left click": "LMB", "Right click": "RMB", "Middle click": "MMB", "Wheel up": "Wheel", "Wheel down": "Wheel"}.get(t, t)


## Driving controls as prompt chips.
func drive_chips() -> String:
	if Controls.using_pad:
		return "[%s/%s] gas/brake    [L-stick] steer" % [Controls.text_for("grab", true).get_slice(" /", 0), Controls.text_for("brake", true).get_slice(" /", 0)]
	return "[%s/%s] gas/brake    [%s/%s] steer" % [cap_of("move_up"), cap_of("move_down"), cap_of("move_left"), cap_of("move_right")]


## _fill() for the prompt line: {use} etc. become key caps "[E]" ("[{use}]" works too), {drive} the
## driving chips. Everything else as _fill().
func fill_prompt(text: String) -> String:
	if not "{" in text:
		return text
	text = _pair_tokens(text, true)
	for a in ["grab", "slap", "use", "jump", "sprint", "vote", "rotate", "brake", "chat", "menu", "scores", "reload", "crouch"]:
		text = text.replace("[{%s}]" % a, "{%s}" % a).replace("{%s}" % a, "[%s]" % cap_of(a))
	text = text.replace("[{talk}]", "{talk}").replace("{talk}", "[%s]" % cap_of("voice_ptt"))
	text = text.replace("{drive}", drive_chips())
	var ch := "[L-stick]" if Controls.using_pad else "[%s/%s]" % [cap_of("move_up"), cap_of("move_down")]
	text = text.replace("[{choose}]", "{choose}").replace("{choose}", ch)
	var mv := "[L-stick]" if Controls.using_pad else "[%s%s%s%s]" % [cap_of("move_up"), cap_of("move_left"), cap_of("move_down"), cap_of("move_right")]
	for a in ["aim", "move"]:
		text = text.replace("[{%s}]" % a, "{%s}" % a).replace("{%s}" % a, mv)
	return _fill(text)


var _hint_pad := false


func refresh_hint() -> void:
	_hint_pad = Controls.using_pad
	if _hint_pad:
		_hint.text = "Right stick: camera    %s: how to play    %s: pause" % [key_of("scores"), key_of("menu")]
	else:
		_hint.text = "Mouse: camera    %s: how to play    %s: chat    %s: talk    %s: pause" % [key_of("scores"), key_of("chat"), key_of("voice_ptt"), key_of("menu")]


## Esc / Start: Resume, Settings, Leave. (Online, so the game keeps going underneath.)
func _build_pause() -> void:
	_pause = Control.new()
	_pause.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.theme = UI.make()
	_pause.visible = false
	add_child(_pause)
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.45)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.add_child(dim)
	var cc := CenterContainer.new()
	cc.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_pause.add_child(cc)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	for side in ["left", "right", "top", "bottom"]:
		cs.set("content_margin_" + side, 26)
	card.add_theme_stylebox_override("panel", cs)
	cc.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	v.custom_minimum_size = Vector2(320, 0)
	card.add_child(v)
	var t := Label.new()
	t.text = "PAUSED"
	t.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	t.add_theme_font_override("font", UI.bold())
	t.add_theme_font_size_override("font_size", 32)
	v.add_child(t)
	var sub := Label.new()
	sub.text = "(it's online: the game keeps going)"
	sub.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	sub.add_theme_font_size_override("font_size", 13)
	sub.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(sub)
	var specs := [["Resume", UI.GREEN, func(): _set_paused(false)],
		["How to play", UI.YELLOW, func():
			_set_paused(false)
			show_how_to_play()],
		["Settings", UI.BLUE, func():
			_settings = SettingsScript.open(self)
			_settings.closed.connect(func():
				_settings = null
				refresh_hint()
				_pause.find_child("Resume", true, false).grab_focus.call_deferred())],
		["Start match", UI.GREEN, func():   # practice only: the host starts the match (MATCH IN 5), anyone else votes
			_set_paused(false)
			var g = get_node_or_null("/root/Main/Game")
			if g != null:
				g.pregame_local("start" if Net.i_am_host() else "practice_end")],   # (the vote is also the {vote} key's job)
		["Back to settings", UI.BLUE, func():   # practice only, the host only: back to the pre-match screen
			_set_paused(false)
			var g = get_node_or_null("/root/Main/Game")
			if g != null:
				g.pregame_local("back")],
		["Back to the yard", UI.ORANGE, func():   # practice too: ends practice, no real match
			_set_paused(false)
			var g = get_node_or_null("/root/Main/Game")
			if g != null:
				g.request_end_local()],
		["Leave server", UI.RED, func(): get_node("/root/Main").leave()]]   # last of the main five, red: back to the server list
	for sp in specs:
		var b := Button.new()
		b.text = sp[0]
		b.name = sp[0].replace(" ", "")
		b.custom_minimum_size = Vector2(0, 46)
		UI.paint(b, sp[1], UI.INK if sp[1] == UI.YELLOW else Color.WHITE, 19)
		b.pressed.connect(sp[2])
		b.pressed.connect(func(): Audio.ui("click"))
		v.add_child(b)
	var gap := Control.new()   # the extras sit apart from Leave server
	gap.custom_minimum_size = Vector2(0, 6)
	v.add_child(gap)
	_add_bug_buttons(v)   # Unstuck + Report a bug (scripts/bugs.gd)
	v.add_child(VoicePlayers.new())   # per-player voice mute


func _set_paused(on: bool) -> void:
	_pause.visible = on
	if prematch_hud != null:   # the screen / the PRACTICE badge step aside while paused
		prematch_hud.modulate.a = 0.0 if on else 1.0
	# Back to the yard: the host ends the match for everyone, everyone else starts (or joins) a vote.
	# Hidden in the yard itself (mode "lobby"): you're already there.
	var eb = _pause.find_child("Backtotheyard", true, false)
	var g = get_node_or_null("/root/Main/Game")
	if eb != null:
		eb.visible = g != null and g.mode_id != "lobby"
		eb.text = "Back to the yard" if Net.i_am_host() else ("Agree: back to the yard" if _endvote_on else "Vote: back to the yard")
		eb.tooltip_text = ("Ends %s for everyone (you're the host)" if Net.i_am_host() else "Ends %s if more than half agree") \
			% ("practice" if _practice_on else "the match")
	# Practice only: Start match (host: MATCH IN 5 now; anyone else: the vote) and the host's Back to settings.
	var sb = _pause.find_child("Startmatch", true, false)
	if sb != null:
		sb.visible = _practice_on and g != null and g.mode_id != "lobby"
		sb.text = "Start match" if Net.i_am_host() else ("Agree: start the match" if practice_vote_on() else "Vote: start the match")
		sb.tooltip_text = "Ends practice: MATCH IN 5, then the real match" if Net.i_am_host() else "Ends practice if more than half agree"
	var bs = _pause.find_child("Backtosettings", true, false)
	if bs != null:
		bs.visible = _practice_on and Net.i_am_host() and g != null and g.mode_id != "lobby"
		bs.tooltip_text = "Ends practice: everyone goes back to the pre-match screen"
	if on:
		_pause.find_child("Resume", true, false).grab_focus.call_deferred()


## Practice: is an end-practice vote running (the server's last HUD)?
func practice_vote_on() -> bool:
	return not (_practice_h.get("ep", {}) as Dictionary).is_empty()


## True while a menu is open: the game sends no movement then.
func blocking() -> bool:
	return (has_node("ChatBox") and $ChatBox.typing) or _pause.visible or _settings != null or _report != null or (_intro.visible and _intro_manual) or (_picker != null and _picker.visible) or (_vote != null and _vote.visible)


func close_vote() -> void:
	_vote.visible = false


# ------------------------------------------------------------------ mirror booth look picker

func _build_picker() -> void:
	_picker = Control.new()
	_picker.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_picker.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_picker.theme = UI.make()
	_picker.visible = false
	add_child(_picker)
	_shop = Shop.new()
	_shop.on_look = _set_look
	_picker.add_child(_shop)


func _open_picker() -> void:
	var g = get_node_or_null("/root/Main/Game")
	var me = g.players_by_peer.get(Net.my_id()) if g else null
	if me == null:
		return
	_pick_i = maxi(0, Looks.index_of(Looks.resolve(str(me.look), me.pname)))
	_pick_gone = 0.0
	_picker.visible = true
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_shop.open()
	_pick_show()


func _close_picker() -> void:
	_shop.closed()
	_picker.visible = false
	var g = get_node_or_null("/root/Main/Game")
	if g and g.rig:
		g.rig.override_xf = null
	var me = g.players_by_peer.get(Net.my_id()) if g else null
	if me != null and is_instance_valid(me) and me._visual != null:
		me._visual.rotation = Vector3.ZERO
		me._visual.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_INHERIT
		me._visual.reset_physics_interpolation()


func _set_look(i: int) -> void:
	_pick_i = posmod(i, Looks.LIST.size())
	var look: String = Looks.LIST[_pick_i][0]
	if multiplayer.is_server():
		Net.change_look(Net.my_id(), look)
	else:
		Net.set_look.rpc_id(1, look)
	Net.local_look = look
	var cfg := ConfigFile.new()
	cfg.load("user://settings.cfg")
	cfg.set_value("net", "look", look)
	cfg.save("user://settings.cfg")
	Audio.ui("click")
	_pick_show()


func _pick_show() -> void:
	set_prompt("")   # the mirror panel explains itself


func _picker_tick() -> void:
	if not _picker.visible:
		return
	var g = get_node_or_null("/root/Main/Game")
	var me = g.players_by_peer.get(Net.my_id()) if g else null
	if me == null or not is_instance_valid(me):
		# A pick respawns your body on the server: on a client the old one can be gone a frame or more
		# before the new one arrives. Keep the mirror open through that; close only if you're really gone.
		_pick_gone += get_process_delta_time()
		if g == null or g.mode_id != "lobby" or _pick_gone > 2.0:
			_close_picker()
		return
	_pick_gone = 0.0
	# Close-up from the booth's open side (never behind the mirror), and your character turns to
	# face it (only on your screen; the server's body doesn't move).
	var chest: Vector3 = Interp.drawn_pos(me)
	var booth: Vector3 = g.mode.WARDROBE if g.mode.get("WARDROBE") != null else chest
	var cam_pos: Vector3 = Vector3(chest.x, chest.y + 0.9, booth.z + 4.6)
	# Look a bit to the right of the character so they stand on the left, clear of the shop panel.
	g.rig.override_xf = Transform3D(Basis(), cam_pos).looking_at(chest + Vector3(1.35, 0.25, 0), Vector3.UP)
	if me._visual != null:
		Interp.off(me._visual)   # turned every frame here: rides the drawn body (back to INHERIT in _close_picker)
		var d: Vector3 = cam_pos - chest
		me._visual.global_rotation = Vector3(0, atan2(-d.x, -d.z), 0)


# ------------------------------------------------------------------ how-to-play card

## The button for an action on the device you're using right now ("E", "Left click", "X", "RT").
func key_of(action: String) -> String:
	var t := Controls.text_for(action, Controls.using_pad).get_slice(" /", 0)
	if t == "-":
		t = Controls.text_for(action, not Controls.using_pad).get_slice(" /", 0)
	return t


var _pair_re: RegEx = null


## "{kb|pad}": a game whose controller layout differs from the global one names both actions, the first for
## keyboard + mouse, the second for a pad, e.g. Deadline's "{slap|grab} fires" = "Right click fires" / "RT fires".
func _pair_tokens(text: String, caps: bool) -> String:
	if not "|" in text:
		return text
	if _pair_re == null:
		_pair_re = RegEx.create_from_string("\\[?\\{(\\w+)\\|(\\w+)\\}\\]?")
	for m in _pair_re.search_all(text):
		var a := m.get_string(2) if Controls.using_pad else m.get_string(1)
		text = text.replace(m.get_string(), "[%s]" % cap_of(a) if caps else key_of(a))
	return text


## Driving controls in words, for the device you're using.
func drive_text() -> String:
	if Controls.using_pad:
		return "%s/%s gas/brake, left stick steer" % [Controls.text_for("grab", true).get_slice(" /", 0), Controls.text_for("brake", true).get_slice(" /", 0)]
	return "%s/%s gas/brake, %s/%s steer" % [key_of("move_up"), key_of("move_down"), key_of("move_left"), key_of("move_right")]


func _fill(text: String) -> String:
	if not "{" in text:
		return text
	text = _pair_tokens(text, false)
	for a in ["grab", "slap", "use", "jump", "sprint", "vote", "rotate", "brake", "chat", "menu", "scores", "reload", "crouch"]:
		text = text.replace("{%s}" % a, key_of(a))
	text = text.replace("{talk}", key_of("voice_ptt"))
	var pad := Controls.using_pad
	text = text.replace("{move}", "left stick" if pad else "%s%s%s%s" % [key_of("move_up"), key_of("move_left"), key_of("move_down"), key_of("move_right")])
	text = text.replace("{camera}", "right stick" if pad else "the mouse")
	text = text.replace("{zoom}", "the D-pad" if pad else "the mouse wheel")
	text = text.replace("{choose}", "the stick" if pad else "%s/%s" % [key_of("move_up"), key_of("move_down")])
	text = text.replace("{aim}", "the stick" if pad else "%s%s%s%s" % [key_of("move_up"), key_of("move_left"), key_of("move_down"), key_of("move_right")])
	return text.replace("{drive}", drive_text())


func _build_intro() -> void:
	_intro = CenterContainer.new()
	_intro.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_intro.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_intro.theme = UI.make()
	_intro.visible = false
	add_child(_intro)
	var card := PanelContainer.new()
	var cs := UI.box(UI.CREAM, 22, 4, 8)
	for side in ["left", "right"]:
		cs.set("content_margin_" + side, 30)
	cs.content_margin_top = 22
	cs.content_margin_bottom = 22
	card.add_theme_stylebox_override("panel", cs)
	card.custom_minimum_size = Vector2(760, 0)
	_intro.add_child(card)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 12)
	card.add_child(v)
	var top := HBoxContainer.new()
	top.add_theme_constant_override("separation", 14)
	v.add_child(top)
	_intro_title = Label.new()
	_intro_title.add_theme_font_override("font", UI.bold())
	_intro_title.add_theme_font_size_override("font_size", 40)
	_intro_title.add_theme_color_override("font_color", UI.INK)
	_intro_title.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	top.add_child(_intro_title)
	var tp := PanelContainer.new()
	var tps := UI.box(UI.BLUE, 10, 3, 0)
	tps.content_margin_left = 12
	tps.content_margin_right = 12
	tps.content_margin_top = 3
	tps.content_margin_bottom = 3
	tp.add_theme_stylebox_override("panel", tps)
	tp.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	top.add_child(tp)
	_intro_team = Label.new()
	_intro_team.add_theme_font_override("font", UI.bold())
	_intro_team.add_theme_font_size_override("font_size", 16)
	_intro_team.add_theme_color_override("font_color", Color.WHITE)
	tp.add_child(_intro_team)
	_intro_goal = Label.new()
	_intro_goal.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_intro_goal.add_theme_font_override("font", UI.bold())
	_intro_goal.add_theme_font_size_override("font_size", 22)
	_intro_goal.add_theme_color_override("font_color", UI.INK)
	v.add_child(_intro_goal)
	_intro_steps = VBoxContainer.new()
	_intro_steps.add_theme_constant_override("separation", 8)
	v.add_child(_intro_steps)
	var tip := PanelContainer.new()
	var tts := UI.box(UI.RED, 12, 3, 4)
	tts.content_margin_left = 14
	tts.content_margin_right = 14
	tts.content_margin_top = 8
	tts.content_margin_bottom = 8
	tip.add_theme_stylebox_override("panel", tts)
	v.add_child(tip)
	_intro_tip = Label.new()
	_intro_tip.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_intro_tip.add_theme_font_override("font", UI.bold())
	_intro_tip.add_theme_font_size_override("font_size", 17)
	_intro_tip.add_theme_color_override("font_color", Color.WHITE)
	tip.add_child(_intro_tip)
	_intro_foot = Label.new()
	_intro_foot.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_intro_foot.add_theme_font_override("font", UI.bold())
	_intro_foot.add_theme_font_size_override("font_size", 17)
	_intro_foot.add_theme_color_override("font_color", UI.MUTED)
	v.add_child(_intro_foot)


func _show_intro(id: String, title: String, custom := {}) -> void:
	if custom.is_empty() and not Intros.has_card(id):
		return
	_intro_custom = custom
	var was := _intro.visible
	_intro.visible = true
	if id == _intro_id and was:
		return
	_intro_id = id
	var c: Dictionary = custom if not custom.is_empty() else Intros.card(id)
	_intro_title.text = str(c.get("title", title)) if not custom.is_empty() else title
	_intro_team.text = str(c.get("team", "")).to_upper()
	_intro_goal.text = _fill(str(c.goal))
	for ch in _intro_steps.get_children():
		ch.queue_free()
	var n := 0
	for step in c.how:
		n += 1
		var h := HBoxContainer.new()
		h.add_theme_constant_override("separation", 12)
		_intro_steps.add_child(h)
		var num := PanelContainer.new()
		var ns := UI.box(UI.YELLOW, 16, 3, 0)
		ns.content_margin_left = 10
		ns.content_margin_right = 10
		num.add_theme_stylebox_override("panel", ns)
		num.size_flags_vertical = Control.SIZE_SHRINK_BEGIN
		var nl := Label.new()
		nl.text = str(n)
		nl.add_theme_font_override("font", UI.bold())
		nl.add_theme_font_size_override("font_size", 18)
		num.add_child(nl)
		h.add_child(num)
		var l := Label.new()
		l.text = _fill(str(step))
		l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		l.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		l.add_theme_font_size_override("font_size", 18)
		l.add_theme_color_override("font_color", UI.INK)
		h.add_child(l)
	_intro_tip.text = "HIJINKS: " + _fill(str(c.tip))


## The how-to-play card for where you are: a mode can build its own (mode.tab_card() -> {"id", "title", "goal",
## "how", "tip", "team"}; the lobby does in the casino: the casino, then the table you're at), else its card.
func _show_mode_card(g) -> void:
	if g.mode != null and g.mode.has_method("tab_card"):
		var c: Dictionary = g.mode.tab_card()
		if not c.is_empty():
			_show_intro("mode:" + str(c.get("id", "")), str(c.get("title", "")), c)
			return
	_show_intro(g.mode_id, g.mode.title if g.mode else "")


## Pause menu > How to play.
func show_how_to_play() -> void:
	var g = get_node_or_null("/root/Main/Game")
	if g == null or not Intros.has_card(g.mode_id):
		return
	_intro_id = ""
	_intro_manual = true
	_show_mode_card(g)
	_intro_foot.text = "Press %s to close" % key_of("menu")


func _label(size: int, h: HorizontalAlignment, v: VerticalAlignment) -> Label:
	var l := Label.new()
	l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	l.horizontal_alignment = h
	l.vertical_alignment = v
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_constant_override("outline_size", 10)
	l.add_theme_color_override("font_outline_color", Color.BLACK)
	add_child(l)
	return l


var team_banner: Control
var last_hud: Dictionary = {}   # the latest HUD dictionary (a mode's client prompt can read extra keys)


func set_hud(h: Dictionary) -> void:
	last_hud = h
	_endvote_on = bool(h.get("endvote", false))
	if h.has("votes"):
		var ls: Array = h.get("lines", [])
		var vs := str(h.get("voted", ls[1] if ls.size() > 1 else ""))
		_vote.show_votes(h.votes, vs + ("   " + str(h.center) if str(h.get("center", "")) != "" else ""))
	elif _vote.visible:
		close_vote()
	if h.has("intro"):
		var it: Dictionary = h.intro
		_intro_from_server = true
		_tab_card = false
		_show_intro(str(it.id), str(h.get("title", "")))
		_intro_foot.text = "Starting in %d   ·   Ready %d/%d  (press %s to skip)" % [it.t, it.ready, it.total, key_of("jump")]
	elif _intro_from_server:
		# the pre-round card just ended (Tab / pause-menu cards don't count)
		_intro_from_server = false
		if not _tab_card and not _intro_manual:
			_intro.visible = false
		Audio.ui("round_start")
	prematch_hud.show_hud(h)
	if _pregame_on and not h.has("prematch"):
		Audio.ui("round_start")
	_pregame_on = h.has("prematch")
	_practice_on = h.has("practice") and h.practice is Dictionary
	_practice_h = h.practice if _practice_on else {}
	_title.text = title_override if title_override != "" else h.get("title", "")
	var t: float = h.get("timer", -1.0)
	_timer.text = "" if t < 0 else "%d:%02d" % [int(t) / 60, int(t) % 60]
	_set_corner(str(h.get("chips", "")), bool(h.get("host_tag", false)) and Net.i_am_host())
	_lines.text = _fill("\n".join(PackedStringArray(h.get("lines", []))))
	_center.text = _fill(str(h.get("center", "")))
	_set_bars(h.get("bars", []))


## The top-left chip row (HUD key "chips", same look as the prompt chips; the lobby: "[V] vote · 0/1 voted"),
## with a small HOST tag after it when `host`. The "lines" text moves down under it.
var _corner: PanelContainer = null
var _corner_key := "-"


func _set_corner(text: String, host: bool) -> void:
	var key := text + ("|host" if host else "")
	if key == _corner_key:
		return
	_corner_key = key
	if _corner == null:
		_corner = PanelContainer.new()
		_corner.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_corner.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.72), 12, 0, 0), 10, 4))
		_corner.position = Vector2(14, 12)
		add_child(_corner)
		var row := HBoxContainer.new()
		row.mouse_filter = Control.MOUSE_FILTER_IGNORE
		row.add_theme_constant_override("separation", 14)
		_corner.add_child(row)
	_corner.visible = text.strip_edges() != ""
	var r: HBoxContainer = _corner.get_child(0)
	fill_chips(r, fill_prompt(text), 17)
	if host:
		var tag := PanelContainer.new()
		tag.mouse_filter = Control.MOUSE_FILTER_IGNORE
		tag.add_theme_stylebox_override("panel", UI._pad(UI.box(UI.YELLOW, 6, 0, 0), 7, 1))
		var l := Label.new()
		l.text = "HOST"
		l.mouse_filter = Control.MOUSE_FILTER_IGNORE
		l.add_theme_font_size_override("font_size", 13)
		l.add_theme_font_override("font", UI.bold())
		l.add_theme_color_override("font_color", UI.INK)
		tag.add_child(l)
		r.add_child(tag)
	_corner.reset_size()
	_lines.offset_top = 12 + (40 if _corner.visible else 0)


## Two bars flanking the timer, for team modes: [{"text", "v" (0..1), "c" (Color)}, {...}].
## The left one drains toward the timer, the right one away from it. Hidden without "bars".
func _make_bars() -> void:
	for i in 2:
		var bg := ColorRect.new()
		bg.color = Color(0, 0, 0, 0.5)
		bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bg.anchor_left = 0.5
		bg.anchor_right = 0.5
		bg.offset_left = -330.0 if i == 0 else 70.0
		bg.offset_right = -70.0 if i == 0 else 330.0
		bg.offset_top = 52
		bg.offset_bottom = 84
		bg.visible = false
		var fill := ColorRect.new()
		fill.mouse_filter = Control.MOUSE_FILTER_IGNORE
		fill.anchor_top = 0.0
		fill.anchor_bottom = 1.0
		bg.add_child(fill)
		var l := Label.new()
		l.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		l.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		l.mouse_filter = Control.MOUSE_FILTER_IGNORE
		l.add_theme_font_size_override("font_size", 20)
		l.add_theme_constant_override("outline_size", 8)
		l.add_theme_color_override("font_outline_color", Color.BLACK)
		bg.add_child(l)
		add_child(bg)
		_bars.append([bg, fill, l])


func _set_bars(bars: Array) -> void:
	for i in _bars.size():
		var bg: ColorRect = _bars[i][0]
		bg.visible = i < bars.size() and not _vote.visible
		if not bg.visible:
			continue
		var b: Dictionary = bars[i]
		var v := clampf(float(b.get("v", 0.0)), 0.0, 1.0)
		var fill: ColorRect = _bars[i][1]
		fill.color = b.get("c", Color.WHITE)
		fill.anchor_left = 1.0 - v if i == 0 else 0.0
		fill.anchor_right = 1.0 if i == 0 else v
		fill.offset_left = 0
		fill.offset_right = 0
		fill.offset_top = 0
		fill.offset_bottom = 0
		(_bars[i][2] as Label).text = str(b.get("text", ""))


func announce(text: String, big := false) -> void:
	Audio.ui("announce_big" if big else "announce", 0.9)
	_ann.text = _fill(text)
	_ann.add_theme_font_size_override("font_size", 52 if big else 32)
	_ann.modulate.a = 1.0
	_ann_t = 3.5 if big else 2.5


func show_results(text: String) -> void:
	if text != "" and not _results.visible:
		Audio.ui("results")
		Audio.music("results")   # a short sting (the results set, audio/music.txt), instead of the round music
	results_card.clear()
	_results.visible = text != ""
	_results_box.visible = text != ""
	_results_l.text = text


## The end-of-match results card (data: scripts/results.gd). An empty dictionary hides it.
func show_card(d: Dictionary) -> void:
	if d.is_empty():
		show_results("")
		return
	if not _results.visible:
		Audio.ui("results")
		Audio.music("results")
	_results.visible = true
	_results_box.visible = false
	_toast_earn = 0   # (the card shows the pay)
	_ann_t = minf(_ann_t, 0.3)
	results_card.show_data(d, Net.my_id() if multiplayer.has_multiplayer_peer() else 1)


func card_on() -> bool:
	return _results.visible and results_card.visible


func _refresh_players() -> void:
	var names: Array = []
	for pid in Net.players:
		names.append(str(Net.players[pid].name) + (" [HOST]" if Net.players[pid].get("host", false) and Net.players.size() > 1 else ""))
	for a in OS.get_cmdline_user_args():   # --shot-online=N (screenshots of the layout only): N more names in the list
		if a.begins_with("--shot-online="):
			for i in int(a.get_slice("=", 1)):
				names.append("Bot%d" % (i + 1))
	_players.text = "Online (%d): %s" % [names.size(), ", ".join(PackedStringArray(names))]


func _process(dt: float) -> void:
	var gm = get_node_or_null("/root/Main/Game")
	wallet.visible = gm != null and gm.mode_id == "lobby" and not Net.my_wallet.is_empty() and not _picker.visible and not _vote.visible and visible and not card_on()
	wallet.coins = int(Net.my_wallet.get("coins", 0)) if not Net.my_wallet.is_empty() else -1
	_esc_t = maxf(_esc_t - dt, 0.0)
	if Controls.using_pad != _hint_pad:
		refresh_hint()   # switched between keyboard/mouse and controller: re-word everything on screen
		device_changed.emit()
		if _intro.visible and _intro_id != "":
			var iid := _intro_id
			_intro_id = ""
			_show_intro(iid, _intro_title.text, _intro_custom if iid.begins_with("mode:") else {})
	_picker_tick()
	_kick_l.text = Net.kick.hud_line()
	for l in [_title, _timer, _lines, _center]:
		l.visible = not _vote.visible and not _picker.visible and not card_on()   # (the card has its own title)
	if _pregame_on:
		_title.visible = false   # the pre-match screen draws the game's name and clock itself
		_timer.visible = false
		_lines.visible = false
		_center.visible = false
	_ann.visible = not card_on()
	_results_layer.visible = visible and not blocking()
	if _toast_t > 0.0:
		_toast_t -= dt
		if _toast_t <= 0.0 and _toast_earn > 0 and not card_on():
			announce("+%d Smuckbucks" % _toast_earn, false)
		if _toast_t <= 0.0:
			_toast_earn = 0
	if _chips != null:
		_chips.get_parent().visible = not _vote.visible and not _picker.visible and not _pregame_on and not card_on()   # (no "LMB grab" chip over the vote menu / the pre-game's keys / the results card)
	for l in [_hint, _players]:
		if l != null:
			l.visible = not _vote.visible and not (_pregame_on and l == _hint) and not card_on()   # (the key hints / online line stay out from under the vote menu and the results card; the pre-game has its own keys)
	if _corner != null:
		_corner.visible = _lines.visible and _corner_key.get_slice("|", 0).strip_edges() != ""
	# Hold Tab / Back: the how-to-play card for this game (a mode with its own scoreboard sets tab_board).
	var tab := Input.is_action_pressed("scores") and not blocking() and get_window().has_focus()
	if tab and gm != null and gm.mode != null and gm.mode.get("tab_board") == true and not _practice_on:   # (practice: the how-to-play card)
		tab = false
	if tab and card_on():
		tab = false   # (Tab on the results card shows its details instead)
	if tab and not _intro.visible and not _intro_from_server:
		var g = get_node_or_null("/root/Main/Game")
		if g != null and g.mode != null:
			_intro_id = ""
			_show_mode_card(g)
			_intro_foot.text = "(release %s to close)" % key_of("scores")
			_tab_card = true
	elif not tab and _tab_card:
		_tab_card = false
		_intro.visible = false
	# Keep the cursor in the window while playing (Steam's controller-as-mouse can't wander off
	# to other monitors); free it in menus, on the results screen and when the window isn't focused.
	var want := Input.MOUSE_MODE_CAPTURED if get_window().has_focus() and not blocking() and not _results.visible else Input.MOUSE_MODE_VISIBLE
	if _picker.visible or _vote.visible or (_pregame_on and prematch_hud.visible):
		want = Input.MOUSE_MODE_VISIBLE   # (the pre-match screen is clicked)
	if gm != null and gm.mode != null and gm.mode.get("cursor_mode") == true:
		want = Input.MOUSE_MODE_VISIBLE   # an RTS-style mode (Tower Wars): the mouse points, its own UI moves the camera
	if OS.get_cmdline_user_args().has("--bot") or DisplayServer.get_name() == "headless" or _no_capture:
		want = Input.MOUSE_MODE_VISIBLE
	if Input.mouse_mode != want:
		Input.mouse_mode = want
	if _bug_toast_t > 0.0:
		_bug_toast_t -= dt
		_bug_toast.modulate.a = clampf(_bug_toast_t, 0.0, 1.0)
		_bug_toast.visible = _bug_toast_t > 0.0
	if _ann_t > 0:
		_ann_t -= dt
		_ann.modulate.a = clampf(_ann_t, 0.0, 1.0)


func _unhandled_input(e: InputEvent) -> void:
	if _vote.visible:
		if e.is_action_pressed("vote") or e.is_action_pressed("menu") or e.is_action_pressed("ui_cancel"):
			close_vote()
			get_viewport().set_input_as_handled()
		return
	if e.is_action_pressed("vote"):
		var gv = get_node_or_null("/root/Main/Game")
		if gv != null and _pregame_on:   # the pre-match screen: READY / un-ready (scripts/prematch.gd)
			if not Net.spectating:
				gv.pregame_local("ready")
				Audio.ui("click")
			get_viewport().set_input_as_handled()
			return
		if gv != null and gv.mode_id == "lobby":
			_vote.open()
			get_viewport().set_input_as_handled()
			return
		if gv != null and _practice_on:   # practice warm-up: vote to start the match (scripts/prematch.gd)
			gv.pregame_local("practice_end")
			Audio.ui("click")
			get_viewport().set_input_as_handled()
			return
		if gv != null and _endvote_on:   # in a match, during an end-match vote: agree
			gv.request_end_local()
			announce("You voted to go back to the yard")
			get_viewport().set_input_as_handled()
			return
	if _picker.visible:
		if e is InputEventJoypadButton and e.pressed and e.button_index in [JOY_BUTTON_LEFT_SHOULDER, JOY_BUTTON_RIGHT_SHOULDER]:
			_shop.tab_step(1 if e.button_index == JOY_BUTTON_RIGHT_SHOULDER else -1)
		elif e.is_action_pressed("use") or e.is_action_pressed("menu") or e.is_action_pressed("ui_cancel"):
			_close_picker()
		get_viewport().set_input_as_handled()
		return
	if e.is_action_pressed("use"):
		var g = get_node_or_null("/root/Main/Game")
		var me = g.players_by_peer.get(Net.my_id()) if g else null
		if me != null and g.mode != null and g.mode.has_method("in_wardrobe") and g.mode.in_wardrobe(me):
			_open_picker()
			get_viewport().set_input_as_handled()
			return
	var pad_back: bool = e is InputEventJoypadButton and e.is_action_pressed("ui_cancel")   # B backs out of the pause menu / card
	if pad_back and _pause.visible and _settings == null and _report == null:
		_set_paused(false)
		get_viewport().set_input_as_handled()
		return
	if (e.is_action_pressed("menu") or pad_back) and _intro_manual and _intro.visible:
		_intro.visible = false
		_intro_manual = false
		get_viewport().set_input_as_handled()
		return
	if e.is_action_pressed("bug_report") and _report == null and _settings == null:
		open_bug_report()
		get_viewport().set_input_as_handled()
		return
	if e.is_action_pressed("menu") and _settings == null and _report == null:
		_set_paused(not _pause.visible)
		get_viewport().set_input_as_handled()


# ------------------------------------------------------------------ bug report + unstuck (scripts/bugs.gd)

## Pause menu: "Unstuck" and "Report a bug", below Leave server.
func _add_bug_buttons(v: Control) -> void:
	for sp in [["Unstuck", UI.ORANGE, "Unstuck", func():
			_set_paused(false)
			var b = _bugs()
			if b != null:
				b.request_unstuck()],
		["Report a bug", UI.PAPER, "Reportabug", func():
			_set_paused(false)
			open_bug_report()]]:
		var b := Button.new()
		b.text = sp[0]
		b.name = sp[2]
		b.custom_minimum_size = Vector2(0, 46)
		UI.paint(b, sp[1], UI.INK if sp[1] == UI.PAPER else Color.WHITE, 19)
		b.pressed.connect(sp[3])
		b.pressed.connect(func(): Audio.ui("click"))
		v.add_child(b)
	var rb = v.find_child("Reportabug", false, false)
	if rb != null:
		rb.tooltip_text = "Tell us what went wrong (%s)" % key_of("bug_report")


func _bugs():
	return get_node_or_null("/root/Main/Game/Bugs")


## Opens the report window. Right after an unstuck it's the "add a note" to that report.
func open_bug_report() -> void:
	var b = _bugs()
	if b == null or _report != null:
		return
	if _pause.visible:
		_set_paused(false)
	_report = BugReport.open(self, b, b.pending_follow_up())
	_report.closed.connect(func(): _report = null)


## A small note at the bottom ("Thanks! Report #3 sent.", "Unstuck! ... Add a note?").
func bug_toast(text: String, offer_note: bool) -> void:
	if _bug_toast == null:
		_bug_toast = _label(22, HORIZONTAL_ALIGNMENT_CENTER, VERTICAL_ALIGNMENT_BOTTOM)
		_bug_toast.offset_bottom = -96
		_bug_toast.add_theme_color_override("font_color", Color(1, 0.95, 0.7))
	_bug_toast.text = text + ("  (%s: add a note)" % key_of("bug_report") if offer_note else "")
	_bug_toast.visible = true
	_bug_toast.modulate.a = 1.0
	_bug_toast_t = 8.0 if offer_note else 4.0
	Audio.ui("announce", 0.7)
