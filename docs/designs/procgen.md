# Procedural levels: the shared pattern (brief for game agents)

Read this before you add seeded generation to a mode. The pilot is Floor Is Lava (`games/floor_is_lava/`,
design: `docs/designs/floor_is_lava.md` section 0b). Every helper here is in `scripts/procgen/` and is
tested by the `procgen_helpers` lab. Don't fork the helpers; if you need a new one, add it there with a check
in `scripts/procgen/helpers_lab.gd`.

## The pattern

1. **The host picks one number.** Every peer builds the same level from it in `build_static()`. Nothing about
   the layout goes over the network except that seed.
2. **Seed 0 is the classic, hand-built level.** It stays playable, the labs written for it keep passing, and it
   is the baseline every sweep compares against. Generated seeds are 1..999999 (a person can read one out).
3. **Generate, validate, reroll.** Each independent part (a floor, a block, a room) has its own stream:
   `Seeded.new(seed, ["part", k, attempt])`. If the validator rejects it, try `attempt + 1`. After N attempts,
   fall back to that part's classic layout. A seed never fails as a whole.
4. **Validate with data, not physics.** Describe the level as rects / surfaces. Prove spawns reach goals, that
   teams are fair and that sight lines exist with `walk.gd` (flat floors) or `reach.gd` (climbing). Do this
   before anything is built. It is fast enough to run on 200 seeds in a lab.
5. **Fair by construction where it matters.** For team or seat modes, generate one half or one slice and copy it
   with `Seeded.mirror_x / mirror_z / rotate_n / ring`. Then check that the copies agree with `walk.gd` (the
   mirrored distances must be equal).

## APIs

### `scripts/procgen/seeded.gd`: deterministic streams + symmetry
- `Seeded.new(seed, salts)`: one stream. `f(a, b)`, `i(a, b)`, `chance(p)`, `on_grid(a, b, step)`,
  `pick(arr)`, `pick_weighted(w)`, `shuffled(arr)`. Never call `randf()`, `randi()` or `Array.shuffle()` in
  generation.
- `Seeded.random_seed()`: 1..999999. This is the only unseeded draw, and only the host calls it (via
  `LevelSeed.pick`).
- `Seeded.layout_hash(v)`: md5 of a canonical dump (floats to 1 mm). Compare peers and determinism with it.
- Symmetry (static functions with no draws, so they never shift a stream). They take Vector3, Vector2 (x, z),
  Rect2 (x, z), AABB or an Array of those:
  - `mirror_x(v, at := 0.0)`: mirrors across the plane x = at (left/right teams).
  - `mirror_z(v, at := 0.0)`: mirrors across the plane z = at (front/back teams).
  - `rotate_n(v, k, n, center := Vector3.ZERO)`: slice k of n, turned k·TAU/n about +Y (the same turn as
    `rotation.y += k·TAU/n`). A Rect2 or AABB comes back as the bounding box of its turned corners, which is
    exact for n = 2 or 4.
  - `ring(v, n, center)`: all n copies (seats round a table, pinwheel bases).
  - The facing of a copied thing: `yaw_mirror_x(yaw)` = -yaw, `yaw_mirror_z(yaw)` = PI - yaw,
    `yaw_rotate_n(yaw, k, n)`.

### `scripts/procgen/level_seed.gd`: which seed, and the handshake
- `LevelSeed.pick(game, prefix, opts) -> int` (server only). The resolution order:
  1. `game.replay_level == "<prefix>:N"`: the practice round or a restart rebuilds the same level.
  2. `--level-seed=N`, else the environment variable `LEVEL_SEED=N` (any mode; sweeps use this).
  3. `--<prefix>-seed=N`, else `<PREFIX>_SEED=N` (`--fil-seed=N` / `FIL_SEED=N`).
  4. In a lab: 0 (classic), unless the lab opts in with `opts.seeded_labs = [...]`.
     `opts.classic_labs = "lava_"` limits this rule to labs with that prefix.
  5. Otherwise `Seeded.random_seed()`.
- `LevelSeed.resolve(prefix, ctx, opts)`: rules 1-4 on an explicit
  `{"replay", "lab", "args", "env"}`; returns -1 for "random". Use it in labs.
- `LevelSeed.forced(prefix)`: rules 2-3 only.
- `LevelSeed.level_key(prefix, seed)`: returns `"fil:482913"`, or `""` while the seed is unknown.
- `LevelSeed.from_key(prefix, key)`: the reverse.
- `LevelSeed.send(mode, pid, seed)` / `send_all(mode, seed)`: calls `rpc_id(pid, "_c_seed", seed)` on the mode
  node. It skips the host, bots and labs' stand-ins.
- `LevelSeed.label(seed, "Tower")`: returns `"Tower 482913"` / `"Classic tower"`, for the Tab chip and results.

