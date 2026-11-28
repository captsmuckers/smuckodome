---
id: driveway_avalanche
name: DRIVEWAY AVALANCHE
type: 1 vs All
quick: true
effort: M
status: review
---
# Driveway Avalanche (1 vs All, best of 3)

Inspired by: Bowl Over (MP1) and other 1-vs-3 roll-downs. Use the idea only; make it our own (suburban backyard comedy, physics, blame).

The 1 stands at the top of a steep driveway and throws or rolls bins, tyres, a fridge and a grill down it.
Everyone else climbs. Anyone who reaches the top tags the 1 and wins the round for the climbers.
- Reuses: aimed throw, the props, the hot tub hill.

## Done means
- `games/driveway_avalanche/game.gd` built with the kit (docs/MINIGAMES.md); only `games/driveway_avalanche/` changed.
- Every format rule for "1 vs All" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh driveway_avalanche --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
