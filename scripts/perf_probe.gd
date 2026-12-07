extends Node
## Performance probe (2026-12-05, PC perf pass): --perf=OUT.json on any client or host.
##   --perf-warm=S    seconds to wait before sampling (default 25)
##   --perf-secs=S    seconds to sample (default 60)
##   --perf-ablate    after the sample, time each script's _process by switching its nodes off for a while
##                    (how much the frame's _process time drops = what that script costs); listed under "scripts"
##   --perf-keep      don't quit after writing (default: quit)
##   --perf-enter=S   (casino smoke runs, a client named Late*) ask the server to take this client into SMOKO'S at
##                    S seconds, and report that entry: every frame for 6 s after it ("entry": worst, frames over
##                    50 ms, the build breakdown from casino_area.gd entry_prof). Set warm past it for the casino's
##                    steady state.
## Every frame: the time all _process callbacks took this frame ("proc_ms": a Stamp node with the lowest
## process_priority marks the start, this probe (highest) the end), the whole frame time, node count, draw calls,
## primitives. NOTE Performance.TIME_PROCESS is NOT per frame: Godot reports the WORST process step of the last
## second, refreshed once a second (main.cpp process_max), and it includes the render submit on a real GPU.
## It's kept as "engine_proc_max1s_*" to compare with the 2026-12-05 PC run (whose "_process ms" was this).
## Frames over 100 ms are listed with the time and the mode then running ("spikes"), so a freeze on a mode
## change shows up. Tools: tools/perf_mode.sh (server + bots + one probed client), lab perf_yard / perf_casino.

var out_path := ""
var warm := 25.0
var secs := 60.0
var ablate := false
var keep := false
var subtrees := false
## --perf-no-casino: hide + stop SMUCKO'S on this client before sampling (dev: the yard as if the casino were
## its own on-demand level; it's 140 m away but in front of the yard camera, so it's drawn from the yard)
var no_casino := false
var _exps := ""
var enter_at := -1.0
var _entry_t0 := -1.0
var _entry: Array = []          # [t since the request, frame ms, _process ms]
var _objs: PackedFloat32Array = []

var _t := 0.0
var _proc: PackedFloat32Array = []
var _phys: PackedFloat32Array = []
var _frame: PackedFloat32Array = []
var _draw: PackedFloat32Array = []
var _prims: PackedFloat32Array = []
var _nodes: PackedInt32Array = []
var _spikes: Array = []
var _last_us := 0
var _t0 := 0             # this frame's first _process (Stamp)
var _script_ms := 0.0    # the last frame's _process total
var _eng: PackedFloat32Array = []
var _win_max := 0.0      # the worst frame of the last _avg_proc window
var _slow: Array = []    # [t, ms] of frames whose _process took over 6 ms
var _done := false
## --perf-reload=N (on a --host): after the warm-up, switch to the yard and back to the start mode N times
## (the server's own load path, game.server_load_mode), timing each switch ("reloads").
var reloads := 0
var _reload_ms: Array = []
## The perf labs (Net.lab perf_*), run by lab.sh as one headless --host:
##   perf_yard    the yard with the host + LAB_BODIES walking lab bodies, SMUCKO'S switched off (it's becoming its
##                own on-demand level): the frame's _process average under YARD_PROC_MS and the yard's nodes
##                (SMUCKO'S not counted) under YARD_NODES.
##   perf_return  yard -> a match -> back to the yard, twice: the worst switch back (that frame + the next) under
##                RETURN_MS (the 2026-12-05 PC run froze ~1.2 s here; ~0.4 s headless on the dev VM, most of it the casino).
##   perf_hud     the yard, vote menu closed (perf 2026-12-07: the 5 Hz HUD update restyled all 27 vote cards, ~5 ms
##                each on the owner's PC): one hud.set_hud under HUD_MS, and no vote card restyled by 50 of them.
## Thresholds are generous (several times today's numbers on the dev VM: perf labs run alone, on the SERIAL list)
## so only a real regression trips them.
const YARD_PROC_MS := 5.0
const YARD_NODES := 6000
const RETURN_MS := 1500.0
const HUD_MS := 0.5
const LAB_BODIES := 11
var lab := ""
var still_bodies := 0
var _bodies_done := false


