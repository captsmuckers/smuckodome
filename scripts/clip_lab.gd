extends Node
## CLIP LAB: records one mode's gameplay clip for the pre-match screen (tools/clips.sh runs it; the data per
## mode is scripts/clips.gd). Run as
##   godot --path . --fixed-fps 12 -- --host --port=P --mode=ID --no-intro --no-hud --mute --clip-rec=/abs/dir
##        [--clip-size=640x360] [--clip-render=1280x720] [mode args from scripts/clips.gd]
## Everything runs in this one process on virtual time (--fixed-fps: each frame is 1/fps of game time however
## long it takes to draw), so a slow software renderer records the same match as a fast GPU:
##   - every player is a bot: the host and players-1 pretend players (_on_joined), driven like --bot clients
##     by the mode's bot_input() or its own AI;
##   - no pre-game (--no-intro), no HUD or name tags (--no-hud);
##   - warm-up: drawing is OFF (RenderingServer.render_loop_enabled) for `start_at` game seconds, so only the
##     recorded frames cost a render;
##   - the DIRECTOR camera: every CUT seconds it follows the busiest body (most others near it, then speed), the
##     orbit swinging in behind where it's going; vehicles keep their mode's chase cam. cam "overview" keeps the
##     mode's own camera (Tower Wars' RTS view). A mode can also offer clip_cam(t) -> Transform3D (or null),
##     and clip_skip(pid) -> true for bodies not worth filming (out of play).
## Output: <dir>/f0000.png ... (the --clip-size frames) and <dir>/info.json; tools/clip_pack.py packs them.

const Clips = preload("res://scripts/clips.gd")
const Bots = preload("res://scripts/bots.gd")
const CUT := 3.5
const FIRST_BOT := 700   # pretend players' peer ids (labs use 900+, generic filler 800+)

var out_dir := ""
var cfg := {}
var size := Vector2i(640, 360)
var render_size := Vector2i(640, 360)
var _t := 0.0           # game seconds since the mode loaded
var _rec := false
var _n := 0
var _want := 0
var _cut_t := 0.0
var _target := 0
var _mode_seen := false
var _added := false
var _done := false
var _wall0 := 0
var _hidden_t := 0.0
var _track_t := 0.0
var _hist := {}          # pid -> recent positions
var _rng := RandomNumberGenerator.new()
const TRACK_STEP := 0.5


func _init(dir: String, opts: Dictionary) -> void:
	out_dir = dir
	var id := str(opts.get("mode", ""))
	cfg = Clips.config(id)
	for k in ["start_at", "len"]:
		if opts.has("clip-" + k.replace("_", "-")):
			cfg[k] = float(opts["clip-" + k.replace("_", "-")])
	if opts.has("clip-fps"):
		cfg.fps = int(opts["clip-fps"])
	size = _wh(str(opts.get("clip-size", "640x360")), size)
	render_size = _wh(str(opts.get("clip-render", "%dx%d" % [size.x, size.y])), size)
	_want = int(round(float(cfg.len) * float(cfg.fps)))
	Net.player_joined.connect(_on_joined)   # (Net.host adds the host before the game starts: see _on_joined)


## The match's players, all bots: the host (peer 1) plus players-1 pretend players, joined the moment the host
## does (inside Net.host, before the game loads the mode), so every mode deals them in at the start like
## people: teams, spawn points, its own filler stays out. They're bots (Net.players[pid].bot, like a --bot
## client): game.gd drives them with the mode's bot_input(), kart / Lunch Wars / Tower Wars with their own AI.
## They have no network peer, so nothing is ever sent to them (game.gd _bcast skips them).
func _on_joined(pid: int) -> void:
	if pid != 1 or _added:
		return
	_added = true
	Net.players[1]["bot"] = true
	Net.players[1]["name"] = Bots.NAMES[0]
	for k in maxi(0, int(cfg.players) - 1):
		var id := FIRST_BOT + k
		Net._add_player(id, Bots.NAMES[(k + 1) % Bots.NAMES.size()])
		Net.players[id]["bot"] = true


