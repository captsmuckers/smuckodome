# Lunch Wars: combat rework (design only)

Session: lunch-wars playtest fixes, 2026-11-29. **Nothing here is built.** This is a proposal for the owner to
review before any code. It answers the playtest note: "combat needs a rework, players need combat abilities,
purchasable tools/weapons. Look at DOTA2/League of Legends for inspiration."

**The short version.** Every kid gets a **basic slap**, one **signature move** that comes from the toy box they
picked, and one **belly flop** everybody has. Kids earn **GRADES** (levels 1-5) from fighting in the lanes, and spend
their wallet at the **SNACK SHACK** behind the clubhouse on one **weapon** (changes your slap) and one **gadget**
(a button you press). Getting knocked out costs more time the higher your grade, and you can pay to come back early.
It stays a party game: three buttons, six shop items, no item trees, no last-hitting.

---

## 1. What we take from DOTA 2 / League (and what we don't)

| MOBA idea | Why it's fun there | Lunch Wars version | Left out |
|---|---|---|---|
| A hero = a few abilities on cooldowns | Every fight is about timing your big button | 1 basic + 1 signature + 1 shared move, cooldowns shown on the HUD | 4+ abilities, mana, ultimates you level separately |
| Heroes differ | You pick a role | Your signature move comes from your toy box tree (BLOCKS = bruiser, PLUSHIES = healer, SCIENCE = control, ARTS = trapper). Re-tooling your box swaps it. | A hero draft |
| XP and levels from the lane | Standing near fights pays; a lead snowballs | GRADES 1-5 from toy kills and KOs near you, shared with teammates in range | Last-hit/deny gold, XP from creeps you didn't fight near |
| Items bought with gold | Builds, power spikes | 2 slots: one weapon, one gadget; 6 items total; buy at the SNACK SHACK, sell back for half | Recipes, 6-slot inventories, consumable stacks |
| Respawn timers grow with level | Late deaths matter | Nap time = 5 s + 1.5 s per grade (max 12.5 s); 16:00 sudden recess adds 3 s | Buyback cooldowns, gold loss on death |
| Buyback | A comeback lever | "MOM'S PICK-UP": pay $20 x grade from your wallet to wake up now (once per nap) | |
| Towers punish diving | Map control | Already there (dart / sprinkler). Towers now prefer kids who hit a kid in range in the last 2 s (League's tower aggro rule) | |

**The one rule that keeps it a party game:** a new player who only ever slaps should still be useful. Abilities and
items make you better at things you already do (fight toys, protect the lunch carrier, steal), not a different game.

## 2. Buttons

From CLAUDE.md "Controls": the client sends `b` bits 1 jump, 2 grab, 4 slap/throw, 8 use, 16 sprint, 32 brake (LT on a
controller, nothing on the keyboard), 64 rotate (Q / LT, only meaningful while carrying something).

| Button | Keyboard / pad | What it does in Lunch Wars |
|---|---|---|
| Slap (4) | RMB / RB | **Basic attack**, as today. Your weapon item changes it. |
| Rotate (64) | Q / LT | **Signature move** (when you're not carrying anything; while carrying, Q still turns the thing). |
| Jump (1) then Slap in the air | Space, RMB | **Belly flop**: everyone has it. A short ground slam that knocks back toys and kids around you. |
| Use (8) | E / X | On a pad: the pad, as today. **Anywhere else: your gadget.** |
| Sprint (16) | Shift / LB | Sprint, as today (the lunch carrier still can't). |

No new bindings. The HUD shows the three cooldowns as round icons next to the HP bar, with the key caps from
`hud.key_of` (the same style as the Team LTW build bar).

## 3. Abilities

### Basic slap (all kids)
As today: 14 damage (bots 8), uses the `slap` row of the damage table. Grade adds +10% per grade above 1.

### Belly flop (all kids): jump + slap in the air, 9 s cooldown
You drop onto the ground: toys within 2.5 m take 20 damage and get knocked back; enemy kids within 2.5 m take 10 and
stumble for 0.4 s. The answer to "a swarm of Fluff Pups is chewing on me". It's also the safe way to break up a
lunch carry (the carrier drops it like any slap).

### Signature moves (from your toy box): Q, 14-20 s cooldown

| Tree | Move | What it does | Cooldown | Counter-play |
|---|---|---|---|---|
| BLOCKS | **SHOULDER BASH** | Dash 5 m forward; the first enemy kid hit is knocked down 1 s, toys hit take 30 (x1.4 vs hard). | 14 s | Sidestep; bashing into a sprinkler gets you soaked. |
| PLUSHIES | **GROUP HUG** | For 3 s, teammates (kids and toys) within 4 m heal 8 HP/s. You can't slap during it. | 18 s | Burst them first; the whistle still freezes the toys. |
| SCIENCE KIT | **SODA GEYSER** | Shake and pop a bottle: a 4 m cone shoves everything away (kids, toys, a dropped lunch box) and shorts electric toys for 2 s. | 16 s | It's a cone: flank them. |
| ARTS & CRAFTS | **GLUE PUDDLE** | Throw a glue puddle up to 8 m away (along your aim). For 5 s, enemies in it move at 45% speed (the same glue the Glue Gunner uses). | 20 s | Go round; fliers ignore it. |

At **GRADE 3** your signature move gets its upgrade: Bash goes 7 m, Hug also cleanses glue, Geyser cone 5 m, Puddle
lasts 7 s. That's the only "skill point": automatic, no menu.

## 4. GRADES (kid levels)

- You earn **XP** when an enemy toy breaks within 8 m of you (5 XP per tier, 20 for a boss), when an enemy kid you hit in
  the last 5 s gets knocked out (40 XP), and 30 XP for every wall your team tears down while you're within 12 m of it.
  Kills near you are shared with every teammate in range, so the support who hugged gets XP too (DOTA's shared XP).
- Grades: 1 (start), 2 at 100 XP, 3 at 250, 4 at 450, 5 at 700. About one grade every 3 minutes for someone who stays in
  the lanes, so most kids end a 20-minute match at grade 4-5.
- Each grade: +15 max HP, +10% slap and ability damage. Shown as a "GRADE 3" sticker on your name tag and a gold star
  ring on the HP bar.
- **Catch-up:** a kid two or more grades below the team's best gets double XP. Knocking out a higher-grade kid pays
  +10 XP per grade of difference (League's bounty idea, small).

## 5. SNACK SHACK (the shop)

A counter with a striped awning between the clubhouse and the TOY STORE in each yard (about (49, 4) in yard
coordinates). Standing at it opens a panel listing the six items (same style as the Team LTW send panel). Each item is
a pad on the counter: stand + {use} buys, {use} again on your own item's pad sells it for half. You hold **one weapon
and one gadget**; buying another replaces it (refund half). Paid from your **wallet**, never the team pot.

### Weapons (change your basic slap)

| Item | Cost | Effect |
|---|---|---|
| **POOL NOODLE** | $60 | Slap reach 0.8 -> 1.5 m and it hits everything in an arc. Damage -10%. Great vs swarms. |
| **FOAM BAT** | $90 | +60% slap damage vs toys and buildings, and slaps knock toys back further. The wall breaker. |
| **SQUIRT GUN** | $120 | Your slap becomes a squirt: 7 m range, 9 damage, uses the `squirt` row (x1.8 vs electric). Holding slap keeps squirting (0.35 s per shot). |

### Gadgets (Use, off a pad)

| Item | Cost | Effect | Cooldown |
|---|---|---|---|
| **JUICE BOX** | $40 | Heal 50 HP over 2 s. | 25 s |
| **WATER BALLOON** | $70 | Throw along your aim (the existing throw arc): 2.5 m splash, 25 damage, soaks soft toys, makes a lunch carrier drop it. | 12 s |
| **ROLLER SNEAKERS** | $80 | Passive +15% run speed; press for a 2 s skate burst (+60%). The thief's item. The lunch is still heavy. | 15 s |

That's six items. Total for a full kit: $150-200, i.e. about the same as a tier 3 upgrade, so a player chooses
between "my factory" and "me" a few times a match. That's the main decision we want.

**Money check:** with PERSONAL 0.7 a human gets ~8.4/tick plus batteries; one $90 item is ~2 minutes of allowance.
SPLIT THE POT pays out in chunks of $50-150. Shopping won't starve upgrades.

## 6. Knock-outs, respawn, buyback

- Nap time: **5 s + 1.5 s x (grade - 1)**, +3 s in sudden recess. Grade 5 late = 14 s.
- Knock-out drops your battery (as today, $6 human / $12 bot) plus $3 per grade. A grade 5 kid is worth chasing.
- **MOM'S PICK-UP** (buyback): while napping, {use} pays $20 x grade from your wallet and you wake up now. Once per nap,
  not during the first 8 minutes.
- Spawn protection: 2 s after waking you take half damage (stops tent camping).

## 7. How bots use it

Bots are already player bodies with fake inputs, so abilities come down to pressing bits in `_bot()`:

- **Belly flop:** if 3+ enemy toys are within 2.5 m (or a lunch carrier is), jump then slap (bit 1, then bit 4 in the air).
- **Signature:** Bash when an enemy kid carrying our lunch is 2-5 m ahead; Hug when 2+ teammates or 4+ own toys under 70%
  HP are within 4 m; Geyser when 4+ enemies are in the cone; Puddle on the densest enemy toy group 4-8 m away, or in
  front of a thief. Bots wait an extra random 0-3 s before using a ready move (so they feel clumsy, as today).
- **Shopping:** a bot buys at most one thing per visit, in a fixed order per tree (BLOCKS: Foam Bat, Juice Box; PLUSHIES:
  Pool Noodle, Juice Box; SCIENCE: Squirt Gun, Water Balloon; ARTS: Pool Noodle, Water Balloon), and only when its
  wallet covers the item **and** its next factory tier stays affordable within ~1 minute. Bots never buy sneakers
  (they never steal) and never buy back.
- **Grades:** bots earn XP the same way; their per-grade HP bonus is half a human's (they stay weaker, as today).

## 8. Match length and balance

- **Lane fights end faster.** Belly flop + weapons mean kids clear small toys quicker, so lanes push less on their own. To
  keep the 15-20 minute arc, toy HP scales +3% per minute of match time (on top of TOY ARMOR) and boss waves stay as is.
  Expected effect on length: about +1 minute before the first wall falls, no change to the end bell.
- **Snowball control:** shared XP + catch-up XP + bigger bounties on high grades. Respawn timers only grow to 14 s (DOTA's
  get to 100 s: too long for a party game).
- **Stealing:** Sneakers + Bash make a thief faster and harder to stop; Water Balloon, Puddle and Geyser are the
  answers. The lunch stays heavy (half speed, no sprint) and still drops on any hit, so a steal still needs the team.
- **What could go wrong:** Group Hug stacking (two PLUSHIES kids healing each other forever): healing from Hug doesn't
  stack, the strongest one applies. Squirt Gun kiting towers: towers outrange it (9-10 m vs 7 m).
- **Labs we'd add:** `lunch_abilities` (each move hits what it should), `lunch_shop` (buy, replace, sell, wallet),
  `lunch_grades` (XP sharing and the curve over a 6v6 bot match), and a "time to first wall" number in `lunch_bots`.

## 9. Network cost

All of this is server-side and rides on what already exists:
- Abilities use existing FX (`game.fx` boom / splash / splat / poof) and physics impulses: no new entities except the
  glue puddle (one flat prop for 5-7 s) and the water balloon (an existing throwable prop).
- The 4 Hz client state grows by, per kid: grade (1 byte), XP fraction (1), 3 cooldowns in whole seconds (3), weapon +
  gadget ids (2), nap seconds left (1). At 12 kids that's ~100 bytes x 4 Hz = **~0.4 KB/s per player**, next to the
  ~22 KB/s the toy stream costs at 80 toys a team. Shop panels are built on the client from constants.
- No new reliable RPCs except one per purchase/ability "announce" line where it's interesting (bought, grade up).

## 10. Phased build plan

| Phase | What | Labs | Size |
|---|---|---|---|
| 1 | **Respawn + grades.** XP, grades 1-5 (HP and damage), grade sticker on the name tag and star on the HP bar, scaling nap time, KO bounty, spawn protection. | `lunch_grades` | small (1 session) |
| 2 | **Belly flop** for everyone, cooldown icons on the HUD. Bots use it. | `lunch_abilities` (flop part) | small |
| 3 | **Signature moves** per tree on Q, the grade 3 upgrade, bots' rules. Re-tool swaps your move. | `lunch_abilities` | medium (the 4 moves + bot logic) |
| 4 | **SNACK SHACK**: the counter, 6 items, the panel, sell-back, bots' shopping. | `lunch_shop` | medium |
| 5 | **Buyback** and balance: toy HP over time, tune from a few real matches. | `lunch_bots` numbers | small + playtests |

Each phase is playable on its own and ships behind nothing (no flags): phase 1 alone already gives kids a reason to
stay in the lanes. The owner can stop after any phase.

## 11. Questions for the owner

1. Signature move tied to your toy box (proposed), or pick a "kid class" separately at the start?
2. Is Q (rotate) OK as the ability button? It only conflicts while carrying something, and then Q keeps turning it.
3. Six items enough, or do you want a seventh "fun" slot (whoopee cushion, stink bomb)?
4. Buyback: yes or no? It's the one feature that can feel unfair to the side being beaten.
