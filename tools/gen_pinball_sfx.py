#!/usr/bin/env python3
"""COSMIC COOKOUT's sounds (casino/pinball.gd), synthesized from scratch for SmuckoDome: CC0.

    python3 tools/gen_pinball_sfx.py        -> audio/pb_<event>/pb_<event>.ogg (needs ffmpeg)

Plain-Python synthesis (sines, squares, noise, envelopes), no samples: flipper clacks, pop-bumper thumps,
a rollover ding, a plunger spring, the drain wah, the replay knocker, jackpot / multiball fanfares..."""
import math
import os
import random
import struct
import subprocess
import tempfile
import wave

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
rnd = random.Random(1234)


def env(t, a, d, total):
    if t < a:
        return t / a
    return max(0.0, 1.0 - (t - a) / max(1e-6, d)) if t < total else 0.0


def tone(f, t, kind="sine"):
    ph = (f * t) % 1.0
    if kind == "sine":
        return math.sin(2 * math.pi * ph)
    if kind == "square":
        return 1.0 if ph < 0.5 else -1.0
    if kind == "tri":
        return 4 * abs(ph - 0.5) - 1
    if kind == "saw":
        return 2 * ph - 1
    return 0.0


def render(length, fn):
    n = int(length * SR)
    return [fn(i / SR) for i in range(n)]


def mix(*tracks):
    n = max(len(t) for t in tracks)
    out = [0.0] * n
    for t in tracks:
        for i, v in enumerate(t):
            out[i] += v
    return out


def at(track, offset):
    return [0.0] * int(offset * SR) + track


class Noise:
    def __init__(self, lp=0.5):
        self.v = 0.0
        self.lp = lp

    def __call__(self):
        self.v += (rnd.uniform(-1, 1) - self.v) * self.lp
        return self.v


def clack(t, f=180.0, nlp=0.6, dec=0.05):
    nz = Noise(nlp)
    return render(t, lambda x: (0.9 * nz() * math.exp(-x / (dec * 0.4)) + 0.8 * math.sin(2 * math.pi * f * x) * math.exp(-x / dec)))


def notes(seq, kind="square", vol=0.35, gap=0.0):
    out = []
    for f, d in seq:
        out += render(d, lambda x, f=f, d=d: vol * tone(f, x, kind) * env(x, 0.005, d * 0.9, d) if f > 0 else 0.0)
        out += [0.0] * int(gap * SR)
    return out


def sweep(f0, f1, d, kind="sine", vol=0.5):
    def fn(x):
        k = x / d
        f = f0 * (f1 / f0) ** k
        return vol * math.sin(2 * math.pi * (f0 * d / math.log(f1 / f0)) * ((f1 / f0) ** k - 1)) * env(x, 0.01, d, d) if f0 != f1 else 0
    return render(d, fn)


N = {"C4": 261.63, "D4": 293.66, "E4": 329.63, "F4": 349.23, "G4": 392.0, "A4": 440.0, "B4": 493.88,
     "C5": 523.25, "D5": 587.33, "E5": 659.25, "F5": 698.46, "G5": 783.99, "A5": 880.0, "B5": 987.77, "C6": 1046.5,
     "E6": 1318.5, "G6": 1568.0, "G3": 196.0, "C3": 130.81, "E3": 164.81, "A3": 220.0, "F3": 174.61, "Bb4": 466.16}


