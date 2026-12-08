extends Node3D
## Third-person orbit camera that follows your character (or your vehicle).
## Mouse (while captured) / right stick orbit it, wheel / D-pad zoom. A spring arm keeps it out of walls.
## In a vehicle it swings in behind the vehicle unless you've looked around in the last moment.
## Also turns your stick into a world direction ("move away from the camera") and gives the aim.

const PITCH_MIN := -70.0
const PITCH_MAX := 40.0      # look up to throw / shoot high (Big Rick's mouth, the hoop, the RPG)
const UP_SHORTEN := 0.4      # looking up: at PITCH_MAX the arm is this fraction of `dist`...
const UP_RAISE := 0.7        # ...and the pivot this much higher, so the camera swings under you, not into the ground
const DIST_MIN := 2.5
const DIST_MAX := 16.0
const CFG := "user://settings.cfg"
const Interp = preload("res://scripts/interp.gd")
const Build = preload("res://scripts/build.gd")
const Profiles = preload("res://scripts/feel/profiles.gd")

var game
var cam: Camera3D
var arm: SpringArm3D
var yaw := 0.0            # radians; 0 = camera behind, looking toward -Z
var pitch := -22.0        # degrees
var dist := 7.5
var sens := 0.25          # degrees per pixel
var pad_sens := 160.0     # degrees per second at full stick
var invert_y := false
var _last_look := -10.0
var _t := 0.0
var override_xf = null    # Transform3D: a close-up (e.g. the mirror booth) takes over the camera
var override_look := false  # ...but only its position: you still look round (and aim the crosshair) with the mouse / stick
var close_cam: Camera3D   # used for close-ups (the spring arm owns the main camera's transform)
var _captured_at := -10.0
var _was_captured := false
var watch_peer := 0       # spectators: follow this peer's body instead of your own (scripts/spectator.gd)
var extra_roll := 0.0     # radians, and degrees of FOV: small screen effects (casino drunk vision, capped there)
var extra_fov := 0.0
## Shooter view, set each frame by a mode on the client (paintball): shoulder = over-the-shoulder offset
## (metres right, up) of the pivot, zoom = aim down sights 0..1 (narrower FOV, shorter arm, slower look).
## The rig eases toward them and keeps the shoulder offset out of walls. reset_for() clears both.
var shoulder := Vector2.ZERO
var zoom := 0.0
var zoom_fov := 0.68       # FOV multiplier at zoom 1 (a mode can set it per weapon)
var _sh := Vector2.ZERO
var _zm := 0.0
## Cursor modes (a mode with `cursor_mode = true`, e.g. the Tower Wars RTS view): the mouse is free, so
## the mode's UI drives the view instead: focus_offset pans the camera away from your body (world metres),
## dist_max is the zoom-out limit (mode `cam_dist_max`), and the right stick no longer orbits (it moves
## the on-screen cursor). reset_for() clears them.
var focus_offset := Vector3.ZERO
var dist_max := DIST_MAX
## Camera profile (scripts/feel/profiles.gd, from the mode's move_profile): base FOV, how tight the pivot
## follows, a few degrees wider at speed, and (platformer) a pivot that leads your travel and sinks while you
## fall. Rotation is never smoothed in any profile; only these positions and the FOV ease. Party: as before.
var _body_prev := Vector3.INF
var _body_v := Vector3.ZERO   # your body's drawn velocity, smoothed
var _lead := Vector3.ZERO
var _drop := 0.0
var _sfov := 0.0


func _ready() -> void:
	# Moved at render rate (_process), so never physics-interpolated (it would lag a tick and judder); it
	# follows where the bodies are drawn instead (Interp.drawn), so they don't double on 120 Hz screens.
	physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	arm = SpringArm3D.new()
	arm.collision_mask = 1
	var sh := SphereShape3D.new()
	sh.radius = 0.25
	arm.shape = sh
	arm.margin = 0.15
	add_child(arm)
	cam = Camera3D.new()
	cam.fov = 62
	arm.add_child(cam)
	cam.current = true
	close_cam = Camera3D.new()
	close_cam.fov = 50
	close_cam.top_level = true
	add_child(close_cam)
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	sens = float(cfg.get_value("controls", "mouse_sens", sens))
	pad_sens = float(cfg.get_value("controls", "pad_sens", pad_sens))
	invert_y = bool(cfg.get_value("controls", "invert_y", invert_y))


