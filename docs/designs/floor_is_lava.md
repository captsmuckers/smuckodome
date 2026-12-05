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
| Lava | grace 5 s; per floor: creeps (0.2 m/s) through the last metre under the next floor, the hatches open when it's 0.15 m under it, it **pauses** (`PAUSES`: 9 s on the garage, 8, 8, 7, 7, 6, 6 on the attic) with the floor still dry, then surges up through the room (0.30 m/s on the garage, +0.025 per floor: 0.45 in the attic). When nobody dry is left below the next floor it runs at 1.2 m/s to that floor's creep zone. Head count scales it x1.0-1.12. On the roof 0.12 m/s until it drowns the water tower |
| Furniture | the old lava props (floaters tip, sinkers sink, wood burns), 4/6/8/10 per floor by head count, spawned when the floor below opens (none inside a fixture or over a hatch below); floaters that rise to 6.8 m over their floor go |
| Performance | colliders are boxes; climb volumes are boxes on their own layer; every floor's furnishing hangs under its own node and clients draw only the camera's floor and the ones next to it (`_vis_tick`), all of them during the fly-over. Lamps: 3 down-pointing spots per room, no shadows. Furniture only for the floors in play, as before. build_static is deterministic (no random placement; the holds' colours use a fixed seed) |
| Rules kept | hot-foot then toast, lurkers (drag, splash, one swap), shoves; reaching a floor for the first time puts your pants out (the sprinkler) |

**Pacing (lab `lava_pace`, someone always below, 1-4 players).**

| Floor | hatches open at | pause | window to the next floor |
|---|---|---|---|
| 1 garage | 0:11.5 | 9 s | 40.7 s |
| 2 kitchen | 0:52 | 8 s | 37.6 s |
| 3 kids' room | 1:30 | 8 s | 35.9 s |
| 4 laundry | 2:06 | 7 s | 33.5 s |
| 5 living room | 2:39 | 7 s | 32.0 s |
| 6 library | 3:11 | 6 s | 29.9 s |
| 7 attic | 3:41 | 6 s | 28.8 s |
| roof | 4:10 | | the tank top drowns at 4:56 |

The clock is 6:00. A window is: the pause (the floor is still dry: get onto something), ~27-18 s of surge (8 m
of room), 5 s of creep (the last metre). A bot that knows its route climbs a floor in 3-19 s (`lava_routes`), so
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
(2.7 m/s), away to go down, sideways along ladders and climbing walls, {jump} leaps off toward where you push, and
at the top you're put onto whatever is there; air control 7.5 (3 elsewhere). Climbing/mantling bodies show the
holding animation (net flag 32).

**Jump feel (2026-12-04, "smooth as a platformer").** Owner: "can you sprint jump like other platformers? ...
This needs to feel as smooth as a platformer for this game to work." Also: the character "falls over or tilts
weirdly like a game piece" and has "a weird red circle before the feet". All behind the `parkour` flag (only this
game); every other mode keeps its jump, wobble and ring. Tuning block in player.gd (`PK_*`), lab `lava_jump_feel`.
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
- **Looks:** net flag 64 = parkour. Such players have no colour ring (it rode along with the feet and tilted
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
while the hatches are shut and wait there, and give up a stuck route after two tries.

**Labs** (META.labs): `lava_moves`, `lava_jump_feel`, `lava_jump_net` (movement, unchanged), `lava_routes` (a bot
climbs every one of the 22 routes, 45 s each at most), `lava_decoys` (3+ decoys and 2+ routes per floor; every
decoy a dead end), `lava_cam` (the camera never leaves the room), `lava_pace` (the table above; pauses 5-10 s,
windows >= 25 s, roof at 200-300 s, the tank drowned before the clock), `lava_climb` (8 bots), `lava_climb_16`,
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
