#!/usr/bin/env python3
"""LILITH'S portraits, painted by us (2026-12-21: the decor pack's canvases looked like photographs of people): python3
tools/lounge_art/make_paintings.py -> port/unity/Assets/SmuckoDome/Resources/Lounge/*.png. Drawn as SVG (rsvg-convert), then
brushed, varnished and cracked like old oil on canvas (ImageMagick)."""
import math, os, random, subprocess, tempfile
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../port/unity/Assets/SmuckoDome/Resources/Lounge')
def P(d, f='none', s=None, w=0, e=''): return f'<path d="{d}" fill="{f}"'+(f' stroke="{s}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"' if s else '')+f' {e}/>'
def E(x, y, a, b, f, e=''): return f'<ellipse cx="{x}" cy="{y}" rx="{a}" ry="{b}" fill="{f}" {e}/>'
def rad(i, *st, cx=.5, cy=.5, r=.5): return f'<radialGradient id="{i}" cx="{cx}" cy="{cy}" r="{r}">'+''.join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{a}"/>' for o, c, a in st)+'</radialGradient>'
def lin(i, *st, x2=0, y2=1): return f'<linearGradient id="{i}" x1="0" y1="0" x2="{x2}" y2="{y2}">'+''.join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in st)+'</linearGradient>'
BLUR = ''.join(f'<filter id="b{n}" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="{n}"/></filter>' for n in (4, 9, 18, 40))
def mirror(d): return f'<g transform="translate(1000,0) scale(-1,1)">{d}</g>'
def back(c1, c2, seed):
    r = random.Random(seed); o = '<rect width="1000" height="1000" fill="url(#bg)"/>'
    for _ in range(90):
        x, y = r.randint(-50, 1000), r.randint(-50, 1000); a = r.uniform(-1, 1)
        o += P(f'M{x},{y} q{60*math.cos(a):.0f},{60*math.sin(a)-20:.0f} {140*math.cos(a):.0f},{140*math.sin(a):.0f}', s=r.choice((c1, c2)), w=r.randint(18, 46), e=f'opacity="{r.uniform(.05, .16):.2f}" filter="url(#b4)"')
    return o

def count():
    face = 'M500,235 C590,235 640,300 636,392 C634,470 600,560 545,612 C520,634 480,634 455,612 C400,560 366,470 364,392 C360,300 410,235 500,235 Z'
    half = (P('M392,418 C420,392 460,398 478,420 C456,436 414,438 392,418 Z', '#e9dcc0') + E(438, 418, 14, 14, '#a31616') + E(438, 418, 6, 7, '#140606') + E(434, 413, 3, 3, '#fff')
        + P('M386,414 C418,384 462,390 480,416', s='#2a1512', w=9) + P('M374,372 C410,340 456,352 484,384', s='#120c10', w=17) + P('M392,446 C420,462 456,460 474,446', s='#6d5560', w=6, e='opacity=".7"')
        + P('M398,500 C396,540 420,580 452,600', s='#8d7a74', w=16, e='opacity=".55" filter="url(#b9)"') + P('M366,400 C340,340 352,430 368,470 Z', '#c9b8a4', '#4a3530', 5))
    return ('<defs>'+BLUR+rad('bg', (0, '#5a2a1c', 1), (.6, '#2c120e', 1), (1, '#0d0505', 1), cy=.38, r=.75)+rad('sk', (0, '#f1e6d2', 1), (.65, '#cfc0ac', 1), (1, '#8a7a72', 1), cx=.42, cy=.36, r=.62)+lin('cp', (0, '#8c1016'), (1, '#36060a'))+'</defs>' + back('#7a3a20', '#160808', 3)
        + P('M500,560 C380,600 250,660 150,800 L90,1000 L910,1000 L850,800 C750,660 620,600 500,560 Z', '#15090c')
        + ''.join(m(P('M470,640 C380,560 300,400 206,300 C236,420 214,520 236,640 C262,720 380,800 470,850 Z', 'url(#cp)', '#12060a', 9)+P('M206,300 C260,420 300,560 420,740', s='#c23a34', w=7, e='opacity=".6"')+P('M228,520 C300,600 380,680 460,760', s='#5a0a10', w=9)) for m in (lambda d: d, mirror))
        + P('M430,600 L570,600 L590,760 L500,830 L410,760 Z', '#e4d9c2') + ''.join(P(f'M{440+k*4},{640+k*40} q30,24 60,0 t{60-k*8},0', s='#a89a84', w=8) for k in range(4)) + E(500, 700, 23, 27, '#b8141c', 'stroke="#d8a03a" stroke-width="9"') + E(493, 691, 6, 7, '#ff9a8a')
        + P(face, 'url(#sk)', '#3a2622', 7) + P('M560,300 C630,380 610,520 540,610 C600,560 640,470 636,392 C634,340 610,300 560,300 Z', '#6e5a58', e='opacity=".5" filter="url(#b18)"')
        + P('M500,322 C440,300 404,330 368,404 C340,250 420,176 500,176 C580,176 660,250 632,404 C596,330 560,300 500,322 Z', '#0f0b12', '#0a070b', 5) + P('M430,220 C462,196 520,190 560,206 M400,262 C440,226 480,216 520,216', s='#4a4456', w=8, e='opacity=".8"') + P('M392,330 C384,356 378,380 374,402 M608,330 C616,356 622,380 626,402', s='#b9b0b0', w=11, e='opacity=".8"')
        + half + mirror(half) + P('M500,410 C492,460 474,494 478,512 C492,526 512,526 524,512', s='#8a7068', w=9) + P('M440,560 C470,550 488,556 500,560 C512,556 530,550 560,560 C536,580 464,580 440,560 Z', '#7a1a1e', '#3a0c10', 4) + P('M468,564 L475,588 L482,566 Z M518,566 L525,588 L532,564 Z', '#f6eedc') )

