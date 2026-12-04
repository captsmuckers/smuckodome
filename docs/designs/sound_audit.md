# Sound audit (2026-12-04)

Read-only audit of sound coverage per mode (owner: "do we have sound effects as needed for all the games?").

## What every mode gets for free
- player.gd: `slap`, `grab`, `oof` (knocked down), `jump`; bonk `impact_light`, pop `kart_pop`; physics knocks via `Audio.impact` (light / normal / heavy by mass).
- prop.gd: physics knocks; a splat prop breaking calls `game.fx(splat_fx or "splat")`.
- game.gd `fx(kind)` = visual + `Audio.at(kind)` on every peer (poof, boom, splash, steam, fire, tape, splat...).
- `game.announce` -> `announce` / `announce_big`; HUD `round_start`, `results`, menu `click` / `hover`, shop `jingle`.
- **vehicle.gd: no audio at all** (no engine, no collisions; only get in/out `poof` and paddling `splash`).
- fx.gd: visuals only (hose arcs and flames are silent).

## Summary

| Mode | Key gaps | Rating |
|---|---|---|
| Lunch Wars | 9 | thin |
| Line Tower Wars | 7 | thin |
| Team Line Tower Wars | 7 | thin |
| Deadline | 5 | good (but guns/zombies weak) |
| Paintball | 4 | good |
| Cul-de-sac Cup (kart) | 2 | good |
| Cart Derby | 4 | thin |
| Floor Is Lava | 4 | thin |
| Sentai | 5 | thin (sound pass in progress) |
| Casino | 3 | good |
| Lobby yard | 2 | good |
| Bomb Squad, Elevator, Neighbor Siege, Tape Bridge, Tug of War | 1-2 | good |
| Fire Wars | 3 (+ missing-folder bug) | thin |
| Moving Day | 4 | thin (weakest built-in) |
| Hot Tub Rally | 3 | thin |
| Blackjack, Bucket Brigade, Bumper, Mow Your Stripes, Patio Panic, Sprinkler Jump, Yard Sale | 1-2 | thin |
| Big Rick, Cookout Line, Critter Court, Driveway Avalanche, Driveway Hockey, Duck Duck Goose, Fuse Box, Grandma's Nap, Hose Down, Lawn Chairs, Poker, Prop Hunt, Ready or Not | 0-1 | good |

## Gaps per mode

**Lunch Wars** (has: hit sounds, a cast sound per ability via `CAST_SFX`, KO callouts, gold, pings, level up, tower destroyed, wall torn/repair, toy death, camps, recall arrival, heist alarm, music):
- Fortnite Rex E "NYAH NYAH!" (icon `taunt`) missing from `CAST_SFX`: silent cast.
- Hero basic attacks: no swing/launch sound; ranged shots and toy projectiles silent in flight.
- Tower shots: no firing sound.
- Walls taking hits: silent (only the break).
- Shop buy/sell silent; item actives partly.
- Recall channel start, respawn: no cue.
- Lunch returned home: no distinct sting; kill feed silent; no team warning on tower loss.

**Line Tower Wars / Team LTW** (has: build/upgrade/sell/leak/send `poof`/`splat`, overrun `boom`, HUD clicks, announces):
- No tower firing sound for any tower type (all 5 races); projectile hits and specials (splash, chain, stun, slow) silent.
- Pest death silent; leak is a generic poof (no alarm); income payout silent; research/branch silent; boss spawn no cue.
- TLTW also: no wave-start sting, no flamingo-lost alarm, no gift-gold sound.

**Deadline** (has: synthesized stings, reload/empty, melee, grenades, doors, perks, wall buys, power, box, windows, crowd):
- Every gun fires the same quiet `impact_light`; no per-weapon gunshot; no reload-finished sound.
- Zombies: no groans, footsteps, attack swipe or spawn sound; kills are only heard by the shooter.
- Going down / bleeding out: no cue; revive only `poof`; power-up pickup silent.
- No music of its own (falls back to the generic party set).

**Paintball**: eliminations and "you're out" silent; all guns the same tick at different pitches; trampoline, balloons, sprinkler/leaf blower mostly silent; round win/lose announce only.

**Cul-de-sac Cup**: lap completed / final lap silent; finish line only the announce.

**Cart Derby**: no engine; cart rams/crashes silent (vehicle gap); boost silent.

**Floor Is Lava**: no rising-lava rumble/bubbling; climbing silent; no floor-going-under warning; no roof/escape fanfare.

**Sentai**: building hits/flattening silent (`_c_fx("poof")` is visual only); word pop-ups silent; no kaiju footsteps/roar; combine only the theme; end only captions. (Covered by the Sentai sound pass.)

**Casino**: card deal/flip only `tick`; roulette ball/wheel short cues, not loops; chips/back room nothing of their own.

**The rest**: Fire Wars (molotov throw silent, hose spray no loop); Moving Day (loading, stealing, truck all silent); Hot Tub Rally (tub collisions, finish, countdown); Bomb Squad (fuse hiss); Elevator (floor ding); Neighbor Siege (launcher wind-up); Tape Bridge (water rising); Tug of War (on-beat cue); Blackjack game (chips, win/bust); Bucket Brigade (spigot, pool level); Bumper (ball bumps, generic music); Mow Your Stripes (mower engine, stripe claim); Patio Panic (board shake warning); Sprinkler Jump (arm whoosh, jump cue); Yard Sale (banking `cash`).

## Missing-folder bug
- `molotov`: scripts/modes/firefighters.gd:329 sets `"splat_fx": "molotov"` -> `Audio.at("molotov")`, and there is no `audio/molotov/`. All other events resolve; all 82 folders are used.

## Cross-cutting fixes, highest value first
1. vehicle.gd collision sounds (like prop.gd `_sound_tick`) + optional engine loop: fixes Cart Derby, Mow Your Stripes, Hot Tub Rally, Bumper, Moving Day.
2. Tower Wars: tower firing + pest death sounds by damage type.
3. Lunch Wars: `taunt` in `CAST_SFX`, basic-attack and tower-shot launch sounds, shop `cash`.
4. Deadline: per-weapon gunshots and zombie groans.
5. Fix `molotov`.
