#!/usr/bin/env python3
"""Combat / game sounds for Lunch Wars (lw_*), Deadline (dl_*), the kart race (kart_lap / kart_final /
kart_finish) and the casino tables (cs_*). CC0: picked from Kenney's CC0 audio packs (the owner's
Kenney All-in-1 zip) and the rest synthesized here in plain Python (no samples).

    python3 tools/gen_combat_sfx.py [path/to/Kenney Game Assets All-in-1 3.8.0.zip]

Writes audio/<event>/<event>_<n>.ogg (mono Ogg Vorbis; needs ffmpeg), then run
`godot --headless --path . --import`. Each event gets 2-5 variants; Audio.at() adds pitch jitter.
Levels: peaks normalised per kind so nothing beats the announcer (mean around -14..-24 dB)."""
import math
import os
import random
import struct
import subprocess
import sys
import zipfile

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
ZIP = sys.argv[1] if len(sys.argv) > 1 else os.path.expanduser("~/handoff/Kenney Game Assets All-in-1 3.8.0.zip")
rnd = random.Random(4242)
_zip = None


# ------------------------------------------------------------------ io

def kenney(member, pitch=1.0):
    """A Kenney ogg from the zip as mono float samples (optionally resampled = pitch shifted)."""
    global _zip
    if _zip is None:
        _zip = zipfile.ZipFile(ZIP)
    name = next(n for n in _zip.namelist() if n.endswith(member))
    data = _zip.read(name)
    af = "asetrate=%d,aresample=%d" % (int(SR * pitch), SR) if pitch != 1.0 else "anull"
    out = subprocess.run(["ffmpeg", "-v", "error", "-i", "pipe:0", "-af", af, "-ac", "1", "-ar", str(SR), "-f", "s16le", "pipe:1"],
                         input=data, capture_output=True, check=True).stdout
    n = len(out) // 2
    return [v / 32768.0 for v in struct.unpack("<%dh" % n, out[:n * 2])]


def write(event, idx, x, peak_db=-3.0, fade=0.01):
    x = trim(x)
    pk = max(1e-9, max(abs(v) for v in x))
    g = 10 ** (peak_db / 20.0) / pk
    nf = int(fade * SR)
    n = len(x)
    pcm = bytearray()
    for i, v in enumerate(x):
        v *= g
        if i >= n - nf:
            v *= (n - i) / nf
        pcm += struct.pack("<h", int(max(-1.0, min(1.0, v)) * 32767))
    d = os.path.join(ROOT, event)
    os.makedirs(d, exist_ok=True)
    path = os.path.join(d, "%s_%d.ogg" % (event, idx))
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "pipe:0",
                    "-c:a", "libvorbis", "-q:a", "4", path], input=bytes(pcm), check=True)


def trim(x, floor=0.0015):
    pk = max(1e-9, max(abs(v) for v in x))
    end = len(x)
    while end > 1 and abs(x[end - 1]) < floor * pk:
        end -= 1
    st = 0
    while st < end - 1 and abs(x[st]) < floor * pk * 0.5:
        st += 1
    return x[st:end] + [0.0] * 64


# ------------------------------------------------------------------ dsp

def silence(t):
    return [0.0] * int(t * SR)


def mix(*parts):
    """mix((track, offset_s, gain), ...)"""
    n = max(int(o * SR) + len(t) for t, o, g in parts)
    out = [0.0] * n
    for t, o, g in parts:
        s = int(o * SR)
        for i, v in enumerate(t):
            out[s + i] += v * g
    return out


def gain(x, g):
    return [v * g for v in x]


def noise(t):
    return [rnd.uniform(-1, 1) for _ in range(int(t * SR))]


def lp(x, fc):
    """one-pole low-pass; fc may be a function of t"""
    out = []
    y = 0.0
    for i, v in enumerate(x):
        f = fc(i / SR) if callable(fc) else fc
        a = 1.0 - math.exp(-2 * math.pi * f / SR)
        y += a * (v - y)
        out.append(y)
    return out


def hp(x, fc):
    lo = lp(x, fc)
    return [a - b for a, b in zip(x, lo)]


def bp(x, fc, q=2.0):
    """RBJ band-pass (constant peak); fc may be a function of t (coefficients per sample)."""
    out = []
    x1 = x2 = y1 = y2 = 0.0
    for i, v in enumerate(x):
        f = fc(i / SR) if callable(fc) else fc
        f = min(max(f, 20.0), SR * 0.45)
        w = 2 * math.pi * f / SR
        al = math.sin(w) / (2 * q)
        a0 = 1 + al
        b0, b2 = al / a0, -al / a0
        a1, a2 = -2 * math.cos(w) / a0, (1 - al) / a0
        y = b0 * v + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1 = x1, v
        y2, y1 = y1, y
        out.append(y)
    return out


