#!/usr/bin/env python3
"""The yard's painted arrow planks (ours; App/Yard/YardBoards.cs nails them to the signpost): python3 tools/signs/make_yard_signs.py
-> port/unity/Assets/SmuckoDome/Resources/Signs/yd_*.png, 512 x 176, pointing right, see-through outside the arrow (needs rsvg-convert)."""
import os, random, subprocess
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../port/unity/Assets/SmuckoDome/Resources/Signs')
INK = '#1c1512'
def plank(name, paint, worn, art, seed):
    r = random.Random(seed)
    shape = 'M14,20 L404,12 L500,88 L404,166 L10,158 L26,120 L8,84 Z'
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="512" height="176"><defs><clipPath id="a"><path d="{shape}"/></clipPath></defs><g clip-path="url(#a)">',
         f'<rect width="512" height="176" fill="{paint}"/>']
    for _ in range(26):   # grain and flaked paint
        y = r.uniform(8, 168); x = r.uniform(-60, 420); w = r.uniform(60, 260)
        s.append(f'<path d="M{x:.0f},{y:.0f} q{w/2:.0f},{r.uniform(-5, 5):.0f} {w:.0f},{r.uniform(-3, 3):.0f}" stroke="{INK}" stroke-opacity="{r.uniform(.08, .24):.2f}" stroke-width="{r.uniform(1, 3):.1f}" fill="none"/>')
    for _ in range(20):
        x, y = r.uniform(0, 500), r.choice([r.uniform(8, 34), r.uniform(140, 168), r.uniform(8, 168)]); w, h = r.uniform(8, 46), r.uniform(2, 8)
        s.append(f'<path d="M{x:.0f},{y:.0f} l{w:.0f},{-h/2:.1f} l{w/3:.0f},{h:.1f} l{-w:.0f},{h/2:.1f} Z" fill="{worn}" fill-opacity=".85"/>')
    s.append(f'<path d="{shape}" fill="none" stroke="{INK}" stroke-width="13" stroke-opacity=".8"/>')
    s.append(art)
    for x, y in ((424, 62), (424, 114)): s.append(f'<circle cx="{x}" cy="{y}" r="6" fill="#3a3634"/><circle cx="{x-2}" cy="{y-2}" r="2.4" fill="#a8a29c"/>')
    s.append('</g></svg>')
    p = os.path.join(OUT, f'yd_{name}.png')
    subprocess.run(['rsvg-convert', '-o', p], input='\n'.join(s).encode(), check=True)
C = '#f4e8cc'
# the rack: a rocket launcher and what comes out of it
rack = f'''<g fill="{C}"><rect x="60" y="76" width="190" height="26" rx="5"/><path d="M60,66 L40,58 L40,120 L60,112 Z"/><rect x="120" y="102" width="16" height="36" rx="4"/><rect x="172" y="102" width="16" height="28" rx="4"/><rect x="142" y="58" width="44" height="12" rx="3"/>
<path d="M286,70 L352,70 Q384,89 352,108 L286,108 L270,122 L270,56 Z"/></g><g stroke="{C}" stroke-width="7" stroke-linecap="round"><path d="M392,66 l12,-10 M398,89 l14,0 M392,112 l12,10"/></g>'''
# hoops and bowling: a ball over a ring, a pin
hoop = f'''<circle cx="126" cy="54" r="30" fill="{C}"/><path d="M96,54 H156 M126,24 V84 M106,32 Q124,54 106,76 M146,32 Q128,54 146,76" stroke="{INK}" stroke-width="4" fill="none"/><path d="M78,98 H174" stroke="{C}" stroke-width="10" stroke-linecap="round"/><path d="M86,104 L102,148 M166,104 L150,148 M108,104 L122,148 M144,104 L130,148 M96,122 H156 M102,140 H150" stroke="{C}" stroke-width="4"/>
<path d="M330,24 q17,0 17,20 q0,16 -7,28 q20,26 20,52 q0,16 -8,26 h-44 q-8,-10 -8,-26 q0,-26 20,-52 q-7,-12 -7,-28 q0,-20 17,-20 Z" fill="{C}"/><path d="M319,64 h22 M317,74 h26" stroke="#b3202a" stroke-width="6"/><circle cx="262" cy="118" r="31" fill="{C}"/><circle cx="252" cy="106" r="4.5" fill="{INK}"/><circle cx="266" cy="102" r="4.5" fill="{INK}"/><circle cx="262" cy="116" r="4.5" fill="{INK}"/>'''
# karts, driving the way the arrow points
kart = f'''<g fill="{C}"><path d="M96,112 L110,82 L186,82 L206,62 L226,62 L214,86 L300,92 L372,104 L376,120 L96,120 Z"/><circle cx="214" cy="42" r="19"/><path d="M196,62 Q232,58 236,88 L196,90 Z"/><circle cx="136" cy="122" r="29"/><circle cx="322" cy="124" r="25"/></g><circle cx="136" cy="122" r="11" fill="{INK}"/><circle cx="322" cy="124" r="9" fill="{INK}"/><path d="M252,84 L268,58" stroke="{C}" stroke-width="8" stroke-linecap="round"/><path d="M30,84 H76 M44,104 H84 M22,124 H78" stroke="{C}" stroke-width="7" stroke-linecap="round"/>'''
# cans with a hole in them, and a bag on its way
cans = f'''<g fill="{C}"><rect x="62" y="82" width="52" height="68" rx="6"/><rect x="124" y="82" width="52" height="68" rx="6"/><rect x="93" y="22" width="52" height="56" rx="6" transform="rotate(-14 119 50)"/><path d="M286,58 q44,-14 74,8 q10,34 -8,58 q-38,12 -72,-6 q-12,-32 6,-60 Z"/></g><circle cx="88" cy="114" r="9" fill="{INK}"/><circle cx="154" cy="108" r="7" fill="{INK}"/><path d="M286,58 L352,124 M360,66 L280,118" stroke="{INK}" stroke-width="4" stroke-dasharray="9 7"/><path d="M268,76 L226,64 M262,98 L214,98 M268,118 L230,130" stroke="{C}" stroke-width="7" stroke-linecap="round"/>'''
plank('rack', '#7c2320', '#b9a184', rack, 1)
plank('hoop', '#1f4a52', '#b9a184', hoop, 2)
plank('kart', '#a8681c', '#cdb892', kart, 3)
plank('cans', '#33482a', '#b9a184', cans, 4)

