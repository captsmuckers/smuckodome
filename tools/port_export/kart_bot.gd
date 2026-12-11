extends RefCounted
## P4-KART-01, area kart_bot (card P4-KART-08 KartBot): the CPU driver of scripts/modes/kart_race.gd:1773-2032
## (_reroll, _bot_drive, _route_turn, _route_dir, _nearest_seg, _bot_item_now, _bot_vary, _bot_sk, with
## scripts/bot_brain.gd skill), cut into one flat script like kart_rules.gd (tools/port_export/_cut.gd), on the REAL
## tracks. The karts don't move by physics here: each tick a scripted kart state (position along the lap with a
## lateral wander, heading error, speed, the handling's drift / level / charge / grounded / yaw rate, a spin-out now
## and then, items in hand, gnomes on the road) is set and _bot_drive decides. What it decided (the controls, the
## route index, rerolls, the hop cooldown, the item timer, items used) is recorded every tick. Every racer has its
## skill in the roster (bot_brain.gd skill reads it), so live-race skill (_bot_vary) is on; a second run per track
## is a lab (Net.lab set: fixed 0.75 skill, no wobble).
##   reroll: the shortcut picks and the route for many skills and draws (global random seeded per item).
##   drive:  the scripted races above (court, park, alley, beach, snow; live and lab).
##   item:   _bot_item_now for each item with karts placed round the racer.

const L = preload("res://tools/port_export/_kart_load.gd")
const Cut = preload("res://tools/port_export/_cut.gd")
const KR := "res://scripts/modes/kart_race.gd"
const SRC := "scripts/modes/kart_race.gd"

const SHIMS := """extends RefCounted
const KD = preload("res://scripts/modes/kart/kart_drive.gd")

class FakeNet:
	var lab := ""
	var players := {}
	func is_bot(_pid: int) -> bool:
		return false

class FakeOS:
	static func get_cmdline_user_args() -> PackedStringArray:
		return PackedStringArray()

var Net = FakeNet.new()
var T = null
var racers: Array = []
var gnomes: Array = []
var _clock := 0.0
var used: Array = []
var _salt := -1

func _use_item(r: Dictionary) -> void:
	used.append([r.pid, r.item])
"""


class FakeKart:
	extends RefCounted
	var global_position := Vector3.ZERO
	var linear_velocity := Vector3.ZERO
	var global_basis := Basis()


class FakeGnome:
	extends RefCounted
	var global_position := Vector3.ZERO


var ld = null


func run(w) -> void:
	ld = L.new()
	if not ld.prepare():
		printerr("kart_bot: " + ld.err)
		w.failed = true
		return
	var cut = Cut.new()
	var pieces: Array = [SHIMS]
	pieces.append(cut.cut(KR, {"consts": ["ITEM_BTN", "BASE_SPEED"],
		"funcs": ["_reroll", "_bot_drive", "_route_turn", "_route_dir", "_nearest_seg", "_bot_item_now", "_bot_vary", "_bot_sk", "seg"],
		"swaps": {"_bot_sk": [["BotBrain.skill(", "skill("]], "_bot_vary": [["OS.get_cmdline_user_args()", "FakeOS.get_cmdline_user_args()"]]}}))
	pieces.append(cut.cut("res://scripts/bot_brain.gd", {"funcs": ["skill"], "rename": {}, "swaps": {"skill": [["static func skill(", "func skill("]]}}))
	var scr: GDScript = cut.build("kart_bot", pieces)
	if scr == null:
		w.failed = true
		return
	w.write_case("reroll", SRC, _rerolls(scr))
	w.write_case("drive", SRC, _drives(scr))
	w.write_case("item", SRC, _items(scr))


func _fresh(scr, track: String, lab := ""):
	var o = scr.new()
	o.T = ld.track(track)
	o.Net.lab = lab
	return o


func _racer(o, pid: int, skill: float, lane: float) -> Dictionary:
	var k := FakeKart.new()
	var r := {"pid": pid, "cpu": true, "kart": k, "laps": 0, "fin": false, "item": "", "spin_t": 0.0, "route_i": 0, "route": [],
		"narrow": [], "sc_take": [], "lane": lane, "bot_t": 2.0, "prev_b": 0, "c": o.KD.new_state(o.BASE_SPEED), "inp": {}}
	o.racers.append(r)
	o.Net.players[pid] = {"name": "CPU%d" % pid, "skill": skill}
	return r


func _rerolls(scr) -> Array:
	var items: Array = []
	for track in ["court", "park", "alley", "beach", "snow", "factory"]:
		for sk in [0.0, 0.35, 0.75, 1.0]:
			for lab in ["", "kart_court"]:
				var o = _fresh(scr, track, lab)
				var r := _racer(o, 901, sk, 0.0)
				var s := 4000 + int(sk * 100) + (1 if lab != "" else 0) + L.IDS.find(track) * 1000
				seed(s)
				var outs: Array = []
				for k in 6:
					o._reroll(r, k == 5)
					outs.append({"take": r.sc_take.duplicate(), "route": L.j(r.route), "narrow": r.narrow.duplicate()})
				items.append({"id": "%s sk=%.2f lab=%s" % [track, sk, lab], "in": {"track": track, "skill": sk, "lab": lab, "seed": s}, "out": outs})
	return items


