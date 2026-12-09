> Draft by the local model (unreviewed line by line). Citations were machine-checked against the code at the time and spot-checked; a few line numbers may be off by several lines. Re-read the code before porting.

# prop_hunt (JUST A LAMP) — lab test specification

Every lab scenario for the `prop_hunt` mode ("JUST A LAMP", `games/prop_hunt/game.gd`: id `prop_hunt`,
"1 vs All", 3–16 players, best of 3 — `game.gd:52-58`), described from the code as it stands. Nothing here
is judged or changed; each check is stated with its exact numbers and the file:line where it lives.

## Where the labs are

- META `"labs"` list (`games/prop_hunt/game.gd:81`): `ph_disguise`, `ph_wrong`, `ph_tag`, `ph_taunt`,
  `ph_hide`, `ph_match`, `ph_rules`, `ph_procgen`, `ph_step`, `ph_bots`, `prop_hunt_settings`.
- `lab.sh` scenarios that run in this mode: `ph_procgen` (`lab.sh:82` maps it to mode `prop_hunt`),
  `bots_prop_hunt` (`lab.sh:9`, the `bots_*` rule) and `hitbox_fit_prop_hunt` (`lab.sh:64`, the
  `hitbox_fit_*` rule). All three are in the scenario list at `lab.sh:91`.
- There are **no `*_lab.gd` files** in `games/prop_hunt/`: every `ph_*` lab is a function inside
  `games/prop_hunt/game.gd`, dispatched on `Net.lab` (`game.gd:577-590`, `game.gd:2102-2181`,
  `game.gd:2217-2274`, `game.gd:2277-2356`, `game.gd:2374-2455`, `game.gd:2461-2582`). The shared labs
  (`prop_hunt_settings`, `bots_prop_hunt`, `hitbox_fit_prop_hunt`) live in `scripts/`.
- `Net.lab` is set from `--lab=SCENARIO` (`scripts/main.gd:60`, `scripts/net.gd:39`).

## How a lab is run

Two harnesses:

1. `tools/check_game.sh prop_hunt` — the add-on checker. It runs `smoke` first
   (`tools/check_game.sh:44`), then every lab in META "labs" (`tools/check_game.sh:56-58`). Each run is
   `timeout 800 godot --headless --path . --fixed-fps 60 -- --host --port="$PORT" --name=Check --mode=prop_hunt --lab=<lab>`
   (`tools/check_game.sh:36-39`; PORT = `LAB_PORT`, default 7899, `tools/check_game.sh:14`).
   A lab passes when it prints a `LAB <lab> ...` line containing no "fail" (case-insensitive) and no
   SCRIPT ERROR appears (`tools/check_game.sh:59-63`).
2. `./lab.sh <scenario>` — for `ph_procgen`, `bots_prop_hunt`, `hitbox_fit_prop_hunt`:
   `timeout 240 godot --headless --path . --fixed-fps 60 -- --host --port="${LAB_PORT:-7799}" --name=Lab --mode=prop_hunt --lab=<scenario>`
   (`lab.sh:92-93`; 240 s is the default timeout, `lab.sh:92`).

Reporting: the mode labs finish through `lab_report()` (`scripts/modes/mode.gd:721-729`): keys starting
with `_` are dropped, floats are rounded to 2 decimals, one line `LAB <lab> {json}` is printed, and the
game quits. `bots_prop_hunt` and `hitbox_fit_prop_hunt` print their own `LAB` line and quit
(`scripts/bots_lab.gd:98-99`, `scripts/hitbox_audit.gd:562-563`); `smoke` prints `LAB smoke ...`
(`scripts/modes/round_mode.gd:707-713`).

Debug flags that exist for screenshots but touch labs: `--ph-bots=N`, `--ph-it=host|client|bots`,
`--ph-auto`, `--ph-kind=<id>`, `--ph-headstart=S`, `--ph-host-bot`, `--ph-me=<kind>@<x>,<z>`
(`game.gd:43-45`, read via `_arg`, `game.gd:519-525`). Two of them matter to labs: `--ph-headstart=S`
overrides the lab head start (`game.gd:585-586`) and `--ph-lab-n=N` sets the `ph_bots` player count
(`game.gd:581`).

## What every lab shares

Setup in `server_start` (`games/prop_hunt/game.gd:575-599`):

- `round_time` = the pre-match ROUND TIME setting (default 90 s) (`game.gd:576`, `game.gd:77`).
- Lab bots (`_lab_bots`, `game.gd:601-606`) spawn as players 900, 901, ... at prop spots
  (`_prop_spot`, `game.gd:541-542`): 1 bot for `ph_disguise`/`ph_wrong`/`ph_tag`/`ph_hide`/`ph_step`,
  2 for `ph_taunt`/`ph_rules`, 7 for `ph_match`, 7 (or `--ph-lab-n=N` → N−1) for `ph_bots`
  (`game.gd:577-582`).
- Head start is 3.0 s for `ph_disguise`, `ph_wrong`, `ph_tag`, `ph_hide`, `ph_taunt`, `ph_rules`,
  `ph_step` (`game.gd:583-584`); `--ph-headstart=S` overrides it (`game.gd:585-586`).
- `ph_hide`: `round_time = head start + 25` (`game.gd:587-588`). `ph_taunt`: `round_time = head start + 66`
  (`game.gd:589-590`).
- Forced hunters (`_forced_its`, `game.gd:608-620`): `ph_wrong`/`ph_tag`/`ph_rules` → the host (peer 1);
  `ph_disguise`/`ph_hide`/`ph_step` → bot 900; `ph_taunt` → bot 901. `ph_match`/`ph_bots` are not forced:
  the base class picks IT (`scripts/modes/round_mode.gd:374-381`); with 8 players there are 2 ITs
  (`TWO_ITS_FROM := 8`, `round_mode.gd:58`, `round_mode.gd:376`).
- House seed: inside a lab the seed is 0 (the classic `LAYOUT`, `game.gd:180-216`) unless the lab is in
  `PROCGEN_LABS := ["ph_procgen", "ph_bots"]` (`game.gd:726`; rule 4, `scripts/procgen/level_seed.gd:72-75`),
  which get a random seed (`level_seed.gd:43-48`). Round 1 uses the match seed as is, later rounds derive
  one (`game.gd:707-710`).
