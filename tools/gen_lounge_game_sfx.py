#!/usr/bin/env python3
"""The lounge's pool table and dartboard, synthesized from scratch for SmuckoDome: CC0.

    python3 tools/gen_lounge_game_sfx.py        -> audio/<event>/<event>_<n>.ogg (needs ffmpeg)

Struck things as they ring: a few modes with their own decay and a short breath of noise for the contact. Quiet, dry and real: phenolic
balls, a leather tip, a rubber cushion under cloth, a leather pocket, sisal and wire, chalk on slate."""
import math
import os
import random
import struct
import subprocess
import tempfile
import wave

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
rnd = random.Random(77)


def ring(modes, secs, noise=0.0, nlp=0.5, ndec=0.003, attack=0.0004):
    """modes: (Hz, level, decay s)."""
    n, out, v = int(secs * SR), [], 0.0
    ph = [rnd.uniform(0, 0.6) for _ in modes]
    for i in range(n):
        t = i / SR
        v += (rnd.uniform(-1, 1) - v) * nlp
        x = sum(a * math.exp(-t / d) * math.sin(2 * math.pi * f * t + p) for (f, a, d), p in zip(modes, ph)) + noise * v * math.exp(-t / ndec)
        out.append(x * min(1.0, t / attack))
    return out


def mix(*tracks):
    out = [0.0] * max(int(o * SR) + len(t) for o, t in tracks)
    for o, t in tracks:
        k = int(o * SR)
        for i, v in enumerate(t):
            out[k + i] += v
    return out


def room(x, level=0.12, secs=0.16):
    """A little of the lounge round it: a few soft early echoes off drapes and wood."""
    out, lp = x + [0.0] * int(secs * SR), 0.0
    for d, g in ((0.011, 1.0), (0.019, 0.8), (0.031, 0.6), (0.047, 0.42), (0.071, 0.3), (0.103, 0.18)):
        k, lp = int(d * SR), 0.0
        for i, v in enumerate(x):
            lp += (v - lp) * 0.22
            out[i + k] += lp * g * level
    return out


def noise(secs, lp, env):
    v, o = 0.0, []
    for i in range(int(secs * SR)):
        v += (rnd.uniform(-1, 1) - v) * lp
        o.append(v * env(i / SR))
    return o


