#!/usr/bin/env python3
"""DAI-YARDOH, GO! The robot-fight theme for SENTAI vs KAIJU, synthesized from scratch: CC0, original.

    python3 games/sentai/gen_theme.py        -> games/sentai/theme.ogg (needs ffmpeg)

A Saturday-morning hero march: 150 bpm, brassy saw lead, power-chord stabs, galloping bass, kick/snare.
16 bars (~25.6 s), loops cleanly."""
import math
import os
import random
import struct
import subprocess
import tempfile
import wave

SR = 32000
BPM = 150.0
BEAT = 60.0 / BPM
BARS = 16
LEN = BARS * 4 * BEAT
rnd = random.Random(7)
N = int(LEN * SR)
buf = [0.0] * N

NOTE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def hz(name):
    # "C5", "F#4", "Bb3"
    n = NOTE[name[0]]
    i = 1
    if name[i] == "#":
        n += 1
        i += 1
    elif name[i] == "b":
        n -= 1
        i += 1
    octave = int(name[i:])
    return 440.0 * 2 ** ((n + 12 * (octave + 1) - 69) / 12.0)


def add(t0, dur, f, vol, kind="saw", a=0.01, r=0.08, vib=0.0):
    s0 = int(t0 * SR)
    n = int((dur + r) * SR)
    ph = 0.0
    for k in range(n):
        i = s0 + k
        if i >= N:
            i -= N   # wrap: the loop stays seamless
        t = k / SR
        e = min(1.0, t / a) if t < a else (1.0 if t < dur else max(0.0, 1.0 - (t - dur) / r))
        ff = f * (1.0 + vib * math.sin(2 * math.pi * 5.5 * t) * min(1.0, t * 3))
        ph = (ph + ff / SR) % 1.0
        if kind == "saw":
            v = 2 * ph - 1
            v = 0.6 * v + 0.4 * math.sin(2 * math.pi * ph)   # softened saw
        elif kind == "square":
            v = 0.7 if ph < 0.5 else -0.7
        elif kind == "tri":
            v = 4 * abs(ph - 0.5) - 1
        else:
            v = math.sin(2 * math.pi * ph)
        buf[i] += v * e * vol


def drum(t0, kind, vol):
    s0 = int(t0 * SR)
    n = int(0.25 * SR)
    for k in range(n):
        i = (s0 + k) % N
        t = k / SR
        if kind == "kick":
            f = 120 * math.exp(-t * 30) + 45
            v = math.sin(2 * math.pi * f * t) * math.exp(-t * 14)
        elif kind == "snare":
            v = (rnd.uniform(-1, 1) * 0.8 + 0.3 * math.sin(2 * math.pi * 190 * t)) * math.exp(-t * 18)
        else:   # hat
            v = rnd.uniform(-1, 1) * math.exp(-t * 60) * 0.5
        buf[i] += v * vol


# Chords per bar (power chords + bass root): a heroic I-bVII-IV-V in D major, then a lift.
prog = ["D", "C", "G", "A", "D", "C", "G", "A", "Bb", "C", "D", "D", "Bb", "C", "A", "A"]
for bar, root in enumerate(prog):
    t = bar * 4 * BEAT
    r3 = root + ("2" if root in ("A", "Bb", "B") else "3")
    # galloping bass: 1 . & a
    for b in range(4):
        for off, d in ((0.0, 0.22), (0.5, 0.1), (0.75, 0.1)):
            add(t + (b + off) * BEAT, d * BEAT * 2, hz(r3), 0.16, "square", 0.004, 0.03)
    # power-chord stabs on 1 and the & of 2, a held swell on 3
    r4 = root + ("3" if root in ("A", "Bb", "B") else "4")
    fifth = hz(r4) * 1.5
    for at, d in ((0.0, 0.4), (1.5, 0.3), (2.0, 1.6)):
        add(t + at * BEAT, d * BEAT, hz(r4), 0.07, "saw", 0.005, 0.1)
        add(t + at * BEAT, d * BEAT, fifth, 0.06, "saw", 0.005, 0.1)
    # drums
    for b in range(4):
        drum(t + b * BEAT, "kick" if b in (0, 2) else "snare", 0.5 if b in (0, 2) else 0.32)
        drum(t + (b + 0.5) * BEAT, "hat", 0.18)
    if bar % 4 == 3:
        for k in range(4):   # snare fill
            drum(t + (3 + k * 0.25) * BEAT, "snare", 0.25 + k * 0.05)

# The lead melody (bars 1-8 the call, 9-16 the "DAI-YARDOH, GO!" answer). (note, beats)
mel = [
    ("A4", 1), ("D5", 1), ("E5", 0.5), ("F#5", 1.5),   # bar 1
    ("E5", 1), ("D5", 1), ("C5", 1), ("E5", 1),
    ("D5", 1.5), ("B4", 0.5), ("D5", 1), ("G5", 1),
    ("F#5", 2), ("E5", 2),
    ("A4", 1), ("D5", 1), ("E5", 0.5), ("F#5", 1.5),
    ("G5", 1), ("F#5", 1), ("E5", 1), ("C5", 1),
    ("D5", 1), ("E5", 1), ("F#5", 1), ("G5", 1),
    ("A5", 3), ("A4", 1),
    ("Bb4", 1), ("D5", 1), ("F5", 1.5), ("D5", 0.5),
    ("C5", 1), ("E5", 1), ("G5", 2),
    ("F#5", 1), ("F#5", 0.5), ("F#5", 0.5), ("A5", 2),   # DAI-YAR-DOH!
    ("G5", 1), ("F#5", 1), ("E5", 1), ("D5", 1),
    ("Bb4", 1), ("D5", 1), ("F5", 1.5), ("G5", 0.5),
    ("A5", 1), ("G5", 1), ("E5", 2),
    ("A5", 1.5), ("G5", 0.5), ("F#5", 1), ("E5", 1),
    ("D5", 1), ("E5", 0.5), ("A4", 2.5),
]
t = 0.0
for name, beats in mel:
    d = beats * BEAT
    add(t, d * 0.92, hz(name), 0.12, "saw", 0.02, 0.06, 0.006)
    add(t, d * 0.92, hz(name) * 2, 0.03, "tri", 0.02, 0.06)
    t += d

peak = max(abs(v) for v in buf) or 1.0
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "theme.ogg")
with tempfile.TemporaryDirectory() as td:
    wp = os.path.join(td, "t.wav")
    with wave.open(wp, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, v / peak * 0.9)) * 32000)) for v in buf))
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wp, "-c:a", "libvorbis", "-q:a", "3", out], check=True)
print("wrote", out)
