---
id: sprinkler_jump
name: SPRINKLER JUMP
type: Free-for-all
quick: true
effort: S
status: review
---
# Sprinkler Jump (Free-for-all, best of 3)

Inspired by: Hot Rope Jump (MP1). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

A giant rotating sprinkler arm sweeps the lawn at shin height and speeds up. Jump it or get knocked flat (out).
Shoving people into its path is legal. Last one standing wins the round.
- Twist: later rounds add a second arm, and the direction can reverse.

## Done means
- `games/sprinkler_jump/game.gd` built with the kit (docs/MINIGAMES.md); only `games/sprinkler_jump/` changed.
- Every format rule for "Free-for-all" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh sprinkler_jump --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