class Stamp extends Node:
	var probe
	func _init(p) -> void:
		probe = p
		name = "PerfStamp"
		process_priority = -1000000
		process_mode = Node.PROCESS_MODE_ALWAYS
	func _process(_dt: float) -> void:
		probe._t0 = Time.get_ticks_usec()


func _init(path: String, opts: Dictionary) -> void:
	out_path = path
	warm = float(opts.get("perf-warm", 25.0))
	secs = float(opts.get("perf-secs", 60.0))
	ablate = opts.has("perf-ablate")
	keep = opts.has("perf-keep")
	subtrees = opts.has("perf-subtrees")
	no_casino = opts.has("perf-no-casino")
	_exps = str(opts.get("perf-exp", ""))
	reloads = int(opts.get("perf-reload", 0))
	enter_at = float(opts.get("perf-enter", -1.0))
	still_bodies = int(opts.get("perf-bodies", 0))
	if still_bodies > 0:
		lab = "bodies"   # (drives _lab_bodies only; no LAB report: _finish checks for a perf_ lab)
	if Net.lab.begins_with("perf_"):   # the perf labs (./lab.sh perf_yard / perf_return): short, own numbers
		lab = Net.lab
		warm = 8.0
		secs = 12.0
		if lab == "perf_hud":
			secs = 2.0
		if lab == "perf_return":
			reloads = 2
		else:
			no_casino = true   # (SMUCKO'S is becoming its own on-demand level: the yard is judged without it)
	name = "PerfProbe"
	process_priority = 1000   # (last in the frame)
	process_mode = Node.PROCESS_MODE_ALWAYS


func _ready() -> void:
	add_child(Stamp.new(self))


func _process(_dt: float) -> void:
	var now := Time.get_ticks_usec()
	_script_ms = (now - _t0) / 1000.0 if _t0 > 0 else 0.0
	if _done:
		return
	var frame_ms := 0.0 if _last_us == 0 else (now - _last_us) / 1000.0
	_last_us = now
	_t += _dt
	if lab != "":
		_lab_bodies()
	if _t >= warm and _t <= warm + secs and _script_ms > 6.0 and _slow.size() < 200:
		_slow.append([snappedf(_t, 0.01), snappedf(_script_ms, 0.1)])
	if enter_at >= 0.0 and _t >= enter_at and _entry_t0 < 0.0:
		var area = _area()
		if area != null:
			_entry_t0 = _t
			area.rpc_id(1, "s_smoke_in")
	if _entry_t0 >= 0.0 and _t - _entry_t0 <= 6.0:
		_entry.append([snappedf(_t - _entry_t0, 0.001), snappedf(frame_ms, 0.1), snappedf(_script_ms, 0.1)])
	if frame_ms > 100.0:   # spikes are noted during the warm-up too (mode changes)
		_spikes.append({"t": snappedf(_t, 0.01), "ms": snappedf(frame_ms, 0.1), "mode": _mode_name(),
			"proc_ms": snappedf(_script_ms, 0.1)})
	if _t < warm:
		return
	if reloads > 0:
		var n := reloads
		reloads = 0
		_do_reloads(n)
	if no_casino:
		no_casino = false
		var g := get_tree().root.find_child("Game", true, false)
		var m = g.get("mode") if g != null else null
		var cas = m.get_node_or_null("Casino") if m != null else null
		if cas != null:
			cas.visible = false
			cas.process_mode = Node.PROCESS_MODE_DISABLED
	if _t > warm + secs:
		_finish()
		return
	_proc.append(_script_ms)
	_eng.append(Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0)
	_phys.append(Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000.0)
	_frame.append(frame_ms)
	_draw.append(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME))
	_prims.append(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME))
	_objs.append(Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME))
	_nodes.append(int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT)))


func _area():
	var g := get_tree().root.find_child("Game", true, false)
	var m = g.get("mode") if g != null else null
	return m.get_node_or_null("CasinoArea") if m != null and is_instance_valid(m) else null


