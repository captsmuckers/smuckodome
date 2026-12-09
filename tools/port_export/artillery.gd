extends RefCounted
## Golden cases: games/artillery (C#: port/core/Artillery, tests: port/tests/Artillery).
##   weapons_*: weapons.gd tables and lookups          names_*: names.gd defaults / squad_for / clean
##   terrain_*: terrain.gd grids (digest per grid), stamps, sampling, spots, spawns
##   sim_*:     sim.gd unit steps, shots, traces, blasts over generated terrains
## A grid is written as a digest: FNV-1a 32 of d, of m, and the per-column sums of d (so a mismatch shows the column).

const Weapons = preload("res://games/artillery/weapons.gd")
const Names = preload("res://games/artillery/names.gd")
const Terrain = preload("res://games/artillery/terrain.gd")
const Sim = preload("res://games/artillery/sim.gd")

var g := RandomNumberGenerator.new()


func run(w) -> void:
	g.seed = 6611
	_weapons(w)
	_names(w)
	_terrain(w)
	_sim(w)


# ------------------------------------------------------------------ helpers

static func v2(v: Vector2) -> Array:
	return [v.x, v.y]


static func col(c: Color) -> Array:
	return [c.r, c.g, c.b, c.a]


## NaN is not JSON: write null.
static func num(x: float):
	return null if is_nan(x) else x


static func fnv(b: PackedByteArray) -> int:
	var h := 2166136261
	for x in b:
		h = ((h ^ x) * 16777619) & 0xFFFFFFFF
	return h


static func digest(t) -> Dictionary:
	var sums: Array = []
	for i in t.w:
		var s := 0
		for j in t.h:
			s += t.d[j * t.w + i]
		sums.append(s)
	return {"w": t.w, "h": t.h, "d_fnv": fnv(t.d), "m_fnv": fnv(t.m), "col_sums": sums}


static func make_terrain(map: String, s: int, n: int):
	var t = Terrain.new()
	t.generate(map, s, n)
	return t


# ------------------------------------------------------------------ weapons.gd

func _weapons(w) -> void:
	const SRC := "games/artillery/weapons.gd"
	var items: Array = []
	for i in Weapons.LIST.size():
		var row: Dictionary = Weapons.LIST[i].duplicate()
		row["color"] = col(row["color"])
		items.append({"id": "list[%d] %s" % [i, Weapons.LIST[i].id], "in": {"i": i}, "out": row})
	for k in Weapons.HAZARDS:
		items.append({"id": "hazard %s" % k, "in": {"hazard": k}, "out": Weapons.HAZARDS[k].duplicate()})
	w.write_case("weapons_tables", SRC, items)

	items = []
	var ids := ["rocket", "grenade", "shotgun", "airstrike", "jetpack", "plate", "skip", "", "Rocket", "mine", "nuke"]
	for id in ids:
		var b: Dictionary = Weapons.by_id(id)
		items.append({"id": "by_id(%s)" % id, "in": {"id": id},
			"out": {"index_of": Weapons.index_of(id), "by_id": b.get("id", "")}})
	for i in [-5, -1, 0, 1, 3, 6, 7, 100]:
		items.append({"id": "get_w(%d)" % i, "in": {"i": i}, "out": {"get_w": Weapons.get_w(i).id}})
	var lk: Dictionary = Weapons.locker()
	var keys: Array = []
	var vals: Array = []
	for k in lk:
		keys.append(k)
		vals.append(lk[k])
	items.append({"id": "locker", "in": {}, "out": {"keys": keys, "values": vals}})
	w.write_case("weapons_lookups", SRC, items)


# ------------------------------------------------------------------ names.gd

