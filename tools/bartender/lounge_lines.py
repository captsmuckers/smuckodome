#!/usr/bin/env python3
"""Lilith's pool and darts lines (port/core/Casino/LoungeLines.cs) in her own voice, offline, with the bartender's own tools (README.md
here: install.sh --tier=all). It uses kart_lines.py's helpers (synthesis, speech-to-text, trimming, one loudness) and picks a take by more:

    python3 tools/bartender/lounge_lines.py OUT_DIR [--ports 7891,7892] [--takes 8] [--only 1,13,32]

  the words speech-to-text hears; a pause only where a sentence ends (a phrase runs in one breath); a speed that isn't clipped; a tune
  that moves; in the lines that start with "Mm", one that rises and falls and runs on into the line.

Writes OUT_DIR/<nn>.wav (24 kHz mono, trimmed, one loudness), <nn>.cues (her mouth, by Rhubarb when it's installed), report.txt,
all_lines.wav (in order) and times.txt. A line already there is kept (--only makes those again). NOT for git (README.md, Voice): copy
<nn>.wav and <nn>.cues into port/unity/Assets/StreamingAssets/lilith_lounge (git-ignored) before a build that should have her voice."""
import json
import math
import os
import re
import subprocess
import sys
import wave
import struct

HERE = os.path.dirname(os.path.abspath(__file__))
argv = sys.argv[:]
opts = dict(zip([a[2:] for a in argv if a.startswith("--")], [argv[i + 1] for i, a in enumerate(argv) if a.startswith("--") and i + 1 < len(argv)]))
opts.setdefault("ports", "7891,7892")
OUT = argv[1]
sys.argv = [argv[0], OUT, "--ports", opts["ports"]]
src = open(os.path.join(HERE, "kart_lines.py"), encoding="utf-8").read()
exec(compile(src[:src.index("inst = json.load")], "kart_lines.py", "exec"))   # (its helpers; not its run)

_errors = errors


def errors(want, got):
    return _errors(want.replace("centre", "center"), got)   # (as speech-to-text writes it)


LINES = os.path.join(HERE, "..", "..", "port", "core", "Casino", "LoungeLines.cs")
TAKES = int(opts.get("takes", 8))
only = set(int(x) for x in opts["only"].split(",")) if "only" in opts else None
# How to spell a line for the voice (the game's text stays as it is). More than one: takes go round them.
SAY2 = {
    1: ["Mmm, such a long, slow stroke. Shame about the finish.", "Mmmm, such a long slow stroke... Shame about the finish."],
    2: ["I've had centuries of disappointing men and women, darling. You still managed to stand out."],
    13: ["Mmm. Do that again, slower. I almost felt something.", "Mmmm... do that again. Slower. I almost felt something."],
    21: ["Too much, too fast. Slow down, or go home and practice alone."],
    24: ["Oh, dead center. I felt that one from here."],
    32: ["Mmm, victory suits you. It's a pity it's only a rental.", "Mmmm, victory suits you. It's a pity it's only a rental."],
}


def todo():
    o = []
    for l in open(LINES, encoding="utf-8"):
        m = re.match(r'\s*L\((\d+), LoungeMoment\.\w+, \'.\', "(.*)"\),\s*$', l)
        if m:
            o.append((int(m.group(1)), m.group(2)))
    return o


def pitch(x, lo=120, hi=420):
    """Her pitch every 20 ms (Hz, 0 where there's none), by autocorrelation at 8 kHz."""
    y = [sum(x[i:i + 3]) / 3 for i in range(0, len(x) - 3, 3)]
    rate, n, o = RATE / 3, 320, []
    for a in range(0, len(y) - n * 2, 160):
        w = y[a:a + n]
        e = sum(v * v for v in w)
        if e < 0.02:
            o.append(0)
            continue
        best, at = 0, 0
        for lag in range(int(rate / hi), int(rate / lo) + 1):
            z = y[a + lag:a + lag + n]
            c = sum(p * q for p, q in zip(w[::2], z[::2]))
            s = c / math.sqrt(sum(p * p for p in w[::2]) * sum(q * q for q in z[::2]) + 1e-9)
            if s > best:
                best, at = s, lag
        o.append(rate / at if best > 0.6 else 0)
    return o


def semis(p):
    v = [12 * math.log2(f / 200) for f in p if f > 0]
    if len(v) < 5:
        return 0
    v.sort()
    return v[int(len(v) * 0.9)] - v[int(len(v) * 0.1)]


def tighten(x, ends):
    """Her pauses as a person's: at a sentence's end no longer than 0.6 s, inside one hardly any (cut in the silence, faded over 8 ms)."""
    n = int(RATE * 0.02)
    r = windows(x)
    lim = max(r) * 0.05
    gaps, a = [], None
    for i, v in enumerate(r + [1.0]):
        if v < lim:
            a = i if a is None else a
        elif a is not None:
            if (i - a) * 0.02 >= 0.2 and a > 2 and i < len(r) - 2:
                gaps.append((a, i))
            a = None
    long_ = sorted(gaps, key=lambda g: g[0] - g[1])[:ends]
    o, at, f = [], 0, int(RATE * 0.008)
    for g in gaps:
        keep = 0.6 if g in long_ else 0.15
        have = (g[1] - g[0]) * 0.02
        if have <= keep + 0.04:
            continue
        cut0 = int((g[0] * 0.02 + keep / 2) * RATE)
        cut1 = int((g[1] * 0.02 - keep / 2) * RATE)
        p = x[at:cut0]
        for i in range(min(f, len(p))):
            q = x[cut1 - f + i]
            p[len(p) - f + i] = p[len(p) - f + i] * (1 - i / f) + q * (i / f)
        o += p
        at = cut1
    return o + x[at:]


