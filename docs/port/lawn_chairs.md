> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Lawn Chairs — Unity Port Notes

## Summary

**Lawn Chairs** is a musical-chairs mini-game set at a backyard cookout. A radio on a patio table plays music; when it cuts out, players must press `{use}` near an upright chair to sit in it. When a "SIT!" window closes, anyone standing is eliminated and becomes a **heckler** — they can grab, slap, and throw chairs and sitters but cannot hold chairs during the stop. Chairs accumulate where chaos leaves them; some are thrown over the fence and lost. Biscuit the dog occasionally runs in to steal a chair. The last player sitting wins the round. It is a best-of-3 match. With 2 players it switches to a **chair-points** mode (first to `POINTS_TO_WIN = 2` seats, no eliminations).

**Win condition:** Be the last player remaining after eliminations, or reach 2 seated seats (2-player mode). A best-of-3 match is won by the first to 2 round wins.

---

## Files

| File | Role |
|------|------|
| `games/lawn_chairs/game.gd` | Single-file mode implementation (~1842 lines). Extends `scripts/modes/round_mode.gd` (line 1). Contains META, constants, level building, round machine, sitting/grip logic, hecklers, Biscuit dog AI, bots, labs, HUD, and prompts. |
| `jobs/lawn_chairs.md` | Design document (499 lines). Authoritative reference for rules, tuning constants, phase timing, and engine asks. |

**No other files** in `games/lawn_chairs/` beyond `level.png` (screenshot) and uid files. All assets are built procedurally via `Build.*` helpers.

---

## State (server-side variables that matter)

### Round machine state
| Variable | Type | Purpose | Cited |
|----------|------|---------|-------|
| `stage` | String (`"pre"|"music"|"hush"|"fake"|"sit"|"reveal"|"done"|"lab"`) | Current phase of the stop cycle | `game.gd:108` |
| `stage_t` | float | Countdown timer for the current stage | `game.gd:109` |
| `cfg_round` | int (1–3) | Which round's settings (fakes, music length, dog plan) | `game.gd:113` |
| `stop_i` | int | Real stops checked this round (not fakes) | `game.gd:110` |
| `fakes` | int | Fake stops that actually happened this round | `game.gd:111` |
| `next_fake` | bool | Whether the next stop will be a fake | `game.gd:112` |
| `small_mode` | bool | 2-player chair-points mode | `game.gd:101` |
| `alive` | Array | Peer IDs still in the round (eliminated players removed) | `game.gd:100` |
| `chairs` | Array | Valid chair prop nodes in the yard | `game.gd:99` |
| `_chairs_at_stop` | int | Chairs in the yard when the music stopped (tiebreak/sparing logic) | `game.gd:102` |

### Seating state
| Variable | Type | Purpose | Cited |
|----------|------|---------|-------|
| `seat_of` | Dictionary (peer → chair) | Who is sitting in which chair | `game.gd:106` |
| `sitter_of` | Dictionary (chair eid → peer) | Who sits in which chair (reverse map) | `game.gd:107` |
| `held_since` | Dictionary (peer → float) | When a heckler started holding a sitter (throw guard) | `game.gd:117` |
| `holder_of` | Dictionary (peer → peer) | Who holds which sitter | `game.gd:118` |
| `slap_log` | Dictionary (peer → Array[float]) | Timestamps of slaps on a sitter (3-slap rule) | `game.gd:119` |
| `last_slapper` | Dictionary (peer → [peer, float]) | Who last slapped a sitter | `game.gd:120` |
| `sit_time` | Dictionary (peer → float) | Seconds seated this stop (tiebreak) | `game.gd:128` |
| `_calm` | Dictionary (chair eid → int) | Ticks to damp a chair after a slap | `game.gd:121` |
| `_sep` | Array([player, chair]) | Collision exceptions to drop once apart | `game.gd:122` |
| `_hands_off_said` | bool | Whether "HANDS OFF!" was already announced this stop | `game.gd:124` |

### Dog (Biscuit) state
| Variable | Type | Purpose | Cited |
|----------|------|---------|-------|
| `dog` | Node3D (prop) | The Biscuit prop instance | `game.gd:134` |
| `dog_state` | String (`"run"|"drag"|"flee"`) | Current dog behaviour | `game.gd:135` |
| `dog_chair` | Node3D | The chair Biscuit is currently after | `game.gd:136` |
| `dog_life` | float | Seconds alive this run (despawn timers) | `game.gd:138` |
| `dog_plan` | Array | Which stops the dog should appear (set at round start) | `game.gd:139` |
| `dog_runs` | int | Total dog runs this round | `game.gd:140` |

