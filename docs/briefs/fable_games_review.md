# SmuckoDome: how every finished game works (review brief for Fable)

You can't see the repo, so this document is meant to stand on its own. It describes, game by game, what the **code** does (Godot 4, GDScript), with the real constant names and values. Where the docs or the how-to-play card say something different, the text says so. Each game ends with **suspected issues**: these are suspicions from reading the code, not confirmed bugs. Few of them have been reproduced in a run; the ones that were are marked. Please confirm them, reject them, or rank them, and add your own.

## 1. What the game is

SmuckoDome is a physics party game for a friend group: **2-12 players** on one server, in a suburban backyard. Everyone is a wobbly ragdoll-ish capsule that can grab, carry, throw and slap almost anything. A session is a loop: hang out in a toy-filled lobby yard, vote for a game, play it, see the results, and return to the yard. It works like a Mario Party night without the board. The **server is authoritative**: clients send inputs (move vector, camera aim, button bits) and get back snapshots at 30 Hz, and all game logic runs on the server. Finishing a game pays **Smuckbucks**, a cosmetic currency spent in the lobby's mirror shop on hats and wearables. There are 12 built-in modes (`scripts/modes/*.gd`) and 17 finished add-on games (`games/<id>/game.gd`, which register themselves through a `META` dictionary). Most add-ons are short best-of-3 games built on a shared round machine.

**Excluded from this review:**
- **Bomb Squad** (`bombs`) and **Cart Derby** (`derby`): cut from voting after playtests. The code still exists, but they are not in the lobby's `GAMES` list. Bomb Squad was cut for an unclear goal. Cart Derby was replaced by Yoga Ball Sumo.
- **The casino** and **Big Rick** (`games/big_rick`): work in progress.
- **`lab`**: a test mode, not a game.

## 2. Shared systems

### Controls and verbs
Movement is camera-relative. The client sends `b` button bits: 1 jump, 2 grab, 4 slap, 8 use, 16 sprint, 32/64 rotate. All controls can be rebound. How-to-play cards write `{grab} {slap} {use} {jump} {sprint} {vote} {drive}` as placeholders, and each player sees their own bound buttons in their place.

| Verb | Keyboard + mouse / pad | Default meaning |
|---|---|---|
| Move | WASD / left stick | Camera-relative |
| Jump | Space / A | `JUMP = 5.2` m/s up. In vehicles it is the boost. On the intro card it means "ready". |
| Grab | LMB / RT | **Tap** (< `TAP = 0.3` s): the thing stays in your hands, and a second tap sets it down at a green/red **ghost** within `PLACE_REACH = 3.0` m. **Hold**: hang on only while the button is held (people, ropes); let go and you drop it. Reach `REACH = 2.0` m toward the camera aim. Hold grab while something flies at you to **catch** it. Max grab force `STRENGTH = 420` N, about 40 kg alone; heavier things need several people. With only 1 player on the server, strength is doubled so every mode can be tested solo. You can hold a person for at most `PLAYER_GRAB_LIMIT = 5` s, and they shorten it by mashing jump. |
| Slap / throw | RMB / RB | Empty hands: a **slap** in the aim direction (sphere of radius 0.75 m, 0.8 m ahead). It shoves a player with impulse `(facing*6 + up*2.5)*mass` and knocks them down for 0.8 s; it shoves props with `(facing*5 + up*2)*min(mass,25)`. Cooldown `slap_cd = 0.4` s. Holding something: hold to **wind up** (`CHARGE_T = 0.6` s to full) with a dotted arc and a landing ring, release to throw at `THROW_MIN = 3.5` up to `THROW_MAX = 15` m/s (heavy things go slower). A thrown player is knocked down for 1.5 s. Modes also map it to ram, spray a hose, and so on. |
| Use | E / X | Get in or out of a vehicle, tape or rip tape (modes with `allow_tape`), the mirror, and mode-specific actions |
| Sprint | Shift / LB | `SPRINT = 1.45` times speed |
| Rotate | Q / LT | Turns the carried thing by `ROT_STEP = 45°` |
| Vote | V / Y | Lobby vote menu; agrees to an end-match vote |

### The player body
A capsule (`BODY_H = 1.7` m) pushed by forces: `SPEED = 5.5` m/s, `ACCEL = 14`, `AIR_ACCEL = 3`, jump 5.2 m/s, which is roughly 1.4 m high and about 1.06 s in the air. A speed change of more than 9 m/s in one tick (a hit from a car, a piano or a thrown fridge) knocks the player down for 1.0 s. A knocked player can't grab, slap or use, and drops whatever they hold. Falling below the mode's `kill_y` (default -12) calls `on_player_fell`, which respawns the player by default.

### Match flow
1. **Lobby** (`scripts/modes/lobby.gd`): a toy yard (karts, balloons, paint markers, courts, throwing games), the mirror shop and a Hall of Fame board. `is_over()` is never true here.
2. **Vote**: press V to open the menu. The list is the 12 built-ins (`GAMES`) plus every add-on from `games/`. Filters: All, Quick, Teams, Free-for-all, Co-op, Crews, 1 vs All. "Random" (optionally limited to a filter, such as `random:Teams`) is a vote option of its own, and a random pick never repeats `last_played` unless it is the only game left. The first vote opens a **30 s window** (`VOTE_WINDOW = 30`). Voting closes when everyone has voted, when the window runs out, or when the host presses **Start now**. A **5 s** countdown (`VOTE_TIME = 5`) follows. Most votes wins, and ties are broken at random. Start now with no votes picks a random game. *The META `"players": [min,max]` range is not enforced anywhere, so a game can be started with 1 player, or with more than it was designed for.*
3. **Intro card** (`scripts/intros.gd`, or `META.card` for add-ons): up to `INTRO_TIME = 14` s. It ends early once every player has pressed jump ("ready"). Players can move during the card, and falls are checked.
4. **Play**: `mode.server_tick` runs until `mode.is_over()`.
5. **Results**: `results_text()` and the party-points line are shown for `RESULTS_TIME = 10` s, then everyone goes back to the lobby.
6. **Payout** (`Net.record_round` → `_pay_round`, `scripts/wallet.gd`): every player connected at the end gets `PLAYED = 10`, plus `PER_AWARD = {win: 30, fame: 15, shame: 20}` for each award in `mode.awarded`. **Shame pays more than fame** ("chaos pays"). Party points on the Hall of Fame: win 3, fame 1, shame 0, and shame titles are remembered forever. New wallets start at 150. Payment goes to whoever is in `Net.players` at the end; *a player who left mid-game gets nothing, and an award given to a bot id is simply not paid.*

### The round machine (`scripts/modes/round_mode.gd`)
Most add-ons extend this machine; the built-ins mostly extend `mode.gd` directly and run their own flow. The machine gives `ROUNDS = 3`, `COUNTDOWN = 3` s, and `POST = 3` s after each round, with `round_time` set per game (default 60 s; `--short-rounds` caps it at 12 s).
- Each round: respawn everyone at `round_spawn`, run `setup_round(n)`, count down, then "GO!", then `round_tick` every tick until the game calls `end_round(winners)` or the clock hits 0. On a timeout it calls `timeout_winners()`.
- **Default timeout winners:**
  - **FFA**: everyone tied on the highest `round_points`, but only if that score is above 0; otherwise nobody wins.
  - **Teams**: the team with the larger sum of `round_points`; equal sums mean nobody wins.
  - **1 vs All**: the crowd wins, because "the IT has to win".
- **Match end** (`_match_decided`):
  - **FFA**: stops early once someone has 2 round wins.
  - **Teams**: stops early once a team has 2 round wins.
  - **1 vs All**: always plays all 3 rounds.
- **Match winners:**
  - **FFA and 1 vs All**: everyone tied on the most round wins, so with three different round winners, **all three share the match win**.
  - **Teams**: the team with more round wins, so 1-1 or 0-0 (after drawn rounds) is a **DRAW**, and nobody gets a win award.
  - Every match winner gets a "win" award (+30 coins).
- **Round credit**: in 1 vs All, a crowd win puts +1 round win on **every** crowd member, while an IT win credits only the 1-2 ITs.
- **IT rotation** (`_pick_its`): 1 IT, or **2 ITs at 7+ players**, chosen at random from players who haven't been IT yet this match. When fewer fresh players remain than are needed, the pool resets to everyone. Across 3 rounds only 3 people (or 6 with two ITs) are ever IT, so at 4+ players someone never gets the role.
- **HUD**: "ROUND n of 3", round wins per player or "RED x BLUE y", the IT's names, and lines the game adds. The countdown shows "ROUND n · 3" in the centre of the screen.
- A smoke test (`--lab=smoke`, run through `tools/check_game.sh <id>`) adds 3 bots, plays the whole match, and fails if it never ends.

### Ending a match early
From the pause menu, the host ends the match immediately. Anyone else starts a **30 s** vote (`ENDVOTE_TIME`), and it passes when **more than half** of `Net.players` agree (`yes*2 > n`). An early end goes back to the lobby after 5 s with **no results and no Smuckbucks**. The HUD shows "END THE MATCH? x/n agree (need n/2+1)".

### Awards (fame and shame)
Games call `award(lines, dict, "Title: %s (%d)", kind)`, which gives the title to the top entry of a stat dictionary, or `note(pid, title, kind)`. `note_all(winners, "<Game> winner")` hands out the win awards. Kinds: `win` (30 coins, 3 points), `fame` (15 coins, 1 point), `shame` (20 coins, 0 points, kept on the board forever). `top_of` breaks ties by dictionary order, which in practice means the first to score. Each game lists its own awards below.

### Bots
- **Lab bots**: in-process fake players with ids 900+, used by headless labs.
- **`--bot` clients**: real network clients. On the server, `Spectator.drive_net_bots` feeds them the mode's `bot_input(pid, t)` when the mode has one (every round-based add-on does). Lunch Wars, LTW and TLTW drive bot slots with their own AI (`SELF_DRIVEN`).
- **Built-ins without `bot_input`**: their bots just press random keys.
- **Fill-in bots**: some games (Lunch Wars, the tower wars games, Driveway Hockey) spawn their own bots to fill empty slots.

### Labs
`./lab.sh <scenario>` runs a headless server with a scripted host and prints `LAB ...` metrics. `lab.sh` maps built-in scenarios to modes. Add-on labs are listed in `META.labs` and run through `tools/check_game.sh`.

## 3. The games

Format notes:
- **Built-ins** are single long matches unless a section says otherwise. Only add-ons on `round_mode.gd` use the best-of-3 machine above.
- **Player range**: every add-on declares 2-12 (Poker declares 1-12), but nothing enforces it.

Games, in order: 3.1 Moving Day; 3.2 Elevator of Doom; 3.3 Fire Wars; 3.4 Duct Tape Bridge; 3.5 Hot Tub Rally; 3.6 Tug of War; 3.7 Neighbor Siege; 3.8 Cul-de-sac Cup (kart race); 3.9 Backyard Paintball; 3.10 Lunch Wars; 3.11 Line Tower Wars; 3.12 Team Line Tower Wars; 3.13 Sprinkler Jump; 3.14 Yoga Ball Sumo; 3.15 Lawn Chairs; 3.16 Yard Sale; 3.17 Patio Panic; 3.18 Fuse Box; 3.19 Backyard Poker; 3.20 Backyard Blackjack; 3.21 Grandma's Nap; 3.22 Driveway Avalanche; 3.23 Hose Down; 3.24 Ready or Not; 3.25 Just a Lamp (prop_hunt); 3.26 Driveway Hockey; 3.27 Cookout Line; 3.28 Mow Your Stripes; 3.29 Bucket Brigade.

---

### 3.1 Moving Day
- **Id / format / players / length:** `moving` (moving_day.gd). Teams RED vs BLUE, 1-12. Single round (mode.gd, not round_mode). LOAD 150 s + DRIVE 100 s, cap 255 s. (DESIGN.md still says "co-op".)
- **Goal:** most $ of furniture in your truck bed at the end.
- **Level layout:** street along x; each team has a 13x9 m two-story house (1.4 m front door, 1.2 m kitchen door, stairs) across from the other. Trucks at x=3; road east to x=168 with bumps, a 1.2 m hill, parked cars. Spawn inside your front door.
- **How a round works:** 1) Load (steal from the other house/truck allowed). 2) Optional leave-early: own driver in cab holds gas 1.5 s; crew teleported into bed; other team's load clock drops to ≤30 s. 3) At load end all trucks depart (random driver if none). 4) Arrive at x>164; ends when both done or 100 s.
- **Rules:** any prop inside a bed counts `value*health`, whatever house it came from. Player >22 m from own departed truck for 2.5 s is put back in the bed.
- **Win / tie / timeout:** delivered = cargo + $2000 to the first truck to arrive (exact tie: no bonus). Higher wins; equal = no winner. **A truck that never arrives still scores its cargo.**
- **Scoring:** house total $12,340 (piano 2000, PC 2500, cake 1500, Grandma 1500, painting 1200, TV 900...). Coins: 10 played +30 win +15 fame +20 shame.
- **Roles and teams:** balanced; driver = whoever sits in the cab.
- **Hazards and events:** Grandma (75 kg): jolts dv>1.2 add `(dv-1.2)*16` annoyance (decays 7/s); at 100 she wakes 5 s, hops every 0.7 s and knocks players within 3 m; each wake -$300 (min 300). Truck rams counted.
- **Verbs:** grab carry (420 N/player, ~40 kg alone), slap throw, use cab, drive; hold grab in the bed to keep stuff in.
- **Tuning:** `LOAD_TIME = 150`, `DRIVE_TIME = 100`, `FIRST_BONUS = 2000`, `LEAVE_HOLD = 1.5`, `LAST_CALL = 30`; piano 150 kg, fridge 80, Grandma 75.
- **HUD and prompts:** phase timer, $ per truck + LEAVING/m to go/ARRIVED, leave-early hint and prompts.
- **Awards:** Won Moving Day (win), Employee of the month, Grand Theft Furniture, Road Rage, FIRED (shame).
- **Bots:** none mode-specific (random-input bots).
- **Labs:** `movers`, `movers_ride` (autopilot drive, boxes kept), `movers_leave` (leave-early works).
- **Playtest feedback:** not tested in the latest session ("review it and think about improvements").
- **Suspected issues (suspicions):**
  1. (likely) Not driving can be optimal: `_finish` scores cargo whether or not you arrived; arrival is only +$2000 while the road breaks fragile items (TV, PC, painting, fish tank, cake). A team ahead can just stay parked.
  2. (likely) Heavy items don't scale: the piano (1470 N) needs 4 lifters, fridge/Grandma 2. Teams of ≤3 can only drag the $2000 piano; DESIGN says "needs two".
  3. (likely) Cab squatting: `_leave_tick` only lets an own-team driver leave; an enemy sitting in your locked cab blocks leave-early with no counter.
  4. (possible) An arrived truck is only locked; the late team can pull items out of it at the finish.
  5. (possible) Awake Grandma hops herself and knocks crew out of a moving truck; bumps re-wake her, -$300 each time.