def env_exp(x, dec, att=0.002):
    return [v * (min(1.0, (i / SR) / att) if att > 0 else 1.0) * math.exp(-(i / SR) / dec) for i, v in enumerate(x)]


def env_ad(x, att, total):
    n = len(x)
    out = []
    for i, v in enumerate(x):
        t = i / SR
        e = t / att if t < att else max(0.0, 1.0 - (t - att) / max(1e-6, total - att))
        out.append(v * e)
    return out


def swell(x, peak_at):
    n = len(x)
    tot = n / SR
    return [v * (math.sin(0.5 * math.pi * (i / SR) / peak_at) if i / SR < peak_at else max(0.0, 1 - ((i / SR) - peak_at) / max(1e-6, tot - peak_at))) for i, v in enumerate(x)]


def osc(t, f, kind="sine", vib=0.0, vib_hz=5.5):
    """f: number or function of t (Hz)."""
    out = []
    ph = 0.0
    for i in range(int(t * SR)):
        tt = i / SR
        fr = f(tt) if callable(f) else f
        fr *= 1.0 + vib * math.sin(2 * math.pi * vib_hz * tt)
        ph = (ph + fr / SR) % 1.0
        if kind == "sine":
            v = math.sin(2 * math.pi * ph)
        elif kind == "square":
            v = 1.0 if ph < 0.5 else -1.0
        elif kind == "saw":
            v = 2 * ph - 1
        elif kind == "tri":
            v = 4 * abs(ph - 0.5) - 1
        else:
            v = 0.0
        out.append(v)
    return out


def bell(t, f, dec=0.6, partials=((1, 1.0), (2.76, 0.5), (5.4, 0.25), (8.9, 0.12))):
    out = [0.0] * int(t * SR)
    for m, a in partials:
        for i in range(len(out)):
            tt = i / SR
            out[i] += a * math.sin(2 * math.pi * f * m * tt) * math.exp(-tt / (dec / (1 + 0.6 * m)))
    return out


def notes(seq, fn):
    """seq [(freq, dur)], fn(freq, dur) -> samples"""
    out = []
    for f, d in seq:
        out += fn(f, d) if f > 0 else silence(d)
    return out


def note_hz(n):
    return 440.0 * 2 ** ((n - 69) / 12.0)


def formant_voice(t, f0, vowels, jitter=0.03, breath=0.15):
    """A crude voice: a saw glottal source through 3 formant band-passes; vowels = [(time, (F1, F2, F3))...]."""
    src = osc(t, lambda tt: f0(tt) * (1 + jitter * math.sin(2 * math.pi * 3.1 * tt) + jitter * 0.5 * math.sin(2 * math.pi * 7.3 * tt)), "saw")
    nz = noise(t)
    src = [s + breath * n for s, n in zip(src, nz)]

    def fmt(k):
        def f(tt):
            for j in range(len(vowels) - 1):
                (t0, v0), (t1, v1) = vowels[j], vowels[j + 1]
                if t0 <= tt < t1:
                    u = (tt - t0) / (t1 - t0)
                    return v0[k] + (v1[k] - v0[k]) * u
            return vowels[-1][1][k]
        return f
    a = bp(src, fmt(0), 5.0)
    b = bp(src, fmt(1), 7.0)
    c = bp(src, fmt(2), 9.0)
    return [x + 0.6 * y + 0.25 * z for x, y, z in zip(a, b, c)]


V_UH = (600, 1000, 2400)
V_OH = (450, 800, 2500)
V_AH = (750, 1200, 2600)
V_EH = (550, 1750, 2500)
V_EE = (300, 2200, 3000)
V_MM = (250, 900, 2200)


def whoosh(t, f0, f1, q=1.5):
    nz = noise(t)
    x = bp(nz, lambda tt: f0 + (f1 - f0) * (tt / t), q)
    return swell(x, t * 0.45)


# ------------------------------------------------------------------ Lunch Wars