## What one HUD update (game.gd _c_hud -> hud.set_hud, 5 a second) costs here, with the last HUD the server
## sent: the average and worst of 50 calls, and the objects (StyleBoxes, Themes...) each call leaves behind.
func _hud_cost() -> Dictionary:
	var g := get_tree().root.find_child("Game", true, false)
	var hud = g.get("hud") if g != null else null
	if hud == null or not (hud.get("last_hud") is Dictionary) or (hud.last_hud as Dictionary).is_empty():
		return {}
	var h: Dictionary = hud.last_hud
	var vm = hud.get("_vote")
	hud.set_hud(h)
	var themes := {}
	if vm != null and vm.get("cards") is Dictionary:
		for id in vm.cards:
			themes[id] = (vm.cards[id].button as Control).theme
	var o0 := Performance.get_monitor(Performance.OBJECT_COUNT)
	var tot := 0.0
	var worst := 0.0
	for i in 50:
		var t0 := Time.get_ticks_usec()
		hud.set_hud(h)
		var ms := (Time.get_ticks_usec() - t0) / 1000.0
		tot += ms
		worst = maxf(worst, ms)
	var restyled := 0   # vote cards given a new theme (new StyleBoxes) by those 50 identical updates
	for id in themes:
		if is_instance_valid(vm.cards[id].button) and (vm.cards[id].button as Control).theme != themes[id]:
			restyled += 1
	return {"restyled_cards": restyled, "cards": themes.size(), "ms_avg": snappedf(tot / 50.0, 0.001), "ms_max": snappedf(worst, 0.001),
		"objects_per_call": snappedf((Performance.get_monitor(Performance.OBJECT_COUNT) - o0) / 50.0, 0.01),
		"vote_menu_open": vm != null and vm.visible, "has_votes": h.has("votes")}


## The casino entry (--perf-enter): the worst frames in the 6 s after asking, and where the time went.
func _entry_report() -> Dictionary:
	if _entry.is_empty():
		return {}
	var worst := 0.0
	var over50 := 0
	var top: Array = _entry.duplicate()
	top.sort_custom(func(a, b): return a[1] > b[1])
	for e in _entry:
		worst = maxf(worst, float(e[1]))
		if float(e[1]) > 50.0:
			over50 += 1
	var area = _area()
	return {"worst_ms": worst, "frames_over_50": over50, "top": top.slice(0, 8),
		"area": area.entry_prof if area != null else {}}


## Visible (in tree) geometry by class: all, and SMUCKO'S alone.
func _count_visible() -> Dictionary:
	var g := get_tree().root.find_child("Game", true, false)
	var m = g.get("mode") if g != null else null
	var cas = m.get_node_or_null("Casino") if m != null and is_instance_valid(m) else null
	var out := {}
	var stack: Array = [[get_tree().root, false]]
	while not stack.is_empty():
		var e: Array = stack.pop_back()
		var n: Node = e[0]
		var in_cas: bool = e[1] or n == cas
		if n is Node3D and not (n as Node3D).visible:
			continue
		if n is CanvasItem and not (n as CanvasItem).visible:
			continue
		for ch in n.get_children():
			stack.append([ch, in_cas])
		if n is VisualInstance3D:
			var k := n.get_class()
			out[k] = int(out.get(k, 0)) + 1
			if in_cas:
				out["casino_" + k] = int(out.get("casino_" + k, 0)) + 1
	return out


func _mode_name() -> String:
	var g := get_tree().root.find_child("Game", true, false)
	if g == null:
		return ""
	var m = g.get("mode")
	if m == null or not is_instance_valid(m):
		return ""
	return str(m.get("title")) if m.get("title") != null else m.name


static func _stats(a: PackedFloat32Array) -> Dictionary:
	if a.is_empty():
		return {"avg": 0.0, "p50": 0.0, "p99": 0.0, "max": 0.0}
	var s := Array(a)
	s.sort()
	var sum := 0.0
	for v in s:
		sum += v
	return {"avg": snappedf(sum / s.size(), 0.01), "p50": snappedf(s[s.size() / 2], 0.01),
		"p99": snappedf(s[mini(s.size() - 1, int(s.size() * 0.99))], 0.01), "max": snappedf(s[-1], 0.01)}