def S():
    o = {}
    for k in range(4):   # ball on ball
        j = 1 + rnd.uniform(-0.05, 0.05)
        o["pl_ball_%d" % (k + 1)] = room(ring([(2350 * j, 0.55, 0.0075), (3900 * j, 0.5, 0.0052), (6100 * j, 0.3, 0.0034), (9300 * j, 0.12, 0.002), (780 * j, 0.22, 0.010)], 0.07, 0.5, 0.8, 0.0011))
    for k in range(3):   # the cue's leather tip on the cue ball
        j = 1 + rnd.uniform(-0.05, 0.05)
        o["pl_cue_%d" % (k + 1)] = room(ring([(620 * j, 0.5, 0.014), (1480 * j, 0.42, 0.009), (2700 * j, 0.24, 0.005), (240 * j, 0.35, 0.022)], 0.1, 0.45, 0.35, 0.0022, 0.0009))
    for k in range(3):   # into the rubber
        j = 1 + rnd.uniform(-0.07, 0.07)
        o["pl_cushion_%d" % (k + 1)] = room(ring([(105 * j, 0.75, 0.035), (190 * j, 0.4, 0.024), (410 * j, 0.14, 0.012)], 0.16, 0.7, 0.07, 0.014, 0.002))
    for k in range(3):   # the leather pocket, the ball settling in it
        a = ring([(150, 0.7, 0.045), (320, 0.35, 0.028), (860, 0.12, 0.012)], 0.2, 0.8, 0.1, 0.02, 0.0015)
        b = [0.35 * v for v in ring([(210, 0.6, 0.03), (520, 0.3, 0.016)], 0.12, 0.6, 0.12, 0.012, 0.001)]
        d = 0.10 + 0.03 * k
        roll = noise(0.35, 0.035, lambda t: 1.1 * math.sin(math.pi * min(1, t / 0.35)) ** 2 * (0.6 + 0.4 * math.sin(2 * math.pi * 23 * t)))
        o["pl_pocket_%d" % (k + 1)] = room(mix((0, a), (d, b), (0.06, roll)))
    # a ball rolling on the cloth, a two-second loop
    n = noise(2.4, 0.045, lambda t: 1.0)
    m = int(0.4 * SR)
    o["pl_roll_1"] = [n[i] * (0.8 + 0.2 * math.sin(2 * math.pi * 5.5 * i / SR)) * (1 if i >= m else i / m) + (n[i + 2 * SR] * (1 - i / m) if i < m and i + 2 * SR < len(n) else 0) for i in range(2 * SR)]
    # the balls racked: the triangle pushed up, a clatter that settles
    tr = []
    for i in range(13):
        j = 1 + rnd.uniform(-0.1, 0.1)
        t = 0.05 + 0.5 * (1 - (1 - i / 13) ** 1.6) + rnd.uniform(0, 0.02)
        g = 0.5 * (1 - i / 16)
        tr.append((t, [g * v for v in ring([(2300 * j, 0.5, 0.007), (3800 * j, 0.4, 0.005), (700 * j, 0.25, 0.01)], 0.05, 0.4, 0.7, 0.001)]))
    o["pl_rack_1"] = room(mix((0, noise(0.7, 0.05, lambda t: 0.5 * math.sin(math.pi * t / 0.7))), *tr))
    # chalk: on the cue's tip (a squeak of blue), on the slate (a few strokes)
    o["pl_chalk_1"] = mix(*[(0.17 * i, noise(0.13, 0.55, lambda t: 0.4 * math.sin(math.pi * t / 0.13) * (0.7 + 0.3 * math.sin(2 * math.pi * 170 * t)))) for i in range(3)])
    for k in range(2):
        st = [(0.0, 0.10), (0.16, 0.07), (0.28, 0.13)] if k == 0 else [(0.0, 0.07), (0.13, 0.12)]
        o["dt_chalk_%d" % (k + 1)] = room(mix(*[(a, mix((0, ring([(1900, 0.12, 0.004), (420, 0.2, 0.008)], 0.03, 0.4, 0.6, 0.002)), (0.004, noise(d, 0.6, lambda t, d=d: 0.22 * math.sin(math.pi * min(1, t / d)) ** 0.5)))) for a, d in st]))
    for k in range(4):   # a dart into sisal
        j = 1 + rnd.uniform(-0.08, 0.08)
        o["dt_board_%d" % (k + 1)] = room(ring([(175 * j, 0.7, 0.020), (390 * j, 0.45, 0.012), (980 * j, 0.2, 0.006), (2900 * j, 0.07, 0.012)], 0.11, 0.9, 0.3, 0.004, 0.0006))
    for k in range(2):   # off a wire
        j = 1 + rnd.uniform(-0.05, 0.05)
        o["dt_wire_%d" % (k + 1)] = room(ring([(3300 * j, 0.35, 0.05), (5150 * j, 0.25, 0.035), (7900 * j, 0.12, 0.02), (300 * j, 0.4, 0.012)], 0.2, 0.5, 0.6, 0.002))
    # into the wall's wood and paper; a dart on the floor
    o["dt_wall_1"] = room(ring([(130, 0.8, 0.03), (260, 0.4, 0.02), (640, 0.2, 0.01)], 0.14, 0.7, 0.2, 0.006))
    o["dt_floor_1"] = room(mix((0, ring([(1500, 0.3, 0.015), (2600, 0.2, 0.012), (420, 0.4, 0.012)], 0.08, 0.4, 0.5, 0.002)), (0.12, [0.5 * v for v in ring([(1650, 0.3, 0.012), (2800, 0.2, 0.01)], 0.06, 0.3, 0.5, 0.002)]), (0.19, [0.25 * v for v in ring([(1580, 0.3, 0.012)], 0.05)])))
    o["dt_throw_1"] = noise(0.16, 0.25, lambda t: 0.35 * math.sin(math.pi * t / 0.16) ** 2)
    o["dt_pull_1"] = mix((0, ring([(240, 0.5, 0.016), (900, 0.2, 0.006)], 0.06, 0.6, 0.35, 0.01)), (0.09, [0.8 * v for v in ring([(260, 0.5, 0.016), (950, 0.2, 0.006)], 0.06, 0.6, 0.35, 0.01)]), (0.2, [0.9 * v for v in ring([(230, 0.5, 0.016), (880, 0.2, 0.006)], 0.06, 0.6, 0.35, 0.01)]))
    return o


def write(name, data):
    peak = max(abs(v) for v in data)
    n = int(0.004 * SR)
    loop = name.startswith("pl_roll")
    data = [v * 0.8 / peak * (1 if loop else min(1.0, (len(data) - i) / n)) for i, v in enumerate(data)]
    ev = name.rsplit("_", 1)[0]
    d = os.path.join(ROOT, ev)
    os.makedirs(d, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        p = os.path.join(tmp, "x.wav")
        with wave.open(p, "wb") as w:
            w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
            w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, v)) * 32000)) for v in data))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p, "-c:a", "libvorbis", "-q:a", "5", os.path.join(d, name + ".ogg")], check=True)


if __name__ == "__main__":
    for name, data in S().items():
        write(name, data)
        print(name, "%.2f s" % (len(data) / SR))
