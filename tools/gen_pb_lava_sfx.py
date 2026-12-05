#!/usr/bin/env python3
"""Sound pass 3 (2026-12-05, docs/designs/sound_audit.md): Backyard Paintball (pnt_*) and THE FLOOR IS LAVA
(fil_*). All CC0.

    python3 tools/gen_pb_lava_sfx.py KENNEY_AUDIO_DIR     -> audio/<event>/*.ogg (needs ffmpeg)

KENNEY_AUDIO_DIR = the "Audio" folder of Kenney's Game Assets All-in-1 (CC0): a few picks from Impact Sounds,
RPG Audio and Sci-Fi Sounds are trimmed, mixed, made mono and peak-matched. Everything else is synthesized here
(plain Python, the helpers of tools/gen_game_sfx.py: sines, noise, envelopes; no samples).
Peaks at or under -4 dBFS; the busy ones (marker shots, climbing, landings, hit markers) lower still.
(The pinball already owns the pb_ prefix, so paintball is pnt_.)"""
import math
import os
import random
import subprocess
import sys
import tempfile

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_game_sfx as G  # noqa: E402  (helpers only; its main() doesn't run on import)
from gen_game_sfx import SR, n_of, noise, hp, lp, env_exp, mul, add, scale, delay, sweep, fade_tail, write, kenney  # noqa: E402


def _wav(data, path, peak=0.9):
    import struct
    import wave
    m = max(1e-6, max(abs(v) for v in data))
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v / m * peak)) * 32000)) for v in data))


def mix(event, idx, layers, peak):
    """layers: [(path or synth list, delay s, gain)] -> audio/<event>/<event>_<idx>.ogg"""
    with tempfile.TemporaryDirectory() as tmp:
        ins = []
        for k, (src, d, g) in enumerate(layers):
            if isinstance(src, list):
                p = os.path.join(tmp, "l%d.wav" % k)
                _wav(src, p)
                src = p
            ins.append((src, d, g))
        args = []
        for src, _d, _g in ins:
            args += ["-i", src]
        fc = []
        for k, (_s, d, g) in enumerate(ins):
            fc.append("[%d:a]aformat=channel_layouts=mono,aresample=%d,adelay=%d,volume=%.3f[a%d]" % (k, SR, int(d * 1000), g, k))
        fc.append("".join("[a%d]" % k for k in range(len(ins))) + "amix=inputs=%d:duration=longest:normalize=0" % len(ins))
        out = os.path.join(tmp, "mix.wav")
        G._ffmpeg(args + ["-filter_complex", ";".join(fc), out])
        G._encode(out, event, "%s_%d" % (event, idx), peak)


def trimmed(kdir, f, start=0.0, dur=0.0, fade=0.05):
    """A Kenney file cut to [start, start + dur] with a fade-out, as a temp wav path (kept until exit)."""
    out = tempfile.NamedTemporaryFile(suffix=".wav", delete=False).name
    af = ["atrim=start=%.3f%s" % (start, (":end=%.3f" % (start + dur)) if dur > 0 else ""), "asetpts=PTS-STARTPTS"]
    if dur > 0 and fade > 0:
        af.append("afade=t=out:st=%.3f:d=%.3f" % (max(0.0, dur - fade), fade))
    G._ffmpeg(["-i", os.path.join(kdir, f + ".ogg"), "-ac", "1", "-ar", str(SR), "-af", ",".join(af), out])
    return out


# ------------------------------------------------------------------ paintball

def marker_shot(seed):
    """The MARKER: a light pneumatic "thwip": click, a short air burst, a small body thump."""
    r = random.Random(seed)
    d = 0.14
    n = n_of(d)
    air = mul(hp(noise(n, 0.85, 100 + seed), 0.88), env_exp(n, 0.022, 0.001))
    body = mul(sweep(240 + r.uniform(-15, 15), 95, 0.07, curve=0.5), env_exp(n_of(0.07), 0.018, 0.001))
    click = mul(sweep(3100 + seed * 150, 2600, 0.01), env_exp(n_of(0.01), 0.003, 0.0005))
    return fade_tail(add(scale(air, 0.9), scale(body, 0.8), scale(click, 0.35)))


