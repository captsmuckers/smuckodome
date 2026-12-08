extends RefCounted
## casino_area_batch (review 2, 1c): does static batching (scripts/lobby/casino/batch.gd) lose any part of the
## casino on a client? The host and two real clients (headless children, no --bot): "Batch" (batching on) and
## "NoBatch" (--no-batch). Both go down, back up, down again, then stand at every table for a moment (so each
## table runs as a near table). Then each client writes what it draws under the casino: every shown mesh and every
## MultiMesh instance as (mesh, position, colour). The host compares the two lists: a part folded into a batch
## must still be drawn at the same place in the same colour, and nothing may be left over on either side. Each
## client's SCRIPT ERRORs are counted too (a part a script reached after it was folded would show up there).
## Driven from scripts/lobby/casino_area_lab.gd (the same /root node and client spawning).

const L = preload("res://scripts/lobby/casino/layout.gd")
const Batch = preload("res://scripts/lobby/casino/batch.gd")
const NAMES := ["Batch", "NoBatch"]

var lab           # casino_area_lab.gd
var ids := {}
var spots: Array = []
var si := 0
var dir := ""


func _init(l) -> void:
	lab = l
	dir = ProjectSettings.globalize_path("user://batch_cmp%s/" % Net.Wallet.lab_tag())


## Host: the clients' extra command line: [engine args, user args (after "--")].
func client_args(nm: String) -> Array:
	var u := PackedStringArray(["--batch-dir=" + dir])
	if nm == "NoBatch":
		u.append("--no-batch")
	return [PackedStringArray(["--log-file", dir + nm + ".log"]), u]


func prepare() -> void:
	DirAccess.make_dir_recursive_absolute(dir)
	var d := DirAccess.open(dir)
	if d != null:
		for f in d.get_files():
			d.remove(f)


func host_tick() -> void:
	var game = lab.game
	var A = lab._area()
	var m: Dictionary = lab.m
	match lab.step:
		0:
			if A == null or lab.t < 1.0:
				return
			for pid in Net.players:
				var nm := str(Net.players[pid].get("name", ""))
				if nm in NAMES and game.players_by_peer.has(pid):
					ids[nm] = pid
			if ids.size() < 2:
				return
			_all(func(p): A.go_in(p))
			lab._next()
		1, 4:
			if _loaded(A):
				m["loaded_%d" % lab.step] = snappedf(lab.since(), 0.1)
				lab._next()
			elif lab.since() > 40.0:
				m["never_loaded"] = lab.step
				lab._report(false)
		2:
			if lab.since() > 2.0:
				_all(func(p): A.go_out(p))
				lab._next()
		3:
			if lab.since() > 2.0:
				_all(func(p): A.go_in(p))
				lab._next()
		5:
			var c = game.mode.casino
			spots.clear()
			for tid in c.tables:
				var at := _center(c.tables[tid])
				var ok := false
				for off in [Vector3.ZERO, Vector3(-3.2, 0, 0), Vector3(0, 0, -3.2), Vector3(-3.2, 0, -3.2), Vector3(-5, 0, 0),
						Vector3(0, 0, -5), Vector3(-1.6, 0, -1.6)]:
					if L.inside(at + off + Vector3(1.6, 1.2, 1.6)):
						spots.append([str(tid), at + off])
						ok = true
						break
				if not ok:
					m["skipped"] = (m.get("skipped", []) as Array) + [str(tid)]   # (no floor spot near its parts' middle)
			m["tables"] = spots.size()
			si = 0
			lab._next()
		6:   # every table: stand next to it for 1.5 s
			if si < spots.size() and (si == 0 and lab.since() < 0.1 or lab.since() > 1.5):
				var at: Vector3 = spots[si][1]
				var k := 0
				for nm in NAMES:
					var p = game.players_by_peer.get(ids[nm])
					if p != null:
						game.mode.respawn(p, at + Vector3(1.6 + k * 0.7, 1.2, 1.6))
					k += 1
				si += 1
				lab._st = lab.t
			elif si >= spots.size() and lab.since() > 1.5:
				FileAccess.open(dir + "dump", FileAccess.WRITE).store_string("1")
				lab._next()
		7:
			if FileAccess.file_exists(dir + "Batch.done") and FileAccess.file_exists(dir + "NoBatch.done"):
				lab._next()
			elif lab.since() > 30.0:
				m["no_dump"] = true
				lab._report(false)
		8:
			if lab.since() > 2.0:   # (the clients have quit: their logs are complete)
				_compare()