def lady():
    eye = P('M404,440 C426,414 468,414 486,440 C464,456 424,456 404,440 Z', '#efe4cf') + E(446, 438, 14, 15, '#7a1a4a') + E(446, 438, 6, 7, '#180810') + E(441, 432, 4, 4, '#fff') + P('M394,442 C420,408 462,410 480,440', s='#1c0c12', w=10) + P('M400,392 C430,372 466,376 488,392', s='#4a2a26', w=8) + P('M396,440 L382,430', s='#1c0c12', w=7)
    r = random.Random(9); curls = ''.join(E(x, y, a, a*.8, '#d9d2cc', 'stroke="#8f8488" stroke-width="6"')+P(f'M{x-a*.5:.0f},{y} q{a*.5:.0f},{-a*.7:.0f} {a},{-a*.1:.0f}', s='#f6f2ec', w=6, e='opacity=".8"') for x, y, a in ((352, 330, 46), (332, 410, 40), (336, 486, 36), (650, 330, 46), (668, 410, 40), (664, 486, 36), (352, 560, 32), (650, 560, 32)))
    rose = lambda x, y, s: f'<g transform="translate({x},{y}) scale({s})">'+E(0, 0, 40, 36, '#a3141e', 'stroke="#4a060c" stroke-width="5"')+P('M-20,-4 q20,-30 40,0 q-20,26 -40,0 M-8,-2 q10,-14 20,0', s='#e0484a', w=6)+P('M34,20 q30,2 40,26 q-34,2 -40,-26 Z', '#31502c')+'</g>'
    return ('<defs>'+BLUR+rad('bg', (0, '#37504a', 1), (.6, '#182a28', 1), (1, '#060d0d', 1), cy=.4, r=.75)+rad('sk', (0, '#faf0e2', 1), (.7, '#e2cfbd', 1), (1, '#a88f86', 1), cx=.44, cy=.38, r=.6)+lin('dr', (0, '#7c1022'), (1, '#28040c'))+lin('wg', (0, '#efeae4'), (1, '#a79ea0'))+'</defs>' + back('#4a6a60', '#081212', 5)
        + P('M500,640 C380,690 230,720 170,860 L140,1000 L860,1000 L830,860 C770,720 620,690 500,640 Z', 'url(#sk)') + P('M190,830 C300,800 400,850 500,900 C600,850 700,800 810,830 L870,1000 L130,1000 Z', 'url(#dr)', '#1c0408', 8) + ''.join(P(f'M{196+k*62},{832+34*math.sin(k*.35*3.14/1.75):.0f} q31,34 62,2', s='#e9ddca', w=17) for k in range(10))
        + P('M430,590 L426,700 C460,740 540,740 574,700 L570,590 Z', '#d3beae') + P('M424,668 C466,700 534,700 576,668', s='#120a10', w=25) + E(500, 712, 19, 25, '#b8141c', 'stroke="#d8a03a" stroke-width="7"')
        + P('M352,360 C300,160 390,40 500,40 C610,40 700,160 648,360 C600,300 400,300 352,360 Z', 'url(#wg)', '#857a80', 7) + ''.join(P(f'M{390+k*36},{300-10*abs(3-k)} C{380+k*38},{220} {400+k*32},{130} {440+k*20},{80}', s='#8f8488', w=6, e='opacity=".7"') for k in range(7))
        + P('M500,272 C586,272 624,340 620,424 C616,510 566,610 500,622 C434,610 384,510 380,424 C376,340 414,272 500,272 Z', 'url(#sk)', '#6a4a44', 5) + P('M570,330 C620,420 590,540 520,612 C580,580 616,500 620,424 C622,380 604,340 570,330 Z', '#8a6a68', e='opacity=".45" filter="url(#b18)"') + E(424, 494, 30, 18, '#d8848a', 'opacity=".45" filter="url(#b9)"') + E(576, 494, 30, 18, '#d8848a', 'opacity=".45" filter="url(#b9)"')
        + curls + eye + mirror(eye) + P('M500,440 C496,474 484,496 488,508 C496,516 508,516 514,508', s='#a5837a', w=7) + P('M456,552 C476,536 492,540 500,546 C508,540 524,536 544,552 C526,580 474,580 456,552 Z', '#a3101c', '#4a060c', 4) + P('M456,552 C480,558 520,558 544,552', s='#4a060c', w=4) + E(548, 530, 5, 5, '#1c0c12') + rose(400, 168, 1.15) + rose(470, 122, .9) + rose(600, 806, .8))

