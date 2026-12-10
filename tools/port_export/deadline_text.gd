extends RefCounted
## Golden cases: the client's button text in games/deadline/game.gd (C#: port/core/Deadline/DeadlineText.cs; test:
## port/tests/Deadline/DeadlineTextTests.cs, card P4-DL-28, with button_lit from card 26's range). Area `deadline_text`.
##   buttons: 120 seeded client mirrors `_cl` in the shape _broadcast / _extra_state send (s, d, b, pw, bx, [sx], cp, tr, el,
##            egg, fx; "p" already decoded the way _c_state leaves it: [money, hp, max, st, bleed, perk bits, weapon name, mag,
##            revive, other, third, reserve, reloading, [codes], toner]), the client's perk order and my id (some with no
##            row for me, a few with no packet at all). For every button id: button_lit, button_label, button_chip
##            (_hover_info) and led_text (null or [text, rgba]); box_price_cl once per mirror.
## Built on tools/port_export/_deadline_game.gd; _my_id is the case's id (multiplayer is engine).

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["WEAPONS", "PERK_INFO", "MAX_PERKS", "NADE_MAX", "COPY_NAMES", "COPY_REFILL", "BOX_PRICE", "SURPLUS_PRICE",
	"COPIER_PRICE", "TRAP_PRICE", "TRAP_ON", "TRAY_T", "EL_WARN", "BTN_OK", "BTN_CHIP", "BTN_SHORT", "BTN_DIM", "_WKEYS"]
const VARS := ["perks", "_cl"]
const FUNCS := ["button_lit", "button_label", "button_chip", "_hover_info", "box_price_cl", "led_text", "_me", "_cl_box",
	"_my_gun", "_perk_list", "_perk_price", "_wname"]

const EXTRA := """
var _x_me := 1


func _my_id() -> int:
	return _x_me
"""


static func _j(v):
	if v is Color:
		return [v.r, v.g, v.b, v.a]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is PackedByteArray or v is PackedInt32Array:
		return Array(v)
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


func _bids(Floor) -> Array:
	var out: Array = []
	for d in Floor.DOORS.size():
		out.append("door.%d.0" % d)
		out.append("door.%d.1" % d)
	for i in Floor.WALLBUYS.size():
		out.append("wall.%d" % i)
	for i in Floor.PERKS.size():
		out.append("perk.%d" % i)
	for i in Floor.BOX_SPOTS.size():
		out.append("box.%d" % i)
	for i in 3:
		out.append("trap.%d" % i)
	for w in Floor.WINDOWS.size():
		out.append("win.%d" % w)
	out.append_array(["breaker", "copier", "pa", "safe", "clockout", "led"])
	return out


