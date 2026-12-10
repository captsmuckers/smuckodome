# Unity port, phase 4: every game mode, cut into cards

Written 2026-12-09 (Godot master 42be3319, Unity branch `origin/unity-first-open` at 3e2e7f61 = phase 2 steps 1-8).
This is the plan for the work after the Sprinkler Jump slice (port/PHASE2.md 4.3, steps 9-12). From 2026-12-11 most
of it is done by the local model (Qwen 35B through opencode, one card at a time, gated by a test) with short Claude
sessions for the M/L cards and reviews. Every card names its GDScript source as `file:line`, its target, the test
that proves it, what it needs first, a size and a machine.

Contents: 0 How to use this file. 1 Shared Unity pieces still missing. 2 Mode order. 3 The modes, one section each.
4 Not ported in phase 4. 5 Totals.

---

## 0. How to use this file

### 0.1 Before phase 4 starts

Phase 2 must be finished: steps 9 (round machine + Sprinkler Jump), 10 (pre-match ready-up), 11 (results card + back
to the yard) and 12 (the two-process slice). Those steps fill most `NotImplementedException` bodies in
`Game/Modes/ModeBase.cs` / `RoundModeBase.cs` (Players, PNameOf, Everyone, SpawnData, Configure, ServerTick, the
IRoundHost members) and the kinematic entity (the sprinkler arm). Section 1 lists only what is still missing after
step 12; where a card may already have been done by step 9-12, it says **verify** (open the file: if the body is
there, mark the card done).

The pure rules of 13 modes are already in `port/core/Modes/<Mode>/` (INVENTORY "Phase 4 pure parts"). Two are still
stubs waiting for their local-model cards: TugOfWar (cards 84/85) and PatioPanic (82/83). Run those first; they are
VM cards with golden tests already written.

### 0.2 Card ids, sizes, machines

- **Id**: `P4-S-<GROUP>-NN` for shared pieces (section 1), `P4-<CODE>-NN` for a mode (section 3). NN is the build
  order inside the group.
- **Size**: **S** = one target file, <= ~250 source lines, a test that exists or that the card writes from a given
  lab, no new interface: a local-model card. **M** = 250-600 lines, or 2-3 files, or a judgement call: a Claude card
  (or split it into S cards first). **L** = design work or more: Claude only, and the card says how to split it.
- **Machine**: **VM** = .NET only: `port/core` + `port/tests`, `dotnet test` headless, the existing local-model
  runner (smuckodome-llm-runner, HARNESS.md loop). **PC** = needs the Unity editor (compile the Unity assemblies, run
  PlayMode/EditMode tests). PC cards run in a Claude session on the PC, or by the local model once P4-S-RUN-01 gives
  it a pass/fail gate there (the PC is on the same subnet as halo; the VM reaches halo through devgate).
- **Exporter cards** (`... exporter + golden`) build a Godot golden-data area with `tools/port_export/` (pattern:
  `tools/port_export/_cut.gd` cuts the real functions out of game.gd, fakes record engine calls in order). They are
  Claude work (M, VM: Godot is still installed on the VM) and must land before the local-model port cards that use
  their area.

### 0.3 The card text the local model receives

The card format of docs/designs/unity_port_plan.md "The task card" (Source pasted, Target, given interfaces, behaviour
to keep, tests, do-not list, UNSURE list), with CONVENTIONS.md and CHEATSHEET.md pasted. The rows below are the
index: the person (or Claude) who hands a card out pastes the cited line ranges and the signatures of the
dependencies into that template. A PC card also gets `Modes/Template/TemplateMode.cs` pasted as the worked example
of a ported mode, and one existing PlayMode test class (`Tests/PlayMode/LobbyLabTests.cs`) as the pattern for labs.

### 0.4 How a Godot lab becomes a Unity test

Each mode's labs are listed in its META `"labs"` and implemented inline in game.gd (`Net.lab`, `lab_m`,
`lab_report()`). Two kinds:
1. **Pass/fail labs** (they set `"FAIL"` in `lab_m`): the Unity test reproduces the set-up (same bots, same scripted
   inputs, same lab branch in the mode) and asserts the same condition. The lab branch inside the mode class stays
   (port it as written, gated on `Game.Roster.Lab`), exactly as Godot does.
2. **Report-only labs** (they print numbers; lab.sh or a person judged them): record the Godot numbers once with
   P4-S-RUN-03 into `port/golden/labs/<lab>.json`, then the Unity test asserts each number within the tolerance the
   card states (default: the PHASE2 2.5 rule, physics values within 10 % until retuned, counts exact).
Every test runs headless (`-batchmode -nographics`) on `LAB_PORT` 7800-7999. The `<id>_settings` lab of every round
game is one shared parameterised test (P4-S-LAB-02).

---

## 1. Shared Unity pieces still missing

Ordered by group; inside a group, by id. Waves (section 2) say which groups must land before which modes.

