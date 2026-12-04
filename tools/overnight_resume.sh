#!/bin/sh
# Overnight resume: a fresh headless Claude Code run that picks up the orchestrator's work from the notes
# (docs/HANDOFF.md "Where things stand", the memory notes, agent worktrees). Started by a one-shot systemd
# user timer after the owner's usage limit resets. Skipped if ~/.cache/smuckodome/no_resume exists.
cd "$(dirname "$0")/.." || exit 1
mkdir -p "$HOME/.cache/smuckodome"
[ -f "$HOME/.cache/smuckodome/no_resume" ] && { echo "no_resume set; skipping"; exit 0; }
LOG="$HOME/.cache/smuckodome/overnight-$(date +%Y%m%d-%H%M).log"
exec 9>"$HOME/.cache/smuckodome/overnight.lock"
flock -n 9 || { echo "another resume run is active; skipping" >> "$LOG"; exit 0; }
PROMPT='You are resuming the SmuckoDome orchestrator role overnight (the owner is asleep and asked for work to continue). Read docs/HANDOFF.md ("Where things stand", "How to work here", owner preferences), CLAUDE.md, and your memory notes (MEMORY.md, especially smuckodome-feedback-2026-12-03-night, smuckodome-decisions-2026-12-03, smuckodome-publish-authority, smuckodome-casino-fair, smuckodome-diegetic-ui).

Then:
1. Inspect every agent worktree under .claude/worktrees/ (git -C <wt> log master..HEAD, status). Earlier agents may have stopped at a usage limit mid-task. For each in-flight job (Floor Is Lava tower + jump/climb, Deadline pacing/clarity/map, map pick vote for paintball + kart tracks, Lunch Wars combat feel + models, casino back room/snails/drinks/cigars/entry text, casino pinball, kart driving): if the work is complete and tested, review the screenshots, merge it with --no-ff (lab.sh conflicts: python3 tools/labsh_union.py lab.sh then tools/labsh_check.sh; bumper_vote must not be in lab.sh) and run the change-targeted tests. If it is unfinished, launch a background agent with isolation worktree to finish it from that branch, with a clear brief.
2. When merged work passes tests (rerun failures alone; real crashes block a release), publish with tools/publish.sh patch|minor and short player-facing notes (owner has standing publish authority). The Discord webhook is deliberately off: do not turn it back on.
3. Keep docs/HANDOFF.md "Where things stand" current, and commit and push it.
Never push secrets. Never touch prod (ports 9960-9980). Use LAB_PORT 7800-7899. Write a short summary of what you did at the end.'
echo "=== overnight resume $(date) ===" >> "$LOG"
claude -p "$PROMPT" --permission-mode auto >> "$LOG" 2>&1
echo "=== done $(date) rc=$? ===" >> "$LOG"
