extends RefCounted
## Climbing / mantling / step-up / landing numbers in one table (docs/designs/game_feel_guide.md, "Platforming and
## climbing: Floor Is Lava", step 4 of "Order of work"). scripts/entities/player.gd reads them; only modes that
## turn `parkour` on (Floor Is Lava) mantle, climb or step up at all, so the party modes keep their wobble.
## Pure data (no engine types but Vector2) so it carries over to a Unity port unchanged.
## Measured before / after: lab lava_pk_feel (games/floor_is_lava/pk_lab.gd) and docs/designs/floor_is_lava.md.
## Heights: "over centre" = above the body's centre (a standing body's centre is 0.85 m over its feet).

const T := {
	# --- catching a ledge (hands) ---
	"mantle_up": 0.95,            # highest ledge top your hands catch, over centre (the level generator reads this: keep)
	"mantle_low": -0.55,          # lowest ledge top that counts (below that it's a step: walk or hop)
	"mantle_reach": [0.5, 0.75],  # how far in front of your centre the ledge is looked for (ground / climb top-outs)
	# in the air (a jump or a fall) the catch is wider (guide: "widen the catch window by ~0.2 m and ~0.1 s")
	"catch_up": 0.95,             # no higher than the hands (the ray starts 5 cm over this): a sprint jump (1.52 m) reaches
	                              # 0.85 + 1.52 + 1.0 = 3.37 m, so 3.4 m walls and FIL's hung teaser shelves (3.4 m+) stay
	                              # out of reach (lab lava_pk_feel no_34_sprint; 1.0 here caught a 3.4 m wall)
	"catch_low": -0.75,           # chest / belly brushing the lip still catches (- 0.2 m)
	"catch_reach": [0.45, 0.7, 0.95],   # + 0.2 m further out
	"catch_grace": 0.1,           # s: the direction you last held toward still counts this long after you let go
	"catch_fall_max": 10.0,       # m/s: falling faster than this, no catch (was 7)
	# --- the mantle itself: up the face, then over the lip, out at the speed you came in ---
	"mantle_t_waist": 0.2,        # s for a waist-high pull-over (rise <= mantle_rise_waist), without breaking stride
	"mantle_t_head": 0.4,         # s for a head-high one (rise >= mantle_rise_head); in between: interpolated
	"mantle_rise_waist": 1.1,     # m the centre rises for a waist-high ledge (1.0 m box from the ground: ~1.05)
	"mantle_rise_head": 1.7,      # m ... for a head-high ledge (a 1.8 m wall from a standing jump: ~1.4; 2.6 m: ~1.8)
	"mantle_up_max": 9.0,         # m/s cap up the face
	"mantle_fwd_min": 3.2,        # m/s over the lip at least (the old MANTLE_FWD), else your speed coming in
	"mantle_exit_max": 8.5,       # m/s at most out of a mantle (sprint speed)
	"mantle_edge_look": 0.6,      # m: no floor this far ahead at the end of a mantle (a beam, a lamp) ...
	"mantle_edge_v": 1.0,         # m/s ... = you come out this slowly and stay on it, instead of running off
	"mantle_max_t": 0.75,         # s: a mantle never takes longer than this (then you're let go)
	# --- step-up on the ground ---
	"step_knee": 0.5,             # m over your feet: anything up to this you walk up at once, at speed
	"step_push_t": 0.08,          # s pushing into something waist-high (knee .. step_max) before you climb it (was 0.12)
	"step_run_v": 3.0,            # m/s: running at a waist-high thing this fast vaults it at once (no push wait)
	"step_max": 1.15,             # m over your feet: the highest thing you climb onto from the ground
	"step_low": 0.15,             # m over your feet: lower lips than this the capsule rides over itself
	# --- climb volumes (ladders, ropes, pipes, climbing holds) ---
	"climb_speed": 3.5,           # m/s up / down (was 2.7)
	"climb_sprint": 5.0,          # m/s up / down with sprint held
	"climb_side": 2.2,            # m/s sideways along a ladder or climbing wall (was 1.6)
	"climb_side_sprint": 3.1,
	# climb jumps: from any climb, by where the stick points when you press jump
	"lunge_rise": 1.5,            # m: stick toward the wall (up) = a lunge up the climb, you catch it again at the top
	"leap": Vector2(3.6, 5.0),    # stick away (or none) = a wall leap: out (m/s), up (m/s); full air control after
	"leap_side": Vector2(5.0, 4.6),   # stick sideways = a leap along the wall across a gap: along (m/s), up (m/s)
	"regrab": 0.35,               # s after a leap away: no grabbing a climb volume (a lunge / side leap: lunge_regrab)
	"lunge_regrab": 0.12,
	"topout_reach": [0.55, 0.85, 1.1, 1.3, 1.5],   # m out from your centre where the top of a climb looks for a place to stand
	                                          # (1.3, 1.5: from the far side of a rope, FIL library route C's balcony)
}