def cat():
    ruff = ''.join(f'<g transform="rotate({a} 500 700)">'+P('M500,700 C468,800 452,872 470,900 C486,918 514,918 530,900 C548,872 532,800 500,700 Z', '#efe6d4', '#8a7d6c', 6)+P('M500,720 L500,890', s='#b7aa96', w=8)+'</g>' for a in list(range(-110, 111, 20)))
    eye = P('M382,470 C404,424 462,420 484,476 C454,506 408,504 382,470 Z', '#e8a01e', '#1a0d06', 8) + E(436, 468, 11, 33, '#0c0508') + E(428, 452, 6, 7, '#fff6d8')
    fur = ''; r = random.Random(4)
    for _ in range(230):
        a = r.uniform(0, 6.28); q = r.uniform(.55, 1.0); x, y = 500+190*q*math.cos(a), 470+170*q*math.sin(a)
        fur += P(f'M{x:.0f},{y:.0f} l{18*math.cos(a):.0f},{18*math.sin(a):.0f}', s=r.choice(('#3a3448', '#221c2c', '#4a4258')), w=4, e='opacity=".55"')
    return ('<defs>'+BLUR+rad('bg', (0, '#6a4a1c', 1), (.6, '#33200e', 1), (1, '#0e0804', 1), cy=.42, r=.75)+rad('hd', (0, '#352e42', 1), (.7, '#191420', 1), (1, '#0b080e', 1), cx=.42, cy=.36, r=.65)+lin('vl', (0, '#5a0d1a'), (1, '#1e0408'))+'</defs>' + back('#8a5f24', '#140c06', 7)
        + P('M500,740 C340,770 220,830 170,1000 L830,1000 C780,830 660,770 500,740 Z', 'url(#vl)', '#140406', 8) + P('M330,850 C420,910 580,910 670,850', s='#d8a03a', w=15) + E(500, 930, 40, 40, '#d8a03a', 'stroke="#6b4a10" stroke-width="7"') + P('M480,918 l20,-14 l20,14 l-8,24 l-24,0 Z', '#8c1016')
        + ruff + P('M330,360 L322,170 L440,268 Z M670,360 L678,170 L560,268 Z', '#14101a', '#0a070d', 8) + P('M348,310 L346,220 L404,270 Z M652,310 L654,220 L596,270 Z', '#6a3440')
        + P('M500,262 C620,262 700,350 696,470 C692,590 610,664 500,664 C390,664 308,590 304,470 C300,350 380,262 500,262 Z', 'url(#hd)', '#0a070d', 7) + fur + eye + mirror(eye)
        + E(500, 575, 74, 52, '#2a2434') + P('M476,540 L524,540 L500,566 Z', '#b05a68', '#4a1c26', 4) + P('M500,566 L500,586 C484,612 456,612 444,596 M500,586 C516,612 544,612 556,596', s='#0a070d', w=7) + P('M474,600 L480,628 L487,604 Z M513,604 L520,628 L526,600 Z', '#fff6e4')
        + ''.join(P(d, s='#e4dccc', w=4, e='opacity=".85"') for d in ('M430,570 C370,556 310,556 250,570', 'M430,584 C370,584 320,596 262,620', 'M570,570 C630,556 690,556 750,570', 'M570,584 C630,584 680,596 738,620'))
        + P('M392,236 C420,176 580,176 608,236 L600,262 C560,246 440,246 400,262 Z', '#d8a03a', '#6b4a10', 6) + ''.join(P(f'M{x-22},222 L{x},{150 if x == 500 else 172} L{x+22},222 Z', '#d8a03a', '#6b4a10', 6)+E(x, 216, 9, 9, '#a3141e') for x in (430, 500, 570)))