- Bot skill: real `BotBrain.skill` only in `ph_bots`; every other `ph_` lab forces 0.7
  (`game.gd:1785`, `game.gd:1868`). In `ph_step`/`ph_disguise` the hunter bot stands still
  (`game.gd:1869-1871`).
- While props hide (countdown + head start), hunters are held frozen on the driveway count spots
  (`_hold_hunters`, `game.gd:851-865`; spots `_count_spot`, `game.gd:536-538`).
- Round end: all props tagged → the hunters win (`game.gd:1058-1060`); the clock ran out → every prop
  still unfound wins (`timeout_winners`, `game.gd:631-636`). `end_round` calls `_lab_round_end`
  (`game.gd:1028-1037`).
- Counters the labs read, all in `lab_m`: `disguises` per `_disguise` call (`game.gd:980`), `wrong` +
  `last_stun` per wrong grab (`game.gd:1090-1091`), `tags` per tag (`game.gd:1112`), `_taunts` =
  [pid, play time, on purpose] per taunt (`game.gd:1147-1149`), `scrapes` (`game.gd:1174`), `ball_hits`
  (`game.gd:1202`), `ball_misses` (`game.gd:1220`), `bot_balls` per bot ball throw (`game.gd:1934`),
  `seen_moving` (`game.gd:2004`).

Kind indices used below (`enum`, `game.gd:156`): CHAIR=0, PLANT=4, FRIDGE=6, BUCKET=12, CONE=13, GNOME=15,
MICROWAVE=18. Kind data (size / mass / speed): `game.gd:135-154` — chair mass 12.0, speed 0.95
(`game.gd:136`); plant mass 14.0, speed 0.9 (`game.gd:140`); fridge mass 90.0, speed 0.55 (`game.gd:142`);
bucket speed 1.05 (`game.gd:148`); cone speed 1.0 (`game.gd:149`); gnome speed 1.0 (`game.gd:151`);
microwave speed 1.0 (`game.gd:154`); box speed 1.0 (`game.gd:141`).

## ph_disguise

Become a chair, change into a plant, lock; collider + speed + client visual.

**Run:** `--mode=prop_hunt --lab=ph_disguise` (META labs; `tools/check_game.sh`).

**Setup:** 1 bot (900), the idle hunter (`game.gd:578`, `game.gd:611`, `game.gd:1869-1871`); head start
3.0 s (`game.gd:583-584`); round_time 90 s. The host is scripted by `_lab_drive` (`game.gd:2112-2132`),
with t = play time:

- t < 0.6: respawn the host at (-1.4, 0.95, -3.6) (`game.gd:2117-2118`).
- 0.6 ≤ t < 1.4: aim at the real chair at (-1.4, 0, -5.55) (`game.gd:2116`, `game.gd:193`); press {use}
  (button 8) at t > 1.0 (`game.gd:2120`) → `_try_disguise` (`game.gd:893-894`, `game.gd:920-929`).
- 3.0 < t < 3.1: respawn at (1.6, 0.95, -2.4) (`game.gd:2121-2122`).
- 3.3 < t < 4.2: aim at the real plant at (2.4, 0, -1.8) (`game.gd:2124`, `game.gd:195`); {use} at t > 3.8
  (`game.gd:2125`).
- 5.0 < t < 5.6: walk with move (-1, 0) until t = 5.5, then stop (`game.gd:2126-2127`).
- 5.6 < t < 6.0: press {grab} (button 2) at t < 5.8 → locks the prop (`game.gd:2128-2129`, `game.gd:895-896`).
- t > 6.2: push move (0, 1) — this should do nothing while locked (`game.gd:2130-2131`; locked props get
  zero move and no jump, `game.gd:910-914`).

**Measurements** (`_lab_measure`, `game.gd:2223-2251`):

- t > 2.6 (`game.gd:2226-2232`): `first` = the kind the host is now (`"chair"` expected, else `"none"`);
  `collider` = the disguise collider's bounding-box size if it is a ConvexPolygonShape3D, else `"capsule"`
  (`_shape_size`, `game.gd:933-939`; the shape is the kind's box, 5% narrower, with chamfered bottom edges,
  `disguise_shape`, `game.gd:984-999`); `body_hidden` = the player's `_visual` exists and is not visible;
  `look_built` = the host has a node named `Disguise`; `synced_kind` = the kind in the client state packet
  (`_cl_kind`, `game.gd:1360-1362`; packet `"d"`, `game.gd:1259-1260`).
- t > 4.8 (`game.gd:2233-2238`): `second` (expected `"plant"`), `synced_kind2`, `collider2`, and `_p0` =
  the host's position.
- t > 5.45 (`game.gd:2239-2240`): `plant_walk_mps` = the host's horizontal speed.
- t > 6.2 (`game.gd:2241-2243`): `locked` = the host is in `_locked` and its Y angular axis is locked
  (`_set_lock`, `game.gd:1015-1025`); `_p1` = position.
- t > 7.5 (`game.gd:2244-2245`): `moved_while_locked_m` = the flat distance from `_p1`.

**Checks** (all must hold, `game.gd:2246-2248`):

1. `first == "chair"` (`game.gd:2246`).
2. `second == "plant"` (`game.gd:2247`).
3. `body_hidden` is true (`game.gd:2246`).
4. `look_built` is true (`game.gd:2246`).
5. `synced_kind == CHAIR` (0) (`game.gd:2247`).
6. `synced_kind2 == PLANT` (4) (`game.gd:2247`).
7. `locked` is true (`game.gd:2247`).
8. `moved_while_locked_m < 0.15` (`game.gd:2248`).
9. `plant_walk_mps > 3.5` and `plant_walk_mps < 5.2` (`game.gd:2248`).

On any failure: `FAIL: "disguise / sync / lock didn't work"` (`game.gd:2249-2250`), then report.

**Prints:** `LAB ph_disguise {first, collider, body_hidden, look_built, synced_kind, second, synced_kind2,
collider2, plant_walk_mps, locked, moved_while_locked_m, disguises, ...}` (`game.gd:2251`).