## A mode's preferred starting view (distance, pitch, yaw) whenever a new mode loads.
func reset_for(mode) -> void:
	# A new mode starts on your own character: drop any fixed camera the last mode left behind
	# (Neighbor Siege's gunner cam stayed on if the match ended mid-shot: a wide view of the lobby and
	# controls mapped to the old yaw). --cam screenshots set it again every frame in game.gd.
	override_xf = null
	override_look = false
	if close_cam != null and close_cam.current:
		cam.current = true
	extra_roll = 0.0
	extra_fov = 0.0
	shoulder = Vector2.ZERO
	zoom = 0.0
	zoom_fov = 0.68
	_sh = Vector2.ZERO
	_zm = 0.0
	focus_offset = Vector3.ZERO
	_body_prev = Vector3.INF
	_lead = Vector3.ZERO
	_drop = 0.0
	_sfov = 0.0
	# a mode's own "watch a teammate" (Deadline's bled-out view) ends with the mode: back on your own body.
	# A spectator's follow target is kept (spectator.gd sets it again every frame anyway).
	if not Net.spectating:
		watch_peer = 0
	dist_max = float(mode.get("cam_dist_max")) if mode.get("cam_dist_max") != null else DIST_MAX
	dist = float(mode.get("cam_dist")) if mode.get("cam_dist") != null else 7.5
	pitch = float(mode.get("cam_pitch")) if mode.get("cam_pitch") != null else -22.0
	yaw = float(mode.get("cam_yaw")) if mode.get("cam_yaw") != null else 0.0
	# Screenshots / labs: --pitch=DEG starts the camera at that pitch (e.g. --pitch=30 to look up).
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--pitch="):
			pitch = clampf(float(a.get_slice("=", 1)), PITCH_MIN, PITCH_MAX)


func _unhandled_input(e: InputEvent) -> void:
	if e is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		# The first moment after the cursor gets captured brings one big fake jump: ignore it.
		if _t - _captured_at < 0.25:
			return
		var rel: Vector2 = e.relative.limit_length(120.0) * lerpf(1.0, zoom_fov, _zm)
		yaw -= deg_to_rad(rel.x * sens)
		pitch = clampf(pitch - rel.y * sens * (-1.0 if invert_y else 1.0), PITCH_MIN, PITCH_MAX)
		_last_look = _t
	elif (e.is_action_pressed("zoom_in") or e.is_action_pressed("zoom_out")) and game != null and game.hud != null and game.hud.blocking():
		return   # (a menu is open: the vote list's wheel must not zoom the camera behind it; 2026-11-29)
	elif e.is_action_pressed("zoom_in"):
		dist = clampf(dist * 0.88, DIST_MIN, dist_max)
	elif e.is_action_pressed("zoom_out"):
		dist = clampf(dist * 1.14, DIST_MIN, dist_max)


