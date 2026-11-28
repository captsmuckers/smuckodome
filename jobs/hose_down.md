---
id: hose_down
name: HOSE DOWN
type: 1 vs All
quick: true
effort: S
status: review
---
# Hose Down (1 vs All, best of 3)

Inspired by: Coconut Conk (MP3). Use the idea only; make it our own (suburban backyard comedy, physics, blame).

The 1 is on the roof with a hose and water balloons. Everyone else crosses the yard to ring the doorbell. Water
knocks you back to the gate. Climbers win if 2 people ring it before time runs out.
- Reuses: the hose from Fire Wars.

## Done means
- `games/hose_down/game.gd` built with the kit (docs/MINIGAMES.md); only `games/hose_down/` changed.
- Every format rule for "1 vs All" in docs/MINIGAMES.md is followed; it plays with 2 to 12 players.
- `bot_input()` makes the bots actually try to play, so the smoke match is a real test.
- At least one lab in META.labs that measures the main mechanic (e.g. a round can be won).
- `tools/check_game.sh hose_down --no-shot` ends with READY FOR REVIEW.
- A short note at the top of game.gd: what to tune, anything unfinished.
