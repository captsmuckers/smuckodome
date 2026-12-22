#!/usr/bin/env python3
"""Gridlock's street and Stampede Valley's road without their horns (2026-12-21). CC0: all synthesized here in plain Python, no samples.

    python3 tools/gen_city_sfx.py

Writes audio/<event>/<event>.ogg (mono Ogg Vorbis; needs ffmpeg): city_rev (a cab: tyres chirp twice, the engine revs), city_rails
(a train a long way down the tunnel: the rails sing, its wind comes first), city_traffic (the avenue's roar swells and passes),
city_siren (a siren many blocks off), city_voices (a street full of people all complaining
at once, no words), goose_honk (a few geese who were here first)."""
import math
import os
import random
import struct
import subprocess

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
rnd = random.Random(212)
TAU = 2.0 * math.pi


def write(event, x, peak_db, fade=0.03):
    pk = max(abs(v) for v in x)
    g = 10 ** (peak_db / 20.0) / pk
    nf, n = int(fade * SR), len(x)
    pcm = bytearray()
    for i, v in enumerate(x):
        v *= g * min(1.0, (n - i) / nf, (i + 1) / 60.0)
        pcm += struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767))
    d = os.path.join(ROOT, event)
    os.makedirs(d, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "pipe:0", "-map_metadata", "-1",
                    "-c:a", "libvorbis", "-q:a", "4", os.path.join(d, event + ".ogg")], input=bytes(pcm), check=True)


def low(x, hz):
    a = 1.0 - math.exp(-TAU * hz / SR)
    y, o = 0.0, []
    for v in x:
        y += (v - y) * a
        o.append(y)
    return o


def ring(x, hz, bw):
    """A resonance at hz, bw wide."""
    r = math.exp(-math.pi * bw / SR)
    a, b, g = 2.0 * r * math.cos(TAU * hz / SR), -r * r, 1.0 - r
    y1 = y2 = 0.0
    o = []
    for v in x:
        y = g * v + a * y1 + b * y2
        y1, y2 = y, y1
        o.append(y)
    return o


def noise(n):
    return [rnd.uniform(-1, 1) for _ in range(n)]


def swell(u, top=0.5):
    """0..1..0 over u 0..1, highest at top."""
    v = u / top if u < top else (1.0 - u) / (1.0 - top)
    return 0.5 - 0.5 * math.cos(math.pi * max(0.0, min(1.0, v)))


def rev():
    n = int(1.15 * SR)
    grit, o, ph, sq = low(noise(n), 2500.0), [], 0.0, 0.0
    for i in range(n):
        t = i / SR
        chirp = sum(math.exp(-((t - a) / w) ** 2) for a, w in ((0.07, 0.035), (0.23, 0.05)))
        sq += (1050.0 - 500.0 * t + 60.0 * math.sin(TAU * 31.0 * t)) / SR
        f = 58.0 + 120.0 * swell(max(0.0, (t - 0.2) / 0.95), 0.55)
        ph += f / SR
        eng = sum(math.sin(TAU * ph * k + k) / k ** 0.8 for k in (1, 2, 3, 4, 6))
        o.append(0.55 * chirp * (math.sin(TAU * sq) + 0.35 * math.sin(TAU * 2 * sq) + 1.6 * grit[i])
                 + 0.42 * math.tanh(1.3 * eng) * min(1.0, max(0.0, (t - 0.12) / 0.15)) * min(1.0, (1.15 - t) / 0.35))
    return low(o, 3800.0)


def rails():
    n = int(2.4 * SR)
    wind, deep = ring(noise(n), 420.0, 380.0), low(noise(n), 95.0)
    o = []
    for i in range(n):
        t = i / SR
        u = t / 2.4
        sing = sum(math.sin(TAU * f * t + 2.2 * math.sin(TAU * r * t)) * a for f, r, a in ((1873.0, 3.1, 0.5), (2411.0, 4.3, 0.35), (3067.0, 2.3, 0.22)))
        shim = 0.6 + 0.4 * math.sin(TAU * 11.0 * t + 3.0 * math.sin(TAU * 1.7 * t))
        s = swell(u, 0.82)
        o.append(0.075 * sing * shim * swell(u, 0.5) * 6.0 + 2.2 * wind[i] * s * s + 2.4 * deep[i] * s)
    return o


