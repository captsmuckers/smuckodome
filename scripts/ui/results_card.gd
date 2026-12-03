extends Control
## The end-of-match results card (playtest 2026-11-28: "the results screen is a block of text lines and the
## +N Smuckbucks toast draws over it"). Data: scripts/results.gd (the server builds it after paying out).
##   Free-for-all / 1 vs All / Co-op: a podium for the top three (their real characters, animated), everyone
##     else as small cards in a grid below, best first.
##   Teams: two team columns under their colour banners (name, score, WIN), the players as cards.
##   Every card: place, portrait, name, the mode's number (round pips for best-of-3), award chips (gold fame,
##   red shame; hover one for its title and value), the MVP badge, YOU, and the Smuckbucks they were paid,
##   counting up with a coin pop. Your own pay also counts up in the footer: that replaces the toast.
##   Hold Tab for the mode's full results text; hover a card for its numbers.
## The whole card scales down to fit (16 players at 1280x720).

const UI = preload("res://scripts/ui/theme.gd")
const Portrait = preload("res://scripts/ui/portrait.gd")
const Audio = preload("res://scripts/audio.gd")
const ResultsCard = preload("res://scripts/ui/results_card.gd")   # (the inner classes call the helpers below)

const GOLD := Color("ffd23f")
const GOLD_DK := Color("c98a00")
const SHAME := Color("ef476f")
const SHAME_DK := Color("9e1f3f")
const COIN := Color("f5b82e")

var hud                     # the HUD (key names for the Tab chip)
var data := {}
var me := 0                 # my peer id (0 = nobody: early end)
var t := 0.0                # seconds since shown
var shown_rows: Array = []  # (labs) what the cards show: [{"pid", "name", "rank", "pay", "mvp", "awards", "team"}]
var my_pay := -1            # (labs) the footer's number (-1 = not playing: watching)
var _box: VBoxContainer
var _details: PanelContainer
var _details_l: Label
var _cards: Array = []      # every card control (reveal order is their index)
var _coin_done := false


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	visible = false


func clear() -> void:
	visible = false
	data = {}
	shown_rows = []
	my_pay = -1
	for c in get_children():
		remove_child(c)
		c.queue_free()
	_cards = []


func show_data(d: Dictionary, my_pid: int) -> void:
	clear()
	data = d
	me = my_pid
	t = 0.0
	_coin_done = false
	visible = true
	var dim := ColorRect.new()
	dim.color = Color(UI.INK, 0.5)
	dim.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	dim.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(dim)
	_box = VBoxContainer.new()
	_box.add_theme_constant_override("separation", 10)
	_box.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(_box)
	var head := Header.new()
	head.card = self
	_box.add_child(head)
	var rows: Array = d.get("rows", [])
	for r in rows:
		shown_rows.append({"pid": int(r.pid), "name": str(r.name), "rank": int(r.rank), "pay": int(r.pay),
			"mvp": bool(r.mvp), "awards": r.awards.size(), "team": int(r.team), "win": bool(r.win)})
		if int(r.pid) == me:
			my_pay = int(r.pay)
	if str(d.get("kind", "")) == "early":
		var stamp := Stamp.new()
		_box.add_child(stamp)
	elif str(d.get("layout", "")) == "teams":
		_build_teams(rows)
	else:
		_build_ffa(rows)
	var foot := Footer.new()
	foot.card = self
	_box.add_child(foot)
	# Tab: the mode's own results text, for the curious.
	_details = PanelContainer.new()
	_details.add_theme_stylebox_override("panel", UI._pad(UI.box(UI.CREAM, 14, 3, 6), 24, 16))
	_details.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_details_l = Label.new()
	_details_l.text = str(d.get("details", ""))
	_details_l.add_theme_font_size_override("font_size", 17)
	_details_l.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_details.add_child(_details_l)
	_details.visible = false
	add_child(_details)
	# Reveal from last place up, the podium last.
	var order := _cards.duplicate()
	order.reverse()
	var step := minf(0.12, 1.4 / maxf(1.0, order.size()))
	for i in order.size():
		order[i].at = 0.2 + i * step
	_fit()


func _build_ffa(rows: Array) -> void:
	var n := rows.size()
	var pod_n := mini(3, n) if n >= 2 else n
	var pod := HBoxContainer.new()
	pod.alignment = BoxContainer.ALIGNMENT_CENTER
	pod.add_theme_constant_override("separation", 14)
	pod.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_box.add_child(pod)
	var big := n <= 8
	var pod_cards: Array = []
	for i in pod_n:
		var c := PodiumCard.new()
		c.card = self
		c.row = rows[i]
		c.place = i
		c.big = big
		pod_cards.append(c)
	for i in [1, 0, 2]:   # 2nd, 1st, 3rd
		if i < pod_cards.size():
			pod.add_child(pod_cards[i])
	var rest := rows.slice(pod_n)
	if not rest.is_empty():
		var cols := 1 if rest.size() <= 2 else (2 if rest.size() <= 6 else (3 if rest.size() <= 12 else 4))
		if rest.size() > 2 and rest.size() <= 3:
			cols = 3
		var grid := GridContainer.new()
		grid.columns = cols
		grid.add_theme_constant_override("h_separation", 10)
		grid.add_theme_constant_override("v_separation", 8)
		grid.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
		grid.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_box.add_child(grid)
		for r in rest:
			var rc := RowCard.new()
			rc.card = self
			rc.row = r
			rc.w = 300.0 if cols <= 3 else 290.0
			grid.add_child(rc)
			_cards.append(rc)
	# reveal: the rows (best first in _cards) then the podium on top: 3rd, 2nd, 1st last
	var pods := pod_cards.duplicate()
	pods.reverse()
	_cards = pods + _cards