### 1.1 Test loop (do first)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-RUN-01 | tools/unity_smoke.sh (branch unity-first-open), port/HARNESS.md loop | `tools/unity_gate.sh`: `Unity -batchmode -nographics -runTests -testPlatform PlayMode -testFilter <Class>` -> parse the NUnit XML -> one `GATE <class> PASS/FAIL n/m` line (the dotnet gate's format) | run it on `ProfileLabTests` (pass) and on a deliberately failing filter | phase 2 done | M | PC |
| P4-S-RUN-02 | tools/unity_smoke.sh; tools/net_smoke.sh | `tools/unity_smoke.sh --mode=<id> --bots=N --secs=S`: dedicated server + N `--bot` clients, fails on any exception or missing `joined (peer` line, prints the results card | `--mode=sprinkler_jump --bots=3` passes | P4-S-RUN-01 | S | PC |
| P4-S-RUN-03 | lab.sh:1-94 (scenario -> mode map :1-60) | `tools/lab_baseline.sh <lab>...`: runs `./lab.sh <lab>` headless on the VM (Godot 4.7.2) and writes the `LAB <name> {...}` JSON to `port/golden/labs/<lab>.json` | run on `tape`, `drive`, `sj_jump`; files match the printed lines | - | S | VM |
| P4-S-RUN-04 | scripts/modes/lab.gd:1-80 (timeline runner), scripts/modes/round_lab.gd:25-117 (`_bots`, `_spawn`, `_check`, `_wait`, `_until`, `_play_round`, `_finish`) | `Tests/PlayMode/Support/LabHarness.cs`: start a host session with `--lab=<name>`, wait for N ticks / a condition / the `LAB` line, compare with a baseline JSON | used by every lab card; self-test on `sj_jump` | P4-S-RUN-01 | M | PC |