## ph_wrong

Grabbing real scenery stuns the hunter; nobody is tagged.

**Run:** `--mode=prop_hunt --lab=ph_wrong` (META labs).

**Setup:** 1 bot (900); the host is the hunter (`game.gd:610`); head start 3.0 s. Bot 900: while it is
neither disguised nor found, it is respawned at (-8.0, 0.95, 4.0), disguised as CHAIR and locked
(`game.gd:2136-2139`) — a decoy the hunter must not grab. Host: at ht < 0.1 (ht = play time − head start)
respawn at (-2.0, 0.95, -3.6) (`game.gd:2142-2143`); then walk toward the real chair at (-2.6, 0, -5.55)
(`game.gd:2145`, `game.gd:193`) at 0.4 stick speed while more than 1.0 m away, aiming at it, and press
{grab} (button 2) during 0.6 < ht < 0.9 (`game.gd:2146-2149`).

The wrong grab itself: `_tick_checks` (`game.gd:1064-1077`) sees the hunter holding something with meta
`decoy` → `_wrong` (`game.gd:1076-1077`): miss count +1; stun = min(STUN_BASE 1.5 + STUN_STEP 0.75 ×
earlier misses, STUN_MAX 4.5) (`game.gd:101-103`, `game.gd:1082-1086`) — 1.5 s on the first miss; buzz
sound, dust puff, "JUST A CHAIR" message; `wrong` += 1 and `last_stun` = stun (`game.gd:1087-1091`).

**Checks** (`_lab_measure`, `game.gd:2252-2261`), reported once `_released` and ht > 2.2 (`game.gd:2253`):

- Recorded: `host_found_anything` = found.size() (`game.gd:2254`); `holding` = the host still has a grab
  target (`game.gd:2255`).
- While ht ≤ 2.2, every tick with `host.knocked > 0.5` sets `_stunned` = true and `stunned_s` = the
  largest knocked seen so far (snapped to 0.01) (`game.gd:2259-2261`).
- FAIL when (`game.gd:2256-2257`): `wrong != 1` (the real chair must have been grabbed exactly once), or
  `_stunned` was never seen (the hunter must have been knocked for more than 0.5 s), or `found.size() != 0`
  (nobody may be tagged). Message: "grabbing a real chair should stun the hunter once and tag nobody".

**Prints:** `LAB ph_wrong {host_found_anything, holding, wrong, last_stun, stunned_s, ...}`
(`game.gd:2258`).

## ph_tag

Grabbing a disguised prop tags it; the hunter wins the round.

**Run:** `--mode=prop_hunt --lab=ph_tag` (META labs).

**Setup:** as ph_wrong, except bot 900 stands at (-2.0, 0.95, -4.75) (`game.gd:2137`) and the host walks
to the bot's position instead of a fixed point (`game.gd:2145`). The grab must tag the disguised bot.
A tag (`_tag`, `game.gd:1094-1113`) undisguises the prop, knocks it 0.6 s, pops it up, dings, announces
it, and adds it to `found`. With the only prop tagged, the round ends immediately with the hunters as
winners (`game.gd:1058-1060`).

**Checks:**

- Timeout fail (`_lab_measure`, `game.gd:2262-2265`): if the round is still running at ht > 6.0,
  `FAIL: "the hunter never tagged the disguised prop"` and report. (Reaching this point means no tag
  happened, since a tag ends the round — `game.gd:1058-1060`.)
- Round-end checks (`_lab_round_end`, `game.gd:2280-2286`): `winner` = "hunter" if the IT won, else
  "props" (`game.gd:2281`); `found` = found.size() (`game.gd:2282`); `tag_s_after_release` = play time −
  head start, snapped to 0.01 (`game.gd:2283`). FAIL when (`game.gd:2284-2285`): the IT did not win, or
  `found.size() != 1`, or `wrong != 0`, or bot 900 is still disguised (`_disg.has(900)` — a tag
  undisguises, `game.gd:1101-1102`). Message: "a grab on the disguised prop didn't tag it / win the
  round".

**Prints:** `LAB ph_tag {winner, found, tag_s_after_release, wrong, tags, ...}` (`game.gd:2286`).

## ph_taunt

Taunts fire on their own, faster for the last prop.

**Run:** `--mode=prop_hunt --lab=ph_taunt` (META labs).

**Setup:** 2 bots (900, 901) (`game.gd:579`); bot 901 is the hunter (`game.gd:612`); head start 3.0 s
(`game.gd:583-584`); round_time = 3 + 66 = 69 s (`game.gd:589-590`). At play start the host is
auto-hidden as a CHAIR (`auto_hide`, `game.gd:2155-2156`, `game.gd:1766-1775`) and bot 900 as a GNOME
(`game.gd:2157-2159`). At ht > 42.0 the lab tags bot 900 (by 901) and records `tagged_at` = play time
snapped to 0.01 (`game.gd:2160-2162`) — after that the host is the last prop.

The rule under test: every prop taunts on its own every TAUNT_T = 20 s (`game.gd:97`), every TAUNT_FAST =
10 s for the last quarter of props alive or in the last LATE_T = 20 s (`game.gd:98-99`; `_taunt_gap`,
`game.gd:1116-1121`); each timer starts at randf_range(8, 20) (`game.gd:979`, `game.gd:1050-1051`), is
capped at the current gap and reset to it after each taunt (`game.gd:1124-1133`, `game.gd:1144`); every
taunt is logged as [pid, play time, on purpose] (`game.gd:1147-1149`).

**Checks** (`_lab_round_end`, `game.gd:2296-2319`):

- `host_taunts_at` = the host's taunt times; `bot_taunts_at` = bot 900's (`game.gd:2298-2301`).
- `gaps_before` = the differences between consecutive host taunts before `tagged_at` (snapped to 0.01)
  (`game.gd:2302-2306`, `game.gd:2310`); `gaps_after` = the same after (`game.gd:2303`, `game.gd:2307-2309`,
  `game.gd:2311`).
