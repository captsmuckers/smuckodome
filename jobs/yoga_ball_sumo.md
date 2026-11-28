---
id: yoga_ball_sumo
name: YOGA BALL SUMO
type: Free-for-all
quick: true
effort: M
status: open
---
# Yoga Ball Sumo (Free-for-all, best of 3)

Inspired by: Bumper Balls (MP1). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

Everyone rides an exercise ball on a pool cover or trampoline. Roll into people, and the last one on wins. The edge
shrinks over time.
- Reuses: vehicle-style rolling body; physics does the comedy.
- Twist: the pool cover sags where several people stand.

## Done means
- `games/yoga_ball_sumo/game.gd` built with the kit (docs/MINIGAMES.md); only `games/yoga_ball_sumo/` changed.
- Every format rule for "Free-for-all" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh yoga_ball_sumo --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