func _build_teams(rows: Array) -> void:
	var h := HBoxContainer.new()
	h.alignment = BoxContainer.ALIGNMENT_CENTER
	h.add_theme_constant_override("separation", 22)
	h.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_box.add_child(h)
	var teams: Array = data.get("teams", [])
	var cols := []
	for tm in teams:
		var col := VBoxContainer.new()
		col.add_theme_constant_override("separation", 6)
		col.mouse_filter = Control.MOUSE_FILTER_IGNORE
		h.add_child(col)
		var b := TeamBanner.new()
		b.card = self
		b.team = tm
		col.add_child(b)
		var mine := rows.filter(func(r): return int(r.team) == int(tm.t))
		var cards := []
		for r in mine:
			var rc := RowCard.new()
			rc.card = self
			rc.row = r
			rc.w = 330.0
			rc.team_rank = cards.size() + 1
			col.add_child(rc)
			cards.append(rc)
		cols.append([b] + cards)
	# Players with no team (a helper): under both, small.
	var loose := rows.filter(func(r): return int(r.team) < 0)
	if not loose.is_empty():
		var g := HBoxContainer.new()
		g.alignment = BoxContainer.ALIGNMENT_CENTER
		g.add_theme_constant_override("separation", 8)
		_box.add_child(g)
		for r in loose:
			var rc := RowCard.new()
			rc.card = self
			rc.row = r
			rc.w = 260.0
			g.add_child(rc)
			_cards.append(rc)
	# reveal row by row, both teams together (cards are revealed in reverse _cards order)
	var seq := []
	var most := 0
	for c in cols:
		most = maxi(most, c.size())
	for i in most:
		for c in cols:
			if i < c.size():
				seq.append(c[i])
	seq.reverse()
	_cards = seq + _cards


## Scale the whole card down until it fits the screen (16 players at 1280x720), and centre it.
func _fit() -> void:
	if _box == null:
		return
	var vs := get_viewport_rect().size
	var ms := _box.get_combined_minimum_size()
	_box.size = ms
	var s := minf(1.0, minf((vs.x - 32.0) / maxf(ms.x, 1.0), (vs.y - 24.0) / maxf(ms.y, 1.0)))
	_box.scale = Vector2(s, s)
	_box.position = ((vs - ms * s) * 0.5).floor()
	if _details != null:
		_details.size = _details.get_combined_minimum_size()
		_details.position = ((vs - _details.size) * 0.5).floor()


func scale_now() -> float:
	return _box.scale.x if _box != null else 1.0


func _process(dt: float) -> void:
	if not visible:
		return
	t += dt
	_fit()
	var tab := Input.is_action_pressed("scores") and get_window().has_focus()
	_details.visible = tab and _details_l.text != ""
	for c in _cards:
		c.queue_redraw()
	if not _coin_done and my_pay > 0 and t > Footer.COUNT_AT + Footer.COUNT_LEN:
		_coin_done = true
		Audio.ui("cash", 0.7)


## A row's pay counting up: 0..pay from `at`+0.35 s over 0.9 s.
static func count(pay: int, since: float) -> int:
	if pay <= 0:
		return maxi(pay, 0)
	return int(round(pay * clampf((since - 0.35) / 0.9, 0.0, 1.0)))


static func key_label(h, action: String, fallback: String) -> String:
	return h.key_of(action) if h != null and h.has_method("key_of") else fallback


# ------------------------------------------------------------------ drawing helpers (on any CanvasItem)

static func text(ci: CanvasItem, at: Vector2, s: String, size: int, col: Color, outline := 0, w := -1.0, align := HORIZONTAL_ALIGNMENT_LEFT) -> void:
	var f := UI.bold()
	if outline > 0:
		ci.draw_string_outline(f, at, s, align, w, size, outline, UI.INK)
	ci.draw_string(f, at, s, align, w, size, col)


static func width(s: String, size: int) -> float:
	return UI.bold().get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size).x


## Cut a name to fit `w` pixels ("Alexandria" -> "Alexand…").
static func fit_text(s: String, size: int, w: float) -> String:
	if width(s, size) <= w:
		return s
	var out := s
	while out.length() > 1 and width(out + "…", size) > w:
		out = out.substr(0, out.length() - 1)
	return out + "…"


static func coin(ci: CanvasItem, c: Vector2, r: float) -> void:
	ci.draw_circle(c + Vector2(1.5, 2), r, Color(0, 0, 0, 0.25))
	ci.draw_circle(c, r, UI.INK)
	ci.draw_circle(c, r - maxf(1.5, r * 0.18), COIN)
	ci.draw_circle(c, r - maxf(3.0, r * 0.4), Color("ffd76a"))
	var fs := int(r * 1.2)
	var ts := UI.bold().get_string_size("$", HORIZONTAL_ALIGNMENT_LEFT, -1, fs)
	ci.draw_string(UI.bold(), c + Vector2(-ts.x * 0.5, fs * 0.36), "$", HORIZONTAL_ALIGNMENT_LEFT, -1, fs, Color("8a5a00"))


