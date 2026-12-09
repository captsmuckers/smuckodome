> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

> Draft by the local model (Qwen3.6 via halo devgate), 2026-12-08. Every claim below was checked against
> the code in this clone; file:line citations are to the files as they are on this branch.

# Core system: round_mode — Unity Port Notes

## Summary

SmuckoDome's mini-games sit on a two-level base class:

- `scripts/modes/mode.gd` — the root base every mode extends. It is a `Node3D` (mode.gd:1) with a strict
  server/client split: `build_static()` runs on **every peer** and must be deterministic; everything else
  (`server_start`, `server_tick`, all state) runs on the **server only** (mode.gd:2-3). It provides the
  player/prop event hooks, respawn, walls, awards, match pay, teams, voice, lab and unstuck plumbing.
- `scripts/modes/round_mode.gd` — the base for short best-of-N mini-games (22 add-on games in `games/<id>/`
  extend it, plus `games/_template/`). It runs the whole round machine: banner, countdown, clock, round
  winners, match winner, sudden-death tie-break, overtime, HUD data, results text and awards. A game only
  says what happens *inside* a round (round_mode.gd:2-4).

Three match formats exist, chosen by the game's `META.type` (round_mode.gd:28-31, read at round_mode.gd:102-104):

- **Free-for-all** — players win rounds; most round wins takes the match.
- **Teams** — RED/BLUE; the whole team wins the round.
- **1 vs All** — `it_ids()` rotate every round (two ITs from 8 players, round_mode.gd:58, 376); scores are
  points: crowd win = 1 each, IT win = `IT_WIN_POINTS` (2) to each IT + `HELPER_POINTS` (1) to each helper
  who made a tag (round_mode.gd:56-57, 210-219).

Ties: a tied FFA match or level Teams series plays one sudden-death round (`sudden_death`, clock =
`SUDDEN_DEATH_TIME` = 0.6 of `round_time`, round_mode.gd:54, 358); a FFA clock-out with 2+ winners runs the
game's own overtime phase (`overtime_begin`) or the generic `overtime_pick` tie-break (round_mode.gd:486-499).

Neither base class defines a single `@rpc`, signal, or file I/O. All networking goes through `scripts/game.gd`
(reliable announcements, an unreliable-ordered HUD dictionary at 5 Hz, snapshots at 30 Hz). That makes the
port surface small: the round machine is pure server-side logic plus a HUD dictionary.

## Files

| File | Role |
|------|------|
| `scripts/modes/mode.gd` (844 lines) | Root base for all modes (`extends Node3D`, mode.gd:1). Server/client split comment (mode.gd:2-3). Mode config vars (title, kill_y, camera, spawn_center, teams, scoring dicts, mode.gd:18-60), lifecycle hooks (mode.gd:75-93), player/prop event hooks (mode.gd:140-202), helpers: `respawn` (mode.gd:207-215), walls (mode.gd:227-273), awards (mode.gd:354-390), match pay/MVP (mode.gd:401-482), results-card hooks (mode.gd:498-525), teams (mode.gd:615-656), voice (mode.gd:567-612), pies (mode.gd:659-687), lab runner (mode.gd:690-729), unstuck (mode.gd:732-798), world buttons (mode.gd:801-844). |
| `scripts/modes/round_mode.gd` (728 lines) | The round machine (`extends` mode.gd via script path, round_mode.gd:1). Constants (round_mode.gd:51-58), state (round_mode.gd:63-93), game hooks (round_mode.gd:117-196), round API (`end_round`, `add_points`, `credit_helper`, roster queries, round_mode.gd:199-298), the machine itself (`server_start`, `_next_round`, `server_tick`, timeout/overtime/sudden-death, round_mode.gd:301-594), results/HUD (round_mode.gd:597-675), smoke-test bots (round_mode.gd:678-713), unstuck override (round_mode.gd:716-728). |
| `scripts/modes/round_lab.gd` | The round-machine labs (`round_*`, `knock_immune`), a `RefCounted` driven from `round_mode.server_tick` (round_lab.gd:1-14). Starts itself from `_next_round` (round_mode.gd:331-333). |
| `scripts/modes/round_settings_lab.gd` | The `<id>_settings` labs: proves each non-default pre-match settings row changes the game (round_settings_lab.gd:1-11). Starts from `server_tick` (round_mode.gd:444-447). |
| `scripts/game.gd` | The driver: instantiates the mode (`_c_load_mode`, game.gd:213-235), calls `server_start` (game.gd:203), ticks `server_tick` (game.gd:379), broadcasts the HUD dict (game.gd:397-422), ends the match (`finish_match`, game.gd:427-438), owns every RPC the round machine indirectly uses. |
| `scripts/prematch.gd` | Pre-match screen. Saves/restores `round_mode.it_turns` around practice so practice IT turns don't count (prematch.gd:45, 92, 709, 802, 851, 876). Sets `practicing` (mode.gd:56). |
| `scripts/entities/player.gd` | Owns the `frozen` and `benched` flags the round machine sets on player bodies (player.gd:139-144); `frozen` zeroes input server-side (player.gd:342-345), `benched` slaps don't knock (player.gd:2004). Clients just see a puppet following snapshots (player.gd:3). |
| `scripts/net.gd` | `Net` autoload: `players` roster (net.gd:27, filled at net.gd:294), `lab` scenario name (net.gd:39), `short_rounds` debug flag (net.gd:37), award point values `POINTS` (net.gd:509), `record_round` (net.gd:512). |
| `scripts/spectator.gd` | `drive_net_bots` drives `--bot` clients with the mode's `bot_input()` (spectator.gd:224-234). |
| `scripts/results.gd` | The results card reads the mode's hooks: `results_format` (results.gd:21), `results_rank` (results.gd:54), `results_unit` (results.gd:94), `team_score` (results.gd:107), `team_name` (results.gd:116), `awarded`/`award_detail` (results.gd:45, 75-84). |
| `scripts/records.gd` | Reads `mode.records_stats()` (records.gd:191, 248-251) and skips practice matches (`mode.practicing`, records.gd:248). |
| `scripts/prematch_settings.gd` | The settings schema: `rounds` row (prematch_settings.gd:44), `it` row (prematch_settings.gd:48), `level` row (prematch_settings.gd:40). Read via `mode.setting()` (mode.gd:107-111). |
| `scripts/procgen/level_seed.gd` | `LevelSeed.pick` / `LevelSeed.forced` used by `level_seed_for` (level_seed.gd:43, 79; called at round_mode.gd:411-418). |
| `scripts/wallet.gd` | `Wallet.length_pay` / `Wallet.mvp_pay` used by `match_pay` (wallet.gd:123, 128; called at mode.gd:451, 476). |
| `tools/check_game.sh` | The add-on gate: runs the smoke lab and every `META.labs` entry headless (check_game.sh:43-64). |
| `lab.sh` | Maps each `round_*` lab to a real game: lawn_chairs, bucket_brigade, grandmas_nap, driveway_avalanche (lab.sh:75-78). |

