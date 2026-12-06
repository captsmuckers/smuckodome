> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# DRIVEWAY HOCKEY — Port Notes

> **Source**: `games/driveway_hockey/game.gd` (1068 lines)
> **Format**: Teams, best-of-3 rounds
> **Godot version**: 4.7.2, Jolt physics backend
> **Only files in `games/driveway_hockey/`**: `game.gd`, `level.png` (vote-menu image)

---

## 1. Summary

RED vs BLUE on a suburban driveway between two houses. Each team attacks the opposite garage door (RED defends west / -x, BLUE defends east / +x). The "puck" is a big can of soup.

- **{slap}** near the can (within 1.9 m in front, or 1.0 m behind) shoots it along your aim direction at 17 m/s with a small upward hop.
- **Hold {grab}** within 1.6 m to stick-handle: the can is spring-pulled toward a spot 0.85 m in front of you and damped against your velocity.
- **Auto-pass**: if you slap toward a teammate (within 12° of your aim, 3–16 m away), the can is redirected to them at 13 m/s.
- **Goal assist**: a slap aimed at the enemy garage from within 9 m of the goal line that would cross wide (within 1.4 m of the post) is pulled inside the goal mouth.
- **First team to 3 goals** wins the round. If the clock runs out tied, 20 s of "next goal wins" overtime begins.
- **Twists**: a recycling-bin goalie patrols each garage mouth; two mirrored oil slicks (new positions each round) reduce friction; Gary from next door backs his car across the middle every 13–18 s, knocking over players who get in the way.
- **Bots**: the mode has native filler bots (listed in `Bots.NATIVE` at bots.gd:31). Filler ensures at least 2 v 2 (or 4 v 4 in the `hockey_bots` lab). A joining human takes a bot's team and the bot leaves.

---

## 2. Files

| File | Role |
|---|---|
| `games/driveway_hockey/game.gd` | Everything: META, level, rules, bots, labs (1068 lines) |
| `games/driveway_hockey/level.png` | Vote-menu screenshot (Kenney sedan model drawn over a box) |

No custom textures, sounds, or models shipped with the game. All visuals are built from `Build.*` primitives or shared Kenney models.

---

## 3. Server-Side State

### Match-level (persists across rounds)
| Variable | Type | Purpose |
|---|---|---|
| `goals` | `[int, int]` | Current round score [RED, BLUE] |
| `total_goals` | `[int, int]` | Cumulative goals this match (results screen) |
| `team_wins` | `[int, int]` | From `round_mode.team_wins` — rounds won per team |
| `goals_by` | `Dictionary` | peer_id → goals scored (results) |
| `own_goals` | `Dictionary` | peer_id → own goals (results) |
| `shots` | `Dictionary` | peer_id → shots taken (results) |
| `car_hits` | `Dictionary` | peer_id → times Gary hit them (results) |

### Round-level (reset each `setup_round`)
| Variable | Type | Purpose |
|---|---|---|
| `puck` | `Node3D` | The soup-can prop (respawned each round) |
| `bins[2]` | `Node3D[]` | Bin goalie props for each team |
| `car` | `Node3D` | Gary's car kinematic body |
| `oils[]` | `Node3D[]` | Oil slick frozen props |
| `_clock` | `float` | Elapsed time this round |
| `_pause` | `float` | Goal celebration freeze (2.0 s) |
| `_freeze_t` | `float` | Face-off freeze remaining |
| `_ot` | `bool` | Overtime active? |
| `_shot_cd[pid]` | `Dictionary` | Per-player shot cooldown remaining |
| `_last_touch` | `int` | Peer ID of last player to touch the can |
| `_shot_v` | `Vector3` | Pending shot velocity (applied next tick) |
| `_idle_t` | `float` | Time since the can was last touched (auto-reset at 7 s) |
| `_bin_down[2]` | `float[]` | How long each bin has been tipped over |
| `_oob[pid]` | `Dictionary` | Per-player out-of-driveway timer |
| `_car_state` | `String` | `"park_n" | "park_s" | "warn" | "go"` |
| `_car_t` | `float` | Timer until next car event |
| `_car_dir` | `float` | Car travel direction (-1 = south, +1 = north) |
| `_car_hit_cd[pid]` | `Dictionary` | Per-player Gary-hit cooldown |
| `crossings` | `int` | Total car crossings this match |
| `my_bots[]` | `int[]` | Peer IDs of filler bots |
| `_lab` | `Dictionary` | Lab test state |

