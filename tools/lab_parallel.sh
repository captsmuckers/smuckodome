#!/usr/bin/env bash
# Run lab.sh scenarios (and add-on game checks, net smokes) N at a time, each worker on its own port,
# then the timing-sensitive SERIAL jobs one at a time, then rerun alone whatever failed in parallel.
# One fresh godot process per scenario, exactly as ./lab.sh runs it (this calls `LAB_PORT=p ./lab.sh <s>`).
#   [LAB_PORT=7800] [JOBS=12] tools/lab_parallel.sh [-j N] [--dry-run] [--no-rerun] [job ...]
# A job is one of:
#   <scenario>        LAB_PORT=p ./lab.sh <scenario>           (no jobs = every scenario in lab.sh's list)
#   game:<id>         LAB_PORT=p tools/check_game.sh <id> --no-shot
#   net:<mode>        LAB_PORT=p BOTS=$NET_BOTS tools/net_smoke.sh $NET_SECS <mode>   (default 30 s, 1 bot)
#   casino_smoke      LAB_PORT=p BOTS=$CASINO_BOTS tools/casino_smoke.sh $CASINO_SECS (default 40 s, 6 bots)
# Ports: worker k uses LAB_PORT+2k (bugreport_forward also opens port+1), only inside 7800-7899, and
# ports something already listens on are skipped. LAB_PORT outside 7800-7898 means 7800.
# Phases: 1) labs + games on JOBS workers (default nproc)  2) net smokes on JOBS/(NET_BOTS+1) workers
#         3) SERIAL jobs alone  4) failures of 1-2 rerun alone (reported as FLAKY if they pass alone).
# Output: the tools/all_tests.sh report (problems only + summary). Exit 0 = no problems.
# Env: SERIAL_LABS (replaces the list below), SERIAL_EXTRA (adds), LAB_TIMES (durations file used to start
# the longest jobs first), LAB_PARALLEL_DIR (logs; default a fresh dir under /tmp), PROGRESS=1 (per-job lines
# on stderr; on by default when stderr is a terminal).
cd "$(dirname "$0")/.." || exit 2

# Timing-sensitive jobs: run alone at the end, never next to other jobs. Why each one is here:
#   voice_relay voice_level voice_fx voice_ron  spawn real client processes that stream a test tone over ENet
#       in real time and judge what arrives; known flaky (relay, level) even alone on a loaded machine.
#   kart_items      known flaky on unchanged code.
#   kart_net        a real client over --fake-lag, timing (wall clock) how fast its own kart turns on its screen.
#   casino_dice     can exceed lab.sh's 240 s timeout on a loaded machine (long sim, 1500 s cap).
#   casino_load     300 s of game time with the same 1500 s cap: the same timeout risk as casino_dice.
#   tltw_6v6        asserts the server tick averages under 8 ms of CPU time (team_line_tower_wars.gd).
#   lunch_net       spawns a real client and fails if it hasn't joined within 30 s of game time.
#   game:cookout_line  its cookout_crowd lab fails if one server tick takes over 30 ms of CPU time.
#   smooth_motion   a real client drawing 120 frames a second on the wall clock, judged on how evenly
#       things move frame to frame (scripts/smooth_lab.gd).
#   casino_pinball_net  two real client processes play / watch a whole pinball game on the wall clock
#       (~150 s); it counts how often the server had to step on without the player's inputs.
# Looked at and left parallel: grab_lag_* red_tap throw_lag (fake lag runs on game time, lab_hands.gd),
# ltw_net tltw_net paintball_net (count bytes in-process per game second), ltw_load siege_load (no time
# assert), kick votekick chat_* bugreport_* (spawn clients but with 15-90 s wall-clock margins; phase 4
# reruns them alone if they ever fail under load).
SERIAL_DEFAULT="voice_relay voice_level voice_fx voice_ron kart_items kart_net casino_dice casino_load tltw_6v6 tltw_3v3 lunch_net game:cookout_line smooth_motion casino_pinball_net perf_yard perf_return"
SERIAL="${SERIAL_LABS:-$SERIAL_DEFAULT} $SERIAL_EXTRA"

