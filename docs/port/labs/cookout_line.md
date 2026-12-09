> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# COOKOUT LINE — lab test specification (for the Unity port)

Every lab scenario that runs against `cookout_line`, written out in plain words so the Godot labs can
become the port's acceptance tests. Described as the code is; nothing here judges or changes them.

The mode: `games/cookout_line/game.gd` (2590 lines), a Teams best-of-3 burger-building game. RED and BLUE
each run a station (belt, prep table, serve window); one shared grill in the middle cooks patties; trays
are stacked and judged against each team's own order board. Round time 70 s (`game.gd:162`), best of 3.
META lists the mode's labs at `game.gd:49`:

```
"labs": ["cookout_judge", "cookout_grill", "cookout_topple", "cookout_window", "cookout_bots",
         "cookout_crowd", "cookout_hands", "cookout_rules", "cookout_line_settings"]
```

Plus two scenarios that run in this mode from outside META:

- `smoke` — the generic round-mode smoke test, run first by `tools/check_game.sh` (`check_game.sh:44`).
- `bots_cookout_line` — the generic BOTS-ON lab from `lab.sh` (`lab.sh:91`; `mode_of` maps `bots_*` to the
  mode name, `lab.sh:9`).

## How the labs are run

**Via `tools/check_game.sh`** (the maintainer's check; this is how `smoke` and all nine META labs run):

```
LAB_PORT=<7800-7999> tools/check_game.sh cookout_line --no-shot
```

Each lab is a fresh headless server process (`check_game.sh:36-40`):

```
timeout 800 godot --headless --path . --fixed-fps 60 -- --host --port="$LAB_PORT" --name=Check --mode=cookout_line --lab=<lab>
```

(`--lab` becomes `Net.lab`, `scripts/main.gd:60`, `scripts/net.gd:39`; port defaults to 7899,
`check_game.sh:15`.) A lab passes when its `LAB <lab> ...` line exists, contains no "fail"
(case-insensitive), and no SCRIPT ERROR appears (`check_game.sh:59-63`). `smoke` has its own wrapper
checks (`check_game.sh:45-53`).

**Via `lab.sh`** (only `bots_cookout_line`):

```
LAB_PORT=<7800-7999> ./lab.sh bots_cookout_line
```

which runs (`lab.sh:92-93`):

```
timeout 240 godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}" --name=Lab --mode=cookout_line --lab=bots_cookout_line
```

Output is filtered to `^LAB|SCRIPT ERROR|ERROR:` lines, Jolt lines dropped (`lab.sh:93`).

**How pass/fail is encoded.** Mode labs record results in `lab_m` (a Dictionary, `scripts/modes/mode.gd:695`).
`_expect(key, got, want)` stores `got` when `str(got) == str(want)`, else the string
`"FAIL: got <got>, want <want>"` (`game.gd:2011-2012`) — so a failed check shows up as a FAIL string
inside the LAB line. `lab_report()` strips `_`-prefixed keys, snaps floats to 0.01, prints
`LAB <lab> <json>` and quits (`mode.gd:721-729`). Labs that set `lab_m["result"]` themselves
(`cookout_bots`, `cookout_crowd`, `cookout_rules`) or `lab_m["FAIL"]` (`bots_lab`, `round_settings_lab`)
do the same check by hand.

**Tracing.** `COOKOUT_LOG=1` in the environment makes `_lab_log` print step traces (`game.gd:12`,
`game.gd:1933-1935`). Some labs log per-second bot state only under this flag.

**Scheduling note.** `tools/lab_parallel.sh` runs `game:cookout_line` alone (serial), because its
`cookout_crowd` lab fails if one server tick takes over 30 ms of CPU time (`tools/lab_parallel.sh:30,39`).

Shared numbers used below (all in `games/cookout_line/game.gd`): `COOK_T = 5.0` s raw→cooked (`:55`),
`BURN_T = 7.0` s cooked→burnt (`:56`), `MAX_ING = 90` (`:71`), `PTS_PERFECT = 2` / `PTS_SLOPPY = 1`
(`:72-73`), `BURNT_LIFE = 4.0` s (`:75`), `TRAY_RESPAWN = 1.0` s (`:77`), grate AABB
`(-1.6, 0.95, -0.8)`..`(1.6, 1.30, 0.8)` (`:97-98`), RED window at x = −14.9, z = 5.0 (`:95-96`).
The RED serve hatch AABB is x ∈ [−15.4, −14.0], y ∈ [0.95, 2.1], z ∈ [4.1, 5.9] (`_hatch`, `:862-864`).
Order tiers (`:117-121`): CHEESY = patty+cheese, GREEN ONE = lettuce+patty, PLAIN = patty,
RED ONE = patty+tomato. A full burger is `["bun_b"] + mid + ["bun_t"]` (`full_of`, `:809-810`).
Lab bots (`_lab_bots`, `:1223-1235`) are spawned in `server_start` (`:1209-1217`) and each joins the team
with fewer players, so the host is never left alone on a team. The host is seated first: the team plan is
built from the roster before the lab bots exist (`scripts/game.gd:198`, `scripts/teams.gd:86-95`), and a
lone roster player lands on team 0 = RED (`scripts/teams.gd:36-54`), so the RED-tower / own-slap
assumptions in `cookout_topple` and `cookout_rules` hold. In `cookout_topple` and `cookout_rules` the lab
zeroes the host's input each tick so `round_mode._drive_bots` does not bot-drive the host (`game.gd:2219-2223`,
`:2517-2519`); in `cookout_bots` / `cookout_crowd` it does not, so the host plays as a bot there.

