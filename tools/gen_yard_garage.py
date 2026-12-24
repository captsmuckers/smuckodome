#!/usr/bin/env python3
"""The yard's garage, vehicles and track: our own textures (CC0), Resources/Yard/garage_*.png.
  garage_paint  4 x 4 finishes (YardKit.Finish, first row at the TOP of the picture): colour
  garage_gloss  the same places: red = metal, alpha = smooth
  garage_tin, garage_zinc   the walls' and the roof's sheets, four side by side; tile upwards
  garage_asphalt  worn asphalt, tiles
  garage_marks  see-through marks for the track, 4 rows (YardMarks.Row): tyre marks, worn paint, cracks, loose gravel; tile sideways
Needs numpy and ImageMagick (magick).   python3 tools/gen_yard_garage.py"""
import os, subprocess
import numpy as np
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "port", "unity", "Assets", "SmuckoDome", "Resources", "Yard")
rng = np.random.default_rng(11)

def noise(h, w, size, ax=1.0, ay=1.0, rough=1.0):
    """Tiling noise, 0..1 (evenly spread), features about `size` px; ax, ay stretch it."""
    fx = np.fft.fftfreq(w)[None, :] * ax; fy = np.fft.fftfreq(h)[:, None] * ay
    f = np.hypot(fx, fy) * size
    a = 1.0 / (1.0 + f ** 2) ** rough
    a[0, 0] = 0
    z = np.real(np.fft.ifft2(np.fft.fft2(rng.normal(size=(h, w))) * a))
    r = z.ravel().argsort().argsort().reshape(h, w)
    return r / (h * w - 1.0)

def step(x, a, b): 
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, k): return a + (np.asarray(b) - a) * (k[..., None] if np.ndim(k) else k)
def flat(h, w, c): return np.ones((h, w, 1)) * np.array(c, float)
def save(name, a):
    a = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, n = a.shape
    subprocess.run(["magick", "-size", "%dx%d" % (w, h), "-depth", "8", {3: "rgb:-", 4: "rgba:-"}[n], "-strip", "PNG%d:%s" % (n * 8, os.path.join(OUT, name + ".png"))], input=a.tobytes(), check=True)
    print(name, w, h)

N = 256
RUST = (0.33, 0.13, 0.05); RUST2 = (0.52, 0.25, 0.09); BARE = (0.45, 0.44, 0.43)

def paint(c, chips=0.12, grime=0.35, smooth=0.55):
    """Old enamel: faded in patches, chipped to a dark edge and rust, dirt in the low places."""
    a = flat(N, N, c)
    a *= 0.86 + 0.26 * noise(N, N, 60)[..., None]
    a = mix(a, np.mean(a) * 0.75 + a * 0.35, 0.25 * noise(N, N, 90))
    d = noise(N, N, 34, rough=0.9)
    k = step(d, 1 - chips - 0.03, 1 - chips)
    edge = step(d, 1 - chips - 0.07, 1 - chips - 0.02) * (1 - k)
    r = mix(flat(N, N, RUST), RUST2, noise(N, N, 9))
    a = mix(a, a * 0.55, edge * 0.8); a = mix(a, r, k)
    g = step(noise(N, N, 70), 0.55, 1.0) * grime
    a = mix(a, (0.10, 0.08, 0.06), g)
    s = noise(N, N, 3, 0.05, 1.0); a = mix(a, a * 1.25, 0.5 * step(s, 0.93, 0.99) * (1 - k))
    return a, k * 0.2, np.clip(smooth * (1 - k * 0.75) - g * 0.5 + 0.12 * (noise(N, N, 40) - 0.5), 0, 1)
def metal(c, brush, metalness, smooth, spots=0.0):
    a = flat(N, N, c) * (0.85 + 0.3 * noise(N, N, brush, 0.06, 1.0)[..., None] * 0.6 + 0.12 * noise(N, N, 50)[..., None])
    k = step(noise(N, N, 16), 1 - spots, 1 - spots + 0.05) if spots else np.zeros((N, N))
    a = mix(a, mix(flat(N, N, RUST), RUST2, noise(N, N, 8)), k * 0.85)
    return a, metalness * (1 - k * 0.8), np.clip(smooth + 0.2 * (noise(N, N, 30) - 0.5) - k * 0.4, 0, 1)
