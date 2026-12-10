extends RefCounted
## Golden cases: the state packet of games/deadline/game.gd (C#: port/core/Deadline/DeadlineWire.cs; test:
## port/tests/Deadline/DeadlineWireTests.cs). Card P4-DL-02 (for P4-DL-07).
##   codes:  _wcode, _wdecode, _wname for every weapon (+ COPY), _perk_bits / _perk_list (game.gd:4485-4495,
##           4542-4559, 4620-4626), decode of out-of-range codes.
##   pack:   _pack_players / _unpack_players / _decode_players round trips on seeded rows (4498-4535), clamps included.
##   state:  _broadcast on seeded server states (4454-4482 + _extra_state 4562-4584 + _box_state 4588-4591): the "st"
##           dict it hands _fx_all("_c_state") (packed arrays as int lists), then the earn messages (_c_earn locally,
##           rpc_id "_c_earn" to remote peers) in the call log, and each player's earn afterwards.
##   clbox:  _cl_box / _cl_box_spots on the client mirror _cl (4595-4610), from the states above.
## The engine side (send, crowd.alive) is the _deadline_game.gd shim: crowd.alive() = the size of crowd.z.

const G = preload("res://tools/port_export/_deadline_game.gd")
const SRC := "games/deadline/game.gd"

const CONSTS := ["START_MONEY", "FIRST_BREAK", "HITS", "WEAPONS", "COPY_NAMES", "PERK_INFO", "_WKEYS", "NADE_START"]
const VARS := ["pl", "stage", "stage_t", "round_no", "queue", "boards", "door_paid", "power", "box", "sale", "copier",
	"traps", "drops", "wet", "elevator_t", "shift_end", "egg", "double_t", "pink_t", "surplus_t", "state_bytes", "_cl"]
const FUNCS := ["_broadcast", "_wcode", "_wdecode", "_wname", "_pack_players", "_unpack_players", "_decode_players",
	"_perk_bits", "_perk_list", "_extra_state", "_box_state", "_cl_box", "_cl_box_spots", "_pstate", "_held",
	"_cur_weapon", "_weapon", "mag_of", "res_of", "_fill"]
const PERKS := ["BULWARK BITTERS", "TRIGGER TONIC", "LAZARUS PILLS", "SHOCKWAVE SCHNAPPS", "PACKHORSE PORTER",
	"QUICKDRAW RYE", "ADRENAL SHOT"]
const STATES := ["idle", "spin", "offer", "moving", "gone"]


var scr: GDScript
var W: Array = []


static func _j(v):
	if v is PackedByteArray or v is PackedInt32Array:
		return Array(v)
	if v is Vector2:
		return [v.x, v.y]
	if v is Array:
		return v.map(func(x): return _j(x))
	if v is Dictionary:
		var d := {}
		for k in v:
			d[str(k)] = _j(v[k])
		return d
	return v


## A valid weapon code (an index into _WKEYS, +100 for a COPY), or -1 (an empty slot) when `empty`.
static func _code(g: RandomNumberGenerator, empty: bool) -> int:
	if empty and g.randf() < 0.3:
		return -1
	return g.randi_range(0, 19) + (100 if g.randf() < 0.3 else 0)


