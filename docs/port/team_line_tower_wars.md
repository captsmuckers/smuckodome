> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Team Line Tower Wars (tltw) — Unity port notes

Porting notes for the `tltw` mode of SmuckoDome (Godot 4.7.2, Jolt, GDScript). Every claim below is
from reading the code; citations are `file:line`. This is a big mode — the main file is ~5,200 lines
and it owns almost everything itself (level, economy, pathing, combat, UI, bots, netcode, labs).

---

## 1. Summary

Team Line Tower Wars is an RTS-style team lane defense game, the team version of the free-for-all
mode `ltw` ("TOWER WARS" in the lobby is two cards: free-for-all `ltw` and teams `tltw`,
`scripts/modes/lobby.gd:17`, `scripts/modes/lobby.gd:892-898`).

- Each player owns a **backyard lane**: a 7×16 grid of 1.5 m cells (`scripts/modes/team_line_tower_wars.gd:66-69`).
- Pests (gnomes, raccoons, lawnmowers, drones, HOA members — 15 kinds across 3 tiers, `:99-117`)
  walk from the back gate of a yard toward that yard's patio door.
- Players build **towers** on their own grid to kill pests for gold. Towers can be upgraded
  (levels 1→3), researched into a special **branch** (level 4/5), and sold back at 75% (`:56-57`,
  `:88-97`, `:131-140`).
