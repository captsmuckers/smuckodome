> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-06. Names were checked against the code; about 1 in 4 file:line citations is off. Verify before relying on a detail.

# Yard Sale (`yard_sale`) - Unity Port Notes

## Summary

**Yard Sale** is a free-for-all mini-game for 2-16 players. Price-tagged junk items sit on four tables at the corners of a fenced yard. Each player gets a coloured picnic blanket (scoring zone) placed on a ring around the arena. Players **grab** items and **drop** them onto their own blanket to bank the item's value. The player with the most total value on their blanket when the 60-second round timer expires wins the round. Best of 3 rounds wins the match.

**Core loop:** Grab item from table → carry it to your blanket → drop it on it → bank the value. Steal items off other players' blankets by running over them. Snatch items from opponents' hands. Manage carried weight (heavier items slow you down).

**Win condition:** Most value banked on your blanket at round end (best of 3). Tie-break: overtime (sudden-death on the next item banked), then total match banked value, then distance to pedestal.

**Design doc:** `jobs/yard_sale.md`

---

## Files

| File | Role |
|------|------|
| `games/yard_sale/game.gd` | All game logic: 1318 lines. Extends `round_mode.gd`. Defines item kinds, event timings, blanket placement, banking, stealing, snatching, Bargain Barb AI, overtime, bots, and 6 lab tests. |
| `games/yard_sale/level.png` | Static screenshot for the game card (not a level file; the level is built in code). |
| `games/yard_sale/game.gd.uid` | Godot unique ID for the script. |

The game is self-contained in a single file. All arena geometry, items, blankets, and events are procedural.

---

## State (server-side variables)

### Per-round state (`game.gd`)

| Variable | Type | Description |
|----------|------|-------------|
| `items` | `Array` (Node3D) | Active item props in play (server). Each has `data.kind`, `data.value`, `data.mass`, `data.health`, `data.fragility`. |
| `blankets` | `Dictionary` (pid -> Vector3) | Peer ID to blanket centre position this round. |
| `_blanket_props` | `Array` (Node3D) | The blanket prop instances. |
| `stash` | `Dictionary` (pid -> int) | **Live** dollar value currently on each player's blanket (recalculated every `round_tick`). |
| `_clock` | `float` | Elapsed time in the round (seconds). |
| `_restock_t` | `float` | Timer until next table restock (resets to `RESTOCK_EVERY = 5.0`). |
| `_ev` | `Dictionary` | Event trigger times for this round: `barb`, `half`, `flamingo`, `rain` (fractions of `round_time`). |
| `_ev_done` | `Dictionary` (StringName) | Which events have fired this round. |
| `half_kind` | `String` | The item kind currently at half price (set by `_half_price` event). |
| `rain_t` | `float` | Seconds of rain remaining (>0 while raining). |
| `_rain_warn` | `float` | Rain warning countdown. |
| `_rain_fx` | `float` | Rain splash effect cooldown. |
| `barb` | `Node3D` (prop) | Bargain Barb NPC prop, or `null`. |
| `_barb_tgt` | `Node3D` | Barb's current target item. |
| `_barb_buy` | `float` | Barb's buy progress timer. |
| `_barb_rest` | `float` | Barb's rest timer between purchases. |
| `_barb_state` | `String` | `"away"`, `"shop"`. |
| `_barb_last` | `Vector3` | Barb's last known position (for stuck detection). |
| `_barb_moved` | `float` | Clock when Barb last moved. |
| `_barb_skip` | `bool` | Barb skip flag (used when Barb gives up on a target). |
| `stolen` | `Dictionary` (pid -> float) | Total $ banked that came off someone else's blanket. |
| `snatches` | `Dictionary` (pid -> int) | Count of items snatched from hands. |
| `best_haul` | `Dictionary` (pid -> int) | Best single-round stash per player (match awards). |
| `broken` | `Dictionary` (pid -> float) | Total $ of junk broken by each player. |
| `match_banked` | `Dictionary` (pid -> int) | Cumulative value banked across all rounds (tie-breaker). |
| `_bot` | `Dictionary` (pid -> Dictionary) | Bot memory per peer: `tgt`, `think`, `since`, `steal`. |
| `my_bots` | `Array` (int) | Peer IDs of bots spawned by this game. |
| `_round_winners` | `Array` (int) | Number of winners per round (for tie detection). |
| `_banked_total` | `int` | Total value banked across the match (for lab assertions). |
| `_blanket_of` | `Dictionary` (pid -> Node3D) | Peer ID to blanket prop node. |
| `_ot_rounds` | `int` | Overtime round counter. |
| `_ended_in_ot` | `bool` | Whether the previous round ended in overtime. |
| `_ot_len` | `float` | Length of the overtime phase. |

