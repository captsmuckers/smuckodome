#!/usr/bin/env python3
"""The big playing cards' print sheet (Hi-Lo; App/Casino/CardLook.cs): our own art, drawn as SVG and rasterised.
Ranks and pips are white (the mesh's vertex colours print them red or black), the court cards and the back carry their
colours. The letters: Noto Serif Display (Resources/Lounge/LoungeSerif.ttf, OFL).
Usage: tools/casino_art/cards.py [OUT.png]      needs rsvg-convert and magick
The boxes (pixels from the top left) are CardLook.Cells: change both."""
import math, os, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.path.join(HERE, "../../port/unity/Assets/SmuckoDome/Resources/Lounge")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "../../port/unity/Assets/SmuckoDome/Resources/Casino/cards_big.png")
GOLD, CREAM, INK, RED, SKIN = "#c8983c", "#f3ead6", "#16131a", "#a5121f", "#e8c9a4"
o = []

def suit(k, cx, cy, s, col):
    """A pip s tall round (cx, cy)."""
    d = {
        "S": "M0,-50 C8,-30 44,-12 44,16 C44,38 16,42 6,24 C7,38 12,46 20,50 L-20,50 C-12,46 -7,38 -6,24 C-16,42 -44,38 -44,16 C-44,-12 -8,-30 0,-50 Z",
        "H": "M0,50 C-10,30 -46,8 -46,-20 C-46,-50 -10,-56 0,-26 C10,-56 46,-50 46,-20 C46,8 10,30 0,50 Z",
        "D": "M0,-50 C8,-30 22,-12 38,0 C22,12 8,30 0,50 C-8,30 -22,12 -38,0 C-22,-12 -8,-30 0,-50 Z",
    }
    if k == "C":
        return (f'<g transform="translate({cx},{cy}) scale({s/100})" fill="{col}"><circle cx="0" cy="-27" r="22"/><circle cx="-24" cy="8" r="22"/>'
                f'<circle cx="24" cy="8" r="22"/><path d="M-9,-14 L9,-14 L10,14 C10,32 14,44 21,50 L-21,50 C-14,44 -10,32 -10,14 Z"/></g>')
    return f'<path transform="translate({cx},{cy}) scale({s/100})" fill="{col}" d="{d[k]}"/>'

def poly(pts, fill, extra=""):
    return f'<path d="M' + " L".join(f"{x:.1f},{y:.1f}" for x, y in pts) + f' Z" fill="{fill}" {extra}/>'

