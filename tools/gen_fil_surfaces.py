#!/usr/bin/env python3
"""Makes the Floor Is Lava room surfaces in models/surfaces/fil_*.png (our own art, CC0).

Unlike gen_surfaces.py's grey detail maps these are full-colour tiles (each room has its own floor and walls:
the garage's oil-stained concrete, the kitchen's checkerboard and subway tiles, the kids' room carpet and
wallpaper, ...). Colours go through the house grade (Build.grade in scripts/build.gd) so they sit with the
rest of the game; games/floor_is_lava/decor.gd maps them in metres (SURF there).
    python3 tools/gen_fil_surfaces.py      (then: godot --headless --path . --import)
"""
import colorsys
import os
import numpy as np
from PIL import Image

N = 256
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "models", "surfaces")
rng = np.random.default_rng(11)


def grade(rgb):
    h, s, v = colorsys.rgb_to_hsv(*rgb)
    s = min(s * 0.85, 0.72)
    v = 0.04 + v * 0.88
    if 0.17 < h < 0.52:
        h = h + (0.3 - h) * 0.3
        s = min(s, 0.55)
    r, g, b = colorsys.hsv_to_rgb(h, s, v)
    return np.array([min(r * 1.03, 1.0), g, b * 0.94])


def noise(scale, aniso=(1.0, 1.0), power=2.0, n=N):
    fx = np.fft.fftfreq(n)[None, :] * aniso[0]
    fy = np.fft.fftfreq(n)[:, None] * aniso[1]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = np.exp(-(f * scale) ** 2 * 0.5) / (f ** (power * 0.25) + 1e-3)
    amp[0, 0] = 0.0
    ph = rng.normal(size=(n, n))
    out = np.real(np.fft.ifft2(np.fft.fft2(ph) * amp))
    out -= out.mean()
    return out / (np.abs(out).max() + 1e-9)


def blur(a, r, n=N):
    fx = np.fft.fftfreq(n)[None, :]
    fy = np.fft.fftfreq(n)[:, None]
    g = np.exp(-2 * (np.pi * r) ** 2 * (fx * fx + fy * fy))
    if a.ndim == 3:
        return np.stack([np.real(np.fft.ifft2(np.fft.fft2(a[..., i]) * g)) for i in range(a.shape[2])], -1)
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def col(c):
    return grade(np.array(c, dtype=float))


def paint(shade, c):
    """shade (N,N) ~0..1.2 times colour c -> RGB."""
    return shade[..., None] * col(c)[None, None, :]


def save(name, rgb):
    rgb = np.clip(rgb, 0.0, 1.0)
    Image.fromarray((rgb * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "fil_" + name + ".png"))
    print("fil_" + name, "mean", np.round(rgb.reshape(-1, 3).mean(0), 2))


def grid_lines(a, step, val, width=1):
    for k in range(0, N, step):
        for w in range(width):
            a[(k + w) % N, :] = val
            a[:, (k + w) % N] = val
    return a


