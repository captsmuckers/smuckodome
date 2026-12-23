#!/usr/bin/env python3
"""Draws the casino rooms' own carpet and wallpaper (Resources/Casino/room_*.png); nothing in them comes from a pack or the web.
Usage: python3 tools/signs/make_casino_surfaces.py OUTDIR      (numpy, Pillow)
carpet: 2 x 2 m a tile, three colourways; paper: 1 x 1 m, pale (the room's colour multiplies it). prints: the eight
framed pictures of the Rec Room and the Back Room."""
import sys
import numpy as np
from PIL import Image

N, SS = 1024, 2
rng = np.random.default_rng(7)


def grid():
    a = (np.arange(N * SS) + 0.5) / (N * SS)
    return np.meshgrid(a, a)


def wrap(d):
    return (d + 0.5) % 1.0 - 0.5


def edge(d, w):
    """1 inside (d < 0), soft over w."""
    return np.clip(0.5 - d / w, 0, 1)


def down(a):
    return a.reshape(N, SS, N, SS, -1).mean((1, 3))


def noise(cells):
    """Tiling value noise, 0..1."""
    g = rng.random((cells, cells))
    a = np.arange(N) / N * cells
    i = a.astype(int)
    f = a - i
    f = f * f * (3 - 2 * f)
    j = (i + 1) % cells
    r = g[i][:, i] * (1 - f)[None] + g[i][:, j] * f[None]
    s = g[j][:, i] * (1 - f)[None] + g[j][:, j] * f[None]
    return r * (1 - f)[:, None] + s * f[:, None]


def carpet(ground, field, gold, ink):
    x, y = grid()
    px = 1.5 / N
    img = np.ones(x.shape + (3,)) * np.array(ground)

    def put(mask, col, k=1.0):
        nonlocal img
        m = (mask * k)[..., None]
        img = img * (1 - m) + np.array(col) * m

    # two lattices of medallions, the second half a tile over: each cell an ogee (pointed oval) with a fan-petalled flower
    for ox, oy, big in ((0, 0, True), (0.5, 0.5, True), (0.5, 0, False), (0, 0.5, False)):
        u, v = wrap(x - ox), wrap(y - oy)
        r, a = np.hypot(u, v), np.arctan2(v, u)
        if big:
            og = np.abs(u) * 1.02 + np.abs(v) * 1.02 + 0.055 * np.cos(2 * np.pi * (u - v)) * np.cos(2 * np.pi * (u + v)) - 0.5   # the ogee's line
            put(edge(og + 0.052, px), field)
            put(edge(np.abs(og + 0.045) - 0.0055, px), gold)
            put(edge(np.abs(og + 0.070) - 0.0022, px), gold, 0.75)
            pet = 0.225 + 0.052 * np.abs(np.cos(4 * a)) ** 0.7
            put(edge(r - pet, px), ink)
            put(edge(np.abs(r - pet) - 0.0045, px), gold)
            for k, (rr, ww) in enumerate(((0.19, 0.030), (0.125, 0.024))):   # two rings of petals
                aa = (a / (2 * np.pi) * 16 + 0.5 * k) % 1 - 0.5
                d = np.hypot((r - rr) / 1.9, aa * 2 * np.pi * rr / 16) - ww * 0.55
                put(edge(d, px), ground if k == 0 else gold, 1.0 if k == 0 else 0.85)
                put(edge(np.abs(d) - 0.0022, px), gold, 0.9)
            put(edge(r - 0.062, px), ink)
            put(edge(np.abs(r - 0.062) - 0.004, px), gold)
            put(edge(np.abs(u) + np.abs(v) - 0.035, px), gold)
        else:
            d = np.abs(u) + np.abs(v)
            put(edge(d - 0.052, px), ink)
            put(edge(np.abs(d - 0.052) - 0.004, px), gold)
            put(edge(d - 0.018, px), gold)
    img = down(img)
    # the pile: rows of loops, a little wear
    yy, xx = np.mgrid[0:N, 0:N]
    loops = 0.93 + 0.07 * np.sin(xx * np.pi / 2) * np.sin(yy * np.pi / 2) + 0.05 * (rng.random((N, N)) - 0.5)
    return img * loops[..., None] * (0.86 + 0.2 * noise(6) + 0.08 * noise(23))[..., None]


