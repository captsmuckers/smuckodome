#!/usr/bin/env bash
# Run the tests a change needs: map the files changed since BASE to test groups, print the plan (what runs
# and why), then run it with tools/lab_parallel.sh (parallel, one port per worker, timing labs alone).
#   LAB_PORT=7800 tools/test_changed.sh [--base REF] [--full] [--dry-run] [-j N] [--files f1 f2 ...]
# BASE defaults to the latest release tag (git describe --tags --abbrev=0). Changed = committed since BASE,
# plus uncommitted and untracked files. --files maps the files given instead (to see what a change would run).
# --full: everything (all lab.sh scenarios, the wall audit in every mode, every add-on game's check, net smoke
# in every mode at 50 s / 3 bots, the casino smoke): the pre-release suite.
# Files nothing knows about fall back to --full, and the plan says which file did it.
cd "$(dirname "$0")/.." || exit 2

base=""; full=0; dry=0; files=""; given=0; pass=()
while [ $# -gt 0 ]; do
  case "$1" in
    --base) base="$2"; shift 2 ;;
    --full) full=1; shift ;;
    --dry-run) dry=1; pass+=(--dry-run); shift ;;
    --no-rerun) pass+=(--no-rerun); shift ;;
    -j) pass+=(-j "$2"); shift 2 ;;
    -j*) pass+=("$1"); shift ;;
    --files) given=1; shift; while [ $# -gt 0 ] && [ "${1#-}" = "$1" ]; do files="$files $1"; shift; done ;;
    -h|--help) sed -n '2,9p' "$0"; exit 0 ;;
    *) echo "unknown argument $1 (see --help)" >&2; exit 2 ;;
  esac
done
[ -z "$base" ] && base=$(git describe --tags --abbrev=0 2>/dev/null)
[ -z "$base" ] && [ "$given" = 0 ] && [ "$full" = 0 ] && { echo "no release tag to diff against: pass --base REF or --full" >&2; exit 2; }
if [ "$given" = 0 ] && [ "$full" = 0 ]; then
  files=$( (git diff --name-only "$base"; git ls-files --others --exclude-standard) | sort -u)
fi

# ------------------------------------------------------------------ what exists (from lab.sh itself)
eval "$(sed -n '/^mode_of() {/,/^}/p' lab.sh)"
LABS=$(sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p' lab.sh)
GAMES=$(for d in games/*/; do d=${d%/}; d=${d#games/}; case "$d" in _*) ;; *) echo "$d" ;; esac; done)
NET_BUILTIN=$(sed -n 's/^MODES="\${@:-\([a-z_ ]*\) \$(ls games.*/\1/p' tools/net_smoke.sh)
[ -z "$NET_BUILTIN" ] && NET_BUILTIN="lobby moving elevator fire bridge hottub tug siege kart paintball lunch ltw tltw"
# Every mode the wall audit covers (tools/wall_audit.sh): game.gd's built-ins (not lab) + the add-on games.
WALL_MODES="lobby $(sed -n 's/^\t"\([a-z_]*\)": preload("res:\/\/scripts\/modes.*/\1/p' scripts/game.gd | grep -vx 'lobby\|lab' | tr '\n' ' ') $GAMES"
NET_MODES="$NET_BUILTIN $GAMES"

JOBS_OUT=""; WHY=""; core=0; fall=""
add() { JOBS_OUT="$JOBS_OUT $*"; }
why() { WHY="$WHY  $1"$'\n'; }
labs_where() {  # labs_where <shell pattern>: lab.sh scenarios whose name matches
  local s; for s in $LABS; do case "$s" in $1) echo "$s" ;; esac; done
}
labs_of_mode() { local s; for s in $LABS; do [ "$(mode_of "$s")" = "$1" ] && echo "$s"; done; }
walls_of() {  # the wall audit for a mode: lab.sh's own walls_<mode>* scenarios, else walls_<mode>
  [ "$1" = lab ] && return
  local w; w=$(labs_where "walls_$1"; labs_where "walls_$1_*")
  [ -n "$w" ] && echo "$w" || echo "walls_$1"
}
is_game() { case " $(echo $GAMES) " in *" $1 "*) return 0 ;; esac; return 1; }
add_mode() {  # add_mode <mode> <file>: that mode's labs, its wall audit, its net smoke (+ check_game for add-ons)
  local m="$1"
  add $(labs_of_mode "$m") $(walls_of "$m")
  [ "$m" != lab ] && add "net:$m" unstuck_all
  is_game "$m" && add "game:$m"
  why "$2 -> mode $m: its labs (lab.sh mode_of), walls, unstuck, net smoke$(is_game "$m" && echo ", check_game.sh $m")"
}
casino() {
  add $(labs_where "casino_*") drunk unstuck_casino walls_lobby casino_smoke net:lobby
  why "$1 -> casino: casino_* + drunk + unstuck_casino + walls_lobby + casino smoke + lobby net smoke"
}
group() {  # group <file> <what> <job...>
  local f="$1" w="$2"; shift 2
  add "$@"; why "$f -> $w"
}
CORE_EXTRA="vote vote_random vote_window vote_start vote_order endmatch endvote $(labs_where "prematch_*" | tr "\n" " ")shop mirror_looks spectate spectate_teams spectate_rounds spectate_cycle unstuck_all team_mix knock_immune perf_yard perf_return perf_hud $(labs_where "round_*" | tr "\n" " ")$(labs_where "feel_*" | tr "\n" " ")"