- Pass requires (`game.gd:2312`): at least 1 host taunt before the tag, at least 1 bot taunt, at least 2
  host taunts after the tag, and the host is among the round's winners (the round ends at the buzzer with
  the still-hidden host winning, `game.gd:631-636`).
- Every `gaps_before` entry is within 0.3 s of 20 (`game.gd:2313-2314`).
- Every `gaps_after` entry is within 0.3 s of 10 (`game.gd:2315-2316`).
- FAIL message: "taunts should fire every 20 s, every 10 s for the last prop" (`game.gd:2318`).

**Prints:** `LAB ph_taunt {host_taunts_at, bot_taunts_at, gaps_before, gaps_after, FAIL?, ...}`
(`game.gd:2319`).

## ph_hide

A still, locked prop next to its cluster survives a hunter circling 3 m away and wins.

**Run:** `--mode=prop_hunt --lab=ph_hide` (META labs).

**Setup:** 1 bot (900), the hunter (`game.gd:578`, `game.gd:611`); head start 3.0 s; round_time = 3 + 25 =
28 s (`game.gd:587-588`). At play start the host is auto-hidden as a CHAIR next to the patio table cluster
(`auto_hide(host, CHAIR, PATIO_TABLE)`, `game.gd:2165-2166`; PATIO_TABLE = (-6.0, 0, 1.7), `game.gd:168`);
`host_kind` records what it became (`game.gd:2167`). Bot 900 is respawned 3.2 m from the host
(`game.gd:2169-2171`), then walks a circle of radius 3.0 m around the host, advancing 0.6 rad per tick
(`game.gd:2172-2179`).

**Measurements** (`_lab_measure`, `game.gd:2266-2274`), every tick after release:

- `closest_m` = the smallest flat bot↔host distance seen while ht > 2.0 (`game.gd:2270-2271`).
- `host_moved_m` = the largest flat distance from the host's first measured position `_p0`
  (`game.gd:2272-2274`).

**Checks** (`_lab_round_end`, `game.gd:2287-2295`), at the buzzer (the still-hidden host wins,
`game.gd:631-636`):

- `winner` = "props" if the IT did not win (`game.gd:2288`); `host_won` = the host is among the winners
  (`game.gd:2289`).
- `scrapes` = the scrape count (`game.gd:2290`); `host_taunts` = the host's taunt count from `_taunts`
  (`game.gd:2291`).
- FAIL when (`game.gd:2292-2294`): the host is not among the winners, or `scrapes != 0`, or
  `host_taunts < 1`, or `closest_m > 4.0` (default 99.0 if never measured), or `host_moved_m > 0.3`.
  Message: "a still, locked prop should survive a close hunter (and stay silent apart from taunts)".

The silence rule under test: a disguised prop scrapes only when it moves faster than SCRAPE_SPEED = 1.3 m/s
or talks (voice_level > TALK_LEVEL = 0.03), within SCRAPE_R = 10 m of a hunter, at most every SCRAPE_CD =
0.8 s (`game.gd:104-106`, `game.gd:112`, `game.gd:1153-1174`).

**Prints:** `LAB ph_hide {winner, host_won, scrapes, host_taunts, closest_m, host_moved_m, host_kind,
...}` (`game.gd:2295`).

## ph_match

8 players, 2 hunters, a whole bot match ends with a winner.

**Run:** `--mode=prop_hunt --lab=ph_match` (META labs).

**Setup:** 8 players — host + 7 bots (`game.gd:580`); 2 hunters picked by the base class (8 players ≥
TWO_ITS_FROM, `round_mode.gd:58`, `round_mode.gd:376`); classic house (seed 0) every round (ph_match is
not in PROCGEN_LABS, `game.gd:726`; `level_seed.gd:72-75`); all bots at skill 0.7 (`game.gd:1785`,
`game.gd:1868`); best of ROUNDS = 3 (`round_mode.gd:51`). Bots play through the mode's own AI
(`bot_input`, `game.gd:1650-1656`).

**Per-round records** (`_lab_round_end`, `game.gd:2340-2349`): `players` = everyone().size(); `hunters` =
_its.size(); `r<N>` = "<hunters|props> (N found, N left, N wrong grabs, N taunts)"; `wrong` and `_taunts`
reset each round; `hunter_rounds` / `prop_rounds` accumulate; `layout_<N>` = that round's house seed;
`pieces_r<N>` = the layout's piece count.

**Final checks** at round_n ≥ ROUNDS (`game.gd:2350-2356`):

- `match_winners` = match_winners().size() (`game.gd:2351-2352`; `round_mode.gd:580-594`); `disguises` =
  the total `_disguise` calls (`game.gd:2353`, counter `game.gd:980`).
- FAIL when (`game.gd:2354-2355`): no match winners, or `_its.size() != 2` (8 players must mean two
  hunters), or `disguises < 6` (bots must actually disguise). Message: "no match winner (or not two
  hunters with 8 players, or bots never disguised)".

**Prints:** `LAB ph_match {players, hunters, r1, r2, r3, hunter_rounds, prop_rounds, layout_1...,
pieces_r1..., match_winners, disguises, ...}` (`game.gd:2356`).

## ph_rules

Disguise mass, single move scaling, talking scrapes, a ball on real scenery stuns, helper credit, card.

**Run:** `--mode=prop_hunt --lab=ph_rules` (META labs).

**Setup:** 2 bots (900, 901) (`game.gd:582`); the host is the hunter (`game.gd:610`); head start 3.0 s.
The whole lab is `_lab_rules` (`game.gd:2374-2455`), driven from `_lab_drive` (`game.gd:2108-2109`); it
zeroes all three players' inputs every tick (`game.gd:2375-2377`) and waits for release (`game.gd:2380`).

**Stage a** (once, after release, `game.gd:2382-2408`):

- Respawn: host (-2.0, 0.95, 3.0); bot 900 (-4.0, 0.95, 5.0); bot 901 (-1.0, 0.95, 5.0)
  (`game.gd:2384-2386`).
- (a) mass: remember bot 900's original mass `_m0` (`game.gd:2387`); disguise it as CHAIR → `chair_mass`
  (`game.gd:2388-2389`); as FRIDGE → `fridge_mass` (`game.gd:2390-2391`). A disguise sets the body's mass
  to the copied kind's mass (`game.gd:963-965`).
