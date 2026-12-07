extends Control
## The pre-game overlay (scripts/pregame.gd sends HUD key "pregame"): no sentences, just
##   the game's name and a big clock at the top (yellow for the last 5 s),
##   status chips under it: READY n/N (green once you're ready), PRACTICE n/N (the vote; yellow when it
##   passes, or the host's call: PRACTICE: HOST YES / NO PRACTICE), PRACTICE DONE before the real match,
##   key chips at the bottom: {jump} Ready · {vote} Practice · {scores} How to play · (host) {use} Start.
## During the practice warm-up (HUD key "practice", pregame.gd practice_hud()): a row under the game's own clock:
##   PRACTICE m:ss (the cap; yellow from 1:00, red from 0:10), READY n/N (people; green once you're ready),
##   key chips {vote} Ready / Unready · {scores} How to play · (host) {menu} Start. When the match is about to
##   start: a big MATCH IN + 5..1 in the middle of the screen.
## MAP VOTE (pregame "maps", scripts/map_vote.gd): a row of map cards above the keys: picture, name, the head
##   count it suits, a vote count bubble; yours has a yellow frame, the one winning right now a green tag (HOST
##   when the host locked it), maps that don't suit the head count are dimmed. {move_left}/{move_right} (A/D,
##   arrows, left stick) move your vote; the host's {sprint} locks it. Over the row, the card you're on (your
##   vote, else the leader) plays its animated preview (scripts/ui/level_clip.gd; a cup: its four tracks in turn,
##   named in a chip row with the one showing lit; RANDOM: every card's levels).

const UI = preload("res://scripts/ui/theme.gd")
const Controls = preload("res://scripts/controls.gd")
const Audio = preload("res://scripts/audio.gd")

