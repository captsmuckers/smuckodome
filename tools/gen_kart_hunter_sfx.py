#!/usr/bin/env python3
"""Sounds for the kart items that hunt you (2026-12-21, waves 2 and 3). CC0: all synthesized here in plain Python, no samples.

    python3 tools/gen_kart_hunter_sfx.py

Writes audio/<event>/<event>.ogg (mono Ogg Vorbis; needs ffmpeg): kart_rotor (a loop of helicopter blades), kart_lock (the
missile's beep; the game plays it faster and faster), kart_whistle (something heavy coming down), kart_radio (a call for the
gunship), kart_pilot (the flamethrower's gas lighting), kart_siren (a loop: the police car);
Lilith's: bat_phone (one ring of an old bell), kart_lilith (a loop: her engine, low and uneven), kart_bats (wings and squeaks);
PERSONAL SPACE: kart_thump (a shockwave: a deep thump, the air going out after it).
With names, only those: gen_kart_hunter_sfx.py bat_phone."""
import math
import os
import random
import struct
import subprocess
import sys

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
rnd = random.Random(77)


def write(event, x, peak_db, fade=0.004):
    pk = max(abs(v) for v in x)
    g = 10 ** (peak_db / 20.0) / pk
    nf = int(fade * SR)
    n = len(x)
    pcm = bytearray()
    for i, v in enumerate(x):
        v *= g * min(1.0, (n - i) / nf if nf else 1.0)
        pcm += struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767))
    d = os.path.join(ROOT, event)
    os.makedirs(d, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "pipe:0", "-map_metadata", "-1",
                    "-c:a", "libvorbis", "-q:a", "4", os.path.join(d, event + ".ogg")], input=bytes(pcm), check=True)


def low(x, hz):
    a = 1.0 - math.exp(-2.0 * math.pi * hz / SR)
    y, o = 0.0, []
    for v in x:
        y += (v - y) * a
        o.append(y)
    return o


def rotor():
    """Two seconds, 24 blade slaps: a dull thump and a tearing 'whop' each, over the turbine's whine; the ends meet."""
    n, beats = SR * 2, 24
    noise = [rnd.uniform(-1, 1) for _ in range(n)]
    noise = low(noise + noise, 900.0)[n:]
    o = []
    for i in range(n):
        t = i / SR
        u = (t * beats / 2.0) % 1.0
        slap = math.exp(-u * 7.0) * min(1.0, u * 40.0)
        body = math.sin(2 * math.pi * 62.0 * u / (beats / 2.0) * (1.4 - 0.5 * u)) * math.exp(-u * 5.0)
        whine = 0.05 * math.sin(2 * math.pi * 1180.0 * t) + 0.035 * math.sin(2 * math.pi * 2360.0 * t)
        o.append(math.tanh(1.9 * body + 5.0 * noise[i] * (0.18 + slap)) + whine)
    return o


def lock():
    n = int(SR * 0.085)
    return [(math.sin(2 * math.pi * 1480 * i / SR) + 0.45 * math.sin(2 * math.pi * 2960 * i / SR) + 0.2 * math.sin(2 * math.pi * 4440 * i / SR))
            * min(1.0, i / 90.0) * min(1.0, (n - i) / 500.0) for i in range(n)]


def whistle():
    n, ph, o = int(SR * 1.3), 0.0, []
    for i in range(n):
        u = i / n
        ph += 2 * math.pi * (2100.0 * (1 - u) ** 1.2 + 430.0 + 14.0 * math.sin(38.0 * u)) / SR
        o.append((math.sin(ph) + 0.22 * math.sin(2 * ph) + 0.05 * rnd.uniform(-1, 1)) * (0.35 + 0.65 * u) * min(1.0, i / 1200.0))
    return o


def radio():
    n = int(SR * 0.62)
    hiss = low([rnd.uniform(-1, 1) for _ in range(n)], 3200.0)
    o = []
    for i in range(n):
        t = i / SR
        k = 1.0 if t < 0.05 or t > 0.52 else 0.22
        tone = 0.0
        for a, b, f in ((0.09, 0.2, 960), (0.23, 0.34, 960), (0.37, 0.5, 1340)):
            if a < t < b:
                tone = math.copysign(0.35, math.sin(2 * math.pi * f * t)) * min(1.0, (t - a) * 300, (b - t) * 300)
        o.append(hiss[i] * k + tone)
    return low(o, 4200.0)


def pilot():
    n = int(SR * 0.4)
    x = low([rnd.uniform(-1, 1) for _ in range(n)], 1500.0)
    o = []
    for i in range(n):
        t = i / SR
        click = math.sin(2 * math.pi * 3100 * t) * math.exp(-t * 160) + math.sin(2 * math.pi * 2700 * max(0, t - 0.07)) * (math.exp(-(t - 0.07) * 160) if t > 0.07 else 0)
        whoomph = 0.0 if t < 0.12 else math.exp(-(t - 0.12) * 9) * min(1.0, (t - 0.12) * 40)
        o.append(0.5 * click + 3.2 * x[i] * whoomph + 0.8 * whoomph * math.sin(2 * math.pi * 75 * t))
    return o


