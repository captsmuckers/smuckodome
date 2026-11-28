---
id: mow_your_stripes
name: MOW YOUR STRIPES
type: Teams
quick: true
effort: M
status: review
---
# Mow Your Stripes (Teams, best of 3)

Inspired by: Crazy Cutters (MP1). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

Teams on ride-on mowers paint the lawn their colour (a grid of grass cells). Ramming stalls the other team's mower.
Biggest share of lawn wins the round.
- Reuses: the mower vehicle and {drive}.

## Done means
- `games/mow_your_stripes/game.gd` built with the kit (docs/MINIGAMES.md); only `games/mow_your_stripes/` changed.
- Every format rule for "Teams" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh mow_your_stripes --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