var hud
var _top: VBoxContainer
var _title: Label
var _clock: Label
var _status: HBoxContainer
var _keys_box: PanelContainer
var _keys: HBoxContainer
var _prow: HBoxContainer        # practice: the badge row
var _prow_sig := ""
var _pkeys: HBoxContainer
var _pkeys_sig := ""
var _go_box: VBoxContainer      # practice: MATCH IN 5
var _go_n: Label
var _key_sig := ""
var _status_sig := ""
var _maps: HBoxContainer        # the map cards
var _map_cards := {}            # id -> {"panel", "count", "tag"}
var _maps_sig := ""
var _maps_on := false
var _pics := {}                 # path -> Texture2D
const CARD := Vector2(176, 99)  # a map card's picture
const LevelClip = preload("res://scripts/ui/level_clip.gd")
const CLIP := Vector2(352, 198)  # the preview over the card row
var _clip = null
var _clip_box: VBoxContainer
var _clip_names: HBoxContainer
var _clip_sel := ""


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top = VBoxContainer.new()
	_top.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_top.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	_top.offset_left = -400
	_top.offset_right = 400
	_top.offset_top = 14
	_top.alignment = BoxContainer.ALIGNMENT_BEGIN
	_top.add_theme_constant_override("separation", 0)
	add_child(_top)
	_title = _big_label(30)
	_top.add_child(_title)
	_clock = _big_label(104)
	_top.add_child(_clock)
	_status = HBoxContainer.new()
	_status.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_status.alignment = BoxContainer.ALIGNMENT_CENTER
	_status.add_theme_constant_override("separation", 12)
	_top.add_child(_status)
	var cc := CenterContainer.new()
	cc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	cc.offset_left = -640
	cc.offset_right = 640
	cc.offset_top = -64
	cc.offset_bottom = -22
	add_child(cc)
	var mc := CenterContainer.new()
	mc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	mc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	mc.offset_left = -640
	mc.offset_right = 640
	mc.offset_top = -76 - CARD.y - 62
	mc.offset_bottom = -76
	add_child(mc)
	_maps = HBoxContainer.new()
	_maps.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_maps.add_theme_constant_override("separation", 10)
	mc.add_child(_maps)
	# the selected card's animated preview, above the row
	var pv := CenterContainer.new()
	pv.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pv.set_anchors_and_offsets_preset(Control.PRESET_CENTER_BOTTOM)
	pv.offset_left = -640
	pv.offset_right = 640
	pv.offset_top = mc.offset_top - CLIP.y - 52
	pv.offset_bottom = mc.offset_top + 6
	add_child(pv)
	_clip_box = VBoxContainer.new()
	_clip_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_clip_box.add_theme_constant_override("separation", 4)
	pv.add_child(_clip_box)
	var cf := PanelContainer.new()
	cf.mouse_filter = Control.MOUSE_FILTER_IGNORE
	cf.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.9), 10, 4, 3, UI.YELLOW), 4, 4))
	_clip_box.add_child(cf)
	_clip = LevelClip.new()
	_clip.custom_minimum_size = CLIP
	cf.add_child(_clip)
	_clip.level_changed.connect(_clip_lit)
	var cn := CenterContainer.new()
	cn.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_clip_box.add_child(cn)
	_clip_names = HBoxContainer.new()
	_clip_names.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_clip_names.add_theme_constant_override("separation", 6)
	cn.add_child(_clip_names)
	_keys_box = PanelContainer.new()
	_keys_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_keys_box.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.78), 12, 0, 0), 14, 6))
	cc.add_child(_keys_box)
	_keys = HBoxContainer.new()
	_keys.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_keys.add_theme_constant_override("separation", 22)
	_keys_box.add_child(_keys)
	# practice warm-up: a badge row under the game's own clock, and the MATCH IN countdown
	var pc := VBoxContainer.new()
	pc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	pc.offset_left = -500
	pc.offset_right = 500
	pc.offset_top = 128   # (under the game's own clock and Paintball's twist chips)
	pc.offset_bottom = 208
	pc.alignment = BoxContainer.ALIGNMENT_BEGIN
	pc.add_theme_constant_override("separation", 6)
	add_child(pc)
	_prow = HBoxContainer.new()
	_prow.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_prow.alignment = BoxContainer.ALIGNMENT_CENTER
	_prow.add_theme_constant_override("separation", 10)
	pc.add_child(_prow)
	var kc := CenterContainer.new()
	kc.mouse_filter = Control.MOUSE_FILTER_IGNORE
	pc.add_child(kc)
	var kb := PanelContainer.new()
	kb.mouse_filter = Control.MOUSE_FILTER_IGNORE
	kb.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.78), 10, 0, 0), 10, 3))
	kc.add_child(kb)
	_pkeys = HBoxContainer.new()
	_pkeys.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_pkeys.add_theme_constant_override("separation", 16)
	kb.add_child(_pkeys)
	_go_box = VBoxContainer.new()
	_go_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_go_box.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	_go_box.offset_left = -300
	_go_box.offset_right = 300
	_go_box.offset_top = -152
	_go_box.offset_bottom = 0
	_go_box.add_theme_constant_override("separation", -10)
	add_child(_go_box)
	var gl := _big_label(30)
	gl.text = "MATCH IN"
	_go_box.add_child(gl)
	_go_n = _big_label(100)
	_go_n.add_theme_color_override("font_color", UI.YELLOW)
	_go_box.add_child(_go_n)
	_go_box.visible = false
	visible = false


func _big_label(size: int) -> Label:
	var l := Label.new()
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", UI.CREAM)
	l.add_theme_constant_override("outline_size", 12 if size < 60 else 22)
	l.add_theme_color_override("font_outline_color", UI.INK)
	return l


func _chip(text: String, bg: Color, fg: Color, size := 20) -> PanelContainer:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.add_theme_stylebox_override("panel", UI._pad(UI.box(bg, 10, 3, 4), 14, 3))
	var l := Label.new()
	l.text = text
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", fg)
	p.add_child(l)
	return p