### Constants (tuning knobs)
```
WIN_GOALS = 3
ROUND_T = 70.0 s
OT_T = 20.0 s
SHOT_R = 1.9 m, SHOT_BACK_R = 1.0 m, SHOT_V = 17 m/s, SHOT_LIFT = 0.6 m/s, SHOT_CD = 0.35 s
ASSIST_GOAL = 1.4 m, ASSIST_RANGE = 9.0 m, ASSIST_PASS_DEG = 12°
DRIB_R = 1.6 m, DRIB_K = 45.0, DRIB_D = 7.0
BIN_Z = 1.7 m patrol, BIN_W = 1.25 rad/s, BIN_X = 1.3 m
CAR_V = 7.0 m/s, CAR_EVERY = (13, 18) s, CAR_WARN = 2.5 s
OIL_R = 1.4 m, CAN_IDLE_T = 7.0 s
HX = 13.0 m (goal lines at ±13), HZ = 7.5 m (side fences), GW = 5.0 m (goal width)
```

---

## 4. Flow

### Setup (every peer)
1. `_init()` — sets `round_time = 70`, `cam_dist = 9.5`, `cam_pitch = -30`, `spawn_center = (0, 1, 0)` (line 126–131).
2. `build_static()` — builds the entire level identically on every peer (line 148–190):
   - Hard walls around (-40, -3, -40) to (40, 0, 40)
   - Grass ground plane + surrounding suburban houses
   - Concrete driveway slab tinted in team colors
   - Two houses with garage doors (goals) at ±13 m on x-axis
   - Side fences with a gap (Gary's lane, 3.8 m wide) at x = 0
   - Gary's house, driveway, and street
   - Sign boards ("GARY'S DRIVE", "LOOK BOTH WAYS")
   - Trees and traffic cones

### Server Start (server only)
1. `server_start()` — shortens round to 12 s if `Net.short_rounds`, or 999 s in labs (line 227–235).
2. `_balance()` — fills teams with filler bots to at least 2 v 2 (line 241–260).
3. `_next_round()` — inherited from `round_mode.gd:321`: spawns players, calls `setup_round(round_n)`, starts countdown.

### Round Setup (server only, each round)
`setup_round(n)` (line 348–399):
- Resets goals, overtime flag, clock, cooldowns.
- Despawns old puck/bin/oil props.
- Spawns the soup-can puck as a prop with cylinder parts, mass 1.2, friction 0.12, bounce 0.55, damping 0.35, angular damping 1.5 (line 361–365).
- Spawns two bin goalies (mass 18, friction 0.4, bounce 0.3) at each garage mouth (line 367–376).
- Spawns two mirrored oil slicks (frozen props, friction 0.02) at random positions, new each round (line 381–389).
- Reuses Gary's car kinematic body or spawns it if missing (line 390–395).
- Resets car timer to `CAR_FIRST = 14 s` (or 99999 in labs).

### Round Tick (server only)
`round_tick(dt)` (line 436–461):
1. Increments `_clock`.
2. If `_shot_v != ZERO`: applies shot velocity + spin to puck, then clears (line 440–443).
3. If `_pause > 0`: goal celebration countdown (2 s), then `_faceoff()` (line 444–448).
4. If `_freeze_t > 0`: face-off freeze — all players frozen (line 449–450).
5. Otherwise: per-player `_player_tick(p, dt)` (line 452–453), goal check `_check_goal()` (line 454), can reset check `_check_can(dt)` (line 455).
6. `_bins_tick(dt)` — bin goalie patrol AI (line 456).
7. `_car_tick(dt)` — Gary car state machine (line 457).
8. If `round_left <= dt * 1.5` and tied: enters overtime (line 458–461).

### Player Tick (server only, per player)
`_player_tick(p, dt)` (line 470–503):
- Tracks button press edge for slap (bit 4) (line 472–474).
- Out-of-driveway check: if player is beyond fences or too far down, after 3 s they respawn (line 476–486).
- If slap button pressed and can is close enough: `_shoot(p)` (line 492–495).
- If grab button held and can is close: stick-handle with spring-damper (line 497–503).

### Goal Check
`_check_goal()` (line 573–581): checks if puck is within goal mouth width and below goal height, then if it crossed the goal line into the opponent's garage.
`_goal(t)` (line 584–605): increments score, announces, plays jingle + poof, checks win condition (3 goals or overtime), starts face-off pause.

### Face-off
`_faceoff()` (line 609–619): resets puck to center, respawns all players to their spawn points, 1.0 s freeze, announces "FACE-OFF!".

### Round End
- `end_round(team_ids(winning_team))` called from `_goal()` (line 603) or `timeout_winners()` (line 464–467).
- Inherits from `round_mode.gd`: tracks `team_wins`, checks for match win (first to 2 round wins), handles sudden-death tie-break.

---

## 5. Networking

The mode has **no custom @rpc functions** in `game.gd`. All networking goes through the shared infrastructure:

| Mechanism | Direction | Reliability | Source |
|---|---|---|---|
| `game.announce(text, big)` | Server → all clients | Reliable (RPC) | `game.gd:1091–1094` |
| `game.fx(kind, pos, size)` | Server → all clients | Unreliable (RPC) | `game.gd:1044` |
| `game.inputs[pid]` | Server → all clients | Snapshot interpolation | `game.gd` snapshot system |
| `game.spawn/despawn` | Server → all clients | Reliable | `game.gd` entity spawn |
| `game.announce("BEEP BEEP!" / "HONK!")` | Server → all | Reliable (big) | `game.gd:693` (car warning) |

### Sound effects used (via `game.fx`)
| Sound | When |
|---|---|
| `"slap"` | Shot fired (line 532) |
| `"jingle"` | Goal scored (line 598) |
| `"poof"` | Goal scored + can reset (lines 599, 648) |
| `"kart_horn"` | Gary car warning, backing north (line 694) |
| `"kart_beepback"` | Gary car warning, backing south (line 694) |
| `"impact"` | Gary hits a player (line 723) |

All sounds are stock (from `scripts/audio.gd`), no custom `.ogg` files in the game folder.

### Team assignment
- `spawn_data(pid)` (line 295–312) assigns teams based on `team_plan` (server-side human-only plan from `scripts/teams.gd`), then balances by human count.
- `team_spawn_data(pid)` (inherited) adds `{"team": t, "hat": TEAM_COLORS[t]}`.

---

## 6. Physics and Entities

### Puck (soup can)
- Spawned as `game.spawn("prop", ...)` with 3 cylinder parts (line 361–365):
  - Main body: radius 0.36, height 0.5, mass 1.2
  - Rim: radius 0.37, height 0.225, no collision
  - Top cap: radius 0.31, height 0.02, no collision
- Properties: `friction=0.12`, `bounce=0.55`, `damp=0.35`, `adamp=1.5`, `nograb=true`, `lock_tilt=true`
- Shot: sets `linear_velocity` directly + `angular_velocity = (0, 12, 0)` (line 441–443)
- Dribble: `apply_central_force((err * 45.0 - rv * 7.0) * mass)` (line 502)

### Bin Goalies
- Spawned as `game.spawn("prop", ...)` with 4 parts (line 370–375):
  - Cylinder body (green), colored rim, two white cross-bars
  - Mass 18.0, friction 0.4, bounce 0.3, angular damp 0.5
- Patrol: sinusoidal movement along z-axis, drifting toward puck's z-side (line 660–661)
- Wobble: torque applied to lean side-to-side while moving (line 677–679)
- Falls: if `global_basis.y.y < 0.45` (tipped over), waits 2.5 s then resets (line 666–671)

### Gary's Car
- Spawned as `game.spawn("kinematic", ...)` with 2 box parts (line 391–393):
  - Main body: 1.9 × 0.75 × 4.2
  - Cabin: 1.7 × 0.6 × 2.2
- State machine: `park_n → warn → go → park_s → park_n` (line 688–706)
- Warn phase: 2.5 s countdown, announces "BEEP BEEP!" or "HONK!"
- Go phase: moves at 7 m/s along z-axis
- Hit detection: axis-aligned box overlap with players, applies impulse + knock (line 709–724)
- Client-side: draws a Kenney `car/sedan` model over the boxes (line 767–785)

### Oil Slicks
- Two frozen props (no movement), radius 1.4 m, placed at random positions mirrored across center (line 382–389)
- Friction 0.02, `frozen=true`, `nograb=true`
- New random positions each round

### Level Geometry
- Side fences: `Build.fence_wall` + `Build.collider` at z = ±(HZ + 0.1) (line 171–172)
- Gary's lane gap: 3.8 m wide at x = 0 (line 79)
- Hidden wall behind fences to keep the can in play (line 166)
- Goal crease: cylinder at each goal line (line 158)
- Goal line: white box at ±HX (line 159)
- Hard walls: 80 m × 1 m × 80 m box around everything (line 149–151)

---

## 7. Player Input

| Input | Button Bit | Usage |
|---|---|---|
| `{move}` | — | Movement via `game.inputs[pid].m` |
| `{aim}` | — | Aim direction via `game.inputs[pid].a` |
| `{slap}` | bit 4 | Shot when can is within SHOT_R (line 492–495) |
| `{grab}` | bit 2 | Stick-handle when can is within DRIB_R (line 497–503) |
| `{sprint}` | bit 16 | Set via `game.inputs[pid].b & 16` (line 849) |

Shot detection uses edge detection: `pressed := b & ~_prev_b[pid]` (line 473). Shot cooldown per player stored in `_shot_cd` (line 475).

---

## 8. Visuals / Audio

### Visuals
- **All built in code** via `Build.*` helpers — no custom meshes or textures.
- Team-tinted driveway halves (lerp between team color and concrete gray) (line 157).
- Colored goal-line boxes and goal creases (lines 158–159).
- Colored garage back walls ("shoot in here" indicator) (line 213).
- Yellow lane stripes across the driveway (line 176).
- Gary's house: box + roof + window (lines 182–184).
- Kenney models: `suburban/tree-large`, `suburban/tree-small`, `car/cone` (lines 187–189).
- Sign boards: "GARY'S DRIVE" and "LOOK BOTH WAYS" (lines 185–186).
- Client-side: Kenney `car/sedan` model drawn over Gary's car boxes (line 778).

### Audio
All via `game.fx()` — stock sounds:
- `"slap"` — shot fired (line 532)
- `"jingle"` — goal scored (line 598)
- `"poof"` — goal scored + can reset (lines 599, 648)
- `"kart_horn"` / `"kart_beepback"` — Gary car warning (line 694)
- `"impact"` — Gary hits player (line 723)

### Announcements
- `"GOAL! <TEAM> <score>"` — big announcement on goal (line 588, 592, 595)
- `"OWN GOAL by <name>!"` — own goal (line 595)
- `"FACE-OFF!"` — after goal celebration (line 619)
- `"TIED! NEXT GOAL WINS"` — overtime entry (line 461)
- `"BEEP BEEP!"` / `"HONK!"` — Gary car warning (line 693)
- `"Gary backed into <name>"` / `"Gary ran over <name>"` — car hit (line 724)
- `"OUT!"` — can out of bounds (line 647)

### HUD
- `hud()` — overrides parent to show "Rounds: RED X BLUE" (line 730–736)
- `round_lines()` — shows current goal score + "NEXT GOAL WINS" in overtime (line 739–744)
- `prompt_for(p)` — shows "{slap} SHOOT    {grab} keep (hold)" when near the can (line 747–763)
- `extra_results()` — goals, sniper, wrong garage, Gary's speed bump awards (line 788–793)

### Music
- META declares `"music": "sporty"` (line 25) — matches Teams format default.

---

## 9. Bots

### Filler bots (native)
- Listed in `Bots.NATIVE` at bots.gd:31 — the mode manages its own filler, not the generic system.
- `_balance()` (line 241–260): runs at start and every 0.5 s. Ensures at least 2 v 2 (4 v 4 in `hockey_bots` lab). Keeps teams even by removing excess bots from the larger team.
- `_add_bot(t)` (line 270–281): spawns a bot with a name from `BOT_NAMES` array (line 85), assigns to team, gives initial "ready" input.
- `_remove_bot(pid)` (line 284–291): despawns the bot body, removes from teams and my_bots lists.
- A joining human takes a bot's team (the bot then leaves) (line 294–312).

### Bot AI — `bot_input(pid, t)` (line 814–860)
- Determines role by distance to puck: closest 1–2 players chase, team member nearest own garage keeps goal, others wait up field.
- Chasers: position behind the puck (goal side), then slap when close.
- Goalkeeper: positions between puck and own goal.
- Supporters: move to a lateral lane relative to the puck.
- Gary dodge: if car is moving and player is in Gary's lane within 6 m, dodge sideways.
- Returns `{"m": Vector2, "a": Vector3, "b": buttons}`.

---

## 10. Labs

### META.labs (line 41)
```
"labs": ["hockey_shot", "hockey_goal", "hockey_bots", "hockey_rules"]
```

### hockey_shot (line 889–939)
Tests slap accuracy and stick-handling:
1. Host stands at each of 4 aim directions with the can in front, taps slap. Verifies can flies along aim (within 10°) and travels far enough.
2. Verifies a can 2.5 m behind the host does NOT move when slapped.
3. Tests stick-handling: hold grab while walking forward; can must stay within DRIB_R (1.6 m) of the player.

### hockey_goal (line 945–991)
Tests goal scoring:
1. Step 0: puck slides into BLUE garage → scores for RED.
2. Step 1: puck slides into RED garage → own goal, scores for BLUE.
3. Step 2: at 1-0 RED, a close slap into BLUE scores → 2-0 RED.
4. Step 3: at 2-1 RED, another RED goal ends the round.

### hockey_bots (line 424–433)
4 v 4 full match with filler bots. On round finish, reports: rounds played, team wins, total goals, total shots, car crossings, player count, winner.

### hockey_rules (line 998–1067)
Tests specific rules:
1. Step 0: holding grab into a player drops the player's grab (players can't be grabbed).
2. Step 1: goal assist pulls a near-wide shot (6 m) but not a far shot (12 m) — verifies ASSIST_RANGE.
3. Step 2: after a goal, face-off freeze holds players for FACEOFF_FREEZE (1.0 s), then they move.
4. Step 3: verifies `spawn_data()` follows `team_plan` and the how-to-play card shows WIN_GOALS.

