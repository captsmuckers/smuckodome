---
id: driveway_hockey
name: DRIVEWAY HOCKEY
type: Teams
quick: true
effort: M
status: review
---
# Driveway Hockey (Teams, best of 3)

Inspired by: Speed Hockey (MP2). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

A physics puck (a can of soup) on the driveway; {slap} shoots. Garage doors are the goals, and the first team to 3 wins the round.
- Twist: a car backing out crosses the rink; a recycling bin is the goalie.

## Done means
- `games/driveway_hockey/game.gd` built with the kit (docs/MINIGAMES.md); only `games/driveway_hockey/` changed.
- Every format rule for "Teams" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh driveway_hockey --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
