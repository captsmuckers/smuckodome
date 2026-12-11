#!/usr/bin/env bash
# The gate for Unity-port PC cards (port/PHASE4.md P4-S-RUN-01): Unity PlayMode tests for one test class, judged
# from the NUnit XML, in the dotnet gate's format (port/run_checks.sh).
#   tools/unity_gate.sh ProfileLabTests            run the PlayMode tests whose name matches (Unity -testFilter: a
#                                                  class name, a full name, or a regex such as "A|B")
#   tools/unity_gate.sh --locked ProfileLabTests   also FAIL if port/tests, port/golden,
#                                                  port/unity/Assets/SmuckoDome/Tests or this script differ from git
#                                                  HEAD (a local model may not edit its own tests)
#   UNITY=/path/to/Unity  TIMEOUT=1800  tools/unity_gate.sh ...
# Prints one PASS/FAIL line per test class, the first failures in full (message + top of the stack), compile errors
# when it doesn't compile, and last one line:  GATE <filter> PASS|FAIL <passed>/<total>
# Exit 0 only on PASS (at least one test ran, all passed, not locked-out). Runs headless (-batchmode -nographics);
# tests take every port from LAB_PORT .. LAB_PORT+19 (Tests/PlayMode/LabPort.cs; unset = 7850, the VM's Unity range
# 7850-7869; the PC sets LAB_PORT=7800). 7870-7899 is for the VM's Godot labs. Never run it while another Unity has port/unity open, or during a Godot release test.
set -uo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$REPO/port/unity"
UNITY="${UNITY:-$(command -v Unity || echo "$HOME/Unity/Hub/Editor/6000.3.30f1/Editor/Unity")}"
TIMEOUT="${TIMEOUT:-1800}"

locked=0
filter=""
for a in "$@"; do
	case "$a" in
		--locked) locked=1 ;;
		-h|--help) sed -n '2,13p' "$0"; exit 0 ;;
		*) filter="$a" ;;
	esac
done
if [ -z "$filter" ]; then
	echo "usage: tools/unity_gate.sh [--locked] <TestClass>" >&2
	exit 2
fi
say() { printf '%s\n' "$*"; }
gate() { say "GATE $filter $1 $2"; exit "$3"; }

fail=0
if [ "$locked" = 1 ]; then
	locked_paths=(port/tests port/golden port/unity/Assets/SmuckoDome/Tests tools/unity_gate.sh)
	if ! git -C "$REPO" diff --quiet HEAD -- "${locked_paths[@]}" \
		|| [ -n "$(git -C "$REPO" ls-files --others --exclude-standard -- "${locked_paths[@]}")" ]; then
		say "FAIL  locked: tests, golden data or unity_gate.sh changed (they are read-only; undo with: git checkout HEAD -- <file>, delete new files there):"
		git -C "$REPO" status --short -- "${locked_paths[@]}" | sed 's/^/      /'
		fail=1
	fi
fi
if [ ! -x "$UNITY" ]; then
	say "FAIL  no Unity editor at $UNITY (set UNITY=)"
	gate FAIL 0/0 1
fi
if [ -e "$PROJ/Temp/UnityLockfile" ] && pgrep -f "Editor/Unity .*-projectPath" >/dev/null 2>&1; then
	say "FAIL  another Unity has port/unity open (wait for it: one Unity per project)"
	gate FAIL 0/0 1
fi

out="$(mktemp -d /tmp/unity_gate.XXXXXX)"
xml="$out/results.xml"
log="$out/unity.log"
timeout "$TIMEOUT" "$UNITY" -batchmode -nographics -projectPath "$PROJ" -runTests -testPlatform PlayMode \
	-testFilter "$filter" -testResults "$xml" -logFile "$log" >/dev/null 2>&1
rc=$?

if [ ! -s "$xml" ]; then
	if grep -q "error CS" "$log" 2>/dev/null; then
		say "FAIL  build:"
		grep -hE "error CS[0-9]+" "$log" | sed "s#$PROJ/##" | sort -u | head -40 | sed 's/^/      /'
	elif [ "$rc" = 124 ]; then
		say "FAIL  timed out after ${TIMEOUT}s (log: $log)"
	else
		say "FAIL  no test results (Unity exit $rc; log: $log):"
		grep -vE "^\s*$|memorysetup|^\s+\"" "$log" 2>/dev/null | tail -15 | sed 's/^/      /'
	fi
	gate FAIL 0/0 1
fi

python3 - "$xml" "$fail" "$filter" <<'EOF'
import sys, xml.etree.ElementTree as ET
from collections import OrderedDict
root = ET.parse(sys.argv[1]).getroot()
locked_fail = sys.argv[2] == '1'
flt = sys.argv[3]
by = OrderedDict()
fails = []
for tc in root.iter('test-case'):
    full = tc.get('fullname') or tc.get('name')
    name = tc.get('name')
    cls = tc.get('classname') or full.rsplit('.', 1)[0]
    cls = cls.replace('SmuckoDome.Tests.PlayMode.', '').replace('SmuckoDome.Tests.', '')
    res = tc.get('result')
    if res in ('Skipped', 'Ignored') or tc.get('runstate') in ('Ignored', 'Skipped'):
        continue
    s = by.setdefault(cls, {'pass': 0, 'total': 0, 'failed': []})
    s['total'] += 1
    if res == 'Passed':
        s['pass'] += 1
    else:
        s['failed'].append(name)
        msg = tc.find('./failure/message')
        st = tc.find('./failure/stack-trace')
        text = (msg.text or '').strip() if msg is not None else ''
        stack = (st.text or '').strip() if st is not None else ''
        fails.append((cls + '.' + name, res, text, stack))
total = sum(s['total'] for s in by.values())
passed = sum(s['pass'] for s in by.values())
for c in sorted(by):
    s = by[c]
    ok = s['pass'] == s['total']
    extra = '' if ok else '  failed: ' + ', '.join(s['failed'])
    print(f"{'PASS' if ok else 'FAIL'}  {c}  {s['pass']}/{s['total']}{extra}")
if total == 0:
    print(f"FAIL  no test matched \"{flt}\" (a class name, a full name or a regex)")
for name, outcome, msg, stack in fails[:5]:
    lines = msg.split('\n')
    print(f"\n---- {name} ({outcome})")
    print('\n'.join(lines[:25]) + ('\n  ...' if len(lines) > 25 else ''))
    st = [l for l in stack.split('\n') if 'SmuckoDome' in l][:4]
    if st:
        print('\n'.join('  ' + l.strip() for l in st))
if len(fails) > 5:
    print(f"\n({len(fails) - 5} more failing tests not shown)")
good = total > 0 and passed == total and not locked_fail
print(f"GATE {flt} {'PASS' if good else 'FAIL'} {passed}/{total}")
sys.exit(0 if good else 1)
EOF