### Match-long statistics (awards)
| Variable | Purpose | Cited |
|----------|---------|-------|
| `seated_total` | Times each player sat (Musical Genius award) | `game.gd:142` |
| `steals` | Chair steals via unseating | `game.gd:143` |
| `fence_throws` | Chairs thrown over the fence | `game.gd:144` |
| `heckle_steals` | Steals made while out | `game.gd:145` |
| `dog_grabs` | Times each player grabbed Biscuit mid-drag | `game.gd:148` |
| `jumped_gun` | Times each player sat during a fake | `game.gd:146` |
| `first_out` | First player out each round | `game.gd:147` |

---

## Flow

### Setup (`setup_round(n)`)
1. Sets `cfg_round = 3` if lab `lc_round12`, else `n` (line 292).
2. Unseats everyone, drops collision exceptions, removes the dog (lines 293–296).
3. Spawns the radio prop on the centre table if not already present (lines 297–300).
4. Resets all players' `eliminated` flag (lines 301–304).
5. Clears stage, stop counter, fake counter, pending win, reveal text, outs log (lines 305–314).
6. Computes `small_mode` from player count (< 4 = chair-points) (line 319).
7. Spawns the chair ring: `c = wanted(alive)` chairs, radius `2.2 + max(0, c-4) * 0.2` (line 320).
8. Sets up dog plan for rounds 2+: `dog_plan = [randi_range(1, 2)]` (lines 324–325).
9. Enters `stage = "pre"` (line 305).

### `server_start` / First tick (`_begin_round`)
1. Sets `alive = everyone()` (line 337).
2. Prunes chairs to wanted count, respawns ring if needed (lines 343–346).
3. Calls `_start_music()` (line 350).

### `server_tick` / `round_tick(dt)` (line 353)
1. Increments `_now` by `dt`.
2. Writes client inputs from lab input buffer.
3. If `round_left <= dt * 1.5`, sets radio to 0 (line 358).
4. If `stage == "pre"`, calls `_begin_round()`.
5. Prunes dead entities (`_prune()`).
6. Calls: `_inputs_tick()` (button edge detection), `_seat_tick()` (grip physics), `_hecklers_tick()` (heckler chair-hold check), `_bounds_tick()` (fence despawn), `_dog_tick(dt)` (Biscuit AI), `_sep_tick()` (collision exception cleanup).
7. If not lab-holding, advances `stage` via `_stage_tick(dt)`.
8. Runs lab tick if active.

### Stage cycle (per `_stage_tick`, line 378)

| Stage | Length | Action |
|-------|--------|--------|
| `music` | 6–9s (stop 1), 4–7s (later), 3–6s (round 3) | Music plays. Dog may start after delay. Mrs. Okafor refills chairs if yard runs short. When timer expires: set radio to 2, upright all chairs, count live chairs, decide fake → `hush` or `fake`. |
| `hush` | 0.7s | Music cuts. Players can attempt to sit. When timer expires: go to `sit`. |
| `fake` | 0.9–1.4s | Looks identical to `hush`. When timer expires: `fakes++`, announce "PSYCH!", unseat everyone, restart music. |
| `sit` | 3.15s | "SIT!" announced. Players seated here are safe. When timer expires: `_check()` — count seated/standing, determine eliminations. |
| `reveal` | 1.5s (0.8s overtime) | Show OUT/+1. Unseat everyone. Manage chairs (fold extras, refill). Start next music. |

### Round/match end
- **Elimination:** When `alive.size() <= 1` at check, `_finish(alive)` calls `end_round` (line 589).
- **Chair-points (2 players):** When any player's `round_points >= POINTS_TO_WIN`, `pending_win` is set (line 482).
- **Overtime:** `overtime_begin(tied)` prunes to one chair, knocks out non-tied players, runs a short music phase (line 595).
- **Timeout:** `timeout_winners()` returns players with highest `round_points` (line 650).
- **Match:** `round_mode` base class handles best-of-3 (first to 2 round wins).

---

## Networking

### RPCs used by lawn_chairs

