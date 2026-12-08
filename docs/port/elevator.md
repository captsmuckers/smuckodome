> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every file:line citation was verified against this clone while writing; still, spot-check before relying on a detail.

# Elevator of Doom — Unity Port Notes

## Summary

**Elevator of Doom** (`scripts/modes/elevator.gd`, 1806 lines) is a free-for-all last-rider-standing
mode. 2–16 players (`scripts/modes/lobby.gd:26`) ride a descending platform in a deep shaft. The
platform drops `floors` floors (default 10, pre-match setting 6/10/14 — `elevator.gd:183-188`,
`scripts/mode_settings_lab.gd:13`); each floor is faster than the last
(`floor_time(k) = 9.0 - 0.4*k`, `elevator.gd:1622-1623`; a full 10-floor ride ≈ 77.7 s,
`schedule_s` `elevator.gd:1615-1619`). Players fall off, shove each other, and the floor itself
cracks, tilts, and throws hijinks at them.

**Win condition** (`_check_winner`, `elevator.gd:569-586`): last rider still on the platform when
everyone else has fallen (`"last"`), or everyone falls at the same moment → last to fall wins, ties
broken by nearest the middle (`"wipe"`). A solo rider who survives to the bottom wins outright
(`"solo"`).

**Sudden death overtime**: if 2+ players are still on at ground level, the ride ends with a 20 s
overtime (`OT_MAX`, `elevator.gd:604-609`): tiles crack under everyone at `OT_CRACK*4/grid` per
second (`OT_CRACK` 0.7, `elevator.gd:612-629`). Timeout → the rider nearest the middle wins.

**Fall off → heckler balcony**: eliminated players go to a balcony around the shaft with pies and
three DOOM buttons (`DOOM_POOLS`, `elevator.gd:42-45`; 12 s per-button cooldown, 8 s shared, max 3
active — `DOOM_CD`/`DOOM_SHARED_CD`/`DOOM_MAX_ACTIVE`, `elevator.gd:42-45`, `press_doom`
`elevator.gd:1204-1213`). Pies: 2 hits = one rider back on the platform (only starters, only from
floor 3 — `comeback_open` `elevator.gd:1228-1229`, `heckler_hit` `elevator.gd:1234-1258`).

**Awards** (`results_text`, `elevator.gd:1344-1372`): the winner; **Bouncer** (most knock-offs,
4 s credit window `KO_CREDIT` `elevator.gd:46`); **Heckler of the day** (most pie hits); **Agent of
doom** (most DOOM presses); **Comeback kid** (came back from the balcony); **First off the
elevator** (shame).

**Grid size** scales with the crew: ≤4 → 4×4, ≤6 → 5×5, ≤9 → 6×6, else 7×7 (`grid_for`,
`elevator.gd:161-168`); the platform is rebuilt at start if the crew grew (`elevator.gd:488-496`).
Tile size 1.3 m (`TILE`, `elevator.gd:27`).

## Files

