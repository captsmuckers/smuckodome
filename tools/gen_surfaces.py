#!/usr/bin/env python3
"""Makes the tileable surface detail textures in textures/surfaces/ (our own art, CC0).

They are soft greyscale "detail" maps (about 0.75..1.0) that Build.mat multiplies with the level's palette
colour, so one grass texture serves every green and one plank texture every brown. Painted-toy look on
purpose: big soft shapes, no photo grit, so they sit next to Kenney's flat-shaded models.
    python3 tools/gen_surfaces.py      (then: godot --headless --path . --import)
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N = 256
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "textures", "surfaces")
rng = np.random.default_rng(7)


def noise(scale, aniso=(1.0, 1.0), power=2.0):
    """Periodic smooth noise in -1..1. scale ~ feature size in px; aniso stretches (x, y)."""
    fx = np.fft.fftfreq(N)[None, :] * aniso[0]
    fy = np.fft.fftfreq(N)[:, None] * aniso[1]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = np.exp(-(f * scale) ** 2 * 0.5) / (f ** (power * 0.25) + 1e-3)
    amp[0, 0] = 0.0
    ph = rng.normal(size=(N, N)) + 1j * rng.normal(size=(N, N))
    out = np.real(np.fft.ifft2(np.fft.fft2(ph.real) * amp))
    out -= out.mean()
    return out / (np.abs(out).max() + 1e-9)


def save(name, a):
    a = np.clip(a, 0.0, 1.0)
    Image.fromarray((a * 255).astype(np.uint8), "L").convert("RGB").save(os.path.join(OUT, name + ".png"))
    print(name, "mean %.2f min %.2f" % (a.mean(), a.min()))


def wrap_draw(draw_fn):
    """Draw on a 3x3 canvas and fold it back so strokes wrap around the tile edges."""
    big = Image.new("F", (N * 3, N * 3), 0.0)
    draw_fn(ImageDraw.Draw(big), big)
    b = np.array(big)
    out = np.zeros((N, N), np.float32)
    for i in range(3):
        for j in range(3):
            out += b[i * N:(i + 1) * N, j * N:(j + 1) * N]
    return out


def blur(a, r):
    """Periodic gaussian blur (radius r px)."""
    fx = np.fft.fftfreq(N)[None, :]
    fy = np.fft.fftfreq(N)[:, None]
    g = np.exp(-2 * (np.pi * r) ** 2 * (fx * fx + fy * fy))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def grass():
    base = 0.9 + noise(24) * 0.035

    def strokes(d, _):
        for _ in range(2600):
            x, y = rng.uniform(N, 2 * N, 2)
            ln = rng.uniform(5, 11)
            ang = rng.uniform(-0.5, 0.5) - np.pi / 2
            v = rng.choice([-1.0, 1.0]) * rng.uniform(0.4, 1.0)
            d.line([(x, y), (x + np.cos(ang) * ln * 0.4, y + np.sin(ang) * ln)], fill=v, width=2)
    s = wrap_draw(strokes)
    save("grass", base + blur(s, 0.7) * 0.06)


def planks():
    a = np.zeros((N, N))
    board = 32
    grain = noise(3, aniso=(0.06, 1.0))
    for r in range(N // board):
        y0 = r * board
        tone = rng.uniform(-0.05, 0.05)
        joints = [rng.integers(0, N)] + ([rng.integers(0, N)] if rng.random() < 0.5 else [])
        a[y0:y0 + board, :] = 0.9 + tone + grain[y0:y0 + board, :] * 0.045
        for j in joints:
            for k in range(-1, 2):
                a[y0 + 2:y0 + board - 1, (j + k) % N] -= 0.12 * (1 - abs(k) * 0.5)
        a[y0, :] = 0.62
        a[(y0 + 1) % N, :] = 0.76
        a[(y0 + board - 1) % N, :] -= 0.04
    save("planks", blur(a, 0.6) + noise(50) * 0.03)


def grain():
    save("grain", 0.9 + noise(3, aniso=(0.05, 1.0)) * 0.05 + noise(40) * 0.03)


def asphalt():
    a = 0.86 + noise(1.2) * 0.07 + noise(40) * 0.05
    for _ in range(900):
        x, y = rng.integers(0, N, 2)
        a[y, x] = min(1.0, a[y, x] + rng.uniform(0.06, 0.14))
    save("asphalt", blur(a, 0.5))


def concrete():
    a = 0.9 + noise(45) * 0.05 + noise(2) * 0.025
    for k in (0, N // 2):
        a[k, :] -= 0.18
        a[(k + 1) % N, :] -= 0.07
        a[:, k] -= 0.18
        a[:, (k + 1) % N] -= 0.07
    save("concrete", blur(a, 0.7))


def brick():
    a = np.full((N, N), 1.0)
    rows, bw, m = 8, 64, 4
    bh = N // rows
    for r in range(rows):
        off = (bw // 2) * (r % 2)
        for c in range(N // bw + 1):
            x0 = c * bw + off
            tone = 0.82 + rng.uniform(-0.06, 0.05)
            for x in range(x0 + m // 2, x0 + bw - m // 2):
                a[r * bh + m // 2:(r + 1) * bh - m // 2, x % N] = tone
    a = blur(a, 1.0) + noise(6) * 0.025
    save("brick", a)


def siding():
    a = np.zeros((N, N))
    lap = 32
    for r in range(N // lap):
        t = np.linspace(0, 1, lap)[:, None]
        a[r * lap:(r + 1) * lap, :] = 0.8 + 0.16 * np.sqrt(t)
        a[r * lap, :] = 0.66
    save("siding", blur(a, 0.6) + noise(30) * 0.02 + noise(2, aniso=(0.1, 1.0)) * 0.015)


def paint():
    save("paint", 0.93 + noise(70) * 0.04 + noise(6) * 0.015)


def tiles():
    a = 0.92 + noise(40) * 0.03
    t = 32
    for k in range(0, N, t):
        a[k, :] = 1.0
        a[(k + 1) % N, :] = 0.98
        a[:, k] = 1.0
        a[:, (k + 1) % N] = 0.98
    save("tiles", blur(a, 0.6))


def dirt():
    a = 0.88 + noise(35) * 0.07 + noise(4) * 0.04
    for _ in range(500):
        x, y = rng.integers(0, N, 2)
        a[y, x] -= rng.uniform(0.08, 0.16)
    save("dirt", blur(a, 0.8))


def leaves():
    """Hedges: overlapping soft leaf clumps, lit from the top."""
    a = np.full((N, N), 0.8)
    yy, xx = np.mgrid[0:N, 0:N]
    for _ in range(170):
        cx, cy = rng.uniform(0, N, 2)
        r = rng.uniform(10, 20)
        dx = (xx - cx + N / 2) % N - N / 2
        dy = (yy - cy + N / 2) % N - N / 2
        d = np.sqrt(dx * dx + dy * dy) / r
        shade = 0.84 + 0.16 * np.clip(-dy / r, -1, 1) * 0.5 + 0.08
        a = np.where(d < 1.0, shade - d * d * 0.1, a)
    save("leaves", blur(a, 1.0) + noise(3) * 0.03)


def ripples():
    """Water: a soft cell pattern the water shader scrolls twice over itself."""
    save("ripples", 0.5 + noise(28) * 0.5)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for f in (grass, planks, grain, asphalt, concrete, brick, siding, paint, tiles, dirt, leaves, ripples):
        f()