This mode uses **no custom RPCs** of its own. All communication is via:

1. **Snapshot sync** (`game.gd:_c_snap`, line 753): 30 Hz, unreliable ordered. Sends entity transforms (origin + quaternion) and `net_flags` for every entity that changed since last tick. Full refresh every 30 snapshots.

2. **Entity spawn/despawn** (`game.gd:_c_spawn`, line 238; `_c_despawn`, line 276): Reliable, authority → all.

3. **Announcements** (`game.gd:_c_announce`, line 1098): Reliable, authority → all. Sends HUD announcement text.

4. **FX** (`game.gd:_c_fx`, line 1051): Unreliable, authority → all. Spawns visual/audio effects.

5. **SFX** (`game.gd:_c_sfx`, line 1074): Unreliable, authority → all. 3D spatial audio.

### Radio state sync (custom pattern, no RPC)

The radio prop's `state` field is synced via the snapshot system's `net_flags` (line 253 of `prop.gd`):

```
net_flags = int(round(health * 100.0)) | (state << 8)
```

Clients read `st = int(radio.net_flags >> 8)` (line 1136) to determine:
- `st == 1`: music playing → start `Audio.music("lawn_chairs")` (line 1143)
- `st == 2`: silence (hush or fake) → stop music
- `st == 3`: SIT! window → stop music
- `st == 0`: off → stop music

Client transitions: `st` 1→2 plays `Audio.ui("click")` (line 1147).

### Input

Client → server: standard input RPCs (`_s_input_ex`, `game.gd:669`). Mode reads `game.inputs[pid].b` (button bitmask) in `_inputs_tick` (line 739), using edge detection against `prev_b[pid]`.

Button bits used:
- `bit 1` (jump): stand up from a chair (line 747)
- `bit 2` (grab): grab sitter or chair
- `bit 4` (slap): slap back at holder (line 749)
- `bit 8` (use): attempt to sit (line 751)

### Player net_flags bits

| Bit | Meaning | Cited |
|-----|---------|-------|
| 1 | Player is in / not eliminated | `game.gd:1176` |
| 8 | Player is out (heckler) | `game.gd:1153` |
| 16 | (reserved) | — |
| 32 | (reserved) | `game.gd:1136` — used for sit_pose in player.gd |

---

## Physics and Entities

### Chairs
- **Type:** `RigidBody3D` prop (line 263: `game.spawn("prop", ...)`)
- **Mass:** 8.0 kg (line 88)
- **Friction:** 0.9 (line 89)
- **Model:** `furniture/chair` with `model_yaw: 180.0` (line 88)
- **Collision parts:** seat box (0.56 × 0.46 × 0.56, offset Y+0.23, Z-0.2), backrest box (0.56 × 0.50 × 0.08, offset Y+0.71, Z+0.06) (lines 90–91)
- **State sync:** `state` 0 = free, 1 = occupied (prop `net_flags >> 8`, line 1168)
- **Not anchored:** fully physics-driven. Grabbed, carried, thrown by players and Biscuit.
- **Upright check:** `chair.global_basis.y.dot(Vector3.UP) > 0.75` (line 277)
- **Seat point:** `chair.to_global(Vector3(0, 0.9, -0.24))` (line 87, 269)

### Biscuit (dog)
- **Type:** `RigidBody3D` prop (line 1015)
- **Mass:** 14.0 kg (line 92)
- **`lock_tilt: true`** — locks angular X and Z (prop.gd:127–129)
- **Friction:** 0.4 (line 92)
- **Model:** custom box+sphere parts (lines 93–95)
- **AI:** state machine driven by `round_tick` (line 1053):
  - `run`: walks to nearest free upright chair at 6.5 m/s
  - `drag`: bites chair, pulls toward home at 3.2 m/s with 250 N spring force
  - `flee`: runs home after being grabbed
- **Despawn:** outside yard bounds (line 1061), or after reaching home (line 1109), or after 30s (line 1119)

### Radio
- **Type:** frozen prop on centre table (line 298)
- **`frozen: true`, `nograb: true`** (line 298)
- **Syncs `state`** via `net_flags >> 8` (line 1136)