| File | Role |
|---|---|
| `scripts/modes/elevator.gd` | The whole mode: state, flow, events, bots, labs (1806 lines) |
| `scripts/modes/mode.gd` | Base class: hooks (`server_start`, `server_tick`, `is_over`, `build_static`, `respawn`), awards, pie stock, `lab_run/lab_tick/lab_report`, world-buttons property, unstuck |
| `scripts/game.gd` | Networking: all RPCs, snapshots, input pipeline, spawn/despawn, `finish_match`, fall checks |
| `scripts/entities/player.gd` | Player body (RigidBody3D capsule), input bits, slap, net_flags, puppet mode |
| `scripts/entities/kinematic.gd` | `AnimatableBody3D` entity: platform tiles, frame, rails, caps, gauge (net_flags bit 0 = tint) |
| `scripts/entities/prop.gd` | `RigidBody3D` props: pies, bees, piano, fridge, uncle, dummy, tile debris |
| `scripts/world_buttons.gd` | The DOOM button system: layer-23 picker, reach/sight/cooldown, RPCs |
| `scripts/build.gd` | Geometry helpers (`box`, `cyl`, `label`, `model`, `add_parts`) — levels built from code |
| `scripts/bot_brain.gd` | Shared bot helpers: `skill`, `reaction`, `aim_error`, `steer`, `press`, `mem` |
| `scripts/bots.gd` | Generic filler bots (`FILL_TO 4`, `bots.gd:27`) driven by `mode.bot_input` |
| `scripts/bots_lab.gd` | `bots_elevator` / `bots_off_elevator` labs |
| `scripts/spectator.gd` | `drive_net_bots` (`spectator.gd:224-234`): `--bot` clients driven by `bot_input` |
| `scripts/press_track.gd` | Loss-proof press counters (`pc`/`gd`/`td`) sent with input |
| `scripts/controls.gd` | Input map (WASD, Space, LMB grab, RMB slap, E use, Shift sprint; `controls.gd:9-36`) |
| `scripts/intros.gd` | How-to-play card (`intros.gd:43-56`) |
| `scripts/clips.gd` | Pre-match clip config (`clips.gd:32`: rev 2, start_at 10) |
| `scripts/mode_settings_lab.gd` | `elevator_settings` lab (`mode_settings_lab.gd:13`, probe at 98-99) |
| `lab.sh` | `elev_*` → elevator mode mapping (`lab.sh:22`), lab list (lines 91-92) |
| `audio/ding/ding_0.ogg`, `ding_1.ogg` | Floor-bell sounds (binary; not opened — verified by directory listing) |
| `ui/levels/elevator.png` | Vote tile image (binary; not opened) |
| `audio/music.txt:26` | "Hot Pursuit" — Kevin MacLeod, CC BY 4.0 (elevator music set) |

No `scripts/modes/elevator/` helper directory exists; the mode preloads only `scripts/bot_brain.gd`
(`elevator.gd:1632`) and inherits `scripts/modes/mode.gd`.

## State

All in `elevator.gd`. Key state (server-authoritative; clients get nothing but snapshots/HUD):

- **Ride**: `floor_n` (current floor 0..floors), `floor_t` (time on current floor), `schedule_s`
  (precomputed per-floor durations, `elevator.gd:1615-1619`), `platform_y` (derived from
  `floor_n - eased progress`), `riding` (Dictionary pid → true), `begun` (past the safety demo).
- **Platform**: `tiles` (Dictionary of Vector2i → kinematic entity), `tile_crack` (crack progress
  per tile), `tile_gone`, `rails` (per-side rail entities), `frame`, `counterweight`, `gauge_ball`,
  `needle`, `doom_caps` (3 cap entities per DOOM button).
- **Phase**: `"demo"` → `"ride"` → `"freefall"` → `"settle"` → `"overtime"` → done. Freefall state:
  `free_t`, `free_v`, `settle_t` (`_start_freefall` `elevator.gd:947-954`, `_tick_freefall`
  `elevator.gd:957-976`).
- **Overtime**: `ot_t` (counts down from `OT_MAX` 20), `ot_crack` (`elevator.gd:604-629`).
- **Hecklers**: `balcony` (pids on the balcony), `pie_hits`, `doom_presses`, `comebacks`,
  `knocked_off` (Bouncer credit, `KO_CREDIT` 4.0 s `elevator.gd:46`), `first_off` (shame).
- **Events**: `event_bag` (shuffled 19-event bag, `_next_event` `elevator.gd:979-987`), `event_name`,
  `event_t`.
- **Lab**: `lab` (scenario name from `Net.lab`), `lab_m` (metrics dict), `lab_crew`
  (`_lab_crew` `elevator.gd:171-179`).
- **Doom buttons**: `doom` (per-button state: cooldown, active), `DOOM_POOLS` (`elevator.gd:42-45`).

