---
id: grandmas_nap
name: GRANDMA'S NAP
type: 1 vs All
quick: true
effort: M
status: open
---
# Grandma's Nap (1 vs All, best of 3)

Inspired by: Sneak 'n' Snore (MP1), made asymmetric. Use the idea only; make it our own (suburban backyard comedy, physics, blame).

One player is Grandma: asleep in a recliner, she can turn around and poke with her cane. Everyone else sneaks
through the house stealing cookies from the kitchen. Anyone moving while Grandma looks is sent back.
Raiders win if they bring back X cookies; Grandma wins if time runs out.
- Twist: creaky floorboards, a cat that yowls, and you can push friends into noisy things.

## Done means
- `games/grandmas_nap/game.gd` built with the kit (docs/MINIGAMES.md); only `games/grandmas_nap/` changed.
- Every format rule for "1 vs All" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh grandmas_nap --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