def slugger_shot(seed):
    """The SLUGGER: a heavy, deeper pop with a long air release and the bolt clacking back."""
    d = 0.42
    n = n_of(d)
    air = mul(lp(noise(n, 0.7, 200 + seed), 0.45), env_exp(n, 0.07, 0.002))
    thump = mul(sweep(150 - seed * 8, 48, 0.2, curve=0.4), env_exp(n_of(0.2), 0.05, 0.001))
    crack = mul(hp(noise(n_of(0.02), 0.9, 210 + seed), 0.8), env_exp(n_of(0.02), 0.004, 0.0003))
    clack = mul(add(sweep(1900, 1700, 0.03, "tri"), scale(noise(n_of(0.03), 0.9, 220 + seed), 0.5)), env_exp(n_of(0.03), 0.006, 0.0005))
    return fade_tail(add(scale(air, 0.8), scale(thump, 1.1), scale(crack, 0.6), delay(scale(clack, 0.35), 0.16 + seed * 0.01)), 0.04)


def splatter_shot(seed):
    """The SPLATTER (8 balls at once): a wide, blunt burst: several pops a few ms apart in a wash of air."""
    r = random.Random(300 + seed)
    d = 0.34
    n = n_of(d)
    wash = mul(lp(noise(n, 0.75, 310 + seed), 0.35), env_exp(n, 0.06, 0.003))
    out = scale(wash, 1.0)
    for k in range(5):
        pop = mul(sweep(r.uniform(170, 260), 70, 0.08, curve=0.5), env_exp(n_of(0.08), 0.02, 0.001))
        out = add(out, delay(scale(pop, 0.55), r.uniform(0.0, 0.018)))
    rumble = mul(sweep(90, 45, 0.25), env_exp(n_of(0.25), 0.07, 0.002))
    return fade_tail(add(out, scale(rumble, 0.7)), 0.04)


def hopper_rattle(seed):
    """Reload start: the hopper shaken, paintballs rattling down into the feed."""
    r = random.Random(400 + seed)
    d = 0.55
    n = n_of(d)
    out = [0.0] * n
    for _ in range(34):
        s = int(r.uniform(0.0, d - 0.03) * SR)
        f = r.uniform(1300, 2900)
        a = r.uniform(0.3, 1.0) * math.sin(math.pi * s / n) ** 0.5
        for i in range(n_of(0.025)):
            t = i / SR
            out[s + i] += a * math.sin(2 * math.pi * f * t) * math.exp(-t * 220)
    shell = mul(lp(noise(n, 0.5, 410 + seed), 0.2), [math.sin(math.pi * i / n) for i in range(n)])
    return fade_tail(add(out, scale(shell, 0.5)), 0.03)


def dry_click(seed):
    """Empty: a dry trigger click and the sear snapping, no air."""
    a = mul(add(sweep(2300 + seed * 120, 2100, 0.02, "tri"), scale(noise(n_of(0.02), 0.9, 500 + seed), 0.4)), env_exp(n_of(0.02), 0.004, 0.0003))
    b = mul(sweep(1350 + seed * 80, 1200, 0.03, "tri"), env_exp(n_of(0.03), 0.006, 0.0003))
    return fade_tail(add(a, delay(scale(b, 0.7), 0.035)) + [0.0] * n_of(0.02))


def hit_tick(seed):
    """Hit marker: a short, crisp "tk" (the shooter only)."""
    d = 0.05
    n = n_of(d)
    f = 3900 + seed * 260
    tone = mul(add(sweep(f, f * 0.92, d), scale(sweep(f * 1.51, f * 1.4, d), 0.4)), env_exp(n, 0.011, 0.0004))
    snap = mul(hp(noise(n, 0.9, 600 + seed), 0.7), env_exp(n, 0.003, 0.0002))
    return fade_tail(add(tone, scale(snap, 0.6)))