### `scripts/procgen/walk.gd`: flat-floor occupancy grid
- `Walk.new(bounds: Rect2, cell := 0.5, body_radius := 0.35)`, or
  `Walk.from_rects(bounds, items, radius, cell, border := true)`. Each item is a Rect2, `{"rect", "sight"}` or
  `{"c", "s", "yaw", "sight"}`.
- Adding obstacles:
  - `block_rect(r, sight := true)`;
  - `block_box(center, size, yaw, sight)` for a turned box (yaw = `rotation.y`);
  - `block_circle(c, r, sight)`;
  - `block_border()`;
  - `clear_rect(r)` carves a door.
- Two layers:
  - **WALK**: the cell centre is within the body radius of an obstacle. The inflation is exact, with round
    corners, so a 0.6 m alley is shut for a 0.35 m body and a 1.2 m one is open.
  - **SIGHT**: the obstacle itself. Low things (`sight = false`) block walking only.
- Walking queries. They use 4-neighbour BFS. A distance is steps × cell, an upper bound that is symmetric
  under mirroring and quarter turns. Points (Vector2 x,z or Vector3) snap to a free cell within `snap` (1 m):
  - `dist(a, b)`;
  - `connected(a, b)`;
  - `all_connected(points)`;
  - `unreachable(points)` returns the indices not reachable from points[0];
  - `distances(from)` returns the step field, cached per start cell; don't edit it;
  - `reach_count(from)` vs `free_count()` finds sealed-off pockets;
  - `path(a, b)` returns cell centres for bots.
- Sight queries:
  - `sees(a, b)`: grid line of sight on the SIGHT layer, ignoring the two end cells.
  - `visible_cells(from, dir, fov_deg, max_dist)`: the cells in the cone that `sees` reaches. Use it for guard
    and hider coverage, and for spawn safety.
- Debugging: `ascii(marks)` prints a failing grid in a lab log.
- Speed: a 100 × 60 m floor at 0.5 m with 40 obstacles, 7 points, 12 distances, 300 sight lines and one cone
  takes ~50 ms a seed (procgen_helpers measures it). Build one Walk per floor per seed.
- Precedents, left as they are: FIL `_nav_grid` / `_nav_dir` and `games/deadline/grid.gd`.

### `scripts/procgen/reach.gd`: climbing levels
- Surfaces, climbs and goals as data. `build()` + `search()` with `safe()` (bot-proof) or `best()`
  (dead-end-proof) limits. See its header and FIL's `procgen.gd check`.

## Handshake checklist (a level built in `build_static()`)
The full version with code is the header of `level_seed.gd`:
- [ ] The server picks the seed: `level_seed = LevelSeed.pick(game, PREFIX, opts)`, builds, then calls
      `LevelSeed.send_all(self, level_seed)`.
- [ ] Clients build nothing that depends on the seed until `_c_seed` arrives. The RPC is
      `@rpc("authority", "call_remote", "reliable") func _c_seed(s)` **on the mode node**, because RPCs must
      live there. A second copy must do nothing.
- [ ] Late joiners: call `LevelSeed.send(self, p.peer_id, level_seed)` in `on_player_spawned` and
      `LevelSeed.send(self, pid, level_seed)` in `on_spectator_joined`.
- [ ] Add `func level_key() -> String: return LevelSeed.level_key(PREFIX, level_seed)`. It drives practice
      and replay.
- [ ] Seed 0 = the classic level.
- [ ] The seed is shown **only** in two places: the Tab card chip (in `tab_card()`, add `LevelSeed.label(...)`
      to `"team"`) and the results details (a line in `results()`). Never show it as text on the screen.
- [ ] Every random draw goes through `Seeded`. Iterate Arrays, not Dictionaries, when order matters.

## Validator and sweep expectations
- **A validator lab** (FIL: `lava_procgen`): generator + validator on `N` seeds (200 by default). Nothing is
  built. It reports:
  - the pass rate per part;
  - the reroll count;
  - fallbacks to classic;
  - the variety (distinct layouts);
  - determinism: each seed generated twice and the `layout_hash` values compared;
  - ms per seed and the slowest seed.

  It fails on non-determinism, or on a fallback rate above your threshold. Keep it under ~60 s.
- **A network lab** (FIL: `lava_seed_net`): the host builds a random level and spawns a headless `--join`
  client that reports its seed and its `layout_hash`, plus a hash of what it built (colliders). All three must
  match, and so must the late joiner's.
- **A bot sweep:** `tools/seed_sweep.py --mode=<id> --labs=a,b (-n N | --seeds=...) -j 3 --port=78xx`. It
  runs your gameplay labs on seed 0 plus N seeds (passing `--level-seed=N`), parses each `LAB` json line and
  prints every numeric field as seed 0 against the generated mean, min and max, plus the failing runs. A
  generated level should land near the classic one on the numbers you care about (completion, match length,
  per-team distances). Write the table into your design doc. FIL's richer table, `tools/fil_sweep.py`, is
  built on it.
