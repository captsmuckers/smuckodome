> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# Grandma's Nap (`grandmas_nap`) — lab test specification

Every lab scenario that runs against this mode, written from the code in this clone. Each check cites
file:line. Nothing is judged or changed here — this only describes what the tests do, so the Unity port
can reproduce them.

## How labs run (general)

- A lab is a headless host game with `--lab=<name>`:
  `godot --headless --path . --fixed-fps 60 -- --host --port=<port> --name=Lab --mode=grandmas_nap --lab=<name>`
  (the exact invocation `lab.sh` uses: `lab.sh:93`; `--lab` is parsed into `Net.lab` at `scripts/main.gd:60`).
- `tools/check_game.sh grandmas_nap` is the maintainer check: it runs the `smoke` lab (`tools/check_game.sh:44`)
  and then every lab in the mode's META `"labs"` list (`games/grandmas_nap/game.gd:69`), each with
  `--name=Check`, port `LAB_PORT` (default 7899) and an 800 s timeout (`tools/check_game.sh:15,36-40,55-64`).
  A lab fails the check if it prints no `LAB` line or the line contains "fail" (case-insensitive)
  (`tools/check_game.sh:59-62`), or if any SCRIPT ERROR appears (`tools/check_game.sh:41,53,63`).
- `lab.sh` maps only some scenarios to this mode: `round_leave` (`lab.sh:77`), `gn_procgen` / `gn_seed_net`
  (`lab.sh:83`), `bots_grandmas_nap` / `bots_off_grandmas_nap` (`lab.sh:8-9`), and any `walls_<mode>`
  (`lab.sh:74`, so `walls_grandmas_nap` works but is not in lab.sh's default scenario list, `lab.sh:91`).
  The other `gn_*` labs are **not** in lab.sh's default list and its `mode_of` does not map them to this
  mode (`lab.sh:83,88`); they run through `tools/check_game.sh` or a manual command line.
- Every lab ends by printing one line `LAB <name> {json}` and quitting: `lab_report()` erases keys that
  start with `_`, snaps floats to 0.01, prints, and quits the game (`scripts/modes/mode.gd:721-729`).
  `lab.sh` keeps only `^LAB|SCRIPT ERROR|ERROR:` lines (minus Jolt) and gives each scenario 240 s
  (`lab.sh:92-93`).
- Shared setup facts used by the mode's own labs (all in `games/grandmas_nap/game.gd` unless noted):
  - The host is pid 1. Lab bots are spawned as players with pids 900+ (`_lab_bots`, `game.gd:642-646`);
    `server_start` spawns them per lab (`game.gd:625-634`).
  - Forced IT: for every `gn_*` lab except `gn_scale` and `gn_bots`, the host (pid 1) is Grandma
    (`_forced_it` `game.gd:649-652`, applied in `_pick_its` `game.gd:655-660`).
  - House seed: inside any lab the house is the classic hand-built one (seed 0), except the labs listed in
    `PROCGEN_LABS = ["gn_procgen", "gn_seed_net", "gn_seed_client"]` (`game.gd:295,300`;
    `scripts/procgen/level_seed.gd:11-13,72-75`).
  - Round timing: `ROUND_TIME` 90 s (`game.gd:76,237`), 3 s countdown and 3 s post (`scripts/modes/round_mode.gd:52-53`).
  - `_ts()` = seconds elapsed in the current round (`game.gd:1718-1719`).
  - Button bits in scripted inputs: 1 jump, 2 grab, 4 slap, 8 use, 16 sprint (`scripts/game.gd:610-614`).
  - No cats are spawned in `gn_catch`, `gn_noise`, `gn_seat`, `gn_win`, `gn_run` ("they would wander into
    the measurements", `game.gd:804-805`).
  - Scripted inputs are written every tick by `_lab_drive` (`game.gd:1733-1821`), which runs after the
    generic bot drive and before Grandma's inputs are read (`game.gd:861-869`). For the IT, the mode
    remembers the real buttons and hands the engine an empty input, so the recliner never reacts
    (`game.gd:876-891`).

---

## gn_seat — the recliner holds the IT

**Run:** `--mode=grandmas_nap --lab=gn_seat` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** host only — no lab bots (`game.gd:626-633` does not list `gn_seat`). The host is Grandma
(`game.gd:650-651`). Classic house (`game.gd:300`). No cats (`game.gd:804-805`).

**Scripted input** (`game.gd:1743-1751`), every tick, `ts` = round time:

- Move `(1,0)`, raw stick `(1,0)`, sprint (16) always held — the mode replaces the IT's engine input with
  empty, so the chair never moves (`game.gd:891`); this input only exercises the "remember buttons" path.
- Aim: `yaw = clamp(ts - 0.5, 0, 1) * PI` — the camera aim sweeps 0°→180° between ts 0.5 and 1.5, then
  holds at 180° (`game.gd:1744-1746,1751`).
- Grab (2) held during ts 2.0–3.0 (`game.gd:1747`).
- One-tick button edges: use (8) at ts 4.5, slap (4) at ts 5.5, jump (1) at ts 7.5, use (8) at ts 8.2
  (`game.gd:1748-1750`).

**Measured each tick** (`game.gd:1841-1859`, `game.gd:906-907`):

- `drift_m`: the running max of (recliner position − seat) distance and (player flat position − seat)
  distance (`game.gd:1847-1848`).
- `ejected`: true once if `p.vehicle != v` (the player left the recliner) (`game.gd:1849-1850`).
- `looked`: true once if the IT state is `"look"` (eyes open) (`game.gd:1851-1852`).
- `snorted`: true once if the IT state is `"snort"` (`game.gd:1853-1854`) — recorded, not part of the pass rule.
- `swivel_degps`: the running max of |Δyaw|/dt, the chair's rotation rate in °/s (`game.gd:906-907`).

**Check** at ts ≥ 9.0 (`game.gd:1855-1859`):

- `seated` = the player is still in the recliner at that moment (`game.gd:1856`).
- PASS (`result = "ok"`) requires all of (`game.gd:1857`):
  - `drift_m` < 0.15 m,
  - `swivel_degps` ≤ 155.0 °/s (the awake swivel cap is 150 °/s, `game.gd:96`; the nap cap 90 °/s, `game.gd:95`),
  - `seated` is true,
  - `ejected` is not true,
  - `looked` is true (the {use} press at ts 4.5 opened her eyes).
- Otherwise `result = "FAIL"` (`game.gd:1858`), then `lab_report()` (`game.gd:1859`).

**Prints:** `LAB gn_seat {drift_m, ejected, looked, snorted, seated, swivel_degps, result}`.

---

## gn_catch — bust rules

**Run:** `--mode=grandmas_nap --lab=gn_catch` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 4 lab bots, pids 900–903 (`game.gd:627,642-646`). Host is Grandma. Classic house. No cats.

**Script** (`game.gd:1752-1781`):

- Host: stationary, aim `_fwd(30°)` (`game.gd:1754`) — Grandma faces yaw 30° (`game.gd:899-900`); her seat
  is `(0, 0.45, -1.5)` (`game.gd:124`). One use (8) edge at ts 4.5–4.55 → she stirs (0.6 s, `game.gd:78`)
  then looks (`game.gd:976-987`).
- On the first play tick (ts ≥ 0) the bots are placed (`game.gd:1759-1764`):
  - bot 900 at `(-1.3, 1.0, -3.7)` — straight in front of Grandma (bearing ≈ 30.6° from her seat, inside
    the 35° cone, `game.gd:86,1081`), ≈ 2.6 m away;
  - bot 901 at `(-1.3, 1.0, -5.0)` — also in her cone, ≈ 3.7 m away;
  - bot 902 at `seat + _catch_u() * 4.6 + up`, where `_catch_u` = normalize(-2.6, 0, -2.7), the direction
    from her seat through the classic grandfather clock (`game.gd:1763,1824-1825`; clock at `procgen.gd:113`)
    — hidden behind it;
  - bot 903 at `(-1.3, 1.0, -5.8)`.
- Bots 900, 901, 903 get "still" input (no movement, no buttons) (`game.gd:1755-1756`).
- ts 4.6–6.0: bot 900 moves (`m = (0.3, 0)`, aim +x) — a kid moving in plain sight (`game.gd:1765-1766`).
- ts 4.3–7.5: bot 902 moves slowly along `_catch_u`, oscillating so its flat distance from the seat stays
  in 4.6–4.95 m — moving but hidden behind the clock (`game.gd:1767-1777`).
- ts 6.5–6.55: bot 903 presses slap (4) once, aim +z — slapping bot 901 (0.8 m in front of it)
  (`game.gd:1778-1781`). A slap records `_slapped_by` and `_shoved` for the victim (`game.gd:1176-1179`).

**Bust recording:** every bust appends `[pid, ts]` to `lab_m["_busts"]` in any lab (`game.gd:1143-1146`).
A bust also credits the slapper with a "snitch" if the victim was slapped within `SHOVE_GRACE + 1.5` = 3.0 s
(`game.gd:1131-1133`; `SHOVE_GRACE` 1.5 s, `game.gd:88`).

**Check** at ts ≥ 8.5 (`game.gd:1860-1884`), counting busts per pid from `_busts`:

- `caught_moving` (busts of 900) must be exactly 1 — the moving kid in plain sight is busted once
  (`game.gd:1869,1876,1882`; spot meter 0.15 s, `game.gd:93,936-939`).
- `caught_still` (busts of 901 with ts < 6.5) must be 0 — the standing-still kid is spared
  (`game.gd:1870-1872,1877,1882`).
- `caught_hidden` (busts of 902) must be 0 — the moving kid behind the clock is never seen
  (`game.gd:1875,1878,1882`; sight needs a clear ray, `game.gd:1083-1092`).
- `slapped_busted`: a bust of 901 at ts ≥ 6.5 must NOT happen — the kid slapped into motion is spared for
  `SHOVE_GRACE` 1.5 s (`game.gd:1873-1874,1879,1882`; grace applied in `_see`, `game.gd:1096-1098`).
- `snitch` = `snitch[903]` must be 0 — the slapper gets no credit (`game.gd:1880,1882`).
- PASS = `cm == 1 and cs == 0 and ch == 0 and not bs and snitch == 0` (`game.gd:1882`).

**Prints:** `LAB gn_catch {caught_moving, caught_still, caught_hidden, slapped_busted, snitch, result}`.

---

## gn_noise — noise pings and the startle

**Run:** `--mode=grandmas_nap --lab=gn_noise` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 3 lab bots, pids 900–902 (`game.gd:628`). Host is Grandma and stays idle: no move, no buttons,
aim `(0,0,-1)` (`game.gd:1783`) — she never opens her eyes. Classic house. No cats.

**Script** (`game.gd:1782-1812`):

- Placement on the first play tick: bot 900 at `(-7.0, 1.0, 2.5)` (hallway), bot 901 at `(-8.0, 1.0, -2.0)`,
  bot 902 at `(-1.6, 1.0, -3.4)` (`game.gd:1788-1792`).
- ts 4.5–6.5: bot 900 sprints (m = (1,0), sprint 16) along +x through the hallway (`game.gd:1793-1794`).
  Sprinting above 6.0 m/s (`SPRINT_NOISE`, `game.gd:107`) makes a "step" noise every 0.6 s (`STEP_GAP`,
  `game.gd:108,1229-1233`); steps are heard within 8 m (`HEAR_STEP`, `game.gd:110,152`). Each ping from a
  lab bot is counted as `_heard_<pid>_<kind>` (`game.gd:1202-1204`; only noises with a source pid count).
- ts ≥ 6.8: bot 901 is teleported to the start of the hallway's silent path and walks the path's cell
  centres at 0.35 speed until it finishes (`_f_done`) (`game.gd:1795-1810`). The silent path is the row of
  non-creaky hallway cells (`silent_path`, `game.gd:402-408`; creaky rects exclude the path row,
  `game.gd:136-138,384-398`), so walking it makes no creak noise (creak test, `game.gd:1236-1239`).
- ts 9.0–9.6: bot 902 sprints (m = (0,1), sprint 16) from `(-1.6, -3.4)` toward the floor lamp at
  `(-1.6, 0.81, -1.2)` (`game.gd:781-783`) and tips it over. A tipped noisy prop makes a "crash" noise
  (`game.gd:1365-1368,1407-1415`); crash is heard at 99 m and is loud (`game.gd:156`). In this lab every
  crash increments `lab_m["crash"]` and records `_crash_t` / `_crash_pos` (`game.gd:1207-1210`).
  A loud noise within `STARTLE_R` 14 m (`game.gd:104`) startles her (`game.gd:1205,1038-1056`): in this lab
  each startle increments `lab_m["startled"]` (`game.gd:1054-1055`) and she snaps toward the noise
  (`spin` 0.5 s at 300 °/s, `game.gd:101-105,1050-1051,895-897`).
- `turn_err_deg`: at the first tick ≥ crash time + 0.6 s, the absolute angle (degrees) between the
  direction from her seat to the crash position and her chair yaw (`game.gd:1886-1889`).

**Check** — reported when (bot 901 finished the path AND ts ≥ 12.0) OR ts ≥ 25.0 (`game.gd:1890`):

- `pings_sprint` = `_heard_900_step` ≥ 2 — sprinting makes at least two step pings (`game.gd:1891,1901`).
- `pings_silent` = sum of all `_heard_901_*` counters == 0 — the silent hallway path makes no pings at all
  (`game.gd:1892-1896,1901`).
- `f_path_done` == true — bot 901 actually completed the path (`game.gd:1897,1901`).
- `crash` == 1 — exactly one crash noise (`game.gd:1898,1901`).
- `startled` == 1 — exactly one startle (the crash; steps and creaks are not loud, `game.gd:151-153`)
  (`game.gd:1899,1901`).
- `turn_err_deg` ≤ 20.0° — she turned to face the crash (`game.gd:1900-1901`).

**Prints:** `LAB gn_noise {pings_sprint, pings_silent, f_path_done, crash, startled, turn_err_deg, result}`.

---

## gn_run — cookie pace (one uncaught bot, each route)

**Run:** `--mode=grandmas_nap --lab=gn_run` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 1 lab bot, pid 900 (`game.gd:629`). Host is Grandma, idle (`game.gd:1814`) — she never opens
her eyes, and startle is disabled in this lab ("those labs measure a Grandma who never looks",
`game.gd:1041-1042`). The cookie target is forced to 99 (`game.gd:759-760`) so the kids can never win on
cookies; every round runs the full 90 s clock and ends with Grandma winning on the clock
(`timeout_winners` returns the ITs, `game.gd:663-664`). No cats.

**Script:** the bot's route is forced every tick — route 0 (through the rooms) in round 1, route 1 (the
hallway) in round 2 (`game.gd:1813-1816`; routes defined `game.gd:144-149`). The bot is the mode's normal
raider AI: it walks the waypoints, holds grab at the jar (0.5 s hold → cookie, `JAR_HOLD` `game.gd:112,
1267-1272`), carries it back and delivers it at the fort (`game.gd:1526-1633,1324-1339`). Old lab bot
behaviour applies (freeze for any stir — but she never stirs here; `game.gd:1587-1592,1642-1643`).

**Recording:** every delivery appends the round-elapsed time to `lab_m["_deliv"]` (`game.gd:1352-1355`).

**Check** at each round end (`game.gd:1932-1942`):

- Round 1 records `cookies_round_living` (delivery count), `trip_s_living` (first delivery time, snapped
  to 0.1, −1 if none) and `avg_s_living` (last time / count, −1 if none) (`game.gd:1934-1937`).
- Round 2 records the same for the hallway (`game.gd:1934-1937`).
- After round 2, PASS requires `cookies_round_living >= 1` AND `cookies_round_hallway >= 1` — one
  uncaught bot kid delivers at least one cookie via each route in two rounds (`game.gd:1939-1941`).

**Prints:** `LAB gn_run {cookies_round_living, trip_s_living, avg_s_living, cookies_round_hallway,
trip_s_hallway, avg_s_hallway, result}`.

---

## gn_win — both win paths

**Run:** `--mode=grandmas_nap --lab=gn_win` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 3 lab bots, pids 900–902 (`game.gd:630`). Host is Grandma, idle (`game.gd:1818`); startle is
disabled in this lab (`game.gd:1041-1042`). No cats. Normal target formula: 4 players, 1 IT → 3 raiders →
`target_for(3, 1)` = clamp(round(3×0.8)+2, 3, 8) = 4 (`game.gd:750-751,754-758`).

**Script:** round 1 the bots raid normally (they never freeze because Grandma never stirs,
`game.gd:1587-1592`); the kids reach 4 cookies before the 90 s clock and win the round
(`game.gd:946-948`). From round 2 on, the bots are held "still" every tick (`game.gd:1819-1821`), so no
cookies arrive and the clock runs out — Grandma wins on the clock (`game.gd:663-664`).

**Check** at each round end; judged after round 2 (`game.gd:1943-1950`):

- Each round records `r<n>_winner` ("crowd" / "it" / "none"), `r<n>_t` (elapsed, snapped to 0.1) and
  `r<n>_cookies` (`game.gd:1944-1946`).
- PASS requires (`game.gd:1948`):
  - `r1_winner == "crowd"` — the kids won round 1,
  - `r1_t < round_time` (90 s) — before the clock,
  - `r2_winner == "it"` — Grandma won round 2 on the clock.

**Prints:** `LAB gn_win {r1_winner, r1_t, r1_cookies, r2_winner, r2_t, r2_cookies, result}`.

---

## gn_scale — 12 players, two ITs

**Run:** `--mode=grandmas_nap --lab=gn_scale` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 11 lab bots, pids 900–910 → 12 players (`game.gd:631,642-646`). The host is NOT forced IT
(`gn_scale` is excluded, `game.gd:650`); with 12 players ≥ `TWO_ITS_FROM` 8 there are two ITs
(`scripts/modes/round_mode.gd:58,374-377`), each seated in its own recliner (`game.gd:729-741`). Target:
10 raiders, 2 ITs → `target_for(10, 2)` = clamp(round(10×0.8)+1, 3, 8) = 8 (`game.gd:750-751,758`). The
second jar opens (12 ≥ `JAR2_FROM` 7, `game.gd:89,709-720`). Cats spawn (this lab is not in the no-cat
list; 12 ≥ 9 players → two cats, `game.gd:804-808`). Old lab bot behaviour (`game.gd:1642-1643`).

**Pings:** every noise within an IT's hear range pings that IT and increments its `pings` counter
(`game.gd:1186-1201`). Sources include the cookie-jar clink (heard at 99 m, `game.gd:154,1316`), sprint
steps, creaks, crashes and cat noises.

**Check** at the round end (`game.gd:1951-1974`):

- `its` = `_its.size()` must be 2 (`game.gd:1952,1972`).
- `recliners` = number of existing recliner entities must be 2 (`game.gd:1953-1957,1972`).
- `target` must equal `target_for(10, 2)` (= 8) (`game.gd:1958,1972`).
- `both`: the per-IT `pings` array has exactly 2 entries and its minimum is > 0 — both ITs heard at least
  one ping (`game.gd:1960-1963,1971-1972`).
- `_ts() <= round_time + 3.0` (≤ 93 s) — the round ended on time (`game.gd:1972`).
- PASS = all five (`game.gd:1972`).

**Prints:** `LAB gn_scale {its, recliners, target, players, pings, cookies, busts, winner, grandma_won,
kids_won, house, t, result}` (`game.gd:1952-1970`).

---

## gn_rules — review 3.21 rules

**Run:** `--mode=grandmas_nap --lab=gn_rules` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).

