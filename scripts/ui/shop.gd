extends Control
## The mirror booth: pick your character and spend Smuckbucks on hats, face stuff and back things.
## Click something you don't own to try it on (only on your screen), then Buy. Click something you
## own to wear it, or click it again to take it off. LB / RB switch tabs on a controller.
## The server checks every purchase (Net.shop_do); your coins live on the server (scripts/wallet.gd).

const UI = preload("res://scripts/ui/theme.gd")
const Audio = preload("res://scripts/audio.gd")
const Looks = preload("res://scripts/looks.gd")
const Cosmetics = preload("res://scripts/cosmetics.gd")
const Controls = preload("res://scripts/controls.gd")

const TABS := [["body", "Body"], ["head", "Hats"], ["face", "Face"], ["back", "Back"]]

var tab := "body"
var preview := ""          # item being tried on (not owned)
var on_look: Callable      # hud: choose character look i
var picked := ""           # the look last clicked here (a client's body only changes when the server's respawn arrives)
var _coins: Label
var _msg: Label
var _grid: GridContainer
var _scroll: ScrollContainer
var _filled_tab := ""
var _tabs := {}
var _buy: Button
var _panel: PanelContainer


func _ready() -> void:
	set_anchors_and_offsets_preset(PRESET_FULL_RECT)
	mouse_filter = MOUSE_FILTER_IGNORE
	theme = UI.make()
	_panel = PanelContainer.new()
	_panel.add_theme_stylebox_override("panel", UI.box(UI.CREAM, 18, 4, 8))
	_panel.anchor_left = 1.0
	_panel.anchor_right = 1.0
	_panel.anchor_top = 0.0
	_panel.anchor_bottom = 1.0
	_panel.offset_left = -560
	_panel.offset_right = -24
	_panel.offset_top = 24
	_panel.offset_bottom = -24
	add_child(_panel)
	var m := MarginContainer.new()
	for side in ["left", "right", "top", "bottom"]:
		m.add_theme_constant_override("margin_" + side, 16)
	_panel.add_child(m)
	var v := VBoxContainer.new()
	v.add_theme_constant_override("separation", 10)
	m.add_child(v)

	var head := HBoxContainer.new()
	v.add_child(head)
	var t := _label("THE MIRROR", 30, UI.INK)
	t.size_flags_horizontal = SIZE_EXPAND_FILL
	head.add_child(t)
	_coins = _label("", 26, UI.GREEN.darkened(0.25))
	head.add_child(_coins)

	var tabs := HBoxContainer.new()
	tabs.add_theme_constant_override("separation", 6)
	v.add_child(tabs)
	for tb in TABS:
		var b := Button.new()
		b.text = tb[1]
		b.focus_mode = FOCUS_NONE
		b.size_flags_horizontal = SIZE_EXPAND_FILL
		b.pressed.connect(set_tab.bind(tb[0]))
		tabs.add_child(b)
		_tabs[tb[0]] = b

	_msg = _label("", 15, UI.MUTED)
	_msg.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	v.add_child(_msg)

	var sc := ScrollContainer.new()
	_scroll = sc
	sc.size_flags_vertical = SIZE_EXPAND_FILL
	sc.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	sc.follow_focus = true
	v.add_child(sc)
	_grid = GridContainer.new()
	_grid.columns = 3
	_grid.size_flags_horizontal = SIZE_EXPAND_FILL
	_grid.add_theme_constant_override("h_separation", 8)
	_grid.add_theme_constant_override("v_separation", 8)
	sc.add_child(_grid)

	_buy = Button.new()
	_buy.custom_minimum_size = Vector2(0, 52)
	_buy.pressed.connect(_on_buy)
	v.add_child(_buy)
	var foot := HBoxContainer.new()
	v.add_child(foot)
	var hint := _label("Earn Smuckbucks by playing: +10 a game, +30 a win,\n+15 an award, +20 a shame award.", 12, UI.MUTED)
	hint.size_flags_horizontal = SIZE_EXPAND_FILL
	foot.add_child(hint)
	var done := Button.new()
	done.text = "Done"
	UI.paint(done, UI.INK, UI.CREAM, 18)
	done.pressed.connect(func(): get_parent().get_parent()._close_picker())
	foot.add_child(done)
	Net.wallet_changed.connect(_on_wallet)