func _process(dt: float) -> void:
	_t += dt
	var cap := Input.mouse_mode == Input.MOUSE_MODE_CAPTURED
	if cap and not _was_captured:
		_captured_at = _t
	_was_captured = cap
	if game == null or game.mode == null:
		return
	var blocked: bool = game.hud != null and game.hud.blocking()
	if not blocked and get_window().has_focus() and game.mode.get("cursor_mode") != true:
		var look := Input.get_vector("look_left", "look_right", "look_up", "look_down")
		if look.length() > 0.05:
			yaw -= deg_to_rad(look.x * pad_sens * dt)
			pitch = clampf(pitch - look.y * pad_sens * 0.6 * dt * (-1.0 if invert_y else 1.0), PITCH_MIN, PITCH_MAX)
			_last_look = _t
	var connected: bool = multiplayer.has_multiplayer_peer() and multiplayer.multiplayer_peer.get_connection_status() == MultiplayerPeer.CONNECTION_CONNECTED
	var me = game.players_by_peer.get(watch_peer if watch_peer != 0 else Net.my_id()) if connected else null   # (not after a disconnect)
	var focus: Vector3 = game.mode.cam_focus
	var excl: Array = []
	var pc: Dictionary = Profiles.cam(game.mode)
	if me != null and is_instance_valid(me):
		var bp: Vector3 = Interp.drawn_pos(me)
		focus = bp + Vector3.UP * (0.9 + UP_RAISE * _up())
		excl.append(me.get_rid())
		var v = _vehicle_of(me)
		_profile_follow(bp, pc, v == null, dt)
		focus += _lead + Vector3.DOWN * _drop
		if v != null:
			excl.append(v.get_rid())
			# Chase cam: drift behind the vehicle unless you're looking around. A mode can run its own
			# (the kart race: faster, leads into turns, FOV kick on boosts): chase_cam(rig, vehicle, dt) -> true.
			if game.mode.has_method("chase_cam") and game.mode.chase_cam(self, v, dt):
				pass
			elif _t - _last_look > 1.2:
				var vf: Vector3 = -Interp.drawn(v).basis.z
				var want := atan2(-vf.x, -vf.z)
				yaw = lerp_angle(yaw, want, 1.0 - exp(-2.5 * dt))
	focus += focus_offset
	# Indoor modes (opt-in): mode.cam_bounds(focus) -> AABB of the room the view belongs in (size zero = none).
	# The pivot stays in it and the arm never leaves it (The Floor Is Lava's closed rooms stacked in a tower).
	var cam_room := AABB()
	if game.mode.has_method("cam_bounds"):
		cam_room = game.mode.cam_bounds(focus)
	arm.clear_excluded_objects()
	for r in excl:
		arm.add_excluded_object(r)
	global_position = global_position.lerp(focus, 1.0 - exp(-float(pc.follow) * dt)) if global_position.distance_to(focus) < 12.0 else focus
	if cam_room.size != Vector3.ZERO:
		global_position = room_clamp(global_position, cam_room, ROOM_MARGIN)
	if override_xf != null:
		if not close_cam.current:
			close_cam.global_transform = cam.global_transform
			close_cam.current = true
		if override_look:   # (a machine you work with buttons: the view stays yours, so the crosshair still aims)
			rotation = Vector3(deg_to_rad(pitch), yaw, 0.0)
			var o: Vector3 = close_cam.global_position.lerp((override_xf as Transform3D).origin, 1.0 - exp(-8.0 * dt))
			close_cam.global_transform = Transform3D(Basis.from_euler(Vector3(deg_to_rad(pitch), yaw, 0.0)), o)
			return
		close_cam.global_transform = close_cam.global_transform.interpolate_with(override_xf, 1.0 - exp(-8.0 * dt))
		return
	if close_cam.current:
		cam.current = true
	rotation = Vector3(deg_to_rad(pitch), yaw, extra_roll)
	var ease := 1.0 - exp(-14.0 * dt)
	_zm = lerpf(_zm, clampf(zoom, 0.0, 1.0), ease)
	_sh = _sh.lerp(shoulder, ease)
	if _sh.length() > 0.01:
		# Over the shoulder: slide the pivot right/up, but never through a wall beside you.
		var side: Vector3 = global_basis.x * _sh.x + Vector3.UP * _sh.y
		var room := _sh.length()
		var q := PhysicsRayQueryParameters3D.create(global_position, global_position + side.normalized() * (room + 0.3))
		q.exclude = excl
		q.collision_mask = 1
		var hit := get_world_3d().direct_space_state.intersect_ray(q)
		if not hit.is_empty():
			room = maxf(0.0, global_position.distance_to(hit["position"]) - 0.3)
		arm.position = global_basis.inverse() * side.normalized() * minf(room, _sh.length())
	else:
		arm.position = Vector3.ZERO
	cam.fov = (float(pc.fov) + extra_fov + _sfov) * lerpf(1.0, zoom_fov, _zm)
	var want := dist * lerpf(1.0, UP_SHORTEN, _up()) * lerpf(1.0, 0.72, _zm)
	# Scenery with no collider (the houses and trees round a level, Build.cam_block) stops the arm too.
	arm.spring_length = Build.cam_clear(arm.global_position, arm.global_basis.z.normalized(), want)
	if cam_room.size != Vector3.ZERO:
		arm.spring_length = minf(arm.spring_length, room_exit(arm.global_position, arm.global_basis.z.normalized(), cam_room, ROOM_MARGIN))


