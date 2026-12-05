#!/usr/bin/env python3
"""Floor Is Lava procedural towers: bot climbs on many seeds, against the classic tower.

  LAB_PORT=7810 tools/fil_sweep.py [-n 24] [-j 3] [--seeds 11,22,...] [--json out.json]

For the classic tower (seed 0) and N generated seeds, each run headless on its own port (LAB_PORT, +2, +4 ...):
  lava_routes  one bot on every route of every floor (hatches open, no lava): did each make it, how long
  lava_climb   a whole match, 8 bots: how far they got, how long each floor took from its hatches opening
               to the median bot standing on the next floor, where bots were toasted
Prints a table per seed, the averages (generated vs classic) and every floor where bots got stuck: a route
no bot could climb, or a floor that lost 3+ bots in the match. The validator side (200 seeds, no building) is
the lava_procgen lab. Ports stay in LAB_PORT .. LAB_PORT+2*(j-1); never point this at 9960-9980.
"""
import argparse
import json
import os
import statistics
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from queue import Queue

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NF = 7


def run(lab, seed, port):
    cmd = ["timeout", "400", "godot", "--headless", "--path", ROOT, "--fixed-fps", "60", "--", "--host",
           "--port=%d" % port, "--name=Sweep", "--mode=floor_is_lava", "--lab=" + lab, "--fil-seed=%d" % seed]
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True)
    out = p.stdout + p.stderr
    line = next((l for l in out.splitlines() if l.startswith("LAB " + lab + " ")), None)
    errs = sorted({l.strip() for l in out.splitlines() if "SCRIPT ERROR" in l})
    d = json.loads(line[len("LAB " + lab + " "):]) if line else {"FAIL": "no LAB line"}
    d["_secs"] = round(time.time() - t0, 1)
    if errs:
        d["_errors"] = errs[:3]
    return d


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("-n", type=int, default=24, help="generated seeds (default 24)")
    ap.add_argument("-j", type=int, default=3, help="parallel runs (default 3)")
    ap.add_argument("--seeds", default="", help="comma-separated seeds instead of -n")
    ap.add_argument("--json", default="", help="write every result here")
    a = ap.parse_args()
    base = int(os.environ.get("LAB_PORT", "7810"))
    if base < 7800 or base + 2 * (a.j - 1) > 7899:
        sys.exit("LAB_PORT %d..%d is outside the lab range 7800-7899" % (base, base + 2 * (a.j - 1)))
    seeds = [int(s) for s in a.seeds.split(",") if s] or [(5003 + i * 104729) % 999983 + 1 for i in range(a.n)]
    jobs = [(lab, s) for s in [0] + seeds for lab in ("lava_routes", "lava_climb")]
    ports = Queue()
    for w in range(a.j):
        ports.put(base + 2 * w)

    def work(job):
        port = ports.get()
        try:
            r = run(job[0], job[1], port)
        finally:
            ports.put(port)
        print("  %-12s seed %-7d %5.1fs %s" % (job[0], job[1], r["_secs"], "FAIL " + str(r["FAIL"]) if "FAIL" in r else "ok"), flush=True)
        return job, r

    print("fil_sweep: classic + %d seeds, %d runs, %d at a time (ports %d..%d)" % (len(seeds), len(jobs), a.j, base, base + 2 * (a.j - 1)))
    t0 = time.time()
    with ThreadPoolExecutor(a.j) as ex:
        res = dict(ex.map(work, jobs))
    print("done in %.0f s\n" % (time.time() - t0))

    def stats(seedset):
        out = {"routes_ok": 0, "routes": 0, "roof": [], "median_floor": [], "len": [], "climb": [[] for _ in range(NF)],
               "lost": [[] for _ in range(NF)], "route_worst": [[] for _ in range(NF)], "winners": []}
        for s in seedset:
            r = res[("lava_routes", s)]
            out["routes"] += int(r.get("routes", 22))
            out["routes_ok"] += int(r.get("made_it", 0))
            for k, w in enumerate(r.get("worst_s", [])[:NF]):
                if w < 90:
                    out["route_worst"][k].append(w)
            c = res[("lava_climb", s)]
            up = c.get("up", [])
            n = int(c.get("players", 8))
            if up:
                out["roof"].append(up[NF - 1] / n)
                prev = n
                for k in range(NF):
                    out["lost"][k].append(prev - up[k])
                    prev = up[k]
            out["median_floor"].append(c.get("median_floor", 0))
            out["len"].append(c.get("len_s", 0))
            out["winners"].append(c.get("winners", 0))
            for k, v in enumerate(c.get("climb_s", [])[:NF]):
                if v >= 0:
                    out["climb"][k].append(v)
        return out

    def mean(x):
        return round(statistics.mean(x), 1) if x else None

    cl = stats([0])
    gen = stats(seeds)
    print("%-28s %-30s %s" % ("", "classic (seed 0)", "generated (%d seeds)" % len(seeds)))
    print("%-28s %-30s %s" % ("routes climbed by a bot", "%d/%d" % (cl["routes_ok"], cl["routes"]), "%d/%d (%.1f%%)" % (gen["routes_ok"], gen["routes"], 100.0 * gen["routes_ok"] / max(gen["routes"], 1))))
    print("%-28s %-30s %s" % ("bots on the roof (match)", "%.0f%%" % (100 * mean(cl["roof"] or [0])), "%.0f%%" % (100 * statistics.mean(gen["roof"] or [0]))))
    print("%-28s %-30s %s" % ("median floor reached", mean(cl["median_floor"]), mean(gen["median_floor"])))
    print("%-28s %-30s %s" % ("match length (s)", mean(cl["len"]), mean(gen["len"])))
    print("%-28s %-30s %s" % ("climb s per floor (match)", [mean(x) for x in cl["climb"]], [mean(x) for x in gen["climb"]]))
    print("%-28s %-30s %s" % ("slowest route s per floor", [mean(x) for x in cl["route_worst"]], [mean(x) for x in gen["route_worst"]]))
    print("%-28s %-30s %s" % ("bots lost per floor (match)", [mean(x) for x in cl["lost"]], [mean(x) for x in gen["lost"]]))
    print("\nstuck:")
    any_stuck = False
    for s in [0] + seeds:
        r = res[("lava_routes", s)]
        if "FAIL" in r:
            any_stuck = True
            print("  seed %d routes: %s" % (s, r["FAIL"]))
        c = res[("lava_climb", s)]
        up = c.get("up", [])
        prev = int(c.get("players", 8))
        for k in range(min(len(up), NF)):
            if prev - up[k] >= 3:
                any_stuck = True
                print("  seed %d match: floor %d lost %d of %d bots (toasted there: %s)" % (s, k + 1, prev - up[k], prev, c.get("toasted_on", [])[k:k + 1]))
            prev = up[k]
        for e in r.get("_errors", []) + c.get("_errors", []):
            any_stuck = True
            print("  seed %d: %s" % (s, e))
    if not any_stuck:
        print("  none")
    if a.json:
        with open(a.json, "w") as f:
            json.dump({"%s:%d" % k: v for k, v in res.items()}, f, indent=1)


if __name__ == "__main__":
    main()
