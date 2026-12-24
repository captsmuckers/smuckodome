#!/usr/bin/env python3
"""The yard's four games (hoops, bowling, tin cans, cornhole): our own textures (CC0), Resources/Yard/games_*.
  games_court.jpg   the half-court from above, 13 x 12.5 m, the hoop's side at the TOP
  games_lane.jpg    the bowling lane from above, 2 x 14.8 m, the pins' end at the TOP
  games_board.jpg   the cornhole board from above, 1.3 x 2.2 m, the hole's end at the TOP
  games_tin.jpg     the shot-up wall behind the cans, 4 x 1.6 m
  games_things.png  the loose things and small pictures (YardGamesLook.Cell has the places)
  games_line.png    a worn painted line, see-through, tiles sideways
Needs numpy and Pillow.   python3 tools/gen_yard_games.py [name ...]"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "port", "unity", "Assets", "SmuckoDome", "Resources", "Yard")
rng = np.random.default_rng(23)

def noise(h, w, size, ax=1.0, ay=1.0, rough=1.0):
    """Tiling noise, 0..1 (evenly spread), features about `size` px; a small ax makes streaks that run down, a small ay across."""
    fx = np.fft.fftfreq(w)[None, :] * ax; fy = np.fft.fftfreq(h)[:, None] * ay
    a = 1.0 / (1.0 + (np.hypot(fx, fy) * size) ** 2) ** rough
    a[0, 0] = 0
    z = np.real(np.fft.ifft2(np.fft.fft2(rng.normal(size=(h, w))) * a))
    r = np.empty(h * w); r[z.ravel().argsort()] = np.arange(h * w)
    return r.reshape(h, w) / (h * w - 1.0)
def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, k): return a + (np.asarray(b, float) - a) * (k[..., None] if np.ndim(k) else k)
def flat(h, w, c): return np.ones((h, w, 1)) * np.array(c, float)
def grid(h, w): return np.meshgrid(np.arange(w) + 0.5, np.arange(h) + 0.5)
def save(name, a, q=88):
    im = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
    im.save(os.path.join(OUT, name), **({"quality": q, "subsampling": 0} if name.endswith("jpg") else {"optimize": True}))
    print(name, im.size, os.path.getsize(os.path.join(OUT, name)) // 1024, "KB")
def drawn(h, w, f, blur=0.6, ss=2):
    """A mask 0..1 drawn by f(ImageDraw, scale)."""
    im = Image.new("L", (w * ss, h * ss), 0); f(ImageDraw.Draw(im), ss)
    im = im.resize((w, h), Image.LANCZOS)
    return np.asarray(im.filter(ImageFilter.GaussianBlur(blur)) if blur else im, float) / 255
def crack(d, s, x, y, a, n, step_, w):
    for i in range(n):
        a += rng.normal(0, 0.45); x2 = x + np.cos(a) * step_; y2 = y + np.sin(a) * step_
        d.line((x * s, y * s, x2 * s, y2 * s), 255, max(1, int(w * s * (1 - 0.7 * i / n))))
        if rng.random() < 0.13 and n > 8: crack(d, s, x2, y2, a + rng.choice([-1, 1]) * rng.uniform(0.5, 1.2), n // 2, step_, w * 0.7)
        x, y = x2, y2
RUST = (0.33, 0.13, 0.05); RUST2 = (0.52, 0.25, 0.09)

def skull(d, s, x, y, r, on=255, off=0):
    """A skull's front: a mask."""
    E = lambda cx, cy, rx, ry, c: d.ellipse([(x + (cx - rx) * r) * s, (y + (cy - ry) * r) * s, (x + (cx + rx) * r) * s, (y + (cy + ry) * r) * s], c)
    E(0, -0.15, 0.86, 0.8, on); d.rounded_rectangle([(x - 0.5 * r) * s, (y + 0.3 * r) * s, (x + 0.5 * r) * s, (y + 0.98 * r) * s], 0.16 * r * s, on)
    for q in (-1, 1): E(q * 0.37, -0.02, 0.25, 0.27, off)
    d.polygon([((x + a * r) * s, (y + b * r) * s) for a, b in ((0, 0.25), (-0.13, 0.5), (0.13, 0.5))], off)
    for q in (-0.25, 0, 0.25): d.rectangle([(x + (q - 0.022) * r) * s, (y + 0.66 * r) * s, (x + (q + 0.022) * r) * s, (y + 1.0 * r) * s], off)