def siren():
    """2.4 s of wail, up and down once; the phase comes out whole, so the ends meet."""
    n = int(SR * 2.4)
    f = [780.0 + 420.0 * math.sin(2 * math.pi * i / n - math.pi / 2) for i in range(n)]
    k = round(sum(f) / SR) / (sum(f) / SR)
    ph, o = 0.0, []
    for i in range(n):
        ph += 2 * math.pi * f[i] * k / SR
        o.append(math.tanh(1.6 * math.sin(ph) + 0.5 * math.sin(2 * ph) + 0.25 * math.sin(3 * ph)))
    return low(o, 3800.0)


def phone():
    """One ring: two bells struck in turn 22 times a second, then left to sound."""
    n = int(SR * 1.5)
    o = [0.0] * n
    for k in range(20):
        at = int(k * SR / 22.0)
        for f, a, d in ((1318.0, 1.0, 7.0), (2 * 1318.0 * 1.19, 0.5, 11.0), (4210.0, 0.22, 20.0)) if k % 2 == 0 else ((1568.0, 0.9, 7.0), (2 * 1568.0 * 1.21, 0.45, 11.0), (4890.0, 0.2, 20.0)):
            for i in range(at, n):
                t = (i - at) / SR
                if t > 0.7:
                    break
                o[i] += a * math.sin(2 * math.pi * f * t) * math.exp(-t * d) * min(1.0, t * 4000)
    return o


def engine():
    """Two seconds of a big slow V8: 28 uneven beats, the ends meet."""
    n, beats = SR * 2, 28
    noise = [rnd.uniform(-1, 1) for _ in range(n)]
    noise = low(noise + noise, 420.0)[n:]
    kick = [1.0, 0.62, 0.86, 0.55, 0.95, 0.7, 0.5]
    o = []
    for i in range(n):
        x = i / SR * beats / 2.0
        u, k = x % 1.0, kick[int(x) % 7]
        o.append(math.tanh(2.2 * k * math.sin(2 * math.pi * (3.0 * u) ) * math.exp(-u * 3.2) + 5.5 * noise[i] * (0.25 + k * math.exp(-u * 4.0)) + 0.35 * math.sin(2 * math.pi * 42.0 * i / SR)))
    return low(o, 1700.0)


def bats():
    n = int(SR * 1.9)
    air = low([rnd.uniform(-1, 1) for _ in range(n)], 2600.0)
    o = [0.0] * n
    for w in range(16):   # wings, each at its own beat
        f, p, at = rnd.uniform(11, 19), rnd.uniform(0, 6.28), rnd.uniform(0, 0.35)
        for i in range(int(at * SR), n):
            t = i / SR
            o[i] += air[(i * (w % 3 + 1) + w * 997) % n] * max(0.0, math.sin(2 * math.pi * f * t + p)) ** 3 * math.exp(-max(0.0, t - 0.5) * 2.4) * 0.9
    for s in range(17):   # squeaks
        at, f, l = rnd.uniform(0.02, 1.35), rnd.uniform(4200, 7600), rnd.uniform(0.025, 0.06)
        ph = 0.0
        for i in range(int(l * SR)):
            u = i / (l * SR)
            ph += 2 * math.pi * f * (1.18 - 0.4 * u) / SR
            j = int(at * SR) + i
            if j < n:
                o[j] += 0.34 * math.sin(ph) * math.sin(math.pi * u) * math.exp(-at * 0.9)
    return o


def thump():
    n = int(SR * 1.15)
    x = [rnd.uniform(-1, 1) for _ in range(n)]
    o, ph, y1, y2 = [], 0.0, 0.0, 0.0
    for i in range(n):
        t = i / SR
        ph += 2 * math.pi * (34.0 + 120.0 * math.exp(-t * 16.0)) / SR
        body = math.tanh(2.6 * math.sin(ph) * math.exp(-t * 5.0)) * min(1.0, t * 900.0)
        a = 1.0 - math.exp(-2 * math.pi * (350.0 + 3200.0 * math.exp(-t * 4.2)) / SR)   # (the whoosh: its tone falls as the ring goes out)
        y1 += (x[i] - y1) * a
        y2 += (y1 - y2) * a
        o.append(body + 2.1 * y2 * min(1.0, t * 14.0) * math.exp(-t * 3.6) + 0.5 * x[i] * math.exp(-t * 130.0))
    return o


for name, make, peak, fade in (("kart_siren", siren, -7.0, 0.0), ("kart_rotor", rotor, -4.0, 0.0), ("kart_lock", lock, -6.0, 0.004), ("kart_whistle", whistle, -8.0, 0.004),
                               ("kart_radio", radio, -8.0, 0.004), ("kart_pilot", pilot, -6.0, 0.004), ("bat_phone", phone, -9.0, 0.02), ("kart_lilith", engine, -5.0, 0.0),
                               ("kart_bats", bats, -6.0, 0.05), ("kart_thump", thump, -3.0, 0.05)):
    if len(sys.argv) < 2 or name in sys.argv[1:]:
        write(name, make(), peak, fade)