### team_id_driveway_hockey (lab.sh:84)
Tests team identity in this mode (which team a player is assigned to).

---

## 11. Port Risks

### Jolt-specific physics
- **Puck shot behavior**: `linear_velocity` is set directly each tick during the shot window (line 440–443), then cleared. In Unity's PhysX this would need an equivalent "set velocity for N ticks" pattern, as PhysX may interpolate differently.
- **Bin goalie torque**: applies torque to create a wobble lean (`apply_torque` with cross product of up vector and a lean direction) (line 679). The specific values (40.0, 4.0, 0.15 scale) are tuned for Jolt's mass/torque relationship. Unity will need retuning.
- **Dribble spring-damper**: `apply_central_force((err * DRIB_K - rv * DRIB_D) * mass)` (line 502). The spring constant (45.0) and damping (7.0) are tuned for Jolt's integration. Verify the can stays "stuck" to the player's feet without jittering.
- **Oil slick frozen props**: `frozen=true` on spawned props (line 387). In Unity, these would need `isKinematic=true` or a custom kinematic controller.

### Godot-specific APIs used
- `Build.*` helpers (line 148–190): all level geometry is built via custom `Build` class. Every `Build.box`, `Build.cyl`, `Build.model`, `Build.board`, `Build.collider` call needs a Unity equivalent.
- `game.spawn("prop", ...)` / `game.spawn("kinematic", ...)`: custom entity factory with part-based geometry + physics properties. The `"parts"` array (shape, radius/size, color, offset, collision flag) is game.gd-level API.
- `game.fx()` and `game.announce()`: shared game-layer audio/announcement system.
- `game.entities` dictionary: game.gd manages entity registry by eid.
- `game.players_by_peer`: peer-to-entity mapping in game.gd.
- `game.inputs[pid] = {"m": ..., "a": ..., "b": ...}`: input dict format is game.gd-level contract.
- `game.announce(text, big)`: sends to all clients via RPC (line 1094).
- `_process(_dt)` on the mode node (line 767): client-side only (checked via `Net.dedicated`) — finds and replaces Gary's car boxes with a Kenney sedan model. Uses `BoxMesh` type check (line 776).
- `game.get_tree().quit()` in labs (line 660, 703): Godot scene tree quit.
- `OS.has_environment("HOCKEY_LOG")` (line 796): Godot OS API for debug logging.