intros() {  # map each changed line of scripts/intros.gd to the mode whose card it's in
  local f=scripts/intros.gd starts lines l m hit=0 mods=""
  starts=$(grep -n $'^\t"[a-z_]*": {' "$f" | sed 's/^\([0-9]*\):\t"\([a-z_]*\)".*/\1 \2/')
  lines=$(git diff -U0 "$base" -- "$f" 2>/dev/null | sed -n 's/^@@ -[0-9,]* +\([0-9]*\)\(,\([0-9]*\)\)\{0,1\} @@.*/\1 \3/p' \
    | while read -r a n; do [ -z "$n" ] && n=1; [ "$n" = 0 ] && n=1; seq "$a" $((a + n - 1)); done)
  [ -z "$lines" ] && { core=1; why "$f -> core (no diff to read the cards from)"; return; }
  for l in $lines; do
    m=$(echo "$starts" | awk -v l="$l" '$1 <= l { m = $2 } END { print m }')
    if [ -z "$m" ]; then hit=1; continue; fi
    case " $mods " in *" $m "*) ;; *) mods="$mods $m" ;; esac
  done
  [ "$hit" = 1 ] && { core=1; why "$f (above the cards: the lookup code) -> core"; }
  for m in $mods; do add_mode "$m" "$f ($m card)"; done
}

labsh() {  # lab.sh: new scenarios, and scenarios whose mode_of answer changed
  local old new s
  old=$(git show "$base:lab.sh" 2>/dev/null)
  [ -z "$old" ] && { add $LABS; why "lab.sh -> every scenario (no copy at $base)"; return; }
  eval "$(echo "$old" | sed -n '/^mode_of() {/,/^}/p' | sed 's/^mode_of() {/old_mode_of() {/')"
  local olist; olist=" $(echo "$old" | sed -n 's/^for s in \${@:-\(.*\)}; do$/\1/p') "
  new=""
  for s in $LABS; do
    case "$olist" in *" $s "*) [ "$(old_mode_of "$s")" = "$(mode_of "$s")" ] && continue ;; esac
    new="$new $s"
  done
  add $new
  why "lab.sh -> scenarios that are new or now run in another mode:${new:- none} (also run tools/labsh_check.sh)"
}