def head_tink(seed):
    """Headshot marker: the tick plus a bright ringing "tink"."""
    f = 2650 + seed * 200
    n = n_of(0.22)
    ring = mul(add(sweep(f, f, 0.22), scale(sweep(f * 2.76, f * 2.76, 0.22), 0.35), scale(sweep(f * 5.4, f * 5.4, 0.22), 0.12)), env_exp(n, 0.06, 0.001))
    return fade_tail(add(hit_tick(seed), delay(scale(ring, 0.7), 0.012)), 0.02)


def confirm_ding(seed):
    """Elimination confirmed (the shooter only): two quick bright notes, up."""
    notes = (1046.5, 1568.0) if seed == 0 else (1174.7, 1760.0)
    out = []
    for k, f in enumerate(notes):
        n = n_of(0.45)
        t = add(sweep(f, f, 0.45, "tri"), scale(sweep(f * 2, f * 2, 0.45), 0.35), scale(sweep(f * 3, f * 3, 0.45), 0.1))
        out = add(out, delay(mul(t, env_exp(n, 0.13 if k == 0 else 0.22, 0.002)), k * 0.075))
    return fade_tail(out, 0.03)


def out_sting(seed):
    """You're out (the victim only): a muted-brass "wah, wah, waaah" falling to the floor."""
    notes = [(392.0, 0.2), (370.0, 0.2), (349.2, 0.75)] if seed == 0 else [(440.0, 0.2), (415.3, 0.2), (392.0, 0.75)]
    out = []
    for k, (f, dur) in enumerate(notes):
        n = n_of(dur)
        ph = 0.0
        v = []
        last = k == len(notes) - 1
        for i in range(n):
            t = i / SR
            ff = f * (1.0 - (0.11 * (t / dur) ** 1.5 if last else 0.0)) * (1.0 + (0.012 * math.sin(2 * math.pi * 5.5 * t) if last and t > 0.15 else 0.0))
            ph += ff / SR
            p = ph % 1.0
            v.append((2 * p - 1) * 0.7 + (1.0 if p < 0.5 else -1.0) * 0.3)
        # the "wah": a filter opening and closing (one-pole, cutoff follows a hump)
        y = 0.0
        w = []
        for i, s in enumerate(v):
            x = i / n
            k_lp = 0.04 + 0.22 * math.sin(math.pi * min(1.0, x * (1.0 if last else 1.6))) ** 1.2
            y += (s - y) * k_lp
            w.append(y * min(1.0, i / n_of(0.015)) * min(1.0, (n - i) / n_of(0.05 if not last else 0.2)))
        out += w + [0.0] * n_of(0.03)
    return out


# ------------------------------------------------------------------ the floor is lava

def lava_loop(d, seed):
    """Seamless bubbling lava: a low churning rumble with thick bubbles popping."""
    r = random.Random(700 + seed)
    n = n_of(d)
    rum = lp(lp(noise(n, 0.5, 710 + seed), 0.03), 0.08)
    m = max(abs(v) for v in rum)
    rum = [v / m for v in rum]
    out = scale(rum, 0.8)
    for _ in range(int(d * 9)):
        s = r.randrange(n)
        dur = r.uniform(0.05, 0.13)
        f0 = r.uniform(90, 200)
        bl = n_of(dur)
        ph = 0.0
        a = r.uniform(0.25, 0.7)
        for i in range(bl):
            x = i / bl
            ph += f0 * (1.0 + 1.8 * x * x) / SR
            out[(s + i) % n] += a * math.sin(2 * math.pi * ph) * math.sin(math.pi * x) ** 0.7
    for _ in range(int(d * 3)):   # a few thick plops
        s = r.randrange(n)
        bl = n_of(0.09)
        for i in range(bl):
            t = i / SR
            out[(s + i) % n] += 0.8 * math.sin(2 * math.pi * (70 + 260 * t) * t) * math.exp(-t * 28)
    c = n_of(0.15)
    for i in range(c):
        a = i / c
        out[i] = out[i] * a + out[n - c + i] * (1 - a)
    return out[: n - c]