def wedding():
    def skull(x, y, s, t): return f'<g transform="translate({x},{y}) rotate({t}) scale({s})">'+P('M-74,30 C-110,-20 -100,-136 0,-140 C100,-136 110,-20 74,30 C70,50 60,56 58,76 L-58,76 C-60,56 -70,50 -74,30 Z', 'url(#bn)', '#4a3a28', 6)+P('M40,-120 C100,-90 96,0 66,40 C90,10 104,-40 96,-80 Z', '#7a6648', e='opacity=".6" filter="url(#b9)"')+E(-36, -20, 27, 31, '#160c0a')+E(36, -20, 27, 31, '#160c0a')+E(-34, -16, 7, 7, '#c23a1e')+E(38, -16, 7, 7, '#c23a1e')+P('M0,8 L-13,36 L13,36 Z', '#160c0a')+P('M-52,72 C-46,112 46,112 52,72 Z', 'url(#bn)', '#4a3a28', 6)+''.join(P(f'M{k*14-42},54 L{k*14-42},86', s='#4a3a28', w=4) for k in range(7))+P('M-52,70 C-20,78 20,78 52,70', s='#4a3a28', w=5)+'</g>'
    return ('<defs>'+BLUR+rad('bg', (0, '#4a3a5a', 1), (.6, '#221a30', 1), (1, '#0a0710', 1), cy=.36, r=.75)+rad('bn', (0, '#f4ead2', 1), (.7, '#d9c8a4', 1), (1, '#9a8660', 1), cx=.4, cy=.3, r=.7)+lin('su', (0, '#23202c'), (1, '#0c0a12'))+lin('gw', (0, '#f0e8da'), (1, '#a99c8c'))+'</defs>' + back('#6a5480', '#0a0712', 11)
        + P('M196,390 C120,560 90,800 70,1000 L470,1000 C480,800 440,560 400,390 Z', '#d9cfc0', e='opacity=".55"')
        + P('M680,520 C560,540 510,640 500,1000 L960,1000 C950,700 860,540 680,520 Z', 'url(#su)', '#08060c', 7) + P('M640,530 L690,700 L744,530 Z', '#e8dfce') + P('M690,560 l-46,-24 l0,50 Z M690,560 l46,-24 l0,50 Z', '#8c1016', '#3a0608', 5) + P('M620,540 L672,760 L600,640 Z M764,540 L712,760 L784,640 Z', '#15121c', '#3a3448', 5)
        + P('M300,540 C180,560 130,680 120,1000 L560,1000 C540,700 430,550 300,540 Z', 'url(#gw)', '#7a6c5c', 7) + ''.join(P(f'M{210+k*44},{640+k%2*20} C{200+k*48},780 {190+k*54},900 {180+k*60},1000', s='#8f8272', w=6, e='opacity=".6"') for k in range(6)) + P('M236,568 C280,600 330,600 372,568', s='#efe6d6', w=20)
        + skull(306, 412, 1.06, -7) + skull(690, 372, 1.12, 5) + ''.join(E(x, y, 22, 20, '#a3141e', 'stroke="#4a060c" stroke-width="4"')+P(f'M{x-9},{y} q9,-14 18,0', s='#e0484a', w=4) for x, y in ((226, 276), (276, 248), (332, 246), (384, 270)))
        + P('M584,246 L596,96 L796,112 L802,262 Z', '#14111a', '#050408', 7) + P('M530,240 C620,276 760,292 856,274', s='#14111a', w=26) + P('M592,208 C660,226 740,232 800,226', s='#8c1016', w=22)
        + P('M430,830 C470,800 520,800 560,826', s='#e4d6b4', w=26) + ''.join(P(f'M{470+k*18},{806+k*3} l{-6+k*4},{44}', s='#e4d6b4', w=11)+P(f'M{470+k*18},{806+k*3} l{-6+k*4},{44}', s='#8f7c58', w=2) for k in range(5)) + E(494, 836, 11, 9, 'none', 'stroke="#e8b02e" stroke-width="7"'))