func _all(f: Callable) -> void:
	for nm in NAMES:
		var p = lab.game.players_by_peer.get(ids[nm])
		if p != null:
			f.call(p)


func _loaded(A) -> bool:
	for nm in NAMES:
		if not A.loaded.has(ids[nm]):
			return false
	return true


## The middle of a table's drawn parts (tables build in place under a node at the origin).
func _center(n: Node) -> Vector3:
	var sum := Vector3.ZERO
	var k := 0
	var stack: Array = [n]
	while not stack.is_empty():
		var x: Node = stack.pop_back()
		for c in x.get_children():
			stack.append(c)
		if x is VisualInstance3D:
			sum += (x as Node3D).global_position
			k += 1
	return sum / k if k > 0 else (n as Node3D).global_position


func _compare() -> void:
	var m: Dictionary = lab.m
	var a := _read("Batch")
	var b := _read("NoBatch")
	# 0. what moves (or blinks) in each build: drawn differently 1 s later
	var mov_a := _changed(a.parts, a.get("parts2", []))
	var mov_b := _changed(b.parts, b.get("parts2", []))
	# 1. every folded part that holds still is drawn by the batch exactly where, how big and what colour the
	# plain build has it (a part the plain build moves or blinks but the batch froze shows up here)
	var full := _count(b.parts)
	var a2 := _count(a.get("parts2", []))
	var bad_fold: Array = []
	var moving_fold := 0
	for e in a.folded:
		if int(a2.get(e, 0)) == 0:
			moving_fold += 1   # (its anchor moves it: the batch moves with it)
		elif int(full.get(e, 0)) > 0:
			full[e] -= 1
		else:
			bad_fold.append(e)
	m["moving_batch"] = mov_a
	m["moving_nobatch"] = mov_b
	m["folded_moving_with_anchor"] = moving_fold
	# 2. nothing more or less is drawn (colour aside: blinking lamps and moving dice differ by the moment)
	var shape_b := _count(b.parts.map(_shape))
	var only_a: Array = []
	for e in a.parts.map(_shape):
		if int(shape_b.get(e, 0)) > 0:
			shape_b[e] -= 1
		else:
			only_a.append(e)
	var only_b: Array = []
	for e in shape_b:
		for i in int(shape_b[e]):
			only_b.append(e)
	m["parts_batch"] = a.parts.size()
	m["parts_nobatch"] = b.parts.size()
	m["folded"] = a.folded.size()
	m["batched"] = a.stats.get("batched", 0)
	m["multimeshes"] = a.stats.get("multimeshes", 0)
	m["nobatch_batched"] = b.stats.get("batched", 0)
	m["fold_mismatch"] = bad_fold.size()
	m["fold_mismatch_sample"] = bad_fold.slice(0, 8)
	# by mesh and place (to 0.5 m): what the two builds don't share, beyond the moment's motion
	var kb := _count(b.parts.map(_kind))
	var ka := _count(a.parts.map(_kind))
	var kd := {}
	for k in kb.keys() + ka.keys():
		var d := int(kb.get(k, 0)) - int(ka.get(k, 0))
		if d != 0:
			kd[k] = d
	m["kinds_differ"] = kd
	m["only_nobatch"] = only_b.size()
	m["only_batch"] = only_a.size()
	m["only_nobatch_sample"] = only_b.slice(0, 8)
	m["only_batch_sample"] = only_a.slice(0, 8)
	m["errors_batch"] = _errors("Batch")
	m["errors_nobatch"] = _errors("NoBatch")
	# The two builds differ only where things move or blink (both animate about as many parts: the batch froze
	# none) and by what the moment shows: the cross table's cars come into view and go (a car = 6 parts, and its
	# bonk car stands still while shown). A part batching lost would be missing for good: many more than that.
	var gap := absi(a.parts.size() - b.parts.size())
	lab._report(int(m.folded) > 0 and int(m.nobatch_batched) == 0 and bad_fold.size() <= 6 and gap <= 12
		and only_b.size() <= maxi(mov_a, mov_b) + 12 and absi(mov_a - mov_b) <= maxi(mov_a, mov_b) / 4 + 12
		and int(m.errors_batch) <= int(m.errors_nobatch))


## How many entries of the first list aren't in the second (a multiset difference).
func _changed(x: Array, y: Array) -> int:
	var c := _count(y)
	var n := 0
	for e in x:
		if int(c.get(e, 0)) > 0:
			c[e] -= 1
		else:
			n += 1
	return n


