# Lunch Wars: the MOBA rework

**Status: built (phases A-E, round 2 on 2026-12-03: section 17b).** Replaces the tech-war layer described in DESIGN.md section 11 and builds on
combat phase 1 (docs/designs/lunch_wars_combat.md, built).

**Owner verdict, 2026-11-29:** the game felt "simple, confusing and boring". The lack of abilities and tools made it
stale. Match length and snowballing were not the problem. Direction: **a MOBA with a bit of economy.** The strategy is
controlling lanes and sending mobs, for a deeper game.

**The idea in one line:** pick a kid hero with 3 abilities and an ultimate, farm the automatic toy waves on the MAIN ROAD
and the BACK ALLEY, and spend one wallet on items (you get stronger) or sends (more income and bigger waves down the lane
you pick). Take a lane's 2 towers, then break the clubhouse walls, then steal their LUNCH and carry it to your
PICNIC BLANKET.

---

## 1. What changes at a glance

| Today (tech war) | MOBA rework | Why |
|---|---|---|
| Pick a toy box tree, upgrade a factory (tiers 1-4), re-tool | **Pick a hero.** Toy waves are automatic, the same for both teams | The fun is in your kid now. Factories were "stand and wait" |
| Factory SEND pad (3x your tier's toy, +$2/tick) | **TOY CHEST** at each lane mouth: 7 send buttons, the chest you press picks the lane | Keeps the economy layer the owner wants, and makes the lane choice something you can see in the world |
| Wallet 70% + team pot 30%, 7 pot buys | **One wallet per kid.** The team pot is gone | One wallet, one decision: items or sends |
| Built tower plots (dart, sprinkler) | **Fixed towers:** 2 per lane + 1 roof sprinkler per team | Lanes need structure: towers are the map's checkpoints |
| Whistle / recess bell super weapons | Cut. **Ultimates** and the **ICE CREAM TRUCK** objective take that role | Big moments now come from heroes and a fight over the middle |
| Batteries to pick up | Cut. Bounties go straight into the wallet with a coin pop | Less clutter on the ground and in the toy stream |
| Levels 1-5, Q signature + E belly flop, 9 items | **Levels 1-15, Q / E / R + F ultimate, 15 items with 2-step recipes, 6 actives on 1-6** | The "abilities and tools" the owner asked for |
| Pads everywhere | **No pads.** Every interaction is an aim-and-LEFT-CLICK button on an object (scripts/lobby/casino/buttons.gd) | Hard owner rule |
| Prompt lines | Info on chests, counters, lockers and HUD widgets; key chips; goals on the Tab card | Hard owner rule |

**Kept:** the map (lanes, sandbox, kiddie pool, hedges), clubhouse walls with physical repair, the lunch heist and the
blanket, the toy engine (UNITS, MULT, `_toys_tick`, the 10 Hz toy stream), naps, the packed FAST/SLOW state, the HUD
base (lunch_ui.gd), bot routing, group pushes and steals.

---

## 2. Match flow (20:00 cap, same as today)

| Clock | What happens |
|---|---|
| 0:00-0:45 | **HERO PICK** at the HERO LOCKERS in your yard. The SNACK SHACK is open; everyone starts with **$150** |
| 0:45 | Yard gates open. Lockers close; anyone who hasn't picked gets a random free hero |
| 1:00 | First automatic waves leave both TOY CHESTS on both lanes. They meet at the middle around 1:20 |
| every 30 s | A new wave per lane per team. Every 3rd wave adds a BRICK TANK (siege toy) |
| 0:00-3:00 | Towers are **FORTIFIED** (take 50% damage): no early tower dives |
| 2:00 | Jungle camps spawn (GARDEN GNOMES, WASP NESTS), respawning 60 / 120 s after they're cleared |
| ~4:15-6:00 | Most kids reach level 6 and get their ultimate (rank 2 at 11, rank 3 at 15) |
| 5:00 onward | Toys get +4% HP and damage per minute (late waves keep up with strong kids) |
| 8:00 | **ICE CREAM TRUCK** parks in the playground. It respawns 5:00 after it's beaten |
| 12:00 | BOSS sends unlock at the TOY CHESTS |
| 16:00 | **SUDDEN RECESS:** waves +2 toys, buildings take +50% damage |
| 16:00-18:00 | The leaders reach level 15 (everything maxed) |
| 20:00 | **Bell.** Tie-break: more clubhouse walls standing, then more towers standing, then more KOs, otherwise a draw |

Target pacing (for the bot labs): first tower falls at 6-9 min, first broken lane at 10-14, first steal attempt
at 12-17. A steal ends the match at once, as it does today.

---

## 3. The map (same yard, three changes)

- **Lanes:** MAIN ROAD (z 0, 12 m wide) and BACK ALLEY (z -16, 4.5 m), 60 m between the lane mouths (x ±30).
- **Towers per team:** OUTER on each lane at x ±16, INNER at the lane mouth x ±29, ROOF SPRINKLER on the clubhouse.
- **TOY CHESTS:** one per lane per team, just inside the yard at the lane mouth (road x ±33 z 0, alley x ±33 z -16).
  Waves walk out of the chest's lid. The chest is also the send console for its lane.
- **The jungle (new):** the two tree squares between the lanes (|x| 6-30, z -7 to -14) get hedge gaps (2 m wide)
  from both lanes and become **BACK YARDS**, one per team side. The playground pocket in the middle (kiddie pool) is
  neutral ground and where the ICE CREAM TRUCK parks.
- **Yard:** clubhouse + lunch pedestal, PICNIC BLANKET, NAP TENT (respawn), SNACK SHACK counter, HERO LOCKERS.
  The factory plots, TOY STORE, tower plots and team-pot pads are all removed. Your yard heals kids **8% max HP and
  energy per second** (the "fountain").

---

## 4. Economy: one wallet

### Income

| Source | Amount | Notes |
|---|---|---|
| Allowance | **$6 every 10 s** per kid | The same per kid at any team size (a hero is a hero). Bots get the same |
| Send income | +$1 to +$8 per 10 s, forever, per send | See the send table. Tracked per kid, as `bonus` is today |
| Toy bounty | $6-25 per toy (table below) | Split between allied kids within 12 m. **The kid who landed the killing blow gets +25% on top** |
| Jungle | $45 a gnome camp, $40 a wasp nest | Split between allied kids within 12 m, +25% for the killing blow |
| Kid KO | $60 + $6 x victim level ($150 at 15), +$20 per victim streak above 2 (up to +$100) | Killing blow gets it all. Assisters (hit the victim in the last 10 s, within 15 m) split another $40 |
| First KO of the match | +$50 | |
| Tower | $120 per kid on the team, +$50 for the killing blow | |
| Wall piece torn off | $30 per kid on the team | |
| ICE CREAM TRUCK | $60 per kid on the team | Plus the SUGAR RUSH buff |

**Last-hitting: a small bonus, no denies.** Everyone nearby shares a toy's full bounty, so a casual friend who just
stands in lane and slaps earns well. Players who time the killing blow get 25% more. With nobody within 12 m, the
bounty is lost, which rewards being in lane. Denies are cut: they punish casual players and are hard to read.

**Expected wallet** (3v3, an active laner): ~$100 a minute, ~$1,800 by 18:00. That is 3-4 finished items, or
fewer items plus a lot of sends. A full 6-slot build costs ~$1,700.

### Sends (TOY CHEST buttons)

Press a send on a chest: its toys join **the next wave out of that chest** (that lane), wearing the sender's colour
ribbon. Your allowance goes up for the rest of the match. A send pays itself back in about 6 minutes, so early sends
build an economy and late sends are pure pressure. **Sent toys pay the enemy 40% of their normal bounty** when they
die: sending into a lane the enemy farms well feeds them a little.

| Send | Toys (reused UNITS) | Cost | Income per 10 s | Unlocks | What it does |
|---|---|---|---|---|---|
| FLUFF PUPS | 4 Fluff Pup | $35 | +$1 | 0:45 | Cheap and fast, soaks tower shots |
| BRICK BUDDIES | 3 Brick Buddy | $70 | +$2 | 0:45 | Sturdy melee |
| PAPER PLANES | 4 Paper Plane | $70 | +$2 | 3:00 | Fly over the sandbox, towers pop them (x2) |
| GLUE GUNNERS | 2 Glue Gunner | $105 | +$3 | 5:00 | Ranged, slow kids they hit |
| HEALING TEDDY | 1 Healing Teddy + 2 Fluff Pup | $140 | +$4 | 7:00 | Heals the wave |
| MAGNET TANK | 1 Magnet Tank | $175 | +$5 | 9:00 | Tower diver, pulls toys |
| BOSS | the chest's boss this time (Brick Golem, Mega Teddy, Mecha-Dino, Origami Dragon in turn) | $400 | +$8 | 12:00 | One per chest every 90 s (team cooldown, LED shows it) |

- **Caps:** at most 24 sent toys alive per lane per team. A send past the cap queues for the next wave (the chest LED
  shows the queue). Overall supply stays under today's 80 + 20 per team.
- Each kid may send once every 3 s (button RATE also protects it).

### Automatic waves

| Toy | Per wave (3v3) | HP | Damage | Bounty | XP |
|---|---|---|---|---|---|
| WIND-UP ROBOT (melee) | 3, +1 per kid above 3 per team | 55 | 9 / 0.9 s | $8 | 14 |
| BRICK LOBBER (ranged) | 2, +1 per 2 kids above 3 per team | 70 | 9 / 2 s, 6 m | $9 | 12 |
| BRICK TANK (siege, x2 vs buildings) | every 3rd wave | 230 | 16 / 1.4 s | $25 | 30 |

At 6v6 a wave is 6 robots + 3 lobbers (+ tank). From 5:00 all lane toys gain +4% HP and damage per minute.

**Toy aggro (League-style, easy to read):** toys attack toys first, then towers and walls, then kids. A kid who hits
an enemy kid within 8 m of enemy toys draws those toys for 2 s. Toys deal x0.6 damage to kids. Toy vs toy keeps the
current MULT table.

---

## 5. Levels and XP

**Cap: 15, so every hero can max every skill** (owner, 2026-11-29: a 10 cap "limits upgrades too much").

- **Formula:** 1 skill point per level, from level 1. Points needed = 3 basics x 4 ranks + ultimate x 3 ranks
  = 12 + 3 = **15 = the cap**. No spare points, none missing: at 15 everything is maxed.
- **Signature lock (owner):** each hero's **SIGNATURE** basic (marked in the kits below) can't be learned before
  **level 3**. The signature is the hero's defining basic, not the ultimate.
- **Rank caps at level L:**

  | Ability | Max rank at level L | Level 1-2 | 3-4 | 5-6 | 7-8 | 9-10 | 11-14 | 15 |
  |---|---|---|---|---|---|---|---|---|
  | The 2 other basics | ceil(L / 2), max 4 | 1 | 2 | 3 | 4 | 4 | 4 | 4 |
  | Signature basic | ceil(L / 2) - 1, max 4 | 0 (locked) | 1 | 2 | 3 | 4 | 4 | 4 |
  | Ultimate | 1 at 6, 2 at 11, 3 at 15 | 0 | 0 | 1 | 1 | 1 | 2 | 3 |

- **It still fits exactly:** the caps' sum at level L is always >= L (1: 2, 2: 2, 3: 5, 6: 9, 9: 13, 15: 15), so
  there's never a point with nowhere to go, and at 15 the caps total exactly 15 = every ability maxed. Levels 1 and 2
  always put one point in each of the two other basics (the only legal places); the signature opens at 3. The HUD
  shows the locked signature with a small "3" lock chip until then.
- **No auto-spending.** Unspent points wait. The HUD reminds you (see section 12): a pulsing "+" on every ability
  you can rank, a "+1" chip on the portrait with the unspent count, and the level ring glows. Bots spend at once in
  their suggested order.

### XP per level

| Level | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| XP for this level | 90 | 125 | 145 | 170 | 190 | 215 | 235 | 260 | 285 | 305 | 330 | 350 | 375 | 395 |
| Total XP | 90 | 215 | 360 | 530 | 720 | 935 | 1170 | 1430 | 1715 | 2020 | 2350 | 2700 | 3075 | 3470 |

### XP sources

| Source | XP | Notes |
|---|---|---|
| Lane toys dying within 14 m | robot 14, lobber 12, tank 30 (~76 a wave) | Shared: each of n kids gets XP x (1 + 0.25 x (n - 1)) / n |
| Jungle | gnome camp 90, wasp nest 80 | Same sharing |
| Kid KO | 60 + 14 x victim level (270 at 15) | Shared by the killer and assisters |
| Pet KO (WOOF WES's BISCUIT) | 40 | To the killer |
| Tower | 100 to every teammate within 20 m | |
| ICE CREAM TRUCK | 150 to every kid on the team | |
| Passive | 30 a minute, everyone | Supports and defenders keep up |
| Catch-up | +20% on all XP while 2+ levels under the match's highest kid | Keeps a 6v6 lobby within reach |

Kills by your pets and summons count as yours (XP and bounty).

### Pace (3v3, from the first wave at 1:00)

| Kid | XP a minute (lane + camps + passive + KOs) | Level 6 | Level 15 |
|---|---|---|---|
| Solo laner (a leader) | ~217 (152 + 0 + 30 + ~35) | ~4:20 | **~17:00** |
| Jungler / roamer (a leader) | ~230 (40 + 130 + 30 + ~30) | ~4:10 | **~16:10** |
| Shared lane | ~160 (95 + 0 + 30 + ~35) | ~5:30 | ~13 by 18:00 (catch-up helps) |

So the leaders max out at 16-18 minutes, right before the bell, and most kids are 12-14 by then.

### What keys off level

| Thing | Formula | Level 1 | Level 15 |
|---|---|---|---|
| Nap (respawn) | 4 s + 1.4 s x level, +3.5 s a minute from 10:00, +3 s in SUDDEN RECESS; x(1 + 0.1 a kid a side above 3) (6v6 x1.3) | 5.4 s | ~50 s at 17:00 (3v3) |
| MOM'S PICK-UP (buyback) | $100 + $10 x level + net worth / 15, 3:00 cooldown (round 3: Dota-style) | $110 | ~$400 |
| KO bounty | $60 + $6 x victim level (+ streaks, section 4) | $66 | $150 |
| KO XP | 60 + 14 x victim level | 74 | 270 |
| Energy | 100 + 5 x (level - 1) | 100 | 170 |
| HP and attack | per hero, below | | |

Buyback: you're asleep and can't aim at a button, so it's the [B] key while napping (see controls). The tent's
alarm clock shows the price.

---

## 6. Heroes

Eight original kids from the neighbourhood. Each has a role, 3 basics (Q, E, R), an ultimate (F) and a basic attack
(RMB). Ranged heroes' RMB throws along the aim instead of slapping. Numbers are rank 1 / 2 / 3 / 4 for basics and
1 / 2 / 3 for ultimates. Each hero has one **(signature)** basic, learnable from level 3. **Both teams may pick the same hero** (owner: yes); within a team each hero once.

### Base stats

| Hero | Role | HP (+/lv) -> at 15 | Attack damage (+/lv) | Attack | Speed | Energy regen/s |
|---|---|---|---|---|---|---|
| BOX KEV | Tank | 340 (+20) -> 620 | 22 (+2) | melee 1.8 m, 0.9 s | 1.0 | 2.5 |
| BAND-AID BRI | Healer | 240 (+15) -> 450 | 18 (+1.5) | thrown cotton ball, 7 m, 1.1 s | 1.0 | 3.5 |
| SLINGSHOT SADIE | Damage (ranged) | 220 (+14) -> 416 | 22 (+2) | pebble, 8 m, 0.9 s | 1.0 | 2.5 |
| PJ PIP | Damage (melee) | 250 (+16) -> 474 | 25 (+2) | melee 1.8 m, 0.8 s | 1.08 | 2.5 |
| FIZZY FINN | Damage (area) | 230 (+14) -> 426 | 18 (+1.5) | melee 1.8 m, 1.0 s | 1.0 | 3.5 |
| BUILDER BEA | Pusher | 270 (+17) -> 508 | 22 (+1.5), x1.5 vs buildings | melee 1.8 m, 0.9 s | 1.0 | 3.0 |
| BUBBLES BO | Support (control) | 255 (+16) -> 479 | 18 (+1.5) | soap bubble, 7 m, 1.1 s | 1.0 | 3.5 |
| WOOF WES | Summoner (jungle / roamer) | 230 (+14) -> 426 | 16 (+1.5) | tennis ball, 7 m, 1.0 s | 1.0 | 3.0 |

Bots: x0.85 damage, x0.75 vs buildings (as today), same HP.

### Kits

**BOX KEV**, tank. A big kid in a cardboard-box suit. Gets in, holds people, soaks the tower.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | BOX BASH (signature) | Dash 6 m along your aim. The first enemy kid is knocked down 1 s and takes 50 / 80 / 110 / 140. Toys in the strip take x1.2 (reuses SHOULDER BASH) | 14 / 12.5 / 11 / 9.5 | 30 |
| E | NYAH NYAH! (round 5; was PACKING TAPE) | Taunt enemy kids within 3.5 m for 1 / 1.25 / 1.5 / 1.75 s (no abilities, 40% slower, they swing at KEV), enemy toys turn on him; shield 60 / 90 / 120 / 150 for 3 s | 16 / 14.5 / 13 / 11.5 | 35 |
| R | BELLY FLOP | 3 m slam: 40 / 70 / 100 / 130 to kids (x2 to toys), knockback, slow 30% for 1.5 s (reuses BELLY FLOP) | 10 / 9 / 8 / 7 | 25 |
| F | FORT TIME | A cardboard fort drops at the aimed spot (up to 8 m): 4 real physics panels in a 4 m ring for 3 / 4 / 5 s. Enemies inside are boxed in. Panels have 300 / 450 / 600 HP each and block throws and skillshots | 90 / 75 / 60 | 70 |

**BAND-AID BRI**, healer. A kid with a fanny pack of band-aids and stickers.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | GROUP HUG (signature) | Heal teammates and your toys within 4.5 m by 60 / 90 / 120 / 150 (reuses GROUP HUG) | 14 / 12.5 / 11 / 9.5 | 35 |
| E | STICKER SHIELD | The teammate nearest your crosshair (within 8 m; else you): shield 70 / 110 / 150 / 190 for 4 s, removes slows | 12 / 11 / 10 / 9 | 30 |
| R | JUICE SPLASH | Throw a juice box at a spot (up to 8 m), 3 m splash: teammates heal 40 / 60 / 80 / 100, enemies slowed 25% for 2 s | 10 / 9 / 8 / 7 | 30 |
| F | NOT NAP TIME | Teammates within 12 m heal 200 / 280 / 360 over 4 / 4.5 / 5 s. Nobody in it can be knocked out for the duration (they stay at 1 HP) | 120 / 105 / 90 | 80 |

**SLINGSHOT SADIE**, ranged damage. Weak early, deadly with items.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | PEA VOLLEY (signature) | 3 peas in a 6 m cone, 30 / 45 / 60 / 75 each | 9 / 8 / 7 / 6 | 25 |
| E | HOPSCOTCH | Hop 4 m the way you're moving; your next shot within 3 s does +40 / 60 / 80 / 100 | 12 / 10.5 / 9 / 7.5 | 20 |
| R | MARBLE SPILL | Marbles on a 3 m circle (up to 8 m away) for 3 s: enemies slip (less grip, slide) and take 15 / 25 / 35 / 45 per second | 16 / 14.5 / 13 / 11.5 | 35 |
| F | SUPER SLINGSHOT | Hold to wind up (up to 1.5 s), release: a 25 m line shot, 250 / 350 / 450 to the first kid, passes through toys, huge knockback | 70 / 60 / 50 | 60 |

**PJ PIP**, melee damage. A pyjama kid with a pillow, picks off lone kids.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | PILLOW SMACK (signature) | Your next slap within 4 s does +60 / 90 / 120 / 150 and knocks back | 8 / 7 / 6 / 5 | 20 |
| E | SNEAK | 3 s invisible to enemies further than 4 m (towers and bots ignore you), +20% speed. A slap out of it does +50% | 22 / 20 / 18 / 16 | 35 |
| R | TACKLE | Lunge at the enemy kid nearest the crosshair (up to 6 m): 50 / 75 / 100 / 125, stun 0.5 s | 14 / 12.5 / 11 / 9.5 | 30 |
| F | PILLOW FIGHT | Jump to an enemy kid (up to 10 m) and smack them 4 times over 1.2 s, 240 / 330 / 420 in all; they can't move meanwhile | 80 / 70 / 60 | 70 |

**FIZZY FINN**, area damage. The science-fair kid: soda, baking soda, static socks.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | SODA GEYSER (signature) | 4.5 m cone: 50 / 80 / 110 / 140, blasts kids and toys back, shorts robots 2 s (reuses SODA GEYSER) | 10 / 9 / 8 / 7 | 30 |
| E | FIZZ BOMB | Toss a bottle at a spot (up to 10 m); it pops after 1 s, 3 m: 70 / 110 / 150 / 190 | 12 / 11 / 10 / 9 | 35 |
| R | STATIC SOCKS | Zap the 3 nearest enemies within 5 m: 40 / 60 / 80 / 100, robots and Magnet Tanks stunned 2 s | 14 / 12.5 / 11 / 9.5 | 30 |
| F | VOLCANO PROJECT | A vinegar volcano at a spot (up to 10 m) erupts for 5 s: 3 m, 60 / 80 / 100 per second, throws enemies up | 100 / 90 / 80 | 80 |

**BUILDER BEA**, pusher. Glue, blocks and a brick buddy who walks down the lane.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | GLUE PUDDLE | Puddle 4 m ahead for 5 s: enemies crawl, 15 / 22 / 30 / 38 per second, fliers ignore it (reuses GLUE PUDDLE) | 15 / 13.5 / 12 / 10.5 | 30 |
| E | BLOCK TURRET (signature) | Build a block turret at a spot (up to 5 m): 300 HP, shoots enemies for 20 / 30 / 40 / 50 per second for 20 s, x2 vs buildings. 2 at most (3 at rank 4) | 18 / 16.5 / 15 / 13.5 | 35 |
| R | RALLY | Your toys within 8 m get +30 / 45 / 60 / 75% speed and damage for 5 s | 16 / 14.5 / 13 / 11.5 | 25 |
| F | BIG BLOCK BUDDY | A BRICK GOLEM (UNITS boss) on your team walks down the nearest lane for 40 / 50 / 60 s; 700 / 950 / 1200 HP | 100 / 90 / 80 | 70 |

**BUBBLES BO**, support (control). A bubble wand, soap foam and a very big bubble.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Q | BUBBLE TRAP (signature) | A slow bubble along your aim (12 m): the first enemy kid floats up, helpless, for 1.2 / 1.5 / 1.8 / 2.1 s | 16 / 14.5 / 13 / 11.5 | 35 |
| E | BUBBLE BOOST | The teammate nearest your crosshair (within 8 m; else you): +30 / 35 / 40 / 45% speed for 3 s, toys don't block them | 14 / 12.5 / 11 / 9.5 | 25 |
| R | SUDS | Foam a 4 m circle (up to 10 m away) for 3 s: enemies slide and take 25 / 40 / 55 / 70 in all; teammates in it are +15% faster | 15 / 13.5 / 12 / 10.5 | 30 |
| F | GIANT BUBBLE | Every enemy within 4 m of the aimed spot floats in one big bubble for 2.5 / 3 / 3.5 s and drifts with the wind | 110 / 100 / 90 | 80 |

**WOOF WES**, summoner (jungle / roamer). The kid with the family dog, a pocket full of treats and a whistle every
pet on the street knows. **The gap he fills:** none of the seven owns the jungle or fights through other units.
Wes clears camps with his pack, holds a lane alone, and his pets soak tower shots on a push.

The kit is about his pets: a **main pet** that's always with him, **summons** that come and go (he "raises" broken
toys back up), **pet buffs**, and the ultimate is the big pet moment.

| Key | Ability | Effect | Cooldown | Energy |
|---|---|---|---|---|
| Passive | BISCUIT | The family dog follows you from the start (stats below). BISCUIT gets 30% of your item HP and attack damage | - | - |
| Q | FETCH! | **Tap with an enemy near the crosshair** (12 m, 20° cone): BISCUIT charges it, 40 / 65 / 90 / 115 and a 0.6 s knockdown, then keeps attacking it for 5 s. **Tap at the ground:** BISCUIT runs there and guards the spot for 8 s (attacks anything within 5 m; scouts: enemies near it show on your team's minimap). **Double-tap:** HEEL (BISCUIT and your summons run back to you at +50% speed; free, no cooldown) | 10 / 9 / 8 / 7 | 20 |
| E | GOOD BOY! | A treat for BISCUIT and every summon within 8 m: heal 60 / 90 / 120 / 150 and +20 / 25 / 30 / 35% attack speed for 4 s. While BISCUIT is knocked out, E becomes the WHISTLE: his respawn timer drops by 8 s | 14 / 13 / 12 / 11 | 25 |
| R | GOOD AS NEW (signature) | Raise up to 2 / 3 / 4 / 5 broken toys (either team's) that broke within 8 m in the last 8 s: they get up taped and stitched on your side for 15 s, at 50% of their old HP and damage. No wreckage near: 2 ALLEY CATS answer the whistle instead (80 HP, 10 damage / 0.8 s, 15 s) | 20 / 18 / 16 / 14 | 40 |
| F | THE WHOLE STREET'S DOGS | For 12 / 15 / 18 s BISCUIT grows huge (BIG BISCUIT: x2 HP, +60% bite, his bites knock kids down 0.5 s, x2 size and mass: he shoves kids and toys around) and 2 / 3 / 4 neighbourhood dogs run in to join him (220 HP, 22 damage / 0.8 s; they push out the oldest raised toys if the 6-unit cap is full). They all pile on the enemy kid nearest the crosshair when cast | 110 / 95 / 80 | 80 |

**BISCUIT's stats** (scale with Wes's level, not a rank):

| | Level 1 | Per level | Level 15 |
|---|---|---|---|
| HP | 220 | +18 | 472 |
| Bite | 14 / 0.8 s | +1.5 | 35 |
| Speed | 1.15 x a kid | | |
| Respawn when knocked out | 20 s at your side | -1 s per 2 levels | 13 s (minus 8 s per WHISTLE) |
| Worth to the enemy | $25, 40 XP | | |

**How the pets work as units**

- **They're toys.** Pets and summons live in the mode's `toys` dict with Wes's team and `owner = Wes`, and a `pet`
  flag. They reuse `_toys_tick` movement, `_pick_target`, `_attack` and the toy-vs-toy MULT ("bonk", armour "soft").
  Towers and enemy toys treat them as toys (towers still prefer the lane wave first). They don't count toward the
  supply cap.
- **At most 6 units per Wes** (owner): BISCUIT + 5 summons. GOOD AS NEW at rank 4 fills the cap by itself; in the
  ultimate BIG BISCUIT + 2 / 3 / 4 dogs leave 3 / 2 / 1 slots for raised toys. A new summon past the cap replaces
  the oldest raised toy (dogs before toys, BISCUIT never). The ult dogs are a bit stronger (220 HP, 22 damage) so the
  ultimate stays the big moment with fewer bodies.
- **AI, in priority order:** (1) a FETCH! target or guard spot while it lasts; (2) the enemy that last hit Wes in the
  last 3 s; (3) whatever Wes hit last within 2 s; (4) the nearest enemy toy or camp monster within 6 m of Wes;
  (5) follow Wes, 2-4 m behind. Leash: further than 18 m from Wes, they drop everything and run back. Summons follow
  BISCUIT's target. Pets never enter the enemy clubhouse and never carry the lunch.
- **Controls:** all on Wes's normal keys, no new bindings. Q tap = sic 'em or guard, Q double-tap = heel; holding Q
  shows the target highlight or ground ring like any ability. The HUD has a BISCUIT card beside Wes's portrait
  (section 12).
- **Network:** they ride the 10 Hz toy stream (11 B each), so worst case one Wes adds 6 x 11 B
  = 66 B a tick (~0.66 KB/s per recipient; two WESes at 6v6: ~1.3 KB/s). In practice 1-4 units (~0.1-0.45 KB/s). BIG BISCUIT's size goes in the
  status byte. The pet card needs BISCUIT's HP % and respawn clock in Wes's own FAST record (+2 B).
- **Bots playing Wes:** jungle by default. FETCH! the target they fight, or a camp monster when clearing. HEEL when
  BISCUIT is under 25% HP or 15 m away in a losing fight. GOOD BOY! when BISCUIT is under 60% or in a fight, WHISTLE as
  soon as he's down. GOOD AS NEW right after a wave or camp breaks near them (2+ wreckage) or at the start of a
  fight. The ultimate in a fight with 2+ enemy kids, or with their wave at an enemy tower.

**Aiming (mouse captured, orbit camera):** every ability aims with the crosshair, like throws do today.

| Type | How it aims | Shown while the key is held |
|---|---|---|
| Line / dash | Along the aim (flattened) | A ground strip |
| Spot | The crosshair's ground point, clamped to range | A ground ring |
| Around you | No aim | A ring round you |
| Teammate | The teammate nearest the crosshair within range, else you | A highlight on that teammate |
| Enemy kid | The enemy kid nearest the crosshair within range and a 20° cone | A highlight on the target |

Tap = cast at once. Hold = show the indicator, release = cast. Sprint-jumping into a cast is fine; casting is blocked
while carrying the lunch or a wall piece.

**Bot learn orders** (bots only; people choose). Levels 1-2 go to the two other basics; from 3, each point goes to
the first ability in the max order that its rank cap allows; the ultimate whenever it can rank.

| Hero | Levels 1, 2 | Max order from 3 (signature first) |
|---|---|---|
| BOX KEV | R, E | Q, R, E |
| BAND-AID BRI | E, R | Q, E, R |
| SLINGSHOT SADIE | E, R | Q, E, R |
| PJ PIP | R, E | Q, R, E |
| FIZZY FINN | E, R | Q, E, R |
| BUILDER BEA | Q, R | E, Q, R |
| BUBBLES BO | E, R | Q, R, E |
| WOOF WES | Q, E | R, Q, E |

WES can't raise toys before level 3; BISCUIT still follows and fights from level 1, and FETCH! (his level-1 pick)
lets him command the dog from the start.

**Grabbing enemy kids stays, for everyone** (owner: yes, for now). LMB still grabs a kid and RMB throws them (they
wriggle free under today's grab rules). Throwing a kid under your tower is everyone's free "hook": physics chaos is
the SmuckoDome flavour. A throw does no damage but counts as hitting a kid, for tower and toy aggro.

### Hero looks

All eight kids are built from today's **Kenney Animated Characters rig** (scripts/looks.gd: one rig, a skin texture
each, plus BUILD scaling) with props attached to the hand / torso / head bones. They're scaled to about 0.8 height
so they read as kids next to the neighbours in other modes. **No new model packs** (owner): worn props, colours
and scale only. Props come from the repo's Kenney kits (food, suburban, furniture, holiday...) or simple primitives.

| Hero | Base skin (looks.gd) | Build | Props / extras |
|---|---|---|---|
| BOX KEV | a casual male skin | wide (1.15 x 0.85 x 1.15) | Cardboard box over the torso with arm holes, tape strips |
| BAND-AID BRI | a casual female skin | 0.8 | Fanny pack, nurse-cross cap, band-aid decal on a cheek |
| SLINGSHOT SADIE | the skater female skin | 0.8 | Slingshot in the right hand, pebble pouch, backwards cap |
| PJ PIP | a new pyjama recolour of a male skin | 0.78 | Pillow in hand, sleep mask on the forehead |
| FIZZY FINN | a new lab-coat recolour | 0.8 | Goggles, soda bottle (food/soda-can exists) |
| BUILDER BEA | an athlete female skin | 0.82 | Hard hat, tool belt, a toy block in hand |
| BUBBLES BO | a casual skin | 0.78 | Bubble wand, rain boots, a bubble FX round the wand |
| WOOF WES | a casual male skin | 0.8 | Whistle on a cord, treat bag, tennis ball in hand, a dog-ear hat |

**WES's pets are built from primitives**, the same way the toys are today (`_toy_parts` in lunch_wars.gd: a list
of boxes, spheres and cylinders on one physics body). The repo has no animal models (models/ holds food, furniture,
holiday, nature, platformer, suburban, car and the character rig), so:

| Pet | Parts | Motion (code, no rig) |
|---|---|---|
| BISCUIT (dog) | Box body 0.5 x 0.4 x 0.8, box head with a box snout and a black sphere nose, 2 flat box ears, 4 cylinder legs, a thin cylinder tail, a team-coloured collar band; golden brown | Body bob and leg swing from speed, tail wag (a sine on the tail's rotation), head dip on a bite |
| Neighbourhood dogs | BISCUIT's parts in other colours and sizes (dalmatian white with black spheres, a tiny brown one, a big grey one) | Same |
| BIG BISCUIT | BISCUIT at x2 scale | Same, slower bob |
| ALLEY CATS | Smaller box body, sphere head, 2 triangle-ish box ears, a long curved tail of 3 cylinders; grey / ginger / black | Bob, tail sway, a crouch before a pounce |
| Raised toys | The toy's own parts with a team-coloured tape band (already part of `_toy_parts`) and a tilt | Toy motion |

Later upgrade only: a free CC0 animal pack (a dog and a cat with animations) could replace the primitives without
changing the gameplay.

---


## 7. Items: the SNACK SHACK

6 slots. Buy at the counter in your yard only. Sell for half. **2-step recipes:** a finished item = 2 parts + a
recipe fee. Buying a finished item uses the parts you own and charges only what's missing (the counter's price LED
shows your price). Item actives go on the slot keys 1-6.

### Parts (6)

| Item | Cost | Stats |
|---|---|---|
| CANDY BAR | $50 | +8 slap damage |
| BIKE HELMET | $60 | +70 HP |
| JUICE BOX | $45 | +2.5 HP/s |
| SNEAKERS | $50 | +8% speed |
| ENERGY DRINK | $45 | +25 energy, +1 energy/s |
| STOPWATCH | $70 | -8% cooldowns |

### Finished (8)

| Item | Recipe | Total | Stats | Active (slot key) |
|---|---|---|---|---|
| FOAM BAT | Candy + Candy + $70 | $170 | +22 slap damage, +40% vs toys and buildings | - |
| POOL NOODLE | Candy + Sneakers + $60 | $160 | +12 damage, +0.8 m melee reach / +2 m throw range, +8% speed | - |
| SQUIRT GUN | Candy + Energy Drink + $75 | $170 | +12 damage, +1 energy/s | **SOAK:** 6 m cone, 60 damage, 30% slow 2 s. 20 s |
| GOALIE PADS | Helmet + Helmet + $90 | $210 | +180 HP, 12% less damage | **BRACE:** 50% less damage for 3 s. 40 s |
| ROLLER SKATES | Sneakers + Juice + $65 | $160 | +15% speed, +2.5 HP/s | **ZOOM:** dash 6 m along your aim. 25 s |
| WALKIE-TALKIE | Sneakers + Energy Drink + $60 | $155 | +8% speed, +25 energy | **"COMING!":** 3 s channel, then teleport next to your team's tower or toy nearest the crosshair. 60 s |
| FIRST-AID KIT | Juice + Energy Drink + $80 | $170 | +2.5 HP/s, +1.5 energy/s | **PATCH UP:** heal the teammate nearest the crosshair (8 m; else you) 150 over 5 s. 30 s |
| MAGNIFYING GLASS | Stopwatch + Candy + $90 | $210 | +20% ability damage, -10% cooldowns (stacks with the part's 8%: -18%) | - |

### Consumable (1)

| Item | Cost | Effect |
|---|---|---|
| BAND-AIDS | $25 for 3 (stack in one slot) | **Active:** heal 100 over 6 s; a hit from a kid stops it. 2 s |

15 items in all. Today's PIGGY BANK, LUCKY SOCKS and GLUE GLOVES are cut: sends are the economy investment, naps scale
with level, and slows belong to heroes. BIKE HELMET, JUICE BOX, ENERGY DRINK, FOAM BAT, POOL NOODLE and SQUIRT GUN
keep their names and icons.

**Bot builds** (round 3, `BOT_BUILDS` in lunch_items.gd): BAND-AIDS to lane with (refilled at 1 left until 3 finished
items), SNEAKERS next (boots), upgraded into the first item, then the role's core, ending with **six finished items**
(late BAND-AIDS and stray parts are sold to make room; the last item is bought outright when slots run short). Against
a fed enemy (4+ KOs over their naps, or 3+ levels above the bot) GOALIE PADS move up to the 3rd item (or replace the
last). Bots use every active: BAND-AIDS hurt out of a fight, BRACE hurt in one, SOAK at a kid, ZOOM to catch a kid or
to run home, PATCH UP on a hurt teammate.

| Hero | Role | Build (finished items, in order) |
|---|---|---|
| BOX KEV | tank | ROLLER SKATES, GOALIE PADS, WALKIE-TALKIE, FOAM BAT, FIRST-AID KIT, SQUIRT GUN |
| BAND-AID BRI | healer | WALKIE-TALKIE, FIRST-AID KIT, GOALIE PADS, MAGNIFYING GLASS, ROLLER SKATES, SQUIRT GUN |
| SLINGSHOT SADIE | ranged carry | ROLLER SKATES, POOL NOODLE, FOAM BAT, SQUIRT GUN, MAGNIFYING GLASS, GOALIE PADS |
| PJ PIP | melee assassin | ROLLER SKATES, FOAM BAT, MAGNIFYING GLASS, POOL NOODLE, SQUIRT GUN, GOALIE PADS |
| FIZZY FINN | area caster | WALKIE-TALKIE, MAGNIFYING GLASS, SQUIRT GUN, FIRST-AID KIT, GOALIE PADS, ROLLER SKATES |
| BUILDER BEA | pusher | ROLLER SKATES, FOAM BAT, WALKIE-TALKIE, GOALIE PADS, MAGNIFYING GLASS, FIRST-AID KIT |
| BUBBLES BO | support | WALKIE-TALKIE, FIRST-AID KIT, MAGNIFYING GLASS, GOALIE PADS, ROLLER SKATES, SQUIRT GUN |
| WOOF WES | summoner | ROLLER SKATES, GOALIE PADS (his HP feeds BISCUIT), MAGNIFYING GLASS, WALKIE-TALKIE, FIRST-AID KIT, FOAM BAT |

---|---|
| BOX KEV | GOALIE PADS, ROLLER SKATES, FOAM BAT, BAND-AIDS (refill under 2) |
| BAND-AID BRI | FIRST-AID KIT, WALKIE-TALKIE, GOALIE PADS |
| SLINGSHOT SADIE | POOL NOODLE, FOAM BAT, SQUIRT GUN, ROLLER SKATES |
| PJ PIP | FOAM BAT, ROLLER SKATES, MAGNIFYING GLASS |
| FIZZY FINN | MAGNIFYING GLASS, SQUIRT GUN, GOALIE PADS |
| BUILDER BEA | FOAM BAT, WALKIE-TALKIE, GOALIE PADS |
| BUBBLES BO | WALKIE-TALKIE, FIRST-AID KIT, MAGNIFYING GLASS |
| WOOF WES | ROLLER SKATES, GOALIE PADS (his HP feeds BISCUIT), MAGNIFYING GLASS |

---

## 8. Buildings

| Building | HP | Attack | Range | Notes |
|---|---|---|---|---|
| OUTER TOWER (dart) | 1400 | 50 to toys / 40 to kids, 1 shot a second | 9 m | Each shot in a row at the same kid +30% (up to +90%) |
| INNER TOWER (sprinkler) | 1800 | as outer + 2 m splash with knockback | 9 m | Can only be damaged once that lane's outer tower is down |
| ROOF SPRINKLER | 2400 | 2 targets at once, 45 each | 10 m | Damaged only once a lane is broken. Shoots any enemy kid in your yard |
| CLUBHOUSE WALL piece (x12) | 500 | - | - | Damaged only once a lane is broken |

- **Tower aggro, League-style:** a tower shoots toys first. It switches to a kid who hits (or throws) one of its team's
  kids within its range, and to any enemy kid when no enemy toys are in range.
- **Backdoor protection:** with no enemy toys within 10 m, a tower takes 75% less damage. Pushing needs your wave.
- **Broken lane:** when a lane's OUTER and INNER towers are both down, the lane is **broken**. The clubhouse walls and
  the roof sprinkler can now be damaged, and the attackers' waves on that lane bring a MEGA ROBOT each (round 4, section 17d; both lanes broken: MEGA WAVES).
  The chest LED and the minimap show it.
- **Damage to buildings:** slaps x0.6, abilities x0.5 (the BLDG multipliers in combat.gd), BRICK TANK and BEA x2.
  SUDDEN RECESS +50%.
- **Wall repair stays:** a torn-off piece is grabbable; carry it to a gap and it snaps back in at **50% HP**.
- **The lunch heist is unchanged:** only kids carry it, half speed, no sprint, no abilities, any slap drops it,
  enemy toys switch to the carrier. Defenders touching it send it home; left alone it goes home after 10 s (20 s late).
  New: an **alarm bell on the clubhouse** rings and flashes the moment the lunch is lifted.

---

## 9. The jungle: yes, small

**Decision: two camps per back yard, one neutral objective in the playground.** Reasons:
- 3v3 has 3 kids for 2 lanes. The jungle gives the third kid (and supports) a real job and a reason to roam.
- The playground pocket already sits between the lanes: it becomes the place teams fight over.
- Kept small for performance (camp toys reuse the toy engine and the toy stream) and for readability.

| Camp | Where | Monsters | Reward | Respawn |
|---|---|---|---|---|
| GARDEN GNOMES | each back yard, near the road hedge gap | 2 gnomes (120 HP, 10 damage) + 1 big gnome (300 HP, 18 damage) | $45, 90 XP | 60 s |
| WASP NEST | each back yard, near the alley hedge gap | 1 nest (400 HP, wasps 6 damage per second in 3 m) | $40, 80 XP + **LEMONADE** buff 90 s: +3 HP/s, +3 energy/s | 120 s |
| ICE CREAM TRUCK | the playground (pool pocket) | 3000 HP, a jingle slam every 4 s (3 m, 60) | $60 to every kid on the team + **SUGAR RUSH** 120 s: +15% damage, +10% speed (team, living kids) | first at 8:00, then 5:00 after it's beaten |

Camps don't move more than 6 m from home and reset (full HP) when nobody is near. The truck's ice cream jingle is the
diegetic "it's up" signal; its roof sign shows a countdown LED while it's away.

---

## 10. Every interaction is a button (no pads)

All use the casino's Buttons node (scripts/lobby/casino/buttons.gd): aim the crosshair, the button glows, the hover
label shows its name and "[LMB] ...", left click presses (E works too, as in the casino). One Buttons node per mode
(`lunch.btn`), the same on every peer. The server checks reach, line of sight, team and money in `button_enabled`.

| Object | Buttons | Live displays (no sentences) |
|---|---|---|
| HERO LOCKERS (8 per team, in the yard) | PICK on each locker; one RANDOM button (+$50 starting money) | The hero figure on top, 4 ability icons with key chips on the door, the role icon; a picked locker lights in the picker's colour and shows their name |
| SNACK SHACK counter | 15 item buttons on the counter and its menu board; RETURNS (then a slot key sells that slot) | Each button: icon, your price on an LED (green: affordable, red: not), a check when owned |
| TOY CHEST (per lane) | 7 send buttons | Price LED, "+$2" income chip, lock LED with the unlock clock, the next wave's countdown, queued sends as little ribbons, BROKEN light |
| NAP TENT alarm clock | (none, you're asleep: buyback is a key, see below) | Your nap countdown on the clock face |
| ICE CREAM TRUCK roof sign | - | Respawn countdown |

The HUD tooltip for a hovered button is a card with icon and stat chips ("+22 DMG", "+40% TOYS", "[1] SOAK 20s"),
never a sentence.

---

## 11. Controls

Rule: **nothing changes in other modes.** Lunch Wars reads two new input bits and keys that no other mode reads.

| Action | Keyboard + mouse | Controller | How |
|---|---|---|---|
| Move / camera / jump / sprint | WASD / mouse / Space / Shift | sticks / A / LB | Unchanged |
| Slap = basic attack (ranged heroes: throw) | RMB | RB | Unchanged action `slap` |
| Grab / throw a kid, carry the lunch or a wall piece, **press buttons** | LMB | RT | Unchanged action `grab` (buttons already take it) |
| Ability Q | Q | LT | Existing `rotate` (bit 64). Rotates instead when you carry something |
| Ability E | E | X | Existing `use` (bit 8). A hovered button takes it first |
| Ability R | R | B | **New action `ability`** (bit 512): keyboard R (also `reload`), pad B (also `crouch`). Paintball keeps reading `reload` / `crouch` |
| Ultimate F | F | Y | **New action `ultimate`** (bit 1024): pad Y (also `vote`, read only in the lobby) |
| Learn an ability (when a "+" shows) | Ctrl + Q / E / R / F | hold LB + the ability button | Ctrl is `crouch` (bit 256, paintball only). Only while you have a point; otherwise LB is just sprint |
| Items 1-6 | 1-6 | D-pad left / right picks a slot, R-stick click uses it | Raw keys read by lunch_ui.gd, exactly as ltw_hud.gd reads 1-9 (different mode, no clash). Sent as a reliable RPC with the aim |
| Recall home (hold 3 s; moving or a hit cancels) / buyback while napping | B | L-stick click | **New action `recall`** (bit 2048) |
| Scoreboard + goals | Tab (hold) | Back | Unchanged `scores` |

- Shared-file changes, kept minimal: 3 entries in controls.gd DEFAULTS/ORDER ("(Lunch Wars)" in their labels),
  3 bits in game.gd `_send_local_input`, and `ability` / `ultimate` / `recall` in press_track.gd BITS so taps survive
  packet loss. Old clients just never set those bits.
- Shift+Q / Shift+E from phase 1 go away (Shift is sprint; learning mid-fight while sprinting was a misfire).
- Intro card (scripts/intros.gd, Lunch's card only): key chips `[Q] [E] [R] [F] [1-6] [B]` with icons.

---

## 12. HUD (lunch_ui.gd as the base)

League/Dota layout in SmuckoDome's cartoon cards. Words only as names, numbers and key chips.

| Where | What |
|---|---|
| Bottom centre | Portrait with a level ring (XP fill) and the hero's role icon. **4 ability squares** Q E R F: icon, key chip, rank pips, radial cooldown sweep with seconds, energy cost, grey when short of energy, a pulsing "+" on each ability you can rank, and a "+1" chip on the portrait while points are unspent (no auto-spend). HP and energy bars with numbers. **6 item squares** with key chips 1-6, cooldown sweeps and stack counts. Wallet "$340" with "+$9 / 10s" |
| Bottom right | Minimap (today's, plus jungle camps as dots, the truck icon, broken-lane red bars), with the recall ring when channeling |
| Beside your portrait (WOOF WES) | BISCUIT's card: HP bar, an order icon (follow / fetch / guard / heel), the respawn sweep when he's down, a chip with the number of summons |
| Left | Teammates' portraits: HP bar, level, an ult-ready dot, a nap countdown over a napping portrait |
| Top centre | Clock; KOs per team; per lane a row of tower icons (5 per team: 2 + 2 + roof), crossed out when down; walls left per clubhouse; next wave countdown; the truck's timer |
| Top right | Kill feed as icons only: killer portrait, icon (slap, ability icon, tower), victim portrait |
| Over kids | Today's team bar with level badge, plus a shield segment (white) and status icons (stunned, bubbled, slowed, sneaking for teammates) |
| Over toys | Today's thin bars; sent toys wear the sender's colour ribbon |
| In the world | Damage numbers pop off hits (big and yellow for the killing blow); "+$8" coin pops on bounties |
| Tab (hold) | Scoreboard: hero portrait, name, level, K / D / A, the 6 item icons, net worth. Goals as 3 chips: "2 TOWERS" -> "1 WALL" -> "LUNCH" |
| Shop / chest tooltip | Card with icon, price and stat chips (see section 10) |

lunch_ui.gd keeps: `_build_bottom` (extended to 4 abilities and item keys), `_build_corner` (minimap), the kid/toy bars,
`refresh_stands` (now feeds the chest, counter and locker LEDs). It drops the station side panel, the pot card and the
shop list (the shop is the counter now).

---

## 13. Bots

Bots fill every empty slot (as today); a joining player takes over a bot's hero, level, items and wallet.

| Part | Rule |
|---|---|
| Pick | Fill the team's missing roles in order: tank, healer, ranged, summoner, area, pusher, support, melee. Then random |
| Lanes | 3v3: MAIN ROAD 1, BACK ALLEY 1, the 3rd jungles and rotates (WOOF WES if the team has him). 4-6 per team: road 2, alley 2, the rest jungle / roam. People get first choice: bots fill the lane with the fewest kids |
| Lane | Stand behind your own wave front, slap toys, aim killing blows at toys below one slap (70% of the time, so they're beatable). Stay out of enemy tower range unless your toys are there |
| Fight | When an enemy kid is within 7 m and (our kids nearby >= theirs, or the target is under 40% HP). Abilities by rule: damage at the target, stuns first, heals and shields on the most-hurt teammate, ultimates when 2+ enemies are in the area or a KO is sure. 0.4-1 s random delay per check (as today) |
| Retreat | Under 35% HP, or under an enemy tower without own toys, or outnumbered 2 to 1 |
| Recall | Under 25% HP with no enemy within 15 m, or the wallet covers the next item and the lane is quiet |
| Shop | The build list in section 7 (six finished items; sells BAND-AIDS and stray parts for room). Item actives by rule |
| Send | After buying, when the wallet still has $100+ and the clock is under 14:00: the best unlocked send it can afford on the lane where its team's front is furthest forward. After 14:00 only BOSS sends |
| Jungle | The jungle bot clears its own camps between waves; any bot takes a camp it passes when the lane is empty |
| Truck | From 8:00 a team with 2+ more kids alive than the enemy goes for the truck together |
| Push / steal | Team strength = levels ($120 each) + items + half the wallet. A push starts after a won fight (the kids up of ours 1.5x theirs), or (not when behind, and with 90% of our strength up) on the timer / a big wave; it backs off under 60%. Won fights and a team 20% ahead take everyone (6v6's guard too), no repairs or sends meanwhile. The thief goes in when more of us are at their clubhouse than they can bring to the carry (kids up or awake within 15 s), or 2+ of us and their team mostly napping. Escorts body-block behind the carrier and hit its chasers first; the carrier goes home down the lane with fewer of their towers. Their ROOF SPRINKLER is hit with our wave on it, to finish it, or while they nap |
| Defend | Two bots go home when enemy toys reach the inner tower and fewer than 2 kids defend; one always returns a dropped lunch. A team under 80% of the other's strength farms on its half and pushes only after a won fight. Napping bots buy back (MOM'S PICK-UP) only to save the lunch / clubhouse or to join a won push |

---

## 14. Network (keep the packed state)

The FAST (4 Hz, unreliable, per recipient, keyframe every 2 s) and SLOW (reliable, on change) byte channels stay.
Changes:

| Data | Channel | Size |
|---|---|---|
| Per kid: hero id, items (6 bytes), K / D / A | SLOW | ~10 B per kid, on change |
| Towers (HP byte each), broken lanes, walls, truck state + clock, camps alive bits | SLOW | ~16 B |
| Chest queues, send unlocks (from the clock, no bytes) | SLOW | ~4 B |
| Per kid: HP %, nap, level, status bits (shield, stun, bubble, slow, sneak, ult-ready) | FAST | today's record + 2 B |
| You only: energy, 4 ability ready-clocks, ranks, points, 6 item ready-clocks, wallet, income | FAST | ~30 B (clocks only change when used) |
| Casts | Reliable RPC per cast: hero, ability, from, direction or spot | ~20 B per cast |

- Projectiles (pebbles, peas, bubbles, bottles) are simulated on clients from the cast event (straight lines and arcs),
  hits are decided by the server and come back as damage numbers.
- FORT TIME panels and BLOCK TURRETs are real props in the normal entity snapshot (short-lived, capped).
- Camp monsters and the truck go in the 10 Hz toy stream with a neutral team value.
- WOOF WES's pets and summons are toys too (up to 6 per WES, ~0.66 KB/s per recipient at worst, see section 6).
- SNEAK: the server keeps sending the kid; clients hide enemy sneakers beyond 4 m. Friends game, so cheating isn't a
  concern; it saves touching net.gd.
- Budget: `lunch_net --team-size=6` should stay under ~22 KB/s per player (18.7 today).

---

## 15. Labs that prove it works (all new scenarios in lab.sh; none run yet)

| Lab | Proves |
|---|---|
| `lunch_pick` (rewritten) | A locker PICK button press from a human path picks the hero; a hero a teammate took refuses, one the enemy took doesn't; auto-pick at 0:45 |
| `lunch_kits` | Each hero casts every ability on a dummy kid and toys: damage, cooldowns, energy, ranks (4 / 4 / 4 / 3), ultimate at 6 / 11 / 15 match the tables; WES's pets: FETCH!, guard, heel, the 6-unit cap, BISCUIT's respawn |
| `lunch_items` | Buy parts, buy a finished item (fee only), sell for half, each active works and its cooldown runs, slots cap at 6 |
| `lunch_sends` | Chest button sends join the next wave on that lane, income rises, unlock times and the 24-toy cap hold |
| `lunch_towers` | Aggro rules (toys first, switches on a kid-hit), backdoor 75%, fortify before 3:00, inner and walls locked until the order is met |
| `lunch_lane` | One bot per side farms 3:00: wallet $250-400 and level 4-6 by 4:00 (pace check) |
| `lunch_jungle` | Camps spawn at 2:00, pay, respawn; the truck at 8:00 pays and buffs; camps reset when left |
| `lunch_heist` (kept) | Steal and carry wins; the alarm rings |
| `lunch_bots` / `lunch_6v6` | Whole bot matches: prints first tower, first broken lane, first steal, levels at 6 / 12 / 18 min (pass: the leader reaches 15 between 15:30 and 18:30), gold per kid, sends bought. Pass: 3 of 3 decided before the bell, first tower between 5 and 10 min |
| `lunch_net` (kept) | Bytes per player at 6v6 under budget |
| `lunch_controls` | The new bits (ability, ultimate, recall) arrive through press counters; other modes ignore them |
| `lunch_nopads` | No `_on(` pad checks remain in lunch_wars.gd; every station has a button |

---

## 16. Build plan

Each phase ends playable and with its labs passing.

| Phase | Builds | Reuses | Replaces / removes |
|---|---|---|---|
| **A: playable MOBA skeleton** | Automatic waves from 2 chests per team; fixed towers (outer, inner, roof) with the new aggro and locks; one wallet, bounties, last-hit bonus; HERO LOCKERS with 4 heroes (KEV, BRI, FINN, BEA) using their existing Q (bash, hug, geyser, glue) + belly flop; levels 1-15, learn with Ctrl+key and the "+" reminder; the SNACK SHACK counter (today's 9 items moved onto buttons); 3 sends (PUPS, BRICKS, PLANES) on chest buttons | UNITS, MULT, `_toys_tick`, `_spawn_toy`, toy stream, walls, heist, naps, buttons.gd, combat.gd XP and ranks, lunch_ui bottom bar and minimap, bot routing | Factories, tiers, TOY STORE, re-tool, tower plots, team pot and all pot pads, batteries, super weapons, every pad |
| **B: full kits and items** | The new `ability` / `ultimate` / `recall` actions; R and F for the 4 heroes; the 15 items with recipes and actives on 1-6; the 4-ability HUD and item keys; recall and buyback | combat.gd cast code, puddles, `hit_buildings` | The 9 phase-1 items, Shift+key learning |
| **C: the rest of the roster and the map** | SADIE, PIP, BO, WES (pets as toys with the `pet` flag, primitive-built dog and cat); back-yard hedge gaps, GNOMES, WASP NEST, ICE CREAM TRUCK; all 7 sends; SUDDEN RECESS numbers; toy scaling per minute | Toy engine for camps (neutral team) | |
| **D: bots and balance** | The bot brain in section 13; balance passes from `lunch_bots` / `lunch_6v6` numbers; network budget | `_bot_route`, `_push_tick`, `_steal_goal` | Old bot plan for factories and pads |
| **E: polish** | Damage numbers, coin pops, icon kill feed, Tab scoreboard, hero models and looks (cardboard suit, pyjamas, fanny pack...), cast sounds, the truck jingle and the alarm | lunch_ui.gd bars, Audio events | |

Code shape: lunch_wars.gd is 4,081 lines. Split while building: `lunch_heroes.gd` (kit data and casts, grown from
lunch_combat.gd), `lunch_items.gd` (shop data, recipes, actives), `lunch_bots.gd` (bot brain), with lunch_wars.gd
keeping the map, waves, buildings, heist and net. DESIGN.md section 11 is rewritten when phase A lands.

---

## 17. Decisions made (and why)

- **Level cap 15** = 3 basics x 4 ranks + ultimate x 3 ranks (6 / 11 / 15): every hero can max every skill, the
  leaders get there at 16-18 minutes. No auto-spending; the HUD reminds you. Each hero's signature basic unlocks
  at level 3 (owner), so levels 1-2 go to the other two basics. Phase A's 4 heroes therefore need their E and R
  (not just Q + belly flop) before the lock is switched on.
- **Small last-hit bonus (+25%), no denies:** rewards skill without starving casual friends.
- **A jungle, kept small** (2 camps a side + the truck): gives the 3rd kid in 3v3 a job and the middle a fight.
- **Sends at the lane's TOY CHEST:** the lane choice is where you walk, and going home to send or shop is the
  trade-off (recall makes it quick). Sent toys pay the enemy 40% bounty (owner: OK). Shopping is home only (owner).
- **Cut:** factories, tiers, trees as a pick, re-tooling, the team pot and its 7 buys, super weapons, batteries.
  The trees live on as the send list, the boss rotation and four heroes' moves.
- **Kept:** walls with physical repair, the lunch heist, grabbing and throwing kids for everyone (owner: yes, for
  now), the map, the 20:00 cap with walls > towers > KOs (owner: yes).
- **Same allowance per kid at any team size**, waves grow with team size.
- **8 heroes**, the 8th a summoner kid (WOOF WES and his dog BISCUIT). Both teams may pick the same hero (owner: yes).
  Phase A ships 4 of them.
- **Looks:** today's character rig + props for every kid; WES's pets built from primitives like the toys. No new
  model packs.

---

## 17b. Round 2 (2026-12-03, overnight): fixes, ending games, missing pieces

**Why full bot matches never ended (every one ran to the bell with ~3 towers a side):**
- Bots attacking the ROOF SPRINKLER walked back and forth between two corners of the clubhouse (the detour picked "the
  nearer corner" every think), stuck at its side under fire. Fixed in `_detour`.
- The whole yard was the fountain (8% a second), so defenders at their clubhouse out-healed any siege. The fountain is now
  the NAP TENT corner (9.5 m: the tent and the SNACK SHACK), not the clubhouse.
- The carrier walked at 35% (x0.5 on top of the x0.7 for holding anything): an 84 m carry took 40 s+. Now x0.8 (56%,
  the "half speed" the doc meant), x1.0 in SUDDEN RECESS.
- Thieves went in whenever a gap was open, at any HP, into full defenses. Now only in a steal window (half of them
  napping, nobody home, or 2 more of us at their clubhouse) and above 55% HP; everyone within 35 m escorts the carrier.
- Defenders: up to 5 bots stood at one wall slab that fell inside the clubhouse. Now one repairer at a time (two at
  5v5+), through the gap if it's inside, giving up after 15 s (fetch) / 20 s (carry).
- Pushes: also after a won fight and with a big wave past the middle (not only on a timer); a lost fight ends the push;
  winning in their yard keeps it going. The roof is hit only with our wave soaking it (or to finish it).
- Late deaths cost more: nap +2 s a minute from 10:00 (Dota / League style), so a won late fight is a steal window.
- 6v6: tower HP +20% a kid above 3 (+60%) and shared XP / (1 + 0.1 a kid above 3), so 6v6 paces like 3v3.
- Rich bots (> $800) walk to a chest and send, any send, late too.

- Wall repairs are contested: no taping a gap back with an enemy kid within 6 m (one 6v6 match tore 48 slabs off).

**Where it stands (full `LW_FULL` bot matches, random heroes):** 3v3 with all of the above: 2 of 3 ended in a steal
(14:07, 14:55); first tower 3:45-6:20, first broken lane 6:00-9:00, leaders level 15 at 14-17 min. 6v6: 0 of 3 since
the contested-repair change (1 of 1 before it, 14:40): 12-18 steal tries a match, carriers die to six defenders.
The losing team keeps diving for steals and feeding; the winning team often wins fights at home and doesn't convert.
Next: a "group and go" steal after a won fight *near their clubhouse* (not at home), bigger 6v6 naps or one less
defender respawn, then hero balance (12 random-hero matches are too few: 4 decided).

**Built:** the Tab scoreboard (per team KOs / towers / walls, per kid hero, name, level, K / D / A, items, net worth; Tab
shows the rules card during the pick, the pause menu always), ability cast sounds (CAST_SFX, Kenney sets in audio/),
sent-toy ribbons in the sender's colour, minimap vision (enemies only near your kids, toys, towers, yard and WES's pets,
which scout 15 m), the controller layout (section 11 of DESIGN.md; one 2-line core hook in game.gd), the real wave
counter, the key-hint line hidden under the MOBA HUD, `lunch_endgame` (by hand) and the steal assertion for `LW_FULL`
runs, which also print the sides and builds.

## 17c. Round 3 (2026-12-03): endings, bot builds, pad selling, balance

**Endings (bots, `_push_tick` / `_bot_push_plan` / `_steal_window`):**
- Team strength = levels ($120 each) + item value + half the wallet (`_kid_power`). `_rating` (whole teams) and `_edge`
  (only kids up now or awake within N s) drive the bots: a won fight = what's up of ours 1.5x theirs, and that push takes
  the whole team (6v6's home guard too), with no repairs or sends meanwhile. Timer / wave pushes need 90% of our strength
  up; a team under 80% of the other's farms its half and defends; a push backs off under 60%.
- With a gap open and no steal window the push fights the defenders (over 75%) or backs off (it used to stand round the
  clubhouse for minutes, 3/3 up on both sides).
- Steal window: more of us at their clubhouse than they can bring to the carry (their kids up or awake within 20 s:
  **one slap drops the lunch**, so carries with their team up always died), or 2+ of us with their team mostly napping;
  and our wave on their ROOF SPRINKLER (it shoots toys first), or the roof down, or them napping. Bots steal from 10:00
  (at 7:00 6v6 matches ended at 8-10 min). A thief whose window shuts on the way, or under 35% HP, drops the role.
- Carries: the carrier goes home down the lane with fewer of their towers (it always took the road and died under its
  outer tower); escorts body-block behind it and hit the kid chasing it (within 14 m) before toys. Carrier speed x0.9
  (63%; at 56% bot carriers died 15 m short of the blanket).
- 6v6 / late: naps +3.5 s a minute from 10:00 (was 2) and x1.1 a kid a side above 3 (6v6 x1.3); buyback $100 + $10 x
  level + net worth / 15 (was $50 + $10 x level); napping bots buy back only to save the lunch / clubhouse or join a won
  push. Hurt bots keep pushing (down to 15%) while the other team is mostly napping.
- `LW_DEBUG` prints PUSH (start / end with strength), END (every 5 s from 10:00: window, kids near, jobs), STEAL, CARRY
  (every 2 s: spot, HP, chasers, escorts) and RETURN lines.

**Results (full `LW_FULL` bot matches, random heroes, final code):** 3v3: 3 of 6 ended in a steal (12:35, 17:49, 18:25);
6v6: 2 of 4 (10:58, 18:55), and 4 of 4 one change earlier (8:15, 9:53, 14:17, 18:57; steals then allowed from 7:00).
Round 2's 3v3 baseline in this session: to the bell with 17 steal tries. Not yet the ≥4/5 and ≥3/5 targets: the bells now
come from a team that's ahead on walls but never gets a 20 s window (a 3v3 needs 2 of 3 napping long).

**Bot builds:** section 7 (six finished items per role, boots first, PADS vs a fed enemy, actives used); proved by
`lunch_pot` (`bot_builds`: every hero's bot ends with its six finished items, SNEAKERS among its first two buys, PADS
in the first three vs a fed enemy).

**Controller:** shop open, D-pad down from the last shop row moves onto your item slots, R3 sells (`pad_sell` in
`lunch_pot`). Pad Y is taken in `_input` by lunch_ui.gd: the pre-game and the first Y of an end-match vote go to the vote,
otherwise Y is the ultimate and never reaches the HUD (`pad_y`). Outside the shop D-pad right steps the item slot
(wrapping), D-pad left stays push-to-talk.

**Balance (25 random-hero 3v3 bot matches, winner = steal or the bell tie-break):** PIP 70% (17 of 24), WES 63%, SADIE
52%, FINN 50%, BEA 42%, BRI 41%, BO 33% (12 games), KEV 29% (5 of 17). Changed: KEV 340 HP (was 320) and +2 damage a
level (was 1.5); PIP 25 damage (was 26) and PILLOW FIGHT 240 / 330 / 420 (was 260 / 360 / 460). WES and BO left alone
(WES close to the line, BO too few games).

**Next:** done in round 4 (section 17d).

## 17d. Round 4 (2026-12-03): closing games, COMING! for bots, pings

**Closing out a game without a two-kill window** (Dota / League: taking buildings raises the pressure):
- **MEGA ROBOT** (League's super minion): each wave on a lane whose two enemy towers are down brings one (700 HP,
  30 damage, x2 vs buildings; crown and red beacon). Its rally makes the lane toys within 6 m hit 25% harder. It
  replaces round 2's "+1 BRICK TANK on a broken lane".
- **MEGA WAVES** (Dota's mega creeps): both enemy lanes broken, every robot and lobber of ours gets +50% HP and damage
  (a second, lighter team band).
- **SUGAR RUSH waves** (League's Hand of Baron): for 120 s after the ICE CREAM TRUCK the team's waves leave the chests
  SUGARED (an ice cream cone hat): +40% damage, 35% less damage taken, +20% speed. Simplified from Baron's "near a
  buffed champion" so it's readable: the hat is on the toys that have it. Bots take the truck 1 up after a won fight
  (was 2 up: a 3v1).
- **Toys guard their carrier** (the mirror of "enemy toys switch to the carrier", League's call for help ahead of the
  hit): our toys within 12 m of our lunch carrier go for enemy kids within 6 m of it.
- **The lunch gets lighter as the clubhouse falls** (barracks / inhibitors: each building taken makes the end easier):
  carrier speed x0.9 (63%) with 12 walls up, rising with each wall piece torn off to the kid's full speed with all 12
  gone (SUDDEN RECESS keeps at least 70%). Repairs make it heavy again. Why: round 4's first batch (MEGA ROBOT, MEGA
  WAVES, SUGAR RUSH, toy guard) still had bells with 0-1 walls left on the losing side and carries that died 15 m from
  the blanket to one chaser: at 63% a lone defender always caught the thief.
- Bots: a big wave of ours at their clubhouse (MEGA ROBOT 3, SUGARED toy 1.5, others 1; 6+) counts as one more of us
  for the steal window.

**Results (full `LW_FULL` 3v3 bot matches, random heroes):**

| Code | Ended in a steal |
|---|---|
| Round 3 (baseline) | 3 of 6 |
| + MEGA ROBOT, MEGA WAVES, SUGAR RUSH waves, toy guard | 3 of 6 |
| + the lighter lunch | 3 of 9 (carries got 27 m+ further; thieves grabbed with all 3 defenders up, and teams up 3/1 pushed the other lane's towers) |
| + two bot fixes (no wave bonus to the window while their whole team is up; a won fight with their walls open goes straight for the clubhouse): **final code** | **12 of 21** (10:41-19:56) |

Still short of the 4-of-5 target. The 9 bells: 3 where the team ahead on walls never tried (10/3, 11/0 and 0/5 walls:
never 2 of us at their clubhouse with one of theirs napping), 4 where the team ahead tried 4-10 times and every carry
died, 1 even (3/3) and 1 where only the team behind tried. Next candidates: drop the roof-sprinkler condition from the
steal window once their clubhouse is fully open (0-1 walls), and make the team that's ahead go to their clubhouse after
any won fight, not only when the push has already reached it. Bots beat the truck in 20 of 21 matches (1-2 a match) and used COMING! 7-23 times per team.

**Bots use WALKIE-TALKIE (COMING!)** like a Dota TP scroll: when its job (lane front after shopping, a push, the truck,
defending the clubhouse) is 45 m+ away, nothing hostile within 12 m and HP 60%+, a bot channels to the tower or toy of
ours nearest that job (within 18 m of it) if that saves 25 m+. A bot far from a clubhouse under attack (a kid, or 3+
toys, with fewer than 2 of us home) now takes the defend job when COMING! is ready, so it jumps home. Lab
`lunch_walkie`.

**Pings** (the fidelity gap picked this round): League's smart ping / Dota's alt-click. Nothing in the game let people
talk to their bot teammates, and pings are how MOBA teams coordinate without words (no text lines, as the owner wants).
[G] or middle click (pad: LB + R-stick click) pings the ground under the crosshair (60 m at most) for your team: on an
enemy kid, toy or building = GO (red crossed swords), on your tower or clubhouse = DEFEND (blue shield), elsewhere =
HERE (yellow diamond). A beam, a ground ring and the icon for 4 s, seen through walls; a flashing ring on the minimap; a
click. 3 pings a kid every 6 s. The two nearest bots of the team answer a person's ping: they go there for 15 s (COMING!
when it's far), fight what's on it, and the first answers with an ON MY WAY ping (green arrow). Hurt, our lunch and our
clubhouse still come first. Bots never ping on their own. Lab `lunch_ping`. Screenshot flags: `--lunch-pings`,
`--lunch-mega`.

## 17e. Round 5 (2026-12-04): combat feel, kits and items, new toy models

Owner's playtest: "the core design and concept works ... the abilities/items could be better and the combat doesn't
feel fun/impactful (I want the combat to feel satisfying like league/dota) ... I don't like the models for the enemies".

**Audit (before):** a basic attack landed its damage on the same server tick as the press (no wind-up: nothing to read
or dodge), with a tiny "poof" and a white number only the attacker saw; the target didn't react beyond a small shove,
no hit sound but the swing whoosh, no crits, no last-hit cue (the +$ pop looked the same as a shared bounty), a KO was
a line in the kill feed, abilities had a sound and a flat disc; a client saw its own swing a round trip late.

**Combat feel (lunch_feel.gd, client presentation; the server sends hit events):**
- **Wind-up and release:** the press starts the swing (the body turns, the arm animation plays), the hit lands 0.12 s
  later for melee, 0.1 s for throws (shorter with attack speed). A stun or a float in the wind-up cancels it. Melee
  releases lunge you 2.6 m/s at the target. Lab metric `press_to_hit` = 0.15 s on the 60 Hz server (0.12 + a tick).
  On a client the swing animation starts on the press (local prediction), not a round trip later.
- **Hit events** (`hit_fx`): every hit a kid lands or takes goes to clients within 40 m, the dealer and the victim:
  kind, id, amount, flags (CRIT, ABILITY, KILL, BIG = 12% of max HP or more, TOWER). The client: a white flash on the
  target (orange on a crit), hit stop (the attacker's and target's animations freeze 70 ms, 110 on crits / kills, when
  you are one of them), a squash on toys, sparks and a pop, an impact sound (a grunt on kids, a clack on toys, heavy on
  crits / kills), numbers that punch in (white; orange "N!" crit; violet ability; gold killing blow; red "-N" on you), a
  red screen edge when you're hurt, and **screen shake only on big moments** (a big hit or tower shot on you, your
  crits, KOs you're in, your ultimates). Settings > Video > Screen effects Off turns the shake off, Reduced to 40%.
- **Last hits:** the kid who breaks a toy gets a bigger +$ pop and a coin sound (shared bounties stay small and silent).
- **KO callouts:** a banner under the score bar with both kids' faces and one or two words: FIRST BLOOD, DOUBLE KO /
  TRIPLE KO (the same kid within 10 s), SHUT DOWN (a kid on a 3+ streak), ON A ROLL (a 3 streak), else KO; a sting,
  and a shake for the two kids in it.
- **Casts:** a ring in the hero's colour bursts from the caster (two and bigger for ultimates, plus a shake for the
  caster), thrown shots leave a short trail. **Telegraphs:** SUPER SLINGSHOT shows everyone its 25 m line for 0.4 s
  before it flies (it fires from where SADIE stands then); FIZZ BOMB already had its warning ring.
- **Target feel:** a red ring under what your basic attack would hit now (same rule as the server: kids first, within
  reach, 50 degrees for melee, 18 for throws).

**Kits and items (what LoL / Dota kits have that ours lacked: a tank that controls a fight, crit carries, counter
items, a stasis active):**
- BOX KEV's E is now **NYAH NYAH!** (Axe's call / Rammus's taunt): enemy kids within 3.5 m are taunted 1 / 1.25 / 1.5 /
  1.75 s (no abilities, 40% slower, they swing at KEV whenever he's in reach), enemy toys turn on him, and he tapes
  himself (shield 60 / 90 / 120 / 150 for 3 s). Combo: BOX BASH in, NYAH NYAH!, BELLY FLOP. Counterplay: the 3.5 m ring.
- SLINGSHOT SADIE: passive **BIG ROCK**, every 5th basic shot crits (x1.75): a rhythm to play around and crit pops.
- BUBBLES BO (weakest in round 4, 31%): BUBBLE BOOST also clears slows and the boosted kid's next hit within 3 s floats
  its target 0.6 s (a catch for a teammate); SUDS 45 / 70 / 95 / 120 (was 25 / 40 / 55 / 70).
- Items (19 now): **LUCKY PENNY** (sneakers + sneakers + $75: 30% crit, +15% attack speed, +5% speed), **SOUR
  WARHEADS** (candy + juice + $60: +15 damage, kids you hit heal 50% less for 3 s: the counter to BRI, PATCH UP and
  the fountain), **TIME-OUT CARD** (helmet + stopwatch + $90: +100 HP, -10% cooldowns; TIME OUT: 1.5 s frozen and
  untouchable, 75 s), **SPIKY BACKPACK** (helmet + juice + $70: +150 HP, 25% of a basic attack's damage, from kids or
  toys, goes back). FOAM BAT also splashes 35% of a melee hit to toys within 1.8 m of the target (wave clear).
  Shop rows: parts + BAND-AIDS, then 6 + 6 finished items (`SHOP_ROWS`; the pad moves by row).
- Bots: KEV taunts with 2 kids within 3.1 m (or 1 when healthy / with toys), BO boosts itself before a hit, TIME OUT
  under 25% HP in a fight. Builds: KEV takes SPIKY BACKPACK, SADIE LUCKY PENNY, PIP SOUR WARHEADS, FINN TIME-OUT CARD.

**Toy models:** the lane wave and the animal sends are CC0 models (Quaternius, via poly.pizza; `models/lunch`, listed in
models/CREDITS.txt): Wind-up Robot (a tin robot), Brick Lobber (a walking launcher bot), Brick Tank and Magnet Tank (a
cartoon toy tank), MEGA ROBOT (a chunky mech), Fluff Pup / BISCUIT / Neighbour Dog (a blocky dog), Bouncy Bunny,
MECHA-DINO (a T-Rex), ORIGAMI DRAGON (a faceted low-poly dragon), Alley Cat. They're drawn 1.5x in the toy's collider
box (the box and physics don't change), stand on a team-coloured base (a team tint muddied their colours), and walk / idle by speed.
Crowns, cone hats and ribbons stay on top. No CC0 teddy, paper plane, gnome or ice cream truck fit, so those keep their
block looks (bricks are bricks). `--lunch-old-toys` shows the old blocks (screenshots).

**Balance check (15 full `LW_FULL` 3v3 bot matches, random heroes; round 4's 30 in brackets):** BO 55% (31%), KEV 50%
(55%), BEA 45% (50%), BRI 40% of 5 (44%), PIP 37% (47%), FINN 31% (55%), SADIE 70% (56%), WES 81% of 11 (57%); 8 of 15
ended in a steal (round 4: 12 of 21). BO's rework worked. Changed after it: BIG ROCK every 5th shot (was 4th: SADIE's K/D
went to 90/40) and FINN's bot build takes GOALIE PADS back over SQUIRT GUN (with TIME-OUT CARD in place of the PADS his
K/D was 70/127). WES not changed (nothing of his changed this round; 11 games). 15 matches are few: worth a longer run.

**Re-measured (2026-12-04, 27 `LW_FULL` 3v3 bot matches on the round-5 code):** SADIE 80% of 15 (K/D 122/74), BEA 65%
of 20, WES 63% of 19, PIP 52% of 25, FINN 39% of 23, BRI 38% of 18, KEV 36% of 19, BO 34% of 23; 21 of 27 ended in a
steal. Changed: SADIE 20 base damage (was 22), BO 270 HP (was 255). 15 more matches: SADIE 60%, BO 38%, WES 72% of 11
(63-81% in every batch so far), BRI 30% of 13. Changed: WES's FETCH! 35/57/79/101 (was 40/65/90/115), BRI 250 HP (was
240). 15 more: BEA 75% of 12, WES 61% of 13, SADIE 58%, BO 53%, PIP 53%, BRI 25% of 8, KEV 22% of 9, FINN 1 of 6.
SADIE and BO are fixed; WES is down a little; BRI is still the weakest bot (a healer the bots may just play badly),
and BEA's last batch is worth watching. Batches of 15 swing 15-20 points, so read single batches loosely.

Lab `lunch_feel` checks the wind-up, the lunge, hit events, BIG ROCK, the taunt, TIME OUT, SOUR, the backpack, BO's
float, FOAM BAT's splash, the callouts and the last-hit flag. Screenshot flags: `--lunch-fight` (an enemy wave and kid
held ahead, the host swinging and casting), `--lunch-lineup` (every model toy in two rows).

## 18. Open questions for the owner

None open. Answered on 2026-11-29: WES raises either team's broken toys; his pets are capped at 6; signatures unlock
at level 3; the hero names stay for now (the friends may rename them later).
