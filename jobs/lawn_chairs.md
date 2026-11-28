---
id: lawn_chairs
name: LAWN CHAIRS
type: Free-for-all
quick: true
effort: S
status: open
---
# Lawn Chairs (Free-for-all, best of 3)

Inspired by: Musical Mushroom (MP1). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

Music plays and everyone wanders the patio. When it stops, sit in a chair ({use}). There is one chair fewer each round.
Grab people off chairs, slap them away, or throw a chair over the fence. Last one seated wins the round.
- Reuses: chair props, Audio music bus.
- Twist: the music sometimes fakes a stop. A dog occasionally steals a chair.

## Done means
- `games/lawn_chairs/game.gd` built with the kit (docs/MINIGAMES.md); only `games/lawn_chairs/` changed.
- Every format rule for "Free-for-all" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh lawn_chairs --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
