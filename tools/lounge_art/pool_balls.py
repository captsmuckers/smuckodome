#!/usr/bin/env python3
"""The pool balls' faces (ours, CC0): port/unity/Assets/SmuckoDome/Resources/Lounge/pool_balls.png, 4 x 4 balls wrapped round spheres (the
cue ball first, then 1-15), each cell a whole turn wide and pole to pole tall. Needs rsvg-convert.   python3 tools/lounge_art/pool_balls.py"""
import os
import subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "port", "unity", "Assets", "SmuckoDome", "Resources", "Lounge", "pool_balls.png")
W, H = 512, 256
IVORY = "#e9dfc6"
# (the classic colours, deep enough for a dim room)
COL = ["#d9a417", "#173a8c", "#b3201c", "#46216e", "#c9541a", "#125c36", "#651622", "#0d0d0f"]
o = ['<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d">' % (W * 4, H * 4)]
for b in range(16):
    x, y = (b % 4) * W, (b // 4) * H
    o.append('<g transform="translate(%d %d)"><clipPath id="c%d"><rect width="%d" height="%d"/></clipPath><g clip-path="url(#c%d)">' % (x, y, b, W, H, b))
    if b == 0:
        o.append('<rect width="%d" height="%d" fill="%s"/>' % (W, H, "#efe7d3"))
        # (six faint red dots, so you can see it turn)
        for dx, dy in ((0, 128), (128, 128), (256, 128), (384, 128), (512, 128)):
            o.append('<circle cx="%d" cy="%d" r="7" fill="#a3241f"/>' % (dx, dy))
        o.append('<rect width="%d" height="4" fill="#a3241f"/><rect y="%d" width="%d" height="4" fill="#a3241f"/>' % (W, H - 4, W))
    else:
        c = COL[(b - 1) % 8]
        if b <= 8:
            o.append('<rect width="%d" height="%d" fill="%s"/>' % (W, H, c))
        else:
            o.append('<rect width="%d" height="%d" fill="%s"/><rect y="%d" width="%d" height="%d" fill="%s"/>' % (W, H, IVORY, H * 0.24, W, H * 0.52, c))
        for cx in (W * 0.25, W * 0.75):
            o.append('<circle cx="%g" cy="%g" r="37" fill="%s"/>' % (cx, H / 2, IVORY))
            o.append('<text x="%g" y="%g" font-family="DejaVu Serif" font-weight="bold" font-size="42" text-anchor="middle" fill="#141210">%d</text>' % (cx, H / 2 + 15, b))
            if b in (6, 9):
                o.append('<rect x="%g" y="%g" width="24" height="4" fill="#141210"/>' % (cx - 12, H / 2 + 21))
    o.append('</g></g>')
o.append('</svg>')
subprocess.run(["rsvg-convert", "-o", OUT], input="\n".join(o).encode(), check=True)
print(OUT)