static func star(ci: CanvasItem, c: Vector2, r: float, col: Color, ink := true) -> void:
	if r < 1.0:
		return
	var pts := PackedVector2Array()
	for i in 10:
		var a := -PI * 0.5 + i * PI / 5.0
		pts.append(c + Vector2(cos(a), sin(a)) * (r if i % 2 == 0 else r * 0.45))
	if ink:
		var big := PackedVector2Array()
		for p in pts:
			big.append(c + (p - c) * 1.0 + (p - c).normalized() * 2.2)
		ci.draw_colored_polygon(big, UI.INK)
	ci.draw_colored_polygon(pts, col)


## The award icons: fame = a gold star, shame = a red splat face, win = a trophy, mvp = a badge.
static func icon(ci: CanvasItem, kind: String, c: Vector2, r: float) -> void:
	match kind:
		"fame":
			ci.draw_circle(c, r, UI.INK)
			ci.draw_circle(c, r - 2.0, GOLD)
			star(ci, c, r * 0.62, Color.WHITE, false)
		"shame":
			ci.draw_circle(c, r, UI.INK)
			ci.draw_circle(c, r - 2.0, SHAME)
			# a tomato-splat face: X eyes and a wobbly mouth
			var e := r * 0.28
			for sx in [-1.0, 1.0]:
				var ec := c + Vector2(sx * r * 0.36, -r * 0.18)
				ci.draw_line(ec - Vector2(e, e) * 0.6, ec + Vector2(e, e) * 0.6, Color.WHITE, 2.0)
				ci.draw_line(ec + Vector2(-e, e) * 0.6, ec + Vector2(e, -e) * 0.6, Color.WHITE, 2.0)
			ci.draw_arc(c + Vector2(0, r * 0.55), r * 0.32, PI * 1.15, PI * 1.85, 8, Color.WHITE, 2.0)
		"win":
			trophy(ci, c, r)
		"mvp":
			mvp_badge(ci, c, r)


static func trophy(ci: CanvasItem, c: Vector2, r: float) -> void:
	var cup := PackedVector2Array([c + Vector2(-r * 0.7, -r * 0.8), c + Vector2(r * 0.7, -r * 0.8), c + Vector2(r * 0.45, r * 0.1), c + Vector2(-r * 0.45, r * 0.1)])
	ci.draw_arc(c + Vector2(-r * 0.68, -r * 0.4), r * 0.32, PI * 0.5, PI * 1.5, 10, UI.INK, 5.0)
	ci.draw_arc(c + Vector2(r * 0.68, -r * 0.4), r * 0.32, -PI * 0.5, PI * 0.5, 10, UI.INK, 5.0)
	ci.draw_arc(c + Vector2(-r * 0.68, -r * 0.4), r * 0.32, PI * 0.5, PI * 1.5, 10, GOLD, 2.5)
	ci.draw_arc(c + Vector2(r * 0.68, -r * 0.4), r * 0.32, -PI * 0.5, PI * 0.5, 10, GOLD, 2.5)
	var grown := PackedVector2Array()
	for p in cup:
		grown.append(c + (p - c) * 1.12)
	ci.draw_colored_polygon(grown, UI.INK)
	ci.draw_colored_polygon(cup, GOLD)
	ci.draw_rect(Rect2(c + Vector2(-r * 0.14, r * 0.05), Vector2(r * 0.28, r * 0.45)), UI.INK)
	ci.draw_rect(Rect2(c + Vector2(-r * 0.55, r * 0.5), Vector2(r * 1.1, r * 0.34)), UI.INK)
	ci.draw_rect(Rect2(c + Vector2(-r * 0.45, r * 0.56), Vector2(r * 0.9, r * 0.22)), GOLD_DK)


static func mvp_badge(ci: CanvasItem, c: Vector2, r: float) -> void:
	# two ribbon tails, a gold rosette, MVP
	for sx in [-1.0, 1.0]:
		var tail := PackedVector2Array([c + Vector2(sx * r * 0.15, r * 0.2), c + Vector2(sx * r * 0.7, r * 0.3), c + Vector2(sx * r * 0.55, r * 1.25), c + Vector2(sx * r * 0.35, r * 1.0), c + Vector2(sx * r * 0.1, r * 1.2)])
		ci.draw_colored_polygon(tail, UI.INK)
		var inner := PackedVector2Array()
		for p in tail:
			inner.append(p + (c + Vector2(sx * r * 0.38, r * 0.7) - p) * 0.22)
		ci.draw_colored_polygon(inner, UI.BLUE)
	var pts := PackedVector2Array()
	for i in 16:
		var a := i * TAU / 16.0
		pts.append(c + Vector2(cos(a), sin(a)) * (r if i % 2 == 0 else r * 0.84))
	var ink := PackedVector2Array()
	for p in pts:
		ink.append(c + (p - c) * 1.12)
	ci.draw_colored_polygon(ink, UI.INK)
	ci.draw_colored_polygon(pts, GOLD)
	ci.draw_circle(c, r * 0.66, Color("fff1b0"))
	var fs := int(r * 0.62)
	var ts := UI.bold().get_string_size("MVP", HORIZONTAL_ALIGNMENT_LEFT, -1, fs)
	ci.draw_string(UI.bold(), c + Vector2(-ts.x * 0.5, fs * 0.36), "MVP", HORIZONTAL_ALIGNMENT_LEFT, -1, fs, UI.INK)


