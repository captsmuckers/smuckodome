#!/usr/bin/env python3
"""A dartboard's face by the book (ours, CC0), for the lounge without the art packs: Resources/Lounge/dartboard.png, the board's whole
451 mm across. Needs rsvg-convert.   python3 tools/lounge_art/dartboard.py"""
import math, os, random, subprocess
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../port/unity/Assets/SmuckoDome/Resources/Lounge/dartboard.png")
S, C, K = 1024, 512, 512 / 225.5
RING = [20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5]
r = random.Random(3)
def pt(a, rr): return C + math.sin(a) * rr * K, C - math.cos(a) * rr * K
def bed(i, r0, r1, col):
    a, b = math.radians(i * 18 - 9), math.radians(i * 18 + 9)
    (x0, y0), (x1, y1), (x2, y2), (x3, y3) = pt(a, r0), pt(a, r1), pt(b, r1), pt(b, r0)
    return '<path d="M%.1f %.1f L%.1f %.1f A%.1f %.1f 0 0 1 %.1f %.1f L%.1f %.1f A%.1f %.1f 0 0 0 %.1f %.1f Z" fill="%s"/>' % (x0, y0, x1, y1, r1*K, r1*K, x2, y2, x3, y3, r0*K, r0*K, x0, y0, col)
o = ['<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d"><circle cx="512" cy="512" r="510" fill="#15120f"/>' % (S, S)]
for i in range(20):
    dark = i % 2 == 0
    o.append(bed(i, 15.9, 162, "#1c1815" if dark else "#cdb98c"))
    for a, b in ((101, 110), (162, 170)):
        o.append(bed(i, a, b, "#8e1f1a" if dark else "#1f5a35"))
o.append('<circle cx="512" cy="512" r="%.1f" fill="#1f5a35"/><circle cx="512" cy="512" r="%.1f" fill="#8e1f1a"/>' % (15.9 * K, 6.35 * K))
for _ in range(9000):   # sisal: short ends of fibre
    a, rr = r.uniform(0, 2 * math.pi), 170 * math.sqrt(r.random()); x, y = pt(a, rr); d = r.uniform(0, math.pi)
    o.append('<path d="M%.1f %.1f l%.1f %.1f" stroke="%s" stroke-opacity="%.2f" stroke-width="1"/>' % (x, y, 4 * math.cos(d), 4 * math.sin(d), r.choice(("#000", "#fff")), r.uniform(.04, .13)))
for i in range(20):   # the spider
    a = math.radians(i * 18 + 9); (x0, y0), (x1, y1) = pt(a, 15.9), pt(a, 176)
    o.append('<path d="M%.1f %.1f L%.1f %.1f" stroke="#a9a49a" stroke-width="2.4"/>' % (x0, y0, x1, y1))
for rr in (6.35, 15.9, 101, 110, 162, 170):
    o.append('<circle cx="512" cy="512" r="%.1f" fill="none" stroke="#a9a49a" stroke-width="2.4"/>' % (rr * K))
for i, n in enumerate(RING):
    x, y = pt(math.radians(i * 18), 197)
    o.append('<text x="%.1f" y="%.1f" font-family="DejaVu Serif" font-size="62" font-weight="bold" text-anchor="middle" fill="#cfc6b0">%d</text>' % (x, y + 22, n))
o.append("</svg>")
subprocess.run(["rsvg-convert", "-o", OUT], input="".join(o).encode(), check=True)
