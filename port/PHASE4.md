# Unity port, phase 4: every game mode, cut into cards

Written 2026-12-09 (Godot master 42be3319, Unity branch `origin/unity-first-open` at 3e2e7f61 = phase 2 steps 1-8).
This is the plan for the work after the Sprinkler Jump slice (port/PHASE2.md 4.3, steps 9-12). From 2026-12-11 most
of it is done by the local model (Qwen 35B through opencode, one card at a time, gated by a test) with short Claude
sessions for the M/L cards and reviews. Every card names its GDScript source as `file:line`, its target, the test
that proves it, what it needs first, a size and a machine.

Contents: 0 How to use this file. 1 Shared Unity pieces still missing. 2 Mode order. 3 The modes, one section each.
4 Not ported in phase 4. 5 Totals. 6 The unported areas: the Yard, the casino, Tower Wars, kart, Lunch Wars (2026-12-11).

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
Every test runs headless (`-batchmode -nographics`) on `LAB_PORT` .. +19 (Tests/PlayMode/LabPort.cs: VM 7850-7869 by default, the PC sets LAB_PORT=7800). The `<id>_settings` lab of every round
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

### 1.1b Generic labs every mode reuses (S-LAB)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-LAB-01 | scripts/modes/round_lab.gd:119-360 (`_run`, `_tie`, `_teams`, `_leave`, `_points`, `_freeze`, `_join`, `_knock`) minus what step 9 ported (`round_join`, `round_leave`) | `Tests/PlayMode/RoundLabTests.cs` (`round_tie`, `round_share`, `round_teams`, `round_points`, `round_freeze`, `knock_immune`) on the Template mode | the round_lab `_check` lines, each a NUnit assert | P4-TPL-01, P4-S-RUN-04 | M (split: tie/share/teams S, points/freeze/knock S) | PC |
| P4-S-LAB-02 | scripts/modes/round_settings_lab.gd:25-173 (`_first` :63-94, `_rounds` :95-123, `_it` :124-146, `_after_reload` :147-167) | `Tests/PlayMode/ModeSettingsLabTests.cs`, `[TestCase("<mode id>")]` per round game (`<id>_settings`) | the lab's `_check` lines | P4-S-FW-07 | S | PC |

**Group names used in section 3:** S-LAB-ROUND = P4-S-LAB-01, S-LAB-SETTINGS = P4-S-LAB-02, S-SMOKE =
P4-S-RUN-02, S-BTN = world buttons (done in phase 2 step 8), S-NET = a mode's own messages (each mode card that names
them adds `INetMessage` classes and MessageIds entries in its own range, CHEATSHEET "Networking"), S-UI-HUD =
P4-S-UI-01..05, S-UI-RES = P4-S-UI-09, S-UI-PRE = P4-S-UI-10..16, S-UI-MODE = the mode's own panel card. A group name
(S-PROP, S-VEH...) means "the cards of that group the mode's features use"; the mode's section names the feature.

### 1.2 Framework bodies left after phase 2 (S-FW)

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-S-FW-01 | scripts/modes/mode.gd:227-280 (`wall_in`, `wall_in_level`, `level_box`, `reset_prop`) | `Game/Modes/ModeBase.cs` (those 4 bodies) | port of scripts/wall_audit.gd:36-193 as `Tests/PlayMode/WallAuditTests.cs` on the Template mode (`walls_<mode>` labs later reuse it) | P4-S-BLD-01 | S | PC |
| P4-S-FW-02 | mode.gd:347-349 `furniture`, :513-530 `everyone`/`team_ids`, :646-665 `team_spawn_data`/`team_players`, :561-564 `give_vehicle` | ModeBase.cs | `team_id_*` labs (lab.sh) via LabHarness: every player's team matches the plan | phase 2; `give_vehicle` after P4-S-VEH-02 | S | PC |
| P4-S-FW-03 | mode.gd:666-699 `stock_pies`, `count_pie_hit` | ModeBase.cs | `bumper_pies` (games/bumper) once Bumper lands; before that a PlayMode case: a stocked pie hits a dummy and counts | P4-S-PROP-02 | S | PC |
| P4-S-FW-04 | mode.gd:739-821 (`unstuck_point`, `unstuck_allowed`, `unstuck`, `safe_spot`, `standing_spot`), round_mode.gd:718-725; scripts/bugs.gd:240-256 (the request) | ModeBase.cs, RoundModeBase.cs, `Game/UnstuckRequest.cs` (msg) | `unstuck_<mode>` labs (scripts/bugs_lab.gd) on Template, then per mode | P4-S-FW-01 | M | PC |
| P4-S-FW-05 | round_mode.gd:411-421 `level_seed_for`; scripts/procgen/level_seed.gd (141: pick/label pure, the handshake engine) | `Core/Procgen/LevelSeed.cs` (pick, label) + `Game/World/LevelSeedSync.cs` (the seed message before BuildStatic) | pure: golden area `level_seed` (VM, exporter in the card); net: `gn_seed_net` (games/grandmas_nap) both peers build the same layout hash. **05a DONE**: port/core/Procgen/LevelSeed.cs (Pick, SettingSeed, Resolve, Forced, ContextFor, LevelKey, FromKey, Label, SeedFor = level_seed_for, RandomSeed); `Procgen.LevelSeedTests` 9/9 (golden `level_seed`: label, keys, forced, resolve, context, setting_seed, pick, seed_for; exporter tools/port_export/level_seed.gd, level_seed.gd as an inner class, OS/Net/random_seed shimmed). 05b (LevelSeedSync, the send/send_all handshake) open | - | M | VM+PC (split: 05a VM S, 05b PC S) |
| P4-S-FW-06 | scripts/prematch.gd:594-613 `_practice_in`, :747-910 practice (tick, start_now, end_practice, votes, back_to_screen, abort/restart, hud); round_mode.gd:564-579 | `Game/Prematch.Practice.cs` (partial of the step-10 class) | scripts/practice_lab.gd `_practice_lab` :103-145, `_rounds_lab` :146-182, `_cap_lab` :183-210, `_replay_lab` :242-265 | phase 2 step 10 | M | PC |
| P4-S-FW-07 | scripts/prematch.gd:373-488 `ask` (host/settings requests), :520-593 practice vote, :682-721 away | `Game/Prematch.Requests.cs` | prematch_lab.gd `_force_lab` :218-237, `_off_lab` :238-255, `_afk_lab` :391-435, `_away_lab` :585-611, `_pv_settle_lab` :681-701 | phase 2 step 10 | M | PC |
| P4-S-FW-09 | round_mode.gd:374-397 `_pick_its`/`_it_order`/`_it_rank` (Driveway Avalanche overrides), :580-596 `match_winners` (Yard Sale's tie-break), :694-717 `_drive_bots` (Driveway Avalanche, filler-bot modes) | interface change: `Core/Modes/IRoundGame` gets `PickIts()`, `MatchWinners()`, `DriveBots(dt)` hooks with the current bodies as defaults; RoundModeBase exposes them as virtuals | VM: RoundMachineTests + RoundMachineGoldenTests still pass; a fake game overriding each hook is called | - | M | VM (Claude: it changes an interface) |
| P4-S-FW-10 | games/grandmas_nap/game.gd:876-914 `_it_inputs`, games/prop_hunt/game.gd:871-919 `_filter_inputs` (a mode rewrites a player's input on the server before the body uses it) | `ModeBase.FilterInput(int pid, ref InputFrame f)` hook called by GameSession after InputSanitize, before the body step (game.gd's call site, where the GDScript modes do it) | PlayMode: a test mode that zeroes movement freezes a player; GN `gn_catch` later | phase 2 | S | PC (interface: Claude reviews) |
| P4-S-FW-11 | games/prop_hunt/game.gd:949-1014 (disguise: swap the player's collider for a prop hull and back) | `IPlayer.SetHull(shape, size)` / `RestoreHull()` on PlayerBody | PlayMode: a disguised player collides as the box, restored as the capsule | P4-S-BLD-05 | S | PC (interface: Claude reviews) |
| P4-S-FW-12 | scripts/modes/mode.gd:700-737 `lab_run`, `lab_tick`, `lab_report` (the mode-side lab timeline: scripted inputs per phase, `LAB <name> {...}` line; HandsLabTests.cs has a private copy) | `Game/Modes/ModeBase.Lab.cs` (the timeline + `LabReport` that prints the same line and also hands the dictionary to LabHarness) | the mode-side half of every lab card; self-test: Template with a 3-phase timeline reports the phases in order | P4-S-RUN-04 | S | PC |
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

| P4-S-BLD-07 | games/cookout_line/game.gd:230 (a static body with `constant_linear_velocity`: the conveyor belt; PhysX has no surface velocity) | `Build.Belt(...)`: a kinematic collider whose contacts carry bodies (ContactModification or a per-tick velocity push on bodies resting on it) | PlayMode: a box on the belt moves at the belt speed within 5 %; a standing player is carried | P4-S-BLD-01 | M | PC |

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
| P4-S-AIM-03 **DONE** (PC rig c2: HandMsg (MessageIds.Hand 19) + PlayerBody.HandFx.cs SendHand (every 3rd tick while holding / held, one off; humans only; the plan's Box for the ghost); HandNetTests) | player.gd:2041-2093 `_send_hand`, `_c_hand` (gm, mash, ho, arc = [p0, v0, landing, c], ghost = [xf, box, ok, why]; every 3rd tick, unreliable ordered ch 1) | `Game/Entities/HandStateMsg.cs` + send/receive in PlayerBody | PlayMode: holding and charging sends `arc`; tapping to keep sends `ghost`; a released hold sends one "off" | P4-S-AIM-02 | S | PC |
| P4-S-AIM-04 **DONE** (PC rig c2: Game/Entities/HandFx.cs: ghost green / striped red + footprint, 18 arc dots on the flight curve, the landing ring; the bonk flash for the host's own body (a remote client's needs _c_feedback); the why word / MASH wait for 3D text) | scripts/entities/hand_fx.gd:24-156 (`_ready`, `flash`, `show_hand`, `_process`: arc dots, landing ring, ghost box green/red + the why word, MASH) | `Game/Entities/HandFx.cs` (client only) | PlayMode: the dots lie on the curve `Aim.HeightAt` within 1 cm; the ghost box takes the plan's size; screenshot for the owner | P4-S-AIM-03 | S | PC |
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
| P4-S-UI-06 | hud.gd:327-533 pause menu + look picker (`_build_pause`, `_set_paused`, `practice_vote_on`, `blocking`, `close_vote`, `_build_picker`...`_picker_tick`) | `Game/UI/PauseMenu.cs`, `Game/UI/LookPicker.cs` | PlayMode: Esc opens and blocks input (`blocking()`), unstuck button sends the request | P4-S-UI-00, P4-S-FW-04 | M | PC | **DONE (PC, pause half)**: Game/UI/PauseMenu.cs = _build_pause / _set_paused (PauseModel: Resume, How to play, Settings, Start match / vote / agree and Back to settings in practice, Back to the yard / vote / agree outside the yard, Leave server = AppEntry.Leave: the session and node closed, the boot scene again at the server list); Esc / Start = the bound "menu"; the IMGUI Menu() only without a UI root. Not yet: Unstuck, Report a bug, the voice mutes, the look picker, pad focus navigation. SettingsTests.PauseEntries.
| P4-S-UI-06b | scripts/ui/settings.gd (Video / Audio / Controls / Profile / Credits pages), scripts/controls.gd (the rebindable map, scheme, describe, text_for), scripts/video.gd (DEFAULTS, apply), scripts/ui/credits.gd (music part) | `Game/Input/Bindings.cs` (controls.gd: defaults with Input System paths, "controls.<action>.kb/.pad" + "controls.scheme" in PlayerPrefs; GameControls rebuilds on Changed; PromptText / key_of / the LW key chips read it), `Game/UI/UserSettings.cs` (video.gd + [controls] camera prefs; ScreenFx feeds LunchFeel.FxScale and drunk vision), `Game/UI/SettingsScreen.cs` (drawn controls: no theme stylesheet) | SettingsTests (bindings, a rebound key really fires on a virtual keyboard, listening rules, option / check / volume rows, profile code, credits places, pause entries); PC graphics renders of every page | P4-S-UI-00, P4-S-AUD-04 | M | PC **DONE (PC)**. Not ported: the Voice page (no voice yet). (The sound / model CREDITS files: P4-S-UI-06g; pad focus: 06c.) FOV is not a Godot setting. |
| P4-S-UI-06c | controls.gd:83-105 _menu_pad (A = ui_accept, B = ui_cancel, D-pad / stick = focus), Control focus neighbours; the grab_focus starts: hud.gd:371 / :428 (Resume), settings.gd:93 / :388-393 (the tab, the rebound button), prematch_hud.gd:604 / :1296-1308 (READY, LB / RB tabs), vote_menu.gd:126 / :536-555 / :586-589 (FOCUS_NONE chips, LB / RB filters, my vote), shop.gd:66 / :217 + hud.gd:1011-1013 (FOCUS_NONE tabs, the lit item, LB / RB, B closes), hud.gd:984 / :1024 (B closes the vote menu / pause menu) | `Game/UI/PadNav.cs` (Pick = Control::_window_find_focus_neighbor, the focus ring = theme.gd focus box, Submit = a NavigationSubmitEvent), ClientUi NavScope / NavTick | PadNavTests (neighbour rule, candidates, pause on a pad, Settings keeps the place, menus start and step, pad read); PC renders | P4-S-UI-06, 06b | M | PC **DONE (PC)**. The results card has no buttons (Godot neither: Tab / Back shows the details). ClientUi's NavTick glue is not unit-tested (UiRoot can't be built in a test): VM live check wanted. |
| P4-S-UI-06d | hud.gd:445-530 the mirror booth look picker (_build_picker ... _picker_tick), :1013 (use / menu / cancel close it), menu.gd:228 + hud.gd:492-495 ([net] look kept), main.gd:67 (--look=) / :331 (set_look after register), net.gd:294 (the host starts with its own) | the mirror = `App/Yard/Mirror.cs` + ShopPanel (YARD-17); now `Mirror.FaceCamera` (your character turns to face the close-up, your screen only; back on close), `UserSettings.Look`, `Roster.LocalLook` (sent after register; the host's own entry), AppEntry `MyLook()`; "use" closes the mirror | LookPickerTests (kept / unknown, faces the camera, a client's look reaches the server and everyone); PC render mirror_face.png | YARD-17 | S | PC **DONE (PC)**. Opening stays the owner's world-button click (no floor pad / "press Use" hint). menu.gd's main-menu look card (the 3D preview with ‹ ›, "Surprise me") is not ported: the server screen has no look row yet. |
| P4-S-UI-06e | scripts/bugs.gd (536: categories, client_context, send_report, request_unstuck, the server's checks, server_view, to_line, deliver / forward, _unstuck, free_player), scripts/ui/bug_report.gd (238), scripts/bug_log.gd (117), hud.gd:1046-1093 (_add_bug_buttons, open_bug_report, bug_toast), mode.gd:739-744 + round_mode.gd:718-723 (the default unstuck points) | Core `Bugs/BugRules.cs` (pure), `Game/Bugs/BugsNet.cs` (messages 70-73, GameSession.Bugs), `Game/Bugs/BugLog.cs`, `Game/UI/BugReportWindow.cs`, PauseModel Unstuck + Report a bug, UiRoot.Toast, ClientUi (F8 = the bound bug_report, Esc / B close), ModeBase / RoundModeBase.UnstuckPoint | BugsTests (rules, a client's report over the net and its refusals, unstuck on the host and from a client + the auto report + cooldown + note, forwarding to a manager on loopback + the 4 s fallback, the window, the default unstuck points); PC renders | P4-S-UI-06 | M | PC **DONE (PC)**. Local files only: the server's data folder (Unity persistent data; tests a temp folder) or the room manager on 127.0.0.1; no webhook or web request (Godot's has none either). Not yet: the 7 modes' own unstuck overrides (Bumper, Deadline, Sprinkler Jump, Fuse Box, Lawn Chairs, Patio Panic point, Yard Sale: next patch); the casino's "Casino: <table>" where-line (YardWhere hook, App to fill); ping_ms is 0 (no RTT on the client yet). |
| P4-S-UI-06f | games/{bumper 1886-1897, deadline 9241-9256, sprinkler_jump 789-802, fuse_box 1626-1635, lawn_chairs 1831-1848, patio_panic 1084-1095, yard_sale 1322-1324}/game.gd unstuck_point / unstuck_allowed | the modes' UnstuckPoint / UnstuckAllowed (Deadline, Sprinkler Jump, Fuse Box call their Core UnstuckAllowed; Patio Panic's UnstuckAllowed was already there) | UnstuckModesTests (each game on a host body: the spot and the refusals) | P4-S-UI-06e | S | PC **DONE (PC)**. Every ported mode with a Godot unstuck override now has it (the rest use the mode / round default, as Godot). |
| P4-S-UI-06g | scripts/ui/credits.gd:7-8 FILES, :19-21 LICENCE_TEXT, :39-53 other_lines, :59-81 cc_by_models, :85-94 _lines, :129-142 (MODELS (CC BY), SOUNDS AND MODELS) | Core `Credits/CreditsText.cs`; Editor/AssetSync copies the 5 CREDITS.txt to Resources/Credits/<name>.txt (git-ignored External/); SettingsScreen credits page | golden port/golden/credits (tools/port_export/credits.gd: other_lines, cc_by_models, licence_text over the real files) + CreditsTextTests.Branches (the branches the real files don't reach); PlayMode CreditsPageTests | P4-S-UI-06b | S | PC **DONE (PC)**. The Credits page now has every part credits.gd has. |
| P4-S-UI-06h | scripts/ui/theme.gd:69-77 (VScrollBar: grabber ink 35 % / 55 % hover / 70 % pressed, radius 6; track ink 8 %, 4 px margins; no arrows) | Resources/UI/Theme.uss: the ScrollView / Scroller / slider classes only (UiRoot keeps no Unity theme: the default one would add its margins to every button and label); SettingsScreen, BugReportWindow: vertical bars Auto; ShopPanel, VoteMenu: no sideways bar | ScrollBarTests (a list that overflows: 14 px bar, no arrows, grabber shorter than the track at ink 35 %, follows the view; one that fits: no bar); PC renders | P4-S-UI-00 | S | PC **DONE (PC)**. |
| P4-S-UI-07 | scripts/ui/team_banner.gd:27-117 (YOU ARE <TEAM> + camera turn via `home_dir`) | `Game/UI/TeamBanner.cs` | PlayMode: a team mode shows the banner once per match | P4-S-UI-00 | S | PC |
| P4-S-UI-08 | scripts/feel/hitmarker.gd:32-248 (`window_for`, `predict`, `confirm`, `cancel_pending`, `hurt`, `pulse`, `_draw`) | `Game/UI/HitMarker.cs` (pure timing `window_for` -> Core/Feel if needed) | PlayMode: predict then confirm shows one marker; a cancel shows none | P4-S-UI-00 | S | PC |
| P4-S-UI-09 **DONE** (PC, with the whole of results_card.gd: Game/UI/ResultsCardView.cs; portraits: Game/UI/Portrait.cs) | scripts/ui/results_card.gd:154-209 `_build_teams`, :657-681 `TeamBanner`, :400-424 `ordinal`/`tip_for`/`tip_award`, the coop / rounds / early variants in :54-108 `show_data` | `Game/UI/ResultsCard.Teams.cs` (partial of the step-11 class) | scripts/results_lab.gd `_stage` :74-143 + `_verify` :162-280 for `results_card_teams`, `results_card_16`, `results_card_coop`, `results_card_rounds`, `results_card_early` | phase 2 step 11 | M | PC |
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
| P4-S-VOICE-01 | scripts/voice.gd:458-518 `_body`, `_team`, `relay_targets`, `relay` (PHASE2 card L2-11) | `Core/Net/VoiceRelay.cs` | VM: golden area `voice_relay` (exporter in the card: relay_targets over fixed positions, teams, eliminated, mode echo zones) | - | S | VM | **DONE (PC)**: Core/Net/VoiceRules.cs (RelayTargets, Smooth / LevelNow, Gain, FxTable, OpenMic, VoiceInRate, WobblePitch, Bob*, VoicePlayout); golden voice_relay (tools/port_export/voice_relay.gd: relay_targets on Godot's voice node with a stub game, + codec level / rms); _fx_poll needs a running tree, so VoiceRulesTests check it from the code.
| P4-S-VOICE-02 | scripts/mic.gd:16-81; voice.gd:306-438 (`can_capture`, `apply_prefs`, `voice_mode`, `is_muted`, `is_talking`, `_typing`, `_process` capture, `_wobble`, `_gate`, `_frame`) | `Game/Voice/VoiceCapture.cs` (UnityEngine.Microphone, 20 ms frames into VoiceCodec) | PlayMode with a fake mic clip: a 1 kHz tone gives frames, silence below the gate gives none | P4-S-VOICE-01 | M | PC | **DONE (PC)**: Game/Voice/VoiceCapture.cs (IVoiceCapture: MicCapture on UnityEngine.Microphone + VoiceCodec.Resampler, ToneCapture for --voice-test-tone, QueueCapture = the fake mic for tests), VoiceNet.ClientTick (40 ms frames, the gate: ptt / open / off, typing, focus), --voice-mode=, never --bot / --mute / --lab / --screenshot.
| P4-S-VOICE-03 | voice.gd:439-457 `_s_frame`, :519-561 `_c_frame`, `_place`, :708-762 class `Out` (jitter buffer) | `Game/Voice/VoicePlayback.cs` (one positional AudioSource per speaker, streaming clip) + `VoiceFrameMsg` | scripts/chat_lab.gd `_voice_relay` :240-309 and `_voice_judge` :321-369 as a two-client test | P4-S-VOICE-02 | M | PC | **DONE (PC)**: Game/Voice/VoiceNet.cs (VoiceFrameMsg 55 unreliable ordered, VoiceRelayMsg 56, the 40 fps cap, relay, OnRelay, Place) + VoiceSpeaker.cs (a streaming 16 kHz clip per speaker reading VoicePlayout; flat -1.5 dB or 3D faded by hand).
| P4-S-VOICE-04 | voice.gd:95-279 prefs and buses (`pref`, `set_pref`, `voice_bus`, `fx_bus_name`, `fx_bus`, `_pitch`, `_chorus`, `echo_bus`, `echo_zone`), :562-675 effects (`set_effect`, `clear_effect`, `set_range_boost`, `level`, `_check_mode`, `_fx_poll`, `_send_fx`, `_c_fx`, `fx_enabled`, `bus_of`, `_route`); mode.gd:573-622 | `Assets/SmuckoDome/Audio/Voice.mixer` (groups per effect, made in the editor) + `Game/Voice/VoiceFx.cs`; ModeBase voice bodies | chat_lab.gd `_voice_fx` :384-506, `_voice_level` :507-588, `_voice_ron` :589-647 | P4-S-VOICE-03 | M | PC | **DONE (PC)**: prefs ("voice.*" in UserSettings), effects as filter components on the speaker (no runtime mixer groups in Unity; zapped's phaser -> chorus; pitch via AudioSource.pitch), VoiceFxMsg 57, SetEffect / SetRangeBoost / Level / the mode check, echo zones (a reverb on positional voices inside the box; owned by their mode); ModeBase.VoiceFx (eliminated = ghost) / VoiceEffect / ClearVoiceEffect / VoiceLevel / VoiceRangeBoost / EchoZone. Fixed while there: LobbyMode / FloorIsLava now fall back to the base VoiceFx (Godot super), Critter Court no longer does (Godot returns ""). Wired: Big Rick and the casino stage boosts, Deadline _voice_tick (DlEngineSeams.VoiceTick), Nap and Prop Hunt read VoiceLevel, Fuse Box's garage and the stage echo. Not: the bar's shout at Earl (BarTable left it out).
| P4-S-VOICE-05 | voice.gd:676-707 `_bob_tick` (talking head bob) | PlayerBody visual | PlayMode: a talking peer's head bobs, a silent one does not | P4-S-VOICE-03 | S | PC | **DONE (PC)**: VoiceNet.BobTick (the rig holder's height; VoiceRules.BobEnvelope / BobOffset).
| P4-S-VOICE-06 | scripts/ui/voice_hud.gd (127), voice_players.gd (177), voice_settings.gd (118) | `Game/UI/VoiceHud.cs`, `VoicePlayers.cs`, `VoiceSettings.cs` (one card each) | screenshot; VoiceSettings: the prefs round-trip | P4-S-VOICE-04, P4-S-UI-00 | S x3 | PC | **DONE (PC)**: Game/UI/VoiceHud.cs (ON AIR (+TEAM), talkers), PauseMenu PLAYERS beside the card (join order, HOST, (you), [bot], Mute / Muted; no Kick: the kick system isn't ported), Settings > Voice (rebuilt on show). VoiceUiTests; PC renders.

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
| P4-S-CLIMB-01 **DONE** (Unity, VM 2026-12-10: KinematicMover.cs + KinematicMover.Parkour.cs: the whole platformer step and _parkour_step / _air_ledge / _parkour_off on the predicted mover, state in PlayerMoveState; lava_moves / lava_jump_feel within 0.02 of Godot) | player.gd:1056-1131 `_parkour_step`, `_air_ledge`, `_parkour_off`; :1132-1144 `_set_slick` | `Game/Entities/KinematicMover.Parkour.cs` (on the predicted mover) | games/floor_is_lava/pk_lab.gd checks; `profile_floor_is_lava` (profile_lab.gd) | phase 2 step 7 | M | PC |
| P4-S-CLIMB-02 **DONE** (in KinematicMover.Parkour.cs: _ledge / _fits / _start_mantle / _mantle_tick; lava_pk_feel mantle numbers) | player.gd:1145-1256 `_ledge`, `_fits`, `_start_mantle`, `_mantle_tick` | KinematicMover.Mantle.cs | pk_lab.gd mantle cases | P4-S-CLIMB-01 | M | PC |
| P4-S-CLIMB-03 **DONE** (in KinematicMover.Parkour.cs + Game/Entities/ClimbVolume.cs, Unity layer 8 Climb; lava_climb passes) | player.gd:1257-1389 `_climb_find`, `_climb_n`, `_climb_tick`, `_top_out` (Core/Feel/ClimbTable.cs has the table) | KinematicMover.Climb.cs | FIL `lava_climb`, `lava_climb_16` | P4-S-CLIMB-02 | M | PC |
| P4-S-CLIMB-04 **DONE on the rig** (PC rig c1: Game/Entities/RigIk.cs puts ClimbPoseSolver's targets on the Kenney rig's bones after the animation, influence-blended; ClimbPose uses the rig's own skeleton space, placeholder limbs only with no rig; CharacterRigTests.ClimbIkOnRealBones + the wall_0.00 reach check) | scripts/entities/climb_pose.gd (409), hand_fx.gd climb parts | `Game/Entities/ClimbPose.cs` (visual IK) | screenshot | P4-S-CLIMB-03 | M | PC |
| P4-S-SHOOT-01 **DONE** (Unity, VM 2026-12-10: Game/Feel/LocalShot.cs, Recoil.cs, Hitmarker.cs, GunPredict.cs, RttTracker.cs; ShootKitTests 7/7; Deadline's gunfeel lab uses them. API: section 1.14b) | scripts/feel/local_shot.gd (159), scripts/feel/recoil.gd (87); Core/Feel/WeaponFeel.cs exists | `Game/Feel/LocalShot.cs`, `Game/Feel/Recoil.cs` | `paintball_gunfeel` lab baseline; feel guide tier-1 checks | phase 2 | M | PC |
| P4-S-SHOOT-02 **DONE** (geometry + rewind: Game/Feel/ShotGeom.cs (capsule_hit, ray vs sphere / cylinder, seeded wobble), LagRewind.cs (body history + rewind_for, crowd view lag); ShootKitTests. The shooter movement row was already in KinematicMover (crisp rows). The hitbox_paintball_* labs stay with the Paintball cards) | scripts/modes/paintball/guns.gd:97-123 `capsule_hit` (engine geometry), the shooter row of player.gd movement (`profile_paintball`) | `Game/Feel/ShotGeom.cs`, `Game/Feel/LagRewind.cs` | `hitbox_paintball_*` labs (scripts/hitbox_audit.gd) | P4-S-SHOOT-01 | M | PC |

### 1.14b The S-SHOOT API (SmuckoDome.Game.Feel; for Paintball, Neighbor Siege, Deadline)

Everything is Godot space (System.Numerics, metres, pitch in degrees, yaw in radians), headless-safe, and has no mode
knowledge. The server decides every hit; the client only predicts what it shows. Pattern: Deadline
(`Modes/Deadline/DeadlineMode.Shoot.cs` server, `DeadlineMode.GunLocal.cs` client).

| Piece | Side | What it gives | Calls |
| --- | --- | --- | --- |
| `RttTracker` | both | each peer's round trip (s), measured by the game (FishNet has none per connection; Godot read ENet's). Messages `ShotPingMsg` / `ShotPongMsg` (MessageIds.ShotPing 41 / ShotPong 42) | `Attach(net)` in Configure on every peer; `ServerTick()` every server tick; `Of(pid)` (server: 0 for the host and bots); `Mine` (client); `LabRtt[pid] = s` pins a lab's value; `Dispose()` in OnDestroy |
| `LagRewind` | server | bodies' position history (guns.gd hist_push / hist_at, 30 samples) and how far back a shooter saw | `Record(id, now, pos, up, crouch)` every tick; `At(id, now - LagRewind.RewindFor(rttMs))` -> `HistPose` (Pos, Up, Crouch); `Forget(id)`; `ViewLag(rttS, sendHz, histT, hostLocal)` for a data crowd sent at sendHz (Deadline: with Core `ZHistory.Seen`) |
| `ShotGeom` | both | the hit maths | `CapsuleHit(a, b, pos, up, crouch, bigHead, shape)` -> `BodyHit?` (T 0..1, P, Head); `CapsuleShape` (paintball's numbers by default); `RaySphere`, `RayCyl`, `SegmentSphere`, `ClosestPointsSegments`; `Wobble(aim, spreadRad, WeaponFeel.ShotRng(pid, shotN, ray))`: the same seeded deviation on the shooter's client and the server |
| `GunPredict` | client | the gun's timers run locally (cooldown, magazine, staged reload, ADS blend, sprint / raise, input buffer, rounds in flight) | per physics tick: `Edges(bits, dt, [(bit, "fire"), ...])`, `AdsStep`, `SprintStep`, `BloomStep`, `ReloadStep` (true when the magazine goes in: `MagIn(full)`), `Want/Take(action)`, `Ready(blocked)`, `TakeShot(cd, rounds, bloomAdd, bloomMax)`, `StartReload / StopReload`; on a state packet `Reconcile(srvMag, srvRes, rtt)` (rounds still in flight kept) |
| `LocalShot` | client | my own shot's sounds and tracer objects on the frame of the press, cut when the server refuses | `Begin()` per shot, `Sound(ev, vol, pitch)`, `Track(go, what, life)`, `End()`; `Refuse(serverN, inFlightS)` cuts shots past the server's count; `Tick()` each frame; `Tally`, `Stats` for labs; `SoundSink` (S-AUD hooks real audio here) |
| `Recoil` | client | the camera kick from `WeaponFeel` patterns, its recovery, the hit nudge, pad aim slowdown | `Shot(rig, table, wname, now, scale)` (scale `Lerp(1, WeaponFeel.AdsRecoil, ads)`), `Tick(rig, dt, now)` every frame, `Nudge(rig, mePos, from)`, `AimSlowdown(...)` |
| `Hitmarker` | client | predicted / confirmed / given-up markers, kill / head sounds, hurt arcs | `Predict(Hitmarker.WindowFor(rtt))` when my own ray hits, `Confirm(kind)` on the server's mark (1 hit, 2 kill, 3 head kill, 4 head), `CancelPending()` on a refusal, `Tick()`, `Hurt(from)`, `Pulse()`, `Draw()` from OnGUI (placeholder look), `Stats` |

Server rule of thumb (Deadline 2209-2340, Paintball 869-940): a person's shot is the camera ray (`InputFrame.CamOrigin` +
`Aim`, trusted only near the body: `PlayerBody.HasCam`), wobbled by the shot's seeded roll, tested against targets rewound
by that shooter's round trip, then the gun's own line from the muzzle stops it at a wall right at the muzzle. The shooter's
own client never gets its echo (skip that peer); tell it the real count when the trigger comes up (Deadline `_c_refuse` /
`_c_fired`), so `LocalShot.Refuse` can cut what never fired.

---

## 2. Mode order

Simplest first, each wave reusing what the previous one proved. Inside a mode, cards run in id order; VM cards of
any later mode may run early (they only need dotnet), which is how the local model stays busy while the PC cards
wait for a Claude session.

| Wave | Shared groups that must land first | Modes, in order | Why this order |
| --- | --- | --- | --- |
| 0 | P4-S-RUN-01..04 | (VM, any time) TugOfWar cards 84/85, PatioPanic cards 82/83 (existing local-model cards with golden tests); every mode's `VM` cards | the gates first; the pure rules finish while the PC is busy |
| 1 | S-BLD-01..06, S-FW-01/02/04/08/09, S-UI-00..05, S-AUD-01..03, S-FX-01, S-PROP-01/02/04/05, S-KIN-01 | Template (TPL), Sprinkler Jump leftovers (SJ) | the worked example runs for real; every helper a round game touches is proven on the two smallest games |
| 2 | S-UI-07/09, S-PROP-03 | Driveway Hockey (DH), Patio Panic (PP), Bucket Brigade (BB), Driveway Avalanche (DA), Yard Sale (YS), Fuse Box (FB), Lawn Chairs (LC) | round games whose Core rules are already ported: each is "apply the Core call list to entities" plus labs; teams (DH, BB), kinematic floors (PP), ITs (DA), world buttons (FB), seats as props (LC) |
| 3 | S-TOOL, S-ROPE, S-TAPE, S-VEH, S-AIM, S-FX-02, S-PROP-06/07 | Tug of War (TUG), Tape Bridge (TB), Firefighters (FF), Mow Your Stripes (MOW), Bumper (BUM), Elevator (ELV), Artillery (ART) | each adds one shared mechanism: ropes, tape, tools + fire/water, vehicles (mowers, balls), kinematic cars, turn-based aiming with its own terrain |
| 4 | S-VOICE (voice effects and levels are read by these modes), S-FW-05/06/07, S-UI-08/10..16 | Grandma's Nap (GN), Prop Hunt (PH), Cookout Line (CL), Critter Court (CC), Big Rick (BR), Sentai (SEN) | the 2,500-4,500-line round games: split maps, exporter cards, procgen already in Core |
| 5 | S-CLIMB, S-SHOOT | Floor Is Lava (FIL), Paintball (PB), Neighbor Siege (NS), Deadline (DL) | predicted bodies (platformer, shooter) and the largest files; Deadline is phase 6 in the plan but is a games/ mode, so its split map is here |
| any | S-RM-01..05 | - | the room manager hookup is independent of the modes; do it as soon as phase 2 is done so the owner can host Unity rooms |

A mode is **done** when: its cards are merged, its PlayMode lab class passes headless, `tools/unity_smoke.sh
--mode=<id>` passes with 2 clients and bots on a dedicated server, and it appears in the Unity vote board (LobbyMode's
GAMES list; lobby.gd:703 PARKED still applies).

### Template and Sprinkler Jump (wave 1)

`Modes/Template/TemplateMode.cs` exists (the worked example) and Core has `Modes/Template/TemplateRules.cs`. Sprinkler
Jump is phase 2 step 9 (labs `sj_jump`, `sj_hit`, `sj_duck`, `sj_grace`, `sj_overtime`, `sj_match`); two of its META
labs (games/sprinkler_jump/game.gd:47) are not in step 9.

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-TPL-01 | games/_template/game.gd:1-94; TemplateMode.cs | TemplateMode.cs (make it run: register in ModeRegistry, Build calls work) + `Tests/PlayMode/TemplateLabTests.cs` | 2 bots driven by `BotInput` reach the pool and score; `RoundLines` text equals TemplateRules golden; a 3-round match ends with a results card | wave 1 shared | S | PC |
| P4-TPL-02 | - | `tools/unity_smoke.sh --mode=template` | S-SMOKE passes with 2 clients | P4-TPL-01, P4-S-RUN-02 | S | PC |
| P4-SJ-01 | games/sprinkler_jump/game.gd:186-187 (`sj_big` set-up: 16 bots), :307-309, :762-767 (match end check) | `Tests/PlayMode/SprinklerJumpLabTests.cs` (add `SjBig`) | `sj_big`: 16 bots finish the match, results card lists all 16 | phase 2 step 9 | S | PC |
| P4-SJ-02 | scripts/modes/round_settings_lab.gd:25-173 | (P4-S-LAB-02 run for `sprinkler_jump`) | `sprinkler_jump_settings` | P4-S-LAB-02 | S | PC |

---

## 3. The modes

One section per mode, in the wave order of section 2. Each has: the Unity class, what Core already has and what pure
logic is still missing, the shared pieces it uses, its scene and props, its own messages, its labs (Godot set-up and
check lines, what they assert), its assets, and its cards. Line numbers are Godot master 42be3319. The sections were
researched in parallel and checked with `grep -n '^func'` against that commit; a card holder re-reads the cited range
before pasting it (a range that is off by a few lines is fixed in the card, not in the plan).

### 3.0 Rules common to every mode section

- **Engine-free first.** A mode's PC class only wires entities, fx, sounds and messages to a Core class. Rule code
  that the Core class lacks gets a VM card (local model) before the PC card. Where a Core method needs a ray or a
  shape query, it takes a small `I<Mode>World` callback; the exporter answers it from a scripted table, the Unity
  class from PhysX (Driveway Avalanche's `_aim_point` is the precedent).
- **Exporter cards (`P4-<CODE>-01`, sometimes another).** For modes with no Core rules yet (Grandma's Nap, Prop Hunt,
  Cookout Line, Critter Court, Big Rick, Sentai, Elevator, Floor Is Lava match rules, Paintball, Neighbor Siege,
  Deadline) the first card is Claude's: a `tools/port_export/<area>.gd` exporter on the pattern of
  `tools/port_export/lawn_chairs.gd` (`_cut.gd` lifts the real CONSTS / VARS / FUNCS; fake game / Net / body shims
  record every engine call in order: spawn, despawn, respawn, knock, impulse, fx, announce, end_round), seeded per case
  for global `randf`/`randi` (Core.Rng.GodotGlobalRandom, same draw order), plus the `*Types.cs` file, partial-class
  stubs and the test classes with their golden loaders. After it, each Core card fills exactly one file. Existing
  procgen areas (`grandmas_nap`, `prop_hunt`, `critter_court`, `sentai`, `lava_*`) are kept; rules get new area names.
- **Built-in modes (scripts/modes/*.gd: Tug of War, Tape Bridge, Fire Wars, Elevator, Paintball, Neighbor Siege)**
  extend `mode.gd`, not `round_mode.gd`: ModeBase, not RoundModeBase. Their META lives in scripts/modes/lobby.gd:7-9
  (name/type), :21 (difficulty), :26 (min/max players) and the how-to-play card in scripts/intros.gd; the skeleton card
  copies those into a `ModeMeta` table as TemplateMode.cs does.
- **Lab cards** depend on P4-S-RUN-04 (test side) and P4-S-FW-12 (mode side). Report-only labs get baselines from
  P4-S-RUN-03 and the tolerance the card states. Generic labs (`<id>_settings`, `team_id_<id>`, `bots_<id>`,
  `bots_off_<id>`, `walls_<id>`, `unstuck_<id>`, `hitbox_fit_<id>`, the smoke) are listed per mode but carded once
  in section 1. Long labs (whole matches) are marked `[Category("Slow")]`: no simulation speed-up (owner rule).
- **Sounds.** Every `game.fx(kind)` also plays `Audio.at(kind)`; the shared banks under `audio/` come in through
  P4-S-AUD-01. Modes with their own .ogg files (Fuse Box, Prop Hunt, Big Rick, Sentai's theme) list them. Music
  tracks come from `audio/music.txt` through P4-S-AUD-03.
- **Floor Is Lava moves.** Its rooms/critters Godot work may still land after 42be3319: before any FIL card, re-run
  `grep -n '^func' games/floor_is_lava/game.gd` (and enemies.gd, decor.gd) and fix the ranges in the card.
- **Models** all become placeholder primitives through P4-S-BLD-05 (the owner's graphics redesign comes after the
  port). Each game's `level.png` is its vote/pre-match picture.


---

### Driveway Hockey (`games/driveway_hockey/game.gd`, 1,074 lines, base round_mode.gd) - code DH
**Unity class:** `Modes/DrivewayHockey/DrivewayHockeyMode.cs` (asmdef `SmuckoDome.Modes.DrivewayHockey`). **Order note:** the first real Teams mode after the Template and Sprinkler Jump; its Core is fully ported, so it proves the "engine applies HkCall list" pattern, filler bots (bots that are entities, not just inputs), team spawn data and a kinematic car on RoundModeBase.
**Core rules:** `port/core/Modes/DrivewayHockey/HockeyRules.cs` (635 lines) + `HockeyTypes.cs` (108): DONE (cards 80/81, 0 stubs; `HockeyRulesATests` 8 tests, `HockeyRulesBTests` 1 seeded session; golden `port/golden/driveway_hockey`, exporter `tools/port_export/driveway_hockey.gd`). HkCall kinds are respawn/reset/force/knock/say/end. Missing pure logic: (a) the fx calls were dropped (HockeyRules.cs:426, :481): `game.fx("slap")` game.gd:538, `jingle`+`poof` :604-605, `poof` :654, `kart_beepback`/`kart_horn` :700, `impact` :729 -> need an "fx" HkCall so the engine knows when; (b) `_bins_tick` game.gd:659-688 (bin goalie target, force, wobble torque, 2.5 s down -> reset) is pure maths on pos/up/vel/angvel; (c) `_balance`/`_filler_on` game.gd:247-274 (filler-bot add/remove plan) is pure over team counts.
**Shared pieces used:** S-FW (WallIn, TeamIds, ResetProp, Respawn, team_spawn_data), S-BLD (box/cyl/fence_wall/collider/board/model), S-PROP (lock_tilt, nograb, friction/bounce/damp, continuous_cd, "slippery" meta read by player.gd:445), S-KIN (Gary's car), S-UI-HUD (lines swap, announce, prompt chip), S-UI-RES (award lines), S-UI-PRE (card/controls/settings rounds+bots), S-UI-MODE (team banner: attack direction), S-AUD (6 events), S-FX (poof), S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** `build_static` game.gd:154-198 + `_garage` :200-231 (all Build.* primitives, 2 boards, 4 models). Server entities in `setup_round` :354-405: `prop` "SOUP CAN" (3 cyl parts, mass 1.2, nograb, lock_tilt, friction 0.12, bounce 0.55, continuous_cd) :367-372; 2 `prop` bins (cyl+rim+2 labels, mass 18) :376-381; 2 frozen `prop` oil slicks (meta slippery, random mirrored spot, not in labs) :387-395; `kinematic` car (2 boxes CAR_BODY) :397-399, moved by Core CarTick (z). Filler bots `player` with name/colour/team :276-288, despawned :290-299. Client-only: `_process` :773-792 finds the car by its BoxMesh size and draws `car/sedan` over it (Unity: tag the kinematic with SpawnData "model" instead of mesh sniffing).
**Mode messages:** none (no @rpc; announce/fx go through IGame).
**Labs:**
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| hockey_shot | round_time 999 :236-237; no filler :250-251; no oil/car :387, :403-404; host input per step :895-907 (4 aims LAB_AIMS :889), :918-922 (can behind), :931-935 (hold grab, walk) | :908-915, :923-927, :936-943 | slap sends can within 10 deg of aim and >= 2.5 m in 0.25 s; can 2.5 m behind does not move (<0.3 m); stick-handled can stays within DRIB_R and travels >= 3 m |
| hockey_goal | same set-up + bins_off :878, bins parked :958-959; steps :960-975 (can launched at BLUE goal, at RED goal by host, real slaps from 6 m) | :976-997 | scores 1-0, 1-1 (own goal counted to host :981-984), 2-1, 3-1 and round ends with team_wins[0]=1 :985-989 |
| hockey_rules | :1004-1013 (add bot at -3.1, host grabs at it), :1027-1035 (assist vectors), :1038-1041 (forced _goal), :1060 (team_plan[777]) | :1015-1022, :1036-1037, :1053-1056, :1061-1069 | grabbing a player drops at once (on_grab :630-637); assist pulls from 6 m not 12 m; face-off freezes (<0.3 m) then lets go (>=1.5 m); team plan honoured; card text says WIN_GOALS |
| hockey_bots | per_team 4 :252; host driven by bot_input :417-418 | :430-439 | 4v4 bots finish the match (>= 3 rounds or a winner) with >= 3 goals total |
| driveway_hockey_settings | scripts/modes/round_settings_lab.gd | (S-LAB-SETTINGS) | rounds + bots settings rows apply |
**Assets:** models `suburban/tree-large`, `suburban/tree-small`, `car/cone` x2 (game.gd:193-196), `car/sedan` (:784) -> primitives first (tree = cyl+sphere, cone = cyl, sedan = keep the two collision boxes visible). Sounds (via fx -> Audio.at, res://audio/<event>/): slap (16 files), jingle (12), poof (16), impact (30), kart_horn (2), kart_beepback (2) -> import all six event folders (shared with other modes; S-AUD owns the import). Music set "sporty" (META :25). Textures: none (level.png is the menu thumbnail, registry.gd:108).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-DH-01 | game.gd:518-543, :590-613, :639-657, :690-733 (fx sites only) | port/core/Modes/DrivewayHockey/HockeyRules.cs (+ "fx" HkCall: Text=kind, V=pos, X=size) | `Modes.DrivewayHockey.HockeyRulesBTests` re-golden (exporter records game.fx) | cards 80/81 | S | VM |
| P4-DH-02 | game.gd:247-274 (_balance plan), :659-688 (_bins_tick) | HockeyRules.cs `BalanceStep` (returns add(team)/remove(pid)/stop) + `BinsTick` (HkBin in, force/torque/reset out) | new `Modes.DrivewayHockey.HockeyRulesCTests` (golden area driveway_hockey, bins + balance cases) | 01 | S | VM |
| P4-DH-03 | game.gd:21-48 META, :132-137 _init, :154-231 build_static/_garage | Modes/DrivewayHockey/DrivewayHockeyMode.cs (+ asmdef, csc.rsp as Template) | compiles; `DrivewayHockeyLabTests.BuildsStatic` (goal mouths open: ray through garage at x=+-HX hits back wall :219) | S-BLD, S-FW | S | PC |
| P4-DH-04 | game.gd:233-245, :276-334, :340-470, :476-478, :615-637 (server wiring: start, bots as entities, spawn_data, setup_round spawns, server_tick, RoundTick applying HkCalls + copying Puck/Body state, bins forces, on_grab, countdown can reset :426-427, face-off freeze :428-429) | DrivewayHockeyMode.cs | `DrivewayHockeyLabTests` (P4-DH-05/06) | 02, 03, S-FW, S-PROP, S-KIN, S-FX, S-AUD | M | PC |
| P4-DH-05 | game.gd:736-771 hud/round_lines/prompt_for, :773-804 car model + extra_results | DrivewayHockeyMode.cs | `DrivewayHockeyLabTests.Results` (award lines for goals_by/own_goals/car_hits) | 04, S-UI-HUD, S-UI-RES, S-UI-MODE | S | PC |
| P4-DH-06 | labs hockey_shot :895-946 + hockey_goal :951-1000 (+ lab tick :871-886) | Tests/PlayMode/DrivewayHockeyLabTests.cs | ports both labs' FAIL checks | 04 | S | PC |
| P4-DH-07 | labs hockey_rules :1004-1074 + hockey_bots :430-439 + driveway_hockey_settings | Tests/PlayMode/DrivewayHockeyLabTests.cs | ports the 5 rules steps + full 4v4 bot match | 04, 05, S-LAB-SETTINGS | S | PC |
| P4-DH-08 | Net.lab "smoke" :238-239 | S-SMOKE run `--mode=driveway_hockey` | two clients join, bots fill to 2v2, a goal scores on both | 04-05, S-SMOKE | S | PC |
Risks: dribble force and shot feel depend on prop damping/friction matching Godot (S-PROP); oil "slippery" needs the player mover to read the ground's meta. hockey_rules steps 1 and 3 are pure and could move to HockeyRulesCTests if the PlayMode run is slow; hockey_bots is a full 3-round match (long test: mark [Category("Slow")]).

---

### Patio Panic (`games/patio_panic/game.gd`, 1,105 lines, base round_mode.gd) - code PP

**Unity class:** `Modes/PatioPanic/PatioPanicMode.cs` (asmdef `SmuckoDome.Modes.PatioPanic`). **Order note:** 4th in the phase-4 order, right after hockey. It is the first mode whose whole floor is kinematic entities that get respawned all the time (boards are despawned and spawned again in a new colour). That makes it the proving case for S-KIN plus net_flags tinting. It has no mode messages.

**Core rules:** `port/core/Modes/PatioPanic/PatioRules.cs` (301 lines) + `PatioTypes.cs` (74 lines) are a **partial stub**. Only GridFor, Headcount, TilePos, TileAt and RoundSpawn are implemented (PatioRules.cs:86-115). The other 36 methods throw NotImplementedException. Card 82 (A, gate `Modes.PatioPanic.PatioRulesATests`) and card 83 (B, gate `Modes.PatioPanic.PatioRulesBTests`) are still pending. Every engine card depends on them.
Pure logic that cards 82/83 do not cover (taken by P4-PP-01):
- `_board_parts` / `_shape_parts` (game.gd:257-304), which build the part dicts for each colour and shape.
- `_flag_spots` (:217-222).
- The flag transform plus parts from `_set_flags` (:377-390).
- The board pose for each state from `_tiles_tick`: the shake jitter and tilt plus the blink (:586-591), the fall (:592-600) and the rise (:601-606).

Card 83 covers only the state side of `_tiles_tick`.

**Shared pieces used:**
- S-FW: wall_in, players/everyone, respawn, safe_spot, award, VoiceFx base.
- S-BLD: box/cyl/collider/board/model.
- S-KIN: board and flag entities, net_flags `_tint`.
- S-FX: splash.
- S-AUD: creak.
- S-UI-HUD: announce only (the HUD has no lines, round_lines :805).
- S-UI-RES: award lines.
- S-UI-PRE: META card.
- S-VOICE: "muffled" in the water.
- S-LAB-SETTINGS, S-LAB-ROUND, S-SMOKE.

**Scene and props:**
- `build_static` (:142-192):
  - wall_in (:143)
  - four grass slabs leaving a hole for the pool (:146-150)
  - stone coping (:151-154)
  - `_scenery()` (:155 -> :195-214): client-only; houses, trees and bushes from a seeded RNG (seed 11), skipped on dedicated
  - basin and walls (:157-161)
  - see-through water box with no collider (:162)
  - deck posts (:164-166)
  - invisible rim colliders (:168-170)
  - flagpoles at `_flag_spots` (:172-174)
  - lifeguard chair (:176-184)
  - boards "PATIO PANIC" and "NO RUNNING" (:185-186)
  - the lounge plus a "DRIP DRY" board and 4 `furniture/loungeChair` models (:188-192)
- Entities, all spawned by the server:
  - Boards: `kinematic`, `{"parts": _board_parts(ci)}`, grid x grid of them in `setup_round` (:343). They are re-spawned in a new colour by `_reskin` (:637-641) while under water, and despawned at :327 and :639. Shaking boards set `net_flags = 1` (`_flag` :626-634), which the client tints through `kinematic.gd:60 _tint`.
  - Flags: 4 `kinematic` entities with `{"parts": flag + _shape_parts(vertical)}` in `_set_flags` (:377-390). They are re-spawned on every call and every reset.
  - Lab bots: `player` with spawn_data + peer/name/color (`_spawn_my_bots` :893-908).
- The server sets board transforms every tick (`_tiles_tick` :578-610, `_reset_boards` :617). The kinematic entity interpolates them on clients.

**Mode messages:** none. There is no @rpc. Everything rides on entity state, net_flags, `game.announce` (:497 call colour, :531 "FASTER!", :682 SPLASH line), `game.sfx` (:501) and `game.fx` (:511, :675).

**Labs:** the PlayMode class is `Tests/PlayMode/PatioPanicLabTests.cs`. The mode keeps a `Lab` string field (Net.lab) so its in-mode lab branches port as they are. All labs set up 1 host (peer 1) plus `_spawn_my_bots(k)` in `setup_round` (:316-324).
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| pp_call | 1 bot (:318); round_time 999, board A = grid+1, board B = another colour > 2.5T away, cyc_t 3 (:361-368); inputs zeroed (:429, :432-433); host on A, bot on B (:912-917) | :918-957 (FAIL :950-956), timeout :958-960 | only non-called boards shake; host on the called colour stays dry; bot on B is out and on the lounge; every board comes back up |
| pp_judge | 1 bot (:318); same A/B pick (:361-368) + round_time 999 (:373-375); host hops every 0.9 s (:434-435); bot on A, host on B (:967-973) | :974-989 (FAIL :985) | the hopping host is judged out within JUDGE_T+0.05 of the drop (judged >= 1); the bot on the called board stays in |
| pp_shove | 1 bot (:318); round_time 999, cyc_t 999 so there are no calls (:370-372); bots idle, host input = `_lab_inp` (:442-445) | `_lab_shove_tick` :994-1030, verdict :1033-1050 | the bump hits, has no knockdown, never puts the bot in the pool alone, mid peak about 1-1.5 m, edge bump keeps x inside the deck, rise is small |
| pp_match | 7 bots (:316-317); host driven by bot_input (:430-431) | `is_over` :1053-1071 | one match winner, outs >= players, 0 repeated calls, squeeze_max <= 2, round lengths in [5, round_time+OVERTIME_MAX+1] |
| pp_big | 15 bots, 16 players (:323-324); host bot-driven (:430-431) | :1053-1071 | same as pp_match at the lobby cap (8x8 grid) |
| pp_overtime | 2 bots, round_time 6 (:320-322); host bot-driven (:430-431) | :436-441 | the buzzer with 3 dry goes to overtime and ends in overtime with exactly 1 winner |
| patio_panic_settings | scripts/modes/round_settings_lab.gd | (shared) | S-LAB-SETTINGS |

**Assets:**
- Models (all become primitives): `furniture/loungeChair` (:191); `suburban/<Build.HOUSES>`, `Build.TREES`, `Build.BUSHES` (:207-212, client scenery). The scenery can be one grey box or cylinder per model call, placed by the same seeded RNG. Everything else is already primitive boxes and cylinders, including the board and flag shapes (flat boxes and discs).
- Sounds to import: `audio/creak/creak_0..2.ogg` (sfx "creak" :501) and `audio/splash/*` (through fx "splash" :511, :675, S-FX/S-AUD).
- Textures: none. Water is a translucent colour (alpha 0.55, :162) and needs a transparent material in S-BLD. `level.png` is the vote-board thumbnail (shared menu asset).

**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-PP-01 | game.gd:217-222, :257-304, :377-390 (parts/xf only), :578-610 (pose only) | port/core/Modes/PatioPanic/PatioBoards.cs | `Modes.PatioPanic.PatioBoardsTests` (golden area `patio_panic`; extend tools/port_export/patio_panic.gd with `boards` cases: parts for ci 0-5 flat and vertical, flag xfs, pose at states 1/2/4 over t) | 82 | S | VM |
| P4-PP-02 | game.gd:1-140 (META, consts, _init), :142-214 (build_static, _scenery) | Modes/PatioPanic/PatioPanicMode.cs + asmdef | compiles; PlayMode smoke `PatioPanicLabTests.BuildsStatic` (rim colliders present, water has no collider) | S-BLD, S-FW, S-UI-PRE | S | PC |
| P4-PP-03 | game.gd:315-392 (setup_round entities, _set_flags), :426-476 (server/round tick wiring), :578-686 (tiles apply, _reset_boards, _flag/_tint, _reskin, pending, lounge, out, splash fx/announce), :476-535 announce/sfx side effects | PatioPanicMode.cs | `PatioPanicLabTests.PpCall` (P4-PP-05) | 82, 83, P4-PP-01, P4-PP-02, S-KIN, S-FX, S-AUD, S-UI-HUD | M | PC |
| P4-PP-04 | game.gd:687-831 (pname_of, alive_ids, voice_fx, timeout/overtime hooks, end_round, bench_spot, fell/spawned, on_slap -> bump impulses, prompt_for, extra_results), :1075-1105 (_sum, unstuck_point/allowed) | PatioPanicMode.cs | `PatioPanicLabTests.PpShove`, `PpOvertime` | P4-PP-03, S-FW, S-VOICE, S-UI-RES | S | PC |
| P4-PP-05 | labs pp_call, pp_judge: :316-375 lab branches, :426-435, :893-908, :910-989 | Tests/PlayMode/PatioPanicLabTests.cs | ports the FAIL keys at :950-959, :985-988 | P4-PP-03 | S | PC |
| P4-PP-06 | lab pp_shove: :370-372, :442-445, :994-1050 | PatioPanicLabTests.cs | ports :1035-1048 | P4-PP-04 | S | PC |
| P4-PP-07 | labs pp_match, pp_big, pp_overtime: :316-324, :430-441, :1053-1071; plus S-LAB-SETTINGS row and `S-SMOKE --mode=patio_panic` | PatioPanicLabTests.cs | ports :440, :1060-1070; two-client smoke | P4-PP-04, S-LAB-SETTINGS, S-SMOKE | S | PC |

Risks:
- Boards are re-spawned (despawn plus spawn) on every reskin and flags on every call. At 8x8 that is up to 64 spawns per drop, so S-KIN spawn and despawn traffic must handle bursts (pp_big is the gate).
- The bump in on_slap replaces the stock slap impulse (:757-803). The engine side must cancel player.gd's knockdown in the same tick, or pp_shove's "no knockdown" fails.
- The judge is by position at JUDGE_T, so board colliders must actually move (kinematic bodies, not visuals only) for pp_call's "bot falls in".

---

### Bucket Brigade (`games/bucket_brigade/game.gd`, 1,287 lines, base round_mode.gd) - code BB
**Unity class:** `Modes/BucketBrigade/BucketBrigadeMode.cs` (asmdef `SmuckoDome.Modes.BucketBrigade`). **Order note:** 8th in the phase-4 order (after Hockey and Patio Panic). It is the first mode where held props carry their own state (litres per bucket, held by HANDLE) and the first mode-state message streamed to clients (pool levels, bucket levels). Its rules are already fully in Core, so the Unity side is mostly wiring.
**Core rules:** `port/core/Modes/BucketBrigade/BucketRules.cs` (756 lines) + `BucketTypes.cs` (BbBody, BbBucket, BbRoster, BbBot, BbState, BbCall record of engine calls). Cards 86/87 are PORTED, with tests `port/tests/Modes/BucketBrigade/BucketRulesATests.cs` (Consts, Misc, Tap, Bots) and `BucketRulesBTests.cs` (Sessions: 16 seeded rounds), golden area `bucket_brigade`, exporter `tools/port_export/bucket_brigade.gd`. They cover side/pool_c/noz/flat, pname_of, spawn team, bench/home_dir/round_spawn, bucket home, pool_at, timeout_winners, hud bars, rounded, best tap, bot_input, round_tick, the player and bucket ticks, nearest_under, home, pour, spill, splash, on_slap and on_prop_fell. Pure logic still missing:
- setup_round's cap and bucket count, plus the screenshot fill levels (game.gd:338-345, 352-366).
- The _balance filler-bot decision (game.gd:241-268; per_team at :246, MAX_PLAYERS check at :260).
- prompt_for's text choice (game.gd:821-840, given held / litres / distances).
- extra_results award lines (game.gd:843-850).
- hud bar text (Core has HudBars already, :808-814).
**Shared pieces used:**
- S-FW: Players, TeamIds, PNameOf, Setting, award.
- S-BLD: box, cyl, surround, fence_wall, board, banner, model, water_mat.
- S-PROP: bucket prop, grab_local, inertia.
- S-FX: splash, poof.
- S-AUD: spigot, glug, ding.
- S-NET: `_c_state`.
- S-UI-HUD: bars, prompt.
- S-UI-RES: award lines.
- S-UI-PRE: card.
- S-LAB-SETTINGS: settings lab.
- S-LAB-ROUND: round machine.
- S-SMOKE: dedicated two-client run.
**Scene and props:**
- `build_static` is game.gd:170-203; `_pool(t, tc)` is :204-228. Together they build the lawn, fences, team-tinted halves, the spigot post with 4 taps (water stream cylinder and wet patch, :187-196), the "SPIGOT" board, 2 trees, and per team a ring of rim segments, the water cylinder `_pool_water[t]` (:214), the gauge `_gauge[t]` (:221) and a banner.
- Entities:
  - `player` filler bots: game.gd:278 (`_add_bot`, peer 940+, team colour, name "Bot "+BOT_NAMES) and despawn at :293.
  - `prop` "BUCKET" n = clamp(players+2, 4, 12) (2 in the deliver/spill labs). Spawned at :354-357 with a cyl part (r 0.24, h 0.36), mass 1.5, fragility 0, friction 0.8, adamp 1, model "survival/bucket", and inertia set at :358. Despawned at :346.
- Engine-side mutations:
  - `q.grab_local = HANDLE` (:509).
  - The sprint push force (:447-451).
  - The splash impulse and knock (BbCall; GDScript :691-699).
  - `p._release()` when benched (:443-445).
  - `_home` uses reset_prop (:606-614).
  - announce, then end_round at full pool (:429-433).
- Client-only visuals:
  - `_process` (:756-802) scales the pool water and gauge from `_cl` and adds the wobble tilt.
  - It also adds a water-disc MeshInstance inside every bucket entity at its level (CylinderMesh + `Build.water_mat`).
  - `prompt_for` reads the held bucket's level from `_cl` (:804-806).
**Mode messages:** `_c_state(d)` @rpc authority/call_remote/unreliable_ordered at game.gd:751-753 becomes `BbStateMsg` {pools float[2], cap, levels map eid->L, wob float[2]}. It is sent at 10 Hz from `_broadcast_state` (:735-741) via `_fx_all` (:743-748; local call when not dedicated, plus the audience).
**Labs:**
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| bucket_deliver | round_time 999, no filler bots (:232-233, :244-245), 2 buckets (:351-352); `_lab_tick` (:1004-1020), `_hold` (:1022-1029), host respawned under a team-side tap (:1032-1048) | :1045-1048 fill, :1056-1063 carry/pour, verdict :1066-1075 | bucket fills to 10 L under a tap; arrives with >= 6 L; own pool rises by >= 95% of the poured amount, enemy pool stays 0 |
| bucket_spill | foe bot via `_add_bot` (:1086-1089); step 0 tipped bucket (:1093-1101); steps 1-2 walk / sprint 6 m (:1107-1116); step 3 foe holds and host slaps (:1134-1146); step 4 throw (:1156-1172) | :1102-1104, :1117-1130, :1147-1150, :1173-1184 | tipped bucket drains to <= 2 L; walking spills <= 3 L; sprint is faster and spills 0.3-3 L more; a slap spills >= HIT_SPILL; a thrown bucket empties, splashes and knocks the foe |
| bucket_rules | foe bot (:1194-1196); step 0 enemy pool set to 20 L, three slap presses at 0.5 / 1.0 / 0.6+CD (:1203-1212); step 1 steal and steal-back (:1220-1234); step 2 flick-release over own pool (:1248-1266); `_once` (:1282-1287) | :1213-1218, :1235-1245, :1267-1278 | slosh = 1 L per press with a 2 s cooldown; steal works once and the steal-back is refused (STEAL_LOCK); a release over your own pool pours (no splash, >= 9 L); card text says "60 s" |
| bucket_bots | 4 a side (:246), host driven by bot_input (:386-387) | :395-406 | match finishes with a winner and >= 60 L delivered in total |
| bucket_brigade_settings | S-LAB-SETTINGS | - | generic |
**Assets:**
- Models: `survival/bucket` (models/survival/bucket.glb; the prop's model) and `suburban/tree-large` / `tree-small` (:198-199). The bucket becomes a grey cylinder primitive (it already has the cyl part) and the trees become primitives.
- Sounds: `spigot` (audio/spigot/spigot_0-1.ogg), `glug` (audio/glug/glug_0-1.ogg) and `ding` (audio/ding/) need importing; fx `splash` and `poof` come through S-FX.
- Textures: none beyond `Build.water_mat` (a translucent material, S-BLD).
- Music: "sporty" (S-AUD).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-BB-01 | game.gd:241-268 (_balance decision), :338-345 + :352 + :362-366 (cap, bucket count, shot levels) | port/core/Modes/BucketBrigade/BucketSetup.cs (+ exporter section in tools/port_export/bucket_brigade.gd) | `Modes.BucketBrigade.BucketSetupTests` (golden `bucket_brigade/setup`: team counts -> add/remove plan; players -> cap, n) | cards 86/87 | S | VM |
| P4-BB-02 | game.gd:821-850 (prompt_for text, extra_results lines), :808-814 hud text | port/core/Modes/BucketBrigade/BucketText.cs | `Modes.BucketBrigade.BucketTextTests` (golden `bucket_brigade/text`) | 86 | S | VM |
| P4-BB-03 | game.gd:23-52 META, :135-140 _init, :170-228 build_static/_pool | Modes/BucketBrigade/BucketBrigadeMode.cs (+ asmdef) | compiles; PlayMode `BucketBrigadeLabTests.BuildsStatic` (pool water and gauge nodes exist) | S-FW, S-BLD | S | PC |
| P4-BB-04 | game.gd:229-337 (server_start, bots add/remove, spawn_data, on_player_spawned, bench/home/spawn delegations), :338-361 bucket spawns, :380-394 server_tick | BucketBrigadeMode.cs | PlayMode `BucketBrigadeLabTests.Bots` (bucket_bots) | 03, BB-01, S-FW, S-PROP, S-LAB-ROUND | M | PC |
| P4-BB-05 | game.gd:409-734 glue: round_tick hands map (:409-433), build BbBody/BbBucket views, call BucketRules.RoundTick/OnSlap/OnPropFell, apply BbCall list (force, impulse, knock, release, reset_prop, grab_local HANDLE, fx, sfx, announce, end_round) | BucketBrigadeMode.cs (+ BucketCalls.cs applier) | `BucketBrigadeLabTests.Deliver`, `.Spill` (bucket_deliver, bucket_spill) | 04, S-PROP, S-FX, S-AUD | M | PC |
| P4-BB-06 | game.gd:735-753 _broadcast_state/_fx_all/_c_state | Net message `BbStateMsg` + MessageIds entry + handler in BucketBrigadeMode.cs | PlayMode `BucketBrigadeLabTests.StateReachesClient` (two-process via S-SMOKE: pool level visible on client) | 05, S-NET | S | PC |
| P4-BB-07 | game.gd:756-806 client visuals (pool/gauge scale, wobble, bucket water discs), hud/round_lines/prompt_for/extra_results wiring (:808-850) | BucketBrigadeMode.cs (ClientFrame, Hud, PromptFor, ExtraResults) | `BucketBrigadeLabTests.Visuals` (disc height follows level); text via BB-02 | 06, BB-02, S-UI-HUD, S-UI-RES | S | PC |
| P4-BB-08 | lab driver game.gd:1004-1031 + bucket_deliver :1032-1080 + bucket_spill :1081-1189 | Tests/PlayMode/BucketBrigadeLabTests.cs | ports the bucket_deliver and bucket_spill verdicts (table above) | 05 | M | PC |
| P4-BB-09 | bucket_rules :1190-1287, bucket_bots :395-406, bucket_brigade_settings | BucketBrigadeLabTests.cs | ports the bucket_rules, bucket_bots and settings verdicts | 08, S-LAB-SETTINGS | S | PC |
| P4-BB-10 | whole mode | S-SMOKE run `--mode=bucket_brigade` | two clients and a dedicated server finish a match | 01-09, S-SMOKE | S | PC |

Notes and risks:
- Holding by HANDLE (`grab_local`) and the mode's own sprint force depend on S-PROP and the player mover matching Godot's carry speed (3.85 walk / 5.6 sprint). The spill labs check exactly these numbers, so tune them against Godot.
- Steal resolution reads `p.grab_target` across all players each tick (:413-421). The Unity IPlayer must expose the grab target.
- Lab hooks into BbState (`_lab.splash_hits` is incremented inside `_splash` at :701) need a test seam, such as a splash-hit counter on BbState or an event.

---

### Driveway Avalanche (`games/driveway_avalanche/game.gd`, 1313 lines, base round_mode.gd) - code DA
**Unity class:** `Modes/DrivewayAvalanche/DrivewayAvalancheMode.cs` (asmdef `SmuckoDome.Modes.DrivewayAvalanche`). **Order note:** #9 in the phase-4 order; the first 1-vs-All round mode (round_mode.gd `_pick_its` / `is_it` / `crowd_ids` / IT_WIN_POINTS), so it proves the IT side of RoundModeBase, and the first mode that rewrites an IT's inputs before the bodies step (`_it_inputs`).
**Core rules:** `port/core/Modes/DrivewayAvalanche/AvalancheRules.cs` (558 lines) + `AvalancheTypes.cs` (106): cards 88/89 ported, no stubs (gates `Modes.DrivewayAvalanche.AvalancheRulesATests` golden areas consts/hill/shove/roll, `AvalancheRulesBTests` area sessions, 20 seeded rounds). Covers hill geometry (game.gd:171-195), rate_for / roll_dir (389-408), round_spawn, present ITs / climbers, shove target, _roll (683-719, entity spawn via a `Func<int>` eid), setup ITs, IT inputs (569-587), end_round side wins, round_tick / _tick_it / _tick_junk / _tick_climber / _shove / _bowl (603-869), on_player_fell, timeout_winners. Still missing (pure): bots `bot_input` / `_bot_it` / `_bot_climber` + ROUTES (game.gd:124-128, 1004-1159; deterministic, no rand, reads only bodies, junk positions and `_st`); `extra_results` award lines (875-886); `prompt_for` text from the client state (914-937) and the `_broadcast_state` payload (889-901); `_junk_data` part tables (721-750, uses randi for colours).
**Shared pieces used:** S-FW (WallIn, Players, PNameOf, IT pick, unstuck), S-BLD (Box/Paint/FenceLine/FenceWall/Collider/Barrier/Board/Hint/Model), S-PROP (junk props, model hulls for car/bushes, life), S-AUD (5 events), S-FX (poof), S-NET (state message), S-UI-HUD (prompt chip, announce), S-UI-RES (award lines), S-UI-PRE (META card/settings), S-LAB-SETTINGS, S-SMOKE (`Net.lab == "smoke"` rolls/hits, game.gd:594-596).
Framework gap to flag to S-FW: RoundModeBase.cs has `IsIt` / `CrowdIds` (lines 74-75) but no virtual for `_pick_its` (round_mode.gd:374) or `_drive_bots`; DA overrides both (game.gd:451-461, 554-564). Add `protected virtual void PickIts()` and `protected virtual void DriveBots(double dt)`.
**Scene and props:** build_static game.gd:200-227 + _build_cover 230-268 + _build_top 271-296 + _build_sides 299-317 (~118 lines): a rotated "frame" slab for the slope (atan2(9,30) = 16.7 deg), landing block, garage/house, decorative junk pile, stepped stone walls, invisible boundary colliders (meta `hitbox_skip` = "boundary", 312-315). ModelHull.body / ModelHull.solid for the sedan (234) and bushes (258) with box/cyl fallbacks. Server entities: start-pen barrier `Build.barrier` (435, toggled collision layer 2 in countdown, 527-528); junk `game.spawn("prop", xf, _junk_data(kind))` (700, data 721-750: bin / tyre / ball / grill / FRIDGE, parts lists, `vel`, `life` = 10, metas junk/by/hits, collision exception with the IT, angular velocity spin 708-714, cap MAX_JUNK 26 via despawn 716-717); demo-avalanche junk with pid 0 (538-551, solo host only); shot/lab bots `game.spawn("player", street_spot, {peer, name, color})` (440, 447). Client-only: camera turn + "YOU'RE IT" announce once per round (940-959), roll guide of 10 unshaded spheres along roll_dir with a ray from the rig (962-1001).
**Mode messages:** `_c_state` @rpc game.gd:904-906 (10 Hz unreliable_ordered: its, per-IT [sel, cd, fridge cd, shove cd], immunity, round, phase, rate) -> `DaStateMsg`; `_c_sound` @rpc 909-911 (via `_fx_all` 363-368) -> no new message: use `IGame.Sfx(evt, pos, size, pitch)`.
**Labs:** (one class `Tests/PlayMode/DrivewayAvalancheLabTests.cs`; host = peer 1, lab bots peers 900+)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| da_hit | 1 bot (431, 444-449), IT = bot 900 (452-454); host on slope z 0, IT at top, bin at t 0.4, host reset at 4.5 s, fridge at 4.8 (1177-1194) | 1209-1228 | a bin and then the fridge each bowl the climber over and slide him >= 2 m downhill (hit_bin / hit_fridge counters) |
| da_top | 1 bot IT (431, 452-454); host just under the lip running at the IT with sprint (1195-1202) | 1203-1204 (6 s timeout), 1233-1241 | reaching the top and tagging wins the round for the climbers: host in winners, tags[1] == 1 |
| da_match | 3 bots (432), normal IT pick, full ROUNDS with bot_input | 1242-1256 | match finishes with a winner, >= 3 junk hits over the match |
| da_scale | 11 bots (433) -> 12 players | 1257-1266 | two ITs and rate() <= 0.8 |
| da_rules | 2 bots, host is IT (434, 455-457); host at top, b0 3 m away, b1 1.25 m (1272-1291) | 1292-1313 | shove skips a climber in grace and beyond SHOVE_R 2.6, hits the near one; rate_for(10) = 0.7, rate_for(1) = 1.3; card text has "(45 s)" |
| driveway_avalanche_settings | S-LAB-SETTINGS (scripts/modes/round_settings_lab.gd) | - | generic settings lab (it / rounds / bots rows, game.gd:55-59) |
**Assets:** models: `car/sedan` (234-236, also its hull), `platformer/hedge` (247), `nature/plant_bushLarge` (258-259, hull), `nature/tree_oak` (265), `suburban/fence` (FenceLine 309-310), plus Surround / FenceWall kits from S-BLD -> all placeholder primitives (the GDScript already has box/cyl fallbacks for car, hedge, bushes: use those). Junk is primitives already (parts lists). Paint text "SLOW" (219). Sounds (scripts/audio.gd events, no .ogg in the game folder): `grab`, `boom`, `slap`, `oof`, `impact`, `jingle` (636, 677, 717, 820-821, 862-863) -> come with S-AUD's event import. Fx: `poof` (819). Textures: none (level.png is the vote picture only).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-DA-01 | game.gd:124-128 ROUTES, 1004-1159 bot_input/_bot_it/_bot_climber | port/core/Modes/DrivewayAvalanche/AvalancheBots.cs (+ bot brain state in AvalancheTypes.cs) | `Modes.DrivewayAvalanche.AvalancheBotsTests`, new golden area `bots` (extend tools/port_export/driveway_avalanche.gd: scripted bodies/junk, input per tick) | cards 88, 89 | S | VM |
| P4-DA-02 | game.gd:875-886 extra_results, 889-901 state payload, 914-937 prompt_for, 721-750 _junk_data tables | port/core/Modes/DrivewayAvalanche/AvalancheText.cs | `Modes.DrivewayAvalanche.AvalancheTextTests`, golden area `texts` (same exporter) | cards 88, 89 | S | VM |
| P4-DA-03 | game.gd:35-122 META + consts, 160-166 _init, 200-317 build_static/_build_cover/_build_top/_build_sides | Modes/DrivewayAvalanche/DrivewayAvalancheMode.cs (+ asmdef, csc.rsp) | `DrivewayAvalancheLabTests.BuildStatic` (slope collider top matches SurfaceY at z -10/0/10; boundary colliders present) | S-BLD, S-PROP (hulls), S-UI-PRE | S | PC |
| P4-DA-04 | game.gd:411-427 _aim_point, 429-442 server_start, 451-461 _pick_its, 463-523 round hooks/_ensure_its, 525-564 server_tick/_demo/_drive_bots, 569-612 _it_inputs/end_round/round_tick; apply Core's DaCall log (respawn, knock, forces, junk spawn/despawn, sounds, poof) | DrivewayAvalancheMode.cs | `DrivewayAvalancheLabTests.DaHit`, `.DaTop` (labs da_hit, da_top) | P4-DA-03, P4-DA-01, S-FW (+PickIts/DriveBots virtuals), S-PROP, S-AUD, S-FX | M | PC |
| P4-DA-05 | game.gd:889-911 state + sound rpcs, 914-937 prompt_for, 940-1001 client camera/announce/roll guide | DrivewayAvalancheMode.cs + `DaStateMsg` in Net/Messages | `DrivewayAvalancheLabTests.ClientState` (two-client: IT prompt shows roll kind, guide visible only for the IT) | P4-DA-04, P4-DA-02, S-NET, S-UI-HUD | S | PC |
| P4-DA-06 | labs game.gd:1242-1269 (da_match, da_scale), 1272-1313 (da_rules) + extra_results wiring 875-886 | Tests/PlayMode/DrivewayAvalancheLabTests.cs | `.DaMatch`, `.DaScale`, `.DaRules` | P4-DA-04, P4-DA-02, S-UI-RES | S | PC |
| P4-DA-07 | settings lab + smoke (594-596) | (shared runners) | S-LAB-SETTINGS with mode driveway_avalanche; S-SMOKE `--mode=driveway_avalanche` | P4-DA-05, S-LAB-SETTINGS, S-SMOKE | S | PC |
Risks: junk feel (bowl push/slide) depends on PhysX rolling vs Jolt-ish Godot: da_hit's ">= 2 m slide" is the tuning gate, expect SLIDE_F/push tweaks. The start pen toggles `collision_layer` each tick (527-528): needs a layer setter on the barrier object. The IT input rewrite must run after bot inputs and before the bodies step (order in 554-564), same tick slot as HandsLabMode's ServerTick.

---

### Yard Sale (`games/yard_sale/game.gd`, 1,324 lines, base round_mode.gd) - code YS
**Unity class:** `Modes/YardSale/YardSaleMode.cs` (asmdef `SmuckoDome.Modes.YardSale`). **Order note:** #11 in the phase-4 order. It is the first FFA mode whose score is "value lying on your blanket" (live banking, raids, snatches), and it reprices props by respawning them (clients learn a prop's value only at spawn). Its Core is the most complete of the five (cards 90/91 done), so the PC side is mostly applying a call log.
**Core rules:** `port/core/Modes/YardSale/YardRules.cs` (872 lines) + `YardTypes.cs` (124) are ported. Tests: `port/tests/Modes/YardSale/YardRulesATests.cs`, `YardRulesBTests.cs` (12 seeded rounds), golden `port/golden/yard_sale/{consts,misc,sessions}.json`, exporter `tools/port_export/yard_sale.gd`. Ported: RingPos, RoundSpawn, FreeBlanketSpot, NameOf, PickKind, Slots, SlotFree, Worth, Holders, BlanketAt, Guarded, OnTable, RoundLines, Steer, SetupRound, GiveBlanket, SpawnItem, Restock, CleanupItems, Reprice, RoundTick, Snatch/Drag/Bank/BoundsTick, OnPlayerFell, OvertimeBegin/Check/Pick, TimeoutWinners, EventsTick, HalfPrice, SoakAll, SpawnBarb, BarbTick. Engine calls go into `YsState.Log` (`YsCall`), and the engine applies them. **Still missing (pure):** bots `bot_input` game.gd:947-1012 and `_bot_pick` :1040-1067 (YardRules.cs:18 says "not carded yet"); the `match_winners` tie-break on match_banked :918-929 and the `extra_results` lines :932-944; the recompute_target bookkeeping :289-303 (blanket/stash erase, items' bank cleared); `voice_fx` balloon test :487-494; `on_prop_damaged` broken credit :669-673.
**Shared pieces used:** S-FW (WallIn, Players, PNameOf, SafeSpot, award/bump), S-BLD (box/cyl/surround/fence_wall/board/model/collider), S-PROP (prop data: value, health, fragility, frozen, nograb, status, label_h, adamp, lock_tilt, ai "shopper", shatter), S-UI-HUD (announce, round line), S-UI-RES (award lines), S-UI-PRE (card), S-AUD (cash/steal sfx), S-FX (poof/slap/jingle/splash), S-VOICE (helium), S-LAB-SETTINGS, S-LAB-ROUND, S-SMOKE.
**Scene and props:** `build_static` game.gd:156-181: wall_in :157, grass box, surround "nwe", 4 fence walls :160-162, 4 tables (model `furniture/table` + collider, or a box when dedicated/missing) :163-169, pedestal cyls :171-172, 3 boards :173-175, signpost model :176, 6 `furniture/cardboardBoxOpen` :177-179. Spawned (server): blanket prop `_give_blanket` :245-260 (cyl r 1.3, nocol, frozen, nograb, status "%s's blanket", player colour); items `spawn_item` :387-395 with data from `_item_data` :319-367 (box/cyl/sphere parts + model per kind; gnome/guitar/balloon/flamingo are parts only); reprice respawn `_reprice` :456-485 (copies data/health/velocity/meta, holders re-grab via `_grab`); Bargain Barb `_spawn_barb` :818-826 (prop, model `characters/character-female-c`, ai "shopper", lock_tilt, mass 45); Barb's steering force and yaw are applied in `_barb_tick` :829-881 (Core gives the wanted velocity, the engine applies `apply_central_force`). Carry drag force `_drag_tick` :589-597 (engine force from the Core k). Client-only: nothing mode-specific (no `_process`); rain is server `game.fx("splash")` puffs :775-778.
**Mode messages:** none (no @rpc). `MessageIds.YardSale = 900` stays reserved and unused.
**Labs:**
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| ys_bank | unit lab :306-307 (no restock, round_time 999 :236-238); `_lab_tick` :1081-1092; `_lab_bank` phases 0-5 :1136-1181 (walk empty, spawn TV :1158, grab, walk with it, carry home) | :1162-1165, :1186-1197 | the TV can be picked up; banking it scores exactly worth(TV) in round_points; speed with TV / empty <= 0.6 |
| ys_steal | 1 bot :196-197; `_lab_steal` :1202-1253 (gnome on bot's blanket, bot guards, then wanders off, host raids, carries home); snatch set-up :1267-1272 | :1222-1226, :1241-1244, :1259-1266, :1277-1280, :1286-1292 | a guarded blanket can't be grabbed from; an unguarded one can; the raid moves $20 (bot 20->0, host 20, stolen 20); the newest grab snatches from hands |
| ys_check | 14 bots :198-199; `_lab_check` :1097-1120 (15-blanket ring, flamingo + TV spawned, a radio banked by a leaver, despawn + on_player_left) | :1121-1123 | late spot clears every blanket by >= BL_GAP; Barb won't buy the flamingo but would buy a TV; leaver's blanket/stash gone and its item unbanked |
| ys_overtime | 2 bots, round_time 3 :200-202; inputs only in overtime :537-540 | :541-545 | a level buzzer goes to overtime (>= 1) and ends with one winner |
| ys_match | 7 bots :194-195; host driven by bot_input :535-536 | `is_over` :1295-1309 | full match: one winner, banked_total >= 100, HALF PRICE happened, a rain every round |
| ys_big | 15 bots (16 players) :203-204; host bot :535-536 | :1297-1309 (same checks) | same at the lobby cap; no freed-item crash (`_cleanup_items` before bots :528-532) |
| yard_sale_settings | `scripts/modes/round_settings_lab.gd` | (generic) | covered by S-LAB-SETTINGS |
**Assets:** models: `furniture/table`, `furniture/cardboardBoxOpen`, `survival/signpost`, `furniture/radio`, `furniture/pottedPlant`, `furniture/lampRoundFloor`, `furniture/speaker`, `furniture/televisionVintage`, `characters/character-female-c` (Barb). All become primitives first: the parts lists already give box/cyl/sphere hulls (`_item_data` :319-367, Barb :819-820), and the tables fall back to a box (:168). Sounds: `game.sfx("cash")` :631 (audio/cash/casino_cash.ogg) and `game.sfx("steal")` :629 (audio/steal/) need importing. The fx kinds `poof` :684/:760, `slap` :585, `jingle` :878, `splash` :778 go through S-FX (audio/poof, audio/slap, audio/jingle/*.ogg, audio/splash come with S-AUD's fx sounds). Textures: none (player colour on the blankets).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-YS-01 | bot_input game.gd:947-1012, _bot_pick :1040-1067 (Steer is already ported) | `port/core/Modes/YardSale/YardBots.cs` (+ bot memory `YsBotMem` in YardTypes.cs) | new `port/tests/Modes/YardSale/YardBotsTests.cs`, golden `yard_sale/bots.json` (extend `tools/port_export/yard_sale.gd` with seeded scenes: carrying home, end-of-round guard, slap a carrier, pick by worth/dist/mass) | cards 90/91 | S | VM |
| P4-YS-02 | match_winners :918-929, extra_results :932-944, recompute_target bookkeeping :289-303, voice_fx balloon test :487-494, on_prop_damaged :669-673 | `port/core/Modes/YardSale/YardRules.cs` (MatchTieBreak, ResultLines, OnLeft, Helium, OnDamaged) | new `YardRulesCTests.cs`, golden `yard_sale/misc.json` additions | cards 90/91 | S | VM |
| P4-YS-03 | META :34-55, _init :146-151, build_static :156-181, _item_data part/model table :319-367 | `Modes/YardSale/YardSaleMode.cs` (+ asmdef) | compiles; PlayMode `YardSaleLabTests.BuildStatic` (4 table colliders, pedestal, walls present) | S-BLD, S-FW | S | PC |
| P4-YS-04 | wiring: setup_round :193-242, _give_blanket :245-260, on_player_spawned :262-267, spawn_item :387-395, _reprice :456-485, server_tick :526-546, round_tick :549-567, _drag_tick force :589-597, on_player_fell :664-666, overtime_begin/pick/centre :676-726, end_round :729-733, timeout_winners :736-747, _spawn_barb :818-826, Barb force/yaw :864-872, _spawn_my_bots :1070-1078 | `YardSaleMode.cs`: hold a YsState, map eid <-> IProp, apply the `YsState.Log` calls (spawn/despawn/respawn/announce/sfx/fx/force/regrab), bot inputs from YS-01 | PlayMode `YardSaleLabTests` (via YS-06..08) + S-SMOKE `--mode=yard_sale` two clients | YS-01, YS-02, YS-03, S-FW, S-PROP, S-FX, S-AUD, S-UI-HUD | M | PC |
| P4-YS-05 | round_lines :902-910, prompt_for :913-914, match_winners hook, extra_results :932-944, voice_fx :487-494, recompute_target :289-303, on_prop_damaged :669-673, unstuck_point :1322-1324 | `YardSaleMode.cs` overrides | S-LAB-ROUND results check + `YardSaleLabTests.Check` (ys_check covers recompute_target) | YS-02, YS-04, S-UI-RES, S-VOICE, S-FW | S | PC |
| P4-YS-06 | labs ys_bank :1136-1197, ys_check :1097-1123 (+ _lab_tick :1081-1092, _is_unit_lab :306) | `Tests/PlayMode/YardSaleLabTests.cs` (Bank, Check) | itself | YS-04, YS-05 | S | PC |
| P4-YS-07 | lab ys_steal :1202-1292 | `YardSaleLabTests.cs` (Steal) | itself | YS-04, S-PROP grab/snatch | S | PC |
| P4-YS-08 | labs ys_match / ys_big :1295-1309, ys_overtime :537-545 (+ set-ups :194-204) | `YardSaleLabTests.cs` (Match, Big, Overtime) | itself; yard_sale_settings via S-LAB-SETTINGS | YS-01, YS-04, YS-05, S-LAB-SETTINGS | S | PC |
Risks: `RoundMachine.MatchWinners` (port/core/Modes/RoundMachine.cs:562) is not overridable and RoundModeBase has no MatchWinners virtual, so YS-05 needs an S-FW hook (a host tie-break callback). Reprice is despawn + respawn with holders re-grabbing (:478-484); S-PROP must let a grab move to a new eid in the same tick. ys_bank's "TV <= 60 % of empty speed" depends on the S-PROP/S-FW carry slow (0.7) plus the drag force: tune it in Unity, don't change Core. ys_match/ys_big run whole bot matches (3 x 60 s plus overtime), so they are slow PlayMode tests: tag them --full.

---

### Fuse Box (`games/fuse_box/game.gd`, 1,635 lines, base round_mode.gd) - code FB
**Unity class:** `Modes/FuseBox/FuseBoxMode.cs` (asmdef `SmuckoDome.Modes.FuseBox`). **Order note:** #13 in the phase-4 order. It is the first mode whose whole input is world buttons (lever knobs `sw.k.i`, LEDs `led.k`), so it proves S-BTN on a real mode before any vehicle or physics mode.
**Core rules:** `port/core/Modes/FuseBox/FuseRules.cs` (600 lines) + `FuseTypes.cs`: ported (cards 94/95, gates `Modes.FuseBox.FuseRulesATests` / `FuseRulesBTests`, 20 seeded rounds). It covers panel geometry, turns, the panel state machine, the fence, zaps, overtime and the timeout. Still missing as pure code: bot_input + _active_panel (game.gd:1291-1330); the state payload _send_state / _upcoming (970-1005); led_text (822-844), button_lit (812-821), hud (1176-1181), extra_results (1281-1290).
**Shared pieces used:** S-FW (Players/PNameOf/WallIn/unstuck), S-BLD (boxes, glass, Build.model), S-BTN (switches, LEDs), S-NET (2 messages), S-UI-HUD (timer/lines), S-UI-MODE (YOUR TURN banner), S-UI-RES (award lines), S-AUD (ogg one-shots, announce_big), S-FX (bolts are custom; blackout), S-VOICE (voice_fx 508-513: echo zone), S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** build_static 203-249 (wall_in, floor, walls, barrier, echo_zone, clutter, bulb light 238-248), _build_glass 250-265, _build_panel 266-387 (panel boxes, `buttons.led` 278, a lever pivot per slot with `buttons.add("sw.k.i")` 290). _place_slots / _slot_pos 764-776 move the pivots (unused slots go under the floor). Entities: bots only (`game.spawn("player")` 1345). Client-only visuals: lamps, rings, spotlights, lever animation in _process 1058-1137; bolts 1182-1221; blackout ColorRect 1222-1252.
**Mode messages:** `_c_state` 1006-1018 -> `FuseStateMsg` (panels, queue, out, turn clock; reliable, on change + 2 Hz). `_c_zap` 1040-1057 -> `FuseZapMsg` (k, i, victim eid).
**Labs:** (PlayMode class `Tests/PlayMode/FuseBoxLabTests.cs`; LAB_SOLO/LAB_ENDLESS at 96-97)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| fb_zap | setup_round 444-445 (2 bots), 463-467 (host first, round 999 s); _lab_inputs 1369-1372 (host aims at P.bad) | _lab_tick 1405-1420 | the bad switch zaps and knocks the host, the panel resets, the victim goes back behind the glass, the turn passes |
| fb_safe | same as fb_zap; target (bad+1)%n 1371 | 1421-1436 | a safe flip passes the turn; host behind the glass, the next player at the panel, safe_flips==1 |
| fb_noslap | 444-445; phase 1 drops bot 940 behind the host 1437-1445; spam inputs 1373-1381 | 1446-1466 | slap/grab/use on the active player do nothing (no move, no knock, no flip, still the host's turn) |
| fb_wall | 444-445; bots charge the glass with shoves 1382-1396 | 1467-1487 | a waiting player never gets past WALL_Z; fenced==0; no flips |
| fb_turns | 446-447 (4 bots); host bot 555-556; bot_input 1313 | _turns_lab 1541-1596 | the next player reaches their panel quickly; nobody stays in the pit after their turn; two panels run at once |
| fb_buttons | 444-445; _buttons_lab 1497-1531 (presses via `buttons.press`, crosshair ray 1520) | 1532-1537 | only the active player, only switches still up, only the current row (hidden slot / dark panel refused); a press flips exactly that switch |
| fb_match / fb_big | 436-439 (7 / 15 bots); host bot 555 | is_over 1598-1616 | the match ends with one winner; no out-of-turn pit entries, no slaps; presses went through buttons; round lengths in range |
| fb_overtime / fb_double | 440-443 (2 / 1 bots); 468-469 (4 s clock); _double_lab 593-609, 618-619 | server_tick 565-566 -> _lab_round_report 581-590 | a timeout with 3 in ends in overtime with one winner before the 20 s cap / two zapped in one tick share the round |
| fuse_box_settings | S-LAB-SETTINGS | - | generic |

**Assets:** Build.model: survival/bucket, furniture/bookcaseOpen, washer, dryer, survival/barrel, furniture/cardboardBoxClosed, car/sedan (223-234). All become primitives (box/cyl at the given sizes). Sounds: `zap.ogg`, `clunk.ogg` in the game folder (_sound 1253-1276) need importing to `Modes/FuseBox/Audio/` as AudioClips, plus `Audio.ui("announce_big")` 1013 (S-AUD bank). Texture: `level.png` (vote card / pre-match thumbnail).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-FB-01 | game.gd:1291-1330 (_active_panel, bot_input) | port/core/Modes/FuseBox/FuseBots.cs | `Modes.FuseBox.FuseBotsTests` (golden `fuse_box`, add a bot_input recorder to the exporter) | FuseRules | S | VM |
| P4-FB-02 | game.gd:970-1005, 812-844, 1176-1181, 1281-1290 | port/core/Modes/FuseBox/FuseView.cs | `Modes.FuseBox.FuseViewTests` (golden `fuse_box`: state dict, LED text, lit, award lines) | FuseRules | S | VM |
| P4-FB-03 | game.gd:43-107 (META, consts), 167-177, 203-387, 764-776 | Modes/FuseBox/FuseBoxMode.cs (META, Configure, BuildStatic, PlaceSlots) | compiles; lever buttons are proved by FB-07 fb_buttons | S-BLD, S-BTN, S-FW | S | PC |
| P4-FB-04 | game.gd:435-569, 574-580, 611-633, 785-811, 845-969, 1626-1635 (server wiring to FuseRules, _filter_inputs, fence moves, zap knock, messages out) | FuseBoxMode.cs (+ FuseBoxMode.Net.cs) | FB-06 labs | FB-01, FB-03, S-NET, S-FW | M | PC |
| P4-FB-05 | game.gd:1006-1057, 1058-1175, 1182-1276 (client state, levers, rings, spot, banner, bolts, blackout, sounds) | Modes/FuseBox/FuseBoxView.cs | manual play + SessionSnapshot screenshot | FB-02, FB-04, S-UI-MODE, S-AUD | M | PC |
| P4-FB-06 | labs fb_zap, fb_safe, fb_noslap (rows above) | Tests/PlayMode/FuseBoxLabTests.cs | the three lab asserts | FB-04 | S | PC |
| P4-FB-07 | labs fb_wall, fb_buttons | FuseBoxLabTests.cs | lab asserts | FB-04, S-BTN | S | PC |
| P4-FB-08 | lab fb_turns | FuseBoxLabTests.cs | lab assert | FB-01, FB-04 | S | PC |
| P4-FB-09 | labs fb_match, fb_big | FuseBoxLabTests.cs | lab asserts | FB-01, FB-04 | S | PC |
| P4-FB-10 | labs fb_overtime, fb_double | FuseBoxLabTests.cs | lab asserts | FB-04, S-LAB-ROUND | S | PC |
| P4-FB-11 | fuse_box_settings + two-client smoke | S-LAB-SETTINGS / S-SMOKE `--mode=fuse_box` | generic | FB-04 | S | PC |

Risk: _filter_inputs (845-853) strips slap/grab bits on every input (b & ~6). It has to run after bots write their inputs and before the player step, or fb_noslap breaks. fb_buttons uses a crosshair ray (1520), so it needs the PlayMode physics scene, not a fake.

---

### Lawn Chairs (`games/lawn_chairs/game.gd`, 1,848 lines, base round_mode.gd) - code LC
**Unity class:** `Modes/LawnChairs/LawnChairsMode.cs` (asmdef `SmuckoDome.Modes.LawnChairs`). **Order note:** #18. It adds the seat-joint idea (a player held on a prop by springs, with collision exceptions) and a music-driven state shown through a prop's net_flags.
**Core rules:** `port/core/Modes/LawnChairs/ChairRules.cs` (726 lines) + `ChairTypes.cs`: ported (cards 100/101, gates `Modes.LawnChairs.ChairRulesATests` / `ChairRulesBTests`, 24 seeded rounds). It covers the ring, the stop machine, seats bookkeeping, knock-outs, lobbing, uprighting, overtime and the timeout. Still missing as pure code: bots (_ring_walk, _nearest_sitter, _bot_tug, _bot_chair, bot_input 1242-1431); the view (prompt_for 1158-1202, round_lines 1203-1212, hud 1213-1223, extra_results 1224-1241, _round_result_text 669-676); the seat choice and drag-off decisions (_free_chair_near 763-775, _try_sits 776-796, _culprit 864-876, the tug rules inside _seat_tick 877-938).
**Shared pieces used:** S-FW (Players/PNameOf/Furniture/unstuck), S-PROP (chair, radio, dog props, status label), S-BLD (yard, table, lights), S-ROPE (seat springs, as pin-joint style holds), S-FX (poof), S-AUD (music track lawn_chairs, click, oof), S-UI-HUD (hud centre: SIT!), S-UI-RES, S-LAB-SETTINGS, S-LAB-ROUND, S-SMOKE.
**Scene and props:** build_static 170-215. Chairs: `game.spawn("prop", CHAIR)` 265-273 (CHAIR def 94-97, model furniture/chair); radio `game.spawn("prop", {model: furniture/radio, frozen})` 304 (state in net_flags>>8, set by _set_radio 290-296); dog `game.spawn("prop", DOG)` 1021 (DOG parts 98-101). Collision exceptions: _seat 797-817, _sep_tick 841-855, _drop_all_exceptions 856-863. Client-only: the radio music (_process 1131-1157 reads the radio's net_flags).
**Mode messages:** none (the radio state rides on the prop's net_flags).
**Labs:** (PlayMode class `Tests/PlayMode/LawnChairsLabTests.cs`; _lab_setup 1432-1442 called at 333; _lab dispatch 1488-1508)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| lc_sit | 1433 (1 bot), _lab_hold 1439; _park_host 1510-1517 | _lab_sit 1518-1550 | a player sits in a free chair at the stop and is counted seated |
| lc_tug | 1433 (3 bots); _seat_tick lab hook 891 | _lab_tug 1551-1655 | tugs and drag-offs: a seated player can be pulled off with credit, a held seat survives a weak tug |
| lc_twists | 1433 (3 bots); dog lab hook 1118 | _lab_twists 1656-1759 | the twists (fake stop, hush, lobbed chair, the dog dragging a chair) behave |
| lc_check | 1433 (2 bots) | _lab_check 1760-1797 | the check after SIT!: seated vs standing outcome and points |
| lc_small / lc_three / lc_overtime | 1433-1434 (1/2/3 bots); 1440-1441 (5 s buzzer for overtime) | _lab_round_over 1798-1827 (1813-1819), via _finish 593, end_round 650; caps 334-336, 1499-1505 | small mode reaches POINTS_TO_WIN in 10-70 s / three players: one winner after 2+ stops / overtime ends with one winner before the cap |
| lc_round12 / lc_big | 1433-1434 (11 / 15 bots); cfg_round=3 at 298 | 1820-1824 | one winner inside the round time, 2+ stops, at most 8 (10 for big) chairs |
| lawn_chairs_settings | S-LAB-SETTINGS | - | generic |

**Assets:** Build.model furniture/tableRound, holiday/lantern, holiday/lights-colored, furniture/loungeSofa, furniture/pottedPlant (180-210); prop models furniture/chair (94) and furniture/radio (304). All become primitives, but the chair needs a seat box plus a back box matching CHAIR parts 95-97 (the seat point SeatLocal is in core). The dog is already parts. Sounds: music track "lawn_chairs" (1149: needs importing from the audio/music set if not already in S-AUD), ui click, oof. Fx: poof. Texture: `level.png`.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-LC-01 | game.gd:1242-1431 (bots) | port/core/Modes/LawnChairs/ChairBots.cs | `Modes.LawnChairs.ChairBotsTests` (golden `lawn_chairs`) | ChairRules, Core.Bots | S | VM |
| P4-LC-02 | game.gd:669-676, 1158-1241 | port/core/Modes/LawnChairs/ChairView.cs | `Modes.LawnChairs.ChairViewTests` (prompt/lines/hud/awards golden) | ChairRules | S | VM |
| P4-LC-03 **DONE** | game.gd:763-796, 864-938 (decision parts only: which chair, culprit, tug outcome; springs stay engine) | port/core/Modes/LawnChairs/ChairSeats.cs | `Modes.LawnChairs.ChairSeatsTests` 2/2 (golden `lawn_chairs_seats`: free_near 120 items, seat_ticks 20 seeded sessions of 50-100 recorded seat ticks; exporter tools/port_export/lawn_chairs_seats.gd) | ChairRules | M | VM |
| P4-LC-04 | game.gd:29-160 (META, consts), 161-215 | Modes/LawnChairs/LawnChairsMode.cs (META, Configure, BuildStatic) | compiles | S-BLD | S | PC |
| P4-LC-05 | game.gd:254-273, 290-383, 601-668, 677-744, 1007-1017 (round wiring, chair/radio entities, manage/lob/upright fx) | LawnChairsMode.cs | LC-09/LC-10 labs | LC-02, LC-04, S-PROP, S-FX | M | PC |
| P4-LC-06 | game.gd:745-1006 (inputs, sits, seat springs, exceptions, slap/jump gun, hecklers, bounds) | LawnChairsMode.Seats.cs | lc_sit, lc_tug | LC-03, LC-05, S-ROPE | M | PC |
| P4-LC-07 | game.gd:1018-1130 (dog start/gone/flee/steer/run) | LawnChairsMode.Dog.cs | lc_twists | LC-05 | S | PC |
| P4-LC-08 | game.gd:1131-1157 (client radio music) | LawnChairsMode.cs (ClientFrame) | manual play (track starts/stops on stage) | S-AUD | S | PC |
| P4-LC-09 | labs lc_sit, lc_check | Tests/PlayMode/LawnChairsLabTests.cs | lab asserts | LC-06 | S | PC |
| P4-LC-10 | lab lc_tug | LawnChairsLabTests.cs | lab assert | LC-06 | S | PC |
| P4-LC-11 | lab lc_twists | LawnChairsLabTests.cs | lab assert | LC-07 | S | PC |
| P4-LC-12 | labs lc_small, lc_three, lc_overtime | LawnChairsLabTests.cs | lab asserts | LC-01, LC-05, S-LAB-ROUND | S | PC |
| P4-LC-13 | labs lc_round12, lc_big + settings + smoke | LawnChairsLabTests.cs, S-LAB-SETTINGS, S-SMOKE `--mode=lawn_chairs` | lab asserts | LC-01, LC-06 | S | PC |

**LC-03 done (judgement calls):** ChairSeats.cs ports _free_chair_near, _try_sits, _seat (the dog lets go + ChairRules.Seat + the poof), _dog_flee's bookkeeping, _culprit and all of _seat_tick, including the spring force maths (returned as a "force" call; the engine only applies it). New engine calls go into LcState.Log: "fx" (the seat poof, scale ChairSeats.SeatPoofScale = 0.3), "jump_gun" (pid; _jump_gun itself stays engine-side: it draws randf and knocks), "dog_flee" (the dog's poof + oof), "force" (pid, apply_central_force). last_slapper / _calm and the per-player bits ChairTypes lacks (knocked, grab target, strength, facing) live in new types LcSeats / LcSeatPlayer (ChairSeats.cs); a grab target is (GrabKind "", "chair", "player", "prop"; GrabId). The lc_tug lab counter (_guard) is LcSeats.LabTug/Guards. _inputs_tick (button edges, slap back) stays with the PC card LC-06 and calls TrySits. ChairRules.cs's summary still says _try_sits/_seat_tick are engine side: left as is (not this card's file).

Risk: the seat springs and drag-offs (_seat_tick) are physics feel. lc_tug's thresholds are tied to Godot spring constants, so expect to re-tune and keep the lab asserts as the bar. INVENTORY keeps _try_sits / _seat_tick engine-side; LC-03 is an optional cut (drop it if the split costs more than it saves).

---

### Tug of War (`scripts/modes/tug_of_war.gd`, 1141 lines, base mode.gd) - code TUG
**Unity class:** `Modes/TugOfWar/TugOfWarMode.cs` (asmdef `SmuckoDome.Modes.TugOfWar`). **Order note:** #5 in the
INVENTORY order and the first mode.gd team mode. It is the first user of S-ROPE (a 25-segment pin-joint chain) and
the first mode-handled tape (`allow_tape = false`, :80). A mode with no `@rpc` and no world buttons, so it proves
ModeBase + rope + kinematic win lines before the bigger team modes.
**Core rules:** `port/core/Modes/TugOfWar/TugRules.cs` (188 lines) + `TugTypes.cs` (70) are a **STUB**: 17
`NotImplementedException`. The tests and goldens already exist: `port/tests/Modes/TugOfWar/TugRulesATests.cs`
(5 tests), `TugRulesBTests.cs` (1), `port/golden/tug_of_war/{consts,crews,misc,sessions,use,yanks}.json`. These are
INVENTORY cards 84 (A) and 85 (B), re-listed below as TUG-01/02. No other pure logic is worth cutting. `_leash`
(386-406) is forces, and `bot_input` reads bodies.
**Shared pieces used:** S-FW (WallIn/TeamSpawnData/Setting/Respawn), S-BLD (box/cyl/banner/fence_wall/surround),
S-ROPE (segments + pins), S-TAPE (rope-to-stump tape), S-KIN (win lines), S-PROP (balloons splat, stumps, mallet),
S-FX (boom/poof/splash), S-AUD (fx sounds, music), S-UI-HUD (timer/center/chips), S-UI-MODE (beat bar), S-UI-RES,
S-UI-PRE (settings rows), S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** `build_static` 98-121: wall_in, grass, slippery mud (friction 0.05 + meta `slippery`,
101-104), 7 puddle cyls, ±SD_WIN_X marks, banners, drum base, two fence walls, `Build.surround`. Server entities:
stumps `prop` cyl, model `nature/stump_round`, frozen, nograb, mass 500 (138-140). Drum + mallet props in
`_make_drum` 171-183, with the mallet swung by `_swing_mallet` 193-201. 25 rope segments `prop`, tool "rope",
meta rope/haul, + 24 PinJoint3D (`_make_rope` 204-233). Balloon piles, splat props (`_stock_balloons` 242-263).
Two `kinematic` win lines (144-146). Freeze between rounds in `_freeze_round` 163-168. Client only: the beat-bar
CanvasLayer (`_ready` 674-716, `_process` 719-745, `_feedback` 748-753), and the beat clock corrected from the
mallet pose (`_track_beat` 756-784).
**Mode messages:** none. Clients learn the beat from the synced mallet rotation (756-784). Keep that, or add an
optional `TugBeatMsg` through S-NET if Unity smoothing makes the beat drift. That is a decision for card TUG-06.
**Labs:** (all in `_lab` 863-1031; helpers `_lab_team` 800-818, `_lab_pull` 821-840, `_lab_common` 843-854,
`_lab_done` 857-860; server_start shortcuts 147-151)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| tug | 886-893 (3v3, BLUE beat, RED mash) | 894-896 | BLUE wins the round (points [0,1]); max segment gap < 1.3 |
| tug_even | 886-893 | 897-901 | two on-beat crews: no win before 8 s; gap < 1.3 |
| tug_8v8 | 902-908 | 909-916 | 16 players: >= 14 holding; gap < 1.3 |
| tug_clock | 917-926 (1v1, round 18 s, countdown kept) | 927-939 | frozen in countdown (moved < 0.05, rope < 0.01); lines slide in (< WIN_X); clock awards 1 point |
| tug_2v3 | 940-946 | 947-952 | plain pull holds (drift < 2.0) then the 2 heave in sync and win [1,0] |
| tug_1v1 | 953-957 | 958-963 | 6 s plain pull holds (drift < 2.0), then RED heaves and wins [1,0] |
| tug_balloon | 964-1002 | 1003-1005 | dummy on rope, knocked off by the host's balloon, soaks[1] == 1 |
| tug_tape | 1006-1029 | 1030-1031 | taped, then torn by on-beat heaves; flag moves < 1.0 while taped |
| tug_bots | 869-885 (3v3 bots, best of 3) | 567-582 (`_tug_bots_end`) | winner; on_beat > 40; rope_share > 0.6; >= 1 balloon thrown |
| shared | tug_settings, team_id_tug, bots_tug, bots_off_tug, spectate_teams, prematch_away, endmatch, endvote (`lab.sh:13,39,49`) | - | shared cards |
**Assets:** model `nature/stump_round` becomes a primitive cylinder (data already has shape/radius/height). Everything
else is `parts` primitives. `Build.surround` and `fence_wall` use S-BLD placeholders. Sounds: impact_heavy, poof,
tape, boom, splash (fx), plus music `Trouble_with_Tribals.ogg`. No textures.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-TUG-01 | = INVENTORY card 84: :89-93, 154-161, 186-190, 236-240, 279-284, 318-384, 410-459 | port/core/Modes/TugOfWar/TugRules.cs (A methods) | Modes.TugOfWar.TugRulesATests (golden crews/yanks/use/misc) | - | S | VM |
| P4-TUG-02 | = card 85: 266-276, 293-316, 462-527, 590-594 | TugRules.cs (B: StartRound, Heave, ServerTick, Hud) | Modes.TugOfWar.TugRulesBTests (golden sessions) | TUG-01 | S | VM |
| P4-TUG-03 | 12-81 consts/_init, 84-93, 98-131 build_static + settings; lobby.gd:9,21,26; intros.gd:116-128 | Modes/TugOfWar/TugOfWarMode.cs (META, Configure, SpawnData/SpawnPoint, BuildStatic, Settings) + asmdef | compiles; TugLabTests.Builds (scene has mud collider with friction 0.05) | S-FW, S-BLD | S | PC |
| P4-TUG-04 | 134-151, 163-168, 171-233, 242-263 | TugOfWarMode.Entities.cs (stumps, drum, mallet, rope + pins, balloons, win lines, freeze) | TugLabTests.Tug8v8 (rope holds under 16) | TUG-03, S-ROPE, S-KIN, S-PROP | M | PC |
| P4-TUG-05 | 286-291, 386-406 (_leash), 462-527 wiring, 530-565 hooks, 567-570, 597-619 results | TugOfWarMode.cs (ServerTick into TugRules.ServerTick with a rope/body adapter, leash forces, OnPlayerFell/OnPropFell/OnSplat/OnTape/OnUntape, IsOver, ResultsText) | TugLabTests.Tug, TugEven | TUG-02, TUG-04, S-TAPE, S-UI-RES | M | PC |
| P4-TUG-06 | 625-660 prompt_for/_held_kind, 663-784 beat bar + _track_beat | TugOfWarMode.Client.cs (S-UI-MODE panel, PromptFor) | manual 2-client check (beat bar lands on BOOM) + TugLabTests.Clock | TUG-05, S-UI-MODE, S-UI-HUD | M | PC |
| P4-TUG-07 | 1038-1137 bot_input/_enemy_on_rope/_bot_balloon, 1140-1141 unstuck_point | TugOfWarMode.Bots.cs | TugLabTests.TugBots | TUG-05, Core BotBrain | S | PC |
| P4-TUG-08 | labs tug, tug_even, tug_8v8 + harness 795-860 | Tests/PlayMode/TugLabTests.cs (TugLabMode harness, Tug, TugEven, Tug8v8) | itself | TUG-05, lab timeline helper | M | PC |
| P4-TUG-09 | labs tug_clock, tug_2v3, tug_1v1 | TugLabTests.cs (+3 tests) | itself | TUG-08 | S | PC |
| P4-TUG-10 | labs tug_balloon, tug_tape | TugLabTests.cs (+2) | itself | TUG-08 | S | PC |
| P4-TUG-11 | lab tug_bots (869-885, 567-582) + S-SMOKE --mode=tug | TugLabTests.TugBots + smoke run | itself | TUG-07, TUG-08, S-SMOKE | S | PC |
Risks: Jolt-tuned leash/yank numbers (LEASH_K 5000, GRIP 4000, LEG_DAMP 840) will need PhysX retuning. tug_8v8
is the guard. Heave/use are server-side edges of b&4 / b&8 (485-494) and must use the press counters, or taps
get lost.

**TUG-03..05, 07..11 + S-ROPE-01/02 done (VM, 2026-12-10; Unity TugLabTests 10/10, ModeSettingsLabTests.TugSettings).**
Judgement calls: the leash/yank numbers stay the Jolt ones; instead PhysX needed `Rope.Project` (velocity-level,
momentum-conserving projection of each pin to SEG_LEN + `TugOfWarMode.RopeStretch` 0.05 m, taped segments held at
their tape pose), without which PGS let the 3v3 rope stretch to 6 m gaps (PhysX's own joint projection dragged the
chain sideways; position-level projection pushed segments into holders and the depenetration knocked them). The
tape is mode-local (`Rope.Tape`: a FixedJoint to the frozen stump); GameSession.Tape (S-TAPE-01) is still not
ported. Splat props (P4-S-PROP-02, splat half) went into PropBody; the mud's "slippery" meta is a
`World.SlipperyGround` component read through `RayHit.Slippery`. Tug has no filler of its own, so the generic
bots.gd filler (FILL_TO 4, peers 800+) lives in TugOfWarMode.Bots.cs. Not done: TUG-06 (the client beat bar,
_track_beat; PromptFor is ported, from the synced grip flags), banners, models, fx/sounds/music, S-SMOKE.

---

### Duct Tape Bridge (`scripts/modes/tape_bridge.gd`, 1506 lines, base mode.gd) - code TB
**Unity class:** `Modes/TapeBridge/TapeBridgeMode.cs` (asmdef `SmuckoDome.Modes.TapeBridge`). **Order note:** #12.
It is the heaviest S-TAPE user (snap-placed planks, Generic6DOF ±7°, the cantilever snap model). It adds a
mode-moved kinematic wall + water, and a client-side snap ghost that shares `plan()` with the server. Port it after
TUG so S-TAPE and S-KIN are already proven.
**Core rules:** `port/core/Modes/TapeBridge/BridgeRules.cs` (494 lines) + `BridgeTypes.cs` (82) are **ported**
(cards 92/93; no NotImplemented). Tests: `port/tests/Modes/TapeBridge/BridgeRulesATests.cs` (3),
`BridgeRulesBTests.cs` (1). Golden: `port/golden/tape_bridge/{consts,misc,plan,sessions}.json`. They cover
spawn/home/zone/pile/side, grill_kg, taken, sockets, plan, the wall (left/tick/open/close), server_tick, across,
in-zone, points, fell, prop fell, untape, hud. Still pure and missing: `results_text` 868-890 (award lines) and the
bot slot helpers `_slot_filled` 1195-1201 / `_deck_x` 1266-1271. Small, so one VM card (TB-01).
**Shared pieces used:** S-FW (WallIn/TeamSpawnData/Respawn/ResetProp/unstuck), S-BLD (box/board/paint/model/
fence_wall/surround), S-TAPE (tape, snap load, tape_joints), S-PROP (junk, grill, cooler, sock data, state in
net_flags), S-KIN (wall + water), S-AIM (place ghost replaced by the mode ghost: place_plan returns {}), S-FX
(poof/splash/tape), S-AUD (wall ticks), S-UI-HUD, S-UI-RES, S-UI-PRE, S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** `build_static` 230-265 (banks, drain, wall slot stripes, BBQ zones/boards, table/burger/hot-dog
models 257-259, side paint, fences, surround sunk to -5.4). `_init` 78-90 sets the tape config (tape_flex_deg 7,
tape_snap_load 900, tape_snap_time 0.5 at 86-88). Server entities (`server_start` 268-327): stakes `prop` frozen
nograb mass 500 with a `sock` (`_anchor` 330-336). Per team: a mid-drain post with 6 socks (277-287). Junk planks,
doors and ladder (`_junk` 349-362, data span/junk). Grill (`grill_kg` 345-346) and cooler (296-310). Water
`kinematic` slab (311-313). The wall `kinematic` with ribs and net_flags bits (314-327, `_wall_flags` 127-131).
Client only: snap ghost (`_process` 535-547, `_show_ghost` 587-619), wall sounds from flag changes
(`_wall_sounds` 550-570), `held_of` 465-469 from player net_flags.
**Mode messages:** none. Wall state rides in the wall entity's net_flags (bit 1 wall, bit 2 open, bits 8+ seconds
left). Piece state rides in prop net_flags (`_st` 368-370). Keep both as entity flags in the snapshot.
**Labs:** (set-up in `on_player_spawned` 909-973; dispatch `_lab_tick` 983-997)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| bridge | 916-941 (2-plank span, walk) | 1047-1063 `_lab_measure` (metrics only) | assert: snaps == 0, not fell, plank tilt small, tapes >= 2 |
| bridge_cantilever | 916-930, 940-941 | 1047-1063 | assert: one-end plank snaps under the player (snaps >= 1) |
| bridge_idle | 916-939 (6 s standing) | 1047-1063 | assert: span holds (snaps == 0, not fell) |
| bridge_place | 942-943 | 1067-1121 `_lab_place` (metrics) | assert: p0/p1 snapped (tapes >= 1, small x_off/yaw_err), released, walk across without falling |
| bridge_wall | 944-945 | 1132-1140 | assert: wall up, run+jump 5 s, max_x stays < 0 |
| bridge_wall_open | 946-948 | 1141-1151 | wall drops on time, sinks (wall_y low), player crosses (max_x > 0) |
| bridge_wall_home | 949-960 | 1152-1179 | RED trespasser sent home and lets go, BLUE bot nudged off the line, wall blocks again |
| bridge_rules | 1006-1035 | 1036-1044 (`ok`) | post drop falls into the drain; sprint jump lands in the drain; thrown cooler only drops; team of 2 gets 30 kg grill; close sends stolen grill home; half-across = 0.5 points |
| bridge_1v1 / bridge_3v3 | 961-973 | 1204-1222 `_lab_sim`, 1225-1253 | metrics (winner, across, snaps) |
| bridge_bots | 961-973, 1217 | 1249-1252 (`ok`) | winner, both teams built, across >= 3 |
| shared | bridge_settings, team_id_bridge, bots_bridge, bots_off_bridge, walls_bridge | - | shared cards |
**Assets:** models `furniture/table`, `food/burger`, `food/hot-dog` (257-259) become primitives (box + two small
boxes). Everything else is parts. Labels go through Build.board/paint (S-BLD). Sounds: poof, splash, tape (fx),
plus UI impact_heavy/boom/jingle/click (563-566) and music `The_Builder.ogg`. No textures.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-TB-01 | 868-890 results_text, 1195-1201, 1266-1271 | BridgeRules.cs (+ResultsLines, SlotFilled, DeckX); extend tools/port_export/tape_bridge.gd + golden/tape_bridge/results.json | Modes.TapeBridge.BridgeRulesCTests (new) | cards 92/93 | S | VM |
| P4-TB-02 | 20-90 consts/_init, 93-105, 222-265; lobby.gd:8; intros.gd:88-101 | Modes/TapeBridge/TapeBridgeMode.cs (META, Configure incl. TapeFlexDeg/TapeSnapLoad/TapeSnapTime, spawn, HomeDir, Settings, BuildStatic) + asmdef | compiles; BridgeLabTests.Builds | S-FW, S-BLD | S | PC |
| P4-TB-03 | 127-131, 268-362 | TapeBridgeMode.Entities.cs (stakes/posts with socks, junk, grill/cooler, water, wall + flags) | BridgeLabTests.Idle | TB-02, S-PROP, S-KIN | M | PC |
| P4-TB-04 | 365-370, 465-530 (held_of, place_plan, on_use_held, place: shape query + tape each support) | TapeBridgeMode.Place.cs (uses BridgeRules.Plan/Sockets) | BridgeLabTests.Place | TB-03, S-TAPE | M | PC |
| P4-TB-05 | 138-220 (_wall_tick engine side, _open_wall, _close_wall: teleports, releases, junk push, BBQ reset) | TapeBridgeMode.Wall.cs (applies BridgeRules.WallTick/OpenWall/CloseWall) | BridgeLabTests.Wall, WallOpen, WallHome | TB-03 | M | PC |
| P4-TB-06 | 651-718 tick wiring, 745-810 (_over_deck, _mode_rules raycasts + open-water cap), 813-866 hooks/is_over/hud | TapeBridgeMode.cs | BridgeLabTests.Rules | TB-04, TB-05, S-UI-HUD | M | PC |
| P4-TB-07 | 535-646 (_process ghost, _wall_sounds, _bbq_id, _show_ghost, prompt_for) | TapeBridgeMode.Client.cs | manual 2-client ghost check + BridgeLabTests.Place | TB-04, S-AIM, S-AUD | M | PC |
| P4-TB-08 | 1192-1201, 1256-1406 (_steer, _bot_think), 1409-1497 (bot_input, _bot_raid), 1500-1506 | TapeBridgeMode.Bots.cs | BridgeLabTests.Bots | TB-06, TB-01, Core BotBrain | M | PC |
| P4-TB-09 | labs bridge, bridge_cantilever, bridge_idle (+ harness 893-1001, 1047-1063, 1183-1187) | Tests/PlayMode/BridgeLabTests.cs | itself | TB-06, lab timeline helper | S | PC |
| P4-TB-10 | lab bridge_place (942-943, 1067-1121) + bridge_rules (1006-1044) | BridgeLabTests.cs (+2) | itself | TB-09 | S | PC |
| P4-TB-11 | labs bridge_wall, bridge_wall_open, bridge_wall_home (944-960, 1125-1180) | BridgeLabTests.cs (+3) | itself | TB-09, TB-05 | S | PC |
| P4-TB-12 | labs bridge_1v1, bridge_3v3, bridge_bots (961-973, 1204-1253) + S-SMOKE --mode=bridge | BridgeLabTests.cs (+3) + smoke | itself | TB-08, S-SMOKE | M | PC |
Risks: the "nobody can jump the drain" guarantee depends on the player jump arc vs OPEN_MAX_V 3.5 (26-27, 774-779).
bridge_rules guards it. The cantilever snap model lives in game.gd `_check_tape` (1025-1065, S-TAPE), not here.

**TB-02..12 + S-TAPE-01/02 done (VM, 2026-12-10; Unity BridgeLabTests 12/12 incl. BridgeNet, TapeLabTests 2/2,
ModeSettingsLabTests.BridgeSettings).** S-TAPE is `Game/World/TapeSystem.cs` (GameSession.TapeSys; Tape/Untape/
TapedTogether forward to it, `CheckTape` runs after the mode's tick) with use-held tape in PlayerBody.Hands; Tug's
`Rope.Tape` can move onto it later. PhysX needed no projection for planks (both ends on frozen anchors; solver
iterations raised on taped bodies). Judgement calls: results_text and the slot helpers live in the mode (TB-01's Core
half not done); GameSession has no `_check_falls`, so the mode checks kill_y itself; prop spawn data is kept as
`PropBody.Data` (span/sock reach clients). Differences from Godot: 5 tapes instead of 4 in bridge/bridge_idle (Jolt's
same-frame query misses the adjoining plank), Unity's host steps onto the planks (Godot's stops at the bank edge).
Not done: S-TAPE-03 (Godot draws no strip: only the "tape" fx, and fx are stubs), the client wall sounds, models,
Build.Paint, music, safe_spot in unstuck, S-SMOKE; the ghost (ClientFrame) waits for a client mode-frame hook.

---

### Fire Wars (`scripts/modes/firefighters.gd`, 1695 lines, base mode.gd) - code FF
**Unity class:** `Modes/Firefighters/FirefightersMode.cs` (asmdef `SmuckoDome.Modes.Firefighters`).
**Order note:** #15. It is the first mode with its own `@rpc` (an S-NET message), a world-button crate with
hold-to-fill (S-BTN), held tools (hoses, S-TOOL), and fire/water fx driven by prop health/state (S-FX).
**Core rules:** `port/core/Modes/Firefighters/FireRules.cs` (383 lines) + `FireTypes.cs` (72) are **ported** (cards
98/99). Tests: `port/tests/Modes/Firefighters/FireRulesATests.cs` (2), `FireRulesBTests.cs` (1; 20 seeded matches).
Golden: `port/golden/firefighters/{consts,geo,sessions}.json`. They cover geometry, hose_count, hp%, throw_vel,
hand_pos, ignite/extinguish, fires tick, on_splat, torch, ground fires, callouts, neighbour, winner, hud bars.
Still pure and missing: `results_text` 1081-1105 and `_team_size_at_start` 322-333. One VM card (FF-01).
**Shared pieces used:** S-FW (TeamSpawnData/Setting/Respawn/ResetProp/unstuck), S-BLD (house, fence, paint,
fence_line, model, surround), S-BTN (crate press + hold), S-TOOL (hose tool), S-PROP (rooms with health/state,
molotov splat, cats ai hop, status labels, hulls), S-FX (fire/window/wick/ground/steam/water stream), S-AIM (throw
arc reticle), S-AUD (whoosh, molotov, hose loop), S-NET (_c_state), S-UI-HUD (house bars), S-UI-MODE (reticle,
bottles in hand), S-UI-RES, S-UI-PRE, S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** `build_static` 163-206 (street, curbs, side paint 175-176, cat lady + basket + LEDs 181-193,
firetruck model + ModelHull 198-199, particle colliders 200-205, surround 206), `_build_fence` 211-222,
`_build_house` 225-291 (crate button `buttons.add` 277-282, crate model 272, bushes 286, fence_line 284, particle
box 287-291). Server entities: 6 rooms per team `prop` frozen invisible sphere, `"fx": "window"` (303-307). Hoses
`prop` tool "hose" with an anchor (310-316). Molotov `prop` splat, wick, life 12 (`_molotov` 339-350). Ground
fires `prop` `"fx": "ground"` (470-473). Cats (814-819). Lab dummies `player` (1168). Client only: `_process`
936-960, spray loops `_spray_sounds` 963-979, bottles in hand `_bottles_tick` 982-1009, landing reticle
`_reticle_tick` 1012-1050.
**Mode messages:** `_c_state(st)` 906-908 (unreliable_ordered, sent every 0.1 s from server_tick 528-535 through
`_fx_all` 898-903; payload {peer: [ammo, held hose eid]}). It becomes `FfStateMsg : INetMessage`
(`MessageIds.Firefighters + 0`, rows of int pid / int ammo / int hoseEid).
**Labs:** (dispatch `_lab_tick` 1140-1163)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| hose | 1121-1137 (room 1 lit 0.8, host at hose) | 1141-1155 (metrics) | assert: held during spray, spraying state, fire out (out_after_s set), released after drop |
| hose_up | 1121-1137 (room 4, stepped back) | 1141-1155 | same for the upstairs window |
| molotov | `_lab_molotov` 1280-1338 (scripted phases; inputs from 1300) | same fn + `_lab_sfx` 1342-1344 (`ok` 1344) | lit_room hit over the fence, a BLUE dummy hoses it out; whoosh >= 1 and molotov >= 1 sounds |
| fire_wall | `_lab_wall` 1176-1232 (phased in one fn) | same fn, `ok` 1227 | never crosses the fence; idle at crate gives 0; click gives 1; enemy crate refused "team"; full crate refused "disabled" |
| fire_cat | `_lab_cat` 1237-1250, `_lab_spawn_cat` 1272-1277 | phases 1251-1269, `ok` 1268 | cat on the ground gives nothing (hp 80); basket gives +3% (83); rescued == 1 |
| fire_1v1 / fire_3v3 / fire_8v8 | `_lab_war` 1362-1406 | 1410-1444 (`ok` 1444) | nobody crossed; stocked > 0; hoses == hose_count(team size) each |
| fire_bots | 1362-1406 (bot_input path 1385-1387) | 1445-1449 (`ok` 1448) | both teams throw >= 4; >= 2 fires out; both hose > 3 s |
| shared | fire_settings, team_id_fire, bots_fire, bots_off_fire, hitbox_fit_fire (`lab.sh:10,87,91`) | - | shared cards (fire_demo 1114 is manual, not in lab.sh: skip) |
**Assets:** models `characters/character-female-b` (cat lady, plays "idle"), `car/firetruck` (+ hull),
`survival/box-large`, `nature/plant_bushLarge`. All become primitives: capsule, box truck, box crate, sphere bush.
The firetruck hull becomes a box list, which keeps hitbox_fit_fire's budget meaningful. Fx "window"/"ground"/"wick"
and the water stream shader become S-FX placeholders (particles + a line). Sounds: whoosh, molotov, hose_spray
(loop), fire, steam, poof, clunk (button refuse), and music `Galway.ogg`. No textures.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-FF-01 | 322-333, 1081-1105 | FireRules.cs (+TeamSizeAtStart, ResultsLines); extend tools/port_export/firefighters.gd + golden/firefighters/results.json | Modes.Firefighters.FireRulesCTests (new) | cards 98/99 | S | VM |
| P4-FF-02 | 1-158 consts/_init/spawn/home_dir/settings, 163-291 level; lobby.gd:8; intros.gd:102-115 | Modes/Firefighters/FirefightersMode.cs (META, Configure, BuildStatic incl. crate button) + asmdef | compiles; FireLabTests.Builds | S-FW, S-BLD, S-BTN | S | PC |
| P4-FF-03 | 296-350, 368-509 (rooms, hoses spawn, molotov, ignite/extinguish fx, fires tick wiring into room health/state, on_splat ground fires, torch) | FirefightersMode.Fire.cs | FireLabTests.Hose | FF-02, S-PROP, S-FX | M | PC |
| P4-FF-04 | 514-643 (server_tick, _callouts, _tools_tick, button_enabled/refused/on_button/on_hold, _give_bottle, _throw) | FirefightersMode.cs | FireLabTests.FireWall | FF-03, S-BTN, S-TOOL | M | PC |
| P4-FF-05 | 646-797 (hoses take/drop/place/tether, _spray raycasts + push + knock, _smash_bottle) | FirefightersMode.Hoses.cs | FireLabTests.Hose, HoseUp | FF-04, S-FX | M | PC |
| P4-FF-06 | 802-892 (_cat_tick, on_prop_fell, _neighbor_tick) | FirefightersMode.Cats.cs | FireLabTests.FireCat | FF-03 | S | PC |
| P4-FF-07 | 895-1078 (_fx_all, _c_state, prompt_for, _process, spray sounds, bottles, reticle, is_over/winner/hud) | FirefightersMode.Client.cs + FfStateMsg (Net) | FireLabTests.Molotov + manual 2-client check (reticle, ammo) | FF-05, S-NET, S-AIM, S-AUD, S-UI-MODE | M | PC |
| P4-FF-08 | 1360-1618 (_tap, _bot_input, _walk_to, _steer, _nearest_hose, _hose_aim, _name, _say), 1621-1695 (bot_input, _bot_cat, unstuck) | FirefightersMode.Bots.cs | FireLabTests.FireBots | FF-07, Core BotBrain | M | PC |
| P4-FF-09 | labs hose, hose_up (+ harness 1108-1119, 1166-1173) | Tests/PlayMode/FireLabTests.cs | itself | FF-05, lab timeline helper | S | PC |
| P4-FF-10 | labs molotov, fire_wall, fire_cat | FireLabTests.cs (+3) | itself | FF-09, FF-06, FF-07 | S | PC |
| P4-FF-11 | labs fire_1v1, fire_3v3, fire_8v8, fire_bots (1362-1449) + S-SMOKE --mode=fire | FireLabTests.cs (+4) + smoke | itself | FF-08, S-SMOKE | M | PC |
Risks: the hose is switched to kinematic with collision layer/mask 0 while held (655-662). The spray push forces
(2600/1600 N, 775/787), tether (900/1800 N, 700/707) and kickback (120 N, 722) are Jolt-tuned. Crate hover input
masking (`world_buttons.gd:398-404`) belongs to S-BTN.

**FF-02..11 done (VM, 2026-12-10; Unity FireLabTests 11/11 incl. FireNet, ModeSettingsLabTests.FireSettings).** Files:
`Modes/Firefighters/FirefightersMode{,.Hoses,.Client,.Bots,.Labs}.cs` on Core FireRules (unchanged). The hose is not a
held S-TOOL (firefighters.gd never grabs it: Use takes it, the mode poses it kinematic with its colliders off), so
PlayerBody/OnTool were not needed. spray_points (S-PROP-06) is `FirefightersMode.SprayPoints` (mode-local); the cat's
ai "hop" runs in the mode (prop AI is not ported). Shared change: `ModeBase.PropsPassBarriers` (new, off by default,
FF on): props ignore player-only barriers (`PropBody`: Rigidbody.excludeLayers = Barrier), as Godot's do (mask 1);
global it moves Bumper's bumper_stages, so it is opt-in until each mode is checked. The labs yield one frame after the
load (Build's look-only colliders go at the frame's end; the first molotov hit the fence's paint).
Judgement calls: results_text and _team_size_at_start live in the mode (FF-01's Core half not done);
the molotov lab's sound tally is the mode's own (the sound system is a stub). Unity vs Godot: hose/hose_up 3.68 s
(both), molotov lit 1.2 s / out 1.86 s (both), fire_wall and fire_cat identical; the round labs differ in detail
(bots, real-time-free but physics-dependent). Not done: S-FX-02 (placeholders: an orange sphere per fire prop, a line
for the stream), models (cat lady, firetruck hull, crate, bushes), Build.Paint / FenceLine, sounds and music, the
hose hiss, status labels, the shared labs team_id_fire / bots_fire / bots_off_fire / hitbox_fit_fire.

---

### Mow Your Stripes (`games/mow_your_stripes/game.gd`, 1,647 lines, base round_mode.gd) - code MOW
**Unity class:** `Modes/MowYourStripes/MowYourStripesMode.cs` (asmdef `SmuckoDome.Modes.MowYourStripes`). **Order note:** #14. It is the first team mode on vehicles (the "mower" kind of S-VEH) and has the first big per-cell world sync (the lawn bytes). Port it after FB.
**Core rules:** `port/core/Modes/MowYourStripes/MowRules.cs` (652 lines) + `MowTypes.cs`: ported (cards 96/97, gates `Modes.MowYourStripes.MowRulesATests` / `MowRulesBTests`, 10 seeded rounds; GnomeSpots tested at MowRulesATests:65). Still missing as pure code: bot_input + _bot_pick (1086-1216); lawn packing _send_lawn (981-991) and _apply_lawn (999-1013); hud / round_lines / drive_prompt_for / extra_results (1034-1069); the _balance team-fill decision (284-314).
**Shared pieces used:** S-FW (TeamIds/Players/WallIn/GiveVehicle), S-VEH (mower seat/drive/drop), S-BLD (lawn, sheds, banners, boards, models), S-KIN (dog), S-PROP (gnomes, sprinkler), S-FX (steam/kart_hit/poof/impact/oof/splash/kart_horn), S-NET (lawn), S-UI-HUD (team bars), S-UI-RES, S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** build_static 181-215; _build_lawn 216-240 (one MultiMesh, a box per cell; in Unity use Graphics.RenderMeshInstanced with a colour per instance); _set_cell 245-264. Entities: filler bots `game.spawn("player")` 323; mowers `game.spawn("vehicle", {kind:"mower", deco})` 449 with _mower_deco 425-435; the dog `game.spawn("kinematic", {parts:_dog_parts})` 484, with the parts at 556-573; gnomes `game.spawn("prop")` 542-555; sprinkler `game.spawn("prop")` 901-919. Client-only: lawn colours from _c_lawn; the dog pose (Basis.looking_at, 929-980).
**Mode messages:** `_c_lawn` 992-998 -> `MowLawnMsg` (PackedByteArray of cells + state array; unreliable_ordered, dirty at SYNC_DT plus a full send every 1 s, 595-603).
**Labs:** (PlayMode class `Tests/PlayMode/MowYourStripesLabTests.cs`)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| mow_paint | server_start 274-275 (999 s); _balance 287; _lab_tick 1217-1236 (adds BLUE bot) | _lab_paint 1274-1361 (1288-1293, 1308-1314, 1321-1323, 1348-1355); _check_counts 1264-1267 | the red path is all RED, blue takes the stripes back, the timeout winner has more lawn, the sprinkler regrows exactly its patch, counts == recount |
| mow_ram | same + team-mate bot 1227-1228 | _lab_ram 1362-1432 (1384-1389, 1400-1402, 1413-1416, 1426-1429) | a ram stalls BLUE and a stalled mower can't mow; a team-mate bump and a slow bump don't stall; a gnome stalls you |
| mow_rules | same | _lab_rules 1457-1500 (1469-1472, 1481-1489, 1491-1495) | the cell credit cooldown; tailgating isn't a ram; the card names the round time |
| mow_spawn | _balance 290; _seat 447; _lab_join 1514-1522, _lab_gap 1505-1513 | _lab_spawn 1523-1602 | no shared mower, no wrong driver, parked gap min, nobody unseated, teams even as players join |
| mow_bots | _balance 289 (4 v 4); host bot 581-582 | server_tick 604-618 | a whole match: a winner, at least one ram, counts OK, more than half the lawn mown in round 1 |
| mow_procgen | server_start 270-271 | _lab_procgen 1608-1647 | gnome layouts deterministic, mirrored, spaced, on the lawn: becomes a dotnet test |
| mow_your_stripes_settings | S-LAB-SETTINGS | - | generic |

**Assets:** Build.model suburban/tree-large and tree-small (209-210) become primitives (cylinder + sphere). Gnomes, dog, sprinkler and mower deco are already parts lists (primitives). Sounds: stock Audio events through game.fx only (kart_hit, splash, oof, kart_horn, steam, poof, impact), nothing to import. Music "racing" (META 30). Texture: `level.png`.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-MOW-01 | game.gd:1086-1216 (bot_input, _bot_pick) | port/core/Modes/MowYourStripes/MowBots.cs | `Modes.MowYourStripes.MowBotsTests` (golden `mow_your_stripes`, recorded inputs) | MowRules, Core.Bots | S | VM |
| P4-MOW-02 | game.gd:981-1013 (pack/unpack only), 1034-1069, 284-314 (fill decision) | port/core/Modes/MowYourStripes/MowView.cs | `Modes.MowYourStripes.MowViewTests` (byte round trip, hud bars/lines/awards golden) | MowRules | S | VM |
| P4-MOW-03 | lab mow_procgen 1608-1647 | port/tests/Modes/MowYourStripes/MowProcgenLabTests.cs | the lab's 4 asserts over its seed sweep on MowRules.GnomeSpots | MowRules | S | VM |
| P4-MOW-04 | game.gd:26-155 (META, consts, _init), 181-265 | Modes/MowYourStripes/MowYourStripesMode.cs (META, Configure, BuildStatic, lawn instancing, LevelKey) | compiles; lawn draws in a screenshot | S-BLD | S | PC |
| P4-MOW-05 | game.gd:269-464, 622-641 (server_start, filler bots, spawn data, spots, mowers as vehicles, cleanup) | MowYourStripesMode.Roster.cs | MOW-08 mow_spawn | MOW-02, MOW-04, S-VEH, S-FW | M | PC |
| P4-MOW-06 | game.gd:465-573, 574-603, 642-980 wiring (setup_round entities, gnomes, dog kinematic, sprinkler prop, fx calls, rams/stall knock, lawn send), 992-1033, 1442-1456 | MowYourStripesMode.cs + MowLawnMsg | MOW-07 labs | MOW-05, S-KIN, S-PROP, S-FX, S-NET | M | PC |
| P4-MOW-07 | labs mow_paint, mow_ram, mow_rules | Tests/PlayMode/MowYourStripesLabTests.cs | lab asserts | MOW-06 | M | PC |
| P4-MOW-08 | labs mow_spawn, mow_bots | MowYourStripesLabTests.cs | lab asserts | MOW-01, MOW-05 | S | PC |
| P4-MOW-09 | settings + smoke | S-LAB-SETTINGS / S-SMOKE `--mode=mow_your_stripes` | generic | MOW-06 | S | PC |

Risk: the mower handling is in S-VEH, and the ram threshold (_rams 759-793, core Rams) depends on vehicle speeds, so mow_ram is sensitive to how the vehicle feels. MOW-07 is M because mow_paint drives the bots along exact rows (_place 1243, _row_owner 1251).

---

### Yoga Ball Sumo (`games/bumper/game.gd`, 1,897 lines, base round_mode.gd) - code BUM
**Unity class:** `Modes/Bumper/BumperMode.cs` (asmdef `SmuckoDome.Modes.Bumper`). **Order note:** #19. It is physics-heavy: a custom vehicle_step for the "ball" vehicle, ball-on-ball punches, crumbling kinematic tiles. Port it last of this batch, once S-VEH and S-KIN are proven by MOW.
**Core rules:** `port/core/Modes/Bumper/BumperFloor.cs` (455 lines) + `BumperTypes.cs`: only the procedural floor is ported (cards 102/103, gates `Modes.Bumper.BumperFloorATests` / `BumperFloorBTests`, 240 seeded variants + 1,440 validator checks). The match is not carded. Pure candidates still in game.gd: the floor crumble schedule (_edge/_inside 432-451, _floor_tick 452-541 minus the tint/fx); stage order, banner and begin/next round (827-894); round_spawn 904-910; round_tick 980-989; the outs decision (_outs_tick 990-1036, with local positions passed in); knock-out credit (_knocked_out 1037-1056); overtime 1072-1097; timeout_winners 1098-1113; pie scheduling and credit (_pies_tick 1114-1134, on_splat 1135-1156); round_lines / extra_results 1157-1183; ball handling maths in vehicle_step 683-749 and _punch 780-822 (as functions that return impulses); bot_input 1184-1257.
**Shared pieces used:** S-VEH (ball vehicle, no_exit), S-KIN (floor tiles, nets, sprinkler), S-PROP (junk, pies, splat), S-FW (WallIn/Players/unstuck), S-BLD (three maps, boards, models), S-FX (poof/splash), S-AIM (pie throw from the lawn), S-UI-HUD, S-UI-RES, S-SMOKE.
**Scene and props:** build_static 225-254, _build_pool 255-274, _build_tramp 275-290, _build_deck 291-307, _layout/_layout_of 308-353 (-> BumperFloor.LayoutOf), _boards 354-364. _build_floor 365-431: tiles `game.spawn("kinematic", {parts, friction})` 392, lab nets 425, bump parts _bump_parts 1767-1793 from _round_variant 1482-1488 (-> BumperFloor.Variant). The sprinkler is a kinematic at 920. Junk props 576-625 (617). Balls: `game.spawn("vehicle", {kind:"ball"})` 628. Pies: `game.spawn("prop", PIE)` 1129 (PIE 98-101). Bots: 866. Client: tile tint through net_flags (_tint 542-551).
**Mode messages:** none (tile state through net_flags; the ball is a vehicle entity).
**Labs:** (PlayMode class `Tests/PlayMode/BumperLabTests.cs`; bots _spawn_my_bots 847-869; _lab_setup 1271-1276; _bots_tick 1258-1270)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| bumper_knock | 857 (1 bot); 415-429 (nets, no crumble); 873-874; _place 1278 | _lab_knock 1375-1430 (1377, 1385-1392) | a dash hits harder than a plain bump; bracing helps; head-on dash numbers |
| bumper_pies | as knock; pie fired at 1445 | _lab_pies 1431-1461 | a pie really moves a ball and the hit is credited |
| bumper_stages | 851 (3 bots); 875-876 | _lab_tick 1292-1318 | three different arenas in order, the banner names each, the match lasts more than one round |
| bumper_overtime | 853 (2 bots); 877-881 | 1320-1336 | a buzzer with three on ends in overtime with one winner before the cap; the winner isn't shamed |
| bumper_pool / _tramp / _deck / _big | 834-835 (fixed map), 849-850 / 855-856 (7 / 15 bots) | 1338-1361 | one winner, someone knocked someone off, no pies left over from the last round |
| bumper_procgen | server_start 828-829 | _lab_procgen 1794-1880 | already covered by dotnet `BumperFloorBTests` (240 seeds + validator): no new card |
| (settings) | META labs 55-56 list no `bumper_settings` | - | flag to the caller: add it to META or skip S-LAB-SETTINGS here |

**Assets:** Build.model furniture/loungeChair, nature/tree_oak, survival/barrel, nature/rock_largeA, nature/tree_fat (272-302), junk model survival/barrel (614). All become primitives; the beachball, tire, grill and cooler junk are already parts. The ball vehicle look is the "ball" preset of S-VEH (a sphere). Sounds: none of its own; fx poof/splash. Texture: `level.png`.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-BUM-01 | game.gd:432-541 (edge, inside, crumble schedule; tint/fx out) | port/core/Modes/Bumper/BumperMatch.Floor.cs | `Modes.Bumper.BumperMatchATests` (golden `bumper`, new exporter area) | BumperFloor | S | VM |
| P4-BUM-02 **DONE** | game.gd:827-910, 980-1113, 1114-1183 (stages, outs, credit, overtime, timeout, pies, lines) | port/core/Modes/Bumper/BumperMatch.cs (+ BumperMatchTypes.cs) | `Modes.Bumper.BumperMatchBTests` 10/10 (golden `bumper_match`, exporter tools/port_export/bumper_match.gd: stages, spawn, setup, outs, tick, overtime, timeout, pies, splat, results) | BUM-01 | M | VM |
| P4-BUM-03 **DONE** | game.gd:683-749, 780-822 (ball handling and punch maths -> returned forces) | port/core/Modes/Bumper/BumperBall.cs (+ BumperBallTypes.cs) | `Modes.Bumper.BumperBallTests` 2/2 (golden `bumper_ball`, exporter tools/port_export/bumper_ball.gd: 26 sessions x 40 vehicle_step calls, 300 punches; _on_ground is an input) | Core.Feel | M | VM |
| P4-BUM-04 | game.gd:1184-1257 (bot_input, _bot_spectator) | port/core/Modes/Bumper/BumperBots.cs | `Modes.Bumper.BumperBotsTests` | BUM-02 | S | VM |
| P4-BUM-05 | game.gd:29-200 (META, consts, maps, _set_map/_center/_arena_xf/_local), 225-431, 1482-1504, 1767-1793 | Modes/Bumper/BumperMode.cs (BuildStatic, BuildFloor) | compiles; procgen floor screenshot per map | S-BLD, S-KIN, BumperFloor | M | PC |
| P4-BUM-06 | game.gd:626-682, 683-822 (ball vehicles, ground shape query 675, contacts) | BumperMode.Balls.cs | bumper_knock | BUM-03, S-VEH | M | PC |
| P4-BUM-07 | game.gd:542-625, 827-979, 1037-1071, 1114-1170, 1886-1897 (round wiring, sprinkler, junk, pies, outs to the lawn, prompts, unstuck) | BumperMode.cs | bumper_stages / _overtime | BUM-02, BUM-05, S-PROP, S-AIM | M | PC |
| P4-BUM-08 | labs bumper_knock, bumper_pies | Tests/PlayMode/BumperLabTests.cs | lab asserts | BUM-06, BUM-07 | S | PC |
| P4-BUM-09 | labs bumper_stages, bumper_overtime | BumperLabTests.cs | lab asserts | BUM-04, BUM-07, S-LAB-ROUND | S | PC |
| P4-BUM-10 | labs bumper_pool/tramp/deck/big (one parametrised test) + smoke | BumperLabTests.cs, S-SMOKE `--mode=bumper` | lab asserts | BUM-04, BUM-07 | S | PC |

BUM-02 judgement calls (2026-12-09): BUM-01 was not done first, so BumperMatch.cs carries the small floor pieces the
outs decision needs (_edge/_inside 432-451 over a minimal `BmTile` list: ring, state, t, eid); BUM-01 should port the
crumble schedule onto that same `BmTile`/`BmState.Tiles`/`RingsLeft` rather than a second tile type. setup_round's
`_build_floor` is a callback (`Action buildFloor`) called at the Godot point so its random draws keep their order; the
sprinkler's parts, `_pies_left_over`, `_lab_setup`, `_pair_cd`/`_prev_v` and the award lines + LevelSeed label of
extra_results stay engine-side (only the "Arena(s): ..." line is ported). on_splat leaves `count_pie_hit` (mode.gd) to
the caller. `_spawn_my_bots`, `on_player_spawned`, `bench_spot`, `overtime_center` and the prompt strings were not cut
(engine wiring for BUM-07). The match's machine fields (phase, round_n, kill_y, Net.lab, round_points) sit on
`BmState`; add_points emits a "points" call so the machine can bump match_points.

Risk: the INVENTORY decision was not to card the match ("mostly physics"). BUM-02 and BUM-03 cut what is pure anyway; BUM-03 is the riskiest (velocity-from-last-tick contacts, 751-779), so keep bumper_knock's numbers as the acceptance bar rather than bit-exact goldens.

---

### Elevator of Doom (`scripts/modes/elevator.gd`, 1806 lines, base mode.gd) - code ELV
**Unity class:** `Modes/Elevator/ElevatorMode.cs` (asmdef `SmuckoDome.Modes.Elevator`). **Order note:** #17. It is
already a free-for-all (last rider on wins, `_check_winner` 569-587). The owner wants it reworked as an FFA, but
here we port what is there and change nothing. It is the biggest S-KIN user: every tile, rail, frame, needle and
counterweight is a kinematic entity set from `platform_xf` each tick (724-747). It also adds DOOM world buttons
and the heckler balcony.
**Core rules:** none exist. INVENTORY skipped it ("nearly all bodies"), but a real pure layer exists and should be
cut, with a **new exporter** `tools/port_export/elevator.gd` and `port/golden/elevator/` (Godot headless on the VM).
Pure parts:
- **A** (geometry and draws): grid_for 161-168, settings rows 183-188, min_tiles 216-219, _spawn_spots 221-243,
  spawn_point 245-248, _cap_pos 350-353, _tile_local 402-405, _tile_at 407-414, _on_platform 416-418, _mid_d
  589-592, events_for 648-650, _pick_tile 841-864, _next_event 979-989 (bag shuffle), doom_ready/doom_free
  1174-1181, comeback_open 1228-1231, schedule_s/floor_time 1615-1623.
- **B** (round state): _check_winner 569-587, _win 594-602, overtime 604-633, the weight-tilt maths of
  _move_platform 692-725 (moment/gain/clamp/lerp over rider positions+masses), tile state timers of _tick_tiles
  761-814, freefall timers 947-977.
- **C** (schedule and meta): floor countdown/demo/landing decisions in _tick 479-564, hazard timers in
  _tick_hazards 894-945, press_doom cooldowns 1204-1213, heckler_hit counts 1234-1258, hud 1289-1301,
  finish_order 1332-1341, results_text 1344-1381.
**Shared pieces used:** S-FW (Respawn/unstuck/SafeSpot/pie pile `mode.gd:674-677`), S-BLD (shaft, balcony,
labels, models), S-KIN (tiles/frame/rails/dot/needle/caps/counterweight/beam), S-BTN (3 DOOM buttons), S-PROP
(event props, ai hop bees, splat pies, dummy lock_tilt), S-AIM (pie throws), S-FX (poof/boom/impact_heavy), S-AUD
(ding, music), S-NET (floors info), S-UI-HUD (chips/center/timer), S-UI-RES, S-UI-PRE, S-LAB-SETTINGS, S-SMOKE.
**Scene and props:** `build_static` 251-297 (shaft, balcony at BALCONY, trashcan/plant models 264-265, DOOM buttons
`buttons.add` 272), `_dial_marks` 300-309. `_init` 191-214 sets kill_y -3, grid via `_set_grid` 203-214.
Server entities: counterweight, gauge_ball, needle and 3 doom caps `kinematic` (`server_start` 335-348). Frame,
grid² tiles, 4 rails and the dot `kinematic` (`_build_platform` 355-388). Tiles are re-skinned by despawn + spawn
(`_reskin` 824-829). Cracked tile debris `prop` 40 kg (883). Safety-demo dummy `prop`, model
`characters/character-male-c` (659-662, balcony copy 684-686). Events in `_event` 1000-1145: bees ai hop
(1018), piano (1022), mariachi models (1035-1039), bowling balls (1050), fridge `furniture/kitchenFridge`
(1060-1061), wind props (1074), low beam `kinematic` (1082), beach balls (1105), uncle
`characters/character-male-e` 150 kg (1109-1110). Client only: `_process` 312-333 (stripe scroll from counterweight
spin; floors read from `hud.last_hud.elev_fl` at 315-317).
**Mode messages:** no `@rpc`. Fix the documented quirk: clients learn FLOORS from the HUD dict (`hud()` 1301 ->
`_process` 315-317). Proposed `ElvInfoMsg` (floors, grid), sent on start and to late joiners via S-NET, or kept as
a typed HudData field. The ride speed stays encoded in the counterweight spin (743, 327-332). Note that in a
comment.
**Labs:** (`_lab_crew` 171-179; `_lab_setup` 1392-1436; checks `_lab_tick_elev` 1438-1557; round labs end in
`is_over` 1261-1286; bots `_lab_bots` 1562-1611)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| elev_tilt | 1407-1414 | 1449-1462 (metrics) | assert: bunched crowd leans (balanced_lean small when spread, crowded_lean > SAFE_DEG), one off-side step tilts |
| elev_tiles | 1398-1404, 1415-1418 | 1463-1478 (metrics) | assert: cracked tile drops after ~CRACK_TIME, host falls with it (host_out), tiles_left == n-1 |
| elev_demo | 1426-1427, 687-688 | 1500-1506 (metrics) | assert: dummy reaches the balcony (dummy_gone), riders_fell == 0 |
| elev_events | 1428-1430 | 1507-1522 (metrics) | assert: every hijink fired once, floor survives (riders_left > 0) |
| elev_heckle | 1431-1435 | 1523-1557 (`ok` 1557) | DOOM press works, rider refused, shared cooldown blocks, 2nd press blocked, back on after 2 pie hits (not 1) |
| elev_run / elev_mid / elev_crowd | 1419-1420 (4/6/12 bots, demo on) | 1479-1499, 1265-1285 (`ok`) | winner set and <= 1 survivor, or "closest" |
| elev_ffa | 1419-1420 (shove bots) | 1265-1285 (1277-1278) | as run + knocked_off not empty |
| elev_ot | 1421-1425 (floor_n = 1) | 1265-1276 | landed, end in last/closest/wipe, overtime seen |
| elev_bots | 1419-1420, 1480 | 1265-1285 (1279-1283) | as run + riders_at_5 >= 2, pies >= 2, round > 40 s |
| shared | elevator_settings (floors 6 -> floors/floor_n/hud_fl == 6), bots_elevator, bots_off_elevator | - | shared cards (elev_calm 1419 not in lab.sh: skip) |
**Assets:** models `furniture/trashcan`, `furniture/plantSmall1`, `characters/character-male-a/c/d/e`,
`characters/character-female-b/e`, `furniture/kitchenFridge`. Characters become capsules and the props become
boxes/cyls (the prop data already carries parts/size). Sounds: ding (floor bell 552), poof, boom, impact_heavy,
splat, click/clunk (buttons), and music `Hot_Pursuit.ogg`. The lighting preset (`lighting.gd:36-37`) is a
placeholder spot light. The vote tile `ui/levels/elevator.png` is imported as a texture (S-UI-PRE/vote).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-ELV-01 **done** | pure A list above + consts 15-58 | port/core/Modes/Elevator/ElevatorRules.cs + ElevatorTypes.cs; new tools/port_export/elevator.gd; golden/elevator/{consts,geo,draws}.json | Modes.Elevator.ElevatorRulesATests | Core Rng (bag shuffle) | M | VM |
| P4-ELV-02 **done** | pure B list above | ElevatorRules.cs (Winner, Overtime, WeightTilt, TileTimers, Freefall) | Modes.Elevator.ElevatorRulesBTests (golden sessions: seeded rider positions per tick) | ELV-01 | M | VM |
| P4-ELV-03 **done** | pure C list above | ElevatorRules.cs (Schedule, Hazards, Doom, Heckle, Hud, FinishOrder, ResultsLines) | Modes.Elevator.ElevatorRulesCTests | ELV-02 | M | VM |
| P4-ELV-04 | 191-309 (_init, _set_grid, build_static, _dial_marks); lobby.gd:7; intros.gd:43-56 | Modes/Elevator/ElevatorMode.cs (META, Configure, Settings, BuildStatic incl. DOOM buttons) + asmdef | compiles; ElevatorLabTests.Builds | S-FW, S-BLD, S-BTN | S | PC |
| P4-ELV-05 | 335-418, 692-758 (apply transforms + slide force + balance award), 816-892 | ElevatorMode.Platform.cs (platform entities, per-tick kinematic transforms, crack/drop/reskin/grease) | ElevatorLabTests.Tilt, Tiles | ELV-02, ELV-04, S-KIN | M | PC |
| P4-ELV-06 | 420-564, 635-690, 947-977 (spawn/fell/riders, _tick wiring, slap/shove credit, demo, freefall gravity_scale) | ElevatorMode.cs | ElevatorLabTests.Demo, Ot | ELV-03, ELV-05 | M | PC |
| P4-ELV-07 | 894-945, 991-1145 (_tick_hazards engine side, _standing, _rnd_on, _event: 19 hijinks) | ElevatorMode.Events.cs | ElevatorLabTests.Events | ELV-06, S-PROP, S-KIN | M | PC |
| P4-ELV-08 | 1149-1258, 1261-1381 (hecklers, buttons, on_splat, comeback, is_over, hud, prompt, _cap_entity, results) | ElevatorMode.Heckle.cs | ElevatorLabTests.Heckle | ELV-06, S-BTN, S-AIM, S-UI-RES | M | PC |
| P4-ELV-09 | 312-333 client _process + floors info | ElevatorMode.Client.cs + ElvInfoMsg (or HudData field) | Settings lab via S-LAB-SETTINGS (hud_fl) + manual stripe check | ELV-04, S-NET | S | PC |
| P4-ELV-10 | 1626-1806 (bot_input, _bot_ride, _bot_heckle, unstuck_point/allowed/unstuck) | ElevatorMode.Bots.cs | ElevatorLabTests.Bots | ELV-08, Core BotBrain | M | PC |
| P4-ELV-11 | labs elev_tilt, elev_tiles (+ harness 1383-1404, 1562-1611 _lab_bots) | Tests/PlayMode/ElevatorLabTests.cs | itself | ELV-05, lab timeline helper | M | PC |
| P4-ELV-12 | labs elev_demo, elev_events, elev_heckle | ElevatorLabTests.cs (+3) | itself | ELV-11, ELV-07, ELV-08 | S | PC |
| P4-ELV-13 | labs elev_run, elev_mid, elev_crowd | ElevatorLabTests.cs (+3) | itself | ELV-11 | S | PC |
| P4-ELV-14 | labs elev_ffa, elev_ot, elev_bots + S-SMOKE --mode=elevator | ElevatorLabTests.cs (+3) + smoke | itself | ELV-10, ELV-13, S-SMOKE | S | PC |
Risks: per-body `gravity_scale` 0.45 in freefall (947-954) has no Unity Rigidbody equivalent; use a per-body
counter-force. The tilt, slide (SLIDE 2.5) and SLAP_KEEP 0.6 (slap velocity override in on_slap 635-641) are Jolt-tuned.
Riders must ride kinematic tiles that are teleported every tick, so S-KIN needs MovePosition + friction carry.
The elev_* round labs run 150 s of sim at fixed 60 Hz; no sim speed-up per owner rule, so give them long timeouts
(elev_bots 420 s, `lab.sh:92`).

---

### Artillery (`games/artillery/game.gd` 1,190 + view.gd 1,203 + terrain_mesh.gd 203 + bot.gd 294 + labs.gd 709 lines, base round_mode.gd) - code ART
**Unity class:** `Modes/Artillery/ArtilleryMode.cs` (+ `ArtilleryView.cs`, `TerrainMeshView.cs`, asmdef `SmuckoDome.Modes.Artillery`). **Order note:** #6 in the phase-4 order but deferred until the Sim cards landed (they have: Sim.cs is 481 lines, no stubs). It is the first mode whose players' bodies are parked (PARK 87) while a 2D sim plays, and it has the heaviest custom netcode (11 rpcs, chunk hashes). Most of it is pure, so it is VM-first.
**Core rules:** `port/core/Artillery/` Sim.cs, Terrain.Gen.cs, Terrain.Grid.cs (chunk bytes/hashes/craters), Weapons.cs, Names.cs: ported (tests port/tests/Artillery/*, golden `artillery`). Missing: bot.gd 1-294 (whole file); the turn machine in game.gd (opt 164-180, units_per_squad 181-189, _expected_squads 226-236, _start_match 384-452, _place_hazards 453-479, _props_tick 480-511, roster/units 512-565, round_tick 566-609, phases 610-632, _step_world 633-663, drown/hurt 664-694, _control 695-745, muzzle/_fire 746-860, _explode 861-886, _end_turn/_next_turn/_on_rotation 887-987, take_ctl/take_pick/fix_list 994-1056, _emit/_send_state packing 1066-1100, results 1146-1190); terrain_mesh.gd vertex building 46-203.
**Shared pieces used:** S-FW (PNameOf/Players/WallIn/SafeSpot), S-NET (11 messages), S-BLD (park box, scenery), S-AUD (dl_* events, clunk, splash, oof, kart_beep, whoosh, announce), S-FX (puffs/booms), S-UI-HUD, S-UI-MODE (weapons case panel, timer dial, name/HP tags), S-UI-RES, S-UI-PRE (match settings schema 52-71), S-VOICE (spectator audience), S-LAB-SETTINGS, S-SMOKE (art_net spawns clients).
**Scene and props:** build_static 188-225 (wall_in + collider box at PARK; the View node on non-dedicated peers; lab_cfg; terrain.generate). No entities except lab bot bodies (labs.gd:100-102). Everything visible is client-side in view.gd: terrain chunk meshes (_build_chunk 436-452 via terrain_mesh.gd build 46-116), units (Models.place characters/<look> 459), props (mines/drums _make_prop 342-390), shots 550-612, scenery/windsocks/tide gauges/sea 684-848, active unit + detonator timer 849-1000, own side-on camera 1001-1068, input 1069-1133, weapons UI 1134-1203.
**Mode messages:** client->server: `_s_ctl` 988-993 -> `ArtCtlMsg` (unreliable_ordered), `_s_pick` 1006-1010 -> `ArtPickMsg`, `_s_fix` 1027-1040 -> `ArtFixMsg`, `_s_lab` 1057-1065 -> `ArtLabReportMsg`. server->client: `_c_level` 1101 -> `ArtLevelMsg`, `_c_grid` 1107 -> `ArtGridMsg`, `_c_reset` 1113 -> `ArtResetMsg`, `_c_roster` 1120 -> `ArtRosterMsg`, `_c_ev` 1126 -> `ArtEventsMsg`, `_c_st` 1132 -> `ArtStateMsg` (unreliable_ordered, 20 Hz), `_c_chunks` 1138-1145 -> `ArtChunksMsg`.
**Labs:** (labs.gd; configure 62-94, start 96-106, tick 118-149, on_event 151-233, _report 702-709; PlayMode class `Tests/PlayMode/ArtilleryLabTests.cs`)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| art_terrain | configure 80-81; start 97-99 | _terrain_lab 542-694 (549, 553, 594, 624-637, 669, 683, 689) | the same seed gives the same grid; different seeds differ; spawns OK; crater chunk hashes and transfer round trip; a corner blast touches 4 chunks; units drop and walk: dotnet |
| art_ffa_2/4/6 | configure 66-71; start 100-102 (bots) | tick 132-135; on_event 218-221 | a bot match ends with 1-2 winners inside 2,400 s |
| art_empty | configure 91-92 | on_event 211-215 | an empty match ends at once in post |
| art_weapons | configure 72-75; drives/drive/_drive_plate/_jet_tick 235-294 | _weapons_report 295-320; on_event 156-170, 226-229; tick 136-139 | rocket lands near the solve, grenade fuse, shotgun 2 shots, airstrike bombs, jump pack rise, steel plate |
| art_sudden | configure 76-77 | _sudden_report 446-462; tick 141-144 | sudden death starts, the sea only rises, somebody drowns, in the expected rotations |
| art_practice | configure 88-90; start 104-105; _prac_started 431-445 | 440; on_event 198-203, 216-217; tick 128-131 | practice starts over clean (fresh island, no units/props/shots, hashes back) |
| art_human | configure 82-84 | _human_tick 321-371 (357-363) | an idle turn times out at 8 s; grenade thrown; walk/jump; fuse 2 honoured |
| art_guard | configure 85-87 | _guard_tick 372-430 (423-425); tick 123-127 | guarded inputs (out-of-turn ctl, repeat fix requests) are refused |
| art_net | configure 78-79; _spawn_client 488-498 | _net_tick 463-479, client_report 499-502, _net_report 503-541 | 2 headless clients' grids, rosters and maps match the host's; a corrupted chunk is found and healed |
| artillery_settings | S-LAB-SETTINGS | - | generic |

**Assets:** characters/<look> via Models.place (view.gd:459) become a capsule with a helmet colour (or the shared player placeholder). Mines, drums, graves, socks and gauges are already Build primitives in view.gd. Sounds (S-AUD bank, nothing in the game folder): dl_rocket, dl_launcher, dl_explosion, dl_shotgun, dl_tick, whoosh, clunk, kart_beep, splash, oof, announce. Terrain material (terrain_mesh.gd:22-45, vertex colours) needs a vertex-colour unlit/toon shader. Music "tense" (META 35). Texture: `level.png`.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-ART-01 **DONE** | bot.gd:1-294 | port/core/Artillery/Bot.cs | `Artillery.BotTests` 1 test, 12 seeded first turns (golden `artillery_match/bot_think`: decision + every tick's controls) | Sim, Weapons, Core.Bots | M | VM |
| P4-ART-02 **DONE** | game.gd:164-189, 226-236, 384-565 (settings, squads, _start_match, hazards, props, roster, units) | port/core/Artillery/Match.cs (+ MatchTypes.cs) | `Artillery.MatchATests` 2 tests (golden `artillery_match/{opt,start}`: 6 settings sets, 10 starts) | Sim, Terrain, Names | M | VM |
| P4-ART-03 **DONE** | game.gd:566-886 (round_tick phases, step world, drown/hurt, control, fire, explode) + 887-985 (turn end, next turn, rotation) | port/core/Artillery/Match.Turn.cs | `Artillery.MatchBTests` 1 test, 6 scripted sessions up to 12,000 ticks (golden `artillery_match/sessions`: events, lab events, state every 90 ticks) | ART-02 | M | VM |
| P4-ART-04 **DONE** | game.gd:887-987, 994-1056, 1066-1100, 1146-1190 (turn end, rotation/sudden death, ctl/pick/fix, event + state packing, results) | port/core/Artillery/Match.Net.cs | `Artillery.MatchCTests` 4 tests (golden `artillery_match/net_{ctl,pick,fix,state}`: 6 ctl + 4 pick op scripts, 2 fix scripts, 4 sessions packed every 60 ticks + results) | ART-03 | S | VM |
| P4-ART-05 **DONE** | terrain_mesh.gd:46-203 (vertex/normal/colour arrays per chunk) | port/core/Artillery/TerrainMesh.cs | `Artillery.TerrainMeshTests` 4 tests (golden `artillery_mesh/{mesh_island,mesh_cratered,mesh_test}`: counts + FNV per array per chunk, seed 4242, bit-exact) | Terrain | S | VM |
| P4-ART-06 | labs.gd:542-694 (art_terrain) | port/tests/Artillery/TerrainLabTests.cs | the lab's asserts (check the overlap with TerrainGridTests first) | Terrain, Sim | S | VM |
| P4-ART-07 **DONE** | labs.gd:1-233, 695-709 + headless driver for art_ffa_2/4/6, art_empty, art_sudden, art_practice | port/tests/Artillery/MatchLabTests.cs (Match + Bot with no engine) | `Artillery.MatchLabTests` 10 tests: Ffa x3 labs x2 seeds (`[Category("Slow")]`), Empty, Sudden, Practice, BotMatches (3 whole bot matches bit-exact, golden `artillery_match/bot_matches`) | ART-01..04 | M | VM |
| P4-ART-08 | game.gd:29-163, 188-225, 237-383 (META/settings schema, Configure, BuildStatic park, spawn/bench/unstuck/hud/banner, welcome, server_start, practice_reset, audience) | Modes/Artillery/ArtilleryMode.cs | compiles; art_ffa_2 PlayMode | ART-02..04, S-FW, S-UI-PRE | M | PC |
| P4-ART-09 | game.gd:988-1145 (11 rpcs) | ArtilleryMode.Net.cs + 11 INetMessage classes + MessageIds | NetHandshake-style PlayMode round trip | ART-04, S-NET | M | PC |
| P4-ART-10 | view.gd:80-163, 240-276, 436-452 + terrain_mesh.gd:22-45 (terrain, chunks, hash checks, material) | Modes/Artillery/ArtilleryView.Terrain.cs, TerrainMeshView.cs | art_net (later) + screenshot | ART-05, ART-09 | M | PC |
| P4-ART-11 | view.gd:164-239, 277-399, 453-549 (events, roster, state, props, units, deaths, popups) | ArtilleryView.Units.cs | screenshot of art_ffa_2 | ART-10, S-AUD | M | PC |
| P4-ART-12 | view.gd:550-683 (launch, shots, puffs, booms, tracer) | ArtilleryView.Shots.cs | art_weapons run visually | ART-11, S-FX | S | PC |
| P4-ART-13 | view.gd:684-1000 (scenery, socks, gauges, sea, active unit + timer) | ArtilleryView.Scene.cs | screenshot | ART-11 | M | PC |
| P4-ART-14 | view.gd:1001-1203 (camera, input, weapon pick, UI panel) | ArtilleryView.Input.cs | art_human | ART-11, S-UI-MODE | M | PC |
| P4-ART-15 | labs art_weapons, art_human, art_guard (labs.gd:235-430) | Tests/PlayMode/ArtilleryLabTests.cs | lab asserts | ART-08, ART-09, ART-14 | M | PC |
| P4-ART-16 | lab art_net (labs.gd:463-541) + settings + smoke | ArtilleryLabTests.cs + S-SMOKE (`--mode=artillery`, 2 clients) | lab asserts | ART-10, S-SMOKE | M | PC |

Done notes (P4-ART-01..03, 2026-12-09): exporter `tools/port_export/artillery_match.gd`, golden area `artillery_match`.
Judgement calls: (1) the engine side is one interface, `IMatchHost` (everyone, names, bot/away/body checks, Net.players,
Net.lab, settings, announce/log, end_round, the emit sink, roster/state hooks, the bot's clock, BotBrain.skill, global
random) plus `IMatchLab` (labs.gd hooks); (2) `_end_turn`/`_next_turn`/`_on_rotation` (887-985) went into ART-03 because
round_tick's settle needs them: ART-04 keeps ctl/pick/fix requests, state packing and results; (3) the bot's
per-tick search budget reads `IMatchHost.TicksUsec` (wall clock in play; the goldens use a fake clock, +250 us a
read, so they are deterministic); (4) the bot's coarse-shot sort has hundreds of tied scores, so Bot.cs carries an
exact port of Godot's SortArray introsort (`GodotIntroSort`), not GdSort.Custom (stable, differs past 16 rows with
ties); (5) chunk/full hashes in the goldens are FNV-1a (the C# Terrain's documented choice), not Godot hash();
(6) `_expected_squads` (226-236: Net.players, bots.gd fill) stays with the engine (ART-08); (7) opt() of an id with
no META row errors in Godot (GODOT-BUG?: the `{"use": "bots"}` row has no id); C# returns null.
ART-07 (done before ART-04, which it does not need for these labs): the pure part of practice_reset (game.gd:319-363)
is `Match.PracticeReset` (the view/rpc part is `IMatchHost.OnPracticeReset`; ART-08 calls it); the labs run with the
fake bot clock (deterministic), and `LabRound` in the test stands in for round_mode's play/post/practice flow.

Done notes (P4-ART-04/05, 2026-12-10): exporters `tools/port_export/artillery_match.gd` (new net_* cases; the old cases
are byte-identical) and `tools/port_export/artillery_mesh.gd` (new area `artillery_mesh`). (1) _end_turn/_next_turn/
_on_rotation were already in Match.Turn.cs (ART-03); ART-04 adds `TakeCtl`, `TakePick`, `FixList` + `FixReply` (the
_c_chunks payload), `PackState` -> `ArtStatePacket` (`Units` = the `a` PackedFloat32Array, `St()` = the `st` Dictionary,
Godot key order and types), `EvN`, `ExtraResults(lastWinners, ModeScoring)`, `ResultsRank`, `ResultsUnit`, `DebugSummary`;
PracticeReset now clears `_fixed` (game.gd:350). (2) _send_state is cut with its view/rpc tail swapped for `return [a, st]`;
mode.gd award/top_of/note are cut for extra_results; level_seed.gd has no class_name, so its real `label` is wrapped in an
inner `class LevelSeed`. (3) terrain_mesh.gd build() is cut with its ArrayMesh tail swapped for `return arr` (an ArrayMesh
compresses normals); `TerrainMesh.Build(t, cid)` returns `TerrainChunkMesh` {Vertices, Normals, Colors} (Godot axes and
winding) or null for all-air; the material (22-45) stays with the view (ART-10).

Notes: the GDScript labs drive the match through the mode object, and Match/Bot are pure, so ART-07 can run ffa/empty/sudden/practice headless in dotnet. Only art_weapons (jet/plate driving), art_human, art_guard (real inputs through rpcs) and art_net (processes) need Unity. RNG: Seeded + rng + hash() (LevelSeed 80-81); the goldens must use the Seeded port, not System.Random.

---

### Grandma's Nap (`games/grandmas_nap/game.gd`, 2,547 lines, base round_mode.gd) - code GN
**Unity class:** `Modes/GrandmasNap/GrandmasNapMode.cs` (asmdef `SmuckoDome.Modes.GrandmasNap`). **Order note:** #21, the first of the 2,500+ modes. It is the first round mode that seats players in a `no_exit` vehicle each round (the recliner), and the first that needs a server sight ray plus a full-screen client overlay (the eyelids). It also needs the `LevelSeed` message (`MessageIds.LevelSeed = 40`; `RoundModeBase.LevelSeedFor` is still a stub), which PH needs too.
**Core rules:** exists: `port/core/GrandmasNap/GrandmasNapProcgen.A/B.cs` + `GnTypes.cs` (procgen.gd: generate, judge, bot_route; golden `grandmas_nap`). Missing (all of it):
- consts/tables 76-181 (NOISE table 150-160)
- geometry statics 384-415, 508-530
- target 750-762
- Grandma state machine 955-1213
- raiders/cookies/props 1214-1445
- round 649-666, 687-708, 915-950
- results 1446-1494
- bots 1510-1717

**Split map (game.gd 2,547 lines):**
| Group | Line ranges (functions) | Src lines | Goes to |
| --- | --- | --- | --- |
| A geometry + target | consts 76-181; 384-415 creak_rects/silent_path/kitchen_safe_x; 508-530 _yaw_of/_fwd/_flat/room_of/in_fort; 558-561 bench_spot; 667-677 round_spawn/spawn_point; 746-762 recompute_target/target_for/_calc_target; 951-954 _mult; 1059-1063 _eye; 1446-1460 _state_word/round_lines; 2094-2103 _screen_x; 2288-2297 unstuck_allowed | ~240 | Core `NapRules.A.cs` (GN-02) |
| B Grandma | 531-543 _on_creak; 955-1058 _tick_it/_stir/_snort/_close_eyes/_startle; 1064-1108 _see (the ray at 1075-1088 becomes a `Func<Vec3,Vec3,bool> clear` argument); 1160-1213 _cane/on_slap/_noise | ~215 | Core `NapRules.B.cs` (GN-03) |
| C round + raiders | 549-557 _raiders; 562-593 _present_its/_rsd/_grounded/_hv/_held_cookie; 649-666 _forced_it/_pick_its/timeout_winners; 687-708 setup_round (state); 915-950 end_round/round_tick; 1109-1159 _bust/pname_of/_nm; 1214-1285 _tick_raiders | ~245 | Core `NapRules.C.cs` (GN-04) |
| D cookies + props + card | 709-723 _open_jar2 (spawn recorded); 1286-1357 jars/_take_cookie/_tick_cookies/_deliver; 1358-1445 _tick_props/_hiss/_crash/on_prop_jolt/damaged/fell; 1461-1474 extra_results; 1485-1494 tab_card | ~200 | Core `NapRules.D.cs` (GN-05) |
| E bots | 1510-1717 bot_input/_any_awake/_bot_raider/_old_bot_lab/_bot_watched/_bot_far_from_its/_bot_it | 208 | Core `NapBots.cs` (GN-06) |
| engine: skeleton | 235-313 _init/build_static/level_key/_c_seed; 1475-1484 on_spectator_joined/house_name | ~90 | PC GN-07 |
| engine: rooms | 314-507 _build_level/_build_cover/_build_creaks/_deco/_build_bedroom..._build_hallway | 194 | PC GN-08 |
| engine: server wiring | 594-648 send/fx/sound/_arg/server_start/_lab_bots; 678-686; 724-745 _setup_its; 763-841 _seat/_spawn_props/_spawn_cat/_ensure_its; 842-914 server_tick/_drive_bots/_it_inputs; 1495-1509 _broadcast_state | ~270 | PC GN-09 |
| engine: messages + prompts | 1979-2019 rpcs/_my_it_index/_cl_st; 2186-2230 _near/prompt_for/drive_prompt_for | ~85 | PC GN-10 |
| engine: client visuals | 2020-2185 _process/_update_lids/_update_cam/_exit_tree/_update_wedge/_update_tag/_fan_mesh; 2231-2287 class Lids | ~225 | PC GN-11 |
| labs | 1718-1978 _ts/_bot/_place/_lab_drive/_catch_u/_lab_measure/_lab_round_end; 2298-2547 | ~510 | GN-12..16 |

**Shared pieces used:**
- S-FW: Players, PNameOf, Setting, unstuck, LevelSeedFor
- S-BLD: rooms, Build.model
- S-VEH: recliners (`no_exit` chair)
- S-PROP: fragile props, cats, cookies
- S-NET: 6 messages
- S-UI-HUD: lines and announce
- S-UI-MODE: eyelids, sight wedge, name tags
- S-UI-RES: extra_results
- S-UI-PRE: pre-match screen
- S-AUD: `_sound` events
- S-FX: poof
- S-VOICE: chatter noise (whispering is heard, at 1186+)
- S-LAB-SETTINGS, S-LAB-ROUND, S-SMOKE: gn_seed_net

**Scene and props:**
- Static build: build_static 246-303, then `_build_level(seed)` 314-340, using Core procgen for the rooms 422-507, cover 341-376 and creak boards 377-383.
- Entities: recliners `vehicle` (kind "chair", `no_exit`, model furniture/loungeChair) 734.
- Props: Lamp 781, Plates 784, Coat rack 789, Vase 792, Umbrellas 795, toys 802, cats 812 (`_spawn_cat`), jar 2 at 715, Cookie 1300.
- Players: lab and bot players 638 and 645.
- Client-only: the Lids overlay (2231), the sight-wedge fan mesh (2126-2185) and name tags (2158).

**Mode messages:**
- `_c_seed` 309 -> the shared `LevelSeed` message (already id 40)
- `_c_state` 1980 (unreliable ordered) -> `GnStateMsg`
- `_c_ping` 1985 -> `GnPingMsg`
- `_c_sound` 1992 -> `GnSoundMsg`, or the S-AUD sound-at message if the caller has one
- `_c_startle` 1997 -> `GnStartleMsg`
- `_c_flash` 2003 -> `GnFlashMsg`
- `_lab_seed_rep` 2537 (any_peer, lab only) -> `GnLabSeedRepMsg`

**Labs** (PlayMode class `GrandmasNapLabTests`; bots are set up in server_start 625-641, at lines 627-633; the IT pick is at 649-654):
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| gn_seat | host is IT 650; drive 1743-1751 | measure 1841-1859 | she stays seated (drift < 0.15 m, swivel <= 155 deg/s), is never ejected, and can look/snort |
| gn_catch | _lab_bots(4) 627; drive 1752-1781 (_place 1759-1764) | 1860-1884 | only the moving kid is busted; still and hidden kids are not; slapped kids are not busted; no snitch credit |
| gn_noise | _lab_bots(3) 628; drive 1782-1812 | 1885-1903 | sprint pings >= 2, the silent path makes 0 pings, crash = 1, startle = 1, her turn error <= 20 deg |
| gn_run | _lab_bots(1) 629; drive 1813-1816; target 759; delivery log 1352 | round end 1932-1942 | a bot kid delivers through the rooms (round 1) and down the hallway (round 2) |
| gn_win | _lab_bots(3) 630; drive 1817-1823 | round end 1943-1950 | round 1: the kids win before time; round 2: Grandma wins on time |
| gn_scale | _lab_bots(11) 631; no driving (bots play; IT not forced 650) | round end 1951-1974 | 2 ITs, 2 recliners, target = target_for(10,2), both sides plausible, ends within time |
| gn_rules | _lab_bots(2) 633; drive 1739-1742; _lab_rules 2298-2352 | 2353-2369 | target formula [3,4,6,8,8], cane, bed sight, jar 2, wedge length, Tab card |
| gn_procgen | none (no build) 844, 2377-2400 | 2401-2475 | generator + validator over N seeds: pass rate, determinism, variety, classic house valid |
| gn_seed_net | 847, 2486-2518 (spawns 2 clients, one late) | 2519-2534 (and 2537-2547) | both clients got the same seed and layout hash, built the same colliders, and logged no script errors |
| gn_bots | `--gn-lab-n` 632 | round end 1915-1931 | bot kids bring cookies home and bot Grandmas catch somebody |
| grandmas_nap_settings | S-LAB-SETTINGS | | |

**Assets:**
- Models through `Build.model`/`_deco` 416-507 (furniture/bedSingle, bookcaseClosedWide, loungeSofaLong, sideTable, pottedPlant, cabinetTelevision, televisionVintage, table, chair, kitchenFridge, kitchenStove, plantSmall1, rugRectangle) and prop models at 783-797 (lampRoundFloor, food/plate-dinner, coatRackStanding, plantSmall1, survival/bucket): all become placeholder boxes sized by `fit`.
- Recliner: furniture/loungeChair, also a placeholder.
- Cats, cookies, toys and the jar are already primitives.
- Sounds: stock Audio events only (impact, impact_light, impact_heavy, steam, hover, oof, jingle, slap, grab; NOISE table 150-160). No .ogg files to import.
- level.png is the vote thumbnail.

**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-GN-01 **DONE** | exporter + golden for groups A-E (FUNCS above; fakes: kid/body with knocked/vehicle, prop, the cookie and cat objects; the sight ray scripted from a list of blockers) | `tools/port_export/grandmas_nap_rules.gd`, `port/golden/grandmas_nap_rules/{consts,geom,sight,sessions,bots}.json`, `port/core/Modes/GrandmasNap/NapTypes.cs` + stubs, `port/tests/Modes/GrandmasNap/NapRules{A,B,C,D}Tests.cs`, `NapBotsTests.cs` | goldens generate; stubs compile | GrandmasNapProcgen (done) | M | VM |
| P4-GN-02 **DONE** | group A (~240) | `port/core/Modes/GrandmasNap/NapRules.A.cs` | `Modes.GrandmasNap.NapRulesATests` (consts, geom) | GN-01 | S | VM |
| P4-GN-03 **DONE** | group B (~215) | `NapRules.B.cs` | `NapRulesBTests` (sight + IT sessions) | GN-02 | S | VM |
| P4-GN-04 **DONE** | group C (~245) | `NapRules.C.cs` | `NapRulesCTests` (seeded round sessions) | GN-03 | S | VM |
| P4-GN-05 **DONE** | group D (~200) | `NapRules.D.cs` | `NapRulesDTests` (cookie/prop sessions) | GN-04 | S | VM |
| P4-GN-06 **CARDED** (golden + stub, gate fails until ported) | group E 1510-1717 | `port/core/Modes/GrandmasNap/NapBots.cs` | `NapBotsTests` (bot frames per scripted state) | GN-02, Core Bots, GrandmasNapProcgen.bot_route | S | VM |
| P4-GN-07 | 235-313, 1475-1484, META 41-70 | `Modes/GrandmasNap/GrandmasNapMode.cs` (META, Configure, BuildStatic, LevelKey, seed wiring) | compiles; `GrandmasNapLabTests.Settings` | S-FW (LevelSeedFor), S-NET LevelSeed, S-LAB-SETTINGS | S | PC |
| P4-GN-08 | 314-507 | `GrandmasNapMode.Level.cs` | `GrandmasNapLabTests.SeedNet` (built hash) via GN-16 | GN-07, S-BLD | S | PC |
| P4-GN-09 | 594-648, 678-686, 724-745, 763-914, 1495-1509 + delegating hooks (OnSlap, OnPropJolt/Damaged/Fell, RoundTick -> Core) | `GrandmasNapMode.Server.cs` | gn_seat/gn_catch (GN-12) | GN-02..06, S-VEH, S-PROP, S-FW | M | PC |
| P4-GN-10 | 1979-2019, 2186-2230 | `GrandmasNapMode.Client.cs` (6 messages, prompts) + `Net/Messages` entries | gn_noise pings (GN-12) | GN-09, S-NET, S-UI-HUD | S | PC |
| P4-GN-11 | 2020-2185, 2231-2287 | `GrandmasNapMode.Visuals.cs`, `Modes/GrandmasNap/UI/LidsPanel` | manual + gn_rules wedge item (GN-14) | GN-10, S-UI-MODE | M | PC |
| P4-GN-12 | labs gn_seat, gn_catch, gn_noise | `Tests/PlayMode/GrandmasNapLabTests.cs` | the asserts above | GN-09..10 | S | PC |
| P4-GN-13 | labs gn_run, gn_win, gn_scale | same class | the asserts above | GN-12 | S | PC |
| P4-GN-14 | labs gn_rules, gn_bots | same class | the asserts above | GN-11, GN-06 | S | PC |
| P4-GN-15 | lab gn_procgen 2377-2485 (pure sweep) | `port/tests/GrandmasNap/GrandmasNapSweepTests.cs` | same pass/variety/determinism checks over 100 seeds | GrandmasNapProcgen | S | VM |
| P4-GN-16 | lab gn_seed_net 2486-2547 | S-SMOKE scenario `--mode=grandmas_nap --lab=gn_seed_net` | 3-way seed/layout/built-hash match + late joiner | GN-08, S-SMOKE | S | PC |

Done notes (P4-GN-01..05, 2026-12-09): all of groups A-D are ported in ONE class, not NapRules.A-D: `port/core/Modes/GrandmasNap/NapRules.cs` + `NapTypes.cs`, gate `Modes.GrandmasNap.NapRulesTests` 4/4 (golden area `grandmas_nap_rules`: consts, geom, sessions (14 seeded rounds: Grandma, sight with the eye-line ray as an input, raiders, cookies, busts), props (noisy props + cats); exporter `tools/port_export/grandmas_nap_rules.gd`). Not ported from A-D: extra_results / tab_card (award lines), _screen_x, _forced_it / _pick_its (round machine). P4-GN-06 is carded: golden `grandmas_nap_rules/bots` (14 seeded runs x 150 bot_input calls, frames + brains after every call), stub `NapBots.BotInput` (NotImplementedException), gate `Modes.GrandmasNap.NapBotsTests` (fails until ported; the test scaffolding is not yet proven by a real port, so check it first if a correct port still mismatches).

Risks: `_it_inputs` 876-914 rewrites the IT's input before the engine sees it, so Unity needs a pre-input hook. If
ServerTick runs after inputs are consumed, ask the caller for an S-FW hook. The `_see` ray must use the same layer
mask as 1075-1088.

---

### Just a Lamp (prop hunt) (`games/prop_hunt/game.gd`, 2,582 lines, base round_mode.gd) - code PH
**Unity class:** `Modes/PropHunt/PropHuntMode.cs` (asmdef `SmuckoDome.Modes.PropHunt`). **Order note:** #22, after GN, and it reuses GN's LevelSeedFor wiring. What it adds first:
- a player collider swap. The disguise shape is set at 949-1014 (`_shape_of`, `cs.shape = disguise_shape(size)`), which needs a new IPlayer member such as `SetHull(size)`/`RestoreHull()`. Raise it with S-FW.
- a per-player model look (`make_look` 1574)
- the first mode .ogg files to import
**Core rules:** exists: `port/core/PropHunt/PropHuntProcgen*.cs` + `PropHuntTypes.cs` (procgen.gd, golden `prop_hunt`). The per-round seed `round_seed` 707-712 is not in Core yet (Seeded.derive exists in Core Rng). Missing: everything in game.gd. The KINDS table 136-154 and the other consts 92-233 come first.

**Split map (game.gd 2,582 lines):**
| Group | Line ranges (functions) | Src lines | Goes to |
| --- | --- | --- | --- |
| A tables + geometry | consts 92-233 (KINDS 136-154); 418-422 _gp; 439-450 _flat/room_of; 512-518 kind_of; 536-574 _count_spot/_prop_spot/use_target; 688-698 walk_points; 707-712 round_seed; 988-1001 disguise_shape (as hull points) | ~240 | Core `HuntRules.A.cs` (PH-02) |
| B roster + round + taunts | 457-511 pname_of/_nm/_names/_present_its/is_hunter/_props/_hunters/bench_spot/hiding/freeze_in_countdown; 608-649 _forced_its/_pick_its/timeout_winners/round_spawn/spawn_point; 1028-1063 end_round/round_tick; 1116-1152 _taunt_gap/_tick_taunts/_taunt; 1224-1249 round_lines/hud/extra_results; 2362-2373 unstuck_allowed | ~210 | Core `HuntRules.B.cs` (PH-03) |
| C disguise + checks | 852-932 _hold_hunters/_filter_inputs/_try_disguise; 949-987 _disguise (state; the shape swap is a recorded call); 1002-1027 _undisguise/_set_lock; 1064-1115 _tick_checks/_wrong/_tag; 1153-1223 _tick_scrapes/_tick_balls | ~270 | Core `HuntRules.C.cs` (PH-04) |
| D bots: props | 1650-1856 bot_input/_brain/_route/_steer/_decoy_nodes (scenery list passed in)/find_slot/auto_hide/_bot_prop | 207 | Core `HuntBots.Props.cs` (PH-05) |
| E bots: hunters | 1857-2101 _bot_hunter/_bot_hunt/_bot_listen/_bot_look/_bot_suspect/_bot_ball_near/_bot_sweep/_off_spot | 245 | Core `HuntBots.Hunt.cs` (PH-06) |
| engine: skeleton | 289-316 _init/build_static; 327-358 walls/fixtures; 423-438 yard | ~75 | PC PH-07 |
| engine: dressing | 317-326 _fitted/_deco; 359-417 _build_dressing; 699-706 procgen; 713-779 _new_layout/_reset_scenery | ~145 | PC PH-08 |
| engine: server wiring | 451-456; 519-535; 575-607 server_start/_lab_bots; 650-687 on_player_*/setup_round; 780-851 _ensure_its/server_tick/_physics_process/_drive_bots; 933-1014 shape parts; 1250-1279 state/sound/tell | ~250 | PC PH-09 |
| engine: messages + prompt | 1279-1410 _c_tell/_c_state/_c_sound/_c_sfx/_c_puff/_my_id/_cl_hunter/_cl_kind/prompt_for | ~130 | PC PH-10 |
| engine: client visuals | 1411-1649 _process/_update_blind/_update_tags/is_tag_hidden/_update_looks/_update_marker/make_look/_update_cones/_make_cone/_exit_tree | ~240 | PC PH-11 |
| labs | 2102-2361, 2374-2582 | ~470 | PH-12..16 |

**Shared pieces used:**
- S-FW: Players, PNameOf, WallIn, ResetProp, LevelSeedFor, unstuck; plus the new hull swap
- S-BLD: walls, fixtures, model_hull fitted colliders (`_fitted` 317)
- S-PROP: scenery props, tennis balls
- S-NET: 5 messages
- S-UI-HUD: hud, lines
- S-UI-MODE: hunter blind screen, marker, cones, tags
- S-UI-RES: results
- S-UI-PRE: pre-match screen
- S-AUD: .ogg sfx + stock events
- S-FX: client puffs (poof, dust, tag, note)
- S-VOICE: a talking prop scrapes near a hunter (TALK_LEVEL 112)
- S-LAB-SETTINGS, S-LAB-ROUND

**Scene and props:**
- Static build: build_static 301-316 (wall_in, grass, surround, floors), `_build_walls` 327, `_build_fixtures` 341, `_build_yard` 423, `_build_dressing(CLASSIC_PLAN)` 316. Each round's dressing is rebuilt from the plan at 718 (server) and 1290 (client, `hp` in every state packet).
- Entities: scenery props from the layout at 753 (`_reset_scenery`, data from KINDS: model, size, mass; a box fallback at 748), tennis balls at 771, lab/bot players at 597/604.
- Client-only: the disguise look on each player (`make_look` 1574, `_update_looks` 1497), the hunter blind screen 1439, view cones 1595-1639, and name-tag hiding 1469-1496.

**Mode messages:**
- `_c_tell` 1280 -> `PhTellMsg`
- `_c_state` 1286 (unreliable ordered; carries the plan `hp`) -> `PhStateMsg`
- `_c_sound` 1293 -> `PhSoundMsg`, or the S-AUD sound-at message
- `_c_sfx` 1300 -> `PhSfxMsg` (mode .ogg by name)
- `_c_puff` 1327 -> `PhPuffMsg`
- No seed message: the seed comes from LevelSeedFor plus round_seed, and the plan rides in the state packet.

**Labs** (PlayMode class `PropHuntLabTests`; bots at 578-582, forced ITs at 608-622, lab hooks at 583-590):
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| ph_disguise | _lab_bots(1) 578; IT 900 at 611; drive 2112-2132 | measure 2223-2251 | the disguise applies, syncs to clients and locks |
| ph_step | 578; drive 2110 + _lab_step 2189-2216 (STEP_T 2188) | 2196-2202 | every small disguise kind steps from the grass onto the patio (z < 3.5) |
| ph_wrong | 578; host IT 610; drive 2133-2150 | measure 2252-2261 | grabbing a real chair stuns the hunter once and tags nobody |
| ph_tag | 578; 610; drive 2133-2150 | 2262-2265; round end 2280-2286 | a grab on the disguised prop tags it and wins the round |
| ph_hide | 578, 587; drive 2163-2188 | 2266-2279; round end 2287-2295 | a still, locked prop survives a close hunter and is silent apart from taunts |
| ph_taunt | _lab_bots(2) 579, 589; drive 2151-2162 | round end 2296-2319 | taunts every TAUNT_T s, every TAUNT_FAST s for the last prop |
| ph_match | _lab_bots(7) 580 | round end 2340-2356 | a match winner, two hunters with 8 players, bots disguised |
| ph_bots | 581 (`--ph-lab-n`), generated houses 726 | round end 2320-2339 | bot hunters find 3+ props a match with few wrong grabs and use balls |
| ph_rules | _lab_bots(2) 582; drive 2108; _lab_rules 2374-2439 | 2440-2454 | disguise mass, move not scaled twice, talking prop, no ball on scenery, helper credit, Tab card |
| ph_procgen | 798, 2461-2500 | 2501-2581 | generator + validator sweep: pass rate, reachability, determinism |
| prop_hunt_settings | S-LAB-SETTINGS | | |

**Assets:**
- KINDS models 136-154 (furniture/chair, lampRoundFloor, toilet, trashcan, pottedPlant, cardboardBoxClosed, kitchenFridge, kitchenStove, washer, televisionVintage, speaker, loungeChair, kitchenMicrowave; survival/barrel, bucket; car/cone, debris-tire): placeholder boxes of the KINDS `size`. The disguise look is that same box, so the gameplay reads the same.
- Dressing models 342-428 (bookcaseOpen, bathtub, cabinetTelevision, loungeSofaLong, rugRectangle, table, tableRound, car/sedan, nature/tree_oak): boxes from the `_fitted` sizes.
- Sounds: import `games/prop_hunt/{buzz,ding,scrape,taunt_boing,taunt_giggle,taunt_honk,taunt_kazoo,taunt_squeak}.ogg` (8 files), plus stock events poof and jingle.

**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-PH-01 **DONE** | exporter + golden for groups A-E (fakes: player with hull/knocked/locked, scenery prop, ball; route/procgen from the real procgen.gd) | `tools/port_export/prop_hunt_rules.gd`, `port/golden/prop_hunt_rules/{consts,geom,sessions,checks,bots}.json`, `port/core/Modes/PropHunt/HuntTypes.cs` + stubs, `port/tests/Modes/PropHunt/HuntRules{A,B,C}Tests.cs`, `HuntBotsTests.cs` | goldens generate; stubs compile | PropHuntProcgen (done) | M | VM |
| P4-PH-02 **DONE** | group A (~240) | `port/core/Modes/PropHunt/HuntRules.A.cs` | `Modes.PropHunt.HuntRulesATests` | PH-01 | S | VM |
| P4-PH-03 **DONE** | group B (~210) | `HuntRules.B.cs` | `HuntRulesBTests` (seeded round sessions) | PH-02 | S | VM |
| P4-PH-04 **DONE** | group C (~270) | `HuntRules.C.cs` | `HuntRulesCTests` (disguise/check sessions) | PH-03 | S (at the limit; split at 1064 if the model struggles) | VM |
| P4-PH-05 **CARDED** (golden + stub, gate fails until ported) | group D 1650-1856 | `HuntBots.Props.cs` | `HuntBotsTests.Props` | PH-02, Core Bots | S | VM |
| P4-PH-06 **CARDED** (golden + stub, gate fails until ported) | group E 1857-2101 | `HuntBots.Hunt.cs` | `HuntBotsTests.Hunt` | PH-05 | S | VM |
| P4-PH-07 | 289-316, 327-358, 423-438, META 52-82 | `Modes/PropHunt/PropHuntMode.cs` | compiles; `PropHuntLabTests.Settings` | S-BLD, S-FW, S-LAB-SETTINGS | S | PC |
| P4-PH-08 | 317-326, 359-417, 699-779 | `PropHuntMode.Dressing.cs` | ph_procgen build smoke (classic + 3 seeds build without error) | PH-07, PH-02, S-PROP (model hulls) | S | PC |
| P4-PH-09 | server wiring (~250, see map) + IPlayer hull swap | `PropHuntMode.Server.cs` (+ IPlayer.SetHull/RestoreHull via S-FW) | ph_disguise (PH-12) | PH-03, PH-04, S-FW | M | PC |
| P4-PH-10 | 1279-1410 | `PropHuntMode.Client.cs` + 5 messages | ph_wrong buzz/ding heard (PH-13) | PH-09, S-NET, S-AUD | S | PC |
| P4-PH-11 | 1411-1649 | `PropHuntMode.Visuals.cs`, `Modes/PropHunt/UI/BlindPanel` | manual + ph_disguise sync item | PH-10, S-UI-MODE | M | PC |
| P4-PH-12 | labs ph_disguise, ph_step | `Tests/PlayMode/PropHuntLabTests.cs` | the asserts above | PH-09, PH-11 | S | PC |
| P4-PH-13 | labs ph_wrong, ph_tag, ph_hide | same class | the asserts above | PH-12 | S | PC |
| P4-PH-14 | labs ph_taunt, ph_match, ph_bots | same class | the asserts above | PH-05, PH-06, PH-13 | S | PC |
| P4-PH-15 | lab ph_rules | same class | the asserts above | PH-13 | S | PC |
| P4-PH-16 | lab ph_procgen 2461-2582 (pure sweep) | `port/tests/PropHunt/PropHuntSweepTests.cs` | same sweep checks | PropHuntProcgen | S | VM |

Done notes (P4-PH-01..04, 2026-12-09): groups A-C are ported in ONE class, not HuntRules.A-C: `port/core/Modes/PropHunt/PhRules.cs` + `PhTypes.cs`, gate `Modes.PropHunt.PhRulesTests` 3/3 (golden area `prop_hunt_rules`: consts, geom, sessions (12 seeded rounds: hold, input filter, disguise/lock/taunt, tags, wrong grabs, taunts, scrapes, balls); exporter `tools/port_export/prop_hunt_rules.gd`). The collider swap, rotations and axis locks are calls (PhCallKind). Not ported from A-C: _gp, _forced_its / _pick_its, hud, extra_results. P4-PH-05 is carded: golden `prop_hunt_rules/bots_props` (12 seeded runs x 160 ops: _bot_prop with find_slot's shape query scripted (`_x_blocked_at`, the test's `Blocked`), each frame fed through the ported _filter_inputs; brains, slots, disguises, locks after every call), stub `PhBots.PropInput` (NotImplementedException), gate `Modes.PropHunt.PhBotsTests` (named PhBots, not HuntBots, to match PhRules; the test scaffolding is not yet proven by a real port). P4-PH-06 is carded: golden `prop_hunt_rules/bots_hunt` (12 seeded runs x 160 ops: hunters listening, looking with the sight ray scripted (`_x_los`, the test's `Los`), suspecting, sweeping; BotBrain.aim_error scripted; LAYOUT rides in each item for _off_spot), stub `PhBots.HuntInput` (NotImplementedException), gate `Modes.PropHunt.PhBotsTests.Hunt`. No ball throw happens in these runs (throw_at is wired but not covered).

Risks: the disguise speed and mass rules (`_filter_inputs` 871-919) rewrite inputs like GN's `_it_inputs` does, so
they share the same pre-input hook. `_tick_balls` 1178-1223 judges ball hits from positions and velocities, so PhysX
retuning may move the lab thresholds.

---

### Cookout Line (`games/cookout_line/game.gd`, 2,590 lines, base round_mode.gd) - code CL
**Unity class:** `Modes/CookoutLine/CookoutLineMode.cs` (asmdef `SmuckoDome.Modes.CookoutLine`). **Order note:** #23. It is the heaviest S-TAPE user: towers are taped stacks, using `game.tape` 476, `tape_joints`/`_drop_joint` 489-491, the `nograb` meta and steady-hands forces. It also brings the first conveyor belt (a StaticBody with `constant_linear_velocity` at 230), which needs a surface-velocity option in S-BLD. It has no mode messages.
**Core rules:** nothing in Core.
- Pure, to cut: consts 55-123, ING data 291-324, orders/judging 770-866, serve 880-941, trays/belts/deck 958-1076, grill timing 1077-1164, round/board/results 1238-1386, bots 1454-1932.
- Stays engine-side: tower physics 375-769 (snap, tape, topple, jolts, steady hands, throw, swipes).

**Split map (game.gd 2,590 lines):**
| Group | Line ranges (functions) | Src lines | Goes to |
| --- | --- | --- | --- |
| A tables + orders + judge | consts 55-123; 171-176 side; 262-279 round_spawn/spawn_point/home_dir; 285-324 bench_spot/_ing_data; 350-353 _slot_pos; 770-866 _draw_order/_use_board/_fill_slot/full_of/_sorted/judge_kinds/tower_kinds/_hatch | ~240 | Core `CookRules.A.cs` (CL-02) |
| B serve + trays + round | 867-1001 _tick_windows/serve/_despawn_tray/_tick_trays/_belt_box; 1287-1335 round_tick/_board_text; 1345-1386 timeout_winners/hud/round_lines/extra_results | ~225 | Core `CookRules.B.cs` (CL-03) |
| C belts + grill + setup | 1002-1076 _clear_stale_belt/_refill_deck/_tick_belts; 1077-1164 _on_grill/_over_grill/_tick_grill/_swap_patty/_flare_up; 1165-1208 _tick_cleanup/_poof_ing/on_prop_fell; 1238-1286 setup_round | ~255 | Core `CookRules.C.cs` (CL-04) |
| D bots: nav + crew | 1454-1608 _seg_hits/_inside/_nav/_bot_tray/_crew*/_fit_order/bot_input; 1817-1932 _flat/_grill_spot/_nearest_ing/_fetch/_aim_at/_walk | ~270 | Core `CookBots.A.cs` (CL-05) |
| E bots: think | 1609-1816 _bot_think | 208 | Core `CookBots.B.cs` (CL-06) |
| engine: skeleton | 160-261 _init/build_static/_station/_grill | ~100 | PC CL-07 |
| engine: entities | 280-284 on_player_fell; 325-374 spawn_ing/spawn_tray/_kind/_ent/_stage/_jkind; 1209-1237 server_start/_lab_bots; 1336-1344 _update_board_prop | ~95 | PC CL-08 |
| engine: towers 1 | 375-566 _top_h/_top_point/on_use_held/on_placed/on_catch/_reseat/_snap_target/snap/_unjoin/_free_layer/topple/on_prop_jolt/_note_jolt | 192 | PC CL-09 |
| engine: towers 2 | 567-769 _tick_towers/_steady/_released/_tick_swipes/_slap_towers/on_splat/_swipe_target/swipe | 203 | PC CL-10 |
| engine: prompts | 1387-1453 _st_of/prompt_for/_client_tray_near/_client_tower_near | 67 | PC CL-11 |
| labs | 1933-2590 | ~660 | CL-12..16 |

**Shared pieces used:**
- S-FW: Players, PNameOf, TeamIds, ResetProp, HomeDir, Setting
- S-BLD: station, belts (surface velocity), boards
- S-PROP: ingredient props, trays, splat
- S-TAPE: tower joints
- S-AIM: throw arc and place ghost (cookout_hands)
- S-UI-HUD: hud, lines
- S-UI-RES: results
- S-UI-PRE: pre-match screen
- S-AUD: stock events via fx
- S-FX: poof, steam, fire, boom, splat
- S-LAB-SETTINGS, S-LAB-ROUND

**Scene and props:**
- Static build: build_static 177-211, `_station` 212-247 per team (window collider 223, awning, crowd character models 225-227, conveyor 229-230), `_grill` 248-261.
- Entities: ingredients via `spawn_ing` 325 (primitive parts from `_ing_data` 291-324; patty stages swapped at `_swap_patty` 1124), trays via `spawn_tray` 334-349, order-board props 1336-1344, lab players 1234.
- Client: prompts only (1391-1453). The boards are props, and the hud comes from `hud()` 1358.

**Mode messages:** none (0 `@rpc`). The state goes through props, hud() and announce.

**Labs** (PlayMode class `CookoutLineLabTests`; server_start 1209-1222, _lab_bots 1223-1237, dispatch `_lab_tick` 1990-2010, helpers 1933-1989):
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| cookout_judge | _lab_tower 1943-1959; 2015-2022 | 2023-2033 | a snapped tower reads bun_b,patty,cheese,bun_t, is locked (nograb), and judge_kinds scores perfect, plain, reversed, raw, burnt, no top bun, extra, empty and swapped buns correctly (the judge_kinds part is also covered by CL-02's golden) |
| cookout_grill | 2148-2184 (_patty_near 2194, _count_grill 2202) | 2185-2189 | swapping the patty keeps `from`, a burnt patty is a puck, a held patty stays raw |
| cookout_window | 2037-2057 + steps a-e 2058-2140 | 2058, 2076-2079, 2088, 2119-2120, 2137-2144 | carried/stolen/thrown trays score at the right window; thefts and alley-oops are credited; an empty tray gives nothing; a reject sends the tray back |
| cookout_topple | 2214-2255 (_move_tower 1960) | 2256, 2278, 2288, 2304 | a carry and a set-down keep 6 layers; a slap topples; a drop topples everything |
| cookout_hands | 2394-2408 (_pin 2386, _look_at 2390) | 2409, 2417, 2426-2428, 2445, 2464, 2504 | grab-mode carry keeps the layers, placing on a table works, the ghost stacks, the patty lands on the grill, a thrown tray scores |
| cookout_bots | 2321-2341 | 2342-2344 | each bot team serves a burger |
| cookout_crowd | 2351-2372 (CROWD_T 2348) | 2373-2378 | ingredient cap respected, mode tick under budget, a burger served |
| cookout_rules | 2513-2525 | 2526-2588 | teams even, boards per team, slap topple rule, burnt patty life, card points |
| cookout_line_settings | S-LAB-SETTINGS | | |

**Assets:**
- Models: food/burger, food/bottle-ketchup, food/soda-can, furniture/table, furniture/trashcan, holiday/lantern, holiday/lights-colored, plus characters/character-* crowd figures (203-257). All become placeholder primitives; the crowd figures are capsules.
- Ingredients, trays and boards are already primitives.
- Sounds: stock fx/Audio events (poof, impact_light, jingle, click, splat, steam, fire, boom; tape sound from S-TAPE). No .ogg files to import.

**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-CL-01 **DONE** | exporter + golden for groups A-E (fakes: tray and ingredient objects with meta, the stacks dict, belts as lists, tape recorded; fixed rand) | `tools/port_export/cookout_line.gd`, `port/golden/cookout_line/{consts,orders,judge,sessions,bots}.json`, `port/core/Modes/CookoutLine/CookTypes.cs` + stubs, `port/tests/Modes/CookoutLine/CookRules{A,B,C}Tests.cs`, `CookBotsTests.cs` | goldens generate; stubs compile | none | M | VM |
| P4-CL-02 **DONE** | group A (~240) | `port/core/Modes/CookoutLine/CookRules.A.cs` | `Modes.CookoutLine.CookRulesATests` (judge, orders) | CL-01 | S | VM |
| P4-CL-03 **DONE** | group B (~225) | `CookRules.B.cs` | `CookRulesBTests` (serve/round sessions) | CL-02 | S | VM |
| P4-CL-04 **DONE** | group C (~255) | `CookRules.C.cs` | `CookRulesCTests` (belt/grill sessions) | CL-03 | S | VM |
| P4-CL-05 **CARDED** (golden + stub, gate fails until ported; bot_input / _fetch not covered) | group D (~270) | `CookBots.A.cs` | `CookBotsTests.Nav` | CL-02, Core Bots | S (at the limit; split at 1817 if needed) | VM |
| P4-CL-06 | group E 1609-1816 | `CookBots.B.cs` | `CookBotsTests.Think` | CL-05 | S | VM |
| P4-CL-07 | 160-261, META 24-50 | `Modes/CookoutLine/CookoutLineMode.cs` | compiles; `CookoutLineLabTests.Settings` | S-BLD (belt surface velocity), S-LAB-SETTINGS | S | PC |
| P4-CL-08 | 280-284, 325-374, 1209-1237, 1336-1344 + delegating hooks to Core | `CookoutLineMode.Server.cs` | cookout_judge (CL-12) | CL-07, CL-02..04, S-PROP | S | PC |
| P4-CL-09 | 375-566 | `CookoutLineMode.Towers.cs` | cookout_judge snap items, cookout_topple slap item | CL-08, S-TAPE | M | PC |
| P4-CL-10 | 567-769 | `CookoutLineMode.Carry.cs` | cookout_topple, cookout_hands | CL-09, S-TAPE, S-AIM | M | PC |
| P4-CL-11 | 1387-1453 | `CookoutLineMode.Client.cs` | manual | CL-08, S-UI-HUD | S | PC |
| P4-CL-12 | labs cookout_judge, cookout_grill | `Tests/PlayMode/CookoutLineLabTests.cs` | the asserts above | CL-09 | S | PC |
| P4-CL-13 | lab cookout_window | same class | the asserts above | CL-10 | S | PC |
| P4-CL-14 | lab cookout_topple, cookout_hands | same class | the asserts above | CL-10 | S | PC |
| P4-CL-15 | labs cookout_bots, cookout_crowd | same class | the asserts above | CL-05, CL-06 | S | PC |
| P4-CL-16 | lab cookout_rules | same class | the asserts above | CL-12 | S | PC |

Done notes (P4-CL-01..04, 2026-12-09): groups A-C are ported in ONE class, not CookRules.A-C: `port/core/Modes/CookoutLine/CookRules.cs` + `CookTypes.cs`, gate `Modes.CookoutLine.CookRulesTests` 7/7 (golden area `cookout_line`: consts, geom, judge, orders, serve, kitchen (belts/grill/cleanup), trays (trays/windows); exporter `tools/port_export/cookout_line.gd`). Also ported from group D: _seg_hits, _inside, _fit_order without a bot. Not ported from A-C: _ing_data parts, hud, extra_results, round_tick wiring. P4-CL-05 is carded in part: golden `cookout_line/bots_nav` (400 _nav, 200 _aim_at, 12 seeded _walk runs x 90 calls with the brain's pos/pos_t/side_t/side_dir, 200 _grill_spot + _nearest_ing), stub `CookBots` (Nav, AimAt, Walk, GrillSpot, NearestIng: NotImplementedException) + `CookBotBrain`, gate `Modes.CookoutLine.CookBotsTests.Nav`; plus golden `cookout_line/bots_crew` (150 random teams / trays / bot brains / orders / ingredients: _bot_tray, _crew, _crew_any, _crew_role, _crew_size, _fit_order with a bot), stubs `CookBots.BotTray/Crew/CrewAny/CrewRole/CrewSize/FitOrderBot`, gate `CookBotsTests.Crew` (CkState gained Bm / TrayOrder / TrayStarve, CkBody.Pos). Still to card: _fetch and bot_input (they need the grab fakes) and _bot_think (CL-06).

Risks: tower behaviour depends on Jolt joints and the steady-hands forces at 621-681, so expect to retune
JOLT_TOPPLE, TRAY_JOLT and LEAN_* for PhysX. Those are the M PC cards (CL-09/10). The belt depends on surface velocity
on a static collider, which PhysX lacks: it needs a kinematic belt script (S-BLD). The global randf/shuffle at
515-517, 780-791, 1035-1040, 1071, 1156 and 1261 must go through a Core Rng passed in.

---

### Critter Court (`games/critter_court/game.gd`, 4,422 lines + animals.gd 323 + cc_ui.gd 118 + procgen.gd 412, base round_mode.gd) - code CC
**Unity class:** `Modes/CritterCourt/CritterCourtMode.cs` (asmdef `SmuckoDome.Modes.CritterCourt`). **Order note:** it is #28 in the phase-4 order, after
Sentai and Big Rick. It adds the first rocket projectile on its own server tick (with a client prediction ray), animal
body swaps (a shape and look change on a live player) and a second play area (the Pen) with per-team ladders.
**Core rules:** EXISTS: `port/core/CritterCourt/CcTypes.cs`, `CritterCourtProcgen.A.cs`, `.B.cs` (procgen.gd,
golden `critter_court`, `port/tests/CritterCourt/CritterCourtProcgenTests.cs`). DONE 2026-12-10 (VM cards CC-01..12, 23):
every rules group A1-B6 in `port/core/Modes/CritterCourt/CourtRules*.cs` + `CourtTypes.cs` + `CcAnimals.cs` (see the done
notes under the card table). Left for the PC: E1-E4 and the labs (CC-13..22, 24).
**Shared pieces used:** S-FW (Players, TeamIds, Setting, unstuck), S-BLD (court, hedges, pen), S-UI-HUD (lines,
timer), S-UI-RES (award lines), S-UI-PRE (card/how), S-UI-MODE (cc_ui ammo/animal widget, reticle), S-PROP (cover,
balls, Pete, cows), S-AIM (rocket aim/reticle), S-FX (booms, confetti, clouds), S-AUD (events), S-NET (14 rpcs),
S-VOICE (voice_fx animal pitch), S-LAB-SETTINGS, S-SMOKE (cc_seed_net).

**Split map (game.gd unless noted):**
| Group | Functions (lines) | ~Lines | Where |
| --- | --- | --- | --- |
| A1 consts + court | consts 92-190, size_of/court_cz/side/_size_for 271-290, tube_point 461-464, _team_goal 480-490, spawn_data/spawn_point/round_spawn/home_dir 545-587 (not on_player_spawned 554-562), _fresh_state/_ensure 588-603, humans_of/_check_win/timeout_winners 791-830, _pen_r/_pen_warn 1850-1870, _drop_point 1319-1323, _ladder_point 1732-1736, pname_of 2120-2126, round_lines/hud 2138-2157 | 245 | Core CC-02 |
| A2 rockets (fire side) | _refill_q/_give_rocket 930-948, _tick_golds 949-973, aim_dir 976-1004, lob_dir 1006-1019, _muzzle/_cands/_fire/launch 1020-1057, _axis/_seg_seg_dist/_hit_body 1130-1158 | 160 | Core CC-03 |
| A3 rockets (hit side) | _tick_rockets 1058-1128 (ray at 1110 -> world callback), _catch 1159-1173, explode 1175-1211, _shove_splash 1212-1240, _turn 1242-1269, _roll 1271-1293, _animal_pool/_stats_of 1295-1305 | 225 | Core CC-04 |
| A4 round flow | _next_round 621-628, setup_round 629-670, round_tick 734-761, end_round 768-790, _filter_inputs 834-868, _tick_players 869-928, _to_pen 1307-1318, state halves of _make_animal/_make_human 1325-1357 | 245 | Core CC-05 |
| B1 animal kit | animals.gd:1-69 (KINDS, stats, label), _animal_move 1365-1388, _animal_buttons 1389-1396, _grounded 1397-1402 (ray -> callback), _attacks_allowed/_home_pull 1608-1620, _fighters.._near 1622-1695 | 210 | Core CC-07 |
| B2 animal tick | _tick_animal 1404-1607 | 204 | Core CC-08 |
| B3 shove/out/back | _shove 1698-1731, _fell_in_mud 1737-1756, _ringout 1758-1783, _comeback 1784-1796, _fire_back 1798-1823, _tick_landing 1824-1832, _give_ball/_drop_ball/_tick_balls 1951-2009 | 190 | Core CC-09 |
| B4 pen + Pete | _tick_pen 1871-1950, _tick_pete 2012-2035, _spawn_pete (state) 2036-2050, _drive_pete 2051-2097, on_player_fell 2098-2107 | 200 | Core CC-10 |
| B5 events + results | _event_reset/_tick_event/_jet_origin/_jet_angle 4024-4093, _tick_cows 4123-4144, voice_fx 2112-2118, _feed/_announce_feed 2127-2136, extra_results 2158-2179, _pack/_unpack 2844-2868, _sync 2869-2899 (state dict only), unstuck_point/allowed 4184-4199 | 230 | Core CC-11 |
| B6 bots | bot_input 2724-2737, _court_bot 2738-2840, _pen_bot 3174-3288 | 232 | Core CC-12 |
| E1 static | META 52-79, _init 259-270, build_static 291-328, _c_seed/_set_seed/level_key/on_spectator_joined/court_name/tab_card 330-365, _build_hedges 366-388, _build_pen 389-459, _apply_size 465-476 | 210 | PC CC-13 |
| E2 server wiring | _balance/_filler_on/_add_bot/_remove_bot 491-543, on_player_spawned 554-562, server_start 609-620, _lay_cover/_lay_generated 671-709, server_tick 710-733, bodies of _make_animal/_make_human/_shape_node 1325-1364, Pete/ball/cow spawns 1951-1962, 2036-2050, 4094-4122, _tell/_fx_all/Audio_at_all 2180-2207 | 260 | PC CC-14 |
| E3 client rockets/court | _c_state/_c_rocket/_predict/_ring_mesh/_c_boom/_drop_fly/_confetti/_c_turn/_tick_spins 2214-2414, _build_client_fx/_update_pen_goal/_process/_update_golds 2415-2536 | 320 | PC CC-15, CC-16 |
| E4 client people | _st_of/_make_launcher/_make_cone/_update_pen_visual/_me/_update_reticle/_aim_camera/round_n_client/_ammo_alert 2537-2715, _hides_body/_update_people/_make_ticket/_make_status 2901-3013, _c_carrier.._tick_webs_cl 3016-3135, prompt_for/_round_incoming 3137-3173, _update_event_cl 4151-4182, animals.gd 70-323 (parts/_mesh/build/prop_parts/animate), cc_ui.gd 1-118 | 830 | PC CC-16..CC-18 |
| Labs | 3289-4003, 4204-4422 | 950 | CC-19..CC-24 |

**Scene and props:** build_static 291-328 builds the court for the voted size (SIZES 92-96) with hedges (366-388)
and the raised Pen with mud, ring, tubes and ladders (389-459). Spawned entities: cover props `"prop"` at 688/692 (classic) and 706 (generated,
`{"cc": ...}` from CcGen), the ball prop 1953, Pete prop 2042, cows 4099 (`_cow_parts` 4105-4122) and filler
players 528. Client only: the launcher on each human (2541), the catch cone (2574), the pen edge/arrow/warn ring
(2415-2442, 2594-2648), animal looks (animals.gd build 250-286), tickets/status labels (2985-3013), rocket meshes
and the prediction ring (2238-2321), clouds/webs/waves (3041-3135) and the event jets (4151-4182).
**Mode messages:** `_c_seed` 330 -> CcSeedMsg; `_c_tell` 2189 -> CcTellMsg; `_c_sound` 2209 -> use S-AUD 3D sfx
(no own msg); `_c_state` 2214 -> CcStateMsg (unreliable_ordered, packed by `_pack`); `_c_rocket` 2238 -> CcRocketMsg;
`_c_boom` 2324 -> CcBoomMsg; `_c_turn` 2366 -> CcTurnMsg; `_c_carrier` 3016 -> CcCarrierMsg; `_c_cloud` 3041 ->
CcCloudMsg; `_c_web` 3067 / `_c_web_end` 3081 -> CcWebMsg (start/end flag); `_c_wave` 3103 -> CcWaveMsg; `_c_launch`
3115 -> CcLaunchMsg; `_lab_seed_rep` 4398 (any_peer, lab only) -> CcSeedReportMsg.
**Labs:**
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| critter_rocket | solo lab 605-610; _lab_rocket_tick 3293-3305 spawns Mate/Mate2/Enemy, _lab_reset 3449-3465 | _lab_finish_rocket 3466-3488 | a direct hit transforms; a splash shoves 3-6 m and does not transform; a rocket jump goes >= 3.5 m; a teammate's rocket is safe; a timed catch turns the shooter (+1 rocket), an early one explodes on the catcher; the human shield works; no splash across the net |
| critter_pen | 3533-3546 (960 mate, 961/962 enemies), _lab_animal 3852-3866 | 3648-3656 (15 keys) | comeback once per round onto its own half, landing protection, cone hit, denial rules, a teammate gives no comeback, a late fall gives no credit, Pete only after ALONE_T and then he leaves |
| critter_reload | 3666-3673 | 3725-3736 | first refill at REFILL_T, full at REFILL_T*MAG, max MAG, behind-team refill at REFILL_T/BEHIND_K, how-card text matches MAG/REFILL_T |
| critter_ui | 3742-3757 | steps through 3835-3849 (`fails` list) | snail banner, edge glow, arrow on the nearest ENEMY animal or Pete, human widgets (pips = rockets, no arrow), a dead-even buzzer -> NEXT HIT WINS decided by the next animal |
| critter_balance | 3873-3890 (env CC_BAL_ONLY, BAL_FIGHTS/BAL_MAX 3873-3874) | _lab_balance_report 3978-4003 | every animal's pen win rate is 50% +/- max(12%, 3 sigma); median fight 6-15 s; no fight over BAL_MAX |
| critter_match / _2 / _3 / _16 | _team_goal 480-489 + _balance 491-512 (bots per team 2/6/3/8) | _lab_match_tick 3498-3530 (MATCH_MIN_ROUND etc. 3493-3495) | round lengths 40-75 s (30-75 small), the roulette never repeats a player's last animal, 6v6 has >= 1 comeback and >= 1 catch |
| cc_procgen | 614-618 | _lab_procgen 4204-4320 (fails 4306-4318) | procgen.gd SIZES/constants == game.gd, 200 seeds valid and deterministic, <= 2% fallback, >= 90% distinct, seed 0 = classic |
| cc_seed_net | _lab_seed_tick 4328-4360 (host + --join + late joiner); client _seed_client_tick 4404-4422 | 4362-4394 | the clients' seed/round/size/cover hash/prop positions match the host's, and the Tab chip names the court |
| critter_court_settings | scripts/modes/round_settings_lab.gd | (shared) | S-LAB-SETTINGS |
**Assets:** models `survival/box`, `nature/plant_bush`, `nature/log_stack` (cover kinds, game.gd ~688-706 via CcGen
kinds) become box/cylinder primitives. The animals are already primitives (animals.gd parts 70-217) and port as-is.
Sounds are stock events only (`boom`, `splat`, `poof`, `impact_heavy`, `steam`, `kart_boost`, `jingle`, `grab`, `click`),
so nothing new to import (S-AUD bank). Texture: `level.png` (vote thumbnail) only.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-CC-01 **DONE** | exporter A: groups A1-A4 (game.gd 92-190, 271-290, 461-464, 480-603, 621-670, 734-948, 949-1357 subset, 1850-1870, 2120-2157) | `tools/port_export/cc_rules.gd` (area `cc_rules`: consts, geo, spawn, golds, aim, fire, rockets (scripted ray table), catch/explode/turn/roll, round sessions) + golden | export runs; golden checked in | _cut.gd, procgen golden | M | VM (Claude) |
| P4-CC-02 **DONE** | A1 (see map) | `port/core/Modes/CritterCourt/CcRules.Court.cs` + `CcRuleTypes.cs` (as built: `CourtRules.Court.cs` + `CourtTypes.cs`, class `CourtRules`) (consts, CcPlayerState from _fresh_state) | `Modes.CritterCourt.CcRulesATests` (areas consts/geo/spawn/hud) | CC-01, CcTypes | S | VM |
| P4-CC-03 **DONE** | A2 | `CcRules.Fire.cs` (as built: `CourtRules.Fire.cs`) | `CcRulesATests` (aim/fire/golds) | CC-02 | S | VM |
| P4-CC-04 **DONE** | A3 (+ `ICcWorld.Ray`) | `CcRules.Rockets.cs` (as built: `CourtRules.Rockets.cs` + `CcAnimals.cs` data) | `CcRulesATests` (rockets/explode/turn/roll) | CC-03 | S | VM |
| P4-CC-05 **DONE** | A4 | `CcRules.Round.cs` (as built: `CourtRules.Round.cs`; built last, after B: round_tick runs every group) | `CcRulesATests` (round sessions: 12 seeded rounds) | CC-04 | S | VM |
| P4-CC-06 **DONE** | exporter B: groups B1-B6 (+ animals.gd 1-69) | `tools/port_export/cc_animals.gd` (area `cc_animals`: animal kit, tick per kind, shove/ringout/comeback, balls, pen shrink, Pete, events, pack/unpack, bots with seeded rng) + golden | export runs | CC-01 | M | VM (Claude) |
| P4-CC-07 **DONE** | B1 | `CcRules.Animals.cs` (+ `CcAnimals.cs` stats table) (as built: `CourtRules.Animals.cs`) | `CcRulesBTests` (kit/move/near) | CC-06, CC-02 | S | VM |
| P4-CC-08 **DONE** | B2 | `CcRules.AnimalTick.cs` (as built: `CourtRules.AnimalTick.cs`) | `CcRulesBTests` (tick per kind: 9 kinds x scripted inputs) | CC-07 | S | VM |
| P4-CC-09 **DONE** | B3 | `CcRules.Shove.cs` (as built: `CourtRules.Shove.cs`, + the state halves of `_to_pen`/`_make_animal`/`_make_human`, Respawn, ResetProp; built before CC-08, which calls it) | `CcRulesBTests` (shove/ringout/comeback/balls) | CC-08 | S | VM |
| P4-CC-10 **DONE** | B4 | `CcRules.Pen.cs` (as built: `CourtRules.Pen.cs`) | `CcRulesBTests` (pen/pete sessions) | CC-09 | S | VM |
| P4-CC-11 **DONE** | B5 | `CcRules.Events.cs` (as built: `CourtRules.Events.cs` + CcSync, CcRosterView) | `CcRulesBTests` (events/results/pack) | CC-10 | S | VM |
| P4-CC-12 **DONE** | B6 | `CcRules.Bots.cs` (as built: `CourtRules.Bots.cs`) | `CcRulesBTests` (bots: seeded) | CC-11 | S | VM |
| P4-CC-13 | E1 | `Modes/CritterCourt/CritterCourtMode.cs` (META, Configure, BuildStatic, seed, Tab card) | compiles; `CritterCourtLabTests.Static` (court + pen built for sizes 0-2) | S-FW, S-BLD, S-UI-PRE, CC-02 | S | PC |
| P4-CC-14 | E2 + 14 rpcs | `CritterCourtMode.Server.cs` + `CcMessages.cs` (S-NET) | `CritterCourtLabTests.Spawns` (bots fill, cover laid) | CC-05, CC-12, CC-13, S-PROP, S-NET, S-VOICE | M | PC |
| P4-CC-15 | 2214-2414 (client rockets, booms, turn spins) | `CritterCourtMode.ClientRockets.cs` | via critter_rocket | CC-14, S-FX, S-AIM, S-AUD | M | PC |
| P4-CC-16 | 2415-2715 (pen goal, golds, launcher, cone, pen visual, reticle, aim camera) | `CritterCourtMode.ClientCourt.cs` | via critter_ui | CC-15, S-AIM | M | PC |
| P4-CC-17 | animals.gd 70-323 + 2901-3013 (people/tickets/status) | `Modes/CritterCourt/CcAnimalLooks.cs` | via critter_ui | CC-14 | M | PC |
| P4-CC-18 | cc_ui.gd 1-118, 3016-3173, 4151-4182 | `CcUi.cs` (S-UI-MODE panel) + `CritterCourtMode.ClientFx.cs` | via critter_ui | CC-16, S-UI-MODE | M | PC |
| P4-CC-19 | lab critter_rocket 3289-3490 | `Tests/PlayMode/CritterCourtLabTests.cs` (Rocket) | ports _lab_finish_rocket 8 checks | CC-15 | M | PC |
| P4-CC-20 | labs critter_pen 3533-3662, critter_reload 3666-3737 | `CritterCourtLabTests` (Pen, Reload) | ports 3648-3656, 3725-3736 | CC-19 | M | PC |
| P4-CC-21 | lab critter_ui 3742-3866 | `CritterCourtLabTests` (Ui) | ports the 3835-3849 fails list | CC-18, CC-19 | M | PC |
| P4-CC-22 | labs critter_balance 3873-4003, critter_match/_2/_3/_16 3492-3531 | `CritterCourtLabTests` (Balance, Match x4) | balance report + match fails | CC-19, S-LAB-ROUND | M | PC |
| P4-CC-23 **DONE** | lab cc_procgen 4204-4320 | `port/tests/CritterCourt/CritterCourtProcgenSweepTests.cs` (200 seeds, determinism, fallback/distinct rates, classic at seed 0; constants equal to CcRules) | dotnet test | CC-02, existing procgen | S | VM |
| P4-CC-24 | lab cc_seed_net 4324-4422, critter_court_settings | S-SMOKE scenario `--mode=critter_court --lab=cc_seed_net` + S-LAB-SETTINGS row | smoke: client hashes == host | CC-14, S-SMOKE | S | PC |
Notes: _tick_animal (CC-08) is 204 lines of nine animal kinds, so the exporter must drive each kind on its own
(kinds from animals.gd KINDS). The rocket ray (1110) and _grounded (1400) are the only physics queries in the rules.
_predict (2284) is client-only and uses a Unity ray. _make_animal changes the collision shape (1358-1364): engine only,
because Core keeps only `form/kind`.

Done notes (P4-CC-01..12, 23; 2026-12-10, VM): the earlier pure-core port was extended, not redone: one partial static class
`CourtRules` (namespace `SmuckoDome.Core.Modes.CritterCourt`) in `CourtRules.cs` (consts, geometry, aim, pack, Pen ring,
teams), `.Court.cs` (A1), `.Fire.cs` (A2), `.Rockets.cs` (A3), `.Round.cs` (A4), `.Animals.cs` (B1), `.AnimalTick.cs`
(B2), `.Shove.cs` (B3 + the state halves of _to_pen/_make_animal/_make_human, Respawn, ResetProp), `.Pen.cs` (B4),
`.Events.cs` (B5 + `CcSync`, `CcRosterView`), `.Bots.cs` (B6); data in `CcAnimals.cs` (KINDS, STATS, PETE, VOICES); types
in `CourtTypes.cs` (the names `CcRules.*`/`CcRuleTypes.cs` in the table became these). Build order followed the code's
calls, not the table: 01, 02, 23, 03, 04, 06, 07, 09, 08, 10, 11, 12, 05 (_tick_animal calls B3; round_tick calls all).
Golden: areas `cc_rules` (court, fire_geom, fire, rockets, rounds) and `cc_animals` (kit, tick, shove, pen, events, bots),
exporters `tools/port_export/cc_rules.gd` + `cc_animals.gd` over the shared `_cc_src.gd` (one script cut from game.gd +
mode.gd, fake bodies/props/game/Net, a driver physics between ticks, and a recorder that keeps only what changed: world
rows in, snapshot/bsnap diffs and engine calls out; tests replay through `port/tests/Modes/CritterCourt/CcSession.cs`).
Gates: `CcRulesATests` 5/5 (Court, FireGeom, Fire, Rockets, Rounds), `CcRulesBTests` 6/6 (Kit, Tick, Shove, Pen, Events,
Bots), `CritterCourtProcgenSweepTests` 4/4, all Tol.Exact.
How the Unity side drives it: one `CcCtx(state, roster, events, world, GodotGlobalRandom)` per match. The engine owns body
and prop transforms: before each server tick it writes `CcBody` Pos/Vel/Aim/AimFlat/Facing/Knocked/Grounded (the
_grounded ray)/Grab/Up/RotY/Vehicle and `CcProp` Pos/Vel/RotY, sets `CcState.Inputs[pid]` from the network, advances
`Clock`/`RoundLeft`, calls `RoundTick(c, dt)` (or `FilterInputs(c, true)` outside play), then applies what changed (Vel,
AngVel, Mass, CollisionMask, AnimalShape (the capsule swap), axis locks, FeelOff, Inputs[pid] as the filtered input) and
runs `c.Ev.Calls` in order: fx (rpc + local visual; "_c_state" carries a `CcSync`), say, end, respawn, knock, release, imp,
pimp, pimp_at, force, despawn, reset_prop, gfx, lay_cover. `ICcWorld.Ray` is the rocket ray (mask 1, shooter excluded);
`ICcWorld.Spawn("ball"|"pete"|"cow", at, yaw)` returns the eid (the rules add the `CcProp`). Also public: `SetupRound`,
`EndRound`, `TimeoutWinners`, `BotInput`, `SpawnData`, `Hud`, `ExtraResults(c, ModeScoring, courtName)`, `Sync`,
`VoiceFx`, `UnstuckPoint`/`UnstuckAllowed`, `OnPlayerFell`, `Launch`, `Explode`, `Turn`, `ToPen`, `PenR`/`PenWarn`.

---

### Big Rick (`games/big_rick/game.gd`, 3,814 lines + rick.gd 307 + boss_bar.gd 93 + 11 .ogg, base round_mode.gd) - code BR
**Unity class:** `Modes/BigRick/BigRickMode.cs` (asmdef `SmuckoDome.Modes.BigRick`). **Order note:** it is #27, after Sentai.
It adds the first co-op boss (a non-entity rig that is built on every peer and driven by the server through one
invisible frozen "rent" prop, game.gd:14-19, 478), held-button kegs (the first `on_hold` user of S-BTN) and per-mode
.ogg voice files.
**Core rules:** DONE (P4-BR-01..13, 2026-12-10): `port/core/Modes/BigRick/` holds every server rule of game.gd 398-3814
except the labs, the client and the engine wiring. The card table's Br* names map onto the earlier port's Rick* files
(extended, not duplicated): BrTypes.cs = RickTypes.cs (+ RickRig.cs, the pose -> socket table), BrRules.Course/Food/
Crew.cs = RickRules.Course/Food/Crew.cs, BrRick.Ai/Attacks/AttacksM4.cs = RickRules.Ai/Attacks/AttacksM4.cs,
BrRules.Snacks/Kegs/Finale/Bots.cs = RickRules.Snacks/Kegs/Finale/Bots.cs, BrAim.cs = RickAim.cs; RickRules.cs keeps
the earlier port (consts, statics, HP, supply, downs, the pick). Every phase-4 call takes a `RickWorld` (state,
roster, the global RNG, the engine-call log `Ev.Calls`, the eid allocator); `RickCallKind` lists what the engine
does with each call. Golden: `big_rick` (exporter A) and `big_rick_boss` (exporter B), both built on
`tools/port_export/_big_rick_base.gd` (one composite of the real functions + fakes, and a shared op/dump session
format the C# `port/tests/Modes/BigRick/BrSession.cs` replays). Tests: `Modes.BigRick.RickRulesTests` (7),
`BrRulesATests` (4), `BrRulesBTests` (7), all bit-exact. Rick's body is the fake rick: `RickRig` = the PC recording
(tools/port_export/big_rick_poses.json, moved out of port/golden because the area rewrites its folder) using the
MEAN socket of each held pose (game.gd samples mouth_pos() every tick a pose plays; "settled" is one phase of the
drunk sway, up to 0.2 m off sideways), turned by the drawn yaw (RickState.RigYaw/RigPose, written by PushRick, so a
round tick reads last tick's yaw and pose as Godot does). Moved between cards: _start_laugh and _tell_more live in
RickRules.Ai.cs (B1 needs them), _in_decal came with BR-09 (the flop uses it), round_tick is in BR-03 but its golden
check is BR-13's whole-match bots case. Engine side (PC): the labs' hooks and scripted bot inputs (_lt_in), the rent
prop, status/decal/voice messages, physics (forces, knock, respawn are calls), --br-* debug flags. **Key risk:** the server reads the mouth off Rick's skeleton
(`mouth_pos` 471-476 -> rick.gd `mouth_world` 281-286, bones). Core takes a pose -> mouth/head/hand offset table instead.
That table is recorded once from the real rig by the exporter's engine-side helper (the boss_mouth_reach lab already
sweeps poses at 2297-2305). rick.gd `pose_mouth` 213-217 is pure.
**Shared pieces used:** S-FW (Players, unstuck, VoiceFx), S-BLD (deck, grill, tables, kegs, tramp, pool), S-PROP
(food, hoses, cake: furniture/throw), S-BTN (keg PUMP buttons 368, on_hold 3117), S-AIM (food throw wind-up),
S-UI-HUD, S-UI-MODE (boss_bar.gd), S-UI-RES, S-UI-PRE, S-FX (decals, stars, splashes), S-AUD (events + own .ogg),
S-VOICE (voice_fx 669, _voice_range 682), S-NET, S-LAB-SETTINGS, S-LAB-ROUND.

**Split map (game.gd unless noted):**
| Group | Functions (lines) | ~Lines | Where |
| --- | --- | --- | --- |
| A0 consts/state | consts + vars 49-262, rick.gd 20-89 (POSES, POSE_NAMES), pose_id/pose_name/pose_mouth rick.gd 205-217 | 300 (data) | Core BR-02 |
| A1 course/HP | _player/_in_play/_crew_n/_flat/_flat3/_seg_dist 398-428, _course_i/_wide/_mouth_r 459-470, _match_decided/timeout_winners/_round_result_text/round_spawn/spawn_point 532-555, setup_round 556-619, round_tick 620-654, pname_of 702-708, _hp_for/_rescale_hp/_resize_hp/recompute_target/bench_spot/_win 713-765, _food_cap 1147-1150, _cake_needed 3560-3564, _cake_status 3592-3598, _sumf/_sum 3747-3760, _spawns_ok 3701-3714 | 245 | Core BR-03 |
| A2 food/damage | _aggro_add/_pick_target/_push_rick 1096-1132, _spawn_food (data) 1133-1146, _cap_food/_drop_food/_stock_table/_grill_flip/_tick_supply/_tick_food 1152-1267, _hits_friend/_near_body/_airborne/_assist/_flip_bonk/_eat/_boop/_damage 1268-1372 | 275 | Core BR-04 |
| A3 crew/results | down_player/_tick_downs/_back_up/on_slap 1035-1095, _tick_players/on_player_fell/on_prop_fell 1373-1412, _bar/hud/results_text/extra_results 1413-1478, voice_fx/_voice_range 669-696 | 200 | Core BR-05 |
| B1 Rick AI | _tick_idle/_set_pose/_tick_rick/_tick_state/_to_idle/_set_state/_face/_idle/_choose_attack/_attack_options/_tell_len/_start/_tell 767-939, _idle_move/_walk_to 2701-2733, _attack_options_more 2734-2746, _attack_options_m4 3416-3427 | 230 | Core BR-07 |
| B2 attacks 1-2 | _hit/_hittable/_in_wedge/_grill_cover/_hit_player/_maybe_laugh/_start_laugh 940-1034, _start_more/_tell_more/_hit_more/_stomp_at 2747-2828 | 177 | Core BR-08 |
| B3 attacks m4 | _start_m4/_hit_m4/_tick_state_m4/_walk_free/_splashdown/_wave_tick 3428-3559, _burp_blast 3655-3678 | 155 | Core BR-09 |
| B4 snacks | _grab_player/_freeze (flags)/_tick_lift/_drop_held/_swallow/_tick_chew/_spit/_tick_spat/_check_snacks 2829-3003 | 175 | Core BR-10 |
| B5 kegs | hose state of _spawn_hoses/_despawn_hoses 3004-3026, _hose_home.._chug_wanted 3027-3050, _tick_kegs 3051-3110, on_button/on_hold/button_enabled/button_lit/led_text 3113-3154, _take_hose/_drop_hose/_place_hose/_spray/_tip_over/_tick_tipped/_tick_face_slaps/_tick_chug/_end_chug 3155-3271 | 265 | Core BR-11 |
| B6 finale + aim maths | _start_finale/_spawn_cake (data)/_tick_finale/_tick_finale_walk 3565-3653, _in_decal 2088-2100, _human_aims/_fly/_closest 2143-2178, _height_at 2400-2413 | 160 | Core BR-12 |
| B7 bots | bot_input 1897-2011, _bot_pump/_cake_crew/_bot_job 2014-2087, _go/_bot_throw 2101-2140 | 235 | Core BR-13 |
| E1 static | META 21-48, _init 263-273, build_static/_build_* 274-397 | 165 | PC BR-14 |
| E2 rig | rick.gd 1-307 | 307 | PC BR-15 |
| E3 server wiring | _fx_all/_sound/_voice 429-458, server_start/_arg/_lab_bots/_next_round 477-531, server_tick 655-668, rent prop pose/yaw (_set_pose 784-790 writes flags), food/hose/cake prop spawns 1133-1146, 3004-3026, 3579-3590, _send_status 1485-1495, _clear_decals/_shake 3272-3280, prompt_for 1850-1893, _debug_start/_debug_tick 3767-3806, unstuck_allowed 3808-3814 | 250 | PC BR-16 |
| E4 client | _c_* 1497-1579, _process/_client_fx/_follow_rick 1580-1676, _draw_decals/_dec_mat/_mesh_for/_draw_stars/_disc 1679-1828, _held_food/_cake_node/_food_names 1829-1849, boss_bar.gd 1-93 | 450 | PC BR-17, BR-18 |
| Labs | 2181-2699, 3284-3415, 3681-3746 | 900 | BR-19..BR-23 |

**Scene and props:** build_static 274-306 (+ _build_deck 307, _build_grill 325, _build_table 344, _build_keg 355
with PUMP world buttons 368, _build_tramp 377, _build_pool 386). Rick himself is a Node3D built on every peer (rick.gd
build 90-128). Entities: the rent prop 478 (invisible, frozen; position + yaw + pose id in flags), food props 1140
(`"model": "food/..."`, TABLE_FOOD/GRILL_FOOD), hoses 3009, the cake 3583 and lab/debug bots 513, 2507, 3774. Client only:
ground decals (1679-1797), stars (1799), camera hop/shake (1555-1568), Rick jiggle (1575) and boss_bar.gd.
**Mode messages:** `_c_status` 1497 -> BrStatusMsg (unreliable_ordered, only on change); `_c_decal` 1512 ->
BrDecalMsg (reliable); `_c_sound` 1517 -> S-AUD 3D sfx; `_c_sfx` 1528 -> BrVoiceMsg (own .ogg name + pitch + stock
fallback); `_c_hop` 1555 / `_c_shake` 1562 / `_c_jiggle` 1575 -> BrCamFxMsg (kind + amount + at); `_c_clear` 1570 ->
BrClearDecalsMsg.
**Labs:**
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| boss_mouth | server_start 480 (attacks off), setup_round 561-569 (HP 100000, 600 s), dispatch 633; _lab_mouth 2194-2204 (REACH sets 2181-2182) | 2205-2214 | the host's throws from 5/8 m land in the mouth >= 70%, from 12 m >= 35%; belly shots boop and never count as mouth |
| boss_mouth_reach | as above, dispatch 635; _lab_reach 2291-2309 (pose sweep), _reach_sweep 2384-2398 | 2310-2319 | hit rates 5 m/8 m >= 60%, 11 m and from the deck >= 40%; logs the mouth y per pose and the camera pitch max |
| boss_keg | 481-483 (2 bots, start at MAIN COURSE), dispatch 637; _lab_keg 2425-2509, _keg_sweep 2528-2556 | 2510-2524 | the spray hits; pumped/small/crowd times within 6/12/20 s; PUMP is a held world button (psi reaches 1.0, no old pad pumping, no press needed) |
| boss_tells | 484-485 (5 bots), 1014, 1042, 2832; _lab_tells 2568-2643, _lab_reset_rick/_lab_fire/_lt_after/_lt_walk_dir/_lt_spots 2644-2699 | 2572-2579 | for each attack in LT_ATTACKS (2559-2561), the ones standing still get hit and the ones walking out or standing outside do not |
| boss_snack | 486-487 (4 bots), 2917, 2965; _lab_snack 3295-3385, _ls_next/_lab_feed 3386-3415, _ls_event 3287-3294 | 3301-3307 | A: a grabbed friend is rescued; B: eaten -> inside -> spat out DOWN; C: feeding a friend does SNACK_DMG (+/- 0.6) |
| boss_run | 488-489 (3 bots, normal rules) | _lab_run_report 3681-3697 | a full match ends; food never above the cap; results text present; spawns valid (`_spawns_ok` 3701-3714) |
| boss_scale / boss_scale_16 | 490-491 (crew 12/16 via `--br-crew`) | 3681-3697 | the same as boss_run at 12/16 crew |
| boss_leave | 492-493 (3 bots) | _lab_leave 3720-3738 | a player leaving mid-course rescales HP to `_hp_for(crew-1)` and keeps the AWAKE % (+/- 0.2%) |
| big_rick_settings | round_settings_lab.gd | (shared) | S-LAB-SETTINGS |
**Assets:** models `characters/character-male-c` (Rick, rick.gd:21, stretched 22) become a stretched capsule body,
a sphere head and a mouth socket per pose. `food/burger`, `hot-dog`, `watermelon`, `pie`, `fries`, `donut-sprinkles`,
`soda-can`, `cake-birthday` become coloured primitives (S-PROP placeholder). Own sounds to import: `blegh`, `burp`,
`chew`, `gulp`, `hiccup`, `inhale`, `laugh`, `sizzle`, `snore`, `stomp`, `whoa`.ogg (games/big_rick, made by
make_sounds.sh, loaded raw at 1528-1553). Each falls back to a stock event when it is missing. Stock events:
`impact_heavy`, `boom`, `steam`, `splat`, `splash`, `slap`, `jump`, `impact_light`. Textures: decals are procedural
meshes (1762-1797) and `level.png` is the thumbnail.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-BR-01 **DONE** | exporter A: groups A0-A3 (fake rick: pose -> mouth table, fake food props, recorded spawns/sounds) | `tools/port_export/big_rick.gd` (area `big_rick`: consts, course/hp, spawn, food/supply/eat sessions, downs/revives, hud/results) + golden | export runs | _cut.gd | M | VM (Claude) |
| P4-BR-02 **DONE** | A0 | `port/core/Modes/BigRick/BrTypes.cs` (consts, state, poses) | `Modes.BigRick.BrRulesATests` (consts, poses) | BR-01 | S | VM |
| P4-BR-03 **DONE** | A1 | `BrRules.Course.cs` | `BrRulesATests` (course/hp/spawn/win) | BR-02 | S | VM |
| P4-BR-04 **DONE** | A2 | `BrRules.Food.cs` | `BrRulesATests` (food sessions, 12 seeded) | BR-03 | S | VM |
| P4-BR-05 **DONE** | A3 | `BrRules.Crew.cs` | `BrRulesATests` (downs/results) | BR-04 | S | VM |
| P4-BR-06 **DONE** | exporter B: groups B1-B7 (scripted targets, seeded rng via `seed()` 496) | `tools/port_export/big_rick_boss.gd` (area `big_rick_boss`: AI ticks, each attack's tell/hit, snacks, kegs, finale, aim maths, bots) + golden | export runs | BR-01 | M | VM (Claude) |
| P4-BR-07 **DONE** | B1 | `BrRick.Ai.cs` | `BrRulesBTests` (AI sessions) | BR-06, BR-05 | S | VM |
| P4-BR-08 **DONE** | B2 | `BrRick.Attacks.cs` | `BrRulesBTests` (attacks) | BR-07 | S | VM |
| P4-BR-09 **DONE** | B3 | `BrRick.AttacksM4.cs` | `BrRulesBTests` (m4/finale-walk) | BR-08 | S | VM |
| P4-BR-10 **DONE** | B4 | `BrRules.Snacks.cs` | `BrRulesBTests` (snacks) | BR-08 | S | VM |
| P4-BR-11 **DONE** | B5 | `BrRules.Kegs.cs` | `BrRulesBTests` (kegs: button/hold/spray/tip/chug) | BR-07 | S | VM |
| P4-BR-12 **DONE** | B6 | `BrRules.Finale.cs` + `BrAim.cs` | `BrRulesBTests` (finale, aim maths) | BR-09 | S | VM |
| P4-BR-13 **DONE** | B7 | `BrRules.Bots.cs` | `BrRulesBTests` (bots, seeded) | BR-12, BR-11, BR-10 | S | VM |
| P4-BR-14 | E1 | `Modes/BigRick/BigRickMode.cs` (META, Configure, BuildStatic, keg buttons) | `BigRickLabTests.Static` | S-FW, S-BLD, S-BTN | S | PC |
| P4-BR-15 | rick.gd 1-307 | `Modes/BigRick/RickRig.cs` (placeholder primitive rig, poses from BrTypes, mouth/head/hand/lap sockets, jiggle) | via boss_mouth_reach (the mouth y per pose matches the Core table +/- 0.1 m) | BR-02 | M | PC |
| P4-BR-16 | E3 + messages | `BigRickMode.Server.cs` + `BrMessages.cs` | `BigRickLabTests.Spawns` | BR-13, BR-14, BR-15, S-PROP, S-NET, S-VOICE | M | PC |
| P4-BR-17 | 1497-1676 (client msgs, fx, follow) + own .ogg import | `BigRickMode.Client.cs` | via boss_run | BR-16, S-AUD, S-FX | M | PC |
| P4-BR-18 | 1679-1849 decals/stars + boss_bar.gd 1-93 | `BrDecals.cs` + `BossBar.cs` (S-UI-MODE) | via boss_tells (decal drawn = hit wedge) | BR-17, S-UI-MODE | M | PC |
| P4-BR-19 | labs boss_mouth 2181-2278, boss_mouth_reach 2284-2413 | `Tests/PlayMode/BigRickLabTests.cs` (Mouth, MouthReach) | 2205-2214, 2310-2319 | BR-17, S-AIM | M | PC |
| P4-BR-20 | lab boss_keg 2420-2556 | `BigRickLabTests` (Keg) | 2510-2524 | BR-17, S-BTN | M | PC |
| P4-BR-21 | lab boss_tells 2559-2699 | `BigRickLabTests` (Tells) | 2572-2579 | BR-18 | M | PC |
| P4-BR-22 | lab boss_snack 3284-3415 | `BigRickLabTests` (Snack) | 3301-3307 | BR-17 | S | PC |
| P4-BR-23 | labs boss_run, boss_scale, boss_scale_16, boss_leave 3681-3746, big_rick_settings | `BigRickLabTests` (Run, Scale12, Scale16, Leave) + S-LAB-SETTINGS row | 3681-3697, 3720-3738 | BR-17, S-LAB-ROUND, S-LAB-SETTINGS | S | PC |
Notes: Rick's position and yaw travel on the rent prop's snapshot (478) and the pose id in its flags. Keep that in
Unity (one IProp, no new entity kind) so S-PROP snapshots carry it. BR-11 is about 265 lines, slightly over S: if
the local model struggles, split it at 3155 (hoses/spray/tip/chug). The `seed()` at 496 (`--br-seed`) must map to
the Gd RNG seed so the boss_run results stay comparable.

---

### Sentai vs Kaiju (`games/sentai/game.gd`, 3,256 lines + labs.gd 1,254 + look.gd 703 + view.gd 727 + ui.gd 363 + practice_lab.gd 285 + procgen.gd 392, base round_mode.gd) - code SEN
**Unity class:** `Modes/Sentai/SentaiMode.cs` (asmdef `SmuckoDome.Modes.Sentai`). **Order note:** #26, the first of
the three. Its server has **no physics queries** (only dictionaries K/HR/SQ plus player bodies), so almost all of
game.gd 297-3244 can go to Core. It adds the first client-only giant rigs (the kaiju and the robot, look.gd), a
"camera shot" director (view.gd) and a big VO bank. The buildings are not entities: every peer builds the city from
the seed, and only the flattened list goes on the wire (`_c_flat_all`).
**Core rules:** EXISTS: `port/core/Sentai/SentaiTypes.cs`, `SentaiProcgen.A.cs`, `.B.cs` (procgen.gd, golden
`sentai`, `port/tests/Sentai/SentaiProcgenTests.cs`). DONE (SEN-01..15, 2026-12-10): game.gd's rules in `port/core/Modes/Sentai/` (SentaiRuleTypes.cs + SentaiRules.{Calls,Roles,Flow,Kaiju,Hits,HeroA,HeroB,Special,Squad,Robot,RobotHits,Bots,Route}.cs), gated by `Modes.Sentai.SentaiRulesATests` (5) and `SentaiRulesBTests` (10, incl. 6 whole matches through RoundTick), golden `sentai_rules` + `sentai_squad`. Engine side (SEN-16/17) drives one SentaiState: copy body physics in, call RoundTick, drain SentaiState.Calls (Cap/Snd/Fx/FlatAll/St -> the 5 rpcs; Show -> _show_building; Knock/Respawn/Say/End/Left/PickIts -> the engine), copy the bodies back; hooks PickIts, BaseBenchTick, BaseEndRound, BotSkill.
look.gd/view.gd/ui.gd are client-only, and the server never reads them (checked: game.gd uses no `Look.` timing).
**Shared pieces used:** S-FW (Players, PNameOf, TeamIds, unstuck), S-BLD (city blocks, backdrop), S-UI-HUD,
S-UI-MODE (ui.gd bars, sync meter, cards, impact frames), S-UI-RES, S-UI-PRE (and practice_lab), S-FX (look.gd
boom/beam/sparks/dust), S-AUD (103 st_* events + theme.ogg music), S-VOICE (hero VO), S-NET, S-SMOKE (net,
seed_net, prematch_sentai_*), S-LAB-SETTINGS, S-LAB-ROUND.

**Split map (game.gd unless noted):**
| Group | Functions (lines) | ~Lines | Where |
| --- | --- | --- | --- |
| A0 consts/state | consts + vars 76-294 | 220 (data) | Core SEN-02 |
| A1 roles/round | pname_of/_match_decided/round_banner/_round_result_text/timeout_winners/hud 306-344, _repick_kaiju 425-463, _bhp/_bdist 573-586, lab_fill 667-673, round_spawn 719-728, setup_round 730-784, _new_hero/_assign_late/_new_squad 785-821, end_round 822-833, on_player_left 841-858, _pl/_pilot_sq/kphase 898-925 | 250 | Core SEN-03 |
| A2 match flow | _release_all/_park 860-882, _bench_tick 884-897, round_tick 926-961, _check_end/_end_in/_pend_tick 962-1014, _wind 1015-1024, _send_state 2599-2644 (dict), _snd_later/_later_tick 2675-2695, extra_results/round_lines/unstuck_allowed 3222-3244 | 230 | Core SEN-04 |
| A3 kaiju | _kaiju_tick 1025-1112, _giant_tick 1113-1188, _beam_tick 1245-1274, _start_grow 1275-1299 | 220 | Core SEN-05 |
| A4 hits/city | _land 1190-1242, _area/_clamp_city/_front/_knock/_invuln/_fling/_small_heroes 1302-1394, _hit_building/_crush/_flatten/_damage_kaiju/_hit 1395-1457 | 210 | Core SEN-06 |
| B1 heroes A | _hero_tick/_hero_acts/_mv/_tech/_roll/_blast/_heavy 1465-1695 | 230 | Core SEN-08 |
| B2 heroes B | _dive/_dive_tick/_punch/_launch/_connect/_team_attack/_pose 1698-1915 | 218 | Core SEN-09 |
| B3 special/sync | _special 1917-1996, _hero_color/_target_of/tire/_people_share/_squad_w/_person/_present/_sync_ok/_final_out 1997-2088, _hero_vo 2699-2717 | 190 | Core SEN-10 |
| B4 squad | _squad_tick 2089-2169, _combine 2170-2217, _park_pilots/_pilot_of 2218-2233 | 145 | Core SEN-11 |
| B5 robot | _robot_tick 2234-2465 | 232 | Core SEN-12 |
| B6 robot hits | _arm_lands/_act/_robot_hit 2466-2598 | 133 | Core SEN-13 |
| B7 bots | bot_input/_pulse/_jit 2861-2887, _bot_kaiju/_bot_kaiju_fights 2888-2968, _bot_hero 2969-3086 | 225 | Core SEN-14 |
| B8 routing/prompts | _route/_corners/_clear_line/_seg_box/_steer/_nearest_building/_nearest_small_hero 3098-3221, prompt_for 2816-2860 | 170 | Core SEN-15 |
| E1 static/city | META 30-61, _init 297-305, build_static 345-356, _build_city 359-395, _c_seed/level_key/city_name/on_player_spawned/on_spectator_joined/tab_card 397-478, _building/_plaza/_park_block/_lot_block/_backdrop/_show_building/_sky_part 479-626, look.gd window_tex/building_mat 671-703 | 300 | PC SEN-16 |
| E2 server wiring | server_start 627-665, server_tick 674-693, _fill_to 695-717, _exit_tree 834-840, _fx_all/_cap/_snd/_snd_ui/_fx 2645-2723, _c_* 2725-2798, _ensure_view/_process 2799-2814, _lab_seed_rep/_s_net_report 3247-3256 | 230 | PC SEN-17 |
| E3 rigs | look.gd 1-227 (mat/part/meshes, kaiju, pose, final form, glow, breath, wreckage), 228-480 (robot, pose_robot, punch curve, buster, limb timing), 481-670 (helmet, belt, boom, beam, sparks, dust, streak, aura, pop_word) | 703 | PC SEN-18..20 |
| E4 view/ui | view.gd 1-272 (fx dispatch, hits, shots, camera, process, pair), 273-727 (draw kaiju/robot/buster, robot/sync sounds, sky, suits, hero anim, cleanup, theme music), ui.gd 1-363 | 1,090 | PC SEN-21..23 |
| Labs | labs.gd 1-1254, practice_lab.gd 1-285 | 1,540 | SEN-24..30 |

**Scene and props:** build_static 345-356 -> _build_city 359-395 from the seed (procgen.gd Procgen.generate, or classic).
Buildings are client nodes (_building 479-517, plaza/park/lot 518-550, backdrop 552-571, sky 616-626) and come down
via _show_building 588-614. Entities: filler players only (712). Kaiju, heroes and pilots are player bodies
parked/hidden (_park 872-882). Robots, the giant kaiju, suits, helmets and beams are client-drawn by view.gd from
`_c_st` state.
**Mode messages:** `_c_seed` 397 -> SentaiSeedMsg; `_c_st` 2725 -> SentaiStateMsg (unreliable_ordered, the
_send_state dict); `_c_cap` 2732 -> SentaiCaptionMsg (+ VO event); `_c_snd` 2751 -> SentaiSoundMsg (3D or UI flag:
use S-AUD if it carries the ui flag); `_c_fx` 2768 -> SentaiFxMsg (kind, a, b, colour, size, word); `_c_flat_all`
2781 -> SentaiFlatAllMsg (late join); `_lab_seed_rep` 3247 and `_s_net_report` 3253 (any_peer, lab only) ->
SentaiLabReportMsg.
**Labs** (set-up for all: game.gd server_start 627-665 creates `labs = Labs.new(self)` at 629 and fills at 640;
labs.gd setup 73-88 presets the grow meter, bot_override 90-146 scripts the bots, tick 161-239 dispatches,
finish 605-617 reports):
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| sentai_city | bot_override 102-107, tick 193 | _city labs.gd 248-270 | the small kaiju flattens buildings; past CITY_TARGET the kaiju wins; flattened bodies are gone |
| sentai_foot | bot_override 108-110, tick 195 | _foot 271-284 | heroes beat the human-size kaiju on foot |
| sentai_hits | bot_override 126-135, tick 197 | _hits 285-316 | hit-stop, impact frames, launchers, juggles, specials, title cards and flings all fire |
| sentai_grow | bot_override 136-140, tick 199 | _grow 317-330 | the grow meter fills on its own -> KYODAIKA, the body parked inside the giant |
| sentai_combine | setup 78-82 (grow 1.0), tick 201 | _combine 331-348 (out_of_sync 147-150) | out-of-sync presses do not combine; in-sync ones do |
| sentai_robot | 78-82, tick 203-207 | _robot 350-380 | legs walk, opposite legs trip, wound-up arm punches land |
| sentai_mech | 78-82, bot_override 97-101, tick 187; MECH script 783-796, _mech_input 861-884 | _mech_lab 886-934 | the drawn fist goes FORWARD on a punch, parry, EMBLEM BUSTER, the robot's weight ramps over ~0.5 s |
| sentai_final | 78-82, bot_override 141-146, tick 208 | _final 383-409 | phase 2 -> 3: the giant falls, rises as FINAL FORM, the breath beam fires |
| sentai_super | 78-82, bot_override 141-146, tick 210 | _super 410-438 | GOLD's cannon docks only once the final form is out |
| sentai_finish | 78-82, tick 212 | _finish 439-467 | FINAL ATTACK only after SUPER GATTAI; the squad wins; the boom waits for the VO |
| sentai_scale | 78-82, 12 players (game.gd lab_fill 667-673) | tick 218-227 | 2 kaiju, 2 squads, 2 robots |
| sentai_match (in labs.gd, not META) | server_after 241-247 | _match_done 578-604, _phase_list 571-577 | phases 1 -> 2 -> 3 in order; it ends on a win condition; sounds SND_MATCH 550 heard |
| sentai_net | setup 75-77 (grow 0.85), tick 228-239 (giant HP cut); host _net_host 642-656, client _net_client 704-734 | net_report 682-703, net_finish 671-680 | a real --join client sees all three phases, the captions CAPS_NET 557 and the sounds SND_NET 554 |
| sentai_voices | tick 214 | _voices 479-490, _voices_check 493-547 (LAB_CAST/LAB_VO_* 469-476) | every colour's lines (call, sp, kiai, yatta, nani) and every shared VO event exist and play |
| sentai_procgen | (no match) | procgen_sweep 1010-1107 (CLASSIC_REF 1002) | 200 seeds valid/deterministic, classic hash, timing |
| sentai_seed_net | _seed_host 1114-1170, client _seed_client 1179-1187, seed_rep 1171-1174 | in _seed_host | client and late-joiner layout/building hashes == host |
| sentai_face | game.gd 640 (_fill_to 9), bot_override 119-125, tick 216, _face_human 1193-1198 | _face_server 1200-1219, _face_view 1221-1254 | the drawn kaiju faces its walk direction (person-driven and bot, street and giant) |
| sentai_settings | round_settings_lab.gd | (shared) | S-LAB-SETTINGS |
| prematch_sentai_2/_4/_2_off/_4_off/_leave | scripts/prematch.gd lab_tick 943-952 -> practice_lab.gd _init 39-50, tick 51-152, _leave_tick 183-255 | _fail/_finish 272-285 | practice runs; the real match has a kaiju (a person when BOTS are off), everyone in a role, >= 30 s, a real win; a leaver gets the kaiju re-picked |
**Assets:** no imported models: the kaiju, robot, suits and city are all primitives in look.gd and port as-is
(they are placeholders anyway). Texture: the window texture is generated in code (look.gd 671-691), and `level.png`
is the thumbnail. Sounds to import: 103 event folders `audio/st_*` (made by gen_sfx.py/gen_voices.py), including the
VO lines that sentai_voices checks. Music: `games/sentai/theme.ogg` (view.gd 714), with a fallback to the `sporty` set (META 35,
view.gd 727).
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-SEN-01 **DONE** | exporter A: groups A0-A4 (fake player bodies: position, velocity, parked flag; recorded fx/snd/cap/flat calls; seeded rng) | `tools/port_export/sentai_rules.gd` (area `sentai_rules`: consts, roles, round sessions, kaiju ticks, land/area/knock/fling, city damage) + golden. Done: golden `sentai_rules` {consts, roles 16, flow 10, kaiju 12, hits 12} (~8.6 MB); fakes for bodies/Net/game, a logged fake world step, "set" ops; it also holds the builder/dumps sentai_squad reuses | export runs | _cut.gd, `sentai` procgen golden | M | VM (Claude) |
| P4-SEN-02 **DONE** | A0 | `port/core/Modes/Sentai/SentaiRuleTypes.cs` (consts, Kaiju/Hero/Squad state from _new_hero 785/_new_squad 814). Done: SentaiState (rules state + the engine view: bodies, inputs, roster, round phase/ITs, PickIts / BotSkill hooks, Calls log), SentaiBody/Input/CityBuilding/Kaiju/Hero/Squad/Pend/Later, SentaiCall(Kind), SentaiStateMsg rows, every const, NewHero/NewSquad | `Modes.Sentai.SentaiRulesATests.Consts` 1/1 | SEN-01, SentaiTypes | S | VM |
| P4-SEN-03 **DONE** | A1 | `SentaiRules.Roles.cs` (+ `SentaiRules.Calls.cs`: Cap/Snd/SndUi/Fx/FlatAll/ShowBuilding/KnockBody/Respawn/Announce outputs, rotate_toward, angle_difference, hash(Vector2i), to_html). Done; pulled forward because setup_round / _repick_kaiju call them: ReleaseAll/Park/BenchTick (A2, Flow.cs), SquadW/Present/Person/PeopleShare (B3, Special.cs). The --sentai-dmg/--sentai-people cmdline switches stay engine side (set LabDmg/LabPeople) | `SentaiRulesATests.Roles` 16 rosters | SEN-02 | S | VM |
| P4-SEN-04 **DONE** | A2 | `SentaiRules.Flow.cs`. Done: EndRound (+ s.BaseEndRound hook), RoundTick, CheckEnd, EndIn, PendTick, Wind, SndLater, LaterTick, SendState (SentaiStateMsg + St call), UnstuckAllowed, RoundLines; Invuln (A4) and HeroColor (B3) pulled forward for SendState. RoundTick is gated by the full-match test (SEN-14) | `SentaiRulesATests.Flow` 10 seeded rounds | SEN-03 | S | VM |
| P4-SEN-05 **DONE** | A3 | `SentaiRules.Kaiju.cs`. Done (after SEN-06): KaijuTick, GiantTick, BeamTick, StartGrow; HeroVo (B3) pulled forward (StartGrow's "NANI?!"). BeamTick's robot branch needs RobotHit (SEN-13) | `SentaiRulesATests.Kaiju` 12 fights x 220 ticks | SEN-04 | S | VM |
| P4-SEN-06 **DONE** | A4 | `SentaiRules.Hits.cs`. Done before SEN-05 (the kaiju tick calls these; they call no A3 code): Land, Area (GdSort for Godot's unstable sort), ClampCity, Front, Knock, Invuln, Fling, SmallHeroes, HitBuilding, CrushBuilding (_crush), Flatten, DamageKaiju, Hit; TireOf (B3 tire) pulled forward. Area's robot branch needs RobotHit (SEN-13): the A golden never has a robot up | `SentaiRulesATests.Hits` 12 fights | SEN-05 | S | VM |
| P4-SEN-07 **DONE** | exporter B: groups B1-B8 | `tools/port_export/sentai_squad.gd` (area `sentai_squad`: hero moves, special/pose, sync/combine, robot ticks, robot hits, bots, routing, prompts) + golden. Done: cases hero_b, special, hero_a, robot_hits, robot, squad, route, prompt, bots, matches (6 whole round_tick matches with the fake world, reaching FINAL ATTACK); ~24 MB; reuses sentai_rules.gd's builder/fakes/dumps; robots and giants are put together by "robot"/"giant" ops so B6/B5 test before B4 | export runs | SEN-01 | M | VM (Claude) |
| P4-SEN-08 **DONE** | B1 | `SentaiRules.HeroA.cs`. Done after SEN-09/10 (the hero tick calls the punch, dive, pose and special): HeroTick (SnapYaw/Facing for the engine's basis), HeroActs, Mv, Tech, Roll, Blast, Heavy | `SentaiRulesBTests.HeroA` 12 fights x 200 ticks | SEN-07, SEN-06 | S | VM |
| P4-SEN-09 **DONE** | B2 | `SentaiRules.HeroB.cs`. Done (first of B: B2 calls nothing in B1 but _mv): Dive, DiveTick, DoPunch (_punch), Launch, Connect, TeamAttack, Pose; Mv (B1) pulled forward | `SentaiRulesBTests.HeroB` 12 fights | SEN-08 | S | VM |
| P4-SEN-10 **DONE** | B3 | `SentaiRules.Special.cs`. Done: Special, TargetOf, SyncOk, FinalOut here; HeroColor, TireOf, PeopleShare, SquadW, Person, Present, HeroVo were pulled forward into SEN-03/04/05/06 | `SentaiRulesBTests.Special` 12 fights | SEN-09 | S | VM |
| P4-SEN-11 **DONE** | B4 | `SentaiRules.Squad.cs`. Done after SEN-12/13: SquadTick, Combine, ParkPilots (PilotOf came with SEN-13) | `SentaiRulesBTests.Squad` 12 fights x 300 ticks | SEN-10 | S | VM |
| P4-SEN-12 **DONE** | B5 | `SentaiRules.Robot.cs`. Done in one method as in game.gd (no split needed): RobotTick (legs/trip, weight, turning, arms/guard/parry timing, EMBLEM BUSTER, head/cannon, stomps, the FINAL ATTACK window) | `SentaiRulesBTests.Robot` 12 fights x 240 ticks | SEN-11 | S | VM |
| P4-SEN-13 **DONE** | B6 | `SentaiRules.RobotHits.cs`. Done before SEN-12/11 (the robot tick calls these; they call nothing of B4/B5 but _pilot_of): ArmLands, Act, RobotHit; PilotOf (B4) pulled forward | `SentaiRulesBTests.RobotHits` 12 fights | SEN-12 | S | VM |
| P4-SEN-14 **DONE** | B7 | `SentaiRules.Bots.cs`. Done last (after SEN-15): Pulse, Jit (hash(Vector2i) = SentaiRules.HashVector2i), BotInput (null = the empty frame), BotKaiju, BotKaijuFights (BotSkill hook), BotHero. Also the end-to-end gate: whole matches through RoundTick | `SentaiRulesBTests.Bots` 12 fights + `.Matches` 6 whole matches (bit-exact to the FINAL ATTACK) | SEN-13 | S | VM |
| P4-SEN-15 **DONE** | B8 | `SentaiRules.Route.cs`. Done before SEN-14 (the bots call these; they are leaves): Route (+ s.Routes cache), Corners, ClearLine, SegBox, Steer, NearestBuilding, NearestSmallHero, PromptFor(SentaiStateMsg, pid) | `SentaiRulesBTests.Route` (4 cities x 250 queries) + `.Prompt` 10 fights | SEN-14 | S | VM |
| P4-SEN-16 | E1 | `Modes/Sentai/SentaiMode.cs` (META, Configure, BuildStatic, city from SentaiProcgen, seed msg, Tab card) | `SentaiLabTests.Static` (city hash == SentaiProcgen) | S-FW, S-BLD, SEN-03 | M | PC |
| P4-SEN-17 | E2 + 8 rpcs | `SentaiMode.Server.cs` + `SentaiMessages.cs` | `SentaiLabTests.Spawns` | SEN-15, SEN-16, S-NET, S-VOICE | M | PC |
| P4-SEN-18 | look.gd 1-227 | `Modes/Sentai/Look/KaijuRig.cs` | via sentai_face | SEN-17 | M | PC |
| P4-SEN-19 | look.gd 228-480 | `Look/RobotRig.cs` | via sentai_mech | SEN-18 | M | PC |
| P4-SEN-20 | look.gd 481-703 | `Look/SentaiFx.cs` (on S-FX) | via sentai_hits | SEN-18, S-FX | M | PC |
| P4-SEN-21 | view.gd 1-272 | `SentaiView.cs` (fx dispatch, shots, camera) | via sentai_hits | SEN-20 | M | PC |
| P4-SEN-22 | view.gd 273-727 + import st_* events, theme.ogg | `SentaiView.Draw.cs` | via sentai_robot/final | SEN-21, S-AUD | M | PC |
| P4-SEN-23 | ui.gd 1-363 | `SentaiUi.cs` (S-UI-MODE) | via sentai_hits/combine | SEN-21, S-UI-MODE | M | PC |
| P4-SEN-24 | labs.gd 1-247, 571-626 (harness: note/count/setup/bot_override/tick/finish/match_done) + sentai_city, sentai_foot, sentai_hits 248-316 | `Tests/PlayMode/SentaiLabTests.cs` (harness + City, Foot, Hits) | 248-316 | SEN-23 | M | PC |
| P4-SEN-25 | sentai_grow, sentai_combine, sentai_robot 317-380 | `SentaiLabTests` (Grow, Combine, Robot) | 317-380 | SEN-24 | S | PC |
| P4-SEN-26 | sentai_mech 739-1001 (shot/move/mech scripts) | `SentaiLabTests` (Mech) | 886-934 | SEN-19, SEN-24 | M | PC |
| P4-SEN-27 | sentai_final, sentai_super, sentai_finish 383-467; sentai_scale 218-227; sentai_match 578-604 | `SentaiLabTests` (Final, Super, Finish, Scale, Match) | as listed | SEN-24, S-LAB-ROUND | S | PC |
| P4-SEN-28 | sentai_voices 469-563, sentai_face 1193-1254 | `SentaiLabTests` (Voices, Face) | 493-547, 1200-1254 | SEN-22, SEN-24 | S | PC |
| P4-SEN-29 | sentai_procgen 1002-1107 | `port/tests/Sentai/SentaiProcgenSweepTests.cs` | dotnet test (CLASSIC_REF hash, 200 seeds) | existing procgen | S | VM |
| P4-SEN-30 | sentai_net 627-734, sentai_seed_net 1114-1187, prematch_sentai_* practice_lab.gd 1-285, sentai_settings | S-SMOKE scenarios `--mode=sentai --lab=...` + `PrematchSentaiTests` (+ S-LAB-SETTINGS row) | net/seed/practice checks above | SEN-17, S-SMOKE, S-UI-PRE | M | PC |
Notes: SEN-12 (`_robot_tick`, 232 lines, one method) is the riskiest S. If the local model fails it, Claude splits
it at the slot loop. The VO bank must be imported before SEN-28 (sentai_voices fails on any missing event). The
CLASSIC_REF md5 (labs.gd 1002) hashes `var_to_str`, so SEN-29 compares the existing procgen golden `classic` case
instead of re-hashing in C#.

---

### The Floor Is Lava (`games/floor_is_lava/game.gd`, 4,925 lines + decor.gd 1,529, enemies.gd 1,086, en_lab.gd 686, pk_lab.gd 643, reach_lab.gd 421; base round_mode.gd) - code FIL
**Unity class:** `Modes/FloorIsLava/FloorIsLavaMode.cs` (asmdef `SmuckoDome.Modes.FloorIsLava`). **Order note:** this is the last
mode in the phase-4 order (#29). It is the first mode built on the predicted climb body (S-CLIMB + KinematicMover),
and the tower generator is already done in Core (L1-23), so here the work is the layout -> colliders step, the lava
machine and the bots.
**Core rules:** done: `port/core/FloorIsLava/LavaProcgen*.cs`, `LavaRooms.cs`, `LavaCatalogue.cs`, `LavaCtx.cs`,
`LavaTypes.cs`, gated by `FloorIsLava.LavaRoomsTests` and `LavaTowerTests` (Tol.Exact). Still out of scope there: the
hand-made piece library (INVENTORY L1-23 "Left"; it is unused while USE_LIB=false). Still missing from game.gd:
(1) **builders as op lists** (854-1106 primitives, 1107-1455 classic floors + roof, 546-629 `_commit`, 690-725, 787-853
slab/lids). The fixtures/climbs/routes/decoys records feed `built_hash` (504-509), which the lab lava_seed_net
already compares between peers, so the hash is a ready-made gate. (2) **The lava machine** (1467-1514, 1700-1793).
(3) **Touch/toast/lurk** (2100-2436). (4) **Floors/results** (1882-1956, 2070-2099, 2437-2573, 4910-4925).
(5) **Furniture float maths** (164-217 tables, 1598-1680, 1984-2069). (6) **Bots** (2811-3202).
(7) **Critter plan** (enemies.gd 122-164, 559-652). Labs lava_pace (3389-3434) and lava_decoys (3622-3754) are pure
maths and become dotnet tests.
**Split map (master 42be3319):**
| Lines | Functions | Goes to |
| --- | --- | --- |
| 1-318 | header, META 62-92, tower/lava consts 95-162, KINDS 164-187, RAFT_* 190-193, FURN 197-219, vars | Core consts (FIL-04/06) + META (FIL-15) |
| 319-371 | `_init`, `_B`, `floor_of`, `cam_bounds`, `flyover_at` | `_B`/`floor_of` Core FIL-04; cam PC FIL-15 |
| 372-441 | `build_static` (shell walls, lab bench, lava plane, Decor.warm, seed) | PC FIL-15 |
| 442-526 | `_pick_seed`, `level_key`, `_c_seed` RPC, `_build_layout` | seed PC FIL-15; layout data + hashes Core FIL-07 |
| 527-545 | `_classic` | Core FIL-05 |
| 546-725 | `_commit`, `_dress` (looks), `_busy_on_back_wall`, `_free_spans`, `_hits_hatch` | Core FIL-07 (`_dress` = looks, PC FIL-18) |
| 734-853 | `_room`, `_room_lights`, `_slab`, `_lids` | collider records Core FIL-06; meshes/lights PC FIL-15 |
| 854-1106 | `_blk` .. `_x_holds` (box/plat/hang/wshelf/tower/climb vol/ladder/rope/holds/waypoints/route/decoy) | Core FIL-04 |
| 1107-1365 | `_f_garage` .. `_f_attic` | Core FIL-05 |
| 1366-1455 | `_f_roof` | Core FIL-06 |
| 1456-1466 | `_lava_mat` | PC FIL-17 |
| 1467-1514 | `_headcount`, `_tier`, `round_spawn`, `_shot_floor`, `_match_decided`, `respawn` | Core FIL-09 (respawn PC FIL-16) |
| 1515-1597 | `setup_round` (lab branches 1517-1531, 1563-1576), `_reset_player`, `on_player_spawned` | state Core FIL-09; wiring PC FIL-16 |
| 1598-1680 | `_spawn_floor`, `_furn_blocked`, `_clear_pieces`, `_spawn_piece` | data Core FIL-12; entities PC FIL-16 |
| 1681-1793 | `server_tick`, `lava_rate`, `surge_of`, `surge_for`, `deadline`, `next_open`, `_lava_tick`, `_surge`, `_open`, `_apply_lids` | Core FIL-09 (server_tick/_apply_lids PC FIL-16) |
| 1794-1881 | `round_tick` (lab dispatch 1797-1858) | real path Core FIL-11; dispatch PC labs |
| 1882-1956 | `_floor_tick`, `_parkour_sfx` | Core FIL-11 |
| 1957-2069 | `_pieces_tick`, `_float_tick`, `_sink_tick`, `_burn_tick`, `_piece_of`, `top_of_piece` | force maths Core FIL-12; applying PC FIL-16 |
| 2070-2099 | `perches`, `alive_ids` | Core FIL-11 |
| 2100-2436 | `_touch_tick` .. `_lurker_bot` (hot-foot, toast, lurker, drag, splash, swap, dry spot) | Core FIL-10 (`lurker_splash` 2305 / `_drag_piece` 2289 / `on_splat` 2338 forces: PC FIL-16) |
| 2437-2573 | `_bounds_tick`, `timeout_winners`, `on_player_fell`, `on_slap`, `voice_fx`, `hud`, `round_lines`, `prompt_for`, results/records, `extra_results`, `clip_skip`, `tower_name`, `tab_card` | Core FIL-11 |
| 2574-2810 | `_send_state`, `_fx_all`, `_c_state` RPC, `_process`, `_amb_tick`, `lava_amb_db`, `_lab_heard` RPC, `_lids_tick`, `_vis_tick`, `_light_tick`, `_pants_tick`, `_eyes_tick`, `_bubbles_tick`, `_exit_tree` | PC FIL-17 (`lava_amb_db` Core FIL-12) |
| 2811-3116 | `_hash01`, `_plan_for`, `_bot_sloppy`, `_wait_i`, `_wp_gap`, `bot_input` (253) | Core FIL-13/14 |
| 3117-3202 | `_nav_grid`, `_nav_dir` | Core FIL-13 |
| 3203-4875 | labs (`_spawn_my_bots`, float/touch/pace/routes/decoys/cam/unstuck/moves/feel/jnet/sfx/sweep/seed) | PlayMode cards FIL-20..28, dotnet FIL-09/08 |
| 4876-4925 | `is_over` (lava_climb gate 4878-4906), `unstuck_point`, `unstuck_allowed` | Core FIL-11 + lab FIL-22 |
| enemies.gd 122-164, 559-652 | `plan`, `room_scale_at`, `sized`, `_near_route`, `floor_cells` | Core FIL-19 |
| enemies.gd 165-558, 653-1086 | critter state machine, moves (rays 702-723), net `send`/`_c_en`, visuals | PC FIL-19b |
| decor.gd 1-1529 | the rooms' look per procgen record | PC FIL-18 (as primitives) |

**Shared pieces used:** S-FW (players, WallIn, Setting), S-BLD (boxes/colliders), S-CLIMB (ladders/ropes/holds, mantle,
parkour, `p.parkour`), S-PROP (furniture float/burn, grab), S-FX (fire/steam/poof), S-AUD (fil_* events, lava loop), S-UI-HUD
(hud/round lines), S-UI-RES (extra_results), S-UI-PRE (TOWER/CRITTERS settings), S-NET (state packet), S-LAB-SETTINGS,
S-LAB-ROUND, S-SMOKE (--join labs), S-VOICE (voice_fx: lurker muffled).
**Scene and props:** `build_static` 372-441: shell walls via `Build.box`, `wall_in` 408, the lab bench 409-410, the moves rig
411-414 (`_build_moves_rig` 3873, pk_lab `build` 47), the lava plane (client, 416-427), then `_build_layout(_pick_seed())`
on the server + `LevelSeed.send_all` 431-433 (clients build in `_c_seed` 452). Static colliders come from the builders
(`_blk` 854, `_climb_vol` 942 on PlayerScript.CLIMB_LAYER with metas climb_n/climb_top, lids 816 as toggled colliders).
Entities: furniture props from `_spawn_piece` 1644-1680 (`game.spawn("prop", ...)` with KINDS size/mass/model, RAFT_LOOK on
the garage); the lurker splash blob prop 2331; bots `_spawn_my_bots` 3203 (labs). Client only: lava plane + shader 1456,
lid swing 2674, eyes/pants/bubbles 2719-2797, ambience 2636, decor.gd models, the critters (enemies.gd `_make` 962).
**Mode messages:** `_c_seed` 451-457 -> shared `LevelSeedMsg` (level_seed.gd; one for every procgen mode).
`_c_state` 2590-2607 (unreliable_ordered) -> `LavaStateMsg` (lava_y, lk bits, fire/toast sets). enemies.gd `_c_en` 886-945
-> `LavaCritterMsg` (packed bytes). Lab-only: `_lab_heard` 2668 -> shared `LabSfxTallyMsg` (Paintball has the same, 2047);
`_lab_seed_rep` 4862 -> `LavaSeedReportMsg`; enemies.gd `_lab_rep` 1017 -> `LavaCritterLabMsg`.
**Labs:** (setup always means the `setup_round` lab switch 1517-1531 / 1563-1576 plus the `round_tick` dispatch 1797-1858)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| lava_pace | 1567 -> `_lab_pace` 3389 | 3389-3434 | the schedule alone: when each floor opens, window lengths, roof/tank times inside bounds (pure: dotnet) |
| lava_decoys | 1569 -> `_lab_decoys` 3622 | 3622-3679 (+`_decoy_leak` 3702-3754, `_reach` 3689, `_rect_dist` 3695) | >=3 climbables per floor that really lead nowhere (pure geometry: dotnet) |
| lava_float | 1518, 1565 `_lab_float_setup` 3223 | `_lab_float_tick` 3232-3290 | each KINDS piece floats, sinks or burns as its table says in 0.6 m of lava |
| lava_touch | 1518 | `_lab_touch_tick` 3294-3384 (+1832, 1859) | hot-foot, then toast; a lurker splash just before a toast swaps, once only |
| lava_unstuck | 1563 | `_lab_unstuck` 3842-3861 | unstuck never lifts you a floor; it lands you on a dry perch |
| lava_routes | 1526-1530, `_lab_routes_setup` 3442 | `_lab_routes_tick` 3479-3557 | one bot per route of every floor stands on the next floor within 20 s |
| lava_procgen | as lava_routes + seeded (436) | 3443, 3547-3557, `_sweep` 4553-4736 | generator sweep: validator, determinism, hatch/route variety, bots climb generated floors |
| lava_climb / lava_climb_16 | 1522-1525 (7 / 15 bots), 1683-1687 | `is_over` 4876-4906 | a winner, round >=45 s, someone past floor 3, median >=2, nobody through a shut hatch, <=40 props |
| lava_cam | 1563 | `_lab_cam_points` 3755, `_lab_cam_tick` 3776-3797 | the follow camera stays inside the room at every sample point |
| lava_sfx / lava_sfx_net | 1520-1521; client 2615-2619, `_lab_heard` 2668 | `_lab_sfx_tick` 4410-4537 | every fil_* event fires; the ambience rises as the lava nears; the --join client's tally has all of it |
| lava_seed_net | 436, 1563; client `_seed_client_tick` 4869 | `_lab_seed_tick` 4812-4859, `_lab_seed_rep` 4862 | host, client and a late joiner agree on layout_hash and built_hash |
| lava_moves | 411-414 (`_build_moves_rig` 3873), 1584 (parkour off) | `_moves_tests` 3945, tick 3971-4034, `_moves_report` 4064-4112 | the move set's numbers (jumps, mantles, climbs) are inside their limits |
| lava_jump_feel | 411 | `_feel_tests` 4125, tick 4145-4218, `_feel_report` 4235-4270 | holding jump gives full height, a tap gives a short hop |
| lava_jump_net | 411, client 2611 / `_jnet_client` 4384 | `_lab_jnet_tick` 4299-4380 | the same through a lagged --join client (the release reaches the server) |
| lava_pk_feel / lava_pk_net | pk_lab.gd `build` 47, `tick` 70; client 2613 / `client` 603 | `_analyse` 266-431, `_report` 432-489; `_net_tick` 497-595 | climb feel numbers; the client ends where the server's body is and never snaps |
| lava_pk_reach | reach_lab.gd `build` 41, `tick` 299 | `_report` 380-421 | binary-searched reach is never under reach.gd best() (the generator's limits) |
| lava_en_plan | en_lab.gd `level_for` 49, `tick` 59 | `_plan_tick` 215-262, `_finish` 88-96 | plan() is deterministic, ~35% / ~70% of floors, room kinds only; the client agrees |
| lava_en_spots | en_lab.gd 59 (seeded 436) | `_spots_tick` 263-326, `_plan_static` 327 | critter spawn spots are on the floor and clear of routes |
| lava_en_net | en_lab.gd `_start_client` 138 | `_net_tick` 364-460 | a late joiner sees the critter; a knock moves the client's body; the copy sits where the server's is |
| lava_en_off | en_lab.gd 59 | `_off_tick` 461-498 | OFF spawns and sends nothing; LOTS spawns some |
| lava_en_clean | en_lab.gd 59 | `_clean_tick` 499, `_clean_post` 517-536, `_after_reload` 537 | round end clears critters and tells clients; a mode reload starts empty |
| lava_climb_en | 1522 | `is_over` 4876-4906 + `climb_report` en_lab.gd 558-569 | the climb gates hold with LOTS of critters |
| floor_is_lava_settings | S-LAB-SETTINGS | scripts/round_settings_lab.gd | TOWER/CRITTERS rows change the game |
Not ported (screenshot tools, no gate): lava_climbshot 3899-3944, lava_shot_* 1531/1834-1857, en_lab `_shot_tick` 570-686.
**Assets:** Models: furniture/* in KINDS 165-186, the RAFT_LOOK/RAFT_MODEL kits 190-193, decor.gd room models, critter models
(models/critters, models/lunch). All become **primitives** (KINDS already carries size + color). decor.gd becomes coloured
boxes per record until the art pass. Sounds (import `audio/<event>/` through S-AUD): fil_surge, fil_hatch, fil_land, fil_mantle,
fil_climb, fil_sizzle, fil_roof, fil_lava_loop, fil_en_{bark,boo,buzz,hiss,screech,skitter,squeak,tell,whir}. Textures:
the lava shader (`_lava_mat` 1456) becomes an emissive scrolling material. `games/floor_is_lava/level.png` is the vote card.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-FIL-01 **DONE** (golden `port/golden/lava_build`: prims 340, classic 21, shell 30, spans 56, tower 25; built_hash/layout_hash == in-game for seeds 0, 1, 42, 343649; stubs `LavaBuild*.cs` + tests `LavaBuildA/B/C`, `LavaBuiltHash` for FIL-04..07) | exporter `lava_build`: cut 319-343, 527-1455, 458-526 (minus Decor/meshes) with a recording fake `Build`/`_par`; seed 0 (classic) + the 20 lava_tower seeds | tools/port_export/lava_build.gd, port/golden/lava_build | golden written; built_hash == the in-game one for seed 0 and 3 seeds | L1-23 | M | VM |
| P4-FIL-02 **DONE** (golden `port/golden/lava_rules`: schedule 6, furniture 141, sessions 20 rounds; stubs `LavaRules*.cs`, `LavaFurniture.cs`, `LavaRulesTypes.cs`; tests `LavaRulesA/B/C`, `LavaFurnitureTests` for FIL-09..12; `LavaPaceTests` (lab lava_pace) still to write with FIL-09) | exporter `lava_rules`: cut 1467-1514, 1515-1578 (non-lab), 1681-1793, 1882-1956, 1957-2069 (force maths), 2070-2573, 4910-4925; fake players (pos, vel, on_floor, climbing, peer_id), fake pieces, recorded game.sfx/fx/respawn/announce/end_round; 20 seeded rounds on seed 0 + 4 generated towers | tools/port_export/lava_rules.gd | golden written | FIL-01 | M | VM |
| P4-FIL-03 **DONE** (golden `port/golden/lava_bots`: nav 5, sessions 20 scenes; stubs `LavaBots.cs`, `LavaBots.Input.cs` (+ bot fields in `LavaRulesTypes.cs`); tests `LavaBotsA/B` for FIL-13/14; bot skill is given (`LavaRules.Skill`), BotBrain's name hash is not ported) | exporter `lava_bots`: cut 2811-3202 + 2399-2436; scenes of fake players on built towers (FIL-01 records), `seed(n)` per session (randf 2887) | tools/port_export/lava_bots.gd | golden written | FIL-01 | M | VM |
| P4-FIL-04 | game.gd 333-343, 854-1106 (primitives -> `LavaOp` records + fixtures/climbs/routes/decoys) | port/core/FloorIsLava/LavaBuild.cs | `FloorIsLava.LavaBuildATests` (area lava_build: prims) | FIL-01 | S | VM |
| P4-FIL-05 **DONE** | game.gd 527-545, 1107-1365 (classic floors) | port/core/FloorIsLava/LavaBuild.Classic.cs | `FloorIsLava.LavaBuildBTests` (lava_build: classic, ops per floor) | FIL-04 | S | VM |
| P4-FIL-06 | game.gd 726-733, 734-853 (collider parts of `_room`/`_slab`/`_lids`), 921-970, 1366-1455 (`_f_roof`) | port/core/FloorIsLava/LavaBuild.Shell.cs | `FloorIsLava.LavaBuildCTests` (lava_build: shell, roof, lids) | FIL-04 | S | VM |
| P4-FIL-07 **DONE** | game.gd 458-526 (data + hashes), 546-629 `_commit`, 690-725 | port/core/FloorIsLava/LavaBuild.Commit.cs | `FloorIsLava.LavaBuiltHashTests`: layout_hash + built_hash for 21 seeds, Tol.Exact | FIL-05, FIL-06 | S | VM |
| P4-FIL-08 | lab lava_decoys 3622-3754 (`_lab_decoys`, `_ways_of`, `_reach`, `_rect_dist`, `_decoy_leak`) as checks on FIL-07's output | port/core/FloorIsLava/LavaChecks.cs | `FloorIsLava.LavaDecoysTests` (every floor of 21 seeds, the lab's FAIL rules) | FIL-07 | S | VM |
| P4-FIL-09 **DONE** (LavaPaceTests not written: lab lava_pace still uncovered) | game.gd 95-162 consts, 1467-1514, 1515-1578 state reset, 1700-1793 (lava machine; `_surge`/`_open` as calls), lab `_lab_pace` 3389-3434 | port/core/FloorIsLava/LavaRules.cs | `FloorIsLava.LavaRulesATests` (lava_rules: schedule sessions) + `LavaPaceTests` (lab lava_pace bounds) | FIL-02 | S | VM |
| P4-FIL-10 **DONE** (gate needs FIL-11 too: passes from the FIL-11 commit) | game.gd 2100-2288, 2352-2436 (touch, hot-foot, toast, lurk, drag target, last perch, swap, dry spot, lurker bot) | port/core/FloorIsLava/LavaRules.Lurk.cs | `FloorIsLava.LavaRulesBTests` (lava_rules: touch sessions, engine calls in order) | FIL-09 | S | VM |
| P4-FIL-11 **DONE** | game.gd 1794-1881 real path (1859-1881), 1882-1956, 2070-2099, 2437-2573, 4876-4877 + 4907-4925 | port/core/FloorIsLava/LavaRules.Round.cs | `FloorIsLava.LavaRulesCTests` (lava_rules: floors, results, hud, unstuck) | FIL-09, FIL-10 | S | VM |
| P4-FIL-12 **DONE** | game.gd 164-219 KINDS/RAFT/FURN tables, 1598-1680 (which piece where), 1612-1636, 1957-2069 force maths (returns forces), 2659-2668 `lava_amb_db` | port/core/FloorIsLava/LavaFurniture.cs | `FloorIsLava.LavaFurnitureTests` (lava_rules: furniture) | FIL-09 | S | VM |
| P4-FIL-13 **DONE** | game.gd 2811-2863, 3117-3202 (plan, waits, gaps, nav grid/dir) | port/core/FloorIsLava/LavaBots.cs | `FloorIsLava.LavaBotsATests` (lava_bots: nav, plan) | FIL-03, FIL-07 | S | VM |
| P4-FIL-14 **DONE** | game.gd 2864-3116 `bot_input` | port/core/FloorIsLava/LavaBots.Input.cs | `FloorIsLava.LavaBotsBTests` (lava_bots: sessions; global rand via GodotGlobalRandom seeded) | FIL-13, FIL-10 | S | VM |
| P4-FIL-15 **DONE** (FloorIsLavaMode.cs, LavaBuilder.cs; FloorIsLavaLabTests.BuiltHash) | META 62-92, `_init` 319, cam 344-371, `build_static` 372-441, seed 442-457, `_build_layout` engine half 458-526; plays LavaBuild ops into colliders (climb layer + metas) and primitive meshes | Modes/FloorIsLava/FloorIsLavaMode.cs, LavaBuilder.cs | PlayMode `FloorIsLavaLabTests.BuiltHash` (built_hash of seed 0 / 3 seeds == golden) | FIL-07, S-FW, S-BLD, S-CLIMB | M | PC |
| P4-FIL-16 **DONE** (FloorIsLavaMode.Server.cs: mirrors + call drain) | server wiring: 1509-1514, 1579-1611, 1637-1680, 1681-1699, 1788-1793, 1957-2069 (apply forces), 2289-2351 (drag, splash prop, on_splat) | Modes/FloorIsLava/FloorIsLavaMode.Server.cs | PlayMode lava_float, lava_touch (FIL-20) | FIL-09..12, FIL-15, S-PROP, S-FX, S-AUD | M | PC |
| P4-FIL-17 **DONE, looks partial** (FloorIsLavaMode.Client.cs: LavaStateMsg 701, lids, lava plane; sounds tallied (LavaSfxMsg 703, Heard / SfxSent, fil_hatch per lid) and the ambience level in FloorIsLavaMode.Sfx.cs, VM 2026-12-10; spill / pants / eyes / bubbles TODO-L2, audio itself S-AUD) | client: 1456-1466, 2574-2658, 2669-2810 (state message, lava plane, lids swing, vis/light/pants/eyes/bubbles, ambience) | Modes/FloorIsLava/FloorIsLavaMode.Client.cs, Net/LavaStateMsg.cs | PlayMode lava_sfx (FIL-23) | FIL-16, S-NET, S-AUD, S-FX | M | PC |
| P4-FIL-18 **DONE** (LavaDecor.cs: boxes per record, no colliders) | decor.gd 1-1529 -> one coloured box per procgen record (+ `_dress` 630-689 for classic floors); real decor waits for the art pass | Modes/FloorIsLava/LavaDecor.cs | PlayMode `FloorIsLavaLabTests.DecorNoColliders` (decor adds no colliders: built_hash unchanged) | FIL-15 | S | PC |
| P4-FIL-19 **DONE** (exporter `tools/port_export/lava_critters.gd`, golden `port/golden/lava_critters`: plan 81 incl. the en_lab digest, sized 48, scale 5, near 5, cells 60 with a fake physics world; `LavaCritters.cs` ported: Plan + digest + Sized pass; Scale / Near / Cells wait on FIL-04..07 (their towers come from LavaBuild)) | enemies.gd 122-164, 559-652 (plan, room scale, sizes, near route, floor cells) | port/core/FloorIsLava/LavaCritters.cs (+ exporter area `lava_critters`, Claude, same card) | `FloorIsLava.LavaCrittersTests` (plan for 60 seeds x OFF/SOME/LOTS = en_lab digest 204) | FIL-07 | M | VM |
| P4-FIL-19b **DONE** (VM 2026-12-10: Modes/FloorIsLava/LavaEnemies.cs: the state machine, ground / fly moves on the session's rays, the 11-byte packet (LavaCritterMsg 704), the clients' table + placeholder bodies; wiring FloorIsLavaMode.Enemies.cs; models / clips are art) | enemies.gd 165-558, 653-1086 (state machine, ground/fly moves with rays, send/_c_en, models/anim) | Modes/FloorIsLava/LavaCritters.cs, Net/LavaCritterMsg.cs | PlayMode lava_en_* (FIL-27/28) | FIL-19, FIL-16, S-NET | L: split at 653 (sim 165-558 / moves+net+look 653-1086), 2 x M | PC |
| P4-FIL-20 **DONE** (LavaFloat, LavaTouch, LavaUnstuck) | labs lava_float, lava_touch, lava_unstuck (3223-3384, 3842-3861) | Tests/PlayMode/FloorIsLavaLabTests.cs | ports those 3 asserts | FIL-16 | S | PC |
| P4-FIL-21 **DONE** (lava_routes 22/22; lava_procgen: FloorIsLavaMode.Sweep.cs, tower 323777 22/22 = Godot. Found: Core LavaProcgen.Generate differs from procgen.gd on 11 of the 40 sweep seeds' floor attempts: Core L1-23b follow-up) | labs lava_routes, lava_procgen (3442-3567, 4553-4736) | FloorIsLavaLabTests.cs | ports them | FIL-14, FIL-16, S-CLIMB | M | PC |
| P4-FIL-22 **DONE** (LavaClimb, LavaClimb16: median 7 = Godot) | labs lava_climb, lava_climb_16 (1522-1525, 4876-4906, `_climb_stats` 4737) | FloorIsLavaLabTests.cs | the climb gates | FIL-21 | S | PC |
| P4-FIL-23 **DONE** (LavaSfx, LavaSfxNet, LavaCam (+ shared ModeBase.CamRoom / CameraRig room clamp): = Godot) | labs lava_sfx, lava_sfx_net, lava_cam (4410-4552, 3755-3841) | FloorIsLavaLabTests.cs | ports them | FIL-17, S-SMOKE | S | PC |
| P4-FIL-24 **DONE** (FloorIsLavaNetTests.LavaSeedNet, FloorIsLavaLabTests.FloorIsLavaSettings) | lab lava_seed_net (4812-4875) + floor_is_lava_settings | FloorIsLavaLabTests.cs | peers + late joiner agree; S-LAB-SETTINGS | FIL-15, S-SMOKE, S-LAB-SETTINGS | S | PC |
| P4-FIL-25 **DONE** (LavaMoves, LavaJumpFeel, FloorIsLavaNetTests.LavaJumpNet) | labs lava_moves, lava_jump_feel, lava_jump_net (3873-3898, 3945-4410) | FloorIsLavaLabTests.cs | move numbers / hop heights / net release | S-CLIMB, FIL-15 | M | PC |
| P4-FIL-26 **DONE** (LavaPkFeel, LavaPkReach, FloorIsLavaNetTests.LavaPkNet) | labs lava_pk_feel, lava_pk_net, lava_pk_reach (pk_lab.gd 1-643, reach_lab.gd 1-421) | FloorIsLavaLabTests.cs | climb feel, client = server, reach >= reach.gd best() | S-CLIMB, FIL-15 | L: split pk_lab (M) / reach_lab (M) | PC |
| P4-FIL-27 **DONE** (FloorIsLavaMode.EnLab.cs; LavaEnOff, LavaEnSpots, FloorIsLavaNetTests.LavaEnPlan: = Godot) | labs lava_en_plan, lava_en_spots, lava_en_off (en_lab.gd 215-358, 461-498) | FloorIsLavaLabTests.cs | ports them | FIL-19b | S | PC |
| P4-FIL-28 **DONE** (LavaEnClean, LavaClimbEn, FloorIsLavaNetTests.LavaEnNet: knock 2.59 m vs Godot 4.42 m (kinematic body, friction slide)) | labs lava_en_net, lava_en_clean, lava_climb_en (en_lab.gd 364-460, 499-569) | FloorIsLavaLabTests.cs | ports them | FIL-19b, FIL-22, S-SMOKE | S | PC |
| P4-FIL-29 | two-process smoke `--mode=floor_is_lava` (2 clients, generated tower) | S-SMOKE runner | smoke passes | all above | S | PC |
Notes: FIL-04/05/06 sit at about 250 lines each and are pure transcription; if the local model stalls, split them at a
floor boundary. Risk: the builders mix looks and colliders (`show` flags, `Net.dedicated` returns). The op list must keep
`show` so the PC side can skip meshes. `_build_layout` timing (decor_ms) is perf only. The critter files are the
likeliest to have moved since 42be3319.

---

### Backyard Paintball (`scripts/modes/paintball.gd`, 2,920 lines + pb_bots 445, pb_ui 497, pb_map 121, pb_grip 95, maps/* 1,617, pb_lab 1,329, pb_feel_lab 405; base mode.gd) - code PB
**Unity class:** `Modes/Paintball/PaintballMode.cs` (asmdef `SmuckoDome.Modes.Paintball`). **Order note:** #24. It is the first
shooter mode, so it is where S-SHOOT (hitscan/projectile with lag compensation, local shot, recoil) gets proven before
Deadline. It also brings world-button holds (the bucket) and code-built maps.
**Core rules:** done: `port/core/Paintball/Guns.cs` (L1-10, gun table, cone, hist; `PaintballGunsTests`), `Maps.cs` (L1-36, map
pick; `PaintballMapsTests`), `Core/Feel/WeaponFeel.cs`, `Core/Bots/Bots.cs` (BotRules). Missing: the round machine
(444-643), per-player combat state (654-1077, 1248-1275), the net codecs (1078-1198, 1959-1993, 2113-2156), the problems'
schedules (1338-1442, 1698-1823), prompts/hud/results (1875-1958) and bot pathing (pb_bots.gd 236-410). Note:
`spawn_point`/`home_dir`/`_deck_point` read `map.spawn_point`/`deck_point` (pb_map.gd 70-80) and `pb_map.nav`. The map
data (spawn/deck points, nav nodes) has to be dumped by the exporter from each maps/*.gd, or the Core card takes it as input.
**Split map (master 42be3319):**
| Lines | Functions | Goes to |
| --- | --- | --- |
| 1-218 | consts 42-88, vars 91-209 | Core PB-02 (consts) |
| 219-269 | `_init`, `spawn_data`, `spawn_point`, `home_dir`, `_deck_point`, `settings`, `wins_needed` | Core PB-02 |
| 270-332 | `build_static`, `level_key`, `_set_map`, `wb_pre`, `_build_buckets` | PC PB-09 |
| 333-376 | `on_button`, `button_enabled`, `button_refused`, `on_hold`, `led_text` | Core PB-02 (`on_hold` refill PB-04) |
| 377-429 | `_c_map` RPC, `on_spectator_joined`, `server_start`, `_respawn_hedges` | PC PB-09 |
| 430-555 | `_fresh`, `_ps`, `_start_round`, `_fill_teams` (bots: PC), `_end_round`, `alive_of`, `round_time` | Core PB-03 |
| 556-653 | `server_tick`, `_record_history` | Core PB-03 |
| 654-831 | `_tick_players`, `_tick_tramps`, `_tick_bounce`, `_heal` | Core PB-04 (tramp/bounce PC PB-14) |
| 832-1019 | `_muzzle`, `rtt_ms`, `_player_rids`, `_fire`, `paint_ray`, `shoot` | PC PB-12 (S-SHOOT) |
| 1020-1077 | `_wname`, `_damage`, `_eliminate` | Core PB-04 |
| 1078-1198 | tracers, `_tell_count`, `_hit_mark`, `_hurt_note`, `_sync`, `_net_count`, `_send_all/_to` | codecs Core PB-05; sends PC PB-15 |
| 1199-1337 | pickups, `_take`, balloons, `on_splat` | `_take` Core PB-04; rest PC PB-14 |
| 1338-1446 | problems begin/stop/tick, sprinklers, `jet_angle` | Core PB-06 |
| 1447-1613 | dog, `_marker_parts`, `gun_parts` | PC PB-13 |
| 1614-1697 | blower, mower | PC PB-14 |
| 1698-1823 | storm, `_bolt_spot`, supply | Core PB-06 |
| 1824-1874 | `on_player_spawned`, `on_player_fell`, `on_prop_fell`, `on_slap`, `is_over`, `bot_input` | PC PB-09 (is_over Core PB-03) |
| 1875-1958 | `prompt_for`, `hud`, `records_stats`, `results_text`, `_nm` | Core PB-02 |
| 1959-2181 | client RPC handlers (`_c_state`, `_on_my_state`, `_others_reload`, `_lab_heard`, `_c_board`, `_c_feed`, `_c_hm`, `_c_hurt`, `_c_rev`, `_c_tr`, `_c_wash`, `_c_clear`) | decode Core PB-05; view PC PB-15 |
| 2182-2352 | `Audio_at`, paint/streak mats, `_start_tracer`, `_land`, `_splat_at`, `_build_client_fx` | PC PB-16 |
| 2353-2487, 2820-2850 | `_me`, `local_buttons`, `_process`, `_make_grip`, `_scale_head`, `_exit_tree` | PC PB-16 |
| 2488-2819 | local shooter: `_local_shooter`, `my_spread`, `_gf_*`, `local_input_bits`, `_pb_local`, `_pb_in_flight`, `_pb_shoot`, `_headless`, `_pb_muzzle`, `_c_refuse` | `my_spread` Core PB-02; rest PC PB-17 (S-SHOOT) |
| 2851-2920 | `aim_shot` (space), `_seg_seg_dist`, `unstuck_point`, `unstuck_allowed` | aim_shot PC PB-12; rest Core PB-02 |
| pb_bots.gd 236-346, 374-410 | `_walkable`, `_links`, `_path`, `_near`, `_nearest_refill`, `_cover_spot` | Core PB-07 |
| pb_bots.gd 17-235, 347-373, 411-445 | `think`, `_go`, `_los` (ray 351), `_toward`, `_hover`, `_heckle` | PC PB-18 |
| pb_ui.gd 1-497 | HUD canvas: crosshair, hitmarker, hurt, numbers, health, ammo, top, feed, board | PC PB-19 (S-UI-MODE) |
| pb_map.gd, maps/pb_kit.gd, maps/{backyard,culdesac,park,site,mall}.gd | code-built levels | PC PB-10, PB-11 |
| pb_grip.gd 1-95 **DONE** (PC rig c3: Modes/Paintball/PbGrip.cs on the rig's bones via RigIk.IkWorld; BIG HEAD scales the Head bone; PaintballMode.TickGuns drives both; CharacterRigTests.PbGripOnRealBones) | marker grip IK | S-SHOOT / phase-3 IK (INVENTORY C) |

**Shared pieces used:** S-SHOOT (marker shots, lag comp, local shot, recoil), S-FW (teams, players, unstuck), S-BTN (bucket
hold, LED), S-BLD (maps), S-PROP (balloons, crates, hedges), S-FX (poof/splash/boom), S-AUD (pnt_* events), S-UI-MODE
(pb_ui), S-UI-HUD (hud), S-UI-RES (results_text), S-UI-PRE (map vote, settings 253), S-NET (12 messages), S-SMOKE,
S-LAB-SETTINGS, S-KIN (mower/dog movers), S-VOICE (none special).
**Scene and props:** `build_static` 270-283 -> `_set_map` 288-308 (instantiates `maps/<id>.gd` on pb_map.gd: `build` 62, `props`
66, `supports` 81, `cage` 99, `add_cover` 110; kit pb_kit.gd 17-414) + `_build_buckets` 318 (world buttons). Server entities:
hedges `_respawn_hedges` 412, pickups/crates `_spawn_pickup` 1226 (`gun_parts` 1589), water balloons 1276-1315, dog
`_spawn_dog` 1447, mower `_spawn_mower` 1652 (`"model": "car/tractor"`), storm bolts 1698, supply drops 1782, fill bots
`_fill_teams` 478. Client only: tracers/splats 2212-2299, rain/leaves/jets 2300-2352, gun models `_guns` + grip 2471, big
heads 2820, pb_ui canvas.
**Mode messages:** `_c_map` 377 -> `PbMapMsg`; `_c_state` 1958 (unreliable_ordered, bytes) -> `PbStateMsg`; `_c_board` 2053 ->
`PbBoardMsg`; `_c_feed` 2063 -> `PbFeedMsg`; `_c_hm` 2079 -> `PbHitMarkMsg`; `_c_hurt` 2092 -> `PbHurtMsg`; `_c_rev` 2106 ->
`PbReviveMsg`; `_c_tr` 2112 (unreliable, bytes) -> `PbTracersMsg`; `_c_wash` 2156 -> `PbWashMsg`; `_c_clear` 2167 -> `PbClearMsg`;
`_c_refuse` 2791 -> `PbRefuseMsg`; lab `_lab_heard` 2047 -> shared `LabSfxTallyMsg`.
**Labs:** (dispatch pb_lab.gd `tick` 42-56; `_mechanic` 227-282 spawns two enemies + a mate at 236-237)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| paintball, _1v1, _3v3, _bots, _bighead, _dog, _net | pb_lab.gd `_per_team` 57, `_spawn_dummies` 75, `_match` 96-146 | 147-176 | a winner, hits, >=2 rounds; bots: reloads>=3, cover, ADS; bighead grabbed; dog sent inside + immunity gap; net: <4000 B/s per client |
| paintball_map_{backyard,culdesac,park,site,mall,park_6v6,mall_6v6,park_8v8} | `_match` 96 (map from the lab name, maps.gd) | 167-175 | a full match ends in time, bots reach cover (>=2), nobody stuck >8 s |
| paintball_spread | `_mechanic` 236 | `_lab_spread` 451-509, ok 459 | ADS < 0.45 x hip, crouch < hip, moving > hip |
| paintball_aim | 236 | `_lab_aim` 510-557, ok 552 | >=11 body hits, aim offset < 0.25 |
| paintball_lag | 236 | `_lab_lag` 558-604, ok 597 | with lag comp >=8 hits; without <=1 |
| paintball_reload | 236, `_host_input` 204 | `_lab_reload` 605-678, ok 670 | mag/reserve steps [15,60] -> [20,55], refusals while reloading |
| paintball_elim | 236 | `_lab_elim` 679-741, ok 731 | HP steps 100..0 in 20s, out, feed entry, headshot damage |
| paintball_tramp_{backyard,culdesac} | 236 | `_lab_tramp` 839-903, ok 856 | trampolines bounce, no outs/knock-downs |
| paintball_storm | 236 | `_lab_storm` 904-961, ok 954 | >=20 bolts, never twice on a player inside BOLT_PLAYER_CD |
| paintball_bucket | 236, `_host_input` 206 | `_lab_bucket` 962-1036, ok 1027 | bucket hold refills reserve at BUCKET_RATE, zone limits |
| paintball_overtime | 236 | `_lab_overtime` 1037-1072, ok 1062 | overtime starts, HUD flag, damage tie-break winner, length <= OT_MAX |
| paintball_fill | `_lab_fill` 1073 | ok 1087 | a solo host gets one bot on the other team, contested |
| paintball_hitbox_culdesac | 236 | `_lab_hitbox` 283-437, ok 405 | paint rays skim the van's mesh within 10 cm; kerb shots clear the hood |
| paintball_sfx / paintball_sfx_net | 236 | `_lab_sfx` 1124-1218, `_sfx_net` 1219-1321, `_sfx_verdict` 1113-1119 | every pnt_* event plays at the right moment; the --join client hears them |
| paintball_gunfeel | pb_feel_lab.gd `tick` 36 | `_check` 160-237, `_end` 247-267 (FAIL 262) | client feel: TTK, pacing, predicted shots vs server under fake lag |
| paintball_settings | S-LAB-SETTINGS | scripts/round_settings_lab.gd | settings rows apply |
Shared harness labs run on this mode but belong to their groups: walls_/unstuck_/hitbox_paintball_*, team_id_paintball,
bots_paintball, bots_off_paintball, wbtn_paintball, profile_paintball, prematch_map_*, prematch_settings_*, records.
**Assets:** Models: maps via pb_kit (`survival/bucket`, `furniture/{table,loungeChair,trashcan,rugRectangle}`, `survival/box-large`,
`characters/character-male-d`, cars `pb_kit.car` 183), mower `car/tractor` 1652. All become **primitives** (pb_kit
`solid` already has a `fallback` box). Guns are `gun_parts` primitives already (1589). Sounds (import through S-AUD):
pnt_marker, pnt_slugger, pnt_splatter, pnt_hit, pnt_head, pnt_out, pnt_confirm, pnt_empty, pnt_reload, pnt_reload_done, plus the
fx kinds poof/splash/boom. Textures: paint splat/streak materials 2186-2210 become flat team-colour decals.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-PB-01 **done** | exporters `paintball_rules` (cut 219-269, 333-376, 430-653, 654-831, 1020-1077, 1248-1275, 1338-1446, 1698-1823, 1875-1958, 2520-2558, 2901-2920; fake players/game, seeded `_rng` + `seed(n)`, map spawn/deck/nav dumped per map) and `paintball_net` (byte codecs) | tools/port_export/paintball_rules.gd, paintball_net.gd | golden written | L1-10, L1-36 | M | VM |
| P4-PB-01b **done** | exporter `pb_bots` (pb_bots.gd 236-410 over each map's nav) | tools/port_export/pb_bots.gd | golden written | PB-01 (nav dump) | M | VM |
| P4-PB-02 **done** (Claude, after halo run 86k failed; map data in PaintballRules.Maps.cs, rules in PaintballRules.Misc.cs) | 42-88 consts, 219-269, 337-376, 430-443, 538-555, 1020-1023, 1875-1958, 2520-2558, 2901-2920 | port/core/Paintball/PaintballRules.cs | `Paintball.PaintballRulesATests` (paintball_rules: misc, hud, results, spread) | PB-01 | S | VM |
| P4-PB-03 **done** (Claude; Eliminate came with PB-04) | 444-477, 517-537, 556-653, 1862-1866 (round machine, overtime, problem order) | port/core/Paintball/PaintballRules.Round.cs | `Paintball.PaintballRulesBTests` (paintball_rules: 16 seeded matches, engine calls in order) | PB-02 | S | VM |
| P4-PB-04 **done** (Claude; the gate also needs PB-05's PaintballCodec.TellCount / HurtNote: verified 1/1 bit-exact with them filled, fails on their stubs until PB-05 merges) | 654-788, 820-831, 1024-1077, 1107-1127, 1248-1275, 349-364 (per-player state: reload, slide/dive timers, regen, damage, out, pickups, bucket refill) | port/core/Paintball/PaintballRules.Players.cs | `Paintball.PaintballRulesCTests` | PB-03 | M (body interface for slide/dive) | VM |
| P4-PB-05 **done** (Claude; halves follow Godot make_half_float: truncated mantissa, denormals -> 0; written out, netstandard2.1 has no System.Half. PB-04's PaintballRulesCTests now green) | 1078-1106, 1128-1198, 1959-1993, 2054-2063, 2113-2156 (decode halves) | port/core/Paintball/PaintballCodec.cs | `Paintball.PaintballCodecTests` (paintball_net: bytes both ways) | PB-01 | S | VM |
| P4-PB-06 **done** (Claude; dog/mower/"loose" props stay in Unity behind IPbProblemHooks) | 1338-1446, 1698-1823 (problem schedule, sprinkler jets, storm/bolt picks, supply) | port/core/Paintball/PaintballProblems.cs | `Paintball.PaintballProblemsTests` (+ lab paintball_storm's bolt_log rules) | PB-03 | S | VM |
| P4-PB-07 **done** (Claude; _near needs Godot's exact introsort tie order on >16 items: private port of sort_array.h in PbNav.cs, GdSort.Custom differs on ties) | pb_bots.gd 236-346, 374-410 | port/core/Paintball/PbNav.cs | `Paintball.PbNavTests` (pb_bots) | PB-01b | S | VM |
| P4-PB-08 | wiring for the Core cards: META/`_init` 219-231, mode hooks 1824-1874 | Modes/Paintball/PaintballMode.cs | compiles + `PaintballLabTests.Fill` (paintball_fill) | PB-02..06, S-FW | S | PC |
| P4-PB-09 | 270-332, 377-429 (+ `_fill_teams` 478-516 spawns) | Modes/Paintball/PaintballMode.Setup.cs | PlayMode paintball_fill | PB-08, S-BTN, S-BLD | S | PC |
| P4-PB-10 | pb_map.gd 1-121, maps/pb_kit.gd 17-164 | Modes/Paintball/Maps/PbMap.cs, PbKit.cs | walls_paintball_backyard | S-BLD | S | PC |
| P4-PB-10b | maps/pb_kit.gd 165-414 (solid, car, frame_wall, mound, many) | Modes/Paintball/Maps/PbKit.Props.cs | hitbox_paintball_culdesac | PB-10 | S | PC |
| P4-PB-11a..e | one card per map: backyard.gd 145, culdesac.gd 281, park.gd 263, site.gd 250, mall.gd 264 | Modes/Paintball/Maps/<Map>Map.cs | lab paintball_map_<map> + walls_paintball_<map> | PB-10b | 5 x S | PC |
| P4-PB-12 | 832-1019, 2851-2907 (server fire, paint_ray, shoot with lag comp, aim_shot) | Modes/Paintball/PaintballMode.Shoot.cs | PlayMode paintball_aim, paintball_lag | S-SHOOT, PB-04 | M | PC |
| P4-PB-13 | 1447-1613 (dog, gun parts) | Modes/Paintball/PaintballMode.Dog.cs | PlayMode paintball_dog | PB-06, S-KIN | S | PC |
| P4-PB-14 | 789-819, 1199-1247, 1276-1337, 1614-1697 (tramps, bounce, pickups, balloons, blower, mower) | Modes/Paintball/PaintballMode.Props.cs | PlayMode paintball_tramp_* | PB-06, S-PROP | S | PC |
| P4-PB-15 | message classes + view side of 1959-2181 | Net/Pb*Msg.cs, PaintballMode.Client.cs | PlayMode paintball_net (bps) | PB-05, S-NET | M | PC |
| P4-PB-16 | 2182-2487, 2820-2850 (tracers, splats, client fx, `_process`, grip, big heads) | PaintballMode.View.cs | PlayMode paintball_bighead | PB-15, S-FX | M | PC |
| P4-PB-17 | 2488-2819 (local shooter prediction, refusals) | PaintballMode.LocalShot.cs | PlayMode paintball_reload, paintball_gunfeel | S-SHOOT, PB-15 | M | PC |
| P4-PB-18 | pb_bots.gd 17-235, 347-373, 411-445 (think, go, los, heckle) | Modes/Paintball/PbBots.cs | PlayMode paintball_bots | PB-07, PB-12 | M | PC |
| P4-PB-19 | pb_ui.gd 1-232 (crosshair, hit marker, hurt, enemy under) / 233-497 (numbers, health, ammo, top, feed, board) | Modes/Paintball/PbUi.cs | PlayMode `PaintballLabTests.UiBinds` (hud fields shown) | S-UI-MODE, PB-15 | 2 x S | PC |
| P4-PB-20 | labs spread, aim, lag | Tests/PlayMode/PaintballLabTests.cs | ok 459 / 552 / 597 | PB-12 | S | PC |
| P4-PB-21 | labs reload, elim, bucket | PaintballLabTests.cs | ok 670 / 731 / 1027 | PB-17, PB-09 | S | PC |
| P4-PB-22 | labs storm, overtime, tramp_* | PaintballLabTests.cs | ok 954 / 1062 / 856 | PB-14, PB-03 | S | PC |
| P4-PB-23 | match labs (paintball, _1v1, _3v3, _bots, _bighead, _dog, _net) + paintball_map_* + paintball_fill | PaintballLabTests.cs | 147-176, 1087 | PB-18, PB-11 | M | PC |
| P4-PB-24 | labs hitbox_culdesac, sfx, sfx_net + paintball_settings | PaintballLabTests.cs | ok 405, verdict 1113 | PB-16, S-SMOKE, S-LAB-SETTINGS | S | PC |
| P4-PB-25 | lab paintball_gunfeel (pb_feel_lab.gd 1-405) | PaintballLabTests.cs | `_check` 160-237 | PB-17, S-SMOKE | M | PC |
| P4-PB-26 | two-process smoke `--mode=paintball` | S-SMOKE | passes | all | S | PC |
Notes: PB-04's `_tick_players` reads and writes the body (slide/dive velocity, crouch, on_floor). Give Core a small body
struct in and velocity edits out, or move 654-788 to the PC. Decide that in PB-01. The global-rand map decor
(culdesac/mall/park/site) is looks only, so there is no golden for it.
**Decision (PB-01, 2026-12-09): Core takes a small player-body class; the player tick stays in Core.** `PbBody`
(port/core/Paintball/PaintballTypes.cs) carries what `_tick_players` reads (Pos, Vel, AimFlat, Aim, Knocked, Mass,
InVehicle, HasCam, the on-floor/crouch inputs) and what it writes (Vel edits, Mods, ButtonMask, FaceAim, Facing,
LastV, AngVel added to); impulses, forces, knock-downs and respawns go out as ordered `PbState.Log` calls. Why: the
slide/dive/reload/regen timers are game rules that the golden sessions (paintball_rules `players`, 6 seeded sessions)
can pin down exactly, which they could not if 654-788 moved into a Unity MonoBehaviour (PlayMode tests only, no
golden). Core stays engine-free (no Rigidbody, only `System.Numerics`); the Unity mode copies the Rigidbody into
`PbBody` before the tick and applies it after, as Elevator's `ElvBody` does. The same pattern serves Deadline later.
Test classes for PB-02..07 are in port/tests/Paintball; each fails (NotImplementedException) until its card fills its
file correctly (the card gate: `run_checks.sh --locked "<Class>"`).

---

### Neighbor Siege (`scripts/modes/neighbor_siege.gd`, 3,200 lines, base mode.gd) - code NS
**Unity class:** `Modes/NeighborSiege/NeighborSiegeMode.cs` (asmdef `SmuckoDome.Modes.NeighborSiege`). **Order note:** #25, after
Paintball. It brings the first deterministic catapult arc that every peer draws (S-AIM), world-button shops, and the
net_flags sideband on kinematic entities (S-KIN snapshots must carry `net_flags`, docs/port/neighbor_siege.md "net_flags").
**Core rules:** nothing in port/core yet. Pure parts: yard geometry and ballistics 136-224 (`_shot` 186, `_vel_to` 196), slots
626-688, `_bucket` 960, `_reach` 1166, economy/tower 1252-1327 + 1439-1498, flags pack 1369-1385 and client decode
1691-1729, buttons/LEDs/prompts/hud/results 421-525 + 1818-1932 + 2932-2940, bots 3006-3195 (BotRules from Core/Bots).
Flight, landing, catching and snapping (857-936, 1127-1251, 689-836) run on engine bodies and metas, so they stay on the PC.
Global rand: 732, 1066 (spin), 841, 1320 (junk), 1536/1542 (respawn spot): the exporter seeds them.
**Split map (master 42be3319):**
| Lines | Functions | Goes to |
| --- | --- | --- |
| 1-120 | consts 19-88 (SLOTS 68, SHOP 71, UPGRADES 79), vars 90-118 | Core NS-02 |
| 121-247 | `_init`, `_f`, `_yard`, `_pivot`, `_base_yaw`, `_tower_pos`, `_upg_pos`, `_seat_pos`, `_dir`, `_arm_xf_y`, `_rest_bucket`, `_clamp_tgt`, `_shot`, `_vel_to`, `_g`, `_near2`, `_slot_pos`, `_shop_pos`, `spawn_data`, `home_dir`, `spawn_point`, `settings` | Core NS-02 |
| 248-420 | `build_static`, `_build_counter`, `_build_brace`, `_brace_post` | PC NS-07 |
| 421-548 | `_bkey`, `on_button`, `button_enabled`, `button_refused`, `button_lit`, `button_label`, `led_text`, `_led_tick`, `_say` | Core NS-03/04 (`_led_tick`/`_say` PC NS-08) |
| 549-625 | `server_start`, `_piece`, `_fort_kit` | PC NS-08 |
| 626-688 | `_count`, `_dims`, `_slot_xf`, `_free_slot`, `_at_tower` | Core NS-02 |
| 689-856 | `_snap`, `_piece_hp`, `_unslot`, `_hit_piece`, `_smash`, `on_use_held`, `_hands_tick`, `_ammo` | PC NS-08 |
| 857-1043 | `_ammo_contact`, `_burst`, `_shielded`, `_yaw`, `_aim_at_tgt`, `_aim_settled`, `_bucket`, `_read`, `_input_tick`, `_use_pressed`, `_gun_tick` | `_bucket` Core NS-02; rest PC NS-09 |
| 1044-1251 | `_fire`, `_cat_tick`, `_flight_tick`, `_fort_hits`, `_reach`, `_landed`, `_defend` | PC NS-09/10 (`_reach` Core) |
| 1252-1327 | `_buy`, `_upg_cost`, `_upgrade`, `_money_tick` | Core NS-03 |
| 1328-1438 | `_robot_tick`, `_sync_flags`, `_tower_tick`, `_roll_off` | `_sync_flags` Core NS-04; rest PC NS-10 |
| 1439-1498 | `_damage`, `_tower_down`, `_brace` | Core NS-03 |
| 1499-1564 | `server_tick`, `_home_tick`, `on_player_fell` | PC NS-10 |
| 1565-1817 | client arcs, ghosts, bars, `_cl_*`, `_process`, `_ghost_tick` | decode Core NS-04; draw PC NS-11 |
| 1818-1932 | `prompt_for`, `is_over`, `hud`, `results_text` | Core NS-04 |
| 1933-2801 | labs (`_lab_siege` dispatch 1933-1971, called from `server_tick` 1503) | PlayMode NS-13..17 |
| 2802-3005 | UI (`_sb`, `_lbl`, `_chip`, `_build_ui`, `_ui_vis`, `_exit_tree`, `_cl_role`, `_ui_tick`) | `_cl_role` Core NS-04; rest PC NS-12 |
| 3006-3200 | `bot_input`, `_bot_press`, `_bot_shop_pick`, `_bot_gun`, `_bot_catch`, `_bot_build`, `unstuck_allowed` | Core NS-05 |

**Shared pieces used:** S-KIN (turntable + arm kinematics, net_flags), S-AIM (the arc, ring, slot ghosts), S-BTN (MAN IT, SHOP,
UPGRADES, BRACE + LEDs), S-PROP (fort pieces, ammo, hit/HP), S-FW (WallIn, teams, players, unstuck), S-BLD (yards, counters,
`Build.surround`), S-FX (poof/tape/boom/splash/splat), S-AUD (fx sounds, click/clunk), S-UI-MODE (money/upgrade chips, phase box,
role chip), S-UI-HUD (tower bars), S-UI-RES (results_text), S-UI-PRE (settings 240), S-NET (no own messages), S-LAB-SETTINGS,
S-SMOKE.
**Scene and props:** `build_static` 248-335 (fence, barrier 32, yards, banners, tower + rubble 296-303, `Build.surround` 313-314),
`_build_counter` 336-399 (SHOP/UPGRADES buttons + LEDs + item models 364-381 + info cards 382-395), `_build_brace` 400-416.
`server_start` 549-601 spawns per team: the catapult turntable + arm as kinematics (`cats[t]` 572-573), fort kit `_fort_kit`
620 -> `_piece` 602 (props with "fort"/"slot" meta), junk `_ammo` 837 (props with "ammo" meta). Client only: arcs 1565, slot
ghosts 1600, HP bars 1628, UI 2838, gunner camera override 1776-1786.
**Mode messages:** none of its own (no `@rpc`). Its state rides on `net_flags` of the two kinematics (`_sync_flags` 1369-1385:
base bits 5-30, arm bits 1-21). S-KIN/S-NET must carry an int per kinematic entity in the snapshot. Buttons use S-BTN messages.
**Labs:** (dispatch `_lab_siege` 1933-1971 from `server_tick` 1503; `is_over` 1849-1852 is false for siege* labs)
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| siege / siege_solo / siege_aim | 1954-1955 -> `_lab_gunner` 2062 (aim corner 2064-2065, tire 2074) | 2096, 2123 (`_lab_track` 2034-2049) | walk to post, MAN IT, steer, fire: land_err small, tower dmg ~9-11 |
| siege_ride / siege_load / siege_toilet | 1970-1971 (default) -> `_lab_shot` 2127 | 2149-2154, 2180-2204 | rider not launched; melon loads + bursts; toilet flattens a full hut + splash |
| siege_fort | 1956 -> `_lab_fort` 2270 | 2310 | snapping with Use and on drop; the hut soaks the first hits |
| siege_hut | 1958 -> `_lab_hut` 2314 (`_lab_full_hut` 2225) | 2324 | a full hut takes far less tower damage than bare |
| siege_catch | 1966 -> `_lab_catch` 1980 | ok 2023, 2025 | a snapped piece rips off when grabbed; catch only when facing; a caught melon bursts |
| siege_robot | 1952 -> `_lab_robot` 2366 | 2378 | a wind-up robot marches and bonks the tower |
| siege_tower | 1962 -> `_lab_tower` 2385 | 2428 | damage table per ammo kind; synced HP bits 18-25 match; last HP falls, RED wins |
| siege_home | 1960 -> `_lab_home` 2328 | 2360 | three ways into the enemy yard all send you home fast, tower untouched |
| siege_upgrade | 1964 -> `_lab_upgrade` 2432 | ok 2457, 2459 | QUICK RELOAD, SPIKED, PATCH, refused rebuy, BRACE + refused second, via button presses |
| siege_buttons | 1948 -> `_lab_buttons` 2481 (`_lab_press` 2472) | ok 2595, 2603 | every button pickable; refusals change nothing; MAN IT pulls you on; a SHOP click never grabs the box |
| siege_1v1 / siege_3v3 | 1942 -> `_lab_match` 2652 | `_lab_end` 2767-2776 | scripted teams play until a tower falls or the bell |
| siege_bots | 1944 -> `_lab_bots_match` 2737 | ok 2762, 2776 | all-bot 3v3: huts built, both towers hit, upgrades bought |
| siege_settings | S-LAB-SETTINGS | scripts/round_settings_lab.gd | round_time row changes the clock |
Not ported (screenshots): siege_view, siege_gunview, siege_buttons_view (2607-2646). Shared harness labs: unstuck_siege,
walls_siege, team_id_siege, bots_siege.
**Assets:** Models: `food/watermelon` 364, `furniture/toilet` 371, bowling ball/robot/brick/spool/spiked box primitives
366-381, Kenney neighbourhood via `Build.surround`. All become primitives except where S-BLD already has a stand-in. Sounds: none of its
own. It uses the shared fx kinds (poof, tape, boom, splash, splat -> audio/<kind>/) and the S-BTN click/clunk. No textures.
**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-NS-01 **done** (note: `_sync_flags` 1369-1385 is filled by NS-03, the economy sessions need it) | exporter `siege_rules`: cut 19-247, 421-525, 626-688, 960-977, 1166-1176, 1252-1327, 1369-1385, 1439-1498, 1691-1729, 1818-1932, 2932-2940, 3006-3195; fake cats/bodies/players, recorded fx/announce/spawn, `seed(n)` | tools/port_export/siege_rules.gd | golden written | - | M | VM |
| P4-NS-02 **done** (Claude; bucket shape radius is (double)0.95f as Godot stores it) | consts 19-88, 136-247, 626-688, 960-977, 1166-1176 (geometry, `_shot`/`_vel_to` arc, slots, bucket, reach) | port/core/Modes/NeighborSiege/SiegeRules.cs + SiegeTypes.cs | `Modes.NeighborSiege.SiegeRulesATests` (siege_rules: geometry, arcs for 200 yaw/dist) | NS-01 | S | VM |
| P4-NS-03 **done** (Claude; BIG HIT only when not quiet and dmg >= 12, as Godot) | 421-466, 1252-1327, 1439-1498 (buttons -> buy/upgrade/brace, money, damage, tower down) | port/core/Modes/NeighborSiege/SiegeRules.Economy.cs | `Modes.NeighborSiege.SiegeRulesBTests` (sessions: presses, income, hits; calls in order) | NS-02 | S | VM |
| P4-NS-04 **done** (Claude) | 467-525, 1369-1385, 1691-1729, 1818-1932, 2932-2940 (flags pack/unpack, lit/label/LED, prompt, hud, results, role) | port/core/Modes/NeighborSiege/SiegeFlags.cs | `Modes.NeighborSiege.SiegeFlagsTests` (round trip + golden strings) | NS-03 | S | VM |
| P4-NS-05 **done** (Claude; pname_of approximated by the body name, see SiegeRules.Economy PNameOf) | 3006-3195 (bot roles, shop pick, gun aim, catch arc prediction, build) | port/core/Modes/NeighborSiege/SiegeBots.cs | `Modes.NeighborSiege.SiegeBotsTests` (siege_rules: bot scenes) | NS-02, Core/Bots | S | VM |
| P4-NS-06 | wiring: META/`_init` 121-135, settings 240, hooks to Core | Modes/NeighborSiege/NeighborSiegeMode.cs | compiles + siege_settings | NS-02..04, S-FW | S | PC |
| P4-NS-07 | 248-420 (yards, tower, counters, brace post) | NeighborSiegeMode.Build.cs | walls_siege + `SiegeLabTests.ButtonsExist` | S-BLD, S-BTN | S | PC |
| P4-NS-08 | 526-548, 549-625, 689-856 (LEDs, server_start, pieces, snap/unslot/hit/smash, held use, hands tick, ammo spawn) | NeighborSiegeMode.Fort.cs | PlayMode siege_fort | NS-07, S-PROP, S-KIN | M | PC |
| P4-NS-09 | 937-1126 (gunner read/pin input, aim, `_gun_tick`, `_fire`, `_cat_tick` arm swing) | NeighborSiegeMode.Catapult.cs | PlayMode siege, siege_aim | NS-08, S-KIN, S-AIM | M | PC |
| P4-NS-10 | 857-936, 1127-1251, 1328-1438, 1499-1564 (contacts, burst, flight, fort hits, landed, defend/catch, robot, tower tick, roll off, server_tick, home) | NeighborSiegeMode.Flight.cs | PlayMode siege_catch, siege_tower | NS-09 | L: split 857-936 + 1127-1251 (M) / 1328-1438 + 1499-1564 (S) | PC |
| P4-NS-11 | 1565-1817 (arcs, ghosts, bars, client find/me, `_process`, gunner camera, ghost tick) | NeighborSiegeMode.Client.cs | PlayMode `SiegeLabTests.ArcMatchesShot` (drawn landing == SiegeRules shot) | NS-04, S-AIM | S | PC |
| P4-NS-12 | 2802-3005 UI | NeighborSiegeMode.Ui.cs | PlayMode `SiegeLabTests.UiFromFlags` | NS-04, S-UI-MODE | S | PC |
| P4-NS-13 | labs siege, siege_solo, siege_aim (2034-2123) | Tests/PlayMode/SiegeLabTests.cs | 2096 / 2123 | NS-09, NS-10 | S | PC |
| P4-NS-14 | labs siege_ride, siege_load, siege_toilet (2127-2213) | SiegeLabTests.cs | 2204 | NS-10 | S | PC |
| P4-NS-15 | labs siege_fort, siege_hut, siege_catch (1980-2025, 2225-2324) | SiegeLabTests.cs | 2023 / 2310 / 2324 | NS-10 | S | PC |
| P4-NS-16 | labs siege_robot, siege_tower, siege_home (2328-2428) | SiegeLabTests.cs | 2360 / 2378 / 2428 | NS-10 | S | PC |
| P4-NS-17 | labs siege_upgrade, siege_buttons (2432-2603) | SiegeLabTests.cs | 2457 / 2595 | NS-07, NS-12, S-BTN | M | PC |
| P4-NS-18 | labs siege_1v1, siege_3v3, siege_bots (2652-2776) + siege_settings | SiegeLabTests.cs | 2762 / 2776 | NS-05, all PC | S | PC |
| P4-NS-19 | two-process smoke `--mode=siege` | S-SMOKE | passes | all | S | PC |
Notes: the arc is deterministic only if Unity's gravity equals `_g()` 206 (the project gravity 9.8) and junk flies without
drag (`_landed` 1178 turns damp back on afterwards). Without that, the drawn ring and the real landing drift apart (risk 2
in docs/port/neighbor_siege.md). The gunner's input pinning (`_read` 978, `_raw` 101) has to run before player movement:
it hooks the S-FW input order.

---

### DEADLINE (`games/deadline/game.gd`, 10,550 lines + crowd 968, floor 860, grid 183, gunlook 135, minimap 594, stings 108, gunfeel_lab 449; base round_mode.gd, own round machine) - code DL
**Unity class:** `Modes/Deadline/DeadlineMode.cs` (asmdef `SmuckoDome.Modes.Deadline`), partials per area (`DeadlineMode.Shoot.cs`, `.Client.cs`, `.Hud.cs`, ...); helpers `Crowd.cs`, `FloorBuild.cs`, `GunLook.cs`, `Minimap.cs` in the same folder. **Order note:** phase 6 (large). Needs S-SHOOT (predicted KinematicMover, local shot, recoil, hitmarker) and the Paintball arm IK (`pb_grip.gd`, game.gd:6170-6236) first. Core goes first and is big (31 VM cards); the engine class is then wiring of `Core.Deadline.DeadlineRules` through one `IDeadlineHost` (spawn/despawn, say, sfx, fx, hurt/knock players, ray queries, send messages) whose calls the exporters record.
**Core rules:** `port/core/Deadline/Grid.cs` (ported, golden area `deadline`: floor/build/doors/bfs/downhill/slide, `port/tests/Deadline/DeadlineGridTests.cs`, exporter `tools/port_export/deadline.gd`); `Floor.cs` partial (data rows 19-24, 33-98, 122-145 and cell_at/center/room_at/blocks 249-298). Missing pure logic: floor.gd tables 54-56, 103-247 and helpers 269-290, 300-415, 499-503, 564-581; game.gd consts 69-247 and roughly 4,300 lines of server rules (cards 05-07, 15-31); crowd.gd server sim 21-526; stings.gd synth 13-108; minimap.gd plan 119-165, 320-357. Global `randf`/`randi` (crowd x8, stings x2, game.gd box/drops/kinds) -> `Rng/GodotGlobalRandom.cs`, seeded by the exporters; `Floor.box_start`/`perk_order` use `Procgen/Seeded.cs`.
**Shared pieces used:** S-FW (WallIn, Players, PNameOf, unstuck), S-BLD (floor build), S-PROP (junk props, CEO desk props), S-BTN (every buy/use spot, LEDs, hover chips, hold FIX), S-SHOOT (hitscan, lag rewind, local shot, recoil), S-AIM (frag arc 5914-5930), S-NET (21 messages), S-AUD (dl_* events, 3D sfx, "tense" music), S-FX (poof, sparks, flame), S-VOICE (voice_fx 6842), S-UI-HUD (clock, timer, lines), S-UI-MODE (ammo, perk icons, tally, hitmarker, ADS), S-UI-RES (extra_results), S-UI-PRE (settings perks/level/bots), S-LAB-SETTINGS, S-SMOKE (two-process labs + smoke 7707-7727).
**Scene and props:** build_static game.gd:264-294 -> `Floor.build` floor.gd:433-860 (slabs, walls 582, doors 620, windows+boards 667, furniture 695, new rooms 791, balcony 821, security 838, outside 852), `_build_buttons` 2988-3085, Crowd node, overlay (client). Entities: junk props `game.spawn("prop", ..., {name, mass, parts, model})` 410-432 from Floor.JUNK 206-247; CEO desk props crowd_boss 4174-4219 (`furniture/desk`/`chairDesk` 4205); bot players `_lab_bot` 7735 / `_fill_squad` 593-622. The infected are NOT entities: crowd.gd server dicts + 10 Hz packet (483-526); clients draw them (528-968). Client-only: box/copier/egg/drops/traps visuals 4915-5187, elevator 5360-5429, board ghosts 5479-5512, lights 4671-4717, perk wear 4764-4804, held guns 6176-6236, minimap.
**Mode messages:** `_c_seed` 350 + `_c_seed_shuffle` 355 -> `DlSeedMsg`; `_c_mark` 4254 -> `DlMarkMsg`; `_c_private` 4400 -> `DlPrivateSayMsg`; `_c_sound` 4406 -> `DlSoundMsg`; `_c_sting` 4420 -> `DlStingMsg`; `_c_ui` 4447 -> `DlUiMsg`; `_c_state` 4632 -> `DlStateMsg` (unreliable ordered); `_c_earn` 4815 -> `DlEarnMsg`; `_c_shot` 4822 -> `DlShotMsg`; `_c_spray` 4889 -> `DlSprayMsg`; `_c_laser` 5190 -> `DlLaserMsg`; `_c_fax` 5222 -> `DlFaxMsg`; `_c_nade` 5241 -> `DlNadeMsg`; `_c_boom` 5260 -> `DlBoomMsg`; `_c_board` 5315 -> `DlBoardMsg`; `_c_refuse` 6659 -> `DlRefuseMsg`; `_c_fired` 6688 -> `DlFiredMsg`; `_c_hurt` 6702 -> `DlHurtMsg`; crowd.gd `_c_crowd` 527 -> `DlCrowdMsg` (unreliable ordered). Test-only (PlayMode test assembly): `_lab_seed_rep` 9773, `_lab_hc_rep` 10471, `_lab_hc_go` 10482, gunfeel_lab.gd `_rep` 331 / `_go` 339.

**Split map, game.gd (every function range; gaps are comments/consts):**
| Range(s) | What | Card |
| --- | --- | --- |
| 1-16, 69-247 | header, tuning consts, WEAPONS, GUN_SFX, ROLLS, COPY_NAMES, DROPS, PERK_INFO, enums, state vars | 01 |
| 17-56, 249-294, 342-357, 365-401, 405-448, 514-563 | META, _init, build_static, seed send, server_start, entries, junk, server_tick | 32 |
| 299-338, 361-371, 593-622, 822-919, 1093-1152 | perk shuffle/seed, level_key, spawn_point, fill squad, elevator tick, midnight, targets, wipe | 16 |
| 451-491, 571-582, 626-683, 813-814, 923-933, 1001-1016, 1049-1090, 1324-1334, 1374-1390, 1418-1419, 6834-6837, 9241-9256 | pstate, weapon/mag/res, prof_text, is_over, people, wave sizes, clock_text, kinds, speed, entries, swap, held, full_mag, unstuck | 05 |
| 494-509, 1200-1276, 1289-1319, 2930-2964, 3991-4004 | spawned/fell, players tick, ADS/sprint, use/revive tick, back to work | 18 |
| 686-800, 936-998, 1019-1045 | start/end round, elevator due/arrive, wave tick, spawn one, boss, CEO | 15 |
| 803-810, 1165-1197, 2988-3085, 3133-3139, 3174-3185, 3648-3658, 3943-3988 | elevator node, oob, build buttons, signs, place, door node, watch (spectate) | 36 |
| 1343-1371, 1397-1548 | spread, nade press, reload, fire tick, predicts, fx skip, refuse, melee press | 22 |
| 1579-1679, 1727-1831 | fire, fire_kind, gun sound, nades, boom, knock | 23 |
| 1554-1576, 1683-1722, 1834-1994 | melee target, cone, club, muzzle, cam_dir, aim, rids, shoot_line | 39 |
| 1995-2122, 2167-2202, 2340-2364 | head pos, ray sphere/cyl/zombie, wobble, history, view lag, seen, ceil clip, headshot, hit | 06 |
| 2137-2159, 2209-2335, 2368-2440 | cam_state, shot_blast, cam_shot, laser, shred, fax | 40 |
| 2446-2492 | roll, box price/pos/at/spots, sale | 05 (+47 lines, file `DeadlineRules.Box.cs`) |
| 2495-2729 | box, copier, unjam, gamble tick, egg, safe, promotion | 24 |
| 2738-2925 | voice tick, drops, traps, shafted, earn, spend | 25 |
| 3097-3129, 3143-3170, 3188-3389 | takers, yaw/face, box step, on_button, take_box, enabled, clock out, hold, boards, lit/label/chip | 26 |
| 3392-3609 | hover_info, box_price_cl, led_text (client text from `_cl`) | 28 |
| 3613-3646, 3661-3744 | pay/open door, perks, power, wall buys, give weapon | 27 |
| 3749-3930 | hurt, go down, down tick, revive, bench, balcony | 17 |
| 4009-4219 | crowd callbacks (tear board .. crowd_boss) | 19 |
| 4228-4243, 4262-4360, 6842-6937 | marks, crowd_died, CEO down, crowd rules, voice_fx, results, records, extra_results, pname_of | 20 |
| 4254-4259, 4367-4450, 4632-4664, 4807-4829 | message handlers, snd/fx/say helpers, state apply, earn/shot | 43 |
| 4454-4626 | broadcast payload, wcode, pack/unpack players, perk bits, extra state, box state, client box | 07 |
| 4671-4804, 4834-4907 | lights, down marks, perk wear, shot vis, flash, spray | 44 |
| 4915-5061 | box vis/node/anim, copier anim, cl_name | 45 |
| 5067-5300 | egg, drops, traps vis, laser/fax/nade/boom handlers | 46 |
| 5315-5554 | board handler, elevator vis, boards tick, ghosts, puff, _physics_process | 47 |
| 5559-5775 | prompt_for, local_input_bits, ensure actions, button_actions, downed near, hud | 48 |
| 5792-6016 | overlay, labels, nades arc, cam_bounds, ADS cam, tally | 49 |
| 6019-6166, 6241-6253, 6779-6831 | _process, draw fx, perk icons, power-ups | 50 |
| 6170-6236 | held guns, grip (pb_grip) | 35 |
| 6256-6470 | gun feel: ready, sound, echo, rtt, _gun_local, flew, in flight | 41 |
| 6473-6775 | gf shoot/reload/reconcile/muzzle/drawn/ray/melee, c_refuse/fired/hurt, gun frame, pitch, over target | 42 |
| 6948-7198 | bot_input, vary, _bot_input_raw | 29 |
| 7202-7341, 7382-7416 | gun score, wants, dry, owns, free hand, rides, train, flee, balcony, z spot, window | 30 |
| 7420-7607, 7690-7727 | spend goal, nade ok, press, spot, doors, perk index, room/door side, bot_go, drive bots | 31 |
| 7344-7379, 7592-7594, 7621-7687, 7735-7738 | team centre, heckle, bot pos, unwedge, clear line, wedge probe, lab bot | 51 |
| 7741-7848 | lab start/tick dispatch | 54 (harness) |
| 7854-10550 | labs | 10, 54-65 |
| 8194-8235, 8694-8851, 9995-10047 | deadline_squad (tuning), deadline_hud and _shot_scene (screenshots): not in META, not ported (re-make later as editor tools if wanted) | - |

**Helper files:** floor.gd 1-415 + 499-503 + 564-581 -> 03/04, 416-860 -> 33/34; grid.gd done; crowd.gd 21-482 -> 12/13, 483-604 (wire half) -> 14, 528-968 (visual half) -> 37/38; gunlook.gd -> 35; stings.gd -> 08; minimap.gd 119-165 + 320-357 -> 09, rest -> 52/53, lab 477-594 -> 61; gunfeel_lab.gd -> 65. COD_PARITY.md is a doc (no port).

**Labs** (`Tests/PlayMode/DeadlineLabTests.cs`; dispatch game.gd:7741-7848):
| Lab | Set-up (file:line) | Checks (file:line) | Asserts |
| --- | --- | --- | --- |
| deadline_down | game.gd:7744-7746 | 8485-8601 (result 8600) | hits -> down, crawl+fire, revive 4 s / 2 s with LAZARUS, interrupt, bleed out, back next hour, solo self-revive x3, all down = over |
| deadline_scale | 7795-7798 | 8606-8689 (8681) | rounds 1-10 at n=1/4/12/16: counts = count_for, <=24 alive, crowd packet <=400 B, snapshot chunks per tick |
| deadline_path | 7790-7793 | 7854-7892 map check, 7898-7985 (7912) | every room cell reached, each room has an entry, doors join their rooms, windows face out; coworkers reach a dummy <=25 s per door set, closed doors hold, none stuck 6 s, boards torn first |
| deadline_box | 7775-7778 | 7990-8072 (8068, 8071) | roll weights, box moves after 6-10 uses with refund, re-gift 8 s, copier 5 s, jam needs 3 slaps |
| deadline_trap | 7775-7778 | 8077-8117 (8116) | SHAFT kills pay the buyer; a shoved friend goes down, lands in the lobby, blame on the buyer |
| deadline_egg | 7775-7778 | 8121-8187 (8183, 8186) | 3 keycards -> safe -> 45 s upload -> PROMOTION; 3 radios -> dance |
| deadline_shift | 7747-7751 | 8241-8319 (8318) | 4 bots: power by r5, spin by r5, copier by r9, CEO killed, elevator at 5 PM, awards, workaholic stays/wiped |
| deadline_buttons | 7762-7764 | 8338-8469 (8361-8458, 8463/8466) | every button on its object with a walkable spot, does its job, refusals change nothing, one-sided doors, reach, hold FIX +$10, every LED has text |
| deadline_cod | 7762-7764 | 8860-9235 (8871, 9050, 9223, 9232) | clock + FIRE DRILL schedule, 2/3 slots, reload timing, headshots by camera ray, pay 50/100/130, box excludes held guns, surplus $10, <=4 drops, copy tray 15 s, filler bots |
| deadline_pad | 7768-7772 | 9269-9406, 9412-9513 (9512) | pad + keyboard map through local_input_bits: RT fire, RB melee, X reload/buy/revive, Y swap, LT ADS, LB throw, prompts name buttons |
| deadline_human | 7787-7789 (+ --join client 9815) | 9815-9988, 10205-10304, 10374-10468 (10465) | a real client aims the camera and clicks each machine; the server state changes; aim cases hit head/body zone |
| deadline_human_lag | 7787-7789 + --fake-lag | 10159-10175 doc, 10311-10371 trust, 10465 | rewind still hits movers, rocket over a wall hurts nobody behind, camera trust rules |
| deadline_spectate | 7779-7784 | 10053-10106 (10070, 10103) | down -> bleed out -> watch a teammate, LMB/RMB cycle, next hour back to work |
| deadline_elevator | 7779-7784 | 10113-10175 (10153) | 5 PM arrival, CLOCK OUT shuts doors, overtime goes on, returns 2 h later, all out ends the night |
| deadline_box_start / _perk_shuffle / _perk_fixed | 7799-7802, build_static 287-291, 299-321 | data 9571-9662; net 9667-9724 (9721); client 9729-9812 | 200 seeds: box start eligible + determinism + seed 0 classic; perk order validator; host, --join client and late joiner see the same box and perks |
| deadline_minimap | minimap.gd:485-498 | minimap.gd:521-594 (515/517) | blips for squad and infected, wall-occluded infected hidden, map transform |
| deadline_gunfeel | game.gd:281-285; gunfeel_lab.gd:139-171 | gunfeel_lab.gd:186-270, 279-297 | 11 steps (fire, miss, head, refuse, known, hold, reload, hurt, spread, wrong, down) at 60 ms lag: <=1 physics frame to effect, local shots = server shots, refusals cut |
| deadline_settings | S-LAB-SETTINGS | scripts/modes/round_settings_lab.gd | shared |

**Assets:** Models -> primitives: zombies/zombie-office + zombie-walker (crowd.gd:753-762; capsule + head sphere, keep the logical clip table walk/run/attack/hit/idle/crawl/die/grab/eat/sit as an animator contract), 16 weapons/* (gunlook.gd:19-39 LOOK; box/cylinder guns at the LOOK scale/rotation), furniture/desk/chairDesk/radio/toilet/trashcan, food/cake-birthday, survival/box(-large), wear/hardhat (floor.gd JUNK 206-247, DROPS game.gd:153-155). Perk machines, box, copier, elevator, boards are already Build primitives. Sounds to import (audio/*.ogg): 30 dl_* files (dl_bell, dl_down, dl_dryfire, dl_el_arrive/doors/leave, dl_explosion, dl_flame, dl_groan, dl_hammer, dl_heartbeat, dl_launcher, dl_lowammo, dl_magnum, dl_minigun, dl_pistol, dl_powerup, dl_reload_done/_start, dl_revive, dl_rifle, dl_rocket, dl_shotgun, dl_shuffle, dl_smg, dl_sniper, dl_spawn, dl_swipe, dl_tick, dl_zdeath); referenced with no file (fix or alias): dl_grab, dl_nade, dl_reload, dl_rooted, dl_shoulder, dl_sprint, dl_swap. Shared: impact, impact_heavy, splat, steam, ltw_zap, click. Stings are synthesized (stings.gd, card 08, no files). Texture: level.png (registry thumbnail only).

**Cards:**
| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-DL-01 **done** | game.gd:69-247 (consts, state), interface design from engine calls in 405-4360 | port/core/Deadline/DeadlineTables.cs, DeadlineState.cs, IDeadlineHost.cs | DeadlineTablesTests (const spot checks; 4 tests pass) | Grid/Floor (done) | M | VM |
| P4-DL-02 **done** | exporter: floor.gd helpers + game.gd statics/rays/wire + stings + minimap plan | tools/port_export/deadline_floor2.gd, deadline_rules.gd, deadline_wire.gd, deadline_stings.gd, deadline_map.gd (one file per area; shared `_deadline_game.gd` cuts game.gd) + golden (19 cases, export twice identical); stubs + tests for 03-09: DeadlineFloorTests (Tables / Helpers+Rules), DeadlineBasicsTests (Statics, Players, Picks, Box), DeadlineHitsTests (Rays, Wobble, Seen, Hits), DeadlineWireTests (Codes, Pack, State, ClBox), DeadlineStingsTests, DeadlineMapTests; fakes in port/tests/Deadline/DeadlineFakes.cs | golden files | 01 | M | VM |
| P4-DL-03 **done** (Claude, from the halo scratch reviewed against floor.gd; DeadlineFloorTests.Tables PASS) | floor.gd:54-56, 103-247 | port/core/Deadline/Floor.Tables.cs | DeadlineFloorTests.Tables (`deadline_floor2`) | 02 | S | VM |
| P4-DL-04 **done** (Claude, from the halo scratch; DeadlineFloorTests 3/3) | floor.gd:269-290, 300-415, 499-503, 564-581 | Floor.Rules.cs | DeadlineFloorTests.Rules (door_costs, 200 box_start seeds, perk_order/_ok, gaps) | 03, Procgen/Seeded | S | VM |
| P4-DL-05 **done** (Claude, from the halo scratch; DeadlineBasicsTests 4/4) | game.gd ranges of card 05 + 2446-2492 (~280, two files) | DeadlineRules.Basics.cs, DeadlineRules.Box.cs | DeadlineBasicsTests (`deadline_rules`) | 01, 02, 04 | S | VM |
| P4-DL-06 **done** (Claude, from the halo scratch; DeadlineHitsTests 4/4 in the full suite. Hits item #3 is red when the class runs alone: the no-camera Headshot draws BotRules.Skill's once-per-process salt, which the Godot export had already drawn) | game.gd:1995-2122, 2167-2202, 2340-2364 | DeadlineHits.cs (+ ZHistory) and DeadlineRules.Hits.cs (_headshot, _hit, _earn, _mark, _bot_vary) | DeadlineHitsTests (`deadline_rules` rays, wobble, seen, hits) | 01, 02 | S | VM |
| P4-DL-07 **done** (Claude, from the halo scratch; DeadlineWireTests 4/4) | game.gd:4454-4626 (payload build; the send stays engine) | DeadlineWire.cs | DeadlineWireTests (`deadline_wire` round-trip) | 05 | S | VM |
| P4-DL-08 **done** (Claude; DeadlineStingsTests PASS) | stings.gd:13-108 | Stings.cs (float PCM) | DeadlineStingsTests (`deadline_stings` sample hashes) | 02 | S | VM |
| P4-DL-09 **done** (Claude; DeadlineMapTests 3/3) | minimap.gd:119-165, 320-357 | MinimapPlan.cs (pixel grid, xform) | DeadlineMapTests (`deadline_map`) | 03 | S | VM |
| P4-DL-10 **done** (Claude; port/tests/Deadline/DeadlineDataLabTests.cs: MapCheck, DoorCosts, BoxStart, PerkFixed, PerkShuffle; 5/5 with halo's 03/04, red on their stubs) | game.gd:7854-7892, 9571-9662 (data halves of path/seed labs) | port/tests/Deadline/DeadlineDataLabTests.cs | itself (map problems empty; 200 seeds) | 04 | S | VM |
| P4-DL-11 **done** | exporter: crowd sim + round/downs sessions with fake host (records host calls) | tools/port_export/deadline_crowd.gd, deadline_round.gd, deadline_shift.gd, deadline_downs.gd, deadline_hooks.gd, deadline_deaths.gd, deadline_players.gd (areas of the same names; shims in _deadline_game.gd) + golden; stubs + gates: CrowdSim* (DeadlineCrowdTests), DeadlineRules.Round (DeadlineRoundTests), .Shift (DeadlineShiftTests), .Downs (DeadlineDownsTests), .CrowdHooks (DeadlineCrowdHookTests), .Deaths (DeadlineDeathsTests: deaths, voice, records), .Players (DeadlinePlayersTests). Calls into other cards go through DlSeams. Left to card 21's weapons area: _players_tick, _use_tick, _ads/_sprint ticks, _down_tick. Left to the engine mode (32): the seed RPC functions, _fill_squad, crowd_sees (ray), crowd_boss (props), results_text / extra_results (award) | golden | 01, 05 | M | VM |
| P4-DL-12 **done** (Claude, from the halo scratch; DeadlineCrowdTests PASS with the test's Flow sum as long) | crowd.gd:21-62, 64-263 | port/core/Deadline/CrowdSim.cs | DeadlineCrowdTests.Sessions (`deadline_crowd`; one session test gates 12+13+14 together) | 11, Grid | S | VM |
| P4-DL-13 **done** (Claude; CrowdSim.Move.cs; DeadlineCrowdTests 10/10 with a scratch 12 once the test's `cr.Flow.Sum()` (checked int, overflows on 7 items) sums as long: test fixed) | crowd.gd:264-482 | CrowdSim.Move.cs | DeadlineCrowdTests B | 12 | S | VM |
| P4-DL-14 **done** (Claude; CrowdWire.cs Send; same gate and test fix as 13) | crowd.gd:483-526 + decode half of 528-604 | CrowdWire.cs | DeadlineCrowdTests.Wire (12 B/coworker, <=400 B) | 12 | S | VM |
| P4-DL-15 **done** (Claude, from the halo scratch; DeadlineRoundTests PASS) | game.gd:686-800, 936-998, 1019-1045 | DeadlineRules.Round.cs (+ DlSeams) | DeadlineRoundTests.Sessions (`deadline_round`) | 11, 05 | S | VM |
| P4-DL-16 **done** (Claude; DeadlineShiftTests PASS with halo's 03-05/15) | 822-919, 1105-1152, 370-371 (the seed RPCs 299-357 and _fill_squad 593-622 are engine: card 32 / 51) | DeadlineRules.Shift.cs | DeadlineShiftTests.Sessions (`deadline_shift`) | 15 | S | VM |
| P4-DL-17 **done** (Claude, from the halo scratch; DeadlineDownsTests PASS) | 3749-3930 | DeadlineRules.Downs.cs | DeadlineDownsTests.Sessions (`deadline_downs`: _hurt, _go_down, _revive, _bench, _to_balcony; _down_tick 3832-3887 is stubbed here but gated with card 21's weapons area) | 11, 05 | S | VM |
| P4-DL-18 **done** (Claude; + PlayersTick / UseTick; DeadlinePlayersTests + DeadlineWeaponTests PASS with halo's helpers) | 494-509, 1266-1276, 2939-2964, 3991-4004 (1200-1259, 1289-1319, 2930-2936 stubbed here, gated by card 21's weapons area) | DeadlineRules.Players.cs | DeadlinePlayersTests.Sessions (`deadline_players`) | 17 | S | VM |
| P4-DL-19 **done** (Claude; DeadlineCrowdHookTests PASS with halo's helpers; CrowdBoss left to the engine mode: its thrown desk needs a launch velocity + metas) | 4009-4171 (crowd_sees 4137 and crowd_boss 4174-4219 stubbed, engine labs) | DeadlineRules.CrowdHooks.cs | DeadlineCrowdHookTests.Sessions (`deadline_hooks`) | 13, 17 | S | VM |
| P4-DL-20 **done** (Claude; DeadlineDeathsTests 3/3 with halo's 05/06) | 4262-4294, 6842-6858, 6885-6896 (results_text / extra_results need award(): card 32) | DeadlineRules.Deaths.cs | DeadlineDeathsTests (`deadline_deaths`: deaths, voice, records) | 19 | S | VM |
| P4-DL-21 **done** (areas `deadline_econ` (DeadlineRules.Gamble.cs + .Drops.cs; DeadlineEconTests gates 24 + 25), `deadline_weapons` (PlayersTick runs for real every frame; DeadlineRules.Weapons.cs + .Fire.cs; DeadlineWeaponTests gates 22 + 23 and the players' / use / down ticks of 17-18; the ray half of shooting is DlSeams, engine cards 39-40; grenades in flight need rays: engine labs) and `deadline_bots` (DeadlineBots.Wants.cs + .Goals.cs; DeadlineBotTests.Helpers gates 30 + 31). Buys (27) got its own area later (`deadline_buys`, DeadlineBuysTests). Not covered by a golden: buttons and text (26, 28: world-button presses, LEDs, chips and the client mirror) and bot_input (29: drives bodies through buttons and rays); their gates stay the engine labs (buttons 58, shift 57)) | exporter: weapons, economy/buttons/gamble, bots sessions | tools/port_export/deadline_econ.gd, deadline_weapons.gd, deadline_bots.gd + golden | golden | 15-20 | M | VM |
| P4-DL-22 **done** (Claude; DeadlineWeaponTests 40/40 with 23 + halo's helpers) | 1343-1371, 1397-1548 (+ ADS / sprint ticks 1289-1319) | DeadlineRules.Weapons.cs | DeadlineWeaponTests.Sessions (`deadline_weapons`, with 23 and the players' tick) | 21, Feel/WeaponFeel | S | VM |
| P4-DL-23 **done** | 1579-1679, 1727-1831 (grenades in flight: **done** by Claude in DeadlineRules.Nades.cs, area `deadline_nades`, DeadlineNadesTests PASS; the rest (Fire.cs) and _down_tick (DownTick in Downs.cs) **done** by Claude, DeadlineWeaponTests PASS with halo's helpers) | DeadlineRules.Fire.cs | DeadlineWeaponTests.Sessions | 22, 06 | S | VM |
| P4-DL-24 **done** (Claude; DeadlineEconTests 60/60 with 25 + halo's helpers; DlBody.SlapAnim added) | 2495-2729 (+ _box_step 3155-3170) | DeadlineRules.Gamble.cs | DeadlineEconTests.Sessions (`deadline_econ`, with 25) | 21, 05 | S | VM |
| P4-DL-25 **done** (Claude; with 24) | 2758-2925 | DeadlineRules.Drops.cs | DeadlineEconTests.Sessions (`deadline_econ`, with 24) | 24 | S | VM |
| P4-DL-26 **done** (Claude; area `deadline_buttons`, DeadlineButtonsTests: 60/60 verified with cards 03-06 helpers filled, fails on their stubs until halo's DL-03..06 merge) | 3097-3129, 3143-3170, 3188-3389 | DeadlineRules.Buttons.cs | DeadlineEconTests.Buttons | 24, 27 | S | VM |
| P4-DL-27 **done** (Claude; 80/80 only with the players' positions: deadline_buys.gd never writes "pos" and the test puts every body at (0, 1, 0): exporter + test fixed, deadline_buys re-exported with pos; 80/80) | 3613-3646, 3661-3744 | DeadlineRules.Buys.cs | DeadlineBuysTests.Sessions (`deadline_buys`, tools/port_export/deadline_buys.gd) | 21 | S | VM |
| P4-DL-28 **done** (Claude; area `deadline_text`, DeadlineTextTests: 120/120 verified with cards 03/04/07/27 helpers filled, green once those land) | 3392-3609 | DeadlineText.cs (hover chips, LED text from client mirror) | DeadlineEconTests.Text | 07, 27 | S | VM |
| P4-DL-29 **done** (Claude; new area `deadline_botinput` (tools/port_export/deadline_botinput.gd), DeadlineBots.Input.cs, DeadlineBotInputTests 80/80 with halo's helpers; BotInput returns DlBotInput {M, A, B} or null) | 6948-7198 | DeadlineBots.Wants.cs (BotInput stub) | engine labs (shift 57, buttons 58); no golden (button presses and rays) | 21, Bots/Bots.cs | S | VM |
| P4-DL-30 **done** (Claude; DeadlineBotTests.Helpers PASS with 31 + halo's helpers) | 7202-7341, 7382-7416 | DeadlineBots.Wants.cs | DeadlineBotTests.Helpers (`deadline_bots`, with 31) | 29 | S | VM |
| P4-DL-31 **done** (Claude; with 30; + ClearLine; TrainDir / BotGoals field types fixed) | 7420-7607 (minus _bot_press / _bot_press_ok: engine), 7690-7704 | DeadlineBots.Goals.cs | DeadlineBotTests.Helpers (`deadline_bots`, with 30) | 30 | S | VM |
| P4-DL-32 **DONE** (Unity, VM 2026-12-10: DeadlineMode.cs + .Host.cs (IDeadlineHost over PlayerBody views, write-back of Knocked / ButtonMask / FaceAim / SpeedMod) + .Seams.cs (DlEngineSeams + DlCrowdHooks: CrowdBoss) + .Results.cs; DeadlineLabTests.Boots: dedicated server + a real client) | game.gd ranges of card 32 + IDeadlineHost impl | Modes/Deadline/DeadlineMode.cs | DeadlineLabTests.Boots (S-SMOKE --mode=deadline) | 01-31, S-FW, S-PROP, S-UI-PRE | M | PC |
| P4-DL-33 **DONE** (placeholder: FloorBuild.cs, the Godot colliders as boxes) | floor.gd:416-500, 504-563, 582-694 | Modes/Deadline/FloorBuild.cs | DeadlineLabTests.Path (card 55) | 32, S-BLD | S | PC |
| P4-DL-34 partial (FloorBuild.cs: furniture colliders only; the dressing is art, tabled) | floor.gd:695-860 | FloorBuild.Dressing.cs | visual check + 55 | 33 | S | PC |
| P4-DL-35 | gunlook.gd:1-135, game.gd:6170-6236 | GunLook.cs, DeadlineMode.Hands.cs | gunfeel (65) | Paintball pb_grip | S | PC |
| P4-DL-36 **DONE** (DeadlineMode.Buttons.cs + the take volumes (_taker / take_box on the shared IWorldButtons ITakeVolumes), VM 2026-12-10; DeadlineFlowLabTests.Buttons, DeadlineRulesLabTests.TakeVolumes) | game.gd ranges of card 36 | DeadlineMode.Buttons.cs | Buttons lab (58) | 26, S-BTN | S | PC |
| P4-DL-37 **DONE** (placeholder: DeadlineMode.Client.cs ClCrowd: decode + lerp + capsule bodies) | crowd.gd:528-752 (visual half, lab_track, ambience, anim) | Modes/Deadline/Crowd.cs | Scale lab (54) | 14, S-AUD | S | PC |
| P4-DL-38 partial (capsule + head sphere; the clip table / anims are art) | crowd.gd:753-968 | Crowd.Visual.cs | Scale lab (54) | 37, S-FX | S | PC |
| P4-DL-39 **DONE** (DeadlineMode.Shoot.cs on S-SHOOT) | game.gd:1554-1576, 1683-1722, 1834-1994 | DeadlineMode.Shoot.cs | cod (59) headshot part | 23, S-SHOOT | M | PC |
| P4-DL-40 **DONE** (DeadlineMode.Shoot.cs: cam_state, cam_shot, shot_blast, laser, shred, fax; DeadlineNetLabTests.HumanLag) | 2137-2159, 2209-2335, 2368-2440 | DeadlineMode.CamShot.cs | human_lag (64) | 39 | M | PC |
| P4-DL-41 **DONE** (DeadlineMode.GunLocal.cs on GunPredict / LocalShot / Recoil / Hitmarker) | 6256-6470 | DeadlineMode.GunLocal.cs | gunfeel (65) | 39, S-SHOOT | M | PC |
| P4-DL-42 **DONE** (GunLocal.cs: reconcile, refuse / fired / hurt; DeadlineNetLabTests.GunFeel) | 6473-6775 (+ DlRefuse/Fired/Hurt msgs) | DeadlineMode.GunPredict.cs | gunfeel (65) | 41, S-NET | M | PC |
| P4-DL-43 **DONE** (DeadlineMessages.cs ids 621-641 + DeadlineMode.Net.cs) | 4254-4259, 4367-4450, 4632-4664, 4807-4829 (+ other Dl* message classes) | DeadlineMode.Net.cs, DeadlineMessages.cs | Seed net (62) | 07, S-NET | S | PC |
| P4-DL-44 partial (Client.cs: state mirror, doors, boards, tracers; lights / perk wear / down marks are art) | 4671-4804, 4834-4907 | DeadlineMode.Client.cs | spectate (61) | 43 | S | PC |
| P4-DL-45 | 4915-5061 | DeadlineMode.BoxVis.cs | box (56) | 43 | S | PC |
| P4-DL-46 | 5067-5300 | DeadlineMode.FxVis.cs | egg/trap (56) | 43, S-FX | S | PC |
| P4-DL-47 | 5315-5554 | DeadlineMode.Windows.cs | elevator (57), buttons hold FIX (58) | 43 | S | PC |
| P4-DL-48 partial (Client.cs IMGUI corners; prompt_for **done**: DeadlineMode.Prompt.cs, DeadlineRulesLabTests.Prompts) | 5559-5775 | DeadlineMode.Hud.cs | pad (60) | 28, S-UI-HUD | S | PC |
| P4-DL-49 | 5792-6016 | DeadlineMode.Overlay.cs | pad (60) | S-UI-MODE, S-AIM | S | PC |
| P4-DL-50 partial (_watch_tick: DeadlineMode.Watch.cs + shared CameraRig.WatchPeer; the rest of _process is looks) | 6019-6166, 6241-6253, 6779-6831 | DeadlineMode.Frame.cs | spectate (61) | 49 | S | PC |
| P4-DL-51 **DONE** (fill squad, unwedge, bot press / spot / aim in .Seams.cs + DeadlineMode.cs; the heckle pie pile not yet) | 7344-7379, 7592-7594, 7621-7687, 7735-7738 | DeadlineMode.Bots.cs | shift (57) | 31 | S | PC |
| P4-DL-52 **DONE** (VM 2026-12-10: Modes/Deadline/Minimap.cs data half on Core MinimapPlan) | minimap.gd:1-118, 166-319 | Modes/Deadline/Minimap.cs | minimap (61) | 09 | S | PC |
| P4-DL-53 **DONE** (Minimap.cs Draw: IMGUI placeholder radar; M cycles) | minimap.gd:358-476 | Minimap.Draw.cs | minimap (61) | 52 | S | PC |
| P4-DL-54 **DONE** (scale: DeadlineFlowLabTests.Scale; down: DeadlineRulesLabTests.Down, crawl distance diverges: Unity 0.39 m vs Godot 0.84 m, gated at 0.3) | labs down + scale (+ dispatch 7741-7848) | Tests/PlayMode/DeadlineLabTests.cs | ports 8485-8601, 8606-8689 | 32-38 | S | PC |
| P4-DL-55 **DONE** (DeadlineRulesLabTests.Path: 22 tests, = Godot) | lab path | same | 7898-7985 | 33, 37 | S | PC |
| P4-DL-56 **DONE** for the rules (DeadlineRulesLabTests.Box / .Trap / .Egg, = Godot; the visuals of 45/46 are art) | labs box + trap + egg | same | 7990-8187 | 45, 46 | S | PC |
| P4-DL-57 **DONE** (DeadlineFlowLabTests.Shift, .Elevator) | labs shift + elevator | same | 8241-8319, 10113-10175 | 47, 51 | S | PC |
| P4-DL-58 **DONE** (DeadlineFlowLabTests.Buttons, buys + placement over IWorldButtons.Keys: 93 buttons = Godot) | lab buttons | same | 8338-8469 | 36 | S | PC |
| P4-DL-59 **DONE** (DeadlineRulesLabTests.Cod, = Godot; the audio-variant check waits for S-AUD) | lab cod | same | 8860-9235 | 39-42 | M | PC |
| P4-DL-60 | lab pad | same | 9269-9562 | 48, 49 | M | PC |
| P4-DL-61 **DONE** (DeadlineRulesLabTests.Spectate, .Minimap: = Godot) | labs spectate + minimap | same | 10053-10106; minimap.gd 477-594 | 44, 50, 53 | S | PC |
| P4-DL-62 | labs box_start + perk_shuffle + perk_fixed (net halves) | same | 9667-9812 | 43, 10, S-SMOKE | M | PC |
| P4-DL-63 partial (aim0 / aim2 in DeadlineNetLabTests.HumanLag; the machine-clicking steps of deadline_human not ported) | lab human | same | 9815-9988, 10205-10304, 10374-10550 | 40, S-SMOKE | M | PC |
| P4-DL-64 **DONE** (DeadlineNetLabTests.HumanLag) | lab human_lag | same | 10159-10202, 10311-10371 | 63 | M | PC |
| P4-DL-65 **DONE** (DeadlineNetLabTests.GunFeel: 11/11 steps, matches Godot) | lab gunfeel | same (+ test-only messages) | gunfeel_lab.gd:1-449 | 41, 42 | M | PC |

Notes / risks: (1) Card 01 is the real design step: one `IDeadlineHost` and plain-state records so every exporter can record host calls in order; do it before any golden. (2) Global `randf` order matters in box rolls, kinds, drops and the crowd: exporters must seed the global generator per session and C# must draw in the same order (GodotGlobalRandom). (3) Shooting (39-42) depends on S-SHOOT's lag rewind and local-shot contract being stable; gunfeel and human_lag are the acceptance gates. (4) Five card rows bundle several ranges for one area (05, 16, 18, 26, 36); each stays at or under ~280 source lines. (5) The seven dl_* sounds referenced with no file are bugs in the source; alias them at import.

---

## 4. Not ported in phase 4

| What | Why | When |
| --- | --- | --- |
| games/duck_duck_goose, games/hose_down, games/ready_or_not, scripts/modes/hot_tub_rally.gd, scripts/modes/moving_day.gd | parked (scripts/modes/lobby.gd:703 PARKED; INVENTORY excludes them) | only if the owner un-parks one; then it gets a section here in the same shape |
| games/blackjack/game.gd, games/poker/game.gd (standalone modes) | out of the vote list since the tables moved to the casino (lobby.gd:699-703). Their rules are in Core (Blackjack/BlackjackRules.cs, Poker/Cards.cs + CardsPots.cs) and the casino tables use them | phase 5 (casino) |
| scripts/modes/bomb_squad.gd, scripts/modes/cart_derby.gd | not in the vote list (`--mode` only; INVENTORY "owner question") | ask the owner; drop if nobody misses them |
| scripts/modes/lunch_wars.gd (+ lunch_feel, lunch_heroes, lunch_items, lunch_ui), line_tower_wars.gd, team_line_tower_wars.gd (+ ltw_hud, ltw_race_card, ltw_sfx), kart_race.gd (+ scripts/modes/kart/*) | phase 6 large modes; each needs a split map like Deadline's (INVENTORY "Files over 2,500 lines") | split maps and cards: section 6.3-6.5 (2026-12-11) |
| The casino (scripts/lobby/casino*, 30 tables) | phase 5: table rules are in Core (L1-39), the area and fairness are Claude's | cards: section 6.2 (2026-12-11) |
| Yard pieces beyond the slice (scripts/lobby/toys.gd, courts.gd, throws.gd, titles.gd, yard.gd, the shop and the mirror) | the hub, not a game mode | cards: section 6.1 (2026-12-11); the vote is done (YARD-01/02) |
| Spectators, chat, kick / votekick, bug reports (scripts/spectator.gd, watch.gd, chat.gd, kick.gd, bugs.gd) | phase 3 network features, not modes | any time after phase 2; the `spectate_*` labs need S-UI-04 |

---

## 5. Totals

Counted from the card rows above (one row = one card; a row marked `S + S` or `M (split ...)` counts once,
by its first size; `VM, PC` rows count as VM+PC).

| Group | Cards | S VM | M VM | S PC | M PC | S VM+PC | M VM+PC | L |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| shared | 89 | 5 | 1 | 45 | 28 | 8 | 2 | 0 |
| TPL | 2 | 0 | 0 | 2 | 0 | 0 | 0 | 0 |
| SJ | 2 | 0 | 0 | 2 | 0 | 0 | 0 | 0 |
| DH | 8 | 2 | 0 | 5 | 1 | 0 | 0 | 0 |
| PP | 7 | 1 | 0 | 5 | 1 | 0 | 0 | 0 |
| BB | 10 | 2 | 0 | 5 | 3 | 0 | 0 | 0 |
| DA | 7 | 2 | 0 | 4 | 1 | 0 | 0 | 0 |
| YS | 8 | 2 | 0 | 5 | 1 | 0 | 0 | 0 |
| FB | 11 | 2 | 0 | 7 | 2 | 0 | 0 | 0 |
| LC | 13 | 2 | 1 | 8 | 2 | 0 | 0 | 0 |
| TUG | 11 | 2 | 0 | 5 | 4 | 0 | 0 | 0 |
| TB | 12 | 1 | 0 | 4 | 7 | 0 | 0 | 0 |
| FF | 11 | 1 | 0 | 4 | 6 | 0 | 0 | 0 |
| MOW | 9 | 3 | 0 | 3 | 3 | 0 | 0 | 0 |
| BUM | 10 | 2 | 2 | 3 | 3 | 0 | 0 | 0 |
| ELV | 14 | 0 | 3 | 5 | 6 | 0 | 0 | 0 |
| ART | 16 | 3 | 4 | 1 | 8 | 0 | 0 | 0 |
| GN | 16 | 6 | 1 | 7 | 2 | 0 | 0 | 0 |
| PH | 16 | 6 | 1 | 7 | 2 | 0 | 0 | 0 |
| CL | 16 | 5 | 1 | 8 | 2 | 0 | 0 | 0 |
| CC | 24 | 11 | 2 | 2 | 9 | 0 | 0 | 0 |
| BR | 23 | 11 | 2 | 3 | 7 | 0 | 0 | 0 |
| SEN | 30 | 14 | 2 | 3 | 11 | 0 | 0 | 0 |
| FIL | 30 | 11 | 4 | 8 | 5 | 0 | 0 | 2 |
| PB | 28 | 5 | 3 | 11 | 7 | 0 | 0 | 0 |
| NS | 19 | 4 | 1 | 10 | 3 | 0 | 0 | 1 |
| DL | 65 | 27 | 4 | 23 | 11 | 0 | 0 | 0 |
| **all** | **507** | **130** | **32** | **195** | **135** | **8** | **2** | **3** |

By size: S 333, M 169, L 3. By machine: VM 162, PC 335, both 10. Unparsed: 0.

---

## 6. The unported areas: the Yard, the casino, Lunch Wars, Tower Wars, kart (written 2026-12-11)

Written on the VM, Godot master 5b996229 / Unity `unity-first-open` 68b4f395, after a survey of the Godot code. These
areas used to be "phase 5 / phase 6" in section 4. The card format is the one in sections 0.2 and 3.0. Two machine
columns change meaning here:
- **PC-ok** marks a card the PC can take later. These cards stay clear of `KinematicMover`, `Rope` and the build
  helpers (`Build.*` / S-BLD). They are pure Core, UI, camera, data or rule-only tests.
- **VM** marks everything else, including the exporters, which are Claude's.

Owner rules that apply to every card below (memory notes, 2026-11-29 .. 12-05):
- **No floor pads.** Every interaction is an aim-and-LEFT-CLICK world button, and Space leaves a machine.
- **No on-screen instruction lines.** Info goes on the object (LED, sign) and rules go on the Tab card. Hover tooltips
  are the one exception, and only in Tower Wars.
- **The casino is fair.** No player can affect another player's game, bet, camera or outcome. Hijinks happen only at
  side spots such as the bar rail and the lounge.
- **Card tables seat 6**, with a button console per seat.
- **Adult theme**: no artificial suburban or kids limit. Only user-facing text changes; mode ids and files stay.
- **Names**: the first screen is the **SERVER**, the hub is **THE YARD**, and the pause menu's End match is **"Back to the
  yard"** (the host ends it for everyone; other players start a vote that needs more than half).
- **No simulation speed-up** in tests. Whole-match labs are `[Category("Slow")]`.

Order: **the Yard first** (it's where every session starts, and the casino hangs off it). Then the casino, Tower Wars,
kart and Lunch Wars. Each of the three big modes needs its exporter card done before any of its Core cards.

### 6.1 THE YARD (`scripts/modes/lobby.gd` 1,063 + `scripts/lobby/{yard 230, toys 730, courts 323, throws 235, titles 235, bots_board 84, part 153, yard_lab 445}` + `scripts/ui/vote_menu.gd` 916 + `scripts/ui/shop.gd` 295; base mode.gd) - code YARD

**Unity class:** `App/LobbyMode.cs` (mode id "lobby", title THE YARD). Partials and parts go in `App/Yard/`:
`Toys.cs`, `Courts.cs`, `Throws.cs`, `Titles.cs`, `BotsBoard.cs`, the YardPart base from part.gd, and
`YardLabs.cs`.

**Already done:**
- **The SERVER first screen and the room browser.** `App/ServerScreen` + Core `BrowserClient` / `ServerList`;
  ServerScreenTests 3/3, BrowserClientTests 7/7.
- **"Back to the yard".** GameSession's end vote, `EndVoteTime` 30 s, the "wants to go BACK TO THE YARD" announce;
  UiScreenTests, ResultsLabTests.
- **The pre-match screen** (PrematchLabTests). The results card ends on the yard.
- **The vote (YARD-01/02, this session).** It is now Core `port/core/Yard/YardVote.cs`, bit-exact against golden
  `yard_vote` (tools/port_export/yard_vote.gd; Yard.YardVoteTests 4/4).
  - Covers: cast, the names, LENGTH, player ranges with NEEDS / MAX notes, TOWER WARS types, filters, Random votes,
    PARKED, Start now, the tally (20 s window, 5 s countdown), the winner, the host's pick, `last_played`.
  - `LobbyMode` forwards to it. `YardVote.Installed` (port-only) keeps games the build doesn't have out of the list.
- **Used by the yard and already in Core:** the party ledger and Hall of Fame `board_text`
  (Economy.cs `PartyLedger`), the wallet, cosmetics catalogue and shop rules (`WalletRules`, `Players/Cosmetics.cs`),
  `TeamPlanner` (team_mix), and `BotRules.VoteOk` / `Wander`.

**Done 2026-12-11 (second session):** YARD-03, 05, 06 (Core, golden yard_games), YARD-10, 11, 12, 14, 15, 18 (Unity), and
most of 13 and 19. A Unity client starts in THE YARD after the SERVER screen, walks the real yard, votes, and comes back
to it after a match. PropBody now combines bounce as Maximum (Godot adds the two bounces; against the level that is the
prop's own: Average halved it). The hoop's real throws pass (PC; a lab difference, not the hold pose). Open: the PC-ok UI
cards 08, 16, 20 (07, 09, 17 and 17b came from the PC: VoteMenuTests 5/5, YardBotsBoxTests 1/1,
ShopPanelTests 4/4, WalletNetTests 2/2).

**Core still missing (pure):** (all done now: see above)
- `titles.gd:28-57` `pick` (champion crown and dunce cap from the ledger).
- The yard games' scoring:
  - `courts.gd` hoop streak and swish: 107-176.
  - `courts.gd` bowling `_pin_down` / `_count`: 177-275.
  - `throws.gd` cornhole: `_on_board` / `_landed` 125-160, 21 to win.
  - `throws.gd` cans: `_can_down` / `_cans_down` 161-173.
- `toys.gd` rule numbers and checks:
  - Balloon rise by count: RISE / MAX_H / FALL_V :19-22.
  - Paint ammo and refill: :23-25.
  - RPG cooldown and blast falloff: :26-29.
  - Blower cone: :30-31.
  - Idle / abandon / flip timers: :13-18.
- `lobby.gd:993-1016` `hud()` rows. `lobby.gd:948-966` `prompt_for` minus the casino.

**Must be Unity:**
- The yard scene (lobby.gd:75-165, yard.gd), the fence colliders, and the 45 m hard walls (:160-165).
- Tree trunk hulls (`model_hull.gd` trunk; lab hitbox_trees_lobby).
- The props, garage vehicles, rack toys, trampoline and kiddie pool.
- The hats on bodies, the boards and labels, and the vote menu, shop and mirror UI.
- Unstuck, using physics queries.

**The wardrobe:** lobby.gd:186 WARDROBE is a floor pad with "press Use to change your look" (:134-136). Owner rule:
it becomes a MIRROR world button (aim + LMB) that opens the look editor. The floating hint goes.

**Shared pieces used:**
- S-FW: unstuck, bots wander, lab timeline FW-12.
- S-BLD: ground, fence, house, garage, track, court, lane; models become primitives through BLD-05.
- S-PROP: balls, pins, boxes, beanbags, cans, balloons, paint marker, RPG rockets.
- S-VEH: garage karts and carts.
- S-BTN: BOTS box, MIRROR.
- S-AIM: hoop / bowl / cornhole throws.
- S-KIN: balloon lift and trampoline launch on the player body.
- S-FX, S-AUD (yard playlist), S-UI-HUD, S-UI-05 (Tab card), S-NET (vote / shop messages; VoteMsg exists),
  S-VOICE (casino drunk voices, through the casino).

**Labs:**

| Lab | Set-up (file:line) | Checks | Asserts |
| --- | --- | --- | --- |
| vote, vote_hoststart | lobby.gd:203-205, 214-226 | 870-877 | DONE: LobbyLabTests.Vote / VoteHostStart |
| vote_window, vote_start, vote_override, vote_random | lobby.gd:206-212, 227-239 | 870-877 | closes after 20 s with an AFK voter; Start with no votes loads a random game; the host's Start-now pick overrides a running countdown; random:Teams never repeats the last game. The rules are in golden yard_vote. The PlayMode tests prove the wiring. |
| vote_towers, vote_order (vote_show) | lobby.gd:334-387, 390-471 | in-function | one TOWER WARS entry, voter-picked type, ranges, LONG excluded from Random, Poker/Blackjack out; the VOTED row ordering on the menu (UI) |
| crown (crown_show) | lobby.gd:494-552 (481-492) | in-function | crown and dunce follow the party ledger |
| team_mix | lobby.gd:266-328 | in-function | 10 team games for 8 players: no identical back-to-back teams, few repeated pairs |
| shop | lobby.gd:557-624 | in-function | buy, refusal, take off, re-wear, earn, the wallet survives a reload |
| fitting | lobby.gd:627-657 | screenshot | wearables on dummies (manual) |
| yard_kart / balloon / rpg / paint / hoop / bowl / cornhole / cans / cleanup | yard_lab.gd:79-427 (timeline :23-62) | `_report` :53 | each toy and game works; cleanup sends toys home |
| shared | walls_lobby, unstuck_lobby, hitbox_trees_lobby, perf_yard, feel_lobby, profile_lobby, mirror_looks, endmatch, endvote, kick, votekick, prematch_practice_yard(vote) | - | section-1 cards; endmatch / endvote are done (UiScreenTests) |

**Cards:**

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-YARD-01 **DONE** | lobby.gd:6-42, 660-938, bots.gd:85, mode.gd:283-295 | tools/port_export/yard_vote.gd, golden yard_vote, YardVote stubs + tests | Yard.YardVoteTests (failing on stubs) | - | M | VM |
| P4-YARD-02 **DONE** | same | port/core/Yard/YardVote.cs + LobbyMode wiring | YardVoteTests 4/4; LobbyLabTests 3/3 | 01 | M | VM |
| P4-YARD-03 **DONE** | (titles: done in YARD-04) courts.gd:107-275 rules; throws.gd:125-173; toys.gd:13-31 consts + idle rules; lobby.gd:948-1016 hud/prompt | exporter area yard_games + stubs | goldens written (tools/port_export/yard_games.gd: 9 cases, 15 MB, two runs give the same bytes) | 01 | M | VM |
| P4-YARD-04 **DONE** | titles.gd:28-57 | Core/Yard/Titles.cs (exporter tools/port_export/yard_titles.gd, done with it) | Yard.TitlesTests 1/1 | - | S | PC-ok |
| P4-YARD-05 **DONE** | the courts/throws/toys rule parts above | Core/Yard/YardGames.cs (consts), CourtRules.cs, ThrowRules.cs, ToyRules.cs, YardBody.cs (YardBody + IYardWorld), YardOps.cs | golden yard_games: Yard.YardGamesTests 7/7 | 03 | S | PC-ok |
| P4-YARD-06 **DONE** | lobby.gd:993-1016 hud, :948-966 prompt_for (no casino), :941-945 | Core/Yard/YardHud.cs + LobbyMode.Hud / PromptFor | golden yard_games (hud rows): Yard.YardHudTests 2/2 | 03 | S | PC-ok |
| P4-YARD-07 **DONE (PC)** | vote_menu.gd 1-916 | Game/UI/VoteMenu.cs + .uxml (grid, filter chips, LENGTH / range tags from YardVote, VOTED row, TOWER WARS type pick, Start now) | PlayMode vote_order / vote_towers (UI half) | 02, S-UI-00 | M | PC-ok |
| P4-YARD-08 | lobby.gd:203-239 lab gates, :334-471 | Tests/PlayMode/LobbyLabTests (+ vote_window, vote_start, vote_override, vote_random, vote_towers) | itself | 02 | S | PC-ok |
| P4-YARD-09 **DONE (PC)** | bots_board.gd:1-84, bots.gd:48-60 on() | App/Yard/BotsBoard.cs (BOTS ON/OFF world button, stored per server; feeds YardVote.BotsOn and the filler) | bots_box lab | S-BTN | S | PC-ok |
| P4-YARD-10 **DONE** | lobby.gd:75-165, yard.gd 1-230 | LobbyMode.BuildStatic + App/Yard/YardLayout.cs (ground, fence colliders, hard walls, house, trees with trunk hulls, garage, track, court, lane) | walls_lobby, hitbox_trees_lobby (YardLabTests.Walls / HitboxTrees) | S-BLD | M | VM |
| P4-YARD-11 **DONE** | lobby.gd:167-183, part.gd 1-153 | LobbyMode.ServerStart props + App/Yard/YardPart.cs, YardWorld.cs (IYardWorld over the session), YardProps.cs (spawn data) | yard_cleanup (YardLabTests.Cleanup) | 10, S-PROP | S | VM |
| P4-YARD-12 **DONE** | toys.gd:1-365 | App/Yard/Toys.cs (garage karts, rack, respawn timers) | yard_kart (YardLabTests.Kart) | 05, 11, S-VEH | M | VM |
| P4-YARD-13 **DONE** | toys.gd:366-730 | Toys.cs (balloons lift, RPG, blower, trampoline, refill, pool wash) + Toys.Paint.cs (the paint marker on OnTool: shots, the nudge, splats and blobs drawn on every peer, the dry warning, the pool wash message; YardShotMsg / YardHitMsg / YardWashMsg = Lobby+1..3) | yard_balloon, yard_rpg, yard_paint (YardLabTests.Paint: shots 10, hits 10, nudge 1.37, blobs 10, ammo 15 / 25, dry warned; Godot nudge 1.39) | 12, S-KIN, S-AIM | M | VM |
| P4-YARD-14 **DONE** | courts.gd:1-323 | App/Yard/Courts.cs (hoop, bowling lane; board text kept server-side until 3D text) | yard_hoop (drop half), yard_bowl; the hoop's real throws pass (YardLabTests.HoopThrows, PC: throw_make 2, the searched errors 1.0 / 1.48 / 0.38 = Godot's; the gap was the lab, not S-HANDS: Godot's same-frame put + grab grips the centre (its ray sees the old physics state) and its lab sends no input, so the Unity lab now grips the centre and sends no aim frame) | 05, 11 | M | VM |
| P4-YARD-15 **DONE** | throws.gd:1-235 | App/Yard/Throws.cs (cornhole, cans) | yard_cornhole, yard_cans | 05, 11 | S | VM |
| P4-YARD-16 | titles.gd:60-235, lobby.gd:192-200 board | App/Yard/Titles.cs (hats on bodies), Hall of Fame board label | crown | 04 | S | PC-ok |
| P4-YARD-17 **DONE (PC)** | lobby.gd:134-140 wardrobe (pad becomes a MIRROR button), shop.gd 1-295, hud.gd mirror bits | App/Yard/Mirror.cs + Game/UI/ShopPanel.cs | shop, mirror_looks | S-BTN, S-UI-00 | M | PC-ok |
| P4-YARD-17b **DONE (PC)** (+ PC rig c4: the roster's outfit to every peer (PlayerRow.Outfit, Roster.Resync from _dress), the yard respawns a re-dressed body (GameSession.OnLookChanged), outfit / hat in the player's spawn data; Game/Entities/Wear.cs dresses the rig (Head / Chest anchors, models/wear via AssetSync) and lays the team tint; OutfitSyncTests, CharacterRigTests.WearOnRealBones) | net.gd:602-730 (wallet_hello, _wallet_open, shop_do, _dress, _pay_round, _send_wallet), wallet.gd:41-55 / 258-287 (token, keep_copy, my_copies) | Game/Economy/WalletNet.cs (WalletHello / ShopBuy / ShopWear / Wallet, ids 30-33), Game/Platform/UnityPlatform.cs (IFiles / ICrypto / IRunInfo / IClock), pay in ResultsFlow.Finish | shop (WalletNetTests.ShopLab = lobby.gd _shop_lab), reconnect + restore | 17, L1-26 | M | PC-ok (added 2026-12-11 by GameDev-v3: no card had the wallet layer) |
| P4-YARD-18 **DONE** | lobby.gd:1037-1063 unstuck_point (yard half), :968-988 hooks | LobbyMode (UnstuckPoint, Unstuck, OnSlap, OnTool, OnSplat) + ModeBase.SafeSpot / StandingSpot (mode.gd:762-797) | unstuck_lobby (YardLabTests.Unstuck) | 10 | S | VM |
| P4-YARD-19 **DONE** (PC: the hoop's real throws un-ignored, 13/13) | yard_lab.gd 1-445 | Tests/PlayMode/YardLabTests.cs (harness + 13 labs: trees, walls, unstuck, hoop drop + throws, bowl, cornhole, cans, kart, balloon, rpg, paint, cleanup) | itself | 12-15 | M | VM |
| P4-YARD-20 | lobby.gd:266-328, 494-552, 557-624 | LobbyLabTests (+ team_mix, crown, shop) | itself | 04, 16, 17 | S | PC-ok |

**Size:** 21 cards with 17b (16 done, 2 in part: 13, 19): 9 S and 11 M, 9 PC-ok. About 4,700 Godot lines become roughly 3,500 C# lines
(Core about 700, Unity about 2,000, tests about 800).

**Risks:**
- Balloon lift and the trampoline act on the player body, so they wait for S-KIN on the dynamic body.
- The karts in the garage need S-VEH.
- The yard used to hold 16.5k of 18.5k nodes because of the casino. The casino is now an on-demand sub-level (6.2),
  so YARD-10 must not build any casino geometry.

### 6.2 SMUCKO'S casino (`scripts/lobby/casino.gd` 1,857 + `casino_area.gd` 803 + `scripts/lobby/casino/*` 27,140 incl. 8,521 lab lines; a yard sub-level, not a mode) - code CAS

**Unity classes** (asmdef `SmuckoDome.Lobby.Casino`):
- `Lobby/Casino/CasinoArea.cs` is always present in the yard.
- `Lobby/Casino/Casino.cs` is built on demand.
- Each table is `Lobby/Casino/Tables/<Table>Table.cs`.

**Hook-in:**
- lobby.gd:
  - :48 (CasinoArea / CasinoLab nodes), :54-56, :72 `net_zones = true`.
  - :160-165 hard walls; :239-240 ticks `casino` only while it exists.
  - :972-980 slap and drunk voice, :1017-1020 Tab card, :1024-1063 zones / unstuck / seat release.
- The cellar doors are world buttons (casino_area.gd:180-200).
- The server builds the casino on the first `go_in` (:451-471).
- It frees the casino `IDLE_FREE` 45 s after the last player leaves, if no chips ride (cap `IDLE_MAX` 180 s; :36-37,
  :332-410).
- A client builds its own copy behind a fade, and only while it watches the casino zone (:495-526, :612-760).
  Snapshot zones exist already (SnapshotSystem.cs:17).

**Core already done:** 0 `NotImplementedException`, all with goldens.
- port/core/Casino `*Rules.cs` for 19 tables: roulette, craps, keno, wheel, hilo, slots, derby, pachinko, pegdrop,
  balloon, climb, cross, wing_machine, bar, cashier, cigars, lounge, cage, and pinball (PinballSim.A-E).
- Store.cs, Help.cs, Economy.cs `ChipsRules`, Blackjack/BlackjackRules.cs, Poker/Cards.cs + CardsPots.cs,
  Net/InterestZones.cs.

**Core still missing (pure):**
- blackjack.gd table flow: :69-130 seats, :229-290 bet / legal / split, :352-497 claim / deal / pay / gone.
- poker.gd hand engine: :456-690 seats / options / start, :754-1020 post / advance / act / timeout / streets /
  showdown / pay, :1074-1191 state / pack / unpack.
- casino.gd bank: :296-660 wallet / credit / spend / `try_bet` / held / settle / refund / leavers, :704-736 night save,
  :989-1002 pity.
- keypad.gd: :18-121, :160.
- layout.gd: :143-200 (at / inside / in_wing / in_back / on_door / slot_pos / stool_pos), plus casino_area.gd:171-178
  and :332-410 (idle timing).
- buttons.gd: :41-49, :311, :392-510 (reach / sight / rate / disabled / enter / refuse).
- fair.gd: :157-166, :188-258 (veil cone).

**Must be Unity:**
- Door buttons and fade; the room build (layout, wing, back room, decor).
- Button hulls, pick and highlight; keypad LEDs.
- Seats that pin bodies (casino.gd:1043-1112).
- The machine camera with self-hide (:1470-1700).
- The fair guard (collision exceptions, `touch_only`, fair.gd:44-166) and the client veil (:178-273).
- Every table's props and fx, the video wall, the Tab card, HUD pops, the High Rollers board.

**Done 2026-12-11 (VM):** CAS-09, 16, 17, 20, 35 and the server halves of 14 / 15, in `App/Casino/` (namespace
`SmuckoDome.App.Lobby`, in the App assembly: LobbyMode owns the area, so a separate asmdef would be circular). Labs
CasinoLabTests 4/4 against Godot headless (casino_door ramp_y 3.25 both; casino_area chips 500 back, closed after 5.0 s
vs 4.5 s; casino_buttons' blackjack half and refusals equal). A remote client gets no casino messages until it builds
its copy and sends s_ready (CasinoReadyMsg): that is CAS-10. Space leaving a machine is CbtnLeaveReq; the client sends it
with CAS-23, which also puts the leave hint on the machine's LED.

**Done 2026-12-11, second pass (VM):** CAS-12 / 13 (`CasinoRoom`: the main room, stairs, slot bank colliders, roulette
platform, corners, EARL'S, the Rec Room and the Back Room; colliders on every peer, the look only when `Build.Draws`),
CAS-11 (unstuck inside: the foot of the stairs, seat stood up, `Casino.LetGo`) and CAS-21 (`CasinoFair`, the server
guard). Labs against Godot headless: casino_layout (walkways all clear, blackjack zone 660 = 660, blocked none),
unstuck_casino (to [0, 1, -155.6], floor gap 0.85, equal), casino_fair_touch at the blackjack table (every value equal,
control slap 1.82 m vs 1.81). CAS-06 waits for its Core (no CasinoBank.cs on master yet; the bank lives in Casino.cs
until then) and CAS-37 for PokerTable's Core (still stubs on master).

**PC handoff (the client cards: CAS-10, the CAS-14 / 15 client half, CAS-19, CAS-22, CAS-23, CAS-24, CAS-25, CAS-36).**
Everything is in namespace `SmuckoDome.App.Lobby` (App assembly). Keep `CasinoButtons` and `CasinoKeypad` free of the
Build helpers; client looks go in new `*.Client.cs` files.
- The area (CAS-10): `CasinoArea.Make()` builds the casino (`Casino.Build` -> `CasinoRoom.BuildAll(Root)` + tables);
  `Shutdown()` frees it. Send `CasinoReadyMsg { Up = false }` once built (`Up = true`: unready); the server answers
  `CasinoReadyOkMsg` (`ReadyOk`) and only then sends casino messages (`PeerOk(pid)`). `CasinoZonesMsg` fills `Zones`
  (pids down there); `CasinoFadeMsg` counts in `Fades` (hook the fade there). `ZoneOfPeer` / `ZoneOfEntity` for the
  snapshot zones. The marquee chasers are built by `CasinoArea.BuildDoor`.
- Buttons, client half (CAS-14 / 15): picking is `CasinoButtons.Pick(o, dir, body)` (+ `Near`, `PosOf`, `Sight`,
  `SolidHit`); a button's GameObject carries `CasinoBtnTag.Key` ("tid|bid"). Send `CbtnPressReq {Tid, Bid}`,
  `CbtnEnterReq {Tid, Place}`, `CbtnLeaveReq` (Space), `CbtnHoverReq`. Subscribe on the client (in `CasinoArea.Build`'s
  `_subs` or your own): `CbtnPressedMsg` (dip), `CbtnEnteredMsg {Tid, Place, Bid}`, `CbtnOutMsg`, `CbtnPendMsg {Key, V}`
  (keypad LED), `CbtnFlashMsg`. `CbtnNopeMsg` already lands in `Casino.Nopes`.
- My state and results (CAS-19, CAS-24): `Casino.Me` (`CasinoMeMsg`: Chips, In, SeatTid / SeatIdx, Ban, Held per table),
  `Casino.LastResult` / `ResultsSeen` (`CasinoResultMsg {Tid, Pid, Stake, Pay}`, sent to everyone with the casino).
  The High Rollers board is the GameObject "HighRollers" under the casino root; `Help` (Core) has the table texts.
- The machine camera (CAS-23): enter = `CbtnEnteredMsg`, out = `CbtnOutMsg`, UNSTUCK = `CasinoLetGoMsg` ->
  `Casino.OnLetGo()` (a counter now: call `leave_machine` there). Space sends `CbtnLeaveReq`. Room constants for the
  framings are public on `CasinoRoom` (SlotMid, PachZ, Wheel, RouTable, Spin, Peg, BarX ..., Hilo ... Balloon).
- The veil (CAS-22): `Casino.Fair.IsGuarded(pid)`; `CasinoFair.Apart(a, b)` for labs.
- Fx and looks (CAS-25, CAS-36): `CasinoRoom.Glow / Shade / Neon / PointLight / VBox / VCyl / Ball / Ring` and the decor
  furniture (`Stool`, `ClubChair`, `Booth`, `LowTable`, `Pendant`, `Bottles`). Named nodes to animate: "Fan",
  "DiscoBall", "RecChaser0..15", "BackChaser0..29" (the neon labels are null until TODO-L2 3D text). Blackjack's felt:
  `BlackjackTable.Shown` (the last `BjStateMsg`, set by `OnState`) and `BjSeats.Spot / ConFrame / OnCon / TotalPos`.

**Done 2026-12-11, third pass (VM):** CAS-06 (the bank) and CAS-37's server and client state.
- The bank: `Casino.Bank` is the Core `CasinoBank`. `Casino.Bank.cs` prepares it before every call (online wallets as
  the same Wallet objects, lab-only accounts `lab<pid>` under LabChips / --casino-smoke, players, names, keys, the
  tables as `IBankTable`, the wallet files of gone players who still hold chips) and drains it after (files saved,
  wallets sent, GRANDMA pops, result rows started). `Casino.Escrow` / `Bets` / `Refunded` / `Saves` / `Rejected` read the
  bank. Free chips now follow the stacks (FreeHeld) like casino.gd.
- The poker table is `HoldemTable` (the Core class is `PokerTable`): its Core `Escrow` / `FreeHeld` ARE the bank's
  `"poker"` entries; Core logs (settles, credits, hole cards, LED flashes) are done after every call; the actor's keypad
  is mirrored when the turn moves (poker.gd:818, left out of the Core). `RigHoles` / `RigBoard` stack the next hand
  (labs, screenshots); `Audit` records every message. The client state (`Cs`, `MyHole`, the LED lines, `ButtonLit`,
  `FocusXf`, `Plaque`) is in HoldemTable.Client.cs.
- casino_poker: every Godot assert holds (buy-ins, WAITING, hand 1 THREE OF A KIND [[0,120]] stacks [620,940,140],
  hand 2 side pot [740,540,420], time outs [true,1,1,false,2], walk-away 520 back, sitting out, cash out, no leak, 13
  hole messages to their owners, 6000 = 6000). Differences: the wire is compact (57 broadcasts / 6.2 kB over 25.9 s vs
  Godot's 98 / 23.2 kB), and hands 3-5 are unrigged, so their stacks follow the seed.

**PC handoff (CAS-37 view, PC-ok) DONE (PC, 2026-12-17):** App/Casino/HoldemTable.View.cs: the cards (hole_xf / board_xf turned to MyPlace, dealt from the button in the deal's order, flipped, swept to the middle, laid out at once for a joiner; face_of), the turn rings pulsing gold / red under 6 s, the rail torus, the brass betting line, the lamp, button_label (BET BUTTON). The chips, pot, button, plaque and neon were already in HoldemTable.Chips.cs. CasinoNetTests.PokerFelt (3 real clients) + PokerFaceOf. The original brief: in a new `HoldemTable.View.cs` (keep HoldemTable.cs free of the Build helpers'
looks): poker.gd:1256-1426 + 1428-1446 + 296-344. The felt from `Cs` (`Pk.Unpack` shape: "h", "ph", "d", "a", "pot",
"b", "s" rows [pid, name, stack, bet, flags, last, cards, claim], "o", "t", "r") and `CardsOf(i)` (mine face up): hole
cards at `hole_xf` (port it: rim(i, -0.3), HOLE_SC 0.9), the board turned to `MyPlace()` (board_xf), cards slide out
from the dealer button and flip at the showdown (reuse `Card`), the pot pile + number at pot_pos, each place's bet pile
at bet_pos, the dealer disc at button_pos, the turn ring pulsing (red under 6 s, `TurnLeft()`), chips sliding to the
winners at "show", `Plaque` over the pot (the hand's name; 3D text TODO-L2), the rail torus and the betting line, the
POKER / NO-LIMIT HOLD'EM 10 / 20 neon, the lamp; `button_label` (RAISE reads BET before anyone bet). Test: a
CasinoNetTests.PokerFelt with a real client, like Felt.

**Done 2026-12-11, fourth pass (VM):** CAS-26 / 27 (slots), 28 (roulette), 29 (craps), 38 / 39 (EARL'S bar and the Buzz
meter), 40's lounge half (every seat, the jukebox; the humidor is CAS-40's cigar half), the night board's rows kept,
saved and paid (casino.gd:283-285, 702-757, 933-936), all server + client state in `App/Casino/` (namespace
`SmuckoDome.App.Lobby`). A table's own client RPCs are one message, `CasinoTableMsg` (Casino+25: table id, the Godot
method name, the args as Godot variants), routed to `CasinoTable.OnMsg`; tables send with `Bcast` / `ToPeerMsg`.
Labs against Godot headless (`--fixed-fps 60`, LAB_PORT 7871): casino_fair_touch now at slot machine 2 like Godot,
every value equal (reels kept, pays what it rolled, crate on the console "", the scratcher card_touch_only 1 /
thief 0 / 0, the spray 16 / 0 / 160), casino_tables' slots + roulette halves equal (1975, 2000, 16 / 500, 7500, 500,
net 50), casino_buttons' roulette part equal (held 10, taken, timer 3.0, disabled, 170), casino_dice (60 seeded
throws: 53 rolls / 5 no-roll / 0 unresolved, max 2.52 s; Godot 300: 281 / 9 / off 8, 3.53 s), casino_fair_dice equal,
drunk equal within tolerance (the vision and hangover parts are not here), casino_bar's rail half equal, casino_lounge
equal without the cigar step, casino_layout's zones equal for slots 960, blackjack 660, poker 676, roulette 416,
craps 192, bar_bell 80, bar_drink 590. Left out: shouting at Earl (S-VOICE's voice level), the next match's hangover
hiccups.

**PC handoff (the fourth pass's views, PC-ok; new `*.View.cs` / `.Client.cs` files, keep the server files free of
looks):**
- Slots (`SlotsTable.Client.cs`): per machine `Mc[i]` (`Pos[3]` reel positions in stops: draw the strips at
  `slots.gd` DRUM / R / STEP / REEL_Z, symbols = Kenney food models + the golden toilet on TILE colours, `_draw_reel`;
  `Anim` running = motion blur strips, `Last` = the landed result: `Lvl` 0..3 for the win effects (coins particles,
  bulbs flashing, the beacon spinning a SpotLight round the room on 2+, the warm glow), `Win` = the bouncing symbols,
  `NearMiss` = SO CLOSE! + trombone; the WIN read-out on the frame), the bulb ring chase (idle / spinning / win), the
  payline, the lever's tween on `_c_spin`, the paytable in chips at `Mc[i].Bet` with `JpShown` for the toilets, the
  JACKPOT neon over the bank (`JpShown`), the spray's chips (`SprayShown`, a MultiMesh bobbing), `_cabinet`'s real
  model (layout.gd MODELS slot_machine). Sounds slot_stop per reel, tick on the tease crawl.
- Roulette (`RouletteTable`): the wheel turning (`SpinT`, `SpinPocket`, roulette.gd:607-640: ease, the ball spiralling
  in, the idle drift), the stacks on the felt (`BetRows`, `_draw_stacks`: one spot per player per square, a chip per
  10, the bettor's colour, white edges), the felt's square labels, the console decks and brass trim, the payout
  plaque text.
- Craps (`CrapsTable`): the POINT puck (`Puck`), the felt's BACKYARD CRAPS paint, the console decks and their PAYS
  lines, the dice pips are already prop parts.
- EARL'S (`BarTable`): the rail's drink names and the bell's A ROUND FOR THE BAR, the ledges' tops and trims, the
  scratchers' floating text (`CardTexts`), the mugs' status (FULL / 2 SIPS LEFT ...: prop meta "state" / "status"), the
  drunk marks over heads (`Shown`: ~ / ~ ~ / @ @ / Z z z, foam), the snoring sound.
- THE LOUNGE (`LoungeTable`): the sit pose for `anim_override` "sit" (the rig), the jukebox's dressing (dome, records,
  neon tubes, grille, JUKEBOX neon), THE SNUG's dressing (lamp, picture, candle, neon), the Back Room's ashtrays.

**Done 2026-12-11, fifth pass (VM, written by four sub-agents from the Godot files and gated here one card at a time):**
CAS-30 (THE BIG SPIN), 31 (the Snail Derby), 32 / 33 (pachinko, the Peg Drop), 34 (the cashier window and the prize
counter), 40's cigar half (the humidor), 41 / 42 (COSMIC COOKOUT pinball), 43..46 (the Rec Room: WingMachine base, HI-LO,
KENO, BALLOON POP, TREEHOUSE CLIMB, CROSS THE STREET). Every casino table now runs on the Unity server with its client
state; CasinoLabTests 36/36 + CasinoNetTests 7/7. Labs vs Godot (LAB_PORTs 7872-7878): casino_games' spin and derby
halves, casino_buttons' spin stage, casino_fair_shared, casino_net's wheel, casino_cashier, the prize counter, casino_cigar
(+ casino_lounge's cigar step), casino_pachinko (per_bin = Godot's seed-31 counts), casino_pegdrop (natural = Godot's
seed-77 counts, 3000 drops), casino_derby_net's server half (Godot's own run fails: its client lags 1.3 s), the five
wing labs' button-only rounds (every chip count equal), casino_pinball (the bot's 20-game feature counts and weak RTP
equal) and casino_pinball_net (two real clients: server = prediction = view). casino_layout: every zone, each within
2% or one row of edge cells (derby 456 vs 448, the turned climb / cross 210 vs 196), spin_to_pachinko 15.9 and
spin_to_pegdrop 31.66 equal. Not wired yet (small CasinoTable / CasinoButtons.Client hooks): the Big Spin's whole-wheel
PLAY zone (`SpinTable.PlayZone`) and the cage's BUY / WEAR / OFF hover name (`CageTable.ButtonLabel`); the pinball's
control hint is `PinballTable.HintText(pad)` for the machine (the owner: on the DMD or the apron card, not the screen).

**Done 2026-12-11, sixth pass (VM; labs written by sub-agents from the Godot files, gated here one card at a time):**
- Hooks: `CasinoTable.PlayZone` (the Big Spin's whole wheel, the lounge's chairs and jukebox), `ZoneUseful` now picks
  through (buttons.gd:801-821), `PlayLabel` (lounge "[LMB] Sit", bar none), `ButtonLabel` (the cage's BUY / WEAR / OFF,
  the Rec Room's odds; upper-cased like Godot) in CasinoButtons.Client; CasinoLabTests.Hooks. The slots, roulette and
  craps console vantages now `Look = true` (Godot's `{"xf"}` focus_xf), like blackjack / derby / pachinko.
- CAS-18 (`Casino.Throttle.cs`): the client builds its copy in named steps under a 6 ms frame budget behind the fade
  (CasinoArea.MakeAsync / BuildSome; the server, host and prebuilt labs still build at once), the far-table throttle
  (casino.gd:1273-1345), and batch.gd's fold as `CasinoBatch` (StaticBatchingUtility.Combine; colliders untouched;
  nothing combined under -nographics, so the visual result still wants a graphics run).
- Labs (all vs Godot headless --fixed-fps 60, LAB_PORTs 7881-7884): casino_load (Slow; entities max 6 = 6, slot spins
  569 vs 570, pachinko 1638 = 1638, peg drops 450 = 450, 0 stuck, ~4.1 kB/player-s vs 4.9; `Casino.CountBytes` tally),
  casino_pay (every game's win = server = Me = wallet copy = file; derby by the real race, craps by CrapsRules +
  Settle), casino_hints / leave / enter (host labs driving the host's own client half; Unity has no 3D text yet, so
  hints scans every string the casino can show), casino_gone / quiet / fair / ride / net (fix_lab, pass_lab; the gone
  lab found a real bug: a result after a leaver's refund saved a fresh wallet over their file, now loaded first in
  Casino.Bank Prep), casino_area_batch (CasinoNetTests.AreaBatch: two real clients, batched vs direct builds have the
  same colliders). `Casino.Saves` no longer counts flushes of lab-only accounts (Godot's stats.saves never did).

**PC handoff (the fifth pass's views, PC-ok):**
- Big Spin (`SpinTable`): the upright 25-wedge disc (Layout / SegCol, brass dividers and pegs, labels, hub) turned by
  -ShownAngle about the room's X axis (a placeholder Disc now), the flapper, THE BIG SPIN marquee, the stand's segment
  names over the buttons and `Mine` per segment under them.
- Cashier (`CashierTable`): the booth (lit window, brass bars, CASHIER neon, the rates sign), BUY / CASH OUT labels.
- Prize counter (`CageTable`): the tinted prize models on the pegboard (`ModelNames()`, item Tint, at Spot(i) + (0, 1.45,
  -0.9)), name and price labels, the BUY / WEAR / OFF glyph per button (`CapOf(i)`), the YOUR CHIPS LED.
- Humidor (`CigarsTable`): the cabinet, glass lid, open box, CIGARS neon; per smoker (`Views`): a cigar on the head bone
  (Length, gold band, ash, ember emission Glow), a curling trail (T), a puff when PuffN goes up; all smoke on render
  layer 19, off my screen while `SmokeHidden`.
- Snail Derby (`DerbyTable`): the track (felt lanes per snail colour, rails, gate, checkered finish, FINISH neon,
  quarter posts), six snails at SnailPos(i, SnailD[i]) (shell Cols[i], tipped when SnailRest, wobble SnailWobble), the
  tote board (ToteHead / ToteRows / ToteCall), the photo flash (FlashPos / FlashE), the consoles' odds LEDs (OddsText)
  and MineText.
- Pachinko (`PachinkoTable`): three cabinets, brass pins (PachinkoRules.Pins), tulips (TulipWide / TulipLit), START
  glow, FEVER, steel balls from `Drawn` via BoardPoint, the top sign CabSign, ShakeZ, the POWER label.
- Peg Drop (`PegdropTable`): back panel, glass, slots by pay ("Nx"), dividers, pegs (PegdropRules.Pegs), PEG DROP neon,
  bowling balls from `Drawn` in the buyer's colour, the ghost marker (MarkerPos / MarkerOn).
- Rec Room (`WingMachine` + each): cabinets, the LED screen (LedText / LedCol), caps from GlyphText(bid), coin bursts
  (CoinBursts / CoinN), the marquee (Title); HI-LO's big card and history (BigCard / Deals / HistShown); KENO's board
  colours (NumCol), tray balls (BallsOut / Tray), the bubble, PayLines; CLIMB's tree, planks (PlankPos / PlankShown /
  PlankCol / PlankSnapped), RowText, the climber (KidAt / FallFrom / FallT); CROSS's street, LaneText, cosmetic traffic
  (never in WalkerLane), the walker and the BonkT show (the art direction's adult setting applies); BALLOON's tank, the
  balloon sized by Radius(ShownMult), scraps on Popped, the BoardText scoreboard with 22 bulbs, StationText per
  pedestal, the arch chasers RecChaser0..15.
- Pinball (`PinballTable(.Client)`): the cabinet (tilted body, rails, coin door, lockdown bar, side buttons pressing at
  FlipA, plunger by PullShown, backbox, GI and FlashLight), the playfield from PinballSim.Segs / Circs (bumpers b0-b2,
  B-U-N drops per DropsDown, GRILL saucer, flippers, SKY RAMP wire at RampAt, 43 inserts per LampLit with
  PinballSim.Lamps / LampCols), balls at BallAt[i] when BallOn[i], the backglass art, the orange DMD (`Dmd`), 26 chaser
  bulbs (Bulbs[k]), the GRILLMASTERS card (HsText); remove the placeholder BuildLooks / ShowLooks.

**Owner-rule conflict to settle:** casino.gd:1591-1632 draws a `{grab} press {jump} leave` chip row on screen. CAS-23
moves that hint onto the machine's LED. Confirm this with the owner when the card is taken.

**New shared pieces (add to section 1 when built; they are built here first):**
- **S-CBTN:** the casino place / button system. buttons.gd uses physics layer 23, places with enter / leave, PLAY zones
  on layer 22, and hover. It also includes keypad.gd. The owner wants it separate from the general S-BTN.
- **S-MCAM:** the machine camera: per-table `focus_xf`, self-hide render layer 20, Space releases.
- **S-SEAT:** seats that pin a body every tick, with stand-up clearance. These are not vehicles.
- **S-GUARD:** `touch_only` plus per-pair collision exceptions on PlayerBody (PhysX: `Physics.IgnoreCollision`).
- **S-SUBLVL:** an on-demand sub-level with a per-frame build budget (casino_area.gd:244-311 `BUILD_BUDGET_MS` 6,
  batch.gd).

**Shared pieces used:** S-FW-04, S-BLD-01..05, S-PROP, S-FX, S-AUD (casino music set), S-UI-HUD, S-UI-05, S-BTN
(doors), S-NET (MessageIds.Casino 140-219), S-VOICE-04 (drunk voices), S-SMOKE.

**Labs** (lab.sh:18 maps `casino_*` / `drunk` to the yard; dispatch casino_lab.gd:66-99, `LabTable` :32-48):

| Lab group | Set-up | Asserts |
| --- | --- | --- |
| casino_wallet / cashier / door | casino_lab.gd:230 / 388 / 531 | daily, pity, escrow, refused bets, teardown refund, signed backup, night payout; buy / cash-out caps; 86'd refused |
| drunk, casino_cigar | :594, :3298 | tipsy → wasted voice fx; cigar puffs |
| casino_odds / slots / tables / dice / games / spectacle | :699-1240 | RTP bands, slots over 400k spins, tables settle exactly, craps dice physics |
| casino_camera / ui / pacifico / layout | :1262-1650 | machine camera per table, layout zones |
| casino_pachinko / pegdrop / cards | :1663-2012 | ball games pay, blackjack card placement |
| casino_buttons | :2072-2548 | hover pick; refusals by range / sight / disabled / rate; keypad; Big Spin and a blackjack hand by buttons only |
| casino_poker | poker_lab.gd:80-368 | full hands, stacks conserved |
| casino_load / pay / hints / leave / enter | casino_lab.gd:2561-3289 | entity cap; every game pays through the server; **no floating how-to text**; LEAVE / UNSTUCK release the camera; enter-to-play; full places |
| casino_fair_touch / dice / places / shared / poker / view | fair_lab.gd:121-631 | **the fairness rule**: a guarded player can't be moved by slaps, grabs or throws; dice ignore players; nobody takes your place; shared tables wait for every rider; dumped free chips can't be cashed; another body in front of my camera is hidden on my screen only |
| casino_fair / gone / quiet | fix_lab.gd:106-404 | derby <= 95%, leavers never lose or double-paid, no note / announce |
| casino_ride / net | pass_lab.gd:80-277 | quitting can't beat the house; a 60-stack felt fits the state packet |
| casino_hilo / balloon / keno / climb / cross | wing_lab.gd:156-588 | RTP 92-96% over 200k rounds, button-only rounds pay exactly |
| casino_pinball / _net | pinball_lab.gd:80-584 | flipper, tunnel, plunger, multiball, tilt, RTP, fair |
| casino_lounge / bar / sign / selftag | lounge_lab.gd:98-658 | seats sit and stand clear, stool drinks, a slap knocks you off a lounge seat (the hijinks spot), jukebox |
| casino_drinks / cigar_net / derby_net | client_lab.gd:165-618 | a real client sees the same |
| casino_area / _net / _batch | casino_area_lab.gd:171-485, casino_batch_lab.gd:35-212 | built on enter, freed when idle with chips paid back; a client builds or unloads with its zone; a batched build equals a direct one |

**Cards:**

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-CAS-01 | the "Core still missing" ranges | tools/port_export/casino_tables.gd + CasinoTypes.cs + stubs + loaders | goldens written | - | M | VM |
| P4-CAS-02 **DONE** (halo, local model: BjSeats.cs + BjTable.cs + BjTable.Deal.cs; BjSeatsTests, BjTableTests, BjDealTests) | blackjack.gd:69-130, 229-497 | Core/Casino/BlackjackTable.cs | golden casino_blackjack | 01 | S | PC-ok |
| P4-CAS-03 / 04 / 05 | poker.gd:456-753 / 754-1058 / 1074-1198 | Core/Casino/PokerTable.A / .B / .Pack.cs | golden casino_poker (+ round-trip) | 01 | S, M, S | PC-ok |
| P4-CAS-06 **DONE** (Core: CasinoBank.Wallets / Chips / Bets / Settle / Leave, cards 153-157, Claude; App: Casino.Bank.cs bridges the live server to it, the bank's own fields replaced) | casino.gd:296-660, 704-736, 989-1002 | Core/Casino/CasinoBank.cs | golden casino_bank | 01 | M | PC-ok |
| P4-CAS-07 **DONE** (halo: CasinoLayout.cs, CasinoLayoutTests; AreaRules (casino_area.gd idle timing) is in CasinoArea.cs, CAS-09) | layout.gd:1-200; casino_area.gd:171-178, 332-410 | Core/Casino/CasinoLayout.cs, AreaRules.cs | golden | 01 | S | PC-ok |
| P4-CAS-08 **PART** (halo: Keypad.cs + Keypad.Rules.cs + ButtonRules.PlaceOf; KeypadTests, KeypadRulesTests. Open: buttons.gd reach / sight / rate checks, FairRules) | keypad.gd:18-121, 160; buttons.gd:41-49, 311, 392-510; fair.gd:157-166, 188-258 | Core/Casino/ButtonRules.cs, FairRules.cs | golden | 01 | S | PC-ok |
| P4-CAS-09 **DONE** (App/Casino/CasinoArea.cs; CasinoLabTests.Door / Area; LobbyMode NetZones on) | casino_area.gd:89-330, 383-595 | CasinoArea.cs (doors, go_in / out, build / free, zones) | casino_area | 07, S-BTN, S-SUBLVL | M | VM |
| P4-CAS-10 **DONE** (PC: App/Casino/CasinoArea.Client.cs: build behind the fade, s_ready resend, leave + unload grace, host hide, yard hidden, zone bodies hidden, marquee, the doors' 86'd LED (CasinoBanMsg, Casino+19; SendBan for Uncle Rick); UiRoot.Fade; CasinoNetTests.AreaNet. Not yet: the build budget (CAS-18), spectators, casino music) | casino_area.gd:597-800 | CasinoArea.Client.cs (fade, hide the yard, marquee LED) | casino_area_net | 09 | S | PC-ok |
| P4-CAS-11 **DONE** (LobbyMode.UnstuckPoint / Unstuck + Casino.LetGo; CasinoLabTests.Unstuck) | lobby.gd casino hooks (above) | LobbyMode.Casino.cs | unstuck_casino | 09, YARD-18 | S | VM |
| P4-CAS-12 / 13 **DONE** (App/Casino/CasinoRoom.cs + .Wing / .BackRoom / .Decor; CasinoLabTests.Layout) | layout.gd:201-487 / wing, back_room, decor | Casino/Layout.cs / Wing, BackRoom, Decor.cs | casino_layout / screenshot | 07, S-BLD | M, M | VM |
| P4-CAS-14 / 15 **DONE** (server halves: App/Casino/CasinoButtons.cs, CasinoKeypad.cs, CasinoMsgs.cs (VM); client halves (PC): CasinoButtons.Client.cs (PLAY zones, pick, hover sends, outline, dims, dips, predicted presses, enter / leave / walk-away, the server's messages, the prompt card) + CasinoKeypad.Client.cs (the LED's text and colour, BuildLed; letters wait for TODO-L2 3D text); CasinoNetTests.ButtonsClient. Not yet: tables' play_zone / zone_useful, blackjack's per-seat LED status (CAS-36)) | buttons.gd:87-600 / 600-938 + keypad.gd:122-253 | CasinoButtons.cs / .Client.cs + Keypad.cs (S-CBTN) | casino_buttons | 08 | M, M | PC-ok |
| P4-CAS-16 **DONE** (App/Casino/CasinoTable.cs) | table.gd:1-165 | CasinoTable.cs base | LabTable test | 14 | S | PC-ok |
| P4-CAS-17 **DONE** (App/Casino/Casino.cs: the bank, in / out, own state, results, room shell; night board and callouts open) / 18 | casino.gd:109-295, 893-1042, 1133-1206 / 185-228, 1273-1345 + batch.gd | Casino.cs / Casino.Throttle.cs (S-SUBLVL) | casino_door / casino_area_batch | 06, 12, 16 | M, M | VM |
| P4-CAS-19 **DONE** (PC: App/Casino/Casino.Results.cs: results with FxBatch / OwnFx / QuietPush, FxPos, my win in front of my camera, pops (CasinoPopMsg, Casino+20) + pop_head + the welcome / pity / LAST CALL! pops, callouts with the gap (BoardDirty for CAS-24); WinFx.cs entry points (the looks are CAS-25); CasinoNetTests.Results. Not yet: the wallet card's count-up (CAS-24), throw_out's 86'd! pop (no throw_out yet)) | casino.gd:557-600, 781-842 | Casino.Results.cs (pops on the machine, callouts) | casino_quiet | 17 | S | PC-ok |
| P4-CAS-20 **DONE** (Casino.cs seats; CasinoLabTests.Seats) | casino.gd:1043-1112 | Casino.Seats.cs (S-SEAT) | casino_lounge | 17 | S | VM |
| P4-CAS-21 **DONE** (App/Casino/CasinoFair.cs; CasinoLabTests.FairTouch) / 22 | fair.gd:44-176 / 178-273 | Fair.cs guard (S-GUARD) / Fair.Veil.cs | fair_touch / fair_view | 17 / 21 | M, S | VM / PC-ok |
| P4-CAS-23 **DONE** (PC: App/Casino/Casino.Camera.cs (focus per table: CasinoTable.FocusXf / CasinoFocus, blackjack's console vantage; {jump} / teleport / UNSTUCK / server out / walk-away leave; tables left keep their camera until entered again; my body on render layer 20 off my own camera; the leave hint on my place's keypad LED, no chip row) + Game/Camera/CameraRig.OverrideLook (S-MCAM: a vantage you look round from; CamPosition / Aim follow every override); CasinoNetTests.Camera. Not yet: other tables' focus_xf (their cards), my floating labels (TODO-L2 3D text), the fair veil unveil (CAS-22)) | casino.gd:1470-1700 | Casino.Camera.cs (S-MCAM; Space leaves; the leave hint goes on the LED) | casino_camera, casino_leave | 17 | M | PC-ok |
| P4-CAS-24 **DONE** (PC: App/Casino/Casino.Hud.cs: the High Rollers board (CasinoBoardMsg, Casino+21; every 3 s / at once on a callout, only when changed; joiners get it), Casino.Night (rows: CAS-06), the Tab card (Help per table here: LobbyMode.TabCard), the prompt line (LobbyMode.PromptFor inside; CasinoTable.Prompt / SeatPrompt), the indoor look (flat warm ambient, directional lights off, restored); Game/UI/WalletCard.cs (wallet_hud.gd model + UI Toolkit view, ClientUi: coins in the yard, chips down here, win flash); CasinoNetTests.Hud. Not yet: table game cards (panel), the buzz row (CAS-38), the board's letters (TODO-L2)) | casino.gd:1113-1132, 1207-1243, 1345-1470, 1716-1830; help.gd | Casino.Hud.cs (Tab card, High Rollers board) | casino_ui, casino_hints | S-UI-05 | M | PC-ok |
| P4-CAS-25 **DONE** (PC: WinFx.cs WinFxPlayer (3 cycling lamps, confetti 60 / 160 + 120, sounds; a loss's red pulse; self-freeing), StageTable.cs (karaoke: SING!, Boost for S-VOICE, the spotlight via CasinoStageMsg Casino+22, 3 tomato pies), Vision.cs (drunk vision model with vision.gd's clamps: rig roll / FOV, UiRoot.Drunk tint / vignette / black; fed Casino.MyBuzz / MyAsleep by CAS-38), Casino.Smoke.cs (--casino-smoke: --bot clients on lab chips, moved round, pressing); CasinoNetTests.Fx. Not yet: the rising numbers / words (TODO-L2 3D text), the screen shader's hue / double vision / blur (post-process), the voice boost itself (S-VOICE)) | win_fx.gd, vision.gd, stage.gd; casino.gd:843-892 | WinFx.cs, Vision.cs, Stage.cs | screenshot | 17 | M | PC-ok |
| P4-CAS-26..34 **DONE** (VM: SlotsTable(.Client), RouletteTable, CrapsTable, SpinTable, DerbyTable, PachinkoTable, PegdropTable, CageTable + CashierTable; CasinoLabTests.FairTouch / Tables / RouletteButtons / Dice / FairDice / Spin* / Derby* / Pachinko / Pegdrop / Cashier / Cage / Layout) | slots (x2), roulette, craps, wheel, derby, pachinko, pegdrop, cage + cashier | one table class each, view and props | that table's lab | 16 | M x 9 | VM |
| P4-CAS-35 **DONE** (App/Casino/BlackjackTable.cs, server + state; CasinoLabTests.Blackjack) / 36 **DONE** (PC: App/Casino/Card.cs (cards.gd: deal / slide / flip / sweep / dim, faces cut from the atlas, AssetSync copies games/blackjack/cards.png to External/Resources/Cards; ranks wait for TODO-L2) + BlackjackTable.Client.cs (card_xf / shoe / discard, the felt sync, totals, per-place LEDs, button_lit); CasinoNetTests.Felt) / 37 **DONE, server + client state** (VM: App/Casino/HoldemTable.cs + .Client.cs, PkStateWire / PkHoleMsg (Casino+23 / +24); CasinoLabTests.Poker vs Godot casino_poker; the felt's looks are the PC card below) | blackjack.gd:131-228, 498-735; poker.gd:114-455, 1199-1595 | BlackjackTable / PokerTable views (6 seats, a console each) | casino_cards, casino_poker | 02, 05, 16 | M x 3 | VM |
| P4-CAS-38..40 **DONE** (VM: BarTable, LoungeTable, CigarsTable; CasinoLabTests.Drunk / BarRail / Lounge / Cigar) | bar.gd (x2), cigars + lounge | BarTable.cs (the open hijinks rail), Cigars.cs, Lounge.cs | casino_bar, casino_drinks, casino_cigar, casino_lounge | 16, 20 | M x 3 | VM |
| P4-CAS-41..42 **DONE** (VM: PinballTable(.Client); CasinoLabTests.Pinball*) | pinball.gd 1-750 / 751-1497 | PinballTable.cs (over Core PinballSim) | casino_pinball | 16 | M x 2 | VM |
| P4-CAS-43..46 **DONE** (VM: WingMachine + Hilo / Keno / Balloon / Climb / CrossTable; CasinoLabTests.Wing*) | wing_machine; hilo + keno; balloon; climb + cross | Rec Room machines | wing_lab | 16 | S + M x 3 | VM |
| P4-CAS-47 | casino_lab.gd:1-229 | Tests/PlayMode/CasinoLabTests.cs harness | itself | S-RUN-04 | S | PC-ok |
| P4-CAS-48..56 | the lab rows above, one group per card | CasinoLabTests (+ fair / fix / pass) | itself | tables | M x 9 | VM |
| P4-CAS-57..60 | wing_lab, pinball_lab, lounge_lab, client_lab | WingLab, PinLab, LoungeLab, ClientLab tests | itself | 43-46, 41, 40 | M x 4 | VM |
| P4-CAS-61 | casino_area_lab.gd, casino_batch_lab.gd + smoke | CasinoAreaLabTests | itself | 09, 18 | M | VM |

**Size:** 61 cards, 18 of them PC-ok. They split into 8 Core (about 1,500 C# lines), 38 Unity (about 14,000 lines) and 15
lab cards (about 5,500 lines). That is roughly 21,000 lines.

**Risks:**
- Craps dice, pachinko, peg drop and the derby were tuned on Jolt.
- Fairness depends on per-pair exceptions (PhysX `IgnoreCollision` for every collider pair).
- The veil needs a per-camera layer cull.
- The sub-level must not stall the yard while it builds.

### 6.3 TOWER WARS: Line Tower Wars + Team Line Tower Wars (`line_tower_wars.gd` 5,064 + `team_line_tower_wars.gd` 5,192 + ltw_races.gd 431, ltw_sfx.gd 82, ui/ltw_hud.gd 1,686, ui/ltw_race_card.gd 354; base mode.gd) - code TW

**Unity classes:** `Modes/TowerWars/TowerWarsModeBase.cs` (the shared client: requests, cursor, HUD, race card,
sfx), plus `LtwMode.cs` and `TltwMode.cs` with partials per area. One vote entry: TOWER WARS, typed by its voters
(YardVote, done).

**The two files are sibling rewrites, not copies.** Only about 20% of lines match, and only 6 functions (44 lines) are
identical. What they really share is ltw_races.gd, ltw_hud.gd (one view-dict contract, :24-41), ltw_race_card.gd and
ltw_sfx.gd. They differ in three places:
- **Pathing:** LTW uses a float distance field to one EXIT cell (`compute_dist` 254-300). TLTW uses an integer BFS to
  the back row (`_flow` 863-885).
- **Towers:** LTW keeps towers in a byte grid that clients draw. TLTW makes them frozen props.
- **Units:** LTW uses `cd`. TLTW uses `rate` + `splash`.

The plan is a shared Core `TwGrid` (BFS / distance field over a set of exit cells) and `TwHits` (dot, amp, stun, chill,
chain, back, aura, haste, MULT), then per-mode rules.

**Owner decisions applied:**
- Builder races, every one unique: race 0 stays per mode (solo 5 gadgets, teams 4).
- No clock: both files already set `time_left = -1`.
- Sends are UI: drop the TLTW send pads (:80-81, :314, :1625, :1972) and LTW's driveway send board (:32-33).
- WC3 controls: a command card plus hotkeys, a ghost on the mouse, click to place, and hover tooltips (wanted).
- TLTW `_pace` speeds up the rules, which clashes with the no-speed-up rule. It stays a Core test parameter only;
  PlayMode match labs run at pace 1 and are Slow.

**Core already done:** `port/core/TowerWars/Races.cs` (430) + `RaceParts.cs` (494). These hold RACES, MULT, TOWERS,
BRANCH and RESEARCH for races 1-4, TeamTower / TeamBranch, SpecialLines, Shoots and Parts. Golden `tower_wars`
(9 files), 3 test classes.

**Core still missing:**
- Grid and maze: LTW 218-349, 2146; TLTW 276-331, 863-893, 1213-1261.
- Race-0 tables and pests: LTW 22-155, 674-760; TLTW 38-235, 346-422.
- Tower stats and targeting: LTW 1317-1531; TLTW 1363-1590.
- Waves, sends, income and stock: LTW 1101-1193, 1534-1596; TLTW 1593-1802 (HOA).
- Build, upgrade, branches, research, sell and work: LTW 873-1098; TLTW 894-913, 1013-1172.
- Match, elimination and race pick: LTW 460-672, 761-870, 1905-2016; TLTW 530-859, 2127-2208, 3945-4005.
- Bots: LTW 1607-1902; TLTW 1845-2124.
- Packing: LTW 2019-2106, 2225-2255; TLTW 2209-2253, 2263-2335, 3769-3912.
- HUD view dicts and tooltip text: LTW 2109-2195, 3086-3790; TLTW 3006-3768.

**Must be Unity:**
- build_static, the tower meshes and TLTW tower props.
- Pest drawing, interpolation and shot streams.
- The cursor camera, the HUD panels and the icon renders.

**New shared pieces:**
- **S-RTS-01:** the cursor-mode camera: free mouse, edge pan, wheel zoom, middle-drag, ground ray. Sources:
  camera_rig.gd:45-148, ltw_hud.gd:730-822, 950-1058.
- **S-RTS-02:** the ghost on the mouse, click to place, Shift to repeat, box select, double-click selects a kind, a pad
  virtual cursor. Source: ltw_hud.gd:823-949, 1334-1436, 1678.
- **S-TIP-01:** hover tooltips. Source: ltw_hud.gd:1265-1333.

S-AIM, S-KIN and S-ROPE are not used.

**Shared pieces used:** S-FW, S-BLD, S-PROP (TLTW towers), S-NET, S-AUD + S-FX (18 `audio/ltw_*` banks), S-UI-HUD (the
base HUD hides in cursor mode), S-UI-RES, S-UI-PRE, S-LAB-SETTINGS, S-SMOKE, FW-08.

**Messages:**

| Mode | Godot RPC (line) | Unity message |
| --- | --- | --- |
| LTW | `_c_setup` 361 | LtwSetupMsg |
| LTW | `_c_grid` 2225 | LtwGridMsg (reliable, on change) |
| LTW | `_c_state` 2256 | LtwStateMsg |
| LTW | `_c_creeps` 2597 | LtwCreepsMsg (unreliable, 10 Hz) |
| LTW | `_c_tell` 2313 | TwTellMsg |
| TLTW | `_c_creeps` 2263 | TltwCreepsMsg (8 Hz) |
| TLTW | `_c_dead` 2312 | TltwDeadMsg |
| TLTW | `_c_state` 3887 | TltwStateMsg |
| TLTW | `_c_text` 3913 | TltwTextMsg |
| shared | `_s_pick` | TwPickMsg |
| shared | `_s_req` | TwReqMsg |
| shared | `_s_req_many` | TwReqManyMsg |

**Labs** (dispatch LTW `_lab_setup` 3837 / `_lab_tick` 3864, TLTW 4030 / 4054). "Core" marks a lab that becomes a Core
scenario test:

| Lab | Set-up | Asserts |
| --- | --- | --- |
| ltw_path / kill / send / econ / branch | 3979 / 4025 / 4058 / 4091 / 4308 | full-row wall refused, maze > 2.5x straight; 29 killed; send ok, locked tier refused, income +4, retarget; out of stock then refill, lives -2 / +2; research gate, levels [5,4,5] (all Core) |
| ltw_build, ltw_tiers | 4140, 4565 | site busy, cancel refund, no fire while building; tier tabs, locked refused, tier-2 income |
| ltw_keys / ghost / tips | 4429 / 4666 / 4730 | card keys, place, select, sell, Shift, RMB; ghost reasons (gate / taken / block / neighbour / poor; the strings are asserted); tower / pest / map / card tips |
| ltw_races / sfx / race_pick | 4833 / 4938 / 4998 | each race's specials land; zap / pop / gold played; key and pad focus, RANDOM hidden |
| ltw_bots, bots8, walk (Slow) | 3841-3845 | a winner in 8-35 min, no clock, last yard standing |
| ltw_net / load | 3851 / 3847 | > 30 pests at < 16 kB/s; < 40 entities, < 12 kB peak |
| tltw_path / build / towers / econ | 4218 / 4273 / 4305 / 4364 | wall refused, maze > 40 steps; a mate's yard ok, an enemy's refused; >= 80% killed; 15 sends, MULT (Core) |
| tltw_work / branch / send | 4425 / 4582 / 4653 | as ltw_build + the client sees busy; zapped, bounced, chilled; across-street sends, HOA chip |
| tltw_keys / ghost / tips / races / sfx / race_pick | 4753-5186 | as LTW + send income, the clock waits, bots picked |
| tltw_3v3, match(6), net, 6v6 (Slow) | 4034 / 4039 / 4043 | a winner, > 10 towers each, > 50 kills; < 11 kB/s; 12 yards, > 50 pests, < 8 ms |
| shared | ltw/tltw_settings, bots(_off)_ltw/tltw, unstuck_tltw, hitbox_fit_ltw, feel_tltw, vote_towers | section-1 cards; vote_towers in 6.1 |

**Cards:**

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-TW-01 | the "Core still missing" ranges (tools/port_export/tower_wars.gd pattern) | exporter areas tw_grid, ltw_rules, tltw_rules + TwTypes.cs, stubs, loaders | goldens written | - | M | VM |
| P4-TW-02 **DONE** (halo + Claude 02a: LtwGrid.cs / .Path.cs, TltwGrid.cs / .Flow.cs; LtwGridPathTests, TltwGridGeoTests, TltwGridFlowTests) | LTW 216-349, 2146-2151; TLTW 276-331, 863-893, 1213-1261 | Core/TowerWars/TwGrid.cs | golden tw_grid | 01 | S | PC-ok |
| P4-TW-03 **DONE** (halo: LtwTables.cs + LtwRules.Tables.cs, LtwTablesTests) / 04 | LTW 1-215, 674-776 / TLTW 1-272, 346-422 | LtwTables.cs / TltwTables.cs | golden tables | 01 | S + S | PC-ok |
| P4-TW-05 **PART** (halo: the LTW half, LtwRules.Hits.cs + .Auras.cs, LtwHitsTests, LtwAurasTests; TLTW open) | LTW 1317-1396, 1503-1531; TLTW 1363-1441, 1560-1590 | TwHits.cs (both unit systems) | golden hits | 03, 04 | M | PC-ok |
| P4-TW-06 / 07 / 08 **PART** (halo: 08's economy 1534-1596, LtwRules.Econ.cs, LtwEconTests) | LTW 873-1098 / 1101-1316 / 1397-1502, 1534-1596 | LtwRules.Build / .Creeps / .Towers.cs | golden ltw_rules | 02, 05 | S x 3 | PC-ok |
| P4-TW-09 / 10 | LTW 460-672 / 1905-2016 | LtwRules.Pick.cs / .Match.cs | golden | 06-08 | S + S | PC-ok |
| P4-TW-11 / 12 | LTW 1607-1902 / 2019-2106, 2225-2255 | LtwBots.cs / LtwNet.cs | golden; round-trip | 10 / 01 | M + S | PC-ok |
| P4-TW-13 / 14 | LTW 2109-2195, 3107-3421 / 3422-3650, 3750-3790 | LtwView.cs / .Card.cs | golden view dicts | 10 | M + S | PC-ok |
| P4-TW-15..18 | TLTW 894-1172 / 1175-1362 / 1442-1559 / 1593-1802 | TltwRules.Build / .Creeps / .Towers / .Econ.cs | golden tltw_rules | 02, 05 | S x 4 | PC-ok |
| P4-TW-19 / 20 | TLTW 530-859 / 2127-2208, 3945-4005 | TltwRules.Slots.cs / .Match.cs | golden | 15-18 | M + S | PC-ok |
| P4-TW-21 / 22 | TLTW 1845-2124 / 2209-2335, 3769-3912 | TltwBots.cs / TltwNet.cs | golden; round-trip | 20 | M + M | PC-ok |
| P4-TW-23 / 24 | TLTW 3006-3386 / 3387-3768 | TltwView.cs / .Card.cs | golden view dicts | 20 | M + M | PC-ok |
| P4-S-RTS-01 / 02 **PART**, P4-S-TIP-01 **PART** (PC: Game/Camera/CursorRig.cs (reads CameraRig only: ground ray, wheel zoom, edge pan kept as Pan, handed to PanSink: the view moves once CameraRig gets camera_rig.gd's focus_offset hook) and TwHud's cursor half (OverUi from the mounted panels, LMB on the lawn, Shift keeps placing, double-click / Ctrl picks every one like it, RMB / Esc cancels; ClickWorld for labs); the ghost box + Godot's why in both modes. then the WC3 drag box (TwHud BoxDown / Move / Up, 8 px, drawn as the tw.box panel; Core LtwRules / TltwRules.Box.cs = _ui_pick_box on goldens ltw_box / tltw_box; the modes project with the real camera), middle-drag orbit and F1 in CursorRig; then the controller (TwHud PadMove / PadClick / StepCursor / PadTick: right stick cursor, RT click, RB cancel, D-pad card ring, X press, LB tier, L3 board, R3 recenter, the arrow panel tw.vcur, the pad edge pan at 15 px). Then the tooltip (S-TIP-01: TwHud.TipNow = _tip_tick's choice, the tw.tip panel by the cursor or above the card; Ltw / TltwMode.UiHover = _ui_hover on Core's PestTip / TowerTip; CursorRig.RayOf / RayDist). Then the minimap (Core TwMap + LtwRules / TltwRules.Map.cs = _map_data / _ui_map_hover / lane_of_pos on goldens ltw_map / tltw_map; TwHud's tw.map panel draws MiniMap._draw with Painter2D, a click looks there, its hover is the yard's tip; LtwMode.LaneOfPos now rounds half away from zero like GDScript). The pan reaches the view through CameraRig.FocusOffset (VM, 5261062d). Then the ghost's model + range ring (Modes/TowerWars/TwGhost.cs: the cell outline, the see-through level-1 placeholder model (none on a built TLTW cell), the range ring at the gadget's range; Game/World/Shapes.Torus) and the flash line next to the cursor (TwHud.FlashSpot). Open: the ghost's real gadget model waits for the gadget art (section 7 #1)) | ltw_hud.gd (ranges above), camera_rig.gd:45-148 | Game/Camera/CursorRig.cs, Game/UI/RtsCursor.cs, HoverTip.cs | PlayMode with a synthetic mouse | S-UI-00 | M, S, S | PC-ok |
| P4-TW-25 / 26 **PART** (PC, both modes now: + TLTW: Core TltwRules.View / SendFromClient (golden tltw_hudview: Godot's own _view), TltwMode.Hud.cs (_occ / _busy_seen from the tower props, UnpackState -> TltwClient -> View, _cmd_local with the HOA and research pages); TltwMode.AHoa / AResearch now Godot's 64 / 96 (they were 56 / 64: the card's HOA presses read as research); TwHudTests.TltwHud. Earlier, the LTW half: Core LtwRules.View = line_tower_wars.gd _view (golden ltw_hudview: Godot's own _view with the real card functions), Modes/TowerWars/TwHud.cs = ltw_hud.gd's panels (top strip, next income, YARDS board, portrait, command card with tiers, flash) on ModeBase.HudPanels + press / arm / confirm / placing / keys 1-= B `; LtwMode.Hud.cs = the client model into LtwClient, _cmd_local, the work bars' _busy_at; LtwHudViewTests, TwHudTests. Open: TLTW's view, minimap, tooltip box, pad cursor, grid hotkeys, icons (TW-27)) | ltw_hud.gd 1-648 / 649-729, 1059-1264 | LtwHud.cs / .View.cs | screenshot + view-dict test | S-RTS, S-TIP | M + M | PC-ok |
| P4-TW-27 | ltw_hud.gd 1437-1686 | LtwHud.Icons.cs (renders RaceParts) | screenshot | 25, S-BLD-04 | S | VM |
| P4-TW-28 / 29 **DONE** (PC, 28: Modes/TowerWars/TwRaceCard.cs = ltw_race_card.gd (cards + RANDOM, chips, the strip, keys / pad / mouse) as a ModeHudPanel, fed by LtwMode / TltwMode.Hud RaceTick; TwHudTests.RaceCards. 29: Modes/TowerWars/TwSfx.cs = ltw_sfx.gd; LtwMode.Sfx.cs (_state_sounds, _projectile + its flight, boss / leak / pop hooks), TltwMode.Sfx.cs (whistle, shot sounds, pops, payout / wave / flamingo / research); Core TltwMatch.SfxTo for the server's leak alarm and the gift's till; labs ltw_sfx / tltw_sfx (LtwMode.LabsSfx.cs, TltwMode.LabsSfx.cs); TwSfxTests) | ltw_race_card.gd / ltw_sfx.gd | RaceCard.cs / TwSfx.cs | ltw_race_pick (UI) / sfx counts | S-UI-00 / S-AUD-02 | M + S | PC-ok |
| P4-TW-30 **PART** (PC: the client half's ghost / place / pick: Core LtwRules.Ghost.cs (ghost_problem, _would_block) + TltwRules.Ghost.cs (ghost_problem, _client_can_build, _key_at) on goldens ltw_ghost / tltw_ghost; LtwMode / TltwMode.Cursor.cs; both modes now CursorMode = true as Godot; TwHudTests.LtwCursor / TltwCursor / CursorRigMath; the drag box too) | requests, ghost, pick (both files) | TowerWarsModeBase.cs + TwReq / ReqMany / Pick / Tell msgs | PlayMode request round-trip | 25, S-RTS-02 | M | PC-ok |
| P4-TW-31 / 32 | LTW 352-452, 778-835 / server wiring | LtwMode.cs / .Server.cs | Builds; ltw_send | 10, S-BLD, S-FW | S + M | VM |
| P4-TW-33 / 34 | LTW 2318-2536 / 2537-2786, 3651-3749 | LtwMode.Visuals.cs / .Pests.cs | screenshot; ltw_net | 32 | M + M | VM |
| P4-TW-35 | LTW client UI glue | LtwMode.Client.cs | ltw_tips | 26, 30 | S | PC-ok |
| P4-TW-36 / 37 | TLTW 423-524 / 914-1012, server | TltwMode.cs / .Server.cs (tower props, slap pests) | Builds; tltw_build | 20, S-PROP | S + M | VM |
| P4-TW-38 / 39 | TLTW 2254-2590 / 2616-2733, 3148-3205 | TltwMode.Pests.cs / .Client.cs | tltw_net / tltw_tips | 37 / 26, 30 | M / S | VM / PC-ok |
| P4-TW-40 | LTW rule labs | Core scenario tests (path, kill, send, econ, branch) | itself | 10 | M | PC-ok |
| P4-TW-41..44 | LTW build + tiers / keys + ghost + tips / races + sfx + pick / bots, net, load + smoke | Tests/PlayMode/LtwLabTests.cs | itself | 35, FW-12 | M x 4 | VM |
| P4-TW-45 | TLTW rule labs | Core scenario tests | itself | 20 | M | PC-ok |
| P4-TW-46..49 | TLTW work / keys + ghost + tips / races + sfx + pick / 3v3, match, net, 6v6 + smoke | TltwLabTests.cs | itself | 39 | M x 4 | VM |

**Done 2026-12-11 (VM; Core by a Claude sub-agent, Unity by Claude):**
- Core: `LtwSetup` (NewLane / NewMatch / LaneX / W), `LtwBots` (TW-11) over `ITwBotBody`; `TltwSetup` (team size,
  NewBotSlot, Plan, NewMatch), `TltwRules.Pick` / `.Match` (`Step` = _server_tick minus the engine, IsOver,
  FinalWinner, Tiebreak; TW-19 / 20), `TltwBots` (TW-21) over `ITltwBotBody`; Core tests LtwSetupTests, LtwBotsTests
  (4 / 8 bot yards end last yard standing at 17.1 / 16.9 min), TltwSetupTests, TltwBotsTests (3v3 at pace 1: RED at
  20.7 min, 126 towers a side). TW-17b (TLTW towers tick) from cards 150 too.
- Unity, `Modes/TowerWars/` (asmdef SmuckoDome.Modes.TowerWars; modes "ltw" and "tltw" in the registry):
  `TowerWarsModeBase` (TW-30 server half: TwReqMsg / TwReqManyMsg / TwPickMsg up with the rate limit, TwTellMsg down,
  BotsOn), `TwMsgs.cs` (LtwSetup / Grid / State / Creeps at Ltw+1..4, the shared four at Ltw+10..13, TltwCreeps / Dead
  / State / Text at Tltw+1..4). `LtwMode` (.cs, .Server, .Client, .Bots, .Labs: TW-31 / 32 / 33 / 34 world half) and
  `TltwMode` (same split: TW-36 / 37 / 38 world half, tower props from the Core's Props log, closed lots' fence +
  sign, {slap} on pests through `m.InteractTick`, the per-peer state + text). Placeholder looks: gadgets / towers as
  posts in their race colour (a gold cap on a branch, a brown pad while building), pests as boxes by armour / team.
- Labs vs Godot headless --fixed-fps 60 (port 7872): ltw_send / econ / kill equal; ltw_path ok (maze 76.4 vs 96.4: the
  bot plan's random flip against the lab's row-6 wall); ltw_load ok (peak 886 B vs 780); ltw_net 12.7 vs 13.3 kB/s;
  ltw_bots (Slow, 1x, Godot 6x) "last yard standing" at 16.1 min, the same as Godot. tltw_path / build / towers / econ
  equal (walk 51.7 s vs 53.1); tltw_net at pace 1 (5:00 in, 1,500 gold a lot; peak pests asserted: 4.2 kB/s, state
  171 B, snap 1003 B < 1100); tltw_3v3 (Slow, pace 1, Godot pace 2) BLUE by flamingos at 20.2 min, 126 / 126 towers.
  TwSmokeTests: a real client picks its race, builds through TwReqMsg and sees it, and pests reach its screen (LTW and
  TLTW, bots on).
- Not ported yet (VM): ltw_build's server half (construction / cancel refunds: the Core has it, only the lab is
  missing), ltw_branch / tltw_branch / tltw_send / tltw_work rule labs, ltw_races / tltw_races, tltw_6v6, the LTW house
  model / ModelHull and bushes / trees (Build.Model), TLTW houses as models, TW-27 icon renders.

**Done 2026-12-11, second pass (VM, sub-agents + gated here):** ltw_build (server half), ltw_branch, ltw_races
(`LtwMode.Labs2.cs`), tltw_work, tltw_branch, tltw_send, tltw_races, tltw_6v6 (`TltwMode.LabsMore.cs`), all equal to
Godot's asserts (ltw_branch levels [5,4,5], zapped 3, bounced 2; tltw_send income +2, across 2 / 3, party chip 40).
Races labs count on-hit specials from each tower's forced first shot (Core OnHit has no lab hook; wave hits aren't
counted). tltw_6v6 (Slow) runs pace 1 from 5:00 for 90 s: 16 yards, peak 384 pests, avg 0.39 ms / max 39 ms, state
261 B, snap 1003 B (Godot pace 4: 318, 2.31 / 72.8 ms, 880 / 1024). Still open: the HUD halves (ltw_build phases 3-9,
tltw_work's box select) and the races labs' sound tally (PC handoff).

**PC handoff (Tower Wars client cards: S-RTS-01 / 02, S-TIP-01, TW-25 / 26 / 28 / 29 / 30 client half / 35 / 39).**
All in namespace `SmuckoDome.Modes.TowerWars`. Keep the client UI in new files (`LtwMode.Hud.cs`, `TltwMode.Hud.cs`,
`TwHud*.cs`); the server files stay as they are.
- Orders: `mode.Req(a, arg)`, `mode.ReqMany(a, cells)`, `mode.Pick(r)` (r = Races.Random for RANDOM). Action ids are
  the GDScript's: `ABuild + slot` (1-5 LTW / 0-4 TLTW), `AUpgrade` (arg = cell (+ cells * branch)), `ASell`,
  `ASend + k` (arg = the tier tab), `AResearch + slot`, TLTW `AHoa + k`. Refusals come back as `LastTell` / `TellsSeen`
  (TwTellMsg): the HUD's flash line (the one place on-screen words are allowed).
- LTW client model: `Cl` (an `LtwRow` per yard: pid, name, lives, alive, gold, income, target, path length x10, `Pk` =
  stock per kind, refill %, research per slot, research s left per slot, gadget count, race + 1, `Coming` per kind),
  `CIt` / `CEl` / `CPick` / `CRush`, `VisKinds` / `VisLvls` / `VisBusy` per yard, `RaceOf(li)`, `LaneOfPos`,
  `LocalOf`, `W`, `LaneOfPidAny`. The ghost's reasons (gate / taken / block / neighbour / poor, verbatim) are
  line_tower_wars.gd:2963-2985 `ghost_problem` on top of `LtwRules.BuildProblem` / `LtwGrid.ComputeDist`.
- TLTW client model: `Cs` (`TltwStateMsg`: my record MeGold / MeInc / MeKit / MeL / MeRace / MeStock / MeRefill /
  MeRes / MeResLeft; `Ln` 5 ints a yard: L, pid, pests, queued | (race + 1) << 20, income; `Team` 9 ints a team:
  flamingos, max, pressure, flamingos bought, HOA fund x3, income, pests; Unl, Ts, IncT, PartyUnl, WaveT, WaveN, El,
  Pick, Party), `CText` (names, send logs, the feed), `TltwMode.CellPos`, `TltwGrid.LaneAt / CiAt`.
- Cards to build: the cursor rig (camera_rig.gd:45-148: free mouse, edge pan, wheel zoom, middle-drag, ground ray),
  the ghost on the mouse + click to place + Shift + box select + double-click a kind + pad cursor (ltw_hud.gd:823-949,
  1334-1436), hover tooltips (:1265-1333; tower_tip / pest_tip / map hover in both modes), the HUD and command card
  (ltw_hud.gd 1-1264 over the models above), the race card (ltw_race_card.gd: key and pad focus, RANDOM hidden while
  picking), the sfx (ltw_sfx.gd: fire / hit / pop / leak / income / research / boss; the counters `ShotsSeen`,
  `PopsSeen`, `LeaksSeen`, `DeadSeen` are where to hook them), projectiles / water streams from the shots, the yard
  signs' and flamingo lawn's 3D text (TODO-L2). Labs to port with them: ltw / tltw keys, ghost, tips, tiers, race_pick,
  sfx, work's HUD half.

**Size:** 52 cards (49 TW + 3 shared): 31 S and 21 M, 39 of them PC-ok. That is roughly 13,000 C# lines: Core about
5,500, Unity about 4,500, tests about 3,000.

**Risks:**
- TwHits has to reconcile `cd` and `rate`.
- Pests are not entities, so the network-budget labs guard the packing.
- The ghost and HUD "why" strings are asserted, so they must be kept verbatim.

### 6.4 Kart: CUL-DE-SAC CUP (`scripts/modes/kart_race.gd` 3,240 + `scripts/modes/kart/*` 4,577; base mode.gd) - code KART

**Unity class:** `Modes/Kart/KartRaceMode.cs`, with partials `.Race / .Drive / .Predict / .Items / .Bots / .Client /
.Cup`. Tracks go in `Modes/Kart/Tracks/*.cs`.

**Owner rules:**
- The handling "felt good" and stays. `kart_drive.gd` is ported 1:1, and `kart_feel` must match Godot, not be retuned.
- Every track keeps its own theme.
- Cups stay.

**Files:**
- kart_race.gd 3240.
- kart/track.gd 608: data, road and grid queries, box-row procgen.
- kart/kit.gd 436: flat-track builders.
- kart/kart_drive.gd 340: the handling.
- feel_lab.gd 333, net_lab.gd 160, standings_ui.gd 63.
- Tracks court 241, park 516 (heightmap), alley 308, and beach / jungle / factory / harbour / snow / neon / haunted /
  volcano / space (104-153 each).
- scripts/entities/vehicle.gd: the kart preset :24, `vehicle_step` hook :433.

**Split map, kart_race.gd:**

| Lines | What | Target |
| --- | --- | --- |
| 1-134, 135-278 | consts, CUPS, CUP_POINTS, TRACK_IDS, items, settings, track pick, grid cols, cpu fill | Core KartTypes / KartCup + KartRaceMode.cs |
| 279-371, 372-713 | track look, flyover; client sparks, engine and skid audio, speed lines, chase cam 661-697 | KartRaceMode.Track / .Client.cs + VehicleChaseCam |
| 714-994 | spawn, start, tick, cup race over, standings, next race | KartRaceMode.cs / .Cup.cs + Core KartCup |
| 995-1281, 1446-1572 | racer tick, progress, laps, rank, respawn; pads, draft, bumps, rocket start | Core KartRace + KartRaceMode.Race.cs |
| 1282-1445 | controls, `_ctl_from`, `vehicle_step`, flags, boost | Core + KartRaceMode.Drive.cs |
| 1573-1770 | own-kart prediction and reconcile | KartRaceMode.Predict.cs |
| 1771-2010 | CPU brain | Core KartBot (IKartWorld) + .Bots.cs |
| 2011-2413 | boxes, `_roll_item` (odds by rank third), use, jet, shield, spin | Core KartItems + .Items.cs |
| 2414-2663 | hud, prompt, records, results | Core KartResults + wiring |
| 2714-3240 | labs, unstuck 3126-3164, kart_procgen 3165-3240 | KartLabTests, dotnet |

**Core already done:**
- MapVote.cs:38-64 KartCups / KartTracks.
- Settings.cs:73-80.
- Records.cs:302.
- Bots.cs:215 (kart is a Native bot mode).
- Intros.
- LevelSeed / LayoutHash.
- `MessageIds.Kart = 340`.

**Core still missing:**
- track.gd:49-280 queries.
- Every track's `define()` (waypoints, checkpoints, box rows, shortcuts, pads, fall_y, offroad).
- Ground and water tests (park heightmap :60-206, court, alley, kit).
- Box-row procgen: track.gd:421-608.
- Lap / rank / finish window: :820-865, :1118-1225.
- Item odds and spin / shield rules: :2047-2066, :2354-2386.
- Cup points: :868-944.
- The bot line: :1796-2010.
- HUD and results text: :2427-2663.

**Must be Unity:**
- The kart physics: kart_drive.gd:43-340 (ray suspension, yaw-rate steering, drift tiers, wall slide).
- Own-kart prediction.
- The track geometry, the chase camera, fx, audio and the standings UI.
- `VehicleBody.Kart` is null today (VehicleBody.cs:40), and VehicleLabTests covers only the cart.

**New shared pieces:**
- **S-BLD-MESH:** **DONE** (Game/World/MeshBuild.cs: MeshBuilder, HeightField, Cone). Procedural meshes and ribbons, for park's draped road (park.gd:279-376).
- **S-BLD-LIGHT:** **DONE** (Game/World/Lights.cs: Omni, Glow, SceneLook). Omni lights, glow, and the sky / fog look (kit.gd:181-240).
- **S-CAM-VEH:** a vehicle chase cam in CameraRig ("not yet" at CameraRig.cs:22; camera_rig.gd:169-170).
- **S-VEH-PRED:** **DONE** (Game/Entities/VehiclePredictor.cs, EntityBase.MakeLocal, GameSession.LastLocal). Client prediction of a vehicle you drive (kart_race.gd:1573-1770). It needs a design card from Claude.

**Shared pieces used:** S-FW (FW-02 give_vehicle, still throwing at ModeBase.cs:283), S-BLD-01..05, S-VEH-01..05,
S-PROP-01/02/04, S-FX, S-AUD, S-UI-HUD, S-UI-RES, S-UI-PRE (UI-12 map tab: prematch_map_kart), S-LAB-SETTINGS,
S-SMOKE, S-NET.

**Labs:**

| Lab | Set-up | Asserts |
| --- | --- | --- |
| kart, kart_solo | 718-735, 2741-2785 | report: finished, times, best lap, place, max v |
| kart_court / park / alley + kart_track_{beach..space} (9) | 147-150, 259-261, 2743-2746 | every kart finishes, unstuck <= 4, lap times |
| kart_drift / jump / items | 2893-2915 / 2920-2968 / 2976-3083 | drift level >= 2 and the boost; a boosted kart clears 22 m, a plain one falls in; each of 12 items works |
| kart_grid16 / rules / cup | 2790-2823 / 2829-2889 / 189-190, 2553-2568 | 16 slots in 4 columns, none off road; finish-window and spin rules, sounds once; 4 races, points add up |
| kart_feel | feel_lab.gd:41-333 | accel t90 0.9-2.0 s, turn radius 7-13 m, response <= 0.15 s, drift tiers, walls keep speed, no flips, rocket start (owner rule: matched to Godot) |
| kart_net / procgen | net_lab.gd:28-160 / 3169-3240 | prediction latency < 100 ms, 0 snaps; 200 seeds deterministic, validator, fallbacks <= 10% |
| shared | kart_settings, prematch_map_kart, bots(_off)_kart, unstuck_kart, hitbox_fit_kart_court/park/alley | section-1 cards |

**Cards:**

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-KART-01 **DONE** (Core, golden kart_*) | track.gd, the 12 define(), rules / cup / items / bot | tools/port_export/kart.gd + KartTypes.cs + stubs; areas kart_track, kart_rows, kart_rules, kart_bot | goldens written | - | M | VM |
| P4-KART-02 **DONE** (Core, golden kart_*) | track.gd:49-280 | Core/Kart/KartTrack.cs | golden kart_track | 01 | M | PC-ok |
| P4-KART-03 / 04 **DONE** (Core, golden kart_*) | the 9 kit tracks' define() + kit.gd:25-47 / court, alley, park:30-206 | TrackData.Kit.cs / TrackData.Classic.cs | golden kart_track | 02 | S / M | PC-ok |
| P4-KART-05 **DONE** (Core, golden kart_*) | track.gd:421-608 | Core/Kart/BoxRows.cs | golden kart_rows + kart_procgen | 02 | S | PC-ok |
| P4-KART-06 **DONE** (Core, golden kart_*) | 225-256, 820-865, 1118-1225, 1326-1395, 1434-1572 (rule parts) | Core/Kart/KartRace.cs | golden kart_rules | 02 | M | PC-ok |
| P4-KART-07 **DONE** (Core, golden kart_*) | 43-59, 174-216, 868-983, 2047-2066, 2354-2386 | KartCup.cs + KartItems.cs | golden kart_rules | 06 | M | PC-ok |
| P4-KART-08 **DONE** (Core, golden kart_*) | 1789-2010 | Core/Kart/KartBot.cs (IKartWorld) | golden kart_bot | 02 | M | PC-ok |
| P4-KART-09 **DONE** (Core, golden kart_*) | 2427-2663 | Core/Kart/KartResults.cs | golden kart_rules | 07 | M | PC-ok |
| P4-KART-10 **DONE** (Unity: KartDrive.cs, VehicleBody.KartState / ModeOwnsStep; kart_feel = Godot's numbers) | kart_drive.gd:1-340; vehicle.gd:24, 204, 433 | Modes/Kart/KartDrive.cs + VehicleBody kart hookup | KartFeelLabTests (1:1 with Godot) | S-VEH-03 | M | VM |
| P4-KART-11 **DONE** (KartRaceMode.cs, .Net, KartMessages; the cup flow's server half .Cup.cs) | 1-134, 135-371, 714-865, 3126-3164 | KartRaceMode.cs + asmdef | builds; kart_settings | 06, S-FW | M | VM |
| P4-KART-12 **DONE** (Tracks/TrackView.cs + KitView.cs; Build.Ramp / Wall) | track.gd:281-420, kit.gd:48-436 | Modes/Kart/TrackBuilder.cs | EditMode: road and grid from KartTrack | 02, S-BLD, S-BLD-LIGHT | M | VM |
| P4-KART-13..18 **DONE** (Tracks/<Id>View.cs x 12; park over S-BLD-MESH) | build_scene of beach / jungle / factory; harbour / snow / neon; haunted / volcano / space; court; alley; park | Tracks/*.cs | each track's lab (park: kart_jump) | 12 (park: S-BLD-MESH) | S x 4, M x 2 | VM |
| P4-KART-19 / 20 **DONE** (KartRaceMode.Race.cs) | 995-1281, 1446-1525 / 1282-1445 | KartRaceMode.Race.cs / .Drive.cs | KartLabTests.Kart / kart_drift | 10, 11 | M / S | VM |
| P4-KART-21 **DONE** (KartRaceMode.Predict.cs over S-VEH-PRED; KartNetLabTests) | 1573-1770 | KartRaceMode.Predict.cs + KartInput / KartAck msgs | kart_net | 20, S-VEH-PRED | M | VM |
| P4-KART-22 / 23 **DONE** (KartRaceMode.Items.cs) | 2011-2204 / 2205-2413 | KartRaceMode.Items.cs / .Items.Tick.cs | kart_items | 07, 19, S-PROP | M x 2 | VM |
| P4-KART-24 **DONE** (Core KartBot + Race.cs BotDrive; Core hooks LabSc / LabMv / LiveObstacles / TrackLabOn on master ac633763; bots_kart / bots_off_kart tests still open: no shared BotsLabTests yet) | 1771-1795 + KartBot wiring | KartRaceMode.Bots.cs | bots_kart, bots_off_kart | 08, 19 | S | VM |
| P4-KART-25 / 26 **DONE** (PC: Game/UI/StandingsBoard.cs (model + UI Toolkit board; KartRaceMode.Board from OnStandings; ClientUi shows it; KartLabTests.KartCup checks races 1-3 and my row) / KartRaceMode.Dash.cs (the prompt stays Core's drive_prompt_for chips; the dash LED on my kart's nose: DashLines (place / lap, item / state), letters wait for TODO-L2); ChaseCamTests.KartDash) | 866-994 + standings_ui.gd / 2414-2496 | KartRaceMode.Cup.cs + StandingsBoard.cs / KartRaceMode.Hud.cs | kart_cup / kart_rules (HUD) | 07 / 09, S-UI | S / S | PC-ok |
| P4-KART-27 **PART** (KartRaceMode.Client.cs: engine + skid loops; sparks, smoke, flames, dust and speed lines wait for S-FX, the flags carry them) | 372-660, 698-713 | KartRaceMode.Client.cs (fx, engine, skid, speed lines) | screenshot + engine loop plays | 19, S-FX, S-AUD | M | VM |
| P4-KART-28 **DONE** (PC: Game/Camera/VehicleChaseCam.cs (S-CAM-VEH: IChaseRig, Default + Kart), CameraRig: seated → ModeBase.ChaseCam or the default drift, LookIdle, ExtraFov a property; KartRaceMode.ChaseCam; ChaseCamTests (KartChase, RigChasesTheKart, DefaultChase)) | 661-697, camera_rig.gd:169-170 | Game/Camera/VehicleChaseCam.cs (S-CAM-VEH) | PlayMode: the camera trails | 20 | S | PC-ok |
| P4-KART-29..33 **DONE** (KartLabTests, KartFeelLab + KartFeel, KartNetLabTests; Godot baselines in the class docs; kart_settings / unstuck_kart / hitbox_fit_kart_* open: shared S-LAB cards) | the lab rows above | KartLabTests.cs (+ track [TestCase]s), KartFeelLabTests.cs | itself | 19-26 | M x 4, S | VM |

**Size:** 33 cards plus 4 new shared pieces: about 13 S and 20 M, 11 of them PC-ok. That is roughly 7,000 C# lines
(Core 2,000, Unity 3,800, tests 1,200), plus about 800 for the shared pieces.

**PC handoff (2026-12-11, VM session): the kart's PC-ok cards.** Everything else of section 6.4 runs on the VM:
`tools/unity_gate.sh "KartLabTests|KartNetLabTests"` and `LAB_PORT=... tools/unity_smoke.sh --mode=kart --bots=3`.
- **P4-KART-25 (StandingsBoard.cs, standings_ui.gd:1-63).** The server half is done (KartRaceMode.Cup.cs: points,
  `KartStandingsMsg` to every peer, the next race loads through the pre-match `Switching`). Every peer keeps
  `KartRaceMode.LastStandings` (Core `KartStandings`: cup, race n/4, the track just run, the next track's title, rows
  with pid / name / cpu / pts / got / places). The board is UI Toolkit, shown while `Race.State == "standings"` (10 s;
  3 s in labs), your own row highlighted (`Game.Net.MyId`). Owner rule: no new screen text lines; it's a full board,
  like the results card. Test: KartLabTests.KartCup already runs the four races; add a client-side check that the board
  saw races 1-3.
- **P4-KART-26 (KartRaceMode.Hud.cs, 2414-2496).** `Hud()` and `PromptFor()` already return Core's text
  (`KartRace.Hud()` title / timer / GET READY, `KartRace.DrivePromptFor(Me)` place, lap, item, drift tier). What is left
  is the look: the chip row under the crosshair (S-UI-03 prompt bar) and, owner's diegetic rule, a candidate for the
  kart's own dash (an LED on the kart's nose for the item / place) instead of screen text. `Me` (KartMeMsg) is the data.
- **P4-KART-28 (Game/Camera/VehicleChaseCam.cs, kart_race.gd:661-697 chase_cam, camera_rig.gd:169-170).** The mode
  has no chase cam yet: the orbit rig follows the seated body. Inputs it needs: the drawn kart (`KartRaceMode.Own` on a
  client, `ByPid[me].Kart` on the host), its flags (`NetFlags & 32` boosting) and `BaseSpeed`. Port the yaw lead (velocity
  heading x 0.4, turn rate x 0.14, clamped 0.3), the FOV push (speed / 13.5 x 5, +12 on a boost) and the "mouse look
  wins for 0.9 s" rule. Test: PlayMode, the rig's yaw trails the kart through a turn.
- Also open (shared, not PC-only): drift sparks / boost flames / grass dust / speed lines (S-FX), the go-kart model and
  3D text (models / labels are placeholders), `--kart-shot` screenshots, the records store hookup (`RecordStats` is a
  no-op until S-UI-RES wires records).

**Risks:**
- kart_drive is Jolt-tuned and sets velocities directly; kart_feel and kart_jump are the guards.
- RigidBody prediction has no Unity precedent yet.
- `_roll_item` and the CPU picks draw the global random, so their order is fixed.
- Karts don't collide in physics (the mode pushes them apart, :1489-1525), so the kart layer ignores other karts.

### 6.5 LUNCH WARS (`scripts/modes/lunch_wars.gd` 6,955 + lunch_heroes 1,239, lunch_ui 2,363, lunch_feel 690, lunch_items 337; base mode.gd) - code LW

**Unity class:** `Modes/LunchWars/LunchWarsMode.cs` (partials `.Entities / .Server / .Net / .Client`), `LunchFeel.cs`,
`LunchHud.cs` (UI Toolkit).

**The Godot code is already the MOBA the owner asked for**, so the port copies it and designs nothing:
- 8 heroes (lunch_heroes.gd:55-125), each with a basic attack, Q / E / R and an F ultimate, ranks, levels 1-15, energy
  and statuses.
- 19 shop items (lunch_items.gd:16-46).
- 2 lanes, each with outer and inner towers, plus a roof sprinkler (:73-79). Waves every 30 s (:115-131).
- Sends that raise income (:136-145, 1709-1793), allowance and buyback (:2535-2638).
- Jungle camps and the ICE CREAM TRUCK (:6568-6800), pings (:2697-2829), the WALKIE-TALKIE teleport.
- Full bots (:2836-3916).
- The win: break a lane, open the clubhouse walls, carry the LUNCH home (:832-1088).

**No floor pads:** everything is already world buttons. The "pad" hits in lunch_ui.gd are gamepad code.

**Instruction text to cut:**
- `prompt_for` "carry to a GAP" / "=RUN HOME!" (:4643-4645).
- The hero card and tip body text (lunch_ui.gd:1940-2037). Keep the icon, name and numbers.
- The intro goal lines (intros.gd:143-160).

**Core already done:** `port/core/LunchWars/LunchItems.cs` (330: tables, shop rows, Price, BotPlan / BotNext /
BotStep), 5 tests, golden lunch_wars (exporter tools/port_export/lunch_wars.gd). **Done 2026-12-11 (PC):** LW-01..11
(golden lunch_heroes + lunch_rules; LunchHeroData, LunchHeroes.Stats / .Tick / .Cast / .Attack / .Bots, LunchItems.Shop,
LunchRules.Consts / .Pick / .Buttons; LunchHeroesTests, LunchItemsTests, LunchRulesTests).

ILunchHost (LunchTypes.cs) is the mode as the heroes and items see it: every m.* they call. LunchRules implements it from LW-26. ILunchEngine (LunchRulesTypes.cs) is the game and net side the rules call: game.spawn / despawn / fx / inputs / players_by_peer / entities, Net.players / is_bot / lab / my_id, buttons.flash, the shop RPC, mode.gd pname_of. LunchLabTests' fake and the Unity mode (LW-30) implement it. _send_why / _send / pay landed with LW-11 (LW-15 skips them).

**Core still missing** (all pure; engine calls go through one `ILunchHost` that the exporter records; global
randf/randi go through GodotGlobalRandom):
- Items: buy / sell / use / tick, lunch_items.gd:130-248.
- Heroes:
  - Data and ranks :15-221.
  - Stats, mitigation, XP and catch-up :229-433.
  - Status tick :437-505.
  - Attack :566-690.
  - Cast and channel :694-1046.
  - bot_cast / bot_items :1051-1226.
- Mode:
  - Consts and geometry :1-160, 243-316.
  - Pick :609-701.
  - Buttons and LED text :704-824.
  - Clubhouse and lunch :855-1088.
  - Bounty, XP share, combat :1252-1333, 1546-1708.
  - Toy targeting :1334-1545.
  - Waves, sends and economy :1709-1793, 2535-2638.
  - Towers :1825-1971.
  - Zones :1972-2097.
  - Kids :2098-2268.
  - Aim helpers :2269-2400.
  - Pings :2697-2829.
  - Pets :6188-6567.
  - Jungle :6568-6800.
  - Bots :2836-3916.
  - Server tick, HUD and results :3917-4352, 4649-4734.
  - Wire packing :4124-4205, 4353-4635.

**Must be Unity:**
- Players and toys (velocity-steered `prop`s with `net_sync=false`, :1176-1251, 1424-1545).
- The scene, projectiles, fx and messages.
- All of lunch_feel.gd and lunch_ui.gd.

**New shared pieces:**
- **S-NET-STREAM:** a per-mode compact entity stream that bypasses snapshots. Toys go at 11 B each, 10 Hz (:4124-4199).
- Creep steering stays mode-local: lane points and desired velocity, no navmesh; bots route over a waypoint graph
  (:2989-3098).
- Team pings stay mode-local; promote them to S-PING if Tower Wars wants them.

**Shared pieces used:** S-FW, S-BLD, S-PROP (PROP-04 velocity props), S-BTN (chests SEND x7, locker PICK, SHOP), S-AIM
(ground spot), S-KIN (haste, slow, lunge), S-NET (18 messages), S-AUD (31 `audio/lw_*` banks), S-FX, S-UI-HUD,
S-UI-MODE, S-UI-RES, S-UI-PRE, S-LAB-SETTINGS, S-SMOKE.

**Messages:** each Godot RPC becomes one Unity message.

| Godot RPC (line) | Unity message |
| --- | --- |
| `_c_shop` 827 | LwShopMsg |
| `_c_cast` 2437 | LwCastMsg |
| `_c_sfx` 2443, `_c_sfx_t` 2462 | LwSfxMsg |
| `_c_cue` 2510 | LwCueMsg |
| `_s_act` 2570 | LwActMsg (client to server) |
| `_c_shot_u` 2680, `_c_zone_u` 2686 | unreliable messages |
| `_c_feed` 2692 | LwFeedMsg |
| `_s_ping` 2713, `_c_ping` 2771 | LwPingMsg |
| `_c_coin` 2831 | LwCoinMsg |
| `_c_toys` 4168 | LwToysMsg (unreliable) |
| `_c_slow` 4504, `_c_fast` 4553 | LwSlowMsg / LwFastMsg |
| `_c_hit` 6894, `_c_line` 6907, `_c_callout` 6946 | LwHitMsg / LwLineMsg / LwCalloutMsg |

**Labs** (set-up :4744-4766, dispatch :4768-4816; `Tests/PlayMode/LunchLabTests.cs`):

| Lab | Set-up | Asserts |
| --- | --- | --- |
| lunch, lunch_bots, lunch_6v6 (Slow) | 4748-4757, 5142 | every slot picked, casts > 0, attacks > 0, toys broken; LW_FULL: a winner |
| lunch_lane / siege / endgame | 5212 / 5333 / 5299 | lane balance hi 4-7, lo >= 2, avg gold 250-700; wave make-up 5/5, >= 2 broken by 40 s; a steal ends the match |
| lunch_pick / heist / repair / steal | 5362 / 5427 / 5473 / 6039 | teammate's hero refused, enemy's ok, RANDOM bonus 50; the host thief steals and wins; a wall snaps back at 50% HP |
| lunch_tower | 5532 | shoots a toy first, switches to a kid; 50 / 100 / 25 damage gates; lock order |
| lunch_sends / pot / combat | 5605 / 5654 / 5828 | refusals, queued 4, income +1, wallet 165; item stats, 6 slots, sell-back 80, cooldown; every hero ranks, 4 casts each |
| lunch_feel / sound | 4840 / 5036 | wind-up, lunge, crit, taunt; no missing sfx, 1 alert after 2 hits |
| lunch_ping / walkie / jungle | 6085 / 6147 / 6801 | 2 mates answer, 0 enemies, rate limit; channel >= 2.9 s; 3 gnomes, gold 56.3, respawn 60 s, truck x1.15 |
| lunch_net (two-process) | 5964 | < 40,000 B/s per player |
| shared | lunch_settings, bots(_off)_lunch, walls_lunch, unstuck_lunch | section-1 cards |

**Cards:**

| Id | Source | Target | Test | Deps | Size | Machine |
| --- | --- | --- | --- | --- | --- | --- |
| P4-LW-01 **DONE** (PC: areas lunch_heroes, lunch_rules; lunch_bots with LW-23) | extend tools/port_export/lunch_wars.gd: heroes, rules, bots | areas lunch_heroes, lunch_rules, lunch_bots + LunchTypes.cs, ILunchHost, stubs | goldens | - | M | VM |
| P4-LW-02..06 **DONE** (PC: LunchHeroesTests) | heroes.gd 15-221 / 229-433 / 437-505 + 694-748 + 1020-1046 / 749-1019 / 566-690 | Core/LunchWars/LunchHeroData.cs, LunchHeroes.Stats / .Tick / .Cast / .Attack.cs | LunchHeroesTests.* | 01 | S x 4, M | PC-ok |
| P4-LW-07 / 08 **DONE** (PC: LunchItemsTests.Shop, LunchHeroesTests bots) | items.gd 130-248 / heroes.gd 1051-1226 | LunchItems.Shop.cs / LunchHeroes.Bots.cs | LunchItemsTests.Buy / .BotCast | 03 / 05, 07 | S / S | PC-ok |
| P4-LW-09..11 **DONE** (PC: LunchRulesTests; ILunchEngine) | wars 1-160 + 243-316 / 470-701 / 704-824 | LunchRules.Consts / .Pick / .Buttons.cs | LunchRulesTests.* | 01 | S x 3 | PC-ok |
| P4-LW-12..14 **DONE** (PC: LunchWorldTests) | 855-1088 / 1252-1333 + 1546-1708 / 1334-1545 | LunchRules.Club / .Combat / .Toys.cs | .Club / .Combat / .Toys | 09, 13 | M x 3 | PC-ok |
| P4-LW-15..20 **DONE** (PC: LunchWorldTests, LunchBotsTests) | economy / towers / zones / kids / aim / pings (ranges above) | LunchRules.Economy / .Towers / .Zones / .Kids / .Aim / .Pings.cs | one test each | 13 | S x 6 | PC-ok |
| P4-LW-21 / 22 **DONE** (PC: LunchPetsTests, LunchWorldTests) | 6188-6567 / 6568-6800 | LunchRules.Pets.cs / .Jungle.cs | .Pets / .Jungle | 14 | M x 2 | PC-ok |
| P4-LW-23..25 **DONE** (PC: LunchBotsTests; LW-14b ToysTick: LunchSteerTests) | 2836-3102 / 3103-3448 / 3449-3916 | LunchBots.Route / .Plan / .Push.cs | LunchBotsTests.* | 09, 08 | M x 3 | PC-ok |
| P4-LW-26 **DONE** (VM, master 45798bdb: LunchRules.Host.cs + .Session.cs, LunchSessionTests 2/2) / 27 **DONE** (PC: LunchCs = all of _client_state + LunchRules.MeRecord / TruckBack; Core/LunchWars/LunchNet.cs packers, LunchNetServer (_net_send's per-peer memory), LunchNetClient (_c_slow / _c_fast / _cl_rebuild); LunchWarsMode.Net.cs LwSlowMsg 360 / LwFastMsg 361 (stream 3); LunchNetTests vs golden lunch_net (Godot's own packers / decoders), LunchNetPlayTests (a real client's R.Cs and LEDs)) | 161-242 + 3917-4352 + 4649-4734 / 4124-4205 + 4353-4635 | LunchRules.cs (state, tick, hud, results) / LunchNet.cs | .Sessions / .Wire | 12-22 | M / S | PC-ok |
| P4-LW-28 / 29 **DONE** (VM: LunchWarsMode.cs + .Entities.cs) | 1-57, 317-469 + lobby / intros META / 832-854, 973-1000, 1089-1251, 1796-1824 | LunchWarsMode.cs + asmdef / .Entities.cs | LunchLabTests.Builds | S-FW, S-BLD, S-BTN, S-PROP | M x 2 | VM |
| P4-LW-30 **DONE** (VM: LunchWarsMode.Engine.cs; lunch_siege) | ILunchHost impl, toy steering, 581-608, 2262-2268, 4212-4230 | LunchWarsMode.Server.cs | lunch_siege | 26, 29, S-KIN | M | VM |
| P4-LW-31 **DONE** (PC: LunchWarsMode.Net.cs, 17 messages at 360-376 (slow / fast, shop, cast, sfx (team loudness), cue, act, shot, zone, feed, ping ask / ping, coin, toys, hit (HIT_FX_R), line, callout); Relays counts kept; the client side counts ClRelays and raises ClientFx (the hook LW-32..38 draw from; the host's own window gets the same calls locally); RequestAct / RequestPing; the toy stream: toys NetSync=false, LunchNet.PackToys / ReadToys, 10 Hz on its own stream, the client's lead + ToyHp; LunchNetTests.ToyStream, LunchNetPlayTests.RelaysAndToysReachTheClient) | the 18 RPCs + the toy stream | LunchWarsMode.Net.cs, LwMsgs.cs (S-NET-STREAM) | 2-client smoke | 27, S-NET | M | PC-ok |
| P4-LW-32 / 33 **PART** (PC: Modes/LunchWars/LunchFeel.cs = lunch_feel.gd 1-545 from the LW-31 ClientFx hook: who sees a hit, flash, hit stop, squash, sparks + pop, impact sounds, punch-in numbers, hurt, shake via CameraRig.ShakeOffset (h / v_offset), cast rings, telegraph lines, the KO callout (Banner* data + sounds), the per-frame decay; placeholder looks; LunchFeelTests. + the target ring (615-677: LunchFeel.PickTarget / Score, LunchFeelTests.TargetPick). + the local swing on the press (VM 2026-12-11: LunchFeel.Swing from LunchWarsMode.LocalBits, the attack-melee-right pose for 0.22 s, cooldown 0.9 x acd; LunchFeelTests.LocalSwing) + the hurt edge and KO banner (drawn by LunchHud, LW-38 row). Open: the toy models' walk / idle (546-611, models not imported), Settings > Screen effects (FxScale)) | lunch_feel.gd 1-433 / 434-690 | LunchFeel.cs / .Tick.cs | lunch_feel (fx) / manual | 31, S-FX | M / S | PC-ok |
| P4-LW-34..38 **PART** (PC, LW-38's world effects: Modes/LunchWars/LunchWorldFx.cs = lunch_ui.gd 2112-2286 from the LW-31 ClientFx hook: shots (fly, lob arc, trail via LunchFeel.Trail, shot_sfx), ground zones, coin pops; LunchWorldFxTests. + LW-36's model: Modes/LunchWars/LunchShopModel.cs (lunch_ui.gd 747-812 / 1164-1176 / 2038-2066: cells, prices for your items, affordable at home, owned ticks, wallet / key lines, the pad's rows and columns), opened by the shop relay, LunchWarsMode.ShopBuy / ShopSell = _s_act 4 / 5; LunchShopTests + a real client's open / buy in LunchNetPlayTests. + LW-37's kill feed model: Modes/LunchWars/LunchFeedModel.cs (lunch_ui.gd 2068-2109: rows from the feed relay, five at most, 8 s fade; LunchWarsMode.FeedRows; LunchFeedTests + a real client's row). + the pings: LunchWorldFx.PingSpot (_ping's ground spot, 60 m), PingAtCrosshair (-> RequestPing), ShowPing (beam + ring 4 s, clink / tick; the icon and minimap flash wait for the HUD); LunchWorldFxTests.PingSpot + a real client's ping marker. **+ DONE (VM 2026-12-11): the mode panel API** (Game/UI/ModePanels.cs: ModeHudPanel = id, Godot anchors + offsets, Shown, Model, Close (Esc), TakesTab (Tab) + the VisualElement factory / painter; ModeBase.HudPanels() / PromptLift; UiRoot.Modes mounts the active mode's panels, ClientUi ticks them; ModePanelsTests) **and LW-34..38's panels** (Modes/LunchWars/LunchHudModel.cs = the data, LunchHud.cs = the panels and keys: bottom group, teammates, top strip, kill feed, minimap with fog and pings, channel bar, nap card, pick countdown + HERO LOCKER card, SNACK SHACK, Tab board, floating bars with the clutter rule, hurt edge, KO banner; keys F / Ctrl+F / 1-6 / B / G / middle click / P / Alt; icons ui/lunch via AssetSync; LunchHudTests: a real client's panels as models). Cut (owner rules): the hero card's and tooltips' body text, the shop's key line. Then (PC 2026-12-17) the rest: the hover tooltips (LunchHudModel.TipFor / ItemTip / Ranks = _tip_tick / _item_tip / _ranks, head + numbers only; the lw.tip card by the mouse while it's free), the pad's shop / slot navigation (LunchHud.PadButton = _pad_button: D-pad, R3 buy / sell / use, LB+R3 ping, L3 shop / recall; the tip follows the highlight), the aim indicators and hero looks (LunchLooks.cs: Indicator / HeldSlot / IndicatorTick = _indicator_tick, Dress / LooksTick = _dress / _looks_tick), the ability chips from the actions' keys (LunchHudModel.KbKey = _cap(hud.key_of(AB_KEYS[k])); they follow Settings > Controls once rebinding lands). LunchHudTests.AimAndKeys + ClientSeesTheHud.) | lunch_ui.gd 1-841 (no tip body text) / 842-1177 / 1178-1785 / 1786-2111 / 2112-2363 | LunchHud.cs (+ .Input / .Tick / .Map / .World) | EditMode builds; lunch_ping (client) | S-UI-MODE | M x 4, S | PC-ok |
| P4-LW-39 **DONE** (PC: LunchWarsMode.Client.cs: CAST_SFX (33 icons, every hero's 4 abilities covered) + on_cast's sounds (lw_ult under ultimates) as kid sounds through LW-31's sfx; local_input_bits (pad: B is R, LB + a point is learn; Unity.InputSystem added to the asmdef); prompt_for stays "" (owner rule); the 31 lw_* banks come with AssetSync; the relays' sfx / cues play via LW-31's messages; LunchSoundTests) | 1295-1313, 2401-2534, 4636-4648 (cut the instruction text) | LunchWarsMode.Client.cs + lw_* banks | lunch_sound | 31, S-AUD | S | PC-ok |
| P4-LW-40 **DONE** (VM: the bots' SetInputs / BotsOn in .Engine.cs, unstuck in LunchWarsMode.cs; Core drives) | the bot driver (plan into inputs), unstuck 4722-4734 | LunchWarsMode.Bots.cs | lunch_bots | 25, 30, FW-08 | S | VM |
| P4-LW-41..46 **DONE** (VM: LunchLabTests 14/14, 4 Slow; lunch_combat / jungle / feel / sound / net and the shared rows open) | harness 4735-4839 + the lab rows above, in 6 groups | Tests/PlayMode/LunchLabTests.cs | itself | 30-40 | M x 3, S x 3 | VM |

**PC handoff (2026-12-11, VM session): Lunch Wars' PC-ok cards.** The server side runs on the VM:
`tools/unity_gate.sh LunchLabTests` (14 labs; Godot baselines in the class doc) and
`LAB_PORT=... tools/unity_smoke.sh --mode=lunch --bots=3` (SMOKE OK: 3 --bot clients + 3 slot bots pick, push both lanes and fight; `LW_DEBUG=1` prints the bots every 10 s). What a client has today: the map, every button and LED (the
host's LEDs read `R.Cs`; remote LEDs show their static text until LW-27), player bodies, and every toy / tower / wall as
an ordinary snapshotted prop. Open, all PC-ok:
- **P4-LW-27 DONE (PC; row above).** Was: `LunchRules.ClientState(me)` (Core, LW-26) fills only the LunchCs
  subset the LEDs read (pick, clk, kids' heroes, me.w, boss, broken, q, wave). Extend LunchCs with the rest of
  _client_state (tl, kos, wn, recess, ls, walls, tw, kids' K/D/A / items / net worth, hp / nap / fl maps, truck and the me
  record: `KidFlags` and `NetWorth` are in Core already) and port _pack_slow / _pack_fast / _c_slow / _c_fast as pure
  byte packers (golden: extend tools/port_export/lunch_wars.gd). `ServerTick` sets `R.CsDue` every 0.25 s: the mode
  clears it in `LunchWarsMode.ServerTick`, which is where the sends go.
- **P4-LW-31 DONE (PC; row above; the messages live in LunchWarsMode.Net.cs, not a separate LwMsgs.cs).** Was: Every relay the rules make already lands in
  `LunchWarsMode.Engine.cs` (`ShotFx`, `ZoneFx`, `LineFx`, `HitFx`, `Feed`, `Callout`, `CoinFx`, `OnCast`, `ShopRpc`,
  `PingRpc`, `TeamCue` / `CueTo`); today they are counted in `Relays` (the labs read it) and the cues go out as
  `Game.Sfx`. Replace the counters with the messages in the table above (keep the counts: the labs assert on them).
  The toy stream: mark toy props as not snapshotted (`_spawn_toy`'s net_sync=false) and stream 11 B per toy at 10 Hz;
  `_s_act` (LwActMsg, client to server) goes to `R.Act(pid, kind, arg)`. Copy out of each received message at once
  (FishNet reuses one instance per type). Test: lunch_net (two processes, under 40 kB/s a player).
- **P4-LW-32 / 33 (LunchFeel.cs).** Client fx from those messages (wind-ups, lunges, crits, KO callouts, coin pops).
- **P4-LW-34..38 (LunchHud.cs, UI Toolkit).** The minimap, the teammates column, the ability bar (Q / E / R / F; the
  heroes read F's cast through `_s_act`, Ctrl+key learns: bit 256 is already the learn modifier), the SNACK SHACK panel
  (opened by `ShopRpc` / `ShopLocal`), the Tab scoreboard, the hero card (icon, name, numbers; no tip body text, owner
  rule) and `LocalInputBits` (pad remap, lunch_wars.gd 1301-1312). lunch_pot's pad checks (`pad_sell`, `pad_y`) report
  "no ui" until the shop panel exists. Diegetic first: the chest / locker / shack LEDs already carry their numbers.
- **P4-LW-39 (LunchWarsMode.Client.cs + the 31 audio/lw_* banks).** The sounds are named in the relays (`sfx:<ev>`
  and `cue:<ev>` in `Relays`); lunch_sound needs the banks.
- Also open (not PC-only): the TOY_MODELS models and the camp / pet looks (boxes for now), Build.Paint / Banner text,
  lunch_combat and lunch_jungle as PlayMode labs (their rules are golden-checked in Core), lunch_settings, bots_lunch /
  bots_off_lunch / walls_lunch / unstuck_lunch (shared S-LAB rows). Bot casts in the 130 s lunch lab are 8 against
  Godot's 23 (attacks 126 vs 151): worth a look when tuning (the bots cast through `BotCast`, not inputs).

**Size:** 46 cards: 19 S, 26 M and 1 M exporter. 35 are PC-ok. That is roughly 11,000 C# lines: Core about 5,000 (27
cards), Unity mode, UI and feel about 4,500, tests about 1,500.

**Risks:**
- The toys are velocity-steered physics props, so PhysX damping will move lane timing. lunch_lane and lunch_siege are
  the guards.
- With 130 toys per team, the stream must stay under 40 kB/s per player.

### 6.6 Totals for section 6

| Area | Cards | Done | PC-ok | Rough C# lines |
| --- | --- | --- | --- | --- |
| YARD | 20 | 3 | 9 | 3,500 |
| CAS | 61 | 0 | 18 | 21,000 |
| TW | 52 | 0 | 39 | 13,000 |
| KART | 33 (+4 shared) | 0 | 11 | 7,800 |
| LW | 46 | 0 | 35 | 11,000 |
| **all** | **216** | **3** | **112** | **~56,000** |

New shared pieces this section adds to section 1: S-CBTN, S-MCAM, S-SEAT, S-GUARD and S-SUBLVL (casino); S-RTS-01/02
and S-TIP-01 (Tower Wars); S-BLD-MESH, S-BLD-LIGHT, S-CAM-VEH and S-VEH-PRED (kart); S-NET-STREAM (Lunch Wars).

## 7. Visual audit (VM, 2026-12-11)

How it was run: the Linux player build (`unity-first-open` after 7854f339) under Xvfb. For each registered mode there
was a dedicated server, one windowed `--bot` client joined over the network (the realistic client path, 1280x720),
and two headless `--bot` clients. Each run took 2-3 `--shot` pictures mid-match. The casino used `--casino-smoke`
and Lunch Wars' Tab board used `--lunch-board`. The pictures and logs are in
`~/Projects/smuckodome-shots/vm_shots/audit/` (`<mode>_N.png`, `logs/<mode>_{server,client,bot1,bot2}.log`). There
were no exceptions in any mode's log after the fixes below. The first pass, against a stale server build, logged
`dropped a bad message 2` on every client: rebuild both players together.

**Fixed in this pass** (one commit each): the kart dash mast on a joined client (a778b3b9); slot-bot names on the
Lunch Wars Tab board (704966b3); `-1` on results-card rows (da60a0b5); announcements drawn over the title and clock in
every mode, because the UI root was 0 px tall (5ce80171); raw `{move}` / `{drive}` / `READY [{vote}]` tokens on the
pre-match screen (26ffedb2); Big Rick's course label clipped by its bar (963b4a66); TLTW yards reading SOMEONE'S
YARD (6f293da2); magenta casino confetti (61489ba4); a casino client NRE when aiming at a machine (657b6e84).

**Open items** (one line each: mode | what is wrong | owner). PC-ok = UI / data that stays clear of S-BLD and movers.

| # | Mode | What is wrong | Owner |
| --- | --- | --- | --- |
| 1 | all | Every `Build.model` prop is a tinted box: only `characters` and `wear` are imported (48 of Godot's ~470 .glb). It is the biggest visual gap (trees, furniture, the toy rack, karts, the casino décor). It is placeholder by design (BLD-05) until the art redesign. | VM |
| 2 | all IMGUI HUDs | **FIXED (PC)**: Game/UI/HudText.cs (a rimmed UI Toolkit label panel: bold, ink outline, shadow); each mode's HudPanels(): Paintball (round, clock, team points, problems, feed, GUST, PAINT, ammo, board), Siege (chips + money), Deadline (ROUND / clock, money / gun), Sentai (phase row, CITY DOWN, kaiju, call-out card, caption), Artillery (the WIND line). Drawings (crosshairs, tints, hit markers, the weapons case, world nameplates) stay IMGUI. HudTextTests. The default-skin IMGUI text is small and grey with no rim, so it can't be read against the sky. This covers the Paintball top line and the PAINT / MARKER corners, Sentai's CITY DOWN / GROW board, Deadline's corners, Artillery's WIND line, and the Siege lines. Move them onto the UiStyle text (HudScreen's rimmed labels). | PC-ok |
| 3 | all round modes | Top-left status lines (ROUND x of 3, Rounds:, Points:, IT:) are lines on the screen. Godot has them too, but the owner's rule says info goes on objects or the Tab card. This is a design call. | PC-ok |
| 4 | Siege | **FIXED (PC)**: the phase and role lines are no longer drawn (UiPhase / UiRole stay as data); SiegeLabTests.Upgrade checks. Instruction lines under the bars ("BUILD YOUR HUT · 6 s", "SIEGE · knock their tower down") and a role line at the bottom ("RED · BUILDER"): the owner's no-instruction-lines rule. | PC-ok |
| 5 | Driveway Hockey | **FIXED (PC)**: DrivewayHockeyMode.Hud() applies HockeyRules.HudLines (game.gd:736-742: the goals right under ROUND, then "Rounds: RED n  BLUE n"); DrivewayHockeyLabTests.HockeyGoal checks. The top-left lines show two contradicting scores ("RED 0 BLUE 0" and "RED 1 - 0 BLUE"). | PC-ok |
| 6 | Kart | The chase camera has no collision: it sits behind or inside the alley walls and fences, and the kart is hidden (kart_2). **FIXED f93acd41 (+ b32e7102, the room clamp last)**: the arm skips a client's puppets (Godot puppets are layer 0), a ray back from the arm's end finds a wall the sweep starts inside, and the eased pivot never crosses a wall from the body (retake: Back Alley, 6 shots). | VM |
| 7 | Yard / casino | The third-person camera sometimes pulls in to the back of the head, which fills the screen (lobby_3, casino_v2_1/2/4). **FIXED f93acd41**: in the yard it was other players' puppet colliders behind you (Godot's arm never hits puppets). Indoors the arm still stops at real walls, as Godot's spring arm does. | VM |
| 8 | Sentai | The camera ends up inside the giant kaiju / robot spheres, so the whole screen is one colour (sentai_2/3). The call-out words ("ORANGE THUNDER!!", "ORANGE!", "WHITE SPLASH!!") draw on top of each other. **FIXED 46647e93** (the rig pulls out to 24 / 30 m inside a giant or the robot, view.gd:233-237; shake / FOV on the rig; pop words that would start on one still floating start a line above it) and 0f8ff22c (the pilots' character models are hidden inside the giants). | VM |
| 9 | Prop Hunt | `--bot` clients stand still and never disguise, so hiders stay people all round (status: 0-1 moving). Core PhBots exists, but the net-bot path doesn't seem to reach it. **FIXED 0f8ff22c**: the bots did disguise and lock (server log), but only the placeholder "look_" parts were hidden, not the character model; Looks.IsBodyLook covers both (Prop Hunt, Sentai, Big Rick, Critter Court). | VM |
| 10 | LTW | (PC: HUD up, TwHud on HudPanels; see P4-TW-25 / 26) There is no HUD at all: gold, lives, the build bar and the send cards (TW UI cards, 6.3). The `--bot` client lanes stay empty (no towers in 50 s). **Bots FIXED ffa3ac70**: Roster.IsBot means "not a peer"; Godot's Net.is_bot (a --bot client) is now TowerWarsModeBase.BotClient. Every yard builds in the first 30 s. | PC-ok (HUD) / VM (bots) |
| 11 | TLTW | (PC: HUD up, see P4-TW-25 / 26; the lane labels and bots stay VM) There is no HUD either. The two-line SOLD lane labels overlap the neighbour's label. The `--bot` client yards don't build. **Bots FIXED ffa3ac70; labels FIXED 98453cdb** (the yard signs face their yard instead of billboarding, so across the road they narrow with their lanes). | PC-ok (HUD) / VM (bots) |
| 12 | results card | **FIXED (PC)**: Game/UI/ResultsCardView.cs = results_card.gd in UI Toolkit on the UI root (opaque cards over a dim, the podium / grid / team columns / NO PAYOUT stamp, chips with tips, MVP, YOU / BOT, pay counting up, the footer, Tab details, the fit); CardMsg now carries the whole card. Portraits: Game/UI/Portrait.cs = portrait.gd (the real character, look, outfit, team tint, on its own layer and camera; live on the podium, a still head on the cards); the initial where nothing draws. ResultsCardTests, ResultsLabTests.CardReachesAClient. The IMGUI placeholder card is see-through, so the yard's world signs (SMUCKODOME, CHAMPION, LOSER) read through it. It needs the real results_card.gd (S-UI-RES). | PC-ok |
| 13 | Floor Is Lava | The lava is a flat yellow plane, not Godot's lava look. One shot has the camera inside a floor block. The bots topped out at floor 2 and the match ended in ~35 s. **FIXED d9d1bd36** (Game/World/Shaders/Lava.shader = LAVA_SHADER, minus the depth rim) and **4a7ff3b6** (the bots: a predicted kinematic body steps with FreshInputs, so DriveNetBots' frame was ignored and the --bot clients wandered and all toasted ~25 s in; Godot's labs climb the routes; with the fix they climb and last past a minute). The camera-in-a-block shot: covered by f93acd41's ray back from the arm's end; the short arms left in the retake are real room walls. | VM |
| 14 | Fire Wars | The fire is plain orange spheres. The "BLUE SIDE" floor lettering reads mirrored from the red side: check it against Godot's orientation. **FIXED 29b18226** (FireFx = fx.gd Fire: flames, halo, smoke, embers, light, the pane's glow). BLUE SIDE is Godot's own: yaw 0 / 180 so each side reads from its own pavement (firefighters.gd:176); from the red side it reads upside down, as in Godot. | VM |
| 15 | Deadline | The HUD says ROUND 0 through the buy phase. The level is all grey boxes. **ROUND 0 FIXED 8687ba06** (no tally or clock before round 1, the break's NEXT 0:SS). The grey level is art (parked). | VM |
| 16 | Artillery | The top line says ROUND 0. A pale see-through band crosses the island's base below the sea line. **FIXED b1ba18e9** (ROUND rot + 1 / the sudden-death round) and **27eb8d82**: the band is the terrain's rock layer (ROCK_C), not see-through; the terrain's noise texture is back so it reads as rock. | VM |
| 17 | Elevator | The camera is far off and static, so the players are tiny (elevator_1-3). Compare it with Godot's shaft camera. **No camera bug**: the rig matches Godot's (it follows you at 10 + (grid - 4) x 1.4 m, pitch -42; Godot's screenshot looks the same). In the audit the windowed --bot client had wandered off the platform before GO (Godot's --bot wander does that too), so the shots are the heckler's view from the balcony. | VM |
| 18 | pre-match | **FIXED (PC)**: the middle splits 1.25 : 1 as prematch_hud.gd (zero bases, 14 px apart; a long HOW IT PLAYS squeezed the right card), the tabs are natural-size and never shrink (size 14, 6 px), the backdrop is opaque (prematch_hud.gd:169-170 base). UiScreenTests.PrematchTabsAndBackdrop (its geometry half needs an editor with graphics: -nographics measures no text). The SETTINGS tab label wraps ("SETTING / S"). A world sign shows through the top bar (BACK ALLEY 500). | PC-ok |
| 19 | casino | A bot body floats near the ceiling over the Rec Room (casino_v2_3). It could be the smoke's teleport or a balloon, so it needs a check. **FIXED 1762fc4d**: a smoke bot knocked off a lounge club chair was pushed out of the chair at PhysX's 10 m/s (0.8 m to 6.8 m in a second); knocked sitters are put on the seat top first. | VM |
| 20 | server build | Every mode logs "Trying to access a shader but no shaders were included" once: the dedicated server still builds visuals (Mats). **FIXED 772d882a + 4b0799f6** (the primitives' own built-in meshes): Mats.Prim builds the primitive by hand with no graphics device (CreatePrimitive's default material was the shader access); Deadline's perk recolour is skipped there. All 31 modes load clean. | VM |
| 21 | all | The adult theme isn't applied yet (TOY RACK, kids' yard text). This follows Godot and is the owner's 12-05 rule. | VM |

VM pass 2 (2026-12-17, `unity-first-open` up to 5261062d; the TW cursor's pan drives CameraRig.FocusOffset since 5261062d): the VM items above were retaken through the yard vote (every
client votes the mode, so nobody joins late) and looked at; shots in `~/Projects/smuckodome-shots/vm_shots/audit/retake/`.
Left for later: #1 and #21 (art, parked), Fire Wars' flame-shaped sprite and wall soot, the lava's depth rim.

Modes with nothing beyond the shared items above: Sprinkler Jump, Patio Panic, Bucket Brigade, Driveway Avalanche,
Yard Sale, Fuse Box, Lawn Chairs, Tug of War, Duct Tape Bridge, Yoga Ball Sumo, Mow Your Stripes, Grandma's Nap,
Cookout Line, Big Rick, Critter Court, Lunch Wars.