### 1.2 Framework bodies left after phase 2 (S-FW)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-FW-01 | scripts/modes/mode.gd:227-280 (`wall_in`, `wall_in_level`, `level_box`, `reset_prop`) | `Game/Modes/ModeBase.cs` (those 4 bodies) | port of scripts/wall_audit.gd:36-193 as `Tests/PlayMode/WallAuditTests.cs` on the Template mode (`walls_<mode>` labs later reuse it) | P4-S-BLD-01 | S | PC |
| P4-S-FW-02 | mode.gd:347-349 `furniture`, :513-530 `everyone`/`team_ids`, :646-665 `team_spawn_data`/`team_players`, :561-564 `give_vehicle` | ModeBase.cs | `team_id_*` labs (lab.sh) via LabHarness: every player's team matches the plan | phase 2; `give_vehicle` after P4-S-VEH-02 | S | PC |
| P4-S-FW-03 | mode.gd:666-699 `stock_pies`, `count_pie_hit` | ModeBase.cs | `bumper_pies` (games/bumper) once Bumper lands; before that a PlayMode case: a stocked pie hits a dummy and counts | P4-S-PROP-02 | S | PC |
| P4-S-FW-04 | mode.gd:739-821 (`unstuck_point`, `unstuck_allowed`, `unstuck`, `safe_spot`, `standing_spot`), round_mode.gd:718-725; scripts/bugs.gd:240-256 (the request) | ModeBase.cs, RoundModeBase.cs, `Game/UnstuckRequest.cs` (msg) | `unstuck_<mode>` labs (scripts/bugs_lab.gd) on Template, then per mode | P4-S-FW-01 | M | PC |
| P4-S-FW-05 | round_mode.gd:411-421 `level_seed_for`; scripts/procgen/level_seed.gd (141: pick/label pure, the handshake engine) | `Core/Procgen/LevelSeed.cs` (pick, label) + `Game/World/LevelSeedSync.cs` (the seed message before BuildStatic) | pure: golden area `level_seed` (VM, exporter in the card); net: `gn_seed_net` (games/grandmas_nap) both peers build the same layout hash | - | M | VM+PC (split: 05a VM S, 05b PC S) |
| P4-S-FW-06 | scripts/prematch.gd:594-613 `_practice_in`, :747-910 practice (tick, start_now, end_practice, votes, back_to_screen, abort/restart, hud); round_mode.gd:564-579 | `Game/Prematch.Practice.cs` (partial of the step-10 class) | scripts/practice_lab.gd `_practice_lab` :103-145, `_rounds_lab` :146-182, `_cap_lab` :183-210, `_replay_lab` :242-265 | phase 2 step 10 | M | PC |
| P4-S-FW-07 | scripts/prematch.gd:373-488 `ask` (host/settings requests), :520-593 practice vote, :682-721 away | `Game/Prematch.Requests.cs` | prematch_lab.gd `_force_lab` :218-237, `_off_lab` :238-255, `_afk_lab` :391-435, `_away_lab` :585-611, `_pv_settle_lab` :681-701 | phase 2 step 10 | M | PC |
| P4-S-FW-08 | scripts/bots.gd:1-146 fill/drive engine part; scripts/bot_brain.gd:100-159 stuck/unstuck on the mode node; round_mode.gd:685-717 `_spawn_bots`/`_drive_bots` (verify: step 9 does Sprinkler Jump's) | `Game/Bots/BotDriver.cs` (general fill + unstuck) | scripts/bots_lab.gd:28-157 as `BotsLabTests` parameterised by mode (`bots_<mode>`, `bots_off_<mode>`) | P4-S-FW-04 | S | PC |

### 1.3 Build helpers and placeholder art (S-BLD)

`Game/World/Build.cs` is all stubs today (LobbyMode builds its ground directly). Every mode's BuildStatic needs it.

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-BLD-01 | scripts/build.gd:291-304 `collider`, :418-432 `fence_wall`, :433-461 `box`, :462-492 `cyl`, :514-520 `wall`, :521-526 `ramp`, :705-716 `barrier`; :108-120 `mat` (flat colour only: no toon, outline or textures until the art redesign) | `Game/World/Build.cs` (primitives) | `Tests/EditMode/BuildTests.cs`: sizes/positions/yaw through GdSpace, Barrier layer 6, `collide=false` has no collider (verify: step 9 may have done box/cyl for Sprinkler Jump) | - | S | PC |
| P4-S-BLD-02 | build.gd:305-325 `fence_line`, :326-366 `surround` (seeded scenery), :367-417 `cam_block`/`cam_clear` | Build.cs | EditMode: `surround(seed 1)` gives the same object count and transforms as the Godot export of the same call (golden area `build`, P4-S-BLD-06) | P4-S-BLD-01, P4-S-BLD-05 | S | PC |
| P4-S-BLD-03 | build.gd:527-554 `label`, :555-561 `text_size`, :562-573 `fit_font`, :574-599 `board`, :600-604 `banner`, :605-615 `paint`, :616-632 `hint`/`fade_near` | Build.cs (TextMeshPro 3D, CONVENTIONS "UI") | EditMode: billboard flag, board size from text, fit_font never exceeds the box | P4-S-BLD-01 | S | PC |
| P4-S-BLD-04 | build.gd:633-687 `add_parts`, :688-701 `parts_radius` (part dicts: box / cyl / sphere / model) | Build.cs | EditMode: a 3-part prop gets 3 visuals + colliders; `PartsRadius` equals the golden value | P4-S-BLD-01 | S | PC |
| P4-S-BLD-05 | scripts/models.gd:14-21 `path_of`/`exists`, :95-149 `bounds`/`size_of`/`place`, :171-190 `fit_scale`; scripts/model_hull.gd:29-99 `shapes` | (a) `tools/port_export/models.gd` -> golden area `models`: for every model a mode names (`Build.model`, `"model": "kit/name"`), its AABB size and offset; (b) `Build.Model` = a tinted box of that size at that offset (placeholder until the art redesign), hulls = that box | (a) VM: the export lists every model name found by grep in games/ and scripts/modes/; (b) EditMode: `Build.Model("suburban/fence", ...)` box size equals the table | P4-S-BLD-01 | M (a) + S (b) | VM (a), PC (b) |
| P4-S-BLD-06 | build.gd:69-93 `surface_of` (colour -> surface sound name) and the `surround` scenery choice (pure part of :326-366) | `Core/World/BuildRules.cs` | golden area `build` (exporter in the card: call the statics over a colour grid and seeds) | - | S | VM |

### 1.4 Props: the kinds the modes spawn (S-PROP)

`Game/Entities/PropBody.cs` has the step-3 subset (physics numbers, puppet, life, flags). prop.gd's other jobs:

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-PROP-01 | scripts/entities/prop.gd:213-257 `_physics_process` server part (damage from velocity change, `BREAK_DV` :5, fragility, jolt, life); scripts/game.gd:892-907 `on_prop_damaged`/`on_prop_jolt` | pure part -> `Core/Entities/PropRules.cs` (damage from dv, value lost); PropBody.cs calls it | VM: golden area `prop_damage` (exporter in the card: dv sequences -> health, dollars); PC: lab `carry_cake` (lab.gd) baseline: cake loses the recorded health | - | S + S | VM, PC |
| P4-S-PROP-02 | prop.gd:258-275 `_on_splat`, :276-290 `_shatter`; game.gd:1068-1072 `on_splat` | PropBody.cs | PlayMode: a `splat` prop thrown at a player calls `Mode.OnSplat` once and despawns; a prop at 0 health shatters (despawn + fx) | P4-S-PROP-01, P4-S-FX-01 | S | PC |
| P4-S-PROP-03 | prop.gd:291-353 `_nearest_player`, `_ai_step` (ai `bee` :307, `hop` :319, `wander` :324, `chase` :341) | `Core/Entities/PropAi.cs` (the steering choice: target, direction, hop timing; global rand passed in) + PropBody applies the force | VM: golden area `prop_ai` with `seed()` (exporter in the card); PC: a `chase` prop reaches a still player within the recorded time | - | S + S | VM, PC |
| P4-S-PROP-04 | prop.gd:109-197 `setup`, the keys not done in step 3: `bounce`, `friction`, `lock_tilt`, `anchor`, `vel`, `frozen`, `nograb`, `tool`, `splat`, `label_h`, `status`, `status_flat`, `parts`, `model`, `model_yaw`, `model_uniform`, `hull`, `fx`, `fx_at` | PropBody.Setup (physics keys) + `Game/Entities/PropVisual.cs` (visual keys) | EditMode: each key changes the documented field (one case per key) | P4-S-BLD-04, P4-S-BLD-05 | M (split: physics keys S, visual keys S) | PC |
| P4-S-PROP-05 | prop.gd:354-417 `_update_visual`, `_style_status` (health tint, status Label3D, `state` byte) | PropVisual.cs (client) | PlayMode: a client sees the status text change within 2 snapshots of `State` changing on the server | P4-S-PROP-04 | S | PC |
| P4-S-PROP-06 | prop.gd:418-430 `spray_points` (static, pure), :431-464 `_update_stream` (hose stream visual) | `Core/Entities/SprayPoints.cs` + PropVisual stream | VM: golden area `prop_spray`; PC: covered by Firefighters `hose` lab | P4-S-FX-02 | S + S | VM, PC |
| P4-S-PROP-07 | prop.gd:465-485 `_sound_tick` (impact sounds by surface and speed) | PropVisual.cs | PlayMode: a dropped prop plays one `impact` event, a resting one none | P4-S-AUD-02, P4-S-BLD-06 | S | PC |

### 1.5 Tools, ropes and tape (S-TOOL, S-ROPE, S-TAPE)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-TOOL-01 | scripts/entities/player.gd:551-556 (held `tool`: slap held -> `mode.on_tool(self, t, dt)` every tick), :1512-1513 (tools point where you face), :1622 (tool yaw), :1638-1640 (`_classed` excludes tools), :2061 (no throw arc for tools) | `Game/Entities/PlayerBody.Hands.cs` | PlayMode: a test mode spawns a `tool` prop; holding RMB calls `OnTool` once per tick and never throws it; Firefighters `hose` lab later | phase 2 | S | PC |
| P4-S-ROPE-01 | player.gd:404-420 (hauling: face the rope, walk backwards), :714-724 `_hold_only` for `haul`, :771-785 `_hold_point` fixed for haul, :1559 slack 3.2 | PlayerBody.cs, PlayerBody.Hands.cs | PlayMode: a player holding a `haul` prop and pushing back moves backwards facing it; release only when the button is up | P4-S-TOOL-01 | S | PC |
| P4-S-ROPE-02 | scripts/modes/tug_of_war.gd:204-235 `_make_rope` (segment props + pin joints), :386-409 `_leash` | `Game/World/Rope.cs` (segments as PropBody with `haul`, ConfigurableJoint as the pin joint; `// TUNE: Jolt value` on every number) | Tug of War `tug` lab baseline (P4-S-RUN-03): rope length stays within 10 % of the recorded max stretch | P4-S-ROPE-01, P4-S-TAPE-01 (joint helper) | M | PC |
| P4-S-TAPE-01 | scripts/game.gd:924-1066 (`tape`, `tape_joints`, `taped_together`, `taped_group`, `_drop_joint`, `untape`, `_attach_point`, `_check_tape`: flex and snap load from mode.gd `tape_flex_deg`/`tape_snap_load`/`tape_snap_time`) | `Game/World/TapeSystem.cs` (Godot Generic6DOFJoint3D -> ConfigurableJoint; GameSession.Tape/Untape/TapedTogether forward to it; the `taped` meta counter) | lab `tape` (scripts/modes/lab.gd:84-91 timeline, :141-143 two boxes, :364-369 metrics): `joints` == 1 while held, `box2_followed_m` and `boxes_gap` within the baseline; `tug_tape` later | P4-S-RUN-03, P4-S-RUN-04 | M | PC |
| P4-S-TAPE-02 | player.gd:1971-1991 `_use_held`, :2019-2040 `_tape` (weld to the nearest touching body or rip), the use-held branches :556-560 (scripted) and the human branch (Unity PlayerBody.Hands.cs:201 "(use held / tape: a later step)") | PlayerBody.Hands.cs | lab `tape` drives the player through `use` (same test as P4-S-TAPE-01, second half: rip-off untapes) | P4-S-TAPE-01 | S | PC |
| P4-S-TAPE-03 | tape visuals: the strip drawn between taped bodies (game.gd:924-948 creates the joint and the strip) | `Game/World/TapeStrip.cs` (client: a thin box between the two attach points, updated per frame) | PlayMode on a client: a strip exists for each joint and goes away on untape | P4-S-TAPE-01 | S | PC |

### 1.6 Vehicles (S-VEH)

Phase-4 users: mowers (Mow Your Stripes), the `ball` (Bumper), chairs (Grandma's Nap; casino later), the lab `cart`.
Karts are phase 6.

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-VEH-01 | scripts/entities/vehicle.gd:10-189 (`PRESETS` cart/kart/mower/chair/tub/hottub/movingtruck/ball/towtruck, `CRASH`, `LOOP`, `LOOKS`) | `Core/Entities/VehiclePresets.cs` | VM: golden area `vehicle_presets` (data dump, exporter in the card) | - | S | VM |
| P4-S-VEH-02 | vehicle.gd:233-291 `setup`/`make_puppet`/`net_apply`, :292-369 `enter`, `free_seat`, `crew`, `remove`, `forget`, `eject`, `eject_all`, `seat_of`, `exit_point`; game.gd:913-923 `vehicles` | `Game/Entities/VehicleBody.cs` (IVehicle; spawn kind "vehicle" in GameSession) | PlayMode: enter / exit / eject_all keep `Riders` and `IPlayer.Vehicle` in step; a late joiner sees the rider seated | P4-S-VEH-01 | M | PC |
| P4-S-VEH-03 | vehicle.gd:370-418 `shove`, `paddle`, `action`; :419-522 `_physics_process` (drive per preset); :576-579 `_on_ground` | VehicleBody.Drive.cs | lab `drive` (lab.gd:82-83 timeline, :139-140 cart, :272-284 metrics): `seated`, `speed_drive`, `speed_boost`, `turn_ms_right`, `exited`, `player_upright_after_exit` within the baseline (speeds 10 %) | P4-S-VEH-02, P4-S-RUN-03 | M | PC |
| P4-S-VEH-04 | player.gd:2095-2143 `_try_enter_vehicle`, `seat_in`, `unseat` (+ the "use: enter a vehicle" branch, Unity PlayerBody.Hands.cs:231), :2549-2567 `_seated_vehicle`/`_near_vehicle`; the body's suspension while seated (PHASE2 2.4) | PlayerBody.cs, PlayerBody.Hands.cs | same `drive` lab (seat and exit halves) + `pad_vehicles` (lab.sh) | P4-S-VEH-02 | M | PC |
| P4-S-VEH-05 | vehicle.gd:190-232 `_use_model`, `_tyres` (placeholder: a box body + 4 cylinders), :523-575 `_sound_tick`, `_engine_tick` | `Game/Entities/VehicleVisual.cs` | PlayMode: a client draws the placeholder; the engine loop plays while driven | P4-S-VEH-02, P4-S-AUD-02, P4-S-BLD-05 | S | PC |

### 1.7 The aim arc, crosshair and place ghost (S-AIM)

`Core/Physics/Aim.cs` already has the trajectory maths (aim.gd `launch_dir`, `height_at`, `rising_at`, `_bisect`).

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-AIM-01 | scripts/aim.gd:18-31 `add_target`, :32-63 `cam_point` (camera ray through the crosshair, excludes), :145-154 `gravity_of`/`drag_of` | `Game/Camera/AimPoint.cs` (over IPhysicsQuery.Ray) | lab_hands `aim_origin` (scripts/modes/lab_hands.gd:113, :236-239) and `aim_reach` (:132, :240-...) as `HandsLabTests` cases | phase 2 | S | PC |
| P4-S-AIM-02 | player.gd:1677-1700 `throw_velocity` (the camera branch :1690-1694 with `Aim.launch_dir`), :1701-1717 `crosshair`, :1718-1749 `throw_landing`, :1780-1805 `throw_at` | PlayerBody.Hands.cs (replaces the TODO at Hands.cs:719) | lab_hands `bug_lob` (:128, :634-...) and `shot_aim` (:132) as HandsLabTests cases | P4-S-AIM-01 | S | PC |
| P4-S-AIM-03 | player.gd:2041-2093 `_send_hand`, `_c_hand` (gm, mash, ho, arc = [p0, v0, landing, c], ghost = [xf, box, ok, why]; every 3rd tick, unreliable ordered ch 1) | `Game/Entities/HandStateMsg.cs` + send/receive in PlayerBody | PlayMode: holding and charging sends `arc`; tapping to keep sends `ghost`; a released hold sends one "off" | P4-S-AIM-02 | S | PC |
| P4-S-AIM-04 | scripts/entities/hand_fx.gd:24-156 (`_ready`, `flash`, `show_hand`, `_process`: arc dots, landing ring, ghost box green/red + the why word, MASH) | `Game/Entities/HandFx.cs` (client only) | PlayMode: the dots lie on the curve `Aim.HeightAt` within 1 cm; the ghost box takes the plan's size; screenshot for the owner | P4-S-AIM-03 | S | PC |
| P4-S-AIM-05 | scripts/ui/crosshair.gd:20-110 | `Game/UI/Crosshair.cs` (UI Toolkit) | screenshot + PlayMode: the crosshair follows `PlayerBody.Crosshair` (the `_xh` point) | P4-S-AIM-01, P4-S-UI-00 | S | PC |

### 1.8 HUD, results and pre-match panels (UI Toolkit, S-UI)

Phase 2 builds the slice's subset (HUD lines/timer, the FFA results card, ready-up). The rest:

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-UI-00 | scripts/ui/theme.gd:1-121 (`bold`, `box`, `_pad`, `make`, `paint`, `_button`) | `Game/UI/Theme.uss` + `Game/UI/UiStyle.cs` (verify: step 10/11 may have started it) | screenshot compared by the owner | phase 2 | M | PC |
| P4-S-UI-01 | scripts/ui/hud.gd:735-776 `set_hud` (title, timer, lines, center, chips, practice, round_start, endvote/votes, host tag), :862-869 `announce` | `Game/UI/Hud.cs` (fed by `HudData` from Core/Modes/RoundMachine.cs:702 and the 5 Hz HUD message, game.gd:1178) | PlayMode: every HudData field shows; a 2-client run shows the same lines on both | P4-S-UI-00 | S | PC |
| P4-S-UI-02 | hud.gd:777-812 `_set_corner`, :813-861 `_make_bars`/`_set_bars` (team bars, `Extra["bars"]`) | `Game/UI/HudBars.cs` | PlayMode: `Extra["bars"]` with 2 teams draws 2 bars with the given fills | P4-S-UI-01 | S | PC |
| P4-S-UI-03 | hud.gd:188-326 prompt + key chips (`set_prompt`, `fill_chips`, `_chip_text`, `_key_cap`, `cap_of`, `drive_chips`, `fill_prompt`, `refresh_hint`), :534-579 `key_of`, `_pair_tokens`, `drive_text`, `_fill`; scripts/controls.gd:198-238 `describe`/`text_for` | pure: `Core/Players/PromptText.cs` (token fill `{grab}` -> key name per device); UI: `Game/UI/PromptChips.cs` | VM: golden area `prompt_text` (exporter in the card: prompt strings x keyboard/pad); PC: screenshot | P4-S-UI-01 | S + S | VM, PC |
| P4-S-UI-04 | hud.gd:899-981 `_refresh_players`, `_process` (player list, voice/host tags, timers) | Hud.cs | PlayMode: joins/leaves update the list within 1 s | P4-S-UI-01 | S | PC |
| P4-S-UI-05 | hud.gd:580-717 `_build_intro`, `_show_intro`, `_show_mode_card`, `show_how_to_play` (cards from Core/Modes/Intros.cs) | `Game/UI/IntroCard.cs` | PlayMode: the card text equals `Intros` for 3 mode ids | P4-S-UI-01 | S | PC |
| P4-S-UI-06 | hud.gd:327-533 pause menu + look picker (`_build_pause`, `_set_paused`, `practice_vote_on`, `blocking`, `close_vote`, `_build_picker`...`_picker_tick`) | `Game/UI/PauseMenu.cs`, `Game/UI/LookPicker.cs` | PlayMode: Esc opens and blocks input (`blocking()`), unstuck button sends the request | P4-S-UI-00, P4-S-FW-04 | M | PC |
| P4-S-UI-07 | scripts/ui/team_banner.gd:27-117 (YOU ARE <TEAM> + camera turn via `home_dir`) | `Game/UI/TeamBanner.cs` | PlayMode: a team mode shows the banner once per match | P4-S-UI-00 | S | PC |
| P4-S-UI-08 | scripts/feel/hitmarker.gd:32-248 (`window_for`, `predict`, `confirm`, `cancel_pending`, `hurt`, `pulse`, `_draw`) | `Game/UI/HitMarker.cs` (pure timing `window_for` -> Core/Feel if needed) | PlayMode: predict then confirm shows one marker; a cancel shows none | P4-S-UI-00 | S | PC |
| P4-S-UI-09 | scripts/ui/results_card.gd:154-209 `_build_teams`, :657-681 `TeamBanner`, :400-424 `ordinal`/`tip_for`/`tip_award`, the coop / rounds / early variants in :54-108 `show_data` | `Game/UI/ResultsCard.Teams.cs` (partial of the step-11 class) | scripts/results_lab.gd `_stage` :74-143 + `_verify` :162-280 for `results_card_teams`, `results_card_16`, `results_card_coop`, `results_card_rounds`, `results_card_early` | phase 2 step 11 | M | PC |
| P4-S-UI-10 | scripts/ui/prematch_hud.gd:1015-1168 settings tab (`_show_settings`, `_make_row`, `_row_input`, `step_row`, `_show_set_tags`) | `Game/UI/PrematchSettings.cs` | prematch_settings_lab.gd (`prematch_settings_sync`, `_reject`, `_remember`, `_fit`) | phase 2 step 10, P4-S-FW-07 | M (split at :1087) | PC |
| P4-S-UI-11 | prematch_hud.gd:950-1014 `controls_rows` (static, pure) + `_show_controls` | `Core/Players/ControlsRows.cs` + PrematchHud controls tab | VM: golden area `controls_rows`; PC: screenshot | P4-S-UI-03 | S + S | VM, PC |
| P4-S-UI-12 | prematch_hud.gd:733-736 `map_tab`, the map pick UI; scripts/map_vote.gd is in Core (L1-30) | PrematchHud map tab | map_vote_lab.gd scenarios `prematch_map_keys/_host/_random/_default/_6v6/_net/_kart/_nopreview` | P4-S-UI-10 | S | PC |
| P4-S-UI-13 | prematch_hud.gd:788-872 records (`_ask_records`, `_records_level`, `_fill_records`, `_rec_head`, `_rec_line`); Core/Records exists | PrematchHud records panel | `records` lab (scripts/records_lab.gd) via LabHarness | P4-S-UI-10 | S | PC |
| P4-S-UI-14 | prematch_hud.gd:1201-1291 `_show_teams`, `_show_faces`, `_make_face` | PrematchHud teams panel | `team_mix` lab (lab.sh) + screenshot | P4-S-UI-10 | S | PC |
| P4-S-UI-15 | prematch_hud.gd:524-554 `_build_practice`, :1321-1355 `_show_practice` | PrematchHud practice bar | practice_lab.gd `_keys_lab` :365-409 | P4-S-FW-06 | S | PC |
| P4-S-UI-16 | prematch_hud.gd:873-949 `_set_bg`, `picture`, `blurred`, `_show_clip` (level clip: placeholder = the mode's `level.png` until the clip decision, INVENTORY clips.gd) | PrematchHud background | screenshot | P4-S-UI-10 | S | PC |

Mode-specific panels (boss bar, Critter Court UI, Sentai UI, paintball UI, Deadline minimap) are cards in their mode.

### 1.9 Voice (S-VOICE)

Core already has `Core/Net/VoiceCodec.cs`. Messages travel on channel 2, unreliable ordered (PHASE2 1.1).

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-VOICE-01 | scripts/voice.gd:458-518 `_body`, `_team`, `relay_targets`, `relay` (PHASE2 card L2-11) | `Core/Net/VoiceRelay.cs` | VM: golden area `voice_relay` (exporter in the card: relay_targets over fixed positions, teams, eliminated, mode echo zones) | - | S | VM |
| P4-S-VOICE-02 | scripts/mic.gd:16-81; voice.gd:306-438 (`can_capture`, `apply_prefs`, `voice_mode`, `is_muted`, `is_talking`, `_typing`, `_process` capture, `_wobble`, `_gate`, `_frame`) | `Game/Voice/VoiceCapture.cs` (UnityEngine.Microphone, 20 ms frames into VoiceCodec) | PlayMode with a fake mic clip: a 1 kHz tone gives frames, silence below the gate gives none | P4-S-VOICE-01 | M | PC |
| P4-S-VOICE-03 | voice.gd:439-457 `_s_frame`, :519-561 `_c_frame`, `_place`, :708-762 class `Out` (jitter buffer) | `Game/Voice/VoicePlayback.cs` (one positional AudioSource per speaker, streaming clip) + `VoiceFrameMsg` | scripts/chat_lab.gd `_voice_relay` :240-309 and `_voice_judge` :321-369 as a two-client test | P4-S-VOICE-02 | M | PC |
| P4-S-VOICE-04 | voice.gd:95-279 prefs and buses (`pref`, `set_pref`, `voice_bus`, `fx_bus_name`, `fx_bus`, `_pitch`, `_chorus`, `echo_bus`, `echo_zone`), :562-675 effects (`set_effect`, `clear_effect`, `set_range_boost`, `level`, `_check_mode`, `_fx_poll`, `_send_fx`, `_c_fx`, `fx_enabled`, `bus_of`, `_route`); mode.gd:573-622 | `Assets/SmuckoDome/Audio/Voice.mixer` (groups per effect, made in the editor) + `Game/Voice/VoiceFx.cs`; ModeBase voice bodies | chat_lab.gd `_voice_fx` :384-506, `_voice_level` :507-588, `_voice_ron` :589-647 | P4-S-VOICE-03 | M | PC |
| P4-S-VOICE-05 | voice.gd:676-707 `_bob_tick` (talking head bob) | PlayerBody visual | PlayMode: a talking peer's head bobs, a silent one does not | P4-S-VOICE-03 | S | PC |
| P4-S-VOICE-06 | scripts/ui/voice_hud.gd (127), voice_players.gd (177), voice_settings.gd (118) | `Game/UI/VoiceHud.cs`, `VoicePlayers.cs`, `VoiceSettings.cs` (one card each) | screenshot; VoiceSettings: the prefs round-trip | P4-S-VOICE-04, P4-S-UI-00 | S x3 | PC |

### 1.10 Audio and music (S-AUD)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-AUD-01 | the asset question (CONVENTIONS "Assets"): audio/<event>/*.ogg (799 files) and the .ogg files inside games/<id>/ | `Editor/AssetSync.cs`: on editor load and before a build, copy audio/ (and games/*/*.ogg) into a git-ignored `Assets/External/Audio/`, and write `Assets/External/Audio/manifest.json` (event -> clip list); nothing is committed twice | EditMode: the manifest lists every folder of audio/; a build contains the clips | - | M | PC |
| P4-S-AUD-02 | scripts/audio.gd:132-192 statics (`at`, `ui`, `near`, `loop_player`, `impact`, `music`), :220-341 (`_streams`, `load_event`, `load_file`, `_ok_rate` + `GAPS` :19, `_voice_ok`, `_play3`, `_too_far`, `_play2`); game.gd:1089-1109 `sfx`/`_c_sfx` | pure: `Core/Audio/SfxRules.cs` (gaps, caps, distance cut, variant pick with a passed generator); engine: `Game/Audio/AudioSystem.cs` (pooled 3D/2D AudioSources) | VM: property tests (no event plays twice inside its gap; caps hold); PC: a `Game.Sfx` on the server plays once on each client | P4-S-AUD-01 | S (VM) + M (PC) | VM, PC |
| P4-S-AUD-03 | audio.gd:114-122 `make_music_players`, :342-432 `_play_music`, `_next_track`, `skip_track`, `_fade`, `_process`, `music_step` over Core/Audio/MusicPlan.cs | `Game/Audio/MusicPlayer.cs` | scripts/music_lab.gd `_player_checks` :162-229 (the `_static_checks` :63-161 are already covered by MusicPlan tests) | P4-S-AUD-02 | S | PC |
| P4-S-AUD-04 | audio.gd:193-219 `set_volume`, `get_volume`, `_apply`; scripts/ui/settings.gd audio rows | `Assets/SmuckoDome/Audio/Main.mixer` (master/music/sfx/voice) + `Game/Audio/Volumes.cs` | EditMode: set/get round-trips through the settings file | P4-S-AUD-02 | S | PC |

### 1.11 Effects (S-FX)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-FX-01 | scripts/fx.gd:86-211 `emitter`, `spawn` (every kind), `_burst`; :11-85 textures/materials/curves; game.gd:1073-1088 `fx`/`_c_fx` | `Game/Fx/FxSystem.cs` (ParticleSystem presets per kind, placeholder looks) | PlayMode: `Game.Fx(kind)` on the server spawns one emitter per client and it ends | - | M | PC |
| P4-S-FX-02 | fx.gd:212-315 class `Fire`, :316-424 class `Water` (incl. `show_arc` :370) | `Game/Fx/FireFx.cs`, `Game/Fx/WaterFx.cs` | PlayMode: fire drives with size; water arc follows the given points | P4-S-FX-01 | S x2 | PC |

### 1.12 Kinematic entity (S-KIN)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-KIN-01 | scripts/entities/kinematic.gd:20-65 (`setup`, `make_puppet`, `net_apply`, `set_slippery`, `_physics_process`, `_tint`) | `Game/Entities/KinematicBody.cs` (verify: step 9 makes it for the sprinkler arm; add `set_slippery` and `_tint` if missing) | PlayMode: a moving platform carries a standing player; `slippery` meta reaches player.gd:444-446's port | phase 2 step 9 | S | PC |

### 1.13 Room manager hookup (S-RM)

The manager itself is done (port/roommanager, port/core/RoomManager). The Unity side:

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-RM-01 | scripts/net.gd:155-194 (idle exit, heartbeat every 2 s to 127.0.0.1:`--dir-port`, the manager's "close" reply), :590-600 (beat send), :187 (beat body: name, players, max, mode, locked, version) | pure: `Core/Net/RoomBeat.cs` (beat JSON, reply parse; golden from the `roommanager` area's heartbeat scenarios); engine: `App/RoomBeat.cs` | VM: golden; PC two-process: the real port/roommanager + one Unity room: the room is listed with its player count, closes on "Close lobby" and after `--idle-exit` | phase 2 step 12 | S + S | VM, PC |
| P4-S-RM-02 | scripts/browser.gd:1-140 (UDP list / create / download) | `Core/RoomManager/BrowserClient.cs` (UDP, IClock) | VM: in-process against `RoomManager` (port/tests/RoomManager pattern): list, create, refused create | - | S | VM |
| P4-S-RM-03 | scripts/ui/menu.gd server list part (the Server screen) | `Game/UI/ServerScreen.cs` (extends the step-12 screen with the room list) | PlayMode with an in-process manager: the list shows 2 rooms, join picks the port | P4-S-RM-02, P4-S-UI-00 | S | PC |
| P4-S-RM-04 | owner answer 2 (PHASE2 "Owner answers"): update check against the latest GitHub release, symbol + sound, download the zip and replace on restart | pure: version compare (Core/RoomManager versions + natural sort exist) -> `Core/Platform/UpdateCheck.cs`; engine: `App/Updater.cs` (download, unpack beside, a restart script) | VM: compare cases; PC: a fake release URL serving a newer zip triggers the symbol and the replace | P4-S-RM-03 | S (VM) + M (PC) | VM, PC |
| P4-S-RM-05 | port/roommanager/README.md "Updates" (asset names) | `Editor/BuildScripts.cs`: zip `SmuckoDomeServer-<os>-x64.zip` + client zips with `version.txt` | the manager's `--content=` accepts the zip (port/tests/RoomManager update scenario on the real file) | phase 2 step 6 | S | PC |

### 1.14 Climb, parkour and shooting bodies (S-CLIMB, S-SHOOT)

Needed only by Floor Is Lava, Paintball, Neighbor Siege's aiming and Deadline. Both are feel-critical (Claude, with
the owner playing): docs/designs/game_feel_guide.md rules apply.

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-CLIMB-01 | player.gd:1056-1131 `_parkour_step`, `_air_ledge`, `_parkour_off`; :1132-1144 `_set_slick` | `Game/Entities/KinematicMover.Parkour.cs` (on the predicted mover) | games/floor_is_lava/pk_lab.gd checks; `profile_floor_is_lava` (profile_lab.gd) | phase 2 step 7 | M | PC |
| P4-S-CLIMB-02 | player.gd:1145-1256 `_ledge`, `_fits`, `_start_mantle`, `_mantle_tick` | KinematicMover.Mantle.cs | pk_lab.gd mantle cases | P4-S-CLIMB-01 | M | PC |
| P4-S-CLIMB-03 | player.gd:1257-1389 `_climb_find`, `_climb_n`, `_climb_tick`, `_top_out` (Core/Feel/ClimbTable.cs has the table) | KinematicMover.Climb.cs | FIL `lava_climb`, `lava_climb_16` | P4-S-CLIMB-02 | M | PC |
| P4-S-CLIMB-04 | scripts/entities/climb_pose.gd (409), hand_fx.gd climb parts | `Game/Entities/ClimbPose.cs` (visual IK) | screenshot | P4-S-CLIMB-03 | M | PC |
| P4-S-SHOOT-01 | scripts/feel/local_shot.gd (159), scripts/feel/recoil.gd (87); Core/Feel/WeaponFeel.cs exists | `Game/Feel/LocalShot.cs`, `Game/Feel/Recoil.cs` | `paintball_gunfeel` lab baseline; feel guide tier-1 checks | phase 2 | M | PC |
| P4-S-SHOOT-02 | scripts/modes/paintball/guns.gd:97-123 `capsule_hit` (engine geometry), the shooter row of player.gd movement (`profile_paintball`) | `Game/Feel/HitTest.cs` | `hitbox_paintball_*` labs (scripts/hitbox_audit.gd) | P4-S-SHOOT-01 | M | PC |
