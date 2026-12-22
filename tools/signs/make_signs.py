#!/usr/bin/env python3
"""Draws the sign kit's artwork (ours: every picture and letter is made here): python3 tools/signs/make_signs.py [names...]
-> port/unity/Assets/SmuckoDome/Resources/Signs/*.png (needs rsvg-convert), and lettering.txt for the neon tubes.
bb_*: billboards 1024x512. bl_*: blade signs 256x768. sh_*: shop windows, lit from inside, 1024x384.
pb_*: painted boards, no words. pw_*: old adverts on brick walls, 768x1024. vw_*: video walls, 4x4 frames of 256x256."""
import math, os, re, subprocess, sys, tempfile, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from lettering import G
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../port/unity/Assets/SmuckoDome/Resources/Signs')

# ---------------------------------------------------------------- lettering
def flat(d, n=10):
    """An SVG path (M L C Q Z, absolute) as polylines."""
    t = re.findall(r'[MLCQZHV]|-?[\d.]+', d); i = 0; out = []; cur = []; cmd = 'M'
    def num():
        nonlocal i; i += 1; return float(t[i-1])
    while i < len(t):
        if t[i].isalpha(): cmd = t[i]; i += 1
        if cmd == 'Z':
            cur.append(cur[0]); continue
        if cmd == 'M':
            if cur: out.append(cur)
            cur = [(num(), num())]; cmd = 'L'
        elif cmd == 'L': cur.append((num(), num()))
        elif cmd == 'H': cur.append((num(), cur[-1][1]))
        elif cmd == 'V': cur.append((cur[-1][0], num()))
        elif cmd == 'C':
            a = cur[-1]; b, c, e = (num(), num()), (num(), num()), (num(), num())
            for k in range(1, n+1):
                s = k/n; q = 1-s
                cur.append(tuple(q**3*a[j]+3*q*q*s*b[j]+3*q*s*s*c[j]+s**3*e[j] for j in (0, 1)))
        elif cmd == 'Q':
            a = cur[-1]; b, e = (num(), num()), (num(), num())
            for k in range(1, n+1):
                s = k/n; q = 1-s
                cur.append(tuple(q*q*a[j]+2*q*s*b[j]+s*s*e[j] for j in (0, 1)))
    if cur: out.append(cur)
    return out

def width(txt, gap): return sum(34 if c == ' ' else G[c][0]+gap for c in txt)-gap

def logo(txt, cx, cy, h, col, weight=16, edge=None, ew=10, shadow=None, sd=(7, 8), arc=0.0, slant=0.0, gap=20, w=None, grow=0.0, inline=None):
    """txt in our lettering, centred on (cx, cy), h high. arc: the middle lifts by arc*h (a bow); grow: the ends are taller
    by that much; edge/ew an outline; shadow a solid drop; inline a thin bright line down each stroke."""
    W = width(txt, gap); s = h/100; sx = s if w is None else w/W
    x = -W/2; P = []
    for c in txt:
        if c == ' ': x += 34; continue
        for d in G[c][1].split('|'):
            for pl in flat(d):
                q = []
                dense = []
                for a, b in zip(pl, pl[1:]):
                    m = max(1, int(math.hypot(b[0]-a[0], b[1]-a[1])/12))
                    dense += [(a[0]+(b[0]-a[0])*k/m, a[1]+(b[1]-a[1])*k/m) for k in range(m)]
                dense.append(pl[-1])
                for px, py in dense:
                    X = x+px; u = 2*X/W; Y = (py-50)*(1+grow*u*u)
                    q.append((cx+(X-slant*(py-50))*sx, cy+Y*s-arc*h*(1-u*u)))
                P.append('M'+' L'.join(f'{a:.1f},{b:.1f}' for a, b in q))
        x += G[c][0]+gap
    d = ' '.join(P); st = 'fill="none" stroke-linecap="round" stroke-linejoin="round"'; o = []
    ww = weight*min(s, sx)
    if shadow: o += [f'<path d="{d}" {st} transform="translate({sd[0]*k/6:.1f},{sd[1]*k/6:.1f})" stroke="{shadow}" stroke-width="{ww+ew*s*2:.1f}"/>' for k in range(1, 7)]
    if edge: o.append(f'<path d="{d}" {st} stroke="{edge}" stroke-width="{ww+ew*s*2:.1f}"/>')
    o.append(f'<path d="{d}" {st} stroke="{col}" stroke-width="{ww:.1f}"/>')
    if inline: o.append(f'<path d="{d}" {st} stroke="{inline}" stroke-width="{ww*0.16:.1f}" transform="translate({-ww*0.12:.1f},{-ww*0.16:.1f})"/>')
    return ''.join(o)

# ---------------------------------------------------------------- drawing helpers
def grad(i, *stops, x2=0, y2=1): return f'<linearGradient id="{i}" x1="0" y1="0" x2="{x2}" y2="{y2}">'+''.join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in stops)+'</linearGradient>'
def rad(i, *stops): return f'<radialGradient id="{i}">'+''.join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{a}"/>' for o, c, a in stops)+'</radialGradient>'
def R(x, y, w, h, f, r=0, e=''): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{f}" {e}/>'
def C(x, y, r, f, e=''): return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{f}" {e}/>'
def E(x, y, a, b, f, e=''): return f'<ellipse cx="{x}" cy="{y}" rx="{a}" ry="{b}" fill="{f}" {e}/>'
def P(d, f='none', s=None, w=0, e=''): return f'<path d="{d}" fill="{f}"'+(f' stroke="{s}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"' if s else '')+f' {e}/>'
def T(x, y, s, *b, r=0): return f'<g transform="translate({x},{y}) rotate({r}) scale({s})">'+''.join(b)+'</g>'
def rays(cx, cy, r, n, c, op=.25, a0=0): return ''.join(P(f'M{cx},{cy} L{cx+r*math.cos(a0+2*math.pi*k/n):.0f},{cy+r*math.sin(a0+2*math.pi*k/n):.0f} L{cx+r*math.cos(a0+2*math.pi*(k+.5)/n):.0f},{cy+r*math.sin(a0+2*math.pi*(k+.5)/n):.0f} Z', c, e=f'opacity="{op}"') for k in range(n))
def dots(x0, y0, x1, y1, st, r, c, op=.25): return ''.join(C(x+(st/2 if j % 2 else 0), y, r*(1-(y-y0)/(y1-y0+1)*.8), c, f'opacity="{op}"') for j, y in enumerate(range(y0, y1, st)) for x in range(x0, x1, st))
INK = '#1b1024'
ART = {}
def art(w, h):
    def d(f): ART[f.__name__] = (w, h, f); return f
    return d

# ---------------------------------------------------------------- characters
def flamingo():
    return (P('M-6,40 L-10,150 L-26,158 M-10,150 L6,158', s='#ff9a3d', w=7)
        + P('M22,38 L22,120', s='#8a5a2c', w=11) + R(12, 118, 20, 42, '#a8743a', 4) + P('M10,132 L34,132', s='#5b3a1c', w=4)
        + P('M-70,10 C-60,-34 10,-44 48,-8 C62,8 88,8 98,2 C84,44 20,62 -20,54 C-50,48 -74,34 -70,10 Z', '#ff5fa2', INK, 6)
        + P('M-14,-2 C10,-18 44,-10 62,14 C40,34 6,34 -14,-2 Z', '#ff8fc0', INK, 5)
        + P('M-58,4 C-104,-40 -30,-74 -48,-118 C-56,-140 -92,-138 -92,-112', s=INK, w=34) + P('M-58,4 C-104,-40 -30,-74 -48,-118 C-56,-140 -92,-138 -92,-112', s='#ff5fa2', w=23)
        + P('M-104,-116 C-122,-112 -126,-92 -116,-78 C-108,-88 -98,-92 -84,-96 Z', '#fff1d8', INK, 5) + P('M-119,-92 C-122,-86 -119,-80 -116,-78 C-112,-83 -108,-86 -104,-89 Z', INK)
        + P('M-104,-124 L-60,-128 L-62,-112 C-72,-102 -80,-106 -82,-116 C-86,-104 -98,-102 -102,-112 Z', INK) + P('M-98,-119 L-90,-111 M-76,-121 L-68,-113', s='#8fe9ff', w=3))
def owl():
    return (P('M-70,90 C-96,20 -84,-50 -66,-84 L-34,-66 L34,-66 L66,-84 C84,-50 96,20 70,90 Z', '#7a4fc9', INK, 7)
        + P('M-44,90 C-58,40 -40,4 0,4 C40,4 58,40 44,90 Z', '#c9b2ff') + ''.join(P(f'M{x-10},{y} Q{x},{y+12} {x+10},{y}', s='#7a4fc9', w=5) for y in (32, 54, 74) for x in ((-20, 0, 20) if y != 54 else (-28, -9, 10, 29)))
        + C(-30, -26, 31, '#fff4d0', f'stroke="{INK}" stroke-width="6"') + C(30, -26, 31, '#fff4d0', f'stroke="{INK}" stroke-width="6"')
        + P('M-61,-26 A31,31 0 0 1 1,-26 Z', '#5d38a3') + P('M-1,-26 A31,31 0 0 1 61,-26 Z', '#5d38a3') + C(-28, -17, 10, INK) + C(32, -17, 10, INK) + C(-25, -20, 3, '#fff') + C(35, -20, 3, '#fff')
        + P('M-10,-6 L10,-6 L0,16 Z', '#ffb02e', INK, 5) + P('M-40,92 L-40,104 M-28,92 L-28,104 M28,92 L28,104 M40,92 L40,104', s='#ffb02e', w=8)
        + P('M72,18 C104,8 116,-18 108,-40', s=INK, w=24) + P('M72,18 C104,8 116,-18 108,-40', s='#7a4fc9', w=13) + P('M88,-72 L128,-72 L108,-46 Z', '#8fe9ff', INK, 5) + P('M108,-46 L108,-26 M96,-26 L120,-26', s='#e8fbff', w=5) + C(116, -74, 6, '#6cff7a'))
def octo(c='#ff5a4d', hi='#ff9a7d'):
    legs = ''.join(P(d, s=INK, w=31)+P(d, s=c, w=20) for d in ('M-44,30 C-80,60 -120,40 -124,8 C-126,-10 -108,-16 -102,-4', 'M-26,42 C-40,90 -86,96 -104,78', 'M-4,46 C-6,92 -30,104 -46,100', 'M14,46 C20,90 44,104 62,98', 'M32,40 C54,84 92,90 108,70', 'M46,28 C84,50 116,20 122,-14'))
    return (legs + P('M-60,20 C-80,-90 80,-90 60,20 C54,56 -54,56 -60,20 Z', c, INK, 7) + P('M-38,-34 C-26,-54 -6,-58 6,-56', s=hi, w=9)
        + C(-20, 0, 17, '#fff', f'stroke="{INK}" stroke-width="5"') + C(22, 0, 17, '#fff', f'stroke="{INK}" stroke-width="5"') + C(-16, 3, 8, INK) + C(26, 3, 8, INK) + P('M-14,28 Q2,40 18,28', s=INK, w=5)
        + P('M112,-30 L176,-112 M126,-20 L196,-98', s='#ffd58a', w=7))