- (b) single move scaling: give bot 900 the fresh move (1, 0), run `_filter_inputs(0.0)` twice with no new
  packet, read back the stored move's x as `stale_move_x` (snapped to 0.001) (`game.gd:2392-2396`).
  `_filter_inputs` scales the RAW stick by the kind's speed once, even when the input isn't fresh
  (`game.gd:900-907`).
- Undisguise bot 900 → `back_mass` (`game.gd:2397-2399`).
- (c) talking prop: disguise bot 901 as CHAIR, lock it, clear its scrape cooldown, mark it as talking via
  `_lab_talk[901]` (`game.gd:258`, `game.gd:2401-2406`); remember the scrape baseline `_s0` and the time
  `_t0` (`game.gd:2405-2407`).

**At ht − _t0 > 0.5** (`game.gd:2409-2427`):

- `talk_scraped` = the scrape count grew past `_s0` (`game.gd:2410-2412`); talking counts as noise like
  moving (`game.gd:1161-1162`).
- Ball test: find the first real CHAIR scenery piece, put tennis ball #0 just above it (y = chair size.y ×
  0.5 + 0.08), give it velocity (8, 0, 0), `last_toucher` = 1 (the host), `hit_cd` = 0
  (`game.gd:2413-2426`).

**At ht − _t0 > 0.8** (`game.gd:2428-2455`):

- `ball_stunned` = the host is knocked or `ball_misses > 0` (`game.gd:2428-2429`). A ball (speed ≥
  BALL_HIT_V = 5.5, `game.gd:110`, `game.gd:1183`) that a hunter last touched, hitting real scenery,
  knocks the thrower for BALL_MISS_STUN = 0.75 s and counts a miss (`game.gd:1206-1220`).
- (e) helper credit: unlock bot 901, tag bot 900 (by the host), have bot 900 grab bot 901, run
  `_tick_checks` (`game.gd:2430-2434`). A tagged prop counts as a hunter (`is_hunter`, `game.gd:478-479`),
  so the check sees bot 900 holding a non-hunter player: it tags 901 and, because 900 is not the IT,
  credits a helper tag (`game.gd:1069-1075`, `round_mode.gd:241-242`). `helper_tags` = `_helper_tags[900]`
  (`game.gd:2435`).
- (f) card: `card_taunt` = the how-to-play card's second line contains "every 20 s" (`game.gd:2436-2437`;
  the card text `game.gd:64`).
- Verdict (`game.gd:2438-2454`): a problem is listed when:
  - "disguise mass": |chair_mass − 12.0| > 0.01, or |fridge_mass − 90.0| > 0.01, or |back_mass − _m0| >
    0.01 (`game.gd:2439-2440`; chair mass 12.0 `game.gd:136`, fridge mass 90.0 `game.gd:142`).
  - "move scaled twice": |stale_move_x − 0.55| > 0.01 (`game.gd:2441-2442`; fridge speed 0.55
    `game.gd:142`).
  - "talking prop": not talk_scraped (`game.gd:2443-2444`).
  - "ball on scenery": not ball_stunned (`game.gd:2445-2446`).
  - "helper credit": helper_tags != 1 (`game.gd:2447-2448`).
  - "card": not card_taunt (`game.gd:2449-2450`).
- `result` = "ok" or "FAIL: " + the joined problem names (`game.gd:2454`); internal keys are erased
  (`game.gd:2451-2453`); report (`game.gd:2455`).

**Prints:** `LAB ph_rules {chair_mass, fridge_mass, stale_move_x, back_mass, talk_scraped, ball_stunned,
helper_tags, card_taunt, result, disguises, ...}`.

## ph_procgen

The generator + validator on N seeds (default 200), nothing spawned.

**Run:** `./lab.sh ph_procgen` (`lab.sh:82` → mode prop_hunt) or via check_game.sh (META labs). Env:
`PH_SWEEP_N` = the seed count, default 200 (`game.gd:2462-2463`).

**Setup:** no match is played — the first `server_tick` runs `_lab_procgen` and returns (`game.gd:798-800`);
nothing is spawned. The sweep (`game.gd:2461-2582`) uses the mode's generator (`procgen()`,
`game.gd:699-702`, built from LAYOUT + KINDS + walk_points, `game.gd:688-696`) and a second fresh
generator for the determinism check (`game.gd:2465`). Seeds: 1000 + i × 7919 for i in 0..n−1
(`game.gd:2489`).

**Per seed** (`game.gd:2488-2532`):

- `generate(s)` (`games/prop_hunt/procgen.gd:419-434`): seed 0 returns the classic LAYOUT; otherwise up to
  MAX_ATT = 16 attempts (`procgen.gd:47`, `424`), falling back to the classic house with `fallback: true`
  (`procgen.gd:433-434`).
- Determinism (first 20 seeds only): the layout hash must be identical when the same seed is generated
  again on the same generator and on the second generator (`game.gd:2494-2496`; `Seeded.layout_hash`,
  `scripts/procgen/seeded.gd:101`).
- The layout hash is collected for variety (`game.gd:2497`); the plan for `distinct_plans` (`game.gd:2498`).
- Plan movement: `groups_moved` counts plan entries where a furniture group's option != 0
  (`game.gd:2499-2500`; GROUPS, `procgen.gd:126-135`); `doors_moved` counts inner doorway indices != 1
  (classic middle) (`game.gd:2501-2502`; INNER_X / P_DOOR, `procgen.gd:137`, `150`).
- Counters: cluster moves/drops (`game.gd:2503-2504`), hiding spots via `count_spots` (`game.gd:2505`;
  `procgen.gd:801-810`), attempts and first-try count (`game.gd:2506-2508`), validator failure reasons
  (`game.gd:2509-2510`), fallbacks (`game.gd:2511-2513`).