## An award chip with its title: [icon TITLE]. Returns its rect. compact = the icon only.
static func chip(ci: CanvasItem, at: Vector2, a: Array, size: int, compact: bool) -> Rect2:
	var kind := str(a[1])
	var h := size + 10.0
	var r := h * 0.5 - 1.0
	if compact:
		var rc := Rect2(at, Vector2(h, h))
		icon(ci, kind, at + Vector2(h, h) * 0.5, r)
		return rc
	var title := fit_text(str(a[0]).to_upper(), size, 150.0)
	var w := width(title, size) + h + 10.0
	var rect := Rect2(at, Vector2(w, h))
	var bg := Color("fff3c4") if kind == "fame" else Color("ffd9e1")
	ci.draw_style_box(UI.box(bg, int(h * 0.5), 2, 0, GOLD_DK if kind == "fame" else SHAME_DK), rect)
	icon(ci, kind, at + Vector2(h * 0.5, h * 0.5), r - 1.0)
	text(ci, at + Vector2(h + 2.0, h * 0.5 + size * 0.36), title, size, GOLD_DK.darkened(0.35) if kind == "fame" else SHAME_DK)
	return rect


## Round pips for best-of-3 ("ROUNDS"): won rounds filled gold, out of 3 (or more after sudden death).
static func pips(ci: CanvasItem, at: Vector2, won: int, r: float) -> float:
	var n := maxi(3, won)
	for i in n:
		var c := at + Vector2(r + i * (r * 2.0 + 4.0), r)
		ci.draw_circle(c, r, UI.INK)
		ci.draw_circle(c, r - 2.0, GOLD if i < won else Color(1, 1, 1, 0.75))
	return n * (r * 2.0 + 4.0)


static func val_text(v: float, unit: String) -> String:
	if v < 0.0 or unit == "":
		return ""
	var n := str(int(v)) if is_equal_approx(v, roundf(v)) else "%.1f" % v
	return ("$" + n) if unit == "$" else "%s %s" % [n, unit]


static func ordinal(n: int) -> String:
	if n % 100 >= 11 and n % 100 <= 13:
		return "%dTH" % n
	return "%d%s" % [n, ["TH", "ST", "ND", "RD", "TH", "TH", "TH", "TH", "TH", "TH"][n % 10]]


static func tip_for(row: Dictionary) -> String:
	var parts: Array = [str(row.name)]
	if int(row.secs) > 0:
		parts.append("%d:%02d in play" % [int(row.secs) / 60, int(row.secs) % 60])
	if int(row.total) > 0 or int(row.pts) > 0:
		parts.append("+%d party pts (%d total)" % [int(row.pts), int(row.total)])
	if bool(row.mvp):
		parts.append("MVP +%d" % int(row.mvp_pay))
	return "\n".join(PackedStringArray(parts))


static func tip_award(a: Array) -> String:
	var d := str(a[2]) if a.size() > 2 else ""
	return str(a[0]) + ("\n" + d if d != "" else "") + ("\n(shame)" if str(a[1]) == "shame" else "")


# ------------------------------------------------------------------ the pieces

## Revealing card base: pops in at `at` seconds, then counts its Smuckbucks.
class Piece extends Control:
	var card
	var row := {}
	var at := 0.0
	var _tips: Array = []   # [[Rect2, text]]
	var _tex: Texture2D = null

	func since() -> float:
		return card.t - at if card != null else 99.0

	func pop() -> float:
		var s := since()
		if s <= 0.0:
			return 0.0
		var k := clampf(s / 0.28, 0.0, 1.0)
		return k + sin(k * PI) * 0.1

	func _get_tooltip(p: Vector2) -> String:
		for tp in _tips:
			if (tp[0] as Rect2).has_point(p):
				return str(tp[1])
		return ResultsCard.tip_for(row) if not row.is_empty() else ""

	func is_me() -> bool:
		return card != null and not row.is_empty() and int(row.pid) == int(card.me)

	func pay_box(at_right: Vector2, size: int) -> void:
		# "+N" with a coin, counting up after the reveal; a coin bounce when it lands. -1 = no wallet: nothing.
		var pay := int(row.pay)
		if pay < 0:
			return
		var n := ResultsCard.count(pay, since())
		var land := since() - 1.25
		var bounce := sin(clampf(land / 0.3, 0.0, 1.0) * PI) * 5.0 if land > 0.0 else 0.0
		var s := "+%d" % n
		var w := ResultsCard.width(s, size)
		var r := size * 0.55
		var cc := at_right + Vector2(-w - r - 6.0, -size * 0.36 - bounce)
		ResultsCard.coin(self, cc, r)
		ResultsCard.text(self, at_right + Vector2(-w, 0), s, size, UI.INK if n < pay else Color("7a5200"))
		if land > 0.0 and land < 0.6:
			# sparkle
			for i in 5:
				var a := i * TAU / 5.0 + land * 3.0
				ResultsCard.star(self, cc + Vector2(cos(a), sin(a)) * (r + 6.0 + land * 22.0), 3.5 * (1.0 - land / 0.6), GOLD, false)


