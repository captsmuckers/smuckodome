---
id: cookout_line
name: COOKOUT LINE
type: Teams
quick: true
effort: L
status: open
---
# Cookout Line (Teams, best of 3)

Inspired by: Cake Factory (MP2). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

Each team has a conveyor bringing buns, patties and toppings. Stack them in the order the ticket says and serve at the
window. Steal the other team's patties. Most burgers served wins the round.
- Effort: stacking and recipe checks are new work; this is the biggest one.

## Done means
- `games/cookout_line/game.gd` built with the kit (docs/MINIGAMES.md); only `games/cookout_line/` changed.
- Every format rule for "Teams" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh cookout_line --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