- Every non-fallback layout is re-validated: `validate(rows, plan)` must return "" (`game.gd:2514-2516`).
  validate checks (`procgen.gd:814-863`):
  - every one of the 19 kinds has at least MIN_COPIES = 2 copies (`procgen.gd:59`, `823-825` →
    "kind_count");
  - every kind has at least 1 piece in a room that suits it (`SUITS`, `procgen.gd:77-83`, `826-827` →
    "kind_room");
  - the total piece count is within TOTAL_VAR = 0.12 (12%) of the classic count (`procgen.gd:58`,
    `828-829` → "total");
  - hiding spots ≥ int(spots_classic × SPOTS_MIN 0.7) (`procgen.gd:71`, `830-831` → "spots"); a spot = a
    piece with 2+ same-kind pieces within SPOT_R = 3.5 m (`procgen.gd:70`, `801-810`);
  - no piece overlaps a wall (WALL_GAP 0.08 m, unless it sits on its classic spot) (`procgen.gd:61`, `64`,
    `839-841` → "wall_overlap");
  - no ground-level piece overlaps a fixture (GAP 0.03 m) (`procgen.gd:60`, `842-845` → "fixture_overlap");
  - no piece overlaps a strict keep-out rect (doorways, the hunter's corner, the prop start rows)
    (`procgen.gd:110-116`, `846-848` → "doorway");
  - no two pieces overlap each other (GAP 0.03 m) (`procgen.gd:849-854` → "piece_overlap");
  - every walk point (front doors, bathroom door, WANDER points, count spots, ball pile, `game.gd:688-696`)
    is connected on the 0.25 m walk grid (`procgen.gd:157`, `855-857` → "blocked");
  - a hunter can reach every piece: some reachable cell within REACH_R = 1.6 m (`procgen.gd:72`,
    `858-862` → "unreachable_piece").
- Piece count min/max/mean over non-fallback layouts (`game.gd:2517-2519`); swaps and slides
  (`game.gd:2520-2521`).
- Distance from the classic house: for every piece, the distance to the nearest LAYOUT piece of the same
  kind; the mean over pieces is accumulated into `mean_m_from_classic_spot` (`game.gd:2522-2532`).

**Seed 0 checks** (`game.gd:2535-2544`):

- `classic_is_layout`: generate(0)'s layout hash equals a fresh generator's classic (`game.gd:2535-2536`).
- `classic_valid`: validate(classic) must be "" (printed as "ok"); if it is "unreachable_piece", the
  unreachable pieces are listed (`game.gd:2537-2544`, `2553`).

**FAIL conditions** (`game.gd:2565-2581`), joined into one `FAIL` string:

1. any nondeterministic seed (first 5 listed) (`game.gd:2566-2567`).
2. any invalid layout (first 5 "seed reason" listed) (`game.gd:2568-2569`).
3. fallbacks > 2% of the seeds: "N fallbacks to LAYOUT (max 2%)" (`game.gd:2570-2571`).
4. seed 0 is not LAYOUT (`game.gd:2572-2573`).
5. fewer distinct layouts than n − fallbacks (`game.gd:2574-2575`).
6. the furniture barely moves: mean groups moved per house < 2.0 (`game.gd:2576-2577`).
7. the scenery barely moves: mean distance from a classic spot < 1.0 m (`game.gd:2578-2579`).

**Prints** (`game.gd:2545-2564`): `LAB ph_procgen {seeds, first_try_pct, mean_attempts, fallbacks, invalid,
nondeterministic, variety, pieces_classic, pieces_mean, pieces_min, pieces_max, swaps_mean, slides_mean,
mean_m_from_classic_spot, clusters, distinct_plans, groups_moved_mean, doors_moved_mean,
clusters_moved_mean, clusters_dropped_mean, spots_classic, spots_mean, classic_is_layout, classic_valid,
classic_unreachable, sweep_s, per_seed_ms, slowest_ms, cluster_modes, rerolls (top 6 failure reasons),
FAIL?}`.

Note: `tools/seed_sweep.py` can sweep this mode's labs over many seeds (`--mode=prop_hunt --labs=ph_match`,
per `procgen.gd:38-39`; the tool itself, `tools/seed_sweep.py:1-17`).

## ph_step

Small disguises (gnome, bucket, microwave, box, cone) walk from the grass onto the patio.

**Run:** `--mode=prop_hunt --lab=ph_step` (META labs).

**Setup:** 1 bot (900), the idle hunter (`game.gd:578`, `game.gd:611`, `game.gd:1869-1871`); head start
3.0 s (`game.gd:583-584`). The host becomes each small disguise in turn and walks from the grass onto the
patio (`game.gd:2184-2214`):

- STEP_KINDS = [GNOME, BUCKET, MICROWAVE, BOX, CONE] (`game.gd:2187`); STEP_T = 3.5 s per kind
  (`game.gd:2188`).
- t = play time − 0.5 (`game.gd:2192`); kind index k = int(t / 3.5) (`game.gd:2195`). At the start of each
  kind: undisguise, respawn the host at (-12.0, 1.0, 6.2) — the grass south of the patio; the patio's edge
  is at z 4.5, it starts at z 6.2 (`game.gd:2186`, `game.gd:2209`) — and disguise as that kind
  (`game.gd:2206-2210`).
- Within each 3.5 s window: walk with move (0, -1) (toward −z) while 0.4 s < tk < 3.35 s
  (`game.gd:2211-2212`).
- At tk ≥ 3.35 s: record the host's z, snapped to 0.01, as `<kind>_z` (`game.gd:2213-2214`).

**Checks** (`game.gd:2196-2204`), once all 5 kinds are done (k ≥ 5):

- Every kind's recorded z must be < 3.5 (a missing record counts as 99.0 → fail) (`game.gd:2197-2199`).
- `result` = "ok" if all five made it, else "FAIL" (`game.gd:2200`); on failure
  `FAIL: "a small disguise didn't get from the grass onto the patio"` (`game.gd:2201-2202`).

**Prints:** `LAB ph_step {gnome_z, bucket_z, microwave_z, box_z, cone_z, result, FAIL?, disguises, ...}`
(`game.gd:2203`).

## ph_bots

8 players on generated houses; the bot hunters must really search.

**Run:** `--mode=prop_hunt --lab=ph_bots` (META labs); `--ph-lab-n=N` → N−1 bots (`game.gd:581`,
`game.gd:519-525`).

