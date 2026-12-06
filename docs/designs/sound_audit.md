# Sound audit (2026-12-04)

Read-only audit of sound coverage per mode (owner: "do we have sound effects as needed for all the games?").

## Fixed 2026-12-04 (sound pass 1: Lunch Wars, Deadline, kart, casino)
New events (audio/lw_*, dl_*, cs_*, kart_lap / kart_final / kart_finish; Kenney CC0 packs + synthesized, all
made by `tools/gen_combat_sfx.py`, 2-6 variants each, CREDITS.txt). scripts/audio.gd now caps voices per event
(`CAPS`, default 5) and skips 3D sounds beyond hearing range, so big fights don't turn to noise.
- **Lunch Wars** (server `sfx()` / `team_cue()` / `cue_to()`, counted by the `lunch_sound` lab):
  - KEV's NYAH NYAH! has its sound (`lw_taunt`, a sung playground taunt).
  - Basic attacks: one sound per hero (`ATTACK_SFX` in lunch_heroes.gd): KEV heavy swing, PIP pillow whump,
    FINN fizzy swish, BEA wrench swish, SADIE slingshot twang, BRI soft toss, BO bubble, WES squeaky ball. Crits /
    empowered hits play lower and louder.
  - Readability: a hero's sound is x1.3 for the other team, x0.8 for teammates, full for yourself.
  - Projectiles (lunch_ui `shot_sfx`, client side): tower foam darts / water cannon, toy pews, a whoosh mid-air
    for slow shots. Towers charge up (`lw_tower_charge`, pitch climbs as they ramp on a kid) before each shot.
  - Towers / walls: plate clanks and wood thuds on hits, cracks once a piece is badly hurt, a big crunch when one
    breaks. The team being hit gets a two-tone alert (once per 8 s per tower / clubhouse); a lost tower plays a
    falling sting for its team and a rising one for the takers.
  - Shop buy (cash register) / sell (coins) for the buyer only; recall start + a chime each second (stops with the
    channel); waking up after a nap and buyback; the lunch box back home (bright for its team, deflating for the
    thieves); toys break with a snap (small) or a crunch (big, boss, turret).
  - Ultimates add a big sub hit + crash + tail (`lw_ult`) under the hero's cast sound.
- **Deadline**: a gunshot per class (`GUN_SFX`: STAPLER pistol, STAPLE GUN / RUBBER BAND GATLING SMG, LABEL MAKER
  rifle, HOLE PUNCH shotgun, T-SHIRT / COFFEE CANNON launcher; a COPY fires lower and louder; the old per-tracer
  tick is gone); reload finished; coworker swipes and deaths heard by everyone; going down, a heartbeat to the
  downed player (faster as they bleed out), the revive; power-up pickups. Client ambience (crowd.gd, no network):
  groans / mutters from coworkers near your camera, a feet shuffle for a moving crowd, a creak when one climbs in.
  Music: the shared `tense` set (Volatile Reaction / Cut and Run) instead of `party` (META "music"). Checked by
  `deadline_cod`.
  - 2026-12-05 (adult re-theme, real weapons): the gunshots were remade to sound like real guns
    (`tools/gen_deadline_guns.py`: muzzle blast, low thump, supersonic crack for rifles, action click, room
    reverb), and new events: `dl_sniper` (DMR-14), `dl_magnum` (.50 HAND CANNON), `dl_minigun`, `dl_rocket`,
    `dl_flame` (FLAMETHROWER), `dl_explosion` (frags, rockets, the beeper decoy) and `dl_reload_start` (the
    magazine out). Still synthesized, CC0; swap in recorded CC0 gunshots if these read thin.
- **Cul-de-sac Cup**: your lap chime, the FINAL LAP fanfare, the finish line for everyone (`kart_rules`).
- **Casino**: cards.gd sounds each deal (slide), flip (snap) and sweep (shove) on every client (blackjack, poker,
  Hi-Lo); chips stack at blackjack bets / doubles and poker blinds / calls / raises; roulette chips lay; the
  roulette ball rolls, slows and drops over the spin (`casino_cards`).
- Still open: ~~Paintball (eliminations, per-gun shots), Floor Is Lava~~ (sound pass 3, 2026-12-05, below); Sentai has its own pass (st_*). The core `slap` whoosh (player.gd) still plays on every Lunch Wars swing press
  under the hero's own sound.

**Fixed 2026-12-05 (sound pass 3, see "Fixed (2026-12-05 sound pass 3)" at the end):** Paintball (a shot per gun,
reload / empty, private hit / headshot / kill-confirm / you're-out cues) and The Floor Is Lava (lava ambience, surge,
hatches, landings / mantles / climbing, sizzles, roof fanfare).