- **Labs written for the classic level** stay on seed 0 automatically (rule 4). Opt in only the labs that test
  generation.
- **Testing:** `tools/test_changed.sh` maps `scripts/procgen/*` to `procgen_helpers` and every procgen mode's
  seed labs. When your mode starts using the helpers, add your seed labs to that line.

## Users

- **Floor Is Lava** (prefix `fil`): the whole tower from the seed. The pilot; see above. Since 2026-12-05
  (floor_is_lava.md section 0c) every floor also gets parametric pieces besides the hand-made ones: chains of
  perches (real ones end in a hatch, false ones in the air), furniture, hung shelves and floor clutter. Extras
  the validator rejects are dropped one kind at a time instead of rerolling the floor; generated floors'
  decoys are dead ends for `Reach.safe()` ("soft"); `walk.gd` proves bots can walk to every way up.
- **Deadline** (prefix `deadline`, 2026-12-05; `games/deadline/COD_PARITY.md` round 5). The map is fixed; the
  seed only places things, CoD style:
  - **The mystery box's first spot** (server only: the box's spot is in the state packet, so clients and late
    joiners follow it with no handshake). `Floor.box_start(seed)` picks with `Seeded.new(seed, ["deadline_box"])`
    among `Floor.box_start_spots()`: BOX_SPOTS in a room other than the Farm that `Floor.door_costs()` (Dijkstra
    over DOORS' prices from the Farm) says $1250 of doors or less opens. Seed 0 = CONFERENCE, as before.
  - **The perk machine shuffle, ON by default** (owner, 2026-12-05: `Floor.PERK_SHUFFLE = true`).
    `--deadline-perks=fixed` / `DEADLINE_PERKS=fixed` on the server keeps the classic spots (`=shuffle` forces it
    on). Only the names move over the fixed machine spots, so no perk is ever behind a door its spot wasn't. `Floor.perk_order(seed, on)`: generate (`["deadline_perks", attempt]`),
    validate (`perk_order_ok`), reroll up to 20 times, else classic. The machines and their buttons are built on
    every peer, so this one uses the handshake. **The RPC's name carries the flag**: the server sends the seed with
    `LevelSeed.send(..., "_c_seed_shuffle")` when the shuffle is on, `_c_seed` when it's off, so a client never has
    to know the server's flag. A client builds the classic machines in `build_static()` (exactly as before, so
    the flag off changes nothing) and restyles them (colour, panel, button name: `Floor.style_perks`) when a
    shuffled seed arrives. The per-frame LEDs and chips read the mode's `perks` array.
  - Labs: `deadline_box_start`, `deadline_perk_shuffle` (the default), `deadline_perk_fixed` (fixed mode) (200 seeds of data, then a `--join` client and a late joiner
    report what they see). Every other Deadline lab stays on seed 0. The seed shows only in the results details
    ("Shift N" / "Classic shift").