### Inherited from `round_mode.gd`

| Variable | Type | Description |
|----------|------|-------------|
| `round_time` | `float` | Set to `ROUND_T = 60.0` in `_init`. |
| `round_n` | `int` | Current round number (1-3). |
| `round_left` | `float` | Seconds remaining in the round. |
| `round_points` | `Dictionary` (pid -> float) | Points this round; synced to `stash[pid]` in `_bank_tick`. |
| `round_wins` | `Dictionary` (pid -> int) | Rounds won per player. |
| `phase` | `String` | `"countdown"`, `"play"`, `"post"`, `"done"`. |
| `overtime` | `bool` | Whether overtime is active. |
| `_ot_tied` | `Array` (int) | Players tied at round end. |

---

## Flow

### Setup (`_init` + `server_start`)

1. `_init()` (line 140): Sets `round_time = 60.0`, `cam_dist = 11.0`, `cam_pitch = -38.0`, `spawn_center = (0, 1, 5)`, `kill_y = -6.0`.
2. `server_start()` (inherited from `round_mode.gd:298`): Calls `_next_round()` which increments `round_n`, calls `setup_round(round_n)`.

### `setup_round(n)` (line 187)

1. Spawns lab bots if `Net.lab` matches a lab ID and `my_bots` is empty (lines 188-198).
2. Despawns all previous items and blanket props (lines 199-215).
3. Resets all state: `blankets`, `stash`, `half_kind`, `rain_t`, `_clock`, `_restock_t`, `_ev_done`.
4. Computes event times as fractions of `round_time`: `barb` at 15%, `half` at random 30-50%, `flamingo` at 55%, `rain` at random 64-72% (line 223).
5. Places one blanket per player on a ring (`RING_R = 9.0`) using `_give_blanket()` (lines 226-232). Blankets are placed in player colour.
6. If not a unit lab, calls `_restock(99)` to fill all table slots (line 236).
7. For unit labs (`ys_bank`, `ys_steal`, `ys_check`): sets `round_time = 999.0` (line 234).

### `server_tick(dt)` (line 520)

1. Drives bot inputs via `bot_input()` (lines 526-533).
2. Calls `super.server_tick(dt)` which handles the round machine (countdown -> play -> post -> done).
3. In `phase == "play"`, calls `round_tick(dt)` (from `round_mode.gd:414`).

### `round_tick(dt)` (line 543)

Every physics tick during play:
1. Increments `_clock` (line 544).
2. `_cleanup_items()` - removes dead/invalid items (line 545).
3. `_snatch_tick()` - resolves multi-grab conflicts (line 546).
4. `_drag_tick()` - applies weight-based drag on carriers (line 547).
5. `_bank_tick()` - recalculates live banking values (line 548).
6. `_bounds_tick()` - kills out-of-bounds items, respawns out-of-bounds players (line 549).
7. If not unit lab: `_events_tick(dt)` fires timed events (line 553).
8. `_barb_tick(dt)` updates Bargain Barb AI (line 554).
9. Restock timer decrements; when exhausted, restocks `1 + everyone().size()/2` items (lines 555-558).
10. If overtime: `_overtime_check()` (line 560).

### Round / Match End

**Round end:** `end_round(winners)` (inherited `round_mode.gd:193`) records round wins, sets phase to `"post"`, and after 3 seconds either starts the next round or ends the match.

**Timeout:** `_timeout()` (inherited `round_mode.gd:438`) calls `timeout_winners()`. If FFA with 2+ winners, triggers overtime (line 445) or `overtime_pick()` (line 450).