## Public API

### Signals

None. Neither mode.gd nor round_mode.gd declares a signal; everything is direct calls plus game.gd's RPCs.
(`round_lab.gd:16` declares `signal ticked`, but that belongs to the lab, not the mode.)

### Called by game.gd (the lifecycle)

| API | Where | What it does |
|-----|-------|--------------|
| `build_static()` | mode.gd:75-76; called game.gd:227 | Build the static level. Runs on **every peer** right after the mode node is created; must be deterministic (mode.gd:2-3). |
| `server_start()` | mode.gd:79-80, round_mode.gd:307-312; called game.gd:203 | Server only. round_mode: clamps `round_time` to 12 s under `Net.short_rounds` (round_mode.gd:308-309), spawns 3 smoke bots if `--lab=smoke` (round_mode.gd:310-311), then `_next_round()` (round_mode.gd:312). Note: this runs **before** game.gd spawns the player bodies (game.gd:203-205), so round 1's `setup_round` sees no players; they spawn at `spawn_point` (game.gd:308) and join the roster at GO (round_mode.gd:453-456). |
| `server_tick(dt)` | mode.gd:83-85, round_mode.gd:440-483; called game.gd:379 | Server only, every physics tick while `_state == "play"`. mode.gd's default just counts `time_left` down (mode.gd:84-85). round_mode's version drives bots, labs, the phase machine and `_bench_tick` (round_mode.gd:440-483). |
| `is_over()` | mode.gd:88-89, round_mode.gd:558-559; called game.gd:386-387 | True ends the match (`finish_match`). mode.gd: `time_left == 0.0`. round_mode: `phase == "done"`. |
| `hud()` | mode.gd:132-133, round_mode.gd:637-656; called game.gd:400 | Returns the HUD dictionary (see Data formats). Called every `HUD_INTERVAL` = 0.2 s (game.gd:48, 397-422) and broadcast to clients via `_c_hud` (game.gd:422). game.gd may add `prematch`/`practice`/`endvote` keys (game.gd:400-419). |
| `results_text()` | mode.gd:92-93, round_mode.gd:597-616; called game.gd:430 | The end-of-match text (winner line, ranking, `extra_results()`). round_mode also records the `"%s winner"` award for every winner here (round_mode.gd:608). |
| `match_pay()` | mode.gd:446-482; called game.gd:431 | Length pay + MVP rows ("pay:N" awards) and the results lines for them. Uses `play_time`, `awarded`, `mvp_score`/`mvp_tiebreak` (mode.gd:413-425), `Net.Wallet.length_pay`/`mvp_pay` (mode.gd:451, 476). |
| `count_play_time(dt)` | mode.gd:406-408; called game.gd:381 | Accumulates `play_time[pid]` every tick. |
| `wb_pre(dt, playing)` / `wb_post()` | mode.gd:826-839, 842-844; called game.gd:368, 380 | World-buttons filter/tick around the mode tick; also hosts the `wbtn_*`/`pad_*` labs (mode.gd:827-834). |
| `spawn_point(pid, idx)` | mode.gd:136-137; called game.gd:308 | Default spawn position (a 4-wide grid around `spawn_center`). Also the default `round_spawn` (round_mode.gd:181-182). |
| `spawn_data(pid)` | mode.gd:201-202, round_mode.gd:303-304; called game.gd:307, 321 | Extra spawn data merged into the player spawn dict. round_mode returns `team_spawn_data(pid)` for Teams (`{"team": t, "hat": color}`, mode.gd:646-648), `{}` otherwise. |
| `on_player_spawned(p)` | mode.gd:140-141; called game.gd:309, 323 | A player body just spawned (server). |
| `on_player_left(pid)` | mode.gd:146-147, round_mode.gd:317-327; called game.gd:350 | A player left (body already gone). round_mode erases the pid from `round_points`, `round_wins`, `_round_ids`, `_benched`, `_helper_tags`, `_sd_tied`, `_ot_tied`, `_last_winners`, then calls the game's optional `recompute_target()` if it has one (round_mode.gd:326-327). `_its` keeps them on purpose (round_mode.gd:315-316). |
| `on_player_fell(p)` | mode.gd:150-151; called game.gd:603 | Player fell below `kill_y` (game.gd:602). Default: `respawn(p)`. |
| `on_prop_fell(prop)` | mode.gd:154-155; called game.gd:607 | Prop fell below `kill_y - 10` (game.gd:606). Default: despawn. |
| `bot_input(pid, t)` | round_mode.gd:194-196; called spectator.gd:233, round_mode.gd:699-700 | What a test bot presses: `{"m": Vector2, "b": int}`. Default: wander + periodic jump/grab/slap (round_mode.gd:195-196). `--bot` clients are driven with it (spectator.gd:224-234); the smoke lab drives the bots and the host with it (round_mode.gd:698-700). |
| `records_stats()` | mode.gd:488-489; called records.gd:191, 251 | Optional per-match best stats for the records screen; `{}` = generic records only. |
| `awarded` | mode.gd:354; read game.gd:434 | `[[peer, title, kind], ...]` — every award handed out; `Net.record_round` turns it into party points (net.gd:509-528). |
| `team_plan` | mode.gd:619; set game.gd:198 | The server's team plan `{peer: 0/1}` (scripts/teams.gd); `team_of()` follows it (mode.gd:623-631). |
| `kill_y` | mode.gd:21; read game.gd:602, 606 | Fall-death height. |
| `title` | mode.gd:19; read game.gd:207, 403, results.gd:93 | The mode's display name. round_mode fills it from `META.name` in `_init` (round_mode.gd:106-108) and again on `NOTIFICATION_PARENTED` as a safety net for games whose `_init` skipped `super()` (round_mode.gd:110-115). |
| `practicing` | mode.gd:56; read round_mode.gd:473, records.gd:248 | Set by prematch.gd for the practice warm-up; round_mode restarts at round 1 instead of ending (round_mode.gd:472-474). |
| `time_left` | mode.gd:33; read game.gd:191-192 | Generic mode clock. game.gd clamps it to 15 s under `Net.short_rounds`. round_mode does **not** use it (it uses `round_left`), so the clamp never fires for round games. |
| `cam_focus`, `cam_offset` | mode.gd:31, 22; read game.gd:235 | Camera start position on mode load. |
| `teams` | mode.gd:55; read game.gd:188, results.gd:31-32 | `peer -> 0/1`. Remembered for team mixing when the mode is replaced (game.gd:187-188). |
| `play_time` | mode.gd:401; read results.gd:42, 74 | `peer -> seconds played` (used for pay and the card). |
| `results_format`, `results_rank`, `results_unit`, `team_score`, `team_name`, `award_detail`, `is_bot_id`, `pname_of`, `TEAM_COLORS`, `TEAM_NAMES` | mode.gd:498, 501-510, 642-643, 355, 338-343, 283-287, 71-72; read results.gd:21, 54, 94, 107, 116, 84, 71, 61, 65, 111 | The results-card hook set (round_mode overrides `results_rank`/`results_unit`/`team_score`, round_mode.gd:625-634). |
| `unstuck_point(p)`, `unstuck_allowed(p)`, `unstuck(p, at)`, `debug_summary(p)` | mode.gd:739-759; round_mode.gd:718-728 | UNSTUCK (pause menu) + bug reports, driven by scripts/bugs.gd. round_mode's `unstuck_point` returns a `round_spawn` candidate on solid floor (round_mode.gd:718-723); `debug_summary` prints round/phase/points/IT (round_mode.gd:726-728). |
| `voice_fx(pid)` | mode.gd:573-577; round_mode.gd:295-298 | Polled by the server 5x/s (mode.gd:571-572): what a player sounds like. round_mode adds "ghost" for players out of the round while it runs (round_mode.gd:294-298). |
| `setting(id)` | mode.gd:107-111 | A pre-match setting's value: the group's settled value on the server (schema default when there was no screen), the schema default on a client (mode.gd:104-106). Used by `round_count` (round_mode.gd:399), `_it_order` (round_mode.gd:388), `level_seed_for` (round_mode.gd:413). |
| `is_away(pid)` | mode.gd:116-117 | True if the player wasn't READY at match start (prematch.gd). round_mode's IT pick puts AWAY people last (round_mode.gd:393-394). |
| `practice_time()` | mode.gd:100-101 | Practice warm-up cap (default 300 s). |
| `level_key()`, `flyover_path()` | mode.gd:122-123, 128-129 | Practice level replay key; pre-game fly-over waypoints. |
| `home_dir(team, from)` | mode.gd:637-638 | Client-side team identity: camera direction for the YOU ARE banner. |
| `everyone()` | mode.gd:513-517, round_mode.gd:257-262 | mode.gd: peer ids of all live player bodies. round_mode: minus the benched (see State). The machine itself uses `super.everyone()` to build rosters (round_mode.gd:342, 455). |
| `net_zones`, `net_zone(n)`, `peer_zone(pid)` | mode.gd:60-68; read game.gd:723, 737, 767 | Snapshot interest areas; off by default (everything to everyone). |
| `lab_run(tl)`, `lab_tick(dt)`, `lab_report()` | mode.gd:700-729 | Scripted host-player lab runner: feeds `game.inputs[1]` from a timeline, prints `LAB <name> {json}` and quits (mode.gd:721-729). |

