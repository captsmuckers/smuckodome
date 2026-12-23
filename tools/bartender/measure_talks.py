#!/usr/bin/env python3
"""Variety and made-up history in `bartender-cli talks --out` files: measure_talks.py FILE.tsv... [--claims] [--pairs BEFORE.tsv AFTER.tsv N]

Variety is counted as a player at the bar hears it, over the lines in order: an opening (first two words, drinks skipped) or a
three-word phrase that came in the last 20 lines, pet names and leaned-on words per 100 lines.
--claims prints every calm line that may tell the player something about their own past, for a person to judge (the count itself is
only how many to read). --pairs prints N answers to the same questions from two runs, picked at random with a fixed seed."""
import collections, random, re, sys

DRINKS = set("suds pacifico bubbly swamp juice hot sauce shot moon milk grandma water coffee pickle beer the".split())
SMALL = set("a an the and or but so of to in on at for with it it's its is was be are you your you're i i'm my me that that's this what if do don't not no just than then have has can can't will as like one".split())
PETS = r"\b(darling|sweetheart|sweetie|handsome|gorgeous|honey|babe|my dear)\b"
LEAN = "still always already never bold eager chips luck losing lose lost bet bets chasing ghosts shadows moon midnight edge".split()
CLAIM = re.compile(r"\b(you've|you'd|you had|you were|you did|you didn't|you said|you told|you asked|you ordered|you keep|you kept|you always|you never|you left|you lost|you won|you spent|you owe\w*|you came|you tried"
    r"|you spilled|you forgot|back|again|already|still|since|usual|yesterday|ago|in a row|last \w+|(?:first|second|third) (?:drink|bet|round|time|shot|pour|one)|i've seen|i've watched|i saw|used to|remember"
    r"|your (?:ex|wife|husband|mother|friends?|losses|bets?|debts?)|who's (?:already|just|never|been)|\w+ chips?|\w+ left)\b", re.I)


def rows(path):
    for l in open(path, encoding="utf-8"):
        r = l.rstrip("\n").split("\t")
        if len(r) >= 11:
            yield r


def words(s):
    return [w for w in re.findall(r"[a-z']+", s.lower().replace("’", "'")) if w not in DRINKS]


def measure(paths):
    n = op = tri = scripted = retries = 0
    pets, lean, opens, phrases = (collections.Counter() for _ in range(4))
    for p in paths:
        last = []
        for r in rows(p):
            w = words(r[6])
            o = " ".join(w[:2])
            t = {" ".join(w[i:i + 3]) for i in range(len(w) - 2) if not all(x in SMALL for x in w[i:i + 3])}
            n += 1
            scripted += r[10] != ""
            retries += int(r[8] or 0)
            op += any(o == a for a, _ in last)
            tri += any(t & b for _, b in last)
            opens[o] += 1
            phrases.update(t)
            pets.update(x.lower() for x in re.findall(PETS, r[6], re.I))
            lean.update(x for x in set(re.findall(r"[a-z']+", r[6].lower())) if x in LEAN)
            last = (last + [(o, t)])[-20:]
    pc = lambda x: "%.1f" % (100.0 * x / max(1, n))
    print("%d lines: opening heard in the last 20 lines %s%%, three-word phrase %s%%, pet names %s per 100, scripted %s%%, retries %s per 100" % (n, pc(op), pc(tri), pc(sum(pets.values())), pc(scripted), pc(retries)))
    print("  leaned on, per 100:", ", ".join("%s %s" % (k, pc(v)) for k, v in lean.most_common(12)))
    print("  openings:", ", ".join("%s x%d" % (k, v) for k, v in opens.most_common(8)))
    print("  phrases:", ", ".join("%s x%d" % (k, v) for k, v in phrases.most_common(12) if v > 2))


def main(a):
    if "--pairs" in a:
        i = a.index("--pairs")
        b, c = list(rows(a[i + 1])), list(rows(a[i + 2]))
        for k in sorted(random.Random(2026).sample(range(min(len(b), len(c))), int(a[i + 3]))):
            print("%s\n  before: %s\n  after:  %s" % (b[k][2], b[k][6], c[k][6]))
        return
    paths = [x for x in a if not x.startswith("--")]
    measure(paths)
    if "--claims" in a:
        k = 0
        for p in paths:
            for r in rows(p):
                if r[4] != "annoyed" and r[10] == "" and CLAIM.search(r[6]):
                    k += 1
                    print("%d. [%s] %s -> %s" % (k, r[4], r[2], r[6]))


main(sys.argv[1:])