### Player sitting mechanics
- **Collision exception:** `p.add_collision_exception_with(c)` when seated (line 801)
- **Grip force:** `F = (target - p.pos) * 60 * p.mass - (p.vel - chair.vel) * 12 * p.mass`, capped at `GRIP_N` (370 N) (line 910–911)
- **Grip scales:** `GRIP_N * p.strength() / PLAYER_STRENGTH` (line 906)
- **Unseat distance:** `UNSEAT_DIST = 0.75 m` (line 69, line 894)
- **Chair tipped:** `chair.basis.y · UP < 0.6` (line 890)

### Heckler chair-hold rule
- During `hush`/`fake`/`sit`, any heckler whose `grab_target` is a chair gets `knock(0.3)` (line 970)

### Fence bounds
- **Yard:** `YARD = 9.0` half-size (line 54)
- **Outside:** `absf(p.x) > YARD + 0.3 or absf(p.z) > YARD + 0.3 or p.y < -3.0` (line 281)
- Chairs outside are despawned; players are respawned on the spawn ring (line 998)

### Level geometry (`build_static`)
- **Ground:** 30 × 1 × 30 box at (0, -0.5, 0) (line 166)
- **Yard fence:** four `Build.fence_wall` calls, 18 × 18 m (lines 167–171)
- **Patio:** 12 × 0.04 × 12 box at (0, 0, 0) (line 172)
- **Centre table:** `furniture/tableRound` model + collider (lines 174–175)
- **Wall:** hard walls at (-15,-3,-15) to (15,0,15) (line 165)
- **Doghouse:** boxes at (-7, 0, -7) (lines 194–198)
- **Sofa (not a chair):** `furniture/loungeSofa` at (-7, 0, 3) (lines 190–192)

---

## Player Input Used

| Button | Bit | Action in lawn_chairs | Cited |
|--------|-----|----------------------|-------|
| `{use}` | 8 | Sit in a chair (during hush/fake/sit) | `game.gd:751` |
| `{grab}` | 2 | Grab a sitter (to drag off) or grab a chair (to yank) or grab Biscuit | `game.gd:969-971` |
| `{slap}` | 4 | Slap at holder while seated; wind-up throw on held chair | `game.gd:749` |
| `{jump}` | 1 | Stand up from a chair | `game.gd:747` |
| Move stick | — | Walk around the yard | bot `bot_input` returns `"m"` |
| Aim stick | — | Aim grabs, slaps, throws | bot `bot_input` returns `"a"` |

---

## Visuals / Audio Built

### Visuals (all procedural, no external assets beyond Godot built-ins)
| Element | Build call | Cited |
|---------|-----------|-------|
| Ground | `Build.box(30, 1, 30)` | `game.gd:166` |
| Yard fence | `Build.fence_wall` × 4 | `game.gd:168–171` |
| Patio | `Build.box(12, 0.04, 12)` | `game.gd:172` |
| Centre table | `Build.model("furniture/tableRound")` + collider | `game.gd:174–175` |
| Radio label | `Build.label("♪ ♫ ♪")` named "Notes" | `game.gd:176–178` |
| Grill | `Build.cyl` × 2 | `game.gd:180–181` |
| Lanterns | `Build.model("holiday/lantern")` × 4 | `game.gd:183–186` |
| String lights | `Build.model("holiday/lights-colored")` × 3 | `game.gd:188` |
| Sofa | `Build.model("furniture/loungeSofa")` + collider + `Build.label("NOT A CHAIR")` | `game.gd:190–192` |
| Doghouse | `Build.box` × 5 + `Build.label("BISCUIT")` | `game.gd:194–199` |
| Plants | `Build.model("furniture/pottedPlant")` × 2 | `game.gd:204` |
| Sign | `Build.board("LAWN CHAIRS")` | `game.gd:205` |
| Notes label | `Label3D` shown when radio state == 1 | `game.gd:1148–1149` |

### Audio
| Moment | Audio call | Cited |
|--------|-----------|-------|
| Music playing | `Audio.music("lawn_chairs")` — plays `Hillbilly_Swing.ogg` from `audio/music.txt` (line 25) | `game.gd:1143` |
| Music stops | `Audio.music("")` + `Audio.ui("click")` (radio click) | `game.gd:1145–1147` |
| Biscuit yelp | `Audio.at("oof", pos, 0.6, 1.8)` (host-only, peer-side) | `game.gd:1039` |
| Sit plop | `game.fx("poof", pos, 0.3)` | `game.gd:809` |
| Jumped gun | `game.fx("poof", pos, 0.5)` | `game.gd:1158` |
| Slap wobble | `game.fx("poof", pos, 0.3)` | `game.gd:951` |
| Chair refilled | `game.fx("poof", pos, 0.6)` | `game.gd:704` |
| Announcements | `game.announce(text, true)` — HUD plays announce sound | `game.gd:1110–1111` |

