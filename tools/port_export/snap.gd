extends RefCounted
## Golden cases: the network core of phase 2 (port/PHASE2.md; C#: port/core/Net, port/core/Gd/GdQuat.cs,
## port/core/Feel/CrispMove.cs; tests: port/tests/Net/SnapshotTests.cs, PlayerMoveTests.cs).
##   quat:   Godot's Quaternion.normalized / slerp (the ramps and the puppet follow use them).
##   send:   scripts/game.gd _send_snapshot / snap_refresh on a game.gd subclass whose _snap_out records the chunks.
##   recv:   scripts/game.gd _c_snap / _apply_jumps / _apply_ramps on a client game.gd, with puppets that follow
##           their target as player.gd:304-307 (rate 18) and kinematic.gd:51-54 (rate 20) do (those three lines
##           are copied verbatim into FakePuppet.follow: they sit inside _physics_process with the visuals).
##   zones:  scripts/lobby/casino_area.gd zone_of_entity / zone_of_peer.
##   crisp:  scripts/entities/player.gd _crisp_push (a player.gd instance, not in a tree).
##   pk_air: scripts/entities/player.gd _pk_air.
## Fixed seeds; nothing is in a scene tree (the fakes are plain objects with the members game.gd reads).

const GameScript := preload("res://scripts/game.gd")
const PlayerScript := preload("res://scripts/entities/player.gd")
const CasinoArea := preload("res://scripts/lobby/casino_area.gd")
const Profiles := preload("res://scripts/feel/profiles.gd")


class SendGame extends "res://scripts/game.gd":
	var out: Array = []
	func _snap_out(z: String, b: Array) -> void:
		out.append([z, Array(b[0]), Array(b[1]), Array(b[2])])


class FakeMode extends Node3D:
	var net_zones := false
	var move_profile := "party"
	func net_zone(n) -> String:
		return n.zone
	func peer_zone(_pid: int) -> String:
		return ""


## (Plain objects, not nodes: nothing is inside a tree while the exporter runs, and game.gd only duck-types its
## entities: global_transform / global_position / global_basis, net_sync, net_flags, puppet, _tgt_*.)
class Posed extends RefCounted:
	var global_transform := Transform3D()
	var global_position: Vector3:
		get:
			return global_transform.origin
		set(v):
			global_transform.origin = v
	var global_basis: Basis:
		get:
			return global_transform.basis
		set(v):
			global_transform.basis = v
	func reset_physics_interpolation() -> void:
		pass


class FakeEnt extends Posed:
	var net_sync := true
	var net_flags := 0
	var zone := ""


class FakePuppet extends Posed:
	var puppet := true
	var net_flags := 0
	var rate := 18.0
	var _tgt_pos := Vector3.ZERO
	var _tgt_rot := Quaternion.IDENTITY
	func net_apply(p: Vector3, q: Quaternion, fl: int) -> void:
		_tgt_pos = p
		_tgt_rot = q
		net_flags = fl
	func follow(dt: float) -> void:
		var a := 1.0 - exp(-rate * dt)
		global_position = global_position.lerp(_tgt_pos, a)
		global_basis = Basis(global_basis.get_rotation_quaternion().slerp(_tgt_rot, a))


class G:
	var players_by_peer := {}
	var mode = null