static func _wh(s: String, d: Vector2i) -> Vector2i:
	var p := s.split("x")
	return Vector2i(int(p[0]), int(p[1])) if p.size() == 2 and int(p[0]) > 0 and int(p[1]) > 0 else d


func _ready() -> void:
	name = "ClipLab"
	process_priority = 1000
	_wall0 = Time.get_ticks_msec()
	_rng.seed = 1   # (the same cuts every run of the same match)
	DirAccess.make_dir_recursive_absolute(out_dir)
	for f in DirAccess.get_files_at(out_dir):
		if f.begins_with("f") and f.ends_with(".png"):
			DirAccess.remove_absolute(out_dir.path_join(f))
	RenderingServer.render_loop_enabled = false
	RenderingServer.frame_post_draw.connect(_grab)
	_size_window.call_deferred()
	Net.log_line("Clip lab: %s, %d frames at %d fps after %.0f s, %s -> %s" % [opts_mode(), _want, int(cfg.fps), float(cfg.start_at), size, out_dir])


func opts_mode() -> String:
	var g = _game()
	return str(g.mode_id) if g != null else "?"


func _size_window() -> void:
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	var win := get_tree().root
	win.mode = Window.MODE_WINDOWED
	win.size = render_size


func _game():
	return get_node_or_null("/root/Main/Game")


func _process(dt: float) -> void:
	var g = _game()
	if g == null or g.mode == null or _done:
		return
	if not _mode_seen:
		_mode_seen = true
		_t = 0.0
	_t += dt
	if not _rec and _t >= float(cfg.start_at) - 0.6 and not RenderingServer.render_loop_enabled:
		_size_window()   # (Video.apply may have resized it after we did)
		RenderingServer.render_loop_enabled = true   # a few frames to settle the camera before the first one kept
	if not _rec and _t >= float(cfg.start_at):
		_rec = true
		_cut_t = 0.0
	_direct(g, dt)
	for p in g.players_by_peer.values():   # no name tags (process_priority: after the players set them)
		if is_instance_valid(p) and p.get("_label") is Label3D:
			p._label.visible = false
	if g.mode.is_over() and _rec and _n < _want:
		Net.log_line("Clip lab: the match ended early (%d of %d frames)" % [_n, _want])
		_finish()


## The director: who the camera follows, and from where.
func _direct(g, dt: float) -> void:
	if g.rig == null:
		return
	if g.mode.has_method("clip_cam"):
		var xf = g.mode.clip_cam(_t)
		if xf is Transform3D:
			g.rig.override_xf = xf
			return
	if str(cfg.cam) == "overview":
		return
	_track(g, dt)
	_cut_t -= dt
	var p = g.players_by_peer.get(_target)
	# Cut early when the shot went bad: the body is hidden behind a wall for a moment, or it stopped moving.
	if p != null and is_instance_valid(p) and _rec:
		_hidden_t = _hidden_t + dt if _blocked(g, p) else 0.0
		if _hidden_t > 0.35 or (_moved(_target) < 0.4 and CUT - _cut_t > 1.5) or _skip(g, _target):
			_cut_t = 0.0
	if _cut_t <= 0.0 or p == null or not is_instance_valid(p):
		_cut_t = CUT
		_hidden_t = 0.0
		var was := _target
		_target = _busiest(g, was)
		p = g.players_by_peer.get(_target)
		if _target != was and p != null:
			g.rig.yaw = _heading(p, g.rig.yaw)
	g.rig.watch_peer = _target if _target != 0 else -1
	g.rig.pitch = -20.0
	g.rig.dist = 6.5
	if p != null and is_instance_valid(p):
		g.rig.yaw = lerp_angle(g.rig.yaw, _heading(p, g.rig.yaw), 1.0 - exp(-1.2 * dt))


## A mode can rule bodies out of the clip: clip_skip(pid) -> true (out of play, e.g. a toasted lurker).
func _skip(g, pid: int) -> bool:
	return g.mode.has_method("clip_skip") and bool(g.mode.clip_skip(pid))