## A placed player under the podium: a card on a pedestal block.
class PodiumCard extends Piece:
	var place := 0
	var big := true
	const PED := [66.0, 44.0, 28.0]
	const MEDAL := [Color("ffd23f"), Color("d9dde6"), Color("e3a36b")]

	func _ready() -> void:
		mouse_filter = Control.MOUSE_FILTER_PASS
		var w := (196.0 if place == 0 else 172.0) * (1.0 if big else 0.86)
		var ph := w * 0.74
		custom_minimum_size = Vector2(w, 24.0 + ph + 118.0 + PED[place])
		size_flags_vertical = Control.SIZE_SHRINK_END
		var anim := "emote-yes" if bool(row.win) and place == 0 else "idle"
		_tex = Portrait.make(self, str(row.look), row.outfit, row.tcol if int(row.team) >= 0 else null,
			Vector2i(int(w * 1.4), int(ph * 1.4)), "body", anim, true)

	func _draw() -> void:
		var k := pop()
		if k <= 0.0:
			return
		var w := size.x
		var ped: float = PED[place]
		var rise := (1.0 - clampf(k, 0.0, 1.0)) * 60.0
		draw_set_transform(Vector2(0, rise), 0.0, Vector2.ONE)
		var ph := w * 0.74
		var top := 24.0
		# pedestal block with its place
		var pr := Rect2(Vector2(6, size.y - ped), Vector2(w - 12, ped))
		draw_style_box(UI.box(MEDAL[place], 8, 3, 4), pr)
		ResultsCard.text(self, Vector2(6, size.y - ped * 0.5 + 13), ResultsCard.ordinal(int(row.rank)), 30 if place == 0 else 26, Color.WHITE, 6, w - 12, HORIZONTAL_ALIGNMENT_CENTER)
		# the card
		var cr := Rect2(Vector2(0, top), Vector2(w, size.y - ped - top - 4))
		var bg := UI.CREAM if not is_me() else Color("fff1b0")
		draw_style_box(UI.box(bg, 16, 4 if is_me() else 3, 5, UI.ORANGE if is_me() else UI.INK), cr)
		if int(row.team) >= 0:
			draw_rect(Rect2(cr.position + Vector2(10, 6), Vector2(w - 20, 5)), row.tcol)
		# the portrait on a coloured disc
		var pc := Vector2(w * 0.5, top + ph * 0.52)
		draw_circle(pc, ph * 0.42, Color(row.color, 0.35))
		if _tex != null:
			draw_texture_rect(_tex, Rect2(Vector2(0, top - 8), Vector2(w, ph)), false)
		else:
			ResultsCard.text(self, pc + Vector2(-40, 18), str(row.name).left(1).to_upper(), 52, row.color, 8, 80, HORIZONTAL_ALIGNMENT_CENTER)
		# crown / trophy for the winner
		if bool(row.win):
			ResultsCard.trophy(self, Vector2(26, top + 4), 16.0)
		if bool(row.mvp):
			ResultsCard.mvp_badge(self, Vector2(w - 28, top + 8), 20.0)
			_tip(Rect2(Vector2(w - 50, top - 12), Vector2(44, 44)), "MVP  +%d" % int(row.mvp_pay))
		if is_me():
			var yr := Rect2(Vector2(w * 0.5 - 26, top - 12), Vector2(52, 22))
			draw_style_box(UI.box(UI.ORANGE, 8, 2, 0), yr)
			ResultsCard.text(self, Vector2(yr.position.x, top + 4), "YOU", 15, Color.WHITE, 0, 52, HORIZONTAL_ALIGNMENT_CENTER)
		# name + number
		var y := top + ph + 6.0
		var nm := ResultsCard.fit_text(str(row.name), 22 if place == 0 else 19, w - 16)
		ResultsCard.text(self, Vector2(0, y + 16), nm, 22 if place == 0 else 19, UI.INK, 0, w, HORIZONTAL_ALIGNMENT_CENTER)
		y += 22.0
		var unit := str(card.data.get("unit", ""))
		if unit == "ROUNDS":
			var pw := maxi(3, int(row.val)) * 18.0 - 4.0
			ResultsCard.pips(self, Vector2((w - pw) * 0.5, y + 2), maxi(0, int(row.val)), 7.0)
		else:
			ResultsCard.text(self, Vector2(0, y + 15), ResultsCard.val_text(float(row.val), unit), 15, UI.MUTED, 0, w, HORIZONTAL_ALIGNMENT_CENTER)
		y += 22.0
		_chips(y, w)
		pay_box(Vector2(w * 0.5 + 34, cr.end.y - 10), 22)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)

	func _chips(y: float, w: float) -> void:
		_tips = _tips.filter(func(tp): return str(tp[1]).begins_with("MVP"))
		var aw: Array = row.awards
		if aw.is_empty():
			return
		# one chip with its title if it fits; the rest as icons
		var first: Array = aw[0]
		var title_w := ResultsCard.width(ResultsCard.fit_text(str(first[0]).to_upper(), 12, 150.0), 12) + 32.0
		var icons := aw.size() - 1
		var total := title_w + icons * 24.0
		var x := (w - total) * 0.5
		if total > w - 12:
			x = (w - aw.size() * 24.0) * 0.5
			for a in aw:
				_tip(ResultsCard.chip(self, Vector2(x, y), a, 12, true), ResultsCard.tip_award(a))
				x += 24.0
			return
		_tip(ResultsCard.chip(self, Vector2(x, y), first, 12, false), ResultsCard.tip_award(first))
		x += title_w + 2.0
		for i in range(1, aw.size()):
			_tip(ResultsCard.chip(self, Vector2(x, y), aw[i], 12, true), ResultsCard.tip_award(aw[i]))
			x += 24.0

	func _tip(r: Rect2, s: String) -> void:
		_tips.append([r, s])


