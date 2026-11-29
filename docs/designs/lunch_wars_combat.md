# Lunch Wars: combat rework

Playtest note: "combat needs a rework, players need combat abilities, purchasable tools/weapons. Look at DOTA2/League
of Legends for inspiration." The owner later asked for phase 1 to be built, with a League/DOTA-style HUD in our own
cartoon look. **Phase 1 is built** (scripts/modes/lunch_combat.gd, HUD in scripts/modes/lunch_ui.gd). Phase 2 is below.

**The idea in one line:** every kid has a slap, one signature move from their toy box, a belly flop, levels from lane
fights and a 6-slot kit from the SNACK SHACK. Three buttons, nine items, no item trees, no last-hitting.

## What we took from DOTA 2 / League, and what we left out

| MOBA idea | Lunch Wars | Left out |
|---|---|---|
| A hero has a few abilities on cooldowns | Slap + Q signature + E belly flop, energy cost, cooldown sweep on the HUD | Mana pools per ability, ultimates |
| Heroes differ | The Q move comes from your toy box tree; re-tooling swaps it | A hero draft |
| XP and levels from the lane | LEVELS 1-5 from toys broken near you, KOs, walls; shared with teammates in range | Last hits, denies |
| Skill points | "+" over an ability when you have a point; Shift+Q / Shift+E spends it (3 ranks each) | Talent trees |
| Items bought with gold | SNACK SHACK, 9 items, 6 slots, paid from your wallet, sell for half | Recipes, consumable stacks |
| Respawn timers grow with level | Nap 5 s + 1.5 s per level above 1 (+3 s in sudden recess) | Long late-game timers, buyback (phase 2) |
| HUD | Portrait + level, ability row, HP/energy bars, items, gold, minimap, teammates, shop list, tooltips | |

## Buttons (no new bindings)

| Button | What it does |
|---|---|
| Slap (RMB / RB) | Basic hit, as before. +8% damage per level; weapons change it. |
| Q (rotate, hands free) | **Signature** (40 energy). On the SNACK SHACK pad: next item. |
| E (use) off a pad | **Belly flop** (30 energy). On a pad: the pad. On the SNACK SHACK: buy. |
| Shift + Q / Shift + E | Spend a skill point on that ability. Shift + E on the shop sells the picked item. |

Energy: 100, +5 per second.

## Abilities (rank 1 / 2 / 3)

| Tree | Q signature | Cooldown | Power |
|---|---|---|---|
| BLOCKS | SHOULDER BASH: dash; the first enemy kid ahead is knocked down 1 s, toys in the strip take 1.2x, the first wall or tower ahead takes 1x | 12 / 10 / 8 s | 25 / 35 / 45 |
| PLUSHIES | GROUP HUG: heal teammates and your toys within 4.5 m | 16 / 14 / 12 s | 30 / 45 / 60 HP |
| SCIENCE KIT | SODA GEYSER: 4.5 m cone blasts toys and kids away, shorts robots 2 s | 12 / 10.5 / 9 s | 15 / 22 / 30 |
| ARTS & CRAFTS | GLUE PUDDLE 4 m ahead for 5 s: enemies crawl and take damage (fliers ignore it) | 16 / 14 / 12 s | 6 / 9 / 12 per s |
| everyone, E | BELLY FLOP: 2.8 m slam, knockback, kids stumble 0.4 s; enemy walls and towers in range take 0.6x the toy damage | 9 / 8 / 7 s | toys 20/30/40, kids 10/15/20 |

Ability damage also gets +8% per level. Bots' abilities do 0.75x to buildings.

## Levels

XP: 4 x tier per enemy toy broken within 10 m (16 x tier for a boss; the breaker +4), 15 + 5 x victim level per KO
within 10 m (the one who did it +25), 25 per wall torn down within 14 m. Levels at 120 / 320 / 600 / 960 XP.
Each level: +12 max HP (bots +6), +8% damage, one skill point.

## SNACK SHACK (wallet money, 6 slots, sell for half)

