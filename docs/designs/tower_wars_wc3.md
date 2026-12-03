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
3. Tower variety: research + level-4 branches (FFA), ZAP damage type, damage / armour tooltips (both), Team armour /
   damage types + 75% sell. Labs `ltw_branch`, `tltw_econ`.
4. Tab cards and DESIGN.md.

## Not done / next
- Team LTW research + branches (its towers are props; the card has no free top-row slot: needs a page like HOA).
- More send tiers for late game (WC3 has 4 tiers / 36 creeps; ours 6 / 5): late-game gold still piles up for rich bots.
- WC3 grid hotkeys (QWER / ASDF) as an option next to 1-=.

Decisions are listed in the final report and in DESIGN.md.