## From hud.set_hud: the whole HUD dictionary (shows / hides itself).
func show_hud(h: Dictionary) -> void:
	if Net.lab == "prematch_settings_client" and h.has("pregame"):   # (scripts/prematch_settings_lab.gd: a real client)
		preload("res://scripts/prematch_settings_lab.gd").client_tick({"prematch": h.pregame})
	var on := h.has("pregame")
	visible = on or h.has("practice")
	_top.visible = on
	_keys_box.get_parent().visible = on
	_maps_on = on and (h.pregame as Dictionary).has("maps")
	_maps.get_parent().visible = _maps_on
	_clip_box.get_parent().visible = _maps_on
	var prac: bool = not on and h.get("practice") is Dictionary
	_prow.get_parent().visible = prac
	if not prac:
		_go_box.visible = false
	if not on:
		if prac:
			_show_practice(h.practice)
		return
	var pg: Dictionary = h.pregame
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var host: bool = Net.i_am_host()
	var t := int(pg.get("t", 0))
	_title.text = str(h.get("title", ""))
	_clock.text = "%d" % t if t <= 5 else "%d:%02d" % [t / 60, t % 60]
	_clock.add_theme_color_override("font_color", UI.YELLOW if t <= 5 else UI.CREAM)
	var ready: Array = pg.get("ready", [])
	var n := int(pg.get("n", 0))
	var i_ready := ready.has(me)
	var pv: Array = pg.get("pv", [])
	var parts: Array = [["READY %d/%d" % [ready.size(), n], UI.GREEN if i_ready else Color(0.08, 0.06, 0.14, 0.85), UI.CREAM]]
	if bool(pg.get("offer", false)):
		var hc := int(pg.get("host", 0))
		var yes := bool(pg.get("yes", false))
		var txt := "PRACTICE %d/%d" % [pv.size(), int(pg.get("voters", 0))]
		if hc > 0:
			txt = "PRACTICE · HOST"
		elif hc < 0:
			txt = "NO PRACTICE · HOST"
		var bg := UI.YELLOW if yes else (Color(0.08, 0.06, 0.14, 0.85) if not pv.has(me) else UI.ORANGE)
		parts.append([txt, bg, UI.INK if yes else UI.CREAM])
	elif bool(pg.get("after", false)):
		parts.append(["FOR REAL", UI.RED, Color.WHITE])
	var sig := str(parts)
	if sig != _status_sig:
		_status_sig = sig
		for c in _status.get_children():
			_status.remove_child(c)
			c.queue_free()
		for p in parts:
			_status.add_child(_chip(p[0], p[1], p[2]))
	var keys: Array = []
	if _maps_on:
		_show_maps(pg.maps, me, host)
		var mk := "[L-stick]" if Controls.using_pad else "[%s/%s]" % [hud.cap_of("move_left"), hud.cap_of("move_right")]
		keys.append(mk + " Map")
		if host:
			keys.append(("{sprint} Unlock" if str(pg.maps.get("lock", "")) != "" else "{sprint} Lock"))
	if not i_ready:
		keys.append("{jump} Ready")
	if bool(pg.get("offer", false)):
		keys.append("{vote} Practice")
	keys.append("{scores} How to play")
	if host:
		keys.append("{use} Start")
	var ks := " · ".join(PackedStringArray(keys)) + ("|pad" if Controls.using_pad else "")
	if ks != _key_sig:
		_key_sig = ks
		hud.fill_chips(_keys, hud.fill_prompt(ks.get_slice("|", 0)), 20)


# ------------------------------------------------------------------ practice warm-up