**Setup:** 2 lab bots, pids 900–901 (`game.gd:633`). Host is Grandma; host and both bots get "still" input
(`game.gd:1739-1742`). The second jar is forced open regardless of player count (`game.gd:713`). Cat
"Biscuit" spawns (not in the no-cat list, `game.gd:804-806`). Classic house. The lab drives itself from
`_lab_rules(ts)` (`game.gd:2298-2370`), called every tick from `_lab_measure` once ts ≥ 1.0
(`game.gd:1839-1840,2300`).

**Stage A** (first tick, `game.gd:2302-2317`):

- `targets` = `[target_for(1,1), target_for(2,1), target_for(5,1), target_for(10,2), target_for(14,2)]`
  must equal `[3, 4, 6, 8, 8]` — the target formula is flat and capped (`game.gd:2304-2306`; formula
  `game.gd:750-751`). A mismatch sets `result_t = "FAIL: target formula"` (`game.gd:2305-2306`).
- Grandma's yaw is set to face `(-1.3, 1.0, -3.7)`; kid 900 is respawned at `seat + fwd * 1.4 + (0.5, 0.6, 0)`
  (within cane reach, `CANE_REACH` 2.6 m, `game.gd:98`); kid 901 at `(-1.3, 1.0, -3.7)`, in plain view
  (`game.gd:2307-2315`).