def gen_lw():
    # Fortnite Rex's NYAH NYAH! (Kev's taunt): the playground "nyah nyah nyah-nyah nyah" tune, nasal kid voice.
    for i, (base, tempo) in enumerate([(67, 1.0), (69, 0.9), (65, 1.1)]):
        seq = [(base, 0.2), (base - 3, 0.2), (base + 2, 0.13), (base, 0.2), (base - 3, 0.34)]
        out = []
        for n, d in seq:
            d *= tempo
            f = note_hz(n)
            v = formant_voice(d, lambda tt, f=f: f * (1 + 0.04 * math.sin(2 * math.pi * 6 * tt)), [(0, V_EH), (0.05, V_AH), (d, V_AH)], 0.01, 0.05)
            out += env_ad(v, 0.02, d)
        write("lw_taunt", i + 1, out, -4.0)
    # Basic attacks: melee whooshes per hero, ranged launches per shot kind.
    for i in range(3):
        x = whoosh(0.32, 380 + 40 * i, 160, 1.2)
        th = env_exp(osc(0.2, lambda tt: 110 - 120 * tt), 0.05)
        write("lw_swing_heavy", i + 1, mix((x, 0, 1.0), (th, 0.2, 0.5)), -4.0)       # BOX KEV: a slow heavy swing
    for i, n in enumerate(["cloth1.ogg", "cloth2.ogg", "cloth3.ogg", "cloth4.ogg"]):
        write("lw_swing_pillow", i + 1, kenney("RPG Audio/Audio/" + n, 0.85), -5.0)  # PJ PIP: a pillow whump
    for i in range(3):
        x = whoosh(0.22, 900 + 100 * i, 2600, 1.4)
        fz = env_exp(hp(noise(0.35), 4000), 0.12)
        fz = [v * (1.0 if rnd.random() < 0.08 else 0.25) for v in fz]   # fizz crackle
        write("lw_swing_fizz", i + 1, mix((x, 0, 1.0), (fz, 0.05, 0.6)), -5.0)      # FIZZY FINN
    for i, n in enumerate(["drawKnife1.ogg", "drawKnife2.ogg", "drawKnife3.ogg"]):
        write("lw_swing_tool", i + 1, kenney("RPG Audio/Audio/" + n, 0.8), -5.0)     # BUILDER BEA: a wrench swish
    for i in range(3):   # SLINGSHOT SADIE: a rubber twang + snap
        f0 = 220 + 30 * i
        tw = env_exp(osc(0.3, lambda tt, f0=f0: f0 * (1.6 * math.exp(-tt * 30) + 1.0), "tri"), 0.08)
        sn = env_exp(hp(noise(0.03), 2500), 0.006)
        write("lw_sling", i + 1, mix((tw, 0, 0.8), (sn, 0, 0.8), (whoosh(0.16, 1500, 3000, 2), 0.02, 0.5)), -4.0)
    for i in range(3):   # a light toss (BAND-AID BRI's cotton ball, WOOF WES's ball)
        write("lw_toss", i + 1, whoosh(0.16 + 0.03 * i, 700, 2200 + 300 * i, 1.6), -6.0)
    for i in range(3):   # WOOF WES: the squeaky ball
        f0 = 1300 + 150 * i
        sq = osc(0.18, lambda tt, f0=f0: f0 + 500 * math.sin(math.pi * tt / 0.18), "tri", 0.04, 28)
        write("lw_squeak", i + 1, env_ad(sq, 0.02, 0.18), -8.0)
    for i in range(3):   # BUBBLES BO: a blown bubble
        bl = env_ad(osc(0.16, lambda tt, i=i: 280 + 900 * (tt / 0.16) ** 1.6 + 40 * i), 0.01, 0.16)
        pop = env_exp(bp(noise(0.02), 3000, 3), 0.004)
        write("lw_bubble", i + 1, mix((bl, 0, 1.0), (pop, 0.15, 0.5)), -6.0)
    for i in range(3):   # toys' shots (robot bricks, glue): a little plastic pew
        pw = env_exp(osc(0.12, lambda tt, i=i: 1400 - 7000 * tt + 100 * i, "square"), 0.03)
        write("lw_toy_shot", i + 1, lp(pw, 3500), -10.0)
    for i in range(3):   # a slow projectile in flight
        write("lw_flight", i + 1, whoosh(0.42, 500 + 80 * i, 1400, 2.5), -9.0)
    # Towers: a charge-up whine, then the shot (outer: a foam-dart cannon; inner / roof: a water cannon).
    for i in range(2):
        ch = osc(0.32, lambda tt, i=i: 380 + 1500 * tt + 40 * i, "tri", 0.0)
        ch = [v * (0.55 + 0.45 * math.sin(2 * math.pi * 24 * k / SR)) for k, v in enumerate(ch)]
        write("lw_tower_charge", i + 1, swell(lp(ch, 2500), 0.28), -9.0)
    for i in range(3):
        th = env_exp(osc(0.25, lambda tt: 140 * math.exp(-tt * 8) + 50), 0.07)
        air = env_exp(lp(noise(0.25), 1200), 0.05)
        write("lw_tower_dart", i + 1, mix((th, 0, 1.0), (air, 0, 0.9 + 0.1 * i), (whoosh(0.2, 800, 2200, 2), 0.03, 0.4)), -3.0)
    for i in range(3):
        sq = bp(noise(0.35), lambda tt, i=i: 2200 - 2600 * tt + 150 * i, 2.5)
        sq = [v * (0.6 + 0.4 * math.sin(2 * math.pi * 38 * k / SR)) for k, v in enumerate(sq)]
        th = env_exp(osc(0.15, lambda tt: 120 - 200 * tt), 0.05)
        write("lw_tower_water", i + 1, mix((env_ad(sq, 0.01, 0.35), 0, 1.0), (th, 0, 0.6)), -4.0)
    # Clubhouse walls: thuds, cracks once hurt, a big crunch when one comes off. Towers: a heavy plate clank.
    for i in range(5):
        write("lw_wall_hit", i + 1, kenney("Impact Sounds/Audio/impactWood_heavy_00%d.ogg" % i, 0.9), -5.0)
    for i in range(4):
        base = kenney("Impact Sounds/Audio/impactWood_heavy_00%d.ogg" % i, 0.8)
        cr = noise(0.25)
        cr = [v * (1.0 if rnd.random() < 0.05 else 0.05) for v in cr]
        cr = env_exp(bp(cr, 1800 + 200 * i, 1.2), 0.07)
        write("lw_wall_crack", i + 1, mix((base, 0, 1.0), (cr, 0.01, 1.4)), -4.0)
    for i in range(3):
        a = kenney("Impact Sounds/Audio/impactWood_heavy_00%d.ogg" % (i + 1), 0.7)
        b = kenney("Impact Sounds/Audio/impactPlank_medium_00%d.ogg" % i, 0.75)
        c = kenney("Impact Sounds/Audio/impactWood_heavy_00%d.ogg" % ((i + 3) % 5), 0.6)
        crunch = env_exp(lp(noise(0.7), 2200), 0.18)
        crunch = [v * (1.0 if rnd.random() < 0.15 else 0.3) for v in crunch]
        sub = env_exp(osc(0.5, lambda tt: 70 * math.exp(-tt * 3) + 35), 0.18)
        write("lw_wall_break", i + 1, mix((a, 0, 1.0), (b, 0.06, 0.8), (c, 0.14, 0.7), (crunch, 0.0, 0.5), (sub, 0, 0.9)), -2.0)
    for i in range(5):
        write("lw_tower_hit", i + 1, kenney("Impact Sounds/Audio/impactPlate_heavy_00%d.ogg" % i, 0.85), -6.0)
    # Toys breaking: small ones snap and clatter, big ones crunch (metal).
    for i in range(4):
        a = kenney("Impact Sounds/Audio/impactPlate_light_00%d.ogg" % i, 1.1 + 0.05 * i)
        b = kenney("Impact Sounds/Audio/impactTin_medium_00%d.ogg" % ((i + 2) % 5), 1.2)
        snap = env_exp(hp(noise(0.02), 3000), 0.004)
        write("lw_toy_pop", i + 1, mix((a, 0, 1.0), (b, 0.05, 0.6), (snap, 0, 0.6)), -5.0)
    for i in range(4):
        a = kenney("Impact Sounds/Audio/impactMetal_heavy_00%d.ogg" % i, 0.85)
        b = kenney("Impact Sounds/Audio/impactPlate_medium_00%d.ogg" % ((i + 1) % 5), 0.9)
        write("lw_toy_crunch", i + 1, mix((a, 0, 1.0), (b, 0.07, 0.7)), -4.0)
    # Ultimates: a big sub hit with a bright crash and a long tail (played under the hero's own cast sound).
    for i in range(2):
        sub = env_exp(osc(1.2, lambda tt, i=i: 90 * math.exp(-tt * 4) + 38 + 4 * i), 0.4, 0.004)
        crash = env_exp(hp(noise(1.2), 2500), 0.35)
        rise = whoosh(0.3, 400, 3000, 1.0)
        tail = env_exp(lp(noise(1.4), 600), 0.5)
        write("lw_ult", i + 1, mix((rise, 0, 0.6), (sub, 0.22, 1.0), (crash, 0.22, 0.35), (tail, 0.22, 0.4)), -1.5)
    # Shop: a cash register (buy), coins (sell).
    for i in range(2):
        clk = env_exp(bp(noise(0.05), 1800, 2), 0.01)
        bl = bell(0.9, 2100 + 120 * i, 0.9, ((1, 1.0), (1.5, 0.6), (2.76, 0.3)))
        dr = env_exp(lp(noise(0.25), 900), 0.08)
        write("lw_buy", i + 1, mix((clk, 0, 1.0), (clk, 0.07, 0.8), (dr, 0.08, 0.5), (bl, 0.12, 0.7)), -5.0)
    for i, n in enumerate(["handleCoins.ogg", "handleCoins2.ogg"]):
        write("lw_sell", i + 1, kenney("RPG Audio/Audio/" + n, 1.05), -6.0)
    # Recall (the walk home): a shimmer at the start, a soft chime each second of the channel.
    for i in range(2):
        arp = notes([(note_hz(72 + 4 * i), 0.12), (note_hz(76 + 4 * i), 0.12), (note_hz(79 + 4 * i), 0.12), (note_hz(84 + 4 * i), 0.4)],
                    lambda f, d: bell(d + 0.3, f, 0.5)[:int(d * SR)])
        air = swell(bp(noise(0.8), 3000, 0.8), 0.6)
        write("lw_recall", i + 1, mix((arp, 0, 1.0), (air, 0, 0.25)), -6.0)
    for i in range(2):
        write("lw_recall_tick", i + 1, bell(0.4, 1320 + 80 * i, 0.35), -10.0)
    for i in range(2):   # waking up in the tent (respawn)
        sp = notes([(note_hz(79 + 2 * i), 0.07), (note_hz(83 + 2 * i), 0.07), (note_hz(86 + 2 * i), 0.07), (note_hz(91 + 2 * i), 0.35)],
                   lambda f, d: bell(d + 0.2, f, 0.35)[:int(d * SR)])
        write("lw_respawn", i + 1, mix((sp, 0, 1.0), (whoosh(0.4, 400, 3500, 1.2), 0, 0.4)), -6.0)
    # Team cues (2D): your tower / clubhouse under attack, a structure lost, an enemy one taken.
    for i in range(2):
        al = notes([(880 - 60 * i, 0.11), (0, 0.04), (660 - 40 * i, 0.16), (0, 0.1), (880 - 60 * i, 0.11), (0, 0.04), (660 - 40 * i, 0.16)],
                   lambda f, d: env_ad(lp(osc(d, f, "square"), 2500), 0.005, d))
        write("lw_alert", i + 1, al, -8.0)

    def brass(f, d):
        v = lp(osc(d, f, "saw", 0.006), lambda tt: 600 + 2400 * min(1.0, tt / 0.05))
        return env_ad(v, 0.02, d)
    for i in range(2):
        write("lw_lost", i + 1, notes([(note_hz(64 - i), 0.22), (note_hz(60 - i), 0.22), (note_hz(55 - i), 0.55)], brass), -6.0)
        write("lw_gain", i + 1, notes([(note_hz(60 + i), 0.15), (note_hz(64 + i), 0.15), (note_hz(67 + i), 0.15), (note_hz(72 + i), 0.45)], brass), -6.0)
    # The lunch box back home: a bright arpeggio for its team, a deflating wah for the thieves.
    for i in range(2):
        write("lw_saved", i + 1, notes([(note_hz(72 + i), 0.1), (note_hz(76 + i), 0.1), (note_hz(79 + i), 0.1), (note_hz(84 + i), 0.5)],
                                       lambda f, d: bell(d + 0.3, f, 0.5, ((1, 1), (2, 0.4), (3, 0.2)))[:int(d * SR)]), -6.0)
        wah = []
        for f, d in [(note_hz(62 - i), 0.25), (note_hz(61 - i), 0.25), (note_hz(60 - i), 0.25), (note_hz(59 - i), 0.6)]:
            v = osc(d, f, "saw", 0.01)
            v = bp(v, lambda tt, d=d: 500 + 900 * math.sin(math.pi * min(1.0, tt / d)), 3.0)
            wah += env_ad(v, 0.03, d)
        write("lw_denied", i + 1, wah, -7.0)


