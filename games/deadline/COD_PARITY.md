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