## The profile's moving parts (on foot only; party has none of them): the body's drawn velocity, the lead
## ahead of travel (platformer), the drop while falling (platformer) and the speed FOV (sprinting, sliding).
func _profile_follow(bp: Vector3, pc: Dictionary, on_foot: bool, dt: float) -> void:
	if _body_prev == Vector3.INF or bp.distance_to(_body_prev) > 3.0 or dt <= 0.0:
		_body_prev = bp   # (first frame, or a teleport: no velocity spike)
		return
	_body_v = _body_v.lerp((bp - _body_prev) / dt, 1.0 - exp(-10.0 * dt))
	_body_prev = bp
	var hv := Vector3(_body_v.x, 0, _body_v.z)
	var lead_want := hv * 0.15 if on_foot else Vector3.ZERO
	_lead = _lead.lerp(lead_want.limit_length(float(pc.lead)), 1.0 - exp(-4.0 * dt))
	var fall := clampf((-_body_v.y - 2.0) / 6.0, 0.0, 1.0) if on_foot else 0.0
	_drop = lerpf(_drop, float(pc.fall_drop) * fall, 1.0 - exp(-4.0 * dt))
	var walk := float(Profiles.move(game.mode).walk)
	var fast := clampf((hv.length() - walk * 1.1) / (walk * 0.25), 0.0, 1.0) if on_foot else 0.0
	_sfov = lerpf(_sfov, float(pc.speed_fov) * fast, 1.0 - exp(-6.0 * dt))


const ROOM_MARGIN := 0.35   # the camera keeps this far inside a mode's cam_bounds room (its sphere is 0.25)


## p moved inside `box` shrunk by `m` on every side.
static func room_clamp(p: Vector3, box: AABB, m: float) -> Vector3:
	var lo := box.position + Vector3.ONE * m
	var hi := box.end - Vector3.ONE * m
	return Vector3(clampf(p.x, lo.x, maxf(lo.x, hi.x)), clampf(p.y, lo.y, maxf(lo.y, hi.y)), clampf(p.z, lo.z, maxf(lo.z, hi.z)))


## How far from `o` (inside `box`) along unit `d` until `m` short of the box's side.
static func room_exit(o: Vector3, d: Vector3, box: AABB, m: float) -> float:
	var t := INF
	for a in 3:
		if d[a] > 1e-6:
			t = minf(t, (box.end[a] - m - o[a]) / d[a])
		elif d[a] < -1e-6:
			t = minf(t, (box.position[a] + m - o[a]) / d[a])
	return maxf(t, 0.0)


## 0 at level or below, 1 looking up at PITCH_MAX.
func _up() -> float:
	return clampf(pitch / PITCH_MAX, 0.0, 1.0)


## Aim down sights on the caller's own curve (the shooters' weapon classes, scripts/feel/weapon_feel.gd): zoom
## 0..1 this frame, used as is (the rig doesn't ease it a second time). The camera profile's speed FOV adds on
## top and is multiplied down with it like the base FOV.
func zoom_now(z: float) -> void:
	zoom = clampf(z, 0.0, 1.0)
	_zm = zoom


## Labs and bots: [camera position, aim] this rig gives following a body at `body_pos` (open ground: no
## spring-arm hit), so scripted aims stay ones a person can make. Pitch is clamped to the camera's range.
static func view(body_pos: Vector3, yaw_rad: float, pitch_deg: float, arm := 7.5) -> Array:
	pitch_deg = clampf(pitch_deg, PITCH_MIN, PITCH_MAX)
	var up := clampf(pitch_deg / PITCH_MAX, 0.0, 1.0)
	var b := Basis.from_euler(Vector3(deg_to_rad(pitch_deg), yaw_rad, 0.0))
	var pivot := body_pos + Vector3.UP * (0.9 + UP_RAISE * up)
	return [pivot + b.z * arm * lerpf(1.0, UP_SHORTEN, up), -b.z]


func _vehicle_of(p):
	# On clients the seated flag is synced (bit 16); find the vehicle we're sitting in by distance.
	if not (int(p.net_flags) & 16):
		return null
	if p.vehicle != null and is_instance_valid(p.vehicle):
		return p.vehicle
	var best = null
	var bd := 3.0
	for e in game.entities.values():
		if is_instance_valid(e) and e.has_meta("is_vehicle"):
			var d: float = e.global_position.distance_to(p.global_position)
			if d < bd:
				bd = d
				best = e
	return best


## Stick/WASD (x right, y down = back) -> world direction on the ground, relative to the camera.
func to_world(stick: Vector2) -> Vector2:
	var w := Basis(Vector3.UP, yaw) * Vector3(stick.x, 0, stick.y)
	return Vector2(w.x, w.z)


## Where the camera looks (for throws, slaps and the hose).
func aim() -> Vector3:
	return -cam.global_basis.z


func save_settings() -> void:
	var cfg := ConfigFile.new()
	cfg.load(CFG)
	cfg.set_value("controls", "mouse_sens", sens)
	cfg.set_value("controls", "pad_sens", pad_sens)
	cfg.set_value("controls", "invert_y", invert_y)
	cfg.save(CFG)