# ------------------------------------------------------------------ Deadline

def gunshot(crack, body_f, body_dec, thump_f, thump_dec, tail_dec, tail_f, tail_g, length):
    c = env_exp(noise(0.02), crack, 0.0003)
    b = env_exp(bp(noise(length), body_f, 1.0), body_dec, 0.0005)
    t = env_exp(osc(length, lambda tt: thump_f * math.exp(-tt * 12) + thump_f * 0.4), thump_dec, 0.001)
    tl = env_exp(lp(noise(length), tail_f), tail_dec, 0.004)
    return mix((c, 0, 1.0), (b, 0, 0.9), (t, 0, 1.0), (tl, 0.003, tail_g))


def gen_dl():
    for i in range(3):   # STAPLER: the pistol
        write("dl_pistol", i + 1, gunshot(0.004, 1100 + 80 * i, 0.035, 160, 0.05, 0.22, 1400, 0.35, 0.5), -2.0)
    for i in range(3):   # STAPLE GUN / RUBBER BAND GATLING: the SMG
        write("dl_smg", i + 1, gunshot(0.003, 1500 + 100 * i, 0.025, 190, 0.035, 0.12, 1800, 0.25, 0.3), -3.0)
    for i in range(3):   # LABEL MAKER: the rifle (heavier, longer tail)
        write("dl_rifle", i + 1, gunshot(0.005, 900 + 60 * i, 0.05, 120, 0.07, 0.4, 1100, 0.45, 0.8), -1.5)
    for i in range(3):   # HOLE PUNCH: the shotgun (a boom)
        write("dl_shotgun", i + 1, gunshot(0.008, 600 + 50 * i, 0.09, 85, 0.12, 0.6, 900, 0.6, 1.1), -2.5)
    for i in range(3):   # T-SHIRT / COFFEE CANNON: a pneumatic launcher foomp
        th = env_exp(osc(0.6, lambda tt, i=i: 75 * math.exp(-tt * 6) + 40 + 5 * i), 0.15, 0.003)
        air = env_exp(lp(noise(0.6), 1600), 0.09, 0.002)
        hiss = whoosh(0.45, 1500, 600, 0.8)
        write("dl_launcher", i + 1, mix((th, 0, 1.0), (air, 0, 0.9), (hiss, 0.04, 0.5)), -1.5)
    write("dl_reload_done", 1, kenney("RPG Audio/Audio/metalLatch.ogg"), -6.0)
    write("dl_reload_done", 2, kenney("RPG Audio/Audio/metalClick.ogg"), -6.0)
    for i in range(1):
        c1 = env_exp(bp(noise(0.04), 2800, 4), 0.008)
        c2 = env_exp(bp(noise(0.06), 1900, 5), 0.012)
        write("dl_reload_done", 3, mix((c1, 0, 1.0), (c2, 0.07, 1.0)), -6.0)
    # Coworker groans and mutters (formant voice), varied pitch / vowel / length.
    groans = [(95, [(0, V_UH), (0.5, V_OH), (1.1, V_UH)], 1.1), (120, [(0, V_AH), (0.4, V_UH), (0.9, V_UH)], 0.9),
              (82, [(0, V_OH), (0.6, V_UH), (1.3, V_MM)], 1.3), (140, [(0, V_EH), (0.3, V_AH), (0.8, V_UH)], 0.8)]
    for i, (f0, vw, d) in enumerate(groans):
        v = formant_voice(d, lambda tt, f0=f0, d=d: f0 * (1.0 + 0.15 * math.sin(math.pi * tt / d)) * (1 - 0.15 * tt / d), vw, 0.05, 0.35)
        write("dl_groan", i + 1, swell(v, d * 0.35), -9.0)
    for i in range(2):   # mutters: "mm-hmm... meeting..." syllables
        sy = [V_MM, V_EH, V_EE, V_UH, V_EH, V_MM] if i == 0 else [V_UH, V_AH, V_MM, V_EH, V_OH]
        d = 0.16 * len(sy)
        vw = [(k * 0.16, sy[k]) for k in range(len(sy))] + [(d, sy[-1])]
        v = formant_voice(d, lambda tt, i=i: (125 + 15 * i) * (1 + 0.08 * math.sin(2 * math.pi * 2.3 * tt)), vw, 0.03, 0.25)
        v = [s * (0.35 + 0.65 * abs(math.sin(math.pi * (k / SR) / 0.16))) for k, s in enumerate(v)]
        write("dl_groan", 5 + i, v, -10.0)
    for i in range(4):   # crowd shuffle: a carpet step and a foot drag
        st = kenney("Impact Sounds/Audio/footstep_carpet_00%d.ogg" % i, 0.85)
        dr = env_ad(lp(noise(0.3), 900), 0.08, 0.3)
        write("dl_shuffle", i + 1, mix((st, 0, 1.0), (dr, 0.03, 0.35)), -9.0)
    for i in range(3):   # the coworker's swipe
        cl = kenney("RPG Audio/Audio/cloth%d.ogg" % (i + 1), 1.15)
        write("dl_swipe", i + 1, mix((whoosh(0.18, 600, 2500, 1.3), 0, 1.0), (cl, 0.02, 0.6)), -4.0)
    for i in range(3):   # climbing in (window / vent creak)
        write("dl_spawn", i + 1, kenney("RPG Audio/Audio/creak%d.ogg" % (i + 1), 0.9), -7.0)
    for i in range(4):   # a coworker going down: a cut-off groan and a body thud
        f0 = 100 + 18 * i
        g = formant_voice(0.45, lambda tt, f0=f0: f0 * (1.1 - 0.5 * tt), [(0, V_AH), (0.45, V_UH)], 0.05, 0.3)
        g = env_ad(g, 0.02, 0.45)
        th = kenney("Impact Sounds/Audio/impactSoft_heavy_00%d.ogg" % i, 0.9)
        write("dl_zdeath", i + 1, mix((g, 0, 0.8), (th, 0.3, 1.0)), -5.0)
    for i in range(2):   # a player going down
        th = env_exp(osc(0.6, lambda tt: 70 * math.exp(-tt * 4) + 30), 0.2)
        tone = env_ad(lp(osc(1.1, lambda tt, i=i: (330 - 40 * i) * (1 - 0.35 * tt), "saw", 0.01), 900), 0.03, 1.1)
        write("dl_down", i + 1, mix((th, 0, 1.0), (tone, 0.05, 0.5)), -4.0)
    for i in range(2):   # bleeding out: lub-dub
        lub = env_exp(osc(0.15, 55 + 4 * i), 0.04, 0.005)
        dub = env_exp(osc(0.15, 48 + 4 * i), 0.05, 0.005)
        write("dl_heartbeat", i + 1, mix((lub, 0, 1.0), (dub, 0.16, 0.8)), -6.0)
    for i in range(2):   # revived
        arp = notes([(note_hz(67 + i), 0.08), (note_hz(71 + i), 0.08), (note_hz(74 + i), 0.08), (note_hz(79 + i), 0.4)],
                    lambda f, d: bell(d + 0.2, f, 0.4)[:int(d * SR)])
        write("dl_revive", i + 1, mix((whoosh(0.5, 300, 2500, 1.0), 0, 0.5), (arp, 0.05, 1.0)), -6.0)
    for i, n in enumerate(["powerUp2.ogg", "powerUp5.ogg", "powerUp8.ogg"]):
        write("dl_powerup", i + 1, kenney("Audio/Audio/" + n), -6.0)