### 3.2 Elevator of Doom
- **Id / format / players / length:** `elevator` (elevator.gd). Co-op survival, 1-12. Single round ~77.7 s: 9 s safety demo, floors 9..1 at `9-0.4k` s (8.6→5.4), 3.2 s free fall, 2.5 s settle. No timer shown.
- **Goal:** be on the platform when it lands at G.
- **Level layout:** 1.3 m tiles, 4x4 (≤4 riders), 5x5 (5-6), 6x6 (7-9), 7x7 (10-12); railings; heckler balcony 12 m wide with 3 DOOM buttons, player barrier in front. Riders spawn near the centre in opposite pairs.
- **How a round works:** 1) Demo: 110 kg dummy tips the floor, is shoved off. 2) Each floor: 1 event, 2 from floor k=5, 3 for k≥7 with 7+ riders; from k≥2, 1 tile cracks (2 on 6x6/7x7); at k=5 one railing goes for good. 3) Free fall (gravity 0.45), SLAM, settle.
- **Rules:** tilt from mass-weighted moment of all loose bodies on the floor, `gain = 12*(2.6/half)/3` (x2 OVERWEIGHT, x0.5 grease), max 26° (28° with events); riders pushed downhill at 2.5x slope gravity. Cracked tile drops after 1.8 s, 60% picked under a rider. Fall below y=-3 = out. 2 pie hits on riders = back on, once, only while floor ≥3.
- **Win / tie / timeout:** over when settled or nobody left; all survivors get the win.
- **Scoring:** awards only (standard coins).
- **Roles and teams:** riders vs hecklers (fallen + late joiners).
- **Hazards and events:** 19 from a shuffled bag: bees, piano 200 kg, tilt 14°, earthquake, mariachi, grease ≤5 s, no railings, bowling balls, overweight, fridge 120 kg, wind ≤6 s, low beam, trap door (middle tiles, 1.2 s warn, 2.5 s open), bouncy, beach balls, large uncle 150 kg, lava (half floor, 1.5 s warn, 3 s launch), teleporter (riders rotate positions), seesaw ±13°. DOOM buttons force one from a pool, 12 s cooldown each.
- **Verbs:** riders move/jump/sprint; hecklers grab pie + slap throw, use = DOOM button.
- **Tuning:** `TILT_PER_M = 12` (then /3), `TILT_MAX = 26`, `SAFE_DEG = 8`, `SLIDE = 2.5`, `CRACK_TIME = 1.8`, `DOOM_CD = 12`, `COMEBACK_HITS = 2`.
- **HUD and prompts:** floor, tiles, riders, lean (SPREAD OUT >10°); red dot + green ring on the floor; heckler prompts.
- **Awards:** Survived (win), Counterweight, Heckler of the day, Agent of doom, Comeback kid, First off the elevator (shame).
- **Bots:** lab-only balancing bots; otherwise random input.
- **Labs:** `elev_tilt`, `elev_tiles`, `elev_run`/`elev_mid`/`elev_crowd` (4/6/12 bots), `elev_demo`, `elev_events`, `elev_heckle`.
- **Playtest feedback:** concept understood only by the end; 6 players cramped, wants a wider platform plus more hijinks (both addressed).
- **Suspected issues (suspicions):**
  1. (likely) Tilt is 3x gentler than documented: the `/3.0` makes it ~4°/player-metre, not 12; one rider at the 4x4 edge gives ~9°, just past the ring.
  2. (likely) DOOM chaos snowballs: 3 buttons × 12 s add up to 3 events per 12 s on top of 1-3 per floor, and more fallen = more pressers.
  3. (possible) Teleporter rotates riders who are already falling, so a standing rider can be sent mid-air off the edge.
  4. (possible) Late joiners are hecklers but can pie their way on and win without ever riding.
  5. (possible) Slide stays active during the 2.5 s settle, so you can fall off after landing.
  6. (possible) Comeback is silently blocked below floor 3 while the HUD still promises it; ring, dot and the 10° HUD warning disagree on "safe".

### 3.3 Fire Wars
- **Id / format / players / length:** `fire` (firefighters.gd). Teams, 1-12. Single round, 120 s, ends early at 0% house.
- **Goal:** most house HP left, or burn theirs to 0% first.
- **Level layout:** street at z=0 with a full-width player-only fence (molotovs, water, cats pass). Houses 14x6.6x8 m at z=∓10, 6 windows each (2 floors). Each yard: 2 hoses on hydrants, molotov crate with 2.4 m restock ring, cat pad near the fence end.
- **How a round works:** start with 3 molotovs; tap slap to lob along the camera; restock in the ring; Use takes/drops your hose, hold slap sprays; catch cats from burning windows, take them to a pad.
- **Rules:** window hit (≤2.4 m) ignites at 0.35; wall hit lights nearest room at 0.2; low miss = 6 s ground fire; splash torches within 1.6 m. Fire grows 0.04/s, drains `0.25+0.35f` %/s per room, spreads at f≥0.6. Spray removes 1.0 fire/s within 2 m of a window. Water knocks enemies after 0.3 s (teammates 0.9 s) and smashes a carried bottle. No throwing with a hose; slap disabled while armed. Crossing the fence = sent home.
- **Win / tie / timeout:** burn-down loses instantly; else compare `ceil(hp)`; equal = draw.
- **Scoring:** HP 100; cat = +5% to the last toucher's team (cap 100). Standard coins.
- **Roles and teams:** balanced; 2 hoses per team at every size; an empty team's "neighbour" lobs exact molotovs every 7-10 s.
- **Hazards and events:** cats every 14-20 s (from 20 s) from rooms with fire >0.3; callouts at half-gone, 60 s, 15 s.
- **Verbs:** slap throw/spray, use hose, grab only cats, auto-restock.
- **Tuning:** `ROUND_TIME = 120`, `DRAIN_MIN/MAX = 0.25/0.6`, `GROW = 0.04`, `SPREAD_T = 8`, `AMMO_MAX = 3`, `REFILL_T = 0.45`, `TETHER = 15`, `CAT_REPAIR = 5`; spray reach ~13 m.
- **HUD and prompts:** two HP bars, rooms on fire, timer; throw/stock/hose prompts; team callout and camera turned toward the enemy.
- **Awards:** Won (win), Arsonist, Fire chief, Water cannon, Human torch maker, Cat rescuer, OWN GOAL and Friendly fire hose (shame).
- **Bots:** lab-only scripted bots; otherwise random input.
- **Labs:** `hose`, `hose_up`, `molotov`, `fire_wall`, `fire_1v1`, `fire_3v3`, `fire_demo`.
- **Playtest feedback:** teams unclear, wanted a wall (done); grabbing hurt; "scoring felt off, maybe 30 s too long" (still 120 s).
- **Suspected issues (suspicions):**
  1. (likely) Defense dominates and cats decide: a full room is hosed out in 1 s, an answered hit costs ~1-2%, a cat is a flat +5%. Rounds end within a few % and hinge on 1-2 cats, which matches "scoring felt off".
  2. (likely) Hoses don't scale: at 1v1 you must drop the hose to throw; at 6v6 most players only throw, and hose-holders at the fence (~13 m reach) can keep enemy throwers flat and smash their bottles.
  3. (possible) The cat pad doesn't matter: either pad heals the last toucher's team (DESIGN says your side's pad).
  4. (possible) `ceil` rounding makes 50.1% vs 50.9% a draw; a same-tick double burn-down always counts as RED burning.

### 3.4 Duct Tape Bridge
- **Id / format / players / length:** `bridge` (tape_bridge.gd). Teams (RED x<0, BLUE x>0), 1-12. Single round, 240 s, ends early on a finish.
- **Goal:** first team with everyone across plus its grill and cooler in its BBQ zone.
- **Level layout:** a 5.2 m-wide storm drain; a 1.2 m pier mid-lane leaves 2 m gaps. Each lane (x=±6) has 3 stakes per bank. Piles at x=±2.3: 4 planks, 2 barn doors, a ladder. BBQ zones on the far bank. A 5 m wall at x=0 splits the yard and drain.
- **How a round works:** carry junk to your lane; the ghost snaps it to supports (green = both ends, yellow = one); Use tapes it. The wall is up 30 s, down 15 s (raid), repeating from 30 s. Cross with grill and cooler.
- **Rules:** Use on a held taped piece rips it, slap throws. Wall closing sends wrong-half players home (they let go) and nudges line-standers and straddling loose junk. Loose junk in the water >1 s is gone; taped junk underwater 2.5 s untapes. Falling in = respawn at home. +1 plank per pile every 35 s. One-end pieces snap above 900 N·m.
- **Win / tie / timeout:** instant win; at timeout, points = people across + grill + cooler; equal = draw.
- **Scoring:** timeout points only. Standard coins.
- **Roles and teams:** balanced; grill 30 kg if ≤2 players in the match, else 55 kg (a 55 kg grill needs 2 carriers).
- **Hazards and events:** water -1.6 → -0.25 m by 192 s, flash flood to +0.14 by 240 s; 5 raids.
- **Verbs:** grab carry; use tape/rip; slap throw; jump/sprint normal.
- **Tuning:** `ROUND = 240`, `WALL_CLOSED/OPEN = 30/15`, `CANAL = 3`, `tape_snap_load = 900`.
- **HUD and prompts:** per-team across/grill/cooler, water, wall countdown, 7 s opening banner, context prompts.
- **Awards:** Bridge winners (win), Master builder, Saboteur, Own goal / Swimmer / Left behind enemy lines (shame).
- **Bots:** lab-only; otherwise random input.
- **Labs:** `bridge`, `bridge_cantilever`, `bridge_idle`, `bridge_place`, `bridge_1v1`, `bridge_3v3`, `bridge_wall`, `bridge_wall_open`, `bridge_wall_home`.
- **Playtest feedback:** asked for the 30/15 s wall with send-home (done); grabbing rough.
- **Suspected issues (suspicions):**
  1. (likely) The drain can be jumped: `JUMP = 5.2` gives ~1.06 s of air, ~5.8 m walking and ~8.5 m sprinting, against 2 m gaps (5.2 m total); the 20 kg cooler can be thrown. Only the 55 kg grill needs a bridge.
  2. (likely) Grill mass is set per match (`Net.players.size() <= 2`), not per team, so in a 2v1 the lone player gets a 55 kg grill they can't lift (DESIGN: a 1-person team gets 30 kg).
  3. (likely) Timeout points use raw head counts, so the bigger team wins uneven matches.
  4. (possible) The flood barely matters: taped planks only go soggy after ~234.5 s (last ~3 s), and players on a bridge are never "in the water".
  5. (possible) `sockets()` ignores team, so raiders can build on the enemy lane; a taped chain reaching x=0 isn't pushed when the wall rises.
  6. (possible) A stolen grill or cooler stays on the enemy half when the wall closes: held hostage for 30 s.

---

### 3.5 Hot Tub Rally
- **Id / format / players / length:** `hottub`, Teams race (RED tub vs BLUE tub). It runs its own state machine on `mode.gd`, not `round_mode`. 1-12 players (CPU Hendersons fill seats). Best of 3 runs, first to 2. Per run: 3.5 s countdown, `RUN_MAX = 70` s, then `END_GAP = 6` s for the second tub. Match clock 330 s. Runs take about 26-48 s.
- **Goal:** get your team's tub down the hill first in 2 of 3 runs.
- **Level layout:** 3 courses, rotating per match: MAPLE HILL (11 m street, about 226 m), STORM DRAIN (10 m banked channel, about 244 m, hairpins), BACK NINE (16 m fairway plus 2.5 m rough, about 253 m).
- **How a round works:** 1) Reset, seat everyone, new driver. 2) 3.5 s countdown. 3) The first tub within 9 m of the finish wins. 4) At 70 s, more `progress()` wins.
- **Rules:** 1 driver plus 5 crew per tub. Driver = `pool[run_n % pool.size()]` of the team's humans. Stowaways are tossed. Overboard riders are reseated after 2 s. A tub with under 1.5 m of progress in 3 s is lifted 6 m forward; one that falls off is reset 4 m back.
- **Win / tie / timeout:** a run timeout uses `p0 >= p1`, so a tie goes to RED. The match goes to more wins. A draw is only possible if the 330 s clock expires, which is practically impossible.
- **Scoring:** one win per run. Winners get `note_all`. No mode coins.
- **Roles and teams:** teams are balanced by humans only. Hendersons pad the smaller crew to the larger one's size, and one leaves when a human joins (`_drop_cpu`). A CPU drives only if the team has no human.
- **Hazards and events:** backing cars, sprinklers, rolling bins (every 3.5-6 s), tyre swings, gushers (3.4 s cycle), golf carts, range balls. Drag: sand +1.1, pond +0.8, rough +0.35.
- **Verbs:** Driver: drive, Jump = boost (×1.7 for 0.7 s, 2.5 s cooldown), Slap = RAM (5 m/s lunge, 1.2 s cooldown). Crew: Grab or Jump = paddle (throttled to one per 0.35 s), Slap = shove the nearest crewmate out.
- **Tuning:** `BEAT = 1.0`, window -0.15/+0.25 s, `STROKE = 1.1` m/s plus `STROKE_CREW = 0.55` per crewmate already on that beat, fading toward `STROKE_TOP = 20`. `TUB_ENGINE = 6` m/s, `PADDLE_BASE = 0.03` (off-beat splash). Crash eject at `dv > 11`.
- **HUD and prompts:** score, per-tub driver and metres left, the leader, the 330 s timer. A role banner and a STROKE bar.
- **Awards:** Wheelman, Stroke captain, Mutineer (shame), Man overboard (shame).
- **Bots:** CPU drivers follow waypoints and ease off when ahead. CPU crew hit 85% of beats.
- **Labs:** `tub`, `tub_crew`, `tub_speed`, `tub_reboard`, `tub_finish`, `tub_rotate` (+`_creek/_golf`).
- **Playtest feedback:** "Needs an overhaul. The goal was unclear, the teams were unclear and the driving was unclear."
- **Suspected issues (suspicions):**
  1. **Driver can change mid-run** (possible). `driver_pid` re-indexes the *current* human list, and `_fix_seats` runs every tick. A join or leave mid-run moves the wheel to someone else.
  2. **Golf finish can be missed** (possible). The finish needs a tub within 9 m horizontally, but the golf surface is ±10.5 m wide. A tub in the outer rough misses `_finish`, runs off the pad and loops through resets.
  3. **The un-wedge is a free skip** (likely). A tub crawling through sand or the pond, or just parked, gets teleported 6 m forward. This softens the hazards.
  4. **Teams drift uneven** (likely). `_fill_cpus` runs only in `intro`. After a leave, that tub stays short. A late joiner on a team with no CPU makes it N+1 vs N.
  5. **1v1 has no crew** (likely). Both tubs are lone drivers, so the paddle and beat core of the intro card never appears. With odd counts, CPU paddlers (85% on the beat) may beat human crews.
  6. **Mismatches** (likely). DESIGN.md says a stroke is +0.75/+0.4, but the code is 1.1/0.55. The 70 s run limit is never shown (the HUD shows the 330 s clock). Timeout ties favour RED.

### 3.6 Tug of War
- **Id / format / players / length:** `tug`, Teams. Own scoring on `mode.gd`. 2-12 players. Best of 3 rounds (first to 2) inside one 180 s match clock. No countdown; a 3 s pause between rounds.
- **Goal:** pull the flag (the middle rope segment) past your line at x = ±5 m.
- **Level layout:** 40 × 20 m yard, mud at |x| < 3. The rope is 25 × 0.8 m segments (x ±9.6). Stumps at (±11.5, -1.6), balloon piles at x ≈ ±13. Teams spawn at x ±5 to 8.2.
- **How a round works:** 1) New rope, respawn, play starts at once. 2) Grab the rope and walk away (a leash spring). 3) Slap = HEAVE on the 0.8 s drum. 4) The flag past ±5 scores.
- **Rules:** one heave per beat per player. On the beat (-0.12/+0.2 s): `0.4·w/size` now, then `share²×(1.3 if the whole team (≥2) hit it) − 0.4·share` (negatives dropped). Off the beat: `0.08·w/size`. Heaves count half in the mud (`w = 0.5`). A smaller team gets extra rope force of ×(big/small − 1). A balloon splash (1.8 m) knocks everyone off the rope for 0.9 s. Use while holding the rope within 2.3 m of your stump (3 m of your truck) tapes it, with HP = 3 × enemy team size. Enemy on-beat heaves tear n HP. Use by their anchor, or while holding a taped segment, rips the tape.
- **Win / tie / timeout:** the first to 2 points. At time-out: more points wins, otherwise the flag's side if |x| > 0.5 m, otherwise a DRAW.
- **Scoring:** one point per round. Winners get `note_all`. No mode coins.
- **Roles and teams:** standard teams, no roles.
- **Hazards and events:** mud, balloons (3 per pile), tow trucks in round 3.
- **Verbs:** Grab = rope or balloon. Slap = heave or throw. Use = tape or rip. Jump = jump.
- **Tuning:** `BEAT = 0.8`, `FULL_CREW = 1.3`, `HEAVE_NOW = 0.4`, `OFF_BEAT = 0.08`, `TAPE_HP = 3`, `SPLASH = 1.8`.
- **HUD and prompts:** score, a flag bar, "k/n on the beat", tape HP, the timer, a BOOM bar.
- **Awards:** Drum major, Heave captain, Water bomber, Tape ripper, Rules lawyer (shame).
- **Bots:** none in matches (only lab dummies).
- **Labs:** `tug`, `tug_1v1`, `tug_2v3`, `tug_even`, `tug_balloon`, `tug_tape`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. **No countdown, and one shared clock** (likely). Rounds start instantly, so the first grab gets free pulls. One 180 s clock covers all rounds, and full crews stalemate by design, so many matches end on time and are decided by the 0.5 m flag tie-break or a draw. Neither is on the intro card.
  2. **Can't tape at rest** (likely). The rope's end sits about 2.5 m from the stump, but the reach is 2.3 m. Taping only works once you have already gained about 0.7 m, which the card doesn't say.
  3. **Balloons hit your own team** (likely). The splash knocks teammates too (only enemy soaks are credited). Carried or stolen balloons still count as live, so their pile stops restocking.
  4. **Tow trucks are untested** (possible). Taping the rope to a truck and driving off can only be countered by on-beat heaves (3 × size HP) or a walk to rip the tape. No lab covers truck tows or rope stretch under truck force.

