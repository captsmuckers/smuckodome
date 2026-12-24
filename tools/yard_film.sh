#!/usr/bin/env bash
# THE YARD's pictures by a script (App/Yard/YardFilm.cs has the script's format): a --host client of
# port/unity/Builds/LinuxClient under its own Xvfb, no GPU needed, its own settings folder.
# Usage: LAB_PORT=7970 tools/yard_film.sh SCRIPT [extra client args]
#   JOIN=127.0.0.1:7970: a player who joins the host already running there (that one with --yard-live)
#   CLI=client  SIZE=1280x720  DISPLAY_N=95  TIMEOUT=3600  LOG=/path
set -u
REPO="$(cd "$(dirname "$0")/.." && pwd)"
CLI="${CLI:-$REPO/port/unity/Builds/LinuxClient/SmuckoDome.x86_64}"
SCRIPT=${1:?usage: yard_film.sh SCRIPT}; shift
PORT=${LAB_PORT:?set LAB_PORT}
if (( PORT < 7800 || PORT > 8079 )); then echo "LAB_PORT must be 7800-8079" >&2; exit 2; fi
SIZE=${SIZE:-1280x720}; DN=${DISPLAY_N:-95}
[ -x "$CLI" ] || { echo "no client at $CLI" >&2; exit 1; }
[ -e /tmp/.X11-unix/X$DN ] && { echo "display :$DN is taken" >&2; exit 1; }
TMP=$(mktemp -d "${TMPDIR:-/tmp}/yard_film.XXXXXX"); LOG=${LOG:-$TMP/client.log}
Xvfb :$DN -screen 0 "${SIZE}x24" -nolisten tcp >/dev/null 2>&1 & X=$!
trap 'kill $X 2>/dev/null; rm -rf "$TMP/cfg"' EXIT
sleep 2
# (no window manager in there: nobody gives the game's window the keyboard, and a window without focus takes no clicks. X does it)
DISPLAY=:$DN python3 -I - <<'PY' &
import ctypes as c, time
x = c.CDLL("libX11.so.6")
x.XOpenDisplay.restype = c.c_void_p
x.XDefaultRootWindow.restype = c.c_ulong
x.XDefaultRootWindow.argtypes = [c.c_void_p]
x.XQueryTree.argtypes = [c.c_void_p, c.c_ulong] + [c.c_void_p] * 4
x.XSetInputFocus.argtypes = [c.c_void_p, c.c_ulong, c.c_int, c.c_ulong]
x.XSync.argtypes = [c.c_void_p, c.c_int]
x.XGetInputFocus.argtypes = [c.c_void_p, c.c_void_p, c.c_void_p]
h = c.CFUNCTYPE(c.c_int, c.c_void_p, c.c_void_p)(lambda *a: 0)
x.XSetErrorHandler(h)
d = x.XOpenDisplay(None)
root = x.XDefaultRootWindow(d)
for _ in range(3600):
    r, p, k, n = c.c_ulong(), c.c_ulong(), c.POINTER(c.c_ulong)(), c.c_uint()
    x.XQueryTree(d, root, c.byref(r), c.byref(p), c.byref(k), c.byref(n))
    if n.value:
        f, rv = c.c_ulong(), c.c_int()
        x.XGetInputFocus(d, c.byref(f), c.byref(rv))
        if f.value != k[n.value - 1]:
            x.XSetInputFocus(d, k[n.value - 1], 1, 0)
            x.XSync(d, 0)
    time.sleep(1)
PY
F=$!
trap 'kill $X $F 2>/dev/null; rm -rf "$TMP/cfg"' EXIT
DISPLAY=:$DN PULSE_SERVER=unix:/nonexistent XDG_CONFIG_HOME="$TMP/cfg" timeout "${TIMEOUT:-3600}" "$CLI" -screen-width "${SIZE%x*}" -screen-height "${SIZE#*x}" -screen-fullscreen 0 \
	-logFile "$LOG" -- $([ -n "${JOIN:-}" ] && echo "--join=$JOIN" || echo "--host --port=$PORT --mode=lobby") --name="${NAME:-Smucko}" --no-intro --bartender=off --mute --no-update --yard-film="$SCRIPT" "$@" >/dev/null 2>&1
echo "exit $?  log $LOG"
grep -h "YardFilm:" "$LOG"
grep -hE "Exception|error CS" "$LOG" | cut -c1-200 | sort | uniq -c | sort -rn | head -5
