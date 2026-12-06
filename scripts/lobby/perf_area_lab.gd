extends Node
## Manual probes, not in lab.sh (the yard's perf labs are perf_yard / perf_return, scripts/perf_probe.gd). Run as
##   [xvfb-run -a] godot --headless --path . --fixed-fps 60 -- --host --port=P --mode=lobby --lab=areaprobe_yard [--perf-window]
## --lab=areaprobe_yard: what a yard client pays with the casino not loaded (the casino-as-its-own-area change,
## 2026-12-05; the PC run had 18,450 yard nodes, 16,530 of them casino, ~26 ms/frame of _process).
## The host (peer 1) starts one headless child `--join --lab=areaprobe_yard_client` (no --bot: a real client with
## its camera rig). The child waits in the yard, then measures over SAMPLE seconds:
##   nodes        get_tree().get_node_count()
##   mode_nodes   nodes under the lobby mode
##   casino_nodes nodes under the mode's Casino (0 = not loaded)
##   process_ms   Performance TIME_PROCESS, average and worst frame; frame_wall_ms: wall time per frame;
##                cpu_ms_per_frame: CPU time the client process used (all threads, /proc) per frame
##   rebuild_ms   one call of game._c_load_mode("lobby") (what a client pays when a match returns to the yard)
## It sends that to the host (an RPC on /root/PerfAreaProbe, the same path on both), which prints the LAB line.
## Budgets (ok): casino_nodes == 0, nodes < 6000, rebuild_ms < 900. The numbers are for comparing; the
## budgets only catch the casino coming back into the yard.
##
## --lab=areaprobe_casino (not in lab.sh; for looking, run under xvfb-run with --perf-window --casino-smoke): the
## child is a --bot client the casino smoke takes down the stairs and round the tables, pressing buttons. Once
## it's inside, it records every frame's draw calls for FRAMES frames and reports the average, the worst and
## what was going on in the five worst frames (which table had the camera, where the body was).

const WARM := 4.0
const SAMPLE := 5.0

var game
var _t := 0.0
var _samples: Array = []
var _kid := 0
var _sent := false
var _t0 := 0
var _w0 := 0
var _cpu0 := 0.0
var _dc_sum := 0.0
var _dc_max := 0.0


static func attach(g) -> void:
	if not (Net.lab.begins_with("areaprobe_yard") or Net.lab.begins_with("areaprobe_casino")) or g.get_tree().root.has_node("PerfAreaProbe"):
		return
	var n = load("res://scripts/lobby/perf_area_lab.gd").new()
	n.name = "PerfAreaProbe"
	n.game = g
	g.get_tree().root.add_child.call_deferred(n)


func _ready() -> void:
	_t0 = Time.get_ticks_msec()
	if not Net.lab.ends_with("_client"):
		_start.call_deferred()
	else:
		Engine.max_fps = 60   # (a player's frame rate, not flat out: CPU per frame is then the work in a frame)


func _start() -> void:
	if Net._port == 0:
		get_tree().create_timer(0.2).timeout.connect(_start)
		return
	# --perf-window (run the host under xvfb-run): the client draws (a window, the renderer's own upkeep and draw
	# calls count); without it a headless client (only the scene's CPU side).
	var win := OS.get_cmdline_user_args().has("--perf-window")
	var args := PackedStringArray(["--resolution", "1280x720", "--audio-driver", "Dummy"] if win else ["--headless"])
	if OS.has_feature("editor"):
		args.append_array(["--path", ProjectSettings.globalize_path("res://")])
	args.append_array(["--", "--join=127.0.0.1", "--port=%d" % Net._port, "--name=Viewer", "--lab=" + Net.lab + "_client"])
	if Net.lab == "areaprobe_casino":
		args.append_array(["--bot", "--bot-vote=none"])
	_kid = OS.create_process(OS.get_executable_path(), args)


func _exit_tree() -> void:
	if _kid > 0:
		OS.kill(_kid)