func _show_practice(p: Dictionary) -> void:
	var me := Net.my_id() if multiplayer.has_multiplayer_peer() else 1
	var s := int(p.get("t", 0))
	var r: Array = p.get("r", [])
	var i_ready := r.has(me)
	var go := int(p.get("go", -1))
	var bg := UI.RED if s <= 10 else (UI.YELLOW if s <= 60 else UI.ORANGE)
	var parts: Array = [["PRACTICE  %d:%02d" % [s / 60, s % 60], bg, UI.INK if bg == UI.YELLOW else Color.WHITE],
		["READY %d/%d" % [r.size(), int(p.get("n", 0))], UI.GREEN if i_ready else Color(0.08, 0.06, 0.14, 0.85), UI.CREAM]]
	var sig := str(parts)
	if sig != _prow_sig:
		_prow_sig = sig
		for c in _prow.get_children():
			_prow.remove_child(c)
			c.queue_free()
		for q in parts:
			_prow.add_child(_chip(q[0], q[1], q[2], 20))
	var keys: Array = ["{vote} " + ("Unready" if i_ready else "Ready"), "{scores} How to play"]
	if Net.i_am_host() and go < 0:
		keys.append("{menu} Start match / yard")   # (pause menu: Start match, Back to the yard)
	elif not Net.i_am_host():
		keys.append("{menu} Back to the yard")
	var ks := " · ".join(PackedStringArray(keys)) + ("|pad" if Controls.using_pad else "")
	if ks != _pkeys_sig and hud != null:
		_pkeys_sig = ks
		hud.fill_chips(_pkeys, hud.fill_prompt(ks.get_slice("|", 0)), 17)
	var was := _go_box.visible
	_go_box.visible = go >= 0
	if go >= 0:
		var txt := str(maxi(go, 1))
		if txt != _go_n.text or not was:
			_go_n.text = txt
			Audio.ui("click")


# ------------------------------------------------------------------ map vote

## Client: A/D, arrows or the left stick move my map vote (the server keeps it: pregame.gd ask "map_step").
var _lab_t := 0.0


func _process(dt: float) -> void:
	if Net.lab == "pregame_practice_client" and visible:   # (scripts/practice_lab.gd: a real client readies up)
		preload("res://scripts/practice_lab.gd").client_tick(self, dt)
	if not visible or not _maps_on or hud == null or hud.blocking():
		return
	if Net.lab == "pregame_map_client":   # (scripts/map_vote_lab.gd: a real client presses D twice)
		_lab_t += dt
		preload("res://scripts/map_vote_lab.gd").client_tick(_lab_t)
	var d := 0
	if Input.is_action_just_pressed("move_left"):
		d = -1
	elif Input.is_action_just_pressed("move_right"):
		d = 1
	if d != 0:
		var g = get_node_or_null("/root/Main/Game")
		if g != null:
			g.pregame_local("map_step:%d" % d)
			Audio.ui("click")


func _pic(path: String) -> Texture2D:
	if _pics.has(path):
		return _pics[path]
	var t: Texture2D = null
	if ResourceLoader.exists(path):
		t = load(path) as Texture2D
	if t == null:
		var im := Image.create(16, 9, false, Image.FORMAT_RGB8)
		im.fill(UI.BLUE.darkened(0.3))
		t = ImageTexture.create_from_image(im)
	_pics[path] = t
	return t


func _show_maps(mv: Dictionary, me: int, host: bool) -> void:
	var cs: Array = mv.get("c", [])
	var sig := str(cs.map(func(c): return [c.id, c.ok]))
	if sig != _maps_sig:
		_maps_sig = sig
		_map_cards.clear()
		for c in _maps.get_children():
			_maps.remove_child(c)
			c.queue_free()
		for c in cs:
			_map_cards[c.id] = _card(str(c.id), str(c.name), _pic(str(c.pic)), "%d-%d" % [int(c.lo), int(c.hi)], bool(c.ok))
		_map_cards["random"] = _card("random", "RANDOM", null, "", true)
	var votes: Dictionary = mv.get("v", {})
	var n: Dictionary = mv.get("n", {})
	var mine := str(votes.get(me, votes.get(str(me), "")))
	var lead := str(mv.get("lead", ""))
	_show_clip(cs, mine if mine != "" else lead)
	var lock := str(mv.get("lock", ""))
	for id in _map_cards:
		var k: Dictionary = _map_cards[id]
		var cnt := int(n.get(id, 0))
		k.count.get_parent().visible = cnt > 0
		k.count.text = str(cnt)
		var lit: bool = id == lead
		k.tag.visible = lit
		k.tag.get_child(0).text = "HOST" if lock != "" else ("NOW" if id == str(mv.get("cur", "")) and n.is_empty() else "WINNING")
		var frame := UI.YELLOW if id == mine else (UI.GREEN if lit else UI.INK)
		(k.panel as PanelContainer).add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.88), 10, 4 if id == mine or lit else 2, 3, frame), 4, 4))


