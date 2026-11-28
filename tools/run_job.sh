#!/bin/sh
# Hands one job (jobs/<id>.md) to an AI agent in its own git worktree, then checks the result.
#   AGENT_CMD='<agent cli that takes a prompt as its last argument>' tools/run_job.sh jobs/<id>.md
# Env: AGENT_CMD (required), JOB_DIR (default ../smuckodome-jobs), JOB_HOURS (default 6),
#      LAB_PORT (default 7900-7999, picked from the id).
# Never pushes or merges: the result waits on branch game/<id> for review.
set -e
cd "$(dirname "$0")/.."
job="$1"
[ -f "$job" ] || { sed -n '2,6p' "$0"; exit 2; }
[ -n "$AGENT_CMD" ] || { echo "Set AGENT_CMD, e.g. AGENT_CMD='claude -p --permission-mode acceptEdits'"; exit 2; }
field() { sed -n "s/^$1: *//p" "$job" | head -1; }
id=$(field id); name=$(field name); type=$(field type)
repo="$PWD"
JOB_DIR="${JOB_DIR:-$repo/../smuckodome-jobs}"
mkdir -p "$JOB_DIR"
JOB_DIR=$(cd "$JOB_DIR" && pwd)
wt="$JOB_DIR/$id"
log="$JOB_DIR/$id.log"
port="${LAB_PORT:-$((7900 + $(printf '%s' "$id" | cksum | cut -d' ' -f1) % 100))}"

if [ ! -d "$wt" ]; then
  git worktree add -q -b "game/$id" "$wt" master 2>/dev/null || git worktree add -q "$wt" "game/$id"
fi
cd "$wt"
[ -d "games/$id" ] || tools/new_game.sh "$id" "$name" "$type" "$(echo "$AGENT_CMD" | cut -d' ' -f1)" >/dev/null

prompt="You are adding a mini-game to SmuckoDome, a Godot 4.7.2 physics party game. You are in a git
worktree on branch game/$id: $wt

First read AGENTS.md and docs/MINIGAMES.md, then games/$id/game.gd (a working example made from the
template) and one or two built-in modes in scripts/modes/ for real examples. Then build this job:

$(cat "$repo/$job")

Rules: change only files in games/$id/. Use LAB_PORT=$port for every test. Test headless only (never open a
normal game window). Work in a loop: build, run 'LAB_PORT=$port tools/check_game.sh $id --no-shot', fix,
until it prints READY FOR REVIEW. Commit your work to this branch with clear messages (git add games/$id;
git commit). Never push. When done, finish with a short summary: what you built, what to tune, what's unfinished."

{
  echo "== job $id ($name, $type) $(date)"
  echo "== agent: $AGENT_CMD   worktree: $wt   port: $port"
} > "$log"
LAB_PORT=$port timeout "$(( ${JOB_HOURS:-6} * 3600 ))" sh -c "$AGENT_CMD \"\$0\"" "$prompt" >> "$log" 2>&1 || echo "== agent exited with $? $(date)" >> "$log"
echo "== check $(date)" >> "$log"
if LAB_PORT=$port tools/check_game.sh "$id" --no-shot >> "$log" 2>&1; then verdict="READY FOR REVIEW"; else verdict="NOT READY"; fi
git -C "$wt" log --oneline master..HEAD >> "$log" 2>&1 || true
echo "== $verdict: game/$id" >> "$log"
echo "$id: $verdict (log: $log)"
