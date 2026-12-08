# THE FLOOR IS LAVA

## 0. The tower (rooms rework, built 2026-12-04): what the game is now

Owner's playtest (2026-12-03 night), on the dollhouse tower built the day before: "The climbing is much better,
great job" but "the floors are too small and too easy"; "a large enclosed room where you had to find a path to
the next floor, not a diorama/doll house style maybe 2-3x the current height and at least 1.5 wider (like you had
no idea there was another floor while playing in it) i don't know how the camera angles work for this"; "more
things to climb on per level, but not everything is a real path up"; "give like 5-10 seconds before the lava
starts to rise again per floor. it felt pretty immediate"; "i don't want the arrows and Go or whatever notices
that the next floor is open". The movement (jump feel, mantle, step up, climb volumes) is unchanged; the level,
the camera and the pacing changed. Sections 1-14 below are the original three-room design (the lava physics,
lurkers and touch rules in them still hold).

**One climb is the match.** A house of 7 closed rooms stacked up, then the roof with a water tower: garage,
kitchen, kids' room, laundry, living room, library, attic, roof. 2-16 players. Last one dry wins; the results
rank everyone by the highest floor they stood on.

| | |
|---|---|
| Rooms | 25 x 15 m inside (was 16 x 9: 1.56 x wider, 1.67 x deeper), 8.7 m to the ceiling (was 3.7: 2.35 x), floor to floor 9.0 m (0.3 m slabs). Walls on all four sides and a solid ceiling: inside a room you can't see any other floor. The outside is one house (cream siding); inside each floor has its own wall paint, floor, lamp colour and furniture |
| Floors | **7 + the roof** (was 9 + roof), see "why 7" below. Garage (cinder block, car, hanging storage lofts, pallet rack), kitchen (checkerboard, tiled wall, cabinet staircase, island, pot rack), kids' room (pink, giant toy blocks, bunk beds, swing), laundry (aqua, washers, boiler, drain pipe, drying loft), living room (wallpaper, fireplace, chandelier, bookcase wall, curtains), library (green, galleries with rolling ladders, book stacks, reading balcony), attic (bare wood, rafters, collar beams, trunks) |
| Exits | 3 hatches in every ceiling (`HOLES`), each a different kind of climb in a different part of the room: a ladder up the wall into it, a rope or pipe hanging down through it, a perch right under it to jump up and pull yourself over its rim (2.1 m), or climbing holds you climb and then traverse sideways into it. Shut (a collider and a plain wooden lid: a square in the ceiling) until the lava reaches that floor |
| Real routes | 3 per floor (21 + the water tower), 3-6 moves each up 6.9-9 m: furniture steps of up to 1.8 m (jump and pull up), gaps of up to 1.4 m, ladders, ropes, pipes, climbing walls, hung platforms. Harder higher up: narrow book stacks with gaps, jumps onto hanging lamps, ropes you only reach from a beam, ladders that start 2 m over the last perch |
| Decoys | 3-4 per floor (22): ladders to shelves that go nowhere, ropes and pipes that end under the ceiling, climbing walls up to a ledge, pendant lamps, a loft over the reading nook, the swing. Each is a real dead end (lab `lava_decoys`): from its top no hatch and no higher perch or climb of a real route is in reach |
| Guidance | **none.** No ▲ markers on the routes, no ▲ under the hatches, no green lights, no red/green frames, no "OPEN!", no "GO!" (round_mode `quiet_go`), no "THE FLOOR IS LAVA!", no "OW!". A hatch opening shows in the world only: the lid swings up (slowly) with a creak and a wooden thunk (`fil_hatch`, heard across the room), a puff of dust falls, and daylight from the room above spills down the gap (a soft spotlight, warm white). Elimination lines (TOASTED, SWAP) stay. HUD: the chips `LAVA F4`, `DRY 6/9` and the pants-on-fire / lurker key chips |
| Lava | grace 5 s; per floor: creeps (0.2 m/s) through the last metre under the next floor, the hatches open when it's 0.15 m under it, it **pauses** (`PAUSES`: 5 s on every floor since 2026-12-05; was 9, 8, 8, 7, 7, 6, 6) with the floor still dry, then surges up through the room (0.40 m/s on the garage, +0.03 per floor: 0.58 in the attic; was 0.30 + 0.025). When nobody dry is left below the next floor it runs at 1.2 m/s to that floor's creep zone. Head count scales it x1.0-1.12. On the roof 0.12 m/s until it drowns the water tower |
| Furniture | the old lava props (floaters tip, sinkers sink, wood burns), 4/6/8/10 per floor by head count, spawned when the floor below opens (none inside a fixture or over a hatch below); floaters that rise to 6.8 m over their floor go |
| Performance | colliders are boxes; climb volumes are boxes on their own layer; every floor's furnishing hangs under its own node and clients draw only the camera's floor and the ones next to it (`_vis_tick`), all of them during the fly-over. Lamps: 3 down-pointing spots per room, no shadows. Furniture only for the floors in play, as before. build_static is deterministic (no random placement; the holds' colours use a fixed seed) |
| Rules kept | hot-foot then toast, lurkers (drag, splash, one swap), shoves; reaching a floor for the first time puts your pants out (the sprinkler) |

**Pacing (lab `lava_pace`, someone always below, 1-4 players).** Owner, 2026-12-05: "speed up lava time, 5
second" (and "I ... always beat the lava, there's 0 challenge"): the pause is 5 s everywhere and the surge is a
third faster. Before -> after:

| Floor | hatches open at | pause | window to the next floor |
|---|---|---|---|
| 1 garage | 0:11.5 -> 0:11.5 | 9 -> 5 s | 40.7 -> 30.0 s |
| 2 kitchen | 0:52 -> 0:41.5 | 8 -> 5 s | 37.6 -> 28.7 s |
| 3 kids' room | 1:30 -> 1:10 | 8 -> 5 s | 35.9 -> 27.4 s |
| 4 laundry | 2:06 -> 1:37.6 | 7 -> 5 s | 33.5 -> 26.4 s |
| 5 living room | 2:39 -> 2:04 | 7 -> 5 s | 32.0 -> 25.4 s |
| 6 library | 3:11 -> 2:29.4 | 6 -> 5 s | 29.9 -> 24.6 s |
| 7 attic | 3:41 -> 2:54 | 6 -> 5 s | 28.8 -> 23.8 s |
| roof | 4:10 -> 3:18 | | the tank top drowns at 4:56 -> 4:04 |

The clock is 6:00. A window is: the pause (the floor is still dry: get onto something), ~20-14 s of surge (8 m
of room), 5 s of creep (the last metre). `lava_pace` wants pauses of 4-6 s, windows of 20-32 s, each floor no
slower than the one below and the roof at 150-260 s. A bot that knows its route climbs a floor in 3-19 s (`lava_routes`), so
a player who has found the way has time; one who wanders onto a dead end with the lava coming doesn't.
With everyone up, the FAST rule brings the lava after them, so good groups don't wait: the 8-bot match
(`lava_climb`) ends at 2:43, 16 bots at 3:05; humans who have to find the routes take longer (5-6 min).

**Why 7 floors, not 10.** Each room is now 9 m of climbing instead of 4 m, and finding the way takes time.
Nine rooms at ~33 s each plus the roof would put the roof at ~5:30 and the end near 7 min even when everyone
climbs well, and the later floors would blur together. Seven distinct rooms give the 5-6 minute match the
owner asked for (4:10 to the roof, ~5:00 to drown the tank), with each floor's window still 29-41 s and the
pause 6-9 s. The bathroom and the loft were cut and the study became the library.

**Camera.** The orbit camera (scripts/camera_rig.gd) is a SpringArm3D on the player: its sphere stops at
colliders, so in a closed room the walls, the ceiling and the furniture already keep it inside, except where the
arm starts: the pivot rides 1.75-2.45 m over your feet, which pokes into the ceiling on a high perch, and an open
hatch is a hole the arm went straight through when you looked down from under it (the lab without the hook: 171
of 2760 views outside the room, up to 7 m out, in the room above or behind a wall). The fix is a small opt-in core
hook: a mode can define `cam_bounds(focus) -> AABB`; the rig keeps the pivot inside that box and shortens the arm
where its ray leaves the box (0.35 m margin); modes without the method are untouched. This mode returns the room
of the floor the pivot is on (feet + 0.75 m, so a lurker gets the room the lava is in; the roof is open air: no
box). Looking up at an exit: the camera swings under you and the arm shortens (rig as before, up to +40°); under
a low ceiling it pulls in; in corners and on ladders against a wall it stays between you and the wall. No wall
fading is needed: nothing outside the room is ever between the camera and you, and furniture in between stops
the spring arm as before. Default view: 7.5 m, pitch -10° (was 8.5 m, -16°) to see more of the room.
Lab `lava_cam`: 138 places (every corner, every perch of every route, half-way up every climb against its wall,
under every hatch) x 5 yaws x 4 pitches (-70, -25, +10, +40): the camera is never outside the room (0 of 2760).

**Climbing (core, scripts/entities/player.gd).** Unchanged since 2026-12-03. Every mode got: coyote time
(0.12 s), a jump buffer (0.13 s),
four extra ground rays round the feet for "can I jump" (edges, small perches), no friction while airborne or
just after a jump, and no walk force into static walls (that push's friction killed jumps made against a wall:
0.22 m instead of 1.29 m, and held you on walls in the air). Opt-in per mode (`p.parkour = true`, only this game):
**mantle** (jump at a ledge your hands reach, up to 0.95 m over your centre: a 2.6 m ledge from the floor, not
3.4 m), **step up** (walk into something up to 1.15 m high and you climb onto it), **climb volumes** (StaticBody3D
on `CLIMB_LAYER`, meta `climb_n` = the outward normal or zero for a rope, `climb_top`): push toward it to go up
(3.5 m/s, sprint 5; was 2.7), away to go down, sideways along ladders and climbing walls, {jump} leaps off toward where you push, and
at the top you're put onto whatever is there; air control 7.5 (3 elsewhere). Climbing/mantling bodies (net flag 32)
are posed by `scripts/entities/climb_pose.gd` (2026-12-07; owner: the old holding pose looked "like a mummy with the
arms forward"): a SkeletonModifier3D on the character's skeleton with two-bone IK per limb. Walls (ladders, holds,
pipes): hand over hand, one hand reaching above the head while the other pulls down past the shoulder, the opposite
foot stepping up with it (knees out), head up; the cycle is driven by how far the drawn body moved (up = forward,
down = backward, still = both hands on + a hang sway). Ropes: hand over hand on the rope's axis, legs wrapped and
pulling together, a gentle swing when still. Mantle: both hands planted on the ledge (rays when it starts), the body
rises past them, the legs kick, then a knee swings up onto the top. Every peer works it out from flag 32, the drawn
body and the static level (climb volumes are on every peer): nothing extra on the network. Blends in/out over 0.15 s.
Screenshots: `CLIMB_SHOTS=<dir> xvfb-run -a godot --path . --resolution 1280x720 --fixed-fps 60 -- --host
--port=<lab port> --mode=floor_is_lava --no-intro --lab=lava_climbshot` saves wall / rope / mantle sequences
(side, back and front cameras) and quits.
(`CLIMB_ONLY=mantle` for one sequence.)

**Climbing feel (2026-12-07, game_feel_guide.md step 4).** All climb / mantle / step-up numbers now live in one
table, `scripts/feel/climb.gd` (the old `MANTLE_*` / `CLIMB_*` / `STEP_*` names in player.gd read it; the level
generator's `MANTLE_UP` 0.95 is unchanged, so towers and their validator are the same). Still parkour-only (this
game). Lab `lava_pk_feel` traces every tick of each move on a row of test pieces; `lava_pk_net` runs a real
`--join` client with `--fake-lag=60,10,0` through vault -> rope (sprint gear) -> pull-up and checks it draws itself
where the server has it (0.00 m off at rest, largest drawn step 0.19 m, no snaps). Before -> after:

| | before | after |
|---|---|---|
| waist-high (1.0 m) vault, walking / sprinting | 0.40 s, speed to 0, costs 0.44 / 0.49 s | 0.22 / 0.20 s, out at 5.5 / 8.0 m/s, costs 0.02 / 0.07 s |
| head-high (1.8 m) pull-up from standing | 0.48 s | 0.35 s |
| 2.6 m pull-up standing / running jump | 0.55 / 0.58 s, out at 2.8 m/s | 0.40 / 0.37 s, out at 5.5 m/s (sprint 8.0) |
| knee-high (0.4 m) step | stops dead, 0.12 s push, costs 0.32 s | at once, never under 4.4 m/s, costs nothing |
| 0.7 m step pushing slowly | 0.17 s | 0.12 s (running at it: at once) |
| hands reach (out / over centre / under centre) | 0.73 / 0.95 / -0.55 m | in the air 0.93 / 0.95 / -0.75 m (not higher: 3.4 m walls stay out of reach, even sprint-jumping) |
| catch after letting go of the stick | lost | kept for 0.1 s |
| climb up / sprint-climb / sideways | 2.7 / 2.7 / 1.6 m/s | 3.5 / 5.0 / 2.2 (3.1 sprinting) m/s |
| climb jump, stick toward the wall | a leap out | a lunge 1.56 m up the climb, caught again at the top |
| climb jump sideways | 3.6 m/s along | 5.0 m/s along: crosses a 2 m gap to the next wall |
| landing from 3 m, holding forward | speed 5.5 -> 0 on touch | keeps 5.0 m/s (no stun), answers the stick the next frame |

How: a mantle's time scales with how far you rise (0.2 s waist-high to 0.4 s head-high), you move forward as soon
as your feet near the lip, and it ends past the lip at your run-up speed (the take-off speed for a jump into a wall,
at least a walk) the way you hold. On the ground, anything under knee height (0.5 m) is stepped up at once at
speed; waist-high is vaulted at once when you run at it (3 m/s+), else after a 0.08 s push. In the air the catch
reaches further and lower (the chest brushing the lip; not higher, so 3.4 m stays out of reach), up to 10 m/s falling, and the last stick
direction counts for 0.1 s. Landing: while coming down fast you stay frictionless till the feet are down (the
ground ray sees the floor a tick early and the impact's friction stopped you dead). Knee steps count as
`pk_stats.steps`, not mantles (no mantle sound, no climb pose). Onto a narrow perch (no floor 0.6 m ahead at the
end: a beam, a lamp) you come out at 1 m/s and stay on it instead of running off. The top of a climb looks for a
place to stand up to 1.5 m out (was 1.1: from the far side of a rope the library's balcony was out of reach), and
the jump that carries you onto a climb no longer fires again as a climb jump. Bots don't let go of a jump that is
still pending (one pressed during a mantle goes off as it ends): lava_routes 22 of 22, every route 2.1-3.9 s.

**Jump feel (2026-12-04, "smooth as a platformer").** Owner: "can you sprint jump like other platformers? ...
This needs to feel as smooth as a platformer for this game to work." Also: the character "falls over or tilts
weirdly like a game piece" and has "a weird red circle before the feet". First behind the `parkour` flag (only this
game). **2026-12-05: every mode** (owner: "make the floor is lava character movement/controls changes work across
the board"); only mantle and climbing stay behind `parkour`. A mode opts out per part with `feel_off` (mode.gd:
"jump", "upright", "shadow"); a launch (trampoline, explosion, balloon, shove) flies on plain physics; bots' one-tick
jumps stay full jumps; landing never knocks you over, from any height, in any mode, and neither does being
thrown up (a trampoline: owner 2026-12-05; a mode can opt back in with `fall_knock`). Tuning block in player.gd
(`PK_*`), labs `lava_jump_feel`, `feel_lobby`, `feel_deadline`, `feel_tltw` (scripts/feel_lab.gd).
- **Momentum:** in the air you keep your take-off speed. The stick steers toward its direction at 18 m/s² up to
  that speed (at least walk 5.5, at most sprint 8.0); pulling back slows you; no stick = you carry on (0.8 m/s²
  drag). No ground braking from the take-off tick on. Before, the air target was walk speed (and zero with no
  stick), so a sprint jump lost its speed within ~0.3 s.
- **Variable height:** let go of jump while rising and the upward speed is cut to 2 m/s: tap = short hop
  (0.34 m), hold = full (1.42 m). Bots hold jump to the top. The held state is the `b` bit 1 every input packet
  carries, so the release reaches the server (lab `lava_jump_net`: a real `--join` client's holds and taps).
- **Arc:** take-off 7.0 m/s (+0.3 at full sprint), gravity x1.7 rising, x1.0 while held near the top
  (|vy| < 0.8: a short hang), x2.4 falling, fall cap 15 m/s. Done as an extra force scaled by gravity_scale (the
  lurker's 0 stays 0). A parkour landing isn't a "hit hard" knock-down.
- **Upright:** pitch and roll are axis-locked while you're up, so runs, jumps, landings and wall bumps never tip
  you (yaw as always). A knock-down unlocks them; getting up, the spring brings you near upright, the lock snaps
  the rest.
- **Looks:** net flag 64 = drop shadow, 128 = platformer air poses (every mode now). Players have no colour ring (it rode along with the feet and tilted
  with the body, so it showed in front of them) but a platformer drop shadow: a soft blob straight below on
  whatever is there, smaller and fainter the higher you are. In the air: one "jump" pose for the whole hop;
  "fall" only when dropping faster than 10 m/s.

| lava_jump_feel (parkour, flat ground) | before | after |
|---|---|---|
| standing jump, held: rise / air time | 1.29 m / 0.97 s | 1.42 m / 0.80 s |
| standing jump, tapped (0.05 s) | 1.29 m (no difference) | 0.34 m / 0.23 s |
| walking jump: distance / rise | 5.13 m / 1.28 m | 4.39 m / 1.42 m |
| sprint jump: distance / rise / air time | 5.53 m / 1.28 m / 0.95 s | 6.15 m / 1.52 m / 0.83 s |
| sprint jump: speed at take-off -> landing | 7.36 -> 5.43 m/s | 7.36 -> 7.35 m/s |
| sprint jump, stick let go at take-off: distance / landing speed | 0.46 m / 0 m/s | 5.59 m / 6.1 m/s |
| ... slide after that landing | 0 m | 0.08 m |
| turnaround on the ground (to -5 m/s) | 0.12 s | 0.12 s |
| body tilt during runs and jumps | wobbles | 0.0° |


**Bots** follow the routes (waypoints go / jump / climb / up; a climb in the middle of a route ends when they
stand on what it led to), pick the least used and nearest route on their floor, climb it up to its last perch
while the hatches are shut and wait there, and give up a stuck route after two tries. (Since 2026-12-05,
section 0b, they really do climb on while the hatches are shut, walk round furniture on the floor and re-press
a jump they were still holding.)

**Labs** (META.labs): `lava_moves`, `lava_jump_feel`, `lava_jump_net` (movement, unchanged), `lava_routes` (a bot
climbs every one of the 22 routes, 45 s each at most), `lava_decoys` (3+ decoys and 2+ routes per floor; every
decoy a dead end), `lava_cam` (the camera never leaves the room), `lava_pace` (the table above; pauses 5-10 s,
windows >= 25 s, roof at 200-300 s, the tank drowned before the clock), `lava_climb` (8 bots), `lava_climb_16`,
`lava_procgen`, `lava_seed_net` (procedural towers, section 0b; all the others build the classic tower unless
given `--fil-seed`),
`lava_float`, `lava_touch`, `lava_unstuck` (never lifts you a floor), `lava_sfx` / `lava_sfx_net` (the sounds, on the host and
on a real `--join` client; see "Sound" below). Labs park spare players on a bench outside
the house (`BENCH`). Screenshots: `--lab=lava_shot_f<k>` (floor k: lava on its floor, its hatches opening, bots
climbing its routes; aim with `--cam`, floor k's floor is at y = 9k) and `--lab=lava_shot_tower` (no front walls,
every floor drawn) with `--cam=0,34,95,0,32,0`.

**Sound (2026-12-05).** With no banners, sound is the cue. Everyone hears, positionally: the lava **surge**
(`fil_surge`, a deep swell) when it starts rising, at the end of the grace and of every pause; the **hatches** as
each lid swings up (`fil_hatch`, from the client's lid state: a creak and a thunk, size 1.2 so the far side of a
25 m room hears it at about -10 dB, never louder than the room's other sounds); **landings** (`fil_land`, a fall
faster than 4 m/s, louder the faster), **mantles** (`fil_mantle`, hands on the ledge and a scuff) and **climbing**
(`fil_climb`, a tap on the grab and every 0.38 s while moving on it), all decided on the server from the parkour
bodies (`_parkour_sfx`, only this game has parkour); a **sizzle** (`fil_sizzle`) on hot feet and a bigger, lower
one when someone is toasted; a short brass **fanfare** (`fil_roof`) when someone first stands on the roof. Under
you: the bubbling lava loop (`fil_lava_loop`), its level only from how far the lava is below your feet (`lava_amb_db`:
-4 dB at the surface, -15 dB 3 m up, -28 dB a floor up, silent two floors up; the camera's height once you're out).


## 0b. Procedural towers (pilot, 2026-12-05)

Goal: keep the climb fresh over many matches without losing what the owner liked (big closed rooms, each floor
its own room, three ways up, lots to climb that goes nowhere). **Hand-made pieces, random arrangement**: every
match the host picks a seed and every peer builds the same tower from it. Seed 0 is the classic hand-built
tower (`HOLES` + `_f_*`), kept as it was.

**What changes per match.** Garage first, attic last, the five rooms between in a shuffled order. On every floor:
which three route pieces of that room make the real ways up (out of four per room, weighted toward easy pieces low
down and hard ones high up, different exit kinds where the room has them), which wall each stands against, where
along it (0.5 m grid), mirrored or not, so where the three hatches are (>= 7 m apart, clear of the ceiling lamps,
of the landing spots below and, in the attic, of the roof's water tower); three or four decoy pieces in the free
wall space (>= 2.5 m from the routes) and the odd prop. Gaps of "stretch" pieces grow a little higher up.

**Code.**
- `scripts/procgen/seeded.gd` (any mode): one seeded stream per part (`Seeded.new(seed, ["fil", k, theme,
  attempt])`), grid picks, weighted picks, a Fisher-Yates shuffle on the stream, `random_seed()` (the only
  unseeded draw, host only), `layout_hash()` (md5 of a canonical dump, floats to 1 mm).
- `scripts/procgen/reach.gd` (any parkour level): a level as plain data (surfaces, climbs, goals), linked by the
  moves a body can make and searched breadth-first: fewest moves to every goal, the kinds of moves on the way.
  Two sets of limits from the movement constants in player.gd (read, never changed): `safe()` (what a bot does
  every time: 1.82 m pull-ups = `0.85 + MANTLE_UP`, gaps 2.2 m flat / 1.9 m rising 0.8 / 1.45 m rising 1.8,
  climbs whose bottom is within 2.1 m over you, 1.6 m out with a jump; calibrated on the classic routes that
  `lava_routes` climbs) and `best()` (a great jumper: 5.5 m flat, 1.8 m less per metre up, nothing over 2.8 m;
  the hands' sphere (centre + 0.25, r 0.45) reaches a climb's bottom 3.0 m over the feet at most; less run-up
  off anything shorter than 2.5 m). `theory()` reports what PK_* allow on paper (rise 1.48 m, mantle 3.28 m,
  sprint gap 6.45 m), all limits stay under it.
- `games/floor_is_lava/procgen.gd`: the piece library (in the classic room's coordinates; a `Ctx` turns the
  home wall onto the target wall, mirrors, slides and records boxes / ladders / ropes / holds as data), the
  placement, the validator rules and the reroll loop. Nothing is built until a floor is valid; game.gd
  `_build_layout` / `_commit` then builds the records with the classic builders.

**Piece library** (28 routes, 28 decoys; `new` = made for the pilot, the rest are the classic routes and decoys):

| Room | Routes (exit) | Decoys |
|---|---|---|
| garage | rack (ladder), car + lofts (rope), tyres + drain pipe + hung shelf (rim), new: workbench + wall loft (pegboard holds) | paint shelf, hook rope, pegboard ledge, heater flue |
| kitchen | cabinets (rim), hutch (tile holds), island + pot rack (rope), new: counter-fridge-pantry-cabinet (ladder) | tall cabinets, hood duct, pendant lamps, new: spice shelves; prop: the big fridge |
| kids | bunk (ladder), toy blocks (rim), climbing frame (rope), new: beanbag-desk-toy shelf (climbing wall) | swing, bookshelf, kite shelf, new: block tower |
| laundry | washer + shelves (rim), drying loft (ladder), boiler (pipe), new: folding table-dryers-shelf (tile holds) | bed-sheet rope, corner shelving, detergent shelf, new: airing cupboard |
| living | sofa + bookcase (holds), piano + chandelier (rim), fireplace + chimney (ladder), new: armchair-sideboard-shelf (bell-pull rope) | curtains, tall bookcase, picture ledge, new: display cabinet |
| library | gallery (ladder), book stacks (rim), balcony (holds), new: chair-catalogue-bookcase-reading lamp (rope) | right gallery, reading loft, bell rope, new: book tower; prop: globe |
| attic | collar beam (rope), wardrobe + beam (rim), chimney corner (ladder), new: suitcase-crates-dresser (gable holds) | ridge rope, storage platform, rafter ledge, new: dormer ledge |

Changes to classic pieces when they move: the garage's high shelf hangs on chains (it touched a side wall); the
attic's collar beam stands on two posts and is 0.9 m deep (bots fell off the 0.6 m one), its rope 0.2 m nearer.

**Validator** (`procgen.gd check`; every rule rerolls the floor with the next attempt number):
1. every hatch can be reached from the floor with `safe()` moves (the floor is one surface, and the landing
   spots under the floor below's hatches are kept clear, so that also covers people coming up from below);
2. not too easy: the nearest hatch at least `RAMP_MIN` moves away (4 on floors 1-6, 5 in the attic) and the
   three together `RAMP_SUM` (13, 13, 14, 14, 14, 15, 16: the classic tower meets this ramp), and no hatch's
   way is a plain staircase (steps only, no gap, no climb);
3. even a great jumper (`best()`) needs more than two moves from the floor to any hatch;
4. every decoy is a dead end for that great jumper: from its top no hatch is reachable without going more than
   1 m back down;
5. every bot waypoint stands on something.

All numbers go in snapped to 1 mm, and "back down" means more than 1.02 m. Fix of 2026-12-05: seed 103613's
library had a decoy exactly 1.0 m over a book stack. The generator (doubles) said dead end; the built tower
(float32 colliders at 36 m) said leak, so `lava_procgen` failed on it. `lava_procgen` now also checks every
generated floor as the build sees it (`_as_built`: heights and rects through float32 at the floor's height) and
fails on any difference (`built_mismatch`). With the old rules that check finds 103613 F5; with the fix,
seeds 1-1200, 103000-103999 and the 200-seed default show none (`FIL_SWEEP_N=1200 FIL_SWEEP_FROM=1`).
After `MAX_ATT` (40) failures a floor falls back to its classic room. Pieces never overlap (0.5 m margin),
stay inside the room, keep 1 m round the hatches below and the garage spawn rows clear.

**Seed.** `--fil-seed=N` (or `FIL_SEED=N`) on the host / server forces a tower (0 = classic); the practice
round and a restart rebuild the same one (`level_key()` "fil:N" -> `game.replay_level`). Otherwise a fresh
1..999999. Clients build when `_c_seed` arrives (right after the mode loads; late joiners and spectators get it
when they spawn). The number is shown small: the Tab card's corner chip ("FREE-FOR-ALL · TOWER 482913",
`tab_card()`) and the last line of the results card's details (hold Tab). Labs written for the classic tower use
seed 0 unless given `--fil-seed`.

**Bots** (also helps the classic tower): on a room's floor, far from their target, they walk round the furniture
(a 0.5 m grid, breadth-first); with the hatches shut they climb on to the route's last perch and wait there (the
note above said so, the code waited on the first one); a jump held after a mantle is let go for a tick so the
next jump is a fresh press (bots stood under ledges for 6 s).

**Labs and tools.** `lava_procgen`: the generator + validator on 100 seeds (`FIL_SWEEP_N`; 200 until section 0c), nothing built
(pass and reroll rates, reasons, fallbacks, moves per floor, hatch layouts, determinism: each seed twice by two
generators), the validator on the colliders this run built, then a bot on every route of that tower.
`lava_seed_net`: a `--join` client and a late second one build the same tower (seed, layout hash, collider
hash). `lava_decoys` on a generated tower uses the validator's dead-end rule. `tools/fil_sweep.py -n 24 -j 3`:
`lava_routes` + `lava_climb` on 24 seeds and the classic tower, side by side, and every floor where bots got
stuck. Screenshots: `--lab=lava_shot_r<theme> --fil-seed=N --cam=...` (the room, wherever it is in that tower;
`--cam` as if on the garage floor).

**Numbers (2026-12-05).** Validator, 200 seeds (`lava_procgen`, 22 s, 111 ms a tower, slowest 239 ms):

| floor | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| valid at the first try | 39% | 44% | 49% | 52% | 39% | 27% | 35% |
| mean attempts | 2.4 | 2.0 | 2.2 | 2.5 | 2.9 | 4.7 | 2.7 |
| fell back to the classic room | 0 | 0 | 0 | 0 | 0 | 2 | 0 |
| fewest moves to a hatch (mean) | 4.1 | 4.1 | 4.1 | 4.2 | 4.3 | 4.4 | 5.0 |
| moves to all three (mean) | 14.8 | 14.7 | 14.8 | 15.0 | 15.2 | 15.4 | 16.6 |

Rerolls by reason (all floors, 200 towers): a decoy a great jumper escapes 1476, too easy 639, no room for a
route 304, no room for decoys 24, a hatch out of reach 20. 200 different hatch layouts per floor (198 on floor 6),
95 room orders, all 58 pieces used, deterministic (12 seeds generated twice by two generators). The classic
tower through the same rules: moves [4,5,5] [6,4,5] [5,6,5] [6,4,4] [4,5,5] [5,6,4] [6,6,5]; it fails only rule 4
once (a great jumper can sprint off the garage's 3 m pegboard ledge to the loft rope, 5.4 m).

Bots (`tools/fil_sweep.py -n 24 -j 3`, 10 min; after the bot fixes above, which the classic numbers include):

| | classic | generated (24 seeds) |
|---|---|---|
| routes a bot climbs (no lava) | 22/22 | 528/528 |
| slowest route per floor (s) | 4.6 3.7 3.7 3.4 3.6 12.2 4.3 | 4.4 4.8 5.2 6.8 5.5 4.1 5.0 |
| 8-bot match: on the roof | 60% | 67% |
| median floor reached | 8 (roof) | 8.0 |
| match length (s) | 195 | 206 |
| hatches open -> median bot on the next floor (s) | 11.7 4.4 10.7 3.5 4.4 3.1 2.9 | 8.6 9.0 8.1 7.7 8.7 9.0 7.2 |
| bots lost per floor | 1 0 0 2 0 0 0 | 0.4 0.2 0.3 0.6 0.2 0.7 0.2 |

Stuck: no route failed; two matches lost 3 of 8 bots on floor 4 (seeds 261769, 575956: lava caught bots that
came up late). The pacing (hatch schedule, 9-6 s pauses, 6:00 clock) is untouched: a generated floor takes bots
~8 s from the hatches opening, well inside every window (29-41 s).

**Open.** A host option in the lobby for the seed (needs the lobby owner); a pre-game "reroll tower" button;
more pieces per room (four routes each now: the variety is mostly where things stand, not what); the same
approach for Deadline / paintball maps later (seeded.gd and reach.gd are mode-free).

## 0c. Harder generated floors, a faster lava, the start camera (2026-12-05)

Owner's playtest of the procedural towers: "need a lot more objects per room; it's too easy to find the path
right now. I can find a path in a second or 2 and always beat the lava, there's 0 challenge"; "speed up lava
time, 5 second"; the aerial view at the start "circles the outside of the building". Seed 0 (the classic tower)
is unchanged except for the lava's pace, which is the same for every tower.

**More in every room** (`procgen.gd`, "generated pieces"). Besides the hand-made pieces against the walls, every
generated floor now gets free-standing things built from parameters, all on a 0.1 m grid:
- **Chains**: perches climbing from the floor anywhere in the room, a walk on the grid's axes that turns now and
  then. Each link is a pull-up onto a touching perch (rise 1.1-1.5 m), a jump across a gap (0.5 m up to a
  centre-to-centre reach of 2.15-2.4 m, rising up to 0.9 m), a rope to climb from about 2 m up (rising 2.0-2.4 m,
  the next perch 0.35 m off its top, the classic garage pipe's layout) or, higher up, a jump down 0.4-0.7 m to a
  lower perch (a longer way round). Up to 3 m a perch is a piece of furniture standing on the floor (a band round
  it), higher a shelf hung from the ceiling on chains or a platform on posts. Higher floors have fewer pull-ups
  (`MANTLE_P` 60% -> 30%), more ropes and drops and longer jumps (`ROPE_P`, `DROP_P`, `REACH_CD`), and smaller
  perches.
  - A **real** chain (`CHAIN_P`: each of the 3 ways up is a chain with 45% on the garage .. 75% in the attic;
    also whenever the room has too few hand pieces long enough for the floor) ends in a new hatch: a 2 x 2 m
    shelf at 6.9 m right under it (60%) or a rope down through it, 1 m off a perch at 4.6-5.4 m. It has at least
    `RAMP_MIN - 1` links and never only pull-ups.
  - A **false** chain (`FALSE_N`: 3 on the garage .. 5 in the attic) is built the same way and ends 4.0-6.3 m up
    in the air, 2.5 m or more from every hatch; its perches over 2.5 m keep 2.8 m from the real ways up. From
    below it looks just like a real one.
- **Furniture** (`MID_N` 5-8, 1.4-2.6 m: bookcases, a fridge, stacked boxes, crates; half back onto a wall),
  **teasers** (`TEASE_N` 2-4: shelves hung 3.4-5.4 m up, 2.5 m from the ways up and 2 m from the hatches) and
  **floor clutter** (`JUNK_N` 18 on the garage .. 30 in the attic, up to 1.1 m so you step over it: Kenney
  furniture models (boxes, tables, washers, desks, sofas, beds, bins...) on box colliders, barrels, crates,
  toy blocks), in each room's colours.
- All four hand decoys of the room (was 3-4).

**Harder ways up.** `RAMP_MIN` (fewest moves to the nearest hatch) 5 5 5 6 6 6 6 (was 4 4 4 4 4 4 5),
`RAMP_SUM` 16 17 17 18 19 19 20 (was 13 13 14 14 14 15 16). Each hand route piece knows its own length (the
fewest moves from the floor to its hatch, where it was made); a piece shorter than the floor's minimum is never
picked there, so 8 short classic pieces (garage rack, kitchen hutch, kids' climbing wall, laundry loft, boiler
and tiles, living-room bookcase, library balcony) now appear only in the classic tower, and the attic's
chimney and gable (5 moves) only in the classic attic. `lava_procgen` lists them as `pieces_retired`.

**Validation.** The same rules on everything, plus:
- the extras are items the validator may throw out again without rerolling the floor: a false chain whose
  top leads to a hatch goes; any other failure with the core (routes and hand decoys) valid on its own throws
  out teasers, then furniture, then false chains, then clutter, until it passes;
- every decoy on a generated floor is a **soft** dead end: from its top no hatch without going more than
  1.02 m back down, for the moves anyone makes (`Reach.safe()`). The old rule (a great jumper's 5.5 m leap,
  `Reach.best()`) still holds on the classic tower; in a room with 50 things in it that leap links nearly
  anything to something, so it now only proves that no hatch is two moves from the floor;
- `_walk_check`: bots walk round anything they can't step onto (`walk.gd`, as game.gd `_nav_grid` sees it):
  from where people arrive (the spawn rows, the hatches below) they reach the foot of every way up.
- `scripts/procgen/reach.gd` rejects surface pairs that are too far apart or too high before the full test
  (the same answers; floors went from ~20 surfaces to ~100).

**Bots.** On a generated chain a jump sometimes carries on into a pull-up onto the next perch; a bot standing on
a later perch of its route now carries on from there (it went back down for the one it skipped and looped).

**Start camera** (`flyover_at`, an opt-in hook in `scripts/flyover.gd`: a mode with `flyover_at(t)` flies its
own pre-game camera). The pre-game view is inside the garage, the room everyone starts in: it glides round the
room just under the ceiling (an ellipse 9.4 x 4.4 m round the middle, 7.0-7.5 m up, 36 s a lap, clear of the
lamps) and looks across the room at climbing height, so you see the clutter, the climbs and the shut hatches.
It points at nothing in particular: no guidance. Only the floors next to the camera are drawn now during the
fly-over too.

**Numbers (2026-12-05).** Things you can stand on per generated room (boxes, shelves, platforms, furniture;
not counting ladders, ropes and climbing walls), 40 seeds: before 13.6 13.4 13.3 14.2 14.8 14.4 17.4 (garage ..
attic), now 45 52 56 59 61 62 55. Validator, 600 seeds (`FIL_SWEEP_N=600 FIL_SWEEP_FROM=1`, `lava_procgen`,
430 s, 0.7 s a tower, slowest 1.5 s; the lab's default is now 100 seeds, ~55 s):

| floor | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| valid at the first try | 79% | 72% | 80% | 79% | 76% | 77% | 55% |
| mean attempts | 1.28 | 1.48 | 1.27 | 1.28 | 1.34 | 1.32 | 1.83 |
| fell back to the classic room | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| fewest moves to a hatch (mean; was) | 5.2 (4.1) | 5.4 (4.1) | 5.5 (4.1) | 6.1 (4.2) | 6.1 (4.3) | 6.1 (4.4) | 6.1 (5.0) |
| moves to all three (mean; was) | 17.5 (14.8) | 18.4 (14.7) | 18.8 (14.8) | 20.1 (15.0) | 20.5 (15.2) | 20.6 (15.4) | 21.1 (16.6) |

No floating-point mismatches between generated and built, deterministic, 599-600 different hatch layouts per
floor, 8545 generated chains (of 12600 ways up).

Bots (`tools/fil_sweep.py -n 24 -j 3`, 30 min; the faster lava applies to the classic tower too):

| | classic (seed 0) | generated (24 seeds) |
|---|---|---|
| routes a bot climbs (no lava) | 22/22 | 528/528 (one run lost to a port clash, passes alone) |
| slowest route per floor (s) | 4.6 3.7 3.7 3.3 3.6 12.1 4.3 | 4.7 4.6 4.9 5.6 6.0 5.9 6.2 |
| 8-bot match: on the roof | 40% (was 60%) | 56% (was 67%) |
| median floor reached | 6 | 7.2 |
| match length (s) | 171 (was 195) | 167 (was 206) |
| hatches open -> median bot on the next floor (s) | 6.2 4.4 3.8 3.8 13.8 3.0 3.3 | 8.1 8.7 15.4 22.6 22.8 18.1 17.0 (was 7-9) |
| bots lost per floor | 1 1 1 0 1 1 0 | 1.0 0.9 0.4 0.5 0.3 0.2 0.3 |

Bots know their route and still take 15-23 s a floor from floor 3 up (was ~8 s), against windows of 24-27 s:
people who have to find the way first get caught when they dither. 6 of 24 matches lost 3-4 of 8 bots on one
floor (mostly floors 1-2, where everyone starts together).

## 0d. Designed moves, a safe and a fast way, the lava from the route times (2026-12-08)

Fable review 3 (`docs/reviews/fable_review_3_game_feel.md`, 1c findings 1-2 and Part 2). Since the platformer
profile (walk 6.0 / sprint 8.5 m/s) and the new climbing, the generator's idea of a great player was stale, and
the owner had already found the tower too easy. Seed 0 (the classic tower) keeps its rooms and its lava.

**Measured limits** (lab `lava_pk_reach`, `games/floor_is_lava/reach_lab.gd`: binary searches on pieces built
for each trial, 10 m runway unless said; gaps edge to edge; "catch" = landed or caught by the hands and pulled
up). `scripts/procgen/reach.gd` `MEASURED` holds them; `best()` is them + 5%:

| Gap you clear (m), from a 10 m runway | walking (6.0 m/s) | sprinting (8.5 m/s) |
|---|---|---|
| level, landed on your feet | 5.31 | 7.69 |
| level, caught | 6.70 | 8.88 |
| 1 m / 2 m down, landed | 5.96 / 6.45 | 8.54 / 9.23 |
| 0.5 / 1.0 m up, caught | 6.72 / 6.72 | 8.88 / 8.88 |
| 1.5 / 2.0 / 2.5 / 3.0 m up, caught | 6.39 / 6.02 / 5.59 / 4.89 | 8.59 / 8.03 / 7.47 / 6.62 |
| 3.5 m up | never | never |
| a rope (edge to its axis) | 7.14 | 9.96 |

Also: off a 1.2 m perch from its middle 5.26 m; a jump rises 1.42 m standing, 1.55 m sprinting, 0.80-0.83 s
in the air (`lava_jump_feel`); hands catch 0.93 m out and 0.95 m over your centre (`lava_pk_feel`); a lunge from
the top of a climb catches the next one 1.94 m (rope) / 1.81 m (wall) over its top; a leap along a climbing wall
crosses 4.10 m; leaping off a rope's top you land 5.19 m out level (4.22 m 1 m down, 4.10 m 1 m up) and get onto
a ledge beside it 2.24 m over its top. `best()` rows: 9.69 9.32 9.32 9.32 9.02 8.43 7.84 6.95 m at -2 0 0.5 1
1.5 2 2.5 3 m up, nothing over 3.46 m (the arc and the hands on paper); a rope 10.46 m out; off a rope's top
5.45 m; a lunge 2.04 m; a side leap 4.31 m. The lab's default run (the gate in check_game) searches the rows
best() rests on in a bracket round these numbers and fails if anything reaches further than best() allows (it
found the rope at 9.96 m, past the full run's 9 m cap); `REACH_FULL=1` runs every row (~600 trials).

A sprint needs well under a metre of run-up (the crisp controller is at full speed in 0.2 s): 5.13 m from 0.3 m
behind the edge, 7.67 m from 1 m. The catch is very generous: falling past a ledge at 9 m/s you still catch it
with the lip at your chest, so a sprint jump reaches a ledge level with you 8.9 m away and one 2.5 m higher
7.3 m away. `theory()` now reads the platformer row of `scripts/feel/profiles.gd` and `scripts/feel/climb.gd`.

**The three designed moves** (`Reach.designed()`), about 3/4 of the measured limits, tolerance 0.25 m:

| Move | Gap / rise | Lands on feet up to | Catches up to | Needs |
|---|---|---|---|---|
| short (walking or standing jump) | 2.5 m edge to edge | +1.0 m | +2.2 m | nothing |
| long (sprint jump) | 5.75 m | +0.5 m | +1.5 m | a 3 m runway (3.2-3.6 m perch) in line |
| lunge (between climbs) | 1.4 m up (a gap in a rope); 3.0 m sideways on a wall | | | a climb on both sides |

The band between 3.0 and 5.5 m is forbidden: no perch of a way up has another surface over 1.2 m at about its
height (within 1 m) a band gap away. (The review proposed long 5.0 m and the band 3.0-4.5 m from estimated
limits; measured, a walking jump lands 5.24 m, so a 5.0 m gap needs no run: long went to 5.75 m and the band
up to 5.5 m.) Every generated link is one of these or a pull-up / a climb; every graph link is tagged with its
move (`Reach.move_of`: walk, mantle, short, long, band, climb, lunge).

**Ways up** (`procgen.gd` `WAYS`, `_way_try`, `_fast_try`): per floor three hatches.

| Floors | Ways | Hard moves on every way (designed / great jumper) |
|---|---|---|
| 1-2 | safe, safe (a hand piece or a generated chain of short jumps, pull-ups, ropes), fast | 0 / 0 |
| 3-5 | long1 (a safe chain to a runway, a long jump onto a small 1.0-1.2 m landing, then the hatch), fast, fast | 1 / 1 |
| 6-7 | long2 (two long jumps; the middle runway square so the second can turn), fast, fast | 2 / 1 |

Fast: a rope column under the hatch (three ropes, a 1.3-1.5 m gap between each that only a lunge crosses), or a
rope with a lunge up to a second rope onto a runway, a long jump onto a landing and the rope through the hatch.
What a long jump lands on stands alone (ISO: nothing whose top is less than 3 m lower within 3 m). Jumps take off
at 5.3 m at most (higher, the head hits the 8.7 m ceiling at the top of the arc; a pull-up takes you to the
hatch shelf). Two long ways in one room almost never fit, so from floor 3 the third way is a second fast way.
Hand route pieces are safe ways: they now only appear on floors 1-2 (`pieces_retired` lists the rest).

Validation adds, on top of section 0c: every way to every hatch has `HARD_MIN` hard moves (0 0 1 1 1 2 2) by
the designed moves (`Reach.route()`) and at least min(HARD_MIN, 1) for a great jumper (`Reach.best()`, decoys'
tops counted); a safe way (the quickest with at most HARD_MIN hard moves and no lunge, walking) and a fast way
(two or more hard moves, sprinting) exist from the worst place people arrive (`Reach.fastest`), the fast one at
least 30% quicker; the band rule. Every decoy (hand decoys are droppable extras now; a floor keeps 3) is a dead
end: from its top no hatch without going 1.02 m back down or a hard move, for a great jumper.

*Not proven:* that a great jumper needs two hard moves on floors 6-7, and that a decoy is a dead end even with a
hard move. With the measured reach (an 8-9 m sprint-and-catch) no room of 25 x 15 m with three ways in it has a
place far enough from everything 4 m up; the labs report how many decoys a great jumper leaves with one leap
(`decoys_left_by_a_hard_move`: most of them, on the classic tower too).

**Route times and the lava** (`procgen.gd` `timings`, `Reach.fastest`/`link_time`, `game.gd` `surge_for`):
the safe and fast ways are timed from the worst arrival (walking for safe, sprinting for fast; moves cost their
air / pull-up / climb time plus a beat to line up, calibrated so a player who knows the way takes about 1.25 x
the lab bots). Each generated floor's surge is set so the lava reaches the top of the safe way 15% after that
time: `surge = (h + 0.15) / (t / 0.85 - pause)`, clamped 0.35-2.0 m/s. The fast way, 30%+ quicker, has ~40%+.

Numbers (100 seeds, `lava_procgen` / `gen` sweep; estimated times for a person who knows the way):

| floor | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| ways | safe safe fast | safe safe fast | long1 fast fast | long1 fast fast | long1 fast fast | long2 fast fast | long2 fast fast |
| safe way (s) | 6.2 | 6.6 | 8.5 | 8.5 | 8.5 | 10.4 | 10.6 |
| fast way (s) | 3.4 | 3.7 | 3.4 | 3.4 | 3.4 | 3.4 | 3.5 |
| surge (m/s; was 0.40 + 0.03 a floor) | 1.93 | 1.87 | 1.36 | 1.43 | 1.40 | 0.95 | 0.93 |
| hatches open -> lava at the safe way's top (s) | 8.1 | 8.3 | 10.1 | 10.1 | 10.1 | 12.2 | 12.3 |
| window to the next floor (s; classic 30.0 .. 23.8) | 14.2 | 14.3 | 16.5 | 16.1 | 16.1 | 19.0 | 18.7 |
| fast way's spare | 62% | 59% | 68% | 67% | 67% | 74% | 72% |
| things to stand on (0c: 45 52 56 59 61 62 55) | 38 | 42 | 40 | 41 | 43 | 41 | 42 |
| mean attempts / fell back | 2.6 / 0 | 4.7 / 0 | 1.6 / 0 | 1.5 / 0 | 1.4 / 0 | 4.4 / 0 | 6.9 / 1 of 100 |

The safe way has 15% to spare by its estimate, more on floors 1-2 where the surge hits SURGE_MAX (2 m/s). The
bots (`lava_routes --level-seed=N`, 6 towers): every way climbed, from where people arrive, 1.9-8.3 s; per floor
the quicker safe way had 8-61% to spare against the lava (the bots are ~1.25x quicker than the estimate) and the
fast way 43-91%. The lab fails if the lava catches a floor's quicker safe way or the fast way has under 25%.
Generation: 0.9 s a tower (slowest 1.6 s).

Bots: a long jump waypoint (`"long"`: back to the end of the runway, sprint, jump at the edge, held to the top),
lunges at a climb's top ("lunge"), a light stick toward a rope in the air, "jd" (where to take off for a 2.5 m
gap), "hs" (the perch's size). Bots on fast ways sprint all the way. Every bot jump is now held to the top of its
arc (the feet rays used to cut it to a hop the tick after take-off), a bot wedged between clutter hops, bots
walk round ropes hanging to the floor and step off one they walked into.

*Not built:* planks that drop a second after you land (review Part 2, "use things that change"): a synced
collider per plank, its reset, and the bots' and the validator's view of a way that breaks for the next player.

---

Add-on game `games/floor_is_lava/`, Free-for-all, quick, 2-12 players, best of 3. Written 2026-11-28 by a
design-only session. Grounded in `player.gd` (jump 5.2 m/s = about 1.4 m of clearance, 60 kg bodies, grab
skips frozen bodies, ride-along on moving rigid bodies), `prop.gd` (mass, damp, gravity, `fx` flames,
`status` labels, shatter), the `kinematic` entity Patio Panic uses for its boards, and parts with `nocol`.

## 1. The one-liner and the verb

**Verb: perch.** Get up, stay up, climb higher. Everyone already knows the rule from childhood, so the
objective is clear in one second: *don't touch the floor*. Patio Panic is "be on the right colour", Elevator
is "balance the crowd", Sprinkler is "time your jump". This one is **vertical**: the ground keeps coming up,
the furniture misbehaves in it, and the last safe spots are near the ceiling (fans, curtain rods, the top of
the fridge).

Not to duplicate: Patio Panic's boards drop on a call; here nothing is called, the danger is one rising
level, and the floors are **real physics furniture** that floats, sinks, tips and burns. Elevator already
has a 1.5 s "FLOOR IS LAVA" event that launches people: rename that event later ("HOT FLOOR") so the names
don't clash (tell the elevator owner; not part of this build).

## 2. Format and scaling

**Free-for-all, last one dry wins the round, best of 3.** Everyone still dry at the buzzer shares the round
(the Patio Panic rule). The lava schedule is tuned so the buzzer is rare: by the last 10 s only the
highest perches are above it.

| Players | Room size (inside walls) | Furniture pieces | Hang points | Lava top speed |
|---|---|---|---|---|
| 2-3 | 9 x 7 m (a wall slides in) | 8 | 2 | 1.0x |
| 4-6 | 12 x 9 m | 12 | 3 | 1.0x |
| 7-9 | 14 x 11 m | 16 | 4 | 1.1x |
| 10-12 | 16 x 12 m | 20 | 5 | 1.15x |

Rule of thumb: perches with room for at least `n + 2` people at the start, about `n / 2` above 1.8 m by
the end, so the end game is a fight over too few high spots.

Teams and 1 vs All: **no.** See Open questions.

## 3. Rooms (one per round, always in this order)

Each round is a different room of the same house, so round 1 teaches the basics and each round adds one
idea. The house is a cutaway dollhouse: three walls and a ceiling at 3.4 m, the camera side open (the
toy-diorama look already used everywhere). `build_static()` builds all three rooms side by side 40 m apart
(deterministic); `round_spawn` and the camera pick the room for `round_n`. Furniture is spawned per round.

### Round 1: THE LIVING ROOM (learn: hop, float, tip)
- Long sofa (floats, tips), lounge chairs (float, wood legs burn), coffee table (burns), TV cabinet with
  the TV (sinks slowly), bookcase against the wall (tall, tips over when the lava lifts its base unevenly:
  becomes a bridge), floor lamps (tip into a narrow bridge), rug (just paint: it goes first, the visual "the
  floor is going" moment).
- **Ceiling fan** in the middle (hang points on 4 blades, see 6). **Wall switch** by the door: LOW / HIGH.
- **Curtain rod** over the window: two curtain ropes you can hang and swing on.
- Wall shelf at 2.2 m along one wall: a static ledge, one person wide. The end-game perch.

### Round 2: THE KITCHEN (learn: hot surfaces, climbing up the tall stuff)
- **The island counter** (static, 0.9 m): the big obvious safe zone at the start; lava covers it at
  about 0:35, which is the round's big "everybody off!" beat.
- Fridge (sinks, but slow: 1.8 m tall, so its top is safe for a long time; **its door swings open** when
  the lava reaches it and becomes a second ledge), stove (sinks; **burners glow red**: standing on the
  stovetop gives you the hot-foot, see 8), chairs and a round table (float, burn), a microwave and trash
  can (throwable junk).
- **Hanging pot rack** over the island: a pendulum hang point that swings when you hit it.
- Top of the wall cabinets at 2.3 m along one wall (static), but you need the fridge or the rack to get up.

### Round 3: THE BATHROOM + LAUNDRY (learn: boats, the finale)
- **The bathtub floats.** It's the boat: up to 3 people, tips if they all stand on one side, and the
  lurkers love it. Washer and dryer (sink; the **washer starts its spin cycle** when lava reaches the
  drum, so standing on it shakes you off), the toilet (sinks, then a LAVA BURP comes out of it once),
  laundry baskets and a stack of towels (light, float, grabbable), a single bed through the door (mattress
  floats like a raft once the frame burns away).
- **Shower curtain** on a rail: a hang rope that slides along the rail.
- **Towel rail** at 2.4 m: the last perch, 3 people wide.

Stretch room (only if all three play well): **THE KIDS' BEDROOM** with bunk beds, a toy box, a ceiling
mobile. Not in the first build.

## 4. The lava

### How it rises
One level `lava_y` (server), from 0 to about 3.0 m (ceiling 3.4 m). It rises in **surges with pauses**, not
a steady creep, so there's a rhythm (calm: reposition and scheme; surge: scramble):

| Time | What happens | lava_y |
|---|---|---|
| 0:00-0:03 | Countdown ends, "THE FLOOR IS LAVA!", the rug turns orange | 0.05 (ankle height, instant: if you're on the floor you're touching it) |
| 0:03 | 3 s grace: the floor glows and bubbles but doesn't count yet ("GET UP!") | 0.05 |
| 0:06 | Live | |
| 0:06-0:20 | Slow creep | to 0.35 |
| every ~12 s | **SURGE**: rumble 2 s ahead, then +0.35 m over 3 s | |
| 0:50 | Last surge, it's near the ceiling | ~2.2 |
| 0:55-1:05 | **BOIL-OVER**: steady fast rise to 3.0 | 3.0 |

Round length 65 s (`round_time`). Most rounds should end before 1:00 by elimination. Tunables:
`SURGE_EVERY`, `SURGE_RISE`, `CREEP`, `BOIL_AT`. Lab `lava_match` measures typical round lengths.

### How it's built and synced (feasible without engine changes)
- The level is one number. The server owns it and moves a **`kinematic` entity** (Patio Panic already uses
  them) with a single `nocol` part, so it has no collider and players can't stand on lava. Clients read
  that entity's y each frame and move their own lava mesh (built in `build_static`) to it. No new RPCs.
- "Touching the lava" is **worked out in code**, like Sprinkler Jump's arm: every tick, a player whose feet
  (`global_position.y - 0.85`) are below `lava_y + 0.05` for 0.15 s has touched it. A player standing on a
  floating couch is above it; a toe-dip off the edge counts.

### How it looks (shader idea)
- A spatial shader on a big flat plane (inline in `game.gd`, like `WATER_SHADER` in build.gd), unshaded so it
  glows: **three toon bands** (deep red, orange, a thin yellow) from a scrolling cellular noise computed in
  the shader (no texture file, so nothing to ship but the `.gd`). Dark **crust plates** drift slowly across
  it and crack open with yellow lines. A slow vertex swell (0.05 m) so it breathes.
- **Bright rim where it meets furniture**: depth-fade edge glow (`DEPTH_TEXTURE`) where the plane meets
  geometry, so everything that's sinking has a glowing yellow collar. This one detail sells "it's lava".
- Bubbles: `Fx` "poof" bursts in orange at random spots, plus a GPU particle sheet of embers rising.
- Light: one warm OmniLight under the plane that flickers and follows it up. As the round goes on the room
  light dims (Fx-only on clients, from `lava_y`), so by the end the room is lit **from below**, orange.
  (Ask the look-lighting session to sign off on the light budget.)
- Submerged furniture: a char tint creeping up the model (modulate the model toward dark brown by health).
- Toon style check: no realistic lava. Think a cartoon lava lamp. Lab screenshots for each room.

## 5. Furniture in lava (all mode-side, on the server)

Every piece is a normal `prop` with a **lava profile** in `data` (the mode reads it each tick):
`{"lava": "float" | "sink" | "burn" | "static", "buoy": N, "burn_t": s}`. Profiles combine: a lounge chair
floats *and* burns.

### Floating and tipping: multi-point buoyancy
- For each floating prop, the mode samples **4 points** (the corners of its bottom box, from `Build.parts`
  sizes) plus the centre. Each point below `lava_y` gets an upward `apply_force(F, offset)` proportional to
  its depth (capped at full submersion), plus a vertical damping term. Because the force is per corner, the
  couch **tips naturally** when three 60 kg players crowd one end, and rights itself when they spread out.
  No fake tipping code: Jolt does it.
- Lava is thick: while a prop is in it, `linear_damp` goes up to ~3 and `angular_damp` to ~2 (set from the
  mode), so things bob and lurch slowly instead of bouncing like boats in water.
- **Current**: a slow swirl (0.3 m/s) around the room centre, so rafts drift apart and together. Rafts
  meeting = a bridge for a second.
- Players on a floating prop already ride along (player.gd subtracts the ground body's velocity).
- Cost: ~20 props x 5 points = 100 force applications a tick. Fine.

### Sinking
- Heavy things (fridge 100 kg, stove 70, washer 80, TV cabinet 50, bookcase 45) get a buoyancy smaller than
  their weight, so with the thick damping they sink at a slow, readable rate (~0.15 m/s relative to the
  lava). The fridge's top stays above lava for about 20 s after the lava reaches it.
- Sinking things are never fully lost before the round ends: once 0.2 m below the surface they're frozen
  and hidden (despawned), so they don't pile up on the floor.

### Burning
- Wood and fabric (`"burn"`) lose health while touching lava: a status shows "smoking", then flames
  (`fx: "ground"` style fire from Fx.Fire, driven by health), then at 0 it **shatters** (the existing
  `_shatter()`), dropping anyone on it. A coffee table lasts ~8 s in lava, a lounge chair ~12 s,
  the sofa never burns (it's a floater). Burn time is a tuning constant per kind.
- Burning furniture can light **you**: standing on something in flames counts as a hot-foot (8).
  That's the visible "get off that, it's about to go" signal.

### Tipping tall things
- The bookcase and floor lamps are tall, narrow and only partly buoyant. As the lava lifts their base
  unevenly (current + someone on them) they **fall over**. A fallen bookcase floats on its back as a long
  2 m raft, the lamp as a pole bridge. Jolt's rigid-body handling does this with the same buoyancy code; a
  small random torque at the first touch makes sure they *do* fall (not always the same way).

### Static pieces
- The island counter, wall shelves, cabinet tops and towel rail are static level geometry (`Build.box` +
  model). They never move, the lava just covers them. That's the clock everybody can read: "the counter is
  going under, we have to get up".

### Grabbing and throwing furniture
- Everything light (chairs, baskets, towels, microwave, trash can) is grabbable and throwable as normal. A
  thrown chair lands in the lava and becomes a **new stepping stone** (and floats). Throwing a chair onto
  someone's couch knocks them off. The big pieces (sofa, bed, tub) are too heavy to throw but can be
  pushed and dragged across the lava by people standing on them (shove from the next raft over).

## 6. Traversal

### Jumping (no change)
Jump is 5.2 m/s: about 1.4 m up, ~3 m across at a sprint. Furniture tops are placed so the room reads as a
course: floor -> sofa seat 0.45 -> table 0.75 -> counter 0.9 -> fridge top 1.8 needs a chair or the rack.
The rule for placing pieces in code: every perch has a neighbour within 2.4 m horizontally and 1.1 m up.
Lab `lava_scale` checks that for every room and size.

### Hanging (new, mode-side)
Grabbing in player.gd skips frozen and static bodies, so hanging needs the mode. **Hang points** are spots in
the level (fan blades, curtain ends, pot rack, shelf lip). Rule:
- **Hold {grab}** while in the air (or standing just under it) with your hands within 0.9 m of a hang point:
  you latch. The mode turns your gravity off and holds your hands at the point with a strong spring (the same
  approach Tug of War uses for its rope leash), and lets go of anything you were carrying.
- While hanging, {move} pumps the swing (a pendulum force along the camera direction). Hanging players
  can still be slapped by someone standing below or hanging nearby, which knocks them off.
- **Let go of {grab}** = drop, keeping your swing velocity. A good swing flings you 3-4 m: the move that
  gets you from the counter to the cabinet tops.
- Stamina: you can hang for **6 s**, then your grip slips (hands flash for the last 2 s). Stops the whole room
  camping on the fan. Touching a perch resets it.
- Ask the grab-overhaul session for a hang animation flag (arms up). Until then the body just dangles.

### The hang points per room
- **Ceiling fan** (living room): 4 blade tips, rotating. On LOW (default) it carries you slowly round: fine.
  The **wall switch** ({use}, at the door, reachable from the bookcase) flips it to **HIGH** for 6 s: anyone
  hanging on gets flung outward in a direction set by where the blade was. Everyone will fight over this.
- **Curtain ropes** (living room): 2 ropes from the rod, swing like Tarzan; at full swing you reach the shelf.
- **Pot rack** (kitchen): one pendulum over the island with 2 handles; two people hanging make it swing hard.
- **Shower curtain** (bathroom): slides along its rail when you pump, so you can ride it across the room.

### People as furniture
Standing on someone's head works (physics). Two friends stacking to reach the towel rail, then the bottom one
getting shoved into the lava, is exactly the moment we want. No code needed; make sure the bots do it once in a
while.

## 7. Hazards and events

One event at a time, announced the first time each round (one line, no repeat popups), each with a
world telegraph so you can see it coming without reading:

| Event | When | Telegraph | Effect |
|---|---|---|---|
| **SURGE** | every ~12 s | rumble, picture frames shake, bubbles double | +0.35 m in 3 s |
| **LAVA BURP** | from 0:15, ~every 10 s | a ring of bright bubbles under a piece of furniture for 1.5 s | a geyser launches that piece (and anyone on it) 3 m up. Toilet does one in round 3 |
| **POWER CUT** | once, round 2 or 3, ~0:30 | lights flicker twice | 6 s with only the lava lighting the room. Beautiful and terrifying, costs nothing |
| **AFTERSHOCK** | once, ~0:40 | low rumble | everything tilts/sloshes: a sideways impulse on all floating props, tall things fall |
| **CAT ON A CUSHION** | once, round 1 or 2 | a meow | a cushion with the cat drifts out from under the sofa. Grab the cat (a light prop) and carry it to the highest perch: **+fame "Saved the cat"**, and at the buzzer a cat holder wins ties. Throwing the cat is allowed, and judged |
| Room-specific | round 2 | | fridge door swings open (new ledge), the stove burners come on (hot-foot) |
| Room-specific | round 3 | | washer spin cycle (shakes riders off), tub springs a leak at 0:45 (sinks slowly) |

**Player-made events** (the best ones): the fan switch (HIGH), throwing a chair at a raft, slapping the
person on the tub's edge so it tips.

## 8. Touching the lava: hot-foot, then toast

Instant elimination on a toe-dip feels cheap with wobbly physics. Two steps, both very visible:
1. **First touch: HOT FOOT.** You're popped up 4 m/s with an "OW!" sound, a scream face, and **your pants
   catch fire** (Fx flame on your back, all round long). That flame is the whole UI: everyone can see who is
   on their last chance. Prompt: "PANTS ON FIRE: touch the lava again and you're toast".
2. **Second touch: TOAST.** A puff, a charred body tint, a sizzle, and you become a **lurker** (9).

Standing on a burning piece of furniture or a hot stovetop counts as a touch, once per 1.5 s (so one stovetop
step doesn't toast you twice).

Falling below the room (`kill_y`) or leaving it = toast. The walls have an invisible lip so you can't stand
on top of them.

## 9. Out players: LAVA LURKERS

Toasted players don't watch: they **swim in the lava**. A lurker is your character with a charred tint,
kept with their chest at `lava_y - 0.5` (head and shoulders out, glowing eyes), moving at 3.5 m/s with no
gravity, and they collide with furniture, so just swimming into a raft shoves it. The living see a ring of
heads circling below them. It's horror-movie funny.

What lurkers can do:
- **{grab} a piece of furniture from below: DRAG.** Adds a downward pull at that corner (and slows its drift).
  One lurker tips the sofa; three lurkers pull the bathtub under. Limit: 4 s, then 4 s cooldown, so it comes
  in waves.
- **{slap}: LAVA SPLASH.** Lobs a blob (like Yoga Ball Sumo's pies, using the existing aimed throw) that
  **shoves** a living player about 4 m/s. It doesn't burn them: it only knocks them toward the edge. 3 s
  cooldown.
- They can't grab people or leave the lava, and can't touch hang points.

**SWAP (the blame engine).** If a lurker's drag or splash is the last thing to touch a living player within
3 s before that player's TOAST, the lurker and the victim **swap**: the lurker pops out of the lava at the
victim's last perch, pants on fire (one touch left), and the victim becomes a lurker. Once per lurker per round,
not in the last 10 s. Announcement: "ALEX PULLED SAM IN AND CLIMBED OUT!". The match never has anyone
waiting, and every toast has a name on it.

Scaling: with many lurkers and few living, lurker cooldowns grow (x1.5 when lurkers > 2x living), so a
12-player room doesn't drown the last two in splashes.

## 10. Hijinks and blame

- **Shove off the perch**: {slap} as usual. The shelf and towel rail are one person deep: shoving is the
  end game.
- **Throw the chair you were standing on**: grab it from under yourself (you fall), throw it at someone.
- **Fan to HIGH** while your friends are hanging on it.
- **Tip the raft**: everyone steps to one side of the sofa on purpose.
- **Steal the cat.**
- **Hold someone over the lava**: grabbing a player is allowed (5 s limit already exists). Let go over the
  lava for a hot-foot.
- Blame is tracked by `last_toucher` (already set on grabs, slaps and throws) plus the lurker hits: every
  toast names who caused it.

Awards (results screen):
- **Fame**: "Floor is lava champion" (round wins), "Highest perch" (most time above 2 m), "Saved the cat",
  "Lurker of the deep" (most swaps / toasts caused as a lurker), "Fan club" (flung the most people with the
  fan switch).
- **Shame**: "First one in" (first toast each round, count), "Pushed a friend in" (most toasts caused while
  alive), "Threw the cat", "Pants on fire" (most hot-foots).

## 11. Voice effects (depends on the voice-effects work in progress)

Proposed as per-player effects the mode sets (ask the voice session for an API like
`game.voice.set_effect(pid, "name")`; the server tells clients which peers have which effect):
- **Lurker: "Lava gargle"**: pitch down ~3 semitones, low-pass, a little bubbling tremolo, and heard only
  within 10 m (they're in the lava). Living players hear the muffled voices of the dead circling under them.
- **Pants on fire: "Panic"**: a slight pitch up (+2 semitones), so your friends can hear you're on your last
  chance before they see you.
- **Hanging on the fan at HIGH**: a fast doppler wobble while spinning. Funny, optional.
- Power cut: no change (voices in the dark are the effect).
If the voice API isn't ready, skip it all: the game must work without.

## 12. HUD and prompts (placeholders only)

- HUD lines (`round_lines`): `LAVA 1.4 m (rising)` / `LAVA 1.4 m (SURGE!)`, `DRY 5 of 8`, and on lurkers
  `LURKING: swap used / ready`.
- Centre, once per round: "THE FLOOR IS LAVA!" (0:00), "GET UP!" (grace), each event's name the first time.
  No repeats, no stacked popups.
- Prompts (`prompt_for`), only when relevant:
  - In the air or under a hang point: `Hold {grab} to hang`. Hanging: `{move} swing, let go of {grab} to drop`.
  - Next to the fan switch: `{use} Fan: HIGH`.
  - Pants on fire: `PANTS ON FIRE: one more touch and you're toast`.
  - Lurker: `{grab} drag furniture under  {slap} lava splash`.
- In the world, not the HUD: a thin height scale painted on one wall (0.5 m marks) so the lava level and the
  perches' heights read at a glance. Room name on a board by the door.
- Card:
  - goal: "Don't touch the lava. It keeps rising. Last one dry wins the round. Best of 3."
  - how: "{jump} from furniture to furniture. Couches float, fridges sink, wood burns." /
    "Hold {grab} in the air to hang on the fan or the curtains. {slap} shoves people off." /
    "Touch it once and your pants catch fire. Twice, you're toast and you lurk in the lava: drag them in."
  - tip: "The fan switch is by the door. Your friends are on the fan."

## 13. Bots

Living bot (server, `bot_input`):
- Builds a **perch graph** each second: nodes are the tops of furniture and ledges (from live positions), with
  an edge if the hop is under 2.4 m across and 1.1 m up. Each perch is scored: height above the lava, sinking or
  burning (bad), occupants (bad), time left above lava.
- Goes to the best reachable perch: walk to the edge, sprint, jump toward the next node. Re-plans when its
  perch scores low (burning, sinking, crowded).
- Hangs: if its best move is to a hang point, jumps and holds grab; lets go when the swing points at the
  target perch.
- Shoves the nearest player on a crowded perch now and then (30% when 3+ share it). Flips the fan switch if 2+
  people hang on it and it's close.
- Bots don't need to be good, they need to *move*: the smoke test passes with them reaching at least one
  perch and the round ending by elimination.

Lurker bot: swims under the most crowded floating piece and drags; splashes the nearest living player in
range on cooldown.

## 14. Labs

1. **`lava_float`**: one piece of each kind dropped into 0.6 m of lava, no players. The sofa floats level; 3
   dummies on one end tip it past 15°; the fridge sinks below the surface in 20-30 s; a lounge chair burns and
   shatters in 10-14 s; the bookcase falls over within 5 s. Prints the measured times.
2. **`lava_hang`**: a scripted player jumps from the table, latches on a fan blade (hold grab), hangs, lets go
   at the right swing and lands on the shelf. Then 2 dummies hang and the switch goes HIGH: both flung, hang
   time limit drops a third dummy at 6 s.
3. **`lava_touch`**: first dip = hot-foot pop + pants on fire; second dip = toast + lurker; a lurker splash
   that leads to a toast triggers the swap (and only once).
4. **`lava_match`** (`_kitchen`, `_bath` variants): 8 bots, whole match, ends with a winner each round, typical
   round length 40-60 s, nobody ever ends up inside a wall or above the ceiling, no SCRIPT ERROR.
   `lava_scale` (part of it or separate): for 2, 6 and 12 players every perch has a reachable neighbour.

## 15. Build plan (milestones)

**M1, the core (1 room)**: living room built in code, lava level on a `kinematic` marker, the shader v1
(bands + rim), touch detection, hot-foot/toast, out players just sent to the couch outside (temporary),
float/sink/burn profiles with multi-point buoyancy, the card. Labs `lava_float`, `lava_touch`, smoke test.
*Playable and already fun: hop, float, shove.*

**M2, traversal**: hang points (mode-side latch, swing, stamina), ceiling fan + switch, curtain ropes,
bookcase/lamp tipping, bots with the perch graph. Labs `lava_hang`, `lava_match`.

**M3, lurkers**: swimming lurkers, drag, splash, swap, cooldown scaling, lurker bots. Extend `lava_touch`.
*This is where the game gets its personality: test with the friends right after.*

**M4, kitchen + bathroom**: the other two rooms with their pieces (island, fridge door, stove burners, pot
rack; tub boat, washer spin, toilet burp, shower curtain, towel rail), events (surge, burp, power cut,
aftershock, cat), awards. `lava_match_kitchen` / `_bath`, `lava_scale`.

**M5, polish**: embers, the under-lit room, char tint, sounds (sizzle, bubble, rumble, fan whoosh; `.ogg`
files in the game folder), voice effects if the API exists, level.png, screenshots of each room.

## 16. Risks and open questions (with my recommended answer)

1. **Will buoyancy feel good on Jolt, or jittery?** Multi-point forces with heavy damping are stable in
   practice; the risk is fast rafts with 4 players jittering. *Recommend:* build `lava_float` first (M1),
   cap the force per point, raise damping before anything else. If it still jitters, fall back to
   kinematic rafts that bob on a script and tip by occupant weight (the Elevator's tilt maths), losing a
   bit of real physics.
2. **Hanging without touching player.gd.** Grab ignores frozen bodies, so the mode must latch players
   itself. *Recommend:* mode-side latch (gravity off + spring to the point) while grab is held; only ask the
   grab-overhaul owner for a hang animation flag. If the mode can't cleanly suppress a normal grab at the
   same time, ask for a tiny `mode.wants_hang(p)` hook.
3. **Too similar to Patio Panic / Sprinkler (last one dry)?** The win rule is the same, but the play
   isn't: vertical climbing, rafts, hanging, lurkers. *Recommend:* keep last-one-dry (it's the clearest
   objective) and lean on the lurker SWAP so it doesn't feel like waiting.
4. **One touch out or two?** *Recommend:* two (hot-foot then toast), because wobbly physics toe-dips feel
   unfair, and the burning pants are a free, clear UI. Revisit after one playtest if rounds run long.
5. **Is the swap too strong, so rounds never end?** The lava keeps rising and swaps stop in the last 10 s,
   so rounds end anyway. *Recommend:* once per lurker per round; if rounds hit the buzzer more than one in
   three, cut it to once per round total.
6. **Teams or 1 vs All?** A "Lava Lord" IT who triggers surges and burps from a control panel would be
   1 vs All. *Recommend:* no for now; FFA is the clearest and the lurkers already give out players control.
   Revisit as a variant after playtests.
7. **Gambling hook?** Friends love it, but they disliked popups. *Recommend:* no bets in this game. The cat
   is the "risky greedy" choice instead (carry it up for fame and the tie-break, slower while carrying).
8. **Camera in a room with a ceiling.** The orbit camera can end up inside walls or above the ceiling.
   *Recommend:* cutaway dollhouse: the camera side and the ceiling are not drawn from the camera's side (the
   ceiling only exists as hang points and the fan), `cam_pitch` fixed high-ish; screenshot check per room.
9. **12 players in a 16 x 12 m room.** Crowded but that's the point. *Recommend:* the table in 2 (sizes
   scale), and the late perches deliberately fewer than players.
10. **Performance of the shader + lights on the user's friends' PCs.** *Recommend:* one OmniLight, no shadows
    from it, the rim glow behind the existing graphics setting (off on low).
11. **Name clash with Elevator's "THE FLOOR IS LAVA" event.** *Recommend:* tell the orchestrator so the
    elevator event is renamed "HOT FLOOR".

## 17. The pitch (5 lines)

1. The living room floods with cartoon lava that rises in surges; last one not touching it wins. Best of 3.
2. Couches float and tip, fridges sink, chairs burn, bookcases fall over into bridges, the bathtub is a boat.
3. Hang on the ceiling fan and curtains to swing to the last shelves; someone will flip the fan to HIGH.
4. Touch it once, your pants catch fire; twice, you're toast and you swim in the lava dragging furniture under.
5. Pull a friend in and you climb out in their place: three rooms (living room, kitchen, bathroom), 2-12 players.