## The preview over the row: card `id`'s clip (a cup: its tracks in turn, named underneath).
func _show_clip(cs: Array, id: String) -> void:
	if id == _clip_sel:
		return
	_clip_sel = id
	var mode_id := ""
	var levels: Array = []
	var names: Array = []
	for c in cs:
		if not (c as Dictionary).has("clip"):
			continue
		mode_id = str(c.clip[0])
		if c.id == id or id == "random":
			levels += c.clip[1]
			if c.id == id:
				names = c.get("tracks", [])
	for ch in _clip_names.get_children():
		_clip_names.remove_child(ch)
		ch.queue_free()
	for t in names:
		_clip_names.add_child(_chip(str(t), Color(0.08, 0.06, 0.14, 0.85), UI.CREAM, 13))
	_clip_box.visible = mode_id != "" and not levels.is_empty()
	if _clip_box.visible:
		_clip.show_levels(mode_id, levels)
	_clip_lit(_clip.current_index())


func _clip_lit(i: int) -> void:
	var k := 0
	for ch in _clip_names.get_children():
		var on := k == i
		(ch as PanelContainer).add_theme_stylebox_override("panel", UI._pad(UI.box(UI.YELLOW if on else Color(0.08, 0.06, 0.14, 0.85), 10, 3, 4), 14, 3))
		(ch.get_child(0) as Label).add_theme_color_override("font_color", UI.INK if on else UI.CREAM)
		k += 1


func _card(id: String, title: String, pic: Texture2D, range_txt: String, ok: bool) -> Dictionary:
	var p := PanelContainer.new()
	p.mouse_filter = Control.MOUSE_FILTER_IGNORE
	p.modulate = Color(1, 1, 1, 1) if ok else Color(0.55, 0.55, 0.55, 0.7)
	_maps.add_child(p)
	var v := VBoxContainer.new()
	v.mouse_filter = Control.MOUSE_FILTER_IGNORE
	v.add_theme_constant_override("separation", 2)
	p.add_child(v)
	var img := Control.new()
	img.mouse_filter = Control.MOUSE_FILTER_IGNORE
	img.custom_minimum_size = CARD
	img.clip_contents = true
	v.add_child(img)
	if pic != null:
		var tr := TextureRect.new()
		tr.mouse_filter = Control.MOUSE_FILTER_IGNORE
		tr.texture = pic
		tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
		tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
		tr.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		img.add_child(tr)
	else:
		var bg := ColorRect.new()
		bg.mouse_filter = Control.MOUSE_FILTER_IGNORE
		bg.color = UI.YELLOW
		bg.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		img.add_child(bg)
		var q := _big_label(64)
		q.text = "?"
		q.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
		q.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
		img.add_child(q)
	# the vote count (top right) and the WINNING / HOST tag (top left)
	var cnt := _chip("0", UI.YELLOW, UI.INK, 18)
	cnt.position = Vector2(CARD.x - 34, 3)
	img.add_child(cnt)
	var tag := _chip("WINNING", UI.GREEN, Color.WHITE, 13)
	tag.position = Vector2(3, 3)
	img.add_child(tag)
	if range_txt != "":
		var rc := _chip(range_txt, Color(0.08, 0.06, 0.14, 0.85), UI.CREAM, 12)
		rc.position = Vector2(3, CARD.y - 26)
		img.add_child(rc)
	var l := Label.new()
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.text = title
	l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	l.custom_minimum_size.x = CARD.x
	l.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	l.clip_text = true
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", 13)
	l.add_theme_color_override("font_color", UI.CREAM)
	v.add_child(l)
	return {"panel": p, "count": cnt.get_child(0), "tag": tag}