def paint(name, svg, seed):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="1024" height="1024" viewBox="0 0 1000 1000">{svg}</svg>'
    with tempfile.TemporaryDirectory() as t:
        open(t+'/a.svg', 'w').write(svg); subprocess.run(['rsvg-convert', t+'/a.svg', '-o', t+'/a.png'], check=True)
        m = ['magick']
        # brushwork, canvas weave, cracked varnish, a warm glaze, darkened corners
        subprocess.run(m+[t+'/a.png', '-alpha', 'off', '(', '+clone', '-paint', '5', ')', '-compose', 'blend', '-define', 'compose:args=38,62', '-composite', t+'/b.png'], check=True)
        subprocess.run(m+['-size', '1024x1024', '-seed', str(seed), 'xc:gray50', '+noise', 'Gaussian', '-colorspace', 'Gray', '-motion-blur', '0x9+0', '-normalize', t+'/w1.png'], check=True)
        subprocess.run(m+['-size', '1024x1024', '-seed', str(seed+1), 'xc:gray50', '+noise', 'Gaussian', '-colorspace', 'Gray', '-motion-blur', '0x9+90', '-normalize', t+'/w2.png'], check=True)
        subprocess.run(m+[t+'/w1.png', t+'/w2.png', '-compose', 'blend', '-define', 'compose:args=50,50', '-composite', '-level', '20%,80%', '+level', '36%,64%', t+'/w.png'], check=True)
        r = random.Random(seed); pts = ' '.join(f'{r.randint(0, 1023)},{r.randint(0, 1023)} {c}' for c in ['gray%d' % r.randint(0, 100) for _ in range(420)])
        subprocess.run(m+['-size', '1024x1024', 'xc:', '-sparse-color', 'Voronoi', pts, '-edge', '1', '-colorspace', 'Gray', '-threshold', '4%', '-blur', '0x0.7', '-negate', '+level', '90%,100%', t+'/c.png'], check=True)
        subprocess.run(m+['-size', '1024x1024', 'radial-gradient:white-gray30', '-sigmoidal-contrast', '4,35%', '+level', '34%,100%', t+'/v.png'], check=True)
        subprocess.run(m+[t+'/b.png', t+'/w.png', '-compose', 'SoftLight', '-composite', t+'/c.png', '-compose', 'Multiply', '-composite', t+'/v.png', '-compose', 'Multiply', '-composite', '(', '-size', '1024x1024', 'xc:#e2c79a', ')', '-compose', 'Multiply', '-composite', '-strip', os.path.join(OUT, name+'.png')], check=True)

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    for k, f in enumerate((count, lady, cat, wedding)): paint('portrait_'+f.__name__, f(), 40+k*7)