def figure(rank, main):
    """Half a court figure in a 400 x 280 box, its cut edge along the bottom."""
    dark, light = (INK, RED) if main == INK else ("#5d0a12", INK)
    g = []
    line = f'stroke="{INK}" stroke-width="5" stroke-linejoin="round"'
    # the robe: broad shoulders in panels, a gold collar
    g.append(f'<path d="M40,290 L58,214 Q78,184 142,172 L258,172 Q322,184 342,214 L360,290 Z" fill="{main}" {line}/>')
    g.append(f'<path d="M150,172 L200,290 L250,172 Z" fill="{CREAM}" {line}/>')
    for s in (-1, 1):
        for i in range(3):
            x = 200 + s * (74 + i * 26)
            g.append(f'<path d="M{x},{186 + i*7} L{x + s*14},290" stroke="{GOLD}" stroke-width="7" fill="none"/>')
        g.append(f'<path d="M{200 + s*50},172 L{200 + s*6},282" stroke="{GOLD}" stroke-width="13" fill="none"/>')
    for i in range(3):
        g.append(f'<circle cx="200" cy="{206 + i*26}" r="6" fill="{main}"/>')
    # hair behind, neck, face
    if rank == "Q":
        g.append(f'<path d="M136,96 Q122,170 104,206 Q146,214 160,176 L240,176 Q254,214 296,206 Q278,170 264,96 Z" fill="{GOLD}" {line}/>')
    if rank == "J":
        g.append(f'<path d="M142,96 L136,160 Q152,170 164,158 L236,158 Q248,170 264,160 L258,96 Z" fill="{GOLD}" {line}/>')
    if rank == "K":
        g.append(f'<path d="M144,92 L140,150 L260,150 L256,92 Z" fill="{dark}" {line}/>')
    g.append(f'<path d="M180,140 L180,178 L200,194 L220,178 L220,140 Z" fill="{SKIN}" {line}/>')
    g.append(f'<path d="M154,84 L154,122 Q160,158 200,164 Q240,158 246,122 L246,84 Z" fill="{SKIN}" {line}/>')
    # brows, eyes, nose, mouth
    for s in (-1, 1):
        g.append(f'<path d="M{200 + s*13},100 L{200 + s*38},96" stroke="{INK}" stroke-width="5" fill="none" stroke-linecap="round"/>')
        g.append(f'<path d="M{200 + s*14},114 Q{200 + s*25},104 {200 + s*36},114 Q{200 + s*25},123 {200 + s*14},114 Z" fill="{CREAM}" stroke="{INK}" stroke-width="3"/><circle cx="{200 + s*25}" cy="113" r="5.5" fill="{INK}"/>')
    g.append(f'<path d="M200,108 L193,132 L204,133" stroke="{INK}" stroke-width="4" fill="none" stroke-linejoin="round"/>')
    if rank == "K":
        g.append(f'<path d="M154,118 L154,128 Q156,196 200,214 Q244,196 246,128 L246,118 Q236,138 200,138 Q164,138 154,118 Z" fill="{dark}" {line}/>')
        g.append(f'<path d="M184,150 Q200,144 216,150 Q200,158 184,150 Z" fill="{RED}"/>')
        for x in (180, 200, 220):
            g.append(f'<path d="M{x},162 Q{200 + (x-200)*0.7},184 200,204" stroke="{GOLD}" stroke-width="3" fill="none"/>')
    else:
        g.append(f'<path d="M185,145 Q192,140 200,144 Q208,140 215,145 Q200,155 185,145 Z" fill="{RED}"/>')
    if rank == "J":
        g.append(f'<path d="M178,140 Q190,131 200,138 Q210,131 222,140 Q210,142 200,140 Q190,142 178,140 Z" fill="{INK}"/>')
    # the headgear
    if rank == "K":
        g.append(poly([(142, 90), (128, 24), (162, 54), (178, 10), (200, 46), (222, 10), (238, 54), (272, 24), (258, 90)], GOLD, line))
        g.append(f'<path d="M142,90 L258,90 L256,72 L144,72 Z" fill="{main}" {line}/>')
        for x, y in ((128, 20), (178, 8), (222, 8), (272, 20)):
            g.append(f'<circle cx="{x}" cy="{y}" r="8" fill="{GOLD}" {line}/>')
    elif rank == "Q":
        g.append(f'<path d="M140,92 Q150,40 200,36 Q250,40 260,92 Q232,70 200,70 Q168,70 140,92 Z" fill="{GOLD}" {line}/>')
        g.append(poly([(146, 60), (150, 26), (176, 42), (200, 6), (224, 42), (250, 26), (254, 60), (200, 44)], GOLD, line))
        g.append(suit("D", 200, 52, 30, main))
        for s in (-1, 1):
            g.append(f'<circle cx="{200 + s*52}" cy="134" r="7" fill="{main}" {line}/>')
    else:
        g.append(f'<path d="M138,92 Q134,46 196,42 Q262,40 268,80 L262,92 Q200,74 138,92 Z" fill="{main}" {line}/>')
        g.append(f'<path d="M138,92 Q200,72 262,92 L260,80 Q200,60 140,80 Z" fill="{GOLD}" {line}/>')
        g.append(f'<path d="M240,58 Q300,44 316,6 Q268,2 236,48 Z" fill="{light}" {line}/><path d="M242,54 Q282,36 306,12" stroke="{CREAM}" stroke-width="4" fill="none"/>')
    # what they hold
    if rank == "K":
        g.append(f'<path d="M330,20 L340,8 L350,20 L348,196 L332,196 Z" fill="{CREAM}" {line}/><path d="M308,196 L372,196 L372,210 L308,210 Z" fill="{GOLD}" {line}/>')
        g.append(f'<path d="M333,210 L347,210 L347,262 L333,262 Z" fill="{dark}" {line}/>')
    elif rank == "Q":
        g.append(f'<path d="M334,250 Q344,190 336,130" stroke="{INK}" stroke-width="8" fill="none"/>')
        for a in range(5):
            x, y = 336 + 20 * math.cos(a * 1.2566 - 1.57), 112 + 20 * math.sin(a * 1.2566 - 1.57)
            g.append(f'<circle cx="{x:.1f}" cy="{y:.1f}" r="16" fill="{RED}" {line}/>')
        g.append(f'<circle cx="336" cy="112" r="10" fill="{GOLD}" {line}/>')
    else:
        g.append(f'<path d="M336,60 L336,262" stroke="{INK}" stroke-width="10"/><path d="M336,14 L346,52 L336,64 L326,52 Z" fill="{CREAM}" {line}/>')
        g.append(f'<path d="M340,66 Q374,64 376,100 Q360,94 340,104 Z" fill="{GOLD}" {line}/>')
    return "\n".join(g)

