---
id: duck_duck_goose
name: DUCK DUCK GOOSE
type: Free-for-all
quick: false
effort: L
status: review
---
# Duck Duck Goose (Free-for-all, best of 3)

Built on branch `worktree-agent-a8e9bc10a0773ab2c` in `games/duck_duck_goose/`. The design is
`docs/designs/duck_duck_goose.md`; the changes made while building are listed in the header of
`games/duck_duck_goose/game.gd` ("Changes from the design").

Each round is one picnic: 4 goose races on the blanket (strikes for losing as the Picker), then the
player with the most strikes is the Final Goose on the grill. The top roaster wins the round, unless the
Goose reaches the kiddie pool.

Labs: `ddg_pick`, `ddg_race`, `ddg_balance`, `ddg_roast` (all in META.labs; `tools/check_game.sh` runs them).