jobs_n="${JOBS:-$(nproc 2>/dev/null || echo 4)}"
dry=0; rerun=1; args=""
while [ $# -gt 0 ]; do
  case "$1" in
    -j) jobs_n="$2"; shift 2 ;;
    -j*) jobs_n="${1#-j}"; shift ;;
    --dry-run) dry=1; shift ;;
    --no-rerun) rerun=0; shift ;;
    -h|--help) sed -n '2,20p' "$0"; exit 0 ;;
    -*) echo "unknown option $1" >&2; exit 2 ;;
    *) args="$args $1"; shift ;;
  esac
done
case "$jobs_n" in ''|*[!0-9]*|0) echo "bad worker count: $jobs_n" >&2; exit 2 ;; esac
NET_SECS="${NET_SECS:-30}"; NET_BOTS="${NET_BOTS:-1}"
CASINO_SECS="${CASINO_SECS:-40}"; CASINO_BOTS="${CASINO_BOTS:-6}"
LAB_TIMES="${LAB_TIMES:-${XDG_CACHE_HOME:-$HOME/.cache}/smuckodome/lab_times}"

all_labs() { sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p' lab.sh; }
if [ -n "$args" ]; then list="$args"; else list="$(all_labs)"; fi
# (dedupe, keep order)
list=$(printf '%s\n' $list | awk 'NF && !seen[$0]++')

in_serial() { case " $SERIAL " in *" $1 "*) return 0 ;; esac; return 1; }
is_net() { case "$1" in net:*|casino_smoke) return 0 ;; esac; return 1; }

# Longest first (durations from earlier runs; unknown ones count as long so they start early).
order() {
  awk -v tf="$LAB_TIMES" 'BEGIN { while ((getline l < tf) > 0) { split(l, a, " "); t[a[1]] = a[2] } }
    { d = ($0 in t) ? t[$0] : 9999; print d, NR, $0 }' | sort -k1,1nr -k2,2n | cut -d' ' -f3-
}
par=""; net=""; ser=""
for j in $list; do
  if in_serial "$j"; then ser="$ser $j"
  elif is_net "$j"; then net="$net $j"
  else par="$par $j"; fi
done
par=$(printf '%s\n' $par | order); net=$(printf '%s\n' $net | order)
count() { printf '%s\n' $1 | grep -c .; }
n_par=$(count "$par"); n_net=$(count "$net"); n_ser=$(count "$ser")
net_w=$(( jobs_n / (NET_BOTS + 1) )); [ "$net_w" -lt 1 ] && net_w=1

# Ports: base, base+2, ... (port+1 stays free for bugreport_forward's room manager); skip busy ones.
base="${LAB_PORT:-7800}"
case "$base" in *[!0-9]*|'') base=7800 ;; esac
[ "$base" -lt 7800 ] || [ "$base" -gt 7898 ] && base=7800
busy() { command -v ss >/dev/null || return 1; [ -n "$(ss -Hlun "( sport = :$1 or sport = :$(($1 + 1)) )" 2>/dev/null)" ]; }
need=$jobs_n; [ "$net_w" -gt "$need" ] && need=$net_w
ports=(); p=$base
while [ "${#ports[@]}" -lt "$need" ] && [ "$p" -le 7898 ]; do
  busy "$p" || ports+=("$p")
  p=$((p + 2))
