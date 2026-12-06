#!/usr/bin/env python3
"""DEADLINE's real-weapon sounds (adult re-theme, 2026-12-05): gunshots, explosions, a flamethrower, a
minigun and reloads. CC0: synthesized here in plain Python (no samples), on the helpers of gen_combat_sfx.py.

    python3 tools/gen_deadline_guns.py [clicks]

Writes audio/<event>/<event>_<n>.ogg (mono Ogg Vorbis; needs ffmpeg), then run
`godot --headless --path . --import`. It rewrites the older, toy-like dl_pistol / dl_smg / dl_rifle /
dl_shotgun and adds dl_sniper, dl_magnum, dl_minigun, dl_rocket, dl_flame, dl_explosion and dl_reload_start.

A shot is built from what a real one is made of: the muzzle blast (a broadband burst with a fast attack),
a low thump (a falling sine), the supersonic crack (rifles: a very short high-passed snap), the action
cycling (a metallic click a few tens of ms later), a few early reflections and an indoor reverb tail (the
floor is offices and corridors), all through a soft clipper for punch."""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen_combat_sfx as g  # noqa: E402  (its helpers: noise, lp, hp, bp, env_exp, osc, mix, write)

SR = g.SR
rnd = g.rnd


def clip(x, drive=1.6):
    return [math.tanh(v * drive) / math.tanh(drive) for v in x]


def reverb(x, size=0.5, decay=0.45, tone=2200, wet=0.35):
    """Cheap room: early reflections + a decaying filtered-noise tail shaped by the dry signal's energy."""
    taps = [(0.011 * size * 2, 0.5), (0.019 * size * 2, 0.38), (0.029 * size * 2, 0.3), (0.043 * size * 2, 0.22)]
    early = g.mix(*[(x, t, a) for t, a in taps])
    energy = sum(abs(v) for v in x[: int(0.05 * SR)]) / max(1, int(0.05 * SR))
    tail = g.env_exp(g.lp(g.noise(decay * 2.2), tone), decay * 0.6, 0.01)
    tail = g.gain(tail, energy * 2.5)
    return g.mix((x, 0, 1.0), (early, 0, wet), (tail, 0.015, wet))


def shot(blast_f=1400, blast_dec=0.04, thump_f=110, thump_dec=0.07, crack=0.0, action=0.05, action_f=3200,
         room=0.45, tone=2000, drive=1.8, length=0.35):
    blast = g.env_exp(g.lp(g.noise(length), lambda t: blast_f * (1.0 + 4.0 * math.exp(-t * 60))), blast_dec, 0.0004)
    thump = g.env_exp(g.osc(length, lambda t: thump_f * math.exp(-t * 18) + thump_f * 0.35), thump_dec, 0.001)
    parts = [(blast, 0, 1.0), (thump, 0, 0.9)]
    if crack > 0.0:
        cr = g.env_exp(g.hp(g.noise(0.01), 3500), crack, 0.0002)
        parts.append((cr, 0, 0.9))
    if action > 0.0:
        ck = g.env_exp(g.bp(g.noise(0.03), action_f, 5), 0.006, 0.0005)
        parts.append((ck, action, 0.25))
    dry = clip(g.mix(*parts), drive)
    return reverb(dry, 0.5, room, tone, 0.32)


def explosion(size=1.0):
    n = 2.2 * size
    rumble = g.env_exp(g.lp(g.noise(n), lambda t: 900 * math.exp(-t * 3) + 90), 0.5 * size, 0.003)
    blast = g.env_exp(g.lp(g.noise(0.5), 4000), 0.06, 0.0005)
    sub = g.env_exp(g.osc(n, lambda t: 55 * math.exp(-t * 2.5) + 28), 0.45 * size, 0.002)
    debris = []
    for k in range(10):
        d = g.env_exp(g.bp(g.noise(0.05), 1500 + 2500 * rnd.random(), 3), 0.012)
        debris.append((d, 0.15 + 0.9 * rnd.random(), 0.12 + 0.1 * rnd.random()))
    return reverb(clip(g.mix((blast, 0, 1.0), (rumble, 0, 1.0), (sub, 0, 1.0), *debris), 2.2), 0.8, 0.8, 1200, 0.3)