### Called by games (the round-mode API)

| API | Where | What it does |
|-----|-------|--------------|
| `end_round(winners: Array)` | round_mode.gd:202-223 | Ends the round. Only works in `phase == "play"` (round_mode.gd:203-204); filters winners to live + in-round players (round_mode.gd:205); scores: +1 round win each, `IT_WIN_POINTS` for an IT winner in 1 vs All, `HELPER_POINTS` to helpers with tags if the IT won (round_mode.gd:210-219), `team_wins` for Teams (round_mode.gd:218-219); announces the result text (round_mode.gd:221); sets `phase = "post"`, `_phase_t = POST` (round_mode.gd:222-223). Empty array = draw/nobody. |
| `add_points(pid, n)` | round_mode.gd:226-228 | Adds to `round_points[pid]` (this round) and `match_points[pid]` (whole match, the MVP tie-break, round_mode.gd:231-236). |
| `credit_helper(pid)` | round_mode.gd:241-242 | 1 vs All: a crowd member working for the IT made a tag this round; scores if the IT wins (round_mode.gd:214-217). |
| `in_round(pid)` | round_mode.gd:246-247 | Is this player playing this round (not a mid-round joiner, not sitting out sudden death). |
| `everyone()` / `alive_ids()` / `crowd_ids()` | round_mode.gd:257-262, 290-291, 282-287 | In-round players / all in-round players (round games have no alive set by default) / everyone minus the ITs. Use these, not `players()`, for anything that counts players (round_mode.gd:46-49). |
| `benched_ids()` | round_mode.gd:266-267 | Players sitting this round out. |
| `it_ids()` / `is_it(pid)` | round_mode.gd:274-279 | Who's IT this round. |
| `match_winners()` | round_mode.gd:580-594 | Match winners: Teams by `team_wins`, FFA/1vAll by top `round_wins` (connected players only); nobody-won cases share among `_sd_tied` (round_mode.gd:586-588). |
| `round_count()` / `wins_needed()` | round_mode.gd:398-405 | Rounds this match (the ROUNDS setting where the game declares the row, else `ROUNDS` = 3); majority to win early (`round_count()/2 + 1`, integer division). |
| `level_seed_for(prefix, opts)` | round_mode.gd:411-418 | Procgen seed: typed seed or CLASSIC wins; GENERATED falls through to `LevelSeed.pick` (round_mode.gd:408-410). |
| `format()` | round_mode.gd:102-104 | `META.type`: "Free-for-all" (default) / "Teams" / "1 vs All". |
| `respawn(p, where)` | mode.gd:207-215 | Teleport: leaves vehicle, resets transform/velocities, `reset_physics_interpolation()` so clients don't slide (mode.gd:212). |
| `wall_in(lo, hi, ...)`, `wall_in_level(margin, floor)`, `level_box()` | mode.gd:227-244, 248-250, 255-273 | Invisible hard walls (player-only barrier layer, or solid), and the AABB of everything built so far. |
| `award(lines, d, fmt, kind)`, `note(pid, title, kind)`, `note_all(pids, title)` | mode.gd:359-380, 383-384, 388-390 | Awards: append a results line for the top human of `d`, record `[peer, title, kind]` in `awarded` (kinds: "win" 3 pts, "fame" 1, "shame" 0, "pay:N"; net.gd:509). |
| `bump(d, pid, n)` / `top_of(d)` | mode.gd:329-332, 316-325 | Insertion-ordered stat update and "best human" lookup (ties = reached first; bots never take titles). |
| `players()` | mode.gd:290-295 | Live player bodies (server). |
| `team_of(pid)` / `team_ids(t)` / `team_players(t)` / `team_spawn_data(pid)` | mode.gd:623-631, 520-525, 651-656, 646-648 | Team assignment (follows `team_plan`, balances newcomers), team member lists, spawn data. |
| `voice_effect` / `clear_voice_effect` / `voice_level` / `voice_range_boost` / `echo_zone` | mode.gd:581-608 | Voice effects via the server's Voice node (mode.gd:611-612). |
| `furniture(pname, d, pos, yaw)` / `give_vehicle(p, kind, pos, yaw)` | mode.gd:347-349, 561-564 | Prop/vehicle spawn helpers. |
| `stock_pies(at, n, spread)` / `count_pie_hit(prop, body)` | mode.gd:666-678, 681-687 | Heckler pie pile + hit counting. |
| `safe_spot(p, cands)` / `standing_spot(p, c)` | mode.gd:764-769, 774-798 | First candidate with solid floor under it and room for a body (ray + capsule shape query). |
| `buttons` (lazy `WorldButtons`), `button_hover(pid)` | mode.gd:813-823 | Aim-and-click world buttons; game.gd runs `wb_pre`/`wb_post` around the tick (game.gd:368, 380). |