## Flow

1. **`_init`** (`elevator.gd:191-200`): camera setup — `cam_pitch` -42, `kill_y` -3.0, `cam_fixed`,
   `cam_focus` (0, 0.5, -1), `cam_offset` (0, 9.5, 9); `cam_dist` = 10 + (grid-4)*1.4
   (`elevator.gd:206`).
2. **`build_static`** (`elevator.gd:251-295`, every peer, deterministic): shaft walls (`wall_in`
   `elevator.gd:252`), shaft boxes (`elevator.gd:253-256`), balcony (`elevator.gd:257-265`), DOOM
   buttons + LEDs (`elevator.gd:266-275`), gauge/dial (`elevator.gd:276-284`, `_dial_marks`
   `elevator.gd:300-309`), client-only scrolling stripes (`elevator.gd:289-295`).
3. **`server_start`** (`elevator.gd:335-347`): `_build_platform` (`elevator.gd:355-387`) — frame with
   cables + green ring, tiles, rails, weight dot; counterweight, gauge_ball, needle, 3 doom_caps.
4. **`on_player_spawned`** (`elevator.gd:420-426`): riders spawn on the platform before `_begun`;
   late joiners go straight to the balcony as eliminated.
5. **Safety demo** (`DEMO_TIME` 9.0, `elevator.gd:654-677`): a crash dummy rides the first floor and
   gets launched off (`_tick_demo`); after the demo `_send_dummy_to_balcony` (`elevator.gd:680-688`).
   Slap is disabled for riders on the first floor via `button_mask = (-1 & ~4)` (`elevator.gd:512`).
6. **`server_tick`** (`elevator.gd:469-476`) → `_tick` (`elevator.gd:479-563`):
   - `_move_platform` (`elevator.gd:692-758`): weight moment from RigidBody3D entities on the
     platform (`elevator.gd:701-710`), tilt `TILT_PER_M` 12°/m scaled by 2.6/half, `TILT_MAX` 26,
     `TILT_ALL` 28, shake, slide `SLIDE` 2.5 downhill force (`elevator.gd:744-753`), rails drop at
     floor 5, counterweight spin = speed/20 (`elevator.gd:743`).
   - `_tick_tiles` (`elevator.gd:761-813`): crack warn `CRACK_TIME` 1.8 → `_drop_tile`
     (`elevator.gd:875-885`) spawns a 40 kg debris prop; trap-door hinge; lava tiles.
   - `_tick_hazards` (`elevator.gd:894-944`): grease/wind/bounce/beam/lava/uncle.
   - `_tick_hecklers` (`elevator.gd:1149-1163`): LED updates; pies restock every 2 s
     (`elevator.gd:521-526`, `mode.gd:666-678`).
   - Floor countdown (`elevator.gd:542-563`): ding sfx (`elevator.gd:552`), events via `events_for`
     (`elevator.gd:648-649`), rail_gone at k==5 (`elevator.gd:558-560`), cracks from k≥2
     (`elevator.gd:561-563`).
7. **Freefall** (`_start_freefall` `elevator.gd:947-954`): gravity_scale 0.45 on everything;
   `_tick_freefall` (`elevator.gd:957-976`): SLAM announcement, settle `SETTLE_TIME` 2.5.
8. **Overtime** (`elevator.gd:531-538`, `612-629`): as in Summary.
9. **`is_over`** (`elevator.gd:1261-1286`) → `game.gd finish_match` (`game.gd:427-438`) → results
   card → lobby after `RESULTS_TIME` 10 s (`game.gd:49`, `388-392`).