def surge(seed):
    """The lava starting to rise again: a deep swell that churns up into a gloopy roll."""
    r = random.Random(800 + seed)
    d = 2.4
    n = n_of(d)
    x = noise(n, 0.6, 810 + seed)
    out = []
    y1 = 0.0
    y2 = 0.0
    for i in range(n):
        t = i / n
        k = 0.006 + 0.05 * t ** 1.4
        y1 += (x[i] - y1) * k
        y2 += (y1 - y2) * k
        out.append(y2)
    m = max(abs(v) for v in out)
    out = [v / m for v in out]
    sub = sweep(32, 62 + seed * 4, d, curve=1.2)
    env = [min(1.0, (i / n) ** 0.8 * 1.6) * min(1.0, (n - i) / n_of(0.5)) for i in range(n)]
    out = mul(add(out, scale(sub, 0.7)), env)
    for _ in range(26):
        s = int(n * (0.25 + 0.7 * r.random() ** 0.6)) - n_of(0.15)
        bl = n_of(r.uniform(0.06, 0.14))
        f0 = r.uniform(70, 160)
        ph = 0.0
        a = r.uniform(0.2, 0.55)
        for i in range(bl):
            xx = i / bl
            ph += f0 * (1.0 + 2.0 * xx * xx) / SR
            out[s + i] += a * math.sin(2 * math.pi * ph) * math.sin(math.pi * xx) ** 0.7
    return fade_tail(out, 0.1)


def dust_whoosh(seed):
    d = 0.7
    n = n_of(d)
    x = noise(n, 0.4, 900 + seed)
    out = []
    v = 0.0
    for i in range(n):
        t = i / n
        v += (x[i] - v) * (0.03 + 0.12 * math.sin(math.pi * t))
        out.append(v * math.sin(math.pi * t) ** 1.2)
    return out


def sizzle(seed, d=0.9):
    """Lava on skin (or pants): a hiss with fat crackles, fading."""
    r = random.Random(1000 + seed)
    n = n_of(d)
    hiss = mul(hp(noise(n, 0.85, 1010 + seed), 0.9), [min(1.0, i / n_of(0.012)) * math.exp(-i / SR / (d * 0.38)) for i in range(n)])
    cr = [0.0] * n
    for _ in range(int(d * 70)):
        s = int(n * r.random() ** 1.6)
        if s + 80 >= n:
            continue
        a = r.uniform(0.6, 2.2) * math.exp(-s / SR / (d * 0.45))
        for i in range(60):
            cr[s + i] += r.uniform(-a, a) * (1 - i / 60)
    return fade_tail(add(hiss, scale(hp(cr, 0.6), 0.7)), 0.05)