def rate_take(no, text, x):
    bad, why, says, secs = judge(text, x)
    r = windows(x)
    lim = max(r) * 0.05
    gaps, run = [], 0
    for i, v in enumerate(r):
        if v < lim:
            run += 1
        else:
            if run * 0.02 >= 0.26 and i > run:
                gaps.append(run * 0.02)
            run = 0
    ends = len(re.findall(r"[.?!](?=\s)", text))
    why = [w for w in [why] if w]
    if len(gaps) > ends:
        bad += 5 * (len(gaps) - ends)
        why.append("%d pauses for %d sentence ends" % (len(gaps), ends))
    p = pitch(x)
    tune = semis(p)
    bad += max(0, 5 - tune) * 1.2 - min(tune, 12) * 0.12 + abs(secs / len(text.split()) - 0.42) * 2   # (livelier, unhurried, between two clean ones)
    if text.startswith("Mm"):
        n = min(len(p), 32)   # (her Mm: the first two thirds of a second)
        head = [f for f in p[:n] if f > 0]
        move = semis(p[:n])
        if len(head) < 8 or move < 1.5:
            bad += 6
            why.append("a flat Mm (%.1f semitones)" % move)
    return bad, "; ".join(why), says, secs, tune


def cues(path, text):
    exe = inst["bin"].get("rhubarb")
    if not exe or not os.path.exists(exe):
        return
    t = path[:-4] + ".txt"
    open(t, "w").write(text)
    try:
        j = json.loads(subprocess.run([exe, "-f", "json", "-d", t, "--quiet", path], capture_output=True, check=True).stdout)
        open(path[:-4] + ".cues", "w").write("\n".join("%.3f %.3f %s" % (c["start"], c["end"], c["value"]) for c in j["mouthCues"]) + "\n")
    except Exception as e:
        print("no cues for", path, e)
    os.remove(t)


inst = json.load(open(os.path.join(CACHE, "install.json")))
os.makedirs(OUT, exist_ok=True)
work = [(n, t) for n, t in todo() if (n in only if only else not os.path.exists(os.path.join(OUT, "%02d.wav" % n)))]
assert len(todo()) == 40
if work:
    procs = [subprocess.Popen(c, stdout=open(os.path.join(OUT, n + ".log"), "w"), stderr=subprocess.STDOUT) for n, c in (
        ("tts", [inst["bin"]["tts_server"], "--model", inst["models"][MODEL], "--codec", inst["models"]["codec"], "--host", "127.0.0.1", "--port", str(TTS), "--device", "CPU"] + opts.get("tts", "").split()),
        ("stt", [inst["bin"]["whisper_server"], "-m", inst["models"]["stt-base"], "--host", "127.0.0.1", "--port", str(STT), "-t", "4"]))]
    try:
        up(TTS, "/v1/models"); up(STT, "/")
        v = inst["voices"][MODEL]
        b64 = lambda p: base64.b64encode(open(p, "rb").read()).decode()
        post(TTS, "/v1/audio/voices", json.dumps({"name": "lilith", "spk_b64": b64(v["spk"]), "rvq_b64": b64(v["rvq"])}).encode())
        for no, text in work:
            best = None
            say = SAY2.get(no, [text])
            for k in range(TAKES + (4 if text.startswith("Mm") else 0)):
                x = trimmed(synth(say[k % len(say)], 4000 + no * 101 + k * 7919 + (500 if only else 0)))
                if len(x) < RATE // 3:
                    continue
                x = tighten(x, len(re.findall(r"[.?!](?=\s)", text)))
                bad, why, says, secs, tune = rate_take(no, text, x)
                print("%02d take %d  %.1f  %s | %.1f s, %.1f semitones | %s" % (no, k, bad, why or "ok", secs, tune, says), flush=True)
                if best is None or bad < best[0]:
                    best = (bad, why, says, secs, x, k, tune)
            p = os.path.join(OUT, "%02d.wav" % no)
            open(p, "wb").write(wav(level(best[4])))
            cues(p, text)
            with open(os.path.join(OUT, "report.txt"), "a") as rep:
                rep.write("%02d\ttake %d\t%.2f s\t%.1f semitones\t%s\t%s\t| heard: %s\n" % (no, best[5], best[3], best[6], best[1] or "ok", text, best[2]))
    finally:
        for p in procs:
            p.terminate()
whole, times = [], []
for no, text in todo():
    w = wave.open(os.path.join(OUT, "%02d.wav" % no))
    b = w.readframes(w.getnframes())
    times.append("%d:%04.1f  %2d. %s" % (len(whole) // RATE // 60, len(whole) / RATE % 60, no, text))
    whole += [q / 32768.0 for q in struct.unpack("<%dh" % (len(b) // 2), b)] + [0.0] * int(RATE * 1.1)
open(os.path.join(OUT, "all_lines.wav"), "wb").write(wav(whole))
open(os.path.join(OUT, "times.txt"), "w").write("\n".join(times) + "\n")
print("done", len(times))