done
[ "${#ports[@]}" -eq 0 ] && { echo "no free ports in $base-7899" >&2; exit 2; }
[ "${#ports[@]}" -lt "$jobs_n" ] && jobs_n=${#ports[@]}
[ "$net_w" -gt "${#ports[@]}" ] && net_w=${#ports[@]}

plan() {
  echo "plan: $n_par parallel on $jobs_n workers, ports ${ports[*]:0:$jobs_n} (each also keeps port+1 free)"
  [ "$n_net" -gt 0 ] && echo "      $n_net net smoke on $net_w workers (net: ${NET_SECS} s, $NET_BOTS bot(s); casino_smoke: ${CASINO_SECS} s, $CASINO_BOTS bots)"
  [ "$n_ser" -gt 0 ] && echo "      $n_ser alone at the end on port ${ports[0]}:$ser"
  [ "$rerun" = 1 ] && echo "      then failures rerun alone"
}
plan
if [ "$dry" = 1 ]; then
  echo "parallel:" $par
  [ -n "$net" ] && echo "net:" $net
  exit 0
fi

R="${LAB_PARALLEL_DIR:-$(mktemp -d /tmp/lab_parallel.XXXXXX)}"
mkdir -p "$R/out" "$R/net"
mkdir -p "$(dirname "$LAB_TIMES")" 2>/dev/null
if [ -f "$LAB_TIMES" ] && [ "$(wc -l < "$LAB_TIMES")" -gt 5000 ]; then   # keep the newest entries
  tail -n 2000 "$LAB_TIMES" > "$LAB_TIMES.tmp" && mv "$LAB_TIMES.tmp" "$LAB_TIMES"
fi
progress="${PROGRESS:-}"; [ -z "$progress" ] && [ -t 2 ] && progress=1
# A fresh checkout has no import cache: build it once so N first runs don't all import at the same time.
if [ -f project.godot ] && [ ! -d .godot/imported ] && command -v godot >/dev/null; then
  echo "no .godot/imported yet: importing once first" >&2
  timeout 600 godot --headless --path . --import > "$R/import.txt" 2>&1
fi
t_start=$(date +%s)
total=$((n_par + n_net + n_ser))
: > "$R/done"

fname() { echo "$1" | tr ':/' '__'; }

run_job() {  # run_job <job> <port> <outfile>
  local j="$1" port="$2" o="$3" t0 t1
  t0=$(date +%s)
  case "$j" in
    game:*) LAB_PORT="$port" tools/check_game.sh "${j#game:}" --no-shot > "$o" 2>&1 ;;
    net:*) LAB_PORT="$port" BOTS="$NET_BOTS" NET_SMOKE_DIR="$R/net/${j#net:}" tools/net_smoke.sh "$NET_SECS" "${j#net:}" > "$o" 2>&1 ;;
    casino_smoke) LAB_PORT="$port" BOTS="$CASINO_BOTS" NET_SMOKE_DIR="$R/net/casino" tools/casino_smoke.sh "$CASINO_SECS" > "$o" 2>&1 ;;
    *) LAB_PORT="$port" ./lab.sh "$j" > "$o" 2>&1 ;;
  esac
  t1=$(date +%s)
  echo "$j $((t1 - t0))" >> "$LAB_TIMES"
  echo "$j $((t1 - t0))" >> "$R/times"
  if [ "$progress" = 1 ]; then
    local d; d=$( { flock 8; echo x >> "$R/done"; wc -l < "$R/done"; } 8>"$R/done.lock")
    [ "$d" -gt "$total" ] && d="rerun"
    printf '  [%s/%d] %-28s %4ds  port %s\n' "$d" "$total" "$j" $((t1 - t0)) "$port" >&2
  fi
}

# Problems in one job's output (empty = passed). Same rules as tools/all_tests.sh.
judge() {  # judge <job> <outfile>
  local j="$1" o="$2"
  case "$j" in
    game:*)
      grep -E "^  FAIL" "$o" | grep -v "files outside" | cut -c1-200   # (the scope check is for merging)
      grep -q "^\(READY\|NOT READY\)" "$o" || echo "check_game.sh did not finish" ;;
    net:*|casino_smoke)
      grep -E "^FAIL" -A5 "$o" | cut -c1-200
      grep -E "^ok .*\(joined 0\)" "$o" | sed 's/$/: no bot joined/' ;;
    *)
      grep -E "SCRIPT ERROR|FAIL|\"ok\":false|\"pass\":false|Couldn't create an ENet host" "$o" | cut -c1-200
      grep -q "^LAB $j " "$o" || echo "no result from: $j" ;;
  esac
}