func _names(w) -> void:
	const SRC := "games/artillery/names.gd"
	var pnames := ["", "Smucko", "Bob", "a", "Player 2", "Zoë", "日本語", "🎲 dice", "Uncle Rick", "%s", "100%",
		"   spaced   ", "x".repeat(40), "Ünïcödé Ñame"]
	for k in 60:
		var s := ""
		for i in g.randi_range(1, 14):
			s += String.chr(g.randi_range(33, 126) if g.randf() < 0.9 else g.randi_range(0xC0, 0x2FF))
		pnames.append(s)
	var items: Array = []
	for p in pnames:
		for units in [0, 1, 4, 8, 30, 35]:
			for bot in [false, true]:
				for k in ([0, 1, 5] if units == 4 else [0]):
					items.append({"id": "defaults(%s,%d,%s,%d)" % [p, units, bot, k],
						"in": {"pname": p, "units": units, "bot": bot, "k": k}, "out": Names.defaults(p, units, bot, k)})
	w.write_case("names_defaults", SRC, items)

	items = []
	var raw := ["", " ", "abc", "  trim me  ", "tab\there", "new\nline", "del\u007fchar", "Zoë", "日本語 too", "🎲 dice",
		"\b\fctl\r", "a".repeat(30), "  " + "b".repeat(30) + "  ", "x" + " ".repeat(20) + "y", "῿  end",
		"é".repeat(20)]
	for k in 60:
		var s := ""
		for i in g.randi_range(0, 30):
			var r := g.randf()
			var c := g.randi_range(32, 126)
			if r < 0.1:
				c = [8, 9, 10, 12, 13][g.randi_range(0, 4)]
			elif r < 0.2:
				c = g.randi_range(0xA0, 0x3000)
			elif r < 0.25:
				c = 0x1F600 + g.randi_range(0, 50)
			s += String.chr(c)
		raw.append(s)
	for s in raw:
		for limit in [0, 1, 5, 12, 24]:
			items.append({"id": "clean(%s,%d)" % [JSON.stringify(s), limit], "in": {"s": s, "limit": limit},
				"out": Names.clean(s, limit)})
	w.write_case("names_clean", SRC, items)

	items = []
	var saved_list: Array = [
		null, {}, {"name": ""}, {"name": "  The Crew  "}, {"name": "A Very Long Squad Name That Is Too Long"},
		{"units": ["One", "", "  Three  ", "Fourteen chars!!"]}, {"name": "Mix", "units": ["a", 5, 2.5, true, null]},
		{"units": "not an array"}, {"name": 42}, {"units": ["u1", "u2", "u3", "u4", "u5", "u6", "u7", "u8", "u9", "u10"]},
		"not a dict", [1, 2],
	]
	for p in ["Smucko", "Bot 3", "Zoë"]:
		for si in saved_list.size():
			for units in [0, 2, 4, 6]:
				for bot in [false, true]:
					var player := {"name": p}
					if saved_list[si] != null:
						player["squad"] = saved_list[si]
					var k := si % 3
					items.append({"id": "squad_for(%s,saved#%d,%d,%s,%d)" % [p, si, units, bot, k],
						"in": {"player": player, "pname": p, "units": units, "bot": bot, "k": k},
						"out": Names.squad_for(player, p, units, bot, k)})
	w.write_case("names_squad_for", SRC, items)


# ------------------------------------------------------------------ terrain.gd

## Terrains used by the terrain and sim cases: [map, seed, squads].
const MAPS := [["test", 0, 2], ["island", 1, 2], ["island", 7, 4], ["island", 42, 6], ["island", 123456, 3],
	["island", 99, 5], ["island", -5, 2], ["island", 2147483647, 4]]