def paper():
    x, y = grid()
    px = 2.0 / N
    m = np.zeros(x.shape)
    for ox, oy in ((0, 0), (0.5, 0.5)):
        u, v = wrap(x - ox), wrap(y - oy)
        for k in (3, -3, 2, -2, 1, -1, 0):   # a palmette: seven pointed leaves out of one foot, a small one turned down under it
            t, ln = np.radians(k * 27.0), 0.29 - 0.028 * abs(k)
            p, q = u * np.sin(t) - (v - 0.10) * np.cos(t), np.abs(u * np.cos(t) + (v - 0.10) * np.sin(t))
            f = np.clip(p / ln, 0, 1)
            half = 0.046 * np.sin(np.pi * f ** 1.35) ** 0.8
            m = m * (1 - edge(q - half - 0.008, px) * (p > 0.02) * (p < ln + 0.008))
            m = np.maximum(m, edge(q - half, px) * (p > 0) * (p < ln))
            m = m * (1 - edge(q - 0.0025, px) * (p > 0.05) * (p < ln * 0.8))
        m = np.maximum(m, edge(np.abs(u) * 1.5 + np.abs(v - 0.2) - 0.06, px))
        og = np.abs(u) + np.abs(v) - 0.5 + 0.04 * np.cos(2 * np.pi * (u - v)) * np.cos(2 * np.pi * (u + v))
        m = np.maximum(m, edge(np.abs(og + 0.03) - 0.006, px))
        m = np.maximum(m, edge(np.abs(og + 0.055) - 0.002, px))
    m = down(m)[..., 0]
    yy, xx = np.mgrid[0:N, 0:N]
    silk = 0.97 + 0.03 * np.sin(yy * np.pi / 2) + 0.03 * (rng.random((N, 1)) - 0.5)
    g = (0.62 + 0.30 * m) * silk * (0.94 + 0.1 * noise(7))
    return np.stack([g, g, g], -1)


# ---------------------------------------------------------------- the framed prints: eight, 4 x 2 on a sheet, each 3 : 4