**Setup:** 8 players — host + 7 bots by default (`game.gd:581`); generated houses: ph_bots is in
PROCGEN_LABS (`game.gd:726`) so the match seed is random (`level_seed.gd:43-48`, `72-75`) and every round
derives its own (`game.gd:707-710`); real BotBrain skill for the bots (`game.gd:1785`, `1868`); best of 3
(`round_mode.gd:51`).

**Per-round records** (`_lab_round_end`, `game.gd:2320-2332`): `players`; `r<N>` =
"<HUNTERS|props> N/M found, N wrong, N balls, N s"; running totals `found_total`, `wrong_total`,
`balls_total`; `hunter_rounds`; then `wrong`, `bot_balls`, `_taunts` reset for the next round.
`bot_balls` counts every ball a bot hunter throws at a suspect (`game.gd:1927-1934`).

**Final checks** at round_n ≥ ROUNDS (`game.gd:2333-2339`):

- `match_winners` = match_winners().size(); `houses` = the per-round seeds (`game.gd:2334-2336`).
- FAIL when (`game.gd:2337-2338`): no match winners, or `found_total < 3` (bot hunters must find at least
  3 props across the match), or `wrong_total > 15 × ROUNDS` = 45 (few wrong grabs), or `balls_total < 1`
  (bot hunters must use the balls). Message: "bot hunters should find props (3+ a match) with few wrong
  grabs and use balls".

**Prints:** `LAB ph_bots {players, r1, r2, r3, found_total, wrong_total, balls_total, hunter_rounds,
match_winners, houses, ...}` (`game.gd:2339`).

## prop_hunt_settings

Every pre-match settings row changes the game when it isn't the default.

**Run:** `--mode=prop_hunt --lab=prop_hunt_settings` (META labs; check_game.sh). It is not in lab.sh's
`*_settings` list (`lab.sh:87`), and `scripts/mode_settings_lab.gd` does not handle it (`mode_settings_lab.gd:12-27`,
`38-39`); the round machine starts the shared round-settings lab when
`Net.lab == "<mode id>_settings"` (`round_mode.gd:444-447`).

The lab (`scripts/modes/round_settings_lab.gd`) waits 0.5 s (`round_settings_lab.gd:30-34`), then:

- `rows` = the mode's pre-match setting row ids: "level,it,rounds,round_time,bots" (from META settings,
  `game.gd:73-79`; schema expansion `scripts/prematch_settings.gd:66-99`) (`round_settings_lab.gd:59-65`).

**ROUNDS checks** (`round_settings_lab.gd:95-121`):

- `rounds_default`: round_count() == 3 with the default (`round_settings_lab.gd:96`; `round_mode.gd:398-400`).
- `best_of_3_decided`: with ROUNDS = 3, round_n = 3 and one player holding 2 round wins, the match is
  decided (`round_settings_lab.gd:101-105`; `_match_decided`, `round_mode.gd:548-555`).
- `best_of_5_goes_on`: with ROUNDS = 5, the same state is not decided (`round_settings_lab.gd:106-107`).
- `hud_of_5`: the HUD's first "ROUND ..." line contains "of 5" (`round_settings_lab.gd:108-110`; the line
  is "ROUND n of m", `round_mode.gd:638`).
- `one_round_decided`: with ROUNDS = 1, round_n = 1 and 1 win, decided (`round_settings_lab.gd:111-115`).
- `best_of_3_goes_on_after_1`: with ROUNDS = 3, round_n = 1, not decided (`round_settings_lab.gd:116-117`).

**IT checks** (`round_settings_lab.gd:124-144`), with fake turn counts (#7001: 0 turns; #7002-7004: 50
each, `round_settings_lab.gd:126-129`):

- `it_fair_fewest_first`: with IT = FAIR TURNS, player 7001 (fewest turns) is picked first in all 30 draws
  (`round_settings_lab.gd:130-135`; `_it_order`/`_it_rank`, `round_mode.gd:385-394`).
- `it_random_others_first`: with IT = RANDOM, someone other than 7001 comes first in more than 0 and fewer
  than 40 of 40 draws (`round_settings_lab.gd:136-141`).

**Reload checks:** the lab sets LEVEL = 4242 and ROUND TIME = the longest choice (120 s) in the settings
store, then reloads the mode the way the pre-match does (`round_settings_lab.gd:70-92`; the round_time
choices 90/120, `game.gd:77`):

- `reloaded` = true (`round_settings_lab.gd:152`).
- `level_seed_4242`: after the reload the mode's seed (prop_hunt's `ph_seed`, `game.gd:260`) equals 4242
  (`round_settings_lab.gd:153-159`).
- `round_time_longer`: round_time equals 120 and is more than 1.0 s above the pre-reload value
  (`round_settings_lab.gd:162-164`).
- (prop_hunt has no DIFFICULTY row, so the hard-mode check at `round_settings_lab.gd:160-161` does not
  apply.)

Verdict: `ok` = no failures; `FAIL` = the failure list ("name (got value)", `round_settings_lab.gd:53-56`,
`168-173`).

**Prints:** `LAB prop_hunt_settings {rows, rounds_default, best_of_3_decided, best_of_5_goes_on, hud_of_5,
one_round_decided, best_of_3_goes_on_after_1, it_fair_fewest_first, it_random_others_first, reloaded,
level_seed_4242, round_time_longer, ok, FAIL?, ...}`.

## bots_prop_hunt (shared lab)

Bots appear, they move, and the match ends.

**Run:** `./lab.sh bots_prop_hunt` — `bots_*` maps to the mode name (`lab.sh:9`), so
`--mode=prop_hunt --lab=bots_prop_hunt` (`lab.sh:93`). The lab node is added on every peer
(`scripts/game.gd:118-121`), and `Net.short_rounds` is set (`scripts/game.gd:94-95`).