func _finish() -> void:
	_done = true
	var nodes_now := int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT))
	var proc := _stats(_proc)
	var fr := _stats(_frame)
	var d := {"mode": _mode_name(), "frames": _proc.size(), "secs": secs,
		"proc_ms_avg": proc.avg, "proc_ms_p50": proc.p50, "proc_ms_p99": proc.p99, "proc_ms_max": proc.max,
		"engine_proc_max1s_avg": _stats(_eng).avg, "engine_proc_max1s_p99": _stats(_eng).p99,
		"phys_ms_avg": _stats(_phys).avg, "frame_ms_avg": fr.avg, "frame_ms_p99": fr.p99, "worst_ms": fr.max,
		"draw_avg": _stats(_draw).avg, "draw_max": _stats(_draw).max, "prims_avg": _stats(_prims).avg,
		"nodes": nodes_now, "nodes_max": (Array(_nodes).max() if not _nodes.is_empty() else nodes_now),
		"nodes_ex_casino": nodes_now - _casino_nodes(), "draw_est": _draw_estimate(),
		"hud": _hud_cost(), "objects_avg": _stats(_objs).avg, "visible": _count_visible(), "entry": _entry_report(),
		"processing_nodes": _count_processing(), "classes": _count_classes(), "spikes": _spikes, "slow_frames": _slow, "reloads": _reload_ms}
	if ablate:
		d["scripts"] = await _ablate()
	if subtrees:
		d["subtrees"] = await _ablate_subtrees()
	if _exps != "":
		d["exps"] = await _experiments()
	if lab.begins_with("perf_"):
		_lab_report(d)
		return
	var f := FileAccess.open(out_path, FileAccess.WRITE)
	if f != null:
		f.store_string(JSON.stringify(d, "  "))
		f.close()
	print("PERF %s proc_avg=%.2f p99=%.2f frame_avg=%.2f p99=%.2f max=%.2f engine_max1s=%.2f nodes=%d draw_avg=%.0f objs=%.0f spikes=%d -> %s" % [d.mode,
		proc.avg, proc.p99, fr.avg, fr.p99, fr.max, d.engine_proc_max1s_avg, nodes_now, d.draw_avg, d.objects_avg, _spikes.size(), out_path])
	if not d.entry.is_empty():
		print("PERF entry ", JSON.stringify(d.entry))
	print("PERF visible ", JSON.stringify(d.visible))
	print("PERF hud ", JSON.stringify(d.hud))
	if not keep:
		get_tree().quit()