**Events** (19, `elevator.gd:15-18`; bag shuffle `_next_event` `elevator.gd:979-987`; implemented in
`_event` `elevator.gd:1000-1144`): BEES (ai "bee"), PIANO (200 kg), TILT, EARTHQUAKE, MARIACHI
(ai "hop"), GREASED FLOOR (`set_slippery`), NO RAILINGS, BOWLING BALL RAIN, FRIDGE (120 kg, model
`furniture/kitchenFridge`), WIND, LOW BEAM (kinematic beam, jump it), TRAP DOOR, BOUNCY FLOOR,
BEACH BALLS, LARGE UNCLE (150 kg, model `characters/character-male-e`, driven by the mode
`elevator.gd:933-944`), FLOOR IS LAVA, TELEPORTER MALFUNCTION, SEESAW, OVERWEIGHT.

## Networking

The mode defines **no `@rpc` functions of its own** — all networking lives in `game.gd`,
`world_buttons.gd` and `player.gd`. Server-authoritative: clients send input, receive snapshots,
HUD, announcements, effects.

### game.gd RPCs

| RPC | Auth | Reliability | Payload / notes |
|---|---|---|---|
| `_c_load_mode(id)` | authority | reliable | `game.gd:213` — start a mode |
| `_c_spawn(id, kind, xf, data)` | authority | reliable | `game.gd:250` — spawn an entity |
| `_c_despawn(id)` | authority | reliable | `game.gd:289` |
| `ask_end_match()` | any | reliable | `game.gd:451` |
| `pregame_ask(what)` | any | reliable | `game.gd:585` |
| `_s_input(m, r, aim, b)` | any | unreliable_ordered 1 | `game.gd:690` — legacy input |
| `_s_input_ex(m, r, aim, b, o, pc, d)` | any | unreliable_ordered 1 | `game.gd:697` — move, raw stick, aim, button bits, camera origin, press counters |
| `_c_snap(ids, f, fl)` | authority | unreliable_ordered 1 | `game.gd:781` — 30 Hz snapshots, `SNAP_CHUNK` 32, full every 30, `SNAP_JUMP` 8 m teleport (`game.gd:778`, `789`) |
| `_c_fx` | authority | unreliable | `game.gd:1080` |
| `_c_sfx` | authority | unreliable | `game.gd:1102` |
| `_c_announce(text, big)` | authority | reliable | `game.gd:1126` |
| `_c_board` | — | — | `game.gd:1138` — lobby only |
| `_c_results` | — | — | `game.gd:1154` |
| `_c_card(d)` | — | — | `game.gd:1171` |
| `_c_hud(h)` | authority | unreliable_ordered 1 | `game.gd:1177` — 5 Hz (`HUD_INTERVAL` 0.2, `game.gd:48`) |

### world_buttons.gd RPCs (DOOM buttons)

| RPC | Auth | Reliability | Notes |
|---|---|---|---|
| `s_press(tid, bid)` | any | reliable | `world_buttons.gd:591` — client asks to press |
| `s_hover(key)` | any | reliable | `world_buttons.gd:599` |
| `s_hello()` | any | reliable | `world_buttons.gd:605` — client announces itself |
| `_c_press(key, pid)` | authority | reliable | `world_buttons.gd:641` |
| `_c_nope` | authority | reliable | `world_buttons.gd:649` |
| `_c_led` | authority | reliable | `world_buttons.gd:656` |
| `_c_leds` | authority | reliable | `world_buttons.gd:661` |
| `_c_flash` | authority | reliable | `world_buttons.gd:667` |

### player.gd RPCs

| RPC | Auth | Reliability | Notes |
|---|---|---|---|
| `_s_have_body()` | any | reliable | `player.gd:284` — client got its body |
| `_c_feedback(word, snd)` | authority | reliable | `player.gd:799` — knockback feedback |
| `_c_hand(h)` | authority | unreliable_ordered 2 | `player.gd:2084` — hand/grab state |

### Quirks to port

- **Clients read FLOORS back from the HUD**: `game.hud.last_hud.elev_fl` (`elevator.gd:315-317`;
  `hud()` sends `"elev_fl"` at `elevator.gd:1301`; `hud.gd:732-736` stores `last_hud`). The client
  does not know `floors` any other way — a quirky coupling the Unity port can fix with a proper
  mode-info message.