## A small player card: place, portrait, name, number, award icons, MVP, pay.
class RowCard extends Piece:
	var w := 300.0
	var team_rank := 0
	const H := 62.0

	func _ready() -> void:
		mouse_filter = Control.MOUSE_FILTER_PASS
		custom_minimum_size = Vector2(w, H)
		_tex = Portrait.make(self, str(row.look), row.outfit, row.tcol if int(row.team) >= 0 else null, Vector2i(96, 96), "head", "idle", false)

	func _draw() -> void:
		var k := pop()
		if k <= 0.0:
			return
		_tips = []
		var slide := (1.0 - clampf(k, 0.0, 1.0)) * 24.0
		draw_set_transform(Vector2(slide, 0), 0.0, Vector2.ONE)
		var r := Rect2(Vector2.ZERO, Vector2(w, H))
		var bg := UI.CREAM if not is_me() else Color("fff1b0")
		if bool(row.win) and int(row.team) >= 0:
			bg = bg.lerp(Color(row.tcol, 1.0), 0.12)
		draw_style_box(UI.box(bg, 12, 4 if is_me() else 3, 4, UI.ORANGE if is_me() else UI.INK), r)
		if int(row.team) >= 0:
			draw_rect(Rect2(Vector2(4, 6), Vector2(5, H - 12)), row.tcol)
		# place
		var rank := int(row.rank)
		var rc := Vector2(26, H * 0.5)
		draw_circle(rc, 15, UI.INK)
		draw_circle(rc, 13, Color("d9dde6") if bool(row.win) else Color.WHITE)
		var rs := str(team_rank if team_rank > 0 else rank)
		ResultsCard.text(self, rc + Vector2(-15, 6), rs, 16 if rs.length() < 2 else 13, UI.INK, 0, 30, HORIZONTAL_ALIGNMENT_CENTER)
		# portrait
		var pr := Rect2(Vector2(46, 5), Vector2(H - 10, H - 10))
		draw_style_box(UI.box(Color(row.color, 0.45).lerp(Color.WHITE, 0.3), 10, 2, 0), pr)
		if _tex != null:
			draw_texture_rect(_tex, pr.grow(-2), false)
		else:
			ResultsCard.text(self, pr.position + Vector2(0, pr.size.y * 0.5 + 10), str(row.name).left(1).to_upper(), 28, row.color, 6, pr.size.x, HORIZONTAL_ALIGNMENT_CENTER)
		if bool(row.mvp):
			ResultsCard.mvp_badge(self, pr.position + Vector2(pr.size.x - 4, 8), 12.0)
			_tips.append([Rect2(pr.position + Vector2(pr.size.x - 18, -6), Vector2(28, 30)), "MVP  +%d" % int(row.mvp_pay)])
		if bool(row.win):
			ResultsCard.trophy(self, pr.position + Vector2(8, 8), 8.0)
		# name, number
		var x := pr.end.x + 8.0
		var pay_w := 66.0
		var aw: Array = row.awards
		# line 1: the name
		var nm := ResultsCard.fit_text(str(row.name), 18, w - x - pay_w - 4.0)
		ResultsCard.text(self, Vector2(x, 25), nm, 18, UI.INK)
		# line 2: YOU / BOT, the number (or round pips), the award icons
		var lx := x
		if is_me():
			var yr := Rect2(Vector2(x, 34), Vector2(34, 18))
			draw_style_box(UI.box(UI.ORANGE, 6, 2, 0), yr)
			ResultsCard.text(self, Vector2(x, 48), "YOU", 12, Color.WHITE, 0, 34, HORIZONTAL_ALIGNMENT_CENTER)
			lx += 40.0
		elif bool(row.bot):
			ResultsCard.text(self, Vector2(x, 48), "BOT", 12, UI.MUTED)
			lx += 32.0
		var unit := str(card.data.get("unit", ""))
		if unit == "ROUNDS":
			lx += ResultsCard.pips(self, Vector2(lx, 37), maxi(0, int(row.val)), 6.0) + 4.0
		else:
			var vt := ResultsCard.val_text(float(row.val), unit)
			if vt != "":
				ResultsCard.text(self, Vector2(lx, 49), vt, 13, UI.MUTED)
				lx += ResultsCard.width(vt, 13) + 6.0
		var room := int((w - pay_w - lx) / 21.0)
		var cx := lx
		for i in aw.size():
			var a: Array = aw[i]
			if i == room - 1 and aw.size() > room:
				ResultsCard.text(self, Vector2(cx, 49), "+%d" % (aw.size() - i), 13, UI.MUTED)
				var rest: Array = []
				for j in range(i, aw.size()):
					rest.append(ResultsCard.tip_award(aw[j]))
				_tips.append([Rect2(Vector2(cx, 34), Vector2(22, 20)), "\n\n".join(PackedStringArray(rest))])
				break
			var cr := ResultsCard.chip(self, Vector2(cx, 34), a, 9, true)
			_tips.append([cr.grow(2), ResultsCard.tip_award(a)])
			cx += 21.0
		pay_box(Vector2(w - 10, H * 0.5 + 8), 18)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


