extends "res://scripts/modes/round_mode.gd"
## __NAME__: a SmuckoDome mini-game (best of 3). Made with the mini-game kit: docs/MINIGAMES.md.
##
## This file starts as a tiny working game, KING OF THE KIDDIE POOL: stand in the kiddie pool to
## score, most points when the clock runs out wins the round. Replace it with your game.

## Everything the lobby, vote menu and how-to-play card need to know. id = the folder name.
const META := {
	"id": "__ID__",
	"name": "__NAME__",
	"type": "__TYPE__",            # Free-for-all, Teams, 1 vs All, Co-op, Crews
	"quick": true,                 # short best-of-3 game: gets the QUICK tag and filter
	# "music": "party",            # optional background music set: party, racing, tense, sporty, sneaky, casino
	"players": [2, 12],
	"author": "__AUTHOR__",
	"card": {
		"goal": "Stand in the kiddie pool. Most time in the pool wins the round. Best of 3.",
		"how": [
			"Get in the pool and stay there. {grab} people and drag them out.",
			"{slap} knocks people over. {sprint} to get back in fast.",
			"Points only count while you're in the water.",
		],
		"tip": "Three people in one kiddie pool is a party. Four is a fight.",
		"team": "__TYPE__",
	},
	# Camera for the vote-menu picture (games/<id>/level.png): "x,y,z,target_x,target_y,target_z"
	"shot_cam": "0,14,16,0,0,0",
	# Extra headless tests this game defines (Net.lab == name). "smoke" always runs.
	"labs": [],
}

const POOL := Vector3(0, 0, 0)
const POOL_R := 2.2
const ARENA := 9.0


func _init() -> void:
	round_time = 45.0
	cam_dist = 10.0
	cam_pitch = -35.0
	spawn_center = Vector3(0, 1.0, 6)


## Runs on every computer: build the level (must come out the same everywhere).
func build_static() -> void:
	Build.box(self, Vector3(ARENA * 2, 1, ARENA * 2), Vector3(0, -0.5, 0), GRASS)
	Build.surround(self, Vector3.ZERO, Vector2(ARENA, ARENA), 3)   # neighbours' houses and trees outside the fence
	Build.cyl(self, POOL_R, 0.5, POOL + Vector3(0, 0.25, 0), Color(0.3, 0.65, 0.95), Vector3.ZERO, false)
	Build.board(self, "KIDDIE POOL", POOL + Vector3(0, 0, -POOL_R - 0.6))   # a real sign, not floating text
	Build.fence_wall(self, Vector3(ARENA * 2, 1.2, 0.2), Vector3(0, 0.6, -ARENA))
	Build.fence_wall(self, Vector3(ARENA * 2, 1.2, 0.2), Vector3(0, 0.6, ARENA))
	Build.fence_wall(self, Vector3(0.2, 1.2, ARENA * 2), Vector3(-ARENA, 0.6, 0))
	Build.fence_wall(self, Vector3(0.2, 1.2, ARENA * 2), Vector3(ARENA, 0.6, 0))


## Players start in a ring around the pool every round.
func round_spawn(_pid: int, i: int) -> Vector3:
	var a := TAU * i / maxf(players().size(), 1.0)
	return POOL + Vector3(cos(a), 0, sin(a)) * 6.0 + Vector3.UP


func setup_round(_n: int) -> void:
	pass   # reset props, hazards... for the next round


## Server only, while the round is on. Call end_round([peer ids]) to finish it early;
## otherwise timeout_winners() (most round_points) decides when the clock runs out.
func round_tick(dt: float) -> void:
	for p in players():
		var d: Vector3 = p.global_position - POOL
		if Vector2(d.x, d.z).length() < POOL_R and d.y < 1.5:
			add_points(p.peer_id, dt)


func round_lines() -> Array:
	var parts: Array = []
	for pid in round_points:
		parts.append("%s %.0f" % [pname_of(pid), round_points[pid]])
	return ["In the pool: " + "  ".join(PackedStringArray(parts))] if not parts.is_empty() else []


## Test bots head for the pool, grab and slap a bit.
func bot_input(pid: int, t: float) -> Dictionary:
	var p = game.players_by_peer.get(pid)
	if p == null:
		return {}
	var to: Vector3 = POOL - p.global_position
	var m := Vector2(to.x, to.z).limit_length(1.0)
	return {"m": m, "r": m, "a": Vector3(m.x, 0, m.y), "b": (2 if fmod(t + pid, 3.0) < 1.0 else 0) | (4 if fmod(t + pid, 2.3) < 0.1 else 0)}


## Extra lines for the results screen.
func extra_results() -> Array:
	return []
