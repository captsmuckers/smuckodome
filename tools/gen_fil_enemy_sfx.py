#!/usr/bin/env python3
"""Floor Is Lava critter sounds (games/floor_is_lava/enemies.gd), all synthesized here (plain Python: sines,
noise, envelopes; no samples), CC0. Uses the output helpers of tools/gen_game_sfx.py.

    python3 tools/gen_fil_enemy_sfx.py        -> audio/fil_en_*/*.ogg (needs ffmpeg)

fil_en_squeak (rat), fil_en_hiss (raccoon, cat), fil_en_buzz (wasp), fil_en_whir (wind-up robot), fil_en_boo
(ghost), fil_en_screech (bat), fil_en_skitter (spider), fil_en_bark (dog): each critter's call (it turns up, it
notices you, now and then while it's about). fil_en_tell: the wind-up before it strikes (with the attack clip)."""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_game_sfx import SR, write, n_of, noise, hp, lp, env_exp, mul, add, scale, delay, sweep, fade_tail  # noqa: E402


def env_win(n, att=0.01, rel=0.05):
    a = max(1, n_of(att))
    r = max(1, n_of(rel))
    return [min(1.0, i / a, (n - i) / r) for i in range(n)]


def squeak(seed):
    r = random.Random(seed)
    out = []
    for c in range(r.choice([2, 3])):
        d = r.uniform(0.06, 0.11)
        n = n_of(d)
        f0 = r.uniform(2600, 3400)
        ph = 0.0
        x = []
        for i in range(n):
            t = i / n
            f = f0 + 900 * math.sin(math.pi * t) + 150 * math.sin(2 * math.pi * 60 * i / SR)
            ph += f / SR
            x.append(math.sin(2 * math.pi * ph) + 0.25 * math.sin(4 * math.pi * ph))
        x = mul(x, [math.sin(math.pi * i / n) ** 0.7 for i in range(n)])
        out = add(out, delay(x, c * r.uniform(0.11, 0.15))) if out else x
    return fade_tail(out)


def hiss(seed):
    r = random.Random(seed)
    d = r.uniform(0.6, 0.8)
    n = n_of(d)
    nz = hp(noise(n, 0.9, seed), 0.85)
    e = [min(1.0, i / n_of(0.04)) * (1.0 - 0.6 * i / n) for i in range(n)]
    growl = mul(sweep(160, 120, d, "saw"), [0.25 * (1 + math.sin(2 * math.pi * 28 * i / SR)) for i in range(n)])
    growl = lp(growl, 0.15)
    return fade_tail(add(mul(nz, e), mul(scale(growl, 0.5), e)), 0.06)


def buzz(seed):
    r = random.Random(seed)
    d = r.uniform(0.7, 0.9)
    n = n_of(d)
    f0 = r.uniform(190, 230)
    ph = 0.0
    x = []
    for i in range(n):
        t = i / n
        f = f0 * (1.0 + 0.12 * math.sin(2 * math.pi * 1.3 * t + seed))
        ph += f / SR
        p = ph % 1.0
        x.append((2 * p - 1) * (0.7 + 0.3 * math.sin(2 * math.pi * 31 * i / SR)))
    x = lp(x, 0.35)
    return fade_tail(mul(x, env_win(n, 0.06, 0.2)), 0.05)


def whir(seed):
    r = random.Random(seed)
    d = r.uniform(0.7, 0.9)
    n = n_of(d)
    clicks = [0.0] * n
    t = 0.0
    rate = r.uniform(18, 24)
    while t < d - 0.01:
        i0 = n_of(t)
        for j in range(n_of(0.004)):
            if i0 + j < n:
                clicks[i0 + j] += r.uniform(-1, 1) * (1 - j / n_of(0.004))
        t += 1.0 / rate
        rate *= 1.03
    whine = mul(sweep(500, 900, d, "square"), [0.12] * n)
    whine = lp(whine, 0.2)
    return fade_tail(add(hp(clicks, 0.7), mul(whine, env_win(n, 0.1, 0.15))), 0.04)