**Stage B** (0.5 s later, `game.gd:2318-2346`):

- Grandma faces kid 901, her state is forced to `"look"`, and `_cane` is called directly (`game.gd:2322-2325`).
- `cane_knocked`: kid 900's `knocked > 0` — the cane knocks (`game.gd:2326`; cane knock `game.gd:1170`).
- `cane_busted`: the `busted` count for kid 900 — must be 0; the cane never busts (`game.gd:2327`;
  comment `game.gd:1169`).
- `caned_seen`: a direct `_see` call — the caned kid must NOT be seen (he is within `SHOVE_GRACE` 1.5 s of
  being caned, so he is not "moving", `game.gd:1172,1096-1098`; `game.gd:2328-2330`).
- `in_bed_seen`: kid 901 gets `bed_until = now + 2.0` and velocity `(3, 0, 0)`; a `_see` call — a kid in
  bed must NOT be seen even while moving (`game.gd:2331-2336`; bed grace `game.gd:1097`).
- `up_moving_seen`: the same kid with `bed_until` cleared and `_shoved` erased, velocity `(3, 0, 0)`; a
  `_see` call — the same kid up and moving MUST be seen (`game.gd:2337-2342`).
- `jar2_open`: `_jar2 >= 0` and `_near_jar(JAR2 + (0.5,0,0)) == JAR2` — the second jar exists at the
  dining table and is nearable (`game.gd:2343`; jar 2 `game.gd:709-720`, `JAR2` `game.gd:128`).