---

## Bots

**File:** `bot_input(pid, t)` at `game.gd:1328`.

Bots use the standard `BotBrain` skill system (`res://scripts/bot_brain.gd`, line 1225) for reaction time and impulsiveness.

### Bot behaviour by stage
| Stage | Bot behaviour | Cited |
|-------|--------------|-------|
| `music` | Walks counter-clockwise around the chair ring at `R + 1.5` (line 1236–1246). Never presses use. | `game.gd:1359–1360` |
| `hush`/`fake` | Bot0 (pid 900) is impulsive: heads for nearest free chair, presses use immediately. Others keep walking. | `game.gd:1357` |
| `sit` (in, not seated) | Goes to nearest free upright chair. Within 1.2 m: toggles use bit. No free chair: goes to nearest sitter and holds grab (bit 2) while walking away. Lets go after 2.5 s. | `game.gd:1362–1372` |
| Seated | `m = 0`. If someone is grabbing: slaps toward them (bit 4 edge). | `game.gd:1342–1346` |
| Out, `music` | 30% chance per music phase: grabs a chair, carries to fence, throws over. Otherwise wanders. | `game.gd:1378–1394` |
| Out, stop stages | Goes to nearest sitter, holds grab, walks away from chair. | `game.gd:1373–1377` |

### Chair assignment
`_bot_chair(pid)` (line 1303): spreads bots over free chairs using a closest-pairs-first greedy assignment to avoid piling up.

---

## Labs

All labs are in `_lab()` (line 1482), called from `round_tick` (line 375) when `Net.lab.begins_with("lc_")`.

### Lab list (from `META.labs`, line 48)

| Lab | Players | Purpose | Cited |
|-----|---------|---------|-------|
| `lc_sit` | 1 | Use in `music` doesn't sit; Use in `sit` does, quickly | `game.gd:1512` |
| `lc_tug` | 3 | One grab, two grabs, one slap, three slaps, quick throw, late throw | `game.gd:1545` |
| `lc_twists` | 3 | Fence throw, refill, fake stop, two dog runs, grab dog mid-drag | `game.gd:1649` |
| `lc_small` | 1 | 2-player chair-points round | `game.gd:1807` |
| `lc_round12` | 12 | 12-player elimination round (host + 11 bots) | `game.gd:1816` |
| `lc_three` | 2 | 3-player elimination (2 bots) | `game.gd:1809` |
| `lc_check` | 2 | No-rescue verdict + lost-chair sparing | `game.gd:1754` |
| `lc_overtime` | 3 | Overtime sudden-death (3 bots) | `game.gd:1811` |
| `lc_big` | 16 | 16-player lobby test (15 bots) | `game.gd:1814` |

### Lab infrastructure
- **Bot spawning:** `game.spawn("player", pos, {"peer": 910+k, "name": "Bot%d" % k})` (line 1431)
- **Stage forcing:** `_lab_force(stage)` sets `stage` and `stage_t = 999` (line 1438)
- **Input injection:** `game.inputs[pid] = _go(...)` (line 1448)
- **Lab hold:** `_lab_hold = true` freezes stage advancement for `lc_sit`, `lc_tug`, `lc_twists`, `lc_check` (line 1433)
- **Results:** `lab_report()` prints `LAB <name> {JSON}` and quits (line 1789)

### Lab.sh integration (`lab.sh` mode_of)
- `pregame_practice_rounds` → `lawn_chairs` (line 35)
- `results_card_rounds` → `lawn_chairs` (line 64)
- `round_tie|round_share|round_freeze|round_join|knock_immune` → `lawn_chairs` (line 69)

---

## Port Risks

### 1. Godot 4 snapshot-based networking (no RPC for game state)
The entire game state is carried by the **snapshot system** (`game.gd:_send_snapshot`, line 689) — entity transforms + `net_flags` — at 30 Hz. There are **no RPCs** for game logic. The radio state is encoded in `prop.net_flags >> 8` (prop.gd:253). In Unity, you will need to replicate this pattern: a custom snapshot serializer for entity transforms plus a packed flags word, sent at 30 Hz.