def prints():
    from PIL import ImageDraw, ImageFilter
    W, H, S = 384, 512, 3
    sheet = Image.new("RGB", (W * 4, H * 2))
    cream, gold, ink, red = (214, 190, 146), (190, 142, 66), (24, 20, 24), (134, 24, 30)
    grounds = [(22, 38, 36), (62, 14, 20), (58, 16, 22), (20, 34, 38), (54, 14, 20), (18, 30, 28), (30, 20, 38), (24, 34, 44)]
    for i in range(8):
        im = Image.new("RGB", (W * S, H * S), grounds[i])
        d = ImageDraw.Draw(im)
        cx, cy = W * S / 2, H * S / 2
        u = W * S / 2.0    # half the width

        def P(*pts):
            return [(cx + x * u, cy + y * u) for x, y in pts]

        def disc(x, y, r, c, ry=None):
            ry = ry or r
            d.ellipse([cx + (x - r) * u, cy + (y - ry) * u, cx + (x + r) * u, cy + (y + ry) * u], fill=c)
        # deco rays behind, a double gold line round
        for k in range(36):
            a = k * np.pi / 18
            g = tuple(int(c * 1.22 + 5) for c in grounds[i])
            d.polygon(P((0, 0), (3 * np.cos(a), 3 * np.sin(a)), (3 * np.cos(a + np.pi / 36), 3 * np.sin(a + np.pi / 36))), fill=g)
        for o, w in ((0.07, 0.022), (0.115, 0.008)):
            d.rectangle([o * u, o * u, W * S - o * u, H * S - o * u], outline=gold, width=int(w * u))

        def suit(k, c, s=1.0, ox=0.0, oy=0.0):
            def q(pts):
                d.polygon(P(*[(x * s + ox, y * s + oy) for x, y in pts]), fill=c)
            def b(x, y, r):
                disc(x * s + ox, y * s + oy, r * s, c)
            if k in ("spade", "club"):
                q([(-0.05, 0.1), (0.05, 0.1), (0.17, 0.62), (-0.17, 0.62)])
            if k == "spade":
                b(-0.24, 0.13, 0.25); b(0.24, 0.13, 0.25)
                q([(0, -0.62), (0.18, -0.36), (0.46, 0.0), (0.40, 0.2), (0, 0.22), (-0.40, 0.2), (-0.46, 0.0), (-0.18, -0.36)])
            if k == "heart":
                b(-0.24, -0.2, 0.26); b(0.24, -0.2, 0.26)
                q([(0, 0.6), (0.2, 0.33), (0.475, -0.09), (0.3, -0.25), (0, -0.2), (-0.3, -0.25), (-0.475, -0.09), (-0.2, 0.33)])
            if k == "diamond":
                q([(0, -0.62), (0.18, -0.26), (0.42, 0), (0.18, 0.26), (0, 0.62), (-0.18, 0.26), (-0.42, 0), (-0.18, -0.26)])
            if k == "club":
                b(0, -0.3, 0.25); b(-0.29, 0.1, 0.25); b(0.29, 0.1, 0.25); b(0, -0.02, 0.16)
        if i < 4:
            k = ("spade", "heart", "diamond", "club")[i]
            suit(k, gold, 1.13)
            suit(k, cream if k in ("spade", "club") else red, 1.0)
            suit(k, gold, 0.36, 0, -0.02)
            for sx in (-1, 1):
                for sy in (-1, 1):
                    suit(k, gold, 0.13, sx * 0.70, sy * 1.02)
        elif i == 4:   # two dice
            for ox, oy, a, pips in ((-0.24, 0.22, 0.25, (1, 5)), (0.27, -0.27, -0.35, (6,))):
                n = max(pips)
                R = lambda x, y: (ox + x * np.cos(a) - y * np.sin(a), oy + x * np.sin(a) + y * np.cos(a))
                d.polygon(P(*[R(x, y) for x, y in ((-0.36, -0.36), (0.36, -0.36), (0.36, 0.36), (-0.36, 0.36))]), fill=gold)
                d.polygon(P(*[R(x, y) for x, y in ((-0.33, -0.33), (0.33, -0.33), (0.33, 0.33), (-0.33, 0.33))]), fill=cream)
                spots = [(-0.18, -0.18), (0.18, 0.18), (-0.18, 0.18), (0.18, -0.18)] + ([(0, 0)] if n == 5 else [(-0.18, 0), (0.18, 0)])
                for s in spots:
                    disc(*R(*s), 0.062, red if n == 5 else ink)
        elif i == 5:   # a wheel
            disc(0, 0, 0.72, gold); disc(0, 0, 0.68, ink)
            for k in range(18):
                a = k * np.pi / 9
                d.polygon(P(*[(r * np.cos(t), r * np.sin(t)) for r, t in ((0.42, a), (0.64, a), (0.64, a + np.pi / 9), (0.42, a + np.pi / 9))]), fill=red if k % 2 else ink)
                d.line(P((0.40 * np.cos(a), 0.40 * np.sin(a)), (0.66 * np.cos(a), 0.66 * np.sin(a))), fill=gold, width=int(0.012 * u))
            disc(0, 0, 0.42, gold); disc(0, 0, 0.39, (70, 34, 18)); disc(0, 0, 0.12, gold); disc(0.40, -0.35, 0.05, cream)
            for k in range(4):
                a = k * np.pi / 2 + 0.5
                d.line(P((0, 0), (0.3 * np.cos(a), 0.3 * np.sin(a))), fill=gold, width=int(0.035 * u)); disc(0.3 * np.cos(a), 0.3 * np.sin(a), 0.04, gold)
        elif i == 6:   # a horseshoe
            out = [(0.56 * np.sin(t), 0.60 * np.cos(t) - 0.05) for t in np.linspace(0.42, 2 * np.pi - 0.42, 60)]
            inn = [(0.34 * np.sin(t), 0.40 * np.cos(t) - 0.09) for t in np.linspace(2 * np.pi - 0.36, 0.36, 60)]
            d.polygon(P(*[(x * 1.06, y * 1.05) for x, y in out], *[(x * 0.93, y * 0.95) for x, y in inn]), fill=gold)
            d.polygon(P(*out, *inn), fill=cream)
            for t in np.linspace(0.75, 2 * np.pi - 0.75, 8):
                disc(0.45 * np.sin(t), 0.50 * np.cos(t) - 0.07, 0.032, ink)
            suit("diamond", red, 0.3, 0, -0.05)
        else:          # a coupe
            d.polygon(P((-0.035, 0.0), (0.035, 0.0), (0.03, 0.62), (-0.03, 0.62)), fill=cream)
            disc(0, 0.64, 0.27, cream, 0.045)
            d.pieslice([cx - 0.5 * u, cy - 0.62 * u, cx + 0.5 * u, cy + 0.06 * u], 0, 180, fill=cream)
            d.pieslice([cx - 0.45 * u, cy - 0.56 * u, cx + 0.45 * u, cy + 0.0 * u], 0, 180, fill=gold)
            for x, y, r in ((-0.1, -0.42, 0.03), (0.12, -0.52, 0.04), (0.02, -0.68, 0.025), (0.2, -0.8, 0.03), (-0.14, -0.86, 0.035), (0.05, -0.97, 0.022)):
                disc(x, y, r, gold)
        im = im.resize((W, H), Image.LANCZOS)
        sheet.paste(im, (W * (i % 4), H * (i // 4)))
    a = np.asarray(sheet).astype(float) / 255
    a *= 0.94 + 0.12 * rng.random(a.shape[:2])[..., None]   # paper
    return a


def save(a, path):
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path, optimize=True)


if __name__ == "__main__":
    out = sys.argv[1]
    save(carpet((0.37, 0.205, 0.185), (0.285, 0.145, 0.14), (0.44, 0.335, 0.215), (0.13, 0.135, 0.15)), out + "/room_carpet.png")
    save(carpet((0.18, 0.35, 0.30), (0.125, 0.26, 0.225), (0.43, 0.345, 0.205), (0.29, 0.15, 0.145)), out + "/room_carpet_rec.png")
    save(carpet((0.32, 0.22, 0.275), (0.235, 0.16, 0.21), (0.43, 0.35, 0.235), (0.115, 0.145, 0.165)), out + "/room_carpet_back.png")
    save(prints(), out + "/room_prints.png")
    save(paper(), out + "/room_paper.png")