### Hooks a game overrides (round_mode.gd:6-26, 117-196)

| Hook | Default | When called |
|------|---------|-------------|
| `setup_round(n)` | no-op (round_mode.gd:119-120) | Each round start, after everyone was respawned (rounds 2+) or before players exist (round 1) (round_mode.gd:353-357). |
| `round_tick(dt)` | no-op (round_mode.gd:123-124) | Every tick during `phase == "play"` unless `lab_quiet` (round_mode.gd:462-463). The game; call `end_round` when decided. |
| `timeout_winners()` | highest `round_points`; 1 vs All: the crowd; Teams: higher team total (round_mode.gd:127-144) | When the clock hits 0 (round_mode.gd:488). |
| `overtime_begin(tied)` | false (round_mode.gd:148-149) | FFA clock-out with 2+ winners: true = the game runs its own sudden-death phase (round_mode.gd:494-497). |
| `overtime_pick(tied)` | the tied player closest to `overtime_center()` (round_mode.gd:153-165) | Generic tie-break (round_mode.gd:499, 508-509). |
| `overtime_center()` | `spawn_center` (round_mode.gd:168-169) | — |
| `round_spawn(pid, i)` | `spawn_point(pid, i)` (round_mode.gd:181-182) | Where each player starts each round (round_mode.gd:355); also unstuck candidates (round_mode.gd:722). |
| `round_lines()` | `[]` (round_mode.gd:185-186) | Extra HUD lines (round_mode.gd:649). |
| `round_banner()` | `"ROUND %d"` (round_mode.gd:190-191) | The announcement as a round starts (round_mode.gd:365). |
| `freeze_in_countdown(pid)` | `countdown_freeze` (true) (round_mode.gd:177-178) | Whether this player is frozen during the countdown (round_mode.gd:426); hide-and-seek games return `is_it(pid)` (round_mode.gd:25-26). |
| `bench_spot(p)` | null = stays put (round_mode.gd:173-174) | Where a benched player waits (round_mode.gd:435-437). |
| `practice_reset()` | no-op (round_mode.gd:576-577) | Practice restart: reset match-long game state (round_mode.gd:572). |
| `extra_results()` | `[]` (round_mode.gd:620-621) | Extra results-screen lines (round_mode.gd:612-615). |
| `recompute_target()` | (optional, duck-typed) | Called after a player left (round_mode.gd:326-327); resize targets sized for the old head count. |
| `bot_input(pid, t)` | random-ish wander (round_mode.gd:194-196) | Test bots. |

## State

The mode node exists on **every peer** (created in `_c_load_mode`, game.gd:223-226; `build_static` runs on
each, game.gd:227), but all round-machine state advances **only on the server**: `server_tick` is called only
when `is_server` (game.gd:366-379). Clients never read these variables; they see the effects through
`_c_hud` (the HUD dict), `_c_announce`, entity spawn/despawn and snapshots. In a Unity port the equivalent is
one authoritative `RoundMode` component on the server; clients get a HUD payload + entities.

### round_mode.gd — server-side state

