# Jobs: mini-games waiting to be built

Each `jobs/<id>.md` is a self-contained brief that any agent or person can pick up. The front
matter has the id, name, type and status; the body has the design and what "done" means. The ideas
come from FUTURE_GAMES.md.

## Hand a job to an AI
Any agent CLI that takes a prompt works (Claude Code, Gemini CLI, Codex, a local model's agent...):
```sh
AGENT_CMD='claude -p --permission-mode acceptEdits' tools/run_job.sh jobs/lawn_chairs.md
AGENT_CMD='gemini -y -p' tools/run_job.sh jobs/sprinkler_jump.md
```
`run_job.sh` does the following:
1. Makes a git worktree on branch `game/<id>` (in `../smuckodome-jobs/<id>`).
2. Scaffolds the game.
3. Gives the agent the brief plus the rules.
4. Runs `tools/check_game.sh` afterwards.
5. Writes `../smuckodome-jobs/<id>.log`, which records the verdict.

It never pushes or merges.

Overnight, one after another:
```sh
for j in jobs/lawn_chairs.md jobs/sprinkler_jump.md jobs/yard_sale.md; do AGENT_CMD='...' tools/run_job.sh "$j"; done
```
In the morning, check `../smuckodome-jobs/*.log`. Review the `game/<id>` branches, play them, and merge
the good ones. Then set `status: done` in the job file.

## Hand a job to a friend
Send them the job file and the repo link. They follow docs/MINIGAMES.md and send back a pull request
or a zip of `games/<id>/`.

## Status values
`open` (nobody's on it), `taken: <who>`, `review` (branch/PR waiting), `done` (merged).