- `card_sight`: the META card's "how" text contains `"(12 m)"` (int of `SIGHT_RANGE`, `game.gd:87`) —
  the card says the sight range (`game.gd:2344-2345`; card text `game.gd:54`).
- (`_see` also counts each shove/bed exemption into `lab_m["spared"]`, `game.gd:1099-1100` — recorded,
  not judged.)

**Stage C** (1.5 s after stage A, `game.gd:2347-2370`):

- `wedge_m`: the sight-wedge mesh's AABB size.z (the fan points along −z; its length), snapped to 0.1
  (`game.gd:2348-2352`; mesh built with `_fan_mesh(CONE_HALF, SIGHT_RANGE)`, `game.gd:2126-2129,2171-2181`).
- The `bad` list, each adding a failure name (`game.gd:2353-2365`):
  - "target formula" if `result_t` was set (`game.gd:2354-2355`),
  - "cane" if `cane_knocked` is false OR `cane_busted != 0` OR `caned_seen` (`game.gd:2356-2357`),
  - "bed sight" if `in_bed_seen` OR NOT `up_moving_seen` (`game.gd:2358-2359`),
  - "jar 2" if not `jar2_open` (`game.gd:2360-2361`),
  - "wedge length" if |`wedge_m` − 12.0| > 0.6 (`game.gd:2362-2363`),
  - "card" if not `card_sight` (`game.gd:2364-2365`).