### 3.7 Neighbor Siege
- **Id / format / players / length:** `siege`, Teams (RED x < 0, BLUE x > 0). A single 240 s round, the first 20 s of it a build phase. 2-12 players.
- **Goal:** knock all 3 enemy gnomes off their birdbaths, or more than they knock by the bell.
- **Level layout:** 42 × 24 m lawn, a 2 m fence plus a 4 m player barrier at x = 0. Gnomes at 8, 13 and 17.5 m from the fence, each with 6 hut slots. Catapult 7 m from the fence, gunner post beside it, 4 shop pads.
- **How a round works:** 1) BUILD (20 s): Use (or drop within 2 m) snaps a piece into a gnome's next slot. 2) SIEGE: the gunner slides the ring and Jump fires the bucket on an exact 55° arc (reload 4 s). 3) The bucket auto-loads junk within 6 m; the pile tops up every 6 s. 4) A gnome 0.55 m off home or tilted is down: +1 point to the enemy.
- **Rules:** a snapped piece takes 2 hits (the mattress 3). Any launched body passing a gnome within `0.3 + reach` knocks it off. Specials go off on contact at ≥ 4 m/s: melon (splash knocks people over), bowling ball (smashes pieces within 1 m), toilet (smashes pieces within 4 m, knocks everything within 4.5 m), robot (marches on the nearest gnome for 20 s). Catch: an enemy body within 1.7 m of a defender holding Grab with empty hands. A lid deflects bodies and makes you splash-proof. Junk that lands in a yard becomes that yard's ammo. Hand-loading a player = AIR MAIL. Players can't cross the fence on foot.
- **Win / tie / timeout:** 3 points wins. At the bell, more points wins; equal is a DRAW.
- **Scoring:** points = enemy gnomes down, winners get `note_all`. In-match allowance (not coins): $0.75/s, +$1 per delivery ($2 for a person), +$3 per catch, +$2 per block, +$5 per gnome, +$5 pity to the team that lost it. Shop: melon $10, bowling ball $20, robot $25, toilet $50.
- **Roles and teams:** standard teams. One gunner per catapult (first come). Everyone else builds, catches, loads or rides.
- **Hazards and events:** the build lock, sky-dropped junk.
- **Verbs:** Grab = carry or catch. Slap = throw or slap. Use = post, shop, snap, load. Jump = FIRE.
- **Tuning:** `RELOAD = 4`, `SNAP_R = 2.6`, `LOAD_R = 6`, `INCOME = 0.75`, `ROBOT_WIND = 20`.
- **HUD and prompts:** score, gnome dots, $ per team, the timer. Arcs, rings and ghost slots for all.
- **Awards:** Gnome slayer, Hand-delivered, Wrecking ball, Safe hands, Lid lord, Artillery officer, Frequent flyer, Architect, Big spender, Saboteur, OWN GOAL (shame).
- **Bots:** none in matches (lab bots only).
- **Labs:** `siege`, `_solo`, `_aim`, `_ride`, `_load`, `_fort`, `_hut`, `_toilet`, `_robot`, `_1v1`, `_3v3`.
- **Playtest feedback:** "The overall mechanics need work. The upgrades weren't clear in their purpose, the catapult was hard to work, and placing stuff was tough."
- **Suspected issues (suspicions):**
  1. **The robot never marches after a real shot** (likely). `_landed` sets `ammo` to the yard it lands in. `_robot_tick` takes the owner from `robot_team` (never set), which falls back to `ammo`, so `enemy == owner_t` and the robot sits idle. `siege_robot` misses it because it spawns the robot in place with no flight.
  2. **Humans can't grab snapped pieces** (likely). The human `_grab_candidate` skips frozen props, and snapped pieces are frozen STATIC. Rip-off, Saboteur and moving a placed piece only work for scripted bots.
  3. **Pity money is pointless** (likely). +$5 to both teams on every gnome, so the money gap never changes.
  4. **Unclear rules** (likely). The bell, the draw case and the build lock are only in the HUD. Jumping during the build spams "Catapults unlock in N s" to everyone.
  5. **Big teams can catch everything** (possible). Exact landings plus "hold Grab within 1.7 m" let a defender parked by each gnome catch almost every shot, toilets included (caught before they burst). 12-player games may stall at 0-0.
  6. **The toilet always kills** (possible). Its burst also shoves gnomes (about 6 m/s), a sure kill within 4.5 m, and income buys 2-3 per match.

---

### 3.8 Cul-de-sac Cup (kart race)
- **Id / format / players / length:** `kart`, FFA race, 1-12 humans; CPUs fill to `CPU_FILL = 4` karts. A single race (not best-of-3) of 3 laps, ~45-55 s each. Timer `time_left = 330`.
- **Goal:** finish 3 laps first. The win goes to the best-placed human who finished.
- **Level layout:** one of 3 tracks at random, never the same twice in a row. MAPLE COURT (W 11, ~594 m). PINECONE PARK (W 10, ~625 m: BMX ×0.8, pond jump needs a boost). BACK ALLEY 500 (W 8, ~549 m: garage doors, pool deck). Grid: 2 columns behind the line, slot z = 5 + (i%8)·2.6 + (i/8)·21.
- **How a round works:** 1) 3.5 s grid countdown, karts locked. 2) Race; laps are counted through checkpoint gates (within W/2+6 of the gate, past its line). 3) The first finisher (any kart, CPU too) starts a 30 s window. The race also ends when all humans have finished, or at 330 s.
- **Rules:** You can't leave your kart. Grass sets speed ×0.55-0.6. Rubber band: humans +6% at last place; CPUs ×0.9 when 25 m ahead of all humans, ×1.08 when 25 m behind. Water sends you back to the last waypoint. Respawn if you gain under 2 m of progress in 7 s (CPUs 5 s). A box gives an item after 0.9 s, only if your hands are empty; the item table is better further back.
- **Win / tie / timeout:** `results_text`: the best human who finished gets "win", even if CPUs placed above them. Humans 2-3 who finished get Podium. No human finished = no win.
- **Scoring:** only awards (wallet: 10 for playing, +30 win, +15 fame, +20 shame).
- **Roles and teams:** none.
- **Hazards and events:** van, mower, garage doors, trampoline, water.
- **Verbs:** jump OR sprint = hop/drift. Slap OR use = item. Grab is unused.
- **Tuning:** `BASE_SPEED = 13.5`, `DRIFT_LVL = [0.7,1.5,2.4]` s → boost `[0.45,0.8,1.25]` s. Spin-outs 0.8-1.2 s (halve speed). Coupon 1.6 s, jet 3 s, floatie 12 s, HOA fine 3 s ×0.7.
- **HUD and prompts:** standings; position, lap, item, drift.
- **Awards:** win, Podium, Fastest lap, Drift royalty, Menace (karts hit), Knows a shortcut; shame: Gnome magnet, Took the scenic route. Humans only.
- **Bots:** route-follow, re-roll shortcuts per lap (never the pond jump), fake-drift boosts, aimed items.
- **Labs:** `kart`, `kart_solo`, `kart_drift`, `kart_<track>`, `kart_jump`, `kart_items`.
- **Playtest feedback:** wanted 3 tracks, more items, handling, sounds (now done).
- **Suspected issues (suspicions):**
  1. (likely) A lone human gets "win" (30 coins) just for finishing, even 4th behind 3 CPUs.
  2. (likely) At 9-12 players, grid slots 8+ start 21 m further back (a handicap). On BACK ALLEY they sit in the last corner (wp15 = (0,34)). Only 8 grid lines are painted.
  3. (likely) If a CPU finishes first, the announce says "<CPU> WINS! Everyone else: 30 s". Humans who miss the window are DNF, with no win for anyone.
  4. (possible) The card says shortcuts aren't slow, but BMX is ×0.8. The card says "First across the line wins", but the win goes to the best human.
  5. (possible) The HOA letter scores +1 "karts hit" per kart fined (up to 11), so Menace becomes an HOA award. Lemonade slips count toward Gnome magnet.
  6. (possible) Items still spin finished karts, crediting the attacker.

### 3.9 Backyard Paintball
- **Id / format / players / length:** `paintball`, Red vs Blue. First to 2 round wins, max 5 rounds if draws. Rounds last up to `ROUND_TIME = 90` s with a 4 s pause; the match is ~2-6 min.
- **Goal:** wipe out the other team (3 hits each) in more rounds.
- **Level layout:** 34 × 26 m fenced lawn. Bases at x = ±15 (spawn, refill). Centre pool, 2 trampolines, 10 hedges. Heckler decks at z = ±16, 2.2 m up.
- **How a round works:** 1) Everyone respawns at base, 30 paint. 2) At 8 s a problem starts. 3) At 45 s a second one joins. 4) The round ends on a wipe-out or at 90 s.
- **Rules:** Hold slap (empty hands) to fire arcing shots: speed 30, gravity 6, wind ×0.6. Teammates are pushed (counts as friendly fire), not hit. At 3 hits you're out → heckler deck after 2.2 s. Refill +12/s within 3.6 m of base. Standing 2 s in the pool washes off 1 hit. Dive: no invulnerability. Players who join after 5 s wait on the deck.
- **Win / tie / timeout:** Wiped out = round lost (both at once = draw). At 90 s: more alive wins, then fewer hits on survivors, else draw. Match: first to 2 points; after round 5, more points wins (equal = draw). If only one team had players at round start, the match ends as a draw (`_winner = 2`).
- **Scoring:** 1 point per round. Winners get `note_all` win; the rest is awards.
- **Roles and teams:** `team_of` puts each joiner on the smaller team. It is sticky (never rebalanced). Out players become hecklers.
- **Hazards and events:** Sprinklers (10 on / 6 off). Biscuit the dog (steals markers; 4 hits send him inside; 20 s immunity per robbed player; gives up a chase after 6 s). Leaf blower (4 s gusts). Robo-mower. Storm (friction 0.15; lightning ring, 1.6 s fuse). Supply crates (RAPID 10 s, MEGA 20 s / 6 shots, BIG HEAD on the other team 15 s).
- **Verbs:** slap = fire / throw balloon; use = dive; grab = marker, Biscuit, balloon.
- **Tuning:** `HITS_OUT = 3`, `AMMO_MAX = 30`, `FIRE_CD = 0.2`, `ASSIST_DEG = 9`, `ASSIST_RANGE = 30`. Balloons: 5 per deck, refilled instantly. A balloon washes 1 hit off allies within 2.4 m, or knocks enemies for 1.2 s.
- **HUD and prompts:** score, alive pips, problems; paint, hits; reticle.
- **Awards:** Sharpshooter, Eliminator, Heckler of the year, Action hero, Untouchable, Dog catcher; shame: Human canvas, Friendly fire, Lost a marker to a dog.
- **Bots:** labs only.
- **Labs:** `paintball`, `_1v1`, `_3v3`, `_bighead`, `_dog`.
- **Playtest feedback:** Biscuit pinned one player all round; players wanted to take him out. Both FIXED.
- **Suspected issues (suspicions):**
  1. (likely) Balloons have no per-heckler cooldown, and a deck refills at once. At 8-12 players, hecklers stun-lock enemies (1.2 s each) and keep allies alive indefinitely (−1 hit each).
  2. (likely) If only one team is present at round start (host alone, friend loading), the round is uncontested and the whole match ends as a draw after 90 s.
  3. (likely) A forced single-problem rotation (`paintball_dog`, `--pb-problems=x`) makes the second problem a duplicate. `_spawn_dog` runs twice, orphaning the first Biscuit (never despawned), and `_tick_dog` runs twice per tick.
  4. (possible) A balloon nobody threw (`last_toucher` 0) knocks everyone near it. If pid 0 then leads `balloon_hits`, `award()` skips the Heckler award.
  5. (possible) A trampoline bounce (apex ~6.3 m) may clear the deck barriers (top y ~5.1, 6.5 m away), putting a live player on the deck. Worth testing.
  6. (possible) Base camping: instant refill at spawn, plus a timeout tiebreak on alive count, rewards hiding. Mega splash also hits teammates, which counts as friendly fire.

### 3.10 Lunch Wars
- **Id / format / players / length:** `lunch`, Red vs Blue tech war. 3v3 by default, up to 6v6. `team_size = max(3, ceil(humans/2))`. Bots fill empty slots. `MATCH_TIME = 1200` s, or until a steal.
- **Goal:** carry the enemy LUNCH BOX to your own PICNIC BLANKET.
- **Level layout:** mirrored ~110 × 36 m yard. Each side has a clubhouse at |x| = 45: 12 wall pieces including a door, 2.2 m tall, no roof. Also per side: blanket (39, 5.5), nap tent, 6 factory plots, store, 4 tower plots, team pads. Between the yards run the main road (sandbox) and the back alley, joined by a pocket with a kiddie pool. The lunch carry is ~85 m.
- **How a round works:** 1) 40 s to pick a toy box, then auto-pick. 2) Factories send waves every `WAVE_T` 12-18 s; at tier 4 a boss comes every 3rd wave. 3) Allowance every 10 s. 4) Supers unlock at 8:00. 5) Recess at 16:00. 6) A steal ends the match; otherwise the bell rings at 20:00.
- **Rules:** Allowance per slot = 36/n (bots ×0.7) + send bonus; 60% wallet, 40% pot. Upgrades 60/110/200, teammates can chip in. SEND = 3 units now plus $2 per tick forever. Supply cap 30 per team (+10 for sends). Batteries come from toys and KO'd kids. A torn wall pays the pot $15, a tower $20. The team behind on walls gets a pot bonus and 25% off towers. Kids have 100 HP (bots 60); at 0 they nap 5 s (8 s late). A fallen wall carried near a gap snaps in at 60% HP. Only enemy kids can grab the lunch; one slap drops it. An own-team touch sends it home; left alone it returns after 10 s (20 s late).
- **Win / tie / timeout:** an enemy-held or dropped lunch within 2 m of a blanket wins at once. At the bell, more wall pieces standing wins (`_pieces_up`, HP ignored); equal = draw. Only humans are noted for the win.
- **Scoring:** coins from awards and the win.
- **Roles and teams:** a joiner takes the last bot slot (tree, tier, wallet) on the team with fewer humans. Beyond 6 humans a player is a helper with no factory. A leaver's slot reverts to a bot.
- **Hazards and events:** Recess (last 240 s): walls take ×1.5, factories ×2. WHISTLE ($100, 90 s cooldown): freezes enemy toys 5 s. BELL ($120): your toys ×1.8 for 15 s.
- **Verbs:** use = pads; slap = toys, kids, walls, towers; grab = lunch, walls, toys.
- **Tuning:** `PIECE_HP = 200 × (0.6+0.4·team_size/3)`, +25% per reinforce level ($70/120/180). `TOWER_HP = 450` (same scaling). Human slap: 14 to toys, 5.6 to buildings, 15 to kids. `MULT`: smash vs buildings 2.0, pop vs fliers 2.0.
- **HUD and prompts:** walls, toys, pot; phase; lunch alerts; pad costs.
- **Awards:** Lunch thief, Recess monitor, Tycoon, Generous, Contractor, Bot bully, Toy breaker; shame: Dropped the lunch.
- **Bots:** repair, chase thieves, return the lunch, defend; shop slowly; never steal.
- **Labs:** `lunch`, `lunch_bots`, `lunch_6v6`, `lunch_pick/heist/repair/siege`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) Grabbing a toy disables it. `_toys_tick` skips movement and attacks while `grabbers > 0`, and toys aren't `nograb`, so one kid holding a boss neutralises it safely.
  2. (likely) The heist is nearly impossible: ~85 m carry under drag, one slap drops it, any defender touch sends it home, and toys retarget the carrier. Matches will mostly end on the wall count, which ignores HP, so a late 60%-HP snap-repair can flip the result.
  3. (likely) `SEND_BONUS = 2` is per slot and not scaled by team size, while the base share is 36/n. At 6v6 one send is +33% income. The fixed `SUPPLY_CAP = 30` fills at 10 tier-3 toys across 6 factories, stalling waves.
  4. (likely) A send at the cap still charges and still grants +$2 per tick (`_send` breaks the spawn loop but always adds `bonus`). That makes it a pure income buy, which the prompt doesn't say.
  5. (possible) With no roof and 2.2 m walls, a kid on a toy or prop might reach over and grab the lunch without breaking a wall. Enemies can also carry your fallen walls away to block repairs.
  6. (possible) Card mismatch: "heavy, no sprint" is only a drag force; "Mega Teddy hugs make you drop things" is just `knock(1.5)`.

