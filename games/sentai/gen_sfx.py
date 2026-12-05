#!/usr/bin/env python3
"""SENTAI vs KAIJU's sound effects: an over-the-top tokusatsu / anime sound pass, made for SmuckoDome.

    python3 -m venv /tmp/sfx && /tmp/sfx/bin/pip install numpy scipy
    /tmp/sfx/bin/python games/sentai/gen_sfx.py --kenney "<Kenney All-in-1>/Audio"
        -> audio/st_<event>/st_<event>_<n>.ogg   (then: godot --headless --path . --import)

Everything is synthesized here (numpy/scipy: oscillators, filtered noise, formant "voices", convolution
reverb), with a few CC0 layers from Kenney's audio packs (www.kenney.nl, Creative Commons Zero) mixed in and
re-processed (punch / metal / explosion / sword / whoosh impacts, and the Fighter voice pack's "combo!").
The shouted words (HENSHIN!!, GATTAI!!, KYODAIKA!!, FINAL ATTACK!!...) and the pose kiai were placeholders from a
little formant synthesizer here; the game's voices are now VOICEVOX lines from games/sentai/gen_voices.py, so this
script still synthesizes those placeholders (the random stream, and so every other sound, stays the same) but
no longer writes them (VOICED). The result is CC0 (Kenney's layers are CC0).

Deterministic (fixed seed). Mono, 44.1 kHz, Ogg Vorbis q3. Levels: peaks normalized per family so the
heaviest hits sit with the shared "boom" set and the stingers under the announcer (see LEVEL)."""
import argparse
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np
import scipy.signal as sg

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "audio")
rng = np.random.default_rng(20261204)
KEN = ""

# ================================================================== basics


def T(d):
    return np.arange(int(d * SR)) / SR


def n_(d):
    return int(d * SR)


def noise(d):
    return rng.uniform(-1.0, 1.0, n_(d))


def _filt(x, kind, f, order=2):
    if isinstance(f, (list, tuple)):
        w = [min(0.99, max(1e-4, v / (SR / 2))) for v in f]
    else:
        w = min(0.99, max(1e-4, f / (SR / 2)))
    sos = sg.butter(order, w, kind, output="sos")
    return sg.sosfilt(sos, x)


def lp(x, f, o=2):
    return _filt(x, "lowpass", f, o)


def hp(x, f, o=2):
    return _filt(x, "highpass", f, o)


def bp(x, f0, f1, o=2):
    return _filt(x, "bandpass", [f0, f1], o)


def sweep_lp(x, f0, f1, steps=24):
    """A lowpass whose cutoff glides f0 -> f1 (blockwise)."""
    out = np.zeros_like(x)
    blk = max(1, len(x) // steps)
    zi = None
    for k in range(0, len(x), blk):
        f = f0 * (f1 / f0) ** min(1.0, k / max(1, len(x)))
        sos = sg.butter(2, min(0.99, f / (SR / 2)), "lowpass", output="sos")
        if zi is None:
            zi = np.zeros((sos.shape[0], 2))
        out[k:k + blk], zi = sg.sosfilt(sos, x[k:k + blk], zi=zi)
    return out


def expd(d, tau):
    return np.exp(-T(d) / tau)


def ad(d, a, tau=None):
    t = T(d)
    e = np.minimum(1.0, t / max(a, 1e-4))
    if tau is not None:
        e *= np.exp(-np.maximum(0.0, t - a) / tau)
    return e


def fade(x, fi=0.003, fo=0.02):
    x = x.copy()
    a, b = min(len(x), n_(fi)), min(len(x), n_(fo))
    if a:
        x[:a] *= np.linspace(0, 1, a)
    if b:
        x[-b:] *= np.linspace(1, 0, b)
    return x


def osc(f, d=None, kind="sine", ph0=0.0):
    """f: Hz (scalar or per-sample array)."""
    if np.isscalar(f):
        f = np.full(n_(d), float(f))
    ph = (np.cumsum(f) / SR + ph0) % 1.0
    if kind == "sine":
        return np.sin(2 * np.pi * ph)
    if kind == "saw":
        return 2 * ph - 1
    if kind == "square":
        return np.where(ph < 0.5, 1.0, -1.0)
    if kind == "tri":
        return 4 * np.abs(ph - 0.5) - 1
    raise ValueError(kind)


def glide(f0, f1, d, curve="exp"):
    k = np.linspace(0, 1, n_(d))
    if curve == "exp":
        return f0 * (f1 / f0) ** k
    return f0 + (f1 - f0) * k


def dist(x, drive=3.0):
    return np.tanh(x * drive) / np.tanh(drive)


def crush(x, bits=6, keep=3):
    q = 2 ** bits
    y = np.round(x * q) / q
    y = np.repeat(y[::keep], keep)[:len(x)]
    return y


def norm(x, peak=0.9):
    m = np.max(np.abs(x)) if len(x) else 0.0
    return x * (peak / m) if m > 1e-9 else x


def speed(x, r):
    """Resample: r > 1 = faster + higher."""
    if abs(r - 1.0) < 1e-3:
        return x
    n = max(2, int(len(x) / r))
    return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)


_IR = {}


def reverb(x, size=1.2, mix=0.3, damp=5000.0, pre=0.01):
    key = (size, damp)
    if key not in _IR:
        ir = rng.uniform(-1, 1, n_(size)) * np.exp(-T(size) / (size / 6.0))
        ir = lp(ir, damp)
        ir[:n_(pre)] = 0
        _IR[key] = ir / np.sqrt(np.sum(ir ** 2))
    wet = sg.fftconvolve(x, _IR[key])[: len(x) + n_(size)]
    dry = np.concatenate([x, np.zeros(len(wet) - len(x))])
    return dry * (1 - mix) + wet * mix * 1.6


def slap(x, dt=0.09, g=0.35, n=3):
    out = np.concatenate([x, np.zeros(n_(dt * n))])
    for k in range(1, n + 1):
        out[n_(dt * k): n_(dt * k) + len(x)] += x * (g ** k)
    return out


class Mix:
    def __init__(self):
        self.parts = []

    def add(self, x, at=0.0, g=1.0):
        self.parts.append((n_(at), x * g))
        return self

    def out(self):
        n = max(o + len(x) for o, x in self.parts)
        y = np.zeros(n)
        for o, x in self.parts:
            y[o:o + len(x)] += x
        return y


def ken(rel):
    """A Kenney CC0 sample (decoded by ffmpeg), mono float."""
    p = os.path.join(KEN, rel)
    if not os.path.exists(p):
        sys.exit("missing Kenney file: %s (pass --kenney <All-in-1>/Audio)" % p)
    raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", p, "-f", "f32le", "-ac", "1", "-ar", str(SR), "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def trim(x, thr=0.002):
    idx = np.where(np.abs(x) > thr)[0]
    if len(idx) == 0:
        return x
    return x[max(0, idx[0] - 20): idx[-1] + 1]


# ================================================================== instruments

def thump(f0=110, f1=40, d=0.4, tau=0.12):
    return osc(glide(f0, f1, d), kind="sine") * expd(d, tau)


