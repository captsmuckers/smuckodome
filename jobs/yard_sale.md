---
id: yard_sale
name: YARD SALE
type: Free-for-all
quick: true
effort: S
status: review
---
# Yard Sale (Free-for-all, best of 3)

Inspired by: Grab Bag (MP1). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

Everyone wears a backpack with valuables. {grab} from behind steals one; carried items slow you down.
Most value when the timer ends wins. Items can also be stashed in your own yard box (safe but out of reach).
- Reuses: grab, carry, the money props and price labels from Moving Day.

## Done means
- `games/yard_sale/game.gd` built with the kit (docs/MINIGAMES.md); only `games/yard_sale/` changed.
- Every format rule for "Free-for-all" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh yard_sale --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