| Variable | Line | Type | Notes |
|----------|------|------|-------|
| `round_time` | 63 | float | Seconds per round; default 60.0, games set their own in `_init` (e.g. floor_is_lava/game.gd:298, lawn_chairs/game.gd:163). Clamped to 12 s under `Net.short_rounds` (round_mode.gd:308-309). |
| `round_n` | 65 | int | Current round, 1.. (sudden death adds one more; round_mode.gd:334). |
| `round_left` | 66 | float | Clock; `round_time * SUDDEN_DEATH_TIME` for sudden death (round_mode.gd:358). |
| `round_wins` | 67 | Dictionary | `peer -> rounds won` (points in 1 vs All, round_mode.gd:213). |
| `team_wins` | 68 | Array | `[RED, BLUE]` (Teams). |
| `round_points` | 69 | Dictionary | `peer -> points this round`; cleared every round (round_mode.gd:335); `timeout_winners` uses it. |
| `phase` | 70 | String | `"countdown"` → `"play"` → `"post"` → (`"done"` or next round). |
| `_phase_t` | 71 | float | Countdown/post timer (`COUNTDOWN` = 3.0 s, `POST` = 3.0 s, round_mode.gd:52-53). |
| `_last_winners` | 72 | Array | Winners of the round that just ended. |
| `_its`, `_was_it` | 73-74 | Array | 1 vs All: ITs this round / ever this match. |
| `sudden_death` | 78 | bool | This round is the tie-break round. |
| `overtime`, `overtime_t` | 79-80 | bool/float | The game's own overtime phase is running. |
| `_sd_played`, `_sd_tied` | 81-82 | bool/Array | Sudden death already played / who plays it (FFA). |
| `_ot_tied` | 83 | Array | Overtime: the tied players. |
| `_round_ids`, `_roster_built` | 84-85 | Dictionary/bool | Who's playing this round; roster built flag. |
| `_benched` | 86 | Dictionary | `peer -> true`: sitting this round out. |
| `_helper_tags` | 87 | Dictionary | 1 vs All: `peer -> tags made as a helper this round`. |
| `match_points` | 232 | Dictionary | `peer -> points over the whole match` (MVP tie-break, round_mode.gd:235-236). |
| `countdown_freeze`, `tie_round`, `quiet_go` | 76-77, 64 | bool | Game-tunable knobs (set in the game's `_init`, e.g. floor_is_lava/game.gd:304-305). |
| `it_turns` | 61 | **static** Dictionary | 1 vs All: rounds each player has been IT **this session, all games** — keyed by player *name* (or `"#pid"` if absent) so a rejoin keeps it (round_mode.gd:60-61, 368-369). Survives mode reloads; prematch.gd saves/restores it around practice (prematch.gd:709, 802). |
| `awarded`, `award_detail` | mode.gd:354-355 | Array/Dictionary | Awards handed out this match (see Data formats). |
| `play_time`, `scores`, `lives`, `teams`, `damage_by`, `credit_by` | mode.gd:401, 36-37, 55, 34-35 | Dictionaries | Shared scoring/pay state; `teams` is remembered across modes (game.gd:187-188). |
| `_bots`, `_smoke`, `_bot_t` | 75, 682, 681 | Array/Dictionary/float | Smoke-test only (see Labs). |
| `lab_quiet`, `_rlab`, `_setlab`, `_lab_tw`, `_lab_joiners` | 91-93, 89-90 | various | Labs only: `lab_quiet` suppresses `round_tick` (round_mode.gd:462); `_lab_tw` overrides `timeout_winners` (round_mode.gd:488). |

### Client side

Nothing in the two files is client state. The client's mode node holds the same variables but they never
change (no `server_tick` on clients). What clients get:

- The HUD dictionary via `_c_hud` every 0.2 s (game.gd:48, 422, 1177-1180) — includes the round line,
  scores, IT names, the countdown center text and the timer (round_mode.gd:637-656).
- Big announcements via `_c_announce` (game.gd:1126-1129): round banners, "SUDDEN DEATH", "GO!",
  "OVERTIME", round results (round_mode.gd:221, 363, 365, 458, 497).
- Entity spawns/despawns (`_c_spawn`/`_c_despawn`, game.gd:250-253, 289-298) and 30 Hz snapshots
  (`_c_snap`, game.gd:781-799). A respawn (> 8 m jump, game.gd:778, 789-792) is applied instantly, not
  slid.
- `frozen`/`benched` are server-only flags on player bodies (player.gd:139-144): `frozen` zeroes the
  player's input server-side (player.gd:342-345) so the puppet simply doesn't move in snapshots
  (player.gd:3); `benched` slaps don't knock (player.gd:2004).

## Flow

Step by step, server side (all line refs round_mode.gd unless noted):

1. **Load.** Vote picks a game → `game.request_mode` → `server_load_mode` (game.gd:181-210): pre-match
   opens, teams planned (game.gd:198), `_c_load_mode` broadcast + run locally (game.gd:189-190): the old
   mode is freed, a new mode node is created, named `"Mode_<id>"` so stale RPCs can't land on it
   (game.gd:223-224), added under `world` (game.gd:226), `build_static()` runs on every peer (game.gd:227).
2. **Start.** `mode.server_start()` (game.gd:203) → round_mode: `Net.short_rounds` clamp (308-309), smoke
   bots if `--lab=smoke` (310-311), `_next_round()` (312). Then game.gd spawns every player body in team
   order at `spawn_point` (game.gd:204-205, 301-309). Round 1's `setup_round(1)` therefore ran *before*
   players existed (357); they join the roster at GO (453-456).
3. **`_next_round()`** (330-365): start the round labs if this is a `round_*`/`knock_immune` lab
   (331-333); `round_n += 1` (334); clear `round_points`, `_helper_tags`, `_last_winners`, `overtime`
   (335-338); build the roster `_round_ids` from `super.everyone()` — sudden-death FFA: only `_sd_tied`
   (340-344); un-bench everyone (345-350); 1 vs All (not sudden death): `_pick_its()` (351-352, 374-381:
   fewest session turns first, random among equals, AWAY people last, 2 ITs from 8 players); respawn every
   player at `round_spawn(pid, i) + UP*0.5` (353-356); `setup_round(round_n)` (357); `round_left =
   round_time * (SUDDEN_DEATH_TIME if sudden_death else 1.0)` (358); `phase = "countdown"`,
   `_phase_t = COUNTDOWN` (359-360); `_bench_tick()` (361); announce "SUDDEN DEATH ..." or the banner +
   "IT: ..." (362-365).
4. **Tick** (`server_tick`, 440-483): drive bots (441), tick labs (442-447), `_phase_t -= dt` (448), then
   the phase machine (449-482):
   - **countdown**: at 0 → `phase = "play"`; whoever joined during the countdown joins the roster
     (453-456); announce "GO!" unless `quiet_go` (457-458). Players are frozen the whole countdown
     (`_bench_tick`, 422-437: `p.frozen = fz and freeze_in_countdown(pid)`).
   - **play**: `round_left -= dt` unless overtime (460-461); `round_tick(dt)` unless `lab_quiet`
     (462-463); if the game didn't end the round: overtime tick (465-466) or `_timeout()` at 0
     (467-469).
   - **post**: at 0 → match decided? (472): practice → `_practice_again()` (473-474, 564-573: reset
     `round_n`, wins, points, sudden death, call `practice_reset()`, `_next_round()`); tie that should be
     played off → `_start_sudden_death()` (475-476, 531-537); else `phase = "done"` (477-480). Not
     decided → `_next_round()` (481-482).
   - `_bench_tick()` every tick (483): bench mid-round joiners (`p.eliminated`/`p.benched` = true, move to
     `bench_spot(p)`, 431-437), un-bench when they're in the round (427-430).
5. **Round end** (`end_round`, 202-223): as described in the API table — score, announce
   `_round_result_text()` (659-668), `phase = "post"`, `_phase_t = POST`.
6. **Timeout** (`_timeout`, 487-499): `timeout_winners()` (or the lab's `_lab_tw`), filter to live +
   in-round; non-FFA or fewer than 2 winners → `end_round(w)`; else FFA tie: `overtime_begin(w)` true →
   `overtime = true`, announce "OVERTIME" (494-497), and `_overtime_tick` (502-509) runs the game's phase
   until one of `tied` is left (`alive_ids()`), or `OVERTIME_MAX` = 20 s passes → `overtime_pick`;
   false → `end_round(overtime_pick(w))` (499).
7. **Match decided** (`_match_decided`, 548-555): `round_n >= round_count()`, or (FFA/Teams) someone has
   `wins_needed()` = `round_count()/2 + 1` wins; 1 vs All never ends early (551-552).
8. **Tie-break** (`_wants_tie_round`, 513-520): FFA with 2+ tied for first, or a level Teams series with
   no winner and both teams present → `_start_sudden_death()` (531-537): `sudden_death = true`,
   `_sd_tied` = the tied players (FFA), `_next_round()` — one extra round at 60% clock, only the tied
   players play, everyone else benched. Still tied → FFA shares (`match_winners`, 586-588), Teams draws.
   `tie_round = false` turns it off (514).
9. **Finish.** `is_over()` → game.gd `finish_match()` (game.gd:386-387, 427-438): `results_text()` +
   `match_pay()`, `Net.record_round(mode.awarded)`, build the results card, `Records.record_match`,
   `show_card` (broadcast `_c_card`, game.gd:1161-1174).
10. **Player left** (game.gd:343-350 → `on_player_left`, 317-327): purge the pid from every id list, then
    the game's `recompute_target()` if it has one.

## Networking

**Neither base class defines any `@rpc`.** The round machine touches the network only through game.gd's
APIs. What it uses, and the RPCs behind them (all in `scripts/game.gd`):

| RPC | Direction | Reliability | Payload | Used by the round machine for |
|-----|-----------|-------------|---------|-------------------------------|
| `_c_load_mode(id: String)` | server → all clients | authority, call_remote, **reliable** (game.gd:213-214) | mode id | Instantiating the mode on clients (game.gd:189-190, 213-235). |
| `_c_spawn(id: int, kind: String, xf: Transform3D, data: Dictionary)` | server → all clients | **reliable** (game.gd:250-251) | entity id, kind ("player"/"prop"/"vehicle"), transform, data dict | Smoke bots (round_mode.gd:690); everything a game spawns. |
| `_c_despawn(id: int)` | server → all clients | **reliable** (game.gd:289-290) | entity id | Prop despawn (`on_prop_fell`, mode.gd:154-155). |
| `_c_announce(text: String, big: bool)` | server → all clients | **reliable** (game.gd:1126-1129) | text, big flag | Round banners + IT (round_mode.gd:365), "SUDDEN DEATH" (363), "GO!" (458), "OVERTIME" (497), round results (221). |
| `_c_hud(h: Dictionary)` | server → all clients | authority, call_remote, **unreliable_ordered, multiplier 1** (game.gd:1177-1178) | the `hud()` dict (below) | The whole round display: round line, scores, IT, countdown center, timer. Sent every 0.2 s (game.gd:48, 397-422); latest wins, drops are fine. |
| `_c_snap(ids: PackedInt32Array, f: PackedFloat32Array, fl: PackedInt32Array)` | server → clients (optionally zone-filtered) | **unreliable_ordered, 1** (game.gd:781-782) | packed entity ids, 7 floats each (pos + quaternion), flags | 30 Hz body sync (game.gd:47, 393-396, 718-756). Respawns (round resets, `respawn`, unstuck) arrive as > 8 m jumps and are applied instantly (game.gd:778, 789-792). |
| `_c_results(text: String)` | server → all clients | **reliable** (game.gd:1154-1157) | results text | End-of-match text. |
| `_c_card(d: Dictionary)` | server → all clients | **reliable** (game.gd:1171-1174) | results card dict | The results card built from `results_text`/`match_pay`/hooks (game.gd:436-438). |
| `_s_input` / `_s_input_ex(...)` | clients → server | any_peer, call_remote, **unreliable_ordered, 1** (game.gd:690-691, 697-698) | move, stick, aim, buttons, camera origin, press counters | Player input; bots write `game.inputs[pid]` directly (round_mode.gd:699-700; spectator.gd:233-234). |
| `ask_end_match()` | clients → server | any_peer, **reliable** (game.gd:451-452) | none | "Back to the yard" vote; ends the match without results. |

Late joiners get the mode + every existing entity via `rpc_id` catch-up (game.gd:327-335).

## Data formats

**Saved files:** none. Neither class does file I/O. (Settings persistence, records and wallets live in
`prematch.gd`/`records.gd`/`wallet.gd` — outside this system.)

**Dictionaries sent over the network / between systems:**

- **HUD dict** (`hud()`, round_mode.gd:637-656; base mode.gd:132-133) — sent via `_c_hud`:
  - `"title"`: String — the mode name.
  - `"timer"`: float — `round_left` during play, `-1.0` otherwise (hidden; round_mode.gd:656).
  - `"lines"`: Array[String] — `"ROUND n of N"` (or `"SUDDEN DEATH"`), `"RED x   BLUE y"` (Teams) or
    `"Rounds: name n  ..."` / `"Points: ..."` (1 vs All), `"IT: ..."`, plus `round_lines()` (638-649).
  - `"center"`: String — countdown: `"ROUND n  ·  3"`-style with the ceiling of `_phase_t`; `"OVERTIME"`;
    empty in play/post (650-655).
  - game.gd may add: `"prematch"`, `"practice"`, `"practice_ok"`, `"endvote"`, `"bars"`, `"map_def"`
    (game.gd:400-419).
- **`awarded`** (mode.gd:354, 383-384) — `Array` of `[peer: int, title: String, kind: String]`; kinds:
  `"win"` (3 pts), `"fame"` (1), `"shame"` (0), `"pay:N"` (N Smuckbucks) — values in `Net.POINTS`
  (net.gd:509); consumed by `Net.record_round` (net.gd:512-528, called game.gd:434) and the results card
  (results.gd:45, 75-84).
- **`award_detail`** (mode.gd:355, 379) — `{"peer|Title": String}` hover text for the card (results.gd:84).
- **`match_pay()`** (mode.gd:446-482) — returns `Array[String]` of results lines ("MVP: name (+N
  Smuckbucks)"); appends `"pay:N"` awards.
- **`results_text()`** (round_mode.gd:597-616) — String: winner line, ranking (`ranking()`, mode.gd:535-541),
  `extra_results()`.
- **`results_rank()`** (round_mode.gd:625-626) — `Dictionary {peer: int}` (rounds won / points).
- **`team_score()`** (round_mode.gd:633-634) — `Array [int, int]` = `[RED, BLUE]`, `[]` for non-Teams.
- **Player spawn dict** (game.gd:306-308) — `{"peer": int, "name": String, "color": Color, "look": String,
  "outfit": Dictionary}` merged with `spawn_data` (Teams adds `{"team": int, "hat": Color}`, mode.gd:646-648).
- **Bot input / `game.inputs[pid]`** — `{"m": Vector2, "b": int}` from `bot_input` (round_mode.gd:194-196);
  the full input dict format (m, r, a, b, o, pc, gd, td) is documented at game.gd:610-614, 694, 701-702.
  Button bits: 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32 brake, 64 rotate, 128 reload, 256 crouch
  (game.gd:612-613).
- **`META`** — a `const` Dictionary on each game script, read via `get_script().get_script_constant_map()`
  (round_mode.gd:96-99): `"name"`, `"type"` (the format, round_mode.gd:102-104), `"id"`, `"settings"`
  (pre-match rows to opt into, round_mode.gd:33-39), `"labs"` (check_game.sh:56).
- **`it_turns`** (round_mode.gd:60-61, 368-369) — `{name_or_#pid: int}`, static, session-wide.
- **`records_stats()`** (mode.gd:485-489) — `{stat_id: {"label", "fmt", "low", "by": {peer: value}, ...}}`
  (records.gd:191, 251).
- **Smoke dict** (round_mode.gd:682, 208-209, 702-707) — `{"rounds": int, "round_winners": Array,
  "winners": int, "t": float, "results_chars": int, "FAIL": String}` — printed as one `LAB smoke {json}` line.

**Tables (constants):**

| Constant | Value | Line |
|----------|-------|------|
| `ROUNDS` | 3 | round_mode.gd:51 |
| `COUNTDOWN` | 3.0 s | round_mode.gd:52 |
| `POST` | 3.0 s | round_mode.gd:53 |
| `SUDDEN_DEATH_TIME` | 0.6 (share of `round_time`) | round_mode.gd:54 |
| `OVERTIME_MAX` | 20.0 s | round_mode.gd:55 |
| `IT_WIN_POINTS` | 2 | round_mode.gd:56 |
| `HELPER_POINTS` | 1 | round_mode.gd:57 |
| `TWO_ITS_FROM` | 8 players | round_mode.gd:58 |
| `HUD_INTERVAL` | 0.2 s | game.gd:48 |
| `SNAP_INTERVAL` | 1/30 s | game.gd:47 |
| `SNAP_JUMP` | 8.0 m (teleport threshold) | game.gd:778 |
| `TEAM_NAMES` / `TEAM_COLORS` | RED/BLUE, red/blue | mode.gd:71-72 |
| `Net.POINTS` | `{"win": 3, "fame": 1, "shame": 0}` | net.gd:509 |

## Labs that test it

- **smoke** (`--lab=smoke`; tools/check_game.sh:43-53, round_mode.gd:678-713): three bots (peers 900-902)
  join (round_mode.gd:685-691), the bots *and the host* press things via `bot_input` every tick
  (round_mode.gd:698-700), and the whole match must end: it prints `LAB smoke {json}` and quits
  (round_mode.gd:707-709). FFA must end with 1 or 2 winners (round_mode.gd:704-705); a watchdog fails a
  match that never ends within `(round_count+1) * (round_time + COUNTDOWN + POST) + OVERTIME_MAX + 30` s
  (round_mode.gd:710-713). check_game.sh fails the game on any `FAIL` or missing LAB line
  (check_game.sh:47-52).
- **round-machine labs** (`scripts/modes/round_lab.gd:2-14`; started from `_next_round` when
  `Net.lab` begins with `round_` or is `knock_immune`, round_mode.gd:331-333; game mapping lab.sh:75-78):
  the lab switches the game's `round_tick` off (`lab_quiet`, round_lab.gd:31) and calls `end_round` itself:
  - `round_tie` (lawn_chairs): FFA 1-1-0 → sudden-death round for the two tied, 60% clock, others benched;
    its clock runs out on a tie → closest to `overtime_center()` wins (`round_lab.gd:141-167`).
  - `round_share` (lawn_chairs): nobody wins the sudden-death round either → the tied players share
    (`round_lab.gd:152-157`).
  - `round_teams` (bucket_brigade): Teams 1-1 → sudden death with everyone instead of a draw
    (`round_lab.gd:170-184`).
  - `round_leave` (grandmas_nap): a leaver is purged from `round_wins`/`round_points`/winners and
    `recompute_target` runs (`round_lab.gd:187-210`).
  - `round_points` (driveway_avalanche): 2 ITs from 8, IT win = 2 + helper 1, crowd win = 1, session-wide
    IT turns, 1 IT from 7 (`round_lab.gd:213-258`).
  - `round_freeze` (lawn_chairs): `countdown_freeze` — no moving or slapping until GO, then both work
    (`round_lab.gd:261-286`).
  - `round_join` (lawn_chairs): a mid-round joiner is benched (eliminated, not in `everyone()`, slaps
    don't knock) until the next round; a joiner during the countdown plays (`round_lab.gd:289-320`).
  - `knock_immune` (lawn_chairs): player.gd KNOCK_IMMUNE — no stun-lock from repeated slaps
    (`round_lab.gd:323-369`).
- **`<id>_settings` labs** (`scripts/modes/round_settings_lab.gd:1-11`; started from `server_tick` when
  `Net.lab == "<META id>_settings"`, round_mode.gd:444-447): ROUNDS and IT rows are checked in-process
  (`round_settings_lab.gd:95-144`); LEVEL / DIFFICULTY / ROUND TIME rows are checked by reloading the mode
  the way the pre-match does and verifying the rebuilt game (`round_settings_lab.gd:63-92, 147-165`).
  check_game.sh runs every `META.labs` entry (check_game.sh:55-64).
- **results_card_rounds** (`scripts/results_lab.gd:12`): lawn_chairs best-of-3 — places by rounds won,
  ROUNDS pips on the results card.
- **`Net.short_rounds`** (net.gd:37; round_mode.gd:308-309): debug flag clamping rounds to 12 s.
- **practice_lab** (`scripts/practice_lab.gd:20`): practice warm-up — round_mode wins rounds until the
  match starts over at round 1.

## Port risks (Godot-specific behaviour)

1. **Dictionary insertion order.** GDScript Dictionaries keep insertion order, and the code relies on it:
   `bump()` re-inserts to move a peer to the end so `top_of()` breaks ties by "reached first"
   (mode.gd:312-332), and `match_winners`/`_connected_wins`/HUD ranking order follows it
   (round_mode.gd:540-545, 580-594, 641-646). C# `Dictionary<,>` does **not** guarantee order — use an
   ordered structure (e.g. `List` + index, or `OrderedDictionary`) or these tie-breaks and rankings will
   differ.
2. **Static session state.** `static var it_turns` (round_mode.gd:61) survives mode reloads within the
   process and is keyed by player *name* so rejoins keep their history (round_mode.gd:368-369). prematch.gd
   duplicates and restores it around practice (prematch.gd:709, 802). A C# `static` works, but note it is
   per-process: a listen-server host keeps it, dedicated servers must decide the same policy, and it must
   be cleared between sessions/match nights if that's the intent.
3. **No signals, no events.** All state changes are synchronous direct calls (`end_round` → announce →
   phase change, round_mode.gd:202-223). A Unity port doesn't need events, but must preserve call order:
   awards are recorded inside `results_text()` (round_mode.gd:608) and `match_pay()` runs right after
   (game.gd:430-431).
4. **Node lifecycle quirks.** `_notification(NOTIFICATION_PARENTED)` re-applies the title because games
   whose `_init` skipped `super()` showed "MODE" (round_mode.gd:110-115); games also set `title` in their
   own `_init` because `META` isn't visible yet (duck_duck_goose/game.gd:239, lawn_chairs/game.gd:162).
   In Unity this maps to Awake/OnEnable ordering — replicate the "title always ends up right" guarantee.
5. **Reflection / duck typing.** `META` is read via `get_script().get_script_constant_map()`
   (round_mode.gd:96-99); `recompute_target` is found with `has_method`/`call` (round_mode.gd:326-327);
   `game` is an untyped reference (mode.gd:18); labs call private members (`rm._lab_tw`,
   round_lab.gd:159). In C#: interfaces with default implementations (`IRecomputeTarget`), a typed
   `IGame`, and `META` as a static field or attribute.
6. **GDScript string formatting.** `"%d" % [args]`, `"%s WINS  %d - %d" % [...]` (round_mode.gd:191,
   601-607, 638-646, 652, 665-668), `PackedStringArray` joins (round_mode.gd:616, 646, 675),
   `JSON.stringify` for LAB lines (round_mode.gd:707; mode.gd:727). All need direct C# equivalents
   (string interpolation / `JsonSerializer`).
7. **Lambdas and Callables everywhere.** `Array.filter(lambda)` (round_mode.gd:205, 489, 505, 588),
   `sort_custom(lambda)` (round_mode.gd:389, 537; mode.gd:305), lab `Callable` conditions
   (round_lab.gd:81-88). C#: LINQ / `Func<>` / `Comparison<>`.
8. **Physics teleport semantics.** `respawn()` sets `global_transform` directly and calls
   `reset_physics_interpolation()` so the body is drawn at the new place at once (mode.gd:207-215);
   clients detect > 8 m snapshot jumps and snap instead of sliding (game.gd:778, 789-792). Unity:
   `Rigidbody.position/velocity` reset + the equivalent interpolation handling (NetworkTransform or
   custom).
9. **Server-only flags on entities.** `frozen`/`benched` (player.gd:139-144) are set on the server and
   never synced: `frozen` zeroes input server-side (player.gd:342-345) so the client puppet just doesn't
   move (player.gd:3); `benched` slaps don't knock (player.gd:2004). The port must keep these
   server-authoritative — no client-side freeze logic.
10. **`get_tree().quit()` in labs** (round_mode.gd:709, 713; mode.gd:729) and the await/Coroutine-based
    lab harness (`round_lab.gd:74-88, 119-136`). Unity headless tests need an equivalent
    (Application.Quit / a test runner that drives ticks).
11. **Script-path inheritance.** `extends "res://scripts/modes/mode.gd"` (round_mode.gd:1) and
    `preload()` of scripts (round_mode.gd:88, 412, 417; mode.gd:5, 807-809). C#: plain class inheritance
    and direct type references.
12. **Scene-tree coupling.** The mode is a node under `world` (game.gd:226) and entities are added as its
    children (game.gd:265); `level_box()` walks children for `CollisionShape3D`/`StaticBody3D` on
    collision layer 1 (mode.gd:255-273); `standing_spot` uses `PhysicsRayQueryParameters3D` /
    `PhysicsShapeQueryParameters3D` with collision masks (mode.gd:774-798). Unity: scene hierarchy +
    `Physics.Raycast` / `Physics.OverlapCapsuleNonAlloc` with LayerMasks.
13. **RPC channel semantics.** The HUD is `unreliable_ordered` with multiplier 1 (game.gd:1177) — latest
    wins, drops are fine; announcements/spawns/results are reliable (game.gd:213, 250, 289, 1126, 1154,
    1171). Whatever Unity transport is chosen (Netcode for GameObjects, NGO, Mirror, custom), the HUD
    channel must be unordered/unreliable-ish or the 5 Hz HUD will queue stale frames.
14. **Stale-RPC protection by node name.** The mode node is named `"Mode_<id>"` so a stale unreliable RPC
    from the previous mode can't land on the new one's methods (game.gd:224). Unity networking needs an
    equivalent message-targeting guard when modes reload.
15. **Integer division.** `wins_needed() = round_count() / 2 + 1` (round_mode.gd:404-405) is integer
    division (2 of 3, 3 of 5, 1 of 1 — round_mode.gd:403). Keep C# `/` on ints, not float.
16. **Floats in scores.** `round_points`/`match_points` are floats (round_mode.gd:69, 232) while
    `round_wins` are ints (round_mode.gd:67); 1 vs All points are ints via `IT_WIN_POINTS`
    (round_mode.gd:213). The results card formats with `"%d"` (round_mode.gd:605-607). Keep the
    distinction or rounding will differ.
17. **RNG.** `shuffle()` for IT order (round_mode.gd:387) and `randi()` in default respawn
    (mode.gd:210) run server-side only — fine for determinism, but `build_static()` must stay
    deterministic on every peer (mode.gd:2-3): no RNG or time in level building.
18. **Godot math/types.** `Vector2`/`Vector3`/`Basis`/`Transform3D`/`Color.from_hsv`/`AABB`/`Quaternion`
    throughout (round_mode.gd:161, 196, 689; mode.gd:229-243); `fmod`, `snappedf`, `mini`/`maxi`,
    `is_instance_valid` (round_mode.gd:196, 703; mode.gd:293). Direct Unity equivalents exist, but note
    Godot's Y-up right-handed convention matches Unity's, while `Basis` rotation composition differs from
    Unity's quaternion math in edge cases.