## A team's banner: its colour, name, score, and a trophy + WIN for the winners.
class TeamBanner extends Piece:
	var team := {}

	func _ready() -> void:
		custom_minimum_size = Vector2(330, 64)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _draw() -> void:
		var k := pop()
		if k <= 0.0:
			return
		var col: Color = team.color
		var r := Rect2(Vector2.ZERO, size)
		draw_style_box(UI.box(col if bool(team.won) else col.lerp(Color(0.55, 0.55, 0.6), 0.55), 14, 3, 5), r)
		ResultsCard.text(self, Vector2(18, 44), str(team.name), 32, Color.WHITE, 8)
		var x := 18.0 + ResultsCard.width(str(team.name), 32) + 14.0
		if bool(team.won):
			ResultsCard.trophy(self, Vector2(x + 14, 30), 15.0)
			ResultsCard.text(self, Vector2(x + 34, 42), "WIN", 22, GOLD, 6)
		if int(team.score) >= 0:
			var s := str(int(team.score))
			ResultsCard.text(self, Vector2(size.x - 18 - ResultsCard.width(s, 42), 49), s, 42, Color.WHITE, 8)


## The top: the game's name, the big result ribbon, the format and a short sub chip (score, VOTE 3 / 4...).
class Header extends Control:
	var card

	func _ready() -> void:
		custom_minimum_size = Vector2(560, 104)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _draw() -> void:
		var d: Dictionary = card.data
		var w := size.x
		var c := w * 0.5
		var title := str(d.get("title", "")).to_upper()
		var fmt := str(d.get("fmt", "")).to_upper()
		# title + format chip
		var tw := ResultsCard.width(title, 22)
		var fw := ResultsCard.width(fmt, 13) + 18.0 if fmt != "" else 0.0
		var x0 := c - (tw + (fw + 10.0 if fw > 0 else 0.0)) * 0.5
		ResultsCard.text(self, Vector2(x0, 22), title, 22, UI.CREAM, 6)
		if fw > 0.0:
			var fr := Rect2(Vector2(x0 + tw + 10.0, 4), Vector2(fw, 22))
			draw_style_box(UI.box(UI.BLUE if fmt == "TEAMS" else (UI.GREEN if fmt == "CO-OP" else UI.ORANGE), 8, 2, 0), fr)
			ResultsCard.text(self, fr.position + Vector2(0, 16), fmt, 13, Color.WHITE, 0, fw, HORIZONTAL_ALIGNMENT_CENTER)
		# the ribbon
		var head := str(d.get("head", ""))
		var col := GOLD
		if str(d.get("kind", "")) == "early" or head == "GAME OVER":
			col = SHAME
		elif head in ["DRAW", "NO WINNER"]:
			col = Color("b8b3c7")
		elif head == "NAILED IT!":
			col = UI.GREEN
		for tm in d.get("teams", []):
			if bool(tm.won):
				col = tm.color
		var k := clampf(card.t / 0.35, 0.0, 1.0)
		var fs := 50
		var hw := ResultsCard.width(head, fs) + 70.0
		var sx := lerpf(0.3, 1.0, ease(k, 0.3)) + sin(k * PI) * 0.06
		var rr := Rect2(Vector2(c - hw * 0.5, 34), Vector2(hw, 66))
		draw_set_transform(Vector2(c, 67) * (1.0 - sx), 0.0, Vector2(sx, sx))
		# folded tails
		for s in [-1.0, 1.0]:
			var ex: float = c + s * hw * 0.5
			var tail := PackedVector2Array([Vector2(ex - s * 10, 48), Vector2(ex + s * 34, 48), Vector2(ex + s * 22, 74), Vector2(ex + s * 34, 100), Vector2(ex - s * 10, 100)])
			draw_colored_polygon(tail, UI.INK)
			var inner := PackedVector2Array([Vector2(ex - s * 8, 51), Vector2(ex + s * 29, 51), Vector2(ex + s * 18, 74), Vector2(ex + s * 29, 97), Vector2(ex - s * 8, 97)])
			draw_colored_polygon(inner, col.darkened(0.25))
		draw_style_box(UI.box(col, 10, 4, 6), rr)
		ResultsCard.text(self, Vector2(rr.position.x, 84), head, fs, Color.WHITE, 10, hw, HORIZONTAL_ALIGNMENT_CENTER)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
		var sub := str(d.get("sub", ""))
		if sub != "" and k >= 1.0:
			var sw := ResultsCard.width(sub, 18) + 22.0
			var sr := Rect2(Vector2(rr.end.x + 42, 52), Vector2(sw, 30))
			if sr.end.x > w:
				sr.position.x = w - sw
				sr.position.y = 4
			draw_style_box(UI.box(UI.CREAM, 10, 3, 3), sr)
			ResultsCard.text(self, sr.position + Vector2(0, 22), sub, 18, UI.INK, 0, sw, HORIZONTAL_ALIGNMENT_CENTER)

	func _process(_dt: float) -> void:
		queue_redraw()