func run(w) -> void:
	scr = G.new().build("deadline_wire", {"consts": CONSTS, "vars": VARS, "funcs": FUNCS})
	if scr == null:
		return
	W = scr.get_script_constant_map()["WEAPONS"].keys()
	var g := RandomNumberGenerator.new()
	g.seed = 4454
	var m = scr.new()

	var items: Array = []
	for wn in W + ["NOT A GUN"]:
		for up in [false, true]:
			var wd := {"w": wn, "up": up}
			var code: int = scr._wcode(wd)
			items.append({"id": "%s%s" % [wn, " up" if up else ""], "in": {"w": wn, "up": up},
				"out": {"code": code, "decode": m._wdecode(code), "name": m._wname(wd)}})
	items.append({"id": "no up key", "in": {"w": "MINIGUN"}, "out": {"code": scr._wcode({"w": "MINIGUN"}), "name": m._wname({"w": "MINIGUN"})}})
	for code in [-1, -5, 0, 19, 100, 119]:
		items.append({"id": "decode %d" % code, "in": {"code": code}, "out": {"decode": m._wdecode(code)}})
	for k in 60:
		var pk: Array = []
		for p in PERKS:
			if g.randf() < 0.35:
				pk.append(p)
		if k == 0:
			pk = []
		var bits: int = scr._perk_bits(pk)
		items.append({"id": "perks#%d" % k, "in": {"perks": pk}, "out": {"bits": bits, "list": scr._perk_list(bits)}})
	items.append({"id": "perk list passthrough", "in": {"list": ["X"]}, "out": {"list": scr._perk_list(["X"])}})
	w.write_case("codes", SRC, items)

	items = []
	for k in 150:
		var ps := {}
		var rows: Array = []
		for j in g.randi_range(0, 6):
			var pid: int = g.randi_range(1, 1000) if j > 0 else 1
			var a: Array = [g.randi_range(0, 99999) if k % 10 != 3 else g.randi_range(-500, 3000000), g.randi_range(0, 5), g.randi_range(3, 5),
				g.randi_range(0, 4), g.randi_range(-3, 80), g.randi_range(0, 127), _code(g, false), g.randi_range(-1, 1100),
				g.randi_range(-10, 140), _code(g, true), _code(g, true), g.randi_range(-1, 2100), g.randi_range(0, 1),
				g.randi_range(-2, 9)]
			if k % 7 == 5:
				a.pop_back()   # a 13-int row (no toner count)
			ps[pid] = a
			rows.append([pid, a])
		var packed: PackedInt32Array = scr._pack_players(ps)
		var un: Dictionary = scr._unpack_players(packed)
		var dec: Dictionary = m._decode_players(un)
		var unj: Array = []
		for pid in un:
			unj.append([pid, Array(un[pid])])
		var decj: Array = []
		for pid in dec:
			decj.append([pid, dec[pid]])
		items.append({"id": "pack#%d" % k, "in": {"rows": rows}, "out": {"packed": Array(packed), "unpacked": unj, "decoded": decj}})
	w.write_case("pack", SRC, items)

	items = []
	var clbox: Array = []
	for k in 100:
		var mm = scr.new()
		mm.Net.dedicated = g.randf() < 0.5
		mm.Net.lab = ""
		mm.stage = ["break", "wave", "elevator", "wait", "over"][g.randi_range(0, 4)]
		mm.stage_t = snappedf(g.randf_range(0.0, 60.0), 0.001)
		mm.round_no = g.randi_range(0, 20)
		mm.queue = g.randi_range(0, 40)
		for j in g.randi_range(0, 10):
			mm.crowd.z[j] = {}
		mm.boards = []
		for j in 22:
			mm.boards.append(g.randi_range(0, 5))
		mm.door_paid = []
		for j in 20:
			mm.door_paid.append([0, -1, 250, 1000][g.randi_range(0, 3)])
		mm.power = g.randf() < 0.5
		mm.box = {"spot": g.randi_range(0, 7), "state": STATES[g.randi_range(0, 4)], "t": snappedf(g.randf_range(0.0, 12.0), 0.001), "owner": g.randi_range(0, 3),
			"item": W[g.randi_range(0, W.size() - 1)], "uses": 0, "limit": 8}
		if g.randf() < 0.3:
			for sp in [1, 4, 6]:
				mm.sale[sp] = {"spot": sp, "state": STATES[g.randi_range(0, 2)], "t": snappedf(g.randf_range(0.0, 5.0), 0.001), "owner": 0, "item": W[g.randi_range(0, 5)], "uses": 0, "limit": 99, "paid": 0}
		mm.copier = {"state": ["idle", "busy", "ready", "jam"][g.randi_range(0, 3)], "t": snappedf(g.randf_range(0.0, 15.0), 0.001), "owner": g.randi_range(0, 3),
			"w": {} if g.randf() < 0.5 else {"w": W[g.randi_range(0, W.size() - 1)], "ammo": 1, "res": 1, "up": true}, "slaps": g.randi_range(0, 3)}
		mm.traps = []
		for j in 3:
			mm.traps.append({"state": ["ready", "on", "cool"][g.randi_range(0, 2)], "t": snappedf(g.randf_range(0.0, 60.0), 0.001), "by": 0})
		mm.drops = []
		for j in g.randi_range(0, 4):
			mm.drops.append({"k": g.randi_range(0, 5), "pos": Vector2(g.randf_range(-40.0, 40.0), g.randf_range(-31.0, 17.0)), "t": snappedf(g.randf_range(0.0, 26.0), 0.001)})
		mm.wet = g.randf() < 0.3
		mm.elevator_t = snappedf(g.randf_range(0.0, 60.0), 0.001)
		mm.shift_end = g.randi_range(8, 16)
		mm.egg = {"cards": g.randi_range(0, 3), "dropped": 0, "safe": g.randf() < 0.3, "upload": snappedf(g.randf_range(0.0, 45.0), 0.001), "done": g.randf() < 0.1,
			"radios": [false, false, false], "dance": 0.0}
		mm.double_t = snappedf(g.randf_range(0.0, 30.0), 0.001) if g.randf() < 0.3 else 0.0
		mm.pink_t = snappedf(g.randf_range(0.0, 30.0), 0.001) if g.randf() < 0.3 else 0.0
		mm.surplus_t = snappedf(g.randf_range(0.0, 30.0), 0.001) if g.randf() < 0.3 else 0.0
		var players: Array = []
		for j in g.randi_range(0, 5):
			var pid: int = [1, 2, 3, 940, 17][j]
			if g.randf() < 0.6:
				mm.Net.peers.append(pid)
			var s: Dictionary = mm._pstate(pid)
			s["$"] = g.randi_range(0, 20000)
			s.hp = g.randi_range(0, 5)
			s.max = [3, 5][g.randi_range(0, 1)]
			s.st = g.randi_range(0, 4)
			s.bleed = snappedf(g.randf_range(0.0, 30.0), 0.001)
			s.rev = snappedf(g.randf_range(0.0, 1.0), 0.001)
			s.slots = []
			for i in g.randi_range(1, 3):
				var wp: Dictionary = mm._weapon(W[g.randi_range(0, W.size() - 1)], g.randf() < 0.3)
				wp.ammo = g.randi_range(-1, 200)
				s.slots.append(wp)
			s.cur = g.randi_range(0, (s.slots as Array).size() - 1)
			s.perks = []
			for p in PERKS:
				if g.randf() < 0.25:
					s.perks.append(p)
			if g.randf() < 0.5:
				s.rl = snappedf(g.randf_range(0.0, 2.0), 0.001)
			if g.randf() < 0.7:
				s.nades = g.randi_range(0, 4)
			else:
				s.erase("nades")
			if int(s.st) == 1 and g.randf() < 0.7:
				s.loaner = mm._weapon("P9 PISTOL")
				s.loaner.ammo = g.randi_range(0, 12)
			s.earn = g.randi_range(-50, 400) if g.randf() < 0.6 else 0
			var row := {"pid": pid}
			for key in ["$", "hp", "max", "st", "bleed", "rev", "cur", "perks", "earn"]:
				row[key] = s[key]
			row["slots"] = (s.slots as Array).map(func(x): return {"w": x.w, "ammo": x.ammo, "res": x.res, "up": x.up})
			row["rl"] = s.get("rl", null)
			row["nades"] = s.get("nades", null)
			row["loaner"] = {"w": s.loaner.w, "ammo": s.loaner.ammo, "res": s.loaner.res, "up": s.loaner.up} if s.has("loaner") else null
			players.append(row)
		var state_in := {"dedicated": mm.Net.dedicated, "peers": mm.Net.peers, "stage": mm.stage, "stage_t": mm.stage_t, "round": mm.round_no,
			"queue": mm.queue, "alive": mm.crowd.z.size(), "boards": mm.boards, "door_paid": mm.door_paid, "power": mm.power, "box": mm.box,
			"sale": mm.sale.values(), "copier": mm.copier, "traps": mm.traps, "drops": mm.drops, "wet": mm.wet, "elevator_t": mm.elevator_t,
			"shift_end": mm.shift_end, "egg": mm.egg, "double_t": mm.double_t, "pink_t": mm.pink_t, "surplus_t": mm.surplus_t, "players": players}
		mm._broadcast()
		var st: Dictionary = {}
		var rest: Array = []
		for c in mm.log:
			if c[0] == "fx_all" and c[1] == "_c_state":
				st = c[2][0]
			else:
				rest.append(c)
		var earns: Array = []
		for pid in mm.pl:
			earns.append([pid, mm.pl[pid].earn])
		items.append({"id": "state#%d" % k, "in": _j(state_in), "out": {"st": _j(st), "calls": rest, "earn_after": earns}})
		# the client mirror: this packet as _cl (what _c_state stores), then the box lookups
		mm._cl = st
		var at: Array = []
		for i in 8:
			at.append(mm._cl_box(i))
		clbox.append({"id": "clbox#%d" % k, "in": {"bx": st.get("bx", []), "sx": st.get("sx", [])}, "out": {"at": at, "spots": mm._cl_box_spots()}})
	w.write_case("state", SRC, items)
	w.write_case("clbox", SRC, clbox)
