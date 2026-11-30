extends RefCounted
## One Backyard Paintball map. Subclass it (scripts/modes/paintball/maps/<id>.gd), fill the fields in
## _init(), build the level in build(), and add it to scripts/modes/paintball/maps.gd. The mode reads only
## what is here, so a new map plugs in without touching paintball.gd.
##
## Coordinates are world metres; y = 0 is the ground. Team 0 = RED, 1 = BLUE.
##   build(m)          every peer: geometry, colliders, visuals; call m.wall_in(...) for the hard walls and
##                     set `ground` (the lawn body: the storm makes it slippery)
##   props(m)          server only: movable furniture / cover props (m.furniture(...), m.game.spawn(...))
##   spawn_point(t, k) where the k-th player of team t starts a round
##   deck_point(side)  where an eliminated player goes to heckle (side -1 / +1: the nearer deck)
## Data the mode and the bots use:
##   bases[t]          team base (paint refill within base_r, bots retreat here)
##   jugs              paint jug pickup spots (full reserve refill, respawn)
##   weapons           [[pos, weapon id], ...] weapon pickups (scripts/modes/paintball/guns.gd WEAPONS)
##   cover             spots next to cover; bots pick one on the far side from their enemy
##   hedges            [[centre, size], ...] cuttable hedges (props: the robo-mower eats them)
##   pool / tramps / sprinklers / mower_lanes   features the problems use (empty = that problem is skipped)
##   crate_box         Rect2 (x, z) where supply drops land; dog_start: where Biscuit comes out
##   size              "small" | "medium" | "large": the rotation (maps.gd) fits it to the head count;
##                     round_time and max_team (spawn slots per team) go with it
##   nav               bot waypoints (Vector3 on a walkable floor); pb_bots.gd links the ones that see each
##                     other and walks the graph when something solid is in the way (houses, upper floors)
## Bases sit at -x (RED) and +x (BLUE); decks at -z / +z (see deck_point). Every map is mirrored on x = 0.

const Build = preload("res://scripts/build.gd")

var id := ""
var name := ""
var half := Vector2(17, 13)
var bases: Array = [Vector3(-15, 0, 0), Vector3(15, 0, 0)]
var base_r := 3.6
var buckets: Array = []
var deck_z := 16.0
var deck_x := 11.0
var deck_y := 3.2
var jugs: Array = []
var weapons: Array = []
var cover: Array = []
var hedges: Array = []
var pool := Vector3.INF
var pool_r := 2.1
var tramps: Array = []
var tramp_r := 1.5
var tramp_top := 0.7
var sprinklers: Array = []
var jet_len := 7.0
var mower_lanes: Array = []
var crate_box := Rect2(-6, -7, 12, 14)
var dog_start := Vector3(0, 0.6, -6.5)
var kill_y := -8.0
var cam_shot := "0,22,30,0,0,0"    # tools/level_shots.sh overview camera
var ground: StaticBody3D = null
var size := "medium"
var round_time := 90.0
var max_team := 6
var nav: Array = []
var nav_links: Array = []           # filled by pb_bots.gd
var blurb := ""                    # one line for the round-1 card


func build(_m) -> void:
	pass


func props(_m) -> void:
	pass


func spawn_point(t: int, k: int) -> Vector3:
	var b: Vector3 = bases[t]
	k = k % maxi(6, max_team)
	return b + Vector3((-1.0 if t == 0 else 1.0) * (k / 3) * 1.2, 1.3, (k % 3 - 1) * 1.8 + randf_range(-0.2, 0.2))


func deck_point(side: float) -> Vector3:
	return Vector3(randf_range(-deck_x, deck_x), deck_y, side * (deck_z + 0.3))


## Which problems this map supports (the mode skips the rest).
func supports(problem: String) -> bool:
	match problem:
		"sprinklers":
			return not sprinklers.is_empty()
		"mower":
			return not mower_lanes.is_empty()
	return true


## The arena cage: invisible player-only walls (layer 2, like the deck barriers: balloons and paint fly
## through) along the visible edge of the fight (the fences), CAGE_H tall, so no trampoline bounce or
## launch lands anyone outside it (playtest 2026-11-29: a BOING bounce cleared the backyard fence). The
## heckler decks sit outside it (the eliminated are teleported up there and back). Every map with
## trampolines calls it; pb_lab.gd paintball_tramp_<map> bounces off each one and checks.
const CAGE_H := 40.0
var cage_rect := Rect2()   # x/z of the cage (empty = only the hard walls, wall_in)


func cage(m, x_half: float, z_half: float) -> void:
	cage_rect = Rect2(-x_half, -z_half, x_half * 2.0, z_half * 2.0)
	var t := 0.3
	var slick := PhysicsMaterial.new()
	slick.friction = 0.0   # (running into it in the air doesn't hold you up there: you slide down)
	for s in [-1.0, 1.0]:
		Build.barrier(m, Vector3(x_half * 2.0 + t * 2.0, CAGE_H, t), Vector3(0, CAGE_H * 0.5 - 1.0, s * (z_half + t * 0.5))).physics_material_override = slick
		Build.barrier(m, Vector3(t, CAGE_H, z_half * 2.0 + t * 2.0), Vector3(s * (x_half + t * 0.5), CAGE_H * 0.5 - 1.0, 0)).physics_material_override = slick


## Cover spots on the two long sides of a box obstacle (centre on the ground, size): bots hide there.
func add_cover(c: Vector3, sz: Vector3, gap := 0.7) -> void:
	if sz.x > sz.z:
		for s in [-1.0, 1.0]:
			cover.append([c + Vector3(0, 0, s * (sz.z * 0.5 + gap)), c])
	else:
		for s in [-1.0, 1.0]:
			cover.append([c + Vector3(s * (sz.x * 0.5 + gap), 0, 0), c])


## The same thing on both halves: p and p mirrored on x = 0.
static func both(p: Vector3) -> Array:
	return [p, Vector3(-p.x, p.y, p.z)]