def soft(c, size, amount, smooth):
    n = noise(N, N, size, rough=0.7); a = flat(N, N, c) * (1 - amount / 2 + amount * n[..., None])
    a = mix(a, (0.3, 0.25, 0.19), 0.25 * step(noise(N, N, 70), 0.6, 1.0))
    return a, 0 * n, np.clip(smooth + 0.1 * (n - 0.5), 0, 1)
def wood(c, c2):
    g = noise(N, N, 30, 0.08, 1.4, 0.8); f = noise(N, N, 5, 0.04, 1.0, 0.7)
    a = mix(flat(N, N, c), c2, 0.65 * g + 0.35 * f)
    a = mix(a, a * 0.45, step(noise(N, N, 4, 0.02, 1.0), 0.94, 0.99)); a = mix(a, (0.3, 0.29, 0.27), 0.35 * noise(N, N, 80))
    return a, 0 * g, 0.18 + 0.15 * f
def rust():
    a = mix(flat(N, N, RUST), RUST2, noise(N, N, 26)); a = mix(a, (0.17, 0.08, 0.05), 0.7 * step(noise(N, N, 14), 0.6, 0.95))
    return a, 0.25 + 0 * a[..., 0], 0.18 + 0.1 * noise(N, N, 9)
cells = [paint((0.62, 0.10, 0.05)), paint((0.10, 0.27, 0.13)), paint((0.80, 0.50, 0.07)), paint((0.78, 0.74, 0.64), 0.06, 0.3, 0.75),
    metal((0.42, 0.42, 0.43), 5, 0.8, 0.5, 0.06), metal((0.78, 0.78, 0.80), 40, 0.95, 0.85, 0.02), soft((0.055, 0.053, 0.052), 6, 0.5, 0.22), soft((0.07, 0.065, 0.065), 10, 0.35, 0.45),
    rust(), metal((0.52, 0.54, 0.55), 30, 0.6, 0.42, 0.10), wood((0.42, 0.25, 0.12), (0.26, 0.14, 0.07)), wood((0.24, 0.13, 0.07), (0.12, 0.065, 0.04)),
    metal((0.72, 0.46, 0.16), 12, 0.9, 0.62), metal((0.46, 0.47, 0.47), 3, 0.15, 0.4), paint((0.07, 0.22, 0.34)), soft((0.42, 0.34, 0.22), 4, 0.35, 0.12)]
A = np.zeros((4 * N, 4 * N, 3)); G = np.zeros((4 * N, 4 * N, 4))
for i, (c, m, s) in enumerate(cells):
    y, x = i // 4 * N, i % 4 * N
    A[y:y + N, x:x + N] = c; G[y:y + N, x:x + N, 0] = m; G[y:y + N, x:x + N, 3] = s
save("garage_paint", A); save("garage_gloss", G)

def tin(name, sheets, streak, much):
    """Four sheets side by side (each a different age): paint gone pale in streaks down the waves, rust running from the nails."""
    h, w = 512, 1024
    fine = noise(h, w, 3, 1.0, 40.0, 0.8); run = noise(h, w, 10, 1.0, 9.0, 0.8); blot = noise(h, w, 80, 1.0, 1.6)
    z = np.zeros((h, w, 3)); n = w // len(sheets)
    for i, c in enumerate(sheets):
        z[:, i * n:(i + 1) * n] = c
    z = z * (0.72 + 0.5 * blot[..., None]) * (0.86 + 0.28 * fine[..., None])
    z = mix(z, streak, 0.6 * step(0.65 * fine + 0.35 * noise(h, w, 60, 1.0, 2.5), 0.62, 0.85))
    k = step(0.6 * run + 0.4 * blot, 1 - much, 1 - much + 0.16)
    z = mix(z, mix(flat(h, w, RUST), RUST2, noise(h, w, 12)), k * 0.9)
    seam = np.exp(-((np.arange(h) - h * 0.98) / 3.0) ** 2)[:, None] * np.ones((1, w))
    save(name, mix(z, (0.05, 0.03, 0.02), seam * 0.8))