### Just a Lamp (prop_hunt, 2026-12-05): a new house every round
`games/prop_hunt/procgen.gd`. The server generates; the match seed comes from `LevelSeed.pick(game, "ph")`
(`--level-seed` / `--ph-seed` / `PH_SEED`; every lab but `ph_procgen` gets 0 = the classic house every round).
Round 1 uses it as is; later rounds use `1 + derive(seed, ["ph_round", n]) % 999999`, so each round is a
different house. The seeds are listed in the results details ("Houses: ..."). No `level_key()`: the practice
round must not show round 1's house.
- **Playtest 2026-12-05:** "I didn't notice a different house per round." Until then only the ~105 small props
  moved (slides of up to 3 m, swaps inside a family, +-15% counts) in the same rooms round the same furniture,
  which is hard to see. Now each round also has a **plan**, built on every peer:
  - **Furniture groups** (`GROUPS`), each with 3-5 spots (option 0 = classic), moved with 80%: the living room's
    TV cabinet + sofa + rug (4 layouts: back wall, either side wall, front wall), the kitchen table with its
    chairs (5), the patio table, its chairs and umbrella (3), the car (4). Things on the cabinet and chairs
    round a table ride along. `gen_plan` puts the doorways first, then each group on a spot clear of walls,
    doorways, keep-outs, the fixed furniture and the groups before it (else its classic spot; else reroll).
  - **Inner doorways** (`DOOR_Z`): each of the two inner walls has its 2 m doorway at the back, middle
    (classic) or front (60% moved). Bots go room to room through the front doors, so they don't care.
  - **Colours:** carpet (5), kitchen floor (4), walls (5), umbrella.
  - The plan is 9 small ints (`CLASSIC_PLAN`'s shape). It rides in the mode's 10 Hz state packet (`"hp"`), so
    clients and late joiners rebuild the round's floors, walls and furniture (`_build_dressing`) with no
    handshake; the old and new dressing overlap for one frame, so nobody falls through.
- **Fixed:** the outer walls, the front doors, the bathroom, the counters, shelves, workbench, bookcase, tub,
  `DOORS`, `WANDER`, the driveway (count spots, balls), the yard.
- **Clusters** (from `LAYOUT` once: same kind, same room, chained within 1.4 m): `top` (on a counter /
  cabinet) and `table` (chairs round a table) ride with their group; `wall` (all within 1 m of one wall line)
  slide along it up to 3 m; `free` jitter up to 0.6 m. With 35% (always when they no longer fit, e.g. the sofa
  stands there now) a cluster **moves**: to another wall of its room or (30%) of another room that suits its
  kind, turned to face the room; a free one anywhere in the room, turned as a whole. A cluster that fits
  nowhere is dropped if the kinds allow. 57 clusters: 23 wall, 28 free, 3 table, 3 top.
- **Swaps** per cluster (a cluster stays one kind, so a prop has look-alikes to hide by): lamp / plant /
  speaker, box / bucket / bin, only to a kind that suits the room (`SUITS`). Every kind keeps 2+ copies and one
  in a suiting room.
- **Counts:** each region (living, bath, kitchen, garage, patio, yard) +-15% (members off the end of big
  clusters, new ones one step further along a cluster). The total must stay within 12% of `LAYOUT`'s 105.
- **Yaw jitter:** 15 degrees (6 against a wall, 5 on a counter).
- **Validator:** 2D boxes (exact for any turn) against walls, the plan's fixtures, keep-outs (front doorways,
  this plan's inner doorways, the driveway corner, the props' start rows) and each other; walk.gd (0.25 m,
  body 0.3 m) proves the doors (the plan's inner ones too), WANDER, the bath door, the count spots and the
  ball pile connect, and that a hunter can walk to within 1.6 m of every piece (fair: nothing is out of
  reach); at least 70% of the classic house's hiding spots (a piece with 2+ look-alikes within 3.5 m, what bot
  props look for; classic 67). `LAYOUT`'s own quirks (the stoves 5 cm into the back wall, the bath plant inside
  the speaker) are allowed between pieces still on a `LAYOUT` spot, nowhere else.
- `_off_spot` and `_bot_pick` read the round's `layout`, so the bot hunter "remembers" this round's house.

### Grandma's Nap (grandmas_nap, 2026-12-05): a procedural house per match
`games/grandmas_nap/procgen.gd`, built in `build_static` with the LevelSeed handshake (prefix `gn`, `_c_seed`,
late joiners, `level_key()`, seed shown on the Tab chip and in the results). Seed 0 = the classic house.
- **The bigger house (playtest 2026-12-05: "the map is too small for this to be a challenge"):** 37 x 12 m
  (was 22 x 12), five rooms in a row on a hallway: bedroom with the kids' FORT | playroom (toys that clatter
  when kicked) | living room (Grandma) | dining room (the second jar, 7+ players) | kitchen (the jar). A trip
  is ~33 m each way through the rooms or ~47 m down the hallway. The living room's side doors are 2.5 m wide,
  so Grandma sees into the playroom and the dining room. Grandpa (7+ players) sits at the hallway's far end.
  `procgen.gd wall_rects()` is the one list of walls: game.gd builds it and the validator walks it.
- **Fixed:** walls, doors, `SEATS`, `JAR`, the fort, the sight constants.
- **Hallway silent path** (`PATH_ROWS`): a random walk over the 3 rows, at most one row per column (the old
  shape rule), at least 4 row changes, no row held more than 3 columns, all 3 rows used.
- **Kitchen:** which of the 3 creak columns in front of the jar is silent (bots queue at that column).
- **Cover** in three rooms: the living room 4-6 pieces, 2-4 tall (clock, bookcase, plant: max 2 each; sofa
  max 1, side table max 2); the playroom 2-4 (bookcase, plant, clock, toy chest, side table); the dining room
  2-3 (clock, plant, bookcase, side table). 0.25 m grid, quarter turns; 75% of the living room's tall pieces
  stand by the door-to-door walk, 70% of bookcases back onto a wall. 0.9 m between pieces. The living room
  draws on its old stream. Bot route 0 follows walk.gd's path from the playroom's west door to the dining
  room's east door.