---

### 3.11 Line Tower Wars
- **Id / format / players / length:** `ltw`, FFA lane defense, one 20-min match (`MATCH_TIME = 1200`). Yards = max(4, humans), 2..12; bots fill the rest.
- **Goal:** last yard standing: keep pests out of your back door.
- **Level layout:** one fenced yard per player, 21 m apart. 11 x 18 grid of 1.3 m tiles; one gate tile (row 0), one door tile (row 17); 6 send pads on the driveway; spawn on the patio.
- **How a round works:** 1. Start with $60 and 20 lives; income of 10 + sends is paid every 12 s. 2. Use on a tile opens a build/upgrade/sell menu (you freeze). 3. Send pads queue pests into the next living yard. 4. Leaks cost lives; at 0 the yard is overrun and skipped.
- **Rules:**
  - A build is refused if it would block the path (8-way Dijkstra, no corner cutting), trap a pest, or land on one.
  - Drones fly over the maze. Selling refunds 75%.
  - A send is refused when the target's queue is ≥ 40.
  - Pest HP is multiplied by `1 + clock/300`.
  - RUSH HOUR from 13:00: every 20 s, batch n puts 2+n mowers, n/2 trucks and (from n = 3) n drones into every yard.
- **Win / tie / timeout:** one yard left: it wins (if none are left, the last one knocked out wins). If every human yard is overrun, a bot wins at once via `_best_of`. At 20:00, most lives, then income, then lowest yard index. No draws.
- **Scoring:** lives only. Bounty per kill goes to the yard: 1/2/4/5/1/20, not scaled by HP growth. Sends ($, +income, unlock):
  - gnome $6 (+1)
  - raccoon $12 (+2, 0:45)
  - mower $25 (+3, 2:30)
  - drone $30 (+3, 4:00)
  - flamingo x5 $45 (+4, 5:30)
  - ice cream truck $200 (+12, 9:00; costs 5 lives)
- **Roles and teams:** none. Humans take the first living bot yard in index order; leavers' yards go back to bots.
- **Hazards and events:** unlocks, HP growth (x5 at 20:00), rush hour.
- **Verbs:** Use = menu / send pad. Stick/W-S picks, Use/Jump OK, Slap closes.
- **Tuning:** gadgets (L1 cost/dmg/cd/range):
  - SPRINKLER $10/8/0.7/3.2 (water)
  - LAUNCHER $35/26/1.1/6.0 (the only anti-air)
  - BBQ $45/15/1.4/3.4 (1.6 m splash)
  - POOL $30, 3 dps, slow 35-60%
  - TRAMPOLINE $40, bounces 2-4 tiles, cd 4.0-2.5
  - `MAX_QUEUE = 40`, `MAX_IN_LANE = 70`.
- **HUD and prompts:** send ring with lives, timers, your panel (lives, gold, incoming, maze length); tile outline green/red/yellow, path dots.
- **Awards:** Tycoon, Exterminator, Worst neighbor (lives taken by your sends), Architect (longest maze); shame Leaky.
- **Bots:** walk to the tile or pad and then act. Serpentine plan; gadget value kept near what they have sent + 80; launchers for drones.
- **Labs:** `ltw_path`, `ltw_kill`, `ltw_send`, `ltw_menu`, `ltw_bots` (ends in 8-21 min), `ltw_load`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) Rush hour jams the gate. Rush pests fill the same uncapped queue that the `MAX_QUEUE` check in `send()` counts, and a lane at 70 pests stops draining, so late player sends are refused as "gate is jammed".
  2. (likely) Rush hour probably decides most matches by itself. Trucks at 13:20 have ~8.1k HP and cost 5 of 20 lives; by 18:00 a batch is 22 mowers, 9 trucks and 20 drones every 20 s. Expect simultaneous wipes, settled by "last knocked out" or lane index.
  3. (likely) Sprinkler spam dominates: 1.14 dps/$ vs 0.67 for the launcher, plus x1.4 vs metal.
  4. (likely) With 2 humans the ring is lopsided: the humans sit in yards 0 and 1, so A attacks B while a bot attacks A.
  5. (possible) Two L3 trampolines can push a pest back faster than it walks (re-bounce 0.6 s after landing), stalling it indefinitely.
  6. Mismatches: the header says income every 10 s (the code uses 12); the spectator prompt says "Next round you get a yard!" (there is no next round).

### 3.12 Team Line Tower Wars
- **Id / format / players / length:** `tltw`, Teams RED vs BLUE, one 20-min match. Yards per side = max(3, ceil(humans/2)), up to 6; bots fill. BLOCK PARTY overtime starts at 14:00.
- **Goal:** knock over all of the other team's shared flamingos.
- **Level layout:** street with each team's 4-pad HOA board; 7 x 16 grids of 1.5 m cells, entry/exit = any top/bottom-row cell; 5 send pads per patio.
- **How a round works:** 1. Each slot has $80 and 10 income every 12 s; team flamingos = 20 + 15 x team_size. 2. Use on the cell in front builds your kit (Rotate cycles); tap Use on a tower to upgrade (any teammate pays), hold 0.9 s to sell your own for 70%. 3. Pads send into the enemy yard straight across. 4. Neighbourhood waves every 45 s from 1:00 hit every yard.
- **Rules:**
  - 4-way BFS pathing. A build is refused if it would close the path or if a pest is on, heading to, or trapped by that cell.
  - Leaks cost the pest's lives (drone 2, mower 2, president 5). Wave pests cost 1 (the president 3). The sender gets 3 x the flamingos lost.
  - Slap does 12 damage to ground pests in your team's yards.
  - At 14:00 waves come every 25 s, income is x1.5 and HP grows +8% per minute.
- **Win / tie / timeout:** a team at 0 flamingos loses. If both hit 0 on the same tick, the tiebreak is income, then kills, else a draw. At 20:00, more flamingos wins, then the same tiebreak, else "A DRAW".
- **Scoring:** bounties go to the tower's builder. Sends ($, +income, unlock):
  - 3 gnomes $10 (+1)
  - 2 raccoons $20 (+2)
  - mower $40 (+3, 2:00)
  - 2 drones $55 (+4, 4:00)
  - president $130 (+8, 7:00)
- **HOA board ($40 per press):**
  - WATER PRESSURE 120/220/360 (+15% team tower damage per level)
  - MORE FLAMINGOS $140 (+6, at most 3 times)
  - BLOCK PARTY $180 from 3:00 (5 gnomes + 2 raccoons at 1.5x HP into every enemy yard; chippers gain income)
  - HELP A NEIGHBOR (gives $25 to your poorest teammate)
- **Roles and teams:** joiners take a bot slot on the side with fewer humans; if full, a new yard pair opens (+15 flamingos each). Leavers become bots.
- **Hazards and events:** waves are gnomes (3 + w/2), raccoons every 3rd, mowers every 5th, drones every 7th; a president every 4th from w = 16. Then the party (see Rules).
- **Verbs:** Use = build/upgrade/sell/pads. Rotate = next kit. Slap = 12 damage to pests.
- **Tuning:** towers (L1 cost, dmg L1-L3, cd, range):
  - HOSE $10, 7-26, 0.55 s, 3.2, hits air
  - SPRINKLER $30, 4-14, 1.1 s, 2.6, hits air, slows 35-55%
  - BBQ $45, 32-125, 1.25 s, 4.2, ground only
  - TRAMPOLINE $35, range 1.75; bounces 2-4 cells, double damage to the president
  - `LANE_CAP = 40` alive pests per yard, with no queue cap.
- **HUD and prompts:** flamingo bars, team income/pests, wave timer, send feed, your panel, build ghost.
- **Awards:** Pest control, Landscaper, Mail-order menace, Tycoon, Good neighbor; shame Left the gate open.
- **Bots:** serpentine plan; send ~35% of spending (15% leaking, 50% at 16+ towers); HOA chip-ins when rich; send without walking to a pad.
- **Labs:** `tltw_path`, `tltw_build`, `tltw_towers`, `tltw_send`, `tltw_3v3`, `tltw_6v6`.
- **Relation to LTW:** a separate ~2300-line file that shares no code with LTW. Grid, pathing, building, towers, escalation, net and bots are all written twice. The same names mean different things: SPRINKLER is the $10 maze filler in LTW but a $30 slow here. Fix bugs twice; issue 1 below cannot happen in LTW (bounties go to the yard).
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) Towers belong to a peer id. A takeover or leave gives the slot a new pid, but `towers[*].owner` keeps the old one, so that maze's bounties go to nobody and nobody can sell it.
  2. (likely) HOA prices are flat while the effects scale with team size. BLOCK PARTY sends 42 pests at 6v6 vs 7 at 1v1, and +6 flamingos is a big share of 35 lives but a small share of 110.
  3. (possible) The ghost uses the body's yaw, but the server builds on `p.facing` (the move-input direction), so a different cell can be built while turning. Refused builds give no feedback (`_say` is a no-op).
  4. (possible) Late-opened yards start with $80 and no maze, while waves are already at 2.8x+ HP.

### 3.13 Sprinkler Jump
- **Id / format / players / length:** `sprinkler_jump` (add-on), FFA, 2-12 players. Best of 3 rounds of 55 s each; first to 2 wins.
- **Goal:** stay dry while a sweeping sprinkler arm speeds up.
- **Level layout:** 7.7 m fenced circle, 1.6 m hub, 7 m arm, 6 slippery puddles, porch outside for the soaked. Spawn ring r 4.2 (>6 players: 3.0 / 5.4).
- **How a round works:** 1. The arm starts at a random angle/direction, spinning up at 2.6 rad/s². 2. Every 6 s a speed-up or reversal, hissed 1.6 s ahead. 3. From 40 s, overtime: a speed-up every 2.5 s, up to 1.7x the cap. 4. Hit: flung, then to the porch after 1.4 s.
- **Rules:**
  - Hits are computed in code from the arm's swept angle.
  - Low arm: hit if your feet are below 0.45 m. High blue arm (round 3): hit if your head is above 1.9 m (a standing head is at 1.7).
  - A hit within 2 s of being slapped credits the slapper. Leaving the yard counts as soaked; mid-round joiners sit out.
  - Round 1: one low arm, 1.6 rad/s, +0.42 per step, cap 4.4.
  - Round 2: two low arms, 1.2 rad/s, +0.28, cap 2.8, reversals.
  - Round 3: low + high arm, 1.3 rad/s, +0.3, cap 3.0, reversals.
- **Win / tie / timeout:** the last one dry wins the round. If the last players are hit on the same tick, they share it. At timeout, every survivor shares the round. Tied match winners share the match.
- **Scoring:** round wins only.
- **Roles and teams:** none.
- **Hazards and events:** speeds by the end of the round:
  - Round 1: 4.4 rad/s at 38.5 s, ~5.9 by 53.5 s.
  - Rounds 2/3: reversals at 12 and 30 s; ~3.6 / ~3.9 by the end.
- **Verbs:** Jump clears the low arm: feet above 0.45 m ~0.87 s, head above 1.9 m ~0.98 s, so in round 3 land before the blue arm (π/ω later). Slap = shove.
- **Tuning:** `LOW_TOP = 0.45`, `HIGH_BOT = 1.9`, `STEP = 6`, `OVERTIME = 40`, `OT_STEP = 2.5`, `OT_CAP = 1.7`, `WARN = 1.6`, `SPIN_ACCEL = 2.6`, `ROUNDS_CFG` (above).
- **HUD and prompts:** "Still dry: X of Y", speed bar, announcements.
- **Awards:** Lawn hurdler, Yard bully (people shoved into the arm); shame First one soaked (≥3 players).
- **Bots:** jump at a 0.5 s ETA plus an error that grows with speed. Shove neighbours just before the arm arrives. Labs/smoke only.
- **Labs:** `sj_jump`, `sj_hit`, `sj_duck`, `sj_match`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) You can be soaked the instant GO is called. `_hits_tick` hits anyone within the arm's half-width even while it isn't moving yet, and the arm's random start angle ignores where players spawned. At 8 players about a quarter of round-1 starts have someone under it, roughly double in round 2. Shoves onto it during the countdown work too.
  2. (possible) Rounds 2-3 never reach their cap before overtime, so timeouts with many survivors are likely at 12 players, and the match can have several shared winners.
  3. (possible) Bots assume a constant speed, so they mistime jumps around reversals.

---