def gen_dl2():
    """Deadline 2026-12-06 (pure synthesis, no zip): rebuilding a window, the elevator, the break countdown."""
    for i in range(3):   # a board hammered home: a woody knock, the nail's ping, a low thump
        knock = env_exp(bp(noise(0.12), 1500 + 200 * i, 3.0), 0.025, 0.001)
        ping = env_exp(osc(0.2, 3100 + 170 * i), 0.03, 0.001)
        thump = env_exp(osc(0.18, lambda tt, i=i: 160 * math.exp(-tt * 18) + 70 + 6 * i), 0.05, 0.001)
        clack = env_exp(bp(noise(0.08), 900, 2.0), 0.03, 0.001)
        write("dl_hammer", i + 1, mix((clack, 0, 0.5), (knock, 0.05, 1.0), (ping, 0.05, 0.25), (thump, 0.05, 0.9)), -3.0)
    # the elevator's here: a rising two-tone ding
    up = mix((bell(1.4, 880.0, 0.9), 0, 1.0), (bell(1.6, 1318.5, 1.0), 0.32, 1.0))
    write("dl_el_arrive", 1, up, -5.0)
    # leaving soon: a falling two-tone and a short buzzer
    buzz = env_ad(lp(osc(0.5, 220, "square"), 1400), 0.01, 0.5)
    dn = mix((bell(1.2, 1318.5, 0.8), 0, 1.0), (bell(1.4, 880.0, 0.9), 0.3, 1.0), (buzz, 0.9, 0.35), (buzz, 1.5, 0.35))
    write("dl_el_leave", 1, dn, -5.0)
    # the doors: a heavy rumble and a thud at the end
    rum = swell(lp(noise(1.0), 260), 0.5)
    thud = env_exp(osc(0.3, lambda tt: 90 * math.exp(-tt * 10) + 45), 0.08, 0.002)
    write("dl_el_doors", 1, mix((rum, 0, 1.0), (thud, 0.9, 1.2)), -6.0)
    # the break's last seconds: a clock tick (two variants: tick, tock)
    for i in range(2):
        tk = env_exp(bp(noise(0.05), 2600 - 700 * i, 6.0), 0.006, 0.0005)
        write("dl_tick", i + 1, mix((tk, 0, 1.0), (env_exp(osc(0.06, 1200 - 300 * i), 0.01, 0.0005), 0, 0.4)), -6.0)
    # the shift bell: a factory bell ringing for a second
    b = bell(1.6, 1046.5, 0.7, ((1, 1.0), (2.4, 0.6), (3.9, 0.35), (5.6, 0.2)))
    b = [v * (0.6 + 0.4 * math.sin(2 * math.pi * 22 * (k / SR))) for k, v in enumerate(b)]
    write("dl_bell", 1, b, -4.0)