def whoosh(d=0.35, f0=400, f1=3000, peak=0.6):
    t = T(d)
    env = np.sin(np.pi * np.minimum(1.0, t / d)) ** 2
    x = noise(d)
    out = np.zeros_like(x)
    blk = n_(0.01)
    for k in range(0, len(x), blk):
        f = f0 * (f1 / f0) ** (k / len(x))
        out[k:k + blk] = bp(x[max(0, k - 400):k + blk], f * 0.6, f * 1.5)[-len(x[k:k + blk]):]
    return out * env * peak * 3


def crackle(d=0.6, rate=120, tau=0.25, f0=1500, f1=6000):
    x = np.zeros(n_(d))
    nclicks = int(rate * d)
    for _ in range(nclicks):
        i = int(rng.uniform(0, 1) ** 1.6 * (len(x) - 300))
        ln = int(rng.uniform(40, 260))
        x[i:i + ln] += rng.uniform(-1, 1, ln) * rng.uniform(0.3, 1.0)
    return bp(x, f0, f1) * expd(d, tau)


def explosion(d=1.6, low=1.0, bright=1.0, tau=0.35, sub=55.0):
    nz = noise(d)
    body = sweep_lp(nz, 6000 * bright, 300) * ad(d, 0.004, tau)
    rumble = lp(noise(d), 180) * ad(d, 0.01, tau * 1.8) * 3.0
    s = thump(sub * 2.2, sub * 0.7, d, tau * 0.7) * 0.9 * low
    m = Mix().add(body, g=0.9).add(rumble, g=0.6 * low).add(s).add(crackle(d, 90, tau * 1.2), g=0.35)
    return dist(m.out(), 1.6)


def bell(f, d=1.5, tau=0.5, parts=((1, 1.0), (2.76, 0.5), (5.4, 0.25), (8.9, 0.12))):
    out = np.zeros(n_(d))
    for r, g in parts:
        out += osc(f * r, d) * g * expd(d, tau / (1 + r * 0.25))
    return out


def sparkle(d=0.9, base=1568.0, n=7, step=0.045):
    m = Mix()
    scale = [1, 1.26, 1.5, 2.0, 2.52, 3.0, 4.0, 5.04]
    for k in range(n):
        m.add(bell(base * scale[k % len(scale)], 0.6, 0.18), at=k * step, g=0.35)
    m.add(hp(noise(d), 6000) * expd(d, 0.25), g=0.12)
    return m.out()


def gong(f=95.0, d=4.0, g=1.0):
    parts = [(1, 1.0), (1.47, 0.7), (1.93, 0.6), (2.41, 0.5), (2.88, 0.35), (3.6, 0.3), (4.3, 0.25), (5.7, 0.15), (7.1, 0.1)]
    t = T(d)
    out = np.zeros(len(t))
    for r, a in parts:
        bend = 1.0 + 0.02 * (1 - np.exp(-t / 0.4))
        out += osc(f * r * bend, kind="sine") * a * np.exp(-t / (d / (0.6 + r * 0.3)))
    swell = hp(noise(d), 2500) * np.exp(-t / 1.2) * np.minimum(1.0, t / 0.25) * 0.15
    hit = thump(180, 70, 0.3, 0.06) * 0.5
    return dist(Mix().add(out * 0.4 * g).add(swell).add(hit).out(), 1.3)


def taiko(f=95.0, d=0.8):
    return Mix().add(thump(f * 1.6, f * 0.8, d, 0.16)).add(lp(noise(0.06), 1200) * expd(0.06, 0.012), g=0.6).out()


def cymbal(d=2.0, tau=0.7):
    return hp(noise(d), 4500, 3) * ad(d, 0.002, tau)


def brass(freqs, d, a=0.03, tau=None, bright=3500, vib=0.0, det=0.006):
    t = T(d)
    out = np.zeros(len(t))
    for f in freqs:
        for k in (-1, 0, 1):
            ff = f * (1 + det * k) * (1 + vib * np.sin(2 * np.pi * 5.5 * t) * np.minimum(1, t * 2))
            out += osc(ff, kind="saw") * 0.33
    env = np.minimum(1.0, t / a)
    if tau:
        env *= np.exp(-t / tau)
    else:
        env *= np.minimum(1.0, (d - t) / 0.08).clip(0, 1)
    y = sweep_lp(out * env, 700, bright)
    return y / max(1, len(freqs)) * 0.8


def hz(note):
    names = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
    n = names[note[0]]
    i = 1
    if note[i] == "#":
        n += 1
        i += 1
    elif note[i] == "b":
        n -= 1
        i += 1
    return 440.0 * 2 ** ((n + 12 * (int(note[i:]) + 1) - 69) / 12.0)


def chord(notes):
    return [hz(x) for x in notes.split()]


def slide_whistle(f0, f1, d, wob=0.0):
    t = T(d)
    f = glide(f0, f1, d) * (1 + wob * np.sin(2 * np.pi * 7 * t))
    x = osc(f, kind="sine") + 0.15 * osc(f * 2, kind="sine")
    x += lp(noise(d), 3000) * 0.05
    return x * np.minimum(1, t / 0.03) * np.minimum(1, (d - t) / 0.05).clip(0, 1)


def boing(f=180, d=0.6):
    t = T(d)
    fr = f * (1 + 0.6 * np.exp(-t / 0.08)) * (1 + 0.08 * np.sin(2 * np.pi * 14 * t) * np.exp(-t / 0.3))
    return osc(fr, kind="sine") * expd(d, 0.2)


def servo(d=0.35, f0=320, f1=520, g=1.0):
    t = T(d)
    f = glide(f0, f1, d)
    x = osc(f, kind="saw") * 0.5 + osc(f * 2.01, kind="square") * 0.2
    x = bp(x, 400, 3000)
    x *= (0.8 + 0.2 * np.sin(2 * np.pi * 60 * t))
    return x * np.minimum(1, t / 0.02) * np.minimum(1, (d - t) / 0.05).clip(0, 1) * g


def hiss(d=0.5, tau=0.18):
    return hp(noise(d), 3000) * ad(d, 0.005, tau)


# ------------------------------------------------------------------ formant "voices"

VOW = {
    "a": [(800, 90, 1.0), (1250, 110, 0.55), (2600, 160, 0.25), (3500, 200, 0.12)],
    "e": [(520, 70, 1.0), (1850, 110, 0.5), (2600, 150, 0.3), (3500, 200, 0.12)],
    "i": [(320, 60, 1.0), (2350, 120, 0.45), (3000, 160, 0.3), (3700, 200, 0.12)],
    "o": [(520, 80, 1.0), (850, 90, 0.6), (2550, 150, 0.2), (3400, 200, 0.08)],
    "u": [(350, 70, 1.0), (850, 90, 0.4), (2400, 150, 0.15), (3300, 200, 0.06)],
    "n": [(260, 60, 1.0), (1800, 200, 0.12), (2700, 250, 0.08)],
    "r": [(450, 80, 1.0), (1300, 120, 0.4), (1700, 150, 0.3)],
    "y": [(300, 60, 1.0), (2200, 120, 0.5), (3000, 160, 0.3)],
}