func _label(text: String, size: int, color: Color) -> Label:
	var l := Label.new()
	l.text = text
	l.add_theme_font_override("font", UI.bold())
	l.add_theme_font_size_override("font_size", size)
	l.add_theme_color_override("font_color", color)
	return l


func _welcome() -> String:
	return "Try things on for free, buy what you like." + ("  LB / RB: tabs, A: pick, X: done." if Controls.using_pad else "")


var _pad_shown := false


func _process(_dt: float) -> void:
	if visible and Controls.using_pad != _pad_shown:
		_pad_shown = Controls.using_pad
		if _msg.text.begins_with("Try things on"):
			_msg.text = _welcome()


func open() -> void:
	_pad_shown = Controls.using_pad
	preview = ""
	picked = ""
	_msg.text = _welcome()
	set_tab(tab)
	for a in OS.get_cmdline_user_args():   # screenshots: --shop-tab=head --shop-try=strawhat
		if a.begins_with("--shop-tab="):
			set_tab(a.get_slice("=", 1))
		elif a.begins_with("--shop-try="):
			_on_item.call_deferred(a.get_slice("=", 1))


func set_tab(t: String) -> void:
	tab = t
	if preview != "" and Cosmetics.slot_of(preview) != t:
		_set_preview("")
	for k in _tabs:
		UI.paint(_tabs[k], UI.YELLOW if k == t else UI.PAPER, UI.INK, 17)
	_fill()


func tab_step(d: int) -> void:
	var i := 0
	for j in TABS.size():
		if TABS[j][0] == tab:
			i = j
	set_tab(TABS[posmod(i + d, TABS.size())][0])
	Audio.ui("click")


func _me():
	var g = get_node_or_null("/root/Main/Game")
	return g.players_by_peer.get(Net.my_id()) if g else null


func _wallet() -> Dictionary:
	return Net.my_wallet if not Net.my_wallet.is_empty() else {"coins": 0, "owned": [], "outfit": {}}


func _fill() -> void:
	var keep: int = _scroll.scroll_vertical
	for c in _grid.get_children():
		# Out of the grid now, not at the end of the frame: a grid holding the old buttons and the new
		# ones is twice as tall, so focusing the new pick scrolled the list away from under the cursor
		# (the Hats list jumped to the bottom after every click; v0.25.1).
		_grid.remove_child(c)
		c.queue_free()
	var w := _wallet()
	_coins.text = "$%d" % int(w.coins)
	var first: Button = null
	if tab == "body":
		# Highlight what you just clicked, not the body you have this frame: on a client that's still
		# the old look until the server's respawn arrives (the panel lit the previous pick: v0.25.1 bug).
		var me = _me()
		var cur: String = picked if Looks.valid(picked) else (Looks.resolve(str(me.look), me.pname) if me != null else "")
		for i in Looks.LIST.size():
			var b := _button(Looks.LIST[i][1], "FREE", UI.YELLOW if Looks.LIST[i][0] == cur else UI.PAPER)
			b.pressed.connect(func():
				picked = Looks.LIST[i][0]
				if on_look.is_valid():
					on_look.call(i)
				_fill.call_deferred())
			if first == null or Looks.LIST[i][0] == cur:
				first = b   # (focus stays on your pick: a pad's A doesn't jump back to the first look)
	else:
		var worn := str(w.outfit.get(tab, ""))
		var none := _button("Nothing", "take it off", UI.YELLOW if worn == "" and preview == "" else UI.PAPER)
		none.pressed.connect(func():
			_set_preview("")
			Net.shop_request_wear(tab, ""))
		first = none
		for id in Cosmetics.in_slot(tab):
			var owned: bool = w.owned.has(id)
			var prize := Cosmetics.currency(id) == "chips"   # casino prize counter items: bought with chips there
			var sub := "WEARING" if worn == id else ("OWNED" if owned else ("Prize counter only" if prize else "$%d" % Cosmetics.price(id)))
			var bg := UI.YELLOW if worn == id else (UI.ORANGE.lightened(0.4) if id == preview else (UI.GREEN.lightened(0.55) if owned else UI.PAPER))
			var b := _button(Cosmetics.ITEMS[id].name, sub, bg)
			if not owned and (prize or int(w.coins) < Cosmetics.price(id)):
				b.modulate = Color(1, 1, 1, 0.7)
			b.pressed.connect(_on_item.bind(id))
			if id == worn or id == preview:
				first = b
	_update_buy()
	# Same tab: the list stays where you scrolled it (a new tab starts at the top).
	_scroll.set_deferred("scroll_vertical", keep if tab == _filled_tab else 0)
	_filled_tab = tab
	if first != null:
		first.grab_focus.call_deferred()