def court(x, y, rank, main):
    cid = f"c{x}_{y}"
    o.append(f'<g transform="translate({x},{y})"><clipPath id="{cid}"><rect x="4" y="4" width="392" height="276"/></clipPath>')
    o.append(f'<rect x="4" y="4" width="392" height="552" fill="{CREAM}"/>')
    for r in ("", 'transform="rotate(180 200 280)"'):
        o.append(f'<g {r}><g clip-path="url(#{cid})">{figure(rank, main)}</g></g>')
    o.append(f'<path d="M4,280 L396,280" stroke="{GOLD}" stroke-width="12"/><path d="M4,273 L396,273 M4,287 L396,287" stroke="{INK}" stroke-width="3"/>')
    o.append(f'<rect x="4" y="4" width="392" height="552" fill="none" stroke="{INK}" stroke-width="6"/>'
             f'<rect x="12" y="12" width="376" height="536" fill="none" stroke="{GOLD}" stroke-width="4"/></g>')

def back(x, y):
    w, h = 400, 560
    o.append(f'<g transform="translate({x},{y})"><clipPath id="bk"><rect x="16" y="16" width="{w-32}" height="{h-32}" rx="10"/></clipPath>')
    o.append(f'<rect width="{w}" height="{h}" fill="{CREAM}"/><rect x="16" y="16" width="{w-32}" height="{h-32}" rx="10" fill="#6b0b16"/><g clip-path="url(#bk)">')
    for i in range(-14, 26):   # a fine lattice, a pip in every other lozenge
        o.append(f'<path d="M{i*40},0 L{i*40 + 560},560 M{i*40},560 L{i*40 + 560},0" stroke="{GOLD}" stroke-width="3" opacity="0.65"/>')
    for r in range(0, 29):
        for c in range(0, 11):
            if (r + c) % 2 == 0:
                o.append(f'<circle cx="{c*40}" cy="{r*20}" r="4.5" fill="{CREAM}" opacity="0.8"/>')
    o.append('</g>')
    o.append(f'<rect x="28" y="28" width="{w-56}" height="{h-56}" rx="6" fill="none" stroke="{GOLD}" stroke-width="5"/>')
    o.append(f'<ellipse cx="200" cy="280" rx="112" ry="146" fill="#3c060d" stroke="{GOLD}" stroke-width="9"/><ellipse cx="200" cy="280" rx="96" ry="130" fill="none" stroke="{CREAM}" stroke-width="3"/>')
    for k, dx, dy in (("S", 0, -72), ("H", -50, 0), ("D", 50, 0), ("C", 0, 72)):
        o.append(suit(k, 200 + dx, 280 + dy, 62, CREAM))
    o.append('</g>')

for i, r in enumerate(["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"]):
    sq = 'textLength="118" lengthAdjust="spacingAndGlyphs"' if r == "10" else ""
    o.append(f'<text x="{i*156 + 78}" y="138" font-family="Noto Serif Display" font-weight="800" font-size="166" text-anchor="middle" fill="#fff" stroke="#fff" stroke-width="5" {sq}>{r}</text>')
for i, (m, r) in enumerate([(INK, "J"), (INK, "Q"), (INK, "K"), (RED, "J"), (RED, "Q")]):
    court(4 + i * 408, 204, r, m)
court(4, 772, "K", RED)
back(412, 772)
for i, k in enumerate("SHDC"):
    o.append(suit(k, 960 + (i % 2) * 280, 912 + (i // 2) * 280, 250, "#fff"))
o.append('<rect x="1400" y="780" width="200" height="200" fill="#fff"/>')
svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="2048" height="1344" viewBox="0 0 2048 1344">{"".join(o)}</svg>'
with tempfile.TemporaryDirectory() as t:
    open(t + "/f.conf", "w").write(f'<?xml version="1.0"?><!DOCTYPE fontconfig SYSTEM "fonts.dtd"><fontconfig><dir>{os.path.abspath(FONTS)}</dir><cachedir>{t}</cachedir></fontconfig>')
    open(t + "/a.svg", "w").write(svg)
    subprocess.run(["rsvg-convert", t + "/a.svg", "-o", t + "/a.png"], check=True, env=dict(os.environ, FONTCONFIG_FILE=t + "/f.conf"))
    # (white under the see-through parts: no dark rim round a letter when the sheet is drawn small)
    subprocess.run(["magick", t + "/a.png", "(", "+clone", "-background", "white", "-alpha", "remove", "-alpha", "off", ")", "+swap", "-compose", "CopyAlpha", "-composite", "-strip", OUT], check=True)
