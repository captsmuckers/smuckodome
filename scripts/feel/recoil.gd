extends RefCounted
## Client: the gun's kick on the camera, the hit nudge, and controller aim slowdown. Works on the shared
## camera rig's pitch / yaw from the outside (no camera_rig.gd change): a kick moves the real aim, so the
## server's camera-ray shots follow it, and the recovery takes back only what the burst added.
## Numbers: scripts/feel/weapon_feel.gd (patterns per weapon, RECOVER_*, RESET_T, ADS_RECOIL).

const WF = preload("res://scripts/feel/weapon_feel.gd")

var shot_i := 0               # shot index in the current burst (pattern row)
var last_t := -10.0           # clock of the last shot
var acc := Vector2.ZERO       # (up, right) degrees kicked this burst, not yet recovered
var base := Vector2.ZERO      # (pitch deg, yaw rad) where the burst began
var _nudge := Vector2.ZERO    # (pitch deg, yaw deg) of the hit nudge still applied
var _nudge_t := 0.0
var _nudge_amp := Vector2.ZERO
var kicks := 0                # (labs) kicks applied
var last_kick := Vector2.ZERO
const NUDGE_T := 0.14         # guide: a camera shake under 0.15 s, along the hit


## A shot left the gun at clock `now`: kick the camera by the pattern's next row (x scale).
func shot(rig, table: Dictionary, wname: String, now: float, scale := 1.0) -> Vector2:
	if now - last_t > WF.RESET_T:
		shot_i = 0
	if shot_i == 0 or acc == Vector2.ZERO:
		base = Vector2(rig.pitch, rig.yaw) if rig != null else Vector2.ZERO
	var k := WF.kick(table, wname, shot_i) * scale
	shot_i += 1
	last_t = now
	kicks += 1
	last_kick = k
	if rig != null and k != Vector2.ZERO:
		rig.pitch = clampf(rig.pitch + k.x, rig.PITCH_MIN, rig.PITCH_MAX)
		rig.yaw -= deg_to_rad(k.y)
		acc += k
	return k


## Every frame: drift back once the trigger is off, and play out a nudge.
func tick(rig, dt: float, now: float) -> void:
	if rig == null:
		return
	if now - last_t > WF.RECOVER_DELAY and acc.length() > 0.001:
		var f := minf(1.0, dt * WF.RECOVER_RATE)
		var up := acc.x * f
		var right := acc.y * f
		# never back past where the burst began (a player who pulled down already did the work)
		var room: float = rig.pitch - base.x
		up = clampf(up, 0.0, maxf(0.0, room)) if acc.x > 0.0 else 0.0
		rig.pitch = clampf(rig.pitch - up, rig.PITCH_MIN, rig.PITCH_MAX)
		rig.yaw += deg_to_rad(right)
		acc -= Vector2(acc.x * f, right)
		if acc.length() < 0.01:
			acc = Vector2.ZERO
	if _nudge_t > 0.0:
		_nudge_t = maxf(0.0, _nudge_t - dt)
		var k := sin(PI * (1.0 - _nudge_t / NUDGE_T)) if _nudge_t > 0.0 else 0.0
		var want := _nudge_amp * k
		var d := want - _nudge
		rig.pitch = clampf(rig.pitch + d.x, rig.PITCH_MIN, rig.PITCH_MAX)
		rig.yaw -= deg_to_rad(d.y)
		_nudge = want


## Got hit from `from` (world): a small push of the view away from the hit, back within NUDGE_T.
func nudge(rig, me_pos: Vector3, from: Vector3, deg := 1.4) -> void:
	if rig == null or rig.cam == null:
		return
	var to := from - me_pos
	var right: Vector3 = rig.cam.global_basis.x
	var side := clampf(to.normalized().dot(right), -1.0, 1.0)
	_nudge_amp = Vector2(deg * 0.6, -side * deg)   # (a little up, and away from the side it came from)
	_nudge_t = NUDGE_T


## Controller only (never the mouse): while the crosshair is over a target, take back part of this frame's
## stick turn (the rig turned it already), so the view slows over targets. k = the share kept (0.55).
static func aim_slowdown(rig, dt: float, over_target: bool, k := 0.55) -> bool:
	if rig == null or not over_target:
		return false
	var look := Input.get_vector("look_left", "look_right", "look_up", "look_down")
	if look.length() <= 0.05:
		return false
	var undo := 1.0 - k
	rig.yaw += deg_to_rad(look.x * rig.pad_sens * dt) * undo
	rig.pitch = clampf(rig.pitch + look.y * rig.pad_sens * 0.6 * dt * (-1.0 if rig.invert_y else 1.0) * undo, rig.PITCH_MIN, rig.PITCH_MAX)
	return true
