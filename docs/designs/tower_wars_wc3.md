# Tower Wars vs Warcraft 3 Line Tower Wars: gap analysis (2026-12-03)

Owner's direction: play as close to WC3 Line Tower Wars as possible (mechanics, feel, UI conventions); names,
art and maps stay ours. Reference: the classic LTW maps and LTW: Reforged (the version people play now; its map
page / changelog and the owner's screenshots in `~/Projects/smuckodome-shots/ref/`, never committed).
Modes: `ltw` (free-for-all, `scripts/modes/line_tower_wars.gd`) and `tltw` (teams, `team_line_tower_wars.gd`),
shared HUD `scripts/ui/ltw_hud.gd`.

## WC3 mechanic -> ours (before) -> change

| # | WC3 LTW | Ours before | Change |
|---|---|---|---|
| 1 | Own lane, creeps walk top to bottom; towers maze, you may never block; can't build on a creep | Same (8-dir Dijkstra flow field, no corner cutting, block / trap / pest-on-tile refused) | Keep. Checked: solo pests only step diagonally when both side tiles are open, and re-aim on entering each tile, so they never cut a gadget's corner; Team pests move tile centre to tile centre (4 directions). No change needed. |
| 2 | Sends cost gold now and add **income** forever, paid on a timer (Next Income box top right) | Same (12 s timer, NEXT INCOME box) | Keep. |
| 3 | Each send has a **stock** (WC3 shop stock: a number on the button, recharging one at a time) and a **stock start delay** (= tier unlock time) | Unlock times only; a jammed gate (40 queued) refuses sends | **Add stock** per send per player (max + recharge seconds), shown WC3-style as a number in the button's corner and a cooldown sweep. Bots respect it. Both modes. |
| 4 | Leaked creeps **steal lives**: the defender loses them and the **sender gains them** (lives above the start, 50 -> 97 in the ref shots) | Defender loses lives, sender gets nothing (FFA); Team pays the sender a little gold | **Add life stealing.** FFA: the sender gains what the leak took (cap 2x start). Team: the sending team's flamingos stand back up (up to its max). Rush-hour / neighborhood-wave pests steal for nobody. |
| 5 | Catch-up: when your attacker changes (the old one died) and the new one has more income, you get the difference once as gold | Nothing | **Add** (FFA; Team has fixed opposite yards). |
| 6 | Kill bounty | Same | Keep. |
| 7 | Tower trees: each tower upgrades in place; higher tiers **branch** and need **research** (Research Center: "Allows X to be upgraded into Y") | 5 gadgets x 3 linear levels | **Add a level-4 branch per gadget (two choices each)** behind a per-gadget **research** (gold + a short research timer) on a RESEARCH page of the command card. |
| 8 | Attack types vs armour types, shown in tooltips ("Damage: Pierce", "Armor: Heavy") | FFA: 3 damage types x 4 armours (MULT table); Team: none (one mower armour value) | FFA: show the matchup in tooltips (strong / weak vs). Branch gadgets add a 4th damage type (ZAP, strong vs metal + fur, weak vs ceramic). Team: give pests armour and towers damage types the same way. |
| 9 | Sell for 75% | FFA 75%, Team 70% | Team -> 75%. |
| 10 | Scoreboard Life / Income, every player in their colour, folds | Same (B folds it) | Keep; lives can now exceed the start. |
| 11 | Top bar: gold, lumber, food (tower count / cap) | Gold, income, pests | No lumber (Reforged removed it as unused; research costs gold). Food chip not added (the lawn grid is the cap; the HUD stays minimal). |
| 12 | Sudden death late (life decay, creeps scale) | RUSH HOUR from 13:00 (FFA), BLOCK PARTY 14:00 (Team), pests BOLDER over time | Round 4: no clock; they escalate past 20:00 (HP doubling / compounding, bigger waves) so matches end by elimination. |
| 13 | Command card 4x3 (QWER/ASDF/ZXCV), tooltips with cost + hotkey | 6x2 card, 1-= hotkeys, tooltips | Keep (owner approved v0.11.0 controls). |
| 14 | Builder walks to build | Build anywhere in your yard from the cursor | Keep (deliberate, see DESIGN.md). |

## Done (2026-12-03, branch of v0.11.0)
1. Economy + sends: stock (both modes), life stealing (both), catch-up gold (FFA). Labs `ltw_econ`, `tltw_econ`.
2. Pathing: checked, no change (row 1).
3. Tower variety: research + level-4 branches (both modes; Team research is per player), ZAP damage type, damage / armour tooltips (both), Team armour /
   damage types + 75% sell. Labs `ltw_branch`, `tltw_econ`.
4. Tab cards and DESIGN.md.

## Round 2 (2026-12-03)
1. **Send tiers** (row 3 / late game): I / II / III tabs in the card header (Reforged's tier buttons; click, ` or
   LB cycles). Solo 18 sends (tier II 7:00-10:00, III 10:00-13:00), Team 15 (II 7:00-9:00, III 10:00-12:00): the
   tier-I models scaled up with far more HP per gold (the gate admits one pest at a time, so late gold has to buy HP
   per pest); HEAVY ones can't be bounced and take half the slow. Bots send from the top two open tiers and often save
   for the newest. Solo rush hour turns one more pest per wave into its tier-II version from its 4th wave.
   Result (bot matches): solo 4 / 6 / 8 yards end by elimination at ~15-18 min with < $500 banked (were: the clock,
   $10-48k unspent, 0-1 yards out); Team 3v3 spends its gold and ends on flamingos near the end (20 min kept).
   Labs `ltw_bots` (asserts elimination, half the yards out, tier II used), `ltw_bots8`, `ltw_tiers`.
2. **Grid hotkeys** (row 13): Settings > Controls option, WC3 4x3 card on QWER / ASDF / ZXCV (both modes); the
   letters are lifted off walking / use / reload... while the card is up. 1-= stays the default.
3. **HUD overlaps:** world labels under a HUD panel are hidden (the "PEST..." sign behind the YARDS board, name tags
   under the minimap); announcements wrap between the side panels.

## Round 3 (2026-12-03)
Compared against how classic WC3 LTW plays (builder + mazing, sends for income, income ticks, send tiers, tower trees,
boss sends, lives / elimination, end conditions, hotkeys). Biggest remaining gaps, built in both modes:
1. **Build / upgrade time + cancel** (WC3 construction): a new tower is a scaffolded site for 1.5 s, upgrades take
   2 / 3 / 4 s; it blocks its tile at once but doesn't shoot until done (no instant panic walls in front of a wave, and
   upgrading everything at once leaves a gap). SELL while it works = CANCEL, the whole price back (Team: to whoever
   paid). Shown as scaffold poles + a progress bar (solo), BUILDING / UPGRADING with seconds left on the card.