- **Late joiners** are caught up via spawn_log replay (`game.gd:327-335`).
- **Input masking**: a world-button click must not also grab — `wb_pre`/`wb_post`
  (`world_buttons.gd:382-421`, called via `mode.gd:826-844` from `game.gd:368`, `380`).
- **Press counters** `pc`/`gd`/`td` (`press_track.gd:9-27`) make taps loss-proof across dropped
  packets.

## Physics and entities used

- **Platform**: NOT one physical body. Each tile is a `kinematic.gd` entity (`AnimatableBody3D`,
  `kinematic.gd:1`) whose `global_transform` is set every server tick from
  `platform_xf = Transform3D(Basis.from_euler(t_all), shake)` (`elevator.gd:724`). Tiles are
  1.26×0.3×1.26 boxes (`elevator.gd:390-391`). The frame, rails, caps, counterweight, gauge_ball and
  needle are the same kinematic entity type.
- **Players**: `RigidBody3D` capsule, radius 0.38, height 1.7, mass 60, friction 0.8,
  `collision_mask` 3 (layer 2 = player-only barriers; pies fly over them, people can't —
  `player.gd:250-263`, `Build.barrier` `build.gd:705-716`).
- **World-button pickers**: layer 23 (`LAYER := 1<<22`, `world_buttons.gd:52`).
- **Props** (`prop.gd`, RigidBody3D): pies (splat=true, `mode.gd:674-677`), tile debris (40 kg,
  `elevator.gd:883-884`), crash dummy (model `characters/character-male-c`, mass 110, `lock_tilt`;
  balcony copy frozen → `FREEZE_MODE_STATIC`, `prop.gd:130-132`), bees, piano (200 kg), fridge
  (120 kg), uncle (150 kg), beach balls, bowling balls.
- **No joints, no vehicles** in this mode.
- **kill_y** -3.0 (`elevator.gd:191-200`): `game.gd _check_falls` (`game.gd:599-607`) — players
  below kill_y → `on_player_fell`; props below kill_y-10 → `on_prop_fell` (`elevator.gd:453-457`).
- **Jolt Physics, 60 Hz** (`project.godot:29-30`).
- **Slippery tiles**: friction 0.03 + net_flags bit 0 tint (`kinematic.gd:45-49`, `60-65`;
  `_flag`/`_reskin` `elevator.gd:816-829`).
- **Freefall**: per-body `gravity_scale` 0.45 (`elevator.gd:947-954`).

## Player input used

- **Button bits** (`game.gd:610-614`): 1 jump, 2 grab, 4 slap, 8 use, 16 sprint.
- **Elevator uses**: move (stick/WASD), jump, slap (shove rivals), grab (+use for DOOM buttons —
  `MASK := 2|8`, `world_buttons.gd:56`), aim `"a"` + camera origin `"o"` for pies and buttons.
- **Bindings** (`controls.gd:9-36`): WASD, Space, LMB grab, RMB slap, E use, Shift sprint.
- **Slap** (`player.gd:583-586`, `_slap` `player.gd:1996-2014`): impulse
  `(facing*6.0 + UP*2.5) * mass` on players, `knock(0.8)` unless slap-immune; `slap_cd` 0.4.
  Disabled for riders on the first floor via `button_mask` (`elevator.gd:512`).
- **Prompt** (`prompt_for`, `elevator.gd:1304-1314`, called from `player.gd:2539-2540`): DOOM button
  prompts on the balcony.
- **Intro card** (`intros.gd:46-47`): how-to-play text.
- **cam_fixed** (`elevator.gd:320`): only hides the crosshair for riders (`crosshair.gd:32`) — the
  camera is still the normal third-person rig (`camera_rig.gd:112-115`).
