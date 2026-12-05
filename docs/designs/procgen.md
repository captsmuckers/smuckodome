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

- **Floor Is Lava** (prefix `fil`): the whole tower from the seed. The pilot; see above.
- **Deadline** (prefix `deadline`, 2026-12-05; `games/deadline/COD_PARITY.md` round 5). The map is fixed; the
  seed only places things, CoD style:
  - **The mystery box's first spot** (server only: the box's spot is in the state packet, so clients and late
    joiners follow it with no handshake). `Floor.box_start(seed)` picks with `Seeded.new(seed, ["deadline_box"])`
    among `Floor.box_start_spots()`: BOX_SPOTS in a room other than the Farm that `Floor.door_costs()` (Dijkstra
    over DOORS' prices from the Farm) says $1250 of doors or less opens. Seed 0 = CONFERENCE, as before.
  - **The perk machine shuffle, off by default** (`Floor.PERK_SHUFFLE`, or `--deadline-perks=shuffle` /
    `DEADLINE_PERKS=shuffle` on the server). `Floor.perk_order(seed, on)`: generate (`["deadline_perks", attempt]`),
    validate (`perk_order_ok`), reroll up to 20 times, else classic. The machines and their buttons are built on
    every peer, so this one uses the handshake. **The RPC's name carries the flag**: the server sends the seed with
    `LevelSeed.send(..., "_c_seed_shuffle")` when the shuffle is on, `_c_seed` when it's off, so a client never has
    to know the server's flag. A client builds the classic machines in `build_static()` (exactly as before, so
    the flag off changes nothing) and restyles them (colour, panel, button name: `Floor.style_perks`) when a
    shuffled seed arrives. The per-frame LEDs and chips read the mode's `perks` array.
  - Labs: `deadline_box_start`, `deadline_perk_shuffle` (200 seeds of data, then a `--join` client and a late joiner
    report what they see). Every other Deadline lab stays on seed 0. The seed shows only in the results details
    ("Shift N" / "Classic shift").


### Just a Lamp (prop_hunt, 2026-12-05): a new house every round
`games/prop_hunt/procgen.gd`. Scenery is entities, so the server alone generates; no seed goes over the network.
The match seed comes from `LevelSeed.pick(game, "ph")` (`--level-seed` / `--ph-seed` / `PH_SEED`; every lab but
`ph_procgen` gets 0 = `LAYOUT` every round). Round 1 uses it as is; later rounds use
`1 + derive(seed, ["ph_round", n]) % 999999`, so each round is a different house. The seeds are listed in the
results details ("Houses: ..."). No `level_key()`: the practice round must not show round 1's house.
- **Fixed:** walls, fixtures, `DOORS`, `WANDER`, the driveway (count spots, balls), each room's theme.
- **Clusters** (from `LAYOUT` once: same kind, same room, chained within 1.4 m): `top` (on a counter / cabinet)
  and `table` (chairs round a table) never move; `wall` (all within 1 m of one wall line) slide along it up to
  3 m; `free` jitter up to 0.6 m. 57 clusters: 23 wall, 28 free, 3 table, 3 top.
- **Swaps** per cluster (a cluster stays one kind, so a prop has look-alikes to hide by): lamp / plant /
  speaker, box / bucket / bin, only to a kind that suits the room (`SUITS`). Every kind keeps 2+ copies and one
  in a suiting room.
- **Counts:** each region (living, bath, kitchen, garage, patio, yard) +-15% (members off the end of big
  clusters, new ones one step further along a cluster). The total must stay within 12% of `LAYOUT`'s 105.
- **Yaw jitter:** 15 degrees (6 against a wall, 5 on a counter).
- **Validator:** 2D boxes (exact for any turn) against walls, fixtures, keep-outs (doorways, the driveway corner,
  the props' start rows) and each other; walk.gd (0.25 m, body 0.3 m) proves the doors, WANDER, the bath door,
  the count spots and the ball pile connect. `LAYOUT`'s own quirks (the stoves 5 cm into the back wall, the
  bath plant inside the speaker) are allowed between pieces still on a `LAYOUT` spot, nowhere else.
- `_off_spot` and `_bot_pick` read the round's `layout`, so the bot hunter "remembers" this round's house.

### Grandma's Nap (grandmas_nap, 2026-12-05): a procedural house per match
`games/grandmas_nap/procgen.gd`, built in `build_static` with the LevelSeed handshake (prefix `gn`, `_c_seed`,
late joiners, `level_key()`, seed shown on the Tab chip and in the results). Seed 0 = the classic house.
- **Fixed:** walls, doors, `SEATS`, `JAR`, the fort, the sight constants, every room but the living room's cover.
- **Hallway silent path** (`PATH_ROWS`): a random walk over the 3 rows, at most one row per column (the old
  shape rule), at least 4 row changes, no row held more than 3 columns, all 3 rows used.
- **Kitchen:** which of the 3 creak columns in front of the jar is silent (bots queue at that column).
- **Living-room cover:** 4-6 pieces, 2-4 of them tall (clock, bookcase, plant: max 2 each; sofa max 1, side
  table max 2), on a 0.25 m grid, quarter turns; 75% of tall pieces stand by the door-to-door walk, 70% of
  bookcases back onto a wall. 0.9 m between pieces. Bot route 0 follows walk.gd's path through the room.
- **Validator** (walk.gd, 0.25 m, living room + kitchen side): no cover in a doorway, the arch, on Grandma's
  chair, the lamp, the cat's spot or the TV; doors and arch connect; no sealed nook; sight from both seats all
  round (she swivels) to 12 m; the safest route (seen cells cost 5x) from the bedroom door to the kitchen door
  must show 3.0-8.0 m of seen floor (classic 5.25 m of 10.5 m), pass 2+ cover pockets (a tall piece whose
  shadow has 4+ standing cells within 1 m of the route; classic 2) and Grandma must see 78-95% of the room's
  floor (classic 89%). Failing rooms reroll (40 tries, then the classic room).

#### Numbers (2026-12-05)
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
