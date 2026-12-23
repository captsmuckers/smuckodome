#!/usr/bin/env bash
# Lilith's variety and made-up-history batch on a graphics card (Linux), one command from the repo root:
#   tools/bartender/talks_batch.sh            this checkout, and the build before it (BASE, 6c894c12) for comparison
# Needs the .NET 8 SDK, her sidecar installed (install.sh), and the game closed (or its Lilith off) so the card is free.
# OUT (results, default ~/pctest_out/lilith-variety), PORT (7836), SEEDS ("21 22 23 24"), BASE ("" = this checkout only).
set -euo pipefail
cd "$(dirname "$0")/../.."
C="${XDG_CACHE_HOME:-$HOME/.cache}/smuckodome-bartender"; PORT="${PORT:-7836}"; OUT="${OUT:-$HOME/pctest_out/lilith-variety}"
SEEDS="${SEEDS:-21 22 23 24}"; BASE="${BASE-6c894c12}"
mkdir -p "$OUT"
get() { python3 -c "import json,sys;print(json.load(open('$C/install.json'))[sys.argv[1]][sys.argv[2]])" "$1" "$2"; }
SRV=$(get bin llama_server); LLM=$(get models llm)
dotnet build tools/bartender/cli -o "$OUT/bin_after" >/dev/null
cp tools/bartender/persona.json "$OUT/persona_after.json"
runs="after"
if [ -n "$BASE" ]; then
	W="$OUT/base_tree"
	[ -d "$W" ] || git worktree add --detach "$W" "$BASE" >/dev/null
	# (the same questions and customers for both; the old Core has no ITokens)
	sed -e 's/ILlm, ITokens/ILlm/' -e '/SingleAsync/d' tools/bartender/cli/Talks.cs >"$W/tools/bartender/cli/Talks.cs"
	dotnet build "$W/tools/bartender/cli" -o "$OUT/bin_before" >/dev/null
	cp "$W/tools/bartender/persona.json" "$OUT/persona_before.json"
	git worktree remove --force "$W"
	runs="before after"
fi
"$SRV" -m "$LLM" --host 127.0.0.1 --port "$PORT" -c 2048 -np 2 --jinja --no-webui -ngl 99 >"$OUT/server.log" 2>&1 &
S=$!; trap 'kill $S 2>/dev/null || true' EXIT
for _ in $(seq 120); do curl -s "http://127.0.0.1:$PORT/health" | grep -q ok && break; sleep 1; done
for r in $runs; do
	for s in $SEEDS; do
		for f in night switch ""; do
			dotnet "$OUT/bin_$r/bartender-cli.dll" talks --llm="http://127.0.0.1:$PORT" --time-scale=1 --seed="$s" --persona="$OUT/persona_$r.json" \
				--file="tools/bartender/cli/talks${f:+_$f}.txt" --out="$OUT/${r}_${f:-long}_$s.tsv" >"$OUT/${r}_${f:-long}_$s.txt"
		done
	done
	echo "== $r"; python3 tools/bartender/measure_talks.py "$OUT/${r}"_*.tsv; tail -qn1 "$OUT/${r}"_*.txt
done | tee "$OUT/summary.txt"