2. **Group orders** (WC3 drag box / double-click select + one order to all): LMB drag box, double-click / Ctrl+click,
   or the card's SELECT ALL (the controller's way in) select every tower of one kind + level; UPGRADE ALL / SELL ALL go
   as one server request (`_s_req_many`), as many as the gold covers. Late game this is how a 60-80-tower maze gets
   upgraded in WC3.
3. **Bots maze and send like LTW players:** the classic maze (a wall every other row, open at alternate ends: solo
   ~100-tile path from 80 gadgets, Team 7 walls), one wall at a time, specials mid-wall covering two corridors; sends
   weighted by income per gold early, by the target's weakness (its maze's damage types vs the pest's armour), drones vs
   no anti-air, and piling on a target that's leaking or low. Bot games still end by elimination at ~16 min (`ltw_bots`,
   `ltw_bots8`).
Labs `ltw_build`, `tltw_work`.

**Left different on purpose:** no builder unit walking to build (row 14; the cursor builds anywhere in your yard);
no lumber / food (row 11); 3 send tiers of 6 (WC3 ~4 x 9); a box selects one kind + level (WC3 keeps a mixed selection
and Tab cycles subgroups; our Tab is Help); no Tab subgroup cycling. (Round 4 added builder races and removed the clock.)

## Round 4 (2026-12-03): builder races, no clock
Owner: "yes races all unique, remove time limit".
1. **Builder races** (WC3 LTW builders), both modes. Data: `scripts/modes/ltw_races.gd` (races 1-4 written once in solo
   units; Team converts them: 1.55x damage, 0.85x cost, scalar range / rate, splash [r, 0.6]). Race 0 is
   each mode's old set. Kinds: solo `1 + 5 * race + slot` (the grid byte holds 1-25), Team `slot` for race 0 (4 towers)
   and `4 + 5 * (race - 1) + slot`. The card's build / research buttons are slots (`A_BUILD + slot`): the server maps
   them to the yard's race, so no action code moved.
   | Race | Gadgets (slot 0 wall, 1 anti-air, 2 splash / damage, 3 slow / control, 4 special) | Damage | Specials |
   |---|---|---|---|
   | BACKYARD | sprinkler, ball launcher, BBQ grill, kiddie pool, trampoline | water, impact, fire | slow, bounce, chain / chill branches |
   | GREEN THUMB | thorn hedge, bee hive, compost heap, tangle vines, sunflower | impact, toxic (new) | poison DoT, gold every payout |
   | GARAGE | nail gun, jumper cables, paint sprayer, oil slick, workbench | impact, zap, water, fire | chain zap, paint (+damage taken), damage aura |
   | KITCHEN | toaster, popcorn popper, hot sauce, freezer, frying pan | fire, impact, water | burn DoT, splash, strongest slow, stun |
   | POOL PARTY | squirt gun, super soaker, cannonball, wave machine, lifeguard chair | water, impact | long range, push-back, haste aura |
   Each gadget has 3 levels and two researched level-4 branches (40 new branches: rose bush / cactus, killer bees /
   honey pot, mushroom ring / rot pile, kudzu / poison ivy, sunflower field / giant sunflower; rivet gun / staple
   gatling, car battery / tesla coil, spray booth / sandblaster, grease fire / tar pit, tool wall / power strip; toaster
   oven / waffle iron, kettle corn / cotton candy, ghost pepper / flambe, deep freeze / ice maker, cast iron / wok; water
   blaster / spray park, hydro cannon / balloon mortar, belly flop / depth charge, tsunami / lazy river, head lifeguard /
   snack bar). New damage type **toxic** (plain 1.25, ceramic 0.5, fur 1.3, metal 0.9). New special keys read by both
   modes' tower code: `pulse`, `dot` (3 s, ignores armour types, strongest wins, no stacking), `stun` (heavy half, bosses immune, 1.5 s
   immunity after), `amp` (+damage taken 3 s), `aura` / `haste` (no attack; best aura in range counts, WC3 no-stack),
   `gold` (per payout to the builder). Models: original part models per gadget + a topper per branch (shared, Build
   parts; Team puts them on a plinth).
   **Pick:** a WC3 race card at the start of the match (`scripts/ui/ltw_race_card.gd`): five race cards + RANDOM, each
   with its gadgets' icons and three short lines; the strip under it lists the focused race's gadgets; name chips show
   who picked what (a RANDOM pick stays hidden until the end). A / D or arrows (or 1-6) choose, Enter / Space / click
   lock in, R random; controller D-pad / left stick, A, Y random. 20 s, ending as soon as every human locked in; the
   clock, income, waves and sends wait for it. Bots pick 1-4 s in (random, leaning to races nobody / their team doesn't
   have yet). A late joiner takes over the bot's yard and race. Labs skip the pick (yards BACKYARD) except the bot-match
   labs (random races) and the pick labs. Bots maze, upgrade, research and branch with every race through the roles.
   **Balance** (bot matches, same maze plan per race): 4-yard bot matches with the races rotated, 12-15 per
   batch, average placing (1 = winner, 4 = first out). The first batches had POOL PARTY at 1.5-2.0 and KITCHEN at 3.2, so:
   the squirt gun is no longer the cheapest wall ($15), super soaker / hydro cannon / balloon mortar reach less, the
   cannonball splashes 1.7 m, lifeguard haste is 10-20% (head lifeguard 35%); toaster, popcorn and hot sauce hit
   harder; poison and burns ignore armour types; sunflowers pay 3 / 6 / 10 and bots plant them only from 3:00 when not
   leaking. Final batch: BACKYARD 2.20, GARAGE 2.45, KITCHEN 2.56, POOL PARTY 2.60, GREEN THUMB 2.75 (8-11 games each,
   so about +-0.4). Team's conversion went from 1.7x to 1.55x damage after the first 3v3 batch (the
   new races won more than BACKYARD); at 1.55x (9 matches) team win rates per race appearance were BACKYARD 0.5, GREEN
   THUMB 0.6, GARAGE 0.5, KITCHEN 0.3, POOL 0.5, too few games to tune further. RED won 11 of the first 12 Team matches
   (all-BACKYARD 3 of 3 too) but 5 of the last 9.