---

## smoke

The generic round-mode smoke test (`scripts/modes/round_mode.gd:678-713`), run by `check_game.sh` before
the mode's own labs. Not in META.labs, but it runs against this mode.

**Run.** `--mode=cookout_line --lab=smoke` (see `check_game.sh:39,44`).

**Setup.** `round_mode.server_start` (`round_mode.gd:307-312`): `Net.lab == "smoke"` → `_spawn_bots()`
spawns 3 bots, pids 900-902 (`round_mode.gd:685-691`), on top of the host (peer 1) = 4 players. The mode's
own `server_start` adds no lab bots for `smoke` (`game.gd:1209-1217`). Round time stays the full 70 s
(`Net.short_rounds` is only set for `bots_*` labs, `scripts/game.gd:94-95`). Every server tick,
`_drive_bots` (`round_mode.gd:694-713`) feeds each bot **and the host** the mode's `bot_input` (the
burger bots, `game.gd:1584`).

**Checks.**

| Check | Condition | Where |
|---|---|---|
| match ends | The whole best-of-3 must finish: when the match is decided, the lab prints and quits. If it has not ended after `(round_count()+1) * (round_time + COUNTDOWN + POST) + OVERTIME_MAX + 30.0` = `(3+1)*(70+3+3)+20+30` = **354 s**, it prints `LAB smoke FAIL: the match never ended (<t> s)`. | `round_mode.gd:710-711`; constants `round_mode.gd:52-55` |
| (FFA winner count) | Only for Free-for-all: winners must be 1 or 2. **Not applicable** — this mode is Teams. | `round_mode.gd:704-705` |
| wrapper checks | `check_game.sh`: no `skipped:` (META problem); the mode must load (no lobby fallback without a LAB line); a `LAB smoke` line must exist and contain no FAIL; no SCRIPT ERROR. | `check_game.sh:45-53` |

**Prints.** `LAB smoke {"rounds": N, "round_winners": [winners-per-round...], "winners": N, "t": T,
"results_chars": N}` (`round_mode.gd:701-707`; per-round data appended in `end_round`,
`round_mode.gd:207-209`). A Teams sudden-death round (level series) records `"sudden_death": 2`
(`round_mode.gd:535-536`). On timeout: `LAB smoke FAIL: the match never ended (T s)`.

---

## cookout_judge

Pure judge-logic test: build one real snapped tower, read it back, and check `judge_kinds` against a
fixed board. No host movement, no timing.

**Run.** `--mode=cookout_line --lab=cookout_judge`. Runs on the first `round_tick` of the play phase
(`game.gd:1287-1290` dispatches `cookout_` labs; `_lab_judge`, `game.gd:2015-2034`).

**Setup.** Board set to `["CHEESY", "GREEN ONE", "PLAIN"]` on both teams (`_set_board`, `game.gd:2019`,
`:1974-1983`). A real tower `["bun_b", "patty", "cheese", "bun_t"]` is snapped onto RED tray slot 0 via
`_lab_tower` (spawns each ingredient above the tray and calls `snap`, `game.gd:1943-1956`, `:2021`), then
read back with `tower_kinds` (`:2022`).

**Checks** (all `_expect`, `game.gd:2023-2033`; judge rules in `judge_kinds`, `:821-844`):