### 3.14 Yoga Ball Sumo
- **Id / format / players / length:** `bumper`, FFA, 2-12. 15 s arena vote, then best of 3. `round_time = 75` s.
- **Goal:** be the last ball still on the arena.
- **Level layout:** vote hall with 3 pads. Arenas: POOL (tilts up to 9 deg, jump 6.5 m/s), TRAMPOLINE (tilt 5, bounce 0.8, jump 9.5, safety net), DECK (square, tilt 6). Floor = 3 m centre disc that never falls + rings to 5.5 / 8 / 10.5 m. 5+ players get 3 rings, 2-4 get 2. Spawn circle r = clamp(2.5+0.55n, 4, edge-1.6).
- **How a round works:** 1) fresh balls on the spawn circle; 2) bump and dash while the hazards ramp up; 3) a ball below the floor, or past the edge and low, is out; the rider becomes a pie thrower; 4) last ball wins.
- **Rules:** one life. A knock-off is credited to the last ball or pie hit within 4 s, otherwise it counts as a self-fall. No dashing while braced. Mid-round joiners spectate.
- **Win / tie / timeout:** <= 1 alive ends the round. If the last balls go out on the same tick, the highest `lp.y + _inside` wins. Timeout: alive players with the most knock-offs; ties share the round.
- **Scoring:** +1 round point per ball knock-off (pies give none). Generic award ledger only.
- **Roles and teams:** none. Arena size depends on player count.
- **Hazards and events:** ring crumble, 5+ players: 13 / 36 / 58 s; 2-4 players: 13 / 50 s. Each ring takes 20 s (ring 1: 16 s), tiles warn 1.8 s first. Faster with <= 3 alive. Tilt toward the crowd, growing over 55 s. Junk from 17 s (every 5.5-9 s, max 2). Sprinkler arm from 32 s (spins 1.1 -> 2.2 rad/s, reverses). Trampoline net panels drop from 7 s, one per 0.7 s.
- **Verbs:** move = roll; jump = hop; slap = dash (+7.5 m/s, 1.6 s cd); hold grab = brace (2.6x mass, slow, takes x0.35 knockback). Out: grab a pie, slap to throw it (+4.5 m/s shove).
- **Tuning:** `TOP = 8`, `DASH = 7.5`, `DASH_HIT = 1.5`, `PUNCH = 0.55`, `RECOIL = 0.3`, `BRACED = 0.35`, `BRACE_MASS = 2.6`, `MAX_SPEED = 16`.
- **HUD and prompts:** vote counts; "still on: n"; most knock-offs; control and pie prompts.
- **Awards:** Sumo champion, Heckler of the year (pie assists), Pie artillery; shame: Rolled off by themself.
- **Bots:** chase the nearest ball aiming outward, retreat near the edge, dash when close, brace at the edge, hop the sprinkler. Out bots throw pies.
- **Labs:** `bumper_knock`, `bumper_pies`, `bumper_vote`, `bumper_pool` / `_tramp` / `_deck` (8-bot matches).
- **Playtest feedback:** this replaced Cart Derby ("we've already got 2 driving games"). The user chose 3 arenas, all hazards, no power-ups, and pie-throwing spectators. Not playtested yet.
- **Suspected issues (suspicions):**
  1. (likely) Timeouts give shared wins. The centre disc never falls, and with 5+ players ring 1 starts at 58 s and isn't gone by the 75 s buzzer. `timeout_winners` then gives the round to every alive ball tied on knock-offs (often all at 0), so several round and match winners are possible.
  2. (likely) The "hung on longer" survivor still goes through `_knocked_out` (in `_outs_tick`) before `end_round([survivor])`, so the winner can collect the self-fall shame or give away a knock-off point.
  3. (likely) Pies leak across rounds. `setup_round` clears `_piles` but doesn't despawn the pie props, so the refill spawns new pies inside the old ones every round.
  4. (possible) Nothing handles a fall during the vote: `server_tick` returns before `_outs_tick`, and `on_player_fell` ignores riders. A ball that falls out of the hall has no recovery path.

### 3.15 Lawn Chairs
- **Id / format / players / length:** `lawn_chairs`, FFA, 2-12, best of 3. A hidden 95 s safety cap; rounds end by elimination (4+ players) or points (2-3). About 10 s per stop; 12 players take ~6 stops (~65 s).
- **Goal:** be seated when the music stops; last one in (or first to 3 points with 2-3 players) wins.
- **Level layout:** fenced 18 x 18 m yard, radio table at the centre, a ring of chairs, a sofa labelled "NOT A CHAIR", Biscuit's doghouse in a corner.
- **How a round works:** 1) chairs = players - out_per_stop (1 for <= 5 players, else ceil(n/3)); with 2-3 players, n-1 chairs and nobody goes out; 2) music; 3) the music cuts: either HUSH 0.7 s then SIT! (3 s window), or a FAKE then more music; 4) check: seated players score +1, and with 4+ players the standing ones are out; 5) reveal 1.5 s; extra chairs are folded or thrown back in.
- **Rules:** {use} sits within 1.4 m of a free upright chair. {jump} stands. Sitting during a fake = launched ("jumped the gun"). Sitters hold on with a spring capped at 370 N. They lose the seat if dragged 0.75 m away, if the chair tips over, after 3 slaps within 2.5 s, or if thrown after being held >= 0.8 s. Out players can grab and slap sitters (at half pull) but get knocked if they grab chairs during a stop. Seats left empty at the check go to the standing players with the longest sit time. If nobody sat at all, nobody is out.
- **Win / tie / timeout:** 4+ players: last one in wins. 2-3 players: everyone at >= 3 points at a check wins (shared). Timeout: alive players with the most points; if all have 0, every alive player wins.
- **Scoring:** +1 per stop seated. No mode-specific coins.
- **Roles and teams:** none. `small_mode` = roster < 4.
- **Hazards and events:** fake chance per stop 0.15 / 0.30 / 0.40 in rounds 1 / 2 / 3, never on the first stop, max 2 per round. Biscuit (rounds 2-3, stop 1 or 2) steals a free chair and buries it; any touch makes him flee. Round 3 can have a second run with >= 6 alive. Mrs. Okafor throws lost chairs back during the music, except in its last 1.5 s.
- **Verbs:** use = sit; jump = stand; grab = drag a sitter or yank the chair; slap = 3 quick slaps unseat (sitters can slap back); hold slap = throw a chair over the fence.
- **Tuning:** music 6-9 s for the first stop, 4-7 s after, 3-6 s in round 3; `SIT_WINDOW = 3`, `GRIP_N = 370` (a grab is 420), `UNSEAT_DIST = 0.75`, `TUG_MIN = 0.8`, `HECKLER_PULL = 0.5`, `FAKE_P = [.15,.30,.40]`, `POINTS_TO_WIN = 3`, `LOB_LATE = 1.5`.
- **HUD and prompts:** still-in and chair counts (or points), the out list, a SIT! countdown, context prompts. No timer shown.
- **Awards:** Musical Genius, Chair Thief, Over the Fence, Heckler of the Year, Biscuit's Rival; shame: Jumped the Gun, First One Out.
- **Bots:** circle the ring, sit on SIT! (some sit as soon as the music cuts), and tug the nearest sitter if they have no chair. Out bots tug sitters and throw chairs.
- **Labs:** `lc_sit`, `lc_tug`, `lc_twists`, `lc_small`, `lc_round12`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) With 3 players and 2 chairs, two players score almost every stop and often reach 3 points at the same check. They share the round, and the match can end with 2 winners. Timeouts also tie: everyone still in usually has the same stop count.
  2. (likely) The card's "No seat, you're out" is wrong for 2-3 players (first to 3 points, nobody out).
  3. (likely) A late joiner in small mode isn't eliminated and isn't added to `alive`, so `_try_sits` rejects them while the prompt says "{use} SIT!". They still add a chair through `_wanted()`.
  4. (likely) Dragging someone off alone does little: the longest-sit rescue in `_check` gives the empty seat back to the person just dragged off. A steal only removes them if the stealer sits there, so heckler steals almost never eliminate anyone. This is unclear to players.
  5. (possible) Chairs lost mid-stop mean extra eliminations: `empty = min(_wanted(), chairs.size()) - seated`. Chairs thrown out late in the music, buried by Biscuit, or tipped over count as lost, and hecklers can still bump chairs over during a stop. `_upright_all` only runs when the music starts or stops.

### 3.16 Yard Sale
- **Id / format / players / length:** `yard_sale`, FFA, 2-12, best of 3, 60 s rounds (always run to the clock).
- **Goal:** have the most dollar value on your own blanket at the buzzer.
- **Level layout:** fenced 25 x 25 m yard (things over the fence are gone), 4 tables with 12 item slots, the Flamingo pedestal at the centre, one 1.3 m blanket per player on a 9 m ring. You spawn next to your blanket.
- **How a round works:** 1) all slots are stocked; 2) grab items and carry or throw them onto your blanket; 3) restock 1 + n/2 items every 5 s; 4) twists; 5) highest stash at 60 s wins.
- **Rules:** banking is live: your stash is the value x health of the unheld, settled items on your blanket. If the owner stands within 1.5 m of their blanket's centre (not knocked), its items can't be grabbed, but slaps still knock them off. Grabbing something another player is carrying snatches it: the newest grabber keeps it, then it is locked for 1 s. Slapping a carrier makes them drop it.
- **Win / tie / timeout:** timeout only: highest stash if > 0; equal stashes share the round, and all-zero means nobody wins. A match tie on round wins goes to the most money banked over the match.
- **Scoring:** round points = stash dollars. No mode-specific coins.
- **Roles and teams:** none. A late joiner gets a blanket in the biggest gap on the ring.
- **Hazards and events:** Bargain Barb (9 s): an NPC who buys items off the tables or the pedestal, then rests 4.5 s. HALF PRICE (18-30 s): one kind is halved everywhere, blankets included. Golden Flamingo (33 s): $120, 14 kg. Rain (38-43 s, 3 s warning, lasts 7 s): when it stops, anything not held and not banked is x0.6.
- **Verbs:** grab = pick up / snatch / raid; slap = knock a carrier or items; throw = toss onto a blanket.
- **Tuning:** value / kg: radio 15/3, plant 10/3, gnome 20/8, lamp 30/6, guitar 40/5, speaker 35/10, TV 60/18, balloon 5/0.5, flamingo 120/14. Carry drag k = (kg - 4) x 0.6 (cap 13); the TV leaves you at 40% speed. `GUARD_R = 1.5`, `SOAK = 0.6`, `SNATCH_CD = 1`.
- **HUD and prompts:** top-6 stash list, HALF PRICE line, rain countdown, grab and bank prompts.
- **Awards:** Biggest haul, Five-finger discount, Snatch artist; shame: Butterfingers.
- **Bots:** pick items by value over distance and mass (a steal trait weights raids), slap carriers, carry items home; careful bots guard their blanket in the last 7 s.
- **Labs:** `ys_bank`, `ys_steal`, `ys_match`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) Players who leave keep scoring. `blankets` and `stash` keep departed ids, `_bank_tick` still writes their `round_points`, and the base `timeout_winners` reads them, so a player who left can win the round.
  2. (likely) Turtling: standing on your blanket makes the whole stash ungrabbable. The only counter is slapping the owner or slapping items off, so the last ~25 s can stall with everyone parked on their own blanket.
  3. (likely) Value balance: the guitar is worth 8 $/kg with almost no drag; the TV is worth 1.5x as much but cuts you to 40% speed. `DRAG_MAX` is never reached (max k = 8.4).
  4. (possible) Late-joiner blankets can overlap at ~12 players (the candidate spots are 2.36 m apart, the blankets 2.6 m wide). `_blanket_at` returns the first match.
  5. (possible) Barb can buy the Golden Flamingo off the pedestal; the card doesn't say. She is also grabbable, and her buy timer keeps running while she is held.