| Item | Cost | Effect |
|---|---|---|
| POOL NOODLE | $60 | +0.7 m slap reach |
| FOAM BAT | $90 | +50% slap damage to toys and walls |
| SQUIRT GUN | $120 | every slap also squirts the nearest enemy up to 7 m ahead (10, squirt counters) |
| GLUE GLOVES | $80 | slapped toys and kids are glued (slow) 2 s |
| BIKE HELMET | $70 | +40 max HP |
| JUICE BOX | $50 | heal 3 HP/s anywhere |
| LUCKY SOCKS | $50 | naps 35% shorter |
| ENERGY DRINK | $60 | +40 max energy, +50% energy regen |
| PIGGY BANK | $100 | +$2 allowance every 10 s |

## Bots

- Spend skill points at once, alternating (signature first).
- Belly flop when 3+ enemies are within 2.8 m. Bash when an enemy kid (or 3+ toys) is in the strip ahead; Hug when
  3+ hurt teammates/toys are near; Geyser at 3+ enemies in the cone; Puddle at 3+ enemies 4 m ahead. They wait a
  random 0.4-1 s between checks so they stay clumsy.
- PUSHES: every 35-70 s (the first 2.5-3.5 minutes in) a team's bots push one lane together for 100 s (up to 150 s
  while they're breaking walls or carrying the lunch), and always when 3+ of their toys are at the enemy clubhouse.
  They keep with the group (nobody more than ~6 m ahead of its middle), slap what's in the way, and in the enemy
  yard stand just outside the nearest standing wall piece: slaps, a belly flop when it's within 2.2 m, a shoulder
  bash when facing it. One bot stays home on guard when a team has 4+ bots.
- STEALS (7 minutes in): with a gap open and the lunch at home, one bot (the team's thief) walks in through the gap,
  grabs it and carries it to its blanket; the rest escort the carrier. A dropped lunch nearby gets picked back up.
- Shopping: a fixed order per tree (BLOCKS: bat, helmet, juice, socks; PLUSHIES: noodle, juice, helmet, socks;
  SCIENCE: squirt, drink, helmet, juice; ARTS: gloves, noodle, helmet, juice), up to 4 items, only when the item still
  leaves 40% of their next factory tier's price.

## Balance and match length

Kids hit harder late, so lanes don't push on their own as much: in full-length 6v6 bot runs (`LW_FULL=1 ./lab.sh
lunch_6v6`) both lanes sat at the toy cap and nobody broke a wall (3 of 3 runs ended 12/12, a tie). With group pushes
and bot steals, 3 of 3 runs ended with a steal before the bell (10:12, 11:47 and 14:36 in; 3, 3 and 20 walls torn
down). Bots go for the lunch only from 7:00, so a human team gets a fair stretch to build first. Nap times top out
at 11 s (14 s in recess): long enough to matter, short enough for a party game.

## Network

The client state used to be one Dictionary at 4 Hz (~2.8 KB at 6v6, ~11 KB/s per player). Now it goes in two packed
byte channels and the client rebuilds the same Dictionary (lunch_wars.gd, `_net_send` / `_c_fast` / `_c_slow`):
- FAST, 4 Hz, unreliable, per recipient: clock, KOs, toys, your wallet line, your income feed, and per kid
  `[pid, hp %, nap s, n, n bytes]` where the bytes are the full 9 + items combat pack for you and only the level for
  everyone else. Only changed kid records go out; every 8th send (2 s) is a keyframe.
- SLOW, reliable, only when it changes: pots, pot buys, towers, plots (names, tiers, funding), lunch states.
  Cooldowns travel as the clock they're ready at, so they don't change every second.
Measured: `lunch_6v6` 2756 B (old Dictionary) -> 70 B average per update (361 B worst keyframe incl. the slow part);
`lunch_net --team-size=6` 28.7 -> 18.7 KB/s per player in all (the rest is the 10 Hz toy stream). Toys' status byte in
the toy stream carries HP % (thin bars).

## Phase 2 (not built)

- **Recall** to the clubhouse (hold a key 3 s, cancelled by a hit).
- **Buyback** ("MOM'S PICK-UP": pay $20 x level to wake up now).
- Active items (water balloon throw, roller-sneaker burst) on a fourth button.
- Spawn protection (2 s half damage after a nap) and KO bounties for high levels.
- Toy HP scaling over the match (+3%/min) if lanes stall too much with strong kids.
- Mouse-clickable "+" and shop rows when the cursor is free; a radial (not vertical) cooldown sweep.
- Labs: a time-to-first-wall number in `lunch_bots`.