def traffic():
    n = int(5.0 * SR)
    a, b = low(low(noise(n), 700.0), 700.0), low(noise(n), 160.0)
    cars = [(0.9, 74.0, 0.5), (1.9, 61.0, 0.7), (2.7, 88.0, 0.45), (3.6, 67.0, 0.6)]   # (when it passes, its engine, how long)
    ph, o = [0.0] * len(cars), []
    for i in range(n):
        t = i / SR
        v = (1.6 * a[i] + 1.5 * b[i]) * swell(t / 5.0, 0.5)
        for k, (at, hz, w) in enumerate(cars):
            x = (t - at) / w
            ph[k] += hz * (1.0 - 0.07 * math.tanh(2.0 * x)) / SR
            near = math.exp(-x * x)
            v += near * (0.9 * a[i] + 0.05 * sum(math.sin(TAU * ph[k] * m) / m for m in (1, 2, 3)))
        o.append(v)
    return o


def siren():
    n = int(4.6 * SR)
    ph, x = 0.0, []
    for i in range(n):
        t = i / SR
        ph += (560.0 + 210.0 * (0.5 - 0.5 * math.cos(TAU * t / 2.3))) / SR
        x.append((math.sin(TAU * ph) + 0.18 * math.sin(TAU * 3 * ph)) * swell(t / 4.6, 0.45))
    for d, g in ((0.19, 0.5), (0.41, 0.38), (0.67, 0.25)):   # (off the buildings)
        k = int(d * SR)
        x = [v + (g * x[i - k] if i >= k else 0.0) for i, v in enumerate(x)]
    return low(low(x, 750.0), 1100.0)


def voices():
    n = int(3.4 * SR)
    mix = [0.0] * n
    vowels = ((730, 1090), (530, 1840), (570, 840), (440, 1020), (660, 1720))
    for k in range(7):
        pitch, amp = rnd.choice((105.0, 125.0, 150.0, 195.0, 220.0)) * rnd.uniform(0.92, 1.08), rnd.uniform(0.4, 1.0)
        t = rnd.uniform(0.0, 0.5)
        while t < 3.1:
            d, (f1, f2), up = rnd.uniform(0.11, 0.26), rnd.choice(vowels), rnd.uniform(0.9, 1.3)
            m, i0, ph, src = int(d * SR), int(t * SR), 0.0, []
            for i in range(m):
                u = i / m
                ph += pitch * (up - 0.25 * u) / SR
                src.append((2.0 * (ph % 1.0) - 1.0 + 0.15 * rnd.uniform(-1, 1)) * swell(u, 0.3))
            p, q = ring(src, f1, 110.0), ring(src, f2, 160.0)
            for i in range(m):
                if i0 + i < n:
                    mix[i0 + i] += amp * (p[i] + 0.6 * q[i])
            t += d + rnd.choice((0.02, 0.04, 0.05, 0.22))
    mix = low(mix, 1900.0)
    return [v * swell(i / n, 0.45) ** 0.5 for i, v in enumerate(mix)]


def geese():
    """Each honk breaks upward and falls back, through the nose: a pulse with every harmonic, two loud resonances, some breath."""
    n = int(1.7 * SR)
    mix = [0.0] * n
    for at, hz, d, amp in ((0.0, 455.0, 0.24, 1.0), (0.30, 480.0, 0.30, 0.95), (0.42, 370.0, 0.26, 0.6), (0.78, 440.0, 0.22, 0.9), (0.88, 395.0, 0.30, 0.65), (1.16, 500.0, 0.34, 0.8)):
        m, i0, ph, src = int(d * SR), int(at * SR), 0.0, []
        for i in range(m):
            u = i / m
            f = hz * (0.72 if u < 0.14 else 1.0 + 0.07 * math.sin(math.pi * u) - 0.16 * max(0.0, u - 0.6))   # (the break)
            ph += f * (1.0 + 0.012 * math.sin(TAU * 47.0 * i / SR)) / SR
            src.append((math.exp(-7.0 * (ph % 1.0)) - 0.14 + 0.05 * rnd.uniform(-1, 1)) * min(1.0, u * 14.0) * min(1.0, (1.0 - u) * 5.0))
        a, b, c = ring(src, 1080.0, 190.0), ring(src, 1950.0, 260.0), ring(src, 3100.0, 420.0)
        for i in range(m):
            if i0 + i < n:
                mix[i0 + i] += amp * (0.12 * src[i] + a[i] + 0.9 * b[i] + 0.4 * c[i])
    return mix


write("goose_honk", geese(), -4.0)
write("city_rev", rev(), -4.0)
write("city_rails", rails(), -4.0, 0.25)
write("city_traffic", traffic(), -4.0, 0.3)
write("city_siren", siren(), -9.0, 0.3)
write("city_voices", voices(), -6.0, 0.2)