func _terrain(w) -> void:
	const SRC := "games/artillery/terrain.gd"
	var items: Array = []
	# Statics and sizes.
	for n in [-1, 0, 1, 2, 3, 4, 5, 6, 7, 10]:
		items.append({"id": "island_width(%d)" % n, "in": {"n": n}, "out": Terrain.island_width(n)})
	w.write_case("terrain_island_width", SRC, items)
	items = []
	for v in [0.0, 0.03, 0.03125, -0.03125, 1.0, -1.0, 2.5, 0.09375, 12.34, -7.77, 1000.5]:
		items.append({"id": "q(%s)" % v, "in": {"v": v}, "out": Terrain.q(v)})
	for k in 100:
		var v := snappedf(g.randf_range(-100.0, 200.0), 0.0001)
		items.append({"id": "q#%d" % k, "in": {"v": v}, "out": Terrain.q(v)})
	w.write_case("terrain_q", SRC, items)

	# The hand-built map: gen_test (08a).
	items = []
	var tt = make_terrain("test", 0, 4)
	items.append({"id": "gen_test", "in": {"map": "test", "seed": 0, "squads": 4},
		"out": {"grid": digest(tt), "map_id": tt.map_id, "seed_n": tt.seed_n, "squads": tt.squads,
			"chunks_x": tt.chunks_x(), "chunks_y": tt.chunks_y(), "width_m": tt.width_m(), "height_m": tt.height_m(),
			"top_y": tt.top_y()}})
	for sq in [0, 1, 7]:
		var t2 = make_terrain("test", 5, sq)
		items.append({"id": "gen_test squads=%d" % sq, "in": {"map": "test", "seed": 5, "squads": sq},
			"out": {"grid": digest(t2), "map_id": t2.map_id, "seed_n": t2.seed_n, "squads": t2.squads,
				"chunks_x": t2.chunks_x(), "chunks_y": t2.chunks_y(), "width_m": t2.width_m(), "height_m": t2.height_m(),
				"top_y": t2.top_y()}})
	w.write_case("terrain_gen_test", SRC, items)

	# Setup of odd sizes + stamps on an empty / full grid (08a: no generator needed).
	items = []
	for sz in [[1, 1], [10, 7], [64, 64], [65, 130], [200, 70]]:
		var t = Terrain.new()
		t.setup(sz[0], sz[1])
		var ops: Array = []
		var res: Array = []
		for k in 25:
			var op: Array
			if g.randf() < 0.55:
				op = ["plate", g.randi_range(-40, sz[0] * 4 + 40), g.randi_range(-40, sz[1] * 4 + 40), g.randi_range(0, 120), g.randi_range(0, 60)]
				res.append(t.plate_q(op[1], op[2], op[3], op[4]))
			else:
				op = ["crater", g.randi_range(-40, sz[0] * 4 + 40), g.randi_range(-40, sz[1] * 4 + 40), g.randi_range(0, 90)]
				res.append(t.crater_q(op[1], op[2], op[3]))
			ops.append(op)
		items.append({"id": "stamps on empty %dx%d" % sz, "in": {"w": sz[0], "h": sz[1], "ops": ops},
			"out": {"chunks": res, "grid": digest(t), "top_y": t.top_y()}})
	w.write_case("terrain_stamps_empty", SRC, items)

	# Stamps on the test map (08a) and on islands (08b), digest after every 5 ops.
	for which in ["test", "island"]:
		items = []
		for mi in MAPS.size():
			var mp: Array = MAPS[mi]
			if (mp[0] == "test") != (which == "test"):
				continue
			var t = make_terrain(mp[0], mp[1], mp[2])
			var ops: Array = []
			var res: Array = []
			var digests: Array = []
			var wq: int = t.w * 4
			var hq: int = t.h * 4
			for k in 20:
				var op: Array
				var r := g.randf()
				if r < 0.6:
					op = ["crater", g.randi_range(0, wq), g.randi_range(0, hq / 2), g.randi_range(8, 80)]
					res.append(t.crater_q(op[1], op[2], op[3]))
				else:
					op = ["plate", g.randi_range(0, wq), g.randi_range(0, hq / 2), g.randi_range(4, 40), g.randi_range(2, 12)]
					res.append(t.plate_q(op[1], op[2], op[3], op[4]))
				ops.append(op)
				if k % 5 == 4:
					digests.append(digest(t))
			items.append({"id": "stamps %s seed=%d squads=%d" % mp, "in": {"map": mp[0], "seed": mp[1], "squads": mp[2], "ops": ops},
				"out": {"chunks": res, "digests": digests}})
		w.write_case("terrain_stamps_" + which, SRC, items)

	# chunk_bytes / set_chunk_bytes on the test map after some craters (08a).
	items = []
	var tc = make_terrain("test", 0, 4)
	var cops: Array = []
	for k in 12:
		var op := [g.randi_range(0, tc.w * 4), g.randi_range(0, 400), g.randi_range(16, 90)]
		cops.append(op)
		tc.crater_q(op[0], op[1], op[2])
	for cid in tc.chunks_x() * tc.chunks_y():
		var td = make_terrain("test", 0, 4)
		var bytes: PackedByteArray = tc.chunk_bytes(cid)
		td.set_chunk_bytes(cid, bytes)
		var bad := bytes.slice(0, bytes.size() - 1)
		var te = make_terrain("test", 0, 4)
		te.set_chunk_bytes(cid, bad)   # wrong size: ignored
		items.append({"id": "chunk %d" % cid, "in": {"craters": cops, "cid": cid},
			"out": {"size": bytes.size(), "fnv": fnv(bytes), "after_set": digest(td), "after_bad_set_fnv": fnv(te.d)}})
	w.write_case("terrain_chunk_bytes", SRC, items)
	items = []
	var tz = Terrain.new()
	tz.setup(300, 130)
	for k in 200:
		var i0 := g.randi_range(-5, 310)
		var j0 := g.randi_range(-5, 140)
		var i1 := i0 + g.randi_range(-3, 150)
		var j1 := j0 + g.randi_range(-3, 100)
		items.append({"id": "chunks_in#%d" % k, "in": {"w": 300, "h": 130, "box": [i0, j0, i1, j1]}, "out": tz.chunks_in(i0, j0, i1, j1)})
	w.write_case("terrain_chunks_in", SRC, items)

	# Sampling on the test map (08a): sample / solid / normal / dens / mat / top_at.
	items = []
	var ts = make_terrain("test", 0, 4)
	for k in 600:
		var x := g.randf_range(-3.0, ts.width_m() + 3.0)
		var y := g.randf_range(-3.0, 40.0)
		if k < 20:
			x = [-1.0, 0.0, 0.125, 0.25, 103.875, 104.0, 105.0, 50.0, 14.0, 70.0][k % 10]
			y = [0.0, -0.5, 0.125, 63.9, 64.0, 70.0, 11.5, 21.0, 2.0, 16.0][k / 2]
		var i := int(floor(x * 4.0))
		var j := int(floor(y * 4.0))
		items.append({"id": "sample#%d" % k, "in": {"x": x, "y": y},
			"out": {"sample": ts.sample(x, y), "solid": ts.solid(x, y), "normal": v2(ts.normal(x, y)),
				"dens": ts.dens(i, j), "mat": ts.mat(i, j), "top_at": ts.top_at(x)}})
	w.write_case("terrain_sample", SRC, items)

	# Islands (08b): grids, stand spots, spawns, top_at.
	items = []
	var seeds := [1, 2, 3, 7, 42, 99, 123456, -5, 2147483647, 31337, 8, 77777]
	for si in seeds.size():
		var s: int = seeds[si]
		var n: int = [2, 3, 4, 5, 6, 1, 9][si % 7]
		var t = make_terrain("island", s, n)
		items.append({"id": "island seed=%d squads=%d" % [s, n], "in": {"map": "island", "seed": s, "squads": n},
			"out": {"grid": digest(t), "squads": t.squads, "width_m": t.width_m(), "top_y": t.top_y()}})
	w.write_case("terrain_islands", SRC, items)

	items = []
	for mp in MAPS:
		var t = make_terrain(mp[0], mp[1], mp[2])
		for sea in [Terrain.SEA0, 2.0, 12.5]:
			var spots: Array = []
			for p in t.stand_spots(sea):
				spots.append(v2(p))
			items.append({"id": "stand_spots %s seed=%d sea=%s" % [mp[0], mp[1], sea], "in": {"map": mp[0], "seed": mp[1], "squads": mp[2], "sea": sea},
				"out": spots})
	w.write_case("terrain_stand_spots", SRC, items)

	items = []
	for mp in MAPS:
		var t = make_terrain(mp[0], mp[1], mp[2])
		for cfg in [[2, 1], [2, 4], [3, 3], [4, 2], [mp[2], 2], [4, 4], [2, 8]]:   # <= 16 spots: see the note in TerrainGenTests
			for s in [mp[1], 5]:
				var out: Array = []
				for sq in t.spawns(s, cfg[0], cfg[1]):
					var pts: Array = []
					for p in sq:
						pts.append(v2(p))
					out.append(pts)
				items.append({"id": "spawns %s seed=%d s=%d %dx%d" % [mp[0], mp[1], s, cfg[0], cfg[1]],
					"in": {"map": mp[0], "seed": mp[1], "squads": mp[2], "s": s, "n_squads": cfg[0], "units": cfg[1]}, "out": out})
	w.write_case("terrain_spawns", SRC, items)

	items = []
	for mp in MAPS:
		if mp[0] == "test":
			continue
		var t = make_terrain(mp[0], mp[1], mp[2])
		for k in 40:
			var x: float = g.randf_range(-2.0, t.width_m() + 2.0)
			var y := g.randf_range(0.0, 40.0)
			items.append({"id": "island sample %d#%d" % [mp[1], k], "in": {"map": mp[0], "seed": mp[1], "squads": mp[2], "x": x, "y": y},
				"out": {"sample": t.sample(x, y), "normal": v2(t.normal(x, y)), "mat": t.mat(int(floor(x * 4.0)), int(floor(y * 4.0))), "top_at": t.top_at(x)}})
	w.write_case("terrain_island_sample", SRC, items)