## Nodes with _process or _physics_process switched on, by script (or class when there's no script).
func _groups() -> Dictionary:
	var g := {}
	var stack: Array = [get_tree().root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for c in n.get_children():
			stack.append(c)
		if n == self or not (n.is_processing() or n.is_physics_processing()):
			continue
		var s: Script = n.get_script()
		var key := (s.resource_path if s.resource_path != "" else "inner:" + str(s.get_instance_id())) if s != null else n.get_class()
		if s != null and s.resource_path == "":   # an inner class: name it by its base's file
			var b = s.get_base_script()
			key = "inner<%s>" % (b.resource_path if b != null else "?")
		if not g.has(key):
			g[key] = []
		g[key].append(n)
	return g


## Node classes in the tree: [count, how many have an internal process / physics process on] (built-in
## work that a script ablation can't see: AnimationMixer, CPUParticles3D, AudioStreamPlayer3D...).
func _count_classes() -> Dictionary:
	var c := {}
	var stack: Array = [get_tree().root]
	while not stack.is_empty():
		var n: Node = stack.pop_back()
		for ch in n.get_children():
			stack.append(ch)
		var k := n.get_class()
		if not c.has(k):
			c[k] = [0, 0]
		c[k][0] += 1
		if n.is_processing_internal() or n.is_physics_processing_internal():
			c[k][1] += 1
	return c


func _count_processing() -> Dictionary:
	var g := _groups()
	var c := {}
	for k in g:
		c[k] = g[k].size()
	return c


func _avg_proc(frames: int) -> float:
	var s := 0.0
	_win_max = 0.0
	for i in frames:
		await get_tree().process_frame
		s += _script_ms
		_win_max = maxf(_win_max, _script_ms)
	return s / frames


## Switch each script's nodes off (process only) for a while and see how much TIME_PROCESS drops.
## Baselines are taken right before and after each script, so drift (bots moving about) mostly cancels.
func _ablate() -> Array:
	var g := _groups()
	var res: Array = []
	for k in g:
		var nodes: Array = g[k].filter(func(n): return is_instance_valid(n) and n.is_processing())
		if nodes.is_empty():
			continue
		var base := await _avg_proc(200)
		var max_on := _win_max
		for n in nodes:
			if is_instance_valid(n):
				n.set_process(false)
		await get_tree().process_frame
		var off := await _avg_proc(200)
		var max_off := _win_max
		for n in nodes:
			if is_instance_valid(n):
				n.set_process(true)
		var base2 := await _avg_proc(30)
		res.append({"script": k, "nodes": nodes.size(), "ms": snappedf((base + base2) * 0.5 - off, 0.01),
			"max_on": snappedf(max_on, 0.1), "max_off": snappedf(max_off, 0.1)})
	res.sort_custom(func(a, b): return a.ms > b.ms)
	return res


static func _subtree_size(n: Node) -> int:
	var c := 1
	for ch in n.get_children():
		c += _subtree_size(ch)
	return c


## --perf-subtrees: switch off whole parts of the mode (process DISABLED + hidden) one at a time: what each
## costs, built-in node work included (the script ablation only sees scripts).
func _ablate_subtrees() -> Array:
	var g := get_tree().root.find_child("Game", true, false)
	var m = g.get("mode") if g != null else null
	if m == null:
		print("PERF subtrees: no mode (game=%s)" % g)
		return []
	var cands: Array = []
	var direct_small: Array = []
	for ch in m.get_children():
		if _subtree_size(ch) >= 150:
			cands.append(ch)
			for gch in ch.get_children():
				if _subtree_size(gch) >= 150:
					cands.append(gch)
		else:
			direct_small.append(ch)
	var res: Array = []
	var cas = m.get_node_or_null("Casino")
	if cas != null:   # which part of switching it off helps: hiding, or stopping its processing
		for how in ["hide", "disable"]:
			var base := await _avg_proc(60)
			if how == "hide":
				cas.visible = false
			else:
				cas.process_mode = Node.PROCESS_MODE_DISABLED
			await get_tree().process_frame
			var off := await _avg_proc(60)
			cas.visible = true
			cas.process_mode = Node.PROCESS_MODE_INHERIT
			var base2 := await _avg_proc(30)
			res.append({"path": "Casino(%s only)" % how, "ms": snappedf((base + base2) * 0.5 - off, 0.01)})
	var groups: Array = []
	for c in cands:
		groups.append([str(m.get_path_to(c)), [c]])
	groups.append(["<mode's small children>", direct_small])
	for gr in groups:
		var nodes: Array = gr[1]
		var size := 0
		for n in nodes:
			size += _subtree_size(n)
		var base := await _avg_proc(60)
		var saved := []
		for n in nodes:
			saved.append([n.process_mode, n.visible if n is Node3D else true])
			n.process_mode = Node.PROCESS_MODE_DISABLED
			if n is Node3D:
				n.visible = false
		await get_tree().process_frame
		var off := await _avg_proc(60)
		var draw := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
		for i in nodes.size():
			if is_instance_valid(nodes[i]):
				nodes[i].process_mode = saved[i][0]
				if nodes[i] is Node3D:
					nodes[i].visible = saved[i][1]
		var base2 := await _avg_proc(30)
		res.append({"path": gr[0], "nodes": size, "ms": snappedf((base + base2) * 0.5 - off, 0.01), "draw_off": draw})
	res.sort_custom(func(a, b): return a.ms > b.ms)
	return res


## --perf-exp=a,b,...: one-way experiments run in order after the sample, each measured against the frames right
## before it (dev only): no_interp, free_casino, free_yard_parts, hide_all3d.
func _experiments() -> Array:
	var res: Array = []
	var g := get_tree().root.find_child("Game", true, false)
	for e in _exps.split(",", false):
		var base := await _avg_proc(120)
		var m = g.get("mode") if g != null else null
		match e:
			"no_interp":
				get_tree().physics_interpolation = false
			"free_casino":
				if m != null and m.get_node_or_null("Casino") != null:
					m.get_node("Casino").free()
			"hide_mode":
				if m != null:
					m.visible = false
			"disable_mode":
				if m != null:
					m.process_mode = Node.PROCESS_MODE_DISABLED
			"time_poll":   # poll the network ourselves and time it (RPC handlers run inside poll)
				get_tree().multiplayer_poll = false
				var tot := 0.0
				var pr := 0.0
				for i in 120:
					await get_tree().process_frame
					pr += _script_ms
					var t0 := Time.get_ticks_usec()
					get_tree().get_multiplayer().poll()
					tot += (Time.get_ticks_usec() - t0) / 1000.0
				get_tree().multiplayer_poll = true
				res.append({"exp": "poll_ms", "poll": snappedf(tot / 120.0, 0.01), "proc_without_poll": snappedf(pr / 120.0, 0.01)})
				print("PERF exp ", res[-1])
			"disable_game":
				if g != null:
					g.process_mode = Node.PROCESS_MODE_DISABLED
		for i in 5:
			await get_tree().process_frame
		var after := await _avg_proc(120)
		res.append({"exp": e, "before": snappedf(base, 0.01), "after": snappedf(after, 0.01),
			"nodes": int(Performance.get_monitor(Performance.OBJECT_NODE_COUNT))})
		print("PERF exp ", res[-1])
	return res


func _do_reloads(n: int) -> void:
	var g := get_tree().root.find_child("Game", true, false)
	if g == null or not Net.am_server():
		return
	var first_mode: String = g.mode_id
	var order := ["lobby", first_mode] if first_mode != "lobby" else ["elevator", "lobby"]
	for i in n:
		for target in order:
			await get_tree().create_timer(1.5).timeout
			var t0 := Time.get_ticks_usec()
			g.server_load_mode(target)
			var ms := (Time.get_ticks_usec() - t0) / 1000.0
			await get_tree().process_frame
			_reload_ms.append({"to": target, "ms": snappedf(ms, 0.1),
				"next_frame_ms": snappedf((Time.get_ticks_usec() - t0) / 1000.0, 0.1)})
			print("PERF reload ", _reload_ms[-1])



func _casino_nodes() -> int:
	var g := get_tree().root.find_child("Game", true, false)
	var m = g.get("mode") if g != null else null
	var cas = m.get_node_or_null("Casino") if m != null and is_instance_valid(m) else null
	return _subtree_size(cas) if cas != null else 0


## perf_yard: LAB_BODIES lab players (peers 900+, like the other labs' dummies) wandering the yard with the host.
func _lab_bodies() -> void:
	if (lab != "perf_yard" and still_bodies == 0) or _t < 1.0:
		return
	var g := get_tree().root.find_child("Game", true, false)
	if g == null or g.mode == null or not Net.am_server():
		return
	if still_bodies > 0:   # --perf-bodies=N (screenshots): N named lab bodies standing in a bunch in front of the host
		if not _bodies_done:
			_bodies_done = true
			var me = g.players_by_peer.get(1)
			var c: Vector3 = me.global_position if me != null else g.mode.spawn_center
			for i in still_bodies:
				g.spawn("player", c + Vector3(-1.6 + (i % 4) * 1.0, 0.3, -2.5 - (i / 4) * 0.9), {"peer": 900 + i, "name": "Bot%d" % (i + 1), "color": Color.from_hsv(i / 12.0, 0.6, 0.9)})
		return
	if not _bodies_done:
		_bodies_done = true
		for i in LAB_BODIES:
			g.spawn("player", Vector3(-8.0 + (i % 6) * 3.0, 1.3, 2.0 + (i / 6) * 3.0), {"peer": 900 + i, "name": "Lab%d" % i, "color": Color.from_hsv(i / 12.0, 0.6, 0.9)})
	var k := int(_t * 0.7)
	for i in LAB_BODIES + 1:
		var pid := 1 if i == LAB_BODIES else 900 + i
		var a := float((k * 7 + i * 13) % 360)
		g.inputs[pid] = {"m": Vector2.from_angle(deg_to_rad(a)) * 0.8, "b": 0}


func _lab_report(d: Dictionary) -> void:
	var r := {"proc_ms_avg": d.proc_ms_avg, "proc_ms_p99": d.proc_ms_p99, "frame_ms_avg": d.frame_ms_avg,
		"nodes": d.nodes, "nodes_ex_casino": d.nodes_ex_casino, "frames": d.frames}
	var ok := true
	if lab == "perf_yard":
		r["limit_proc_ms"] = YARD_PROC_MS
		r["limit_nodes"] = YARD_NODES
		ok = d.frames > 100 and float(d.proc_ms_avg) < YARD_PROC_MS and int(d.nodes_ex_casino) < YARD_NODES
	elif lab == "perf_hud":
		var hc: Dictionary = d.get("hud", {})
		r["hud"] = hc
		r["limit_hud_ms"] = HUD_MS
		ok = bool(hc.get("has_votes", false)) and not bool(hc.get("vote_menu_open", true)) and int(hc.get("cards", 0)) > 20 \
			and float(hc.get("ms_avg", 99.0)) < HUD_MS and int(hc.get("restyled_cards", -1)) == 0
	elif lab == "perf_return":
		var worst := 0.0
		var n := 0
		for e in _reload_ms:
			if e.to == "lobby":
				worst = maxf(worst, float(e.next_frame_ms))
				n += 1
		r["return_ms"] = worst
		r["returns"] = n
		r["limit_ms"] = RETURN_MS
		ok = n >= 2 and worst < RETURN_MS
	r["ok"] = ok
	print("LAB %s %s" % [lab, JSON.stringify(r)])
	get_tree().quit()



## Headless has no renderer, so no draw calls: estimate the colour pass instead. Every visible GeometryInstance3D
## in the camera's frustum (and inside its visibility range) counts one draw per mesh surface, two with an ink
## outline (a Label3D or a MultiMesh: one). Shadow and depth passes are not counted, so a real GPU shows more.
func _draw_estimate() -> Dictionary:
	var cam := get_viewport().get_camera_3d()
	if cam == null:
		return {}
	var planes := cam.get_frustum()
	var g := get_tree().root.find_child("Game", true, false)
	var m = g.get("mode") if g != null else null
	var cas = m.get_node_or_null("Casino") if m != null and is_instance_valid(m) else null
	var out := {"total": 0, "casino": 0}
	var stack: Array = [[get_tree().root, false]]
	while not stack.is_empty():
		var e: Array = stack.pop_back()
		var n: Node = e[0]
		var in_cas: bool = e[1] or n == cas
		if n is Node3D and not (n as Node3D).visible:
			continue
		for ch in n.get_children():
			stack.append([ch, in_cas])
		if not (n is GeometryInstance3D):
			continue
		var gi := n as GeometryInstance3D
		var bb: AABB = gi.global_transform * gi.get_aabb()
		var c := bb.get_center()
		if gi.visibility_range_end > 0.0 and cam.global_position.distance_to(c) > gi.visibility_range_end + gi.visibility_range_end_margin:
			continue
		var inside := true
		var ext := bb.size * 0.5
		for pl in planes:
			var r := absf(pl.normal.x) * ext.x + absf(pl.normal.y) * ext.y + absf(pl.normal.z) * ext.z
			if pl.distance_to(c) > r:
				inside = false
				break
		if not inside:
			continue
		var k := 1
		if n is MeshInstance3D and (n as MeshInstance3D).mesh != null:
			k = maxi(1, (n as MeshInstance3D).mesh.get_surface_count())
		if gi.material_overlay != null:
			k *= 2
		out.total += k
		if in_cas:
			out.casino += k
	return out
