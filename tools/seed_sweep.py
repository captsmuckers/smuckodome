#!/usr/bin/env python3
"""Run a procedural mode's labs over many seeds and compare them with the classic level (seed 0).

  tools/seed_sweep.py --mode=floor_is_lava --labs=lava_routes,lava_climb (--seeds=11,22 | -n 24) [-j 3]
                      [--port=7810] [--seed-flag=level] [--json out.json] [--timeout=400] [--no-classic]

Each (lab, seed) runs headless on its own port (--port or LAB_PORT, then +2, +4 ...; 7800-7899 only, never the
prod 9960-9980) as `godot --headless ... --host --mode=MODE --lab=LAB --level-seed=N` (--seed-flag=fil gives
--fil-seed=N). The `LAB <lab> {json}` line of each run is parsed. The report, per lab:
  - every numeric field (nested dicts flattened to a.b, bools as 0/1, lists of numbers as their mean "x[]"):
    seed 0's value, then the mean / min / max over the generated seeds;
  - failing runs: "ok": false, "pass": false, a FAIL field, no LAB line, or a SCRIPT ERROR (first 3 kept).
Exit status 1 if any generated-seed run failed. Seed 0 is the baseline (scripts/procgen/level_seed.gd: 0 =
the classic level). Default seeds are a fixed spread, so two sweeps compare. Guide: docs/designs/procgen.md.
As a module: sweep(...) -> {(lab, seed): dict}; tools/fil_sweep.py builds its FIL table on it.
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


def default_seeds(n):
    return [(5003 + i * 104729) % 999983 + 1 for i in range(n)]


def check_ports(base, j):
    top = base + 2 * (j - 1)
    if base < 7800 or top > 7899:
        sys.exit("ports %d..%d are outside the lab range 7800-7899" % (base, top))
    return [base + 2 * w for w in range(j)]


def run(mode, lab, seed, port, seed_flag="level", timeout=400, extra=()):
    cmd = ["timeout", str(timeout), "godot", "--headless", "--path", ROOT, "--fixed-fps", "60", "--", "--host",
           "--port=%d" % port, "--name=Sweep", "--mode=" + mode, "--lab=" + lab, "--%s-seed=%d" % (seed_flag, seed)]
    cmd += list(extra)
    t0 = time.time()
    p = subprocess.run(cmd, capture_output=True, text=True)
    out = p.stdout + p.stderr
    line = next((l for l in out.splitlines() if l.startswith("LAB " + lab + " ")), None)
    errs = sorted({l.strip() for l in out.splitlines() if "SCRIPT ERROR" in l})
    try:
        d = json.loads(line[len("LAB " + lab + " "):]) if line else {"FAIL": "no LAB line"}
    except ValueError:
        d = {"FAIL": "bad LAB json"}
    if not isinstance(d, dict):
        d = {"value": d}
    d["_secs"] = round(time.time() - t0, 1)
    if errs:
        d["_errors"] = errs[:3]
    return d


def failed(d):
    return "FAIL" in d or d.get("ok") is False or d.get("pass") is False or bool(d.get("_errors"))


def sweep(mode, labs, seeds, ports, seed_flag="level", timeout=400, extra=(), classic=True, quiet=False):
    """Every lab on seed 0 (if classic) and every seed; returns {(lab, seed): result dict}."""
    all_seeds = ([0] if classic and 0 not in seeds else []) + list(seeds)
    jobs = [(lab, s) for s in all_seeds for lab in labs]
    q = Queue()
    for p in ports:
        q.put(p)

    def work(job):
        port = q.get()
        try:
            r = run(mode, job[0], job[1], port, seed_flag, timeout, extra)
        finally:
            q.put(port)
        if not quiet:
            why = r.get("FAIL") or ("ok false" if r.get("ok") is False or r.get("pass") is False else "") or \
                (r["_errors"][0] if r.get("_errors") else "")
            print("  %-16s seed %-7d %6.1fs %s" % (job[0], job[1], r["_secs"], "FAIL " + str(why) if failed(r) else "ok"), flush=True)
        return job, r

    if not quiet:
        print("seed_sweep: %s, labs %s, %d seeds%s, %d runs, %d at a time (ports %s)" % (
            mode, ",".join(labs), len(seeds), " + classic" if classic else "", len(jobs), len(ports), " ".join(map(str, ports))))
    t0 = time.time()
    with ThreadPoolExecutor(len(ports)) as ex:
        res = dict(ex.map(work, jobs))
    if not quiet:
        print("done in %.0f s\n" % (time.time() - t0))
    return res


def flatten(d, pre=""):
    out = {}
    for k, v in d.items():
        if str(k).startswith("_"):
            continue
        key = pre + str(k)
        if isinstance(v, bool):
            out[key] = float(v)
        elif isinstance(v, (int, float)):
            out[key] = float(v)
        elif isinstance(v, dict):
            out.update(flatten(v, key + "."))
        elif isinstance(v, list) and v and all(isinstance(x, (int, float)) and not isinstance(x, bool) for x in v):
            out[key + "[]"] = float(statistics.mean(v))
    return out


def fmt(x):
    return "-" if x is None else ("%d" % x if float(x).is_integer() and abs(x) < 1e9 else "%.2f" % x)


def compare(res, labs, seeds, classic=True):
    """Prints the per-lab comparison; returns the number of failed generated-seed runs."""
    bad = 0
    for lab in labs:
        base = flatten(res[(lab, 0)]) if classic and (lab, 0) in res else {}
        gen = [flatten(res[(lab, s)]) for s in seeds if (lab, s) in res and not failed(res[(lab, s)])]
        keys = sorted(set(base) | set(k for g in gen for k in g))
        print("== %s: classic vs %d generated seeds (%d ran clean)" % (lab, len(seeds), len(gen)))
        print("  %-34s %10s %10s %10s %10s" % ("field", "seed 0", "mean", "min", "max"))
        for k in keys:
            vals = [g[k] for g in gen if k in g]
            print("  %-34s %10s %10s %10s %10s" % (k[:34], fmt(base.get(k)), fmt(statistics.mean(vals) if vals else None),
                                                 fmt(min(vals) if vals else None), fmt(max(vals) if vals else None)))
        fails = [(s, res[(lab, s)]) for s in ([0] if classic else []) + list(seeds) if (lab, s) in res and failed(res[(lab, s)])]
        for s, r in fails:
            if s != 0:
                bad += 1
            why = r.get("FAIL") or r.get("fails") or r.get("_errors") or "ok false"
            print("  FAIL seed %d: %s" % (s, str(why)[:300]))
        print()
    return bad


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--mode", required=True, help="the mode id (--mode=floor_is_lava)")
    ap.add_argument("--labs", required=True, help="comma-separated lab names")
    ap.add_argument("-n", type=int, default=12, help="generated seeds (default 12)")
    ap.add_argument("--seeds", default="", help="comma-separated seeds instead of -n")
    ap.add_argument("-j", type=int, default=3, help="parallel runs (default 3)")
    ap.add_argument("--port", type=int, default=int(os.environ.get("LAB_PORT", "7810")), help="first port (LAB_PORT)")
    ap.add_argument("--seed-flag", default="level", help="passes --<flag>-seed=N (default level: --level-seed)")
    ap.add_argument("--timeout", type=int, default=400, help="seconds per run (default 400)")
    ap.add_argument("--no-classic", action="store_true", help="don't run seed 0")
    ap.add_argument("--json", default="", help="write every result here")
    a = ap.parse_args()
    ports = check_ports(a.port, a.j)
    seeds = [int(s) for s in a.seeds.split(",") if s.strip()] or default_seeds(a.n)
    labs = [l for l in a.labs.split(",") if l]
    res = sweep(a.mode, labs, seeds, ports, a.seed_flag, a.timeout, classic=not a.no_classic)
    bad = compare(res, labs, [s for s in seeds if s != 0], classic=not a.no_classic)
    if a.json:
        with open(a.json, "w") as f:
            json.dump({"%s:%d" % k: v for k, v in res.items()}, f, indent=1)
    print("seed_sweep: %d failed generated-seed run(s)" % bad)
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