classify() {
  local f="$1" m
  case "$f" in
    *.uid|*.import) classify "${f%.*}"; return ;;
  esac
  case "$f" in
    audio/music.txt|audio/music/*|scripts/music_lab.gd|scripts/ui/credits.gd|tools/add_music.sh) add music_pick; why "$f -> music_pick (music manifest / tracks / credits)" ;;
    *.md|docs/*|jobs/*|LICENSE*|.gitignore|.gitattributes|*.txt) why "$f -> nothing (docs)" ;;
    games/_template/*) why "$f -> nothing (the template only runs once tools/new_game.sh copies it)" ;;
    games/sentai/*) add_mode sentai "$f"; group "$f" "SENTAI with real clients: prematch_sentai_* (the yard runs them)" $(labs_where "prematch_sentai_*") ;;
    games/*/*) m=${f#games/}; m=${m%%/*}; add_mode "$m" "$f" ;;
    scripts/lobby/casino/*|scripts/lobby/casino.gd|scripts/lobby/casino_lab.gd|scripts/cards.gd) casino "$f" ;;
    scripts/lobby/casino_area.gd|scripts/lobby/casino_area_lab.gd) casino "$f"; group "$f" "the casino's area (yard doors, zones)" perf_yard perf_return unstuck_lobby music_pick ;;
    scripts/lobby/perf_area_lab.gd) group "$f" "yard perf checks" perf_yard perf_return ;;
    scripts/lobby/yard.gd|scripts/lobby/yard_lab.gd|scripts/lobby/toys.gd|scripts/lobby/courts.gd|scripts/lobby/throws.gd)
      group "$f" "yard: yard_* + walls_lobby + unstuck_lobby + lobby net smoke" $(labs_where "yard_*") walls_lobby unstuck_lobby net:lobby ;;
    scripts/lobby/part.gd) group "$f" "yard + casino + crown (the lobby parts)" $(labs_where "yard_*") crown walls_lobby unstuck_lobby; casino "$f" ;;
    scripts/lobby/titles.gd) group "$f" "crown, dunce cap: crown + lobby net smoke" $(labs_where "crown*") net:lobby ;;
    scripts/lobby/bots_board.gd) group "$f" "the yard's BOTS box: vote_towers + bots_off_* + yard walls + lobby net smoke" vote_towers walls_lobby unstuck_lobby net:lobby $(labs_where "bots_off_*") ;;
    scripts/lobby/*) fall="$fall $f" ;;
    scripts/modes/lobby.gd) add_mode lobby "$f" ;;
    scripts/modes/lab.gd|scripts/modes/lab_hands.gd) add_mode lab "$f" ;;
    scripts/modes/moving_day.gd) add_mode moving "$f" ;;
    scripts/modes/elevator.gd) add_mode elevator "$f" ;;
    scripts/modes/bomb_squad.gd) add_mode bombs "$f" ;;
    scripts/modes/cart_derby.gd) add_mode derby "$f" ;;
    scripts/modes/hot_tub_*.gd) add_mode hottub "$f" ;;
    scripts/modes/tape_bridge.gd) add_mode bridge "$f" ;;
    scripts/modes/firefighters.gd) add_mode fire "$f" ;;
    scripts/modes/tug_of_war.gd) add_mode tug "$f" ;;
    scripts/modes/neighbor_siege.gd) add_mode siege "$f" ;;
    scripts/modes/lunch_*.gd) add_mode lunch "$f" ;;
    scripts/modes/kart_race.gd|scripts/modes/kart/*) add_mode kart "$f" ;;
    scripts/modes/paintball.gd|scripts/modes/paintball/*) add_mode paintball "$f"; group "$f" "yard_paint (the yard's paintball toy)" yard_paint ;;
    scripts/modes/line_tower_wars.gd) add_mode ltw "$f" ;;
    scripts/modes/team_line_tower_wars.gd) add_mode tltw "$f" ;;
    scripts/ui/ltw_hud.gd|scripts/ui/ltw_race_card.gd|scripts/modes/ltw_races.gd) add_mode ltw "$f"; add_mode tltw "$f" ;;
    scripts/modes/round_mode.gd) core=1; add $(for g in $GAMES; do echo "game:$g"; done); why "$f -> core + every add-on game's check (their base class)" ;;
    scripts/intros.gd) intros ;;
    scripts/chat.gd|scripts/chat_lab.gd|scripts/voice.gd|scripts/voice_codec.gd|scripts/mic.gd|scripts/ui/chat_box.gd|scripts/ui/voice_*.gd)
      group "$f" "chat + voice: chat_* voice_* + lobby net smoke" $(labs_where "chat_*") $(labs_where "voice_*") net:lobby ;;
    scripts/smooth_lab.gd) group "$f" "smooth motion (120 fps client)" smooth_motion ;;
    scripts/mirror_lab.gd) group "$f" "the mirror's Body / Hats / Face / Back buttons on host + a client" mirror_looks ;;
    scripts/perf_probe.gd) group "$f" "perf labs: the yard's _process + nodes, the return-to-yard freeze" perf_yard perf_return perf_hud ;;
    scripts/bots.gd|scripts/bots_lab.gd) core=1; group "$f" "bots on / off in every mode: bots_*" $(labs_where "bots_*") ;;
    scripts/feel_lab.gd) group "$f" "the platformer feel in several modes" $(labs_where "feel_*") ;;
    scripts/cam_lab.gd) group "$f" "camera vs collider-less scenery" cam_block ;;
    scripts/kick.gd|scripts/kick_lab.gd) group "$f" "kick, votekick" kick votekick ;;
    scripts/bugs.gd|scripts/bugs_lab.gd|scripts/bug_log.gd|scripts/ui/bug_report.gd)
      group "$f" "bug report + UNSTUCK: bugreport_* unstuck_* + lobby net smoke" $(labs_where "bugreport_*") $(labs_where "unstuck_*") net:lobby ;;
    scripts/directory.gd|scripts/browser.gd|scripts/server/*)
      group "$f" "room manager / server app: bugreport_forward (the GUI itself has no lab)" bugreport_forward ;;
    scripts/wallet.gd) casino "$f"; group "$f" "shop + kick (lab file paths)" shop kick votekick ;;
    scripts/fake_lag.gd) group "$f" "fake lag: grab_lag_* red_tap throw_lag paintball_lag + lobby net smoke" $(labs_where "grab_lag_*") red_tap throw_lag paintball_lag net:lobby ;;
    scripts/wall_audit.gd) group "$f" "the wall audit in every mode" $(for m in $WALL_MODES; do walls_of "$m"; done) ;;
    scripts/hitbox_audit.gd) group "$f" "the collider vs mesh audit: hitbox_paintball_* paintball_hitbox_* hitbox_fit_*" $(labs_where "hitbox_paintball_*") $(labs_where "paintball_hitbox_*") $(labs_where "hitbox_fit_*") ;;
    scripts/model_hull.gd) add_mode paintball "$f"; group "$f" "fitted colliders in the other modes: hitbox_fit_*" $(labs_where "hitbox_fit_*") ;;   # (colliders from model meshes: paintball maps, houses / cars / trees elsewhere)
    scripts/procgen/*) group "$f" "procgen helpers: procgen_helpers + every procgen mode's seed labs (add yours here)" procgen_helpers lava_procgen lava_seed_net game:floor_is_lava deadline_box_start deadline_perk_shuffle deadline_perk_fixed game:deadline ph_procgen gn_procgen gn_seed_net sentai_procgen sentai_seed_net cc_procgen cc_seed_net game:critter_court bumper_procgen movers_procgen kart_procgen mow_procgen ;;   # (docs/designs/procgen.md)
    scripts/bot_brain.gd) group "$f" "bot helpers (docs/designs/bots.md): every *_bots lab + the add-ons whose bots use it" $(labs_where "*_bots") $(grep -l "bot_brain.gd" games/*/*.gd 2>/dev/null | cut -d/ -f2 | sort -u | sed 's/^/game:/') ;;
    scripts/records.gd|scripts/records_lab.gd) core=1; group "$f" "the records store (pre-match MORE): records + results_card" records results_card ;;
    scripts/registry.gd) core=1; add $(for g in $GAMES; do echo "game:$g"; done); why "$f -> core + every add-on game's check (it registers them)" ;;
    scripts/clips.gd|scripts/clip_lab.gd|tools/clips.sh|tools/clip_pack.py|clips/*)
      group "$f" "gameplay clips (scripts/clips.gd): clip_present" clip_present ;;
    scripts/ui/level_clip.gd) core=1; group "$f" "core + the clip player: clip_present + the map vote's level clips" clip_present pregame_map_kart pregame_map_keys ;;
    scripts/*.gd|scripts/*.gdshader|scripts/entities/*|scripts/ui/*|scripts/modes/mode.gd|main.tscn)
      core=1; why "$f -> core" ;;
    lab.sh) labsh ;;
    tools/net_smoke.sh) group "$f" "net smoke in every mode" $(for m in $NET_MODES; do echo "net:$m"; done) ;;
    tools/check_game.sh) group "$f" "every add-on game's check" $(for g in $GAMES; do echo "game:$g"; done) ;;
    tools/wall_audit.sh) group "$f" "the wall audit in every mode" $(for m in $WALL_MODES; do walls_of "$m"; done) ;;
    tools/hitbox_audit.sh) why "$f -> nothing (report tool; its labs are hitbox_paintball_* / hitbox_fit_*)" ;;
    tools/casino_smoke.sh) group "$f" "casino smoke" casino_smoke ;;
    tools/*) why "$f -> nothing (a tool the tests don't run; test runners: try them with --dry-run)" ;;
    audio/dl_*) add_mode deadline "$f" ;;   # (Deadline's own sounds: only Deadline plays them)
    audio/*|models/*) core=1; why "$f -> core (an asset: every mode loads assets)" ;;
    ui/levels/*) group "$f" "vote cards: vote vote_random + lobby net smoke" vote vote_random net:lobby ;;
    ui/clips/*) group "$f" "level preview clips (scripts/ui/level_clip.gd): the map vote labs" prematch_map_kart prematch_map_keys vote ;;
    ui/lunch/*) add_mode lunch "$f" ;;
    server/windows/*|export_presets.cfg) why "$f -> nothing (Windows launcher / export only)" ;;
    *) fall="$fall $f" ;;
  esac
}

full_jobs() {
  add $LABS $(for m in $WALL_MODES; do walls_of "$m"; done) $(for g in $GAMES; do echo "game:$g"; done) \
    $(for m in $NET_MODES; do echo "net:$m"; done) casino_smoke
}

if [ "$full" = 1 ]; then
  echo "test_changed: --full"
else
  echo "test_changed: files changed since ${base:-?}$([ "$given" = 1 ] && echo " (given with --files)"):"
  for f in $files; do classify "$f"; done
  printf '%s' "$WHY"
  [ -n "$fall" ] && { echo "  unknown to the mapping:$fall -> FULL SUITE (add them to tools/test_changed.sh classify)"; full=1; }
fi
if [ "$full" = 1 ]; then
  JOBS_OUT=""; full_jobs
  export NET_SECS="${NET_SECS:-50}" NET_BOTS="${NET_BOTS:-3}"
elif [ "$core" = 1 ]; then
  echo "  core -> lab-mode scenarios (control feel) + $CORE_EXTRA + net smoke in every mode (30 s, 1 bot)"
  add $(labs_of_mode lab) $CORE_EXTRA $(for m in $NET_MODES; do echo "net:$m"; done)
fi
jobs=$(printf '%s\n' $JOBS_OUT | awk 'NF && !seen[$0]++')
if [ -z "$jobs" ]; then echo "nothing to run"; exit 0; fi
exec tools/lab_parallel.sh "${pass[@]}" $jobs