- **Validator** (walk.gd, 0.25 m, the whole house): no cover in a doorway, the arch, on Grandma's chair, the
  lamp, the cat's spot, the TV, the dining table, the toys; the fort, the jar, every door and the arch
  connect; no sealed nook anywhere; sight from both seats all round (she swivels) to 12 m; the safest route
  (seen cells cost 5x) through the living room, door to door, must show 3.0-8.0 m of seen floor, pass 2+
  cover pockets (a tall piece whose shadow has 4+ standing cells within 1 m of the route) and Grandma must see
  78-95% of the room's floor. Failing covers reroll (40 tries, then the classic cover).

#### Numbers (2026-12-05, second pass: plans + the big Nap house; a VM at load ~60, so times are high)
`ph_procgen` (200 seeds): 0 fallbacks, 0 invalid, deterministic, 200 distinct plans and layouts, 39% first
try (2.6 tries), 2.8 of 4 furniture groups and 1.2 of 2 doorways moved a house, 17 clusters moved to another
wall / room, 0 dropped, 99-117 pieces (mean 108.5), pieces 3.3 m from the nearest classic spot of their kind
(was 1.4), hiding spots kept (classic 67); ~180 ms a seed. `ph_step`: gnome, bucket, microwave, box and cone
all get from the grass onto the patio (with the old flat-bottomed box they all stopped at its 5 cm edge).
`gn_procgen` (100 seeds): 0 fallbacks, 0 invalid, deterministic, 100 distinct houses, 22% first try (4.9 tries;
rerolls: pockets, seen_low, sealed), 10.4 cover pieces a house; living room seen route 6.33 m (4-8, classic
6.0 with the wide doors), pockets 2.36, seen 83% (classic 88%); the safest whole trip is the hallway (47 m,
2.3 m in her sight). `gn_run` (one bot kid, 90 s): 7 cookies through the rooms (13.6 s a trip), 5 down the
hallway (17 s). `gn_scale` (12 players, two bot grannies): Grandma wins with 4 of 8 cookies delivered.

#### Numbers (2026-12-05, first pass)
`ph_procgen` (200 seeds): 0 fallbacks, 0 invalid, deterministic, 200 distinct layouts, 50% first try (1.9 tries
on average; rerolls are mostly piece overlaps), 96-116 pieces (mean 104.2, `LAYOUT` 105), 9.2 swapped clusters
and 44 moved clusters a layout, pieces on average 1.4 m from the nearest `LAYOUT` spot of their kind; ~170-430
ms a seed. `gn_procgen` (200 seeds): 0 fallbacks, 0 invalid, deterministic, 200 distinct houses and 200
distinct hallway paths, kitchen silent column 63 / 69 / 68, 31% first try (3.2 tries; rerolls: pockets 345,
seen_low 65, sealed 23, too_safe 14), 5.1 pieces; seen route 5.33 m (3.25-7.75, classic 5.25), pockets 2.3
(2-4, classic 2), room seen 84% (78-95%, classic 89%); ~90 ms a seed. `gn_seed_net`: host, client and late
joiner agree on seed, layout and built hashes.

Bot sweeps (`tools/seed_sweep.py`, 20 generated seeds against seed 0; the classic run was repeated 5 times
because one run is noisy):

| | classic (5 runs) | generated (20 seeds) |
|---|---|---|
| Just a Lamp `ph_match` (8 players, 2 bot hunters, 3 rounds): rounds won by hunters | 0 / 15 | 0 / 60 |
| props found per round (of 6-7) | 3.1 | 2.35 |
| wrong grabs per round | 57 | 47 |
| pieces per round | 105 | 104.6 (96-113) |
| Grandma's Nap `gn_scale` (12 players, Grandma + Grandpa bots, 1 round): Grandma wins | 6 / 6 | 20 / 20 |
| cookies delivered (target 8) | 1.8 | 1.1 (0-4) |
| busts | 3.2 | 3.75 (0-9) |

