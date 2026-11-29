---
id: deadline
name: DEADLINE
type: Co-op
quick: false
effort: XL
status: review
---
# DEADLINE (Co-op wave survival, one long match)

The design is `docs/designs/wave_survival.md` (the user approved building it). Built as the add-on game
`games/deadline/` (game.gd = rules, crowd.gd = the coworkers, floor.gd + grid.gd = the map), on branch
`worktree-agent-a857cae22141d498d`.

You are coworkers trapped on Floor 13 of SmuckCorp Tower. Each round is an hour of the working day: survive
9 AM to 5 PM, then ride the elevator out to CLOCK OUT, or stay for OVERTIME (the elevator comes back every second
round, midnight is the hard stop). Shoot staples, throw office junk, buy doors / wall weapons / break-room snacks,
gamble on the Secret Santa box, copy your gun in THE BIG COPIER, revive (or drag) your downed friends.

Done means: `LAB_PORT=7860 tools/check_game.sh deadline` says READY FOR REVIEW (labs: deadline_down, deadline_scale,
deadline_path, deadline_box, deadline_trap, deadline_shift, deadline_egg), `tools/net_smoke.sh` is clean, and a
human playtest answers the design's playtest questions (milestones M0-M4 in the design).