# ------------------------------------------------------------------ kart, casino

def gen_kart():
    for i in range(2):   # lap done: a two-note chime
        write("kart_lap", i + 1, mix((bell(0.6, note_hz(88 + i), 0.5), 0, 1.0), (bell(0.8, note_hz(95 + i), 0.6), 0.12, 0.9)), -6.0)

    def brass(f, d):
        v = lp(osc(d, f, "saw", 0.005), lambda tt: 800 + 3000 * min(1.0, tt / 0.04))
        sq = lp(osc(d, f * 2, "square"), 2500)
        return env_ad([a + 0.25 * b for a, b in zip(v, sq)], 0.015, d)
    for i in range(2):   # FINAL LAP: a rising fanfare
        k = 60 + 2 * i
        write("kart_final", i + 1, notes([(note_hz(k), 0.12), (note_hz(k + 4), 0.12), (note_hz(k + 7), 0.12), (0, 0.04), (note_hz(k + 12), 0.5)], brass), -4.0)
    for i in range(2):   # the finish line: ding-ding-ding and a whoosh
        d = mix((bell(0.5, note_hz(84 + i), 0.4), 0, 1.0), (bell(0.5, note_hz(84 + i), 0.4), 0.15, 1.0), (bell(1.2, note_hz(91 + i), 0.9), 0.3, 1.0),
                (whoosh(0.6, 400, 3000, 0.9), 0.25, 0.35))
        write("kart_finish", i + 1, d, -4.0)