def S():
    out = {}
    out["pb_flip"] = clack(0.09, 150, 0.7, 0.035)
    out["pb_flip_down"] = clack(0.06, 110, 0.4, 0.02)
    nz = Noise(0.3)
    out["pb_bump"] = mix(render(0.22, lambda x: 0.9 * math.sin(2 * math.pi * (90 + 60 * math.exp(-x * 40)) * x) * math.exp(-x / 0.07)),
                         render(0.05, lambda x: 0.6 * nz() * math.exp(-x / 0.012)),
                         at(notes([(N["C6"], 0.08)], "square", 0.12), 0.01))
    out["pb_sling"] = mix(clack(0.12, 240, 0.8, 0.03), at(render(0.08, lambda x: 0.25 * tone(1200, x, "square") * math.exp(-x / 0.02)), 0.005))
    out["pb_drop"] = mix(clack(0.18, 120, 0.3, 0.06), at(render(0.05, lambda x: 0.4 * tone(700, x) * math.exp(-x / 0.02)), 0.02))
    out["pb_bank"] = notes([(N["E5"], 0.07), (N["G5"], 0.07), (N["C6"], 0.07), (N["E6"], 0.2)], "square", 0.22)
    out["pb_lane"] = render(0.4, lambda x: 0.35 * (math.sin(2 * math.pi * 1760 * x) + 0.5 * math.sin(2 * math.pi * 2640 * x)) * math.exp(-x / 0.09))
    out["pb_bonusx"] = notes([(N["C5"], 0.06), (N["E5"], 0.06), (N["G5"], 0.06), (N["C6"], 0.06), (N["E6"], 0.06), (N["G6"], 0.25)], "square", 0.2)
    out["pb_skill"] = mix(notes([(N["G4"], 0.08), (N["C5"], 0.08), (N["E5"], 0.08), (N["G5"], 0.08), (N["C6"], 0.35)], "saw", 0.22),
                          notes([(N["C4"], 0.32), (N["C4"], 0.35)], "tri", 0.3))
    nz2 = Noise(0.15)
    out["pb_orbit"] = render(0.6, lambda x: 0.5 * nz2() * math.sin(math.pi * x / 0.6) + 0.15 * math.sin(2 * math.pi * (300 + 900 * x) * x) * math.sin(math.pi * x / 0.6))
    nz3 = Noise(0.12)
    out["pb_ramp"] = render(1.0, lambda x: (0.45 * nz3() + 0.2 * tone(200 + 500 * x, x, "tri")) * min(1.0, x / 0.1) * max(0.0, 1 - x))
    out["pb_saucer"] = mix(clack(0.25, 80, 0.25, 0.1), at(notes([(N["G3"], 0.12), (N["C4"], 0.2)], "square", 0.18), 0.05))
    out["pb_kick"] = mix(clack(0.15, 95, 0.5, 0.05), render(0.15, lambda x: 0.4 * math.sin(2 * math.pi * (400 - 1500 * x) * x) * math.exp(-x / 0.05)))
    out["pb_launch"] = mix(render(0.5, lambda x: 0.5 * math.sin(2 * math.pi * 110 * x * (1 + 0.3 * math.sin(2 * math.pi * 18 * x))) * math.exp(-x / 0.15)),
                           clack(0.1, 200, 0.7, 0.03))
    out["pb_drain"] = render(1.1, lambda x: 0.4 * tone(330 * (0.5 ** (x / 0.9)), x, "saw") * (1 - x / 1.1) * (0.6 + 0.4 * math.sin(2 * math.pi * 6 * x)))
    out["pb_save"] = notes([(N["G5"], 0.09), (N["E5"], 0.09), (N["G5"], 0.09), (N["C6"], 0.25)], "square", 0.22)
    fan = [(N["C5"], 0.12), (N["C5"], 0.06), (N["C5"], 0.06), (N["E5"], 0.12), (N["G5"], 0.12), (N["C6"], 0.12), (N["G5"], 0.06), (N["C6"], 0.5)]
    out["pb_jackpot"] = mix(notes(fan, "saw", 0.2), notes([(N["C3"], 0.36), (N["G3"], 0.36), (N["C4"], 0.6)], "square", 0.15),
                            notes([(n * 2, d) for n, d in fan], "square", 0.08))
    siren = render(1.2, lambda x: 0.25 * tone(600 + 300 * math.sin(2 * math.pi * 3 * x), x, "square") * (1 - x / 1.4))
    out["pb_multiball"] = mix(siren, at(notes([(N["C5"], 0.1), (N["E5"], 0.1), (N["G5"], 0.1), (N["C6"], 0.1), (N["G5"], 0.1), (N["C6"], 0.5)], "saw", 0.22), 1.0))
    out["pb_extra"] = notes([(N["C5"], 0.1), (N["G5"], 0.1), (N["E5"], 0.1), (N["C6"], 0.1), (N["G6"], 0.35)], "tri", 0.4)
    out["pb_mission"] = mix(notes([(N["A4"], 0.4)], "saw", 0.12), notes([(N["C5"], 0.4)], "saw", 0.12), notes([(N["E5"], 0.4)], "saw", 0.12),
                            at(notes([(N["A5"], 0.3)], "square", 0.12), 0.25))
    out["pb_rank"] = mix(notes([(N["C5"], 0.15), (N["F5"], 0.15), (N["A5"], 0.15), (N["C6"], 0.6)], "saw", 0.2),
                         notes([(N["F3"], 0.3), (N["C4"], 0.75)], "square", 0.15))
    out["pb_tilt"] = render(1.0, lambda x: 0.35 * tone(70, x, "saw") * (1 if (x * 4) % 1 < 0.8 else 0.2) * (1 - x))
    out["pb_danger"] = notes([(880, 0.1), (0, 0.06), (880, 0.1)], "square", 0.25)
    out["pb_knock"] = mix(render(0.35, lambda x: 0.95 * math.sin(2 * math.pi * (70 + 40 * math.exp(-x * 30)) * x) * math.exp(-x / 0.08)),
                          clack(0.1, 300, 0.9, 0.02))
    out["pb_tick"] = render(0.05, lambda x: 0.3 * tone(1500, x, "square") * math.exp(-x / 0.015))
    out["pb_start"] = notes([(N["C5"], 0.08), (N["E5"], 0.08), (N["G5"], 0.08), (N["Bb4"], 0.08), (N["A4"], 0.08), (N["C5"], 0.08),
                             (N["E5"], 0.08), (N["G5"], 0.3)], "square", 0.2)
    out["pb_gameover"] = notes([(N["G4"], 0.18), (N["E4"], 0.18), (N["C4"], 0.18), (N["G3"], 0.5)], "tri", 0.4)
    out["pb_wall"] = clack(0.05, 600, 0.9, 0.01)
    return out


def write(name, data):
    peak = max(1e-6, max(abs(v) for v in data))
    k = 0.85 / peak if peak > 0.85 else 1.0
    d = os.path.join(ROOT, name)
    os.makedirs(d, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        wav_p = os.path.join(tmp, name + ".wav")
        with wave.open(wav_p, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, v * k)) * 32000)) for v in data))
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav_p, "-c:a", "libvorbis", "-q:a", "4", os.path.join(d, name + ".ogg")], check=True)


if __name__ == "__main__":
    for name, data in S().items():
        write(name, data)
        print(name, "%.2f s" % (len(data) / SR))
