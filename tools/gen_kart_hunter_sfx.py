#!/usr/bin/env python3
"""Sounds for the kart items that hunt you (2026-12-21, waves 2 and 3). CC0: all synthesized here in plain Python, no samples.

    python3 tools/gen_kart_hunter_sfx.py

Writes audio/<event>/<event>.ogg (mono Ogg Vorbis; needs ffmpeg): kart_rotor (a loop of helicopter blades), kart_lock (the
missile's beep; the game plays it faster and faster), kart_whistle (something heavy coming down), kart_radio (a call for the
gunship), kart_pilot (the flamethrower's gas lighting), kart_siren (a loop: the police car)."""
import math
import os
import random
import struct
import subprocess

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


write("kart_siren", siren(), -7.0, 0.0)
write("kart_rotor", rotor(), -4.0, 0.0)
write("kart_lock", lock(), -6.0)
write("kart_whistle", whistle(), -8.0)
write("kart_radio", radio(), -8.0)
write("kart_pilot", pilot(), -6.0)