**Setup:** the host plays alone (peer 1, idle). Short clocks: round_time = min(90, 12) = 12 s
(`round_mode.gd:308-309`); the head start shrinks to min(16, 12 × 0.3) = 3.6 s (`game.gd:592-593`). The
generic filler (scripts/bots.gd) spawns bot bodies (peers 800+) up to max(FILL_TO 4, the mode's minimum 3)
= 4 players → 3 bots (`bots.gd:27`, `98-124`; the mode's minimum 3, `game.gd:58`), driven every tick by
the mode's own `bot_input` (`bots.gd:128-140`; `game.gd:1650-1656`).

**Checks** (`scripts/bots_lab.gd`):

- `bots_max` = the most bot bodies seen at once (`bots_lab.gd:36-42`, `57-58`, `83`). FAIL "no bots" when
  it is 0 (`bots_lab.gd:90-91`).
- `moved_m` = the largest horizontal distance any bot covered from where it stood at t = 4 s
  (`bots_lab.gd:63-70`, `88`). FAIL "bots didn't move (N m)" when < 1.5 (`bots_lab.gd:92-93`).
- `ended_s`: the match must reach the results state (`bots_lab.gd:71-73`); missing it FAILs "the match
  didn't end in 225 s" — END_BY = 225.0 s (`bots_lab.gd:15`, `74-75`, `94-95`). prop_hunt is not in
  LONG_OK (`bots_lab.gd:14`), so the end is required.
- Also printed: `setting` (Bots.setting), `mode`, `fillers` (the filler count) (`bots_lab.gd:29-30`, `89`).

**Prints:** `LAB bots_prop_hunt {setting, mode, bots_max, moved_m, fillers, ended_s, FAIL?}`
(`bots_lab.gd:98`), then quits (`bots_lab.gd:99`).

## hitbox_fit_prop_hunt (shared lab)

Collider vs mesh audit: at most this many m² of collider standing clear of anything visible.

**Run:** `./lab.sh hitbox_fit_prop_hunt` — `hitbox_fit_*` maps to the mode (`lab.sh:64`), so
`--mode=prop_hunt --lab=hitbox_fit_prop_hunt` (`lab.sh:93`). The audit node is added when the lab starts
with "hitbox_" (`scripts/game.gd:101-105`).

**Setup** (`scripts/hitbox_audit.gd`): 4 s settle (`hitbox_audit.gd:24`, `69-71`); the mode is held in
"intro" so the level is tested, not the rules (`hitbox_audit.gd:82-83`); non-player rigid bodies are
frozen (`hitbox_audit.gd:90`, `192-196`); every layer-1 collider (not under a player, not skipped, not
see-through, inside the play area, ≤ 60 m across) and every visible mesh / MultiMesh instance are
collected (`hitbox_audit.gd:291-340`); the meshes are copied into a trimesh body on an audit-only layer
(`hitbox_audit.gd:296-300`, `361-378`).

**The audit** (`hitbox_audit.gd:388-445`): for every collider body box and every mesh box, rays are fired
from ±x, ±z and above on a grid (cell ≤ STEP = 0.12 m, at most MAXN = 16 per side, `hitbox_audit.gd:20-21`,
`406-422`), each cast once against the real colliders (layer 1, players excluded) and once against the
visible copy (`hitbox_audit.gd:431-432`). Per ray:

- phantom: the collider is hit more than TOL = 0.10 m before anything visible (`hitbox_audit.gd:18`,
  `435-441`) — an invisible blocker, or a box bigger than its model.
- thru: the mesh is hit more than TOL before any collider (`hitbox_audit.gd:442-445`) — shots pass through
  solid-looking stuff.
- The gap is measured in steps 0.10 / 0.13 / 0.17 / 0.25 / 0.5 / 1.0 / 2.0 m (`hitbox_audit.gd:448-456`).
- An object is listed when its bad rays cover ≥ AREA = 0.04 m² and stick out > TOL (`hitbox_audit.gd:19`,
  `532`, `539`); thru also skips thin (< THIN = 0.12 m) or low (< LOW = 0.2 m) things
  (`hitbox_audit.gd:23`, `25`, `538-539`); foliage (tree/plant/bush names or meta "foliage") may be passed
  through by paint but its colliders may not stick out (`hitbox_audit.gd:26-27`, `343-358`, `442`).

**The fit check** (`hitbox_audit.gd:547-561`):

- `air[k]` = the total phantom area of objects whose max gap step is ≥ [0.5, 1.0, 2.0][k] — i.e. collider
  area standing more than 0.25 m / 0.5 m / 1 m clear of anything visible (`hitbox_audit.gd:552-556`).
- prop_hunt's budget: [80.0, 15.0, 5.0] m² (`FIT_BUDGET`, `hitbox_audit.gd:42`; the measured pass values
  were 93 / 35 / 0 before the fit pass, `hitbox_audit.gd:36`).
- PASS when air[k] ≤ budget[k] for all three (`hitbox_audit.gd:559-561`). thru is listed but never failed
  (`hitbox_audit.gd:548-551`).

**Prints:** `LAB hitbox_fit_prop_hunt {mode, map, colliders, meshes, mm_unknown, rays, phantom[], thru[],
fit: {air, budget}}`, with a "FAIL " prefix when over budget (`hitbox_audit.gd:544-545`, `558`, `562`),
then quits (`hitbox_audit.gd:563`).

## smoke (generic, run by check_game.sh)

`tools/check_game.sh prop_hunt` runs `--lab=smoke` first (`tools/check_game.sh:44`). The shared
round-machine smoke test (`scripts/modes/round_mode.gd:678-713`): 3 bots (peers 900-902) join
(`round_mode.gd:685-691`, `310-311`), the host and the bots press buttons for the whole match
(`round_mode.gd:694-700`), and the match must end.

- On the match ending: prints `LAB smoke {rounds, round_winners, winners, t, results_chars}`
  (`round_mode.gd:702-707`). The Free-for-all winner-count check (`round_mode.gd:704-705`) does not apply
  — prop_hunt is "1 vs All" (`game.gd:55`).
- If the match never ends within (round_count() + 1) × (round_time + COUNTDOWN + POST) + OVERTIME_MAX +
  30 s: `LAB smoke FAIL: the match never ended (N s)` (`round_mode.gd:710-711`).

In prop_hunt the bots play through the mode's own bot AI (`game.gd:1650-1656`).