func _count(list: Array) -> Dictionary:
	var d := {}
	for e in list:
		d[e] = int(d.get(e, 0)) + 1
	return d


func _kind(e: String) -> String:
	var p := e.split("|")
	var v := str(p[1]).trim_prefix("(").trim_suffix(")").split_floats(",")
	return "%s@%d,%d" % [p[0].substr(0, 18), roundi(v[0] / 2.0) * 2, roundi(v[2] / 2.0) * 2] if v.size() == 3 else p[0]


func _shape(e: String) -> String:
	return e.substr(0, e.rfind("|"))


func _read(nm: String) -> Dictionary:
	var j = JSON.parse_string(FileAccess.get_file_as_string(dir + nm + ".json"))
	return j if j is Dictionary else {"parts": [], "folded": [], "stats": {}}


func _errors(nm: String) -> int:
	return FileAccess.get_file_as_string(dir + nm + ".log").count("SCRIPT ERROR")


# ------------------------------------------------------------------ the clients

var _snap1 = null
var _ticks := 0


## A client: when the host says so, two snapshots of what it draws 1 s apart (the second tells what moves),
## then quit (so the log file is complete).
func client_tick() -> void:
	var bd := ""
	for a in OS.get_cmdline_user_args():
		if str(a).begins_with("--batch-dir="):
			bd = str(a).substr(12)
	if bd == "" or not FileAccess.file_exists(bd + "dump"):
		return
	var c = lab.game.mode.get("casino") if lab.game != null and lab.game.mode != null else null
	if c == null:
		return
	_ticks += 1
	if _snap1 == null:
		_snap1 = _snapshot(c)
		_ticks = 0
		return
	if _ticks < 60 or _ticks > 60:
		return
	var s2 := _snapshot(c)
	var nm := str(Net.local_name)
	var st: Dictionary = (c.batcher.stats as Dictionary).duplicate() if c.get("batcher") != null else {}
	var f := FileAccess.open(bd + nm + ".json", FileAccess.WRITE)
	f.store_string(JSON.stringify({"parts": _snap1.parts, "folded": _snap1.folded, "parts2": s2.parts, "stats": st}))
	f.close()
	FileAccess.open(bd + nm + ".done", FileAccess.WRITE).store_string("1")
	lab.get_tree().quit()


func _snapshot(c: Node) -> Dictionary:
	var parts: Array = []
	var folded: Array = []
	var stack: Array = [c]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for ch in n.get_children():
			stack.append(ch)
		if n is MeshInstance3D and (n as MeshInstance3D).is_visible_in_tree() and (n as MeshInstance3D).mesh != null:
			var mi := n as MeshInstance3D
			var col = mi.material_override.albedo_color if mi.material_override is StandardMaterial3D else null
			parts.append(_entry(mi.mesh, mi.global_transform, col))
		elif n is MultiMeshInstance3D and (n as MultiMeshInstance3D).is_visible_in_tree():
			var mmi := n as MultiMeshInstance3D
			var mm := mmi.multimesh
			if mmi.has_meta("lab_parts"):   # (a batch: what was folded into it; headless MultiMeshes keep no data)
				var lp: Array = mmi.get_meta("lab_parts")
				if lp.size() != mm.instance_count:
					parts.append("COUNT MISMATCH %d/%d" % [lp.size(), mm.instance_count])
				for e in lp:
					var en := _entry(mm.mesh, mmi.global_transform * (e[0] as Transform3D), e[1])
					parts.append(en)
					folded.append(en)
			else:
				for i in mm.instance_count:
					parts.append(_entry(mm.mesh, mmi.global_transform * mm.get_instance_transform(i),
						mm.get_instance_color(i) if mm.use_colors else null))
	return {"parts": parts, "folded": folded}


func _entry(mesh: Mesh, xf: Transform3D, col) -> String:
	var key := ""
	if mesh is BoxMesh or mesh is CylinderMesh or mesh is SphereMesh or mesh is TorusMesh:
		key = Batch._mesh_key(mesh)
	else:
		key = mesh.resource_path if mesh.resource_path != "" else mesh.get_class()
	var o := xf.origin.snapped(Vector3(0.02, 0.02, 0.02))
	var s := xf.basis.get_scale().snapped(Vector3(0.02, 0.02, 0.02))
	var c := "-" if col == null else (col as Color).to_html()
	return "%s|%s|%s|%s" % [key, o, s, c]