**Overtime:** `overtime_begin()` (line 670) spawns a Golden Flamingo on the pedestal, restocks all tables, announces "NEXT SALE WINS". `_overtime_check()` (line 684) checks if any tied player pulls ahead - if so, ends the round immediately.

**Match end:** `is_over()` (line 1289) checks if the match is decided. For labs (`ys_match`, `ys_big`), reports lab results including `rounds`, `winners`, `round_winners`, `banked_total`, `stolen`, `snatches`, `barb_bought`, `halved`, `rains`, `soaked`, `players`, `round_wins`, `match_banked`, `overtimes`.

---

## Networking

**No @rpc functions are defined in `yard_sale/game.gd` itself.** All networking is handled by the base infrastructure:

### `game.gd` RPCs used (inherited by all modes)

| RPC | Direction | Reliability | What it carries | File:Line |
|-----|-----------|-------------|-----------------|-----------|
| `_c_load_mode(id)` | Server -> all | Reliable | Mode ID string | `game.gd:201` |
| `_c_spawn(id, kind, xf, data)` | Server -> all | Reliable | Entity ID, kind, Transform3D, data Dictionary | `game.gd:237` |
| `_c_despawn(id)` | Server -> all | Reliable | Entity ID | `game.gd:276` |
| `_s_input(m, r, aim, b)` | Client -> server | Unreliable ordered | Move dir, raw stick, aim, button bits | `game.gd:661` |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | Client -> server | Unreliable ordered | Same + camera origin + press counters | `game.gd:668` |
| `_c_snap(ids, f, fl)` | Server -> all | Unreliable ordered | Packed entity IDs, position/quat floats, flags | `game.gd:752` |
| `_c_fx(kind, pos, size)` | Server -> all | Unreliable | FX type, position, size | `game.gd:1051` |
| `_c_sfx(event, pos, size, pitch, ui)` | Server -> all | Unreliable | Sound event, position, size, pitch, UI flag | `game.gd:1073` |
| `_c_announce(text, big)` | Server -> all | Reliable | Announcer text, big flag | `game.gd:1097` |
| `_c_hud(h)` | Server -> all | Unreliable ordered | HUD dictionary (title, timer, lines, center) | `game.gd:1148` |

### Prop state sync

Props (including items and blankets) sync via:
- `prop.net_apply(p, q, fl)` (line 207): Sets target position, rotation, and flags (`health * 100 | state << 8`).
- `game.gd:689-728` `_send_snapshot()`: Sends entity transforms at 30 Hz in chunks of 32 entities. Skips unchanged entities; full refresh every 30 ticks.
- `prop._update_visual()` (line 354): On client, lerps to target transform, updates health-based colour, price tag text, status text.

### Item value sync

Item values are **not** individually synced. Clients learn a prop's value only when it spawns (via `data.value` in the spawn Dictionary). Repricing (`_reprice`, line 450) despawns and respawns the prop with the new value, so clients get the new value on the next spawn.

### Banking sync

Banking is **client-authoritative visual** with server reconciliation:
- Each client independently calculates what's on each blanket in `_bank_tick()` (line 594).
- `round_points[pid]` is set to `tot[pid]` (line 642), which the HUD displays.
- The server's `round_points` dict is the authoritative source used for `timeout_winners()`.

---

## Physics and Entities

### Physics engine

