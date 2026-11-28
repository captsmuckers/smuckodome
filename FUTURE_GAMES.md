# Future games (to-do)

Short games inspired by Mario Party minigames, each with its own SmuckoDome twist (not copies).
Every one is **best of 3**. A round lasts 45-75 s, and the whole game takes about 3 minutes. Formats are
scaled for 2-12 players:
- **FFA**: everyone for themselves.
- **1 vs All**: one player (or 2 with 7+ players) against the rest; that role rotates every round.
- **Teams**: Red vs Blue, shuffled each game.

Shared work first: a best-of-3 round helper in `mode.gd` (round banner, reset, round wins on the HUD,
tiebreak). Tug and Paintball already do best of 3, so lift theirs. Also add a "Quick" tag on vote cards.

| # | Game | Format | Inspired by | Effort |
|---|------|--------|-------------|--------|
| 1 | Lawn Chairs | FFA | Musical Mushroom (MP1) | S |
| 2 | Sprinkler Jump | FFA | Hot Rope Jump (MP1) | S |
| 3 | Yoga Ball Sumo | FFA | Bumper Balls (MP1) | M |
| 4 | Yard Sale | FFA | Grab Bag (MP1) | S |
| 5 | Grandma's Nap | 1 vs All | Sneak 'n' Snore (MP1), made asymmetric | M |
| 6 | Driveway Avalanche | 1 vs All | Bowl Over (MP1) and other 1-vs-3 roll-downs | M |
| 7 | Hose Down | 1 vs All | Coconut Conk (MP3) | S |
| 8 | Driveway Hockey | Teams | Speed Hockey (MP2) | M |
| 9 | Cookout Line | Teams | Cake Factory (MP2) | L |
| 10 | Mow Your Stripes | Teams | Crazy Cutters (MP1) | M |

Alternates: Patio Panic (FFA, deck boards collapse under you; from Hexagon Heat, MP2).

## 1. Lawn Chairs (FFA)
Music plays and everyone wanders the patio. When it stops, sit in a chair ({use}). There is one chair fewer each round.
Grab people off chairs, slap them away, or throw a chair over the fence. Last one seated wins the round.
- Reuses: chair props, Audio music bus.
- Twist: the music sometimes fakes a stop. A dog occasionally steals a chair.

## 2. Sprinkler Jump (FFA)
A giant rotating sprinkler arm sweeps the lawn at shin height and speeds up. Jump it or get knocked flat (out).
Shoving people into its path is legal. Last one standing wins the round.
- Twist: later rounds add a second arm, and the direction can reverse.

## 3. Yoga Ball Sumo (FFA)
Everyone rides an exercise ball on a pool cover or trampoline. Roll into people, and the last one on wins. The edge
shrinks over time.
- Reuses: vehicle-style rolling body; physics does the comedy.
- Twist: the pool cover sags where several people stand.

## 4. Yard Sale (FFA)
Everyone wears a backpack with valuables. {grab} from behind steals one; carried items slow you down.
Most value when the timer ends wins. Items can also be stashed in your own yard box (safe but out of reach).
- Reuses: grab, carry, the money props and price labels from Moving Day.

## 5. Grandma's Nap (1 vs All)
One player is Grandma: asleep in a recliner, she can turn around and poke with her cane. Everyone else sneaks
through the house stealing cookies from the kitchen. Anyone moving while Grandma looks is sent back.
Raiders win if they bring back X cookies; Grandma wins if time runs out.
- Twist: creaky floorboards, a cat that yowls, and you can push friends into noisy things.

## 6. Driveway Avalanche (1 vs All)
The 1 stands at the top of a steep driveway and throws or rolls bins, tyres, a fridge and a grill down it.
Everyone else climbs. Anyone who reaches the top tags the 1 and wins the round for the climbers.
- Reuses: aimed throw, the props, the hot tub hill.

## 7. Hose Down (1 vs All)
The 1 is on the roof with a hose and water balloons. Everyone else crosses the yard to ring the doorbell. Water
knocks you back to the gate. Climbers win if 2 people ring it before time runs out.
- Reuses: the hose from Fire Wars.

## 8. Driveway Hockey (Teams)
A physics puck (a can of soup) on the driveway; {slap} shoots. Garage doors are the goals, and the first team to 3 wins the round.
- Twist: a car backing out crosses the rink; a recycling bin is the goalie.

## 9. Cookout Line (Teams)
Each team has a conveyor bringing buns, patties and toppings. Stack them in the order the ticket says and serve at the
window. Steal the other team's patties. Most burgers served wins the round.
- Effort: stacking and recipe checks are new work; this is the biggest one.

## 10. Mow Your Stripes (Teams)
Teams on ride-on mowers paint the lawn their colour (a grid of grass cells). Ramming stalls the other team's mower.
Biggest share of lawn wins the round.
- Reuses: the mower vehicle and {drive}.

## Batch 2 (2026-11-29)
| # | Game | Format | Inspired by | Effort |
|---|------|--------|-------------|--------|
| 11 | Patio Panic | FFA | Hexagon Heat (MP2) | S |
| 12 | Fuse Box | FFA | Bowser's Big Blast (MP2) | S |
| 13 | Ready or Not | 1 vs All | Hide and Sneak (MP3) | M |
| 14 | Bucket Brigade | Teams | Pump, Pump and Away (MP4), team version | M |
Briefs: `jobs/<id>.md`.
