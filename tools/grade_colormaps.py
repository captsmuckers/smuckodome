#!/usr/bin/env python3
"""Puts the Kenney colormaps into the house palette (same grade as Build.grade in scripts/build.gd):
a little less saturation, lifted darks, greens/teals nudged toward a sunny yellow-green, slightly warm.
Each file is marked (PNG text 'smucko_graded') so running it twice does nothing.
    python3 tools/grade_colormaps.py models/suburban/Textures/colormap.png ...
Skipped on purpose: models/characters and models/wear (owned by the characters/cosmetics work).
"""
import colorsys
import sys
import numpy as np
from PIL import Image, PngImagePlugin


def grade(rgb):
    h, s, v = colorsys.rgb_to_hsv(*rgb)
    s = min(s * 0.85, 0.72)
    v = 0.04 + v * 0.88
    if 0.17 < h < 0.52:
        h = h + (0.3 - h) * 0.3
        s = min(s, 0.55)
    r, g, b = colorsys.hsv_to_rgb(h, s, v)
    return min(r * 1.03, 1.0), g, b * 0.94


for path in sys.argv[1:]:
    im = Image.open(path)
    if im.info.get("smucko_graded"):
        print("already graded:", path)
        continue
    a = np.array(im.convert("RGBA")).astype(np.float64) / 255.0
    flat = a[..., :3].reshape(-1, 3)
    cache = {}
    out = np.empty_like(flat)
    for i, px in enumerate(map(tuple, flat)):
        if px not in cache:
            cache[px] = grade(px)
        out[i] = cache[px]
    a[..., :3] = out.reshape(a[..., :3].shape)
    meta = PngImagePlugin.PngInfo()
    meta.add_text("smucko_graded", "1")
    mode = "RGBA" if im.mode in ("RGBA", "LA", "P") else "RGB"
    img = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").convert(mode)
    img.save(path, pnginfo=meta)
    print("graded:", path, len(cache), "colours")
