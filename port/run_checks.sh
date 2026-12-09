#!/usr/bin/env bash
# The gate for the Unity-port pure-logic library (port/HARNESS.md).
#   port/run_checks.sh                 build + all tests
#   port/run_checks.sh Blackjack       only test classes whose full name contains "Blackjack" (quick loop)
#   port/run_checks.sh --locked        also fail if port/golden, port/tests, tools/port_export*, the build files
#                                      or this script differ from git HEAD (overnight runner: a task may never edit the spec)
# Prints one line per test class, the first failures in full, then RESULT. Exit 0 only if everything passed.
set -uo pipefail
PORT="$(cd "$(dirname "$0")" && pwd)"
REPO="$(dirname "$PORT")"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"
[ -x "$DOTNET" ] || DOTNET="$(command -v dotnet || true)"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

locked=0
filter=""
for a in "$@"; do
	case "$a" in
		--locked) locked=1 ;;
		-h|--help) sed -n '2,8p' "$0"; exit 0 ;;
		*) filter="$a" ;;
	esac
done

fail=0
say() { printf '%s\n' "$*"; }

# 1. Static: port/core is engine-free (no UnityEngine/UnityEditor/Godot in code; comments are fine), no build output.
static_out="$(python3 - "$PORT/core" <<'EOF'
import os, re, sys
root = sys.argv[1]
bad = re.compile(r'\b(UnityEngine|UnityEditor|Godot|GodotSharp)\b')
strip = re.compile(r'//[^\n]*|/\*.*?\*/|@?"(?:\\.|[^"\\\n])*"', re.S)
for d, _, files in os.walk(root):
    for f in files:
        if not f.endswith('.cs'):
            continue
        p = os.path.join(d, f)
        code = strip.sub('""', open(p, encoding='utf-8').read())
        for n, line in enumerate(code.split('\n'), 1):
            m = bad.search(line)
            if m:
                print(f"{os.path.relpath(p, os.path.dirname(root))}:{n}: references {m.group(1)}")
EOF
)"
if [ -n "$static_out" ]; then
	say "FAIL  static: port/core must not use UnityEngine/UnityEditor/Godot:"
	say "$static_out" | sed 's/^/      /'
	fail=1
fi
if find "$PORT/core" \( -name bin -o -name obj \) -type d | grep -q .; then
	say "FAIL  static: bin/ or obj/ inside port/core (build only through port/dotnet)"
	fail=1
fi
if [ "$locked" = 1 ]; then
	# The spec is read-only for a port task: expected data, every test, the exporters, the build files and this gate.
	locked_paths=(port/golden port/tests tools/port_export.gd tools/port_export.sh tools/port_export
		port/dotnet/SmuckoDome.Core.csproj port/dotnet/SmuckoDome.Core.Tests.csproj port/dotnet/Directory.Build.props
		port/dotnet/.gitignore port/SmuckoDome.Port.sln port/run_checks.sh)
	if ! git -C "$REPO" diff --quiet HEAD -- "${locked_paths[@]}" \
		|| [ -n "$(git -C "$REPO" ls-files --others --exclude-standard -- "${locked_paths[@]}")" ]; then
		say "FAIL  locked: tests, golden data, exporters, build files or run_checks.sh changed (they are read-only; undo with: git checkout HEAD -- <file>, delete new files there):"
		git -C "$REPO" status --short -- "${locked_paths[@]}" | sed 's/^/      /'
		fail=1
	fi
fi
[ "$fail" = 0 ] && say "PASS  static: port/core is engine-free"
# Golden cases no test reads (a warning, not a failure: the test may not be written yet).
for f in "$PORT"/golden/*/*.json; do
	[ -e "$f" ] || continue
	c="$(basename "$f" .json)"; a="$(basename "$(dirname "$f")")"
	grep -rqF "\"$a\", \"$c\"" "$PORT/tests" || say "WARN  golden/$a/$c.json is not used by any test (Golden.Run(\"$a\", \"$c\", ...))"
done

# 2. Build (errors printed in full: file(line,col): error CSxxxx: message).
build_log="$(mktemp)"
if ! "$DOTNET" build "$PORT/dotnet/SmuckoDome.Core.Tests.csproj" -nologo -clp:NoSummary -v:q >"$build_log" 2>&1; then
	say "FAIL  build:"
	grep -E 'error|Error' "$build_log" | sed "s#$PORT/##" | sort -u | head -40 | sed 's/^/      /'
	rm -f "$build_log"
	say "RESULT: FAIL (does not compile)"
	exit 1
fi
warn="$(grep -cE ': warning ' "$build_log" || true)"
rm -f "$build_log"
say "PASS  build ($warn warnings)"

# 3. Tests -> TRX -> one line per class.
res="$PORT/dotnet/TestResults"
rm -rf "$res"; mkdir -p "$res"
args=(test "$PORT/dotnet/SmuckoDome.Core.Tests.csproj" --no-build -nologo --logger "trx;LogFileName=checks.trx" --results-directory "$res")
[ -n "$filter" ] && args+=(--filter "FullyQualifiedName~$filter")
"$DOTNET" "${args[@]}" >"$res/test.log" 2>&1
trx="$res/checks.trx"
if [ ! -f "$trx" ]; then
	say "FAIL  tests: no results (test host crashed?):"
	tail -30 "$res/test.log" | sed 's/^/      /'
	say "RESULT: FAIL"
	exit 1
fi
python3 - "$trx" "$fail" <<'EOF'
import sys, xml.etree.ElementTree as ET
from collections import OrderedDict
ns = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
root = ET.parse(sys.argv[1]).getroot()
static_fail = sys.argv[2] == '1'
cls = {}
for d in root.iterfind('.//t:UnitTest', ns):
    tm = d.find('t:TestMethod', ns)
    cls[d.get('id')] = (tm.get('className').replace('SmuckoDome.Core.Tests.', ''), tm.get('name'))
by = OrderedDict()
fails = []
for r in root.iterfind('.//t:UnitTestResult', ns):
    c, name = cls.get(r.get('testId'), ('?', r.get('testName')))
    s = by.setdefault(c, {'pass': 0, 'total': 0, 'failed': []})
    s['total'] += 1
    if r.get('outcome') == 'Passed':
        s['pass'] += 1
    else:
        s['failed'].append(name)
        msg = r.find('.//t:Message', ns)
        fails.append((c + '.' + name, r.get('outcome'), (msg.text or '').strip() if msg is not None else ''))
total = sum(s['total'] for s in by.values())
passed = sum(s['pass'] for s in by.values())
for c in sorted(by):
    s = by[c]
    ok = s['pass'] == s['total']
    extra = '' if ok else '  failed: ' + ', '.join(s['failed'])
    print(f"{'PASS' if ok else 'FAIL'}  {c}  {s['pass']}/{s['total']}{extra}")
for name, outcome, msg in fails[:5]:
    lines = msg.split('\n')
    print(f"\n---- {name} ({outcome})")
    print('\n'.join(lines[:25]) + ('\n  ...' if len(lines) > 25 else ''))
if len(fails) > 5:
    print(f"\n({len(fails) - 5} more failing tests not shown)")
good = total > 0 and passed == total and not static_fail
print(f"\nRESULT: {'PASS' if good else 'FAIL'} ({passed}/{total} tests in {len(by)} classes)")
sys.exit(0 if good else 1)
EOF