- `result` = "ok" if `bad` is empty, else "FAIL: " + the joined names (`game.gd:2369`), then `lab_report()`
  (`game.gd:2370`).

**Prints:** `LAB gn_rules {targets, cane_knocked, cane_busted, caned_seen, in_bed_seen, up_moving_seen,
jar2_open, card_sight, wedge_m, spared, result}`.

---

## gn_procgen — generator + validator sweep

**Run:** `./lab.sh gn_procgen` (mapped to this mode, `lab.sh:83`) or `tools/check_game.sh` (META labs
`game.gd:69`). Seed count: env `GN_SWEEP_N`, default 100 (`game.gd:2378-2379`). (The comments at
`lab.sh:83` and `procgen.gd:30` say "200 seeds"; the code default is 100.)

**Setup:** none — this lab short-circuits `server_tick` and returns immediately (`game.gd:844-846`), so no
round is played. It is a pure sweep of `Procgen.generate` + `Procgen.judge` over seeds
`s = 1000 + i * 7919`, i = 0..n−1 (`game.gd:2399-2400`).

**What it measures per seed** (`game.gd:2399-2435`):

- Wall time of `generate(s)`; the slowest is kept (`slowest_ms`) (`game.gd:2401-2403`).
- `layout_hash` of `[rows, safe, cover]` (`game.gd:2404-2405`; md5 of a canonical string,
  `scripts/procgen/seeded.gd:99-102`).
- Determinism, for the first 12 seeds: regenerate with a second `Procgen` instance and again with the
  first; all three hashes must be equal, else the seed goes on the `nondet` list (`game.gd:2406-2410`).
- Distinct hashes (`variety`), distinct path rows (`paths`), kitchen safe-column histogram
  (`kitchen_safe_cols`), total attempts (`mean_attempts`), first-try count (`first_try_pct`), reroll
  reasons (`rerolls`, top 8) (`game.gd:2411-2418,2445-2462`).
- `Procgen.rows_ok(rows)` must be true for every seed, else `"<seed> path"` is invalid (`game.gd:2419-2420`;
  `rows_ok`: 12 columns, at most one row change per column, at least 4 changes, no row held more than 3
  columns, all three rows used — `procgen.gd:192-208`).
- Fallback seeds (generator gave up after `MAX_ATT` 40 attempts and used the classic cover,
  `procgen.gd:170-175`) are counted and skipped for judging (`game.gd:2421-2423`).
- Non-fallback seeds: `Procgen.judge(m)` must return "" — the validator passes. Judge checks: all LINKS
  connected ("doors"), no cover on a keep-rect ("keep"), no sealed standing cells ("sealed"), a route
  exists ("no_route"), pockets ≥ 2 ("pockets"), exposed metres in [3.0, 8.0] ("too_safe" / "too_exposed"),
  seen fraction in [0.78, 0.95] ("seen_low" / "seen_high") (`game.gd:2424-2427`; `procgen.gd:389-408`,
  constants `procgen.gd:41-50`).
- Running sums and min/max of `expo_m`, `pockets`, `seen_frac`, `route_m`, cover piece count
  (`game.gd:2428-2435`).
- The classic house (`generate(0)`) is measured too, including the whole fort→jar trip
  (`measure(..., true)`: `trip_m`, `trip_expo_m`), and the trips of the first 10 generated houses — these
  are reported, not judged (`game.gd:2383-2384,2438-2452`).

**Fail conditions** (each appends to the `FAIL` string, `game.gd:2463-2475`):

- Any nondeterministic seed (first 5 listed) (`game.gd:2464-2465`).
- Any invalid seed — bad path rows or a failing judge (first 5 listed) (`game.gd:2466-2467`).
- Fallbacks > n × 0.02 — "max 2%" of seeds may fall back to the classic room (`game.gd:2468-2469`).
- The classic house fails its own validator — "recalibrate" (`game.gd:2470-2471`).
- Distinct houses < n − fallbacks — "only %d distinct houses" (variety) (`game.gd:2472-2473`).

**Prints:** `LAB gn_procgen {seeds, first_try_pct, mean_attempts, fallbacks, invalid, nondeterministic,
variety, paths, kitchen_safe_cols, cover_kinds, pieces_mean, classic {expo_m, pockets, seen_frac, route_m,
judge, sealed, doors, trip_m, trip_expo_m}, gen_trips_m_expo, gen_mean {...}, gen_min {...}, gen_max {...},
sweep_s, per_seed_ms, slowest_ms, rerolls, FAIL?}` (`game.gd:2445-2476`).

---

## gn_seed_net — host and late joiner build the same house

**Run:** `./lab.sh gn_seed_net` (mapped, `lab.sh:83`) or `tools/check_game.sh` (META labs `game.gd:69`).

**Setup:** the host builds a *generated* house: this lab is in `PROCGEN_LABS`, so the lab rule "labs get
seed 0" does not apply and `LevelSeed.pick` falls through to a random seed 1..999999
(`game.gd:295,300`; `scripts/procgen/level_seed.gd:43-48,72-75`). `server_tick` short-circuits to
`_lab_seed_tick` (`game.gd:847-849`).

**Clients** (`game.gd:2486-2505`):

- Client 0 is spawned immediately; once it has joined (more than one body, or a report arrived), `t_join`
  is recorded; 10 s after that, client 1 — the late joiner — is spawned (`game.gd:2490-2494,2504-2505`).