- **net_flags bit 8** = eliminated (`player.gd:311`).

## Visuals/audio built

- **Geometry**: `Build.box/cyl/label/model/add_parts` (`build.gd`) — everything from code. Models
  used: `furniture/trashcan`, `furniture/plantSmall1`, `characters/character-male-c/a/d`,
  `characters/character-female-b/e`, `furniture/kitchenFridge`.
- **FX kinds**: poof/boom/impact_heavy/splat (`fx.gd:134-183`, `prop.gd:272`).
- **Sounds**: `"ding"` floor bell (`elevator.gd:552`; `audio/ding/ding_0.ogg` + `ding_1.ogg`),
  click/clunk for buttons (`world_buttons.gd:653`, `685`).
- **Music**: "Hot Pursuit" — Kevin MacLeod, CC BY 4.0 (`audio/music.txt:26`, `music.gd:39-53`).
- **Lighting preset** (`lighting.gd:36-37`): high sun (sun_rot -72,30,0), warm spot over the
  platform (pos (0,10.5,3.5), color (1,0.82,0.6), energy 5, range 18, angle 38).
- **HUD** (`elevator.gd:1289-1301`): title "ELEVATOR OF DOOM", chips "FLOOR %s · %d ON", center
  "FREE FALL!" / "SUDDEN DEATH", timer = `ot_t` in overtime.
- **Announcements**: SAFETY DEMO, GOING DOWN, FLOOR n, event names, SUDDEN DEATH,
  THE CABLE SNAPPED! FREE FALL!, SLAM!, "%s OUT", "%s WINS", "%s IS BACK", etc.
- **Vote tile**: `ui/levels/elevator.png` (binary, not opened).
- **Clip config** (`clips.gd:32`): rev 2, start_at 10.

## Bots

- **`bot_input`** (`elevator.gd:1637-1646`) → two brains:
  - **`_bot_ride`** (`elevator.gd:1649-1718`): walk uphill against the tilt, dodge cracked/trap/lava
    tiles after `BotBrain.reaction`, jump the beam, fight rivals nearer the edge, slap (bit 4 via
    `BotBrain.press`); skill 0.35–1.0.
  - **`_bot_heckle`** (`elevator.gd:1721-1780`): fetch a pie from `_pie_pile`, `throw_at` with
    `aim_error`, walk to a DOOM button via `BotBrain.steer`, then `buttons.aim_at` + `buttons.press`
    (`elevator.gd:1751-1752`).
- **Filler bots**: `bots.gd` `FILL_TO 4` (`bots.gd:27`), fill (`bots.gd:98-124`), drive
  (`bots.gd:128-140`) — every game fills empty slots when BOTS is ON.
- **`--bot` clients**: `spectator.gd:224-234` `drive_net_bots` — the server drives them with
  `mode.bot_input`.
- **Lab balancing bots**: `_lab_bots` (`elevator.gd:1562-1611`).

## Labs

Run with `./lab.sh <name>` (`lab.sh:22` maps `elev_*` → elevator; list at `lab.sh:91-92`).
`lab_report` prints `LAB <name> {...}` and quits (`mode.gd:721-729`).

| Lab | What it checks | Code |
|---|---|---|
| `elev_tilt` | lean measurements | `elevator.gd:1407-1414`, `1449-1462` |
| `elev_tiles` | crack under host | `elevator.gd:1415-1418`, `1463-1478` |
| `elev_run` / `elev_crowd` / `elev_mid` / `elev_ffa` | full rounds (metrics `elevator.gd:1265-1278`; `elev_ffa` requires `knocked_off` non-empty) | `elevator.gd:1419-1420` |
| `elev_demo` | dummy to balcony | `elevator.gd:1426-1427`, `687-688` |
| `elev_events` | each hijink in turn on one floor | `elevator.gd:1428-1430`, `1507-1522` |
| `elev_heckle` | real button press path | `elevator.gd:1431-1435`, `1523-1557` |
| `elev_ot` | floor_n=1 → straight to sudden death | `elevator.gd:1421-1425`, `1274-1276` |
| `elev_bots` | bot_input brain (t=420) | `elevator.gd:1479-1485`, checks `1280-1283` |
| `elev_calm` | in code (`elevator.gd:1419`, `1479`) but NOT in the lab.sh list | — |
| `bots_elevator` / `bots_off_elevator` | bots appear / never appear | `bots_lab.gd:45-99` |
| `elevator_settings` | floors setting: 6/10/14 → probe `floors`/`floor_n`/`hud_fl` == 6 after reload | `mode_settings_lab.gd:13`, probe `98-99` |