### 3.17 Patio Panic
- **Id / format / players / length:** `patio_panic`, FFA, 2-12, best of 3, 60 s rounds (timer shown), about 8 calls per round.
- **Goal:** be on the called colour when the other boards drop; last one dry wins.
- **Level layout:** a 19.2 m pool with a deck of 2 x 2 m boards: 5x5 for 2-3 players, 6x6 for 4-6, 7x7 for 7-9, 8x8 for 10-12. Invisible rim walls; 4 corner flags show the call; soaked players sit on a lounge.
- **How a round works:** 1) 4 colours spread evenly; 2) a call (announcement + flags); every other board shakes for the warn time; 3) they drop, players on them fall in and are out (centre below y -0.4); 4) the boards rise again after ~2.3 s in new random colours; 5) a calm pause, then the next call.
- **Rules:** be on a called-colour board at the drop. Slap shoves (credited for 2.5 s). Out players watch from the lounge.
- **Win / tie / timeout:** the last one dry wins; if everyone left falls on the same tick, they share it. Timeout: everyone still dry shares the round.
- **Scoring:** round wins only.
- **Roles and teams:** none. Deck size follows the headcount.
- **Hazards and events:** warn = max(1.35, 3.0 - 0.2k) s; calm = max(0.7, 2.2 - 0.18k) s. The cycle shrinks from 8.0 s to ~5.6 s. Colours grow from 4 to 6 (+1 per 3 calls). From call 2 on, the call is one of the two scarcest colours.
- **Verbs:** slap = shove; sprint = reach far boards; jump = hop (doesn't save you).
- **Tuning:** `OUT_Y = -0.4`, `FALL_G = 16`, `DOWN_HOLD = 1.8`.
- **HUD and prompts:** "CALL: X", "On deck: n of m", flag colours, blinking boards.
- **Awards:** Deck bully, Board certified; shame: First in the pool (3+ players).
- **Bots:** react after 0.3-0.9 s, go to the nearest safe board (sometimes the second nearest), sprint if far, shove neighbours.
- **Labs:** `pp_call`, `pp_match`.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. (likely) The no-repeat check in `_pick_call` (`c != call_col`) never applies, because "rise" sets `call_col = -1` before the next call. The same colour can be called twice in a row, and anyone already on it survives for free.
  2. (likely) A doomed player can win by staying in the air. The round ends on the first tick `alive <= 1`, so when the last two drop on the same call, the one still falling (who jumped) wins alone. The `_fell_now` tie only covers the exact same tick.
  3. (likely) Timeouts give many shared wins: every dry player wins the round. At 2-3 players (25 boards) eliminations depend on shoving, so all-dry timeouts and multi-winner matches are plausible. Suggest sudden death.
  4. (possible) Readability: the only cue is colour (6 colours, RED / PINK / PURPLE close), with no colour-blind pattern. Soaked players have nothing to do.

---

### 3.18 Fuse Box
- **Id / format / players / length:** `fuse_box` (add-on), FFA elimination, 2-12 players, best of 3. Rounds are 75 s. Labs: 38-48 s rounds (8 bots), 57-63 s (12 bots).
- **Goal:** Flip a breaker switch on your turn without hitting the bad one. The last player not zapped wins the round.
- **Level layout:** 16 x 14 m garage; panels BACK (z = -7), LEFT (x = -8), RIGHT (x = +8); spawn ring in the middle.
- **How a round works:**
  1. A shuffled queue rotates turns.
  2. Panel count follows players still in: 1 panel for up to 4, 2 for 5-6, 3 for 7+.
  3. On your turn you have 5 s to press use at a knob within 1 m. After 0.45 s the switch resolves: safe passes the turn, bad means ZAP, you're out, and that panel resets.
  4. If time runs out, a random switch is flipped for you.
- **Rules:** Flipped switches stay down.
  - A knocked body within 0.62 m of a knob flips it.
  - If the turn holder is bumped, it counts as their flip, blamed on whoever slapped them in the last 2 s.
  - If any other alive player is bumped, a safe switch just disappears; the bad one zaps the bumper.
  - Zapped players heckle; their bodies flip nothing.
  - Side panels shut off once they're surplus.
- **Win / tie / timeout:** The round ends when 1 or fewer are alive (0 alive = nobody wins). On timeout, every alive player gets the round win. Match: first to 2 round wins, or most wins after 3, shared on ties.
- **Scoring:** Round wins only.
- **Roles and teams:** None (one turn holder per panel).
- **Hazards and events:** POWER SURGE when under 30 s remain: turns drop to 3.5 s and reset panels get 2 fewer switches (minimum 3).
- **Verbs:** use flips a switch (grab works too). Slap shoves people into panels.
- **Tuning:** `TURN_T = 5.0`, `SURGE_T = 3.5`, `REACH = 1.0`, `BUMP_R = 0.62`, `BLAME_T = 2.0`. `sw_count = clamp(ceil(alive/panels) + 2, 4, 5 with 3 panels else 7)`.
- **HUD and prompts:** Players left; per panel turn holder, seconds, switches up. Your-turn prompt with countdown; bolt marker over the turn holder.
- **Awards:**
  - Fame: Steady hands, Electrician from hell (people framed into the bad switch).
  - Shame: Paralysed by choice (timeouts), First one fried (only with 3+ players).
- **Bots:** Turn: random switch after 0.5-2.3 s (8%: 9 s, a forced timeout). Off turn: ~30% of the time (45% zapped) shoves the turn holder.
- **Labs:** `fb_zap`, `fb_safe`, `fb_bump` (mechanics); `fb_match` (8 bots), `fb_big` (12 bots) full matches. All pass.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. **Shared match wins (likely).** Both bot matches had 3 different round winners, so the match was a 3-way shared win. 1-1-1 is the normal result at 8-12 players.
  2. **Panel assignment ignores distance (likely, 5+ players).** `_next_player()` gives the next player whichever panel frees first. LEFT and RIGHT are 16 m apart, about 3 s at 5.5 m/s, against a 3.5 s surge turn. The result is forced random flips and an unearned "too slow" shame award.
  3. **Stun-lock (likely).** Input is ignored while knocked. Repeated slaps can run out the turn holder's clock. The timeout sets `blame = 0`, so the victim gets the too-slow shame and the shover gets nothing.
  4. **Double zap (possible).** With 2 players alive on two panels, both can hit the bad switch in the same tick. `end_round([])` then gives nobody the win.

### 3.19 Backyard Poker
- **Id / format / players / length:** `poker` (add-on, with cards.gd and table_ui.gd). One match of No-Limit Hold'em lasting 660 s (11 min), then the current hand is the last; not best of 3. 1-12 players. Bots fill the table to 6 seats; there are at most 12 seats.
- **Goal:** Have the most chips when time runs out, or be the last player with chips.
- **Level layout:** Patio card table (radius 2.3 m), chairs on a ring, Grandma on the house side, yard around.
- **How a round works (a hand):**
  1. Blinds post.
  2. Betting runs preflop, then flop, turn and river, with 18 s per action. A timeout checks if it can, otherwise folds.
  3. If all players are all-in, the cards go face up and the board runs out slowly, with odds shown.
  4. Showdown, with side pots. The odd chip goes to the first winner left of the dealer.
- **Rules:**
  - 1000 starting chips. Blinds rise every 90 s from 10/20.
  - Strict minimum raise. A short all-in doesn't reopen raising.
  - A late joiner takes over a bot's seat and its chips. A leaver is replaced by a bot that keeps the chips.
  - Play chips only.
- **Win / tie / timeout:** The most chips wins; ties are shared. Chips on the lawn count for nobody.
- **Scoring:** Chips only; no coins.
- **Roles and teams:** None. Grandma is an NPC who watches for cheats.
- **Hazards and events:** After a hand there is a 30% chance of chaos (on a cooldown):
  - SPRINKLERS (55%): next hand, everyone's first card is visible to all.
  - WIND GUST: the top 3 stacks spill 5% each (at most 4 big blinds).
  - Biscuit the dog: 22% chance per hand from hand 2. He appears on the flop; grabbing him pays a 2-big-blind fee minted by the house.
- **Verbs:**
  - Seated, not your turn:
    - Hold grab 1.5 s to peek at a neighbour's card.
    - Hold sprint 1.2 s to swap your lower-ranked card for the next deck card (once per hand).
    - Slap = trash talk.
    - Use = stand up.
  - Your turn: a panel; jump or grab confirms.
  - Standing: slap a chair to spill 6% of that stack (at least 1 big blind, at most 4) into the yard. Loose chips carried to within 1 m of a chair bank to that seat.
- **Tuning:** `START_CHIPS = 1000`, `level_time = 90`, `match_time = 660`, `turn_time = 18`. Grandma's gaze cone is 15 deg wide either side. Fines: peek 2 big blinds to the victim, sleeve swap 3 big blinds into the pot, a chair slap she sees 2 big blinds.
- **HUD and prompts:** Hand, blinds, next level, pot, top 4 stacks; cheat and chair-slap prompts.
- **Awards:** Fame: Biggest pot, Sleight of hand, Lawn scavenger, Dog whisperer. Shame: Grandma's naughty list.
- **Bots:** Simulated equity vs pot odds plus personality; shove at 8 big blinds or less with a good hand; peek sometimes, never swap.
- **Labs:** `poker_eval` (ranking/pot tests), `poker_cheats` (chips and deck stay consistent), `poker_noleak` (no hole-card leaks), `poker_match` (bot match lasts 3-15.5 min).
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. **Zero stack mid-hand gets folded (likely).** A chair-slap spill or a cheat fine can drop a live player to 0 chips without setting `allin`, which only `_post`/`_put` set.
     - The panel and bots then offer CHECK (to-call shows as 0), but `act("check")` fails because the player still owes chips.
     - After 18 s the timeout folds them out of a pot they paid into.
  2. **Swap during the all-in runout (likely).** `_hand_on()` includes "runout". A player whose cards are already face up can swap in the next deck card, which is the next board card, in full view.
  3. **The dog never takes the pot (likely).** The text says Biscuit "STOLE THE POT", but no chips move. Catching him only mints a fee.
  4. **Free peeks and slaps (possible).** Folded players can peek, since only swaps check `_live`, and can relay cards over voice chat. Busted players pay 0 in fines.
  5. **Rejoining human loses their seat (possible).** A rejoining human gets the first bot seat in seat order, not their own, and can inherit someone else's stack.

### 3.20 Backyard Blackjack
- **Id / format / players / length:** `blackjack` (add-on, with rules.gd). One match of 12 hands, or 600 s, after which the current hand finishes; not best of 3. 2-12 players. NPC neighbours fill to 4 seats. A second table opens past 7 seats.
- **Goal:** Have the biggest stack, minus loans, after 12 hands.
- **Level layout:** Two tables (Grandma, Grandpa), 7 office-chair seats each; sneak strip behind each dealer.
- **How a round works (a hand):**
  1. Bet (12 s).
  2. Deal: only seated players are dealt in, and one trailing player gets the hot seat.
  3. Insurance window (5 s) if the dealer shows an ace.
  4. The dealer peeks for blackjack.
  5. Everyone plays at once, 10 s per decision (a timeout stands).
  6. The dealer draws to 17.
  7. Pay, with an optional double-or-nothing flip.
- **Rules:**
  - 6-deck shoe, reshuffled under 25%.
  - Dealer stands on soft 17. Blackjack pays 3:2, rounded down.
  - Double on any 2 cards, including after a split. Split equal values up to 4 hands; split aces get 1 card each.
  - Insurance pays 2:1. No surrender.
  - Under 10 chips at the bet phase: an automatic 100-chip loan.
  - Hot seat: profit is paid twice.
- **Win / tie / timeout:** The highest chips minus loans among humans wins; ties are shared. NPCs can't win.
- **Scoring:** Chips only; no coins.
- **Roles and teams:** NPCs with styles book / wild / scared. Hot seat: random from the bottom half of seats in the hand (NPCs included).
- **Hazards and events:**
  - Grandma naps mid-play for 5-7.5 s. Anyone behind her when she wakes is fined 10%.
  - From hand 3, 40% chance (on a cooldown): sprinklers eject everyone from their chairs, or the cat forces a reshuffle.
- **Verbs:**
  - Seated: grab hit/bet up, slap stand/bet down, jump double/lock/insure/flip, sprint split, use stand.
  - Standing: slap a chair to dump its occupant (6 s immunity afterwards). Slap the dealer to burn the top card. Stand 0.7 s behind a napping dealer to see her hole card, sent to you only.
- **Tuning:** `START_CHIPS = 500`, `MIN_BET = 10`, `LOAN = 100`, `HANDS = 12`, `TIME_LIMIT = 600`, `BET_T = 12`, `DECIDE_T = 10`, `DUMP_IMMUNE = 6`, `PEEK_T = 0.7`.
- **HUD and prompts:** Hand number, top 8 stacks; per-phase button and hijinks prompts.
- **Awards:** Fame: High Roller, Natural, Chair Yanker, Butterfingers' Accomplice, Peeping Tom, Coin Whisperer. Shame: Caught Red-Handed, Grandma's Debtor.
- **Bots:** NPCs:
  - book: basic strategy.
  - wild: big bets, hits loosely, always flips double-or-nothing.
  - scared: minimum bets, stands on 12+, always insures.
- **Labs:** `bj_rules` (~60 unit checks), `bj_holecard` (no leak), `bj_hijinks` (dump, burn, peek, caught), `bj_npcs` (NPCs fill in, can't win).
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. **Late joiners and non-bettors are favoured (likely).** A new seat gets a full 500 at any hand, and the house edge shrinks most stacks over 12 hands. Joining late, or never betting, often wins.
  2. **Dumped before the deal = no hand (likely).** `_deal()` skips players who aren't seated. With 6 s immunity against a 12 s bet phase, a troll can dump the same friend twice per bet phase and keep them out of hands.
  3. **Hot seat always goes to the poorest (likely).** The pick is `randi_range(0, size/2 - 1)`, so with 2-3 seats in the hand it always goes to the poorest seat. Doubled profit is strongly +EV, so it's a constant catch-up. It can also be wasted on an NPC.
  4. **Bet lock toggles (possible).** Pressing jump or slap again unlocks your bet, so mashing jump unlocks it.

---

### 3.21 Grandma's Nap
- **Id / format / players / length:** `grandmas_nap` (add-on), 1 vs All (Grandma; 7+ players adds Grandpa), 2-12 players. Always 3 rounds of 60 s.
- **Goal:** Kids carry cookies from the kitchen jar to the bedroom blanket fort. Grandma naps blind and catches anyone she sees moving.
- **Level layout:** House 22x12 m: bedroom (fort, kid spawn, 2 respawn beds), living room, kitchen (jar on the counter), hallway along the south side. Grandma's recliner sits mid living room facing north; Grandpa's is at the hallway's east end facing west. The hallway has creaky boards with one silent zig-zag path; there are more creaky tiles at the jar. Cover: clock, bookcases, plant, sofa. Noisy props and a cat (two at 9+).
- **How a round works:** 1) Grandma sleeps deep 4 s, then naps blind (sounds ping). 2) Kids take cookies (hold grab 0.5 s), carry them to the fort, freeze when she stirs. 3) Target or clock ends it.
- **Rules:**
  - Use = stir 0.6 s, then look up to 2.5 s (use again closes her eyes). After looking there is a cooldown of `min(1 + 0.8*look_time, 3)` s. Jump = fake snort: it looks identical to a stir, then a 2 s cooldown.
  - She sees within 16 m and ±35° with a clear ray (cousins block it). "Moving" means horizontal speed > 0.9 m/s, |vy| > 2, or knocked. Seen moving for 0.15 s = BUSTED: the cookie is destroyed and the kid goes to a bed, knocked 3 s.
  - Loud noises (crash, cat hiss, voice shout) within 14 m startle her: a free 0.35 s stir and 1.8 s look snapped toward the sound, with a 6 s cooldown. It can't happen during deep sleep.
  - Quiet noises only ping her: creak (> 1.2 m/s on a creaky board), sprinting (> 6 m/s), thump, clatter, whispering. Every cookie taken *clinks* at 99 m.
  - Cane (slap; 2.6 m, ±40°, 1.5 s cooldown): while she is looking it busts; otherwise it knocks for 1 s.
  - Kids: use eats the held cookie. A cookie counts when its carrier enters the fort or it lands there loose.
  - Last 15 s: cooldowns x0.6.
- **Win / tie / timeout:** cookies ≥ target → crowd; timeout → present ITs (`timeout_winners` overridden); all ITs leave → crowd.
- **Scoring:** target = `max(3, kids+2)` (1 IT) or `kids+1` (2 ITs), set only in the countdown. Standard coins.
- **Roles and teams:** Rotation; 2 ITs at 7+.
- **Hazards and events:** cat hisses; tipped props CRASH; restless at 15 s.
- **Verbs:** Grandma: use = eyes, jump = snort, slap = cane, camera = swivel (90/150°/s). Kids: grab = cookie or carry (0.7x speed, no sprint), slap = throw, use = eat.
- **Tuning:** `CONE_HALF=35, SIGHT_RANGE=16, MOVE_SPEED=0.9, SPOT_TIME=0.15, STARTLE_CD=6, CREAK_SPEED=1.2, JAR_R=1.6, GROUNDED=3.0`.
- **HUD and prompts:** HUD: "COOKIES n/target" and Grandma's state. A floor wedge marks her cone. Kids get prompts like "FREEZE!" and "{use} Eat it".
- **Awards:** Fame: Cookie Monster, Eagle-Eyed Granny, Hiding in Plain Sight, Cat Wrangler. Shame: Sent to Bed, Snitch (your slap got a cousin busted), Ate the Evidence, Clumsy.
- **Bots:** Kids take two routes and freeze when she's awake (1 in 4 is reckless). Grandma bot looks toward fresh pings, or every 4-6 s.
- **Labs:** `gn_seat, gn_catch, gn_noise, gn_run, gn_win, gn_scale`.
- **Playtest feedback:** none.
- **Suspected issues (suspicions):**
  1. *Likely.* The floor wedge is drawn 8 m long (`_fan_mesh(CONE_HALF, 8.0)`), but `SIGHT_RANGE = 16`.
  2. *Likely.* Card mismatches. The tip says being slapped into motion "is not your fault", yet knocked counts as moving, so the victim is busted. "Standing still in front of Grandma is legal", yet `_cane` during a look busts still kids within 2.6 m. Creaks "wake her", but they only ping.
  3. *Likely.* Scaling. The target is 3 cookies for 1 kid at 2 players but 11 for 10 kids at 12, all through one jar (`JAR_R = 1.6`, a chokepoint the header admits). 2 players likely favours Grandma; 12 likely jams.
  4. *Possible.* Bust chains. A busted kid is knocked 3 s, which counts as moving, so a visible bed means repeat busts. Also, a cane poke (1 s knock) then opening her eyes busts the poked kid for free.
  5. *Possible.* Sight lines from her seat may reach the jar spot (through the edge of the kitchen door) and part of the fort (through the bedroom door). With the 99 m clink she could camp them. Unchecked.
  6. *Possible.* The target is fixed after the countdown, so leavers can make it unreachable.

### 3.22 Driveway Avalanche
- **Id / format / players / length:** `driveway_avalanche` (add-on), 1 vs All (2 ITs at 7+ players), 2-12 players. Always 3 rounds of 45 s.
- **Goal:** Climbers run up a steep driveway and tag the IT. The IT rolls junk down to survive the clock.
- **Level layout:** A slope 16 m wide, rising 9 m over 30 m (16.7°), from the street to a 6 m-deep landing where the IT stands. Cover: a parked car, a gapped fence with lawn and bushes behind it, a hedge, a tree. Climbers start on the street.
- **How a round works:** Climb under rolling junk; one tag wins for all climbers, else the IT wins at 45 s.
- **Rules:**
  - The IT is clamped to the landing and can't grab or slap. Rolls follow the camera, clamped to ±38° from straight down.
  - Junk faster than 2.2 m/s within radius + 0.4 m of a climber bowls them (once per piece per climber). The street is safe.
  - Bowled: knocked for `ko` s, pushed downhill, slide capped at 6 m/s. Then junk immunity for `ko + 0.8` s.
  - Shove (slap with a climber within 3 m in front): knock 1.4 s, push 9 m/s, 1.5 s cooldown.
  - Uphill speed cap: 3.2 m/s walking, 4.0 m/s sprinting.
  - Tag = within 1.2 m, or slap within 2.0 m (|dy| < 1.6, not knocked).
  - Climbers can grab bins, tyres and balls; caught junk is harmless for good.