def resonate(x, f, bw):
    r = np.exp(-np.pi * bw / SR)
    a = [1.0, -2 * r * np.cos(2 * np.pi * f / SR), r * r]
    return sg.lfilter([1 - r], a, x)


def formants(x, vowel, shift=1.0):
    out = np.zeros_like(x)
    for f, bw, g in VOW[vowel]:
        out += resonate(x, f * shift, bw * shift) * g
    return out


def glottal(f0arr, rough=0.0):
    ph = np.cumsum(f0arr) / SR % 1.0
    src = (2 * ph - 1) - 0.4 * np.sin(2 * np.pi * ph)   # bright buzz
    src = lp(src, 5000) + rough * rng.uniform(-1, 1, len(src))
    return src


def say(phones, f0, shift=1.0, rough=0.08, breath=0.05):
    """phones: [(ph, dur)], ph in VOW keys, or consonants 'h','sh','s','f','k','t','g','d','-' (closure).
    f0: [(time, Hz), ...] contour."""
    total = sum(d for _, d in phones)
    tt = T(total + 0.3)
    ks = [p[0] for p in f0]
    vs = [p[1] for p in f0]
    f = np.interp(tt, ks, vs)
    f *= 1 + 0.012 * np.sin(2 * np.pi * 6.2 * tt) * np.minimum(1, tt / 0.3)
    f *= 1 + 0.01 * lp(rng.uniform(-1, 1, len(tt)), 20) * 10
    src = glottal(f, rough)
    out = np.zeros(len(tt) + n_(0.1))
    pos = 0.0
    xf = 0.025
    for i, (ph, d) in enumerate(phones):
        s0, s1 = n_(max(0.0, pos - xf)), n_(pos + d + xf)
        seg_n = s1 - s0
        if ph in VOW:
            seg = formants(src[s0:s1] if s1 <= len(src) else np.pad(src[s0:], (0, s1 - len(src))), ph, shift)
            seg += formants(rng.uniform(-1, 1, seg_n), ph, shift) * breath
            if ph == "n":
                seg *= 0.6
        elif ph == "h":
            nxt = phones[i + 1][0] if i + 1 < len(phones) and phones[i + 1][0] in VOW else "a"
            seg = formants(rng.uniform(-1, 1, seg_n), nxt, shift) * 0.5
        elif ph == "sh":
            seg = bp(rng.uniform(-1, 1, seg_n), 1800, 6500) * 0.35
        elif ph == "s":
            seg = bp(rng.uniform(-1, 1, seg_n), 4500, 10000) * 0.3
        elif ph == "f":
            seg = bp(rng.uniform(-1, 1, seg_n), 1200, 8000) * 0.15
        elif ph in ("k", "t", "g", "d"):
            seg = np.zeros(seg_n)
            b = min(seg_n, n_(0.03))
            band = (1500, 4500) if ph in ("k", "g") else (3000, 8000)
            seg[:b] = bp(rng.uniform(-1, 1, b), *band) * np.exp(-np.arange(b) / (SR * 0.008)) * 1.2
            if ph in ("g", "d"):
                vb = min(seg_n, n_(0.04))
                seg[:vb] += formants(src[s0:s0 + vb], "a", shift)[:vb] * 0.3
        else:   # closure
            seg = np.zeros(seg_n)
        w = np.ones(seg_n)
        k = min(seg_n // 2, n_(xf))
        if k:
            w[:k] = np.linspace(0, 1, k)
            w[-k:] = np.linspace(1, 0, k)
        out[s0:s0 + seg_n] += seg[:seg_n] * w
        pos += d
    return norm(out[: n_(total + 0.1)], 0.9)


def shout(phones, f0, shift=1.05, verb=0.35, double=True, grit=2.2):
    """Anime-announcer treatment: an octave-down double, drive, a crushed slapback and a big hall."""
    v = say(phones, f0, shift)
    if double:
        lo = say(phones, [(t, f * 0.5) for t, f in f0], shift * 0.92, rough=0.12)
        hi = say(phones, [(t, f * 1.01) for t, f in f0], shift * 1.04)
        n = min(len(v), len(lo), len(hi))
        v = v[:n] + 0.55 * lo[:n] + 0.4 * hi[:n]
    v = dist(norm(v, 0.9), grit)
    v = Mix().add(v).add(crush(v, 5, 2) * 0.12).out()
    v = slap(v, 0.11, 0.3, 2)
    return reverb(hp(v, 120), 1.6, verb, 6000)


def chorus_shout(phones, f0, voices=5, spread=0.04, shift=1.0):
    """A squad yelling together: detuned, slightly late copies."""
    m = Mix()
    for k in range(voices):
        r = 1 + rng.uniform(-spread, spread)
        m.add(say(phones, [(t, f * r) for t, f in f0], shift * rng.uniform(0.95, 1.1), rough=0.1), at=rng.uniform(0, 0.035), g=0.6)
    v = dist(norm(m.out(), 0.9), 1.8)
    return reverb(hp(v, 150), 1.4, 0.3, 6000)


def roar_voice(d=1.6, f0=95, peak=1.35, shift=0.55, screech=1.0, vowels=("a", "o")):
    """A rubber-suit monster roar: rough low buzz through big-throat vowels, a screech on top, growl AM."""
    t = T(d)
    contour = f0 * (1 + (peak - 1) * np.sin(np.pi * np.minimum(1, t / (d * 0.8))) ** 0.7)
    contour *= 1 + 0.04 * lp(rng.uniform(-1, 1, len(t)), 30) * 8
    src = glottal(contour, 0.5)
    src *= 1 + 0.6 * np.sin(2 * np.pi * 28 * t)                  # growl
    half = len(t) // 2
    a = formants(src, vowels[0], shift)
    b = formants(src, vowels[1], shift)
    mixv = np.concatenate([np.linspace(1, 0, half), np.zeros(len(t) - half)])
    body = a * mixv + b * (1 - mixv)
    scr = osc(contour * 9.7, kind="saw") * 0.25 + osc(contour * 13.1, kind="square") * 0.08   # the screech
    scr = bp(scr, 1200, 4500) * np.sin(np.pi * np.minimum(1, t / d)) ** 1.5 * screech
    breath = bp(noise(d), 300, 2500) * 0.25
    env = np.minimum(1, t / 0.08) * np.minimum(1, (d - t) / 0.35).clip(0, 1)
    y = dist(norm(body, 1.0) + scr + breath, 3.5) * env
    return reverb(y, 2.0, 0.35, 4000)


def crowd(d=2.2, n=28, vowel_set=("a", "e", "o")):
    m = Mix()
    for _ in range(n):
        dd = rng.uniform(0.8, d * 0.9)
        f0 = rng.uniform(140, 380)
        v = say([(rng.choice(vowel_set), dd)], [(0, f0 * 0.9), (0.15, f0 * 1.15), (dd, f0)], rng.uniform(0.95, 1.25), rough=0.2, breath=0.2)
        m.add(v * np.sin(np.pi * np.linspace(0, 1, len(v))) ** 0.5, at=rng.uniform(0, 0.25), g=rng.uniform(0.2, 0.45))
    claps = np.zeros(n_(d))
    for _ in range(int(d * 60)):
        i = int(rng.uniform(0, len(claps) - 800))
        claps[i:i + 600] += bp(rng.uniform(-1, 1, 600), 800, 4000) * np.exp(-np.arange(600) / 90) * rng.uniform(0.3, 1)
    m.add(claps * np.linspace(1, 0.3, len(claps)), g=0.5)
    return reverb(lp(m.out(), 7000), 1.2, 0.3)


# ================================================================== the sounds

def S():
    out = {}
    W = [ken("Foley Sounds/Audio/Woosh/woosh%d.ogg" % i) for i in (1, 2, 3, 5, 7)]
    PUNCH_M = [trim(ken("Impact Sounds/Audio/impactPunch_medium_%03d.ogg" % i)) for i in range(5)]
    PUNCH_H = [trim(ken("Impact Sounds/Audio/impactPunch_heavy_%03d.ogg" % i)) for i in range(5)]
    METAL_H = [trim(ken("Impact Sounds/Audio/impactMetal_heavy_%03d.ogg" % i)) for i in range(5)]
    SCI_MET = [trim(ken("Sci-Fi Sounds/Audio/impactMetal_%03d.ogg" % i)) for i in range(5)]
    EXPL = [trim(ken("Sci-Fi Sounds/Audio/explosionCrunch_%03d.ogg" % i)) for i in range(5)]
    LOWX = [trim(ken("Sci-Fi Sounds/Audio/lowFrequency_explosion_%03d.ogg" % i)) for i in range(2)]
    SOFT = [trim(ken("Impact Sounds/Audio/impactSoft_heavy_%03d.ogg" % i)) for i in range(5)]
    PLANK = [trim(ken("Impact Sounds/Audio/impactPlank_medium_%03d.ogg" % i)) for i in range(5)]
    SWORD = [trim(ken("Foley Sounds/Audio/Swords/swordMetal%d.ogg" % i)) for i in range(1, 8)]
    LASER = [trim(ken("Sci-Fi Sounds/Audio/laserLarge_%03d.ogg" % i)) for i in range(5)]
    COMBO_VO = trim(ken("Voiceover Pack Fighter/Audio/combo.ogg"))

    # ---------------------------------------------------------------- heroes
    out["st_punch"] = [norm(Mix().add(speed(PUNCH_M[i], 1.1)).add(whoosh(0.12, 900, 3500, 0.3)).add(
        hp(noise(0.03), 2500) * expd(0.03, 0.006), g=0.5).add(thump(220, 90, 0.15, 0.04), g=0.5).out(), 0.8) for i in range(4)]
    out["st_whiff"] = [norm(Mix().add(speed(W[i], 1.35), g=0.6).add(whoosh(0.18, 700, 2600, 0.2)).out(), 0.5)[: n_(0.35)] for i in range(3)]
    out["st_combo"] = []
    for i in range(3):
        m = Mix().add(speed(PUNCH_H[i], 0.85), g=1.0).add(thump(160, 45, 0.5, 0.12), g=0.9)
        m.add(explosion(0.7, 0.6, 1.2, 0.12), g=0.45).add(bell(hz("E6"), 1.0, 0.35), at=0.03, g=0.25)
        m.add(sparkle(0.7, 2093, 5, 0.035), at=0.05, g=0.5)
        m.add(reverb(COMBO_VO * 0.9, 1.3, 0.3), at=0.12, g=0.9)
        out["st_combo"].append(norm(m.out(), 0.95))
    out["st_pose_boom"] = []
    for i in range(4):
        m = Mix().add(speed(EXPL[i], 0.9 + 0.08 * i), g=0.8).add(explosion(1.4, 0.9, 1.1, 0.3), g=0.7)
        m.add(sparkle(1.0, [1568, 1760, 2093, 1397][i], 7, 0.04), at=0.08, g=0.6)
        m.add(bell(hz(["C6", "D6", "E6", "G5"][i]), 1.4, 0.6), at=0.05, g=0.22)
        out["st_pose_boom"].append(norm(reverb(m.out(), 1.4, 0.2), 0.95))
    # the pose shout: a whoosh then "HA!" / "TOH!" / "YAH!" / "SHAA!"
    shouts = [
        ([("h", 0.05), ("a", 0.28)], [(0, 300), (0.1, 360), (0.33, 300)]),
        ([("t", 0.04), ("o", 0.3)], [(0, 340), (0.1, 390), (0.34, 320)]),
        ([("y", 0.06), ("a", 0.3)], [(0, 320), (0.12, 400), (0.36, 330)]),
        ([("sh", 0.08), ("a", 0.32)], [(0, 280), (0.15, 350), (0.4, 290)]),
    ]
    out["st_pose_vo"] = []
    for i, (ph, f0) in enumerate(shouts):
        v = shout(ph, f0, 1.08 + 0.05 * (i % 2), 0.25, True, 1.8)
        m = Mix().add(speed(W[i], 1.0) * 0.8).add(whoosh(0.3, 500, 4000, 0.35)).add(v, at=0.12, g=0.85)
        out["st_pose_vo"].append(norm(m.out(), 0.85))
    out["st_team_pose"] = []
    for i in range(2):
        m = Mix()
        for k in range(6):   # a rainbow wall of stacked explosions
            m.add(explosion(1.6, 1.0, 1.0 + 0.1 * k, 0.35), at=k * 0.11, g=0.5)
            m.add(speed(EXPL[(k + i) % 5], 0.8 + 0.07 * k), at=k * 0.11, g=0.35)
        m.add(gong(88 + 10 * i, 4.0), at=0.05, g=0.9).add(cymbal(2.5, 0.9), at=0.05, g=0.25)
        m.add(crowd(2.6), at=0.35, g=0.8).add(sparkle(1.4, 2093, 8, 0.05), at=0.6, g=0.5)
        out["st_team_pose"].append(norm(reverb(m.out(), 2.0, 0.2), 0.97))
    grunts = [
        ([("u", 0.05), ("g", 0.03), ("a", 0.2)], [(0, 230), (0.1, 260), (0.28, 180)]),
        ([("g", 0.03), ("u", 0.05), ("a", 0.25)], [(0, 280), (0.1, 330), (0.33, 200)]),
        ([("h", 0.03), ("u", 0.24)], [(0, 300), (0.27, 190)]),
    ]
    out["st_hero_hit"] = []
    for i, (ph, f0) in enumerate(grunts):
        m = Mix().add(speed(PUNCH_H[i + 1], 1.0), g=0.9).add(shout(ph, f0, 1.1, 0.18, True, 1.6), at=0.03, g=0.7)
        m.add(slide_whistle(1400, 500, 0.3), at=0.05, g=0.12)
        out["st_hero_hit"].append(norm(m.out(), 0.8))
    # KO (the small kaiju is beaten): bonk, a slide-whistle fall, dizzy birdies
    out["st_ko"] = []
    for i in range(2):
        m = Mix().add(bell(620 + 80 * i, 0.8, 0.12, ((1, 1), (2.4, 0.4))) * 0.6).add(speed(PUNCH_H[4 - i], 0.9))
        m.add(slide_whistle(1700, 260, 0.9, 0.0), at=0.1, g=0.4).add(boing(120, 0.7), at=1.0, g=0.6)
        for k in range(6):
            m.add(osc(glide(3000 + 300 * (k % 2), 4200, 0.07), kind="sine") * expd(0.07, 0.03), at=1.1 + k * 0.12, g=0.18)
        out["st_ko"].append(norm(reverb(m.out(), 0.8, 0.2), 0.85))

    # ---------------------------------------------------------------- kaiju
    out["st_kaiju_step"] = []
    for i in range(4):
        crunch = bp(noise(0.3), 900, 3500) * expd(0.3, 0.05) * 0.6 + crackle(0.3, 160, 0.08, 1500, 5000) * 0.8
        m = Mix().add(thump(80 - 6 * i, 32, 0.6, 0.16), g=1.0).add(speed(SOFT[i], 0.55), g=0.7).add(crunch, at=0.01)
        out["st_kaiju_step"].append(norm(reverb(dist(m.out(), 1.5), 0.9, 0.18, 3000), 0.85))
    out["st_roar"] = []
    for i, (d, f0, pk, sh, vw) in enumerate([(1.7, 95, 1.4, 0.55, ("a", "o")), (1.4, 120, 1.5, 0.6, ("e", "a")),
                                             (2.0, 80, 1.3, 0.5, ("o", "u")), (1.2, 140, 1.6, 0.65, ("a", "e"))]):
        out["st_roar"].append(norm(roar_voice(d, f0, pk, sh, 1.0, vw), 0.92))
    out["st_swipe"] = []
    for i in range(3):
        flap = lp(noise(0.12), 900) * expd(0.12, 0.03)
        scrape = bp(noise(0.25), 2500, 7000) * ad(0.25, 0.02, 0.06) * (1 + 0.5 * np.sin(2 * np.pi * 45 * T(0.25)))
        m = Mix().add(speed(W[(i + 2) % 5], 0.7) * 0.9).add(whoosh(0.3, 250, 1800, 0.5)).add(flap, at=0.12, g=0.6).add(scrape, at=0.14, g=0.5)
        out["st_swipe"].append(norm(m.out(), 0.75))
    out["st_tail_stomp"] = []
    for i in range(2):
        m = Mix().add(thump(110, 30, 0.9, 0.22)).add(speed(SOFT[i + 2], 0.45), g=0.8).add(explosion(1.0, 1.2, 0.5, 0.25), g=0.5)
        m.add(crackle(0.6, 200, 0.2, 1200, 5000), g=0.7).add(boing(95 + 15 * i, 0.6), at=0.05, g=0.35)
        out["st_tail_stomp"].append(norm(reverb(m.out(), 1.2, 0.2), 0.92))
    # buildings: a cardboard crumple + toy-city rubble (little plastic bits rattling)
    out["st_collapse"] = []
    for i in range(4):
        d = 1.1 + 0.15 * i
        crumple = crackle(d, 260 + 40 * i, d * 0.35, 700, 4500) * 1.4
        thud = Mix().add(speed(PLANK[i], 0.7), g=0.6).add(thump(150, 60, 0.4, 0.09), g=0.6).out()
        bits = np.zeros(n_(d))
        for _ in range(40 + 8 * i):
            at = int(rng.uniform(0.15, 0.95) ** 0.7 * (len(bits) - n_(0.06)))
            f = rng.uniform(1800, 5200)
            ping = osc(f, 0.05) * expd(0.05, 0.008) * rng.uniform(0.2, 0.7)
            bits[at:at + len(ping)] += ping
        m = Mix().add(crumple).add(thud, at=0.02).add(bits, at=0.1, g=0.5).add(lp(noise(d), 400) * ad(d, 0.05, d * 0.3), g=0.6)
        out["st_collapse"].append(norm(reverb(m.out(), 1.0, 0.15, 4000), 0.8))
    out["st_bhit"] = []
    for i in range(3):
        m = Mix().add(speed(PLANK[i + 1], 0.85), g=0.7).add(crackle(0.25, 200, 0.06, 900, 4000), g=0.8).add(thump(170, 80, 0.2, 0.05), g=0.4)
        out["st_bhit"].append(norm(m.out(), 0.6))
    # KYODAIKA: a 3 s rising power-up swell over a rumble, ending in a sub drop
    out["st_grow"] = []
    for i in range(2):
        d = 3.2
        t = T(d)
        rise = np.zeros(len(t))
        for k, r in enumerate((1, 1.5, 2, 3, 4)):
            rise += osc(glide(70 * r * (1 + 0.01 * i), 520 * r, d), kind="saw") * (0.35 / (1 + k * 0.5))
        rise = sweep_lp(rise, 300, 7000) * (t / d) ** 1.4
        trem = 1 + 0.35 * np.sin(2 * np.pi * glide(4, 22, d, "lin").cumsum() / SR)
        nz = sweep_lp(noise(d), 400, 9000) * (t / d) ** 2 * 0.5
        rum = lp(noise(d), 120) * 2.5 * np.minimum(1, t / 0.4)
        m = Mix().add(dist(rise * trem, 1.6), g=0.8).add(nz).add(rum, g=0.8).add(sparkle(0.9, 1760, 7, 0.06), at=d - 0.7, g=0.4)
        m.add(thump(90, 28, 1.3, 0.4), at=d - 0.05, g=1.2).add(speed(LOWX[i], 0.8), at=d - 0.05, g=0.8)
        out["st_grow"].append(norm(reverb(m.out(), 1.8, 0.2), 0.95))
    out["st_claw"] = []
    for i in range(3):
        m = Mix().add(speed(W[i], 0.5), g=1.0).add(whoosh(0.5, 150, 1200, 0.7)).add(speed(EXPL[i + 1], 0.7), at=0.3, g=0.7)
        m.add(crackle(0.8, 220, 0.25, 900, 4500), at=0.3, g=0.7).add(thump(100, 35, 0.6, 0.14), at=0.3)
        out["st_claw"].append(norm(reverb(m.out(), 1.4, 0.2), 0.92))
    # the ATOMIC SNEEZE: "aah... AAH..." then CHOO, then the beam
    out["st_sneeze"] = []
    for i in range(2):
        sh = 0.6 + 0.05 * i
        a1 = say([("h", 0.04), ("a", 0.2)], [(0, 150), (0.24, 190)], sh, 0.3)
        a2 = say([("h", 0.03), ("a", 0.17)], [(0, 200), (0.2, 260)], sh, 0.3)
        choo = say([("t", 0.02), ("sh", 0.07), ("u", 0.25)], [(0, 300), (0.12, 330), (0.34, 160)], sh, 0.5)
        choo = Mix().add(choo).add(bp(noise(0.3), 1500, 7000) * ad(0.3, 0.01, 0.08), g=0.6).out()
        d = 1.4
        t = T(d)
        beam = osc(glide(900, 300, d) * (1 + 0.02 * np.sin(2 * np.pi * 40 * t)), kind="saw") * 0.4 + osc(glide(1800, 600, d), kind="square") * 0.12
        beam = bp(beam, 300, 6000) + hp(noise(d), 2000) * 0.35
        beam *= np.minimum(1, t / 0.03) * np.minimum(1, (d - t) / 0.4).clip(0, 1)
        m = Mix().add(dist(a1, 2), g=0.5).add(dist(a2, 2), at=0.24, g=0.6).add(dist(choo, 2.5), at=0.44, g=0.9)
        m.add(beam, at=0.52, g=0.7).add(speed(LASER[i], 0.6), at=0.5, g=0.6).add(explosion(1.0, 1, 1, 0.25), at=1.1, g=0.5)
        out["st_sneeze"].append(norm(reverb(m.out(), 1.6, 0.25), 0.95))
    out["st_slam"] = []
    for i in range(2):
        m = Mix().add(whoosh(0.35, 1200, 200, 0.5)).add(thump(70, 22, 1.6, 0.4), at=0.3, g=1.3).add(speed(LOWX[i], 0.7), at=0.3)
        m.add(explosion(2.0, 1.4, 0.7, 0.5), at=0.3, g=0.6).add(crackle(1.4, 240, 0.5, 700, 4500), at=0.32, g=0.8)
        m.add(lp(noise(2.2), 90) * ad(2.2, 0.05, 0.8) * 3, at=0.3, g=0.7)
        out["st_slam"].append(norm(reverb(m.out(), 2.0, 0.22, 3000), 0.97))

    # ---------------------------------------------------------------- GATTAI
    out["st_beat"] = [norm(Mix().add(bell(1320, 0.15, 0.03, ((1, 1), (2.7, 0.3)))).add(lp(noise(0.02), 3000) * expd(0.02, 0.004), g=0.4).out(), 0.6),
                      norm(Mix().add(bell(990, 0.15, 0.03, ((1, 1), (2.7, 0.3)))).add(lp(noise(0.02), 3000) * expd(0.02, 0.004), g=0.4).out(), 0.6)]
    out["st_sync"] = [norm(Mix().add(bell(f, 0.5, 0.12)).add(bell(f * 1.5, 0.5, 0.1), at=0.04, g=0.6).out(), 0.6) for f in (1046.5, 1174.7, 1318.5, 1568.0)]
    out["st_limb_fly"] = []
    for i in range(3):
        d = 1.2
        jet = sweep_lp(noise(d), 600, 5000) * np.linspace(0.2, 1, n_(d)) ** 2
        jet += osc(glide(200, 900, d), kind="saw") * 0.15 * np.linspace(0, 1, n_(d))
        out["st_limb_fly"].append(norm(fade(jet, 0.1, 0.05), 0.55))
    out["st_limb_lock"] = []
    for i in range(4):
        m = Mix().add(speed(METAL_H[i], 0.65), g=0.9).add(speed(SCI_MET[i], 0.8), g=0.6).add(thump(140, 60, 0.3, 0.07), g=0.7)
        m.add(servo(0.28, 260 + 40 * i, 620 + 40 * i), at=0.05, g=0.45).add(hiss(0.6, 0.2), at=0.18, g=0.45)
        m.add(bell(2200 + 150 * i, 0.4, 0.08), at=0.02, g=0.12)
        out["st_limb_lock"].append(norm(reverb(m.out(), 0.8, 0.15, 4000), 0.85))
    out["st_gattai_hit"] = []
    for i, ch in enumerate(("C4 E4 G4 C5", "D4 F#4 A4 D5")):
        m = Mix().add(brass(chord(ch), 1.8, 0.02, 0.8, 5000), g=1.0).add(brass([f / 2 for f in chord(ch)[:2]], 1.8, 0.02, 0.9, 2000), g=0.7)
        m.add(gong(100, 4.0), g=0.8).add(cymbal(2.4, 0.9), g=0.35).add(taiko(90, 0.9), g=0.9).add(sparkle(1.2, 2093, 8, 0.05), at=0.15, g=0.45)
        m.add(speed(METAL_H[i + 2], 0.5), g=0.6)
        out["st_gattai_hit"].append(norm(reverb(m.out(), 2.0, 0.22), 0.95))
    out["st_robot_step"] = []
    for i in range(4):
        m = Mix().add(servo(0.25, 220 + 20 * i, 380 + 20 * i), g=0.35).add(speed(METAL_H[i], 0.45), at=0.18, g=1.0)
        m.add(thump(75, 28, 0.8, 0.2), at=0.18, g=1.1).add(hiss(0.4, 0.12), at=0.22, g=0.3).add(crackle(0.3, 150, 0.08, 1200, 4500), at=0.19, g=0.5)
        out["st_robot_step"].append(norm(reverb(m.out(), 1.0, 0.18, 3000), 0.85))
    out["st_robot_swing"] = [norm(Mix().add(servo(0.3, 300 + 50 * i, 700, 0.6)).add(speed(W[i + 1], 0.55), at=0.05).out(), 0.6) for i in range(3)]
    out["st_robot_punch"] = []
    for i in range(3):
        m = Mix().add(servo(0.2, 350, 800, 0.4)).add(speed(W[i], 0.6), g=0.5).add(speed(METAL_H[i + 1], 0.6), at=0.15)
        m.add(speed(PUNCH_H[i], 0.6), at=0.15, g=0.8).add(explosion(0.8, 1.0, 0.8, 0.15), at=0.15, g=0.45)
        out["st_robot_punch"].append(norm(reverb(m.out(), 1.2, 0.18), 0.9))
    out["st_double_punch"] = []
    for i in range(2):
        m = Mix().add(speed(METAL_H[i], 0.55)).add(speed(METAL_H[i + 2], 0.62), at=0.04).add(explosion(1.4, 1.2, 1.0, 0.3), g=0.7)
        m.add(bell(hz("A5"), 1.5, 0.5), at=0.02, g=0.3).add(sparkle(1.0, 1760, 7, 0.04), at=0.1, g=0.5).add(taiko(80, 0.8))
        m.add(chorus_shout([("d", 0.04), ("a", 0.12), ("-", 0.03), ("u", 0.1), ("r", 0.05), ("u", 0.25)],
                           [(0, 260), (0.15, 300), (0.56, 280)], 4), at=0.15, g=0.5)
        out["st_double_punch"].append(norm(reverb(m.out(), 1.5, 0.2), 0.95))
    out["st_visor_beam"] = []
    for i in range(3):
        d = 0.9
        t = T(d)
        chg = osc(glide(600, 2400, 0.25), kind="square") * 0.2 * np.linspace(0, 1, n_(0.25))
        zap = osc(glide(2600 - 200 * i, 500, d) * (1 + 0.03 * np.sin(2 * np.pi * 55 * t)), kind="saw") * 0.5
        zap = bp(zap, 300, 7000) * ad(d, 0.005, 0.35) + hp(noise(d), 3000) * ad(d, 0.005, 0.2) * 0.3
        m = Mix().add(chg).add(zap, at=0.22).add(speed(LASER[i + 1], 0.9), at=0.22, g=0.6)
        out["st_visor_beam"].append(norm(reverb(m.out(), 1.0, 0.2), 0.8))
    out["st_cannon"] = []
    for i in range(3):
        m = Mix().add(thump(130, 40, 0.6, 0.12), g=1.0).add(speed(LOWX[i % 2], 1.1), g=0.8).add(explosion(0.9, 0.8, 1.0, 0.16), g=0.5)
        m.add(osc(glide(1800, 700, 0.3), kind="sine") * expd(0.3, 0.15), at=0.05, g=0.12)
        out["st_cannon"].append(norm(reverb(m.out(), 1.2, 0.2), 0.85))
    out["st_hit_boom"] = [norm(Mix().add(speed(EXPL[i], 1.1), g=0.8).add(explosion(0.9, 0.7, 1.1, 0.18), g=0.6).out(), 0.8) for i in range(3)]
    out["st_robot_stomp"] = [norm(reverb(Mix().add(thump(70, 25, 1.0, 0.25), g=1.2).add(speed(METAL_H[i + 3], 0.45)).add(crackle(0.6, 200, 0.2), g=0.6).out(), 1.2, 0.2), 0.9) for i in range(2)]
    out["st_trip"] = []
    for i in range(2):
        m = Mix().add(slide_whistle(1600, 220, 0.8, 0.03), g=0.5).add(servo(0.5, 600, 150, 0.4), g=0.6)
        for k in range(4):
            m.add(speed(METAL_H[(k + i) % 5], 0.5 + 0.1 * k), at=0.75 + k * 0.08, g=0.8)
        m.add(thump(60, 22, 1.2, 0.3), at=0.75, g=1.2).add(crackle(1.0, 220, 0.3, 700, 4500), at=0.76, g=0.7).add(boing(90, 0.8), at=0.9, g=0.5)
        out["st_trip"].append(norm(reverb(m.out(), 1.6, 0.2), 0.95))
    out["st_robot_down"] = []
    for i in range(2):
        d = 1.4
        pd = osc(glide(900, 50, d), kind="saw") * np.linspace(1, 0, n_(d)) * 0.4
        m = Mix().add(lp(pd, 3000)).add(explosion(2.2, 1.3, 1.0, 0.5), at=0.4, g=0.8)
        for k in range(6):
            m.add(speed(METAL_H[(k + i) % 5], 0.45 + 0.12 * k), at=0.45 + k * 0.1, g=0.6)
        out["st_robot_down"].append(norm(reverb(m.out(), 2.0, 0.22), 0.95))

    # ---------------------------------------------------------------- FINAL ATTACK
    out["st_final_charge"] = []
    for i in range(2):
        d = 2.4
        scream = chorus_shout([("h", 0.08), ("a", d - 0.1)], [(0, 220 + 20 * i), (d * 0.8, 420 + 30 * i), (d, 440)], 6, 0.05)
        t = T(d)
        rise = osc(glide(110, 880, d), kind="saw") + osc(glide(165, 1320, d), kind="saw")
        rise = sweep_lp(rise, 300, 8000) * (t / d) ** 1.3 * 0.4
        m = Mix().add(scream, g=0.8).add(rise).add(sweep_lp(noise(d), 500, 9000) * (t / d) ** 2 * 0.3)
        out["st_final_charge"].append(norm(m.out(), 0.9))
    out["st_saber_shing"] = []
    for i in range(2):
        d = 1.6
        ring = sum(osc(f * (1 + 0.004 * np.sin(2 * np.pi * 5 * T(d))), kind="sine") * g * expd(d, 0.6) for f, g in ((3150 + 200 * i, 0.5), (4720, 0.35), (6300, 0.2), (8900, 0.1)))
        scrape = hp(noise(0.35), 3500) * np.linspace(0.3, 1, n_(0.35)) * 0.6
        m = Mix().add(scrape).add(speed(SWORD[i], 0.9), at=0.25, g=0.7).add(ring, at=0.3, g=0.6).add(sparkle(1.0, 2637, 6, 0.04), at=0.3, g=0.4)
        out["st_saber_shing"].append(norm(reverb(m.out(), 1.8, 0.3), 0.85))
    out["st_slash"] = []
    for i in range(2):
        m = Mix().add(speed(W[i + 3], 0.55), g=1.0).add(whoosh(0.45, 300, 6000, 0.7)).add(speed(SWORD[i + 3], 0.8), at=0.25, g=0.8)
        m.add(hp(noise(0.5), 2500) * ad(0.5, 0.002, 0.12), at=0.28, g=0.6).add(osc(glide(5200, 2600, 0.8), kind="sine") * expd(0.8, 0.3), at=0.28, g=0.3)
        m.add(taiko(70, 1.0), at=0.28, g=0.8)
        out["st_slash"].append(norm(reverb(m.out(), 1.8, 0.25), 0.92))
    out["st_final_boom"] = []
    for i in range(2):
        m = Mix()
        for k in range(5):
            m.add(explosion(3.0, 1.5, 1.0, 0.7), at=k * 0.16, g=0.55)
            m.add(speed(EXPL[(k + i) % 5], 0.65 + 0.06 * k), at=k * 0.16, g=0.4)
        m.add(speed(LOWX[i], 0.55), g=1.0).add(thump(60, 20, 2.5, 0.8), g=1.2).add(gong(70, 4.5), at=0.1, g=0.6)
        m.add(crackle(3.0, 200, 1.2, 600, 5000), at=0.2, g=0.6).add(sparkle(1.6, 1568, 8, 0.07), at=0.6, g=0.4)
        out["st_final_boom"].append(norm(reverb(m.out(), 2.8, 0.25, 3500), 0.98))
    # victory: a Saturday-morning brass fanfare + gong + cheering
    vic = [("C5", 0.16), ("C5", 0.08), ("C5", 0.08), ("G5", 0.3), ("E5", 0.16), ("G5", 0.16), ("C6", 0.9)]
    out["st_victory"] = []
    for i, tr in enumerate((1.0, 2 ** (2 / 12))):
        m = Mix()
        t0 = 0.0
        for nm, d in vic:
            m.add(brass([hz(nm) * tr], d + 0.05, 0.015, None, 5000, 0.004 if d > 0.5 else 0), at=t0, g=0.8)
            m.add(brass([hz(nm) * tr / 2 * 1.5], d + 0.05, 0.015, None, 3000), at=t0, g=0.35)
            t0 += d
        m.add(brass([hz(x) * tr for x in ("C4", "E4", "G4")], 0.95, 0.02, None, 3500, 0.004), at=t0 - 0.9, g=0.6)
        m.add(taiko(90), g=0.7).add(taiko(90), at=0.32, g=0.7).add(gong(105, 3.5), at=t0 - 0.9, g=0.6).add(cymbal(2.0, 0.8), at=t0 - 0.9, g=0.3)
        m.add(crowd(2.4), at=t0 - 0.85, g=0.6)
        out["st_victory"].append(norm(reverb(m.out(), 1.8, 0.2), 0.85))
    out["st_defeat"] = []
    for i in range(2):
        m = Mix()
        for k, (nm, d) in enumerate((("G4", 0.35), ("Gb4", 0.35), ("F4", 0.35), ("E4", 1.3))):
            m.add(brass([hz(nm), hz(nm) * 1.19], d + 0.05, 0.03, None, 2200, 0.008 if k == 3 else 0.0), at=k * 0.35, g=0.7)
        m.add(taiko(60, 1.4), at=1.05, g=0.9).add(gong(62, 4.0), at=1.05, g=0.45)
        if i == 1:
            m.add(roar_voice(1.6, 130, 1.5, 0.6, 0.7, ("a", "a")) * 0.5, at=1.2)   # the kaiju gloats
        out["st_defeat"].append(norm(reverb(m.out(), 1.8, 0.25), 0.85))

    # ---------------------------------------------------------------- telops (captions)
    out["st_telop"] = []
    for i in range(3):
        m = Mix().add(whoosh(0.3, 600, 6000, 0.55)).add(taiko(85 + 10 * i, 0.9), at=0.22, g=1.0)
        m.add(brass(chord(["C4 G4 C5", "D4 A4 D5", "Bb3 F4 Bb4"][i]), 0.5, 0.01, 0.2, 5000), at=0.22, g=0.6).add(cymbal(1.2, 0.4), at=0.22, g=0.25)
        out["st_telop"].append(norm(reverb(m.out(), 1.4, 0.2), 0.8))
    out["st_alarm"] = [norm(reverb(Mix().add(brass(chord("A4 C#5 E5"), 0.18, 0.01, 0.1, 5000)).add(brass(chord("A4 C#5 E5"), 0.18, 0.01, 0.1, 5000), at=0.22)
                                   .add(brass(chord("C5 E5 G5"), 0.6, 0.01, 0.4, 6000), at=0.44).add(taiko(90), at=0.44).out(), 1.3, 0.2), 0.8)]
    # the shouted words (stylized announcer)
    vo = {
        "st_vo_henshin": [([("h", 0.06), ("e", 0.16), ("n", 0.08), ("sh", 0.12), ("i", 0.5), ("n", 0.16)],
                           [(0, 240), (0.25, 270), (0.4, 330), (0.95, 380), (1.08, 300)])],
        "st_vo_gattai": [([("g", 0.04), ("a", 0.16), ("-", 0.09), ("t", 0.03), ("a", 0.36), ("i", 0.3)],
                          [(0, 250), (0.2, 270), (0.3, 340), (0.7, 390), (0.98, 320)])],
        "st_vo_gattai_q": [([("g", 0.04), ("a", 0.14), ("-", 0.07), ("t", 0.03), ("a", 0.22), ("i", 0.3)],
                            [(0, 230), (0.2, 240), (0.3, 250), (0.55, 300), (0.8, 430)])],
        "st_vo_kyodaika": [([("k", 0.04), ("y", 0.05), ("o", 0.14), ("d", 0.03), ("a", 0.14), ("i", 0.1), ("k", 0.04), ("a", 0.55)],
                            [(0, 200), (0.2, 220), (0.35, 260), (0.55, 300), (1.09, 240)])],
        "st_vo_final": [([("f", 0.06), ("a", 0.12), ("i", 0.08), ("n", 0.05), ("a", 0.1), ("r", 0.04), ("u", 0.08), ("-", 0.06),
                          ("a", 0.12), ("t", 0.03), ("a", 0.12), ("-", 0.05), ("k", 0.04), ("u", 0.5)],
                         [(0, 260), (0.45, 300), (0.6, 280), (0.8, 330), (1.45, 420)])],
        "st_vo_team": [([("y", 0.05), ("a", 0.2), ("d", 0.03), ("o", 0.12), ("r", 0.04), ("e", 0.12), ("n", 0.06), ("y", 0.04), ("a", 0.5)],
                        [(0, 270), (0.3, 300), (0.55, 340), (1.16, 400)])],
    }
    for k, lst in vo.items():
        out[k] = []
        for ph, f0 in lst:
            if k == "st_vo_team":
                v = chorus_shout(ph, f0, 6, 0.05, 1.05)
            else:
                v = shout(ph, f0, 1.05, 0.35, True, 2.4)
            out[k].append(norm(v, 0.9))
    return out


# Peak level per sound (0..1 full scale). The shared "boom" set peaks around -0.6 dBFS; the announcer
# (announce_big) around -0.9 dBFS. Our telops/voices stay a few dB under it, footsteps and ticks lower still.
LEVEL = {
    "st_punch": 0.72, "st_whiff": 0.4, "st_combo": 0.9, "st_pose_boom": 0.9, "st_pose_vo": 0.7, "st_team_pose": 0.95,
    "st_hero_hit": 0.7, "st_ko": 0.75, "st_kaiju_step": 0.7, "st_roar": 0.9, "st_swipe": 0.65, "st_tail_stomp": 0.9,
    "st_collapse": 0.7, "st_bhit": 0.5, "st_grow": 0.9, "st_claw": 0.9, "st_sneeze": 0.92, "st_slam": 0.95,
    "st_beat": 0.35, "st_sync": 0.45, "st_limb_fly": 0.5, "st_limb_lock": 0.8, "st_gattai_hit": 0.85, "st_robot_step": 0.75,
    "st_robot_swing": 0.5, "st_robot_punch": 0.85, "st_double_punch": 0.92, "st_visor_beam": 0.75, "st_cannon": 0.8,
    "st_hit_boom": 0.75, "st_robot_stomp": 0.85, "st_trip": 0.9, "st_robot_down": 0.92, "st_final_charge": 0.8,
    "st_saber_shing": 0.75, "st_slash": 0.9, "st_final_boom": 0.97, "st_victory": 0.75, "st_defeat": 0.75,
    "st_telop": 0.6, "st_alarm": 0.6, "st_vo_henshin": 0.75, "st_vo_gattai": 0.75, "st_vo_gattai_q": 0.7,
    "st_vo_kyodaika": 0.75, "st_vo_final": 0.75, "st_vo_team": 0.75,
}


# The old placeholder voices: made (same random stream) but not written. gen_voices.py owns audio/st_vo_*.
VOICED = {"st_pose_vo", "st_vo_henshin", "st_vo_gattai", "st_vo_gattai_q", "st_vo_kyodaika", "st_vo_final", "st_vo_team"}


def write(name, i, data, peak):
    data = fade(trim(norm(data, peak), 0.003), 0.002, 0.06)
    d = os.path.join(ROOT, name)
    os.makedirs(d, exist_ok=True)
    pcm = (np.clip(data, -1, 1) * 32000).astype("<i2").tobytes()
    with tempfile.TemporaryDirectory() as tmp:
        wav_p = os.path.join(tmp, "x.wav")
        with wave.open(wav_p, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", wav_p, "-c:a", "libvorbis", "-q:a", "2",
                        os.path.join(d, "%s_%d.ogg" % (name, i + 1))], check=True)
    return len(data) / SR


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--kenney", required=True, help="the Audio/ folder of Kenney's Game Assets All-in-1 (CC0)")
    ap.add_argument("--only", default="", help="comma-separated events to (re)make")
    a = ap.parse_args()
    KEN = a.kenney
    only = set(x for x in a.only.split(",") if x)
    for name, lst in S().items():
        if (only and name not in only) or name in VOICED:
            continue
        d = os.path.join(ROOT, name)
        if os.path.isdir(d):
            for f in os.listdir(d):
                if f.endswith(".ogg") or f.endswith(".ogg.import"):
                    os.remove(os.path.join(d, f))
        lens = [write(name, i, x, LEVEL.get(name, 0.8)) for i, x in enumerate(lst)]
        print("%-16s %d x  %s s" % (name, len(lens), " ".join("%.2f" % v for v in lens)))