def boo(seed):
    r = random.Random(seed)
    d = r.uniform(1.0, 1.3)
    n = n_of(d)
    f0 = r.uniform(200, 240)
    ph = 0.0
    x = []
    for i in range(n):
        t = i / n
        f = f0 * (1.0 + 0.35 * math.sin(math.pi * t)) * (1.0 + 0.025 * math.sin(2 * math.pi * 5.5 * i / SR))
        ph += f / SR
        x.append(math.sin(2 * math.pi * ph) + 0.35 * math.sin(4 * math.pi * ph) + 0.12 * math.sin(6 * math.pi * ph))
    breath = scale(lp(noise(n, 0.6, seed), 0.1), 0.6)
    e = [math.sin(math.pi * i / n) ** 0.8 for i in range(n)]
    return fade_tail(mul(add(x, breath), e))


def screech(seed):
    r = random.Random(seed)
    out = []
    for c in range(3):
        d = r.uniform(0.04, 0.07)
        x = sweep(r.uniform(5200, 6200), r.uniform(2400, 3000), d, "tri")
        n = len(x)
        x = mul(x, [math.sin(math.pi * i / n) for i in range(n)])
        x = delay(x, c * r.uniform(0.07, 0.1))
        out = add(out, x) if out else x
    return fade_tail(out)


def skitter(seed):
    r = random.Random(seed)
    d = r.uniform(0.5, 0.7)
    n = n_of(d)
    x = [0.0] * n
    t = 0.0
    while t < d - 0.01:
        i0 = n_of(t)
        a = r.uniform(0.4, 1.0)
        for j in range(n_of(0.003)):
            if i0 + j < n:
                x[i0 + j] += a * r.uniform(-1, 1)
        t += r.uniform(0.012, 0.035)
    x = hp(x, 0.8)
    hs = scale(hp(noise(n, 0.9, seed + 7), 0.9), 0.08)
    return fade_tail(mul(add(x, hs), env_win(n, 0.02, 0.1)))


def bark(seed):
    r = random.Random(seed)
    out = []
    for c in range(r.choice([1, 2])):
        d = r.uniform(0.14, 0.2)
        n = n_of(d)
        f0 = r.uniform(380, 460)
        ph = 0.0
        x = []
        for i in range(n):
            t = i / n
            f = f0 * (1.25 - 0.55 * t)
            ph += f / SR
            p = ph % 1.0
            x.append((2 * p - 1) + 0.6 * math.sin(2 * math.pi * ph * 3))
        x = lp(x, 0.3)
        nz = scale(lp(noise(n, 0.8, seed + c), 0.4), 0.7)
        e = [min(1.0, i / n_of(0.008)) * math.exp(-i / SR / 0.07) for i in range(n)]
        x = mul(add(x, nz), e)
        out = add(out, delay(x, c * r.uniform(0.22, 0.28))) if out else x
    return fade_tail(out)


def tell(seed):
    r = random.Random(seed)
    d = r.uniform(0.4, 0.5)
    n = n_of(d)
    nz = noise(n, 0.5, seed)
    out = []
    v = 0.0
    for i in range(n):   # a whoosh that rises (the low-pass opens)
        k = 0.03 + 0.4 * (i / n) ** 2
        v += (nz[i] - v) * k
        out.append(v)
    tone = scale(sweep(300, 900, d, "tri", 1.6), 0.25)
    e = [(i / n) ** 1.5 for i in range(n)]
    return fade_tail(mul(add(scale(out, 3.0), tone), e), 0.02)


def main():
    for i in range(3):
        write("fil_en_squeak", i, squeak(11 + i), -6.0)
        write("fil_en_hiss", i, hiss(21 + i), -6.0)
        write("fil_en_buzz", i, buzz(31 + i), -7.0)
        write("fil_en_whir", i, whir(41 + i), -6.0)
        write("fil_en_boo", i, boo(51 + i), -5.0)
        write("fil_en_screech", i, screech(61 + i), -8.0)
        write("fil_en_skitter", i, skitter(71 + i), -6.0)
        write("fil_en_bark", i, bark(81 + i), -5.0)
        write("fil_en_tell", i, tell(91 + i), -7.0)


if __name__ == "__main__":
    main()