**Fixed 2026-12-04 (sound pass 2, see "Fixed" below):** vehicles, both Tower Wars, Fire Wars molotov + hose,
Moving Day, and the small ones for Bucket Brigade, Yard Sale, Patio Panic, Sprinkler Jump, Elevator, Bomb Squad.

## What every mode gets for free
- player.gd: `slap`, `grab`, `oof` (knocked down), `jump`; bonk `impact_light`, pop `kart_pop`; physics knocks via `Audio.impact` (light / normal / heavy by mass).
- prop.gd: physics knocks; a splat prop breaking calls `game.fx(splat_fx or "splat")`.
- game.gd `fx(kind)` = visual + `Audio.at(kind)` on every peer (poof, boom, splash, steam, fire, tape, splat...).
- `game.announce` -> `announce` / `announce_big`; HUD `round_start`, `results`, menu `click` / `hover`, shop `jingle`.
- ~~vehicle.gd: no audio at all~~ FIXED: crash sounds per kind + engine / rattle loops (see below).
- fx.gd: visuals only (hose arcs and flames are silent).

## Summary

| Mode | Key gaps | Rating |
|---|---|---|
| Lunch Wars | 0 (fixed 2026-12-04) | good |
| Line Tower Wars | 7 | thin |
| Team Line Tower Wars | 7 | thin |
| Deadline | 0 (fixed 2026-12-04) | good |
| Paintball | 1 (fixed 2026-12-05; trampoline / balloons / sprinkler / leaf blower still mostly silent) | good |
| Cul-de-sac Cup (kart) | 0 (fixed 2026-12-04) | good |
| Cart Derby | 4 | thin |
| Floor Is Lava | 0 (fixed 2026-12-05) | good |
| Sentai | 5 | thin (sound pass in progress) |
| Casino | 0-1 (fixed 2026-12-04; chips at the back room still generic) | good |
| Lobby yard | 2 | good |
| Bomb Squad, Elevator, Neighbor Siege, Tape Bridge, Tug of War | 1-2 | good |
| Fire Wars | 3 (+ missing-folder bug) | thin |
| Moving Day | 4 | thin (weakest built-in) |
| Hot Tub Rally | 3 | thin |
| Blackjack, Bucket Brigade, Bumper, Mow Your Stripes, Patio Panic, Sprinkler Jump, Yard Sale | 1-2 | thin |
| Big Rick, Cookout Line, Critter Court, Driveway Avalanche, Driveway Hockey, Duck Duck Goose, Fuse Box, Grandma's Nap, Hose Down, Lawn Chairs, Poker, Prop Hunt, Ready or Not | 0-1 | good |

## Gaps per mode

**Lunch Wars** (FIXED 2026-12-04, see above; the original list:) (has: hit sounds, a cast sound per ability via `CAST_SFX`, KO callouts, gold, pings, level up, tower destroyed, wall torn/repair, toy death, camps, recall arrival, heist alarm, music):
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

**Deadline** (FIXED 2026-12-04) (has: synthesized stings, reload/empty, melee, grenades, doors, perks, wall buys, power, box, windows, crowd):
- Every gun fires the same quiet `impact_light`; no per-weapon gunshot; no reload-finished sound.
- Zombies: no groans, footsteps, attack swipe or spawn sound; kills are only heard by the shooter.
- Going down / bleeding out: no cue; revive only `poof`; power-up pickup silent.
- No music of its own (falls back to the generic party set).

**Paintball** (FIXED 2026-12-05 except the props): eliminations and "you're out" silent; all guns the same tick at different pitches; trampoline, balloons, sprinkler/leaf blower mostly silent; round win/lose announce only.

**Cul-de-sac Cup** (FIXED 2026-12-04): lap completed / final lap silent; finish line only the announce.

**Cart Derby**: no engine; cart rams/crashes silent (vehicle gap); boost silent.

**Floor Is Lava** (FIXED 2026-12-05): no rising-lava rumble/bubbling; climbing silent; no floor-going-under warning; no roof/escape fanfare.

**Sentai**: building hits/flattening silent (`_c_fx("poof")` is visual only); word pop-ups silent; no kaiju footsteps/roar; combine only the theme; end only captions. (Covered by the Sentai sound pass.)

**Casino** (FIXED 2026-12-04): card deal/flip only `tick`; roulette ball/wheel short cues, not loops; chips/back room nothing of their own.

**The rest**: Fire Wars (molotov throw silent, hose spray no loop); Moving Day (loading, stealing, truck all silent); Hot Tub Rally (tub collisions, finish, countdown); Bomb Squad (fuse hiss); Elevator (floor ding); Neighbor Siege (launcher wind-up); Tape Bridge (water rising); Tug of War (on-beat cue); Blackjack game (chips, win/bust); Bucket Brigade (spigot, pool level); Bumper (ball bumps, generic music); Mow Your Stripes (mower engine, stripe claim); Patio Panic (board shake warning); Sprinkler Jump (arm whoosh, jump cue); Yard Sale (banking `cash`).