def fanfare(seed):
    """The roof: a short brass fanfare (ta-ta-ta-taaa) with a shimmer."""
    base = [523.25, 659.25, 783.99, 1046.5] if seed == 0 else [587.33, 739.99, 880.0, 1174.66]
    lens = [0.11, 0.11, 0.11, 0.95]
    out = []
    for k, f in enumerate(base):
        dur = lens[k]
        n = n_of(dur)
        last = k == 3
        ph = 0.0
        ph2 = 0.0
        v = []
        for i in range(n):
            t = i / SR
            vib = 1.0 + (0.008 * math.sin(2 * math.pi * 6.0 * t) * min(1.0, t / 0.25) if last else 0.0)
            ph += f * vib / SR
            ph2 += f * 0.5 * vib / SR
            p = ph % 1.0
            v.append((2 * p - 1) * 0.6 + (1.0 if (ph2 % 1.0) < 0.5 else -1.0) * 0.25)
        v = lp(v, 0.28)
        e = [min(1.0, i / n_of(0.012)) * (min(1.0, (n - i) / n_of(0.35)) if last else min(1.0, (n - i) / n_of(0.02))) for i in range(n)]
        out += mul(v, e) + ([0.0] * n_of(0.025) if not last else [])
    shim = mul(hp(noise(len(out), 0.9, 1100 + seed), 0.95), [0.0 if i < n_of(0.4) else math.exp(-(i - n_of(0.4)) / SR / 0.35) for i in range(len(out))])
    return fade_tail(add(out, scale(shim, 0.12)), 0.05)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    K = sys.argv[1]
    IMP = "Impact Sounds/Audio/"
    SCI = "Sci-Fi Sounds/Audio/"
    RPG = "RPG Audio/Audio/"

    # ---- Paintball: a fire sound per gun, reload / empty, the private hit / headshot / kill / out cues.
    for i in range(3):
        write("pnt_marker", i, marker_shot(i), -9.0)
        write("pnt_slugger", i, slugger_shot(i), -4.0)
        write("pnt_splatter", i, splatter_shot(i), -5.0)
        write("pnt_hit", i, hit_tick(i), -9.0)
    for i in range(2):
        write("pnt_reload", i, hopper_rattle(i), -11.0)
        write("pnt_empty", i, dry_click(i), -9.0)
        write("pnt_head", i, head_tink(i), -7.0)
    kenney(K, "pnt_reload_done", [RPG + "metalLatch", RPG + "metalClick"], -8.0, 0.3, 0.06)
    slime = [SCI + "slime_000", SCI + "slime_001"]
    for i in range(2):
        mix("pnt_confirm", i, [(trimmed(K, slime[i], 0.0, 0.35), 0.0, 0.8), (confirm_ding(i), 0.03, 0.9)], -5.0)
        mix("pnt_out", i, [(trimmed(K, slime[1 - i], 0.0, 0.45), 0.0, 1.0), (trimmed(K, IMP + "impactSoft_heavy_00%d" % i, 0.0, 0.4), 0.0, 0.7),
                           (out_sting(i), 0.12, 0.75)], -4.0)

    # ---- The Floor Is Lava.
    write("fil_lava_loop", 0, lava_loop(4.0, 0), -6.0)
    for i in range(2):
        write("fil_surge", i, surge(i), -4.0)
        write("fil_roof", i, fanfare(i), -4.0)
    doors = [RPG + "doorOpen_1", RPG + "doorOpen_2"]
    for i in range(2):
        mix("fil_hatch", i, [(trimmed(K, doors[i], 0.0, 0.9, 0.2), 0.0, 0.8), (trimmed(K, IMP + "impactWood_heavy_00%d" % (i + 1), 0.0, 0.3), 0.55, 1.0),
                             (dust_whoosh(i), 0.6, 0.35)], -5.0)
    kenney(K, "fil_land", [IMP + "impactSoft_heavy_00%d" % i for i in range(4)], -8.0, 0.35, 0.1)
    cloth = [RPG + "cloth%d" % i for i in (1, 2, 3, 4)]
    for i in range(3):
        mix("fil_mantle", i, [(trimmed(K, IMP + "impactSoft_medium_00%d" % i, 0.0, 0.25), 0.0, 1.0), (trimmed(K, cloth[i], 0.0, 0.4, 0.1), 0.06, 0.8),
                              (trimmed(K, IMP + "impactSoft_heavy_00%d" % (i + 1), 0.0, 0.3), 0.26, 0.6)], -9.0)
    for i in range(4):
        mix("fil_climb", i, [(trimmed(K, IMP + "impactWood_light_00%d" % i, 0.0, 0.18), 0.0, 0.9), (trimmed(K, cloth[i], 0.05, 0.25, 0.08), 0.02, 0.5)], -13.0)
    for i in range(3):
        write("fil_sizzle", i, sizzle(i), -5.0)


if __name__ == "__main__":
    main()
