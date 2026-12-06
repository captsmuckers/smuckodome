# DEADLINE: CoD Zombies parity, round 2 (2026-12-03)

Round 1 (endless rounds, magazines, 2-3 slots, CoD points, 7 snacks, copier tray, power-up cap, BUDGET SURPLUS,
CoD HUD, filler bots) is in `docs/designs/wave_survival.md`, "CoD Zombies parity". This file is round 2. It
lives here so the game's folder stays self-contained (check_game.sh only allows changes in games/deadline/).

## What changed

| CoD mechanic / problem | Before | Round 2 |
|---|---|---|
| Fire Sale: a box at every box location, 10 points | BUDGET SURPLUS made the one box $10 | **A $10 box at every box spot** for the 30 s (green light beam). Each one rolls on its own; a box mid-roll or on offer when the sale ends finishes first, then goes (CoD). Sale boxes never roll OUT OF OFFICE. Bots go to the nearest idle one. |
| Zombies hit you through the barrier | they only tore boards | **Swipes:** a coworker at a window (tearing) swipes at anyone standing within 2.4 m inside: a normal hit (that includes the FIX button's spot, so boarding up with one at the window is risky, like CoD). |
| Walkers -> runners -> sprinters | 25% joggers from round 4, sprinters from round 7 up to 50% | **CoD's roll (BO2):** each coworker rolls 6 per round + 0..35: under 35 walks, under 70 jogs, else sprints. Round 1 all walk, runners from round 2, first sprinters at round 7, all sprint from round 13. (TEMPs, managers and REPLY-ALL keep their own speeds.) |
| Hit markers + hit sound | none | A white X on a hit, red on a kill, gold on a headshot kill, with a tick (kill: a double tick, headshot: a ding). Sent once a tick to the shooter only. |
| Last stand screen | a pulsing red tint | The world goes grey with dark red edges that pulse; a **bleed-out ring** round the crosshair runs down (red), the revive fills inside it (white), a first-aid cross in the middle. No words. |
| Round-change music | the bell + the jingle | **Synthesized stings** (stings.gd, no new files in audio/): an ominous low figure at round start, a falling figure at round end. |
| Mystery box roll | a floating label cycling names | **Weapon models cycle** as they rise out of the present (fast, then slower), land on the roll, float and turn, and sink back as the 14 s run out. A music-box tune plays for the 4 s roll. No text over the box (the LED says TAKE IT / ANYONE). gunlook.gd has a small model for every weapon. |
| Pack-a-Punch look/sound | a kart sound, a paper burst | THE BIG COPIER hums and clacks while a green scan light sweeps under its lid (red and stuttering when jammed); done: a ding + chord, and **the COPY rises glowing gold from the tray**, turning, until it's taken. |
| Rounds get hard | (rounds 1-8 shift) | CoD speeds (above), the CEO trimmed to ~20 coworkers' HP for 4 players (was 39), MIDDLE MANAGER's drag is one hit (was: straight to your last hit). Balance runs: `deadline_squad` (below). |

## Bots (filler bots and lab bots)

- **Stuck less:** `deadline_shift` logged 1043 unwedges (86-540 per run before that); now about 15. The causes:
  1. **A phantom wall across the Cubicle Farm** (x = 12, z -11..10). floor.gd's wall builder took every door on a
     wall *line* as a gap in every wall on that line: the Restrooms door (x = 12, z 10-12) became a "gap" in the
     IT Closet wall (x = 12, z -17..-7), so the builder walled -11..10. The walk grid didn't know: coworkers walked
     through it, bots wedged on it, and the east end of the Farm (two windows, the FIRE ALARM, the FIRE
     EXTINGUISHER wall buy) was cut off from players. Fixed: only the gaps inside each wall's own range.
  2. **Bots over walls:** from a cubicle top (1.25 m) a jump or a REPLY-ALL blast clears the 2.6 m walls. A bot
     landed in the locked Restrooms and could never reach the elevator (the lab then ran to its 30 min cap).
     Every inside wall now has an invisible player-only lid up to 4.9 m.
  3. **Wall pieces poked 0.15 m into door gaps**, catching capsules on the door cells' centres. They stop flush.
  4. Bot logic: benched bots chased pies that fell off the balcony (into the rail); strafing and "approach"
     walked straight at things behind walls or outside windows; bots that stay for overtime fled into the
     elevator cab (and rode it). All fixed; close moves go straight only when the walk grid line is clear.
- **Play better:** they *train* (run the loop round a cubicle island, turning back when it's blocked) when
  crowded in the Farm, hold their best gun, leave joke box rolls (LASER POINTER, TROPHY...) in the box, top up
  wall-gun ammo before it's dry, and **buy on the move** (walk to the next buy while shooting when nothing is
  within 6 m: before this they only shopped in the 8 s breaks, so they died with $10,000 and no perks).
- **Out of bounds:** anyone standing in a room that isn't open yet (physics threw them through a wall: a squad
  bot got from the Farm into the locked Restrooms during a CEO round) goes back to the nearest open doorway
  (or the Farm), checked twice a second. Coworkers can't path into a locked room, so that round could never end.