def court():
    N = 2048; mx, mz = N / 13.0, N / 12.5
    X, Y = grid(N, N); x = X / mx - 6.5; z = 6.25 - Y / mz   # metres from the middle; z toward the hoop
    st = noise(N, N, 2.4, rough=0.8); big = noise(N, N, 420); mid = noise(N, N, 90)
    a = flat(N, N, (0.27, 0.265, 0.26)) * (0.62 + 0.72 * st[..., None])
    a = mix(a, (0.55, 0.52, 0.48), 0.6 * step(noise(N, N, 3.2), 0.968, 0.985)); a *= 0.8 + 0.4 * big[..., None]
    wear = 0.5 * mid + 0.3 * noise(N, N, 24) + 0.2 * st
    traffic = np.exp(-((x / 2.2) ** 2 + ((z - 2.6) / 2.6) ** 2))   # most feet are under the ring
    edge = np.minimum(6.5 - abs(x), 6.25 - abs(z))
    def coat(c, m, keep, grain=0.5):
        nonlocal a
        k = m * step(wear + keep - 0.32 * traffic - 0.3 * step(0.5 - edge, 0, 0.5), 0.36, 0.5)
        a = mix(a, np.array(c) * (0.72 + grain * st[..., None]) * (0.85 + 0.3 * big[..., None]), 0.86 * k)
    hz = 5.4   # the ring's middle
    key = (abs(x) < 1.8) & (z > 0.55) & (z < 5.75); ft = np.hypot(x, z - 0.55) < 1.8
    inside = (abs(x) < 6.35) & (abs(z) < 6.1)
    coat((0.10, 0.30, 0.33), inside * 1.0, 0.16); coat((0.52, 0.13, 0.08), (key | (ft & (z < 0.55))) * 1.0, 0.2)
    sk = drawn(N, N, lambda d, s: skull(d, s, N / 2, (6.25 + 3.4) * mz, 1.35 * mx), 1.2)
    fl = drawn(N, N, lambda d, s: d.polygon([((N / 2 + u * mx) * s, (6.25 + 3.4 - v) * mz * s) for u, v in
        ((-1.5, -0.9), (-2.1, 0.3), (-1.75, 0.15), (-1.95, 1.35), (-1.35, 0.85), (-1.25, 2.0), (-0.65, 1.35), (-0.2, 2.45), (0.25, 1.4), (0.85, 2.1), (1.0, 1.1), (1.7, 1.6), (1.6, 0.35), (2.1, 0.5), (1.5, -0.9), (0.9, -1.6), (-0.9, -1.6))], 255), 1.2)
    coat((0.80, 0.36, 0.07), fl * (1 - drawn(N, N, lambda d, s: skull(d, s, N / 2, (6.25 + 3.4) * mz, 1.5 * mx, 255, 255), 1)), 0.1)
    coat((0.80, 0.76, 0.64), sk, 0.14)
    w = 0.036
    L = np.zeros((N, N), bool)
    L |= (abs(abs(x) - 1.8) < w) & (z > 0.55) & (z < 5.75); L |= (abs(z - 0.55) < w) & (abs(x) < 1.8)
    L |= abs(np.hypot(x, z - 0.55) - 1.8) < w
    r3 = np.hypot(x, z - hz); L |= (abs(r3 - 5.7) < w) & (z < hz) ; L |= (abs(abs(x) - 5.7) < w) & (z >= hz) & (z < 5.75)
    L |= (abs(z - 5.75) < w) & (abs(x) < 6.35); L |= (abs(abs(x) - 6.35) < w) & (z < 5.75); L |= (abs(z + 6.05) < w) & (abs(x) < 6.35)
    for q in (4.75, 3.85, 2.95): L |= (abs(z - q) < w) & (abs(x) > 1.8) & (abs(x) < 2.0)
    Lm = np.asarray(Image.fromarray((L * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.9)), float) / 255
    coat((0.93, 0.90, 0.80), Lm, 0.2, 0.3)
    def cracks(d, s):
        for _ in range(11): crack(d, s, rng.uniform(0, N), rng.uniform(0, N), rng.uniform(0, 6.3), 34, 30, 5)
    c = drawn(N, N, cracks, 0.7); halo = np.asarray(Image.fromarray((c * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(9)), float) / 255
    a = mix(a, (0.24, 0.23, 0.12), 0.9 * step(halo * (0.4 + noise(N, N, 30)), 0.10, 0.3) * step(noise(N, N, 5), 0.35, 0.7)); a = mix(a, (0.035, 0.03, 0.03), 0.92 * c)
    oil = step(noise(N, N, 150), 0.9, 0.97); a = mix(a, a * 0.45, 0.6 * oil)
    a = mix(a, (0.33, 0.25, 0.17), 0.75 * step(0.42 - edge + 0.5 * (mid - 0.5), 0, 0.4) * step(noise(N, N, 9), 0.2, 0.8))   # dirt blown in from the lot
    save("games_court.jpg", a, 84)

def planks(h, w, n, tones, joints, gap=1.6, grain=1.0):
    """Boards running down the picture."""
    X, Y = grid(h, w); b = np.minimum((X / w * n).astype(int), n - 1); u = X / w * n - b
    g = noise(h, w, 26, 0.05, 1.6, 0.8); f = noise(h, w, 5, 0.03, 1.0, 0.7)
    a = np.zeros((h, w, 3)); dark = np.zeros((h, w)); nails = []
    for i in range(n):
        cuts = [0] + (np.cumsum(rng.uniform(0.7, 1.3, joints)) / joints * h).astype(int).tolist(); cuts[-1] = h + 1
        cuts = [c - (rng.integers(0, h // max(joints, 1) // 2) if 0 < c < h else 0) for c in cuts]
        for p, q in zip(cuts, cuts[1:]):
            m = (b == i) & (Y >= p) & (Y < q); a[m] = np.array(tones[rng.integers(len(tones))]) * rng.uniform(0.8, 1.15)
            for e in (p, q):
                if 4 < e < h - 4:
                    dark = np.maximum(dark, (b == i) * np.exp(-((Y - e) / gap) ** 2)); nails += [((i + t) * w / n, e + o) for t in (0.25, 0.75) for o in (-7, 7)]
    a *= (1 - 0.45 * grain * g[..., None]) * (1.12 - 0.3 * grain * f[..., None])
    a = mix(a, a * 0.4, 0.7 * grain * step(noise(h, w, 4, 0.03, 1.0), 0.95, 0.99))
    dark = np.maximum(dark, np.exp(-((np.minimum(u, 1 - u) * w / n) / (gap * 0.75)) ** 2))
    a = mix(a, (0.05, 0.03, 0.02), 0.85 * dark)
    nm = drawn(h, w, lambda d, s: [d.ellipse([(x - 1.7) * s, (y - 1.7) * s, (x + 1.7) * s, (y + 1.7) * s], 255) for x, y in nails], 0.4)
    return mix(a, (0.10, 0.09, 0.09), 0.9 * nm)

def lane():
    W, H = 512, 2048; mx, mz = W / 2.0, H / 14.8; Z = lambda z: (z - 6.2) * mz   # from the far end (z 6.2) at the top to 21 at the bottom
    a = planks(H, W, 15, [(0.80, 0.52, 0.25), (0.72, 0.44, 0.20), (0.86, 0.60, 0.32), (0.66, 0.38, 0.17)], 6)
    X, Y = grid(H, W)
    a *= 1.0 - 0.18 * step(noise(H, W, 160), 0.5, 1.0)[..., None]
    lanew = np.exp(-(((X / W - 0.5) / 0.22) ** 2)) * step(Y, Z(8.6), Z(11)); a = mix(a, a * 1.18 + 0.02, 0.6 * lanew)   # where the balls run it's still bright
    def rings(d, s):   # it was a bar's floor: glasses, bottles
        for _ in range(46):
            x, y, r = rng.uniform(10, W - 10), rng.uniform(0, H), rng.uniform(0.034, 0.05)
            t = rng.uniform(0, 360); d.arc([(x - r * mx) * s, (y - r * mz) * s, (x + r * mx) * s, (y + r * mz) * s], t, t + rng.uniform(170, 360), 255, 2 * s)
    a = mix(a, a * 0.42, 0.55 * drawn(H, W, rings, 0.7))
    burns = drawn(H, W, lambda d, s: [d.line([(x * s, y * s), ((x + dx) * s, (y + 6) * s)], 255, 3 * s) for x, y, dx in zip(rng.uniform(0, W, 40), rng.uniform(0, H, 40), rng.uniform(-14, 14, 40))], 1.0)
    a = mix(a, (0.06, 0.035, 0.02), 0.8 * burns)
    spill = step(noise(H, W, 120), 0.86, 0.9); a = mix(a, a * np.array((0.62, 0.42, 0.42)), 0.6 * spill)
    wear = step(noise(H, W, 14), 0.12, 0.4)
    def arrows(d, s):
        for i in range(-2, 3):
            x, y = W / 2 + i * 0.36 * mx, Z(16.2 + abs(i) * 0.45)
            d.polygon([(p * s, q * s) for p, q in ((x, y - 0.5 * mz), (x - 0.095 * mx, y), (x, y - 0.13 * mz), (x + 0.095 * mx, y))], 255)
        for i in range(-3, 4):
            if i: x, y = W / 2 + i * 0.26 * mx, Z(18.4); d.ellipse([(x - 0.035 * mx) * s, (y - 0.035 * mz) * s, (x + 0.035 * mx) * s, (y + 0.035 * mz) * s], 255)
    a = mix(a, (0.33, 0.05, 0.04), 0.92 * drawn(H, W, arrows, 0.5) * wear)
    spots = drawn(H, W, lambda d, s: [d.ellipse([(W / 2 + (j - i * 0.5) * 0.46 * mx - 0.07 * mx) * s, (Z(8.2 - i * 0.46 * 0.87) - 0.07 * mz) * s, (W / 2 + (j - i * 0.5) * 0.46 * mx + 0.07 * mx) * s, (Z(8.2 - i * 0.46 * 0.87) + 0.07 * mz) * s], 255) for i in range(3) for j in range(i + 1)], 0.5)
    a = mix(a, (0.05, 0.04, 0.04), 0.85 * spots * wear)
    y = Y - Z(20.0); tape = (abs(y + 1.2 * np.sin(X / 60)) < 0.06 * mz) * 1.0; a = mix(a, np.array((1.0, 0.10, 0.06)) * (0.85 + 0.3 * noise(H, W, 9)[..., None]), 0.95 * tape * step(noise(H, W, 10), 0.05, 0.2))
    a = mix(a, (0.16, 0.12, 0.08), 0.6 * step(Y, Z(20.2), H) * noise(H, W, 40)); a = mix(a, a * 0.6, step(20 - np.minimum(X, W - X), 0, 20) * 0.8)
    save("games_lane.jpg", a, 86)

def board():
    W, H = 640, 1083; m = W / 1.3   # the hole's middle: 0.5 m from the top edge
    a = planks(H, W, 6, [(0.62, 0.44, 0.26), (0.50, 0.34, 0.20), (0.44, 0.40, 0.36), (0.70, 0.52, 0.30)], 1, 2.4)
    X, Y = grid(H, W); x = (X - W / 2) / m; y = Y / m - 0.5
    chip = step(0.6 * noise(H, W, 20) + 0.4 * noise(H, W, 5, 0.06, 1.0), 0.2, 0.36); g = 0.8 + 0.3 * noise(H, W, 50)[..., None]
    def P(c, k, al=0.95):
        nonlocal a
        a = mix(a, np.array(c) * g * (0.7 + 0.5 * np.clip(a.mean(2, keepdims=True) * 2.2, 0, 1)), al * np.clip(k, 0, 1) * chip)
    aa = lambda v: step(v, -0.006, 0.006)
    P((0.10, 0.13, 0.26), np.ones((H, W)))   # night blue all over
    for i in range(18):   # a sunburst behind it
        t = np.arctan2(y, x); P((0.17, 0.21, 0.38), ((np.floor((t + np.pi) / (2 * np.pi) * 36) % 2) == 0) * 1.0, 0.12)
    # an open mouth: the hole is the throat, the tongue comes down the board at you
    lip = lambda s: 1 - np.hypot(x / (0.50 * s), (y + 0.0) / (0.36 * s) - 0.12 * np.cos(np.clip(x * 7.0, -3.14, 3.14)) * (y < 0))
    P((0.78, 0.05, 0.09), aa(lip(1.0) * 0.3)); P((0.95, 0.30, 0.32), aa((lip(0.93) * 0.3)) * aa(-(lip(0.86)) * 0.3) * (y < -0.05) * (x < 0.1))
    P((0.12, 0.01, 0.02), aa(lip(0.74) * 0.3))
    for i in range(-3, 4):   # teeth, one of gold
        tx = i * 0.092; ty = -0.262 + 0.05 * (i / 3.0) ** 2 * 1.2
        P((0.96, 0.70, 0.14) if i == 2 else (0.93, 0.90, 0.80), aa(np.minimum(0.040 - abs(x - tx), 0.052 - abs(y - ty))) * aa(lip(0.76) * 0.3))
    end = 1.30; q = step(y, 0.6, end - 0.27); tw = (0.27 + 0.05 * np.cos((y - 0.75) * 3)) * (1 - q) + 0.29 * q; bow = 0.02 * np.sin(y * 4) * (1 - q)
    tong = np.where(y < end - 0.27, tw - abs(x + bow), 0.29 - np.hypot(x, (y - (end - 0.27)) * 1.05)); tong = np.where(y < 0.10, -1, tong)
    P((0.93, 0.36, 0.42), aa(tong)); P((0.98, 0.55, 0.58), aa(tong - 0.05) * aa(0.034 * np.sqrt(np.clip(1 - ((y - 0.68) / 0.36) ** 2, 0, 1)) - 0.004 - abs(x + 0.14)), 0.8)
    P((0.62, 0.13, 0.22), aa(0.012 - abs(x + bow)) * (y > 0.22) * (y < 1.05)); P((0.55, 0.08, 0.14), aa(tong) * aa(0.016 - tong))
    ring = np.hypot(x, y); P((0.97, 0.94, 0.84), aa(0.252 - ring))   # the ring round the hole: what you aim at
    P((0.93, 0.62, 0.10), aa(np.minimum(0.022 - abs(abs(x) - 0.605), 2)) + aa(0.022 - abs(y - 1.655)) + aa(0.022 - abs(y + 0.455)))
    a = mix(a, a * 0.55, 0.5 * step(noise(H, W, 130), 0.55, 1)); a = mix(a, (0.05, 0.03, 0.02), 0.9 * drawn(H, W, lambda d, s: [d.ellipse([(p - 3) * s, (q - 3) * s, (p + 3) * s, (q + 3) * s], 255) for p in (np.arange(6) + 0.5) * W / 6 for q in (24, H - 24, H * 0.62)], 0.5))
    save("games_board.jpg", a, 88)

def tin():
    W, H = 1280, 512; m = W / 4.0
    X, Y = grid(H, W); x = X / m - 2; y = 1.6 - Y / m
    a = flat(H, W, (0.36, 0.37, 0.37)) * (0.7 + 0.45 * noise(H, W, 60, 0.5, 1)[..., None])
    k = step(0.6 * noise(H, W, 14, 0.12, 1.0, 0.8) + 0.4 * noise(H, W, 90), 0.42, 0.62); a = mix(a, mix(flat(H, W, RUST), RUST2, noise(H, W, 10)), 0.93 * k)
    wear = step(0.6 * noise(H, W, 40) + 0.4 * noise(H, W, 6, 0.2, 1), 0.22, 0.42)
    r = np.hypot(x, y - 0.95)
    for R, c in ((0.62, (0.75, 0.70, 0.58)), (0.49, (0.55, 0.07, 0.05)), (0.36, (0.75, 0.70, 0.58)), (0.23, (0.55, 0.07, 0.05)), (0.10, (0.80, 0.60, 0.12))): a = mix(a, np.array(c) * (0.7 + 0.4 * noise(H, W, 50)[..., None]), 0.42 * step(R - r, -0.004, 0.004) * wear)
    for q in (-1, 1):   # a skull on either side
        sk = drawn(H, W, lambda d, s: skull(d, s, (2 + q * 1.35) * m, (1.6 - 0.92) * m, 0.34 * m), 0.7); a = mix(a, (0.72, 0.68, 0.58), 0.36 * sk * wear)
    n = 120; px = np.concatenate([rng.normal(0, 0.55, 60), rng.uniform(-1.95, 1.95, 60)]) ; py = np.concatenate([rng.normal(0.95, 0.3, 60), rng.uniform(0.1, 1.55, 60)]); pr = rng.uniform(0.008, 0.019, n)
    for hx, hy, hr in zip(px, py, pr):
        x0, x1, y0, y1 = [int(np.clip(v, 0, lim)) for v, lim in (((hx + 2 - 0.09) * m, W), ((hx + 2 + 0.09) * m, W), ((1.6 - hy - 0.09) * m, H), ((1.6 - hy + 0.09) * m, H))]
        if x1 - x0 < 3 or y1 - y0 < 3: continue
        S = np.s_[y0:y1, x0:x1]; d = np.hypot(x[S] - hx, y[S] - hy); a[S] = mix(a[S], a[S] * 0.45, 0.6 * step(hr * 4 - d, 0, hr * 2))
        a[S] = mix(a[S], (0.72, 0.72, 0.70), 0.9 * step(hr * 1.75 - d, 0, 0.004) * (0.55 + 0.45 * np.sin(np.arctan2(y[S] - hy, x[S] - hx) * 6 + hx * 40))); a[S] = mix(a[S], (0.01, 0.01, 0.012), step(hr - d, -0.002, 0.003))
    a = mix(a, (0.20, 0.14, 0.09), 0.7 * step(0.22 - y + 0.2 * noise(H, W, 30), 0, 0.3)); save("games_tin.jpg", a, 88)

def things():
    A = np.zeros((1024, 1024, 3))
    def put(x, y, a): A[y:y + a.shape[0], x:x + a.shape[1]] = np.clip(a, 0, 1)
    def ball_dirs(h, w):
        X, Y = grid(h, w); la = (0.5 - Y / h) * np.pi; lo = X / w * 2 * np.pi; return np.cos(la) * np.cos(lo), np.sin(la), np.cos(la) * np.sin(lo)
    # 0,0 512x256: basketball
    h, w = 256, 512; x, y, z = ball_dirs(h, w); a = flat(h, w, (0.86, 0.33, 0.07)) * (0.8 + 0.3 * noise(h, w, 60)[..., None]) * (0.86 + 0.22 * noise(h, w, 2.0)[..., None])
    a = mix(a, (0.45, 0.17, 0.06), 0.55 * step(noise(h, w, 40), 0.7, 1))
    curve = np.minimum(abs(y), abs(x)); arc = abs(np.hypot(y, abs(z) - 1.25) - 0.84); a = mix(a, (0.035, 0.025, 0.025), step(0.045 - np.minimum(curve, arc), -0.012, 0.004)); put(0, 0, a)
    # 512,0 512x256: bowling ball, oxblood and night blue swirled, gold in it
    x, y, z = ball_dirs(h, w); f = noise(h, w, 260, 1, 1.0, 2.2); q = 0.5 + 0.5 * np.sin(16 * f + 5 * y + 3 * x); a = mix(flat(h, w, (0.03, 0.09, 0.30)), (0.40, 0.03, 0.22), step(q, 0.3, 0.7)); a = mix(a, (0.75, 0.45, 0.85), 0.8 * np.exp(-((q - 0.5) / 0.09) ** 2))
    hx = lambda X0, Y0, Z0: step(0.115 - np.sqrt((x - X0) ** 2 + (y - Y0) ** 2 + (z - Z0) ** 2), 0, 0.02)
    for v in ((0.10, 0.62, 0.78), (-0.16, 0.62, 0.77), (-0.03, 0.36, 0.93)):
        v = np.array(v) / np.linalg.norm(v); a = mix(a, (0.01, 0.01, 0.012), hx(*v))
    put(512, 0, a)
    # 0,256 256x256: a pin from its foot (bottom) to its head; two red rings round the neck
    h, w = 256, 256; X, Y = grid(h, w); v = 1 - Y / h; a = flat(h, w, (0.93, 0.90, 0.82)) * (0.88 + 0.14 * noise(h, w, 50)[..., None]); a = mix(a, (0.72, 0.05, 0.05), step(0.016 - abs(v - 0.655), 0, 0.006) + step(0.016 - abs(v - 0.725), 0, 0.006))
    a = mix(a, (0.20, 0.17, 0.15), 0.75 * step(noise(h, w, 7, 0.5, 1.6), 0.93, 0.97) * (v < 0.55)); a = mix(a, (0.45, 0.36, 0.25), 0.8 * step(0.06 - v, 0, 0.05)); a = mix(a, (0.55, 0.36, 0.18), step(noise(h, w, 16), 0.965, 0.975)); put(0, 256, a)
    # 256,256.. 3 x 256x128: beer cans of brands nobody has heard of; 256x128 at 256,384: two bottle labels
    def can(c1, c2, f):
        h, w = 128, 256; X, Y = grid(h, w); v = Y / h; a = flat(h, w, c1) * (0.85 + 0.25 * noise(h, w, 30)[..., None]); a = mix(a, c2, drawn(h, w, f, 0.5)); a = mix(a, (0.70, 0.70, 0.70), step(0.07 - np.minimum(v, 1 - v), 0, 0.01)); a = mix(a, RUST, 0.8 * step(noise(h, w, 12), 0.9, 0.95)); return mix(a, a * 0.5, 0.6 * step(noise(h, w, 9, 1.8, 0.5), 0.85, 1))
    def star(d, s, x, y, r): d.polygon([((x + np.sin(i * np.pi / 5) * r * (1 if i % 2 == 0 else 0.42)) * s, (y - np.cos(i * np.pi / 5) * r * (1 if i % 2 == 0 else 0.42)) * s) for i in range(10)], 255)
    put(256, 256, can((0.78, 0.09, 0.05), (0.95, 0.90, 0.75), lambda d, s: [star(d, s, x, 62, 34) for x in (64, 192)] + [d.rectangle([0, 104 * s, 256 * s, 110 * s], 255)]))
    put(512, 256, can((0.90, 0.68, 0.16), (0.10, 0.10, 0.12), lambda d, s: [skull(d, s, x, 60, 32) for x in (64, 192)] + [d.rectangle([0, 12 * s, 256 * s, 16 * s], 255)]))
    put(768, 256, can((0.80, 0.82, 0.84), (0.05, 0.25, 0.55), lambda d, s: [d.polygon([((x + p) * s, q * s) for p, q in ((8, 18), (-26, 70), (-2, 70), (-12, 110), (28, 52), (2, 52), (22, 18))], 255) for x in (64, 192)]))
    h, w = 128, 256; X, Y = grid(h, w)
    for i, (glass, lab) in enumerate((((0.50, 0.22, 0.05), (0.92, 0.86, 0.64)), ((0.10, 0.42, 0.16), (0.90, 0.84, 0.66)))):
        a = flat(h, w, glass) * (0.8 + 0.4 * noise(h, w, 40)[..., None]); v = 1 - Y / h; l = step(0.19 - abs(v - 0.32), 0, 0.01); a = mix(a, lab, l); a = mix(a, (0.12, 0.05, 0.03), l * drawn(h, w, lambda d, s: [skull(d, s, x, 86, 16) for x in (64, 192)], 0.4)); put(256 + 256 * i, 384, a)
    put(768, 384, can((0.12, 0.36, 0.22), (0.93, 0.86, 0.62), lambda d, s: [d.ellipse([(x - 30) * s, 32 * s, (x + 30) * s, 92 * s], 255) for x in (64, 192)]))
    # 0,512 / 256,512 256x256: sacking, dyed red and dyed blue, a stamp on it
    h, w = 256, 256; X, Y = grid(h, w)
    for i, (c, ink) in enumerate((((0.66, 0.13, 0.08), (0.93, 0.85, 0.66)), ((0.10, 0.27, 0.50), (0.93, 0.85, 0.66)))):
        th = 0.5 + 0.25 * np.sin(X * np.pi / 2.5) * (0.6 + 0.8 * noise(h, w, 9, 1, 0.1)) + 0.25 * np.sin(Y * np.pi / 2.5) * (0.6 + 0.8 * noise(h, w, 9, 0.1, 1)); a = flat(h, w, c) * (0.62 + 0.6 * th[..., None]) * (0.75 + 0.4 * noise(h, w, 50)[..., None]); a = mix(a, (0.55, 0.42, 0.26), 0.35 * step(noise(h, w, 45), 0.6, 1))
        a = mix(a, ink, 0.8 * drawn(h, w, (lambda d, s: skull(d, s, 128, 122, 52)) if i == 0 else (lambda d, s: star(d, s, 128, 128, 58)), 0.7) * step(th + noise(h, w, 14), 0.5, 0.9))
        e = np.minimum(np.minimum(X, w - X), np.minimum(Y, h - Y)); a = mix(a, ink, 0.85 * step(2.2 - abs(e - 15), 0, 1.4) * (np.sin((X + Y) * 0.42) > -0.1)); put(256 * i, 512, a)
    # 512,512 512x256: the booth's back behind the pins (oxblood leather, worn)
    h, w = 256, 512; a = flat(h, w, (0.30, 0.035, 0.035)) * (0.75 + 0.4 * noise(h, w, 90)[..., None]) * (0.9 + 0.16 * noise(h, w, 3)[..., None]); a = mix(a, (0.36, 0.20, 0.13), 0.55 * step(noise(h, w, 9, 1.4, 0.6), 0.9, 0.97)); put(512, 512, a)
    # 0,768 416x256: the backboard: painted ply, a square to aim at, 1.8 x 1.1 m
    h, w = 256, 416; X, Y = grid(h, w); x = X / w * 1.8 - 0.9; y = 1.1 - Y / h * 1.1; a = flat(h, w, (0.86, 0.83, 0.74)) * (0.86 + 0.2 * noise(h, w, 60)[..., None]) * (0.93 + 0.1 * noise(h, w, 6, 0.06, 1.0)[..., None])
    ch = step(0.6 * noise(h, w, 22) + 0.4 * noise(h, w, 5, 0.1, 1), 0.86, 0.9); a = mix(a, (0.42, 0.29, 0.17), 0.9 * ch)
    sq = abs(np.maximum(abs(x) / 0.30, abs(y - 0.40) / 0.225) - 0.93); a = mix(a, (0.82, 0.13, 0.05), 0.95 * step(0.085 - sq, 0, 0.02) * (1 - ch) * step(noise(h, w, 9), 0.05, 0.2))
    a = mix(a, (0.82, 0.13, 0.05), 0.9 * step(0.03 - np.minimum(0.9 - abs(x), 0.55 - abs(y - 0.55)) + 0.02, 0, 0.012) * (1 - ch))
    a = mix(a, RUST, 0.55 * step(noise(h, w, 13, 0.1, 1.0), 0.86, 0.97) * step(Y / h, 0.1, 0.5)); a = mix(a, a * 0.6, 0.8 * step(noise(h, w, 28), 0.88, 0.95))
    sk = drawn(h, w, lambda d, s: skull(d, s, 352, 62, 24), 0.4); a = mix(a, (0.10, 0.10, 0.13), 0.8 * sk); put(0, 768, a)
    # 416,768 256x128: slate; 416,896 256x128: the lane's lit box (dark glass)
    h, w = 128, 256; a = flat(h, w, (0.055, 0.075, 0.07)) * (0.8 + 0.5 * noise(h, w, 30)[..., None]); a = mix(a, (0.30, 0.32, 0.31), 0.22 * step(noise(h, w, 40, 0.3, 1.0), 0.6, 1)); put(416, 768, a)
    a = flat(h, w, (0.035, 0.012, 0.02)) * (0.9 + 0.2 * noise(h, w, 30)[..., None]); put(416, 896, a)
    # 672,768 352x176: what hangs over the pins: a pin with devil's horns between flames
    h, w = 176, 352; X, Y = grid(h, w); a = mix(flat(h, w, (0.16, 0.03, 0.10)), (0.75, 0.16, 0.05), step(Y / h, 0.2, 1.1))
    def flame(k): return lambda d, s: d.polygon([(0, h * s)] + [(i * w / 22 * s, (h - (k * (0.55 + 0.45 * np.sin(i * 2.4 + k)) if i % 2 else k * 0.35)) * s) for i in range(23)] + [(w * s, h * s)], 255)
    for k, c in ((120, (0.86, 0.20, 0.04)), (80, (0.98, 0.52, 0.06)), (44, (1.0, 0.86, 0.35))): a = mix(a, c, drawn(h, w, flame(k), 0.9))
    def pin(d, s, cx, cy, r):
        E = lambda x, y, rx, ry: d.ellipse([(cx + (x - rx) * r) * s, (cy + (y - ry) * r) * s, (cx + (x + rx) * r) * s, (cy + (y + ry) * r) * s], 255)
        E(0, 0.42, 0.42, 0.62); E(0, -0.62, 0.24, 0.27); d.polygon([((cx + p * r) * s, (cy + q * r) * s) for p, q in ((-0.17, -0.5), (0.17, -0.5), (0.33, 0.1), (-0.33, 0.1))], 255)
    for cx, r in ((176, 78), (88, 54), (264, 54)):
        cy = h - r * 1.02; a = mix(a, (0.03, 0.01, 0.02), drawn(h, w, lambda d, s: pin(d, s, cx, cy, r * 1.1), 0.5)); a = mix(a, (0.97, 0.94, 0.85), drawn(h, w, lambda d, s: pin(d, s, cx, cy, r), 0.5))
        a = mix(a, (0.80, 0.05, 0.05), drawn(h, w, lambda d, s: [d.rectangle([(cx - 0.21 * r) * s, (cy + q * r) * s, (cx + 0.21 * r) * s, (cy + (q + 0.07) * r) * s], 255) for q in (-0.34, -0.2)], 0.4))
        a = mix(a, (0.80, 0.05, 0.05), drawn(h, w, lambda d, s: [d.polygon([((cx + e * p * r) * s, (cy + q * r) * s) for p, q in ((0.08, -0.84), (0.20, -0.76), (0.34, -1.06))], 255) for e in (-1, 1)], 0.4)); a = mix(a, (0.05, 0.02, 0.02), drawn(h, w, lambda d, s: [d.line([((cx + e * 0.15 * r) * s, (cy - 0.72 * r) * s), ((cx + e * 0.04 * r) * s, (cy - 0.64 * r) * s)], 255, max(2, int(0.05 * r * s))) for e in (-1, 1)], 0.4))
    put(672, 768, a)
    # 672,944 32x32...: plain colours: rope, black, lamp enamel, brass
    for i, c in enumerate(((0.86, 0.80, 0.66), (0.02, 0.018, 0.018), (0.10, 0.20, 0.16), (0.80, 0.52, 0.18), (0.88, 0.30, 0.05), (0.95, 0.93, 0.86))): put(672 + 48 * i, 952, flat(48, 48, c) * (0.85 + 0.25 * noise(48, 48, 8)[..., None]))
    save("games_things.png", A)

def line():
    H, W = 64, 1024; Y = grid(H, W)[1] / H; e = step(np.minimum(Y, 1 - Y) + 0.05 * (noise(H, W, 14) - 0.5), 0.04, 0.12)
    save("games_line.png", np.dstack([flat(H, W, (0.88, 0.82, 0.62)) * (0.8 + 0.3 * noise(H, W, 40)[..., None]), 0.95 * e * step(0.6 * noise(H, W, 26) + 0.4 * noise(H, W, 5), 0.27, 0.48)]))

if __name__ == "__main__":
  for n in sys.argv[1:] or ("court", "lane", "board", "tin", "things", "line"): globals()[n]()