| Key | Condition | Line |
|---|---|---|
| `snapped_tower` | The snapped tower reads back as `bun_b,patty,cheese,bun_t` (bottom first). | `:2023` |
| `stacked_nograb` | Tray `state == 4` (4 layers) and the bottom layer carries the `nograb` meta. | `:2024` |
| `perfect_cheesy` | The read-back tower scores **2** points (exact CHEESY). | `:2025` |
| `green_one_reversed` | `["bun_b","patty","lettuce","bun_t"]` (GREEN ONE's middle reversed) scores **1** (sloppy). | `:2026` |
| `raw_patty` | `["bun_b","raw","bun_t"]` → result `poison`. | `:2027` |
| `burnt_patty` | `["bun_b","burnt","bun_t"]` → result `burnt`. | `:2028` |
| `no_top_bun` | `["bun_b","patty","cheese"]` (no top bun) → result `none`. | `:2029` |
| `extra_pickle` | `["bun_b","patty","cheese","pickle","bun_t"]` (extra layer) → result `none`. | `:2030` |
| `empty` | `[]` → result `empty`. | `:2031` |
| `plain` | `["bun_b","patty","bun_t"]` scores **2** (exact PLAIN). | `:2032` |
| `buns_swapped` | `["bun_t","patty","bun_b"]` (top/bottom buns swapped) → result `none`. | `:2033` |

Scoring rules being checked (`judge_kinds`, `:821-844`): empty → `empty`; any `raw` → `poison`; any
`burnt` → `burnt`; exact full-order match → 2 (`perfect`); same layer count with `bun_b` first, `bun_t`
last and the middle a permutation of the order → 1 (`sloppy`); otherwise `none` / 0.

**Prints.** `LAB cookout_judge {snapped_tower, stacked_nograb, perfect_cheesy, green_one_reversed,
raw_patty, burnt_patty, no_top_bun, extra_pickle, empty, plain, buns_swapped}` — each a value or a
`FAIL: got X, want Y` string.

---

## cookout_grill

Cook timing on the shared grill: 3 raw patties on the grate, a 4th held above it.

**Run.** `--mode=cookout_line --lab=cookout_grill` (`_lab_grill`, `game.gd:2148-2191`).

**Setup** (`game.gd:2153-2163`): 3 raw patties (stage 0, `from = 0`) dropped onto the grate at
x = −0.9, 0, +0.9, y = 1.0, z = 0. The host (peer 1) respawns at (−2.0, 1.0, 0.45). A 4th raw patty
(`from = 1`) is spawned at (−1.25, 1.25, 0.45) with `gravity_scale = 0` (floats above the grill) and is
the "held" one. `t0 = clock`. In the `cook` step the host holds grab (`b = 2`, aim +x) to pick the held
patty up (`game.gd:2165-2168`); once grabbed its gravity is restored. Patty 0 is followed through its
stage swaps by finding the unheld patty within **0.35 m** of (−0.9, 1.0, 0.0) (`_patty_near`,
`game.gd:2194-2199`). The lab ends when patty 0 burns or after **16 s** (`game.gd:2180`).

Cooking itself (`_tick_grill`, `game.gd:1086-1121`): heat accumulates only while the patty is on the
grate and not held; stage 1 at `COOK_T` = 5.0 s, stage 2 at `COOK_T + BURN_T` = 12.0 s; a burnt patty
left on the grate turns to ash after another `BURNT_LIFE` = 4.0 s (`:1110-1114`). Swapping stage
despawn/re-spawns the patty but carries `from` and the accumulated heat (`_swap_patty`, `:1124-1146`).

**Checks** (`game.gd:2181-2190`):

| Key | Condition | Tolerance | Line |
|---|---|---|---|
| `cooked_at` | Patty 0 reached stage ≥ 1 at **5.0 s ± 0.25** after `t0` (else `FAIL: <t>`). | ±0.25 s | `:2183` |
| `burnt_at` | Patty 0 reached stage ≥ 2 at **12.0 s ± 0.25** after `t0` (else `FAIL: <t>`). | ±0.25 s | `:2184` |
| `swap_keeps_from` | The cooked patty kept its `from` meta = **0** through the stage swaps. | exact | `:2185` |
| `swap_keeps_heat` | The heat recorded at the cooked swap was ≥ **4.95 s** (`COOK_T − 0.05`). | −0.05 s | `:2186` |
| `burnt_is_puck` | The burnt patty's data has `splat == true` (the "puck"; set for stage 2, `:320-321`). | exact | `:2187` |
| `held_still_raw` | The held patty still exists, is still stage 0 (raw), and the host is still holding it. | exact | `:2189` |
| `patties_on_grill` | (informational) count of unheld patties on the grate at the end (`_count_grill`, `:2202-2208`). | — | `:2190` |

**Prints.** `LAB cookout_grill {cooked_at, burnt_at, swap_keeps_from, swap_keeps_heat, burnt_is_puck,
held_still_raw, patties_on_grill}`.

---

## cookout_topple

Tower stability: carried, slapped, dropped, set down.

**Run.** `--mode=cookout_line --lab=cookout_topple` (`_lab_topple`, `game.gd:2214-2306`). `server_start`
spawns **3 lab bots** (`game.gd:1211-1212`); with the host that is RED = host + Bot2 (902), BLUE = Bot0
(900) + Bot1 (901) — the comment at `:2218` notes Bot1 (on BLUE) is the one who slaps. Every tick the lab
zeroes the bots' and the host's inputs so only the lab script drives them (`game.gd:2219-2223`).

**Setup.** The test tower is `SIX = ["bun_b", "patty", "cheese", "lettuce", "tomato", "bun_t"]`
(6 layers, `game.gd:2211`), snapped onto RED tray slot 0. Bots are parked at (6,1,8), (7,1,8), (8,1,8);
the host respawns at the RED prep table (−9.5, 1.0, 1.55) (`game.gd:2226-2235`). Aim turning uses
`LAB_TURN = 3.0` rad/s (`_lab_turn`, `game.gd:2309-2318`).

**Steps and checks:**

| Step | What it does | Check | Line |
|---|---|---|---|
| a_grab | Host grabs the tray (hold `b = 2` from 0.3 s); resets `max_lean` / `lab_m.max_lean` to 0. | — | `:2236-2241` |
| a_carry | Carries it **10 m at full speed with two 90° turns**: leg 1 = +x for 5 m at 3.85 m/s (5.0/3.85 s), leg 2 = +z for 5 m, then stands still 3.5 s. | `a_carry_survives`: tower still has **6** layers. Records `a_max_lean`, `a_max_dv`. | `:2242-2262` (check `:2256`) |
| d_back | Turns round on the spot (face −x for 1.0 s, then −z), walks back to the table; resets `max_dv` to 0. | — | `:2263-2274` |
| d_drop | Releases the tray (`b = 0`) from carry height. | `d_set_down_survives`: still **6** layers. Records `d_max_dv`. | `:2275-2283` (check `:2278`) |
| b_slap | Bot 901 (BLUE) is respawned in front of the tray and slaps (`b = 4` for 0.4-0.45 s). | `b_slap_topples`: tower has **< 6** layers. Records `b_left`, `b_topple_dv`. | `:2284-2291` (check `:2288`) |
| c_build | Topple + clear everything, rebuild the SIX tower, move it rigidly to (−6, **1.5**, −3) — i.e. dropped from 1.5 m onto the grass. | — | `:2292-2301` |
| c_fall | Waits 2.0 s for the fall. | `c_drop_topples_all`: **0** layers left. Records `c_topple_dv`. | `:2302-2306` (check `:2304`) |

The recorded `max_dv` / `max_lean` / `topple_dv` come from the physics hooks while any lab runs:
`on_prop_jolt` tracks the largest jolt dv on trays/layers (`game.gd:555-556`), `_tick_towers` tracks the
largest layer lean (`:603-604`), `_note_jolt` records the dv of the jolt that caused a topple
(`:563-564`). Topple thresholds in the game itself: `JOLT_TOPPLE = 4.0` dv on a layer, `TRAY_JOLT = 4.5`
dv on a tray, lean > `LEAN_MAX` (0.22 m + 0.02/layer) for `LEAN_TIME` (0.3 s), tray tipped > 55° for
0.3 s (`game.gd:58-62`, `:534-616`).

**Prints.** `LAB cookout_topple {a_carry_survives, a_max_lean, a_max_dv, d_set_down_survives, d_max_dv,
b_slap_topples, b_left, b_topple_dv, c_drop_topples_all, c_topple_dv, max_lean, max_dv, topple_dv}`.

---

## cookout_window

Serving through the hatch: carried, stolen, empty, thrown, rejected.

**Run.** `--mode=cookout_line --lab=cookout_window` (`_lab_window`, `game.gd:2037-2145`). The host
(peer 1) is driven by scripted input. The RED hatch point used is (−14.9, 1.35, 5.0) (`game.gd:2041`);
a tray is served when its centre is inside the hatch AABB (`_tick_windows`, `:867-877`).

**Setup** (step `""`, `game.gd:2043-2048`): board `["CHEESY", "PLAIN", "RED ONE"]` on both teams; a
perfect CHEESY tower `["bun_b","patty","cheese","bun_t"]` on RED tray slot 0; host at the RED prep table.

**Steps and checks:**

| Step | What it does | Check | Line |
|---|---|---|---|
| a_grab | Host grabs the RED tray (hold `b = 2` from 0.3 s). (Records `_lx.a_held` — scratch, **not** reported.) | — | `:2049-2053` |
| a_walk | Walks the tray into the RED hatch (hold `b = 2`, turn at 3.0 rad/s); stops when RED scores or after 8 s. | `a_carried_red`: RED team points = **2**. Records `a_time`. | `:2054-2062` (check `:2058`) |
| b | After 1.5 s: host respawns at (−10,1,8); board reset; a **BLUE** tray gets a RED ONE tower `["bun_b","patty","tomato","bun_t"]`, `last_toucher` set to 1 (the host), and is slid into the RED hatch from 1.3 m away at velocity (−2.0, 1.0, 0). | — | `:2063-2073` |
| b_wait | Waits 2.5 s. | `b_stolen_red_pts`: RED gained **2** since `pts0`. `b_thefts`: `thefts[1] == 1` (host stole a BLUE tray into RED's window). `b_blue_tray_home`: the BLUE slot-0 tray respawned (new eid) within **0.5 m** of its slot. Then an **empty** RED tray is moved into the hatch. | `:2074-2085` (checks `:2076-2079`) |
| c_wait | Waits 1.0 s. | `c_empty_nothing`: RED gained **0** and the empty tray still exists (an empty tray in the hatch does nothing — `serve` returns early, `:887-888`). Then the tray is put back and a PLAIN tower `["bun_b","patty","bun_t"]` built on it. | `:2086-2094` (check `:2088`) |
| d_grab / d_walk | Host grabs the PLAIN tray and carries it to **4 m** from the window (−10.9, 0, 5.0). | — | `:2095-2106` |
| d_throw | Throws it in with `{slap}` (aim (−1, ~0.15, 0), `b = 2|4` from 0.4 s). | — | `:2107-2111` |
| d_fly | Tracks the tray's peak y and x. Stops when RED scores or after 3 s. | `d_thrown_scored`: RED gained **2**. `d_alleyoop`: `alleyoops[1] == 1` (thrown in: not held and horizontal speed **> 3.0 m/s** at the hatch, `:909-910`). Records `d_tray_peak_y`, `d_tray_x`. | `:2112-2122` (checks `:2119-2120`) |
| e | After 1.2 s: a **raw** tower `["bun_b","raw","bun_t"]` is built on the (respawned) RED tray and slid into the hatch from 1.0 m at velocity (−2.0, 0.8, 0). | — | `:2123-2134` |
| e_wait | Waits 2.5 s. | `e_reject_pts`: RED gained **0**. `e_back_in_yard`: every rejected layer **and** the tray still exist and none is at x < **−14.0** (thrown back into the yard, not out past the fence — reject path `:922-938`). `e_rejects`: `rejects[0] == 1`. | `:2135-2145` (checks `:2137-2144`) |

Scoring/theft/alley-oop/reject behaviour being checked lives in `serve` (`game.gd:880-939`): a tray in a
hatch is judged against **that window team's** board (`:883`); points > 0 → `team_pts[w] += pts`,
`burgers[w] += 1`, credit to the last toucher if they are on the window team, `thefts` when the tray's
home team ≠ window team, `alleyoops` when thrown (not held, horizontal speed > 3.0); points = 0 →
`rejects[w] += 1`, the tower is toppled and the layers + tray are thrown back toward the yard
(`into = (−side(w), 0, 0)`, layers at 3.0-5.0 m/s, tray at 4.0 m/s + up 3.0), with a 1.0 s `nojudge`
grace (`:938`).

**Prints.** `LAB cookout_window {a_carried_red, a_time, b_stolen_red_pts, b_thefts, b_blue_tray_home,
c_empty_nothing, d_tray_peak_y, d_tray_x, d_thrown_scored, d_alleyoop, e_reject_pts, e_back_in_yard,
e_rejects}`.

---

## cookout_bots

2v2 bots play one full 70 s round; each team must serve a burger.

**Run.** `--mode=cookout_line --lab=cookout_bots` (`_lab_bots_tick`, `game.gd:2321-2345`). `server_start`
spawns **3 lab bots** (`game.gd:1211-1212`) → with the host, RED = host + 902, BLUE = 900 + 901 (2v2).
The round is the full 70 s (no short clock — `Net.short_rounds` is only set for `bots_*` labs).

**Setup.** Normal round (`setup_round`, `game.gd:1238-1284`): both teams start on the same orders (3 slots
below 9 players, 4 at 9+), belts, trays and the grill run as in a real match. The mode's own bot AI
(`bot_input` / `_bot_think`, `game.gd:1584-1814`) drives the 3 lab bots, and `round_mode._drive_bots` also
drives the host (peer 1) with `bot_input` (`round_mode.gd:698-700`), so all 4 players play (RED = host +
Bot2/902, BLUE = Bot0/900 + Bot1/901). This lab does not zero the host's input, so the host is bot-driven;
the lab itself only reads the outcome at the end of the round.

**Checks** (recorded when the round is about to end, `round_left <= dt * 1.5`, `game.gd:2328`):

| Key | Condition | Line |
|---|---|---|
| `burgers` | (reported) burgers served per team `[RED, BLUE]`. | `:2331` |
| `points` | (reported) team points. | `:2332` |
| `topples` | (reported) topples per team. | `:2333` |
| `rejects` | (reported) rejects per team. | `:2334` |
| `stuck_resets` | (reported) stuck-bot resets per team (`bot_resets`, counted in `_bot_think` when a bot makes no progress for 8 s, `:1621-1627`). | `:2335` |
| `round_winner` | `timeout_winners()` must name a team; if it returns empty (0-0 or an exact tie) the value is `FAIL: no winner`. (`timeout_winners`, `:1345-1354`: more points wins; equal points with > 0 → more perfect burgers, then earlier `t_reached`.) | `:2336` |
| `burnt` | (reported) total patties burnt. | `:2337` |
| `max_ing` | (reported) peak ingredient count during the round. | `:2322` |
| `result` | **`FAIL: each team must serve a burger`** if `burgers[0] < 1` or `burgers[1] < 1`; else `ok`. | `:2341-2344` |

`max_dv` / `max_lean` / `topple_dv` are erased before reporting (`game.gd:2338-2340`).

**Prints.** `LAB cookout_bots {max_ing, burgers, points, topples, rejects, stuck_resets, round_winner,
burnt, result}`.

---

## cookout_crowd

6v6 bots for 60 s; prop budget, tick time and at least one burger.

**Run.** `--mode=cookout_line --lab=cookout_crowd` (`_lab_crowd`, `game.gd:2351-2379`). `server_start`
spawns **11 lab bots** (`game.gd:1215-1216`) → with the host, 12 players, 6v6. `CROWD_T = 60.0` s
(`game.gd:2348`; the design said 40 s, but 6v6 bots need ~45 s for a first burger — comment `:2348` and
`:22`). The round is 70 s, so the lab reports mid-round.

**Setup.** Normal round with 12 players: 4 board slots per team (`np >= 9`, `game.gd:1267`), belt
interval `clamp(2.15 − 0.25·6, 1.0, 1.9) = 1.0` s and belt cap 14 per team at 6 players (`:1274-1277`).

**Checks** (at `clock >= 60 s`, `game.gd:2360-2378`):

| Key | Condition | Line |
|---|---|---|
| `max_ing` | (reported) peak ingredient count. **Fail if > 90** (`MAX_ING`) → `too many ingredients`. | `:2352`, fail `:2372-2373` |
| `max_tick_ms` | (reported) peak mode-tick CPU time in ms, measured in `round_tick` around the game work (`:1291`, `:1314-1315`). **Fail if > 30.0 ms** → `slow mode tick`. | fail `:2374-2375` |
| `burgers` | (reported) burgers per team. **Fail if `burgers[0] + burgers[1] < 1`** → `no burger served`. | `:2366`, fail `:2376-2377` |
| `max_physics_ms` | (reported) peak `Performance.TIME_PHYSICS_PROCESS` in ms (whole physics step; informational, not a fail condition). | `:2359` |
| `players` / `teams` / `trays` / `orders` / `stuck_resets` | (reported) player count, team sizes, tray counts, board size, stuck-bot resets. | `:2362-2367` |
| `result` | `ok` if no bad conditions, else `FAIL: <comma-joined reasons>`. | `:2378` |

`max_dv` / `max_lean` / `topple_dv` are erased before reporting (`game.gd:2368-2370`).

**Prints.** `LAB cookout_crowd {max_ing, max_physics_ms, players, teams, trays, orders, burgers,
stuck_resets, result}`.

---

## cookout_hands

Real-player hands (tap-to-keep grab, ghost placement, wind-up throw) on a tray and its tower.

**Run.** `--mode=cookout_line --lab=cookout_hands` (`_lab_hands`, `game.gd:2394-2506`). Input is built by
`_pin(m, a, b)` which includes an `"r"` stick (`Vector2.ZERO`), so the host uses the real tap-to-keep grab
path (`game.gd:2386-2387`). The host (peer 1) is driven by the lab script.

**Setup** (step `""`, `game.gd:2400-2404`): board `["CHEESY", "PLAIN", "RED ONE"]`; a 2-layer tower
`["bun_b", "patty"]` on RED tray slot 0; host at (−9.5, 1.0, 2.1).

**Steps and checks:**

| Step | What it does | Check | Line |
|---|---|---|---|
| a_tap | Tap-grab (0.1 s tap, `b = 2` for 0.2-0.3 s) looking at the tray from 1.6 m. | `a_kept`: host's `grab_target` is the tray and `grab_mode == 3` (tap-to-keep). | `:2405-2410` (check `:2409`) |
| a_walk | Walk away with it (2.0 s) then back to the table. | `a_carried_layers`: tower still has **2** layers. | `:2411-2418` (check `:2417`) |
| b_aim | Point at the table and tap: the ghost sets the tower down. | `b_placed_on_table`: not holding, tray y within **0.1** of 0.96, and tray horizontal distance from the table centre (−9.5, 0, 0.5) < **1.5 m**. `b_layers_kept`: still **2** layers. Then a cheese is spawned in front of the host (gravity 0). | `:2419-2432` (checks `:2426-2428`) |
| c_tap / c_place | Tap-grab the cheese, then ghost-place it on the tower top. | `c_stacked_by_ghost`: tower has **3** layers. | `:2433-2450` (check `:2445`) |
| d_tap / d_place | Tap-grab a raw patty, ghost-place it on the grill at (−0.9, 0.95, 0.2). | `d_patty_on_grill`: an unheld patty exists within **0.35 m** of (−0.9, 1.0, 0.2) and is on the grate (`_on_grill`, inside the grate AABB). Then a top bun is added to the tray (completing the CHEESY tower) and the host respawns at the table. | `:2451-2468` (check `:2464`) |
| e_tap / e_walk | Tap-grab the tray, carry it to **4 m** from the window (−10.9, 0, 5.0). | — | `:2469-2478` |
| e_wind | Wind up a throw: the lab simulates 21 charges (0..1 in 0.05 steps) with `throw_landing` / `throw_velocity`, picks the charge whose landing is closest to the hatch (error = horizontal distance to (−14.9, 0, 5.0) + \|land.y − 1.2\|), and holds `{slap}` for `charge × 0.6 s` (the player `CHARGE_T`). | — | `:2479-2498` |
| e_fly | Tracks the tray's x. Stops when RED scores or after 3 s. | `e_thrown_scored`: RED gained **2**. Records `e_tray_x`, `e_charge`. | `:2499-2506` (check `:2504`) |

**Prints.** `LAB cookout_hands {a_kept, a_carried_layers, b_placed_on_table, b_layers_kept,
c_stacked_by_ghost, d_patty_on_grill, e_tray_x, e_thrown_scored, e_charge}`.

---

## cookout_rules

Review-3.27 rule checks: per-team boards, the slap topple rule, burnt-patty life, card points, lab seating.

**Run.** `--mode=cookout_line --lab=cookout_rules` (`_lab_rules`, `game.gd:2513-2590`). `server_start`
spawns **1 lab bot** (`game.gd:1213-1214`) → host + 1 bot = 1v1. The lab zeroes the bot's and the host's
inputs every tick (`game.gd:2517-2519`); slaps are triggered by calling `_slap_towers` directly.

**Setup** (step `""`, after 0.3 s, `game.gd:2521-2535`): board `["CHEESY", "PLAIN", "RED ONE"]`; a PLAIN
tower `["bun_b","patty","bun_t"]` on RED tray slot 0; `serve(tr, 0)` is called directly (served at RED's
window).

**Checks:**

| Step | Key | Condition | Line |
|---|---|---|---|
| `""` | `teams` | Both teams have equal size (1v1); if uneven, `result = FAIL: lab teams uneven`. | `:2524-2526` |
| `""` | `a_pts`, `a_red_slot_wait`, `a_blue_still_plain` | Serving at RED's window takes the order off **RED's board only**: `a_pts == 2` (perfect PLAIN), RED slot 1 becomes a `wait` (refill), and **BLUE's** slot 1 is still PLAIN. If any fails, `result = FAIL: boards aren't per team`. | `:2529-2534` |
| b_own / b_own_slap | `b_own_slap_left`, `b_bot_team` | After the tray respawns (`TRAY_RESPAWN + 0.3` = 1.3 s) and a SIX tower is rebuilt if needed, the host (seated with the RED tower) slaps via `_slap_towers(h)` — which only topples **other-team** towers (`:700-719`). `b_own_slap_left` = layers left (expected 6). `b_bot_team` records the bot's team (seating). | `:2536-2560` |
| b_enemy_slap | `b_enemy_slap_left` | A bot from the other team slaps via `_slap_towers(bot)`. `b_enemy_slap_left` = layers left. **Fail** (`result = FAIL: slap topple rule`) if `b_own_slap_left < 6` (own slap knocked it over) or `b_enemy_slap_left >= 6` (enemy slap did not). | `:2561-2569` |
| c_burnt | `c_burnt_there_before`, `c_burnt_gone_after` | A burnt patty (stage 2) is spawned on the grate at (0.5, 1.05, 0.0) with `cook = COOK_T + BURN_T` = 12.0 s (`:2570-2572`). At `_lt > BURNT_LIFE − 1.0` = 3.0 s it must still be in `ings` (`c_burnt_there_before`); at `_lt > BURNT_LIFE + 0.6` = 4.6 s it must be gone from `ings` and despawned (`c_burnt_gone_after`). If either fails, `result = FAIL: burnt patty life`. (Game rule: a burnt patty on the grate turns to ash `BURNT_LIFE` = 4.0 s after reaching 12.0 s of heat, `:1110-1114`.) | `:2574-2582` |
| c_burnt | `d_card_points` | The how-to-play card's third line (`META.card.how[2]`, `:36`) must contain both `order 2 points` and `order 1.` (the `PTS_PERFECT` / `PTS_SLOPPY` values). If not, `result = FAIL: card points`. | `:2583-2586` |
| c_burnt | `result` | `ok` if no FAIL was set earlier. | `:2587-2588` |

**Prints.** `LAB cookout_rules {teams, a_pts, a_red_slot_wait, a_blue_still_plain, b_own_slap_left,
b_bot_team, b_enemy_slap_left, c_burnt_there_before, c_burnt_gone_after, d_card_points, result}`.

---

## cookout_line_settings

The pre-match settings lab for a round-mode game: every non-default settings row must change the game.
This mode declares two rows (`META "settings"`, `game.gd:44-47`): `{"use": "rounds"}` and
`{"use": "bots"}`, which expand to the shared ROUNDS and BOTS rows (`scripts/prematch_settings.gd:42-45`).

**Run.** `--mode=cookout_line --lab=cookout_line_settings`. The lab is created by `round_mode.server_tick`
when `Net.lab == "<meta id>_settings"` (`scripts/modes/round_mode.gd:444-447`) and ticks once at
`t >= 0.5 s` (`scripts/modes/round_settings_lab.gd:30-38`). Note: `lab.sh`'s `mode_of` has **no** entry for
`cookout_line_settings`, so via `lab.sh` it would fall through to mode `lab` (`lab.sh:88`); it is run
through `tools/check_game.sh` (META.labs) or a direct `--mode=cookout_line` command. Labs skip remembered
setting values (`scripts/prematch_settings.gd:26-27`, `:361-362`).

**Setup.** The lab reads the mode's row ids (`_rows`, `round_settings_lab.gd:59-60`) → `rounds,bots`. It
exercises the **rounds** row (`_rounds`, `:95-121`); the `it`, `level`, `difficulty` and `round_time` rows
are not present for this mode, so there is no reload phase (`_first`, `:63-92`). The `bots` row is listed
in `rows` but **not tested** (the lab only checks rounds/it/level/difficulty/round_time).

**Checks** (`round_settings_lab.gd`; `_check` records the value and appends to `fails` when false,
`:53-57`; `round_count` / `wins_needed` / `_match_decided` in `round_mode.gd:398-405`, `:548-555`):

| Key | Condition | Line |
|---|---|---|
| `rows` | (reported) the mode's row ids: `rounds,bots`. | `:65` |
| `rounds_default` | `round_count() == 3` (the ROUNDS default). | `:96` |
| `best_of_3_decided` | With `rounds = 3` and the state after round 2 (`round_n = 2`, `round_wins = {1: 2}`, `team_wins = [2, 0]`), `_match_decided()` is **true** (Teams: `wins_needed = 3/2+1 = 2`, `team_wins.max() = 2 >= 2`). | `:101-105` |
| `best_of_5_goes_on` | With `rounds = 5` and the same state, `_match_decided()` is **false** (`wins_needed = 5/2+1 = 3`, `2 < 3`; `round_n = 2 < 5`). | `:106-107` |
| `hud_of_5` | If the HUD has a line starting with `ROUND `, it must contain `of 5` (with `rounds = 5`, `round_n = 2`). (This mode's HUD line 0 is `ROUND <n> of <count>`, `round_mode.gd:638`, kept by `cookout_line.hud()`, `game.gd:1358-1364`.) | `:108-110` |
| `one_round_decided` | With `rounds = 1`, `round_n = 1`, `round_wins = {1: 1}`, `team_wins = [1, 0]`, `_match_decided()` is **true** (`wins_needed = 1/2+1 = 1`). | `:111-115` |
| `best_of_3_goes_on_after_1` | With `rounds = 3` and that same state, `_match_decided()` is **false** (`wins_needed = 2`, `1 < 2`; `round_n = 1 < 3`). | `:116-117` |
| `ok` / `FAIL` | `ok = fails.is_empty()`; on any problem `FAIL` lists them. The lab's map is handed to `lab_report()`. | `:168-173` |

The lab restores the saved round state before finishing (`round_settings_lab.gd:118-121`).

**Prints.** `LAB cookout_line_settings {rows, rounds_default, best_of_3_decided, best_of_5_goes_on,
hud_of_5, one_round_decided, best_of_3_goes_on_after_1, ok}` (+ `FAIL: [...]` on problems).

---

## bots_cookout_line

The generic BOTS-ON lab (`scripts/bots_lab.gd`) run in this mode from `lab.sh`: the host plays alone (idle)
and the match must fill with bots, they must move, and the match must end.

**Run.** `./lab.sh bots_cookout_line` → `--mode=cookout_line --lab=bots_cookout_line` with a 240 s
`timeout` (`lab.sh:9,91-93`). `Net.short_rounds` is set for `bots_*` labs (`scripts/game.gd:94-95`), which
clamps this mode's `round_time` to `min(70, 12) = 12 s` (`round_mode.gd:308-309`); the generic
`mode.time_left` clamp (`scripts/game.gd:191-192`) does not apply (round modes keep `time_left = -1.0`,
`scripts/modes/mode.gd:33`). `scripts/bots_lab.gd` is added as a node (`scripts/game.gd:118-121`). The
host (peer 1) is idle; bots fill the empty places (BOTS setting default `yard`,
`scripts/prematch_settings.gd:42-43`).

**Setup.** The lab node watches the game each physics tick (`bots_lab.gd:45-75`). From t = 4 s it records
each bot's start position and tracks the largest horizontal movement any bot makes (`:63-70`). A "bot" is
any player not in `Net.players` (`_bots_now`, `:36-42`).

**Checks** (`_finish`, `bots_lab.gd:78-99`; `cookout_line` is **not** in `LONG_OK` = ltw/tltw/lunch/kart,
`:14`, so the match must end):

| Key | Condition | Line |
|---|---|---|
| `bots_max` | (reported) the most bot bodies seen at once. **Fail** (`no bots`) if it is 0. | `:83`, fail `:90-91` |
| `moved_m` | (reported) the largest horizontal distance any bot moved from its 4 s position. **Fail** (`bots didn't move (<m> m)`) if < **1.5 m**. | `:88`, fail `:92-93` |
| `ended_s` | (reported) the time the game reached the `results` state. **Fail** (`the match didn't end in 225 s`) if absent and the mode is not LONG_OK. (`END_BY = 225.0`, `:15`; the lab also stops at `END_BY`, `:74-75`.) | `:71-73`, fail `:94-95` |
| `fillers` | (reported) `Bots.fillers().size()`. | `:89` |
| `setting` / `mode` | (reported) the BOTS setting and the mode id. | `:29-30` |
| `FAIL` | On any problem, a `FAIL` key lists them (`; `-joined). | `:96-97` |

**Prints.** `LAB bots_cookout_line {"setting": ..., "mode": "cookout_line", "bots_max": N, "moved_m": X,
"fillers": N, "ended_s": T}` (+ `"FAIL": "..."` on problems), then quits (`bots_lab.gd:98-99`).

---

## Summary table

| Lab | Runner | Bots | What it proves |
|---|---|---|---|
| `smoke` | check_game.sh | 3 (round_mode) | A full best-of-3 match ends within 354 s. |
| `cookout_judge` | check_game.sh | 0 | Judge scoring: perfect 2, sloppy 1, raw/burnt rejected, wrong/extra/empty/ swapped-bun → none/empty. |
| `cookout_grill` | check_game.sh | 0 | Patty cooks at 5.0 ± 0.25 s, burns at 12.0 ± 0.25 s; swaps keep `from`/heat; held patty stays raw. |
| `cookout_topple` | check_game.sh | 3 | Carried/set-down tower survives (6); slapped and 1.5 m-dropped towers fall. |
| `cookout_window` | check_game.sh | 0 | Carried +2; stolen +2 & theft; empty nothing; thrown +2 & alley-oop; raw rejected back into the yard. |
| `cookout_bots` | check_game.sh | 3 (2v2) | One full 70 s round; each team serves ≥ 1 burger; a winner is decided. |
| `cookout_crowd` | check_game.sh | 11 (6v6) | 60 s: ingredients ≤ 90, mode tick ≤ 30 ms, ≥ 1 burger served. |
| `cookout_hands` | check_game.sh | 0 | Real-player tap-grab / ghost-place / wind-up-throw work on trays and towers. |
| `cookout_rules` | check_game.sh | 1 (1v1) | Per-team boards; own slap safe / enemy slap topples; burnt patty gone after 4 s; card points; even teams. |
| `cookout_line_settings` | check_game.sh | 0 | ROUNDS row: default 3, best-of-3/5/1 decide correctly, HUD says "of 5". |
| `bots_cookout_line` | lab.sh | fill | Host alone: bots appear, move ≥ 1.5 m, match ends within 225 s. |