- The wedge log: labs print `WEDGES [[x, z, why, y, dir, touching], ...]` (why = what the bot was walking for).

## Labs

- `deadline_shift` ends by itself once everything it checks is decided (Barb down after the 7 PM ride), about
  8 game minutes (2-3 min wall), with a 15 min safety cap. Its CEO is short-lived (it checks he dies).
- `deadline_cod` also checks: a sale box at every spot, a sale box rolls on its own, idle ones go when the sale
  ends; a coworker at a window swipes at you; the walker/runner/sprinter mix per round.
- `deadline_hud --scene=sale|copier|down|hit` stages each look for a screenshot (`--cam=` to aim).
- `deadline_squad` (not in META.labs: a tuning run of several game minutes) 4 bots that can go down play the
  endless night until the squad wipes. `--seed=N`. Prints each minute (state, money, perks, gun) and reports
  `wiped_round`, round lengths and a `down_log` (round, who, room, what hit them, coworkers within 4 m).

## Balance (deadline_squad, 4 bots)

Target (the owner's): a squad of 4 bots usually falls somewhere in rounds 10-20, like an average CoD squad.

| Build | Rounds reached (seeds 1-5) |
|---|---|
| Round 1 code + CoD speed 8/round | 6-8 (the 5 PM CEO round or the managers' drags ended every run) |
| + bots train, CEO trimmed, drag = one hit | 8, 10, 12 |
| + best gun held, joke rolls left, early refills, buying on the move, speed 6/round | **14, 8, 13, 12, 11** (median 12) |

Round lengths for 4 bots (seed 4): rounds 1-7 25-48 s, the CEO rounds (8, 10) about 2 min, rounds 11-12 1-2 min.
Downs come from plain INTERN swarms (4-8 within 4 m) from round 9 on, FIRE DRILL temps at 9 and 13, the CEO's
stomp at 8 and 10. People play better than these bots, so expect real squads to go further (CoD-like).

## Still different from CoD (left for later)

- Fire stays on {slap} (right mouse): left click is the world-button and junk-grab key, so there's no aim-down-sights.
- TONER GRENADES take a gun slot (CoD has a separate grenade key; there's no free input bit for one).
- No zombie "crawlers" made by explosives (CoD's legless crawlers); IT GUY's chair crash is our only crawler.
- The sting/tick sounds are synthesized placeholders: swap in recorded ones (audio/<event>/) when there are some.
- Bots don't use traps beyond the FIRE ALARM or do the Easter egg.

# Round 3 (2026-12-03): aim down sights, a grenade key, crawlers

Picked by how much they change a CoD player's hands and habits. Already there before this round (so not redone):
the power switch gating perks / the copier / traps (the breaker), THE BIG COPIER (Pack-a-Punch), traps, the
FIRE DRILL (hellhound rounds), the Secret Santa moving (OUT OF OFFICE). Late-round health was compared with CoD's
curve and left alone (docs/designs/wave_survival.md, "Still different").

| CoD mechanic | Before | Round 3 |
|---|---|---|
| Aim down sights | none: RMB fired, LMB was the button / grab key | **Hold RMB / LT:** the shoulder camera zooms in (per gun: the T-SHIRT CANNON most, the HOLE PUNCH little), slower look, walk at 60%, you face where you aim, SUGAR RUSH's sprint push is off. Hip fire now spreads 0.05 rad either side (about 3°); aimed it doesn't. The HOLE PUNCH's cone goes 0.13 -> 0.08 aimed. Works in last stand. Bots (no camera) count as aiming: their accuracy is unchanged. |
| Fire on the left mouse button | RMB | **LMB fires.** Aimed at a world button, a click presses it and doesn't fire until you let go (the owner's aim-and-left-click buttons stay); a held trigger that sweeps over a button keeps firing. E still presses too. |
| Grenades on their own key, 2 to start, +2 a round, 4 max | TONER GRENADES took a gun slot (3 a pack) | **V or G / LB throws one**, no slot. Start with 2, +2 each round, carry 4. The Reception wall sells a full pack ($250; FULL when you have 4), a SUPPLY ORDER fills it, coming back from the balcony gives you 2. Throwing cancels a reload; none in last stand. HUD: cartridges under the ammo. Bots throw into bunches (4+ within 2.5 m, 4-11 m away). |
| Crawlers (explosives take a zombie's legs) | only IT GUY off his chair | **CRAWLERS:** a blast (toner, cake, burrito stink) that leaves an INTERN at 60% health or less takes his legs half the time: he crawls face down at 0.8 m/s from then on, head low and out in front (headshots follow it). |

## The layout (both devices, CoD's)

| | Keyboard + mouse | Controller |
|---|---|---|
| Fire | LMB (aimed at a button: press it) | RT |
| Aim down sights | RMB | LT |
| Melee | LMB up close (the shove) | RB |
| Throw toner | V or G | LB |
| Grab junk / drag a friend / a pie | C or F | B |
| Swap guns | Q | Y |
| Press / revive (hold) | E | X (also reload) |
| Reload | R | X |
| Sprint | Shift | L-stick click |

G, F and the stick click are Deadline-only input actions made in `_ensure_actions` (Settings > Controls is core
and doesn't list them); the card and prompts name the rebindable ones (`{vote|sprint}`, `{crouch}`...).

## Labs

- `deadline_pad` now also drives LT (ADS: the server slows you, faces you, no spread; the camera zooms), LB
  (a throw), B (grab), the stick click (sprint), then the keyboard and mouse: RMB aims, G and V throw (V with
  none left doesn't), F grabs, LMB fires, LMB on a wall gun's button refills it with no shot; the card's words on
  both devices.
- `deadline_cod` step 6-7: the toner count (start 2, a throw, the cooldown, none left, the wall, FULL, SUPPLY
  ORDER, not while down) and crawlers (7 of 20 half-blown INTERNs, never from a gun or on a TEMP; one crawls at
  0.8 m/s and his low head is a headshot, his old head height isn't).
- `deadline_hud --scene=ads` (the ADS camera); every scene now has 3 toner and two crawlers.
- `deadline_squad` reports `toner_thrown` and `crawlers`.

## Balance (deadline_squad, 4 bots, same loaded VM, seeds 1-6)

| Build | Rounds reached |
|---|---|
| v0.12.0 (base, rerun today) | 9, -, 14, 9, 11, 8 |
| round 3, first bot toner rule (throw at 4-11 m, friends ignored) | 8, 12, 8, -, -, - |
| round 3 (throw at 6.5-11 m, never with a friend within 4.5 m of the target) | 9, 12, 10, 8, 8, 8 |
| round 3, bots never throw | -, -, -, 9, 12, 8 |

Within the runs' noise (the CEO round, 8, ends most of them on a loaded VM either way). Bots don't aim down
sights and keep the old accuracy, so this is mostly grenades + crawlers. People who ADS get the old precision
back by aiming; their hip fire is a little worse.

# Round 4 (2026-12-03): pacing, clear interactions, a bigger floor

The owner's playtest: "the levels happen too fast, the interactions aren't clear as to what they do / how they
work & the level itself isn't large enough".

## Pacing (CoD's numbers)

| | CoD (WaW / BO1) | Before | Round 4 |
|---|---|---|---|
| Coworkers a round | 24 + 6 a player after the first (solo +3), x round/5 (min 1), x 0.15 x round from round 10; rounds 1-5 at 25/30/50/70/90% | (4 + 3r) x (0.6 + 0.3n): 4 players 13, 18, 23 ... 61 at round 10 | **CoD's formula** (squads over 8 count as 8): 4 players **10, 12, 21, 29, 37** ... 78 at round 10; solo 6, 8, 13, 18, 24 |
| Between spawns | 2 s in round 1, x0.95 a round | 0.45-1.0 s / (1 + 0.08n) x 0.95^r (~0.55 s in round 1 for 4) | **2 s x 0.95^(r-1)** (+-15% jitter), never under 0.1 s |
| On the floor at once | 24 | 6 + 2n (14 for 4) | 12 + 4n, max 24 (24 for 3+) |
| Break between rounds | ~10 s (round-end sting, then the start sting) | 8 s (first: 6 s) | **10 s** (first: 8 s); the first coworker 2 s after the start sting |
| Speed | walkers early, runners, then sprinters | BO2 roll at 6/round from round 1: runners in round 2 | the same roll **one round later**: rounds 1-2 all walk, the first runners in round 3 (~1 in 6), the first sprinters in round 8, all sprint by 14 |
| Round-change cue | the tally blinks through the round-end music, then the new number | the tally flashed only at the new round | it also **blinks white through the round-end sting** (4 s), then flashes the new number |

Health (100 + 60/round to 8, then x1.12) is unchanged: our guns are tuned to it.

## Clear interactions

- **The hover chip says what a press does and costs** (CoD's "Press F to buy ... [Cost: 500]"). Under the
  crosshair: the name and what it does on one line, then a key chip: `STAPLE GUN · FULL AUTO` / `[E] buy $500`,
  `DEBRIS TO ACCOUNTING` / `[E] clear $1250`, `DOOR TO COPY ROOM` / `[E] chip in $250  $250 / 1000`,
  `OFFICE BURRITO · STINK BLAST WHEN DOWN` / `[E] buy $2000` (or `NO POWER`, `HAVE IT`, `MAX 4 SNACKS`, `NEED $750`),
  `SECRET SANTA · RANDOM GUN` / `[E] spin $950`, `THE BIG COPIER · UPGRADES YOUR GUN` / `[E] copy $3000`,
  `POWER · SNACKS, COPIER, TRAPS` / `[E] turn on`, `MICROWAVED FISH · STINK CLOUD 25 S` / `[E] start $1000`,
  `WINDOW · 2/5 BOARDS` / `hold [E] rebuild +$10`, `PA · EVERYONE HEARS YOU 10 S` / `[E] talk`. On a pad the key
  is [X]. (Core: world_buttons.gd asks the mode for `button_chip(bid, lit)`; default unchanged.)
- **On the objects:** each wall buy's sticky note carries the gun's model (CoD's chalk outline), its name and what
  it does; every snack machine has a white panel saying what it does; doors and debris name the room they lead
  to on each face (the Corner Office side of a door says ACCOUNTING, not the door's own name); the breaker, the
  traps, the copier and the Secret Santa have signs; power-ups have their name and effect floating over them.
- "LOW AMMO" / "RELOAD" under the crosshair hide while you aim at a button (they sat on the name line).
- The Tab card says how the chips work and the progression (start in the Farm, work outward).

## A bigger floor

80 x 48 m (was 48 x 34), 7 new rooms: ACCOUNTING and HUMAN RESOURCES (west), the SALES FLOOR and the MAILROOM
(east), the ARCHIVES, the EXECUTIVE SUITE and the SERVER ROOM (a north band). 12 new doors, 4 of them debris heaps;
a new wall gun (LABEL MAKER, $1200, the Exec Suite: the CoD M16 spot), more copies of the wall guns, 4 more
Secret Santa spots, 21 windows. Map and plan: docs/designs/wave_survival.md section 4.

## Fixed on the way

- **A round that never ended:** a MIDDLE MANAGER dragged you toward the nearest window in a straight line. The
  Copy Room has no window now, so from there he slid along a wall forever (deadline_squad seed 1 sat in round 7
  for 40 game minutes). He now picks the nearest window he can walk to (open rooms) and follows the walk grid
  round walls and desks; a drag also ends after 12 s whatever happens. `deadline_cod` checks the pick; the squad
  lab prints `LONE` (where the last coworker is and what it's doing) when a round's last one lingers 90 s.

## Labs

- `deadline_cod` checks the CoD round sizes, the spawn delay, the break, the cap and the new speed mix.
- `deadline_path`: the all-doors set tests the 7 new rooms (sprinters) and a static map check: the walk grid reaches
  every floor cell, every room has a way in, every door joins its two rooms, every window's outside is outside.
- `deadline_buttons` checks every button (now 12 more doors' plates and 12 more windows) sits on a walkable spot
  inside the new bounds.
- `deadline_hud --scene=prompt --at=<button>` (screenshots): stands you at a button and aims at it (`wall.0`,
  `door.7.0`, `perk.3`, `box.0`, `copier`, `breaker`, `trap.1`, `win.0`) or `--at=drop` (two power-ups).

# Round 5 (2026-12-05): where the box starts, a perk shuffle (on by default since 2026-12-05)

| CoD mechanic | Before | Round 5 |
|---|---|---|
| The mystery box starts at a random one of a few spots near the start | always the CONFERENCE ROOM | **A seeded start** among the box spots in a room other than the Farm that $1250 of doors or less opens: the CONFERENCE ROOM ($1000) or the BREAK ROOM ($750), about half each. Seed 0 (every lab written for the classic floor) is still CONFERENCE. Bots open the door to whichever room it's in for their first spin. |
| Der Eisendrache (BO3): the perk machines swap places every game | fixed | **ON by default** (the owner approved it, 2026-12-05): `Floor.PERK_SHUFFLE = true` permutes the 7 snacks over the 7 machine spots every shift. `--deadline-perks=fixed` / `DEADLINE_PERKS=fixed` on the server keeps the classic spots (`=shuffle` forces it on). |

## How it works

- **The seed:** `scripts/procgen/level_seed.gd`, prefix `deadline` (`--level-seed=N`, `--deadline-seed=N`,
  `DEADLINE_SEED=N`; labs: 0 except the two below; a practice round and its real match share it, `level_key()`).
  It shows only in the results details ("Shift N" / "Classic shift"). Design: docs/designs/procgen.md, "Users".
- **Door cost to reach** (`Floor.door_costs(from, max_door)`): Dijkstra over DOORS' prices from the Farm (a chip-in
  door counts its whole price; `max_door` leaves out pricier doors). From the Farm: BREAK and RECEPTION $750,
  CONFERENCE and COPY $1000, RESTROOMS $1500, HR $1750, CORNER and IT $2250, EXEC and MAIL $2500, ACCOUNTING,
  ARCHIVES, SERVER and SALES $3500. Box spots: CONFERENCE $1000 and BREAK $750 are start spots; CORNER $2250, RESTROOMS $1500,
  ARCHIVES $3500, EXEC $2500, SALES $3500, HR $1750 aren't.
- **The box start** is server only (`Floor.box_start(seed)`): the box's spot is already in every state packet,
  so clients, late joiners, the present, its beam, its buttons and its LED follow it.
- **The perk shuffle** (`Floor.perk_order(seed, on)`): a seeded permutation, checked by `Floor.perk_order_ok`:
  DONUT or ESPRESSO (Juggernog / Double Tap) stands in a room within $1000 of doors (the Break Room or the
  Conference Room), and no perk needs a $1500 door (the Exec Suite's: none of the machine rooms does today, so this
  guards a future map change). Rejected: reroll (20 tries, then the classic order). About 1 in 21 orders fails
  the first check. The machines, their buttons and LEDs are built on every peer, so the seed goes out with the
  handshake: `_c_seed_shuffle(seed)` when the shuffle is on, `_c_seed(seed)` when off (the RPC's name is the
  flag). A client builds the classic machines (as before) and restyles them when a shuffled seed arrives
  (colour, the white panel, the button's name); late joiners and spectators get the seed when they come in.
  Everything that read `Floor.PERKS[i][0]` (the LED, the hover chip, the lit state, buying, the bots) reads the
  mode's `perks` array. Fixed mode (`--deadline-perks=fixed`): `perks` is the classic order and nothing changes.
- **Fairness (checked 2026-12-05 when it went on by default):** the shuffle only moves the *names*; the 7 machine
  spots stay where they were, so no snack can end up behind a door that a machine spot wasn't already behind.
  Nobody can buy a perk at the start in either mode (every machine room needs a door: Break Room $750 is the
  cheapest). The validator adds: every perk reachable, none needing the $1500 door, and Juggernog or Double Tap
  (DONUT / ESPRESSO) in the Break Room or Conference Room ($1000 of doors or less). DONUT lands in the Break Room
  135 / 200, Conference 20, IT Closet 21, Restrooms 24 (with ESPRESSO then in a cheap room).
- **Seed 0** (every Deadline lab written for the classic floor, and a `--deadline-seed=0` / `--level-seed=0` game)
  is the classic order whatever the flag: `Floor.perk_order(0, true)` returns PERKS' order.

## Labs

- `deadline_box_start`: the door costs; 200 seeds: every start is an eligible spot, both spots come up
  (105 / 95), each seed twice gives the same spot, seed 0 = CONFERENCE; then on a seed whose box isn't at
  CONFERENCE a `--join` client and a late joiner report the box's spot, where they draw the present and which
  spot's buttons are in the world (and the classic perks).
- `deadline_perk_shuffle` (the default; it fails if `Floor.PERK_SHUFFLE` isn't on): 200 seeds: every order passes the validator (194 on the first try, 6 on
  the second, no fallback), 195 distinct, deterministic, flag off and seed 0 = classic, a DONUT + ESPRESSO only in
  the IT Closet and Restrooms order is rejected; then a client and a late joiner report the perk at each machine,
  its colour, its panel and its button name: all the host's.
- `deadline_perk_fixed` (`--deadline-perks=fixed`): 200 seeds all keep the classic order; then on a generated seed
  the host, a `--join` client and a late joiner all show the classic machines (the seed goes out as `_c_seed`, the
  box still starts where the seed says).
- `deadline_shift` now reports `perks_bought` (and `perk_order` when shuffled).

# Adult re-theme + third person (2026-12-05)

The owner: "more adult and with actual weapons, not office supplies", and "more as a 3rd person view, not the
top down view". The layout, rooms, doors, procgen box start, perk shuffle, economy, rounds, overtime, downs,
bots and net play are unchanged; the names, looks, sounds, weapon roster and camera changed.

**Setting.** Floor 13 of SmuckCorp Tower is now SmuckCorp Biodefense's R&D floor: a trial compound got out
and the staff turned. Darker, clinical walls and carpet, blood stains, ceilings with lamps (white with the
power on, red emergency light before), dusk outside. Rooms renamed where the old name was a joke: Copy Room
-> PROTOTYPE LAB, Accounting -> PHARMACY, Human Resources -> QUARANTINE, Archives -> SPECIMEN VAULT.

**Weapons** (WEAPONS in game.gd; models in models/weapons, CC0, models/CREDITS.txt; sounds synthesized by
tools/gen_deadline_guns.py, CC0, audio/CREDITS.txt). Old -> new:

| Old | New | Where | Role |
|---|---|---|---|
| STAPLER | P9 PISTOL | start | 9 mm sidearm (last stand too) |
| STAPLE GUN | KR-45 SMG | Farm W wall $500, Mailroom | fast, short reach |
| (new) | BR-3 BURST | Farm E wall $750 | 3-round burst rifle |
| HOLE PUNCH | 12G PUMP | Break Room wall $1000 | pump shotgun, 8 pellets |
| LABEL MAKER | AR-7 RIFLE | Exec Suite wall $1200 | assault rifle, pierces 2 |
| (new) | DMR-14 MARKSMAN | Quarantine wall $1500 | marksman, 260 dmg, pierces 4, 45 m |
| (new) | MK-40 LMG | Sales Floor wall $1750 | 100-round LMG |
| TONER GRENADES | FRAG GRENADES | Reception, Pharmacy | lethal (own key) |
| GOLF CLUB | MACHETE | Corner Office wall $1500 | 1-hit melee |
| FIRE EXTINGUISHER | FLAMETHROWER | box | cone of fire (was a wall buy) |
| T-SHIRT CANNON | .50 HAND CANNON | box | revolver, pierces 3 |
| RUBBER BAND GATLING | MINIGUN | box | 20 rounds a second |
| (new) | ROCKET LAUNCHER | box | 900 + a 3.6 m blast |
| PAPER SHREDDER | CHAINSAW | box | held melee, overheats |
| BIRTHDAY CAKE | BEEPER DECOY | box | the monkey bomb: draws them in, then blows |
| SPEAKERPHONE | SONIC CANNON | box | knockback cone, your voice to the floor |
| LASER POINTER | FLARE GUN | box | they chase the flare |
| PARTICIPATION TROPHY | DUD GRENADE | box | the joke roll |
| COFFEE CANNON | THE MELTDOWN | box | wonder weapon: plasma splash |
| FAX MACHINE | RIPSAW DISC | box | wonder weapon: a thrown saw blade that comes back |

**Upgrades.** THE BIG COPIER -> THE AUGMENTOR ($3000). Upgraded names: MERCY KILLER, BULLET HOSE, TRIPLE TAP,
MEAT GRINDER, AR-7 REAPER, HEADHUNTER, DEATH METAL, CLUSTER FRAGS, BUTCHER'S BILL, JUDGE AND JURY,
DRAGON'S BREATH, LEAD STORM, WARHEAD, THE DISMEMBERER, DINNER BELL, BANSHEE, SIGNAL FIRE, STILL A DUD,
CRITICAL MASS, WIDOWMAKER.

**Perks** (drinks, pills, stims): DONUT -> BULWARK BITTERS, ESPRESSO -> TRIGGER TONIC, ENERGY DRINK ->
LAZARUS PILLS, OFFICE BURRITO -> SHOCKWAVE SCHNAPPS, SECOND MONITOR -> PACKHORSE PORTER, DRIVE-THRU FRIES ->
QUICKDRAW RYE, SUGAR RUSH -> ADRENAL SHOT. Worn as a small bottle / pill jar / injector.

**Box, power-ups, specials, traps, enemies.** SECRET SANTA -> the BLACK BUDGET crate (OUT OF OFFICE ->
REDACTED, RE-GIFTED -> FINDERS KEEPERS). SUPPLY ORDER -> AMMO CACHE, CASUAL FRIDAY -> HAZARD PAY, PINK SLIP ->
KILL ORDER, ALL-HANDS MEETING -> AIRSTRIKE, FACILITIES -> LOCKDOWN, BUDGET SURPLUS -> LIQUIDATION. FIRE DRILL
-> CONTAINMENT BREACH. Traps: FIRE ALARM -> DECON SHOWERS, MICROWAVED FISH -> NERVE GAS, SHAFT DOORS stays.
INTERN -> INFECTED, REPLY-ALL -> BLOATER, IT GUY -> CHARGER, MIDDLE MANAGER -> DRAGGER, TEMP -> TEST SUBJECT,
THE CEO -> PATIENT ZERO. Grey-green rotten skin, red eyes, a blood burst on death.

**Third person.** cam_dist 2.6, nearly level, over the right shoulder (middle click / R3 swaps sides),
lower while down; ADS pulls in (per-weapon zoom, the DMR's is 0.4). cam_bounds keeps the camera inside the
room under its ceiling (the ceilings are looks only). Shots: the camera ray through the crosshair finds the
first wall / junk / zombie body, and the gun fires from its muzzle at that point, so a wall the gun can't see
past still stops it (_cam_dir); aim assist shrinks to 3 degrees for someone with a camera (bots keep 10).
Everyone holds their gun two-handed (paintball's arm IK, pb_grip.gd). There's still no grenade arc preview:
grenades throw on the key press (the CoD-style controls stay), so there's no hold to draw one in.

**v2 (2026-12-05, after the owner played).** Real zombie models (CC BY 3.0, models/CREDITS.txt; crowd.gd
ZMODELS), no LOW AMMO text (the ammo counter pulses red, an empty trigger dry-fires with a click, the last
rounds tick), and The Division 2 framing: cam_dist 2.1, the camera 0.78 m right of and a little below the
pivot (about head height), a view 8 degrees narrower; ADS moves further right and closer.