def peach():
    return (P('M0,-54 C-30,-84 -100,-66 -100,4 C-100,70 -40,100 0,100 C40,100 100,70 100,4 C100,-66 30,-84 0,-54 Z', 'url(#pch)', INK, 7) + P('M0,-54 C-14,-20 -16,24 -2,58', s='#d9542f', w=7)
        + P('M4,-58 C20,-104 66,-104 84,-84 C66,-58 30,-52 4,-58 Z', '#3fc46a', INK, 6) + P('M0,-56 L-6,-84', s='#6b4520', w=9)
        + P('M-84,-22 L84,-22 L80,0 C70,30 26,28 14,-6 L-14,-6 C-26,28 -70,30 -80,0 Z', INK) + P('M-64,-14 L-46,8 M34,-14 L52,8', s='#8fe9ff', w=6) + P('M-34,56 Q2,76 38,50', s=INK, w=7) + P('M38,50 L46,44', s=INK, w=7))
def gator():
    return (P('M-150,24 C-150,-10 -60,-24 -20,-34 C-10,-66 24,-66 30,-38 C70,-40 100,-10 96,40 L96,92 L-20,92 C-24,62 -40,56 -60,54 L-140,50 C-150,46 -152,34 -150,24 Z', '#46c064', INK, 7)
        + P('M-138,28 L-126,42 L-114,26 L-102,40 L-90,24 L-78,39 L-66,22 L-54,38 L-42,22', '#fff', INK, 5) + P('M-146,28 C-100,24 -60,22 -20,18', s=INK, w=6)
        + C(6, -40, 14, '#fff6c4', f'stroke="{INK}" stroke-width="5"') + C(2, -38, 6, INK) + C(-134, 6, 4, INK) + P('M-122,40 L-112,40', s='#ffc53a', w=9)
        + P('M20,92 L36,56 L54,92 Z', '#fff', INK, 4) + P('M36,60 L30,92 L42,92 Z', '#ff3a6b') + P('M-26,-60 L56,-66 L48,-92 L-10,-88 Z', '#2b2440', INK, 6) + P('M-52,-56 L78,-66', s='#2b2440', w=12) + P('M-20,-66 L52,-72', s='#ff3a6b', w=7))
def moonface():
    return C(0, 0, 100, '#ffe28a')+C(-34, -30, 14, '#f3c65c')+C(40, 28, 20, '#f3c65c')+C(-20, 50, 10, '#f3c65c')

# ---------------------------------------------------------------- billboards
@art(1024, 512)
def bb_tequila():
    return ('<defs>'+grad('s', (0, '#3b1060'), (.45, '#d8306e'), (.75, '#ff8a3c'), (1, '#ffd25a'))+grad('b', (0, '#fff3c0'), (1, '#e89a2a'), x2=1, y2=0)+'</defs>' + R(0, 0, 1024, 512, 'url(#s)')
        + C(300, 330, 170, '#ffe27a') + ''.join(R(120, 330+k*26, 360, 6+k*3, '#ff8a3c') for k in range(6)) + P('M0,430 Q180,380 380,430 T780,420 T1024,430 L1024,512 L0,512 Z', '#4a1747') + P('M0,470 Q260,430 520,470 T1024,466 L1024,512 L0,512 Z', '#2c0d33')
        + ''.join(T(x, 440, s, P('M0,0 L0,-120 M0,-50 C-34,-50 -34,-60 -34,-90 M0,-34 C30,-34 30,-46 30,-72', s='#1d5a45', w=24)) for x, s in ((60, 1.1), (520, .8), (980, 1.0)))
        + T(300, 292, 1.18, flamingo()) + T(860, 300, 1.0, P('M-24,-190 L24,-190 L24,-120 C24,-96 66,-84 66,-40 L66,150 L-66,150 L-66,-40 C-66,-84 -24,-96 -24,-120 Z', 'url(#b)', INK, 8), R(-30, -214, 60, 30, '#8a2448', 6, f'stroke="{INK}" stroke-width="7"'), R(-62, -20, 124, 120, '#fff3dc', 0, f'stroke="{INK}" stroke-width="5"'), T(4, 40, .42, flamingo()), P('M-46,-50 L-46,-28', s='#fff', w=8), r=9)
        + logo('LAST LEGS', 640, 120, 92, '#fff3c4', 19, INK, 13, '#7a1048', arc=.22, grow=.25, w=430) + R(505, 192, 250, 50, '#7a1048', 25) + logo('TEQUILA', 630, 217, 25, '#ffd25a', 17, gap=34))
@art(1024, 512)
def bb_owl():
    return ('<defs>'+grad('n', (0, '#0c1040'), (1, '#4a2a8a'))+rad('g', (0, '#ffe9a0', .8), (1, '#ffe9a0', 0))+'</defs>' + R(0, 0, 1024, 512, 'url(#n)')
        + ''.join(C(random.Random(k).randint(0, 1024), random.Random(k+99).randint(0, 300), 2+k % 3, '#fff', 'opacity=".8"') for k in range(60)) + C(250, 230, 300, 'url(#g)') + T(250, 230, 1.75, moonface())
        + P('M20,408 C160,380 330,420 500,392', s='#2a1530', w=30) + P('M400,402 C450,380 470,350 500,340', s='#2a1530', w=12) + T(250, 262, 1.36, owl())
        + logo('NIGHT OWL', 735, 150, 96, '#ffe28a', 18, INK, 12, '#ff3a9d', w=470, slant=.12) + logo('MOTEL', 735, 268, 66, '#8fe9ff', 13, gap=50, edge=INK, ew=9)
        + P('M560,330 L910,330', s='#ff3a9d', w=5) + logo('BY THE HOUR. NO JUDGEMENT.', 735, 366, 25, '#fff', 14, gap=24)
        + R(585, 410, 300, 56, '#ff3a9d', 28) + T(620, 438, .5, P('M0,-26 L0,26 M0,0 L50,0 L50,26 M12,-12 L26,-12', s='#fff', w=9)) + T(735, 438, .42, P('M0,28 C-46,0 -40,-36 -14,-36 C-4,-36 0,-28 0,-22 C0,-28 4,-36 14,-36 C40,-36 46,0 0,28 Z', '#fff')) + T(840, 438, .5, P('M-24,-22 L24,-22 L0,4 L0,26 M-16,26 L16,26 L0,26 L0,4 Z', s='#fff', w=8)))
@art(1024, 512)
def bb_noodle():
    return ('<defs>'+grad('q', (0, '#ffcf3d'), (1, '#ff8a2b'))+'</defs>' + R(0, 0, 1024, 512, 'url(#q)') + rays(700, 330, 900, 18, '#fff2a8', .35) + dots(0, 0, 1024, 200, 34, 9, '#e0561f', .22)
        + P('M440,300 L980,300 C970,430 880,500 710,500 C540,500 450,430 440,300 Z', '#c81e3a', INK, 10) + P('M470,360 Q710,410 952,360', s='#fff', w=9) + ''.join(P(f'M{x},384 l14,0 l0,14 l-22,0 l0,-26 l36,0', s='#fff', w=5) for x in range(530, 900, 62))
        + E(710, 300, 272, 40, '#7a2a14', f'stroke="{INK}" stroke-width="10"') + ''.join(P(f'M{490+k*38},300 q20,-34 40,0 t40,0', s='#ffe59a', w=11) for k in range(11)) + T(700, 210, 1.35, octo()) + E(560, 300, 44, 22, '#fff', f'stroke="{INK}" stroke-width="6"') + E(560, 298, 20, 11, '#ffb02e') + P('M820,296 l60,-24 l16,26 l-60,20 Z', '#3fae5a', INK, 5)
        + logo('SLIPPERY', 240, 150, 92, '#c81e3a', 21, '#fff', 11, INK, w=390, slant=.16) + logo('NOODLE', 240, 270, 100, '#fff', 21, '#c81e3a', 11, INK, w=360, slant=.16)
        + R(70, 360, 340, 62, INK, 31) + logo('EIGHT ARMS. NO WAITING.', 240, 391, 24, '#ffcf3d', 15, gap=22, w=290))
@art(1024, 512)
def bb_peach():
    return ('<defs>'+grad('k', (0, '#ff4f9a'), (1, '#8a1f8f'))+'<radialGradient id="pch" cx=".35" cy=".3"><stop offset="0" stop-color="#ffd9a0"/><stop offset=".6" stop-color="#ff9a5a"/><stop offset="1" stop-color="#f0603a"/></radialGradient></defs>' + R(0, 0, 1024, 512, 'url(#k)') + rays(280, 270, 900, 22, '#ffb0d8', .22)
        + C(280, 270, 216, 'none', 'stroke="#ffd25a" stroke-width="10"') + ''.join(C(280+216*math.cos(k*math.pi/16), 270+216*math.sin(k*math.pi/16), 9, '#fff6cf') for k in range(32)) + T(280, 262, 1.5, peach())
        + logo('THE CHEEKY', 740, 104, 56, '#fff', 15, INK, 11, w=400, slant=.12) + logo('PEACH', 740, 250, 132, '#ffd25a', 22, INK, 12, '#5a0f5f', w=440, slant=.12, inline='#fff')
        + P('M560,350 L920,350', s='#fff', w=4) + logo('COCKTAILS & REGRET', 740, 386, 30, '#fff', 14, gap=26, w=360) + T(620, 446, .6, P('M-34,-30 L34,-30 L0,12 Z M0,12 L0,40 M-20,40 L20,40', s='#ffd25a', w=8)) + T(740, 446, .6, P('M-34,-30 L34,-30 L0,12 Z M0,12 L0,40 M-20,40 L20,40', s='#ffd25a', w=8)) + T(860, 446, .6, P('M-34,-30 L34,-30 L0,12 Z M0,12 L0,40 M-20,40 L20,40', s='#ffd25a', w=8), r=70))
@art(1024, 512)
def bb_gator():
    return ('<defs>'+grad('t', (0, '#12b0a6'), (1, '#0a4a66'))+'</defs>' + R(0, 0, 1024, 512, 'url(#t)') + dots(420, 0, 1024, 512, 40, 13, '#9ff5e4', .14) + R(0, 432, 1024, 80, '#ffc53a') + ''.join(P(f'M{x},432 l40,0 l-60,80 l-40,0 Z', INK) for x in range(20, 1080, 90))
        + T(260, 282, 1.6, gator()) + logo('SNAPPY', 720, 118, 112, '#ffc53a', 22, INK, 13, '#0a2a3a', w=470, arc=.12, grow=.2) + logo('BAIL BONDS', 720, 246, 62, '#fff', 15, INK, 10, w=440)
        + R(540, 312, 360, 62, '#ff3a6b', 10, f'stroke="{INK}" stroke-width="7"') + logo('WE WAIT UP FOR YOU', 720, 343, 25, '#fff', 15, gap=22, w=310)
        + T(945, 330, .8, C(0, -24, 32, 'none', 'stroke="#dfe8ff" stroke-width="12"') + C(26, 38, 32, 'none', 'stroke="#dfe8ff" stroke-width="12"') + P('M8,4 L16,12', s='#dfe8ff', w=10)))