- **Win / tie / timeout:** tag → crowd; timeout → present ITs (overridden); IT leaves → crowd.
- **Scoring:** no points; standard coins.
- **Roles and teams:** Rotation. Cooldowns are multiplied by `clamp(2.6/(climbers per IT), 0.5, 1.3)`; the shove cooldown is not scaled.
- **Hazards and events:** fridge drops and STRIKEs (3+ bowled) are announced.
- **Verbs:** IT: slap = roll the selected junk (or shove up close), use = cycle BIN/TYRE/BALL/GRILL, grab = FRIDGE. Climbers: slap or bump = tag, grab = catch junk.
- **Tuning:** `JUNK` cooldown/knock/push: bin 0.85/1.2/7, tyre 0.7/1.0/6, ball 0.4/0.6/3.5, grill 1.6/1.5/8, fridge 8.0/2.0/8. Also `IMMUNE=0.8, SHOVE_R=3.0, SHOVE_CD=1.5, TAG_R=1.2, TAG_SLAP_R=2.0, UP_WALK/UP_SPRINT=3.2/4.0`.
- **HUD and prompts:** HUD: "Highest: X (N m to go)". The IT sees junk, cooldowns and a roll guide. Climbers see "{slap} TAG X!".
- **Awards:** Fame: Summit, Bowling league, STRIKE, Safe hands. Shame: Bowling pin, Fridge magnet.
- **Bots:** IT bot targets the highest climber, fridges bunches and shoves. Climber bots take 3 routes and use cover.
- **Labs:** `da_hit, da_top, da_match, da_scale`.
- **Playtest feedback:** none.
- **Suspected issues (suspicions):**
  1. *Likely.* At 2-3 players the top is near impregnable. `SHOVE_R = 3.0` is larger than both tag radii, the shove ignores immunity and isn't rate-scaled, and a slap during shove cooldown rolls junk point-blank.
  2. *Possible.* At 5-6 players `_rate()` is about 0.5, so balls come every 0.2 s. At 7 players the rate jumps back to about 1.04 with a second IT, a sharp swing in balance.
  3. *Possible.* Junk caught once stays harmless even after it's thrown. The card says only beach balls can be caught, but bins and tyres can too. A fast catch may fail, because the hit check runs before the grab and the knock releases it.
  4. *Possible.* The card's "slower, safer" lawn has the same surface and speed cap; it is only slower because of the detours. The fridge doesn't "clear the whole driveway": its hit band is about 4 m wide.

### 3.23 Hose Down
- **Id / format / players / length:** `hose_down` (add-on), 1 vs All (2 ITs at 7+ players), 2-12 players. Always 3 rounds of 50 s.
- **Goal:** Runners cross the yard and ring the doorbell (enough different runners). The IT on the roof hoses them back.
- **Level layout:** Yard 21x26 m, from the front gate (spawn pen) to the house. The IT is on the flat roof (3.6 m); the bell is on the porch. Cover: a mid-yard hedge with two gaps, shed, umbrella, picnic table, laundry; a trampoline before the hedge; 3 carryable chairs and a box.
- **How a round works:** Runners cross and ring (each counts once, then back to the gate as decoy). Target = runners win; 50 s = IT wins.
- **Rules:**
  - Hold slap to spray an arc to the camera point (traced in a single tick), with an aim assist that snaps within 1.3 m. Cover blocks it.
  - The stream pushes 2400 N toward the gate; the 1 m splash wets runners in the open at 0.6x.
  - 0.25 s of continuous water knocks you down for 1 s. 1.6 s of total soak (decaying 0.2/s while dry) sends you to the gate.
  - The tank holds 5 s and refills 0.8/s. When empty it waits until 35%.
  - Grab = balloon: 2 max, +1 every 5 s, a lob with a 2.2 m splash, knock 0.8 s, +0.6 soak, and it ignores cover.
  - Trampoline: launches you up at 7.5 m/s (clears the hedge).
  - The pen (z > 10.6) can't be wetted.
- **Win / tie / timeout:** rings ≥ target → crowd; timeout → present ITs (overridden); IT leaves → crowd.
- **Scoring:** target = 1 if there is ≤ 1 runner, else `max(2, ceil(runners*0.4))`. That gives 3p→2, 4-7p→2, 8p→3, 12p→4. Set only in the countdown. Standard coins.
- **Roles and teams:** Rotation; each IT has their own tank.
- **Hazards and events:** none.
- **Verbs:** IT: hold slap = hose, grab = balloon, move along the roof. Runners: use = ring, grab = carry a shield, trampoline.
- **Tuning:** `TANK=5, ASSIST_R=1.3, HOSE_FORCE=2400, KO_AFTER=0.25, SOAK_MAX=1.6, BAL_MAX=2, BAL_REGEN=5`.
- **HUD and prompts:** HUD: "DOORBELL n/t". The IT sees pressure %, balloons and a reticle. Runners see soaked % and a ring prompt.
- **Awards:** Fame: Ding dong, Fire hydrant, Water balloon ace, Air time. Shame: Drowned rat.
- **Bots:** IT bot hoses the nearest visible runner and balloons cover. Runner bots take 3 cover lanes, ring, then run as decoys.
- **Labs:** `hd_hose, hd_cover, hd_ring, hd_match, hd_scale`.
- **Playtest feedback:** none.
- **Suspected issues (suspicions):**
  1. *Possible.* A carried chair or box blocks both the stream and the splash's line-of-sight check, so only balloons (slow, 2 per about 5 s) beat it. With 4 shields per round, small games may be won by walking in behind chairs.
  2. *Possible.* The target steps oddly. At 3 players both runners must ring; it stays 2 from 4 to 7 players, while the second hose arrives at 7.
  3. *Possible.* The target is fixed after the countdown, so if runners leave mid-round it can become unreachable and the IT wins free.
  4. *Possible.* Hits are effectively instant despite the visible arc's 0.5-1.3 s "flight". With the aim assist, leading and dodging matter less than it looks.
  5. *Possible.* From the spawn spot, the camera ray to the bell clips the roof edge. A human IT must step up to the front barrier to hit runners at the bell.

---

### 3.24 Ready or Not
- **Id / format / players / length:** `ready_or_not`, 1 vs All hide and seek, 2-12 players. Always 3 rounds of 3 s countdown + 70 s, which includes a 10 s head start (about 13 s to hide, 60 s to seek).
- **Goal:** Hiders stay untagged until the clock runs out; the seeker(s) grab everyone.
- **Level layout:** A 28 x 24.5 m backyard. Hide spots: 8 walk-in bushes (no collider, r about 1.3, 2.1 m tall), a 12 m hedge, a shed with one door, a tree house (deck at 2.8 m, ramp), laundry sheets and a sofa. A trampoline throws you about 4 m up. The seeker counts at the house wall; hiders spawn on the patio 3-4 m away.
- **How a round works:** 1) The IT rotates (2 seekers with 7+ players). 2) Seekers are blacked out, frozen and snapped back to the count spot. 3) "HERE I COME!" 4) A seeker or helper holding an unfound hider tags them; the tagged hider wears a cone and helps hunt.
- **Rules:** Moving faster than 1 m/s in leaves (bush, hedge, tree) rustles if a seeker is within 13 m. Moving faster than 6.4 m/s anywhere makes a footstep within 9 m. Talking (voice level over 0.03) within 10 m rustles. Each hider has a 0.7 s cooldown, and every noise is a sound plus a visible puff. Seekers can't see unfound hiders' name tags.
- **Win / tie / timeout:** Everyone found: `end_round(_present_its())`, IT only. Timeout: every untagged hider gets +1 round win. Seeker leaves: hiders win. The match winner has the most round wins; ties give several winners.
- **Scoring:** Round wins only. Coins are generic: 10 for playing, +30 for a win, +15 fame, +20 shame.
- **Roles and teams:** 1 seeker, or 2 with 7+ players. A mid-round joiner becomes a hider on the patio.
- **Hazards and events:** None on a timer.
- **Verbs:** grab tags. slap is the engine default (knock 0.8 s) for everyone. Sprinting makes noise.
- **Tuning:** `ROUND_TIME = 70`, `HEADSTART = 10`, `RUSTLE_R = 13`, `STEP_SPEED = 6.4`, `STEP_R = 9`, `TALK_R = 10`.
- **HUD and prompts:** Hiding timer, "Still hidden: N", the names found; cover-aware hider prompts.
- **Awards:** Bloodhound (tags), Ghost (rounds unfound), Loudest leaves (shame), Found first (shame).
- **Bots:** Hiders pick a random spot from `SPOTS` and flee 40% of the time when a seeker gets within 2.9 m. Seekers sweep the SPOTS, see open hiders within 13 m (line of sight) and anyone within 2.3 m, and chase noises. The tree house isn't in SPOTS.
- **Labs:** `ron_blind`, `ron_tag`, `ron_hide`, `ron_match`.
- **Playtest feedback:** None recorded. The general "grab feels rough" note applies.
- **Suspected issues (suspicions):**
  1. (likely) Hiders can freely slap a seeker (knock 0.8 s, which releases his grab). Two hiders can keep a seeker stun-locked. Just a Lamp blocks this for props.
  2. (likely) Round wins favour hiders. A seeker wins at most once, while each untagged hider gets +1 every timeout. With 12 players only 6 people ever seek.
  3. (likely) Helpers have no stake: a seeker win credits only the IT.
  4. (likely) Bots never use or check the tree house, so a human up there always beats bot seekers.
  5. (likely) The card leaves out that talking rustles and that the seeker must catch everyone.
  6. (possible) Mid-hunt joiners spawn as hiders next to the seekers; Just a Lamp makes them helpers instead.
  7. (possible) `cover_at` counts a hider as hidden up to 1.2 m from a bush's centre, but the foliage ellipsoid is about 1.0 m wide at head height, so a head can show while the prompt says "Hidden".

### 3.25 Just a Lamp (prop_hunt)
- **Id / format / players / length:** `prop_hunt`, 1 vs All prop hunt, 2-12 players. Always 3 rounds of 3 s countdown + 90 s, which includes a 22 s head start (about 25 s to hide, 68 s to hunt).
- **Goal:** Props disguise as furniture and stay untagged; the hunter(s) grab every fake.
- **Level layout:** A roofless house 34 x 12 m (living room with bathroom, kitchen, garage) with doors in the front wall, plus a patio and yard to z = 13. 105 pieces of real scenery are reset each round. 6 tennis balls sit on the driveway. Hunters count on the driveway; props spawn in the yard.
- **How a round works:** 1) The IT rotates (2 hunters with 7+ players) and hunters are blacked out and frozen. 2) A prop presses {use} on scenery within 4.5 m / 26° to become it: a box collider, the source's yaw, and the kind's speed (heavy kinds can't jump). 3) At release, taunt timers start. 4) A hunter holding a player tags them (they become a helper). A hunter holding real scenery is stunned `min(1.5 + 0.75 × misses, 4.5)` s.
- **Rules:** Props' grab locks or unlocks them, slap taunts (at most every 2 s) and use disguises; none reach the engine. Hunters can't slap empty-handed. Forced taunts come every 20 s, or every 10 s when ≤25% of props remain or in the last 20 s. Moving faster than 1.3 m/s within 10 m of a hunter scrapes. A hunter's ball at more than 5.5 m/s touching a disguised prop squeaks and knocks it (unless locked). A joiner after the release becomes a helper.
- **Win / tie / timeout:** All found: IT only. Timeout: unfound props get +1 each. Hunter leaves: props win. Match winner as in Ready or Not.
- **Scoring:** Round wins; generic coins.
- **Roles and teams:** 1 hunter, or 2 with 7+ players. Helpers can tag and throw, and they get stunned too.
- **Hazards and events:** Taunt pacing only.
- **Verbs:** Props: use, grab (lock), slap (taunt). Hunters: grab checks a suspect or picks up a ball; slap throws it.
- **Tuning:** `ROUND_TIME = 90`, `HEADSTART = 22`, `TAUNT_T = 20`, `TAUNT_FAST = 10`, `STUN_BASE = 1.5`, `STUN_STEP = 0.75`, `STUN_MAX = 4.5`, `SCRAPE_R = 10`, `N_BALLS = 6`. `KINDS` sets size, mass and speed (fridge speed 0.55 ... bucket 1.05).
- **HUD and prompts:** Props still hidden, the names found, "You're a X. {grab} lock {slap} taunt — Taunt in N". Hunters get "{grab} Check the X", which reads the same for real and fake.
- **Awards:** Best in show, Bloodhound, Show-off, Good arm; Hands off the lamp (shame).
- **Bots:** Props copy a kind that has a cluster of 3 or more and lock next to it. Hunters score nearby objects in the same room (noise, off-layout spots), chase visible people within 14 m and never throw balls.
- **Labs:** `ph_disguise`, `ph_wrong`, `ph_tag`, `ph_taunt`, `ph_hide`, `ph_match`.
- **Playtest feedback:** None recorded.
- **Suspected issues (suspicions):**
  1. (likely) Balls are a free test: they react only to disguised players and never stun the thrower. Body-bumping is a second free test: a real 6 kg bucket slides, a 60 kg prop-player doesn't.
  2. (likely) The header says props can't make voice noise because no API exists, but `voice_level()` exists (Ready or Not uses it). Talking props go unpunished.
  3. (likely) Round wins are lopsided the same way as Ready or Not, and helpers get nothing for a hunter win.
  4. (possible) In `_filter_inputs`, on ticks with no fresh client packet the already-scaled `m` is multiplied by the kind's speed again. Remote disguised props slow down under jitter; the lab only measures the host.
  5. (possible) player.gd's `_size_of()` treats every player as 0.4 wide whatever the disguise, so grab reach and the yellow marker differ between a fake and the real object of the same kind.

### 3.26 Driveway Hockey
- **Id / format / players / length:** `driveway_hockey`, Teams RED vs BLUE, 2-12 players, best of 3 (stops at 2 round wins). Rounds are 70 s. The clock stops for 2 s after each goal, and a tie adds 20 s of next-goal-wins overtime.
- **Goal:** Shoot the soup-can puck into the enemy garage; first to 3 goals takes the round.
- **Level layout:** A 26 x 15 m driveway. The garages are the goals (5 m wide mouths); RED defends the west one. Gary's lane crosses the middle at x = 0. A bin goalie patrols each mouth, and 2 mirrored oil slicks move each round. Teams spawn on their own half.
- **How a round works:** 1) The can is pinned at the centre during the countdown; players are free to move. 2) Slap with an empty hand within 1.9 m shoots the can at 17 m/s along the aim. Holding grab within 1.6 m stick-handles it. 3) A goal starts a 2 s pause, then a face-off with everyone respawned.
- **Rules:** A teammate 3-16 m away within 12° of the aim gets a 13 m/s pass instead. A near miss (up to 1.4 m outside the post) is pulled inside it, from any range. A can that goes out, or sits idle for 7 s with nobody within 4 m, resets to the centre. The last toucher gets credit, and own goals count for the other team.
- **Win / tie / timeout:** 3 goals, or any goal in overtime, wins the round. On timeout the leader wins. Still tied after overtime: a drawn round. A level series ends as a "DRAW".
- **Scoring:** Goals and round wins; generic coins, with a win note for the whole winning team.
- **Roles and teams:** `team_of` sends a new player to the team with fewer entries, ties to RED. Filler bots (`_balance`, every 0.5 s) aim for at least 2 v 2 and even teams.
- **Hazards and events:** Gary's car first moves at 14 s with a 2.5 s warning, then crosses the middle at 7 m/s every 13-18 s, knocking anyone it hits for 1.4 s. Oil slicks have friction 0.02.
- **Verbs:** slap shoots or passes; the engine slap also knocks anyone within 0.75 m. Holding grab stick-handles, but the engine may grab a player instead. sprint, jump.
- **Tuning:** `SHOT_V = 17`, `SHOT_R = 1.9`, `ASSIST_GOAL = 1.4`, `ASSIST_PASS_DEG = 12`, `DRIB_R = 1.6`, `CAR_EVERY = 13-18`, `CAN_IDLE_T = 7`.
- **HUD and prompts:** Goals, rounds won, the overtime and car banners, and "{slap} SHOOT at the X garage".
- **Awards:** Sniper (goals); Wrong Garage and Gary's Speed Bump (shame).
- **Bots:** The 1-2 nearest bots chase and shoot at goal, the deepest bot keeps goal (3 or more a side), the rest spread up-field. Bots never stick-handle.
- **Labs:** `hockey_shot`, `hockey_goal`, `hockey_bots`.
- **Playtest feedback:** None recorded.
- **Suspected issues (suspicions):**
  1. (likely) Team balance breaks. `server_start` spawns 4 bots before any human joins. Humans then join RED on every tie, and `_balance` only removes bots from the bigger team. Traced: 4 humans all end up on RED against 4 BLUE bots. 12 humans end up as 9 humans on RED against 3 humans plus 6 bots, 18 bodies in all. The `pid < 900` bot-swap in `spawn_data` never fires for real (random) ENet ids.
  2. (likely) `_car_hit_cd` stores times from `_clock`, and `setup_round` resets `_clock` without clearing it. A player hit late in round 1 is immune to Gary for most of round 2.
  3. (likely) `award()` accepts filler bots, so a bot can take Sniper or a shame title, and the coins are lost for humans.
  4. (likely) Shame pays 20 coins against 15 for fame, so own goals pay, and standing in Gary's lane farms Speed Bump.
  5. (possible) With no range limit, the goal assist turns long slaps into on-target shots. Players aren't held at the countdown, and face-offs have no delay, so both cause scrums.
  6. (possible) With no crease rule, 6 or more bodies can wall a 5 m mouth, giving 0-0 and drawn rounds.

