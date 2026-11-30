# Resolve a lab.sh merge conflict on the scenario list: keep ours, append theirs' new scenarios.
import re, sys
p = sys.argv[1] if len(sys.argv) > 1 else "lab.sh"
s = open(p).read()
m = re.search(r"<<<<<<< [^\n]*\n(.*?)\n=======\n(.*?)\n>>>>>>> [^\n]*\n", s, re.S)
if not m:
    sys.exit("no conflict")
lst = lambda l: re.search(r"\$\{@:-(.*)\}; do", l).group(1).split()
h, t = lst(m.group(1)), lst(m.group(2))
# Retired scenarios: an older branch's list still carries them; never bring them back.
RETIRED = {"bumper_vote", "ltw_menu"}
extra = [x for x in t if x not in h and x not in RETIRED]
h = [x for x in h if x not in RETIRED]
s = s[:m.start()] + m.group(1).replace(" ".join(lst(m.group(1))), " ".join(h + extra)) + "\n" + s[m.end():]
assert "<<<<<<<" not in s
open(p, "w").write(s)
print("added:", extra)
