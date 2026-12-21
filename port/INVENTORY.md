# Port inventory: every GDScript file, classified

Generated 2026-12-08 from `git ls-files '*.gd'` on the port branch (merge of master 2b8e6cd), by measuring each file (lines,
preload/extends dependencies, engine API use per function, random number use) and then classifying by hand.
Excluded: the parked modes (Moving Day, Hot Tub Rally + hot_tub_tracks, Hose Down, Ready or Not, Duck Duck Goose) and
the labs (`*_lab.gd`, `labs.gd`, `scripts/modes/lab.gd`: 48 files, 23,796 lines). The labs are the specification: their checks
become tests (docs/port/labs/ has the specs written so far).

## Categories

| Code | Meaning | Who | Files | Lines |
| --- | --- | --- | --- | --- |
| P | Pure logic, whole file (phase 1, golden tests) | local model | 38 | 13,382 |
| M | Mixed: the listed pure functions go to phase 1 (or with the mode); the rest is an engine-facing leaf | local model, Claude skeleton | 68 | 107,256 |
| E | Engine-facing leaf (phases 2-6) | local model, Claude skeleton | 73 | 29,153 |
| C | Core design: interfaces other code depends on, networking, player, camera, physics, casino fairness | Claude | 55 | 25,417 |
| T | Test / dev tooling (becomes tests or editor tools) | - | 6 | 2,420 |
| X | Not ported: replaced by an engine feature | - | 1 | 28 |
| | **Total in scope** | | **241** | **177,656** |

Phases (docs/designs/unity_port_plan.md): 1 pure logic, 2 vertical slice (network core, player, camera, yard, pre-match,
results, one small round game), 3 mode framework, 4 small and medium modes (smallest first), 5 casino, 6 large modes
(Deadline, Lunch Wars, both Tower Wars, kart).

## Phase 1 queue (tonight): leaves first

Each row is one task card (port/HARNESS.md for the loop; CONVENTIONS.md and CHEATSHEET.md for the rules). A row with
several files is several cards in the order given. "RNG" says which generator the code draws from, which decides
the C# type and whether golden data is possible (HARNESS.md "Random numbers"):
`rng.*` = a RandomNumberGenerator (Core.Rng.GodotRng); `Seeded` = scripts/procgen/seeded.gd (Core.Procgen.Seeded,
its `shuffled` uses randi_range); `global rand*` = randi()/randf()/randf_range() (Core.Rng.GodotGlobalRandom); 
`Array.shuffle` / `pick_random` = the global generator, `j = rand() % (i+1)`. **PROPERTY TESTS** marks files whose
unseeded global draws cannot have golden data unless the export calls `seed(n)` first: test properties (and, where
the export can seed, golden too).

Already done on master (HARNESS.md "Ported so far"): Godot RNG, seeded.gd draw helpers, games/blackjack/rules.gd.

