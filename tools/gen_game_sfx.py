#!/usr/bin/env python3
"""Game sound effects for the 2026-12-04 sound pass (docs/designs/sound_audit.md): vehicles, both Tower Wars,
Fire Wars, Moving Day and a few small ones. All CC0.

    python3 tools/gen_game_sfx.py KENNEY_AUDIO_DIR      -> audio/<event>/*.ogg (needs ffmpeg)

KENNEY_AUDIO_DIR = the "Audio" folder of Kenney's Game Assets All-in-1 (CC0): picks from Impact Sounds,
Sci-Fi Sounds, RPG Audio, Interface Sounds and Foley Sounds are trimmed, made mono and peak-matched.
Everything else is synthesized here (plain Python: sines, noise, envelopes; no samples).
Peaks stay at or under -3 dBFS (the announcer peaks at -1), and the busy events (tower shots) lower still."""
import math
import os
import random
import struct
import subprocess
import sys
import tempfile
import wave

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "audio")
rnd = random.Random(4242)


# ------------------------------------------------------------------ output

def _ffmpeg(args):
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error"] + args, check=True)


def _peak_db(path):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", path, "-af", "volumedetect", "-f", "null", "-"],
                       capture_output=True, text=True)
    for line in r.stderr.splitlines():
        if "max_volume" in line:
            return float(line.split("max_volume:")[1].split("dB")[0])
    return 0.0