Lab crews: `_lab_crew` (`elevator.gd:171-179`).

## Port risks

1. **The platform is scripted kinematic transforms, not one physical body** (`elevator.gd:724`).
   Tilt + shake are applied per-tile; riders must ride along. In Unity, replicate with
   `Rigidbody.MovePosition`/kinematic bodies per tile, or one parented platform — but note the
   per-tile crack/drop logic assumes independent tiles.
2. **Jolt vs PhysX**: friction (0.8 player, 0.03 greased), stacking, and the slide force
   (`elevator.gd:744-753`) will feel different. The tilt model (12°/m, max 26°, all 28°) and the
   downhill slide are tuned to Jolt's contact model.
3. **Per-body `gravity_scale` 0.45 in freefall** (`elevator.gd:947-954`): Unity Rigidbody has no
   per-body gravity scale — use a global gravity change or per-body force compensation.
4. **Slap velocity override after impulse** (`elevator.gd:640` after `player.gd:2006`): the mode
   overrides the slap impulse for its own knock-off credit — order matters.
5. **Tile reskin = despawn + respawn** (`elevator.gd:824-829`): greased/lava tiles are rebuilt, not
   tinted in place. Unity can tint in place, but keep the net_flags bit-0 tint semantics.
6. **Player controller feel**: self-righting torque (`player.gd:407`), slippery accel 0.8
   (`player.gd:445-447`), coyote time / jump buffer — all tuned; a Unity CharacterController or
   Rigidbody rework changes the whole game feel.
7. **World-button layer/raycast/input masking**: layer 23 picker (`world_buttons.gd:52`),
   reach/sight/cooldown, and the click-must-not-grab masking (`world_buttons.gd:382-421`).
8. **Press counters** (`press_track.gd`): loss-proof taps — the Unity netcode must reproduce the
   `pc`/`gd`/`td` scheme or taps get eaten by packet loss.
9. **Snapshot chunking/delta/teleport**: `SNAP_CHUNK` 32, full every 30, `SNAP_JUMP` 8 m
   (`game.gd:778-789`).
10. **net_flags bitmask semantics** (`player.gd:311`): bit 0 grabbed, 1 knocked, 2 slap anim,
    3 eliminated, 4 vehicle, 5 climbing, 6 shadow, 7 jump, 8+ shown eid.
11. **Puppet exponential lerps** (`kinematic.gd:52-57`, `player.gd:305-308`) + physics
    interpolation InterpGuard (`game.gd:864-887`).
12. **Client reads FLOORS from the HUD dict** (`elevator.gd:315-317`): quirky coupling; fix with a
    proper mode-info message in the port.
13. **Lab dummies are player entities** with peer ids 901+ not in `Net.players`
    (`elevator.gd:1402`, `mode.gd:283-287`).
14. **Unstuck** uses ray + capsule shape queries (`mode.gd:774-798`).
15. **`build_static` must be deterministic on every peer** (`mode.gd:2-3`) — same seed, same order.
16. **Counterweight-spin-carries-speed trick** for client stripe scrolling (`elevator.gd:33`,
    `327-332`, `743`): the counterweight's spin rate encodes ride speed; clients read it to scroll
    the shaft stripes.