Both games are one-sided with bots on either layout (bot hunters never clear a house; bot kids never reach 8
cookies against two bot grannies), so the win rates don't move. The finer numbers do a little: bot hunters
find about a quarter fewer props in a generated house (their "that wasn't there before" hint now only knows
this round's house, and the clusters they learned are gone), and bot kids deliver fewer cookies through a
generated living room (route 0 is walk.gd's shortest path, which hugs cover less than the hand-made route).
Worth watching with people.

### Critter Court (critter_court, 2026-12-05): mirrored cover, a new set every round
`games/critter_court/procgen.gd`. The cover is props (server entities), so the cover itself never needs the seed
on a client; the seed still goes out with the handshake (prefix `critter`: `--level-seed` / `--critter-seed` /
`CRITTER_SEED`, `_c_seed` on the mode node, late joiners and spectators, `level_key()`) because the Tab chip is
drawn on the client. Shown only on the Tab card chip ("Teams · Court 482913" / "Classic court") and in the results
details. Every lab but `cc_procgen` / `cc_seed_net` gets 0.
- **Seed 0 = the classic set**, byte for byte: `_lay_cover()` keeps the old code for it (two bushes and a lounge
  chair a half, same spawn calls, same data). `CcGen.classic()` describes it as data for the lab.
- **Per round:** `Seeded.new(seed, ["cc_cover", round, court size, attempt])`, so each round of a match has its own
  set, and a different court size (the head count changed) gets its own too. One seed replays the whole match.
- **Generate RED's half, mirror it:** 2-3 / 3-4 / 3-5 pieces (small / mid / big court) from bush, lounge chair,
  shrub, log stack and crate (all props with the old cover's masses, 0.8-1.0 m tall, so rockets still lob over and
  splash still knocks them about), a quarter turn plus up to 14 degrees, on a 0.25 m grid. BLUE's half is
  `Seeded.mirror_x` (x -> -x) with `yaw_mirror_x`. Grid steps and margins are multiples of 0.25, so every position
  is exact in float32 and the two halves are bit-exact mirrors (the lab compares with `!=`, not approx).
- **Placement rules:** 1.25 m off the net and inside the hedges; never in the spawn band (`round_spawn`'s line,
  its 0.6 m random x, big teams' second row, plus a body); 1.0 m clear of the golden rockets; clear of the Pen
  fence where it pokes into the court corner; 1.4 m between pieces; at least one piece between the band and the
  net, one behind the band.
- **Validator** (`check()`, walk.gd, 0.25 m cells, body 0.45 m = the animals' 0.42 m capsule and some): exact
  mirror (as footprints, so a box at yaw or -yaw counts); every spawn point for every team size (1-4 / 1-6 / 1-8)
  and both ends of its random x free; every golden rocket, the comeback landing spots (`_fire_back` aims at x =
  hx / 2, z = centre +- 2) and the sprinkler free; all of them connected to the spawns; no sealed pocket (the two
  teams' reach adds up to every free cell); each half split into 3 lanes along z, each passable from the net to
  the baseline *inside the lane* (cover may narrow a lane, never close it); walking distances from the spawn to
  the net, the spawn line, the golds and the landing equal on both halves; nothing near the Pen. Animals live in
  the Pen ring, which court cover never touches, so their flaps, hovers and clings can't be trapped by it; they
  come back over the hedge to a landing spot the validator keeps clear. Reroll 30 times, then the classic set.
- **Labs:** `cc_procgen` (200 seeds x 3 courts x rounds 1-3; round 1 generated twice for determinism; the
  validator must also reject three hand-made bad sets: a crate on a spawn, a row of bushes across a lane, a
  lopsided set), `cc_seed_net` (the host plays a generated seed, a `--join` client and a late joiner report the
  seed, the round and court they see, the hash of the set they generate from it, where they see each cover prop
  and their Tab chip: all must match the host).

#### Numbers (2026-12-05)
`cc_procgen`: 1800 sets, 0 fallbacks, 0 invalid, deterministic, 1800 distinct, 99% first try (1.01 tries; rerolls:
place 15, sealed 4, spawn 2, cut off 1), 3.3 pieces a half (shrub 1624, bush 1240, crate 1188, chair 1150, logs
782 over the run), ~26 ms a set (~65 s for the lab). Spawn-to-spawn sight lines left open (4 v 4): generated 0.57
/ 0.60 / 0.61 (small / mid / big court), classic 0.25 / 0.38 / 0.62: generated cover keeps the spawn band clear,
so on the small courts it hides the spawns less than the classic bushes, which stand on the band (the classic set
fails the validator's spawn check on every court: a spawn at the edge of its random x lands in a bush; it predates
the validator and stays as it is). `cc_seed_net`: host, client and late joiner agree (seed, round, court, set,
props within 0.0 m, Tab chip).

Bot sweep (`tools/seed_sweep.py --mode=critter_court --labs=critter_match,critter_match_3 -n 8`; the classic run
repeated 4 times since one run is noisy):

| | classic (4 runs) | generated (8 seeds) |
|---|---|---|
| `critter_match` (6 v 6) wins RED / BLUE | 2 / 2 | 4 / 4 |
| rounds a match | 2.25 | 2.6 (2-3) |
| round length s | 71 (one run failed its 40 s floor: a 32.8 s round) | 73.7 (68.7-75) |
| shots | 315 (240-434) | 397 (297-468) |
| comebacks / catches | 15.8 / 5.3 | 21.5 / 6.8 |
| `critter_match_3` (3 v 3) wins RED / BLUE | 0 / 4 | 5 / 3 |
| round length s | 60 | 57.9 (43.7-72.9) |
| shots | 125 (60-203) | 107 (60-165) |

All 16 generated runs passed. The sides stay even (8 / 8 over the generated runs). Generated 6 v 6 matches run a
little longer (more often to round 3, more shots and comebacks): the bots strafe in the spawn band, which is now
always clear, and the pieces in front of it eat shots. Within the classic runs' spread; worth watching with people.

## Batch D: server-side variety (2026-12-05)

Four games whose layouts are server entities (props, kinematic tiles), so the seed never has to reach a client
(the kart signs are the one exception: the box seed rides on the existing `_c_track` RPC). They still use
`Seeded` + `LevelSeed` so a lab or a bug report can repeat a layout, and **seed 0 is today's layout**: every lab
written before stays on it. Each game has a `<game>_procgen` lab (200 seeds through the generator + validator,
each generated twice for determinism; nothing is built) and shows its seed only in the results details.

### Yoga Ball Sumo (`games/bumper/game.gd`, prefix `bumper`)
- **What varies, per round** (stream `["bumper", arena, round, seats, rings, attempt]`): outer tiles / deck boards
  missing from the start (0-3 orbits of holes, outer ring 60 % of the time), 0-2 orbits of bumps on the ring
  seams (a bollard, or a pool noodle lying along the seam; part of the outer ring's tile, so they drop with it),
  and each ring's crumble pattern: `bite` (the classic one bite growing both ways, from a seeded start), `bites`
  (d bites at once) or `scatter` (orbits in a random order).
- **Fair by construction:** a ring only gets holes / bumps if its tiles have a rotational symmetry d that divides
  the seat count (largest d <= 8, found with `Seeded.rotate_n` on the tile centres), and each hole / bump comes
  with its d copies. Round rings have 10 / 14 / 18 tiles, the deck's board layout is only 2-fold symmetric, so:
  6 seats on the pool get 6-fold holes on the outer ring, 8 seats get 2-fold everywhere, and 5, 7, 11 or 13 seats
  (no common divisor) leave those rings classic. That is why ~40 % of floors in the lab have no holes or bumps.
- **Validator** (`_check`): every seat on a solid tile and >= 2 m from any hole or bump; the centre disc whole;
  >= 80 % of the classic floor area; holes and bumps really d-symmetric with d dividing the seat count; each ring's
  crumble order exactly its solid tiles. Reroll up to 6 times, then the classic floor.
- **Lab `bumper_procgen`:** 200 seeds x the three arenas (seat counts 2-16, rounds 1-3). `--show-seats=N` prints
  round 1 of seeds 1-40 (to pick one to look at).

### Moving Day (`scripts/modes/moving_day.gd`, prefix `movers`)
- **What varies, per match:** which room every movable item stands in (living / kitchen downstairs, bedroom /
  bath upstairs), where in it, and a quarter turn. The item list and values are unchanged (`_defs()`, the same
  table the classic house is built from). One plan for both houses: BLUE's house is the plan, RED's is its mirror
  across the street (the `s` sign in `_furnish`, `Seeded.yaw_mirror_z` for the turn), so both teams have the same
  stuff at the same distances.
- **Fit rules:** an item's smallest horizontal side must fit the door minus 0.2 m: the front door (1.4 m, so
  <= 1.2) for any room, the kitchen door (1.2 m, so <= 1.0) for the kitchen; upstairs only if it fits the stairs
  (2.2 m wide) and weighs <= 70 kg (so the piano stays downstairs). The bed frame and mattress fit no door (they
  go over the balcony rail) and Grandma stays in her living-room recliner: those three are pinned.
- **Validator** (`_check_plan`): same items, each in a room it fits and inside it; nothing overlapping (0.15 m gap
  when placing) or on the kept-clear zones (front door, both ends of the stairs, the kitchen door); then a
  `walk.gd` grid per floor (0.35 m body): the front door, both stair ends, the kitchen door and the bedroom gap
  connected, and every item with a side you can walk up to. Reroll up to 8 times, then the classic house.
- **Lab `movers_procgen`:** also checks the two houses are exact mirror images with equal value.

### Cul-de-sac Cup (`scripts/modes/kart/track.gd` + one line of candidates per track, prefix `kart`)
- **The tracks don't change** (owner rule). Only the item-box rows: each track lists 6-8 candidate rows
  (`row_cands`, the four classic ones among them); a box seed picks 4, jitters each ±0.15 of its segment, gives
  it a pattern (`full`, `stagger`, `split` = two groups at the curbs with the middle open, `mouth` = all the
  boxes on the side of a shortcut mouth just ahead) and puts each trash can on one curb or the other.
- **The seed** is picked with the track (practice -> the real race on the same track keeps it) and sent with
  `_c_track(track, cols, box_seed)`, because the YARD SALE signs are built on every peer.
- **Validator** (`check_rows`): every box on the road (`road_dist < W/2 - 0.8`) and >= 6 m from a boost pad, a
  track's `keep_away()` segments (Maple Court: the hedge ramp and Dad's van; Pinecone Park: the pond-jump ramp
  and the mower's run; Back Alley: the garbage truck, the bins and the garage doors), a checkpoint line and any
  grid slot; the sign off every road and shortcut and out of the water; rows >= 20 m of lap apart; every trash
  can >= 2.5 m from a box and off the shortcut mouths, and a can moved to the other curb >= 16 m from a
  `keep_away()` hazard (the sweep found one moved next to Back Alley's garbage truck). Note: every track has a
  classic row that fails this validator (Maple Court and Back Alley: by a boost pad; Pinecone Park: by a
  checkpoint line); seed 0 keeps them as they are, and a seeded race only picks a classic row at a jitter that passes.
- **Lab `kart_procgen`:** per track; `--show` prints seeds 1-10.

### Mow Your Stripes (`games/mow_your_stripes/game.gd`, prefix `mow`): a fairness fix
- The gnomes used to be random per round and not mirrored. Now `_gnome_spots(seed, round, count)` draws the ones
  on RED's half and copies each across the team axis (`Seeded.mirror_x`, the yaw with `yaw_mirror_x`); an odd one
  stands on the axis facing along it. Same area and 5 m spacing as before. Labs (seed 0) get a fixed mirrored set.
- **Lab `mow_procgen`:** 200 seeds x 3-6 gnomes: deterministic, mirrored (position and facing), spaced, on the lawn,
  never short of gnomes.

### Batch D numbers (2026-12-05)
Validator labs (200 seeds, nothing built):

| Lab | Result |
|---|---|
| `bumper_procgen` | 600 floors (3 arenas x 200 seeds, 2-16 seats): 0 rerolls, 0 fallbacks, 0 non-deterministic, 599 distinct; 1.75 hole tiles and 1.69 bumps per floor; 255 plain (no symmetry for that seat count, or none drawn); min solid share 0.81, min seat clearance 2.0 m; ~9 ms a seed |
| `movers_procgen` | 200 plans: 106 rerolls (walk / clash), 0 fallbacks, 0 non-deterministic, 200 distinct, 0 house mismatches; ~11.7 of 18 items off their classic room; items per room: living 4.3, kitchen 4.4, bedroom 5.5, bath 3.8; 41 % of the value upstairs; ~21 ms a seed |
| `kart_procgen` | per track 200 layouts, 0 rerolls, 0 fallbacks, 0 non-deterministic, 200 distinct; patterns about 30 % full / 30 % split / 30 % stagger / 10-18 % mouth; every candidate row used; ~50 % of cans flipped (fewer on Back Alley after the hazard rule); ~47 ms a seed |
| `mow_procgen` | 800 layouts: all deterministic, mirrored, >= 5.0 m apart, on the lawn, none short; 800 distinct |

Bot sweeps (`tools/seed_sweep.py -n 10`, seed 0 vs the mean / min-max of 10 seeds):

| Lab | Field | Seed 0 | Seeded mean (min-max) |
|---|---|---|---|
| bumper_pool (8 bots) | knock-offs / rounds | 22 / 4 | 18.3 (12-22) / 3.4 (2-4) |
| | tiles fallen, self-falls | 84, 1 | 54.5 (36-70), 1.9 (0-4) |
| bumper_tramp | knock-offs / rounds | 21 / 4 | 19.6 (14-23) / 3.8 |
| | match length (s) | 145 | 143 (91-166) |
| bumper_deck | knock-offs / rounds | 17 / 3 | 18.2 (11-21) / 3.5 |
| | match length (s) | 96 | 101 (58-128) |
| mow_bots (4 v 4) | gnome hits, rams, rounds | 9, 33, 2 | 7.1 (3-16), 53.9 (34-71), 2.6 |
| kart_court (6 karts, 1 lap) | race s, items got | 46.8, 6 | 46.4 (43.4-49.2), 6.5 (3-10) |
| kart_park | race s, items got | 50.7, 9 | 49.1 (45.1-54.8), 9.6 (8-12) |
| kart_alley | race s, items got | 51.6, 14 | 50.2 (45.8-53.5), 13.6 (9-20) |
| movers_rules / movers_leave / team_id_moving | every field | | identical to seed 0 on all 10 seeds (they don't touch the furniture) |

All 33 bumper, 30 movers and 10 mow runs passed. Knock-offs per round hold (pool 5.5 vs 5.4); fewer tiles fall on
the pool because some start missing. One kart_alley run failed its `unstuck <= 4` check (5): every STUCK in those
runs is CPU karts wedged at the garbage truck (93, -90), which seed 0 does too (2-4 a run, at the limit); seed
109733 gets 2-6. Not a box-row problem (boxes have no collider and bots don't steer for them), but the lab is
marginal there.