**Jolt (via Godot 4.7.2's built-in Jolt physics).** All game objects are `RigidBody3D` (prop.gd extends it). The server is the physics authority; clients interpolate.

### Arena geometry (`build_static()`, line 150)

| Element | Type | Position/Size | Physics |
|---------|------|---------------|---------|
| Hard walls (`wall_in`) | Static | `(-HALF-4, -3, -HALF-4)` to `(HALF+4, 0, HALF+4)` = 26x6x26 | Nobody leaves the map |
| Ground plane (`Build.box`) | Static | `(HALF*2+8, 1, HALF*2+8)` at `(0, -0.5, 0)` | GRASS material |
| Surround fence (`Build.surround`) | Static | `(HALF+1, HALF+1)` box, 11 segments, "nwe" pattern | Collision |
| Inner fence walls (`Build.fence_wall`) | Static | 4 walls at `HALF*2` width, `1.2` height, offset `s*HALF` | Collision |
| 4 tables (`Build.model` or `Build.box`) | Static | `TABLE_SIZE = (2.4, 0.8, 0.9)` at `TABLES` corners | Collider at `tp + (0, TABLE_SIZE.y*0.5, 0)` |
| Pedestal (`Build.cyl`) | Static | Radius `0.45`, height `PED_H = 0.7`, at `PEDESTAL = (0,0,0)` | Collision |
| Pedestal base (`Build.cyl`) | Static | Radius `0.55`, height `0.08`, at `PEDESTAL + (0, 0.04, 0)` | Red, no collision |
| 3 sign boards (`Build.board`) | Static | "YARD SALE", "EVERYTHING MUST GO", "NO REFUNDS" | Visual only |
| Signpost (`Build.model`) | Static | `CORNER + (0.6, 0, 0.6)` = `(3.7, 1.4, 3.7)` | Visual only |
| Cardboard boxes (`Build.model`) | Static | 6 boxes on inner ring at `(HALF-0.8)` radius | Visual only |

### Item kinds (`KINDS` constant, line 84)

| Kind | Name | Value | Mass | Fragility | Restock weight |
|------|------|-------|------|-----------|----------------|
| `radio` | Radio | 15 | 3.0 | 0.6 | 3 |
| `plant` | Potted plant | 10 | 3.0 | 1.0 | 2 |
| `gnome` | Gnome | 20 | 8.0 | 0.0 | 3 |
| `lamp` | Lamp | 30 | 6.0 | 0.8 | 3 |
| `guitar` | Guitar | 40 | 5.0 | 0.6 | 2 |
| `speaker` | Speaker | 35 | 10.0 | 0.5 | 2 |
| `tv` | TV | 90 | 18.0 | 0.5 | 2 |
| `balloon` | Helium balloon | 5 | 0.5 | 0.0 | 1 |
| `flamingo` | Golden Flamingo | 120 | 14.0 | 0.0 | 0 |

Each kind has a `model` key (e.g. `"furniture/radio"`) and `parts` array (primitive shapes with shapes, sizes, colors, offsets) used for both mesh and collision.

### Blanket properties (line 246)

- Spawned as `prop` with `frozen: true`, `nograb: true`, `fragility: 0.0`.
- Shape: cylinder, radius `BL_R = 1.3`, height `0.02`.
- Colored to match the player.
- **No collider** - nobody trips on its edge. Items simply stop when their velocity drops below `SETTLE_V = 3.0`.
- Status label: `"{name}'s blanket"`.

### Item physics (prop.gd)

- Extends `RigidBody3D`.
- Mass set from `data.mass` (line 116).
- `linear_damp` from `data.damp` (default 0.05), `angular_damp` from `data.adamp` (default 0.4).
- Physics material: friction from `data.friction` (default 0.7), bounce from `data.bounce` (default 0.05).
- Health-based damage: `dv > BREAK_DV + (2.0 if grabbers > 0)` triggers health loss (line 238).
- Shatters at health 0: spawns 5 debris pieces with 6s lifetime (line 284).
- Price tag label: `"{name}\n${value*health}"` (line 368).

### Grab mechanics (in player.gd, used by yard_sale)

- Grab button (`b & 2`) on an item calls `player._grab(target)` (line 594: `b = 2` for grab in bot_input).
- The grab target is stored in `player.grab_target` and `player.grab_time`.
- Two hands on one item: `_snatch_tick()` (line 564) resolves by keeping the newest grabber and releasing the older ones.
- `SNATCH_CD = 1.0` seconds re-grab cooldown (line 64).
- Carried weight drag: `k = clampf((mass - 4.0) * DRAG_PER_KG, 0, DRAG_MAX)` applied as central force opposing horizontal velocity (line 588).

### Joint system

The game uses Godot's `Generic6DOFJoint3D` for duct tape (in `game.gd:895-917`). Not directly used by yard_sale but available if needed. Tape is server-only.

### Collision layers

Not explicitly configured per-mode in yard_sale. Uses default Godot/Jolt layer setup. Items on tables are at `y > 0.6` (checked by `_on_table`, line 883).

---

## Player Input

The game uses the standard SmuckoDome input system (see `game.gd:583-630`):

| Button | Bit | Action | Yard Sale usage |
|--------|-----|--------|-----------------|
| `b & 1` | 1 | Jump | Standard |
| `b & 2` | 2 | Grab | **Primary mechanic** - grab items, drop on blanket |
| `b & 4` | 4 | Slap | **Primary mechanic** - knock carriers, raid blankets |
| `b & 8` | 8 | Use | Not used |
| `b & 16` | 16 | Sprint | Standard |
| `b & 32` | 32 | Brake | Not used |
| `b & 64` | 64 | Rotate | Not used |
| `b & 128` | 128 | Reload | Not used |
| `b & 256` | 512 | Crouch | Not used |

Move direction (`m`) is camera-relative (see `game.gd:608-610` `rig.to_world(r)`).

---

## Visuals / Audio

### Visual elements

| Element | Implementation |
|---------|---------------|
| Arena walls, ground, fences | `Build.box`, `Build.surround`, `Build.fence_wall` (primitive geometry) |
| Tables | Kenney `furniture/table` model (if `Build.Models.exists`) or `Build.box` fallback |
| Pedestal | `Build.cyl` (primitive cylinder) |
| Sign boards | `Build.board` (3D text labels) |
| Signpost | Kenney `survival/signpost` model |
| Cardboard boxes | Kenney `furniture/cardboardBoxOpen` model (6 placed on inner ring) |
| Blankets | Cylinder primitive, player-coloured, frozen prop |
| Items | Kenney furniture models (`furniture/radio`, `furniture/pottedPlant`, `furniture/lampRoundFloor`, `furniture/speaker`, `furniture/televisionVintage`) or primitive `parts` arrays (gnome, guitar, balloon, flamingo) |
| Price tags | `Label3D` on each value-bearing item, `fixed_size = true`, `pixel_size = 0.0009`, fade at 10.5m |
| Status labels | `Label3D` on items with status arrays (e.g. Barb's "SHOPPING" states) |
| Blanket labels | Floating text `"{name}'s blanket"` above each blanket |
| HUD | Inherited from `round_mode.gd:588` - round number, timer, score line (top 3 stash values) |
| Announcements | `game.announce()` text banner (HALF PRICE, GOLDEN FLAMINGO, RAIN, etc.) |
| Rain visual | Splash particle effects (`game.fx("splash", ...)`) at random positions on the ground (line 772). No rain particles, no darker sky. |

### Audio / Sound effects

| Event | SFX call | File:Line |
|-------|----------|-----------|
| Banked item (cash register) | `game.sfx("cash", pos, clampf(0.5 + worth/200, 0.5, 1.0))` | `game.gd:625` |
| Stolen from blanket | `game.sfx("steal", pos, 0.8)` | `game.gd:623` |
| Snatch (two grabbers) | `game.fx("slap", pos, 0.4)` | `game.gd:579` |
| Golden Flamingo appears | `game.fx("poof", pos, 1.2)` | `game.gd:754` |
| Barb buys item | `game.fx("jingle", pos, 0.6)` | `game.gd:872` |
| Rain splash | `game.fx("splash", pos, 0.35)` | `game.gd:772` |
| Health-based voice (balloon) | `voice_fx()` returns `"helium"` if holding balloon | `game.gd:481-488` |

---

## Bots

### Bot system

Bots are driven by `bot_input(pid, t)` (line 941). They are full `player` entities with the mode's `bot_input()` providing their input each tick (line 528).

### Bot AI (`bot_input`, line 941)

Each bot has per-peer memory (`_bot[pid]`) with:
- `tgt`: Current target item (Node3D)
- `think`: Next decision time
- `since`: Time since last target change
- `steal`: Personal steal propensity (0.2-1.0, deterministic from pid)

**Decision flow:**
1. **If carrying an item:** Check if over the blanket (distance < 0.7). If yes, drop. Otherwise, move toward blanket home position with `_steer()` obstacle avoidance. Button = 2 (grab held).
2. **End of round (< 7s left) with banked value:** If steal propensity < 0.5, go home and guard the pile.
3. **Pick a target:** `_bot_pick(p, steal)` scores all items by `worth(item) * steal_factor / ((distance + 4) * (1 + mass * 0.03))`. Higher value and closer = higher score. If item is held by someone, applies steal factor (0.6). If item is banked on someone's blanket, applies 0.8 factor.
4. **Approach target:** If within 1.4m, hold grab (b=2). If a carrier is within 1.2m, may slap (b=4) with probability based on `fmod(t*2.3+pid, 1.0) < 0.3`.
5. **Target timeout:** If staring at one item for > 6s, pick a random item.

### Obstacle avoidance (`_steer`, line 1009)

Simple box-based push: for each table and the pedestal, if the bot is inside the box's XZ footprint, projects movement direction onto the box edge and slides along it. Tangential direction chosen based on target position.

### Bot spawning (`_spawn_my_bots`, line 1064)

- Peer IDs: `940 + k` (k = 0-based index).
- Names from `BOT_NAMES` array (15 names: "Haggler", "Bargain", "Coupon", etc.).
- Colors: `Color.from_hsv(fmod(k*0.13+0.05, 1.0), 0.65, 0.95)`.
- Spawn positions: `(k, 1.0, 5.0)`.

### Bot counts per lab

| Lab | Bot count | Notes |
|-----|-----------|-------|
| `ys_match` | 7 | Full smoke test with 8 total (1 real + 7 bots) |
| `ys_steal` | 1 | Tests guarded blanket + raiding + snatching |
| `ys_check` | 14 | Tests blanket ring placement + leaver handling |
| `ys_overtime` | 2 | Tests overtime tie-break |
| `ys_big` | 15 | Tests 16-player capacity |

---

## Labs (lab scenarios)

### Lab IDs and their purpose

| Lab ID | Description | Key assertions |
|--------|-------------|----------------|
| `ys_bank` | Carry a TV, walk with it, drop on blanket | `speed_empty` vs `speed_tv` ratio < 0.6; `banked == tv_worth` |
| `ys_steal` | Guarded blanket can't be raided; unguarded can; snatching works | `guard_held` = true; value moves from bot to host on raid; `snatched` = true |
| `ys_check` | Blanket ring placement, Barb buys TV not flamingo, leaver handling | `late_spot_gap >= BL_GAP`; `barb_wants_flamingo == false`; `barb_wants_tv == true`; leaver's blanket removed; items freed |
| `ys_match` | Full match with 8 bots | `match_winners().size() == 1`; `_banked_total >= 100`; `_halved > 0`; `_rains >= round_n` |
| `ys_overtime` | 3s round with no banked items | `_ot_rounds >= 1`; `_last_winners.size() == 1`; `_ended_in_ot == true` |
| `ys_big` | 16 players (lobby cap) | `players == 16`; match ends with one winner; no crashes from 16 bots |

### Lab execution

- Unit labs (`ys_bank`, `ys_steal`, `ys_check`): Set `round_time = 999.0` in `setup_round`. State machine in `_lab_tick()` / `_lab_bank()` / `_lab_steal()` / `_lab_check()` with phases. 60s timeout.
- Match labs (`ys_match`, `ys_big`, `ys_overtime`): Full rounds with bot-driven play. Results checked in `is_over()` (line 1289) or `_overtime_check()` (line 535).

---

## Port Risks

### 1. Godot-specific APIs used

- **`RigidBody3D` physics** (prop.gd:1): Yard sale items are full rigid bodies with Jolt integration. Unity's PhysX/Jolt port will need equivalent rigid body behavior.
- **`PhysicsRayQueryParameters3D`**: Used in prop.gd:447 (hose stream) and game.gd:1023 (tape load). Unity equivalent: `Physics.Raycast`.
- **`Generic6DOFJoint3D`**: Used for duct tape (game.gd:895). Not used by yard_sale currently but available. Unity equivalent: `ConfigurableJoint`.
- **`Basis` / `Quaternion`**: Extensive use of Godot's rotation types (game.gd:386, 459, 864). Unity uses `Quaternion` and `Matrix4x4`.
- **`get_meta()` / `set_meta()`**: Godot's entity metadata system (game.gd:599, 637, etc.). Unity needs an equivalent component or dictionary lookup.
- **`build_static()` uses `Build.` helper class**: `Build.box`, `Build.cyl`, `Build.surround`, `Build.fence_wall`, `Build.model`, `Build.collider`, `Build.board`, `Build.label`, `Build.fade_near`, `Build.add_parts`, `Build.parts_radius`. All Godot-specific geometry creation.
- **`Build.Models.exists()` / `Build.model()`**: Godot model loading (line 157, 160). Unity needs its own asset loading system.
- **`PhysicsMaterialOverride`**: Set on props (prop.gd:121-124). Unity: `PhysicMaterial`.
- **`contact_monitor` / `max_contacts_reported` / `body_entered`**: Godot physics signals (prop.gd:136-138). Unity: `OnCollisionEnter`.
- **`axis_lock_angular_x` / `axis_lock_angular_z`**: Godot rigid body axis locking (prop.gd:128-129). Unity: `ConfigurableJoint` angular motion.
- **`freeze_mode = FREEZE_MODE_STATIC`**: Godot rigid body freeze (prop.gd:131-132). Unity: `rigidbody.isKinematic = true` or ` RigidbodyConstraints.FreezeAll`.
- **`PhysicsInterpolationMode`**: Godot physics interpolation (game.gd:250). Unity: built-in network interpolation or custom.
- **`get_world_3d()`**: Godot world access (game.gd:1004). Unity: `PhysicsScene`.
- **`get_aabb()`**: Godot mesh method (prop.gd:59). Unity: `Mesh.bounds`.
- **`to_local()` / `to_global()`**: Godot coordinate transforms (game.gd:989-990). Unity: `Transform.InverseTransformPoint` / `Transform.TransformPoint`.
- **`rad_to_deg()`**: Godot math utility (game.gd:173). Unity: `Mathf.Rad2Deg`.
- **`deg_to_rad()`**: Godot math utility (game.gd:907). Unity: `Mathf.Deg2Rad`.
- **`wrapf()`**: Godot angle wrapping (game.gd:864). Unity: `Mathf.Repeat` or custom.

### 2. Jolt-specific physics behaviour

- **Weight-based drag**: `_drag_tick()` applies a force opposing horizontal velocity proportional to carried mass (line 588). The drag coefficient `DRAG_PER_KG = 0.6` and `DRAG_MAX = 13.0` were tuned for Jolt's force application. Unity's PhysX may need different constants.
- **Blanket "grip"**: Items slow to `SETTLE_V = 3.0` on blankets, then velocity is damped at 0.85 per frame (line 606). This is a custom velocity clamp, not a physics material. Must be reimplemented in Unity.
- **Snatch resolution**: When two players grab the same item, the newest grabber keeps it and the old one is released with a 1s cooldown (line 564-578). This is purely logic-based, not physics-based. Easy to port.
- **Prop damage on velocity delta**: `dv > BREAK_DV + (2.0 if grabbers > 0)` triggers health loss (prop.gd:234-243). The threshold `BREAK_DV = 3.5` may need tuning for different physics engines.
- **`linear_velocity` sync**: Server sends velocity in spawn data (prop.gd:149). Unity's `NetworkIdentity` / `NetworkTransform` needs to handle velocity sync.

### 3. Network architecture assumptions

- **Server-authoritative physics**: The server simulates all physics and sends snapshot positions at 30 Hz (game.gd:689-728). Clients interpolate between snapshots (game.gd:250 `physics_interpolation_mode = ON`). This is a Godot-specific networking model.
- **Snapshot format**: 7 floats per entity (x,y,z,qx,qy,qzqw) + flags. Chunked at 32 entities per packet (game.gd:683). Unity needs an equivalent serialization format.
- **Late joiner catch-up**: `spawn_log` on server replays all spawns to late joiners (game.gd:318-320). Unity needs a similar entity state replay system.
- **Value sync**: Item values are NOT individually synced. Clients learn value only on spawn. Repricing respawns the prop. This means clients always know the current value of items they're looking at but may be stale on items they've released. This is a design choice, not a Godot-specific issue, but worth noting for Unity.

### 4. Build helper dependencies

The `Build` class is used extensively in `build_static()` and `game.gd`. It provides:
- `Build.box()`, `Build.cyl()`: Primitive geometry creation
- `Build.surround()`: Box perimeter with segments
- `Build.fence_wall()`: Fence segment creation
- `Build.model()`: Kenney model placement with scaling
- `Build.collider()`: Collision shape attachment
- `Build.board()`: 3D text labels
- `Build.label()`: `Label3D` creation
- `Build.fade_near()`: Visibility range setup
- `Build.add_parts()`: Multi-part mesh construction
- `Build.parts_radius()`: Bounding radius calculation
- `Build.Models.exists()`: Model availability check

All of these are Godot-specific and will need Unity equivalents.

### 5. Kenney / Quaternius model dependencies

Items reference specific Kenney models:
- `furniture/table` (line 160)
- `furniture/radio` (line 318)
- `furniture/pottedPlant` (line 320)
- `furniture/lampRoundFloor` (line 322)
- `furniture/speaker` (line 324)
- `furniture/televisionVintage` (line 326)
- `survival/signpost` (line 170)
- `furniture/cardboardBoxOpen` (line 173)
- `characters/character-female-c` (line 816, for Barb)

These are CC0 models embedded in the Godot project. Unity port needs the same models or replacements.

### 6. Bargain Barb AI

Barb is a `prop` with `ai = "shopper"` (line 813). The "shopper" AI is defined in `prop.gd:_ai_step()` (line 304) - it's a simple steering behavior with target selection. Barb has custom logic in `_barb_tick()` (line 823) for:
- Walking to table items and "buying" them (holding for `BARB_BUY_T = 0.8s`)
- Retreating to corner when rain starts
- Getting stuck detection (3s no movement)
- Random target selection from top 3 nearest items

The `ai = "shopper"` path in `prop.gd` is a general-purpose NPC movement system, not yard_sale-specific. Barb adds its own purchase logic on top.

### 7. Event system timing

Events use `round_time` as a fraction (line 223):
- `barb` at 15% of round time
- `half` at random 30-50%
- `flamingo` at 55%
- `rain` at random 64-72%

These are server-side timers. In Unity, they become coroutine delays or manual delta-time accumulation.

### 8. Player colour dependency

Blankets are coloured to match each player (`p.color` at line 243). This comes from the player network state. Unity needs to preserve player colour across the network.

---

## Tunable constants

| Constant | Default | Purpose |
|----------|---------|---------|
| `ROUND_T` | 60.0 | Round duration |
| `HALF` | 12.5 | Fence square half-size |
| `RING_R` | 9.0 | Blanket ring radius |
| `RING_IN` | 5.9 | Inner ring radius for late joiners |
| `BL_GAP` | 3.0 | Minimum blanket spacing |
| `BL_R` | 1.3 | Blanket radius |
| `GUARD_R` | 1.5 | Guard proximity radius |
| `TABLE_SIZE` | (2.4, 0.8, 0.9) | Table dimensions |
| `TABLES` | 4 corner positions | Table positions |
| `SLOT_X` | [-0.8, 0.0, 0.8] | Table slot X offsets |
| `PEDESTAL` | (0, 0, 0) | Pedestal position |
| `PED_H` | 0.7 | Pedestal height |
| `CORNER` | (3.7, 0, 3.7) | Barb spawn corner |
| `SNATCH_CD` | 1.0 | Snatch cooldown seconds |
| `SETTLE_V` | 4.2 | Blanket velocity threshold |
| `DRAG_PER_KG` | 0.6 | Weight drag coefficient |
| `DRAG_MAX` | 13.0 | Max drag force |
| `RESTOCK_EVERY` | 5.0 | Restock interval |
| `EV_BARB` | 0.15 | Barb event fraction |
| `EV_HALF` | [0.3, 0.5] | Half-price event range |
| `EV_FLAMINGO` | 0.55 | Flamingo event fraction |
| `EV_RAIN` | [0.64, 0.72] | Rain event range |
| `RAIN_WARN` | 3.0 | Rain warning seconds |
| `RAIN_LEN` | 7.0 | Rain duration |
| `SOAK` | 0.6 | Rain value multiplier |
| `BARB_SPEED` | 1.9 | Barb movement speed |
| `BARB_BUY_T` | 0.8 | Barb buy hold time |
| `BARB_REST` | 4.5 | Barb rest between buys |