@art(1024, 512)
def bb_rocket():
    return ('<defs>'+grad('u', (0, '#120a3a'), (1, '#5a1f9a'))+grad('r', (0, '#fff'), (1, '#b9c4e8'), x2=1, y2=0)+'</defs>' + R(0, 0, 1024, 512, 'url(#u)') + ''.join(C(random.Random(k*7).randint(0, 1024), random.Random(k*3+5).randint(0, 512), 2+k % 4, '#fff', 'opacity=".7"') for k in range(80))
        + C(900, 470, 190, '#ff6a3d') + E(900, 470, 300, 44, 'none', 'stroke="#ffd25a" stroke-width="16" transform="rotate(-16 900 470)"') + C(840, 410, 26, '#d8482a') + C(950, 390, 18, '#d8482a')
        + T(270, 250, 1.55, P('M-34,70 L-20,150 L0,112 L20,150 L34,70 Z', '#ffc53a', INK, 6) + P('M-18,74 L0,116 L18,74 Z', '#ff4a2a') + P('M-34,10 L-76,84 L-32,68 Z M34,10 L76,84 L32,68 Z', '#ff3a6b', INK, 6) + P('M0,-140 C44,-100 48,-10 34,72 L-34,72 C-48,-10 -44,-100 0,-140 Z', 'url(#r)', INK, 7) + P('M0,-140 C20,-122 32,-98 37,-72 L-37,-72 C-32,-98 -20,-122 0,-140 Z', '#ff3a6b', INK, 6) + C(0, -28, 21, '#46d7ff', f'stroke="{INK}" stroke-width="7"') + P('M-9,-32 Q0,-42 9,-34', s='#fff', w=4), r=32)
        + logo('BLAST OFF', 700, 140, 110, '#fff', 21, '#ff3a6b', 11, INK, w=500, slant=.22, inline='#ffc53a') + logo('ENERGY GOO', 700, 258, 58, '#8dff6a', 16, INK, 10, w=400, slant=.22) + R(545, 318, 250, 46, '#ffc53a', 23) + logo('PROBABLY LEGAL', 670, 341, 21, INK, 16, gap=22, w=205))
@art(1024, 512)
def bb_dentist():
    return ('<defs>'+grad('m', (0, '#d6fff2'), (1, '#69dcd0'))+'</defs>' + R(0, 0, 1024, 512, 'url(#m)') + rays(260, 260, 900, 20, '#ffffff', .4)
        + T(260, 262, 1.75, P('M-60,-90 C-30,-108 -14,-88 0,-88 C14,-88 30,-108 60,-90 C96,-66 72,-10 62,22 C54,58 50,100 32,98 C14,94 20,34 0,34 C-20,34 -14,94 -32,98 C-50,100 -54,58 -62,22 C-72,-10 -96,-66 -60,-90 Z', '#fff', INK, 7) + C(-24, -30, 12, INK) + P('M10,-32 L38,-28', s=INK, w=8) + P('M-34,2 Q0,30 34,0 Z', '#c81e3a', INK, 6) + R(6, 6, 13, 13, '#ffc53a') + P('M-58,-62 L-40,-80', s='#a8ece4', w=9))
        + ''.join(T(x, y, s, P('M0,-30 L6,-6 L30,0 L6,6 L0,30 L-6,6 L-30,0 L-6,-6 Z', '#ffc53a', INK, 4)) for x, y, s in ((440, 90, 1.1), (90, 120, .8), (430, 400, .7)))
        + logo('GOLD RUSH', 730, 150, 100, '#ffc53a', 21, INK, 12, '#1f8a80', w=480, arc=.1) + logo('DENTAL', 730, 268, 74, '#1a5f74', 15, gap=40, w=360) + R(560, 340, 340, 56, INK, 28) + logo('WALK IN. FLOAT OUT.', 730, 368, 24, '#d6fff2', 15, gap=24, w=290))
@art(1024, 512)
def bb_skull():
    fl = ''.join(T(x, y, s, *[E(0, -17, 10, 15, c, f'transform="rotate({a})" stroke="{INK}" stroke-width="3"') for a in range(0, 360, 60)], C(0, 0, 9, '#ffc53a')) for x, y, s, c in ((120, 118, 1.5, '#ff3a6b'), (200, 74, 1.8, '#ff8a2b'), (290, 66, 1.9, '#ff3a9d'), (378, 96, 1.6, '#46d7ff')))
    return (R(0, 0, 1024, 512, '#15121f') + ''.join(P(f'M{x},0 L{x-300},512', s='#241d38', w=26) for x in range(0, 1400, 80))
        + T(250, 270, 1.8, P('M-46,60 C-96,30 -92,-90 0,-92 C92,-90 96,30 46,60 L42,96 L-42,96 Z', '#fff4e0', INK, 6) + ''.join(P(f'M{x},66 L{x},94', s=INK, w=4) for x in (-22, 0, 22)) + C(-34, -10, 24, '#ff3a6b') + C(34, -10, 24, '#46d7ff') + C(-34, -10, 14, INK) + C(34, -10, 14, INK) + P('M0,14 L-11,36 L11,36 Z', INK) + P('M-10,-56 C-20,-72 0,-76 0,-62 C0,-76 20,-72 10,-56 L0,-44 Z', '#ff3a6b')) + fl
        + logo('BAD IDEA', 730, 160, 116, '#ff3a6b', 21, '#fff4e0', 9, '#46d7ff', w=490) + logo('TATTOO', 730, 292, 84, '#fff4e0', 16, gap=34, w=400) + P('M540,372 L920,372', s='#ffc53a', w=5) + logo('SPELLING NOT GUARANTEED', 730, 408, 25, '#ffc53a', 14, gap=22, w=380))

# ---------------------------------------------------------------- blade signs (tall, both faces)
def blade(c1, c2, trim, icon, word, wc, edge):
    n = len(word); step = min(88, 470/n); y0 = 250+(470-step*n)/2+step/2
    return ('<defs>'+grad('v', (0, c1), (1, c2))+'</defs>' + R(0, 0, 256, 768, 'url(#v)') + R(12, 12, 232, 744, 'none', 26, f'stroke="{trim}" stroke-width="7"') + R(26, 26, 204, 716, 'none', 18, f'stroke="{trim}" stroke-width="2.5"')
        + icon + ''.join(logo(ch, 128, y0+k*step, step*.68, wc, 20, edge, 11) for k, ch in enumerate(word)))
@art(256, 768)
def bl_ramen(): return blade('#d3202f', '#7a0f2a', '#ffd25a', T(128, 140, .68, P('M-90,10 L90,10 C86,66 50,92 0,92 C-50,92 -86,66 -90,10 Z', '#fff4e0', INK, 7), P('M-70,8 q18,-34 36,0 t36,0 t36,0 t32,0', s='#ffd25a', w=12), P('M20,-4 L96,-86 M40,0 L112,-74', s='#ffd58a', w=9), P('M-40,-34 q-16,-18 0,-34 q14,-16 0,-32 M-4,-34 q-16,-18 0,-34 q14,-16 0,-32', s='#fff', w=8)), 'SLURP', '#ffd25a', INK)
@art(256, 768)
def bl_hotel(): return blade('#1a2a7a', '#0b1138', '#46d7ff', T(128, 142, .8, C(0, 0, 74, '#ffe28a') + C(30, -16, 64, '#1a2a7a') + P('M44,-34 l6,14 l14,6 l-14,6 l-6,14 l-6,-14 l-14,-6 l14,-6 Z', '#fff')), 'SNOOZE', '#fff', '#ff3a9d')
@art(256, 768)
def bl_pins(): return blade('#ff8a2b', '#c8321e', '#fff4e0', T(128, 140, .72, C(-30, 30, 62, '#2a2350', f'stroke="{INK}" stroke-width="7"') + C(-44, 10, 8, '#8fe9ff') + C(-22, 4, 8, '#8fe9ff') + C(-30, 26, 8, '#8fe9ff') + P('M40,92 L74,92 C88,56 82,36 70,16 C62,2 72,-14 70,-32 C66,-56 48,-56 44,-32 C42,-14 52,2 44,16 C32,36 26,56 40,92 Z', '#fff', INK, 7) + P('M45,-8 L69,-8', s='#ff3a6b', w=7)), 'SPLITS', '#fff', INK)
@art(256, 768)
def bl_eye(): return blade('#4a1f8a', '#1c0d44', '#ff8fe0', rays(128, 140, 110, 16, '#ffd25a', .5) + T(128, 140, .85, P('M-92,0 Q0,-84 92,0 Q0,84 -92,0 Z', '#fff', INK, 7) + C(0, 0, 37, '#1fc7b8') + C(0, 0, 17, INK) + C(12, -12, 7, '#fff')), 'PSYCHIC', '#ffd25a', INK)
@art(256, 768)
def bl_jazz(): return blade('#0f6a5a', '#06302e', '#ffc53a', T(128, 142, .8, P('M-46,-80 L-22,-84 C-14,-40 -30,10 -20,44 C-12,72 30,70 34,40 L38,14 L84,-6 C80,64 50,98 0,96 C-52,92 -62,50 -52,6 C-46,-20 -42,-50 -46,-80 Z', '#ffc53a', INK, 7) + ''.join(C(-33+k, y, 6, INK) for k, y in ((0, -40), (-3, -16), (-6, 8), (-4, 32))) + P('M-46,-80 L-70,-92', s=INK, w=9)), 'SMOKY', '#fff4e0', INK)
@art(256, 768)
def bl_arcade(): return blade('#120a2e', '#3a0f6a', '#42ff7c', T(128, 146, .95, P('M-66,60 L66,60 L54,16 L-54,16 Z', '#46d7ff', INK, 7) + P('M-14,18 L4,-40', s=INK, w=20) + P('M-14,18 L4,-40', s='#dfe8ff', w=9) + C(8, -54, 25, '#ff3a6b', f'stroke="{INK}" stroke-width="7"') + C(0, -62, 7, '#ffb0c8') + E(-14, 20, 20, 7, INK) + C(24, 32, 10, '#ffc53a', f'stroke="{INK}" stroke-width="4"') + C(42, 42, 8, '#42ff7c', f'stroke="{INK}" stroke-width="4"')), 'PIXELS', '#ff3a9d', '#46d7ff')
@art(256, 768)
def bl_pawn(): return blade('#ffc53a', '#e07a1a', '#2a1530', T(128, 136, .9, P('M-70,-50 L70,-50 M-46,-50 L-46,-20 M46,-50 L46,-20 M0,-50 L0,14', s='#2a1530', w=8) + ''.join(C(x, y, 30, '#fff2b0', 'stroke="#2a1530" stroke-width="7"') for x, y in ((-46, 8), (46, 8), (0, 44)))), 'UNCLE', '#2a1530', '#fff2b0')

# ---------------------------------------------------------------- shop windows, lit from inside
def room(wall, floor, light, body, back=''):
    return ('<defs>'+grad('w', (0, wall[0]), (1, wall[1]))+rad('l', (0, light, .85), (1, light, 0))+'</defs>' + R(0, 0, 1024, 384, 'url(#w)') + back + P('M0,310 L1024,310 L1024,384 L0,384 Z', floor)
        + ''.join(E(x, 30, 210, 170, 'url(#l)') for x in (170, 512, 854)) + ''.join(R(x-46, 0, 92, 10, '#fffbe8', 4) for x in (170, 512, 854)) + body)
