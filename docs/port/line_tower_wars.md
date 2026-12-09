> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Line Tower Wars — Unity port reference

Accurate reference for porting the `ltw` mode to Unity. Every claim is cited `file:line` from the
current tree. The mode lives in `scripts/modes/line_tower_wars.gd` (5064 lines) plus three helper
files (`ltw_races.gd`, `ltw_sfx.gd`, `ui/ltw_hud.gd`, `ui/ltw_race_card.gd`). It declares **eight
`@rpc` functions of its own** (see Networking) on top of `scripts/game.gd`'s shared RPCs. Pest
("creep") simulation is **pure server data — pests are not entities and touch no physics body**;
only player bodies are entities. Physics is Jolt at 60 Hz (`project.godot:29-30`).

## Summary

Free-for-all lane defense ("to the last yard standing", `line_tower_wars.gd:2`;
`DESIGN.md:505-632`). Every player owns one **backyard**: an 11×18 lawn grid
(`COLS = 11`, `ROWS = 18`, `CELL = 1.3` m, `line_tower_wars.gd:22-24`), yards lined up in a row
21 m apart (`SPACING`, `:25`). Yard pests enter through the **GATE** (row 0, col 5: `ENTRY = 5`,
`:28`, appearing at `GATE_Z = -HALF_L - 1.0`, `:30`) and walk to the **BACK DOOR**
(`EXIT`, `:29`, at `DOOR_Z = HALF_L + 2.8`, `:31`).

- Each pest that gets in costs you **lives** (`START_LIVES = 20`, `:40`; a pest's `lives` field,
  `:110-132`). Lives hitting 0 knocks the yard out (`_knock_out`, `:1277-1294`).
- **Leaks steal lives for the sender** (WC3 LTW rule): a pest that enters your door also transfers
  up to its `lives` value from you to the yard that sent it, capped at `MAX_LIVES = 40`
  (`_leak`, `:1250-1274`, `:55`).
- **Send pests next door** from the SEND BOARD on your driveway (`DRIVE_X`, `:32`): it costs gold
  now (`CREEPS[k].cost`) and permanently raises your **INCOME** (`inc`, paid every `INCOME_T = 12` s,
  `:39`, `_income_tick`, `:1534-1541`; `send`, `:1113-1137`). Sends go to the next yard round the
  ring (`target_of`, `:1101-1106`).
- **Build yard gadgets on the grid** to make a maze *and* to shoot: gadgets block lawn tiles but the
  path may never be fully closed (`build_problem`, `:884-906`). Five gadgets per race
  (`TOWERS0`, `:68-75`), three levels each plus a level-4 **branch** unlocked by **RESEARCH**
  (`BRANCH0`, `:80-92`, `RESEARCH0`, `:93`, `RESEARCH_T = 20` s, `:100`).
- **RUSH HOUR** from `RUSH_AT = 780` s sends free pests at everyone every `RUSH_T = 20` s, growing
  each wave (`:44`, `:47`, `_rush_tick`, `:1544-1576`). **Boldness**: +100% pest HP every
  `BOLD_T = 300` s (`:52`, `bold_at`, `:1159-1163`). After `OVERTIME_AT = 1200` s the HP doubling
  repeats every `OVERTIME_T = 300` s so a match always ends (`:45-46`).
- **No match clock**: `time_left = -1.0` (`_init`, `:208`); the match ends when one yard is left
  (`_check_end`, `:1957-1976`, `is_over`, `:1998-2001`).
- **Race pick**: before the match each yard picks one of 5 builder races
  (`scripts/modes/ltw_races.gd:37-48`: BACKYARD / GREEN THUMB / GARAGE / KITCHEN / POOL PARTY;
  `Races.N = 5`, `:23-25`) in a 20 s window (`PICK_T`, `ltw_races.gd:26`; `_wants_pick`,
  `line_tower_wars.gd:508-514`; `_pick_tick`, `:566-580`; `_end_pick`, `:583-592`). A race's gadget
  kinds are `1 + race*5 + slot` (`kind_for`, `:713-714`); all races share one flat stat table built
  by `_race_table` (`:693-709`).

Lobby: one "TOWER WARS" vote tile offering FFA (`towers:ltw`) and Teams (`towers:tltw`)
(`scripts/ui/lobby.gd:17`, `scripts/ui/vote_menu.gd:59`, `DESIGN.md:642-643`). How-to-play card:
`scripts/intros.gd:180-200`.

## Files