def slate():
    """yd_slate.png: the Hall of Fame's slate, 1024 x 936: wiped chalk, and scrawls round the edge (the middle is the game's)."""
    r = random.Random(23); W, H = 1024, 936; K = '#ece7da'
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}"><defs><filter id="b"><feGaussianBlur stdDeviation="16"/></filter><filter id="c" x="-10%" y="-10%" width="120%" height="120%"><feTurbulence type="fractalNoise" baseFrequency="0.9" numOctaves="2" seed="4"/><feColorMatrix values="0 0 0 0 1 0 0 0 0 1 0 0 0 0 1 0 0 0 -2.6 1.9"/><feComposite operator="in" in="SourceGraphic"/></filter></defs>',
         f'<rect width="{W}" height="{H}" fill="#1b2322"/>']
    for _ in range(26):   # where a wet rag went
        x, y, w = r.uniform(-100, W), r.uniform(0, H), r.uniform(200, 560); a = r.uniform(-.5, .5)
        s.append(f'<path d="M{x:.0f},{y:.0f} q{w/2:.0f},{-90+a*60:.0f} {w:.0f},{a*120:.0f}" stroke="{K}" stroke-opacity="{r.uniform(.03, .1):.3f}" stroke-width="{r.uniform(40, 95):.0f}" fill="none" stroke-linecap="round" filter="url(#b)"/>')
    s.append(f'<g filter="url(#c)" fill="none" stroke="{K}" stroke-width="7" stroke-linecap="round" stroke-linejoin="round" stroke-opacity=".85">')
    def put(x, y, z, a, d, c=K): s.append(f'<path transform="translate({x},{y}) rotate({a}) scale({z})" d="{d}" stroke="{c}"/>')
    # tallies, a skull, dice, a mug, an arrow into a heart, noughts and crosses, a crown struck out, a flying fist of stars
    for k, (x, y) in enumerate(((44, 58), (118, 60), (192, 57), (820, 868), (894, 870))): put(x, y, 1, r.uniform(-4, 4), 'M0,0 V52 M13,-2 V50 M26,1 V53 M39,-1 V51 M-8,42 L48,8' if k not in (2, 4) else 'M0,0 V52 M13,-2 V50 M26,1 V53')
    put(872, 44, 1.05, 4, 'M8,46 C-10,-14 112,-16 96,46 C94,62 84,66 80,70 V92 H26 V70 C20,66 10,60 8,46 Z M28,40 a12,13 0 1 0 24,0 a12,13 0 1 0 -24,0 M56,40 a12,13 0 1 0 24,0 a12,13 0 1 0 -24,0 M50,56 L46,66 H58 Z M40,76 V92 M53,76 V92 M66,76 V92')
    put(40, 806, 1, -5, 'M0,24 L46,8 L64,52 L18,70 Z M0,24 L34,0 L78,-14 L46,8 M78,-14 L96,28 L64,52 M22,30 l1,1 M40,46 l1,1 M31,38 l1,1 M66,8 l1,1 M78,20 l1,1')
    put(160, 818, .95, 3, 'M0,8 H60 V84 H0 Z M60,22 C92,18 92,70 60,66 M14,24 V68 M30,24 V68 M46,24 V68 M-4,8 C-6,-12 16,-14 20,-4 C26,-20 52,-16 48,0 C62,-4 66,6 62,10')
    put(500, 856, .9, -3, 'M40,64 C-14,28 8,-12 40,12 C72,-12 94,28 40,64 Z M-30,58 L104,-10 M104,-10 l-20,0 M104,-10 l-9,18 M-30,58 l16,2 M-22,54 l15,3', '#e79a9a')
    put(660, 838, .8, 2, 'M30,0 V90 M60,0 V90 M0,30 H90 M0,60 H90 M6,6 l18,18 M24,6 l-18,18 M36,36 l18,18 M54,36 l-18,18 M66,66 l18,18 M84,66 l-18,18 M75,15 a9,9 0 1 0 .1,0 M15,66 a9,9 0 1 0 .1,0 M-6,-6 L96,96')
    put(300, 838, .9, -2, 'M0,60 V10 L22,34 L42,0 L62,34 L84,10 V60 Z M0,72 H84 M-12,84 L98,-10', '#e7d28a')
    put(330, 40, .8, -6, 'M0,40 h60 l-16,-14 M60,40 l-16,14 M84,18 l8,18 20,2 -15,13 5,20 -18,-11 -17,11 5,-20 -16,-13 20,-2 Z', '#e7d28a')
    put(560, 46, .8, 3, 'M0,46 C20,-10 40,96 60,40 S100,-10 120,40 M140,0 V44 M140,58 v2 M158,-2 V42 M158,56 v2')
    s.append('</g></svg>')
    subprocess.run(['rsvg-convert', '-o', os.path.join(OUT, 'yd_slate.png')], input='\n'.join(s).encode(), check=True)