def man(x, y, s, c='#241a33'): return T(x, y, s, C(0, -118, 22, c) + P('M-34,0 L-30,-76 Q0,-104 30,-76 L34,0 Z', c))
def shelf(x0, x1, y, seed, cols, c='#4a2c1a'):
    r = random.Random(seed); o = R(x0, y, x1-x0, 8, c); x = x0+6
    while x < x1-26:
        w = r.randint(14, 24); h = r.randint(38, 64); f = r.choice(cols); o += R(x, y-h*.7, w, h*.7, f, 3)+R(x+w*.32, y-h, w*.36, h*.34, f, 2)+R(x+2, y-h*.42, w-4, h*.2, '#fff6dc', 1); x += w+r.randint(3, 9)
    return o
@art(1024, 384)
def sh_bottles(): return room(('#ffcf87', '#d9803a'), '#6b3a22', '#fff3c4', shelf(30, 994, 120, 1, ['#2f7d4a', '#b8322a', '#d8a02a', '#5a2f7a', '#2a6a9a'])+shelf(30, 994, 205, 2, ['#2f7d4a', '#b8322a', '#d8a02a', '#5a2f7a', '#7a4a22'])+shelf(30, 994, 288, 3, ['#2f7d4a', '#b8322a', '#d8a02a', '#2a6a9a', '#7a4a22'])+man(700, 384, 1.5)+R(0, 330, 420, 54, '#4a2414')+R(0, 322, 430, 12, '#8a5030'))
@art(1024, 384)
def sh_ramen(): return room(('#ffe0a0', '#ff9d4a'), '#7a2f1a', '#fff3c4', ''.join(P(f'M{x},40 L{x},76', s='#5a1a14', w=4)+E(x, 108, 40, 34, '#e0302a')+R(x-22, 72, 44, 8, '#2a1410')+R(x-22, 138, 44, 8, '#2a1410') for x in (120, 330, 690, 900))+P('M430,60 L594,60 L594,150 L430,150 Z', '#fff6e0', '#5a1a14', 6)+T(512, 105, .3, octo())+man(512, 300, 1.25, '#fff')+T(512, 152, 1, P('M-30,-10 L30,-10 L26,-34 L-26,-34 Z', '#fff', '#c8b89a', 3))+R(0, 288, 1024, 96, '#8a2f1e')+R(0, 280, 1024, 14, '#ffcf87')+''.join(man(x, 384, 1.15) for x in (190, 330, 760, 900))+''.join(P(f'M{x-26},262 L{x+26},262 Q{x+20},282 {x},282 Q{x-20},282 {x-26},262 Z', '#fff') for x in (120, 420, 620, 830)))
@art(1024, 384)
def sh_laundry(): return room(('#d8fbff', '#8fd8e8'), '#e8f4f6', '#ffffff', ''.join(R(x, 150, 118, 170, '#f7fbff', 8, 'stroke="#7aa8b8" stroke-width="4"')+R(x+10, 158, 98, 18, '#b9d8e4', 4)+C(x+94, 167, 5, '#ff3a6b')+C(x+59, 246, 43, '#dfe8f0', 'stroke="#7f98a8" stroke-width="7"')+C(x+59, 246, 34, '#2a6a9a')+P(f'M{x+32},{250} q14,-26 30,-4 t26,-6 l-4,24 q-24,18 -46,0 Z', c) for x, c in zip(range(26, 1000, 124), ('#ff8a2b', '#ff3a9d', '#ffd25a', '#8dff6a', '#fff', '#ff3a6b', '#b45cff', '#ffd25a')))+T(512, 78, 1, logo('SPIN CITY', 0, 0, 50, '#1f7fae', 18, '#fff', 9, gap=22))+man(660, 384, 1.35))
@art(1024, 384)
def sh_records(): return room(('#5a2a7a', '#2a1440'), '#1a0d28', '#ff8fe0', ''.join(R(40+k*122, 60, 92, 92, c)+C(86+k*122, 106, 34, '#15101c')+C(86+k*122, 106, 12, c) for k, c in enumerate(('#ff3a6b', '#46d7ff', '#ffc53a', '#42ff7c', '#ff8a2b', '#b45cff', '#fff4e0', '#ff3a9d')))+''.join(R(20+j*340, 230, 310, 110, '#7a4a2a', 4)+''.join(R(30+j*340+i*14, 206+(i*7 % 11), 10, 60, ('#ff3a6b', '#46d7ff', '#ffc53a', '#fff4e0', '#42ff7c')[(i*3+j) % 5]) for i in range(21))+R(20+j*340, 254, 310, 86, '#8f5a34', 4) for j in range(3))+man(420, 384, 1.4)+man(560, 384, 1.25, '#1a1024'))
@art(1024, 384)
def sh_arcade(): return room(('#2a1060', '#0f0830'), '#1b0f44', '#7a5aff', ''.join(P(f'M{x},340 L{x},110 L{x+22},80 L{x+104},80 L{x+104},340 Z', c)+R(x+16, 122, 80, 70, '#0a0a18', 4)+R(x+16, 90, 80, 24, '#fff4c0', 3)+''.join(R(x+22+(i*17) % 64, 130+(i*23) % 52, 9, 7, d) for i in range(7))+P(f'M{x+8},214 L{x+100},214 L{x+108},236 L{x+2},236 Z', '#2a2350')+C(x+34, 222, 6, '#ff3a6b')+C(x+62, 224, 5, '#ffc53a')+C(x+78, 224, 5, '#42ff7c') for x, c, d in zip(range(30, 980, 122), ('#ff3a6b', '#46d7ff', '#ffc53a', '#b45cff', '#42ff7c', '#ff8a2b', '#ff3a9d', '#4a86ff'), ('#42ff7c', '#ffc53a', '#ff3a9d', '#46d7ff', '#fff', '#42ff7c', '#ffc53a', '#ff3a6b')))+man(214, 384, 1.35)+man(706, 384, 1.35))
@art(1024, 384)
def sh_pawn(): 
    g = lambda c: P('M-10,-110 L10,-110 L10,-20 L-10,-20 Z', '#6b3f1f')+P('M-6,-22 C-54,-34 -52,14 -36,26 C-56,60 -30,88 0,88 C30,88 56,60 36,26 C52,14 54,-34 6,-22 Z', c, '#2a1530', 5)+C(0, 34, 14, '#2a1530')+R(-16, 62, 32, 8, '#2a1530')
    return room(('#ffe7b0', '#e8b45a'), '#7a5230', '#fff6d0', ''.join(T(x, 130, .95, g(c)) for x, c in ((110, '#d8482a'), (230, '#2a6a9a'), (350, '#ffc53a')))+''.join(C(x, 90, 34, '#fff', 'stroke="#8a5a2a" stroke-width="8"')+P(f'M{x},90 L{x},68 M{x},90 L{x+14},98', s='#2a1530', w=5) for x in (490, 590, 690))+T(850, 120, 1, R(-96, -70, 192, 140, '#3a2c50', 12)+R(-80, -56, 126, 112, '#9fe8d8', 8)+C(70, -30, 10, '#ffc53a')+C(70, 6, 10, '#ffc53a')+P('M-20,-70 L-50,-110 M0,-70 L34,-112', s='#3a2c50', w=6))+R(420, 250, 584, 90, '#bfe8f4', 4, 'opacity=".75" stroke="#7a5230" stroke-width="6"')+''.join(P(f'M{x-16},300 A16,16 0 1 1 {x+16},300', s='#ffb81f', w=6)+P(f'M{x-9},282 L{x+9},282 L{x},270 Z', '#e8fbff', '#46a8d8', 3) for x in range(460, 990, 58))+man(700, 252, .9))
@art(1024, 384)
def sh_barber(): return room(('#e8f6ff', '#a8c8e0'), '#d8d8e8', '#ffffff', ''.join(C(x, 118, 62, '#cfe8f4', 'stroke="#c8963a" stroke-width="8"')+P(f'M{x-34},92 L{x-4},140', s='#fff', w=8) for x in (200, 420, 640))+''.join(T(x, 330, 1, R(-46, -96, 92, 60, '#c8202f', 12)+R(-40, -140, 80, 50, '#c8202f', 12)+R(-56, -72, 14, 34, '#d8dce8', 4)+R(42, -72, 14, 34, '#d8dce8', 4)+R(-9, -38, 18, 40, '#9aa0b4')+E(0, 6, 40, 9, '#7a8094')) for x in (200, 420, 640))+man(420, 290, .95)+man(520, 384, 1.35)+T(880, 60, 1, R(-34, 0, 68, 230, '#fff', 30, 'stroke="#8a93a8" stroke-width="6"')+''.join(P(f'M-31,{y+40} L31,{y} L31,{y+20} L-31,{y+60} Z', c) for y, c in zip(range(4, 180, 28), ('#e0302a', '#2a5ac8')*4))))
@art(1024, 384)
def sh_mannequin():
    fig = lambda c: C(0, -168, 18, '#f0d8cc')+P('M-9,-150 L9,-150 L9,-138 C34,-134 36,-96 24,-72 C36,-40 34,-20 26,0 L-26,0 C-34,-20 -36,-40 -24,-72 C-36,-96 -34,-134 -9,-138 Z', '#f0d8cc')+P('M-28,-128 C-10,-112 10,-112 28,-128 C32,-104 28,-86 24,-72 C36,-46 34,-26 30,-12 L0,2 L-30,-12 C-34,-26 -36,-46 -24,-72 C-28,-86 -32,-104 -28,-128 Z', c, INK, 3)+R(-4, 0, 8, 46, '#8a7a8a')+E(0, 48, 34, 8, '#8a7a8a')
    return room(('#ff9ac8', '#b8256a'), '#5a0f3a', '#ffe0f0', ''.join(P(f'M{x},0 Q{x+20},190 {x-6},384 L{x+44},384 Q{x+54},190 {x+34},0 Z', '#8a1448') for x in (0, 40, 950, 990))+''.join(T(x, 280, 1.15, fig(c)) for x, c in ((190, '#1b1024'), (400, '#e0203a'), (620, '#fff'), (830, '#7a2ac8')))+T(512, 40, 1, P('M-60,0 q30,-30 60,0 q30,-30 60,0 q-30,30 -60,6 q-30,24 -60,-6 Z', '#fff', INK, 3)), )