func _process(dt: float) -> void:
	if not Net.lab.ends_with("_client"):
		if Time.get_ticks_msec() - _t0 > ((1800000 if Net.lab == "areaprobe_casino" else 420000) if OS.get_cmdline_user_args().has("--perf-window") else 120000) and not _sent:
			_sent = true
			print("LAB %s {\"ok\":false,\"timeout\":true}" % Net.lab)
			get_tree().quit()
		return
	if _sent or game == null or game.mode == null or game.mode_id != "lobby" or not game.players_by_peer.has(Net.my_id()):
		return
	if Net.lab.begins_with("areaprobe_casino"):
		_casino_frame(dt)
		return
	_t += dt
	if _t < WARM:
		return
	if _samples.is_empty():
		_w0 = Time.get_ticks_usec()
		_cpu0 = _cpu_ms()
	_samples.append(Performance.get_monitor(Performance.TIME_PROCESS) * 1000.0)
	var dc := Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
	_dc_sum += dc
	_dc_max = maxf(_dc_max, dc)
	if _t < WARM + SAMPLE:
		return
	_sent = true
	var sum := 0.0
	var worst := 0.0
	for s in _samples:
		sum += s
		worst = maxf(worst, s)
	var cas = game.mode.get_node_or_null("Casino")
	var d := {"nodes": get_tree().get_node_count(), "mode_nodes": _count(game.mode),
		"casino_nodes": _count(cas) if cas != null else 0,
		"process_ms": snappedf(sum / maxf(1.0, _samples.size()), 0.001), "process_worst_ms": snappedf(worst, 0.01),
		"draw_calls": roundi(_dc_sum / maxf(1.0, _samples.size())), "draw_calls_max": roundi(_dc_max),
		"frames": _samples.size(), "cpu_ms_per_frame": snappedf((_cpu_ms() - _cpu0) / maxf(1.0, _samples.size()), 0.01), "frame_wall_ms": snappedf((Time.get_ticks_usec() - _w0) / 1000.0 / maxf(1.0, _samples.size()), 0.01)}
	var t0 := Time.get_ticks_usec()
	game._c_load_mode("lobby")
	d["rebuild_ms"] = snappedf((Time.get_ticks_usec() - t0) / 1000.0, 0.1)
	d["rebuilt_nodes"] = get_tree().get_node_count()
	rpc_id(1, "s_report", d)


## CPU time this process has used (Linux /proc: user + system, every thread), in ms; 0 elsewhere.
static func _cpu_ms() -> float:
	var f := FileAccess.open("/proc/self/stat", FileAccess.READ)
	if f == null:
		return 0.0
	var parts := f.get_line().split(") ")[-1].split(" ")
	return (float(parts[11]) + float(parts[12])) * 10.0   # (clock ticks of 10 ms)


static func _count(n: Node) -> int:
	var c := 1
	for k in n.get_children():
		c += _count(k)
	return c


const FRAMES := 240
var _rows: Array = []


func _casino_frame(dt: float) -> void:
	# (from the moment the server says I'm down there: the fade, the build and the first frames count too)
	var me = game.players_by_peer.get(Net.my_id())
	var A = game.mode.get("casino_area")
	if me == null or A == null or not A.viewer_in():
		return
	var c = game.mode.get("casino")
	_t += dt
	var p: Vector3 = me.global_position - preload("res://scripts/lobby/casino/layout.gd").C
	_rows.append([int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)),
		int(Performance.get_monitor(Performance.RENDER_TOTAL_OBJECTS_IN_FRAME)), str(c.cam_by) if c != null else "(building)",
		[snappedf(p.x, 0.1), snappedf(p.z, 0.1)], snappedf(_t, 0.01)])
	if _rows.size() < FRAMES:
		return
	_sent = true
	var sum := 0
	for r in _rows:
		sum += int(r[0])
	var top := _rows.duplicate()
	top.sort_custom(func(a, b): return int(a[0]) > int(b[0]))
	rpc_id(1, "s_report", {"draw_calls": sum / _rows.size(), "draw_calls_max": int(top[0][0]), "worst": top.slice(0, 6),
		"first": _rows.slice(0, 4), "frames": _rows.size(), "nodes": get_tree().get_node_count(),
		"casino_nodes": _count(game.mode.casino) if game.mode.casino != null else 0, "rebuild_ms": 0.0})


@rpc("any_peer", "call_remote", "reliable")
func s_report(d: Dictionary) -> void:
	if _sent:
		return
	_sent = true
	d["ok"] = int(d.casino_nodes) == 0 and int(d.nodes) < 6000 and float(d.rebuild_ms) < 900.0
	if Net.lab.begins_with("areaprobe_casino"):
		d["ok"] = true
	print("LAB %s %s" % [Net.lab, JSON.stringify(d)])
	get_tree().quit()