## Missing-folder bug
- ~~`molotov`: scripts/modes/firefighters.gd:329 sets `"splat_fx": "molotov"` -> `Audio.at("molotov")`, and there is no `audio/molotov/`.~~ FIXED: `audio/molotov/` (glass + fire whoomph, 4 variants).

## Cross-cutting fixes, highest value first
1. vehicle.gd collision sounds (like prop.gd `_sound_tick`) + optional engine loop: fixes Cart Derby, Mow Your Stripes, Hot Tub Rally, Bumper, Moving Day.
2. Tower Wars: tower firing + pest death sounds by damage type.
3. ~~Lunch Wars: `taunt` in `CAST_SFX`, basic-attack and tower-shot launch sounds, shop `cash`.~~ done
4. ~~Deadline: per-weapon gunshots and zombie groans.~~ done
5. Fix `molotov`.

## Fixed (2026-12-04 sound pass)
How: sounds in `audio/<event>/` (Kenney CC0 picks + synthesized, `tools/gen_game_sfx.py`, credited in
audio/CREDITS.txt), mono, 2-8 variants, pitch jitter, peaks at or under -3 dBFS (busy events -9 to -14).
New plumbing: `game.sfx(event, pos, size, pitch, to_pid)` (sound only, every peer or one player's 2D),
`Audio.loop_player()`, `Audio.near()`, per-event voice caps `VOICES` + group caps (`ltw_` 9 voices, `veh_` 6),
`GAPS` for busy events (also for 2D sounds now), and `Audio.tally` for labs (`LAB_SFX=1 ./lab.sh x` prints it).

| Mode | Now has | Lab |
|---|---|---|
| Vehicles (vehicle.gd) | crash by kind, scaled by speed lost and mass, decided on the server: carts/chairs tin, mowers/trucks metal, bathtub porcelain, hot tub wood, yoga ball rubber boing; engine loop for mowers and trucks while driven (pitch/volume by speed), wheel rattle for carts and bathtubs when moving. Karts untouched (kart_race.gd has its own). | derby / derby_duel (`crash_sfx`) |
| Cart Derby, Mow Your Stripes, Hot Tub Rally, Bumper, Moving Day | the vehicle sounds above (checked: derby_duel 51 cart crashes, mow_ram metal crashes, bumper_knock ball boings) | |
| Line Tower Wars / Team LTW (all races) | firing by damage type (water squirt, impact thump, fire whoosh, zap buzz, toxic splort), hits: stun bonk, chain crackle, trampoline boing, splash (water or fire), chill tinkle, soft hit; pest pop + gold tick in your yard; leak alarm (your yard); payout coins; research done; boss cue (LTW truck horn, TLTW whistle); TLTW wave horn, flamingo squeak, HELP A NEIGHBOR till for both. Client side from the existing shot/pest packets, shots >32 m from the camera skipped. | ltw_sfx, tltw_sfx, ltw_races (`sfx`: every damage type heard) |
| Fire Wars | molotov glass + whoomph, throw whoosh, hose spray loop while spraying | molotov (`sfx`) |
| Moving Day | thunk as furniture lands in a truck, sneaky slide when it's the other team's stuff (or they pull yours out), truck start on leaving, horn on LEAVING... and on arrival (plus the engine loop) | movers_rules (`sfx`) |
| Bucket Brigade | spigot squeak when a bucket starts filling, glugs while it fills (rising), a rising chime at each quarter of a pool | |
| Yard Sale | `cash` when something is banked on a blanket, `steal` on a steal | |
| Patio Panic | a board creak when the other colours start shaking | |
| Sprinkler Jump | arm swish twice a second per arm (higher as it speeds up) | |
| Elevator of Doom | floor ding each floor | |
| Bomb Squad | fuse hiss loop on every bomb, louder and higher in its last 3 s | |

Still open from this audit: Lunch Wars (taunt cast, basic attacks, tower shots, shop), Deadline (gunshots,
zombies), Paintball, kart laps, Floor Is Lava, Sentai (own pass), casino bits, Hot Tub countdown/finish,
Neighbor Siege wind-up, Tape Bridge water, Tug of War beat, Blackjack chips, Mow stripe claim, the pulse
gadgets in Tower Wars (kiddie pool, vines: they never send a shot, so they stay silent).

## Fixed (2026-12-05 sound pass 3: Paintball, The Floor Is Lava)
How: as pass 2. `tools/gen_pb_lava_sfx.py KENNEY_AUDIO_DIR` makes all of them (it reuses gen_game_sfx.py's helpers):
synthesized in plain Python, or Kenney CC0 picks (Impact Sounds, RPG Audio, Sci-Fi Sounds) trimmed and mixed with
ffmpeg; mono, 2-4 variants, peaks -4 dBFS (stings, fanfare, big guns) down to -13 (climbing taps). All CC0, listed
in audio/CREDITS.txt. Prefixes: `pnt_` (the pinball owns `pb_`) and `fil_`. New caps in scripts/audio.gd: per event
(marker 4, slugger / splatter 3, landings / climbing 3, mantles / sizzles 2, the surge 1...), groups `pnt_` 8 and
`fil_` 7, gaps for the busy ones. The private cues are 2D (`Audio.ui`) so caps and range don't touch them.

| Event | What | Who hears it, how | Source |
|---|---|---|---|
| `pnt_marker` / `pnt_slugger` / `pnt_splatter` | a shot per gun (`FIRE_SFX` in paintball.gd, by the weapon index on the wire): light pneumatic thwip / heavy thump + air + bolt clack / a wide burst of pops | the shooter from the predicted shot; everyone else at the muzzle from the tracer packet, once per shot (a SPLATTER's 8 pellets = 1 sound), never the shooter's own shot echoed back | synth |
| `pnt_reload` / `pnt_reload_done` | hopper rattle / latch click (replace clunk / clink) | yours from your own state; other players' at their body, quieter (the 10 Hz state's reload flag) | synth / Kenney RPG metalLatch, metalClick |
| `pnt_empty` | dry trigger click (was `click`) | you only (predicted shot with no paint left) | synth |
| `pnt_hit` / `pnt_head` | hit marker tick / tick + bright tink | the shooter only, 2D (`_c_hm` goes to that peer alone) | synth |
| `pnt_confirm` | elimination confirmed: wet splat + two bright notes up | the shooter only, 2D | Kenney Sci-Fi slime + synth |
| `pnt_out` | "you're out": a splat and a falling muted-brass wah-wah | the one eliminated only, 2D (`_c_feed` when victim == me); everyone also hears `splat` at their body | Kenney slime + impactSoft + synth |
| `fil_lava_loop` | bubbling, churning lava | each client: one loop under you, level only from your height over the lava (`lava_amb_db`: -4 dB at the surface, -15 at 3 m, -28 one floor up, off two floors up; the camera once you're out) | synth |
| `fil_surge` | deep rising swell + gloops | everyone, from the lava surface under the room, when the lava starts moving (end of the grace, end of each pause) | synth |
| `fil_hatch` | wooden creak + thunk + dust | everyone, at each lid as it swings up (the client's lid state; one per lid, size 1.2: about -10 dB from the far side of a room). Replaces the `clunk` and stands in for the GO / OPEN banner the owner doesn't want | Kenney RPG doorOpen + impactWood_heavy + synth |
| `fil_land` / `fil_mantle` / `fil_climb` | soft heavy thud (falls over 4 m/s, louder the faster) / hands slap + cloth scuff / hand tap + cloth (on the grab, then every 0.38 s while moving) | everyone, positional, decided on the server from the parkour bodies (`_parkour_sfx`); parkour is FIL-only so no other mode gets them | Kenney Impact impactSoft / impactWood_light + RPG cloth |
| `fil_sizzle` | hiss + crackle | everyone at the feet on hot feet; bigger and lower when toasted (under the existing fire / steam fx) | synth |
| `fil_roof` | short brass fanfare (ta-ta-ta-taaa) | everyone near, at the player, the first time each player stands on the roof | synth |

Labs (lab.sh): `paintball_sfx` (host + dummies: each gun's shot sounds exactly once, your own not echoed, hit /
head / confirm / out counts, someone else's kill plays nothing private, reloads mine + theirs, dry clicks with no
shot), `paintball_sfx_net` (a real `--join` client: it hears the host's MARKER, its own out sting and kill confirm,
none of the host's hit markers, no echo of its own SLUGGER, another player's reload; the host hears the client's
SLUGGER and its own cues), `lava_sfx` / `lava_sfx_net` (the sped-up schedule: surge x2, hatch x3, landings, a
mantle, climbing, two sizzles, the roof fanfare, the ambience louder with the lava at your feet, and on a real
`--join` client the same counts). Also in FIL's META.labs.

Not done (judgement): no voice grunts for mantles / climbs: there's no CC0 grunt set in the Kenney packs and a
synthesized voice sounds wrong, so they're impacts and cloth. Paintball props (trampoline, balloons, sprinkler,
leaf blower) stay as they were.