## Ended early: a NO PAYOUT stamp instead of cards.
class Stamp extends Control:
	func _ready() -> void:
		custom_minimum_size = Vector2(560, 120)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _draw() -> void:
		var r := Rect2(Vector2(size.x * 0.5 - 170, 20), Vector2(340, 80))
		draw_set_transform(r.get_center(), -0.06, Vector2.ONE)
		var rr := Rect2(-r.size * 0.5, r.size)
		draw_style_box(UI.box(Color(1, 1, 1, 0.9), 12, 6, 0, SHAME), rr)
		ResultsCard.text(self, Vector2(rr.position.x, 14), "NO PAYOUT", 42, SHAME, 0, rr.size.x, HORIZONTAL_ALIGNMENT_CENTER)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)


## The bottom: your Smuckbucks counting up (this is the old "+N Smuckbucks" toast), the Tab chip, and the
## time left before the yard.
class Footer extends Control:
	var card
	const COUNT_AT := 1.6
	const COUNT_LEN := 1.1

	func _ready() -> void:
		custom_minimum_size = Vector2(640, 52)
		mouse_filter = Control.MOUSE_FILTER_IGNORE

	func _process(_dt: float) -> void:
		queue_redraw()

	func _draw() -> void:
		var d: Dictionary = card.data
		var early := str(d.get("kind", "")) == "early"
		var x := 0.0
		# you: +N SMUCKBUCKS (or WATCHING)
		if not early:
			var pay: int = card.my_pay
			var box := Rect2(Vector2(0, 2), Vector2(250, 48))
			if pay >= 0:
				draw_style_box(UI.box(UI.CREAM, 14, 3, 4), box)
				var since: float = card.t - COUNT_AT
				var n := int(round(pay * clampf(since / COUNT_LEN, 0.0, 1.0)))
				var land := since - COUNT_LEN
				var bounce := sin(clampf(land / 0.3, 0.0, 1.0) * PI) * 6.0 if land > 0.0 else 0.0
				ResultsCard.coin(self, Vector2(28, 26 - bounce), 15.0)
				ResultsCard.text(self, Vector2(52, 37), "+%d" % n, 28, Color("7a5200") if land > 0.0 else UI.INK)
				ResultsCard.text(self, Vector2(60 + ResultsCard.width("+%d" % n, 28), 34), "SMUCKBUCKS", 12, UI.MUTED)
				if land > 0.0 and land < 0.7:
					for i in 6:
						var a := i * TAU / 6.0 + land * 2.0
						ResultsCard.star(self, Vector2(28, 26) + Vector2(cos(a), sin(a)) * (20.0 + land * 30.0), 4.0 * (1.0 - land / 0.7), GOLD, false)
			else:
				box.size.x = 150
				draw_style_box(UI.box(Color(UI.CREAM, 0.85), 14, 3, 4), box)
				ResultsCard.text(self, Vector2(0, 34), "WATCHING", 18, UI.MUTED, 0, box.size.x, HORIZONTAL_ALIGNMENT_CENTER)
			x = box.end.x + 16.0
			# Tab: details
			var key := ResultsCard.key_label(card.hud, "scores", "Tab")
			var kw := ResultsCard.width(key, 14) + 14.0
			var cr := Rect2(Vector2(x, 12), Vector2(kw, 26))
			draw_style_box(UI.box(Color.WHITE, 6, 2, 2), cr)
			ResultsCard.text(self, cr.position + Vector2(0, 18), key, 14, UI.INK, 0, kw, HORIZONTAL_ALIGNMENT_CENTER)
			ResultsCard.text(self, Vector2(cr.end.x + 8, 30), "DETAILS", 14, UI.CREAM, 4)
		# back to the yard: a shrinking bar
		var total := maxf(1.0, float(d.get("time", 10.0)))
		var left := clampf(1.0 - card.t / total, 0.0, 1.0)
		var bw := 200.0
		var br := Rect2(Vector2(size.x - bw, 14), Vector2(bw, 24))
		draw_style_box(UI.box(Color(UI.INK, 0.6), 12, 3, 0, UI.CREAM), br)
		if left > 0.0:
			draw_style_box(UI.box(UI.GREEN, 10, 0, 0), Rect2(br.position + Vector2(3, 3), Vector2((bw - 6) * left, 18)))
		ResultsCard.text(self, br.position + Vector2(0, 18), "TO THE YARD  %d" % ceili(left * total), 14, Color.WHITE, 4, bw, HORIZONTAL_ALIGNMENT_CENTER)