def gen_casino():
    for i, n in enumerate([1, 3, 5, 7]):
        write("cs_card_deal", i + 1, kenney("Casino Audio/Audio/card-slide-%d.ogg" % n), -8.0)
    for i in range(4):
        write("cs_card_flip", i + 1, kenney("Casino Audio/Audio/card-place-%d.ogg" % (i + 1)), -7.0)
    for i in range(3):
        write("cs_card_sweep", i + 1, kenney("Casino Audio/Audio/card-shove-%d.ogg" % (i + 1)), -8.0)
    for i, n in enumerate(["chips-stack-1", "chips-stack-3", "chips-stack-5", "chips-collide-2", "chips-handle-4"]):
        write("cs_chips", i + 1, kenney("Casino Audio/Audio/%s.ogg" % n), -6.0)
    for i in range(3):
        write("cs_chip_lay", i + 1, kenney("Casino Audio/Audio/chip-lay-%d.ogg" % (i + 1)), -6.0)
    # The roulette ball: a rolling rumble that slows over the 7.5 s spin, frets ticking slower, then the drop.
    for v in range(2):
        t = 7.0
        rum = lp(noise(t), lambda tt: 900 - 600 * tt / t)
        rum = [s * (0.5 + 0.5 * math.sin(2 * math.pi * (9 - 6 * (k / SR) / t) * (k / SR))) * max(0.0, 1 - (k / SR) / t * 0.6) for k, s in enumerate(rum)]
        out = gain(rum, 0.35)
        tt, rate = 0.3, 14.0 + v
        while tt < t - 0.4:
            clk = env_exp(bp(noise(0.02), 3500, 3), 0.004)
            out = mix((out, 0, 1.0), (clk, tt, 0.3 + 0.2 * rnd.random()))
            rate = max(2.5, rate * 0.965)
            tt += 1.0 / rate
        for k, dt in enumerate([0.0, 0.18, 0.31, 0.4]):   # the drop: a few bounces
            b = env_exp(bp(noise(0.05), 2600 - 300 * k, 4), 0.01)
            out = mix((out, 0, 1.0), (b, t - 0.4 + dt, 0.9 - 0.15 * k))
        write("cs_roulette", v + 1, out, -8.0, 0.2)


if __name__ == "__main__":
    which = sys.argv[2:] or ["lw", "dl", "kart", "casino"]
    for w in which:
        {"lw": gen_lw, "dl": gen_dl, "dl2": gen_dl2, "kart": gen_kart, "casino": gen_casino}[w]()
        print("done", w)