worker() {  # worker <phase> <jobs file> <n> <port>
  local ph="$1" jf="$2" n="$3" port="$4" i j
  while :; do
    i=$( { flock 9; read -r k < "$R/next.$ph"; echo $((k + 1)) > "$R/next.$ph"; echo "$k"; } 9>"$R/lock.$ph" )
    [ "$i" -ge "$n" ] && break
    j=$(sed -n "$((i + 1))p" "$jf")
    run_job "$j" "$port" "$R/out/$(fname "$j")"
  done
}

phase() {  # phase <name> <workers> <jobs...>
  local ph="$1" w="$2" n k; shift 2
  printf '%s\n' "$@" | grep . > "$R/jobs.$ph"
  n=$(wc -l < "$R/jobs.$ph"); [ "$n" -eq 0 ] && return
  echo 0 > "$R/next.$ph"
  [ "$w" -gt "$n" ] && w=$n
  for ((k = 0; k < w; k++)); do worker "$ph" "$R/jobs.$ph" "$n" "${ports[$k]}" & done
  wait
}

phase par "$jobs_n" $par
phase net "$net_w" $net
t_par=$(date +%s)
for j in $ser; do run_job "$j" "${ports[0]}" "$R/out/$(fname "$j")"; done

flaky=""
if [ "$rerun" = 1 ]; then
  for j in $par $net; do
    o="$R/out/$(fname "$j")"
    [ -z "$(judge "$j" "$o")" ] && continue
    mv "$o" "$o.parallel"
    run_job "$j" "${ports[0]}" "$o"
    [ -z "$(judge "$j" "$o")" ] && flaky="$flaky $j"
  done
fi
t_end=$(date +%s)

# ------------------------------------------------------------------ report (the all_tests.sh format)
bad=0
labs=""; games=""; nets=""
for j in $list; do
  case "$j" in game:*) games="$games $j" ;; net:*|casino_smoke) nets="$nets $j" ;; *) labs="$labs $j" ;; esac
done
if [ -n "$labs" ]; then
  ran=0; missing=""; probs=""
  for j in $labs; do
    o="$R/out/$(fname "$j")"
    grep -q "^LAB $j " "$o" 2>/dev/null && ran=$((ran + 1))
    pr=$(judge "$j" "$o" | grep -v "^no result from: ")
    [ -n "$pr" ] && probs="$probs$pr"$'\n'
    grep -q "^LAB $j " "$o" 2>/dev/null || missing="$missing $j"
  done
  echo "built-in labs: $ran ran of $(count "$labs")"
  [ -n "$probs" ] && { printf '%s' "$probs" | sed 's/^/  PROBLEM /'; bad=1; }
  [ -n "$missing" ] && { echo "  PROBLEM no result from:$missing"; bad=1; }
fi
for j in $games; do
  g=${j#game:}; o="$R/out/$(fname "$j")"
  pr=$(judge "$j" "$o")
  [ -n "$pr" ] && { echo "$pr" | sed "s/^/  $g /"; bad=1; }
  tail -1 "$o" | sed "s/^/  $g: /"
done
if [ -n "$nets" ]; then
  okn=0
  for j in $nets; do
    o="$R/out/$(fname "$j")"
    pr=$(judge "$j" "$o")
    if [ -n "$pr" ]; then echo "$pr" | sed "s/^/  PROBLEM ${j#net:} /"; bad=1
    elif grep -q "^ok " "$o"; then okn=$((okn + 1))
    else echo "  PROBLEM ${j#net:} printed nothing"; bad=1; fi
  done
  echo "net smoke: $okn ok of $(count "$nets")"
fi
for j in $flaky; do echo "  FLAKY $j: failed next to other jobs, passed alone (log: $R/out/$(fname "$j").parallel)"; done
echo "time: $(( (t_par - t_start) / 60 ))m parallel ($jobs_n workers) + $(( (t_end - t_par) / 60 ))m alone; logs: $R"
exit $bad
