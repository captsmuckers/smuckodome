extends RefCounted
## Movement and camera profiles (docs/designs/game_feel_guide.md, "Movement profiles" and "Camera").
## One shared body (scripts/entities/player.gd) and one camera rig (scripts/camera_rig.gd), tuned per genre:
## a mode picks a profile by name with `move_profile` (scripts/modes/mode.gd; default "party"). Every peer has
## the same mode script, so the server (which simulates the body) and every client (camera, anything reading
## speed) read the same row. All the numbers live here, so they can be tuned (or carried to another engine)
## without touching code. The shooter / platformer values are the guide's starting points, to tune by feel.
##
## Party is exactly the body as it was before profiles (walk 5.5, sprint x1.45, the spring accel 14, air
## steering 18, turn gain 14 / 16 rad/s); scripts/feel/profile_lab.gd (./lab.sh profile_lobby) holds it to
## master's measured numbers. Party modes must not get crisper: the wobble is the joke.

## Movement. Speeds in m/s, times in seconds.
##   walk       walk speed
##   sprint     sprint speed x (sprint = walk x this)
##   accel      party: the old spring, force = (want - v) x accel x mass (about 0.4 s to full speed); crisp
##              rows: how fast drift from outside (a blast, a shove, a steady force) dies away, per second
##   t_full     > 0: the crisp controller instead of the spring: from standing to walk speed in this long,
##              and a ground direction change is instant (the speed turns to the stick, no coasting through 0)
##   t_stop     crisp: from walk speed to standing in this long (letting go of the stick)
##   strafe     speed x when moving sideways to where you aim (blended by angle)
##   back       speed x when moving away from where you aim
##   turn       "move" = the body turns to where it moves; "aim" = always faces where the camera aims
##   turn_gain  yaw rate per radian of error, and turn_max the cap (rad/s): how fast the body turns
##   air_steer  m/s^2 toward the stick in the air after your own jump or a drop (launches keep the old air)
##   ads        speed x while aiming down sights (the mode applies it while it knows you're aiming)
const MOVE := {
	"party": {"walk": 5.5, "sprint": 1.45, "accel": 14.0, "t_full": 0.0, "t_stop": 0.0, "strafe": 1.0, "back": 1.0,
		"turn": "move", "turn_gain": 14.0, "turn_max": 16.0, "air_steer": 18.0, "ads": 1.0},
	"shooter": {"walk": 4.8, "sprint": 6.8 / 4.8, "accel": 14.0, "t_full": 0.10, "t_stop": 0.08, "strafe": 0.9, "back": 0.8,
		"turn": "aim", "turn_gain": 30.0, "turn_max": 30.0, "air_steer": 9.0, "ads": 0.55},
	"platformer": {"walk": 6.0, "sprint": 8.5 / 6.0, "accel": 14.0, "t_full": 0.15, "t_stop": 0.12, "strafe": 1.0, "back": 1.0,
		"turn": "move", "turn_gain": 30.0, "turn_max": 32.0, "air_steer": 18.0, "ads": 1.0},
}

## Camera (camera_rig.gd). Rotation is never smoothed in any profile (the mouse / stick turns the view at once);
## only the follow position eases.
##   fov        base field of view (degrees); aiming down sights narrows it (the mode's rig.zoom / zoom_fov)
##   follow     how fast the pivot follows your body (1/s, exponential); higher = tighter
##   speed_fov  degrees wider while you move faster than walk speed (sprinting, sliding), eased in and out
##   lead       metres the pivot looks ahead of your travel (horizontal), eased
##   fall_drop  metres the pivot sinks while you fall (you see where you land), eased; never a pitch change
## Framing a mode reads for its own start view (mode cam_dist / cam_pitch, and a shooter's shoulder offsets):
##   dist, pitch, shoulder (metres right, up), shoulder_ads (aiming down sights). Deadline's office framing
##   (2026-12-05, The Division 2 reference) is the shooter row: games/deadline reads it from here (its own
##   FOV_TRIM, 8 degrees narrower under the low office ceilings, stays Deadline's). Paintball keeps its wider
##   framing (4.4 m, its own shoulder offset) and takes the rest of the shooter row.
const CAM := {
	"party": {"fov": 62.0, "follow": 14.0, "speed_fov": 0.0, "lead": 0.0, "fall_drop": 0.0,
		"dist": 7.5, "pitch": -22.0, "shoulder": Vector2.ZERO, "shoulder_ads": Vector2.ZERO},
	"shooter": {"fov": 62.0, "follow": 40.0, "speed_fov": 4.0, "lead": 0.0, "fall_drop": 0.0,
		"dist": 2.1, "pitch": -5.0, "shoulder": Vector2(0.78, -0.22), "shoulder_ads": Vector2(0.95, -0.1)},
	"platformer": {"fov": 66.0, "follow": 10.0, "speed_fov": 5.0, "lead": 1.2, "fall_drop": 0.9,
		"dist": 9.0, "pitch": -14.0, "shoulder": Vector2.ZERO, "shoulder_ads": Vector2.ZERO},
}


## The profile name a mode picks ("party" when it picks none, or an unknown one).
static func name_of(mode) -> String:
	if mode == null:
		return "party"
	var n = mode.get("move_profile")
	return str(n) if n != null and MOVE.has(str(n)) else "party"


static func move(mode) -> Dictionary:
	return MOVE[name_of(mode)]


static func cam(mode) -> Dictionary:
	return CAM[name_of(mode)]