static func _v(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func _canon(q: Quaternion) -> Quaternion:
	var s := q.w if q.w != 0.0 else (q.x if q.x != 0.0 else (q.y if q.y != 0.0 else q.z))
	return Quaternion(-q.x, -q.y, -q.z, -q.w) if s < 0.0 else q


static func _q(q: Quaternion) -> Array:
	return [q.x, q.y, q.z, q.w]


static func _rq(g: RandomNumberGenerator) -> Quaternion:
	if g.randf() < 0.5:
		return Quaternion(Vector3.UP, g.randf_range(-PI, PI))
	var ax := Vector3(g.randf_range(-1, 1), g.randf_range(-1, 1), g.randf_range(-1, 1)).normalized()
	if ax == Vector3.ZERO:
		ax = Vector3.UP
	return Quaternion(ax, g.randf_range(-PI, PI))


static func _rv(g: RandomNumberGenerator, r: float) -> Vector3:
	return Vector3(g.randf_range(-r, r), g.randf_range(-r, r) * 0.3, g.randf_range(-r, r))


func run(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 7702
	_quat(w, g)
	_send(w, g)
	_recv(w, g)
	_zones(w, g)
	_crisp(w, g)
	_pk_air(w, g)


func _quat(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 200:
		var q := Quaternion(g.randf_range(-2, 2), g.randf_range(-2, 2), g.randf_range(-2, 2), g.randf_range(-2, 2))
		items.append({"id": "normalized#%d" % k, "in": {"q": _q(q)}, "out": _q(q.normalized())})
	for k in 400:
		var a := _rq(g)
		var b := _rq(g)
		if k % 5 == 1:
			b = Quaternion(-b.x, -b.y, -b.z, -b.w)
		elif k % 5 == 2:
			b = (a * Quaternion(Vector3.UP, g.randf_range(-0.004, 0.004))).normalized()   # nearly the same: the linear path
		elif k % 5 == 3:
			b = a
		var t := g.randf_range(-0.2, 1.2) if k % 7 == 0 else g.randf()
		if k % 11 == 0:
			t = [0.0, 1.0, 0.5][k % 3]
		items.append({"id": "slerp#%d" % k, "in": {"a": _q(a), "b": _q(b), "t": t}, "out": _q(a.slerp(b, t))})
	w.write_case("quat", "Godot Quaternion.normalized / slerp", items)


func _send(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 12:
		var game := SendGame.new()
		var mode := FakeMode.new()
		mode.net_zones = k % 3 == 0
		game.mode = mode
		var n0 := 3 + g.randi_range(0, 30) if k % 4 != 3 else 40 + g.randi_range(0, 35)
		var next := 1
		var frames: Array = []
		var outs: Array = []
		for i in n0:
			var e := FakeEnt.new()
			e.global_transform = Transform3D(Basis(_rq(g)), _rv(g, 30.0))
			e.net_flags = g.randi_range(0, 3)
			e.net_sync = g.randf() > 0.08
			e.zone = ["yard", "casino", ""][g.randi_range(0, 2)] if mode.net_zones else ""
			game.entities[next] = e
			next += 1
		var nframes := 62 if k % 2 == 0 else 33
		for f in nframes:
			var refresh := g.randf() < 0.03
			if refresh:
				game.snap_refresh()
			# change the world: most still, some creep under / over the thresholds, some jump, flags, zones, spawns
			for id in game.entities.keys():
				var e: FakeEnt = game.entities[id]
				var r := g.randf()
				if r < 0.15:
					e.global_position += _rv(g, 0.6)
				elif r < 0.22:
					e.global_position += Vector3(0.001, 0, 0)        # 1 mm: under the 2 mm skip
				elif r < 0.27:
					e.global_position += Vector3(0, 0.003, 0)        # 3 mm: over it
				elif r < 0.32:
					e.global_basis = Basis(e.global_basis.get_rotation_quaternion() * Quaternion(Vector3.UP, 0.002))   # under the turn skip
				elif r < 0.37:
					e.global_basis = Basis(e.global_basis.get_rotation_quaternion() * Quaternion(Vector3.UP, 0.02))    # over it
				elif r < 0.40:
					e.net_flags = g.randi_range(0, 3)
				elif r < 0.41:
					e.net_sync = not e.net_sync
				elif r < 0.42 and mode.net_zones:
					e.zone = ["yard", "casino", ""][g.randi_range(0, 2)]
				elif r < 0.43:
					game.entities.erase(id)   # despawned
			if g.randf() < 0.1:
				var e2 := FakeEnt.new()
				e2.global_transform = Transform3D(Basis(_rq(g)), _rv(g, 30.0))
				e2.zone = ["yard", "casino"][g.randi_range(0, 1)] if mode.net_zones else ""
				game.entities[next] = e2
				next += 1
			var ents: Array = []
			for id in game.entities:
				var e: FakeEnt = game.entities[id]
				var t: Transform3D = e.global_transform
				ents.append([id, e.net_sync, _v(t.origin), _q(t.basis.get_rotation_quaternion()), e.net_flags, e.zone])
			game.out = []
			game._send_snapshot()
			frames.append({"refresh": refresh, "ents": ents})
			outs.append(game.out)
		var kept: Array = game._snap_last.keys()
		items.append({"id": "send#%d (%d ents, zoned %s)" % [k, n0, mode.net_zones], "in": {"zoned": mode.net_zones, "frames": frames},
			"out": {"chunks": outs, "kept": kept}})
		mode.free()
		game.free()
	w.write_case("send", "scripts/game.gd", items)


func _puppets_out(game, ids: Array) -> Array:
	var o: Array = []
	for id in ids:
		var n = game.entities.get(id)
		if n == null:
			o.append(null)
			continue
		o.append([_v(n.global_position), _q(_canon(n.global_basis.get_rotation_quaternion())), _v(n._tgt_pos), _q(_canon(n._tgt_rot)), n.net_flags])
	return o


func _recv(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 30:
		var game = GameScript.new()
		var n0 := 2 + g.randi_range(0, 6)
		var ids: Array = []
		var init: Array = []
		for i in n0:
			var p := FakePuppet.new()
			p.global_transform = Transform3D(Basis(_rq(g)), _rv(g, 20.0))
			p._tgt_pos = p.global_position
			p._tgt_rot = p.global_basis.get_rotation_quaternion()
			p.rate = 20.0 if i % 3 == 2 else 18.0
			p.puppet = not (k % 10 == 9 and i == 0)   # (a non-puppet: jumps skip it)
			game.entities[i + 1] = p
			ids.append(i + 1)
			init.append([_v(p.global_position), _q(p._tgt_rot), p.rate, p.puppet])
		var ops: Array = []
		var outs: Array = []
		for s in 40:
			var r := g.randf()
			var op: Array
			if r < 0.4:
				var rid: Array = []
				var f: Array = []
				var fl: Array = []
				for id in ids:
					if g.randf() < 0.6:
						var n = game.entities.get(id)
						var base: Vector3 = n.global_position if n != null else Vector3.ZERO
						var p: Vector3 = base + (_rv(g, 25.0) if g.randf() < 0.15 else _rv(g, 0.8))
						var q := _rq(g) * (1.0 + g.randf_range(-0.01, 0.01))   # (slightly off unit: _c_snap normalizes)
						rid.append(id)
						f.append_array([p.x, p.y, p.z, q.x, q.y, q.z, q.w])
						fl.append(g.randi_range(0, 255))
				if g.randf() < 0.05:
					rid.append(99)   # an id this client doesn't have (not spawned yet)
					f.append_array([1.0, 2.0, 3.0, 0.0, 0.0, 0.0, 1.0])
					fl.append(5)
				var pf := PackedFloat32Array(f)
				game._c_snap(PackedInt32Array(rid), pf, PackedInt32Array(fl))
				op = ["snap", rid, Array(pf), fl]
			elif r < 0.97:
				var dt: float = [1.0 / 60.0, 1.0 / 60.0, 1.0 / 30.0, 1.0 / 144.0, 0.05][g.randi_range(0, 4)]
				if not game._jumps.is_empty():
					game._apply_jumps()
				if not game._ramps.is_empty():
					game._apply_ramps(dt)
				for id in ids:
					var n = game.entities.get(id)
					if n != null and n.puppet:
						n.follow(dt)
				op = ["tick", dt]
			else:
				var gone: int = ids[g.randi_range(0, ids.size() - 1)]
				var n = game.entities.get(gone)
				game.entities.erase(gone)
				op = ["gone", gone]
			ops.append(op)
			var rk: Array = []
			for id in game._ramps:
				rk.append([id, game._ramps[id][4]])
			outs.append({"pup": _puppets_out(game, ids), "ramps": rk, "jumps": game._jumps.keys()})
		items.append({"id": "recv#%d (%d puppets)" % [k, n0], "in": {"init": init, "ops": ops}, "out": outs})
		game.free()
	w.write_case("recv", "scripts/game.gd", items)


func _zones(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 120:
		var ca = CasinoArea.new()
		var gg := G.new()
		ca.game = gg
		var inside: Array = []
		for pid in [1, 2, 3, 4, 900, 901]:
			if g.randf() < 0.4:
				ca.zones[pid] = true
				inside.append(pid)
			if g.randf() < 0.7:
				gg.players_by_peer[pid] = true
		var kind := g.randi_range(0, 3)
		var peer: int = [1, 2, 3, 4, 900, 901][g.randi_range(0, 5)]
		var meta = null
		var dzone = null
		var ent: Object
		if kind == 0:
			var pe := FakePlayer.new()
			pe.peer_id = peer
			pe.set_meta("is_player", true)
			ent = pe
		elif kind == 1:
			meta = ["casino", "yard", "attic", ""][g.randi_range(0, 3)]
			ent = Node3D.new()
			ent.set_meta("zone", meta)
		elif kind == 2:
			dzone = ["casino", "yard", ""][g.randi_range(0, 2)]
			var de := FakeData.new()
			de.data = {"zone": dzone}
			ent = de
		else:
			ent = Node3D.new()
		var z: String = ca.zone_of_entity(ent)
		var pq: int = [1, 2, 3, 4, 900, 901, 77][g.randi_range(0, 6)]
		var pz: String = ca.zone_of_peer(pq)
		items.append({"id": "zones#%d" % k, "in": {"inside": inside, "bodies": gg.players_by_peer.keys(), "kind": kind, "peer": peer,
			"meta": meta, "dzone": dzone, "ask": pq}, "out": {"entity": z, "peer": pz}})
		if ent is Node:
			ent.free()
		ca.free()
	w.write_case("zones", "scripts/lobby/casino_area.gd", items)


class FakePlayer extends RefCounted:
	var peer_id := 0


class FakeData extends RefCounted:
	var data := {}


func _crisp(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 40:
		var p = PlayerScript.new()
		p.mass = 60.0
		var pn: String = ["shooter", "platformer"][k % 2]
		var pf: Dictionary = Profiles.MOVE[pn]
		var steps: Array = []
		var outs: Array = []
		var hv := Vector3(g.randf_range(-6, 6), 0, g.randf_range(-6, 6)) if k % 3 == 0 else Vector3.ZERO
		var mv := Vector3.ZERO
		for s in 50:
			if g.randf() < 0.2:
				var a := g.randf_range(-PI, PI)
				var m: float = [0.0, 1.0, 1.0, g.randf()][g.randi_range(0, 3)]
				mv = Vector3(cos(a), 0, sin(a)) * m
			var spd: float = float(pf.walk) * ([1.0, 1.0, float(pf.sprint), 0.85][g.randi_range(0, 3)])
			var dt: float = 1.0 / 60.0 if g.randf() < 0.85 else [1.0 / 30.0, 0.01][g.randi_range(0, 1)]
			var cont := g.randf() < 0.9
			p._crisp_frame = Engine.get_physics_frames() - 1 if cont else -10
			var push: Vector3 = p._crisp_push(mv, hv, spd, pf, dt)
			outs.append([_v(push), _v(p._crisp_own), _v(p._crisp_nv), _v(p._crisp_dv)])
			steps.append([_v(mv), _v(hv), spd, dt, cont])
			# the world's answer: mostly what we asked, sometimes a shove or a wall
			var nv: Vector3 = p._crisp_nv
			var r := g.randf()
			if r < 0.1:
				nv += Vector3(g.randf_range(-4, 4), 0, g.randf_range(-4, 4))
			elif r < 0.15:
				nv *= 0.3
			hv = nv
		items.append({"id": "crisp#%d %s" % [k, pn], "in": {"profile": pn, "mass": 60.0, "steps": steps}, "out": outs})
		p.free()
	w.write_case("crisp", "scripts/entities/player.gd", items)


func _pk_air(w, g: RandomNumberGenerator) -> void:
	var items: Array = []
	for k in 300:
		var p = PlayerScript.new()
		p.mass = 60.0
		var gg := G.new()
		var md := FakeMode.new()
		md.move_profile = ["party", "shooter", "platformer"][k % 3]
		gg.mode = md
		p.game = gg
		p._air_cap = g.randf_range(0.0, 11.0)
		var a := g.randf_range(-PI, PI)
		var mv: Vector3 = Vector3(cos(a), 0, sin(a)) * float([0.0, 1.0, g.randf()][g.randi_range(0, 2)])
		var hv := Vector3(g.randf_range(-9, 9), 0, g.randf_range(-9, 9))
		var walk: float = float(Profiles.MOVE[md.move_profile].walk) * [1.0, 0.85][g.randi_range(0, 1)]
		var dt: float = 1.0 / 60.0
		var f: Vector3 = p._pk_air(mv, hv, walk, dt)
		items.append({"id": "pk_air#%d %s" % [k, md.move_profile], "in": {"profile": md.move_profile, "air_cap": p._air_cap, "mv": _v(mv),
			"hv": _v(hv), "walk": walk, "dt": dt, "mass": 60.0}, "out": _v(f)})
		p.free()
		md.free()
	w.write_case("pk_air", "scripts/entities/player.gd", items)