# --- garage: poured concrete in 2 m slabs with oil stains and tyre scuffs (texture = 4 m)
def concrete_oil():
    sh = 0.92 + noise(45) * 0.05 + noise(2) * 0.03
    for k in (0, N // 2):
        sh[k, :] -= 0.25
        sh[(k + 1) % N, :] -= 0.08
        sh[:, k] -= 0.25
        sh[:, (k + 1) % N] -= 0.08
    rgb = paint(blur(sh, 0.6), (0.6, 0.6, 0.62))
    yy, xx = np.mgrid[0:N, 0:N]
    for _ in range(7):
        cx, cy = rng.uniform(0, N, 2)
        r = rng.uniform(8, 26)
        dx = (xx - cx + N / 2) % N - N / 2
        dy = (yy - cy + N / 2) % N - N / 2
        d = np.sqrt(dx * dx * rng.uniform(0.6, 1.4) + dy * dy) / r
        d = d + noise(4)[yy, xx] * 0.25
        m = np.clip(1.2 - d, 0, 1) ** 1.5 * rng.uniform(0.35, 0.6)
        rgb = rgb * (1 - m[..., None]) + col((0.12, 0.11, 0.1))[None, None, :] * m[..., None]
    save("concrete_oil", rgb)


# --- kitchen: black and white checkerboard (texture = 2 m: 4 x 4 tiles of 0.5 m)
def checker():
    t = N // 4
    yy, xx = np.mgrid[0:N, 0:N]
    c = ((yy // t + xx // t) % 2).astype(float)
    sh = 0.95 + noise(30) * 0.03
    w = col((0.92, 0.91, 0.86))
    b = col((0.16, 0.17, 0.2))
    rgb = (c[..., None] * w + (1 - c[..., None]) * b) * sh[..., None]
    g = np.zeros((N, N))
    grid_lines(g, t, 1.0, 2)
    rgb = rgb * (1 - g[..., None] * 0.5) + col((0.55, 0.55, 0.55)) * g[..., None] * 0.5
    save("checker", blur(rgb, 0.5))


# --- kitchen / laundry walls: white subway tiles, offset rows (texture = 1.2 m: 4 x 8 bricks of 0.3 x 0.15 m)
def subway(name, c, grout):
    rows, bw = 8, N // 4
    bh = N // rows
    sh = np.ones((N, N))
    g = np.zeros((N, N))
    for r in range(rows):
        off = (bw // 2) * (r % 2)
        g[r * bh:r * bh + 2, :] = 1
        for cc in range(5):
            x = (cc * bw + off) % N
            g[r * bh:(r + 1) * bh, x:x + 2] = 1
        t = np.linspace(0, 1, bh)[:, None]
        sh[r * bh:(r + 1) * bh, :] = 1.0 + 0.05 * (1 - t) - 0.03 * t
    sh += noise(40) * 0.02
    rgb = paint(sh, c)
    rgb = rgb * (1 - g[..., None]) + col(grout)[None, None, :] * g[..., None]
    save(name, blur(rgb, 0.5))


# --- kids' room: soft carpet (texture = 2 m)
def carpet(name, c):
    sh = 0.95 + noise(1.0) * 0.05 + noise(20) * 0.04
    save(name, paint(sh, c))


# --- kids' room wallpaper: pastel stripes with little stars (texture = 1.6 m)
def wallpaper_kids():
    xx = np.mgrid[0:N, 0:N][1]
    stripe = ((xx // (N // 8)) % 2).astype(float)
    a = col((0.62, 0.82, 0.98))
    b = col((0.98, 0.95, 0.75))
    rgb = stripe[..., None] * a + (1 - stripe[..., None]) * b
    yy, xx = np.mgrid[0:N, 0:N]
    stars = [(0.98, 0.72, 0.25), (0.95, 0.45, 0.45), (0.55, 0.78, 0.45), (0.65, 0.5, 0.9)]
    for i in range(10):
        cx, cy = (i % 4) * N / 4 + N / 8 + rng.uniform(-6, 6), (i // 4) * N / 3 + rng.uniform(10, 40)
        r = rng.uniform(7, 11)
        dx = (xx - cx + N / 2) % N - N / 2
        dy = (yy - cy + N / 2) % N - N / 2
        ang = np.arctan2(dy, dx)
        rr = np.sqrt(dx * dx + dy * dy)
        edge = r * (0.55 + 0.45 * np.cos(5 * ang) ** 2)
        m = np.clip((edge - rr) / 1.5, 0, 1)
        rgb = rgb * (1 - m[..., None]) + col(stars[i % 4])[None, None, :] * m[..., None]
    rgb *= (0.97 + noise(40) * 0.02)[..., None]
    save("wallpaper_kids", blur(rgb, 0.5))


# --- laundry floor: small blue and white diamond tiles (texture = 1.2 m)
def lino():
    yy, xx = np.mgrid[0:N, 0:N]
    t = N // 6
    u = ((xx + yy) // t) % 2
    v = ((xx - yy) // t) % 2
    c = ((u + v) % 2).astype(float)
    rgb = c[..., None] * col((0.92, 0.94, 0.95)) + (1 - c[..., None]) * col((0.45, 0.68, 0.82))
    rgb *= (0.96 + noise(40) * 0.03)[..., None]
    save("lino", blur(rgb, 0.6))


# --- wood floors: boards with joints (texture = 2 m); light (living) and dark (library), rough (attic)
def boards(name, c, board=32, rough=0.0):
    sh = np.zeros((N, N))
    gr = noise(3, aniso=(0.06, 1.0))
    for r in range(N // board):
        y0 = r * board
        tone = rng.uniform(-0.07, 0.07)
        sh[y0:y0 + board, :] = 0.92 + tone + gr[y0:y0 + board, :] * (0.05 + rough)
        for j in [rng.integers(0, N), rng.integers(0, N)]:
            sh[y0 + 1:y0 + board, j % N] -= 0.25
            sh[y0 + 1:y0 + board, (j + 1) % N] -= 0.1
        sh[y0, :] = 0.55
        sh[(y0 + 1) % N, :] = 0.75
    if rough:
        for _ in range(60):
            x, y = rng.integers(0, N, 2)
            sh[y % N, x % N] -= 0.3
    save(name, paint(blur(sh, 0.5) + noise(50) * 0.03, c))


# --- living room parquet: herringbone-ish blocks (texture = 1.6 m)
def parquet():
    sh = np.zeros((N, N))
    t = N // 8
    yy, xx = np.mgrid[0:N, 0:N]
    blk = (xx // (t * 2) + yy // (t * 2)) % 2
    gx = noise(3, aniso=(0.06, 1.0))
    gy = noise(3, aniso=(1.0, 0.06))
    sh = np.where(blk == 0, 0.9 + gx * 0.06, 0.88 + gy * 0.06)
    tone = rng.uniform(-0.06, 0.06, size=(16, 16))
    sh += np.where(blk == 0, tone[yy // t % 16, xx // (t * 2) % 16], tone[yy // (t * 2) % 16, xx // t % 16])
    lines = np.zeros((N, N))
    lines[(yy % (t * 2) == 0) | (xx % (t * 2) == 0)] = 1
    lines[(blk == 0) & (yy % t == 0)] = 1
    lines[(blk == 1) & (xx % t == 0)] = 1
    sh -= lines * 0.25
    save("parquet", paint(blur(sh, 0.5), (0.72, 0.5, 0.3)))


# --- living room wallpaper: deep red with a soft vertical damask stripe (texture = 1.6 m)
def damask():
    yy, xx = np.mgrid[0:N, 0:N]
    base = col((0.62, 0.22, 0.26))
    light = col((0.75, 0.38, 0.38))
    m = np.zeros((N, N))
    for cx in (N / 4, 3 * N / 4):
        for cy in (N / 4, 3 * N / 4):
            oy = 0 if cx < N / 2 else N / 4
            dx = (xx - cx + N / 2) % N - N / 2
            dy = (yy - cy - oy + N / 2) % N - N / 2
            rr = np.sqrt((dx / 18) ** 2 + (dy / 30) ** 2)
            ang = np.arctan2(dy, dx)
            m = np.maximum(m, np.clip((1.0 + 0.25 * np.cos(4 * ang) - rr) * 4, 0, 1))
    m = blur(m, 1.2)
    rgb = base[None, None, :] * (1 - m[..., None] * 0.6) + light[None, None, :] * (m[..., None] * 0.6)
    rgb *= (0.97 + noise(50) * 0.03)[..., None]
    save("damask", rgb)


# --- library walls: dark wood panelling (texture = 1.2 m: 2 x 2 raised panels)
def panelling(name, c):
    sh = 0.86 + noise(3, aniso=(1.0, 0.05)) * 0.05
    p = N // 2
    yy, xx = np.mgrid[0:N, 0:N]
    lx = xx % p
    ly = yy % p
    inner = (lx > 14) & (lx < p - 14) & (ly > 14) & (ly < p - 14)
    rim = (lx > 10) & (lx < p - 10) & (ly > 10) & (ly < p - 10) & ~inner
    sh = np.where(inner, sh + 0.08, sh)
    sh = np.where(rim & ((lx < 15) | (ly < 15)), sh - 0.2, sh)
    sh = np.where(rim & ((lx > p - 15) | (ly > p - 15)), sh + 0.15, sh)
    sh[ly < 2] -= 0.25
    sh[lx < 2] -= 0.25
    save(name, paint(blur(sh, 0.6), c))


# --- painted plaster (texture = 3 m), and the garage's painted cinder block (texture = 1.6 m)
def plaster(name, c):
    save(name, paint(0.95 + noise(70) * 0.04 + noise(6) * 0.015, c))


def cinder():
    sh = np.full((N, N), 1.0)
    rows, bw, m = 8, 64, 4
    bh = N // rows
    for r in range(rows):
        off = (bw // 2) * (r % 2)
        for cc in range(N // bw + 1):
            x0 = cc * bw + off
            tone = 0.9 + rng.uniform(-0.04, 0.03)
            for x in range(x0 + m // 2, x0 + bw - m // 2):
                sh[r * bh + m // 2:(r + 1) * bh - m // 2, x % N] = tone
    sh = np.where(sh > 0.99, 0.72, sh)
    sh = blur(sh, 0.8) + noise(3) * 0.03
    save("cinder", paint(sh, (0.62, 0.64, 0.66)))


if __name__ == "__main__":
    concrete_oil()
    checker()
    subway("subway", (0.95, 0.95, 0.93), (0.7, 0.7, 0.68))
    subway("subway_blue", (0.6, 0.8, 0.9), (0.85, 0.88, 0.9))
    carpet("carpet_kids", (0.45, 0.62, 0.9))
    wallpaper_kids()
    lino()
    boards("boards_light", (0.78, 0.6, 0.4))
    boards("boards_dark", (0.42, 0.27, 0.16))
    boards("boards_attic", (0.6, 0.46, 0.32), board=42, rough=0.06)
    parquet()
    damask()
    panelling("panel_dark", (0.42, 0.27, 0.16))
    panelling("panel_light", (0.85, 0.82, 0.74))
    plaster("plaster_cream", (0.96, 0.92, 0.8))
    plaster("plaster_mint", (0.75, 0.9, 0.86))
    plaster("plaster_green", (0.3, 0.46, 0.4))
    cinder()