2. **No clock.** Solo: last yard standing; RUSH HOUR from 13:00 as before; from 20:00 (wave 22) tier-III pests join every
   other wave and pest HP doubles every 5 min on top of the +100% / 5 min (`bold_at`). Team: last team with
   flamingos; BLOCK PARTY from 14:00 as before; from 20:00 the HP growth compounds (+15% a minute) and every wave brings
   tier-II pests (tier III from 25:00). The HUD medallion counts the time played up; the status chip shows RUSH HOUR /
   BLOCK PARTY and, past 20:00, the pest HP multiplier. `time_left` stays -1 (a forced end, e.g. the pre-game's practice,
   still counts down from what it sets). Vote menu tag stays LONG.
   **Measured bot match lengths:** bot-only matches, final numbers, all ended by
   elimination: solo 4 yards 14.5-17.1 min (12 matches; 39 on earlier numbers 14.8-17.1), 8 yards 16.7-17.8 (3);
   Team 3v3 15.8-20.9 (6; 15.6-23.2 at the 1.7x conversion, 17.4-18.3 all-BACKYARD), 6v6 17.4-20.4 (3; 17.1-22.2 at
   1.7x). The 3v3 lab (`tltw_3v3`) now asserts an end by flamingos within 40 min.
   Labs: `ltw_races`, `tltw_races` (every race builds, upgrades to 3, researches, takes both branches, kills a mixed wave;
   every special fires), `ltw_race_pick`, `tltw_race_pick` (keys + pad, bots, RANDOM hidden, early end, the card then
   builds that race), `ltw_bots` / `ltw_bots8` / `tltw_3v3` (random races, end by elimination with no clock).
   Also fixed: Team construction scaffolds were never drawn (the model list overwrote them).

## Not done / next
- WC3 has 4 tiers / 36 creeps; ours 3 tiers / 18 (solo). A 4th tier, or more per tier (a page per tier), if late
  games still feel samey once humans play them.
- Food chip (tower count / cap) still left out (row 11).
- Balance with humans: bots defend with half their spend; humans who turtle may still reach rush hour.

Decisions are listed in the final report and in DESIGN.md.