func _button(title: String, sub: String, bg: Color) -> Button:
	var b := Button.new()
	b.text = "%s\n%s" % [title, sub]
	b.custom_minimum_size = Vector2(160, 64)
	b.size_flags_horizontal = SIZE_EXPAND_FILL
	UI.paint(b, bg, UI.INK, 15)
	_grid.add_child(b)
	return b


func _on_item(id: String) -> void:
	Audio.ui("click")
	var w := _wallet()
	if w.owned.has(id):
		_set_preview("")
		var worn := str(w.outfit.get(tab, ""))
		Net.shop_request_wear(tab, "" if worn == id else id)
		_msg.text = ("Took off the %s." if worn == id else "Wearing the %s.") % Cosmetics.ITEMS[id].name
	else:
		_set_preview(id if preview != id else "")
		_msg.text = "Trying on the %s (only you can see it until you buy it)." % Cosmetics.ITEMS[id].name if preview != "" else ""
	_fill()


func _set_preview(id: String) -> void:
	preview = id
	var me = _me()
	if me == null or not is_instance_valid(me) or not me.has_method("redress"):
		return
	var outfit: Dictionary = me.outfit.duplicate()
	if id != "":
		outfit[Cosmetics.slot_of(id)] = id
	me.redress(outfit)


func _update_buy() -> void:
	var w := _wallet()
	if preview == "":
		_buy.visible = false
		return
	_buy.visible = true
	var p := Cosmetics.price(preview)
	var short := p - int(w.coins)
	if Cosmetics.currency(preview) == "chips":
		_buy.text = "%s: win it at the casino prize counter (%d chips)" % [Cosmetics.ITEMS[preview].name, p]
		_buy.disabled = true
		UI.paint(_buy, UI.PAPER, UI.MUTED, 18)
		return
	_buy.text = ("Buy the %s for $%d" % [Cosmetics.ITEMS[preview].name, p]) if short <= 0 else ("%s: $%d. You need $%d more." % [Cosmetics.ITEMS[preview].name, p, short])
	_buy.disabled = short > 0
	UI.paint(_buy, UI.GREEN if short <= 0 else UI.PAPER, UI.CREAM if short <= 0 else UI.MUTED, 18)


func _on_buy() -> void:
	if preview == "":
		return
	Net.shop_request_buy(preview)
	Audio.ui("click")


func _on_wallet(_earned: int, msg: String) -> void:
	if not is_visible_in_tree():
		return
	if msg != "":
		_msg.text = msg
	elif preview != "" and _wallet().owned.has(preview):
		_msg.text = "Bought the %s! Looking good." % Cosmetics.ITEMS[preview].name
		Audio.ui("jingle")
		preview = ""
	_fill()


## Closing the mirror: back to what you're really wearing.
func closed() -> void:
	if preview != "":
		_set_preview("")