def _encode(src, event, name, peak, af=""):
    """src (any audio) -> audio/<event>/<name>.ogg, mono 44.1 kHz, peak at `peak` dBFS."""
    d = os.path.join(ROOT, event)
    os.makedirs(d, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        mid = os.path.join(tmp, "m.wav")
        _ffmpeg(["-i", src, "-ac", "1", "-ar", str(SR)] + (["-af", af] if af else []) + [mid])
        gain = peak - _peak_db(mid)
        _ffmpeg(["-i", mid, "-af", "volume=%.2fdB" % gain, "-c:a", "libvorbis", "-q:a", "4",
                 os.path.join(d, name + ".ogg")])


def write(event, idx, data, peak=-4.0):
    with tempfile.TemporaryDirectory() as tmp:
        p = os.path.join(tmp, "s.wav")
        m = max(1e-6, max(abs(v) for v in data))
        with wave.open(p, "wb") as w:
            w.setnchannels(1)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(b"".join(struct.pack("<h", int(max(-1.0, min(1.0, v / m)) * 32000)) for v in data))
        _encode(p, event, "%s_%d" % (event, idx), peak)


def kenney(kdir, event, files, peak=-4.0, trim=0.0, fade=0.0, start=0.0, extra=""):
    for i, f in enumerate(files):
        af = []
        if start > 0.0 or trim > 0.0:
            af.append("atrim=start=%.3f%s" % (start, (":end=%.3f" % (start + trim)) if trim > 0.0 else ""))
            af.append("asetpts=PTS-STARTPTS")
        if fade > 0.0 and trim > 0.0:
            af.append("afade=t=out:st=%.3f:d=%.3f" % (max(0.0, trim - fade), fade))
        if extra:
            af.append(extra)
        _encode(os.path.join(kdir, f + ".ogg"), event, "%s_%d" % (event, i), peak, ",".join(af))


# ------------------------------------------------------------------ synthesis helpers

def n_of(d):
    return int(d * SR)


def noise(n, lp=0.5, seed=None):
    r = random.Random(seed) if seed is not None else rnd
    out = []
    v = 0.0
    for _ in range(n):
        v += (r.uniform(-1, 1) - v) * lp
        out.append(v)
    return out


def hp(x, k=0.95):
    out = []
    prev_in = 0.0
    prev = 0.0
    for v in x:
        prev = k * (prev + v - prev_in)
        prev_in = v
        out.append(prev)
    return out


def lp(x, k=0.2):
    out = []
    v = 0.0
    for s in x:
        v += (s - v) * k
        out.append(v)
    return out


def env_exp(n, dec, att=0.002):
    a = max(1, n_of(att))
    return [(i / a) if i < a else math.exp(-(i - a) / SR / dec) for i in range(n)]


def mul(a, b):
    return [x * y for x, y in zip(a, b)]


def add(*tracks):
    n = max(len(t) for t in tracks)
    out = [0.0] * n
    for t in tracks:
        for i, v in enumerate(t):
            out[i] += v
    return out


def scale(x, k):
    return [v * k for v in x]


def delay(x, d):
    return [0.0] * n_of(d) + x


def sweep(f0, f1, d, kind="sine", curve=1.0):
    n = n_of(d)
    out = []
    ph = 0.0
    for i in range(n):
        t = i / max(1, n - 1)
        f = f0 + (f1 - f0) * (t ** curve)
        ph += f / SR
        p = ph % 1.0
        if kind == "sine":
            out.append(math.sin(2 * math.pi * p))
        elif kind == "square":
            out.append(1.0 if p < 0.5 else -1.0)
        elif kind == "saw":
            out.append(2 * p - 1)
        else:
            out.append(4 * abs(p - 0.5) - 1)
    return out


def fade_tail(x, d=0.01):
    n = min(len(x), n_of(d))
    for i in range(n):
        x[len(x) - n + i] *= 1.0 - i / n
    return x


# ------------------------------------------------------------------ the sounds

def engine_loop(f_fire, d, rough, seed):
    """A seamless engine loop: one pulse per firing (an integer number of them), a low body + rattle."""
    n = n_of(d)
    fires = max(1, round(f_fire * d))
    period = n / fires
    r = random.Random(seed)
    out = [0.0] * n
    nz = noise(n, 0.35, seed)
    for k in range(fires):
        start = int(k * period)
        amp = 0.85 + r.uniform(-0.15, 0.15)
        for i in range(int(period)):
            j = (start + i) % n
            t = i / SR
            out[j] += amp * (math.exp(-t * 55.0) * math.sin(2 * math.pi * 70.0 * t) + rough * nz[j] * math.exp(-t * 30.0))
    # remove DC, gentle low pass
    m = sum(out) / n
    out = [v - m for v in out]
    return lp(out, 0.35)


def rattle_loop(d, seed):
    """Shopping-cart wheels and basket: a loop of little random metal clicks."""
    n = n_of(d)
    r = random.Random(seed)
    out = [0.0] * n
    for _ in range(int(d * 38)):
        s = r.randrange(n)
        f = r.uniform(1800, 4200)
        a = r.uniform(0.2, 1.0)
        for i in range(n_of(0.02)):
            t = i / SR
            out[(s + i) % n] += a * math.sin(2 * math.pi * f * t) * math.exp(-t * 260)
    hum = noise(n, 0.08, seed)
    return add(out, scale(hum, 0.6))


def squirt(seed):
    d = 0.17
    n = n_of(d)
    x = hp(noise(n, 0.7, seed), 0.9)
    e = env_exp(n, 0.05, 0.004)
    # a quick "pssh": noise through a falling band
    return fade_tail(mul(add(x, scale(sweep(900 + seed * 60, 400, d), 0.15)), e))


def launch(seed):
    d = 0.16
    n = n_of(d)
    body = sweep(170 + seed * 12, 70, d, curve=0.5)
    return fade_tail(add(mul(body, env_exp(n, 0.045)), mul(scale(noise(n, 0.4, seed), 0.6), env_exp(n, 0.015))))


def zap(seed):
    d = 0.14
    n = n_of(d)
    r = random.Random(seed)
    buzz = sweep(118 + seed * 7, 118 + seed * 7, d, "square")
    crack = [r.uniform(-1, 1) if r.random() < 0.35 else 0.0 for _ in range(n)]
    return fade_tail(mul(add(scale(buzz, 0.5), hp(crack, 0.8)), env_exp(n, 0.05, 0.001)))


def crackle(seed):
    d = 0.24
    n = n_of(d)
    r = random.Random(seed)
    out = [0.0] * n
    for _ in range(9):
        s = r.randrange(n - n_of(0.02))
        for i in range(n_of(0.012)):
            out[s + i] += r.uniform(-1, 1) * (1 - i / n_of(0.012))
    return fade_tail(add(hp(out, 0.7), scale(mul(sweep(240, 240, d, "saw"), env_exp(n, 0.08)), 0.25)))


def splort(seed):
    d = 0.2
    n = n_of(d)
    bub = sweep(320 + seed * 30, 140, d, curve=0.6)
    wob = [1.0 + 0.5 * math.sin(2 * math.pi * 28 * i / SR) for i in range(n)]
    return fade_tail(mul(add(scale(mul(bub, wob), 0.7), scale(noise(n, 0.25, seed), 0.5)), env_exp(n, 0.06, 0.005)))


def boing(seed):
    d = 0.42
    n = n_of(d)
    f0 = 140 + seed * 15
    out = []
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = f0 * (1.0 + 1.6 * t / d) * (1.0 + 0.12 * math.sin(2 * math.pi * 16 * t))
        ph += f / SR
        out.append(math.sin(2 * math.pi * ph) * math.exp(-t * 7))
    return fade_tail(out)


def pop(seed):
    d = 0.09
    n = n_of(d)
    return fade_tail(add(mul(sweep(900 + seed * 120, 260, d, curve=0.4), env_exp(n, 0.03, 0.001)),
                         mul(scale(noise(n, 0.6, seed), 0.3), env_exp(n, 0.006))))


def ting(seed):
    d = 0.11
    n = n_of(d)
    f = 2400 + seed * 180
    return fade_tail(mul(add(sweep(f, f, d), scale(sweep(f * 1.5, f * 1.5, d), 0.5)), env_exp(n, 0.035, 0.001)))


def alarm(seed):
    seg = []
    for k in range(2):
        for f in ((880, 660) if seed == 0 else (740, 554)):
            t = sweep(f, f, 0.14, "square")
            seg += mul(t, [min(1.0, i / 200) * min(1.0, (len(t) - i) / 300) for i in range(len(t))])
    return lp(seg, 0.3)


def horn(seed, f=(196.0, 247.0), d=0.75):
    n = n_of(d)
    a = add(sweep(f[0], f[0], d, "saw"), sweep(f[1] * (1 + seed * 0.01), f[1], d, "saw"), scale(sweep(f[0] / 2, f[0] / 2, d, "square"), 0.3))
    e = [min(1.0, i / n_of(0.03)) * min(1.0, (n - i) / n_of(0.08)) for i in range(n)]
    return lp(mul(a, e), 0.18)


def squeak(seed):
    d = 0.22
    n = n_of(d)
    out = []
    ph = 0.0
    for i in range(n):
        t = i / n
        f = (1100 + seed * 90) + 700 * math.sin(math.pi * t) + 60 * math.sin(2 * math.pi * 35 * i / SR)
        ph += f / SR
        out.append(math.sin(2 * math.pi * ph) + 0.3 * math.sin(4 * math.pi * ph))
    e = [math.sin(math.pi * i / n) ** 0.6 for i in range(n)]
    thud = mul(sweep(120, 60, 0.12), env_exp(n_of(0.12), 0.04))
    return add(scale(mul(out, e), 0.6), delay(thud, 0.18))


def whoomph(seed):
    d = 0.7
    n = n_of(d)
    nz = lp(noise(n, 0.5, seed), 0.08 + seed * 0.01)
    e = [min(1.0, i / n_of(0.06)) * math.exp(-max(0, i - n_of(0.06)) / SR / 0.22) for i in range(n)]
    rumble = mul(sweep(80, 45, d), e)
    return fade_tail(add(scale(mul(nz, e), 3.0), scale(rumble, 0.5)), 0.05)


def hiss_loop(d, seed, k=0.6):
    n = n_of(d)
    x = hp(noise(n, k, seed), 0.92)
    # crossfade the ends so the loop is seamless
    c = n_of(0.05)
    for i in range(c):
        a = i / c
        x[i] = x[i] * a + x[n - c + i] * (1 - a)
    return x[: n - c]


def fuse_loop(d, seed):
    x = hiss_loop(d, seed, 0.75)
    r = random.Random(seed)
    for _ in range(int(d * 25)):
        s = r.randrange(len(x) - 200)
        for i in range(120):
            x[s + i] += r.uniform(-2.5, 2.5) * (1 - i / 120)
    return x


def ding(seed):
    out = []
    for k, f in enumerate((1318.5, 1046.5) if seed == 0 else (1568.0, 1318.5)):
        n = n_of(0.9)
        t = add(sweep(f, f, 0.9), scale(sweep(f * 2.01, f * 2.01, 0.9), 0.25))
        out = add(out, delay(mul(t, env_exp(n, 0.35, 0.002)), k * 0.32))
    return fade_tail(out, 0.05)


def slide_down(seed):
    d = 0.5
    n = n_of(d)
    vib = sweep(1200 - seed * 80, 350, d, curve=0.8)
    e = [math.sin(math.pi * i / n) ** 0.5 for i in range(n)]
    return mul(vib, e)


def crank(seed):
    """Truck start: three starter churns, then the engine catches and revs."""
    out = []
    for k in range(3):
        n = n_of(0.16)
        ch = mul(add(sweep(55, 55, 0.16, "saw"), scale(noise(n, 0.3, seed + k), 0.6)), [math.sin(math.pi * i / n) for i in range(n)])
        out += ch
    n = n_of(0.9)
    rev = []
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = 30 + 40 * min(1.0, t / 0.35) - 15 * max(0.0, t - 0.45)
        ph += f / SR
        p = ph % 1.0
        rev.append((math.exp(-p * 9) - 0.11) * 2.0)
    rev = lp(add(rev, scale(noise(n, 0.3, seed), 0.3)), 0.3)
    e = [min(1.0, (n - i) / n_of(0.2)) for i in range(n)]
    return out + mul(rev, e)


def creak(seed):
    d = 0.6
    n = n_of(d)
    out = []
    r = random.Random(seed)
    t_next = 0
    for i in range(n):
        if i >= t_next:
            t_next = i + int(SR / r.uniform(70, 110))
            out.append(1.0)
        else:
            out.append(0.0)
    body = lp(out, 0.15)
    e = [math.sin(math.pi * i / n) for i in range(n)]
    return mul(hp(body, 0.97), e)


def glug(seed):
    out = []
    for k in range(3):
        f = 260 + seed * 40 + k * 60
        d = 0.09
        out += mul(sweep(f, f * 1.7, d), env_exp(n_of(d), 0.04, 0.004)) + [0.0] * n_of(0.03)
    return out


def ball_boing(seed):
    d = 0.25
    n = n_of(d)
    return fade_tail(add(mul(sweep(210 + seed * 20, 120, d, curve=0.5), env_exp(n, 0.07, 0.002)),
                         mul(scale(lp(noise(n, 0.4, seed), 0.1), 2.0), env_exp(n, 0.02))))


def arm_whoosh(seed):
    d = 0.45
    n = n_of(d)
    x = noise(n, 0.4, seed)
    out = []
    v = 0.0
    for i in range(n):
        t = i / n
        k = 0.05 + 0.35 * math.sin(math.pi * t)
        v += (x[i] - v) * k
        out.append(v * math.sin(math.pi * t) ** 1.5)
    return out


def wave_start(seed):
    """TLTW neighborhood wave: a short rising block-party horn blast, twice."""
    a = horn(seed, (233.0, 294.0), 0.32)
    return a + [0.0] * n_of(0.06) + horn(seed, (277.0, 349.0), 0.5)


def research_done(seed):
    notes = (523.25, 659.25, 783.99) if seed == 0 else (587.33, 739.99, 880.0)
    out = []
    for k, f in enumerate(notes):
        n = n_of(0.35)
        out = add(out, delay(mul(add(sweep(f, f, 0.35, "tri"), scale(sweep(f * 2, f * 2, 0.35), 0.3)), env_exp(n, 0.12, 0.003)), k * 0.07))
    return fade_tail(out, 0.03)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        sys.exit(1)
    K = sys.argv[1]
    IMP = "Impact Sounds/Audio/"
    SCI = "Sci-Fi Sounds/Audio/"
    RPG = "RPG Audio/Audio/"
    UI = "Interface Sounds/Audio/"
    FOL = "Foley Sounds/Audio/"

    # Vehicles: crashes by material, rubber ball bumps, engines (mower / trucks), cart rattle.
    kenney(K, "veh_crash_metal", [IMP + "impactMetal_heavy_00%d" % i for i in range(4)] + [IMP + "impactPlate_heavy_001"], -3.0, 0.6, 0.15)
    kenney(K, "veh_crash_cart", [IMP + "impactTin_medium_00%d" % i for i in range(4)], -4.0, 0.5, 0.1)
    kenney(K, "veh_crash_wood", [IMP + "impactWood_heavy_00%d" % i for i in range(3)] + [IMP + "impactPlank_medium_002"], -3.5, 0.6, 0.15)
    kenney(K, "veh_crash_tub", [IMP + "impactPlate_medium_00%d" % i for i in range(3)], -4.0, 0.5, 0.1)
    for i in range(3):
        write("veh_bump_ball", i, ball_boing(i), -4.0)
    write("veh_engine_small", 0, engine_loop(24.0, 1.0, 0.5, 11), -6.0)
    write("veh_engine_big", 0, engine_loop(15.0, 1.0, 0.8, 12), -5.0)
    write("veh_rattle", 0, rattle_loop(1.0, 13), -10.0)

    # Tower Wars: firing by damage type, hits / specials, pests, yard events. Busy events peak lower.
    for i in range(3):
        write("ltw_water", i, squirt(i), -10.0)
        write("ltw_impact", i, launch(i), -9.0)
        write("ltw_zap", i, zap(i), -11.0)
        write("ltw_toxic", i, splort(i), -10.0)
        write("ltw_chain", i, crackle(i), -10.0)
        write("ltw_boing", i, boing(i), -9.0)
        write("ltw_pop", i, pop(i), -9.0)
        write("ltw_gold", i, ting(i), -14.0)
    kenney(K, "ltw_fire", [SCI + "thrusterFire_00%d" % i for i in range(3)], -11.0, 0.32, 0.18, 0.3)
    kenney(K, "ltw_hit", [IMP + "impactSoft_medium_00%d" % i for i in range(3)], -13.0, 0.25, 0.08)
    kenney(K, "ltw_splash", [SCI + "explosionCrunch_00%d" % i for i in range(3)], -10.0, 0.45, 0.2)
    kenney(K, "ltw_stun", [IMP + "impactBell_heavy_00%d" % i for i in range(3)], -9.0, 0.5, 0.3)
    kenney(K, "ltw_chill", [UI + "glass_00%d" % i for i in (1, 2, 3)], -11.0)
    kenney(K, "ltw_income", [RPG + "handleCoins", RPG + "handleCoins2"], -8.0, 0.6, 0.2)
    for i in range(2):
        write("ltw_leak", i, alarm(i), -15.0)
        write("ltw_research", i, research_done(i), -7.0)
        write("ltw_wave", i, wave_start(i), -8.0)
        write("ltw_flamingo", i, squeak(i), -6.0)
        write("truck_horn", i, horn(i), -8.0)

    # Fire Wars: the molotov breaking (glass + a fire whoomph), the throw, the hose.
    glass = [IMP + "impactGlass_heavy_00%d" % i for i in range(4)]
    with tempfile.TemporaryDirectory() as tmp:
        for i, g in enumerate(glass):
            w = os.path.join(tmp, "w%d.wav" % i)
            data = whoomph(i)
            with wave.open(w, "wb") as f:
                f.setnchannels(1)
                f.setsampwidth(2)
                f.setframerate(SR)
                m = max(abs(v) for v in data)
                f.writeframes(b"".join(struct.pack("<h", int(v / m * 20000)) for v in data))
            mixed = os.path.join(tmp, "mix%d.wav" % i)
            _ffmpeg(["-i", os.path.join(K, g + ".ogg"), "-i", w, "-filter_complex",
                     "[0:a]aformat=channel_layouts=mono,aresample=44100,volume=1.0[a];[1:a]adelay=40,volume=0.8[b];[a][b]amix=inputs=2:duration=longest:normalize=0",
                     mixed])
            _encode(mixed, "molotov", "molotov_%d" % i, -3.5)
    kenney(K, "whoosh", [FOL + "Woosh/woosh%d" % i for i in range(1, 9)], -6.0)
    write("hose_spray", 0, hiss_loop(1.2, 21, 0.55), -10.0)

    # Moving Day: furniture in the truck, a steal, the truck starting.
    kenney(K, "load_thunk", [IMP + "impactPlank_medium_00%d" % i for i in range(4)], -4.0, 0.5, 0.15)
    for i in range(2):
        write("steal", i, slide_down(i), -12.0)
        write("truck_start", i, crank(i), -5.0)

    # Small ones: spigot, pool glug, board creak, elevator ding, fuse hiss.
    kenney(K, "spigot", [RPG + "metalLatch", RPG + "metalClick"], -6.0, 0.4, 0.1)
    for i in range(2):
        write("glug", i, glug(i), -9.0)
        write("ding", i, ding(i), -6.0)
    kenney(K, "creak", [RPG + "creak%d" % i for i in (1, 2, 3)], -6.0)
    write("fuse", 0, fuse_loop(1.5, 31), -12.0)


if __name__ == "__main__":
    main()
