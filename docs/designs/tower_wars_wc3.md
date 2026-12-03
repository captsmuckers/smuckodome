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
| 12 | Sudden death late (life decay, creeps scale) | RUSH HOUR from 13:00 (FFA), BLOCK PARTY 14:00 (Team), pests BOLDER over time | Keep (ours ends 20-min matches). |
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

## Not done / next
- WC3 has 4 tiers / 36 creeps; ours 3 tiers / 18 (solo). A 4th tier, or more per tier (a page per tier), if late
  games still feel samey once humans play them.
- Food chip (tower count / cap) still left out (row 11).
- Balance with humans: bots defend with half their spend; humans who turtle may still reach rush hour.

Decisions are listed in the final report and in DESIGN.md.