slate()

def wood():
    """yd_wood.png: planed boards, 512 x 512, the grain up and down, light brown (the game stains it); it repeats both ways."""
    import math
    r = random.Random(5); S = 512; n = 4; bw = S / n
    s = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{S}" height="{S}">']
    for b in range(n):
        base = r.choice(['#c9a57c', '#bb966d', '#d2ae85', '#c09a70']); x0 = b * bw
        s.append(f'<svg x="{x0:.0f}" y="0" width="{bw:.0f}" height="{S}"><rect width="{bw:.0f}" height="{S}" fill="{base}"/>')
        for k in range(34):   # the grain: whole waves over the height, so it meets itself
            x = r.uniform(0, bw); a = r.uniform(1, 7); f = r.choice([1, 1, 2]); ph = r.uniform(0, 6.28)
            d = ' '.join(f'{"M" if j == 0 else "L"}{x + a*math.sin(ph + f*2*math.pi*j/32):.1f},{S*j/32:.0f}' for j in range(33))
            s.append(f'<path d="{d}" fill="none" stroke="{r.choice(["#5c3d22", "#7a5633", "#e6c79c"])}" stroke-opacity="{r.uniform(.12, .5):.2f}" stroke-width="{r.uniform(.6, 2.6):.1f}"/>')
        for _ in range(r.choice([0, 1, 1, 2])):
            x, y = r.uniform(25, bw-25), r.uniform(60, S-60)
            for q, o in ((15, .22), (10, .35), (5.5, .8)): s.append(f'<ellipse cx="{x:.0f}" cy="{y:.0f}" rx="{q}" ry="{q*1.7:.1f}" fill="#4a2f1a" fill-opacity="{o}"/>')
        s.append(f'<rect x="0" width="2.5" height="{S}" fill="#2a1a0e" fill-opacity=".75"/><rect x="2.5" width="2" height="{S}" fill="#f2d9b2" fill-opacity=".35"/><rect x="{bw-3:.0f}" width="3" height="{S}" fill="#2a1a0e" fill-opacity=".45"/></svg>')
    s.append('</svg>')
    subprocess.run(['rsvg-convert', '-o', os.path.join(OUT, 'yd_wood.png')], input='\n'.join(s).encode(), check=True)
wood()