# ---------------------------------------------------------------- painted walls (GRIDLOCK): old adverts on brick, worn away by the weather
def painted(seed, wall, body, w=768, h=1024):
    r = random.Random(seed); o = body; bw, bh = 48, 20
    for j in range(h//bh+1):
        off = -24 if j % 2 else 0
        for i in range(w//bw+2):
            x, y = off+i*bw, j*bh
            edge = min(x, w-x, y, h-y)/150
            patch = .5+.5*math.sin(x*.011+seed)*math.sin(y*.013+seed*2)
            bare = r.random() < .035+.3*max(0, patch-.72)*2+max(0, .6-edge)*.75
            if bare: o += R(x+1, y+1, bw-2, bh-2, wall[r.randint(0, 2)], 1, f'opacity="{r.uniform(.6, 1):.2f}"')
            elif r.random() < .3: o += R(x+1, y+1, bw-2, bh-2, r.choice(('#000', '#fff')), 1, f'opacity="{r.uniform(.03, .13):.2f}"')
        o += R(0, y, w, 1.8, '#1d0f0c', 0, 'opacity=".5"') + ''.join(R(off+i*bw, y, 1.8, bh, '#1d0f0c', 0, 'opacity=".45"') for i in range(w//bw+2))
    for _ in range(9):   # (soot and rain down the wall)
        x = r.randint(20, w-60); o += R(x, r.randint(0, 300), r.randint(10, 46), r.randint(300, 800), '#140a08', 14, f'opacity="{r.uniform(.05, .13):.2f}"')
    return o
BRICK = ('#7a3426', '#6a2c21', '#87402e')
def rat():
    return (P('M70,120 C130,150 170,90 150,40 C140,10 170,-10 184,14', s=INK, w=20) + P('M70,120 C130,150 170,90 150,40 C140,10 170,-10 184,14', s='#e79a9a', w=9)
        + P('M-66,140 C-92,40 -60,-10 0,-10 C60,-10 92,40 66,140 Z', '#8d8796', INK, 8) + P('M-38,140 C-52,70 -34,30 0,30 C34,30 52,70 38,140 Z', '#cfc8cf')
        + C(-62, -108, 36, '#8d8796', f'stroke="{INK}" stroke-width="8"') + C(-62, -108, 20, '#e79a9a') + C(58, -112, 36, '#8d8796', f'stroke="{INK}" stroke-width="8"') + C(58, -112, 20, '#e79a9a')
        + P('M-66,-60 C-66,-116 60,-116 64,-60 C64,-24 30,10 -4,18 C-40,10 -66,-24 -66,-60 Z', '#8d8796', INK, 8) + C(-24, -62, 15, '#fff6e0', f'stroke="{INK}" stroke-width="5"') + C(24, -62, 15, '#fff6e0', f'stroke="{INK}" stroke-width="5"')
        + C(-20, -60, 7, INK) + C(28, -60, 7, INK) + P('M-44,-84 L-10,-76 M44,-86 L10,-76', s=INK, w=8) + E(-2, 2, 15, 11, '#e79a9a', f'stroke="{INK}" stroke-width="5"') + P('M-8,18 L-8,36 L6,36 L6,18 Z', '#fff6e0', INK, 4)
        + P('M-30,0 L-92,-8 M-30,8 L-90,18 M28,0 L90,-10 M28,8 L88,18', s=INK, w=3.5)
        + P('M-150,-40 L-14,64 L-128,104 Z', '#f0b43a', INK, 8) + P('M-158,-46 C-176,10 -160,74 -132,112 L-120,102 C-142,66 -152,12 -142,-34 Z', '#a8602a', INK, 7) + C(-112, 18, 13, '#c0331f') + C(-74, 44, 11, '#c0331f') + C(-112, 66, 12, '#c0331f')
        + P('M-20,64 L-16,92 L-28,80 Z', '#f0b43a') + C(-60, 74, 17, '#e79a9a', f'stroke="{INK}" stroke-width="6"') + P('M40,60 C64,64 70,84 58,98', s=INK, w=26) + P('M40,60 C64,64 70,84 58,98', s='#8d8796', w=13))
def pigeon():
    return (P('M40,60 L170,110 L150,140 L30,110 Z', '#5a6478', INK, 8) + P('M-30,128 L-34,176 M-34,176 L-62,182 M-34,176 L-14,184 M24,128 L28,176 M28,176 L0,182 M28,176 L50,184', s='#e0703a', w=9)
        + P('M-96,30 C-96,-30 -50,-60 -46,-110 C-44,-160 46,-160 40,-100 C40,-60 110,-20 100,60 C90,130 -80,150 -96,30 Z', '#8893a8', INK, 8) + P('M-52,-62 C-20,-40 20,-44 42,-70 C50,-40 40,-20 10,-14 C-30,-10 -60,-30 -52,-62 Z', '#3f8f78')
        + P('M-10,10 C40,-20 110,10 120,80 C70,100 0,80 -10,10 Z', '#6a7488', INK, 7) + P('M30,40 L92,66 M24,58 L80,82', s=INK, w=6) + C(-14, -112, 15, '#ff9a3d', f'stroke="{INK}" stroke-width="5"') + C(-17, -110, 6, INK) + P('M-34,-128 L4,-122', s=INK, w=9)
        + P('M-46,-108 L-82,-92 L-44,-84 Z', '#e8d9b0', INK, 6) + P('M-70,-88 L-138,-74', s=INK, w=23) + P('M-70,-88 L-136,-74', s='#7a4a24', w=12) + C(-140, -73, 8, '#ff6a2a') + P('M-146,-92 C-170,-120 -130,-134 -152,-168 C-164,-190 -140,-204 -146,-222', s='#d9d2c4', w=9)
        + P('M-62,-142 L56,-150 L50,-166 L34,-166 L28,-214 L-36,-210 L-34,-162 L-60,-160 Z', '#2b2430', INK, 6) + P('M-34,-172 L32,-176', s='#c0331f', w=12))
def mug():
    return (P('M92,-40 C160,-50 160,60 84,56', s=INK, w=40) + P('M92,-40 C160,-50 160,60 84,56', s='#efe6d2', w=23) + P('M-100,-80 L100,-80 L84,110 C80,130 -80,130 -84,110 Z', '#efe6d2', INK, 9) + E(0, -80, 100, 24, '#3a1d10', f'stroke="{INK}" stroke-width="9"')
        + P('M-52,-14 L-20,-2 M52,-14 L20,-2', s=INK, w=11) + C(-32, 16, 13, INK) + C(32, 16, 13, INK) + P('M-34,66 Q0,44 34,66', s=INK, w=9) + P('M-46,28 q14,14 28,0 M18,28 q14,14 28,0', s='#a8763a', w=6)
        + ''.join(P(f'M{x},-120 C{x-30},-150 {x+30},-176 {x},-214', s='#efe6d2', w=13) for x in (-46, 0, 46)))
def fist():
    return (P('M-60,170 L-50,70 L60,70 L66,170 Z', '#efe6d2', INK, 9) + P('M-54,104 L62,104 M-56,132 L64,132', s='#c0331f', w=9)
        + P('M-90,60 C-120,0 -110,-100 -40,-116 C40,-134 112,-96 108,-20 C106,40 80,76 40,82 L-50,82 Z', '#c0331f', INK, 9) + P('M-90,20 C-140,10 -140,-60 -92,-64 C-60,-66 -50,-20 -30,-10', '#c0331f', INK, 9) + P('M-30,-88 C0,-100 40,-98 62,-80', s='#ef8a6a', w=11))
@art(768, 1024)
def pw_rat():
    return painted(3, BRICK, R(0, 0, 768, 1024, '#c99a4a') + rays(384, 470, 900, 22, '#e6c680', .5) + C(384, 480, 268, '#7f1f1a') + C(384, 480, 268, 'none', 'stroke="#efe0b8" stroke-width="12"') + T(400, 476, 1.62, rat())
        + logo('SEWER SLICE', 384, 130, 104, '#7f1f1a', 21, '#efe0b8', 10, w=650, arc=.1) + R(110, 846, 548, 82, '#7f1f1a', 10) + logo('FRESH ENOUGH', 384, 887, 44, '#efe0b8', 16, gap=24, w=480))
@art(768, 1024)
def pw_pigeon():
    return painted(5, BRICK, R(0, 0, 768, 1024, '#2f6a66') + R(40, 40, 688, 944, 'none', 20, 'stroke="#e8d6a4" stroke-width="12"') + E(384, 500, 290, 300, '#e8d6a4') + T(400, 506, 1.5, pigeon())
        + logo('COO BROS', 384, 132, 110, '#e8d6a4', 21, '#173634', 10, w=560) + logo('WE MOVE. YOU MOVE.', 384, 890, 44, '#e8d6a4', 16, gap=24, w=560))
@art(768, 1024)
def pw_mug():
    return painted(8, BRICK, R(0, 0, 768, 1024, '#8a2f22') + R(0, 560, 768, 464, '#d8b060') + E(384, 560, 330, 330, '#b8452e') + T(370, 590, 1.75, mug())
        + logo('MUD', 384, 890, 150, '#5a1c14', 23, '#f0e2bc', 11, w=430, gap=40) + P('M70,890 L150,890 M618,890 L698,890', s='#5a1c14', w=14))
@art(768, 1024)
def pw_fist():
    return painted(12, BRICK, R(0, 0, 768, 1024, '#d9cba4') + ''.join(P('M-34,-200 L0,-420 L34,-200 Z', '#d08a2e', e=f'transform="translate(384,500) rotate({a})"') for a in range(0, 360, 30)) + C(384, 500, 236, '#24405a') + T(384, 486, 1.5, fist())
        + logo('GLASS JAW', 384, 128, 112, '#24405a', 21, '#f3ead0', 10, w=600, slant=.12) + R(150, 852, 468, 78, '#c0331f', 10) + logo('BOXING CLUB', 384, 891, 44, '#f3ead0', 16, gap=24, w=400))

# ---------------------------------------------------------------- painted boards (daylight tracks)
def planks(c, w=640, h=400, n=4, frame='#5b3a22'):
    r = random.Random(5); o = R(0, 0, w, h, frame)
    for k in range(n):
        y = 18+k*(h-36)/n; o += R(18, round(y+2), w-36, round((h-36)/n-4), c)
        for _ in range(5):
            x = r.randint(30, w-160); o += P(f'M{x},{y+r.randint(12, 60):.0f} q40,{r.randint(-8, 8)} {r.randint(70, 130)},0', s='#000', w=3, e='opacity=".12"')
    return o+''.join(C(x, y, 7, '#2a1a10') for x in (32, w-32) for y in (34, h-34))
def crab():
    return (''.join(P(f'M{s*50},{20+k*14} q{s*34},{-14+k*6} {s*58},{20+k*8}', s=INK, w=17)+P(f'M{s*50},{20+k*14} q{s*34},{-14+k*6} {s*58},{20+k*8}', s='#e0402a', w=8) for s in (-1, 1) for k in range(3))
        + ''.join(P(f'M{s*56},-4 q{s*44},-10 {s*46},-52', s=INK, w=24)+P(f'M{s*56},-4 q{s*44},-10 {s*46},-52', s='#ff5a3a', w=13)+P(f'M{s*102},-52 q{s*-34},-20 {s*-14},-60 q{s*8},22 {s*20},24 q{s*4},-18 {s*22},-26 q{s*18},44 {s*-28},62 Z', '#ff5a3a', INK, 6) for s in (-1, 1))
        + E(0, 14, 74, 50, '#ff5a3a', f'stroke="{INK}" stroke-width="7"') + P('M-22,-30 L-26,-58 M22,-30 L26,-58', s=INK, w=9) + C(-27, -66, 15, '#fff', f'stroke="{INK}" stroke-width="5"') + C(27, -66, 15, '#fff', f'stroke="{INK}" stroke-width="5"') + C(-23, -64, 6, INK) + C(31, -64, 6, INK) + P('M-28,24 Q0,46 28,24', s=INK, w=6))
@art(640, 400)
def pb_crab(): return planks('#ffd873') + T(320, 218, 1.45, crab()) + ''.join(P(f'M{x},356 l34,0 l-16,-30 l-34,0 Z', '#fff', INK, 4) for x in (96, 176, 256, 336, 416, 496))
@art(640, 400)
def pb_sandbar():
    return planks('#7fd4e8') + P('M18,250 q50,-34 100,0 t100,0 t100,0 t100,0 t100,0 t104,0 L622,382 L18,382 Z', '#1f7fae') + P('M250,262 C262,170 330,110 392,96 C372,150 384,214 420,262 Z', '#4a5a72', INK, 9) + P('M222,268 q28,-18 56,0 M396,268 q28,-18 56,0', s='#fff', w=8) + P('M18,310 q50,-30 100,0 t100,0 t100,0 t100,0 t100,0 t104,0 L622,382 L18,382 Z', '#155f8a') + T(150, 140, 1, P('M0,-58 L62,48 L-62,48 Z', '#ffc53a', INK, 9), P('M0,-20 L0,14 M0,30 L0,32', s=INK, w=12)) + T(514, 326, .9, P('M-70,0 L60,0 L48,26 L-58,26 Z', '#ff3a6b', INK, 6), C(-10, -26, 15, '#ffd0a8', f'stroke="{INK}" stroke-width="5"'), P('M-22,-30 q12,-20 26,0', INK), P('M-10,-10 L-10,0 M-12,-6 L-40,-34 M-8,-6 L24,-34', s=INK, w=7))
# BOOM & SONS: the works' own pictures (the rules nobody keeps, the family, the score)
def tin(c, w=640, h=400, edge='#1b1a1e'):
    r = random.Random(9); o = R(0, 0, w, h, edge) + R(14, 14, w-28, h-28, c, 10)
    o += ''.join(C(x, y, 7, '#8d8a84', f'stroke="{INK}" stroke-width="3"') for x in (32, w-32) for y in (32, h-32))
    for _ in range(9):
        x, y = r.choice([(r.randint(14, w-30), r.choice([18, h-30])), (r.choice([18, w-34]), r.randint(20, h-40))])
        o += P(f'M{x},{y} q{r.randint(6, 20)},{r.randint(-8, 14)} {r.randint(18, 40)},{r.randint(0, 10)} q{r.randint(-12, 4)},{r.randint(14, 34)} {-r.randint(10, 26)},{r.randint(14, 30)} Z', '#7a4022', e='opacity=".75"') + P(f'M{x+8},{y+18} l{r.randint(-3, 3)},{r.randint(24, 70)}', s='#7a4022', w=5, e='opacity=".45"')
    return o
def bomb(body='#2a2d38', hi='#565c70', face='', fuse=True, spark=True):
    return ((P('M10,-92 C16,-128 52,-134 58,-106', s=INK, w=17) + P('M10,-92 C16,-128 52,-134 58,-106', s='#d8b070', w=8) if fuse else '') + (T(60, -104, 1, P('M0,-30 L8,-9 L30,-8 L12,5 L19,27 L0,13 L-19,27 L-12,5 L-30,-8 L-8,-9 Z', '#ffc53a', INK, 5), C(0, 0, 8, '#fff')) if fuse and spark else '')
        + R(-22, -100, 48, 26, '#8a8f9c', 5, f'stroke="{INK}" stroke-width="6"') + C(0, 0, 84, body, f'stroke="{INK}" stroke-width="7"') + P('M-56,-28 C-44,-56 -22,-64 -4,-66', s=hi, w=12) + face)
@art(640, 400)
def pb_works_family():
    papa = (P('M-46,-26 Q-28,-42 -10,-28 M12,-28 Q30,-42 48,-26', s='#e9e4d6', w=9) + C(-26, -8, 14, '#fff', f'stroke="{INK}" stroke-width="4"') + C(30, -8, 14, '#fff', f'stroke="{INK}" stroke-width="4"') + C(-22, -6, 6, INK) + C(34, -6, 6, INK)
        + P('M2,20 C-10,10 -44,12 -66,34 C-44,40 -14,42 2,30 C18,42 48,40 70,34 C48,12 14,10 2,20 Z', '#e9e4d6', INK, 5) + P('M-6,52 Q4,58 14,52', s='#e9e4d6', w=6))
    hat = R(-52, -104, 104, 14, INK, 5) + R(-36, -164, 72, 66, INK, 6) + R(-36, -118, 72, 13, '#c4382a')
    def boy(m, k): return (C(-22, -8, 15, '#fff', f'stroke="{INK}" stroke-width="4"') + C(24, -8, 15, '#fff', f'stroke="{INK}" stroke-width="4"') + C(-20+k, -5, 7, INK) + C(26+k, -5, 7, INK) + m)
    grin = P('M-34,22 Q0,54 36,22 Z', '#fff', INK, 5) + P('M-12,31 L-12,38 M10,33 L10,38', s=INK, w=4)
    sulk = P('M-24,40 Q2,20 28,40', s='#e9e4d6', w=8)
    missing = P('M-34,22 Q0,54 36,22 Z', '#fff', INK, 5) + R(-6, 24, 14, 13, INK) + P('M-52,-30 L-28,-52', s='#d9a38a', w=12)
    return ('<defs>' + rad('gl', (0, '#e8c47a', 1), (1, '#8a5a2c', 1)) + '</defs>' + R(0, 0, 640, 400, '#8a5a24') + R(12, 12, 616, 376, '#d9a441', 8, f'stroke="{INK}" stroke-width="5"') + R(38, 38, 564, 324, 'url(#gl)', 4, f'stroke="{INK}" stroke-width="6"')
        + P('M38,330 C180,300 460,300 602,330 L602,362 L38,362 Z', '#6b2a22') + T(318, 218, 1.32, bomb('#23252e', '#4d5266', papa, fuse=False), hat)
        + T(132, 270, .82, bomb('#7a2a26', '#b85a48', boy(grin, 4))) + T(506, 272, .8, bomb('#2f4a3a', '#5f8468', boy(sulk, -5))) + T(420, 312, .5, bomb('#34466e', '#6a80b4', boy(missing, 0)))
        + ''.join(C(x, y, 9, '#8a5a24', f'stroke="{INK}" stroke-width="4"') for x in (25, 615) for y in (25, 375)))
def nope(c='#d8281e'): return C(0, 0, 138, 'none', f'stroke="{INK}" stroke-width="42"') + C(0, 0, 138, 'none', f'stroke="{c}" stroke-width="28"') + P('M-94,-94 L94,94', s=INK, w=42) + P('M-94,-94 L94,94', s=c, w=28)
@art(640, 400)
def pb_works_smoke():
    # no smoking (someone has stubbed three out on it), and what happens
    cig = P('M-92,30 L56,-10 L64,16 L-84,56 Z', '#f6f2e6', INK, 7) + P('M-92,30 L-50,19 L-42,45 L-84,56 Z', '#e0903a', INK, 7) + P('M56,-10 L74,-15 L82,11 L64,16 Z', '#ff5a2b', INK, 6) + P('M84,-26 C64,-50 104,-60 84,-88 C74,-104 90,-116 96,-122', s='#8a8f9c', w=11)
    burn = lambda x, y: C(x, y, 15, '#5a3a22') + C(x, y, 9, '#17120f') + P(f'M{x-4},{y+3} l26,17', s='#e9e4d6', w=11)
    return tin('#f2c230') + T(196, 200, 1.02, cig, nope()) + P('M352,200 L398,200 M384,182 L404,200 L384,218', s=INK, w=14) + T(516, 196, 1.0, P('M0,-120 L26,-62 L84,-98 L62,-32 L124,-18 L66,16 L104,76 L36,52 L10,116 L-20,54 L-84,86 L-58,22 L-112,-2 L-58,-30 L-88,-92 L-26,-60 Z', '#ff6a2b', INK, 7), P('M0,-66 L14,-32 L48,-46 L34,-12 L66,0 L34,14 L44,46 L14,32 L0,62 L-14,32 L-46,44 L-34,12 L-62,-2 L-32,-14 L-44,-46 L-14,-32 Z', '#ffe07a'), P('M-30,-6 q-9,24 6,40 l0,14 l40,0 l0,-14 q16,-16 6,-40 q-26,-34 -52,0 Z', '#fff', INK, 5), C(-12, 10, 8, INK), C(14, 10, 8, INK)) + burn(92, 322) + burn(306, 82) + burn(330, 330)
@art(640, 400)
def pb_works_hat():
    # wear a helmet: his has been worn (once)
    return tin('#2f6fb0') + C(206, 206, 146, '#f4f1e6', f'stroke="{INK}" stroke-width="8"') + T(206, 226, 1.15, P('M-52,8 C-56,66 -26,84 0,84 C26,84 56,66 52,8 Z', '#e0a884', INK, 6), C(-20, 30, 8, INK), P('M10,20 L30,40 M30,20 L10,40', s=INK, w=7), P('M-22,62 Q0,50 24,62', s=INK, w=6), P('M-86,10 C-86,-84 86,-84 86,10 Z', '#ffc53a', INK, 7), R(-104, 4, 208, 18, '#ffc53a', 8, f'stroke="{INK}" stroke-width="7"')) + T(206, 166, 1, P('M-34,-122 L30,-122 L30,-60 L44,-60 L-2,-10 L-48,-60 L-34,-60 Z', '#6b7280', INK, 7), P('M-30,-8 L-12,-20 L0,-4 L16,-22 L32,-6', s=INK, w=7)) + T(492, 196, 1.0, P('M-94,40 C-94,-66 94,-66 94,40 Z', '#ffc53a', INK, 7), R(-112, 34, 224, 20, '#ffc53a', 8, f'stroke="{INK}" stroke-width="7"'), C(12, -10, 27, '#1b1a1e', f'stroke="{INK}" stroke-width="4"'), P('M12,-40 L4,-62 M40,-18 L62,-30 M-14,0 L-38,-6 M34,12 L50,30', s=INK, w=6), P('M-70,96 q70,30 140,0', s='#e0202e', w=20))
@art(640, 400)
def pb_works_hand():
    # mind your fingers: five, four, three
    def hand(n, bl=True):
        f = [(-44, -62), (-15, -84), (15, -80), (43, -58)]
        o = P('M-52,96 L-52,8 L52,8 L52,96 Z', '#e0a884', INK, 7) + P('M52,40 C84,34 92,2 78,-12 C66,-18 60,2 48,12', '#e0a884', INK, 7)
        for k, (x, y) in enumerate(f):
            if k < n: o += P(f'M{x-13},14 L{x-13},{y} Q{x},{y-18} {x+13},{y} L{x+13},14 Z', '#e0a884', INK, 7)
            else: o += P(f'M{x-13},14 L{x-13},-6 Q{x},-18 {x+13},-6 L{x+13},14 Z', '#fff', INK, 6) + P(f'M{x-13},2 L{x+13},-2', s='#e0202e', w=5)
        return o + R(-47, 12, 94, 40, '#e0a884')
    return tin('#e8e2d0') + ''.join(T(x, 226, .92, hand(n)) + ''.join(R(x-52+k*28, 336, 20, 20, '#2f8a4a' if k < n else '#d8281e', 4, f'stroke="{INK}" stroke-width="4"') for k in range(4)) for x, n in ((126, 4), (320, 3), (514, 1))) + ''.join(P(f'M{x-24},200 L{x+20},200 M{x+6},184 L{x+24},200 L{x+6},216', s=INK, w=11) for x in (228, 424)) + R(14, 14, 612, 52, '#d8281e') + ''.join(P(f'M{x},14 l30,0 l-30,52 l-30,0 Z', '#fff') for x in range(44, 640, 70))
@art(640, 400)
def pb_works_exit():
    # the way out: this way, quickly, on fire
    man = C(20, -92, 24, '#fff') + P('M12,-62 L-14,6 M8,-52 L48,-28 L70,-52 M4,-52 L-40,-42 L-58,-8 M-14,6 L30,34 L22,84 M-14,6 L-50,46 L-96,44', s='#fff', w=25)
    fire = P('M-40,-60 C-70,-84 -52,-110 -66,-132 C-30,-120 -26,-96 -20,-84 C-16,-104 -2,-116 2,-134 C20,-112 10,-92 -2,-70 Z', '#ff8a2b', INK, 5) + P('M-92,34 C-124,14 -106,-10 -122,-30 C-94,-24 -84,-6 -76,12 Z', '#ff8a2b', INK, 5) + P('M-60,-20 C-92,-34 -84,-58 -96,-72 C-68,-66 -54,-50 -46,-32 Z', '#ffc53a', INK, 5)
    return tin('#1f8a4a') + R(420, 60, 160, 280, '#0e4a28', 4, f'stroke="#fff" stroke-width="13"') + P('M420,60 L500,92 L500,372 L420,340 Z', '#fff', INK, 4) + C(486, 226, 8, INK) + T(216, 212, 1.18, fire, man) + P('M318,212 L388,212 M364,186 L392,212 L364,238', s='#fff', w=17)
@art(640, 400)
def pb_works_days():
    # days since the last accident: the board, its figure turned back to nought again (the pile of old figures under it)
    def card(x, d): return R(x-62, 96, 124, 178, '#17181d', 10, f'stroke="{INK}" stroke-width="6"') + d + R(x-62, 181, 124, 7, INK) + C(x-52, 185, 6, '#8d8a84') + C(x+52, 185, 6, '#8d8a84')
    o = P('M0,-58 C-34,-58 -40,-30 -40,0 C-40,30 -34,58 0,58 C34,58 40,30 40,0 C40,-30 34,-58 0,-58 Z', s='#f6f2e6', w=20)
    skull = P('M-46,8 C-62,-66 62,-66 46,8 L28,18 L28,42 L-28,42 L-28,18 Z', '#fff', INK, 7) + C(-19, -8, 13, INK) + C(19, -8, 13, INK) + P('M0,6 L-7,18 L7,18 Z', INK) + P('M-12,28 L-12,42 M4,28 L4,42 M18,28 L18,42', s=INK, w=4)
    sun = lambda x, dead: T(x, 54, 1, C(0, 0, 22, '#ffc53a' if not dead else '#5a5a60', f'stroke="{INK}" stroke-width="5"'), P('M-9,-6 L-3,0 M-3,-6 L-9,0 M3,-6 L9,0 M9,-6 L3,0 M-9,11 Q0,4 9,11', s=INK, w=4))
    return tin('#c9c2ae') + R(14, 14, 612, 62, '#d8281e') + sun(110, 0) + sun(180, 1) + sun(250, 1) + P('M296,54 L346,54', s='#fff', w=10) + T(404, 46, .5, skull) + sun(490, 1) + sun(560, 1) + card(116, T(116, 185, 1, o)) + card(256, T(256, 185, 1, o)) + T(462, 196, 1.75, skull) + P('M388,276 L536,336 M536,276 L388,336', s=INK, w=30) + P('M388,276 L536,336 M536,276 L388,336', s='#f6f2e6', w=17) + ''.join(T(x, 338, 1, R(-22, -26, 44, 52, '#17181d', 5, f'stroke="{INK}" stroke-width="4"'), P(d, s='#f6f2e6', w=8), r=a) for x, a, d in ((78, -18, 'M-4,-14 L4,-16 L4,14'), (132, 12, 'M-10,-12 L10,-12 L-2,14'), (188, -6, 'M-9,-10 Q0,-20 9,-8 Q8,0 -10,13 L11,13'), (246, 24, 'M-4,-14 L4,-16 L4,14')))
@art(640, 400)
def pb_works_chart():
    # production, up and up, out of the chart and through the roof; and the workforce
    bars = ''.join(R(84+k*66, 318-h, 44, h, c, 0, f'stroke="{INK}" stroke-width="5"') for k, (h, c) in enumerate(((52, '#2a7f86'), (74, '#2a7f86'), (108, '#2a7f86'), (150, '#c98a1e'), (206, '#c98a1e'), (268, '#d8281e'))))
    man = lambda x, s, e=1: T(x, 356, s, C(0, -30, 9, INK if e else '#b9b19c'), P('M0,-20 L0,2 M-12,-12 L12,-12 M0,2 L-8,20 M0,2 L8,20', s=INK if e else '#b9b19c', w=7))
    return R(0, 0, 640, 400, '#3a3126') + R(14, 14, 612, 372, '#efe8d4', 4) + ''.join(P(f'M60,{y} L600,{y}', s='#c9bfa4', w=3) for y in (78, 138, 198, 258)) + bars + P('M60,44 L60,320 L604,320', s=INK, w=9) + P('M84,286 L172,262 L238,232 L300,196 L364,140 L430,74 L474,20', s=INK, w=21) + P('M84,286 L172,262 L238,232 L300,196 L364,140 L430,74 L474,20', s='#d8281e', w=11) + P('M446,34 L480,8 L486,50 Z', '#d8281e', INK, 6) + T(556, 130, .62, bomb()) + ''.join(man(84+k*42, 1, k < 5) for k in range(12))
@art(640, 400)
def pb_works_score():
    # the proving ground's score: karts hit, karts not hit yet
    kart = lambda x, y, dead: T(x, y, .92, R(-46, -8, 92, 26, '#d8281e' if not dead else '#6b6b70', 8, f'stroke="{INK}" stroke-width="6"'), R(-20, -28, 34, 26, '#ffc53a' if not dead else '#8d8a84', 6, f'stroke="{INK}" stroke-width="5"'), C(-30, 20, 14, INK), C(32, 20, 14, INK), C(-2, -38, 13, '#f6f2e6', f'stroke="{INK}" stroke-width="5"')) + (P(f'M{x-46},{y-46} L{x+46},{y+34} M{x+46},{y-46} L{x-46},{y+34}', s=INK, w=20)+P(f'M{x-46},{y-46} L{x+46},{y+34} M{x+46},{y-46} L{x-46},{y+34}', s='#ff3a2b', w=11) if dead else '')
    tal = lambda x, y, n: ''.join(P(f'M{x+k*18},{y-24} l{(-1)**k*3},48', s='#f6f2e6', w=8) if k < 4 else P(f'M{x-10},{y+18} L{x+66},{y-16}', s='#f6f2e6', w=8) for k in range(n))
    return R(0, 0, 640, 400, '#5b3a22') + R(16, 16, 608, 368, '#23302a', 6) + ''.join(kart(92, y, 1) + tal(180, y-6, 5) + tal(278, y-6, 5) + tal(376, y-6, n) for y, n in ((84, 5), (180, 4))) + P('M40,240 L600,240', s='#8fa598', w=5, e='stroke-dasharray="20 14"') + kart(92, 316, 0) + T(230, 306, 1, C(0, 0, 40, 'none', 'stroke="#f6f2e6" stroke-width="10"')) + T(544, 126, 1.0, C(0, 0, 58, '#f6f2e6', f'stroke="{INK}" stroke-width="6"'), C(0, 0, 41, '#d8281e'), C(0, 0, 25, '#f6f2e6'), C(0, 0, 11, '#d8281e'), C(14, -12, 9, INK), C(-26, 16, 9, INK), C(3, 4, 9, INK)) + T(500, 330, .46, bomb())
@art(600, 800)
def pb_works_want():
    # the founder wants you (to stand a bit nearer to it)
    face = (P('M-58,-34 Q-34,-58 -10,-34 M12,-34 Q36,-58 60,-34', s='#e9e4d6', w=12) + C(-32, -10, 18, '#fff', f'stroke="{INK}" stroke-width="5"') + C(36, -10, 18, '#fff', f'stroke="{INK}" stroke-width="5"') + C(-32, -8, 8, INK) + C(36, -8, 8, INK)
        + P('M2,20 C-10,10 -44,12 -66,34 C-44,40 -14,42 2,30 C18,42 48,40 70,34 C48,12 14,10 2,20 Z', '#e9e4d6', INK, 5) + P('M-10,56 Q2,48 16,56', s='#e9e4d6', w=6))
    hat = R(-56, -104, 112, 15, INK, 5) + R(-39, -170, 78, 70, INK, 6) + R(-39, -120, 78, 14, '#c4382a')
    hand = (P('M-150,150 C-120,40 -60,-10 0,-6 L20,80 L-60,170 Z', '#7a2a26', INK, 9) + P('M-34,2 L26,-22 L52,56 L-6,84 Z', '#f6f2e6', INK, 8) + C(56, 20, 62, '#e0a884', f'stroke="{INK}" stroke-width="9"') + ''.join(P(f'M{18+k*4},{-20+k*28} q46,-14 58,10 q2,20 -44,18', '#e0a884', INK, 7) for k in range(3))
        + C(92, 24, 42, '#e0a884', f'stroke="{INK}" stroke-width="9"') + C(98, 24, 26, '#eebc9a') + C(103, 24, 13, '#f6d0b4'))
    return (R(0, 0, 600, 800, '#3a3126') + R(16, 16, 568, 768, '#efe4c4', 4) + rays(300, 330, 520, 18, '#d8281e', .82, .1).replace('<path', '<path clip-path="url(#k)"') + '<defs><clipPath id="k"><rect x="16" y="16" width="568" height="768"/></clipPath></defs>'
        + R(0, 0, 600, 16, '#3a3126') + R(0, 784, 600, 16, '#3a3126') + R(0, 0, 16, 800, '#3a3126') + R(584, 0, 16, 800, '#3a3126') + T(300, 372, 2.15, bomb('#23252e', '#4d5266', face, fuse=False), hat) + T(270, 600, 1.35, hand)
        + P('M16,700 l40,-26 l18,40 l30,-14 l-20,84 l-68,0 Z', '#6b5a40', e='opacity=".5"') + P('M470,16 l114,0 l0,120 l-36,-30 l-14,-40 l-40,-10 Z', '#6b5a40', e='opacity=".45"'))
@art(640, 400)
def pb_pirate():
    return planks('#c99a5a', frame='#3a2414') + T(230, 206, 1.35, P('M-96,30 L96,30 C86,76 56,88 0,88 C-56,88 -86,76 -96,30 Z', '#6b3a1f', INK, 7), P('M0,30 L0,-104 M-62,30 L-62,-52', s=INK, w=9), P('M4,-94 C52,-80 66,-30 58,14 L4,14 Z', '#fff4e0', INK, 6), P('M-58,-46 C-24,-38 -14,-10 -18,16 L-58,16 Z', '#fff4e0', INK, 6), C(30, -34, 14, INK), R(22, -26, 16, 14, INK), C(25, -35, 4, '#fff4e0'), C(35, -35, 4, '#fff4e0'), ''.join(C(x, 54, 8, '#ffc53a', f'stroke="{INK}" stroke-width="4"') for x in (-50, -17, 17, 50))) + P('M100,60 L372,344', s='#fff', w=44) + P('M100,60 L372,344', s='#e0202e', w=30) + C(236, 202, 158, 'none', 'stroke="#fff" stroke-width="42"') + C(236, 202, 158, 'none', 'stroke="#e0202e" stroke-width="28"') + T(508, 196, 1.15, C(0, -84, 19, 'none', f'stroke="{INK}" stroke-width="13"'), P('M0,-64 L0,84 M-42,-38 L42,-38 M-74,24 C-66,74 -30,86 0,86 C30,86 66,74 74,24', s=INK, w=15), P('M-90,40 L-74,10 L-54,38 Z M90,40 L74,10 L54,38 Z', INK))
@art(1024, 400)
def pb_lodge():
    yeti = P('M-84,120 C-116,20 -96,-96 0,-100 C96,-96 116,20 84,120 Z', '#eaf6ff', INK, 8) + P('M-50,-44 C-52,-84 52,-84 50,-44 C50,0 -50,0 -50,-44 Z', '#8fc4e8', INK, 6) + C(-20, -48, 9, INK) + C(20, -48, 9, INK) + P('M-24,-24 Q0,-4 24,-24 Z', '#fff', INK, 5) + P('M-46,-86 L-60,-116 L-30,-98 Z M46,-86 L60,-116 L30,-98 Z', '#ffc53a', INK, 6) + P('M-88,18 C-130,0 -140,-40 -128,-74', s=INK, w=44) + P('M-88,18 C-130,0 -140,-40 -128,-74', s='#eaf6ff', w=30) + T(-134, -96, 1, P('M-22,-28 L22,-28 L18,22 L-18,22 Z', '#e0402a', INK, 6), P('M22,-16 q24,2 -4,28', s=INK, w=7), P('M-10,-40 q-8,-10 0,-20 M10,-40 q-8,-10 0,-20', s='#fff', w=6))
    return planks('#8a5a34', 1024, 400, 4, '#4a2c18') + T(512, 226, 1.25, yeti) + ''.join(T(x, 204, 1, P('M-92,128 L70,-128 M92,128 L-70,-128', s=INK, w=30), P('M-92,128 L70,-128', s='#e0402a', w=17), P('M92,128 L-70,-128', s='#ffc53a', w=17), P('M70,-128 q12,-20 30,-20 M-70,-128 q-12,-20 -30,-20', s=INK, w=15)) for x in (210, 814)) + ''.join(T(x, y, s, *[P('M0,-30 L0,30 M-7,-22 L0,-14 L7,-22 M-7,22 L0,14 L7,22', s='#fff', w=5, e=f'transform="rotate({a})"') for a in (0, 60, 120)]) for x, y, s in ((70, 80, .9), (350, 90, .7), (680, 84, .8), (960, 320, .8), (350, 330, .8), (76, 320, .6)))

# ---------------------------------------------------------------- video walls: 16 frames
def frames(fn): return ''.join(f'<svg x="{k%4*256}" y="{k//4*256}" width="256" height="256" viewBox="0 0 256 256">{fn(k/16)}</svg>' for k in range(16))
def sn(t, a=0): return math.sin(2*math.pi*(t+a))
@art(1024, 1024)
def vw_cat():
    def f(t):
        b = sn(2*t); s = sn(t)
        return (R(0, 0, 256, 256, '#ff3a9d') + rays(128, 150, 260, 12, '#ffd25a', .9, 2*math.pi*t/12*2) + E(128, 236, 74, 14, '#7a1048')
            + T(128+14*s, 150-10*abs(b), 1, P(f'M36,60 C{90},{50+20*s} {96},{0} {74+16*s},{-24}', s=INK, w=20), P(f'M36,60 C{90},{50+20*s} {96},{0} {74+16*s},{-24}', s='#2ad0e8', w=11), P('M-44,84 C-60,20 -46,-14 -30,-22 L-36,-74 L-10,-52 L14,-52 L38,-74 L34,-22 C50,-10 62,24 46,84 Z', '#2ad0e8', INK, 7), P('M-22,84 C-30,40 -16,18 2,18 C20,18 32,40 24,84 Z', '#d8fbff'),
                P(f'M-40,14 L{-78},{-20-34*b}', s=INK, w=24), P(f'M-40,14 L{-78},{-20-34*b}', s='#2ad0e8', w=14), P(f'M42,14 L{80},{-20+34*b}', s=INK, w=24), P(f'M42,14 L{80},{-20+34*b}', s='#2ad0e8', w=14),
                P('M-36,-38 L40,-38 L36,-22 C28,-8 12,-10 6,-28 L-2,-28 C-8,-10 -24,-8 -32,-22 Z', INK), P('M-26,-34 L-18,-22 M14,-34 L22,-22', s='#fff', w=3), P('M-4,-8 L8,-8 L2,-1 Z', '#ff3a9d'), P('M-10,4 Q2,14 14,4', s=INK, w=4)))
    return frames(f)
@art(1024, 1024)
def vw_cocktail():
    def f(t):
        l = min(1, t*1.25); y = 60*(1-l)
        return ('<defs>'+grad('x', (0, '#0d2a5a'), (1, '#2a0d4a'))+'</defs>' + R(0, 0, 256, 256, 'url(#x)') + ''.join(C((k*53) % 256, 256-((k*37+t*256) % 256), 4+k % 6, '#46d7ff', 'opacity=".35"') for k in range(18))
            + (P(f'M128,-10 L128,{70+y}', s='#ff8a2b', w=9) if t < .8 else '') + P(f'M{50+72*(1-l)},{62+72*(1-l)+4} L{206-72*(1-l)},{62+72*(1-l)+4} L128,138 Z', '#ff8a2b') + P(f'M{60+66*(1-l)},{66+72*(1-l)} Q128,{58+72*(1-l)+8*sn(t*3)} {196-66*(1-l)},{66+72*(1-l)}', s='#ffd25a', w=6)
            + P('M128,142 L36,48 L220,48 L128,142 L128,214 M84,218 Q128,204 172,218', s='#e8fbff', w=9) + T(186, 48, 1, C(0, 0, 25, '#8dff6a', f'stroke="{INK}" stroke-width="3"') + ''.join(P(f'M0,0 L{21*math.cos(a+6.28*t/3):.1f},{21*math.sin(a+6.28*t/3):.1f}', s='#eaffd8', w=3) for a in [k*math.pi/3 for k in range(6)])))
    return frames(f)
@art(1024, 1024)
def vw_kart():
    def f(t):
        return ('<defs>'+grad('y', (0, '#1a0a4a'), (1, '#ff5a8a'))+'</defs>' + R(0, 0, 256, 150, 'url(#y)') + C(128, 120, 54, '#ffd25a') + ''.join(R(60, 118+k*9, 136, 3, '#ff5a8a') for k in range(4)) + R(0, 146, 256, 110, '#1b1440')
            + ''.join(P(f'M{128+(x-128)*.12:.0f},146 L{x*3-256},256', s='#b45cff', w=2) for x in range(0, 257, 22)) + ''.join(P(f'M0,{146+110*((k+t*2)%6/6)**2:.1f} L256,{146+110*((k+t*2)%6/6)**2:.1f}', s='#46d7ff', w=2) for k in range(6))
            + P('M110,146 L146,146 L250,256 L6,256 Z', '#0d0a22') + ''.join((lambda a, b: P(f'M{128-3*a-1},{146+110*a} L{128+3*a+1},{146+110*a} L{128+6*b+1},{146+110*b} L{128-6*b-1},{146+110*b} Z', '#ffd25a'))(((k+t*4) % 4/4)**2, min(1, ((k+t*4) % 4/4+.1)**2)) for k in range(4))
            + T(128+22*sn(t), 206+2*sn(4*t), 1, E(0, 30, 58, 8, '#000', 'opacity=".5"') + R(-58, 4, 24, 30, '#0a0a14', 7) + R(34, 4, 24, 30, '#0a0a14', 7) + P('M-40,24 L-32,-6 L32,-6 L40,24 Z', '#ff3a3a', INK, 5) + R(-20, -4, 40, 12, '#ffd25a', 3) + C(0, -26, 19, '#fff', f'stroke="{INK}" stroke-width="5"') + P('M-18,-30 L18,-30', s='#46d7ff', w=8) + P(f'M-26,22 L-30,{34+10*abs(sn(4*t))} M26,22 L30,{34+10*abs(sn(4*t,.1))}', s='#ff8a2b', w=8), r=6*sn(t, .25)))
    return frames(f)
@art(1024, 1024)
def vw_lips():
    def f(t):
        o = 12+16*abs(sn(1.5*t)); w = 1 if .55 < t < .72 else 0
        return (R(0, 0, 256, 256, '#ffc53a') + dots(0, 0, 256, 256, 26, 9, '#ff5a2b', .5) + T(128, 78, 1, *[C(x, 0, 32, '#fff', f'stroke="{INK}" stroke-width="7"')+((P(f'M{x-28},2 Q{x},16 {x+28},2', s=INK, w=9)) if (w and x > 0) else C(x+12*sn(t), 4, 14, INK)+C(x+12*sn(t)+4, 0, 4, '#fff'))+P(f'M{x-32},-40 Q{x},-60 {x+32},-42', s=INK, w=9) for x in (-46, 46)])
            + P(f'M44,176 C76,{146-o*.4} 108,{140-o*.4} 128,{154-o*.4} C148,{140-o*.4} 180,{146-o*.4} 212,176 C190,{206+o} 66,{206+o} 44,176 Z', '#e0203a', INK, 8) + P(f'M66,176 Q128,{170-o*.7} 190,176 Q128,{184+o*1.5} 66,176 Z', '#4a0a1e') + P(f'M80,{173-o*.18} Q128,{170-o*.7} 176,{173-o*.18} L170,{180-o*.1} Q128,{178-o*.4} 86,{180-o*.1} Z', '#fff') + E(128, 184+o*.5, 26, max(2, o*.42), '#ff6a8a'))
    return frames(f)

# ----------------------------------------------------------------
def main():
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, 'lettering.txt'), 'w') as f:
        f.write('# written by tools/signs/make_signs.py from tools/signs/lettering.py: letter, advance, strokes (100 high, y down)\n')
        for k, (w, d) in G.items(): f.write(f'{k}\t{w}\t{d}\n')
    want = sys.argv[1:]
    for n, (w, h, fn) in ART.items():
        if want and n not in want: continue
        svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}">{fn()}</svg>'
        with tempfile.NamedTemporaryFile('w', suffix='.svg', delete=False) as t: t.write(svg)
        subprocess.run(['rsvg-convert', t.name, '-o', os.path.join(OUT, n+'.png')], check=True); os.unlink(t.name)
    print(len(want or ART), 'pictures')
if __name__ == '__main__': main()