| Card | GDScript (lines) | RNG | C# target | Needs first | Tests | Notes |
| --- | --- | --- | --- | --- | --- | --- |
| L1-00a | (Core compat layer) | - | Core/Gd/GdVar.cs (Int, Float, Truthy, Equal) | - | golden gd/var (export: int()/float()/to_int() on a table of values) | Signatures exist; fill the bodies. |
| L1-00b | (Core compat layer) | - | Core/Gd/GdVar.cs GdJson (Parse, Stringify) | L1-00a | golden gd/json (export JSON.stringify / parse_string of nested values, with and without indent) | Hand-written parser/writer; numbers parse to double. |
| L1-00c | (Core compat layer) | - | Core/Net/NetTypes.cs NetWriter/NetReader + InputFrame.Of | - | round-trip property test (no golden) | Little-endian, zig-zag varints, UTF-8 strings. |
| L1-01 | `scripts/press_track.gd` (39) | - | Core/Net/PressTrack.cs | - | golden: step() sequences -> packed_pc/packed_d |  |
| L1-02 | `scripts/looks.gd` (52) | hash() | Core/Players/Looks.cs | GdMath.HashString | golden: resolve() over names (hash(String) is djb2: GdMath.HashString) |  |
| L1-03 | `scripts/feel/climb.gd` (52)<br>`scripts/feel/profiles.gd` (71) | -<br>- | Core/Feel/ClimbTable.cs, Core/Feel/Profiles.cs | - | golden: the tables dumped as JSON; profiles.move/cam by name | name_of(mode) takes the profile name string. |
| L1-04 | `scripts/feel/weapon_feel.gd` (194) | rng.* | Core/Feel/WeaponFeel.cs | Core.Rng.GodotRng | golden: kick/reload_plan/ads_step/dl_spread/buf_*/shot_rng draws/dev_match | shot_rng(pid, n, k) returns a seeded GodotRng. |
| L1-05 | `scripts/lobby/casino/store.gd` (26)<br>`scripts/lobby/casino/help.gd` (162) | -<br>- | Core/Casino/Store.cs, Core/Casino/Help.cs | - | golden: data dump | Data and text only. |
| L1-06 | `games/artillery/weapons.gd` (63)<br>`games/artillery/names.gd` (67) | -<br>- | Core/Artillery/Weapons.cs, Names.cs | - | golden: tables + defaults/squad_for/clean |  |
| L1-07 | `games/artillery/sim.gd` (339) | - | Core/Artillery/Sim.cs | L1-06 | golden: shots over seeded terrains (trajectories, hits) | Pure static sim. |
| L1-08 | `games/artillery/terrain.gd` (525) | Seeded, hash() | Core/Artillery/Terrain.cs | Seeded | golden: generate(seed) grids, dig/fill ops | hash(PackedByteArray) in chunk_hash/full_hash is a peer-consistency check only: implement any stable hash, test it for equality between two C# builds, do NOT golden it. |
| L1-09 | `games/artillery/bot.gd` (294) | global rand*, Time<br>**PROPERTY TESTS** | Core/Artillery/Bot.cs | L1-07, L1-08, BotRules.Skill | golden with seed() in the export (global randf/randf_range) + property tests | Uses global rand*: pass a GodotGlobalRandom. |
| L1-10 | `scripts/modes/paintball/guns.gd` (152) | rng.* | Core/Paintball/Guns.cs | Core.Rng.GodotRng | golden: gun table, cone(dir, deg, rng) with seeded rng |  |
| L1-11 | `scripts/modes/ltw_races.gd` (431) | - | Core/TowerWars/Races.cs | - | golden: race tables and lookups | Shared by LTW and TLTW. |
| L1-12 | `scripts/modes/lunch_items.gd` (337) | - | Core/LunchWars/Items.cs | - | golden: item tables, costs, lookups |  |
| L1-13 | `scripts/teams.gd` (164) | Array.shuffle<br>**PROPERTY TESTS** | Core/Teams/TeamPlanner.cs | - | property tests (balanced sizes, penalty never worse than a join-order split) + golden with seed() for plan() | plan() uses Array.shuffle (global): GodotGlobalRandom.Shuffle. overlay()/dress() are engine: leave them out (Game). |
| L1-14 | `scripts/lobby/casino/chips.gd` (210) | Time | Core/Economy/Economy.cs ChipsRules | Wallet | golden: every function on generated wallets; day_id with fixed bias | Signatures exist. day_id takes biasMinutes instead of reading the clock. |
| L1-15 | `games/poker/cards.gd` (413) | global rand*, Array.shuffle<br>**PROPERTY TESTS** | Core/Poker/Cards.cs | - | golden: rank/eval/side pots/names; property tests for deck + equity (randi() %, Array.shuffle: global) | Used by the casino poker table too. |
| L1-16 | `scripts/procgen/seeded.gd` (231) | Seeded, rng.* | Core/Procgen/Seeded.cs (symmetry helpers only) | done parts | golden: mirror_x/z, rotate_n, ring, yaw_* on Vector3/Vector2/Rect2/AABB | The draw helpers are already ported (HARNESS.md). Use GdTypes Aabb/Rect2 and System.Numerics vectors. |
| L1-17 | `scripts/procgen/walk.gd` (399) | - | Core/Procgen/Walk.cs | - | golden: grids, flood fills, sight lines on fixed inputs |  |
| L1-18 | `scripts/procgen/reach.gd` (590) | - | Core/Procgen/Reach.cs | L1-03 + player.gd constants PK_APEX_V, PK_G_APEX, PK_G_FALL, PK_G_UP, PK_JUMP, PK_JUMP_CUT, PK_JUMP_RUN | golden: jump arcs / reach checks | Copy those 7 constants into Core/Feel/PlayerConsts.cs (they stay in sync by test). |
| L1-19 | `games/grandmas_nap/procgen.gd` (489) | Seeded | Core/GrandmasNap/Procgen.cs | Seeded, Walk | golden: layout per seed + layout_hash |  |
| L1-20 | `games/critter_court/procgen.gd` (412) | Seeded | Core/CritterCourt/Procgen.cs | Seeded, Walk | golden: layout per seed + layout_hash |  |
| L1-21 | `games/sentai/procgen.gd` (392) | Seeded, rng.* | Core/Sentai/Procgen.cs | Seeded, Walk, GodotRng | golden: classic city (rng seed 7041) + seeds | Seed 0 = the classic city from RandomNumberGenerator seed 7041 (rng.*), others from Seeded. |
| L1-22 | `games/prop_hunt/procgen.gd` (892) | Seeded | Core/PropHunt/Procgen.cs | Seeded, Walk | golden: layout per seed + layout_hash | 892 lines: two cards (split at a function boundary near the middle). |
| L1-23 | `games/floor_is_lava/procgen.gd` (2822 since the room layouts) + `rooms.gd` (954) + `catalogue.gd` (201) | Seeded | Core/FloorIsLava/LavaProcgen*.cs (partial class: .cs tower/gen_floor/_try_floor, .Free, .Way, .Fast, .Room, .Check), LavaRooms.cs, LavaCatalogue.cs (generated tables), LavaCtx.cs, LavaTypes.cs | Seeded, Reach, Walk | DONE 2026-12-09: areas `lava_procgen` (catalogue, geometry, plan, ways, order) and `lava_tower` (floorgen, check, tower = generate() for 20 seeds); gates `FloorIsLava.LavaRoomsTests` 5/5, `FloorIsLava.LavaTowerTests` 3/3, Tol.Exact | **Left:** (1) the hand-made piece library (procgen.gd `_make_lib`, `_pc`, `_place`, `_pick_routes`, the `_r_*` / `_d_*` builders, Ctx's ladder/holds/tower/wshelf/solid/cyl/deco builders and reach_input's tower/wshelf/solid/ladder/holds records): unused while USE_LIB = false and CHAIN_P = 1.0 (TryFloor throws NotSupported if a hand piece is ever asked for); (2) `_debug` (FIL_DEBUG prints); (3) the fallback floor is ported but no golden seed falls back (it is 6 lines: classic HOLES copied); (4) `layout_hash` per floor was never in procgen.gd, not added; (5) game.gd's use of the layout (_build_layout, decor.gd drawing the parts, the critters' room_scale) is phase 4 engine code. The golden export loads the real procgen.gd through tools/port_export/_fil_load.gd (reach.gd's Player preload swapped for a shim). |
| L1-24 | `scripts/lobby/casino/pinball_sim.gd` (1384) | rng.* | Core/Casino/PinballSim.cs | GodotRng | golden: ball traces for seeded launches (Tol.Float32 if it uses Vector2 math) | 1,384 lines: four cards. |
| L1-25 | `scripts/cosmetics.gd` (229) | - | Core/Players/Cosmetics.cs (implements Economy.ICosmeticsCatalog) | - | golden: catalogue, valid/price/slot_of/clean/sorted lists | Only the catalogue functions (see the pure-function list); model placement stays in Game. |
| L1-26 | `scripts/wallet.gd` (287) | - | Core/Economy/Economy.cs WalletRules + WalletStore | L1-00b, L1-25, IFiles, ICrypto | golden: _from/earnings/length_pay/mvp_pay/buy/buy_chips/cash_out/wear; signed_copy/check_copy with a fixed secret | Signatures exist. |
| L1-27 | `scripts/records.gd` (398) | Time | Core/Records/Records.cs | L1-00b, IFiles, IClock | golden: record_match sequences -> file JSON + summary | Signatures exist. Time comes from IClock. |
| L1-28 | `scripts/net.gd` (801) | Time | Core/Economy/Economy.cs PartyLedger (net.gd:506-586 only) | - | golden: record_round sequences -> standings/board text | Only the ledger section. |
| L1-28b | `scripts/net.gd` (801) wallet section :602-730 | - | Game/Economy/WalletNet.cs (engine side: messages, peers; the rules stay Core WalletRules / WalletStore) | L1-26, IFiles, ICrypto (Game/Platform/UnityPlatform) | PlayMode: WalletNetTests (lobby.gd --lab=shop step for step; reconnect / restore) | P4-YARD-17b, PC 2026-12-11. |
| L1-29 | `scripts/prematch_settings.gd` (465) | - | Core/Settings/Settings.cs SettingsSchema | L1-00a, ISettingsModeHooks | golden: schema per mode id, choices, parse, check, cmdline, resolve | Signatures exist. |
| L1-30 | `scripts/map_vote.gd` (225) | pick_random<br>**PROPERTY TESTS** | Core/Settings/MapVote.cs (implements IMapVote) | map lists from kart_race.gd TRACKS / paintball maps.gd as data | golden for deterministic parts; property test for RANDOM (pick_random: global) |  |
| L1-31 | `scripts/prematch_store.gd` (284) | pick_random<br>**PROPERTY TESTS** | Core/Settings/Settings.cs SettingsStore | L1-29, L1-30 | golden: request scripts (set/lock/default/reset) -> values/votes/hud | pick_random (global) in one path: property test. |
| L1-32 | `scripts/bot_brain.gd` (159)<br>`scripts/bots.gd` (146) | global rand*, hash()<br>-<br>**PROPERTY TESTS** | Core/Bots/Bots.cs BotRules | GodotGlobalRandom | golden for Reaction/FlatDir/Press/Wander/RoundDefault/VoteOk/FillCount/Filler; property tests for Skill/AimError/Steer (global rand*, hash with a random salt) | Signatures exist. Engine parts (mem on the mode node, unstuck, fill/drive) stay in Game/Bots. |
| L1-33 | `scripts/music.gd` (129) | rng.* | Core/Audio/MusicPlan.cs | GodotRng | golden: shuffle(n, last, rng) with seeded rng; set selection |  |
| L1-34 | `scripts/intros.gd` (231) | - | Core/Modes/Intros.cs | META data | golden: card text per mode id | Reads META cards: pass them in. |
| L1-35 | `scripts/aim.gd` (154) | - | Core/Physics/Aim.cs (launch_dir, height_at, rising_at, _bisect only) | - | golden: launch_dir over a grid of targets/speeds (Tol.Float32) | add_target/cam_point/gravity_of/drag_of are engine. |
| L1-36 | `scripts/modes/paintball/maps.gd` (76)<br>`games/deadline/grid.gd` (183) | -<br>- | Core/Paintball/Maps.cs, Core/Deadline/Grid.cs | deadline floor.gd layout data | golden | grid.gd reads floor.gd constants/layout: port those as data first (pure functions of floor.gd, see the list). |
| L1-37 | `scripts/voice_codec.gd` (165)<br>`scripts/fake_lag.gd` (152) | -<br>rng.*, Time | Core/Net/VoiceCodec.cs, Core/Net/FakeLagSpec.cs | GodotRng (fake_lag) | golden: encode/decode frames; parse specs | Low priority: only if voice keeps this codec. |
| L1-38 | `scripts/modes/mode.gd` (844)<br>`scripts/modes/round_mode.gd` (728) | global rand*<br>Array.shuffle<br>**PROPERTY TESTS** | Core/Modes/Scoring.cs, Core/Modes/RoundMachine.cs | GdDict, GdSort, GdFormat, WalletRules | scenario tests with a fake IRoundHost, cases from docs/port/core_round_mode.md and the round_* labs (no golden: needs a running game) | PHASE 1b: Claude reviews every line (it is the base of 22 games). Array.shuffle in _it_order: GodotGlobalRandom. |
| L1-39 | (Core compat layer) | - | Core/Casino/<Table>Rules.cs, one per casino table | ChipsRules | golden per table: odds, payouts, outcome tables | Only the functions listed for each casino file in the pure-function appendix. Order: roulette, craps, keno, wheel, hilo, slots, derby, pachinko, pegdrop, balloon, climb, cross, wing_machine, bar, cashier, cigars, lounge, cage, blackjack (casino), poker (casino). STATUS 2026-12-09: hilo, cross, lounge, cage ported; cards 60-73 for roulette, craps, keno, wheel, slots, derby, pachinko, pegdrop, balloon, climb, wing_machine, bar, cashier, cigars; casino blackjack and poker not prepared. |

Status 2026-12-08 night (cards L1-00a..L1-18): done (ported, tests pass): L1-00a, L1-00b, L1-01, L1-02, L1-03, L1-05a/b,
L1-06a/b, L1-11a, L1-13, L1-16, L1-17, L1-18 (+ Core/Feel/PlayerConsts.cs). Cards for the local model (smuckodome-llm-runner/cards):
12 L1-00c, 17 L1-04, 22 L1-08a (Terrain.Grid.cs), 23 L1-08b (Terrain.Gen.cs), 24 L1-07 (after terrain: Sim needs it),
27 L1-10, 29 L1-11b + 30 L1-11c (TowerWars/RaceParts.cs), 31 L1-12 (class LunchItems in LunchWars/LunchItems.cs),
34 L1-14, 35 L1-15a (Poker/Cards.cs) + 36 L1-15b (Poker/CardsPots.cs). Moved out of phase 1: L1-09 artillery bot.gd
(stateful, reads the mode, wall-clock think budget, global randfn: port with the Artillery mode), guns.gd capsule_hit
(:97-123, Godot geometry helpers: engine side), lunch_items.gd buy/sell/use/tick (:129-243, with the mode),
terrain.gd pack/unpack (network).

Phase 1 whole-file total: **37 files, 13,095 lines** (the P rows above, plus the mode.gd / round_mode.gd / net.gd ledger and
casino-rule extractions, which port only the functions listed). games/blackjack/rules.gd and the seeded.gd draw helpers are
already done. Suggested calibration set (unity_port_plan.md "Calibrate"): L1-01 (~40 lines), L1-10 (152), L1-07 (339),
L1-11 (431), L1-24 first card (~400 of 1,384) with L1-23 card 1 as the long one.

## Phase 4 order (small and medium modes, smallest first)

Mode files only (helpers follow their mode). Each needs the phase-3 framework, its labs ported as tests, and a
two-client smoke run on a dedicated server before it counts as done.

**The card plan is port/PHASE4.md** (shared Unity pieces, wave order, one section per mode with its cards, labs and
assets). This table is the size-only order it started from; PHASE4.md section 2 groups the modes into waves instead.

| # | Mode file | Lines | Base | RNG |
| --- | --- | --- | --- | --- |
| 1 | `games/_template/game.gd` | 94 | round_mode.gd | - |
| 2 | `games/sprinkler_jump/game.gd` | 802 | round_mode.gd | global rand* |
| 3 | `games/driveway_hockey/game.gd` | 1,074 | round_mode.gd | global rand* |
| 4 | `games/patio_panic/game.gd` | 1,105 | round_mode.gd | rng.*, global rand*, Array.shuffle |
| 5 | `scripts/modes/tug_of_war.gd` | 1,141 | mode.gd | global rand* |
| 6 | `games/artillery/game.gd` | 1,190 | round_mode.gd | Seeded, rng.*, hash() |
| 7 | `scripts/modes/bomb_squad.gd` | 1,227 | mode.gd | global rand*, Array.shuffle, pick_random |
| 8 | `games/bucket_brigade/game.gd` | 1,287 | round_mode.gd | global rand*, Time |
| 9 | `games/driveway_avalanche/game.gd` | 1,313 | round_mode.gd | global rand* |
| 10 | `scripts/modes/cart_derby.gd` | 1,320 | mode.gd | global rand*, Array.shuffle |
| 11 | `games/yard_sale/game.gd` | 1,324 | round_mode.gd | global rand*, Array.shuffle, pick_random |
| 12 | `scripts/modes/tape_bridge.gd` | 1,506 | mode.gd | global rand* |
| 13 | `games/fuse_box/game.gd` | 1,635 | round_mode.gd | global rand*, Array.shuffle |
| 14 | `games/mow_your_stripes/game.gd` | 1,647 | round_mode.gd | Seeded, global rand*, Time |
| 15 | `scripts/modes/firefighters.gd` | 1,695 | mode.gd | global rand*, Time |
| 16 | `games/blackjack/game.gd` | 1,793 | mode.gd | rng.* |
| 17 | `scripts/modes/elevator.gd` | 1,806 | mode.gd | global rand*, Array.shuffle |
| 18 | `games/lawn_chairs/game.gd` | 1,848 | round_mode.gd | global rand* |
| 19 | `games/bumper/game.gd` | 1,897 | round_mode.gd | Seeded, global rand*, Array.shuffle, pick_random, Time |
| 20 | `games/poker/game.gd` | 2,503 | mode.gd | global rand* |
| 21 | `games/grandmas_nap/game.gd` | 2,547 | round_mode.gd | Seeded, global rand*, Time |
| 22 | `games/prop_hunt/game.gd` | 2,582 | round_mode.gd | Seeded, global rand*, Array.shuffle, Time |
| 23 | `games/cookout_line/game.gd` | 2,590 | round_mode.gd | global rand*, Array.shuffle, Time |
| 24 | `scripts/modes/paintball.gd` | 2,920 | mode.gd | rng.*, global rand*, Array.shuffle, Time |
| 25 | `scripts/modes/neighbor_siege.gd` | 3,200 | mode.gd | global rand* |
| 26 | `games/sentai/game.gd` | 3,256 | round_mode.gd | Seeded, global rand*, Array.shuffle, hash() |
| 27 | `games/big_rick/game.gd` | 3,814 | round_mode.gd | global rand*, seed() |
| 28 | `games/critter_court/game.gd` | 4,422 | round_mode.gd | Seeded, global rand*, Time |
| 29 | `games/floor_is_lava/game.gd` | 4,820 | round_mode.gd | Seeded, rng.*, global rand*, Time |

## Phase 4 pure parts: prepared so far (2026-12-09)

The pure game rules inside the phase-4 mode files are cut out ahead of phase 4 proper, so a mode's engine class
(on the RoundModeBase skeleton) only wires entities, fx and the network to an already-tested Core class. Namespace
`SmuckoDome.Core.Modes.<Mode>`, files `port/core/Modes/<Mode>/`, tests `port/tests/Modes/<Mode>/`, golden areas
named after the mode id. Exporters build one flat script from the real game.gd functions with the shared cutter
`tools/port_export/_cut.gd` (game.gd does not compile under --script) and fake game/Net/body objects; engine calls
(respawn, reset_prop, forces, knocks, announce, end_round) are recorded in order and compared.

| # | Mode | Core class | Status | Pure (ported or carded) | Stays engine-side for phase 4 proper |
| --- | --- | --- | --- | --- | --- |
| 1 | `games/_template/game.gd` | `Template/TemplateRules.cs` | ported (5 tests) | consts, round_spawn, round_tick scoring, round_lines, bot_input | META, build_static, extra_results (empty) |
| 2 | `games/sprinkler_jump/game.gd` | `SprinklerJump/SprinklerJumpRules.cs` + `SprinklerJumpTypes.cs` | ported (8 tests; 22 seeded round sessions) | consts + ROUNDS_CFG, round_spawn, setup_round (state, gap angle, spin draw), round_banner, _arms, _spin_tick, _pending_tick, _to_porch / bench_spot, round_tick (schedule, hits, knock-outs, escapes, round end), pname_of, alive_ids / timeout_winners, overtime_begin, on_player_fell / spawned, on_slap, _eta, bot_input, unstuck_allowed | build_static, the arm entity (_spawn_arm/_arm_parts), spray/steam/whoosh fx (SpinTick says when), applying the knock impulse, server_tick wiring, labs (_sj_tick, is_over, _spawn_my_bots), extra_results award lines, prompt_for, unstuck_point |
| 3 | `games/driveway_hockey/game.gd` | `DrivewayHockey/HockeyRules.cs` + `HockeyTypes.cs` | carded: 80 (A, 14 methods, gate `Modes.DrivewayHockey.HockeyRulesATests`), 81 (B, 10 methods, gate `Modes.DrivewayHockey.HockeyRulesBTests`) | A: side, pname_of, spawn_data team pick, bench_spot, home_dir, round_spawn, _bin_home, _goal_assist, _pass_target, hud line swap, round_lines, bot_input, _car_tick, _car_hits. B: setup_round state + oil draw, round_tick (minus bins), timeout_winners, _player_tick (shot / dribble force / out of bounds), _touch, _shoot, _check_goal, _goal, _faceoff, _check_can | build_static/_garage, entity spawns (can, bins, oil, car), _bins_tick (bin goalie forces), _balance/_add_bot/_remove_bot (filler bots), on_player_spawned, on_grab, server_tick wiring + countdown can reset, prompt_for, _process (car model), extra_results award lines, labs |
| 4 | `games/patio_panic/game.gd` | `PatioPanic/PatioRules.cs` + `PatioTypes.cs` | carded: 82 (A, 19 methods, gate `Modes.PatioPanic.PatioRulesATests`), 83 (B, 17 methods, gate `Modes.PatioPanic.PatioRulesBTests`) | A: _grid_for, _headcount, _tile_pos, _tile_at, round_spawn, colours_now / warn_time / calm_time, _hash01, overtime_center, voice_fx's water test, bench_spot / lounge spot, _pick_call, _squeeze, _reskin (state), bot_input, on_slap, _light_bump, _bump_tick. B: setup_round (deal: bag.shuffle), round_tick, _cycle_tick, _judge_tick, _tiles_tick (state), _reset_boards, _flag (state), _pending_tick, _to_lounge, _out_tick, _splash_out, pname_of, alive_ids / timeout_winners, overtime_begin, overtime_pick, on_player_fell / spawned | build_static/_scenery/_flag_spots, board and flag entities (_board_parts, _shape_parts, _set_flags), board transforms while shaking/falling/rising, the tint behind Lit, fx, server_tick wiring, voice_fx base case, labs, extra_results award lines, prompt_for |
| 5 | `scripts/modes/tug_of_war.gd` | `TugOfWar/TugRules.cs` + `TugTypes.cs` | carded: 84 (A, 13 methods, gate `Modes.TugOfWar.TugRulesATests`), 85 (B, 4 methods, gate `Modes.TugOfWar.TugRulesBTests`) | A: _side, win_x, mallet_angle, _pile_spot, spawn_point, team_players, _slot_of, _anchor_near, _yank, _apply_yanks (impulses), _resolve_crews, _tear_tape, _use. B: _start_round, _heave, server_tick (pause, countdown, clock, presses, crews, yanks, scoring by the flag), hud | build_static, the rope (_make_rope segments + pin joints), stumps/drum/mallet entities, win-line markers, balloons (_stock_balloons, on_splat, _on_rope_t), _leash spring forces, _freeze_round, settings() rows, server_start, on_player_fell / on_prop_fell, on_tape / on_untape credits, results_text award lines, beat bar UI, prompt_for, labs |
| 6 | `games/bucket_brigade/game.gd` | `BucketBrigade/BucketRules.cs` + `BucketTypes.cs` | carded: 86 (A, 16 methods, gate `Modes.BucketBrigade.BucketRulesATests`), 87 (B, 10 methods + private Release, gate `Modes.BucketBrigade.BucketRulesBTests`; 16 seeded rounds) | A: side, pool centre / nozzle, flat, pname_of, spawn team, bench_spot, home_dir, round_spawn, bucket home, pool_at, timeout_winners, hud bars, rounded, best tap, bot_input. B: round_tick, player / bucket ticks, nearest under, home, pour, spill, splash, on_slap, on_prop_fell | META, build_static / _pool, server_start, filler bots, on_player_spawned, bucket entities, applying the calls, holding by HANDLE, fx, pool/bucket client state + visuals, prompt_for, extra_results award lines, labs |
| 7 | `games/driveway_avalanche/game.gd` | `DrivewayAvalanche/AvalancheRules.cs` + `AvalancheTypes.cs` | carded: 88 (A, 16 methods, gate `Modes.DrivewayAvalanche.AvalancheRulesATests`), 89 (B, 12 methods, gate `Modes.DrivewayAvalanche.AvalancheRulesBTests`; 20 seeded rounds) | A: hill geometry (angle, surface y, slope pos, downhill), bench / street spots, rates, roll_dir, round_spawn, name_of, present ITs, climbers, shove target, roll. B: setup ITs, timeout_winners, on_player_fell, IT inputs, end_round, crowd ids, round_tick, IT / junk / climber ticks, shove, bowl | META, build_static + scenery, start pen, _aim_point (a ray: passed in), junk entities + colours, the IT input rewrite, sounds, fx, _pick_its / _ensure_its, the demo avalanche, bots (_bot_it, _bot_climber: not carded), extra_results, prompt_for, client guide, labs |
| 8 | `games/yard_sale/game.gd` | `YardSale/YardRules.cs` + `YardTypes.cs` | carded: 90 (A, 7 methods, gate `Modes.YardSale.YardRulesATests`), 91 (B, 28 methods, gate `Modes.YardSale.YardRulesBTests`; 12 seeded rounds) | A: ring_pos, round_spawn, free blanket spot, pick_kind, slots, blanket_at, steer. B: names, slot_free, worth, holders, guarded, on_table, round_lines, setup_round, blankets, items (spawn / restock / cleanup / reprice), round_tick, snatch / drag / bank / bounds ticks, on_player_fell, overtime (begin / check / pick), timeout_winners, events (half price, soak, Barb) | META, build_static, item / blanket / Barb entities (_item_data parts; HalfH is a table from _half_height), voice_fx, bots (bot_input / _bot_pick: not carded), match_winners tie-break, extra_results, prompt_for, on_prop_damaged, recompute_target, rain fx, labs |
| 9 | `scripts/modes/tape_bridge.gd` | `TapeBridge/BridgeRules.cs` + `BridgeTypes.cs` | carded: 92 (A, 10 methods, gate `Modes.TapeBridge.BridgeRulesATests`), 93 (B, 12 methods + private Reset / TeamPlayers, gate `Modes.TapeBridge.BridgeRulesBTests`; 8 seeded rounds) | A: spawn_point, home, zone, pile_x, side_of, BBQ home, grill kg, taken, sockets, plan (where a held piece tapes). B: the wall (left / tick / open / close), server_tick, across / in zone, points, on_player_fell, on_prop_fell, on_untape, hud | build_static, server_start entities (stakes, posts, piles, grills, coolers, water, wall), place() shape query + on_use_held around Plan, _mode_rules raycasts, _over_deck, wall entity transform / net_flags, client ghost, prompts, sounds, settings(), results_text, bots, labs |
| 10 | `games/fuse_box/game.gd` | `FuseBox/FuseRules.cs` + `FuseTypes.cs` | carded: 94 (A, 9 methods, gate `Modes.FuseBox.FuseRulesATests`), 95 (B, 25 methods + private Respawn / EndRound, gate `Modes.FuseBox.FuseRulesBTests`; 20 seeded rounds) | A: panel geometry (PN, PR, yaw, lever pos), bleacher / stand spots, in_pit, panels needed, switch of. B: alive ids, switch counts, turn length, names, panel turns, button enabled, overtime (pick / begin), unstuck_allowed, setup_round, reset panel, timeout_winners, round_tick, panel tick, wake panels, next player, flip, on_button, send to panel, fence tick, zap, on_player_fell / spawned | build_static (glass, panels, levers + world buttons, _place_slots), _filter_inputs, client state / zap drawing, sounds, voice_fx, bots, extra_results, unstuck_point, labs |
| 11 | `games/mow_your_stripes/game.gd` | `MowYourStripes/MowRules.cs` + `MowTypes.cs` | carded: 96 (A, 12 methods, gate `Modes.MowYourStripes.MowRulesATests`), 97 (B, 18 methods, gate `Modes.MowYourStripes.MowRulesBTests`; 10 seeded rounds) | A: side, cell centre / at, hash, bench_spot, home_dir, spawn yaw, dog park, round_spawn, spot free, free spot, gnome spots. B: share, recount, timeout_winners, hud bars, names, mowers tick, round_tick, mow, paint cell, rams, stalls, gnomes, sprinkler (tick / spot / start / stop), dog tick | build_static / lawn multimesh, mowers as vehicles (seat, drop, deco, cleanup), setup_round entities (gnomes, dog, sprinkler), filler bots, dog pose, fx, lawn sync, drive_prompt_for, extra_results, bots, labs, level_key |
| 12 | `scripts/modes/firefighters.gd` | `Firefighters/FireRules.cs` + `FireTypes.cs` | carded: 98 (A, 11 methods, gate `Modes.Firefighters.FireRulesATests`), 99 (B, 11 methods + private Say, gate `Modes.Firefighters.FireRulesBTests`; 20 seeded matches) | A: F, front z, slot, crate pos, hose count, hp %, home_dir, spawn_point, hose home, throw vel, hand pos. B: burning, ignite, extinguish, fires tick (spread, arson credit), on_splat, torch, ground fires, callouts, neighbour molotovs, winner, hud bars | build_static / houses / fence, server_start (rooms, hoses), molotov / puddle entities, window visuals, tools (_tools_tick), hoses (_spray raycasts), cats, _smash_bottle, settings(), prompts, sounds, results_text, bots, labs |
| 13 | `games/lawn_chairs/game.gd` | `LawnChairs/ChairRules.cs` + `ChairTypes.cs` | carded: 100 (A, 9 methods, gate `Modes.LawnChairs.ChairRulesATests`), 101 (B, 29 methods + private Radio / Say / Names, gate `Modes.LawnChairs.ChairRulesBTests`; 24 seeded rounds) | A: out_per_stop, wanted_for, ring_radius, flat, outside, roster, round_spawn, chair yaw basis, upright. B: pname_of, wanted, chair spawns / ring, setup_round, begin_round, the stop machine (music, fake, hush, SIT!, check, reveal), start_music, count_sits, check, knock-outs, score, finish, overtime (begin / centre), timeout_winners, manage / lob / upright chairs, prune, seat / unseat bookkeeping, dog start / gone, hud centre | build_static, chair / radio / dog entities, collision exceptions (_sep_tick), _inputs_tick / _try_sits (who sits where), _seat_tick (springs, tugs, drag-offs), hecklers, bounds, the dog's run, on_slap / jump gun, prompt_for, round_lines, extra_results, bots, labs |
| 14 | `games/bumper/game.gd` (procedural floor only) | `Bumper/BumperFloor.cs` + `BumperTypes.cs` | carded: 102 (A, 9 methods, gate `Modes.Bumper.BumperFloorATests`), 103 (B, 4 methods, gate `Modes.Bumper.BumperFloorBTests`; 240 seeded variants + 1,440 validator checks) | A: _layout_of (tile transforms + sizes), _seats, _feet, _foot_dist, _bump_dist, _area, _ring_ids, _ring_sym, _orbit. B: _variant, _gen, _near_seat, _check | the whole match (balls, vehicle_step, contacts / punches, crumbling tiles, sprinkler, junk, pies, outs, overtime): mostly physics, not carded; tile entities and colours / boards, _bump_parts, _round_variant wiring, bots, labs |
| 15 | `games/hose_down/game.gd` (1,200 lines; newer than the order table) | `HoseDown/HoseRules.cs` + `HoseTypes.cs` | ported (4 tests, gate `Modes.HoseDown.HoseRulesTests`; 14 seeded rounds) | consts + IT_SLOTS / LANES / BALLOON_COLS, _gate_spot, arc_points / arc_vel, _push_dir, round_spawn, _nm / pname_of, present ITs, runners, crowd ids, timeout_winners, on_player_spawned / fell, setup_round + _setup_its (state), _calc_target, _it_inputs, round_tick, _tick_it (tank, balloons; the aim ray passed in), _wet, _to_gate, _throw_balloon (velocity + colour draw), on_splat, _tick_runner (trampoline, doorbell), round_lines, bot_input / _bot_it (line-of-sight ray is an input) / _bot_runner | META, build_static (house, fences, cover), server_start (pen barrier, lab / screenshot bots), prop + nozzle entities, _pick_its / _ensure_its, _aim_target ray, _spray (arc ray trace + splash shape query, then Wet), balloon entity, end_round side wins, extra_results award lines, client water / reticle, prompt_for, labs |
| 16 | `games/ready_or_not/game.gd` (1,301 lines; newer than the order table) | `ReadyOrNot/RonRules.cs` + `RonTypes.cs` | ported (4 tests, gate `Modes.ReadyOrNot.RonRulesTests`; 14 seeded rounds) | consts + BUSHES / SPOTS / COUNT_X / SHEETS_X, _flat, cover_at, leafy, _count_spot, _patio_spot, _spot_pos / _spot_via, round_spawn (lab spots too), _nm / pname_of, present ITs, is_seeker, hiders / seekers, hiding, freeze_in_countdown, timeout_winners, unstuck_allowed, on_player_spawned / fell, setup_round, _hold_seekers, end_round (side + survived), round_tick, _trampoline, _tick_tags, _tag, _tick_noise, round_lines, bot_input / _brain / _steer / _bot_hider / _pick_spot / bot_sees (line-of-sight ray is an input) / _bot_seeker / _next_sweep | META, build_static (house, fences, hedge, shed, tree house, yard stuff), server_start (lab / screenshot bots), _pick_its / _forced_it / _ensure_its, server_tick wiring, _broadcast_state + the client (blackout, hidden name tags, cones, rustle sounds, puffs), hud center, extra_results award lines, prompt_for, labs |
| 17 | `games/grandmas_nap/game.gd` (game rules; the house generator is `Core/GrandmasNap`, area `grandmas_nap`) | `GrandmasNap/NapRules.cs` + `NapTypes.cs` (area `grandmas_nap_rules`) | ported (4 tests, gate `Modes.GrandmasNap.NapRulesTests`; 14 seeded rounds, 12 seeded noisy-prop / cat rounds) | consts + SEATS / BEDS / ROOMS / ROUTES / NOISE, creak_rects, silent_path, kitchen_safe_x, _yaw_of / _fwd / _flat, room_of, in_fort, _on_creak, _jars / _near_jar, _nm / pname_of, raiders, present ITs, crowd ids, _rsd, _hv, _held_cookie, timeout_winners, round_spawn, target_for / _calc_target, _state_word, round_lines, unstuck_allowed, setup_round / _setup_its / _open_jar2 (state), _it_inputs (swivel), round_tick, end_round, _tick_it (deep / nap / stir / look / cool / snort), _stir / _snort / _close_eyes / _startle, _eye, _see (eye-line rays are an input), _bust, _cane, on_slap, _noise, _tick_raiders (_grounded is an input), _take_cookie, _tick_cookies, _deliver, _tick_props, _hiss, _crash, on_prop_jolt, on_prop_damaged (after mode.gd's damage accounting) | META, build_static / _build_level / level seed, server_start, _pick_its / _forced_it / _ensure_its, recliners (_seat, vehicle transform from Yaw), the prop and cat entities (_spawn_props, _spawn_cat), grab_lock / grab_local, bots (bot_input, _bot_raider, _bot_it, routes: not ported yet), extra_results award lines, client (pings, lids, wedges, tags, camera), prompts, labs |
| 18 | `games/prop_hunt/game.gd` (game rules; the house generator is `Core/PropHunt`, area `prop_hunt`) | `PropHunt/PhRules.cs` + `PhTypes.cs` (area `prop_hunt_rules`) | ported (3 tests, gate `Modes.PropHunt.PhRulesTests`; 12 seeded rounds) | consts + KINDS (id, label, size, mass, speed) / DOORS / WANDER / COUNT_X / TAUNTS, _flat, room_of, _count_spot, _prop_spot, round_spawn, walk_points, round_seed, disguise_shape (points), use_target, _nm / pname_of, present ITs, is_hunter, props / hunters, hiding, freeze_in_countdown, timeout_winners, unstuck_allowed, round_lines, on_player_spawned / fell, setup_round (state), _hold_hunters, _filter_inputs, _try_disguise, _disguise, _undisguise, _set_lock, end_round, round_tick, _tick_checks, _wrong, _tag, _taunt_gap, _tick_taunts, _taunt, _tick_scrapes, _tick_balls | META, build_static (walls, fixtures, dressing, yard), server_start, _pick_its / _forced_its / _ensure_its, _new_layout (Core/PropHunt) + _reset_scenery, on_prop_fell, the collider swap / rotations / axis locks (calls), _broadcast_state + client (blind, tags, looks, cones, markers), bots (not ported yet), extra_results award lines, prompt_for, labs |
| 19 | `games/cookout_line/game.gd` (orders, judging, serving, belts, grill, cleanup) | `CookoutLine/CookRules.cs` + `CookTypes.cs` | ported in part (7 tests, gate `Modes.CookoutLine.CookRulesTests`; 20 seeded order runs, 16 seeded serving kitchens, 8 seeded belt / grill rounds, 6 seeded tray rounds) | consts + ING / TIERS / SHORT / PATTY_NAME, side, bench_spot, _slot_pos, _hatch, _belt_box, _seg_hits, _inside, in_box, team_of / team_ids / team_players / pname_of, round_spawn, home_dir, _use_board, _draw_order, _fill_slot, full_of, _sorted, judge_kinds, _refill_deck, _board_text, _fit_order (no bot), setup_round (state), spawn_tray (state), timeout_winners, round_lines, _jkind, tower_kinds, _free_layer, topple, serve, _despawn_tray, spawn_ing (state), _tick_belts, _clear_stale_belt, _on_grill, _over_grill, _tick_grill, _swap_patty, _flare_up, _tick_cleanup, _poof_ing, on_prop_fell, _tick_trays (reset_prop is a call), _tick_windows | META, build_static, entities (_ing_data parts, ingredient / tray entities, _update_board_prop), and NOT PORTED YET: towers (snap, on_use_held, on_placed, on_catch, _reseat, _snap_target, _tick_towers, _steady, _released, leans, jolts, on_prop_jolt), swipes / slaps (_tick_swipes, _slap_towers, swipe, _swipe_target, on_splat), round_tick wiring, hud, bots (_nav, _bot_*, _crew*, _fit_order with a bot), prompt_for, labs |
| 20 | `games/big_rick/game.gd` (pure core) | `BigRick/RickRules.cs` + `RickTypes.cs` | ported in part (7 tests, gate `Modes.BigRick.RickRulesTests`; 16 seeded fights, 16 seeded DOWN / revive runs, 6 seeded food-supply runs; food supply: _spawn_food, _cap_food, _drop_food, _stock_table, _grill_flip, _add_decal, _tick_supply) | consts (courses, notches, radii, HP, TELL, CALLOUT, attacks, keg, dessert, layout, FOOD, GRILL_FOOD / TABLE_FOOD, VOICE), _flat / _flat3, _seg_dist, _fly, _closest, _height_at, _in_wedge, _cake_status, _sumf / _sum, _hp_for, _rescale_hp, _resize_hp, recompute_target, _course_i, _match_decided, timeout_winners, _round_result_text, round_spawn, bench_spot, _food_cap, _tell_len, _attack_options (+ _more, _m4), _chug_wanted, _hittable, _aggro_add, _pick_target, _damage, _choose_attack (pick; _start is a call), pname_of, _in_play, _maybe_laugh, down_player, _tick_downs (WIPE), _back_up, on_slap (revives) | NOT PORTED YET: Rick's body (rick.gd), _start / _tell / _hit and every attack, laughs (_start_laugh), food in flight (aim assist, _tick_food, _eat, _boop, _flip_bonk, _hits_friend), players (_tick_players, out of bounds, trampoline), kegs / hoses / WOBBLE / chug, DESSERT (flop, cannon, wave, pool, cake, finale), setup_round / round_tick / server_tick wiring, boss bar, decals, voice, results, bots, labs |
| 21 | `games/critter_court/game.gd` (pure core; the cover generator is `Core/CritterCourt`, area `critter_court`) | `CritterCourt/CourtRules.cs` + `CourtTypes.cs` (area `critter_court_rules`) | ported in part (6 tests, gate `Modes.CritterCourt.CourtRulesTests`) | consts (sizes, rockets, blasts, the Pen, animals, BOT_NAMES), _fresh_state, size_of, court_cz, side, _size_for, tube_point, _team_goal, home_dir, _hdist, team_of / team_ids / team_players, round_spawn, _ensure, humans_of, _check_win, timeout_winners, _refill_q, _give_rocket, aim_dir (+ assist), lob_dir, _pen_r, _pen_warn, _pack / _unpack | NOT PORTED YET: _filter_inputs, _tick_players, golden rockets, rockets (_fire, launch, _tick_rockets, _hit_body, _catch, explode, _shove_splash, _seg_seg_dist: Geometry3D), the turn / roulette, animals (_tick_animal and every kind, shoves, ring-outs, mud, comebacks, landing, Pen tick, balls, Pete), events (sprinklers, cows), filler bots, round wiring, results, the client, labs |
| 22 | `games/deadline/game.gd` (pure statics; the floor plan / grid are `Core/Deadline`, area `deadline`) | `Deadline/DeadlineRules.cs` + `DeadlineTypes.cs` (area `deadline_helpers`) | ported in part (5 tests, gate `Modes.Deadline.DeadlineRulesTests`) | WEAPONS, GUN_SFX, ROLLS, COPY_NAMES, DROPS, CALLOUTS, PERK_INFO, PERK_LETTER, ST_NAMES, ROUND_RAMP, _WKEYS + the price / trap / drop / spawn numbers, crowd speeds; mag_of, res_of, _fill, _full, _nslots, _cancel_reload, _can_reload, _dry, _owns, _wcode, _wname, _full_mag, _gun_score, _perk_price, _perk_bits / _perk_list, _box_state, count_for, cap_for, spawn_delay, hp_for, clock_text, is_drill, speed_roll, _ray_sphere, _ray_cyl, _wobble, _in_rect, _yaw_n, _face_off, _pack_players / _unpack_players | NOT PORTED YET: the whole session (10,500 lines: rounds, spawning, the crowd AI in crowd.gd, shooting / _ray_zombie, revives, perk machines, the box, the copier, traps, drops, power, the elevator, the easter egg), in_cab / _ceil_clip / _on_balcony (floor plan constants), perk_shuffle_on (command line), HUD / minimap / client, bots, labs |

Deferred: `games/artillery/game.gd` (6 in the order): its turn machine runs on Sim / Terrain / Bot, whose phase-1 cards
are still in flight (port/core/Artillery/Sim.cs is a stub); card it once those land. `scripts/modes/elevator.gd` (17):
skipped for now, nearly all of it is bodies, the car and doors in physics (little pure logic to cut); bumper's match
logic likewise (only its procedural floor is carded). Not started (next in order): the 2,500+ line modes (split maps
first). Skipped as parked/out of the vote list: bomb_squad, cart_derby, blackjack and poker standalone modes.

## Every file

Lines = file length. Deps = project files it preloads/extends (labs left out). RNG as above. Phase 0 = not ported.

### Core and shared (scripts/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `scripts/aim.gd` | 154 | M | 1 | - | - | trajectory maths pure (phase 1), cam_point/add_target engine |
| `scripts/audio.gd` | 432 | C | 2 | rng.*, global rand*, Time | s/music | Audio: event banks, pools, caps, music; Unity AudioSource pools |
| `scripts/boot.gd` | 66 | C | 2 | Time | - | Entry point, command line, menus wiring (App/AppEntry) |
| `scripts/bot_brain.gd` | 159 | M | 1 | global rand*, hash() | - | BotRules pure (phase 1), mem/steer-unstuck on the mode node engine (Game/Bots) |
| `scripts/bots.gd` | 146 | M | 1 | - | s/modes/lobby | BotRules pure (phase 1), fill/drive engine (Game/Bots) |
| `scripts/browser.gd` | 140 | C | 4 | global rand*, Time | - | Kick / votekick, chat, bug reports, room directory, server browser |
| `scripts/bug_log.gd` | 117 | C | 4 | - | - | Kick / votekick, chat, bug reports, room directory, server browser |
| `scripts/bugs.gd` | 536 | C | 4 | Time | s/bug_log, s/lobby/casino, s/modes/lobby, s/registry | Kick / votekick, chat, bug reports, room directory, server browser |
| `scripts/build.gd` | 716 | C | 2 | rng.* | s/models | Build helpers. Skeleton: Game/World/Build.cs (look/materials are Claude) |
| `scripts/camera_rig.gd` | 322 | C | 2 | - | s/build, s/feel/profiles, s/interp | Orbit camera rig + profiles; ICameraRig |
| `scripts/cards.gd` | 305 | E | 4 | - | s/audio | Mode helper (visuals / level building) |
| `scripts/chat.gd` | 188 | C | 4 | Time | s/modes/mode, s/ui/chat_box, s/ui/settings, s/voice | Kick / votekick, chat, bug reports, room directory, server browser |
| `scripts/clip_render.gd` | 56 | C | 3 | - | s/flyover, s/ui/level_clip | Level clips / flyover camera / clip renderer (VP8/WebM decision) |
| `scripts/clips.gd` | 157 | C | 3 | - | s/modes/lobby, s/registry, s/ui/level_clip | Level clips / flyover camera / clip renderer (VP8/WebM decision) |
| `scripts/controls.gd` | 238 | C | 2 | - | - | Input actions (new Input System). Pure prompt-text helpers can be phase 1 (see functions) |
| `scripts/cosmetics.gd` | 229 | M | 1 | - | s/interp, s/models | catalogue pure (phase 1), model fitting engine |
| `scripts/directory.gd` | 526 | C | 4 | Time | s/bug_log | PORTED: standalone .NET 8 room manager, port/core/RoomManager + port/roommanager (golden `roommanager`) |
| `scripts/entities/climb_pose.gd` | 409 | C | 3 | Time | s/interp | Climb IK pose / hand effects / paintball grip IK (Unity Animation Rigging or custom IK) |
| `scripts/entities/hand_fx.gd` | 156 | C | 3 | - | - | Climb IK pose / hand effects / paintball grip IK (Unity Animation Rigging or custom IK) |
| `scripts/entities/kinematic.gd` | 65 | C | 2 | - | s/build | Moving platforms (AnimatableBody3D) |
| `scripts/entities/player.gd` | 2734 | C | 2 | global rand*, Time | s/aim, s/audio, s/build, s/cosmetics, s/entities/climb_pose, s/entities/hand_fx, s/feel/climb, s/feel/profiles, s/interp, s/looks, s/models, s/teams | Player body: kinematic controller + prediction design (feel guide). Interface: Game/Entities IPlayer |
| `scripts/entities/prop.gd` | 485 | C | 2 | global rand*, Time | s/audio, s/build, s/fx, s/model_hull, s/models | Prop body + puppet smoothing. Interface: IProp |
| `scripts/entities/vehicle.gd` | 579 | C | 2 | global rand* | s/audio, s/build, s/models | Vehicle body (carts, chairs, karts). Interface: IVehicle |
| `scripts/fake_lag.gd` | 152 | P | 1 | rng.*, Time | - |  |
| `scripts/feel/climb.gd` | 52 | P | 1 | - | - |  |
| `scripts/feel/hitmarker.gd` | 248 | E | 4 | Time | - | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/feel/local_shot.gd` | 159 | C | 3 | global rand*, Time | s/audio | Client feel: local shot, recoil on the rig (tier 1 feedback) |
| `scripts/feel/profiles.gd` | 71 | P | 1 | - | - |  |
| `scripts/feel/recoil.gd` | 87 | C | 3 | - | s/feel/weapon_feel | Client feel: local shot, recoil on the rig (tier 1 feedback) |
| `scripts/feel/weapon_feel.gd` | 194 | P | 1 | rng.* | - |  |
| `scripts/flyover.gd` | 107 | C | 3 | - | - | Level clips / flyover camera / clip renderer (VP8/WebM decision) |
| `scripts/fx.gd` | 424 | C | 3 | - | - | Particles (Unity ParticleSystem / VFX) |
| `scripts/game.gd` | 1180 | C | 2 | global rand*, Time | s/audio, s/bots, s/bugs, s/build, s/camera_rig, s/chat, s/entities/kinematic, s/entities/player, s/entities/prop, s/entities/vehicle, s/fx, s/hitbox_audit, s/intros, s/lighting, s/modes/bomb_squad, s/modes/cart_derby, s/modes/elevator, s/modes/firefighters, s/modes/hot_tub_rally, s/modes/kart_race, s/modes/line_tower_wars, s/modes/lobby, s/modes/lunch_wars, s/modes/moving_day, s/modes/neighbor_siege, s/modes/paintball, s/modes/tape_bridge, s/modes/team_line_tower_wars, s/modes/tug_of_war, s/prematch, s/press_track, s/records, s/registry, s/results, s/spectator, s/teams, s/ui/hud, s/voice, s/wall_audit | GameSession: mode loading, spawn/despawn, input, snapshots, HUD, results, end vote. Interfaces: Game/IGame.cs, Net/INetFacade.cs, Game/Snapshots |
| `scripts/hitbox_audit.gd` | 563 | T | 3 | - | s/model_hull | Audits become Unity edit/play-mode tests |
| `scripts/interp.gd` | 28 | X | 2 | - | - | Replaced by Unity Rigidbody interpolation (see CHEATSHEET Interp) |
| `scripts/intros.gd` | 231 | P | 1 | - | s/registry |  |
| `scripts/kick.gd` | 359 | C | 4 | Time | - | Kick / votekick, chat, bug reports, room directory, server browser |
| `scripts/lighting.gd` | 258 | C | 3 | - | s/build, s/video | Lighting / video settings (URP) |
| `scripts/looks.gd` | 52 | P | 1 | hash() | - |  |
| `scripts/main.gd` | 367 | C | 2 | - | s/audio, s/browser, s/clip_render, s/clips, s/controls, s/directory, s/game, s/perf_probe, s/server/panel, s/ui/level_clip, s/ui/menu, s/video, s/watch | Entry point, command line, menus wiring (App/AppEntry) |
| `scripts/map_vote.gd` | 225 | P | 1 | pick_random | s/modes/kart_race, s/modes/paintball/maps, s/prematch_settings |  |
| `scripts/mic.gd` | 81 | C | 4 | - | s/voice_codec | Voice chat (decide: keep the ADPCM codec over FishNet, or a voice package) |
| `scripts/model_hull.gd` | 332 | C | 2 | - | s/models | Model loading (glb -> prefabs/addressables decision) |
| `scripts/models.gd` | 229 | C | 2 | - | s/build | Model loading (glb -> prefabs/addressables decision) |
| `scripts/music.gd` | 129 | P | 1 | rng.* | s/registry |  |
| `scripts/net.gd` | 801 | C | 2 | Time | s/bots, s/bug_log, s/cosmetics, s/fake_lag, s/kick, s/looks, s/records, s/wallet | Roster, register/auth, host pick, wallets over the net, records requests. PartyLedger (lines 506-586) is phase 1 (Core/Economy) |
| `scripts/perf_probe.gd` | 633 | T | 3 | Time | - | Audits become Unity edit/play-mode tests |
| `scripts/prematch.gd` | 972 | C | 2 | - | s/intros, s/map_vote, s/modes/lobby, s/modes/round_mode, s/prematch_settings, s/prematch_store, s/registry, s/teams | Pre-match screen state machine (server); store/settings parts are phase 1 |
| `scripts/prematch_settings.gd` | 465 | P | 1 | - | s/map_vote, s/registry, s/wallet |  |
| `scripts/prematch_store.gd` | 284 | P | 1 | pick_random | s/bots, s/map_vote, s/prematch_settings |  |
| `scripts/press_track.gd` | 39 | P | 1 | - | - |  |
| `scripts/procgen/level_seed.gd` | 141 | C | 2 | Seeded | s/procgen/seeded | Seed handshake over the network; pick()/label() are pure (phase 1 functions) |
| `scripts/procgen/reach.gd` | 590 | P | 1 | - | s/entities/player, s/feel/climb, s/feel/profiles |  |
| `scripts/procgen/seeded.gd` | 231 | P | 1 | Seeded, rng.* | - |  |
| `scripts/procgen/walk.gd` | 399 | P | 1 | - | - |  |
| `scripts/records.gd` | 398 | P | 1 | Time | s/wallet |  |
| `scripts/registry.gd` | 108 | C | 3 | - | - | Add-on discovery -> App/ModeRegistry (static list); meta() reading is data |
| `scripts/results.gd` | 176 | C | 2 | - | s/looks, s/modes/lobby, s/registry | Results card data from game/mode (needs IGame); logic port with skeleton in phase 2 |
| `scripts/server/bug_page.gd` | 147 | C | 4 | - | s/bug_log, s/ui/theme | PORTED: Core/RoomManager/BugReports.cs + the /bugs page of the room manager |
| `scripts/server/os_tools.gd` | 127 | C | 4 | - | - | PORTED (_private_rank, lan_addresses): Core/RoomManager/RoomText.cs; firewall/autostart: port/roommanager/windows/*.bat |
| `scripts/server/panel.gd` | 837 | C | 4 | Time | s/directory, s/server/bug_page, s/server/os_tools, s/ui/theme | PORTED as the room manager's HTML status page (Core/RoomManager/StatusPage.cs); no window, tray or settings page |
| `scripts/spectator.gd` | 344 | C | 3 | - | s/controls, s/watch | Spectators / watch / --bot clients |
| `scripts/teams.gd` | 164 | M | 1 | Array.shuffle | - | planner pure (phase 1), overlay()/dress() engine |
| `scripts/video.gd` | 96 | C | 3 | - | s/lighting | Lighting / video settings (URP) |
| `scripts/voice.gd` | 762 | C | 4 | Time | s/mic, s/ui/voice_hud, s/voice_codec | Voice chat (decide: keep the ADPCM codec over FishNet, or a voice package) |
| `scripts/voice_codec.gd` | 165 | P | 1 | - | - |  |
| `scripts/wall_audit.gd` | 194 | T | 3 | - | - | Audits become Unity edit/play-mode tests |
| `scripts/wallet.gd` | 287 | P | 1 | - | s/cosmetics |  |
| `scripts/watch.gd` | 113 | C | 3 | global rand* | s/modes/lobby | Spectators / watch / --bot clients |
| `scripts/world_buttons.gd` | 902 | C | 3 | global rand* | s/audio | World buttons. Skeleton: Game/WorldButtons/IWorldButtons.cs |

### UI (scripts/ui/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `scripts/ui/backdrop.gd` | 377 | E | 4 | - | s/build, s/lighting, s/lobby/toys, s/lobby/yard, s/looks, s/models, s/modes/lobby, s/modes/paintball | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/bug_report.gd` | 238 | E | 4 | - | s/audio, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/chat_box.gd` | 197 | E | 4 | Time | s/ui/theme, s/voice | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/credits.gd` | 170 | E | 4 | - | s/music, s/registry, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/crosshair.gd` | 110 | E | 2 | Time | s/entities/player | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/hud.gd` | 1093 | C | 2 | - | s/audio, s/controls, s/interp, s/intros, s/looks, s/ui/bug_report, s/ui/crosshair, s/ui/prematch_hud, s/ui/results_card, s/ui/settings, s/ui/shop, s/ui/team_banner, s/ui/theme, s/ui/voice_players, s/ui/vote_menu, s/ui/wallet_hud | HUD frame (Claude skeleton): announce banner, lines, timer, center, practice badge |
| `scripts/ui/level_clip.gd` | 350 | E | 4 | - | s/clips | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/ltw_hud.gd` | 1686 | E | 6 | - | s/audio, s/controls, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/ltw_race_card.gd` | 354 | E | 6 | - | s/ui/ltw_hud, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/menu.gd` | 815 | E | 2 | rng.*, Time | s/audio, s/browser, s/looks, s/models, s/ui/backdrop, s/ui/settings, s/ui/theme, s/ui/watch_menu | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/portrait.gd` | 57 | E | 4 | - | s/cosmetics, s/looks, s/models, s/teams | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/prematch_hud.gd` | 1355 | E | 2 | - | s/audio, s/controls, s/intros, s/map_vote, s/modes/kart_race, s/modes/lobby, s/prematch_settings, s/registry, s/ui/level_clip, s/ui/portrait, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/results_card.gd` | 816 | E | 2 | - | s/audio, s/ui/portrait, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/settings.gd` | 393 | E | 2 | - | s/audio, s/controls, s/ui/credits, s/ui/theme, s/ui/voice_settings, s/video, s/wallet | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/shop.gd` | 295 | E | 4 | - | s/audio, s/controls, s/cosmetics, s/looks, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/team_banner.gd` | 117 | E | 4 | - | s/teams, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/theme.gd` | 121 | C | 2 | - | - | UI theme -> USS + a C# style helper (Claude, before any panel) |
| `scripts/ui/voice_hud.gd` | 127 | E | 2 | - | s/modes/mode | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/voice_players.gd` | 177 | E | 4 | - | s/ui/theme, s/voice | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/voice_settings.gd` | 118 | E | 2 | - | s/controls, s/mic, s/ui/theme, s/voice | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/vote_menu.gd` | 916 | E | 2 | Time | s/audio, s/controls, s/intros, s/map_vote, s/modes/lobby, s/ui/level_clip, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/wallet_hud.gd` | 191 | E | 2 | Time | s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/ui/watch_menu.gd` | 121 | E | 2 | - | s/modes/lobby, s/ui/theme, s/watch | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |

### Yard and casino (scripts/lobby/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `scripts/lobby/bots_board.gd` | 84 | E | 2 | - | s/bots, s/lobby/part, s/world_buttons | Yard piece (lobby part) |
| `scripts/lobby/casino.gd` | 1857 | C | 5 | global rand*, Time | s/audio, s/cards, s/lobby/casino/batch, s/lobby/casino/buttons, s/lobby/casino/chips, s/lobby/casino/fair, s/lobby/casino/help, s/lobby/casino/keypad, s/lobby/casino/layout, s/lobby/casino/store, s/lobby/casino/vision, s/lobby/casino/win_fx, s/lobby/part, s/ui/theme | Casino area loading, interest zones, fairness checks (plan: Claude) |
| `scripts/lobby/casino/back_room.gd` | 173 | M | 5 | - | s/build, s/lobby/casino/layout | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/balloon.gd` | 715 | M | 5 | rng.*, hash(), Time | s/lobby/casino/table, s/lobby/casino/wing_machine | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/bar.gd` | 1136 | M | 5 | rng.*, global rand*, hash(), Time | s/interp, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/batch.gd` | 312 | M | 5 | Time | s/build | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/blackjack.gd` | 735 | M | 5 | rng.*, hash() | g/blackjack/rules, s/cards, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/buttons.gd` | 938 | C | 5 | global rand*, Time | s/audio, s/lobby/part | Casino table base / button+keypad+chip input (skeleton for every table) |
| `scripts/lobby/casino/cage.gd` | 208 | M | 5 | - | s/cosmetics, s/lobby/casino/table, s/models | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/cashier.gd` | 400 | M | 5 | Time | s/lobby/casino/table, s/wallet | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/chips.gd` | 210 | P | 1 | Time | - |  |
| `scripts/lobby/casino/cigars.gd` | 471 | M | 5 | rng.*, hash(), Time | s/cosmetics, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/climb.gd` | 392 | M | 5 | rng.* | s/lobby/casino/wing_machine | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/craps.gd` | 735 | M | 5 | rng.*, hash() | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/cross.gd` | 377 | M | 5 | rng.* | s/lobby/casino/wing_machine | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/decor.gd` | 397 | M | 5 | rng.* | s/build, s/lobby/casino/layout | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/derby.gd` | 887 | M | 5 | rng.*, hash(), Time | s/lobby/casino/store, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/fair.gd` | 273 | C | 5 | - | s/lobby/casino/layout | Casino area loading, interest zones, fairness checks (plan: Claude) |
| `scripts/lobby/casino/help.gd` | 162 | P | 1 | - | - |  |
| `scripts/lobby/casino/hilo.gd` | 338 | M | 5 | rng.*, Time | s/cards, s/lobby/casino/wing_machine | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/keno.gd` | 498 | M | 5 | rng.* | s/lobby/casino/wing_machine | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/keypad.gd` | 253 | C | 5 | Time | s/lobby/casino/chips | Casino table base / button+keypad+chip input (skeleton for every table) |
| `scripts/lobby/casino/layout.gd` | 487 | M | 5 | - | s/build, s/lobby/casino/back_room, s/lobby/casino/decor, s/lobby/casino/wing, s/models | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/lounge.gd` | 360 | M | 5 | - | s/lobby/casino/decor, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/pachinko.gd` | 876 | M | 5 | rng.*, hash() | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/pegdrop.gd` | 772 | M | 5 | rng.*, global rand*, hash() | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/pinball.gd` | 1497 | M | 5 | rng.*, global rand*, Time | s/controls, s/lobby/casino/pinball_sim, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/pinball_sim.gd` | 1384 | P | 1 | rng.* | - |  |
| `scripts/lobby/casino/poker.gd` | 1595 | M | 5 | rng.*, hash(), Time | g/poker/cards, s/cards, s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/roulette.gd` | 752 | M | 5 | rng.*, hash(), Time | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/slots.gd` | 1242 | M | 5 | rng.*, global rand*, hash(), Time | s/lobby/casino/store, s/lobby/casino/table, s/models | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/stage.gd` | 100 | M | 5 | - | s/lobby/casino/table, s/voice | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/store.gd` | 26 | P | 1 | - | - |  |
| `scripts/lobby/casino/table.gd` | 165 | C | 5 | - | s/lobby/casino/buttons, s/lobby/casino/chips, s/lobby/casino/help, s/lobby/casino/keypad, s/lobby/casino/layout, s/lobby/part | Casino table base / button+keypad+chip input (skeleton for every table) |
| `scripts/lobby/casino/vision.gd` | 170 | M | 5 | - | s/video | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/wheel.gd` | 551 | M | 5 | rng.*, hash() | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/win_fx.gd` | 165 | M | 5 | - | s/audio, s/lobby/casino/chips | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/wing.gd` | 148 | M | 5 | - | s/build, s/lobby/casino/layout | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino/wing_machine.gd` | 556 | M | 5 | rng.*, hash(), Time | s/lobby/casino/table | Casino table / casino piece: rules (pure functions) phase 1, table on the table.gd skeleton in phase 5 |
| `scripts/lobby/casino_area.gd` | 803 | C | 5 | Time | s/cards, s/lobby/casino/layout, s/lobby/casino/store, s/lobby/part, s/models, s/world_buttons | Casino area loading, interest zones, fairness checks (plan: Claude) |
| `scripts/lobby/courts.gd` | 323 | E | 2 | - | s/lobby/part | Yard piece (lobby part) |
| `scripts/lobby/part.gd` | 153 | C | 2 | - | s/audio, s/build, s/fx, s/lobby/yard | Yard part base (lobby pieces) |
| `scripts/lobby/throws.gd` | 235 | E | 2 | - | s/lobby/part | Yard piece (lobby part) |
| `scripts/lobby/titles.gd` | 235 | E | 2 | - | s/cosmetics, s/interp, s/lobby/part, s/ui/theme | Yard piece (lobby part) |
| `scripts/lobby/toys.gd` | 730 | E | 2 | global rand*, Time | s/lobby/part, s/modes/paintball | Yard piece (lobby part) |
| `scripts/lobby/yard.gd` | 230 | E | 2 | - | s/aim, s/build | Yard piece (lobby part) |

### Built-in modes (scripts/modes/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `scripts/modes/bomb_squad.gd` | 1227 | M | 4 | global rand*, Array.shuffle, pick_random | s/audio, s/modes/mode | Mode, NOT in the vote list (lobby.gd GAMES / PARKED: --mode only). Port last in phase 4, or drop: owner question |
| `scripts/modes/cart_derby.gd` | 1320 | M | 4 | global rand*, Array.shuffle | s/audio, s/modes/mode | Mode, NOT in the vote list (lobby.gd GAMES / PARKED: --mode only). Port last in phase 4, or drop: owner question |
| `scripts/modes/elevator.gd` | 1806 | M | 4 | global rand*, Array.shuffle | s/bot_brain, s/modes/mode | Mode |
| `scripts/modes/firefighters.gd` | 1695 | M | 4 | global rand*, Time | s/audio, s/bot_brain, s/interp, s/model_hull, s/modes/mode | Mode |
| `scripts/modes/kart/alley.gd` | 308 | E | 6 | rng.* | s/modes/kart/track | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/beach.gd` | 132 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/court.gd` | 241 | E | 6 | rng.* | s/modes/kart/track | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/factory.gd` | 128 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/harbour.gd` | 114 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/haunted.gd` | 118 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/jungle.gd` | 104 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/kart_drive.gd` | 340 | E | 6 | - | - | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/kit.gd` | 436 | E | 6 | rng.* | s/modes/kart/track | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/neon.gd` | 107 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/park.gd` | 516 | E | 6 | rng.* | s/modes/kart/track | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/snow.gd` | 121 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/space.gd` | 153 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/standings_ui.gd` | 63 | E | 6 | - | s/ui/level_clip, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/modes/kart/track.gd` | 608 | E | 6 | Seeded, rng.* | s/build, s/model_hull, s/procgen/seeded | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart/volcano.gd` | 104 | E | 6 | rng.* | s/modes/kart/kit | Kart track / drive (kart is a large mode) |
| `scripts/modes/kart_race.gd` | 3240 | M | 6 | Seeded, global rand*, hash(), Time | s/audio, s/bot_brain, s/bots, s/fx, s/interp, s/intros, s/modes/kart/alley, s/modes/kart/beach, s/modes/kart/court, s/modes/kart/factory, s/modes/kart/harbour, s/modes/kart/haunted, s/modes/kart/jungle, s/modes/kart/kart_drive, s/modes/kart/neon, s/modes/kart/park, s/modes/kart/snow, s/modes/kart/space, s/modes/kart/standings_ui, s/modes/kart/volcano, s/modes/mode, s/procgen/level_seed, s/procgen/seeded, s/records | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/lab_hands.gd` | 827 | T | 3 | rng.* | s/aim, s/build, s/camera_rig, s/entities/player, s/fake_lag, s/press_track | Lab mode helper (human-path control labs) -> play-mode tests |
| `scripts/modes/line_tower_wars.gd` | 5064 | M | 6 | global rand*, Time | s/audio, s/bots, s/fx, s/model_hull, s/modes/ltw_races, s/modes/ltw_sfx, s/modes/mode, s/ui/ltw_hud, s/ui/ltw_race_card | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/lobby.gd` | 1063 | C | 2 | global rand* | s/bots, s/cosmetics, s/lobby/bots_board, s/lobby/casino/layout, s/lobby/casino_area, s/lobby/courts, s/lobby/throws, s/lobby/titles, s/lobby/toys, s/lobby/yard, s/looks, s/model_hull, s/modes/mode, s/registry, s/teams, s/ui/vote_menu | The yard mode (hub): vote, titles, board. Owned by the orchestrator in Godot |
| `scripts/modes/ltw_races.gd` | 431 | P | 1 | - | - |  |
| `scripts/modes/ltw_sfx.gd` | 82 | E | 6 | global rand* | s/audio | Part of a large mode |
| `scripts/modes/lunch_feel.gd` | 690 | E | 6 | global rand*, Time | s/audio, s/interp, s/modes/lunch_heroes, s/teams, s/video | Part of a large mode |
| `scripts/modes/lunch_heroes.gd` | 1239 | E | 6 | global rand*, Array.shuffle | s/modes/lunch_items | Part of a large mode |
| `scripts/modes/lunch_items.gd` | 337 | P | 1 | - | - |  |
| `scripts/modes/lunch_ui.gd` | 2363 | E | 6 | Time | s/controls, s/interp, s/modes/lunch_feel, s/modes/lunch_heroes, s/modes/lunch_items, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/modes/lunch_wars.gd` | 6955 | M | 6 | global rand*, Time | s/audio, s/bots, s/controls, s/modes/lunch_heroes, s/modes/lunch_items, s/modes/lunch_ui, s/modes/mode | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/mode.gd` | 844 | C | 3 | global rand* | s/build, s/prematch_settings, s/voice, s/world_buttons | Mode base. Skeleton: Game/Modes/ModeBase.cs; pure part = Core/Modes/Scoring.cs (phase 1b) |
| `scripts/modes/neighbor_siege.gd` | 3200 | M | 4 | global rand* | s/bot_brain, s/modes/mode, s/ui/theme | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/paintball.gd` | 2920 | M | 4 | rng.*, global rand*, Array.shuffle, Time | s/aim, s/audio, s/bots, s/camera_rig, s/controls, s/entities/player, s/feel/hitmarker, s/feel/local_shot, s/feel/profiles, s/feel/recoil, s/feel/weapon_feel, s/fx, s/modes/mode, s/modes/paintball/guns, s/modes/paintball/maps, s/modes/paintball/pb_bots, s/modes/paintball/pb_grip, s/modes/paintball/pb_ui | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/paintball/guns.gd` | 152 | P | 1 | rng.* | - |  |
| `scripts/modes/paintball/maps.gd` | 76 | P | 1 | - | s/modes/paintball/maps/backyard, s/modes/paintball/maps/culdesac, s/modes/paintball/maps/mall, s/modes/paintball/maps/park, s/modes/paintball/maps/site |  |
| `scripts/modes/paintball/maps/backyard.gd` | 145 | E | 4 | - | s/modes/paintball/maps/pb_kit, s/modes/paintball/pb_map | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/maps/culdesac.gd` | 281 | E | 4 | global rand* | s/modes/paintball/maps/pb_kit, s/modes/paintball/pb_map | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/maps/mall.gd` | 264 | E | 4 | global rand* | s/modes/paintball/maps/pb_kit, s/modes/paintball/pb_map | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/maps/park.gd` | 263 | E | 4 | global rand* | s/modes/paintball/maps/pb_kit, s/modes/paintball/pb_map | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/maps/pb_kit.gd` | 414 | E | 4 | - | s/build, s/model_hull, s/models | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/maps/site.gd` | 250 | E | 4 | global rand* | s/modes/paintball/maps/pb_kit, s/modes/paintball/pb_map | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/pb_bots.gd` | 445 | E | 4 | global rand* | s/bot_brain, s/modes/paintball/guns | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/pb_grip.gd` | 95 | C | 3 | - | - | Climb IK pose / hand effects / paintball grip IK (Unity Animation Rigging or custom IK) |
| `scripts/modes/paintball/pb_map.gd` | 121 | E | 4 | global rand* | s/build | Paintball map / bots (code-built level) |
| `scripts/modes/paintball/pb_ui.gd` | 497 | E | 4 | Time | s/modes/paintball/guns, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `scripts/modes/round_mode.gd` | 728 | C | 3 | Array.shuffle | s/modes/mode, s/procgen/level_seed, s/procgen/seeded | Round machine. Skeleton: Game/Modes/RoundModeBase.cs; pure part = Core/Modes/RoundMachine.cs (phase 1b) |
| `scripts/modes/tape_bridge.gd` | 1506 | M | 4 | global rand* | s/audio, s/bot_brain, s/interp, s/modes/mode | Mode |
| `scripts/modes/team_line_tower_wars.gd` | 5192 | M | 6 | global rand*, hash(), Time | s/audio, s/bots, s/fx, s/models, s/modes/ltw_races, s/modes/ltw_sfx, s/modes/mode, s/ui/ltw_hud, s/ui/ltw_race_card | Mode; >2,500 lines: Claude writes a split map first |
| `scripts/modes/tug_of_war.gd` | 1141 | M | 4 | global rand* | s/bot_brain, s/modes/mode | Mode |

### Add-on games (games/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `games/_template/game.gd` | 94 | M | 4 | - | s/modes/round_mode | Mode |
| `games/artillery/bot.gd` | 294 | P | 1 | global rand*, Time | g/artillery/sim, g/artillery/weapons, s/bot_brain |  |
| `games/artillery/game.gd` | 1190 | M | 4 | Seeded, rng.*, hash() | g/artillery/bot, g/artillery/names, g/artillery/sim, g/artillery/terrain, g/artillery/view, g/artillery/weapons, s/audio, s/bot_brain, s/bots, s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode |
| `games/artillery/names.gd` | 67 | P | 1 | - | - |  |
| `games/artillery/sim.gd` | 339 | P | 1 | - | - |  |
| `games/artillery/terrain.gd` | 525 | P | 1 | Seeded, hash() | s/procgen/seeded |  |
| `games/artillery/terrain_mesh.gd` | 203 | E | 4 | - | g/artillery/terrain | Mode helper (visuals / level building) |
| `games/artillery/view.gd` | 1203 | E | 4 | rng.*, global rand* | g/artillery/terrain, g/artillery/terrain_mesh, g/artillery/weapons, s/audio, s/build, s/fx, s/looks, s/models, s/ui/theme | Mode helper (visuals / level building) |
| `games/artillery/weapons.gd` | 63 | P | 1 | - | - |  |
| `games/big_rick/boss_bar.gd` | 93 | E | 4 | - | - | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `games/big_rick/game.gd` | 3814 | M | 4 | global rand*, seed() | g/big_rick/boss_bar, g/big_rick/rick, s/audio, s/camera_rig, s/fx, s/interp, s/modes/round_mode | Mode; >2,500 lines: Claude writes a split map first |
| `games/big_rick/rick.gd` | 307 | E | 4 | - | s/build, s/interp, s/models | Mode helper (visuals / level building) |
| `games/blackjack/game.gd` | 1793 | M | 4 | rng.* | g/blackjack/rules, s/audio, s/models, s/modes/mode, s/ui/theme | Standalone mode, out of the vote list since it moved to the casino (lobby.gd:703). Its rules file is shared with the casino; the mode itself: owner question |
| `games/blackjack/rules.gd` | 287 | P | 1 | rng.* | - |  |
| `games/bucket_brigade/game.gd` | 1287 | M | 4 | global rand*, Time | s/audio, s/bots, s/modes/round_mode | Mode |
| `games/bumper/game.gd` | 1897 | M | 4 | Seeded, global rand*, Array.shuffle, pick_random, Time | s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode |
| `games/cookout_line/game.gd` | 2590 | M | 4 | global rand*, Array.shuffle, Time | s/audio, s/modes/round_mode | Mode; >2,500 lines: Claude writes a split map first |
| `games/critter_court/animals.gd` | 323 | E | 4 | - | s/build | Mode helper (visuals / level building) |
| `games/critter_court/cc_ui.gd` | 118 | E | 4 | - | - | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `games/critter_court/game.gd` | 4422 | M | 4 | Seeded, global rand*, Time | g/critter_court/animals, g/critter_court/cc_ui, g/critter_court/procgen, s/audio, s/bots, s/fx, s/interp, s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode; >2,500 lines: Claude writes a split map first |
| `games/critter_court/procgen.gd` | 412 | P | 1 | Seeded | s/procgen/seeded, s/procgen/walk |  |
| `games/deadline/crowd.gd` | 968 | E | 6 | global rand*, Time | g/deadline/floor, s/audio, s/build, s/fx, s/models | Part of a large mode |
| `games/deadline/floor.gd` | 860 | E | 6 | Seeded | g/deadline/gunlook, s/build, s/models, s/procgen/seeded | Part of a large mode |
| `games/deadline/game.gd` | 10550 | M | 6 | Seeded, rng.*, global rand*, seed(), Time | g/deadline/crowd, g/deadline/floor, g/deadline/grid, g/deadline/gunlook, g/deadline/minimap, g/deadline/stings, s/audio, s/bot_brain, s/bots, s/controls, s/feel/hitmarker, s/feel/local_shot, s/feel/profiles, s/feel/recoil, s/feel/weapon_feel, s/fx, s/interp, s/models, s/modes/paintball/pb_grip, s/modes/round_mode, s/procgen/level_seed | Mode; >2,500 lines: Claude writes a split map first |
| `games/deadline/grid.gd` | 183 | P | 1 | - | g/deadline/floor |  |
| `games/deadline/gunlook.gd` | 135 | E | 6 | - | s/build, s/models | Part of a large mode |
| `games/deadline/minimap.gd` | 594 | E | 6 | Time | g/deadline/floor, s/interp | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `games/deadline/stings.gd` | 108 | E | 6 | global rand* | - | Part of a large mode |
| `games/driveway_avalanche/game.gd` | 1313 | M | 4 | global rand* | s/audio, s/interp, s/model_hull, s/modes/round_mode | Mode |
| `games/driveway_hockey/game.gd` | 1074 | M | 4 | global rand* | s/audio, s/bots, s/modes/round_mode | Mode |
| `games/floor_is_lava/game.gd` | 4820 | M | 4 | Seeded, rng.*, global rand*, Time | g/floor_is_lava/procgen, s/audio, s/bot_brain, s/entities/player, s/feel/profiles, s/fx, s/interp, s/modes/round_mode, s/procgen/level_seed, s/procgen/reach, s/procgen/seeded | Mode; >2,500 lines: Claude writes a split map first |
| `games/floor_is_lava/procgen.gd` | 2284 | P | 1 | Seeded | s/procgen/reach, s/procgen/seeded, s/procgen/walk |  |
| `games/fuse_box/game.gd` | 1635 | M | 4 | global rand*, Array.shuffle | s/audio, s/interp, s/modes/round_mode | Mode |
| `games/grandmas_nap/game.gd` | 2547 | M | 4 | Seeded, global rand*, Time | g/grandmas_nap/procgen, s/audio, s/bot_brain, s/interp, s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode; >2,500 lines: Claude writes a split map first |
| `games/grandmas_nap/procgen.gd` | 489 | P | 1 | Seeded | s/procgen/seeded, s/procgen/walk |  |
| `games/lawn_chairs/game.gd` | 1848 | M | 4 | global rand* | s/audio, s/bot_brain, s/modes/round_mode | Mode |
| `games/mow_your_stripes/game.gd` | 1647 | M | 4 | Seeded, global rand*, Time | s/audio, s/bots, s/fx, s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode |
| `games/patio_panic/game.gd` | 1105 | M | 4 | rng.*, global rand*, Array.shuffle | s/bot_brain, s/modes/round_mode | Mode |
| `games/poker/cards.gd` | 413 | P | 1 | global rand*, Array.shuffle | - |  |
| `games/poker/game.gd` | 2503 | M | 4 | global rand* | g/poker/cards, g/poker/table_ui, s/audio, s/modes/mode | Standalone mode, out of the vote list since it moved to the casino (lobby.gd:703). Its rules file is shared with the casino; the mode itself: owner question |
| `games/poker/table_ui.gd` | 431 | E | 4 | - | g/poker/cards, s/audio, s/ui/theme | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `games/prop_hunt/game.gd` | 2582 | M | 4 | Seeded, global rand*, Array.shuffle, Time | g/prop_hunt/procgen, s/audio, s/bot_brain, s/fx, s/interp, s/model_hull, s/models, s/modes/round_mode, s/procgen/level_seed, s/procgen/seeded | Mode; >2,500 lines: Claude writes a split map first |
| `games/prop_hunt/procgen.gd` | 892 | P | 1 | Seeded | s/procgen/seeded, s/procgen/walk |  |
| `games/sentai/game.gd` | 3256 | M | 4 | Seeded, global rand*, Array.shuffle, hash() | g/sentai/look, g/sentai/procgen, g/sentai/ui, g/sentai/view, s/audio, s/bot_brain, s/bots, s/fx, s/interp, s/modes/round_mode, s/music, s/procgen/level_seed, s/procgen/seeded | Mode; >2,500 lines: Claude writes a split map first |
| `games/sentai/look.gd` | 703 | E | 4 | rng.*, global rand*, Array.shuffle | s/build, s/fx | Mode helper (visuals / level building) |
| `games/sentai/procgen.gd` | 392 | P | 1 | Seeded, rng.* | s/procgen/seeded, s/procgen/walk |  |
| `games/sentai/ui.gd` | 363 | E | 4 | hash() | - | UI (UI Toolkit). Theme.gd becomes USS first (Claude), then panels |
| `games/sentai/view.gd` | 727 | E | 4 | global rand* | g/sentai/look, g/sentai/ui, s/audio, s/cosmetics, s/fx, s/interp, s/music | Mode helper (visuals / level building) |
| `games/sprinkler_jump/game.gd` | 802 | M | 4 | global rand* | s/bot_brain, s/modes/round_mode | Mode |
| `games/yard_sale/game.gd` | 1324 | M | 4 | global rand*, Array.shuffle, pick_random | s/modes/round_mode | Mode |

### Tools (tools/)

| File | Lines | Cat | Phase | RNG | Deps | Note |
| --- | --- | --- | --- | --- | --- | --- |
| `tools/pack.gd` | 82 | T | 0 | Time | - | Dev tool, not ported (pack / tune scripts run in Godot) |
| `tools/pinball_tune.gd` | 121 | T | 0 | Time | s/lobby/casino/pinball_sim | Dev tool, not ported (pack / tune scripts run in Godot) |

## Files over 2,500 lines (Claude writes a split map before any card)

| File | Lines | Pure functions (by the measurement below) | Phase |
| --- | --- | --- | --- |
| `games/deadline/game.gd` | 10,550 | 150 functions, 1,894 lines | 6 |
| `scripts/modes/lunch_wars.gd` | 6,955 | 111 functions, 1,177 lines | 6 |
| `scripts/modes/team_line_tower_wars.gd` | 5,192 | 104 functions, 1,892 lines | 6 |
| `scripts/modes/line_tower_wars.gd` | 5,064 | 112 functions, 2,090 lines | 6 |
| `games/floor_is_lava/game.gd` | 4,820 | 80 functions, 1,196 lines | 4 |
| `games/critter_court/game.gd` | 4,422 | 52 functions, 458 lines | 4 |
| `games/big_rick/game.gd` | 3,814 | 79 functions, 598 lines | 4 |
| `games/sentai/game.gd` | 3,256 | 62 functions, 647 lines | 4 |
| `scripts/modes/kart_race.gd` | 3,240 | 43 functions, 402 lines | 6 |
| `scripts/modes/neighbor_siege.gd` | 3,200 | 53 functions, 423 lines | 4 |
| `scripts/modes/paintball.gd` | 2,920 | 35 functions, 269 lines | 4 |
| `scripts/entities/player.gd` | 2,734 | 21 functions, 234 lines | 2 |
| `games/cookout_line/game.gd` | 2,590 | 40 functions, 358 lines | 4 |
| `games/prop_hunt/game.gd` | 2,582 | 38 functions, 261 lines | 4 |
| `games/grandmas_nap/game.gd` | 2,547 | 61 functions, 413 lines | 4 |
| `games/poker/game.gd` | 2,503 | 51 functions, 447 lines | 4 |

## Appendix: pure functions inside mixed and engine files

Measured per function: a function is listed when it is `static` and its body uses no engine API (nodes, physics,
Build/Audio/Fx/Models, rpc, game./mode.), no Net./Time./OS./files, and no unseeded randomness. These port to Core
(`Core/<Area>/<File>Rules.cs`, a static class) with golden tests, before or with their file. Non-static pure methods
(the instance state machines) are counted, not listed: they move with their class. Format `name:line`.

- `games/_template/game.gd` (M, phase 4): (no static pure functions); +4 pure instance methods
- `games/artillery/game.gd` (M, phase 4): (no static pure functions); +44 pure instance methods
- `games/artillery/terrain_mesh.gd` (E, phase 4): material:22, _square:117, _quad:178, _front_col:197
- `games/artillery/view.gd` (E, phase 4): (no static pure functions); +11 pure instance methods
- `games/big_rick/boss_bar.gd` (E, phase 4): (no static pure functions); +2 pure instance methods
- `games/big_rick/game.gd` (M, phase 4): _flat:412, _flat3:416, _seg_dist:420, _disc:1818, _food_names:1843, _human_aims:2143, _fly:2154, _closest:2164, _height_at:2400, _cake_status:3592, _sumf:3747, _sum:3754; +67 pure instance methods
- `games/big_rick/rick.gd` (E, phase 4): _sphere:141, _box:150, pose_id:205, pose_name:209, pose_mouth:213; +2 pure instance methods
- `games/blackjack/game.gd` (M, phase 4): center:95, seat_dir:99, seat_pos:104, dealer_pos:108, sneak_zone:113, shoe_pos:117, card_xf:122, dealer_card_xf:130, burn_xf:135, _flat_dist:139, _flat_basis:143, chip_pos:147, card_region:1171; +22 pure instance methods
- `games/bucket_brigade/game.gd` (M, phase 4): side:143, pool_c:147, noz:152, _flat:164, _bucket_home:375; +15 pure instance methods
- `games/bumper/game.gd` (M, phase 4): _seats:1505, _foot_dist:1539, _bump_dist:1558, _area:1568, _ring_sym:1578, _ring_ids:1597, _orbit:1605, _near_seat:1707; +36 pure instance methods
- `games/cookout_line/game.gd` (M, phase 4): side:171, _seg_hits:1454, _inside:1478; +37 pure instance methods
- `games/critter_court/animals.gd` (E, phase 4): stats:58, label:64, parts:70, prop_parts:287
- `games/critter_court/cc_ui.gd` (E, phase 4): (no static pure functions); +3 pure instance methods
- `games/critter_court/game.gd` (M, phase 4): size_of:271, court_cz:275, side:279, tube_point:461, _refill_q:930, aim_dir:976, lob_dir:1006, _seg_seg_dist:1137, _pack:2844, _unpack:2863, _hdist:3659; +41 pure instance methods
- `games/deadline/crowd.gd` (E, phase 6): _sphere:891, _tint_mat:903; +13 pure instance methods
- `games/deadline/floor.gd` (E, phase 6): cell_at:249, center:257, room_at:261, room_center:269, door_center:274, window_geo:280, blocks:291, door_far_room:300, short_name:307, door_costs:317, box_start_spots:348, box_start:359, classic_perks:376, perk_order:385, perk_order_ok:398, _gaps_for:564
- `games/deadline/game.gd` (M, phase 6): mag_of:469, res_of:474, _fill:480, _full:485, _nslots:490, count_for:657, cap_for:670, spawn_delay:675, hp_for:679, in_cab:813, clock_text:923, is_drill:1049, speed_roll:1056, _cancel_reload:1333, _can_reload:1418, _ray_sphere:2004, _ray_cyl:2016, _ceil_clip:2167, _in_rect:2887, _yaw_n:3143, _face_off:3149, _perk_price:3686, _wcode:4491, _pack_players:4503, _unpack_players:4515, _perk_bits:4555, _perk_list:4563, _box_state:4599, _ensure_actions:5678, _full_mag:6834, _gun_score:7202, _dry:7231, _owns:7235, _on_balcony:7382; +116 pure instance methods
- `games/deadline/minimap.gd` (E, phase 6): (no static pure functions); +6 pure instance methods
- `games/deadline/stings.gd` (E, phase 6): get_sound:13
- `games/driveway_avalanche/game.gd` (M, phase 4): ang:171, surface_y:175, slope_pos:183, downhill:188, lz:194, rate_for:396, roll_dir:401; +22 pure instance methods
- `games/driveway_hockey/game.gd` (M, phase 4): side:141; +12 pure instance methods
- `games/floor_is_lava/game.gd` (M, phase 4): floor_of:316, _free_spans:663, surge_for:1641, next_open:1655, lava_amb_db:2574, _wp_gap:2768, _reach:3596, _rect_dist:3602, _as_built:4654, _gen_key:4672; +70 pure instance methods
- `games/fuse_box/game.gd` (M, phase 4): p_n:178, p_r:182, p_yaw:186, lever_pos:192, _flat:197, bleacher_spot:396, stand_spot:402, in_pit:406, _sw_of:777; +23 pure instance methods
- `games/grandmas_nap/game.gd` (M, phase 4): creak_rects:384, silent_path:402, _yaw_of:508, _fwd:512, _flat:516, room_of:520, in_fort:527, target_for:750, _screen_x:2094; +52 pure instance methods
- `games/lawn_chairs/game.gd` (M, phase 4): out_per_stop:216, ring_radius:239, _flat:278, _outside:286; +19 pure instance methods
- `games/mow_your_stripes/game.gd` (M, phase 4): side:156, cell_center:167, cell_at:171, _hash:241, _gnome_spots:515; +27 pure instance methods
- `games/patio_panic/game.gd` (M, phase 4): _shape_parts:266; +24 pure instance methods
- `games/poker/game.gd` (M, phase 4): seat_angle:190, dir_of:194, face_yaw:199, right_of:204, chair_pos:208; +46 pure instance methods
- `games/poker/table_ui.gd` (E, phase 4): preflop_name:238; +5 pure instance methods
- `games/prop_hunt/game.gd` (M, phase 4): _gp:418, _flat:439, room_of:443, kind_of:512, walk_points:688, round_seed:707, disguise_shape:988; +31 pure instance methods
- `games/sentai/game.gd` (M, phase 4): _seg_box:3160; +61 pure instance methods
- `games/sentai/look.gd` (E, phase 4): mat:10, boxm:37, sph:43, cylm:52, _punch_curve:315, _limb_away:465, limb_fly_at:470, limb_lock_at:474, building_mat:692
- `games/sentai/ui.gd` (E, phase 4): (no static pure functions); +19 pure instance methods
- `games/sentai/view.gd` (E, phase 4): (no static pure functions); +4 pure instance methods
- `games/sprinkler_jump/game.gd` (M, phase 4): (no static pure functions); +17 pure instance methods
- `games/yard_sale/game.gd` (M, phase 4): (no static pure functions); +21 pure instance methods
- `scripts/aim.gd` (M, phase 1): launch_dir:64, height_at:104, rising_at:119, _bisect:131
- `scripts/audio.gd` (C, phase 2): at:132, ui:139, impact:177, music:187, get_volume:204, skip_track:386; +7 pure instance methods
- `scripts/bot_brain.gd` (M, phase 1): reaction:35, press:130, flat_dir:157
- `scripts/bots.gd` (M, phase 1): set_match_override:52, set_on:69, vote_ok:85, is_filler:89, wander:144
- `scripts/browser.gd` (C, phase 4): (no static pure functions); +4 pure instance methods
- `scripts/bug_log.gd` (C, phase 4): recent:26, errors:33, _push:40; +2 pure instance methods
- `scripts/bugs.gd` (C, phase 4): _pretty:83, casino_tables:92, game_names:99, categories:107, game_label:121, valid_category:129, _v:164, clean_text:332, clean_value:343; +2 pure instance methods
- `scripts/build.gd` (C, phase 2): surface_of:69, grade:94, mat:108, _stylise:121, toon:142, _shader:167, outline_mat:234, ink:242, fit_font:562, fade_near:625, parts_radius:688
- `scripts/camera_rig.gd` (C, phase 2): room_clamp:248, room_exit:255, view:280; +3 pure instance methods
- `scripts/cards.gd` (E, phase 4): suit:46, _wait_prepared:126, material:135; +8 pure instance methods
- `scripts/chat.gd` (C, phase 4): clean:86; +4 pure instance methods
- `scripts/clip_render.gd` (C, phase 3): (no static pure functions); +2 pure instance methods
- `scripts/clips.gd` (C, phase 3): config:60, rev:72, still_path:86, stale:102, print_plan:112
- `scripts/controls.gd` (C, phase 2): note_event:58, _menu_pad:85, _apply:106, event_of:119, _event_of:126, code_of:150, is_pad:163, text_for:231
- `scripts/cosmetics.gd` (M, phase 1): valid:74, slot_of:78, price:82, currency:87, in_slot:92, clean:102
- `scripts/directory.gd` (C, phase 4): _ver_key:343, is_newer:355; +7 pure instance methods
- `scripts/entities/climb_pose.gd` (C, phase 3): _stroke:283; +2 pure instance methods
- `scripts/entities/hand_fx.gd` (C, phase 3): _mat:90; +1 pure instance methods
- `scripts/entities/kinematic.gd` (C, phase 2): (no static pure functions); +2 pure instance methods
- `scripts/entities/player.gd` (C, phase 2): _sphere:2272, _capsule:2281; +19 pure instance methods
- `scripts/entities/prop.gd` (C, phase 2): spray_points:418; +1 pure instance methods
- `scripts/entities/vehicle.gd` (C, phase 2): (no static pure functions); +5 pure instance methods
- `scripts/feel/hitmarker.gd` (E, phase 4): (no static pure functions); +10 pure instance methods
- `scripts/feel/local_shot.gd` (C, phase 3): (no static pure functions); +3 pure instance methods
- `scripts/feel/recoil.gd` (C, phase 3): (no static pure functions); +2 pure instance methods
- `scripts/flyover.gd` (C, phase 3): _along:94, _look:104
- `scripts/fx.gd` (C, phase 3): sprite_mat:48, ramp:64, curve:73
- `scripts/game.gd` (C, phase 2): (no static pure functions); +8 pure instance methods
- `scripts/kick.gd` (C, phase 4): need_of:240; +5 pure instance methods
- `scripts/lighting.gd` (C, phase 3): make_environment:58, _grade:122
- `scripts/lobby/bots_board.gd` (E, phase 2): (no static pure functions); +1 pure instance methods
- `scripts/lobby/casino.gd` (C, phase 5): _put_in:358; +29 pure instance methods
- `scripts/lobby/casino/back_room.gd` (M, phase 5): sign_bulbs:26
- `scripts/lobby/casino/balloon.gd` (M, phase 5): mult_at:49, pop_point:54, pay_of:58, centre:85, station_xf:89, stand_pos:96, desk_at:100, sd_n:110, sd_d:114, on_sd:118, zone_at:123, _split:199, _radius:466; +16 pure instance methods
- `scripts/lobby/casino/bar.gd` (M, phase 5): rail2_c:132, rail2_n:136, rail2_d:140, rail_c:145, rail_n:149, rail_d:153, rail_of:158, drink_spot:163, bell_spot:167, drink_near:172, level_for:305, at_counter:332, drink_of:399, scratch_rtp:530; +20 pure instance methods
- `scripts/lobby/casino/batch.gd` (M, phase 5): _scan_obj:118, _sig:222, _base:238
- `scripts/lobby/casino/blackjack.gd` (M, phase 5): _ang:69, seat_pos:74, spot:80, card_xf:86, shoe_xf:100, discard_xf:104, total_pos:109, con_frame:118, on_con:127, _split:284; +28 pure instance methods
- `scripts/lobby/casino/buttons.gd` (C, phase 5): face:99, _flat:223, _lit_mat:230, _hull_mat:241, place_of:311; +13 pure instance methods
- `scripts/lobby/casino/cage.gd` (M, phase 5): ledge_c:26, desk_n:30, desk_d:34, model_names:40; +9 pure instance methods
- `scripts/lobby/casino/cashier.gd` (M, phase 5): options:45, spot:54, at_window:59, panel_c:70, desk_n:74, desk_d:78, bid_of:88, chips_for:92, left_today:101, cashout_left_today:107, cashable:113; +11 pure instance methods
- `scripts/lobby/casino/cigars.gd` (M, phase 5): stand_c:44, desk_n:48, desk_d:52, on_lid:56, spot:61; +14 pure instance methods
- `scripts/lobby/casino/climb.gd` (M, phase 5): boards:32, safe_p:36, mult_at:40, board_btn:170, plank_pos:174, _pile:257; +10 pure instance methods
- `scripts/lobby/casino/craps.gd` (M, phase 5): pit_lo:68, pit_hi:72, launch_pos:85, con_c:97, desk_n:101, desk_d:105, on_desk:110, con_spot:115, _split:129, tray_pos:189, up_face:255, decide:595; +16 pure instance methods
- `scripts/lobby/casino/cross.gd` (M, phase 5): mult_at:30, st_n:133, st_d:137, on_street:141, lane_a:146; +9 pure instance methods
- `scripts/lobby/casino/decor.gd` (M, phase 5): mat:25, leather:42, brass:46, iron:50
- `scripts/lobby/casino/derby.gd` (M, phase 5): track_lo_z:77, con_c:82, pre_of:86, desk_n:90, desk_d:94, on_desk:102, con_spot:107, at_console:111, con_of:120, bare:126, lane_z:212, snail_pos:216, at_time:221, resting:236, card_rtp:385; +23 pure instance methods
- `scripts/lobby/casino/fair.gd` (C, phase 5): _toy:157, apart:163; +4 pure instance methods
- `scripts/lobby/casino/hilo.gd` (M, phase 5): rank:33, factor:37, chance:43, next_mult:48, card_xf:176; +12 pure instance methods
- `scripts/lobby/casino/keno.gd` (M, phase 5): hits:36, pay_mult:44, lab_exact:65, _choose:75, board_n:213, board_d:217, num_pos:221, _tray:327; +15 pure instance methods
- `scripts/lobby/casino/keypad.gd` (C, phase 5): apply:74, valid:94; +9 pure instance methods
- `scripts/lobby/casino/layout.gd` (M, phase 5): at:143, inside:147, in_wing:155, in_back:161, wall_box:167, on_door:173, at_exit:178, slot_pos:183, stool_pos:187, glow_mat:232
- `scripts/lobby/casino/lounge.gd` (M, phase 5): _look:40, seats:48, facing_of:80, seat_xf:86, stand_spot:93, seat_count:97; +13 pure instance methods
- `scripts/lobby/casino/pachinko.gd` (M, phase 5): cab_pos:87, spot:92, board_point:97, deck_n:116, deck_d:120, on_deck:125, _split:134, knob:202, pins:227, _lcg:252, sim:259, pack:341, unpack:345, ball_at:749; +24 pure instance methods
- `scripts/lobby/casino/pegdrop.gd` (M, phase 5): x0:76, board_z:80, pad_pos:84, stand_c:99, desk_n:103, desk_d:107, on_desk:112, stand_spot:116, slot_of:199, board_point:204, pegs:231, _lcg:244, lu_to_u:248, u_to_lu:252, sim:259, pack:360, unpack:364, bin_of:368, ball_at:630, ride_t:642; +17 pure instance methods
- `scripts/lobby/casino/pinball.gd` (M, phase 5): fp:123, field_xf:128, stand_local:133, payout:141, levels:149; +22 pure instance methods
- `scripts/lobby/casino/poker.gd` (M, phase 5): _blank:125, _th:131, out_of:136, rim:142, seat_pos:148, con_frame:160, on_con:167, hole_xf:172, board_xf:179, pot_pos:186, bet_pos:192, button_pos:198, _split:482, pack:1117, unpack:1139, face_of:1192; +50 pure instance methods
- `scripts/lobby/casino/roulette.gd` (M, phase 5): is_red:72, payout:77, label_of:93, is_square:99, felt_lo:113, felt_size:117, square_rect:122, square_pos:149, con_c:158, desk_n:162, desk_d:166, on_desk:171, con_spot:176, at_console:181, _split:199, square_of:561; +19 pure instance methods
- `scripts/lobby/casino/slots.gd` (M, phase 5): desk_n:193, desk_d:197, on_desk:202, sym:243, names_of:247, pack:255, unpack:259, pays:264, stop_at:271, teases:277, near_miss:283, exact:295, _split:430, _rem:886, reel_p:893; +22 pure instance methods
- `scripts/lobby/casino/stage.gd` (M, phase 5): (no static pure functions); +4 pure instance methods
- `scripts/lobby/casino/table.gd` (C, phase 5): (no static pure functions); +22 pure instance methods
- `scripts/lobby/casino/vision.gd` (M, phase 5): (no static pure functions); +1 pure instance methods
- `scripts/lobby/casino/wheel.gd` (M, phase 5): slots:68, win_of:76, stop_angle:87, stand_pos:103, at_stand:108, desk_n:113, desk_d:117, on_desk:122, _on_face:264; +18 pure instance methods
- `scripts/lobby/casino/win_fx.gd` (M, phase 5): big:19
- `scripts/lobby/casino/wing_machine.gd` (M, phase 5): desk_n:98, desk_d:102, on_desk:107, snapped_mult:331, pay_of:335, mult_s:339; +34 pure instance methods
- `scripts/lobby/casino_area.gd` (C, phase 5): door_spot:171, exit_spot:175; +11 pure instance methods
- `scripts/lobby/courts.gd` (E, phase 2): _ball_data:78; +3 pure instance methods
- `scripts/lobby/part.gd` (C, phase 2): (no static pure functions); +8 pure instance methods
- `scripts/lobby/throws.gd` (E, phase 2): (no static pure functions); +5 pure instance methods
- `scripts/lobby/titles.gd` (E, phase 2): pick:28; +2 pure instance methods
- `scripts/lobby/toys.gd` (E, phase 2): (no static pure functions); +9 pure instance methods
- `scripts/main.gd` (C, phase 2): (no static pure functions); +2 pure instance methods
- `scripts/mic.gd` (C, phase 4): bus_index:16; +6 pure instance methods
- `scripts/model_hull.gd` (C, phase 2): trunk_top:204, _trunk_top:213, _hulls:258, _clip:319
- `scripts/models.gd` (C, phase 2): path_of:14, exists:18, _styled_copy:80, fit_scale:171
- `scripts/modes/bomb_squad.gd` (M, phase 4): (no static pure functions); +8 pure instance methods
- `scripts/modes/cart_derby.gd` (M, phase 4): (no static pure functions); +10 pure instance methods
- `scripts/modes/elevator.gd` (M, phase 4): grid_for:161, settings:183, events_for:648; +24 pure instance methods
- `scripts/modes/firefighters.gd` (M, phase 4): hose_count:127, settings:153, throw_vel:354, hand_pos:360; +25 pure instance methods
- `scripts/modes/kart/alley.gd` (E, phase 6): (no static pure functions); +9 pure instance methods
- `scripts/modes/kart/beach.gd` (E, phase 6): (no static pure functions); +1 pure instance methods
- `scripts/modes/kart/court.gd` (E, phase 6): (no static pure functions); +6 pure instance methods
- `scripts/modes/kart/factory.gd` (E, phase 6): (no static pure functions); +3 pure instance methods
- `scripts/modes/kart/harbour.gd` (E, phase 6): (no static pure functions); +1 pure instance methods
- `scripts/modes/kart/haunted.gd` (E, phase 6): (no static pure functions); +1 pure instance methods
- `scripts/modes/kart/kart_drive.gd` (E, phase 6): new_state:43, ev:107, drift_level:111
- `scripts/modes/kart/kit.gd` (E, phase 6): (no static pure functions); +14 pure instance methods
- `scripts/modes/kart/neon.gd` (E, phase 6): (no static pure functions); +2 pure instance methods
- `scripts/modes/kart/park.gd` (E, phase 6): (no static pure functions); +17 pure instance methods
- `scripts/modes/kart/space.gd` (E, phase 6): (no static pure functions); +3 pure instance methods
- `scripts/modes/kart/track.gd` (E, phase 6): seg:213, yaw_of:250; +36 pure instance methods
- `scripts/modes/kart/volcano.gd` (E, phase 6): (no static pure functions); +2 pure instance methods
- `scripts/modes/kart_race.gd` (M, phase 6): settings:119, cup_of:210, _last_place:932, _title_of:937, _ctl_from:1326, _flags:1379, _yaw_of:1701; +36 pure instance methods
- `scripts/modes/line_tower_wars.gd` (M, phase 6): vis_of:139, lane_x:218, cell_center:226, cell_at:231, compute_dist:254, compute_next:301, path_cells:333, path_len:346, settings:648, stat:674, _race_table:693, kind_for:713, race_of_kind:717, slot_of:721, spent_at:738, _full_stock:747, _zeros:754, busy_of:980, _lvl_bytes:1090, bold_at:1159, _box:2335, _sph:2342, _cyl:2352, work_time:2417, _cap1:3121, _n_of:3587; +86 pure instance methods
- `scripts/modes/lobby.gd` (C, phase 2): all_games:706, filter_of:711, random_name:716, is_quick:723, length_of:728, players_of:739, fits:750, range_note:756, entry_of:766, pool:793, type_of:892; +13 pure instance methods
- `scripts/modes/ltw_sfx.gd` (E, phase 6): _num:75, _has:81
- `scripts/modes/lunch_feel.gd` (E, phase 6): (no static pure functions); +6 pure instance methods
- `scripts/modes/lunch_heroes.gd` (E, phase 6): hero_idx:155, playable_idx:162, ab_of:184, rank_cap:189; +31 pure instance methods
- `scripts/modes/lunch_ui.gd` (E, phase 6): hero_short:251, _bx:1326, _cy:1332, _sp:1341, shot_sfx:2173; +29 pure instance methods
- `scripts/modes/lunch_wars.gd` (M, phase 6): settings:309, _mmss:821, _tenths:4405; +108 pure instance methods
- `scripts/modes/mode.gd` (C, phase 3): (no static pure functions); +47 pure instance methods
- `scripts/modes/neighbor_siege.gd` (M, phase 4): settings:240; +52 pure instance methods
- `scripts/modes/paintball.gd` (M, phase 4): settings:253, jet_angle:1443, _marker_parts:1585, gun_parts:1589, Audio_at:2182, _paint_mat:2186, _streak_mat:2199; +28 pure instance methods
- `scripts/modes/paintball/maps/backyard.gd` (E, phase 4): (no static pure functions); +2 pure instance methods
- `scripts/modes/paintball/maps/culdesac.gd` (E, phase 4): (no static pure functions); +1 pure instance methods
- `scripts/modes/paintball/maps/mall.gd` (E, phase 4): (no static pure functions); +2 pure instance methods
- `scripts/modes/paintball/maps/park.gd` (E, phase 4): (no static pure functions); +1 pure instance methods
- `scripts/modes/paintball/maps/site.gd` (E, phase 4): (no static pure functions); +1 pure instance methods
- `scripts/modes/paintball/pb_bots.gd` (E, phase 4): _links:255, _path:279, _near:330
- `scripts/modes/paintball/pb_map.gd` (E, phase 4): both:120; +4 pure instance methods
- `scripts/modes/paintball/pb_ui.gd` (E, phase 4): (no static pure functions); +13 pure instance methods
- `scripts/modes/round_mode.gd` (C, phase 3): (no static pure functions); +47 pure instance methods
- `scripts/modes/tape_bridge.gd` (M, phase 4): _pile_x:116, side_of:121, settings:224, grill_kg:345, _st:368, _taken:457; +13 pure instance methods
- `scripts/modes/team_line_tower_wars.gd` (M, phase 6): vis_of:123, _race_table:364, kind_for:384, race_of_kind:390, slot_of:394, race_slots:398, role_kind:404, settings:597, is_busy:1049, hoa_price:1759, _cap1:3027; +93 pure instance methods
- `scripts/modes/tug_of_war.gd` (M, phase 4): settings:125, mallet_angle:186; +15 pure instance methods
- `scripts/net.gd` (C, phase 2): resolve:89, am_server:228; +21 pure instance methods
- `scripts/prematch.gd` (C, phase 2): (no static pure functions); +15 pure instance methods
- `scripts/procgen/level_seed.gd` (C, phase 2): pick:43, resolve:65, level_key:113, from_key:118, label:138
- `scripts/registry.gd` (C, phase 3): problems:57, ids:74, has:79, script_of:84, meta:89, game_rows:95, is_quick:103, picture_path:107
- `scripts/results.gd` (C, phase 2): _better:138, _score_from:152, _short_line:168
- `scripts/server/bug_page.gd` (C, phase 4): (no static pure functions); +7 pure instance methods
- `scripts/server/os_tools.gd` (C, phase 4): _ps_quote:39, _private_rank:103, lan_addresses:113
- `scripts/server/panel.gd` (C, phase 4): _vtext:692, _esc:698; +11 pure instance methods
- `scripts/spectator.gd` (C, phase 3): (no static pure functions); +3 pure instance methods
- `scripts/teams.gd` (M, phase 1): pair_key:17, penalty:22, remember:58, remember_teams:73, plan_peers:86, color_of:126
- `scripts/ui/backdrop.gd` (E, phase 4): _face:191, _arc:254; +5 pure instance methods
- `scripts/ui/bug_report.gd` (E, phase 4): (no static pure functions); +5 pure instance methods
- `scripts/ui/chat_box.gd` (E, phase 4): esc:146; +5 pure instance methods
- `scripts/ui/credits.gd` (E, phase 4): music_rows:25, places:30, other_lines:41, cc_by_models:61, _is_cc_by:86
- `scripts/ui/crosshair.gd` (E, phase 2): (no static pure functions); +1 pure instance methods
- `scripts/ui/hud.gd` (C, phase 2): (no static pure functions); +7 pure instance methods
- `scripts/ui/level_clip.gd` (E, phase 4): path_for:60, has_mode_clip:98, clip_seconds:103; +7 pure instance methods
- `scripts/ui/ltw_hud.gd` (E, phase 6): sb:175; +12 pure instance methods
- `scripts/ui/ltw_race_card.gd` (E, phase 6): (no static pure functions); +6 pure instance methods
- `scripts/ui/menu.gd` (E, phase 2): (no static pure functions); +8 pure instance methods
- `scripts/ui/prematch_hud.gd` (E, phase 2): score_line:721, map_tab:733, controls_rows:950; +2 pure instance methods
- `scripts/ui/results_card.gd` (E, phase 2): count:243, key_label:249, fit_text:267, val_text:393, ordinal:400, tip_for:406, tip_award:417; +2 pure instance methods
- `scripts/ui/settings.gd` (E, phase 2): (no static pure functions); +3 pure instance methods
- `scripts/ui/shop.gd` (E, phase 4): (no static pure functions); +1 pure instance methods
- `scripts/ui/theme.gd` (C, phase 2): box:25, _pad:39
- `scripts/ui/vote_menu.gd` (E, phase 2): voted_order:706, tally_text:779, nice_name:790, _title_of:827; +13 pure instance methods
- `scripts/ui/wallet_hud.gd` (E, phase 2): _fmt:185; +2 pure instance methods
- `scripts/voice.gd` (C, phase 4): voice_bus:117, fx_bus_name:127, fx_bus:132, _pitch:219, _chorus:225; +8 pure instance methods
- `scripts/watch.gd` (C, phase 3): running:59
- `scripts/world_buttons.gd` (C, phase 3): face:98, tid_of:104, _flat:275, _lit_mat:282, _hull_mat:292, _closest:529; +13 pure instance methods