- Each client is a real process: `--headless --fixed-fps 60 --log-file user://lab_gnseed<i><tag>.log --
  --join=127.0.0.1 --port=<host port> --name=Seed<i> --lab=gn_seed_client` (`game.gd:2496-2503`; the log
  tag is `_lab_<port>` in labs, `scripts/wallet.gd:30-38`).
- Client side: once its `level_seed` is known, it sends `rpc_id(1, "_lab_seed_rep", level_seed,
  layout_hash, built_hash)` exactly once (`game.gd:2021-2022,2543-2547`). The RPC is `any_peer`, reliable;
  the server stores `[seed, layout_hash, built_hash]` per sender, only in this lab (`game.gd:2536-2539`).
- The lab ends when 2 reports are in, or after 300 s of game time AND 300 s of wall clock; the clients are
  then killed (`game.gd:2506-2509`).

**Checks** (`game.gd:2510-2526`), each appending to the failure list:

- The host's `level_seed` must be > 0 — "the host built the classic house (want a generated one)"
  (`game.gd:2511-2512`).
- At least 2 clients must have reported — "only %d of 2 clients reported" (`game.gd:2513-2514`).
- Per client report (`game.gd:2515-2522`):
  - the client's seed must equal the host's `level_seed` — "client %d got seed %d, not %d";
  - the client's `layout_hash` must equal the host's — "client %d generated another house"
    (host hash: md5 of `[seed, path_rows, kitchen_safe, cover]`, `game.gd:332`);
  - the client's `built_hash` must equal the host's — "client %d built other colliders"
    (host hash: md5 of `[built cover, creak rects]`, `game.gd:333`).
- Each client's log file must contain no "SCRIPT ERROR" — "client script errors (%s)" (`game.gd:2523-2526`).

**Prints:** `LAB gn_seed_net {house, layout (first 8 chars), built (first 8), clients, late_join_at_s,
cover, path, kitchen_safe, client_1, client_2, FAIL?}` (`game.gd:2527-2533`).

---

## gn_bots — full bot match

**Run:** `--mode=grandmas_nap --lab=gn_bots` (META labs `game.gd:69`; via `tools/check_game.sh:56-58`).
Player count: `--gn-lab-n=N` (N includes the host), default 6 (`game.gd:632`).

**Setup:** N players total (host + N−1 lab bots, `game.gd:632,642-646`). The host is NOT forced IT
(`gn_bots` is excluded, `game.gd:650`), so ITs rotate normally among all players. The full bot AI runs
(not the old lab behaviour — `_old_bot_lab` excludes `gn_bots`, `game.gd:1642-1643`): bot kids raid with
reaction-time freezing (`game.gd:1593-1610`), bot Grandmas aim at pings and cane (`game.gd:1670-1713`).
The match is the normal best of 3 (`ROUNDS` 3, `scripts/modes/round_mode.gd:51`; `round_count()` 3 in a
lab with no settings, `scripts/modes/round_mode.gd:397-400`).

**Recording** at every round end (`game.gd:1915-1922`): `players`, `target`, `r<n>` =
"<who> <cookies>/<target> cookies, <t> s", `kid_rounds`, `grandma_rounds`. After the last round
(`round_n >= ROUNDS`): `cookies` = `_tot_cookies`, `busts` = `_tot_busts`, `match_winners` count
(`game.gd:1923-1926`).

**Check** after the final round (`game.gd:1927-1930`):

- PASS requires `_tot_cookies >= 3` AND `_tot_busts >= 1` — across the match, the bot kids really deliver
  at least 3 cookies and the bot Grandmas really bust at least one kid.
- Otherwise `result = "FAIL"` with the message "bot kids should bring cookies home and bot Grandmas should
  catch somebody" (`game.gd:1928-1930`).

**Prints:** `LAB gn_bots {players, target, r1, r2, r3, kid_rounds, grandma_rounds, cookies, busts,
match_winners, result, FAIL?}`.

---

## grandmas_nap_settings — pre-match settings change the game

**Run:** `--mode=grandmas_nap --lab=grandmas_nap_settings` (META labs `game.gd:69`; via
`tools/check_game.sh:56-58`). It is not in lab.sh's default list, and lab.sh's `*_settings` mapping does
not include it (`lab.sh:87`); the generic `mode_settings_lab.gd` does not handle it either
(`scripts/mode_settings_lab.gd:12-27,38-39`).

**Setup:** the generic round-settings lab (`scripts/modes/round_settings_lab.gd`), started by
`round_mode.server_tick` when `Net.lab == "<meta id>_settings"` (`scripts/modes/round_mode.gd:444-447`).
It waits 0.5 s, then runs (`scripts/modes/round_settings_lab.gd:30-38`). The mode's settings rows are
level / it / rounds / bots (`games/grandmas_nap/game.gd:62-67`); the lab prints them as `rows`
(`scripts/modes/round_settings_lab.gd:59-65`). Values go into the server's pre-match settings store
(`scripts/modes/round_settings_lab.gd:45-50`).

**Checks** (each `_check` records the value and appends to `fails` on failure,
`scripts/modes/round_settings_lab.gd:53-56`):

- ROUNDS row (`_rounds`, `scripts/modes/round_settings_lab.gd:95-121`), with the match state faked to
  "someone has won 2 rounds" (round_n = 3 for 1 vs All, round_wins {1: 2}, team_wins [2, 0],
  `:97-103`):
  - `rounds_default`: `round_count() == 3` (`:96`).
  - `best_of_3_decided`: with rounds = 3, `_match_decided()` is true (`:104-105`; 1 vs All decides when
    round_n ≥ round_count, `scripts/modes/round_mode.gd:548-552`).
  - `best_of_5_goes_on`: with rounds = 5, `_match_decided()` is false (`:106-107`).
  - `hud_of_5`: the HUD's first "ROUND ..." line contains "of 5" (`:108-110`; the line is built at
    `scripts/modes/round_mode.gd:638`).
  - `one_round_decided`: with rounds = 1 and round_n = 1 (one win), `_match_decided()` is true (`:111-115`).
  - `best_of_3_goes_on_after_1`: with rounds = 3 and the same state, `_match_decided()` is false (`:116-117`).
  - The faked state is restored afterwards (`:118-121`).