- Players spend gold to **send pests into the enemy yard straight across** (`_send`, `:1598`).
- A pest that reaches the patio door is a **leak**: it knocks over one of the team's shared plastic
  flamingos (the team's lives). `LIVES_BASE + LIVES_PER_YARD × team_size` flamingos per team (`:52-53`).
- **Last team with flamingos standing wins.** There is no match clock; the game escalates instead:
  at 840 s a BLOCK PARTY hits (faster waves, ×1.5 income, pests gain HP every minute, `:42-43`, `:50`),
  at 1200 s OVERTIME compounds pest HP +15%/min and waves start including tier II/III pests.
- Income arrives every 12 s (`INCOME_T`, `:46`), plus bounties for kills, plus a "stock" bank of
  sendable pests that refills over time (WC3-style, `_stock_init/_stock_tick`, `:1630-1652`).
- A shared team **HOA** fund lets the team buy upgrades (water pressure, more flamingos, block
  party, help-a-neighbor gifts) with chips earned from leaks (`_hoa`, `:1727`; `CHIP = 40`, `:158`).
- Bots fill empty yards with real player entities (negative peer ids) running a scripted AI
  (`_new_bot_slot`, `:610`; `_bot`, `:1873`).
- Everything is server-authoritative. Pest movement is a pure server-side grid simulation sent to
  clients as a compact 10-byte-per-pest snapshot at 8 Hz (`SNAP_T = 0.125`, `:64`; `_send_creeps`,
  `:2209`; `_c_creeps`, `:2263`).

Design background: `DESIGN.md` section 12 (~lines 400-560) and `docs/designs/tower_wars_wc3.md`
(the WC3 "Line Tower Wars" gap analysis the mechanics come from). Note: `docs/briefs/PADS_AUDIT.md`
describes an older pad-based layout that no longer exists — do not use it as a reference.

---

## 2. Files

| File | Lines | Role |
|---|---|---|
| `scripts/modes/team_line_tower_wars.gd` | ~5,192 | The whole mode: constants, level build, state, economy, pathing, combat, bots, UI wiring, netcode, labs. |
| `scripts/modes/ltw_races.gd` | 431 | Builder races (5 total incl. the base race): tower/branch tables, damage-vs-armour MULT table (`:29-35`), parts/models per race (`parts`, `:242`; `branch_parts`, `:333`), `team_tower`/`team_branch` converters (`:145`, `:164`) used to turn race towers into tltw kinds. |
| `scripts/modes/ltw_sfx.gd` | 82 | Client-side sound synthesis derived from data already received (`fire`, `:18`; `hit`, `:28`; `pest_died`, `:46`; `leak`, `:54`; `income`, `:58`; `research_done`, `:62`; `boss`, `:67`). |
| `scripts/ui/ltw_hud.gd` | 1,686 | Shared RTS HUD: cursor, camera pan/zoom/rotate, command card, drag box, minimap, tooltips, hotkeys, pad support. Emits signals `command`, `cursor`, `place`, `pick`, `unpick`, `pick_box`, `pick_all`. |
| `scripts/ui/ltw_race_card.gd` | 354 | Race pick card shown before the match (`setup`, `:82`; `show_pick`, `:193`; signal `chosen`). |
| `scripts/modes/mode.gd` | 844 | Base class: `build_static`/`server_start`/`server_tick`/`is_over`/`results_text` hooks, respawn, `wall_in`, `award`, `setting()`, `unstuck_point`. |
| `scripts/game.gd` | — | Entity spawn/despawn, `spawn_log` for late joiners, snapshot send (skips `net_sync = false` entities at `:727`), fx/sfx/announce helpers (`:1073`, `:1089`, `:1120`). Registers `tltw` at `:43`. |
| `scripts/build.gd` | — | Level-building helpers: `box`, `barrier` (layer 2, collision mask 0 — player-only walls, `:705-716`), `fence_wall`, `model`, `label`, `surround`, `add_parts`, `HOUSES`. |
| `scripts/audio.gd` | — | Per-event rate limits (`GAPS`, `:22-24`), voice caps (`CAPS`, `:33-34`), group cap `"ltw_": 9` (`:38`). |
| `scripts/controls.gd` | — | `using_pad`, `ltw_grid` (keyboard grid layout for build hotkeys, `:66-72`). |
| `lab.sh` | — | Headless test-runner; `mode_of()` maps any `tltw*` scenario to mode `tltw`; tltw lab list at `:91`. |
| `scripts/modes/lobby.gd` | — | Lobby cards: `TOWER_TYPES` (`:17`), player range `[2, 16]` (`:25`), type_of "Teams" (`:892-898`). |

Supporting: `scripts/bots.gd` (BOTS ON/OFF setting; tltw is NATIVE — it fills yards itself, the
generic filler does not apply), `scripts/feel_lab.gd` (generic feel test), `scripts/bugs.gd`
(unstuck test), `scripts/mode_settings_lab.gd` (`tltw_settings`), `scripts/bots_lab.gd`
(`bots_tltw`/`bots_off_tltw`), `tools/level_shots.sh` (tltw camera at `:20`, demo flag `:30`),
`tools/test_changed.sh` (maps changed files to labs, `:137-138`).

---

## 3. State

All authoritative state lives in the mode instance on the server (`team_line_tower_wars.gd`).
Key fields (`:176-233`; note the stale comment at `:176` says "L = t * 6 + i" but `MAX_LANES` is 8):

- **Geometry**: `COLS = 7`, `ROWS = 16`, `N = 112` cells per lane, `CELL = 1.5 m`,
  `STREET = 7.0`, `PITCH = 13.0`, `GRID_TOP = -14.0`, `GRID_BOT = 10`, `PATIO_Z = 12.3`,
  `WALK_Z = 16.0`, `MAX_LANES = 8` (`:66-81`). Lanes are indexed `L = team × MAX_LANES + i`;
  team 0 (RED) sits at −x, team 1 (BLUE) at +x. Helpers: `_lane_x` (`:280`), `_cell_xz` (`:284`),
  `_lane_at` (`:294`), `_ci_at` (`:306`). The yard/cell key used everywhere is `L × N + ci`.
- **`slots[L]`** — one dict per lane: `pid` (owner peer id; negative for bots), `bot`, `name`, `L`,
  `gold`, `inc` (income level), `kit`, `body` (the player entity), `brain`, `plan`, `spent_b`,
  `race`, `rnd`, `res`/`res_t` (research), `stock`/`st_t` (send-pest bank).
- **`grid[L]`** — `PackedByteArray`, one byte per cell: 0 = empty, otherwise `kind + 1`.
- **`dist[L]`** — `PackedInt32Array`, BFS flow field: distance from each cell to the patio door,
  −1 = blocked. Recomputed on every build/sell (`_flow`, `:863`).
- **`towers{}`** — key `L × N + ci` → dict: `L`, `ci`, `k` (kind), `lvl`, `os`, `cd`, `spent`,
  `eid` (prop entity id), `pos`, `bt` (built time), `busy`, `to`, `pay`, `ps` (work order fields).
- **`creeps{}`** — pest id → dict (kind, hp, position, waypoint, slow/dot/stun/bounce state,
  sender team, `hp_mul`).
- **`lane_q` / `lane_qt` / `lane_n` / `lane_log`** — per-lane spawn queues (gate congestion,
  `LANE_CAP = 40` alive per yard, `:54`) and the send log shown in the HUD.
- **`closed_props`** — props of closed lanes (SOLD fences).
- **`tlives` / `max_lives` / `stolen`** — team flamingo lives; `tlives = LIVES_BASE + LIVES_PER_YARD × team_size` (`:52-53`, set in `server_start`, `:530`).
- **`pressure`** — HOA water-pressure level; **`hoa_fund`** — chips; **`flamingos_bought`**.
- **`feed`** — kill feed lines; **`_clock`**, **`_inc_t`**, **`_wave_t` / `_wave_n`**, **`_party`**,
  **`_winner`**.
- **`_shots` / `_dead`** — `PackedInt32Array`s packed each tick for the snapshot RPC
  (shot pairs, death/leak ids).
- **`_picking` / `_pick_t`** — race-pick phase state.
- **`stats`** — kills, built, sent_gold, chipped, leaks_in, team_kills, team_leaks,
  peak_creeps, race_kills (for the results card).
- **`_pace`** — lab time-scaling factor (autopilot labs run at 2.0×).
- **`_quiet`**, **`_build_now`** — lab/debug flags.

Tower kinds: base race kinds 0-4 come from `TOWERS0` (`:88-97`); race towers from `ltw_races.gd`
are converted by `Races.team_tower` (`ltw_races.gd:145`) into kinds `4 + (r-1) × 5 + slot`
(`kind_for`, `:384`; `race_of_kind`, `:390`; `slot_of`, `:394`).

---

## 4. Flow

### Lifecycle hooks (mode.gd base class)

1. **`_init` (`:236`)** — reads `--team-size=`, `/next_team_size`, or the lab setting to size teams.
2. **`build_static` (`:439`)** — runs on *every* peer (same seed, no netcode): builds the shared
   level — walls via `wall_in` (`:441`), street with double yellow lines, a player-only barrier
   along the street edge (`:450`, `Build.barrier` layer 2 / mask 0, `scripts/build.gd:705-716`),
   fences, lawns with mowing stripes, houses via `Build.model "suburban/..."` (`:477`), gate posts,
   yard-sign `Label3D`s, 60 flamingo models per team (`:485-494`), lives labels, `Build.surround`,
   then `_build_client_bits` if not dedicated (`:501`).
3. **`server_start` (`:530`)** — server only: computes `team_size` from humans, `Bots.on()`,
   sets `tlives`, prepares the race pick, creates bot slots for all yards, `_lab_setup` (`:4030`),
   and runs `_demo` if `--tltw-demo` (`:555`).
4. **Race pick phase (`:619-715`)** — `_wants_pick` (`:625`); humans pick via the race card, sent
   with `_s_pick` RPC (`:663`, any_peer reliable) → `_srv_pick` (`:668`); `_pick_tick` (`:681`)
   waits for all humans (bots pick after a random 1-4 s, `_bots_pick_races`, `:634`);
   `_end_pick` (`:698`) finalizes. `--tltw-pick` forces/skips it (`:629`).
5. **`server_tick(dt)` (`:2127`) → `_server_tick` (`:2136`)** — the sim, in order: clock,
   `_slots_tick` (`:824`, hand back bot slots when humans leave / spawn bot bodies), pick-phase
   gate, BLOCK PARTY trigger at `PARTY_AT` (`:2160`), bots, waves, player interact, income,
   stock refill, research, work (build/upgrade timers), creeps, towers; win check
   `tlives <= 0` (`:2178`) with `_tiebreak` (`:3962`: higher income, then kills);
   `_send_creeps` every `SNAP_T`; `_send_state` every 0.25 s to clients.
6. **`is_over` (`:2201`)** — `tlives <= 0` for a team.
7. **`results_text` (`:3974`)** — winner + awards: Pest control, Landscaper, Mail-order menace,
   Tycoon, Good neighbor, and the "left the gate open" shame award.

### Joining / leaving

- **`spawn_data(pid)` (`:747`)** — a new human takes over a bot slot on the team with fewer humans;
  if both teams are full it opens a new lane pair (`_open_lane`, `:736`) and that team gains
  `LIVES_PER_YARD` more flamingos. Late joiners get the world via `game.gd`'s `spawn_log`
  (towers are frozen props with `net_sync = false`, `:1003-1008` — they are in the spawn log but
  never in snapshots; `scripts/game.gd:727` skips `net_sync` entities).
- **`_take_bot_slot` (`:772`)** — reuses the bot's body; **`_new_bot_slot` (`:610`)** — bot pid is
  `-_bot_seq` (negative ids distinguish bots from humans everywhere).
- **`_close_lane(L)` (`:718`)** — puts up SOLD fence props; **`_open_lane` (`:736`)** removes them.
- **`_slots_tick` (`:824`)** — hands a bot's slot to a human who left, respawns bot bodies.
- **`on_player_fell(p)` (`:846`)** — respawn handling from the base class.

### Economy tick details

- **Income (`_income_tick`, `:1669`)** — every `INCOME_T = 12 s` (`:46`), ×1.5 during BLOCK PARTY;
  income-level towers add gold.
- **Waves (`_waves_tick`, `:1689`)** — every `WAVE_T = 45 s` (25 s in party, `:49-50`), first at
  `FIRST_WAVE = 60 s` (`:51`). Composition by `w % 7 / 5 / 3`; tier II/III pests appear past
  `OVERTIME_AT` (`:43`). Waves hit **every** yard on both teams (`st = 2`).
- **HP scaling** — `_hp_mul` / `_hp_mul_at` (`:1657-1666`): pests gain HP every minute,
  compounding +15%/min after OVERTIME.
- **Sends (`_send`, `:1598`)** — target yard is the one straight across:
  `(1 - team) × MAX_LANES + L % MAX_LANES`. Costs gold, consumes stock, raises income, queues
  `n` pests with the sender's `_hp_mul`, writes to the send log (`lane_log`).
- **Stock (`:1630-1652`)** — each yard banks sendable pests up to a cap; refills over time
  (`rs` seconds per pest in the CREEPS table, `:99-117`).
- **HOA (`_hoa`, `:1727`)** — WATER PRESSURE (3 levels, +15% tower damage each), MORE FLAMINGOS
  (+6 lives ×3), BLOCK PARTY (sends into every enemy yard at once), HELP A NEIGHBOR (gifts $25 to
  the poorest teammate). Prices scale with team size (`hoa_price`, `:1759`). Chips come from
  leaks (`_chip`, `:1763`; `CHIP = 40`, `:158`).

### Build / upgrade / sell / research

- **`_build_problem(L, ci)` (`:894`)** — refuses: wrong team's yard, cell taken, would close the
  path (`_entry_open`, `:886` — a pest must always have a route), a pest is standing there, or it
  would trap a pest.
- **`_build` (`:1054`)** — takes gold, marks the grid, spawns a frozen prop via
  `_spawn_tower_prop` (`:1003`, `net_sync = false`), starts a work timer (`_start_work`, `:1013`;
  `BUILD_T = 1.5 s`, `:61`).
- **`_upgrade` (`:1078`)** — levels 2/3 cost from `TOWERS0` (`:88-97`), times from
  `UP_T = [0, 0, 2, 3, 4]` (`:62`); branch (level 4/5) requires research.
- **`_research` (`:1114`)** — costs `RESEARCH0 = [120, 150, 200, 160]` (`:141`), takes
  `RESEARCH_T = 20 s` (`:147`), ticks in `_research_tick` (`:1130`). Branch definitions:
  `BRANCH0` (`:131-140`).
- **`_sell` (`:1142`)** — hold-to-sell `SELL_HOLD = 0.9 s` (`:56`), refunds `SELL_BACK = 75%` (`:57`).
- **`_work_tick` (`:1039`)** / **`_finish_work` (`:1026`)** — build/upgrade progress; the client
  shows a busy state (`_busy`, `:2544`; `work_left`, `:2550`).

### Pathing and combat

- **`_flow(grid)` (`:863`)** — 4-way BFS from the patio row over `grid[L]`; −1 = blocked.
- **`_next_wp(cr)` (`:1213`)** — pest waypoint choice; keeps going straight when distances tie
  (stable lanes).
- **`_creeps_tick(dt)` (`:1262`)** — movement along waypoints, slow effects, trampoline bounce arc
  (`cr.b`), damage-over-time dots, stuns.
- **`_leak(cr)` (`:1322`)** — pest reaches the patio: costs a team flamingo, life stealing between
  teams (`:1336-1341`), announce + `ltw_leak` sfx.
- **`_hurt(cr, dmg, by_pid, dt)` (`:1363`)** — applies the damage-vs-armour MULT table
  (`ltw_races.gd:29-35`: water/impact/fire/zap/toxic × ceramic/fur/metal/plain), amp modifiers,
  pays bounty to the tower owner's yard slot.
- **`_on_hit` (`:1384`)** — special effects: chill, dot, amp, stun.
- **`_auras` (`:1414`)** — workbench/lifeguard aura + haste.
- **`_towers_tick(dt)` (`:1442`)** — targeting (lowest-progress pest first, air rules — drones fly
  over walls and can only be hit by air-capable towers), soak/pulse area damage, chain lightning,
  "back" push, trampoline bounce (`_bounce`, `:1560`), splash. Shots are appended to `_shots`
  packed as `key | (kind << 12)` plus creep-id pairs, capped at 160 per snapshot.
- **Pest damage table** — 15 kinds in `CREEPS` (`:99-117`), fields: name, cost, income, hp, spd,
  bounty, lives, unlock time `at`, armour `arm` (ceramic/fur/metal/plain), stock cap, refill
  seconds, `air`, `boss`, `heavy`, `vis` (model kind), `sc` (scale), `col` (color), crown.

---

## 5. Networking

Server-authoritative; the mode uses 8 RPCs (all verified):

| RPC | Line | Mode | Purpose |
|---|---|---|---|
| `_s_pick(r)` | `:663` | any_peer, reliable | Client sends its race pick. |
| `_c_creeps(data, shots)` | `:2262` | authority, unreliable_ordered | Pest snapshot (see below). |
| `_c_dead(ids)` | `:2311` | authority, reliable | Batched deaths/leaks (`id | leak << 16`). |
| `_s_req_many(a, keys)` | `:2947` | any_peer, reliable | Group upgrade/sell orders (drag box / select all). |
| `_s_req(a, arg)` | `:3068` | any_peer, reliable | All UI requests: build/upgrade/sell/research/send/HOA. |
| `_c_tell(text)` | `:3141` | authority, reliable | Refusal messages → HUD flash (`_tell`, `:3134`). |
| `_c_state(d)` | `:3886` | authority, unreliable_ordered | Per-peer packed state (each client gets only its own record). |
| `_c_text(t)` | `:3912` | authority, reliable | Yard names, send logs, feed; sent on change, at most once per `TEXT_T = 1.0 s` (`_send_state`, `:3825`). |

### Pest snapshot protocol (`_send_creeps`, `:2209-2251`; handler `_c_creeps`, `:2263`)

Pests are **not entities** — they are pure server sim state, serialized by hand into a
`PackedByteArray`, 10 bytes per pest:

- `u16` id
- `u8` `kind | sender_team << 4`
- `u8` hp (clamped 1-255)
- `s16` x, `s16` z (position at 1/20 m resolution)
- `u8` height (for bounce arcs)
- `u8` slow flag

Plus shot pairs in a `PackedInt32Array`. Snapshots are chunked to stay under `STATE_MAX = 1100`
bytes per RPC. Sent every `SNAP_T = 0.125 s` (8 Hz), unreliable-ordered so a dropped snapshot is
just replaced by the next one.

### State snapshot (`_client_state`, `:3769`; `_send_state`, `:3825`; `_c_state`, `:3887`)

Per-peer dict: `me`, `lanes` (packed into int arrays with race in the high bits, `_peer_state`,
`:3864`), `team`, `ts`, `inc_t`, `unl`, `pace`, `party_unl`, `wave_t`, `wave_n`, `party`, `feed`,
`el`, `pick`. Unreliable-ordered; each client receives only its own record (`rpc_id` to the peer).
Text changes (yard names, logs, feed) go over the reliable `_c_text` channel, change-detected with
`hash()` on the text parts (`:3830`).

### Server request validation

`_srv_req` (`:3079`) validates every request (ownership, gold, cell free, path not closed) and
rate-limits at ~12 requests/s with a burst of 20 (`:3073-3094`). Refusals go back via `_c_tell`.

### Towers and late joiners

Towers are frozen `RigidBody3D` props with `net_sync = false` (`:1003-1008`). They are recorded in
`game.gd`'s `spawn_log` so late joiners get them on entry, and are excluded from periodic snapshots
(`scripts/game.gd:727` skips `net_sync = false` entities). Client-side tower occupancy is
reconstructed from entity data tag `"tw"` every 0.25 s (`_client_tick`, `:2517`).

### Lab/dedicated peers

`_lab_peer` (`:3856`) supports headless lab runs where one peer plays the host role.

---

## 6. Physics and entities

The mode leans on physics lightly — most of the action is grid math:

- **Player bodies** are real `player.gd` entities (CharacterBody/RigidBody per the base game),
  including bot bodies (negative peer ids, spawned in `_slots_tick`, `:838`).
- **Towers** are frozen `RigidBody3D` props (`freeze = true`, `net_sync = false`, `:1003-1008`) —
  visual/collision only; combat is pure server sim.
- **Pests have no physics at all** — no bodies, no collisions; they are dicts moved by
  `_creeps_tick` (`:1262`) and drawn client-side by interpolated views (`_process`, `:2478`).
- **`Build.barrier`** (`scripts/build.gd:705-716`) — collision layer 2 with collision mask 0:
  players collide with it, everything else passes through. Used for the street-edge wall (`:450`).
- **`Build.box` / `fence_wall` / `model`** — static level geometry built identically on every peer
  in `build_static` (`:439`), so no netcode is needed for the level.
- **Jolt matters barely here**: the only real physics is player movement + the player-only barrier.
  No ragdolls, no vehicle physics, no projectile physics (shots are visual streams, `_stream`,
  `:2365`).
- **Slap** — players can melee pests: 12 damage to pests within 1.0 m of the aim point, 0.45 s
  cooldown (`_slap_creeps`, `:1825`; button handling in `_interact_tick`, `:1808`).

---

## 7. Player input

### Buttons (from `scripts/entities/player.gd`)

Button bits: 1 = jump, 2 = grab, 4 = slap, 8 = use, 16 = sprint. In tltw,
`_interact_tick` (`:1808`) masks the buttons with `button_mask = ~(2 | 8)` for humans — grab and
use are consumed by the RTS cursor instead of the player controller; slap (bit 4) triggers the
melee attack.

### Mouse/keyboard (via `scripts/ui/ltw_hud.gd`)

The HUD takes the mouse (`cursor_mode`) and renders a world-space cursor:

- **LMB** — place tower / select unit-cell; **Shift+LMB** — keep placing.
- **RMB / Esc** — cancel placement or deselect.
- **Drag box** — multi-select (`pick_box` signal → `_ui_pick_box`, `:2908`; group orders via
  `_req_many`, `:2939`, capped at `MANY_MAX = 48` towers, `:63`).
- **Double-click / Ctrl+click** — select all of kind (`_ui_pick_all`, `:2889`; `_select_like`, `:2895`).
- **Wheel** — zoom; **middle-drag** — rotate/tilt camera (`:962-1006`).
- **Edge pan** — mouse at screen edge pans the camera (`:843-866`); camera rig uses `focus_offset`
  (`scripts/camera_rig.gd:49`). **F1 / R-stick** — recenter on your kid.
- **Hotkeys** — `1`-`=` or QWER/ASDF/ZXCV grid depending on `Controls.ltw_grid`
  (`scripts/controls.gd:66-72`; HUD `:1347`); **space** cycles tower tier (`:1343`);
  **B / L3** folds the board (`:1339`).
- **Send from anywhere** — `_send_from` (`:3061`): if you stand in a teammate's yard you can send
  pests from their lane.

### Gamepad (via ltw_hud.gd)

- Right stick moves the cursor; **grab** = click; **slap** = cancel (`:823-835`).
- D-pad walks the command card; **use** presses the highlighted button; LB changes tier
  (`:1355-1363`).
- Race card: D-pad + A/Y to pick (`scripts/ui/ltw_race_card.gd`, keys A/D/1-6/Enter/R).

### Client-side pre-checks

The ghost preview runs `ghost_problem` (`:2826`) client-side so illegal placements show red before
the server refuses them (`_ui_ghost`, `:2791`; `_ui_place`, `:2872`). Tooltips: `tower_tip`
(`:3012`), `pest_tip` (`:3031`), minimap hover `_ui_map_hover` (`:3047`).

---

## 8. Visuals and audio

### Level

Procedural in `build_static` (`:439`): suburban houses (`Build.model "suburban/..."`, `:477`),
lawns with mowing stripes, street with double yellow lines, fences, gate posts, yard-sign
`Label3D`s, and **60 plastic flamingo models per team** (`:485-494`) — the lives, knocked over as
the team leaks. `_refresh_world_bits` (`:2572`) updates yard signs and flamingo visibility
client-side.

### Pests (client-side views)

`_make_creep(k, st)` (`:2384`) builds procedural models per `vis` kind: gnome, raccoon, lawnmower
(`"car/tractor"` model), drone, HOA member (`"characters/character-female-c"` with `Models.play`
walk animation); tier recolors, crowns and scale differences. Views are created/updated by
`_c_creeps` (`:2263`) and **interpolated in `_process` (`:2478`) with velocity extrapolation**
between 8 Hz snapshots; hp bars; boss whistle sfx.

### Effects

- Shot streams: `_stream` (`:2365`) — a pool of 48 cylinders.
- Selection ring: `TorusMesh`; group selection: `MultiMeshInstance3D` (`_build_ui`, `:2616`).
- Command card icons rendered via `LtwHud.render_icons` (`scripts/ui/ltw_hud.gd:1437`) —
  SubViewport icon rendering of 3D models (`_icon_tower`, `:2692`; `_icon_creep`, `:2703`).
- Construction state: busy towers show progress (`_busy`, `:2544`; `work_left`, `:2550`).

### Audio

All sounds are **client-side, derived from data already received** — no audio netcode.
`scripts/modes/ltw_sfx.gd` synthesizes events: `fire` (`:18`, chosen by damage type: water/impact/
fire/zap/toxic), `hit` (`:28`, specials: stun/chain/boing/splash/chill), `pest_died` (`:46`),
`leak` (`:54`), `income` (`:58`), `research_done` (`:62`), `boss` (`:67`, truck horn/whistle).
`_state_sounds` (`:2342`) detects payout/wave/loss/research from state deltas.
`scripts/audio.gd` rate-limits everything: per-event gaps (`GAPS`, `:22-24`), voice caps
(`CAPS`, `:33-34`), and a group cap of 9 concurrent `ltw_` sounds (`GROUP_CAP`, `:38`).

---

## 9. Bots

Bots are first-class: every unclaimed yard has a bot slot (`server_start`, `:530`), and bot bodies
are real player entities with negative peer ids (`_new_bot_slot`, `:610`; spawned in `_slots_tick`,
`:838`). The generic `scripts/bots.gd` filler does **not** apply — tltw is NATIVE.

- **`_plan()` (`:1845`)** — the bot builds a **serpentine maze**: walls on rows 13, 11, 9, 7, 5, 3,
  1 with the gap alternating ends, forcing pests to walk a long S-path. Tower roles per row:
  0 = wall, 1 = slow, 2 = damage, 3 = special, 4 = far-end damage, mapped to kinds by
  `role_kind` (`:404`).
- **`_bot(s, dt)` (`:1873`)** — thinks every 1-2.2 s (divided by `sqrt(_pace)`), walks to the build
  site via `_walk_next` (`:2071`, BFS on the flow field), handles getting stuck, randomly slaps
  nearby pests.
- **`_bot_plan` (`:1928`)** — strategic layer: buys HOA upgrades when rich; spends a share of
  income on sends (0.15/0.35/0.5 by difficulty); picks send pests that counter the enemy's armour
  (`_defence_vs`, `:2039`); builds the maze plan; upgrades; researches branches once everything is
  level 3.
- **Race pick** — `_bot_race` (`:651`): random, leaning toward team diversity; `_forced_race`
  (`:639`) for labs.
- **Lab knobs** — `--tltw-races=` (`:642`) and `--tltw-race=` (`:790`) force races for testing;
  autopilot labs run at pace 2.0 (`_lab_tick`, `:4054`).

---

## 10. Labs

Run headless: `LAB_PORT=7800-7999 ./lab.sh <scenario>`; `mode_of()` in `lab.sh` maps any `tltw*`
name to mode `tltw` (lab list at `lab.sh:91`). Under the hood: `godot --headless -- --host
--mode=tltw --lab=<scenario>`. `tools/test_changed.sh:137-138` maps changed files to the right
labs. Screenshot tooling: `tools/level_shots.sh` (tltw camera `-6,17,20,-22,0,-3` at `:20`,
`--tltw-demo` flag at `:30`).

| Lab | Line in mode file | What it checks |
|---|---|---|
| `tltw_path` | `:4218` | Wall refusal keeps a path open; maze walk. |
| `tltw_build` | `:4273` | Request rules, slot takeover. |
| `tltw_towers` | `:4305` | Maze kills, sends, drones vs grills/hoses (air rules). |
| `tltw_econ` | `:4364` | Stock bank, life stealing, fire vs fur/ceramic. |
| `tltw_work` | `:4425` | Build times, cancel refunds, group orders via drag box (`_lab_drag`, `:4563`). |
| `tltw_branch` | `:4582` | Research gating; zapper/bounce-house/soaker branches. |
| `tltw_send` | `:4653` | Sends across, sending from a teammate's yard, BLOCK PARTY, HOA price scaling. |
| `tltw_keys` | `:4753` | Full RTS controls through the HUD, including pad (`_lab_key`, `:4711`; `_lab_mouse`, `:4725`; `_lab_screen`, `:4744`). |
| `tltw_ghost` | `:4899` | Ghost green/red, server refusals, request flood. |
| `tltw_tips` | `:4956` | Tooltips. |
| `tltw_races` | `:5037` | All 5 races build/branch/kill; specials counted. |
| `tltw_sfx` | `:4161` | Every sound fires. |
| `tltw_race_pick` | (card flow) | Race pick card end-to-end. |
| `tltw_3v3` / `tltw_match` / `tltw_match6` | `:4034` | Autopilot full matches at pace 2.0; must end with flamingos ≤ 40 min game time (`:4122`). |
| `tltw_6v6` | `:4135` | Perf: avg tick < 8 ms, 16 yards, state/snapshot under `STATE_MAX`. |
| `tltw_net` | `:4126` | Bandwidth: < 11,000 bytes/s. |
| `tltw_settings` | `mode_settings_lab.gd:22` | Gold-rich setting → start gold 160. |
| `bots_tltw` / `bots_off_tltw` | `bots_lab.gd` | Bot bodies appear/move/match ends (LONG_OK); no bots when OFF. |
| `unstuck_tltw` | `bugs.gd` | Uses the mode's `unstuck_point` (`:5027`). |
| `feel_tltw` | `feel_lab.gd` | Generic feel test. |

Demo/debug hooks: `--tltw-demo` (`:550`, `_demo` at `:555`), `--tltw-at=` (screenshot camera
offsets, `:216-218`), `--tltw-shot=` (screenshot scenarios, `_shot_tick`, `:3652`),
`--tltw-pick` (`:629`), `--tltw-races=` (`:642`), `--tltw-race=` (`:790`).

---

## 11. Port risks

Things that will not translate 1:1 to Unity, in rough order of pain:

1. **Pests are not entities.** They are a pure server-side grid simulation with a hand-rolled
   10-byte binary snapshot protocol (`_send_creeps`, `:2209`; `_c_creeps`, `:2263`). In Unity this
   must be reimplemented as a custom serialization + unreliable channel (Unity Transport /
   NGO / Mirror all differ in unreliable-ordered support). The client interpolation with velocity
   extrapolation (`_process`, `:2478`) is bespoke and assumes 8 Hz snapshots.
2. **Godot RPC model.** `@rpc("any_peer"/"authority", "call_remote", "reliable"/"unreliable_ordered")`
   plus `rpc_id` for per-peer state (8 RPCs, §5). Unity networking stacks have different
   reliability/ordering guarantees; the mode *depends* on unreliable-ordered for snapshots and
   reliable for state/deaths/requests.
3. **Frozen props with `net_sync = false` + `spawn_log`.** Towers are RigidBody3D props excluded
   from snapshots but included in the late-joiner spawn log (`:1003-1008`; `scripts/game.gd:727`).
   This is a Godot-game-specific entity system; in Unity you need an equivalent "static but
   networked" object path (e.g. spawn-from-server-state on join).
4. **BFS flow fields recomputed on every build/sell** (`_flow`, `:863`) over `PackedByteArray` /
   `PackedInt32Array`. Fine in GDScript at this scale, but the 6v6 lab demands avg tick < 8 ms
   (`:4135`) — profile in Unity and consider incremental flow-field updates.
5. **Binary packing idioms.** `PackedByteArray`/`PackedInt32Array` with manual bit shifts
   (`kind | sender_team << 4`, `id | leak << 16`, `key | (kind << 12)`) — straightforward in C#
   (`BinaryWriter`/spans) but every offset must be ported exactly; the 1/20 m position quantization
   and hp 1-255 clamp are part of the protocol.
6. **`hash()` for change detection** (`:3830`) — GDScript's `hash()` is not stable across
   languages/versions; replace with an explicit checksum or dirty flags.
7. **Time and RNG.** `Time.get_ticks_usec/msec`, `OS.get_cmdline_user_args`,
   `OS.get_environment` hooks (`--tltw-*` flags, `:216`, `:555`, `:629`, `:639`, `:794`);
   `randf`/`randi` sprinkled through bot and path code — Unity needs its own RNG discipline
   (and the labs assume deterministic-ish behavior at pace 2.0).
8. **Input event synthesis.** Labs drive the UI with `Input.parse_input_event` synthetic events
   (`_lab_key`, `:4711`; `_lab_mouse`, `:4725`) and the HUD reads `Controls.ltw_grid` /
   `using_pad`. Unity's Input System has no equivalent synthetic-event path — labs would need a
   test harness that calls the HUD API directly.
9. **UI rendering.** `Label3D` yard signs, `MultiMeshInstance3D` group selection, and
   SubViewport-based icon rendering (`render_icons`, `ltw_hud.gd:1437`) have no direct Unity
   equivalents (use TextMeshPro world space, GPU instancing, RenderTextures).
10. **Physics is mostly irrelevant** — towers frozen, pests non-physical, Jolt barely used. The
    only physics that matters: player bodies and the `Build.barrier` layer-2/mask-0 player-only
    wall (`scripts/build.gd:705-716`). In Unity this is a layer-collision-matrix setup.
11. **Button bit semantics.** `button_mask = ~(2|8)` masking grab/use (`:1808`) depends on the
    player entity's bit layout (1 jump, 2 grab, 4 slap, 8 use, 16 sprint; `player.gd:559-585`,
    `:2316`). Port the mask logic together with whatever input layer replaces it.
12. **`_pace` lab time scaling** (`:4054`) multiplies dt everywhere — make sure the Unity port
    keeps a single time-scale knob or the autopilot labs (match ≤ 40 min game time, `:4122`)
    will not pass.