**Risk:** Medium. The pattern is straightforward but non-standard.

### 2. Prop `state` field via `net_flags` bit-shift
The prop entity packs `health * 100 | (state << 8)` into a single `net_flags` integer (prop.gd:253). The game uses `state` bits 8+ for radio status (0–3) and chair occupancy (0 or 1). On the client, it reads `int(_radio_cl.net_flags) >> 8` (game.gd:1136).

**Risk:** Low. Simple bit manipulation. Ensure the Unity prop class has a matching `netFlags` field.

### 3. Grip physics (spring force on player)
The grip is a custom spring: `F = (target - pos) * 60 * mass - (vel - chairVel) * 12 * mass`, capped at `GRIP_N = 370 N` (game.gd:906, 910–911). This is applied via `apply_central_force` on the **player** (not the chair). The chair receives no reaction force.

**Risk:** Medium. Jolt's `ApplyForce` on the player body must produce the same spring behaviour. The damping term `(vel - chairVel)` is frame-rate dependent; Godot's fixed timestep (60 Hz via `--fixed-fps`) makes it deterministic. In Unity, match the timestep.

### 4. Throw guard (TUG_MIN)
The throw guard uses `knocked` thresholds: if `p.knocked >= 1.2` and `now - held_since < TUG_MIN (0.8)`, the throw is cancelled (game.gd:879–888). This relies on the exact `knocked` values set by different events (throw=1.5, slap=0.8, hard hit=1.0) (design doc section 4.4).

**Risk:** Medium. The `knocked` value is a player.gd variable. In Unity, you need a similar "time since grabbed" check before allowing throw to unseat.

### 5. Biscuit dog AI (custom state machine, not Godot nav)
Biscuit is a `RigidBody3D` driven entirely by `apply_central_force` and `apply_torque` in `round_tick` (game.gd:1053). No navigation mesh. Steering: `(want - flatVel) * 6 * mass`. Turning: `angularVelocity = clamp(angle_error * 10, -12, 12)`.

**Risk:** Medium. The dog's behaviour is tightly coupled to Jolt's rigid body dynamics. The drag state applies a spring force from the chair toward a point 0.6 m behind the dog's head (game.gd:1098–1106). In Unity, the spring force and angular damping will behave differently.

### 6. Godot `Basis` and quaternion math
The game uses `Basis(Vector3.UP, yaw)` for chair rotation (line 263, 718) and `global_basis.y.dot(Vector3.UP)` for upright checks (line 277). The `atan2(-cos(a), -sin(a))` formula for chair facing (line 256) is specific to Godot's coordinate system (Y up, Z forward negative).

**Risk:** Low. Straightforward math, but verify the coordinate system mapping (Godot: Y up, Z forward; Unity: Y up, Z forward). The `atan2` formula may differ.

### 7. `game.spawn("prop", ...)` — no Godot-specific API
The spawn system (`game.spawn` at game.gd:227) is a custom wrapper that creates entities from the `KINDS` registry. The prop data dictionary (CHAIR, DOG constants) is serializable and doesn't depend on Godot nodes.

**Risk:** Low. The prop data dictionaries (`CHAIR`, `DOG`) are pure data. They map to a Unity prop class with mass, friction, parts, model path, and collision shapes.

### 8. Physics interpolation
Godot uses `PHYSICS_INTERPOLATION_MODE_ON` for all entities (game.gd:250). Puppet props use exponential interpolation (prop.gd:218–219): `global_position = lerp(_tgt_pos, 1 - exp(-18*dt))`.

**Risk:** Medium. Unity's `NetworkTransform` or custom interpolation will need to match the exponential smoothing curve for the same visual feel.

### 9. `Build.*` procedural helpers
All level geometry uses `Build.*` static methods (build.gd): `Build.box`, `Build.model`, `Build.collider`, `Build.label`, `Build.fence_wall`, `Build.surround`, `Build.board`, `Build.cyl`, `Build.hint`. These are Godot-specific node creation helpers.

**Risk:** Low. Each helper maps to a simple Unity Instantiate call. The level is fully deterministic (no `randf()` in `build_static`).