## The scripted kart state at tick k for a racer: along the lap with a wander, a heading off the line, speed, the
## handling's state, spins and items.
func _drives(scr) -> Array:
	var items: Array = []
	var specs := [["court", ""], ["park", ""], ["alley", ""], ["beach", ""], ["snow", ""], ["court", "kart_court"], ["alley", "kart_alley"]]
	for sp in specs:
		var o = _fresh(scr, sp[0], sp[1])
		var rs: Array = []
		for k in 3:
			rs.append(_racer(o, 901 + k, [0.2, 0.6, 0.95][k], [-1.5, 0.0, 2.0][k]))
		var g := FakeGnome.new()
		g.global_position = Vector3(1, 0.3, -40)
		o.gnomes = [[g, 2]]
		var s0 := 5000 + L.IDS.find(sp[0]) * 10 + (1 if sp[1] != "" else 0)
		seed(s0)
		for r in rs:
			o._reroll(r)
		var ticks: Array = []
		var dt := 0.1
		var lap: float = o.T.lap_len
		for t in 260:
			o._clock += dt
			var row: Array = []
			for ri in rs.size():
				var r: Dictionary = rs[ri]
				var c: Dictionary = r.c
				var sp_ms := 11.0 + ri * 1.5 + 3.0 * sin(t * 0.05 + ri)
				var s := fposmod(-5.0 + t * dt * sp_ms + ri * 9.0, lap)
				var lat := 2.5 * sin(t * 0.11 + ri * 2.0)
				var pos := _at_s(o.T, s, lat)
				var dir := _dir_s(o.T, s)
				var yaw := atan2(-dir.x, -dir.y) + 0.35 * sin(t * 0.17 + ri)
				if t % 97 == 40 + ri:
					yaw += 2.0   # knocked sideways
				r.kart.global_basis = Basis(Vector3.UP, yaw)
				r.kart.global_position = Vector3(pos.x, 0.5, pos.y)
				var fw: Vector3 = -r.kart.global_basis.z
				r.kart.linear_velocity = fw * sp_ms
				c.gnd = t % 23 != 0
				c.yaw_w = 0.6 * sin(t * 0.21 + ri)
				var phase := (t + ri * 7) % 60
				c.drift = phase > 20 and phase < 45
				c.dir = 1.0 if (t / 60 + ri) % 2 == 0 else -1.0
				c.lvl = clampi((phase - 20) / 8, 0, 3) if c.drift else 0
				c.charge = (phase - 20) * 0.12 if c.drift else 0.0
				r.spin_t = 0.6 if t % 131 == 70 + ri else maxf(0.0, float(r.spin_t) - dt)
				if t % 50 == 5 + ri * 3:
					r.item = ["pie", "sprinkler", "horn", "floatie", "cart", "gnome", "hoa", "blower"][(t / 50 + ri) % 8]
				o.used.clear()
				o._bot_drive(r, dt)
				if not o.used.is_empty():
					r.item = ""
				var inp: Dictionary = r.inp
				row.append({"inp": inp.duplicate(), "route_i": r.route_i, "bot_t": r.bot_t, "hop_cd": r.get("bot_hop_cd", 0.0),
					"prev_b": r.prev_b, "used": o.used.duplicate(), "route_n": r.route.size(), "take": r.sc_take.duplicate()})
			ticks.append(row)
		items.append({"id": "%s lab=%s" % [sp[0], sp[1]], "in": {"track": sp[0], "lab": sp[1], "seed": s0, "ticks": 260, "dt": dt}, "out": ticks})
	return items


func _at_s(t, s: float, lat: float) -> Vector2:
	var n: int = t.wp.size()
	var ss := fposmod(s, t.lap_len)
	var i := 0
	while i < n - 1 and float(t.cum[i + 1]) <= ss:
		i += 1
	var a: Vector2 = t.wp[i]
	var b: Vector2 = t.wp[(i + 1) % n]
	var f := (ss - float(t.cum[i])) / maxf(float(t.cum[i + 1]) - float(t.cum[i]), 0.001)
	var d := (b - a).normalized()
	return a.lerp(b, f) + Vector2(-d.y, d.x) * lat


func _dir_s(t, s: float) -> Vector2:
	var n: int = t.wp.size()
	var ss := fposmod(s, t.lap_len)
	var i := 0
	while i < n - 1 and float(t.cum[i + 1]) <= ss:
		i += 1
	return ((t.wp[(i + 1) % n] as Vector2) - (t.wp[i] as Vector2)).normalized()


func _items(scr) -> Array:
	var items: Array = []
	var o = _fresh(scr, "court")
	var r := _racer(o, 901, 0.5, 0.0)
	var other := _racer(o, 902, 0.5, 0.0)
	r.kart.global_position = Vector3(0, 0.5, 0)
	for yaw in [0.0, 0.6, PI]:
		r.kart.global_basis = Basis(Vector3.UP, yaw)
		for it in ["pie", "cart", "blower", "sprinkler", "gnome", "lemonade", "decoy", "horn", "floatie", "hoa", "coupon", "jet", ""]:
			r.item = it
			var res: Array = []
			for at in [Vector3(0, 0.5, -10), Vector3(0, 0.5, -25), Vector3(3, 0.5, -10), Vector3(0, 0.5, 10), Vector3(0, 0.5, 16), Vector3(4, 0.5, 2), Vector3(0, 3, -5)]:
				other.kart.global_position = at
				res.append(o._bot_item_now(r))
			items.append({"id": "%s yaw=%.2f" % [it, yaw], "in": {"item": it, "yaw": yaw}, "out": res})
	return items