## Where every body was, every TRACK_STEP s (how far it moved lately: standing still is a dull shot).
func _track(g, dt: float) -> void:
	_track_t -= dt
	if _track_t > 0.0:
		return
	_track_t = TRACK_STEP
	for pid in g.players_by_peer:
		var p = g.players_by_peer[pid]
		if not is_instance_valid(p):
			continue
		var h: Array = _hist.get(pid, [])
		h.append(p.global_position)
		if h.size() > 4:
			h.pop_front()
		_hist[pid] = h


## Metres moved over the last ~1.5 s.
func _moved(pid: int) -> float:
	var h: Array = _hist.get(pid, [])
	return (h[-1] as Vector3).distance_to(h[0]) if h.size() >= 2 else 0.0


## Is there something solid between the camera and the body's chest?
func _blocked(g, p) -> bool:
	var cam: Camera3D = get_viewport().get_camera_3d()
	if cam == null:
		return false
	var q := PhysicsRayQueryParameters3D.create(cam.global_position, p.global_position + Vector3.UP * 0.9)
	q.exclude = [p.get_rid()]
	var hit: Dictionary = p.get_world_3d().direct_space_state.intersect_ray(q)
	return not hit.is_empty() and not g.players_by_peer.values().has(hit.get("collider"))


## Behind the body, looking where it's going (or where it faces, standing still).
func _heading(p, keep: float) -> float:
	var v := Vector3.ZERO
	if p is RigidBody3D:
		v = p.linear_velocity
	elif p is CharacterBody3D:
		v = p.velocity
	v.y = 0.0
	if v.length() < 1.0:
		return keep
	return atan2(-v.x, -v.z)


## The next body to follow: near other bodies, moving, in view, not the one just shown.
func _busiest(g, avoid: int) -> int:
	var best := 0
	var best_s := -INF
	var ids: Array = g.players_by_peer.keys()
	ids.sort()
	for pid in ids:
		var p = g.players_by_peer[pid]
		if not is_instance_valid(p) or p.is_queued_for_deletion() or p.global_position.y < -20.0 or _skip(g, pid):
			continue
		var s := _rng.randf() * 1.0
		for q in g.players_by_peer.values():
			if q != p and is_instance_valid(q) and q.global_position.distance_to(p.global_position) < 10.0:
				s += 1.5
		var mv := _moved(pid)
		s += minf(mv, 8.0) * 0.5
		if mv < 0.4:
			s -= 6.0
		if pid == avoid and ids.size() > 1:
			s -= 4.0
		if s > best_s:
			best_s = s
			best = pid
	return best


func _grab() -> void:
	if not _rec or _done:
		return
	var im := get_viewport().get_texture().get_image()
	if im == null or im.is_empty():
		return
	im.convert(Image.FORMAT_RGB8)
	if im.get_size() != size:
		im.resize(size.x, size.y, Image.INTERPOLATE_LANCZOS)
	im.save_png(out_dir.path_join("f%04d.png" % _n))
	_n += 1
	if _n % 24 == 0:
		Net.log_line("Clip lab: %d / %d frames (%.0f s wall)" % [_n, _want, (Time.get_ticks_msec() - _wall0) / 1000.0])
	if _n >= _want:
		_finish()


func _finish() -> void:
	if _done:
		return
	_done = true
	var g = _game()
	var info := {"mode": str(g.mode_id) if g != null else "", "rev": int(cfg.rev), "fps": int(cfg.fps), "frames": _n,
		"w": size.x, "h": size.y, "render": "%dx%d" % [render_size.x, render_size.y], "start_at": float(cfg.start_at),
		"renderer": RenderingServer.get_video_adapter_name(), "wall_s": (Time.get_ticks_msec() - _wall0) / 1000.0}
	var f := FileAccess.open(out_dir.path_join("info.json"), FileAccess.WRITE)
	f.store_string(JSON.stringify(info, "  "))
	f.close()
	Net.log_line("Saved clip frames %d in %s (%.0f s wall)" % [_n, out_dir, info.wall_s])
	get_tree().quit(0 if _n > 0 else 1)