---

### 3.27 Cookout Line
- **Id / format / players / length:** `cookout_line`, Teams, 2-12 players, best of 3, rounds a fixed 70 s (no early end).
- **Goal:** build the board's burgers on trays and get them into your team's window; most points wins the round.
- **Level layout:** 30 x 20 m yard, RED on -x, BLUE on +x. Shared grill (3.2 x 1.6 m) and order board in the centre. Each team has a belt at x ±11, a prep table with 1-3 trays at x ±9.5, and a fence window at x ±14.9, z 5. Players spawn by their table.
- **How a round works:**
  1. The board fills 3 orders (4 with 9+ players) and the belts deal ingredients.
  2. Patties cook on the grill.
  3. Hold an ingredient over a tray and press {use}: it snaps on, taped.
  4. A tray whose centre enters a window hatch is judged.
  5. A served slot refills after 1.5 s, and the tray respawns 1 s later.
- **Rules:**
  - Exact `bun_b + fillings + bun_t` = 2 pts. Same fillings in a different order with the buns right = 1.
  - Rejected: a raw patty ("poison"), a burnt one, a missing or extra item, or swapped buns. The tower is flung back.
  - Any tray in your window scores for you, so theft is legal. You can stack on either team's trays (max 8 layers).
  - A tower topples when a layer is jolted >4.0 m/s (unheld), the tray is jolted >4.5 (9.0 while held), it leans too far (>0.22 m + 0.02 per layer for 0.3 s), or it tips >55°.
- **Win / tie / timeout:** more points wins. A tie (above 0) goes to more perfect burgers, then to the team that reached its score first. 0-0 is a drawn round.
- **Scoring:** team points; the server (the tray's `last_toucher`, if on the window's team) gets `add_points`. Coins are the standard ones.
- **Roles and teams:**
  - Trays `clamp(ceil(nt/2), 1, 3)`; belt interval `clamp(2.15 - 0.25·nt, 1.0, 1.9)` s; belt cap 8-14.
  - Order tiers: round 1 has 1 filling, round 2 has 3, round 3 has 3-4 (with a 1/3 chance of a tier-2 order).
- **Hazards and events:**
  - FLARE-UP (round 3 only, every 10-14 s) flings the patties off the grill.
  - LAST CALL (last 15 s): belts deal twice as fast.
  - Burnt patties are splat ammo: one hitting a tower topples it.
- **Verbs:**
  - grab: pick up.
  - {use} while holding: stack.
  - {use} empty-handed: pop the top layer of a tower within 1.2 m (0.5 s cooldown).
  - slap empty-handed: topple every tower within ~1.05 m, your own included.
  - slap while holding: throw (a thrown tower flies at 0.8 of the speed).
- **Tuning:** `COOK_T = 5`, `BURN_T = 7`, `MAX_ING = 90`, `LOOSE_LIFE = 25`, `JOLT_TOPPLE = 4.0`, `TRAY_JOLT = 4.5`, `SWIPE_R = 1.2`, `PTS_PERFECT = 2`, `PTS_SLOPPY = 1`, `LAST_CALL = 15`.
- **HUD and prompts:** team points, the order list (also on the board), context prompts.
- **Awards:**
  - Fame: Head Chef, Grill Master, Five-Finger Discount (stolen serves), Wrecking Ball, Alley-Oop (thrown serves).
  - Shame: Butterfingers (own towers toppled), Arsonist (patties burnt), Health Inspector's Nightmare (raw burgers served).
- **Bots:** per tray, a chef (fetches layers in order) and a griller. They serve, throw burnt patties at enemies, and reset after 8 s stuck.
- **Labs:**
  - `cookout_judge`, `_grill`, `_topple`, `_window`, `_hands`: mechanic checks. `cookout_bots`: each team serves. `cookout_crowd`: 6v6 serves within 60 s, props capped at 90.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. *(likely)* **Patties on the grill never expire.** `_tick_grill` refreshes `ings[id]` for every patty on the grill, so `LOOSE_LIFE` cleanup skips them. Burnt patties clog the grate for the whole of rounds 1-2 and count toward `MAX_ING`.
  2. *(likely)* **Order sniping.** The board is shared: when one team serves an order, the other team's nearly finished copy matches nothing and is rejected and flung.
  3. *(likely)* **Bot sabotage is dead code.** It needs `_crew_role >= 2`, but trays = ceil(nt/2) and bots are assigned `k % trays`, so a crew has at most 2 bots.
  4. *(likely)* **The card leaves out rules:** FLARE-UP, LAST CALL, the tie-breaks, and that swapped buns are rejected rather than "sloppy".

### 3.28 Mow Your Stripes
- **Id / format / players / length:** `mow_your_stripes`, Teams, 2-12 players. Filler bots keep teams even and at least 2v2. Best of 3, rounds a fixed 60 s.
- **Goal:** own the most lawn cells in your colour at the buzzer.
- **Level layout:** a 32 x 20 grid of 1 m cells (640). Teams spawn on mowers at x ±14.4. 3-6 gnomes (`3 + players/4`) are placed at random each round.
- **How a round works:** cells within `CUT_R = 0.85` m of the deck turn your colour, enemy cells included. Rams, the sprinkler and the dog interrupt. Most cells at timeout wins.
- **Rules:**
  - Ram (`_rams`): enemy centres within 2.0 m. If one mower's own speed toward the other is >3.2 m/s and more than 0.9 above the other's, the other stalls. If both are >3.2 and within 0.9 of each other (head-on), both stall.
  - A stall lasts 2.2 s (can't drive, lunge or mow), then 1.4 s of immunity. The victim is shoved at 3.5 m/s.
  - Hitting a gnome at >1.4 m/s stalls you for 2.0 s; the dog (within 1.3 m) for 1.8 s.
  - Teammates never stall each other.
- **Win / tie / timeout:** more cells wins; equal counts are a drawn round.
- **Scoring:** cell counts only. Coins are the standard ones.
- **Roles and teams:** `_balance` runs every 0.5 s and adds or removes filler bots. A joining human takes a bot's place. No roles.
- **Hazards and events:**
  - Sprinkler: first at 12 s, with a 2 s warning, then on for 4 s. A disc up to 3.2 m regrows the grass. It targets the leader's cells if they lead by >16 cells. Repeats 13-17 s after it stops.
  - Dog: runs at 22 s across the lawn at 7.5 m/s, then 17-23 s after each run.
- **Verbs:** {drive} steers. {jump} boosts (×1.7 speed for 0.7 s, 2.5 s cooldown). {slap} lunges (5 m/s, 1.2 s cooldown). No exit.
- **Tuning:** `RAM_V = 3.2`, `RAM_R = 2.0`, `STALL_T = 2.2`, `STALL_IMMUNE = 1.4`, `RAM_KNOCK = 3.5`, `SPRINK_R = 3.2`, `MOWER_SPEED = 5.5`.
- **HUD and prompts:** RED/BLUE % bars, the share of grass left, sprinkler and dog alerts, and a "STALLED!" drive prompt.
- **Awards:**
  - Fame: Lawn Pro (cells taken), Road Rage (rams).
  - Shame: Gnome Crusher, Speed Bump (times stalled, any cause).
- **Bots:** head for the cheapest cell not in their colour (each has a home lane; they avoid gnomes and the sprinkler). They ram 15-35% of the time and back up when stuck.
- **Labs:** `mow_paint` (painting, counts, timeout winner, sprinkler patch), `mow_ram` (ram, teammate and slow bumps, gnome), `mow_bots` (4v4 match: a winner, at least 1 ram, at least 50% mown).
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. *(likely)* **Lawn Pro can be farmed.** `_mow` runs before `_sprink_tick`, so a mower parked in the sprinkler repaints the same cells every tick, and each repaint adds to `cells_by`: roughly 1,900 credits per 4 s sprinkler.
  2. *(likely)* **The ram rule compares each mower's own speed, not closing speed.** Tailgating an enemy at 5.5 m/s within 2.0 m (a ~0.3 m gap) stalls it with no impact. (Comment says "closing speed".)
  3. *(possible)* **2-3 humans always get bot teammates (2v2), and the card doesn't say so.**

### 3.29 Bucket Brigade
- **Id / format / players / length:** `bucket_brigade`, Teams, 2-12 players. Filler bots keep teams even and at least 2v2. Best of 3, rounds 60 s or less: a brim-full pool wins at once.
- **Goal:** fill your kiddie pool from the central spigot.
- **Level layout:** 26 x 16 m yard. Pools (radius 1.7 m, 0.55 m rim) at x ±9. The spigot is at the centre with 4 taps (0.62 m out, 1.55 m high). There are `clamp(players + 2, 4, 12)` buckets.
- **How a round works:**
  1. Pool capacity is set to `30 + 30 × biggest team` (90 L at 2v2, 210 L at 6v6).
  2. Hold a bucket under a tap: it fills at 5 L/s up to 10 L.
  3. Carry it home. Any bucket over any pool pours into it at 16 L/s.
- **Rules:**
  - Spills: walking about 0.56 L/s; sprinting (5.6 m/s, allowed here) +2.0 L/s. A jolt of >3 m/s in one tick spills 0.6 L per m/s over that; a tipped bucket drains at 14 L/s. Spilt water lands in the pool below if there is one.
  - Steal: grabbing a bucket an enemy is holding takes it, and 20% spills.
  - Throw: a release faster than 4.5 m/s counts as a throw. It splashes all of its water (60% kept if it lands over a pool). A splash of 2 L or more knocks enemies within 1.9 m down for 1.2 s.
  - Slosh: an empty-handed slap at the enemy pool removes 3 L (1 s cooldown).
  - Slapping a carrier should spill 35% (see issue 1).
- **Win / tie / timeout:** a brim-full pool wins the round immediately. At timeout the fuller pool wins; a gap under 0.5 L is a draw.
- **Scoring:** litres in the pool. Coins are the standard ones.
- **Roles and teams:** filler bots as in Mow Your Stripes. No roles.
- **Hazards and events:** none on a timer.
- **Verbs:** grab picks up or steals. Slap while holding throws. Slap empty-handed slaps a player, or sloshes when at the enemy pool. Sprint while carrying is faster but spills.
- **Tuning:** `FILL_RATE = 5`, `POUR_RATE = 16`, `WALK_SPILL = 0.45`, `SPRINT_SPILL = 2.0`, `HIT_SPILL = 0.35`, `STEAL_SPILL = 0.2`, `SPLASH_KEEP = 0.6`, `SLOSH_L = 3`, `SLOSH_CD = 1`, `POOL_CAP_BASE = 30`, `POOL_CAP_PER = 30`.
- **HUD and prompts:** litre bars, a "brim full at N L" line, carry prompts.
- **Awards:**
  - Fame: Bucket Brigadier (litres poured), Pickpocket (steals), Pool Shark (litres sloshed).
  - Shame: Leaky Bucket (litres spilt on the lawn).
- **Bots:** fetch, fill, pour (they steal enemy-held buckets). They raid every 16-30 s (slap carriers or slosh).
- **Labs:**
  - `bucket_deliver`: fill, carry, pour. `bucket_spill`: one run gave walk 0.5 L over 6 m, sprint 3.7 L, a slapped bucket left with 6.4 L, ok. `bucket_bots`: 4v4 match with a winner and at least 60 L delivered.
- **Playtest feedback:** none recorded.
- **Suspected issues (suspicions):**
  1. *(likely, checked with a probe)* **The 35% slap spill never happens.** `player._slap()` calls `knock()` (which releases the held bucket) before it calls `game.on_slap`, so `on_slap` always sees `grab_target == null`. The lab passes only because the dropped bucket's ground jolt spills water; the jolt check also fires for loose buckets, since `now == was == 0`.
  2. *(likely)* **Sloshing beats carrying.** One slosher removes 3 L/s at no cost, while a carrier nets about 1.3 L/s. Sloshed water also vanishes, which breaks "every drop lands somewhere".
  3. *(likely)* **Sprinting is a trap.** It loses about 5 L of a 10 L bucket over the route (walking loses about 1.3 L). Letting go while sprinting counts as a throw, so the bucket splashes and keeps only 60% even over your own pool.
  4. *(possible)* **Steals ping-pong:** the robbed player can re-grab it at once, with no cooldown, and 20% spills each swap.
  5. *(likely)* **The card doesn't mention the early brim win, that splashes knock only enemies and need at least 2 L, or that a bucket over the enemy pool pours into it.**

---

## 4. Questions for Fable

Please work through the games above and answer:

- **(a) Bugs and exploits, per game.** Confirm or reject each suspected issue, then add your own. Look especially for stalls and softlocks, win conditions that can't be reached, timeouts that hand out shared wins, scoring that keeps counting players who left, awards that can be farmed, and verbs that do nothing in a mode.
- **(b) Unclear objectives.** The friend group hated unclear games: Bomb Squad was cut for exactly that, and Hot Tub Rally, Elevator of Doom and Neighbor Siege all got "the goal / teams were unclear" feedback. Per game:
  - Can a first-time player state the goal after reading the card once?
  - Is the win condition visible in the world, or does it live only in the HUD?
  - Where does the card disagree with the code?
- **(c) Balance and scaling at 2, 6 and 12 players.** Check team splits, how many ITs there are and how strong the IT is, counts that are fixed while the player count changes (hoses, chairs, panels, caps), map sizes, and the ways 2-player and 12-player games break.
- **(d) Round length and pacing.** For each game, is it too long or too short? How long until the first meaningful action? Are there dead periods? Do the 15-20 minute games (Lunch Wars, LTW, TLTW) earn their length in a party night where most games take 3-5 minutes?
- **(e) Games that feel too similar.** Some groups look close: the hide-and-seek pair (Ready or Not and Just a Lamp); the two tower wars games; the tag-the-IT 1-vs-All games (Grandma's Nap, Driveway Avalanche, Hose Down); the knock-off-the-edge games (Yoga Ball Sumo, Patio Panic, Sprinkler Jump); the card games (Poker, Blackjack); and the carry-and-deliver team games (Moving Day, Bucket Brigade, Cookout Line). Which pairs feel the same to a player?
- **(f) Quick wins.** The fixes with the most fun per unit of effort: one-constant changes, one-line bugs, and card rewrites.
- **(g) Cut or merge.** Which games would you cut, merge, or park, and why? The current vote list has 29 games.

## 5. The output format we want back

1. **A 10-line summary**: the state of the collection, the biggest risks, and what to do first.
2. **Per game, a table of issues** with these columns:

   | # | Severity (bug / clarity / balance / polish) | Issue | Fix | Numbers (current → proposed) | Constant or function it touches |
   |---|---|---|---|---|---|

   Keep the game order used above. Mark which of our suspicions you confirm (C), reject (R) or can't judge (?).
3. **Cross-game findings**: shared-system issues (the round machine, `match_winners` ties, 1-vs-All crediting, IT rotation, payouts, bots, the unenforced player ranges) and patterns that repeat across games.
4. **A prioritised top-20 list**: one line each, as `game — change — why — effort (S/M/L)`, ordered by fun gained per effort.