func run(w) -> void:
	var scr: GDScript = G.new().build("deadline_text", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS}, EXTRA)
	if scr == null:
		return
	var Floor = preload("res://games/deadline/floor.gd")
	var WK: Array = scr.get_script_constant_map()["_WKEYS"]
	var PK: Array = scr.get_script_constant_map()["PERK_INFO"].keys()
	var bids := _bids(Floor)
	var g := RandomNumberGenerator.new()
	g.seed = 3392
	var items: Array = []
	for k in 120:
		var m = scr.new()
		m._x_me = [1, 2][g.randi_range(0, 1)]
		m.perks = Floor.classic_perks()
		if g.randf() < 0.4:
			for i in range(m.perks.size() - 1, 0, -1):   # (any order: the client's perk list is the server's seeded one)
				var j := g.randi_range(0, i)
				var t = m.perks[i]
				m.perks[i] = m.perks[j]
				m.perks[j] = t
		var cl := {}
		if k % 15 != 7:
			cl["s"] = ["break", "wave", "elevator", "wait"][g.randi_range(0, 3)]
			cl["r"] = g.randi_range(1, 12)
			cl["t"] = 10.0
			cl["q"] = 0
			var bd := PackedByteArray()
			for i in Floor.WINDOWS.size():
				bd.append(g.randi_range(0, Floor.BOARDS) if g.randf() < 0.5 else Floor.BOARDS)
			cl["b"] = bd
			var dp := PackedInt32Array()
			for i in Floor.DOORS.size():
				dp.append([0, 0, 250, 500, -1][g.randi_range(0, 4)])
			cl["d"] = dp
			var ps := {}
			for pid in [1, 2, 3, 940]:
				if g.randf() < 0.3 and pid != m._x_me:
					continue
				if pid == m._x_me and g.randf() < 0.1:
					continue
				var codes: Array = []
				for c in 3:
					codes.append(-1 if (c > 0 and g.randf() < 0.4) else g.randi_range(0, WK.size() - 1) + (100 if g.randf() < 0.2 else 0))
				var bits := 0
				for i in PK.size():
					if g.randf() < 0.2:
						bits |= 1 << i
				var row: Array = [[0, 100, 249, 250, 600, 950, 1000, 1500, 2500, 3000, 9000][g.randi_range(0, 10)], 3, 3,
					[0, 0, 0, 1, 2, 3, 4][g.randi_range(0, 6)], 0, bits, m._wname({"w": WK[codes[0] % 100], "up": codes[0] >= 100}),
					g.randi_range(0, 30), 0.0, "" if codes[1] < 0 else m._wname({"w": WK[codes[1] % 100], "up": codes[1] >= 100}),
					"" if codes[2] < 0 else m._wname({"w": WK[codes[2] % 100], "up": codes[2] >= 100}), g.randi_range(0, 200),
					g.randf() < 0.2, codes, g.randi_range(0, 4)]
				ps[pid] = row
			cl["p"] = ps
			cl["pw"] = g.randf() < 0.6
			var spot := g.randi_range(0, Floor.BOX_SPOTS.size() - 1)
			cl["bx"] = [spot, ["idle", "spin", "offer", "offer", "moving"][g.randi_range(0, 4)], ["", "KR-45 SMG", "M1 CARBINE"][g.randi_range(0, 2)],
				[1, 2, 3][g.randi_range(0, 2)], snappedf(g.randf_range(0.0, 14.0), 0.1)]
			if g.randf() < 0.3:
				var sx: Array = []
				for i in Floor.BOX_SPOTS.size():
					if i != spot and g.randf() < 0.5:
						sx.append([i, ["idle", "offer", "spin"][g.randi_range(0, 2)], "AR-7 RIFLE", [1, 2][g.randi_range(0, 1)], snappedf(g.randf_range(0.0, 12.0), 0.1)])
				cl["sx"] = sx
			cl["cp"] = [["idle", "copy", "ready", "jam"][g.randi_range(0, 3)], [1, 2, 3][g.randi_range(0, 2)], snappedf(g.randf_range(0.0, 15.0), 0.1),
				g.randi_range(0, 3), ["", "KR-45 SMG"][g.randi_range(0, 1)]]
			var tr: Array = []
			for i in 3:
				tr.append([["ready", "on", "cool"][g.randi_range(0, 2)], snappedf(g.randf_range(0.0, 75.0), 0.1)])
			cl["tr"] = tr
			cl["dr"] = []
			cl["wet"] = false
			cl["el"] = snappedf(g.randf_range(0.0, 20.0), 0.1) if str(cl["s"]) == "elevator" else -1.0
			cl["se"] = 8
			cl["egg"] = [g.randi_range(0, 3), g.randf() < 0.3, 0.0, false]
			cl["fx"] = [0.0, 0.0, [0.0, 0.0, 12.0][g.randi_range(0, 2)]]
		m._cl = cl
		var rows: Array = []
		for bid in bids:
			var lit: bool = m.button_lit(bid)
			rows.append([bid, lit, m.button_label(bid), m.button_chip(bid, lit),
				_j(m.led_text(bid))])
		items.append({"id": "text#%d" % k, "in": {"me": m._x_me, "perks": m.perks.duplicate(), "cl": _j(cl)},
			"out": {"rows": rows, "box_price": m.box_price_cl()}})
	w.write_case("buttons", SRC, items)
