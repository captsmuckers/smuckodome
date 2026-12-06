extends CanvasLayer
## Cup standings between races (kart_race.gd _c_standings): a board in the middle of the screen, no sentences:
## the cup and race, a row per racer (place, name, + points this race, total), yours highlighted, and the next
## track's clip (scripts/ui/level_clip.gd) with its name. Lives under the mode node, so it goes with the reload.

const UI = preload("res://scripts/ui/theme.gd")
const LevelClip = preload("res://scripts/ui/level_clip.gd")


func show_board(d: Dictionary, me: int) -> void:
	layer = 5
	var root := CenterContainer.new()
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(root)
	var panel := PanelContainer.new()
	panel.add_theme_stylebox_override("panel", UI._pad(UI.box(Color(0.08, 0.06, 0.14, 0.9), 14, 3, 4, UI.YELLOW), 18, 12))
	root.add_child(panel)
	var hb := HBoxContainer.new()
	hb.add_theme_constant_override("separation", 22)
	panel.add_child(hb)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 3)
	hb.add_child(v)
	v.add_child(_lbl("%s  ·  RACE %d/4" % [str(d.get("cup", "")), int(d.get("race", 1))], 26, UI.YELLOW))
	v.add_child(_lbl(str(d.get("track", "")), 16, UI.CREAM))
	var grid := GridContainer.new()
	grid.columns = 4
	grid.add_theme_constant_override("h_separation", 18)
	grid.add_theme_constant_override("v_separation", 2)
	v.add_child(grid)
	var rows: Array = d.get("rows", [])
	for i in rows.size():
		var r: Dictionary = rows[i]
		var mine := int(r.pid) == me
		var c := UI.YELLOW if mine else (Color(0.75, 0.75, 0.8) if bool(r.cpu) else UI.CREAM)
		grid.add_child(_lbl("%d" % (i + 1), 20, c))
		grid.add_child(_lbl(str(r.name), 20, c, HORIZONTAL_ALIGNMENT_LEFT))
		grid.add_child(_lbl("+%d" % int(r.got), 18, UI.GREEN))
		grid.add_child(_lbl("%d" % int(r.pts), 22, c))
	var nxt := str(d.get("next", ""))
	if nxt != "":
		var nv := VBoxContainer.new()
		nv.add_theme_constant_override("separation", 4)
		hb.add_child(nv)
		nv.add_child(_lbl("NEXT", 18, UI.YELLOW))
		var clip = LevelClip.new()
		clip.custom_minimum_size = Vector2(320, 180)
		nv.add_child(clip)
		clip.show_level("kart", nxt)
		nv.add_child(_lbl(str(d.get("next_title", "")), 18, UI.CREAM))


func _lbl(t: String, size: int, c: Color, align := HORIZONTAL_ALIGNMENT_CENTER) -> Label:
	var l := Label.new()
	l.text = t
	l.horizontal_alignment = align
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", c)
	l.add_theme_constant_override("outline_size", 6)
	l.add_theme_color_override("font_outline_color", UI.INK)
	return l