- IT row (`_it`, `scripts/modes/round_settings_lab.gd:124-144`), with fake turn counts: #7001 = 0,
  #7002–7004 = 50 (`:126-129`):
  - `it_fair_fewest_first`: with it = "fair", `_it_order([7001..7004])[0] == 7001` in all 30 draws
    (`:130-135`; ordering `scripts/modes/round_mode.gd:384-394`).
  - `it_random_others_first`: with it = "random", the number of 40 draws whose first IT is NOT 7001 must
    be > 0 AND < 40 (`:136-141`).
  - The turn counts are restored (`:142-144`).
- LEVEL row: the store gets level = 4242 (`:15,71-73`), then the mode is reloaded the way the pre-match
  does it (`prematch.switching = true`, `request_mode`, `:87-92`). After the reload
  (`_after_reload`, `:147-165`):
  - `reloaded`: true (`:152`).
  - `level_seed_4242`: the mode's `level_seed` == 4242 (`:153-159`; the mode's variable
    `games/grandmas_nap/game.gd:225`, fed by `level_seed_for`, `scripts/modes/round_mode.gd:411-418`).
  - (This mode has no difficulty or round_time rows, so those checks do not run, `:74-83,160-164`.)
- `ok` = no fails; `FAIL` lists them (`:168-173`).

**Prints:** `LAB grandmas_nap_settings {rows, rounds_default, best_of_3_decided, best_of_5_goes_on,
hud_of_5, one_round_decided, best_of_3_goes_on_after_1, it_fair_fewest_first, it_random_others_first,
reloaded, level_seed_4242, ok, FAIL?}`.

---

## round_leave — a leaver is purged (generic round-machine lab)

**Run:** `./lab.sh round_leave` — mapped to this mode (`lab.sh:77`; it is in lab.sh's default scenario
list, `lab.sh:91`). Command line per `lab.sh:93` with `--mode=grandmas_nap --lab=round_leave`.

**Setup:** the generic round lab (`scripts/modes/round_lab.gd`) is created by `round_mode._next_round`
(`scripts/modes/round_mode.gd:330-333`). It sets `lab_quiet = true` so the mode's `round_tick` never runs
(`scripts/modes/round_lab.gd:31`; `scripts/modes/round_mode.gd:462-463`), shortens the round clock to
20.0 s (`scripts/modes/round_lab.gd:32`) and spawns 3 bots, pids 900–902 (`:40-41,51-53`). 4 players;
the IT is picked normally (not forced — `_forced_it` returns 0 for non-`gn_` labs,
`games/grandmas_nap/game.gd:649-652`). The mode's own hook is `recompute_target` → `_calc_target`
(`games/grandmas_nap/game.gd:746-747`).

**Scenario** (`_leave`, `scripts/modes/round_lab.gd:187-210`):

1. Wait for phase "play" (`:188`).
2. `crowd` = the non-IT players; `leaver` = the highest pid ≥ 900 in the crowd (`:189-193`).
3. `end_round(crowd)` — the crowd wins round 1 (+1 point each, `scripts/modes/round_mode.gd:212-213`)
   (`:194`).
4. Wait for phase "play" again (round 2) (`:195`).
5. Remember the mode's `target` (`t_before`), give the leaver 3 points, and set `target` to the sentinel
   999 so a recompute must replace it (`:196-199`).
6. `game._on_player_left(leaver)` — despawns the body and calls `mode.on_player_left`
   (`scripts/game.gd:343-350`), which erases the leaver from round_points / round_wins / _round_ids /
   _benched / _helper_tags / _sd_tied / _ot_tied / _last_winners and calls `recompute_target`
   (`scripts/modes/round_mode.gd:317-327`).

**Checks** (`_check` records the value; failure appends to `fails`, `scripts/modes/round_lab.gd:68-71`):

- `purged_round_points`: `round_points` no longer has the leaver (`:202`).
- `purged_round_wins`: `round_wins` no longer has the leaver (he won round 1) (`:203`).
- `target_recomputed`: the new `target` != 999 AND ≤ `t_before` (`:204-206`). (After the leaver: 3
  players, 1 IT → 2 raiders → `target_for(2, 1)` = 4; before: 4.)
- `winners_connected`: `end_round(crowd)` is called again with the stale list that still contains the
  leaver; `_last_winners` must not contain him (`:207-208`; `end_round` filters winners by `_live` and
  `in_round`, `scripts/modes/round_mode.gd:205`).
- Wait for phase "done" (max 60 s) (`:209`).
- `match_winners_connected`: `match_winners()` must not contain the leaver AND must not be empty (`:210`).
- `ok` = no fails; `FAIL` lists them (`:108-116`).

**Prints:** `LAB round_leave {purged_round_points, purged_round_wins, target_recomputed,
winners_connected, match_winners_connected, ok, FAIL?}`.

---

## bots_grandmas_nap / bots_off_grandmas_nap — filler bots on / off

**Run:** `./lab.sh bots_grandmas_nap` and `./lab.sh bots_off_grandmas_nap` — both are in lab.sh's default
scenario list (`lab.sh:91`); `mode_of` strips the `bots_` / `bots_off_` prefix to pick the mode
(`lab.sh:8-9`).

**Setup** (`scripts/bots_lab.gd`, added by `scripts/game.gd:118-121`): the host plays alone (peer 1,
idle). `Net.short_rounds` is forced true for `bots_*` labs (`scripts/game.gd:94-95`), which caps the round
clock at 12 s (`scripts/modes/round_mode.gd:308-309`) and skips the pre-match screen
(`scripts/prematch.gd:41`).

