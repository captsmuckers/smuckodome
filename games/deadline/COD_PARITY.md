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