# (the walls as red as the tin halls round the lot and the roadhouse's, the roof as pale as theirs)
tin("garage_tin", [(0.46, 0.22, 0.19), (0.31, 0.15, 0.13), (0.55, 0.32, 0.29), (0.41, 0.20, 0.175)], (0.68, 0.56, 0.53), 0.30)
tin("garage_zinc", [(0.50, 0.51, 0.50), (0.42, 0.43, 0.44), (0.56, 0.55, 0.52), (0.46, 0.48, 0.49)], (0.66, 0.65, 0.62), 0.38)

M = 1024  # asphalt, 4 m a tile: stones in tar, patched, dusty
st = noise(M, M, 2.2, rough=0.8); a = flat(M, M, (0.135, 0.133, 0.135)) * (0.6 + 0.8 * st[..., None])
a = mix(a, (0.36, 0.34, 0.31), 0.7 * step(noise(M, M, 3), 0.965, 0.985))
a = mix(a, a * 0.65, 0.5 * step(noise(M, M, 170), 0.3, 1.0)); a = mix(a, (0.27, 0.235, 0.19), 0.22 * step(noise(M, M, 170), 0.3, 1.0))
save("garage_asphalt", a)

W, H = 1024, 256   # marks: a row is 4 : 1
def edge(p): return step(np.arange(H) / (H - 1.0), 0, p)[:, None] * step(1 - np.arange(H) / (H - 1.0), 0, p)[:, None]
y = (np.arange(H) / (H - 1.0))[:, None] * np.ones((1, W)); x = np.arange(W)[None, :] * np.ones((H, 1))
tr = edge(0.12) * (0.35 + 0.65 * noise(H, W, 7, 12.0, 1.0)) * (0.6 + 0.4 * (np.sin(y * np.pi * 9) > -0.4)) * (0.55 + 0.45 * noise(H, W, 140))
tyre = np.dstack([flat(H, W, (0.03, 0.028, 0.028)), tr * 0.85])
wear = noise(H, W, 22, rough=0.75); pt = edge(0.03) * step(wear, 0.28, 0.5) * (0.65 + 0.35 * noise(H, W, 4))
line = np.dstack([flat(H, W, (0.74, 0.71, 0.62)) * (0.8 + 0.3 * noise(H, W, 60)[..., None]), pt * 0.9])
path = 0.5 + 0.0 * x
for f, amp in ((1, .16), (2, .10), (5, .06), (11, .035), (23, .02), (47, .012)): path = path + amp * np.sin(2 * np.pi * f * x / W + rng.uniform(0, 6.28))
wd = 0.006 + 0.022 * noise(H, W, 60); cr = np.exp(-((y - path) / wd) ** 2)
p2 = path + 0.16 * np.sin(2 * np.pi * x / W * 3); cr = np.maximum(cr, np.exp(-((y - p2) / (wd * 0.6)) ** 2) * step(noise(H, W, 200), 0.5, 0.6))
crack = np.dstack([flat(H, W, (0.03, 0.03, 0.03)), cr * edge(0.05) * 0.9])
gn = noise(H, W, 5, rough=0.8); dens = np.exp(-((y - 0.5) / 0.23) ** 2) * (0.55 + 0.6 * noise(H, W, 90))
grav = np.dstack([mix(flat(H, W, (0.24, 0.20, 0.155)), (0.52, 0.47, 0.40), step(gn, 0.5, 1.0)), step(dens + 0.55 * gn, 0.72, 0.95) * edge(0.08)])
save("garage_marks", np.vstack([tyre, line, crack, grav]))