| File | Role |
|---|---|
| `scripts/modes/line_tower_wars.gd` | The whole mode: constants, lane state, flow, pathing, build/upgrade/research/sell, sends, combat, income/rush, bots, client UI glue, labs (5064 lines). |
| `scripts/modes/ltw_races.gd` | Builder race tables (5 races × 5 gadgets + branches + research costs), `MULT` damage-vs-armour table (`:29-35`), `parts`/`branch_parts` visual builders (`:242-417`), `special_lines`, `shoots()`, race names/colours (`:37-48`). |
| `scripts/modes/ltw_sfx.gd` | Client-side sound mapping: fire/hit/pest_died/leak/income/research/boss events → audio event names (`:14-71`). |
| `scripts/ui/ltw_hud.gd` | Shared RTS HUD + mouse cursor + command card + minimap + tier tabs; signals `command/cursor/place/pick/unpick/pick_box/pick_all` (`:41-47`), action constants `A_*` (`:75-83`), grid hotkeys (`:70-72`), controller mapping (`:823-884`), icon rendering via SubViewport (`render_icons`, `:1437-1482`). |
| `scripts/ui/ltw_race_card.gd` | Race pick card UI (the 20 s pick window). |
| `scripts/modes/mode.gd` | Base class: hooks (`build_static`, `server_start`, `server_tick`, `is_over`, `results_text`, `hud`, `settings`), `wall_in` (`:227-244`), awards, `lab_report` (`:721-729`), `safe_spot` (`:764`), `unstuck_point`. |
| `scripts/game.gd` | Server loop, shared `@rpc`s, snapshots, fx/sfx/announce, input encoding (`_s_input` `:690-694`, `_s_input_ex` `:697-705`, button bits `:610-614`), `fx` (`:1073-1077`), `sfx` (`:1089-1099`), `announce` (`:1120`). |
| `scripts/entities/player.gd` | `RigidBody3D` player body; `button_mask` (`:173`), `_server_step` (`:321-345`), press counters `_edges` (`:626-644`). |
| `scripts/bots.gd` | Filler bots; `ltw` is in the NATIVE list (`:30`), `on()` reads the BOTS setting (`:56-66`), `drive` (`:128-140`). |
| `scripts/audio.gd` | Sound gap/cap limits: ltw GAPS/CAPS (`:22-24`, `:33-34`), `GROUP_CAP "ltw_": 9` (`:38`), tally (`:44`). |
| `scripts/build.gd` | Scenery builders: `fence_wall` (`:418-430`), `box` (`:433`), `label` (`:527`), `add_parts` (`:633`), `collider` (`:291`), `barrier` (`:705`), HOUSES/TREES/BUSHES kits (`:316-320`). |
| `scripts/model_hull.gd` | `HOUSE` hull (`:145`), `solid` collider helper (`:148`) — house collision. |
| `scripts/fx.gd` | Particle effects; kinds `boom` (`:154`), `poof` (`:162`). |
| `scripts/controls.gd` | Input action defaults; `ltw_grid` hotkey layout (`:46-54`, `:75`). |
| `scripts/camera_rig.gd` | Camera; `cursor_mode` stops orbiting (`:45-50`, `:148`). |
| `scripts/ui/hud.gd` | Main HUD; frees the mouse in cursor mode (`:967-968`). |
| `scripts/net.gd` | Networking singleton (`Net.players`, `Net.lab`, `Net.my_id`); audience filtering (`:372-373`), `is_bot` (`:419-420`). |
| `scripts/intros.gd` | ltw how-to-play card (`:180-200`). |
| `DESIGN.md` | Canonical design text (`:505-632`). |
| `lab.sh` | Lab scenario list; `mode_of` maps `ltw|ltw_*` → ltw (`:46`), ltw scenarios in the default list (`:91`), 420 s timeout for `ltw_bots`/`ltw_bots8` (`:92`), run command (`:93`). |
| `project.godot` | Jolt Physics, 60 Hz ticks (`:29-30`). |
| `tools/lab_parallel.sh` | Parallel lab runner; ltw_net/ltw_load notes (`:36-38`). |
| `tools/net_smoke.sh` | Net smoke test includes `ltw` (`:13`). |
| `tools/level_shots.sh` | Screenshot pass with `--ltw-demo` (`:21`, `:31`). |
| `tools/gen_game_sfx.py` | Generates all ltw sounds (`:463-481`). |

## State

All server-side, in `line_tower_wars.gd`:

- `lanes: Array` — one dict per yard, built by `_new_lane` (`:661-670`):
  - `pid` (negative for bot yards), `bot`, `name`, `gold` (`START_GOLD = 60` × setting, `:37`,
    `:665`), `inc` (income per payout), `lives`, `alive`, `out_at`, `lost_at`, `threat`, `worth`.
  - `kinds` / `lvls` / `busy`: `PackedByteArray` of `COLS*ROWS` — grid gadget kind, level byte
    (1-3 levels, 4/5 = branch 0/1; a busy tile packs `level | busy<<4`, `_lvl_bytes`, `:1090-1096`).
  - `towers: {cell: {k, l, cd, spent, bt, to, pay}}` — live tower records.
  - `dist` / `nxt`: flow fields from `compute_dist` / `compute_next` (`:254-297`, `:301-329`).
  - `queue` / `rq` (+ `q_t`): incoming send queue and RUSH HOUR queue; `count` = pests in lane.
  - `stock` / `st_t`: WC3-style send stock per send type — at most `stock` banked, one more every
    `rs` seconds (`_stock_tick`, `:1141-1150`; `CREEPS[k].stock/rs`, `:110-132`).
  - `res` / `res_t`: research done flags + timers per gadget kind (`_research_tick`, `:1032-1040`).
  - `race` (0 = backyard; -1 while picking), `brain` (bot scratch), `body` (a physics body stands
    in this yard), `aura` (per-tick aura effects), `tgold`, `stolen`, `rnd`.
- `creeps: Dictionary` — pest id → data (`_spawn_creep`, `:1166-1174`): `id, lane, k, x, z, hp,
  max, slow, slow_t, from` (sender lane), `hop, imm, dot, dot_t, dot_by, amp, amp_t, stun_t,
  stun_imm`. **No entity, no physics** — pure data simulated in `_creeps_tick` (`:1196-1239`).
- Awards per player (`:177-182`): `kills`, `leaks_caused`, `lives_lost`, `sent_gold`, `_tier_sent`,
  `race_kills`.
- `_winner`, `_over_why`, `_out_order` (`:170-172`) — end state; `_last_out` (`:1980`),
  `_best_of` (`:1988`).
- `_clock` — server game clock (drives unlocks, boldness, rush hour, HUD).
- `_picking` — true during the race-pick phase (`:508-514`).
- Client-only: `_vis_kinds` (per-lane grid copies for rendering), `_creeps` view dicts, `_shots`,
  `_sel` (selected cell), `_hud` (the `LtwHud` instance), ghost/highlight nodes.

## Flow

- **`_init`** (`:205-213`): title/blurb, `time_left = -1.0` (no clock), `kill_y = -8.0`,
  `cam_dist = 27`, `cam_pitch = -58`, `cam_offset = (0, 26, 22)`.
- **`settings`** (`:648-653`): pre-match rows — `gold` (NORMAL / RICH ×2, `start_gold_x`, `:657-658`)
  and the shared `bots` row.
- **`build_static`** (`:352-357`, runs on every peer): shared street + `wall_in` bounds around the
  whole strip; then `_setup_lanes(n)` (`:365-388`) builds each yard: checker lawn texture
  (`Image.create`, `:396-403`), house with `ModelHull.solid` colliders (`:424`,
  `model_hull.gd:145-148`), fences via `Build.fence_wall` (`:381-384`, `:429-430`,
  `build.gd:418-430`), Label3D yard signs (`:437-443`).
- **`server_start`** (`:460-500`): decides lane count — `MIN_LANES = 4` / `MAX_LANES = 16` (`:35-36`),
  `--lanes=N` override, lab overrides; spawns filler bots (BOTS OFF setting read at `:461`,
  `bots.gd:56-66`); opens the race-pick phase if any human is present (`_wants_pick`, `:508-514`;
  bots auto-pick in `_bots_pick_races`, `:518-521`, `_bot_race`, `:535-544`).
- **Race pick** (`:547-592`): `_s_pick(r)` RPC → `_srv_pick` validates (`:552-563`); `_pick_tick`
  counts down `PICK_T = 20` s and auto-picks stragglers (`:566-580`); `_end_pick` assigns races and
  starts the match (`:583-592`).
- **`spawn_data` / `_take_lane`** (`:778-825`): a joining human takes over the farthest bot yard;
  the yard's `pid` flips from negative to the human's id.
- **`_lanes_tick`** (`:837-852`): a leaver's yard reverts to a bot; bot yards get a physics body
  spawned as a "player" entity with a negative pid (so bots can be seen walking).
- **`server_tick`** (`:1905-1935`): labs tick; `_lanes_tick`; `_sync_tick` (late joiners, `:856-868`);
  `_mask_tick` (`:1584-1587`); during pick → `_pick_tick`, else `_sim(dt)` × `_sim_mult` (lab speed);
  `_send_creeps()` every `NET_T = 0.1` s (`:51`, `:2019-2048`); shared state (gold/lives/income/...)
  packed and sent every 0.25 s (`_shared_state`, `:2070-2104`).
- **`_sim`** (`:1938-1954`): per lane — `_work_tick` (`:967-976`), `_research_tick`, `_stock_tick`,
  `_queue_tick` (`:1177-1191`, `SPAWN_GAP = 0.4` s between gate spawns, `MAX_QUEUE = 40` jam, `:53`),
  `_creeps_tick` (`:1196-1239`), `_towers_tick` (`:1397-1499`), `_auras` (`:1371-1394`),
  `_income_tick` (`:1534-1541`), `_rush_tick` (`:1544-1576`), `_bots_tick` (`:1628-1631`),
  `_check_end` (`:1957-1976`).