def gen():
    for i in range(3):   # P9 PISTOL: 9 mm, a sharp snap, a short room tail
        g.write("dl_pistol", i + 1, shot(1700 + 120 * i, 0.03, 150, 0.05, 0.0, 0.035, 3600, 0.32, 2200, 1.7, 0.4), -2.0)
    for i in range(3):   # KR-45 SMG: lighter, quick (it fires 13 a second)
        g.write("dl_smg", i + 1, shot(2100 + 150 * i, 0.022, 170, 0.035, 0.0, 0.0, 3600, 0.2, 2400, 1.6, 0.25), -3.0)
    for i in range(3):   # AR-7 / BR-3 / MK-40: rifle rounds, a supersonic crack and a heavier body
        g.write("dl_rifle", i + 1, shot(1300 + 90 * i, 0.045, 115, 0.075, 0.003, 0.05, 3000, 0.45, 1800, 2.0, 0.5), -1.5)
    for i in range(3):   # 12G PUMP: a deep boom, then the pump racks
        b = shot(900 + 60 * i, 0.08, 80, 0.13, 0.0, 0.0, 0, 0.6, 1400, 2.3, 0.7)
        rk1 = g.env_exp(g.bp(g.noise(0.06), 1800, 3), 0.02)
        rk2 = g.env_exp(g.bp(g.noise(0.06), 1400, 3), 0.025)
        g.write("dl_shotgun", i + 1, g.mix((b, 0, 1.0), (rk1, 0.38, 0.35), (rk2, 0.5, 0.4)), -2.5)
    for i in range(3):   # DMR-14: a big crack and a long rolling tail down the corridors
        g.write("dl_sniper", i + 1, shot(1100 + 80 * i, 0.06, 95, 0.1, 0.004, 0.12, 2600, 0.9, 1500, 2.4, 1.0), -1.0)
    for i in range(3):   # .50 HAND CANNON: a revolver boom
        g.write("dl_magnum", i + 1, shot(1000 + 70 * i, 0.07, 85, 0.12, 0.002, 0.0, 0, 0.75, 1500, 2.4, 0.8), -1.0)
    for i in range(3):   # MINIGUN: a short buzz of rounds (it fires 20 a second; one sound per shot, kept tight)
        g.write("dl_minigun", i + 1, shot(1900 + 100 * i, 0.018, 140, 0.03, 0.002, 0.0, 0, 0.15, 2200, 1.7, 0.18), -3.5)
    for i in range(3):   # ROCKET LAUNCHER: the launch (a whump and a rocket motor's hiss)
        th = g.env_exp(g.osc(0.8, lambda t, i=i: 70 * math.exp(-t * 5) + 35 + 4 * i), 0.15, 0.002)
        motor = g.env_exp(g.bp(g.noise(0.9), lambda t: 900 + 1600 * math.exp(-t * 3), 0.9), 0.35, 0.01)
        g.write("dl_rocket", i + 1, reverb(clip(g.mix((th, 0, 1.0), (motor, 0.02, 0.8)), 1.8), 0.6, 0.6, 1600, 0.3), -1.5)
    for i in range(3):   # FLAMETHROWER: a roaring gas jet (a short loopable burst per shot)
        roar = g.env_ad(g.lp(g.noise(0.3), 900 + 150 * i), 0.03, 0.3)
        hiss = g.env_ad(g.bp(g.noise(0.3), 3000, 0.8), 0.02, 0.3)
        g.write("dl_flame", i + 1, g.mix((roar, 0, 1.0), (hiss, 0, 0.3)), -6.0, 0.05)
    for i in range(3):   # frag grenades, rockets, the beeper decoy
        g.write("dl_explosion", i + 1, explosion(0.9 + 0.15 * i), -1.0, 0.2)
    for i in range(2):   # the magazine out (dl_reload_done is the magazine in / the bolt)
        m1 = g.env_exp(g.bp(g.noise(0.05), 2200 + 300 * i, 4), 0.012)
        m2 = g.env_exp(g.bp(g.noise(0.08), 900, 2), 0.03)
        g.write("dl_reload_start", i + 1, g.mix((m1, 0, 1.0), (m2, 0.06, 0.6)), -8.0)


def gen_clicks():
    """2026-12-05: no LOW AMMO text: an empty gun dry-fires (the hammer falls on nothing), the last rounds tick."""
    for i in range(3):   # dl_dryfire: a hard metallic snap, a little spring ring, no bang
        snap = g.env_exp(g.bp(g.noise(0.03), 3800 + 300 * i, 6), 0.0035, 0.0002)
        body = g.env_exp(g.bp(g.noise(0.06), 1500 + 100 * i, 4), 0.012, 0.0005)
        ring = g.env_exp(g.osc(0.12, 2900 + 150 * i), 0.03, 0.001)
        g.write("dl_dryfire", i + 1, g.mix((snap, 0, 1.0), (body, 0.002, 0.6), (ring, 0.003, 0.08)), -7.0)
    for i in range(2):   # dl_lowammo: a soft, dry tick in the ear on the last few rounds
        t = g.env_exp(g.bp(g.noise(0.02), 5200 - 400 * i, 8), 0.0025, 0.0002)
        g.write("dl_lowammo", i + 1, t, -14.0)


if __name__ == "__main__":
    if sys.argv[1:] == ["clicks"]:
        gen_clicks()
    else:
        gen()
        gen_clicks()
    print("done")