### 10. `net_flags` bit 32 for sit_pose
The design doc (jobs/lawn_chairs.md section 9) mentions an engine ask: bit 32 of `net_flags` for a sit pose animation. This is not yet implemented. If you want the sit pose in Unity, you'll need to add this.

**Risk:** Low. Optional polish.

### 11. Frame-rate dependent behaviour
The game is tested at `--fixed-fps 60` (lab.sh line 86). Several constants are tuned for 60 Hz: `K_SEAT = 60.0`, `D_SEAT = 12.0`, `TUG_MIN = 0.8`, slap timing at 0.5 s intervals (lc_tug lab). The grip spring force is applied every physics tick.

**Risk:** Medium. Unity's fixed timestep must match 60 Hz, or the tuning constants need adjustment.

### 12. Audio system
The music track `Hillbilly_Swing.ogg` is referenced in `audio/music.txt` (line 25) with metadata. The `Audio.music()` and `Audio.at()` helpers are custom Godot wrappers. The "oof" sound for Biscuit is at `res://audio/oof/` (audio.gd:1039).

**Risk:** Low. The audio files are standard `.ogg` files. Map the `Audio.*` calls to Unity's `AudioSource.PlayOneShot()` or equivalent.

---

## Constants Reference

All tuning constants are at the top of `game.gd` (lines 54–83):

| Constant | Value | Purpose |
|----------|-------|---------|
| `YARD` | 9.0 | Half-size of the fenced yard |
| `MUSIC_FIRST` | Vector2(6.0, 9.0) | Music duration before first stop (s) |
| `MUSIC_NEXT` | Vector2(4.0, 7.0) | Music duration for subsequent stops |
| `MUSIC_R3` | Vector2(3.0, 6.0) | Round 3 "Last Call" music duration |
| `MUSIC_AFTER_FAKE` | Vector2(2.0, 4.0) | Music after a fake stop |
| `HUSH` | 0.7 | Silence before SIT! (s) |
| `FAKE_LEN` | Vector2(0.9, 1.4) | Fake stop duration (s) |
| `SIT_WINDOW` | 3.15 | Sitting window duration (s) |
| `REVEAL` | 1.5 | Reveal phase duration (s) |
| `OT_REVEAL` | 0.8 | Overtime reveal duration (s) |
| `OT_MUSIC` | Vector2(0.8, 1.5) | Overtime music duration (s) |
| `SIT_R` | 1.4 | Distance to sit in a chair (m) |
| `K_SEAT` | 60.0 | Grip spring stiffness |
| `D_SEAT` | 12.0 | Grip damping coefficient |
| `GRIP_N` | 370.0 | Maximum grip force (N) |
| `UNSEAT_DIST` | 0.75 | Distance to unseat a sitter (m) |
| `HECKLER_PULL` | 0.5 | Heckler grip multiplier |
| `TUG_MIN` | 0.8 | Minimum hold time before throw unseats (s) |
| `SLAPS_TO_UNSEAT` | 3 | Slaps needed to unseat |
| `SLAP_WINDOW` | 2.5 | Slap window duration (s) |
| `FAKE_P` | [0.15, 0.30, 0.40] | Fake probability per round |
| `FAKE_MAX` | 2 | Max fakes per round |
| `DOG_SPEED` | 6.5 | Biscuit walking speed (m/s) |
| `DOG_DRAG_SPEED` | 3.2 | Biscuit dragging speed (m/s) |
| `DOG_DELAY` | Vector2(1.0, 2.0) | Dog spawn delay range (s) |
| `REFILL_MAX` | 2 | Max chairs refilled per stop |
| `LOB_LATE` | 1.5 | Last seconds of music where lobbed chairs stay |
| `POINTS_TO_WIN` | 2 | Chair-points win condition |
| `SMALL_BELOW` | 3 | Below this player count = chair-points |
| `PLAYER_STRENGTH` | 420.0 | Default player strength (N) |
| `DOGHOUSE` | Vector3(-7, 0, -7) | Doghouse position |
| `DOG_HOME` | Vector3(-7, 0, -6.1) | Dog's home position |
| `SEAT_LOCAL` | Vector3(0, 0.9, -0.24) | Sitter position relative to chair |
| `CHAIR` | dict | Chair prop definition (mass 8.0, friction 0.9) |
| `DOG` | dict | Biscuit prop definition (mass 14.0, lock_tilt) |