- **Pathing** (static, same on every peer): `compute_dist` (`:254-297`) — 8-direction Dijkstra from
  `EXIT` over the kinds byte array, no corner cutting; `compute_next` (`:301-329`) — next-step field;
  `path_cells` (`:333-343`). `build_problem` (`:884-906`) refuses a build that would block the path
  or trap a pest on its tile. Flying pests (`fly: true`, `:114`, `:122`, `:129`) ignore the maze
  entirely (`:1218-1219`).
- **Build / upgrade / research / sell**: `build` (`:909-931`) starts a `BUILD_T = 1.5` s construction
  site (`_start_work`, `:933-943`; tile busy immediately, doesn't shoot until done, `:56-59`);
  `upgrade` (`:985-1010`) takes `UP_T = [0, 0, 2, 3, 4]` s (`:60`) — at level 3 the upgrade is into
  one of two branches and needs that gadget's research done; `research` (`:1014-1029`) is
  gold + `RESEARCH_T = 20` s per yard per gadget (`:100`); `sell` (`:1042-1070`) refunds
  `SELL_BACK = 0.75` (`:50`) of `spent`, or **cancels** a construction site for a full refund
  (`:56-58`). `_finish_work` (`:946-963`) completes and syncs the grid.
- **Sends**: `send` (`:1113-1137`) checks gold/stock/unlock, deducts, adds `inc` income, queues the
  pest(s) (`n` per send, `:110-132`) into the target lane's queue; 18 kinds in 3 tiers of 6
  (`TIER_N = 6`, `TIERS = 3`, `:133-135`), unlocked by match time (`unlock` field). `_spawn_creep`
  (`:1166-1174`) applies boldness HP scaling (`bold_at`, `:1159-1163`).
- **Combat**: `_towers_tick` (`:1397-1499`) — each finished tower cools down (`cd`), picks a target
  in range (`rng`, air check), damages via `_hurt` (`:1317-1329`) with the race `MULT` damage table
  (`ltw_races.gd:29-35`: water/impact/fire/zap/toxic vs plain/ceramic/fur/metal), then race specials
  in `_on_hit` (`:1343-1366`): chill (slow on hit), dot, amp, stun (with `stun_imm` immunity
  window). Pulse towers (kiddie pool) slow everything in radius; splash; chain zaps; bounce
  (`_bounce`, `:1503-1529`) throws a pest back up the path — `BOUNCE_IMMUNE = 3.0` s (`:54`), and
  `heavy`/`boss` pests are immune (`:121`, `:124`, `:126-131`). Auras (`_auras`, `:1371-1394`) apply
  aura/haste/gold gadget effects each tick.
- **Leaks / knock-out**: `_leak` (`:1250-1274`) — pest reaches `DOOR_Z`: victim loses `lives`,
  sender gains up to that many (capped `MAX_LIVES = 40`, `:55`), awards update, fx + sound.
  `_knock_out` (`:1277-1294`) — lives ≤ 0: yard dies, its pests vanish, `_out_order` records it,
  `_catch_up` (`:1296-1307`) re-homes its in-flight sends.
- **`is_over`** (`:1998-2001`): one alive lane left (or lab end conditions).
- **`results_text`** (`:2152-2185`): winner + awards — Tycoon (gold sent), Exterminator (kills),
  Worst neighbor (lives lost), Architect (gadgets built), Leaky (leaks caused).
- **`hud`** (`:2109-2132`): the "WHO SENDS TO WHOM" ring (3 yards per line), income countdown, next
  unlock, RUSH HOUR notice. During pick it returns empty (the race card owns the screen, `:2110-2111`).
- **`on_player_fell`** (`:2004-2006`), **`unstuck_point`** (`:4823-4827`): base-class hooks.

## Networking

The mode declares **eight `@rpc`s of its own** plus uses `game.gd`'s shared ones.

### Mode RPCs (`scripts/modes/line_tower_wars.gd`)

| RPC | Direction | Reliability | Payload / role |
|---|---|---|---|
| `_c_setup(n)` (`:360-362`) | server → all | reliable | Lane count; clients run `_setup_lanes(n)` (`:365-388`) so every peer builds the same yards. |
| `_s_pick(r)` (`:547-549`) | clients → server | reliable, any_peer | Race pick during the pick phase; validated in `_srv_pick` (`:552-563`). |
| `_c_grid(i, kinds, packed)` (`:2224-2252`) | server → all | reliable | One yard's grid changed: `kinds` (kind per cell) empty means levels-only change; `packed` carries level/busy bytes. Rebuilds that yard's visuals + path dots. |
| `_c_state(d)` (`:2255-2292`) | server → all | unreliable, ordered | Shared per-yard state at 4 Hz: gold, lives, income, alive, race, research, stock, threat — packed arrays; also updates Label3D yard signs (`:2283-2292`). |
| `_c_tell(text)` (`:2312-2315`) | server → all | reliable | Floating tell text (`_tell`, `:1590-1605`). |
| `_c_creeps(buf)` (`:2596-2656`) | server → all | unreliable, ordered | The pest packet, 10 Hz (`_send_creeps`, `:2019-2048`): **10 bytes per pest** — id u16, lane u8, kind u8, x s16 (cm), z s16 (cm), hp u8 (0-255 scale), flags u8 (slow \| hop) — then **4 bytes per shot** (lane, cell, pest id u16), max 120 shots (`_shot`, `:1331-1339`). Clients interpolate pests in `_process` (`:2699-2725`). |
| `_s_req(a, arg)` (`:3158-3160`) | clients → server | reliable, any_peer | One card action (build/upgrade/sell/research/send/branch...). Handler `_srv_req` (`:3208-3246`) with a rate limit of ~12/s burst 20 (`:3216-3222`). |
| `_s_req_many(a, cells)` (`:3163-3165`) | clients → server | reliable, any_peer | Group order (drag box / select all), max `MANY_MAX = 64` cells (`:61`); handler `_srv_req_many` (`:3170-3199`). |

Card action codes (`scripts/ui/ltw_hud.gd:75-83`): `A_BUILD = 16`, `A_UPGRADE = 32`, `A_DESELECT = 34`,
`A_ALL = 36`, `A_SEND = 48`, `A_SELL = 33`, `A_PAGE = 80`, `A_TIER = 112`; the mode adds
`A_RESEARCH = 64` (`line_tower_wars.gd:101`). A branch upgrade is encoded as `cell + COLS*ROWS`
(`:2898`, `:2912`, `:3230`). Client side: `_req` / `_req_many` (`:2888-2894`, `:3077-3084`).

### `scripts/game.gd` (shared)

| RPC / facility | Role in ltw |
|---|---|
| `_s_input` (`:690-694`) / `_s_input_ex` (`:697-705`) | Per-tick input (`m`, `r`, `aim`, `b`, `pc` press counters). ltw mostly ignores movement buttons server-side; the RTS commands ride `_s_req` instead. |
| Button bits (`:610-614`) | 1 jump, 2 grab, 4 slap, 8 use, 16 sprint... ltw masks grab\|use (bits 2\|8) for humans via `_mask_tick` (`line_tower_wars.gd:1584-1587`) so lawn clicks don't grab props. |
| `_c_snap` (`:781-799`) | Entity snapshots — only player bodies exist in ltw (30 Hz, `SNAP_INTERVAL` `game.gd:47`, chunked `SNAP_CHUNK`/`SNAP_FULL_EVERY` `:712-713`). |
| `fx` / `_c_fx` (`:1073-1084`) | `game.fx("poof"/"boom", pos)` spawns locally + broadcasts; ltw calls it at build finish (`:928`, `:963`), leak (`:1270`), knock-out (`:1291`), rejected order (`:3241`). |
| `sfx` / `_c_sfx` (`:1089-1107`) | Sound-only events; `to_pid > 0` plays as a 2D interface sound for one player (own leak alarm / payout). |
| `announce` (`:1120`) | Big announcements (yard out, RUSH HOUR). |
| `_c_hud` (`:1177-1180`) | `hud()` output (the send ring). |

Late joiners are synced by `_sync_tick` (`:856-868`): it resends grid + shared state + creeps to a
peer that just arrived. Audience filtering for bots lives in `net.gd:372-373`, `:419-420`.

## Physics and entities

- **Pests are NOT entities** (`:16-18`): pure server data (`creeps` dict) + client-drawn meshes.
  They never touch Jolt. The `ltw_load` lab asserts the whole match stays under 40 entities
  (`:3964`) — that count is player bodies only.
- **Players** are `RigidBody3D` (`player.gd`), the only physics entities. Bot yards get a bot body
  spawned as a "player" entity with a negative pid (`_lanes_tick`, `:837-852`) so bots are visible
  walking the driveway.
- **Houses**: `ModelHull.solid` colliders around the house model (`:424`, `model_hull.gd:145-148`).
- **Fences / yard dividers**: `Build.fence_wall` (`:381-384`, `:429-430`; `build.gd:418-430`) —
  collider + visual fence line; `wall_in` (`mode.gd:227-244`) bounds the play strip using
  `Build.barrier` (layer 2 player-only barriers, `build.gd:705`).
- **Gadgets block lawn tiles in the path sim, not in physics** — the maze is a byte grid; player
  bodies walk around house/fence colliders, and `_mask_tick` (`:1584-1587`) strips grab|use from
  human input so cursor clicks don't grab anything.
- Jolt Physics at 60 Hz (`project.godot:29-30`).

## Player input

RTS-style, `cursor_mode = true` (`:156`): the mouse is freed (`hud.gd:967-968`), the camera rig
stops orbiting (`camera_rig.gd:45-50`, `:148`), and `scripts/ui/ltw_hud.gd` runs the cursor, the
command card and the camera pan. **WASD still walks your kid.**

- **HUD signals** (`ltw_hud.gd:41-47`): `command` (card action + arg), `cursor`, `place`, `pick`,
  `unpick`, `pick_box`, `pick_all`. The mode connects them in `_ui_tick` / `_ui_build`
  (`line_tower_wars.gd:2813-2863`, `:3249-3273`).
- **Mouse** (`ltw_hud.gd`): LMB place/select; Shift keeps placing; drag a selection box
  (`BOX_MIN = 8` px, `:170`; box pick `:3046-3075`); double-click or Ctrl select-all of a kind
  (`:983`); RMB / Esc cancel (`:992-997`); middle-drag pans the camera (`:967-971`); wheel zooms;
  screen-edge panning (`:843-866`).
- **Keys**: 1-5 build gadgets, 7-= send pests (`KEYS`, `:66`), `` ` `` cycles send tiers
  (`:1343-1346`), B opens the scoreboard (`:1339`), F1 recenters the camera (`:998`). Optional
  grid hotkeys QWER/ASDF/ZXCV when `Controls.ltw_grid` is on (`ltw_hud.gd:70-72`,
  `controls.gd:46-54`).
- **Controller** (`ltw_hud.gd:823-884`, `:1355-1363`): right stick moves the cursor, grab = click,
  slap = cancel, D-pad navigates the card, use = press, LB cycles tier, L3 opens the board.
- **Server side**: card actions arrive as `_s_req` / `_s_req_many` (rate-limited, `:3216-3222`);
  the server re-validates everything (`build_problem`, gold, stock, range) before applying.
- Prompt chips (`prompt_for`, `:2136-2143`): "{grab} place / {slap} cancel" while placing.

## Visuals / audio

Everything is built in code — no scene files for the mode.

- **Yards**: checker lawn via `Image.create` texture (`:396-403`), house + `ModelHull` colliders
  (`:424`), fences (`:381-384`), Label3D yard signs showing name/lives/gold (`:437-443`, updated in
  `_c_state`, `:2283-2292`).
- **Towers**: `_tower_visual` (`:2454-2499`) builds each gadget from boxes/cylinders/spheres
  (`_box`/`_sph`/`_cyl` helpers, `:2335-2360`); race-specific gadget parts come from
  `Races.parts` / `Races.branch_parts` (`ltw_races.gd:242-417`); branch extras in `_branch_bits`
  (`:2503-2534`).
- **Pests**: `_creep_visual` (`:2537-2593`) — tier II/III sends reuse the tier-I model scaled (`sc`)
  and recoloured (`col`), crowned (`crown`) for kings/bosses (`vis_of`, `:139-140`). Clients
  interpolate positions between 10 Hz packets in `_process` (`:2699-2725`).
- **Path dots**: a MultiMesh redrawn whenever the grid changes (`_redraw_path`, `:2381-2389`).
- **Construction**: scaffolds + progress bars (`_scaffold`, `:2431-2451`; `work_left`, `:2422-2426`,
  client-side timing via `Time.get_ticks_msec`).
- **Ghost preview**: `_ui_ghost` (`:2933-2959`) tints green/red; `ghost_problem` (`:2963-2983`)
  explains refusals; `_make_ghost` (`:2986-3004`).
- **Selection**: highlight + range ring (`_hl_setup`, `:3791-3832`), group marks for multi-select
  (`_group_marks`, `:2755-2772`), outlines (`_outline`, `:2775-2811`).
- **Projectiles**: small balls flown to the target (`_projectile`, `:2666-2696`), driven by the
  4-byte shot records in the creep packet.
- **Icons**: card icons are 3D renders drawn once into a SubViewport (`render_icons`,
  `ltw_hud.gd:1437-1482`); mode-side helpers `_icon_tower`/`_icon_branch`/`_icon_creep`
  (`:2865-2881`).
- **Minimap**: `_map_data` (`:3750-3787`) + hover tooltips (`_ui_map_hover`, `:3140-3156`).
- **FX**: `game.fx("poof"/"boom", ...)` (`:928`, `:963`, `:1270`, `:1291`, `:3241`; kinds in
  `fx.gd:154`, `:162`).
- **Audio**: `scripts/modes/ltw_sfx.gd` maps sim events to sounds client-side — fire per damage
  type (`FIRE` map, `:14`), hit specials (`:28-42`), pest death pop + gold tick (`:46-50`),
  leak/income/research UI sounds (`:54-63`), boss truck horn (`:67-71`); 32 m near-culling (`:13`).
  `audio.gd` limits: ltw GAPS/CAPS (`:22-24`, `:33-34`), `GROUP_CAP "ltw_": 9` (`:38`), tally
  (`:44`). All sounds are generated by `tools/gen_game_sfx.py:463-481` (ltw_water/impact/zap/
  toxic/chain/boing/pop/gold/fire/hit/splash/stun/chill/income/leak/research/wave/flamingo).

## Bots

- **`ltw` is a NATIVE bot mode** (`bots.gd:30`); filler bots fill empty yards (`on()`,
  `bots.gd:56-66`; BOTS OFF setting read at `line_tower_wars.gd:461`). Bot yards run the full sim
  and get a visible body (`_lanes_tick`, `:837-852`).
- **`_bot_plan`** (`:1607-1625`): a classic WC3-style serpentine — walls on rows 8, 10, 6, 12, 4,
  14, 2, 16 with alternating gaps, specials placed in the wall middles.
- **`_bot`** (`:1634-1663`): walks the bot body to the tile it wants, then acts; writes
  `game.inputs[L.pid]` directly (bots are server-side input injection, not RPC clients).
- **`_bot_decide`** (`:1665-1697`): priority order — defence first (budget ≈ half of spending),
  launcher response when drones are incoming (`_bot_launcher`, `:1700-1714`), then economy
  (`_bot_econ`, `:1719-1735`), defend (`_bot_defend`, `:1738-1773`), tech (`_bot_tech`,
  `:1778-1806`: research then branch, a favourite branch per gadget), send (`_bot_send`,
  `:1809-1857`).
- **`_bot_send`** picks from the top two unlocked tiers, weighting sends by armour weakness via
  `_defence_vs` (`:1861-1878`); `_bot_do` (`:1881-1900`) can pile up to 9 sends onto one weak
  target.
- **Race pick**: `_bot_race` (`:535-544`) picks randomly (or forced via `_forced_race`, `:523-533`).
- **`--bot` clients** (lab-driven fake peers): `_bot_keys` (`:3155`) and random picks/presses in
  `_ui_tick` (`:3262-3272`).

## Labs

Headless scenarios, run by `lab.sh` (`lab.sh:46` maps `ltw|ltw_*` → ltw; `:91` lists them; `:92`
gives `ltw_bots`/`ltw_bots8` a 420 s timeout; `:93` runs
`godot --headless --fixed-fps 60 -- --host --port=$LAB_PORT --mode=ltw --lab=<s>`). Results print
`LAB <name> {json}` and quit (`mode.gd:721-729`).

Setup: `_lab_setup` (`:3837-3861`) reads flags `_autopilot`, `_instant`, `_quiet`, `_build_now`,
`_sim_mult`, plus `LTW_SIM` / `LTW_LANES` env vars. Lab helpers: `_lab_drag` (`:4277-4293`),
`_lab_pest` (`:4297-4302`), `_lab_key` (`:4384-4394`), `_lab_mouse` (`:4398-4414`),
`_lab_screen` (`:4418-4421`) — they inject real input events (`Input.parse_input_event`) so the
UI path is tested end-to-end.

| Lab | Lines | What it checks |
|---|---|---|
| `ltw_path` | `:3979-4021` | Dijkstra dist/next fields, path never fully blocked, flying ignores maze. |
| `ltw_kill` | `:4025-4054` | Towers kill pests, bounty/awards, leak costs lives. |
| `ltw_send` | `:4058-4086` | Send → queue → spawn → arrives in target lane; income added. |
| `ltw_econ` | `:4091-4132` | Gold, income ticks, stock refill, sell refunds. |
| `ltw_build` | `:4140-4273` | Construction sites, cancel refunds, group orders through the HUD. |
| `ltw_branch` | `:4308-4380` | Research → branch upgrade path. |
| `ltw_keys` | `:4429-4559` | RTS controls end-to-end (keys, mouse, card). |
| `ltw_tiers` | `:4565-4660` | Tier tabs + grid hotkeys. |
| `ltw_ghost` | `:4666-4725` | Ghost preview green/red + refusal reasons. |
| `ltw_tips` | `:4730-4818` | Tooltips (tower/pest/armor lines). |
| `ltw_races` | `:4833-4932` | All 5 races: stats, branches, visuals build. |
| `ltw_sfx` | `:4938-4992` | Sound mapping fires without errors. |
| `ltw_race_pick` | `:4998-5064` | Pick phase: timeout auto-pick, validation. |
| `ltw_bots` / `ltw_bots8` / `ltw_walk` | report `:3894-3936` | Full bot matches (8-35 min): winner exists, last-yard-standing, tier II used. |
| `ltw_net` | `:3937-3950` | Peak pests > 30, bandwidth < 16000 bytes/s. |
| `ltw_load` | `:3951-3966` | 16 lanes, < 40 entities, < 12000 peak bytes. |

Generic labs that run in ltw: `ltw_settings` (`lab.sh:87`), `bots_ltw` / `bots_off_ltw`
(`bots_lab.gd`), `hitbox_fit_ltw`, plus the `net:ltw` smoke (`tools/net_smoke.sh:13`) and
`--ltw-demo` screenshot pass (`tools/level_shots.sh:21`, `:31`). Parallel runner notes:
`tools/lab_parallel.sh:36-38`.

## Port risks

- **The pest sim is portable gold**: pests are plain data (`creeps` dict, `:1166-1174`) with no
  physics dependency — the maze, targeting, damage tables and sends port to Unity as pure C# with
  no engine coupling. Only player bodies need a physics engine.
- **`compute_dist` is a linear-scan Dijkstra** (`:254-297`) re-run on every grid change; fine for
  198 cells, but watch it if cell counts grow or it runs per-tick anywhere.
- **Godot-only APIs to replace**: `PackedByteArray` encode/decode (grid + creep packet,
  `:2224-2252`, `:2596-2656`), `MultiMesh` path dots (`:2381-2389`), `Label3D` with `fixed_size`
  (`:437-443`), `SubViewport` icon rendering (`ltw_hud.gd:1437-1482`), `CanvasLayer` UI,
  `Image.create` lawn texture (`:396-403`), `Input.parse_input_event` lab injection
  (`:4384-4421`).
- **`@rpc` semantics**: authority vs any_peer, reliable vs unreliable_ordered, and channel 1 for
  ordered unreliable traffic (mode RPCs above; `game.gd` snapshots). The creep packet is
  unreliable-ordered by design — losing a packet must never stall the sim (clients interpolate,
  `:2699-2725`).
- **Packet formats are hand-rolled binary**: 10 bytes/pest with hp clamped to a u8 0-255 scale and
  positions in centimetre s16 (`:2596-2656`); 4 bytes/shot capped at 120 (`:1331-1339`). Reproduce
  exactly or rewrite both ends together.
- **Rate limiting woven into the request handler**: ~12/s burst 20 on `_srv_req` (`:3216-3222`),
  `MANY_MAX = 64` on group orders (`:61`, `:3170-3199`).
- **CLI/env flags woven into gameplay**: `--lanes=N`, `--ltw-demo`, `--ltw-shot`, `--ltw-at`,
  `--ltw-pick`, `--ltw-races`, `--no-hud` (via `OS.get_cmdline_user_args`) and `LTW_DEBUG` /
  `LTW_RACES` / `LTW_SIM` / `LTW_LANES` env vars (`server_start` `:460-500`, `_demo` `:596-646`,
  `_lab_setup` `:3837-3861`). Strip or gate these in the port.
- **`Net.lab` branches** in `server_start` / `server_tick` / `is_over` and the whole lab section
  (`:3837-5064`) are test-only; remove for a release port.
- **Client-side work bars** use `Time.get_ticks_msec` (`work_left`, `:2422-2426`) — timing differs
  per platform; the server remains authoritative on completion (`_work_tick`, `:967-976`).
- **Bot input injection**: bots write `game.inputs[L.pid]` directly (`_bot`, `:1634-1663`) rather
  than going through the network stack; a Unity port needs an equivalent server-side input channel.
- **Static race tables** are built once via `_race_table` (`:693-709`) merging
  `ltw_races.gd` data into flat arrays indexed by kind — keep the kind numbering
  (`kind_for`, `:713-714`) stable since it's what goes on the wire (grid bytes).
- **Button mask semantics**: `_mask_tick` (`:1584-1587`) strips grab|use bits from human input so
  cursor clicks don't grab; the port must keep cursor input out of the physics-grab path.
- **Camera/mouse-mode handling**: `cursor_mode` (`:156`) interacts with `hud.gd:967-968` (free
  mouse) and `camera_rig.gd:45-50`, `:148` (no orbit); edge-pan and middle-drag pan live in
  `ltw_hud.gd:843-866`, `:967-971`.
- **House/fence colliders** come from `ModelHull.solid` (`model_hull.gd:145-148`) and
  `Build.fence_wall` (`build.gd:418-430`) on Godot's physics layers (1 static, 2 player-only
  barriers, `build.gd:705`, `mode.gd:227-244`); layer/mask mapping needs a Unity equivalent.