- `bots_grandmas_nap`: BOTS setting "on" (`scripts/bots.gd:38,56-66`). This mode is not in `NATIVE`
  (`scripts/bots.gd:30-31`), so the generic filler runs: up to `max(FILL_TO 4, game minimum 3)` = 4
  players → 3 filler bots, pids 800–802 (`scripts/bots.gd:27-28,98-124`), driven every tick by the mode's
  `bot_input` (`scripts/bots.gd:128-140`; `games/grandmas_nap/game.gd:1510-1516`).
- `bots_off_grandmas_nap`: a `bots_off` lab forces the BOTS setting "off" (`scripts/bots.gd:64-65`), so
  `fill_ok()` is false and no filler is spawned (`scripts/bots.gd:80-81,104`).

**Checks** (`scripts/bots_lab.gd:78-99`):

- `bots_off`: over 25 s, no bot body (a player not in `Net.players`) may ever appear — fail
  "bots appeared with BOTS OFF (%d)" if `bots_max > 0` (`:59-61,84-86`).
- `bots_on`:
  - `bots_max >= 1` — fail "no bots" (`:90-91`);
  - `moved_m` = the largest horizontal distance any bot moved from its position at t = 4 s, must be
    ≥ 1.5 m — fail "bots didn't move (%.2f m)" (`:63-70,92-93`);
  - the match must reach the "results" state within `END_BY` 225 s — fail "the match didn't end in 225 s"
    (`:15,71-75,94-95`; this mode is not in `LONG_OK`, `:14`).

**Prints:** `LAB bots_grandmas_nap {setting, mode, ended_s, bots_max, moved_m, fillers, FAIL?}` and
`LAB bots_off_grandmas_nap {setting, mode, bots_max, FAIL?}` (`:29-30,54,72,83-98`).

---

## walls_grandmas_nap — wall audit (generic)

**Run:** `./lab.sh walls_grandmas_nap` works via the `walls_*` mapping (`lab.sh:74`) but the name is not
in lab.sh's default scenario list (`lab.sh:91`). `tools/wall_audit.sh` runs the same audit as `--lab=walls`
for every game folder including this one (`tools/wall_audit.sh:8-14,20`). The audit node is added when
`Net.lab == "walls"` or begins with `"walls_"` (`scripts/game.gd:97-100`).

**Setup** (`scripts/wall_audit.gd`): after a 5 s settle (`SETTLE_T`, `:14,43-45`), the mode is paused
(`game._state = "intro"`, `:50-53`). The play area comes from the mode's hard walls: this mode declares
one area via `wall_in(Vector3(-24.5, -3, -18), Vector3(23.5, 0, 14))` (`games/grandmas_nap/game.gd:247`;
`wall_in` adds a 45 m-tall AABB to `play_areas`, `scripts/modes/mode.gd:227-244`). The host player is
flung from its spawn (+0.3 m up) and from the middle of every walled area (here: one), in 16 directions
(`:108-120`), at 32 m/s outward + 15 m/s up (`:11-12,163`), knocked flat for the flight (`:161`), tracked
3.2 s per fling (`:13,82`). A jump of more than 6 m in one tick means the mode moved the player (fall
respawn): the fling ends and is counted as `reset` (`:60-64`).

**Checks** (`:71-80,182-194`):

- `out`: flings that ended outside the play area (the AABB grown by 0.6 m) — must be 0 (`:72-75,192`).
- `fell`: went under the mode's `kill_y` (−6.0, `games/grandmas_nap/game.gd:241`); `fell_out` (fell AND
  outside) must be 0 (`:76-80,192`).
- PASS = `out == 0 and fell_out == 0` (`:192`); otherwise the line is printed with a "FAIL " prefix
  (`:193`).

**Prints:** `LAB walls_grandmas_nap {mode, bounds ("walls"), box, out, fell, fell_out, reset, max_d, esc}`
(`:186-193`; `esc` lists up to 6 escapes, 40 with `WALLS_ALL`).

---

## smoke — the whole match with bots (run by check_game.sh)

**Run:** `tools/check_game.sh grandmas_nap` runs `--lab=smoke` first (`tools/check_game.sh:44`). It is not
in lab.sh's default list.

**Setup** (`scripts/modes/round_mode.gd:678-713`): 3 bots, pids 900–902 (`:310-311,685-691`); the host and
all bots are driven by `bot_input` every tick (`:694-700`; this mode dispatches raider vs IT AI,
`games/grandmas_nap/game.gd:1510-1516`). Full 90 s rounds (`ROUND_TIME`, `games/grandmas_nap/game.gd:76`),
best of 3. The mode copies the running cookie and bust totals into the smoke record at every round end
(`games/grandmas_nap/game.gd:918-920`); the base records rounds and per-round winner counts
(`scripts/modes/round_mode.gd:207-209`).

**Checks** (`scripts/modes/round_mode.gd:701-713`):

- The match must end: when the phase reaches "done" (or post with the match decided), the lab records
  `winners` (match winner count), `t`, `results_chars`, prints `LAB smoke {...}` and quits (`:701-709`).
- The FFA-only rule "the match ended with 0 or >2 winners" does not apply to this mode (1 vs All)
  (`:704-705`).
- FAIL "the match never ended (%.0f s)" if the bot clock exceeds
  `(round_count + 1) * (round_time + COUNTDOWN + POST) + OVERTIME_MAX + 30` = 4 × 96 + 20 + 30 = 434 s
  (`:710-713`; constants `scripts/modes/round_mode.gd:52-55`).
- `tools/check_game.sh` additionally requires the `LAB smoke` line to exist and contain no "FAIL"
  (`tools/check_game.sh:47-52`) and no SCRIPT ERROR (`:53`).

**Prints:** `LAB smoke {rounds, round_winners, winners, t, results_chars, cookies, busts}`.