# ------------------------------------------------------------------ sim.gd

## [x, y, vx, vy, ground, facing, walking, jet, fuel, flew, rest_t, dmg]
static func unit_state(u, dmg: int) -> Array:
	return [u.x, u.y, u.vx, u.vy, u.ground, u.facing, u.walking, u.jet, u.fuel, u.flew, u.rest_t, dmg]


func _sim(w) -> void:
	const SRC := "games/artillery/sim.gd"
	var terrains: Array = []
	for mp in MAPS:
		terrains.append(make_terrain(mp[0], mp[1], mp[2]))

	# fits / supported / surface_below at random points.
	var items: Array = []
	for mi in MAPS.size():
		var t = terrains[mi]
		for k in 80:
			var x: float = g.randf_range(-1.0, t.width_m() + 1.0)
			var y := g.randf_range(0.0, 35.0)
			var drop: float = [0.5, 1.2, 4.0, 40.0][k % 4]
			items.append({"id": "probe %d#%d" % [mi, k], "in": {"map": MAPS[mi][0], "seed": MAPS[mi][1], "squads": MAPS[mi][2], "x": x, "y": y, "drop": drop},
				"out": {"fits": Sim.fits(t, x, y), "supported": Sim.supported(t, x, y), "surface_below": num(Sim.surface_below(t, x, y, drop))}})
	w.write_case("sim_probe", SRC, items)

	# Units: a script of controls per step; state after every step.
	items = []
	for mi in MAPS.size():
		var t = terrains[mi]
		for k in 5:
			var u = Sim.Unit.new()
			u.id = 1
			var x: float = g.randf_range(3.0, t.width_m() - 3.0)
			u.x = x
			u.y = t.top_at(x) + (0.0 if k % 3 != 2 else g.randf_range(0.5, 6.0))
			u.ground = k % 3 != 2
			u.facing = 1 if k % 2 == 0 else -1
			var start := {"x": u.x, "y": u.y, "ground": u.ground, "facing": u.facing}
			var ops: Array = []
			var states: Array = []
			for step in 160:
				var r := g.randf()
				var op: Array
				if r < 0.04:
					op = ["jump", g.randf() < 0.4]
					Sim.jump(u, op[1])
				elif r < 0.07:
					op = ["knock", snappedf(g.randf_range(-15.0, 15.0), 0.01), snappedf(g.randf_range(-2.0, 18.0), 0.01)]
					Sim.knock(u, Vector2(op[1], op[2]))
				elif r < 0.09:
					op = ["jet", snappedf(g.randf_range(0.5, 5.0), 0.01)]
					u.jet = true
					u.fuel = op[1]
				else:
					op = ["none"]
				var dir: int = [0, 0, 1, -1][(step / 30 + k) % 4]
				var thrust := Vector2(snappedf(g.randf_range(-1.0, 1.0), 0.01), snappedf(g.randf_range(-0.3, 1.0), 0.01)) if u.jet else Vector2.ZERO
				var dmg := Sim.step_unit(t, u, dir, thrust, Sim.DT)
				ops.append([op, dir, v2(thrust)])
				states.append(unit_state(u, dmg))
			items.append({"id": "unit %d#%d" % [mi, k], "in": {"map": MAPS[mi][0], "seed": MAPS[mi][1], "squads": MAPS[mi][2], "start": start, "ops": ops},
				"out": states})
	w.write_case("sim_units", SRC, items)

	# Shots: predict() over many launches, with and without units, bounce, fuse.
	items = []
	for mi in MAPS.size():
		var t = terrains[mi]
		var units: Array = []
		var udata: Array = []
		for k in 6:
			var u = Sim.Unit.new()
			u.id = k + 1
			u.x = g.randf_range(3.0, t.width_m() - 3.0)
			u.y = t.top_at(u.x)
			u.alive = k != 5
			units.append(u)
			udata.append({"id": u.id, "x": u.x, "y": u.y, "alive": u.alive})
		for k in 60:
			var x: float = g.randf_range(2.0, t.width_m() - 2.0)
			var y: float = t.top_at(x) + g.randf_range(0.8, 3.0)
			var ang := g.randf_range(-0.5, PI + 0.5)
			var sp := g.randf_range(2.0, 32.0)
			var v := Vector2(cos(ang), sin(ang)) * sp
			var wind := snappedf(g.randf_range(-6.0, 6.0), 0.1)
			var wind_k: float = [1.0, 0.0, 0.35][k % 3]
			var bounce := 0.45 if k % 4 == 1 else 0.0
			var fuse := float(g.randi_range(1, 5)) if bounce > 0.0 else -1.0
			var with_units := k % 2 == 0
			var owner := g.randi_range(0, 6)
			var max_t: float = [8.0, 7.0, 2.0][k % 3]
			var step: float = [Sim.DT, 1.0 / 30.0][k % 5 / 4]
			var r: Dictionary = Sim.predict(t, x, y, v, wind, wind_k, bounce, fuse, Terrain.SEA0, units if with_units else [], owner, max_t, step)
			items.append({"id": "predict %d#%d" % [mi, k],
				"in": {"map": MAPS[mi][0], "seed": MAPS[mi][1], "squads": MAPS[mi][2], "units": udata if with_units else [],
					"x": x, "y": y, "v": v2(v), "wind": wind, "wind_k": wind_k, "bounce": bounce, "fuse": fuse, "owner": owner,
					"max_t": max_t, "step": step},
				"out": {"p": v2(r.p), "t": r.t, "how": r.how}})
	w.write_case("sim_predict", SRC, items)

	# One shot stepped by hand: every step's state (finds the first step that differs).
	items = []
	for mi in [0, 2, 3]:
		var t = terrains[mi]
		for k in 8:
			var s := Sim.Shot.new()
			s.x = g.randf_range(5.0, t.width_m() - 5.0)
			s.y = t.top_at(s.x) + 2.0
			var ang := g.randf_range(0.2, PI - 0.2)
			var sp := g.randf_range(8.0, 30.0)
			s.vx = cos(ang) * sp
			s.vy = sin(ang) * sp
			s.bounce = 0.45 if k % 2 == 1 else 0.0
			s.fuse = 3.0 if k % 2 == 1 else -1.0
			s.wind_k = 1.0
			s.hits_units = false
			var start := {"x": s.x, "y": s.y, "vx": s.vx, "vy": s.vy, "bounce": s.bounce, "fuse": s.fuse}
			var wind := snappedf(g.randf_range(-5.0, 5.0), 0.1)
			var steps: Array = []
			for i in 400:
				var res := Sim.step_shot(t, s, wind, Terrain.SEA0, [], Sim.DT)
				steps.append([s.x, s.y, s.vx, s.vy, s.resting, res])
				if res != "":
					break
			items.append({"id": "shot %d#%d" % [mi, k], "in": {"map": MAPS[mi][0], "seed": MAPS[mi][1], "squads": MAPS[mi][2], "start": start, "wind": wind},
				"out": steps})
	w.write_case("sim_shot_steps", SRC, items)

	# Hitscan traces.
	items = []
	for mi in MAPS.size():
		var t = terrains[mi]
		var units: Array = []
		var udata: Array = []
		for k in 8:
			var u = Sim.Unit.new()
			u.id = k + 1
			u.x = g.randf_range(3.0, t.width_m() - 3.0)
			u.y = t.top_at(u.x)
			u.alive = k != 7
			units.append(u)
			udata.append({"id": u.id, "x": u.x, "y": u.y, "alive": u.alive})
		for k in 40:
			var fu: Sim.Unit = units[k % 8]
			var from := Vector2(fu.x, fu.y + 0.9)
			var tgt: Sim.Unit = units[(k * 3 + 1) % 8]
			var dir := Vector2(tgt.x, tgt.y + 0.6) - from if k % 3 != 2 else Vector2(g.randf_range(-1, 1), g.randf_range(-1, 1))
			var length: float = [36.0, 10.0, 200.0, 0.05][k % 4]
			var r: Dictionary = Sim.trace(t, from, dir, length, units, fu.id)
			items.append({"id": "trace %d#%d" % [mi, k],
				"in": {"map": MAPS[mi][0], "seed": MAPS[mi][1], "squads": MAPS[mi][2], "units": udata, "from": v2(from), "dir": v2(dir), "length": length, "owner": fu.id},
				"out": {"p": v2(r.p), "unit": r.unit, "miss": r.get("miss", false)}})
	w.write_case("sim_trace", SRC, items)

	# Blasts on a unit (no terrain).
	items = []
	for k in 400:
		var u = Sim.Unit.new()
		u.x = snappedf(g.randf_range(-5.0, 5.0), 0.01)
		u.y = snappedf(g.randf_range(-5.0, 5.0), 0.01)
		u.alive = true
		var c := Vector2(snappedf(g.randf_range(-4.0, 4.0), 0.01), snappedf(g.randf_range(-4.0, 4.0), 0.01))
		if k < 10:
			c = Vector2(u.x, u.y + 0.6 + 0.01 * k)
		var r: float = [2.6, 0.9, 2.2, 3.0][k % 4]
		var dmg: int = [45, 25, 30, 50][k % 4]
		var kv: float = [14.0, 12.0, 11.0, 15.0][k % 4]
		var res: Array = Sim.blast_on(u, c, r, dmg, kv)
		items.append({"id": "blast#%d" % k, "in": {"x": u.x, "y": u.y, "c": v2(c), "r": r, "dmg": dmg, "knock": kv},
			"out": {"dmg": res[0], "knock": v2(res[1])}})
	w.write_case("sim_blast", SRC, items)