### Collision layers / masks
- The side fences use `Build.fence_wall` (visible) + `Build.collider` (invisible, thicker, behind) (line 171–172). The hard wall at `wall_in` uses layer 2 (balls, pies, junk pass through) (mode.gd:199). This layer distinction matters for the can vs player separation.

### Camera
- `cam_dist = 9.5`, `cam_pitch = -30` (line 129–130): orbit camera parameters set in `_init()`.
- `home_dir(team, from)` (line 330–331): turns the camera toward the goal you attack. Returns `Vector3(-side(team) * HX, 0, 0) - from`.
- `shot_cam = "0,17,15,0,0,0.5"` (line 40): camera for the vote-menu screenshot.

### Team identity
- `side(t)` static function (line 135–136): returns -1 for RED (team 0), +1 for BLUE (team 1). Used throughout for goal-line, garage, and spawn calculations.
- `TEAM_COLORS` and `TEAM_NAMES` are shared constants from `mode.gd:68–69`.

### Procedural elements
- Oil slick positions are randomized each round with `randf_range()` (line 382–383). Not deterministic across peers, but both sides see the same mirrored layout (k = ±1).
- Car crossing interval: `randf_range(CAR_EVERY.x, CAR_EVERY.y)` = random between 13 and 18 seconds (line 706).

### Unfinished items (from game.gd header, line 18–19)
- Sounds are stock (no custom `.ogg`).
- The car is a box body with a Kenney sedan drawn over it (client-side only), and its look was only checked in screenshots.
- No painted words or arrows on the rink surface (line 164–165): team direction is communicated via camera turn + colored garage back walls.
