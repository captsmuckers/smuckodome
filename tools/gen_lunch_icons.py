#!/usr/bin/env python3
"""Lunch Wars item and ability icons: cartoon drawings as SVG, rendered to 128 px PNGs in ui/lunch/.

    python3 tools/gen_lunch_icons.py          (needs rsvg-convert; then `godot --headless --path . --import`)

Each icon is a rounded tile in the item's colour (same colours as lunch_combat.gd ITEMS) with a thick-outlined
drawing on it, so it reads at 40 px in the item slots and 26 px in the shop rows.
"""
import math
import os
import subprocess
import sys

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ui", "lunch")
INK = "#2a1d33"
S = 'stroke="%s" stroke-width="5" stroke-linejoin="round" stroke-linecap="round"' % INK
S3 = 'stroke="%s" stroke-width="3.5" stroke-linejoin="round" stroke-linecap="round"' % INK


def tile(c1, c2):
    return f'''<defs><radialGradient id="g" cx="0.35" cy="0.28" r="0.95">
<stop offset="0" stop-color="{c1}"/><stop offset="1" stop-color="{c2}"/></radialGradient></defs>
<rect x="4" y="4" width="120" height="120" rx="24" fill="url(#g)" stroke="{INK}" stroke-width="6"/>
<rect x="12" y="11" width="104" height="30" rx="14" fill="#ffffff" opacity="0.16"/>'''


def star(cx, cy, R, r, n=5, rot=-90.0):
    """Path data for an n-pointed star (outer radius R, inner r)."""
    pts = []
    for i in range(2 * n):
        a = math.radians(rot + 180.0 * i / n)
        rad = R if i % 2 == 0 else r
        pts.append(f"{cx + rad * math.cos(a):.1f},{cy + rad * math.sin(a):.1f}")
    return "M" + " L".join(pts) + " Z"


def sneaker(tx, ty, sc=1.0, rot=0.0, col="#ff5a5a"):
    """Side-view sneaker facing right; drawn in a 0..84 x 0..46 box."""
    return f'''<g transform="translate({tx} {ty}) rotate({rot}) scale({sc})">
<path d="M4 34 V10 Q4 4 10 4 H30 Q34 4 36 10 L44 22 Q64 22 76 28 Q82 31 80 34 Z" fill="{col}" {S}/>
<path d="M14 30 Q28 16 46 26" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none"/>
<path d="M36 14 L44 10 M40 20 L48 16" {S3} fill="none"/>
<path d="M0 34 H80 Q86 34 86 40 Q86 46 80 46 H6 Q0 46 0 40 Z" fill="#ffffff" {S}/>
</g>'''


def pillow(cx, cy, a, b, rot=0.0, fill="#ffffff"):
    """A pillow centred on cx,cy (half sizes a x b) with pinched corners."""
    return f'''<g transform="translate({cx} {cy}) rotate({rot})">
<path d="M{-a} {-b} Q0 {-b + 9} {a} {-b} Q{a - 9} 0 {a} {b} Q0 {b - 9} {-a} {b} Q{-a + 9} 0 {-a} {-b} Z" fill="{fill}" {S}/>
<path d="M{-a + 12} {-b + 12} Q0 {-b + 16} {a - 12} {-b + 12}" stroke="#c9d4f0" stroke-width="4" stroke-linecap="round" fill="none"/>
<path d="M{-a + 14} {b - 13} Q0 {b - 17} {a - 14} {b - 13}" stroke="#c9d4f0" stroke-width="3" stroke-dasharray="5 5" fill="none"/>
</g>'''


def dog(cx, cy, fur, ear):
    """A simple cartoon dog head."""
    return f'''<g transform="translate({cx} {cy})">
<ellipse cx="-22" cy="2" rx="9" ry="20" transform="rotate(18 -22 2)" fill="{ear}" {S}/>
<ellipse cx="22" cy="2" rx="9" ry="20" transform="rotate(-18 22 2)" fill="{ear}" {S}/>
<circle cx="0" cy="0" r="24" fill="{fur}" {S}/>
<ellipse cx="0" cy="12" rx="13" ry="10" fill="#fff1dc" {S3}/>
<ellipse cx="0" cy="6" rx="6" ry="4.5" fill="{INK}"/>
<path d="M-6 16 Q0 21 6 16" fill="none" {S3}/>
<circle cx="-9" cy="-7" r="4" fill="{INK}"/><circle cx="9" cy="-7" r="4" fill="{INK}"/>
<circle cx="-8" cy="-8.5" r="1.4" fill="#ffffff"/><circle cx="10" cy="-8.5" r="1.4" fill="#ffffff"/>
</g>'''


ICONS = {
    # ---------------- round 5: new items and KEV's taunt
    "penny": ("#ffe7a8", "#c77d1c", f'''
<circle cx="64" cy="66" r="38" fill="#e8913a" {S}/>
<circle cx="64" cy="66" r="27" fill="none" stroke="#ffc46b" stroke-width="4"/>
<path d="M64 46 V86 M54 54 Q64 46 74 54 Q74 64 64 66 Q54 68 54 78 Q64 86 74 78" fill="none" {S3}/>
<path d="M100 24 l5 10 l10 3 l-10 4 l-5 10 l-4 -10 l-10 -4 l10 -3 z" fill="#fff4b0" {S3}/>'''),
    "sour": ("#eaffb0", "#6aa31c", f'''
<path d="M30 70 Q30 40 64 40 Q98 40 98 70 Q98 100 64 100 Q30 100 30 70 Z" fill="#b6f03c" {S}/>
<path d="M30 70 L14 58 L18 82 Z M98 70 L114 58 L110 82 Z" fill="#ffd34d" {S}/>
<path d="M46 62 l8 6 M82 62 l-8 6" {S3} fill="none"/>
<path d="M50 84 Q57 76 64 84 Q71 92 78 84" fill="none" {S3}/>
<path d="M60 22 q4 8 0 12 M72 20 q4 8 0 12" stroke="#ffffff" stroke-width="4" stroke-linecap="round" fill="none"/>'''),
    "timeout": ("#fff3b8", "#c9a227", f'''
<rect x="24" y="22" width="80" height="90" rx="10" fill="#ffffff" {S}/>
<path d="M40 40 H88 M64 40 V96" stroke="#e0463a" stroke-width="12" stroke-linecap="round"/>
<path d="M40 40 H88 M64 40 V96" {S3} fill="none" opacity="0.35"/>'''),
    "backpack": ("#d8ccff", "#5a3fb8", f'''
<path d="M32 50 Q32 30 64 30 Q96 30 96 50 V102 Q96 108 90 108 H38 Q32 108 32 102 Z" fill="#8a6cf0" {S}/>
<rect x="44" y="66" width="40" height="26" rx="6" fill="#b9a6ff" {S}/>
<path d="M32 52 L18 44 L30 60 M96 52 L110 44 L98 60 M48 30 L44 14 L56 28 M80 30 L84 14 L72 28 M32 80 L16 80 L32 90 M96 80 L112 80 L96 90" fill="#ffd34d" {S3}/>'''),
    "taunt": ("#ffc9a3", "#c4542a", f'''
<rect x="30" y="34" width="68" height="66" rx="8" fill="#d9a066" {S}/>
<path d="M30 52 H98" {S3} fill="none"/>
<circle cx="52" cy="70" r="6" fill="{INK}"/>
<circle cx="76" cy="70" r="6" fill="{INK}"/>
<path d="M50 84 Q64 98 78 84 Z" fill="#ff6b6b" {S3}/>
<path d="M60 90 Q64 104 68 90" fill="#ff9aa8" {S3}/>
<path d="M16 22 l10 12 M112 22 l-10 12 M64 10 v14" stroke="{INK}" stroke-width="5" stroke-linecap="round"/>'''),
    # ---------------- items
    "noodle": ("#9bf0ff", "#1f9fc0", f'''
<g transform="rotate(-40 64 64)">
<rect x="14" y="50" width="100" height="28" rx="14" fill="#5fe0f5" {S}/>
<path d="M34 51v26M52 51v26M70 51v26M88 51v26" {S3} fill="none" opacity="0.55"/>
<ellipse cx="104" cy="64" rx="8" ry="13" fill="#38c1db" {S}/>
<ellipse cx="104" cy="64" rx="3" ry="5" fill="{INK}"/>
</g>'''),
    "bat": ("#ffc58f", "#d9611c", f'''
<g transform="rotate(-45 64 64)">
<path d="M14 58 L70 54 Q112 50 116 64 Q112 78 70 74 L14 70 Z" fill="#ff9447" {S}/>
<rect x="8" y="55" width="12" height="18" rx="5" fill="#ffd34d" {S}/>
<path d="M76 60 Q98 58 108 62" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none" opacity="0.7"/>
</g>'''),
    "squirt": ("#a9c7ff", "#2f5ed6", f'''
<path d="M22 46 H86 Q96 46 96 56 V62 H70 L64 70 H48 V92 Q48 98 42 98 H32 Q26 98 27 92 L32 62 H22 Q16 62 16 54 Q16 46 22 46 Z" fill="#ffd34d" {S}/>
<rect x="56" y="34" width="22" height="14" rx="5" fill="#ff5a5a" {S}/>
<path d="M50 62 Q54 76 62 72" fill="none" {S3}/>
<path d="M98 50 L118 44" stroke="#ffffff" stroke-width="5" stroke-linecap="round"/>
<path d="M98 56 L116 60" stroke="#ffffff" stroke-width="4" stroke-linecap="round"/>
<path d="M108 74 q-6 9 0 12 q6 -3 0 -12 z" fill="#7fd3ff" {S3}/>
<path d="M114 30 q-5 7 0 10 q5 -3 0 -10 z" fill="#7fd3ff" {S3}/>'''),
    "gloves": ("#fffbc8", "#c9b93a", f'''
<path d="M36 104 V58 Q36 50 43 50 Q50 50 50 58 V40 Q50 32 57 32 Q64 32 64 40 V36 Q64 28 71 28 Q78 28 78 36 V44 Q78 36 85 36 Q92 36 92 44 V78 Q92 104 66 104 Z" fill="#ffffff" {S}/>
<path d="M36 72 Q28 62 22 66 Q16 72 30 86 L36 92" fill="#ffffff" {S}/>
<rect x="34" y="98" width="60" height="14" rx="5" fill="#f2c94c" {S}/>
<path d="M58 70 q-4 10 0 16 q4 -6 0 -16z M74 64 q-4 14 0 22 q4 -8 0 -22z" fill="#ffe14d" {S3}/>'''),
    "helmet": ("#ffa3a3", "#c42a2a", f'''
<path d="M16 82 Q16 34 64 30 Q112 34 112 82 Z" fill="#ff4d4d" {S}/>
<path d="M44 38 L52 80 M64 32 V80 M84 38 L76 80" {S3} fill="none"/>
<path d="M30 50 Q34 40 44 36" stroke="#ffffff" stroke-width="6" stroke-linecap="round" fill="none" opacity="0.6"/>
<rect x="10" y="78" width="108" height="14" rx="7" fill="#3a3a48" {S}/>
<path d="M40 92 Q46 112 64 112 Q82 112 88 92" fill="none" {S}/>
<circle cx="64" cy="112" r="5" fill="#ffd34d" {S3}/>'''),
    "juice": ("#ffe2a6", "#e08a12", f'''
<path d="M70 30 L78 8 L90 10" fill="none" stroke="{INK}" stroke-width="9" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M70 30 L78 8 L90 10" fill="none" stroke="#ff5a8a" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M30 36 L44 26 H96 L82 36 Z" fill="#ffd34d" {S}/>
<path d="M82 36 L96 26 V102 L82 112 Z" fill="#e0a300" {S}/>
<rect x="30" y="36" width="52" height="76" rx="3" fill="#ffd34d" {S}/>
<circle cx="56" cy="76" r="17" fill="#ff8a1f" {S}/>
<path d="M56 59 q8 -8 14 -4 q-6 6 -14 4z" fill="#5bd16a" {S3}/>
<circle cx="50" cy="71" r="4" fill="#ffffff" opacity="0.7"/>'''),
    "socks": ("#e2c8ff", "#7a3fd0", f'''
<path d="M46 14 H84 V70 Q84 78 90 84 L102 96 Q110 106 100 114 Q92 120 82 112 L50 84 Q42 76 44 66 Z" fill="#ffffff" {S}/>
<rect x="44" y="14" width="42" height="16" rx="4" fill="#b07cff" {S}/>
<path d="M45 42 H84 M45 54 H84" stroke="#b07cff" stroke-width="7"/>
<path d="M88 100 Q96 94 104 102" fill="none" {S3}/>
<g transform="translate(64 74)">
<circle cx="-6" cy="-6" r="6" fill="#5bd16a" {S3}/><circle cx="6" cy="-6" r="6" fill="#5bd16a" {S3}/>
<circle cx="-6" cy="6" r="6" fill="#5bd16a" {S3}/><circle cx="6" cy="6" r="6" fill="#5bd16a" {S3}/>
</g>'''),
    "drink": ("#cfffb8", "#3fae2a", f'''
<rect x="36" y="22" width="56" height="92" rx="12" fill="#2f2f3c" {S}/>
<ellipse cx="64" cy="24" rx="26" ry="7" fill="#c9ccd6" {S}/>
<rect x="56" y="16" width="16" height="8" rx="3" fill="#9aa0ad" {S3}/>
<path d="M70 38 L50 72 H64 L56 100 L80 62 H66 L74 38 Z" fill="#9dff4d" {S3}/>
<path d="M44 40 V100" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.35"/>'''),
    "piggy": ("#ffd1e2", "#d9537f", f'''
<ellipse cx="62" cy="72" rx="42" ry="32" fill="#ff9ec0" {S}/>
<path d="M36 50 L40 30 L54 44 Z" fill="#ff7aa8" {S}/>
<rect x="38" y="96" width="12" height="16" rx="4" fill="#ff7aa8" {S}/>
<rect x="72" y="96" width="12" height="16" rx="4" fill="#ff7aa8" {S}/>
<ellipse cx="102" cy="72" rx="10" ry="12" fill="#ff7aa8" {S}/>
<circle cx="99" cy="69" r="2.5" fill="{INK}"/><circle cx="104" cy="76" r="2.5" fill="{INK}"/>
<circle cx="80" cy="60" r="4" fill="{INK}"/>
<rect x="50" y="44" width="22" height="6" rx="3" fill="{INK}"/>
<circle cx="62" cy="22" r="13" fill="#ffd34d" {S}/>
<text x="62" y="29" font-family="sans-serif" font-weight="900" font-size="19" text-anchor="middle" fill="{INK}">$</text>'''),
    # ---------------- abilities
    "slap": ("#e6e6f2", "#7a7a96", f'''
<path d="M40 108 Q28 96 28 76 L28 50 Q28 43 35 43 Q42 43 42 50 V66 L46 30 Q47 23 54 23 Q61 24 60 31 L58 60 L64 22 Q65 15 72 16 Q79 17 78 24 L74 60 L82 30 Q84 23 91 25 Q97 27 95 34 L88 66 Q92 60 100 62 Q106 66 102 74 L90 96 Q80 112 62 112 Z" fill="#ffd8b0" {S}/>
<path d="M104 26 L116 18 M108 42 L122 40 M100 12 L104 4" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>'''),
    "bash": ("#ffe39a", "#d08a00", f'''
<path d="M14 64 H40 M10 80 H34 M18 48 H38" stroke="#ffffff" stroke-width="7" stroke-linecap="round" opacity="0.8"/>
<rect x="40" y="44" width="52" height="40" rx="6" fill="#ffcf2e" {S}/>
<circle cx="54" cy="44" r="7" fill="#ffcf2e" {S3}/><circle cx="78" cy="44" r="7" fill="#ffcf2e" {S3}/>
<path d="M98 34 L104 52 L120 48 L108 62 L120 76 L102 74 L98 92 L92 76" fill="#ff6a3d" {S}/>'''),
    "hug": ("#ffd3ea", "#d94f95", f'''
<path d="M64 44 C56 22 22 22 24 52 C26 76 52 92 64 108 C76 92 102 76 104 52 C106 22 72 22 64 44 Z" fill="#ff4d7a" {S}/>
<path d="M36 40 Q40 34 48 34" stroke="#ffffff" stroke-width="6" stroke-linecap="round" fill="none" opacity="0.7"/>
<path d="M10 70 Q34 96 64 78 M118 70 Q94 96 64 78" fill="none" stroke="{INK}" stroke-width="15" stroke-linecap="round"/>
<path d="M10 70 Q34 96 64 78 M118 70 Q94 96 64 78" fill="none" stroke="#ffd8b0" stroke-width="8" stroke-linecap="round"/>
<path d="M104 14 v20 M94 24 h20" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M104 14 v20 M94 24 h20" stroke="#5bd16a" stroke-width="5" stroke-linecap="round"/>
<path d="M20 12 v14 M13 19 h14" stroke="{INK}" stroke-width="9" stroke-linecap="round"/>
<path d="M20 12 v14 M13 19 h14" stroke="#5bd16a" stroke-width="4" stroke-linecap="round"/>'''),
    "geyser": ("#c8ffd8", "#2c9d58", f'''
<path d="M50 112 V80 Q50 70 56 64 V54 H72 V64 Q78 70 78 80 V112 Z" fill="#7fe0a0" {S}/>
<rect x="54" y="46" width="20" height="10" rx="3" fill="#ff5a5a" {S3}/>
<rect x="50" y="84" width="28" height="14" fill="#ffffff" {S3}/>
<path d="M64 44 Q46 26 30 30 M64 44 Q64 22 64 10 M64 44 Q82 26 98 30" fill="none" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M64 44 Q46 26 30 30 M64 44 Q64 22 64 10 M64 44 Q82 26 98 30" fill="none" stroke="#bff6ff" stroke-width="5" stroke-linecap="round"/>
<circle cx="26" cy="44" r="5" fill="#bff6ff" {S3}/><circle cx="104" cy="44" r="5" fill="#bff6ff" {S3}/>
<circle cx="44" cy="14" r="4" fill="#bff6ff" {S3}/><circle cx="86" cy="14" r="4" fill="#bff6ff" {S3}/>'''),
    "glue": ("#d6e4ff", "#4a6fd0", f'''
<ellipse cx="66" cy="98" rx="46" ry="16" fill="#ffffff" {S}/>
<ellipse cx="58" cy="94" rx="14" ry="4" fill="#dfe8ff"/>
<path d="M50 84 V44 Q50 36 58 36 H70 Q78 36 78 44 V84 Z" fill="#ffffff" {S}/>
<rect x="50" y="52" width="28" height="18" fill="#ff8a1f" {S3}/>
<path d="M58 36 L62 16 H66 L70 36" fill="#ff8a1f" {S3}/>
<path d="M26 72 q-6 10 0 14 q6 -4 0 -14z" fill="#ffffff" {S3}/>
<path d="M98 66 q-6 10 0 14 q6 -4 0 -14z" fill="#ffffff" {S3}/>'''),
    "flop": ("#ffd0a8", "#d9601f", f'''
<path d="M20 104 L30 90 L40 100 L52 86 L64 98 L76 86 L88 100 L98 90 L108 104 Z" fill="#ffe14d" {S3}/>
<rect x="10" y="102" width="108" height="10" rx="5" fill="#7a5a3a" {S3}/>
<circle cx="16" cy="94" r="7" fill="#ffffff" {S3}/><circle cx="112" cy="94" r="7" fill="#ffffff" {S3}/>
<path d="M30 66 L16 52 M86 62 L96 46" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M30 66 L16 52 M86 62 L96 46" stroke="#ffd8b0" stroke-width="5" stroke-linecap="round"/>
<path d="M22 76 Q22 58 56 58 Q90 58 90 76 Q90 90 56 90 Q22 90 22 76 Z" fill="#ff5a5a" {S}/>
<path d="M22 76 Q22 62 38 59 V89 Q22 88 22 76 Z" fill="#4d7cff" {S3}/>
<circle cx="100" cy="72" r="14" fill="#ffd8b0" {S}/>
<path d="M95 70 l4 -3 l4 3 M100 78 h6" fill="none" {S3}/>
<path d="M40 18 V40 M58 12 V36 M76 18 V40" stroke="#ffffff" stroke-width="6" stroke-linecap="round" opacity="0.85"/>'''),
    "tape": ("#ffe2b8", "#b8742a", f'''
<path d="M52 76 L114 90 L118 110 L110 105 L104 114 L98 107 L52 100 Z" fill="#e0a85a" {S}/>
<path d="M74 89 L108 97" stroke="#ffffff" stroke-width="3" stroke-linecap="round" opacity="0.5"/>
<circle cx="54" cy="58" r="38" fill="#c98a3f" {S}/>
<circle cx="54" cy="58" r="30" fill="none" stroke="#a96d2a" stroke-width="3" opacity="0.7"/>
<circle cx="54" cy="58" r="17" fill="#f2deb4" {S}/>
<circle cx="54" cy="58" r="10" fill="#7a5a3a" {S3}/>
<path d="M28 40 Q34 30 46 26" stroke="#ffffff" stroke-width="6" stroke-linecap="round" fill="none" opacity="0.55"/>'''),
    "fort": ("#ffe9c2", "#b07a3a", f'''
<path d="M64 38 V12" {S}/>
<path d="M66 12 L88 18 L66 25 Z" fill="#ff5a5a" {S3}/>
<path d="M14 114 V38 H30 V50 H46 V38 H62 V50 H78 V38 H94 V50 H110 V38 H114 V114 Z" fill="#d9a05a" {S}/>
<path d="M14 114 V38 H30 V50 H46 V38 H62 V50 H78 V38 H94 V50 H110 V38 H114" fill="none" {S}/>
<path d="M36 54 V112 M92 54 V112" {S3} opacity="0.5"/>
<rect x="14" y="62" width="100" height="9" fill="#e8c98a" opacity="0.9"/>
<path d="M14 62 H114 M14 71 H114" {S3} opacity="0.6"/>
<path d="M50 114 V94 Q64 78 78 94 V114 Z" fill="#4a2f1f" {S}/>
<rect x="24" y="80" width="12" height="12" rx="2" fill="#4a2f1f" {S3}/>
<rect x="92" y="80" width="12" height="12" rx="2" fill="#4a2f1f" {S3}/>'''),
    "sticker": ("#d8f0ff", "#3a8ad0", f'''
<path d="{star(62, 66, 54, 26)}" fill="#ffffff" {S}/>
<path d="{star(62, 66, 42, 19)}" fill="#ffd34d"/>
<path d="M44 44 Q50 36 56 34" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none" opacity="0.8"/>
<circle cx="54" cy="64" r="4" fill="{INK}"/><circle cx="70" cy="64" r="4" fill="{INK}"/>
<path d="M54 76 Q62 84 70 76" fill="none" {S3}/>
<path d="M74 92 Q102 74 118 96 Q100 116 74 92 Z" fill="#d6dce8" {S}/>
<path d="M84 93 Q100 86 110 96" stroke="#ffffff" stroke-width="3" stroke-linecap="round" fill="none"/>'''),
    "notnap": ("#ffe0e0", "#c44a5a", f'''
<circle cx="30" cy="42" r="12" fill="#ffd34d" {S}/><circle cx="78" cy="42" r="12" fill="#ffd34d" {S}/>
<path d="M30 102 L22 114 M78 102 L86 114" {S}/>
<circle cx="54" cy="72" r="34" fill="#ff5a5a" {S}/>
<circle cx="54" cy="72" r="25" fill="#ffffff" {S3}/>
<path d="M54 72 V54 M54 72 L66 78" {S}/>
<circle cx="54" cy="72" r="3.5" fill="{INK}"/>
<path d="M36 50 Q40 44 48 42" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none" opacity="0.6"/>
<text x="104" y="54" font-family="sans-serif" font-weight="900" font-size="44" text-anchor="middle" fill="#8fb8ff" stroke="{INK}" stroke-width="3.5" stroke-linejoin="round">Z</text>
<path d="M88 22 L120 56 M120 22 L88 56" stroke="{INK}" stroke-width="12" stroke-linecap="round"/>
<path d="M88 22 L120 56 M120 22 L88 56" stroke="#ff3030" stroke-width="6" stroke-linecap="round"/>'''),
    "peas": ("#f0ffd0", "#6aa83a", f'''
<path d="M12 38 H58 M20 52 H48 M14 70 H66 M22 84 H54 M12 100 H56" stroke="#ffffff" stroke-width="6" stroke-linecap="round" opacity="0.85"/>
<circle cx="84" cy="40" r="15" fill="#5bd16a" {S}/>
<circle cx="98" cy="74" r="15" fill="#5bd16a" {S}/>
<circle cx="76" cy="100" r="15" fill="#5bd16a" {S}/>
<circle cx="79" cy="35" r="4.5" fill="#ffffff" opacity="0.8"/>
<circle cx="93" cy="69" r="4.5" fill="#ffffff" opacity="0.8"/>
<circle cx="71" cy="95" r="4.5" fill="#ffffff" opacity="0.8"/>'''),
    "hop": ("#e4e4ee", "#6e6e86", f'''
<g fill="none" stroke="#ffffff" stroke-width="5" stroke-linejoin="round">
<rect x="30" y="88" width="28" height="26"/><rect x="16" y="62" width="28" height="26"/>
<rect x="44" y="62" width="28" height="26"/><rect x="30" y="36" width="28" height="26"/>
</g>
<g font-family="sans-serif" font-weight="900" font-size="16" text-anchor="middle" fill="#ffffff">
<text x="44" y="107">1</text><text x="30" y="81">2</text><text x="58" y="81">3</text><text x="44" y="55">4</text></g>
<path d="M58 102 Q86 96 90 60" fill="none" stroke="#ffffff" stroke-width="4" stroke-dasharray="2 8" stroke-linecap="round"/>
{sneaker(64, 30, 0.62, -20, "#ff5a5a")}
<path d="M96 66 L104 74 M86 70 L88 80 M104 58 L114 60" stroke="#ffd34d" stroke-width="4" stroke-linecap="round"/>'''),
    "marbles": ("#e8e0ff", "#5a4aa8", f'''
<circle cx="30" cy="46" r="13" fill="#c07cff" {S}/>
<circle cx="94" cy="48" r="15" fill="#ffd34d" {S}/>
<circle cx="62" cy="48" r="20" fill="#5bd16a" {S}/>
<circle cx="42" cy="84" r="23" fill="#4d9cff" {S}/>
<circle cx="84" cy="88" r="21" fill="#ff5a5a" {S}/>
<path d="M52 44 Q62 54 72 44 M30 82 Q42 94 54 82 M74 86 Q84 96 94 86 M86 46 Q94 52 102 46" fill="none" stroke="#ffffff" stroke-width="3.5" stroke-linecap="round" opacity="0.6"/>
<circle cx="55" cy="40" r="5" fill="#ffffff"/><circle cx="34" cy="75" r="6" fill="#ffffff"/>
<circle cx="77" cy="80" r="5" fill="#ffffff"/><circle cx="89" cy="42" r="4" fill="#ffffff"/>
<circle cx="26" cy="42" r="3" fill="#ffffff"/>
<path d="{star(108, 22, 9, 3, 4, 0)}" fill="#ffffff"/>'''),
    "slingshot": ("#dfffe0", "#4a9a5a", f'''
<path d="M64 118 V74 M64 76 L36 32 M64 76 L92 32" fill="none" stroke="{INK}" stroke-width="18" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M64 118 V74 M64 76 L36 32 M64 76 L92 32" fill="none" stroke="#b9783a" stroke-width="10" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M60 96 H68 M60 104 H68" stroke="#7a4a22" stroke-width="3"/>
<path d="M36 32 L60 88 M92 32 L68 88" fill="none" stroke="{INK}" stroke-width="8" stroke-linecap="round"/>
<path d="M36 32 L60 88 M92 32 L68 88" fill="none" stroke="#ff5a5a" stroke-width="4" stroke-linecap="round"/>
<ellipse cx="64" cy="90" rx="14" ry="9" fill="#6a3a1a" {S3}/>
<circle cx="64" cy="84" r="9" fill="#a8acb8" {S3}/>
<circle cx="61" cy="81" r="2.5" fill="#ffffff" opacity="0.8"/>'''),
    "pillow": ("#e0e8ff", "#5a6ad0", f'''
<path d="M10 50 Q20 44 30 50 M8 70 Q18 64 28 70 M12 90 Q22 84 32 90" fill="none" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>
<path d="M30 108 Q70 122 108 96" fill="none" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.7"/>
{pillow(72, 66, 40, 28, -12)}
<path d="M56 46 Q64 42 74 44" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none"/>'''),
    "sneak": ("#9a88c0", "#241634", f'''
<ellipse cx="64" cy="54" rx="46" ry="32" fill="#0f0a18" stroke="{INK}" stroke-width="4"/>
<ellipse cx="48" cy="54" rx="11" ry="8" fill="#ffffff" {S3}/>
<ellipse cx="80" cy="54" rx="11" ry="8" fill="#ffffff" {S3}/>
<circle cx="53" cy="55" r="4.5" fill="{INK}"/><circle cx="85" cy="55" r="4.5" fill="{INK}"/>
<path d="M36 42 L58 46 M92 42 L70 46" stroke="#ffffff" stroke-width="3" stroke-linecap="round" opacity="0.5"/>
<g fill="#c8b8ff" {S3}>
<ellipse cx="22" cy="106" rx="6" ry="8"/><ellipse cx="46" cy="96" rx="6" ry="8"/>
<ellipse cx="74" cy="106" rx="6" ry="8"/><ellipse cx="98" cy="96" rx="6" ry="8"/>
</g>'''),
    "tackle": ("#ffe8c0", "#d0702a", f'''
<path d="{star(98, 64, 26, 12, 8, 0)}" fill="#ffd34d" {S}/>
<path d="M12 50 H56 V30 L94 64 L56 98 V78 H12 Z" fill="#ff5a3a" {S}/>
<path d="M20 58 H60" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.6"/>
<path d="{star(104, 22, 10, 4)}" fill="#ffffff" {S3}/>
<path d="{star(106, 104, 9, 4)}" fill="#ffffff" {S3}/>'''),
    "pillowfight": ("#ffe0f0", "#c04a8a", f'''
{pillow(64, 68, 44, 20, 38, "#ffffff")}
{pillow(64, 68, 44, 20, -38, "#bfe0ff")}
<g fill="#ffffff" {S3}>
<path d="M22 22 Q34 14 40 28 Q28 32 22 22 Z"/><path d="M98 18 Q112 18 110 32 Q98 30 98 18 Z"/>
<path d="M16 96 Q22 84 32 92 Q24 102 16 96 Z"/><path d="M100 106 Q108 94 116 104 Q108 114 100 106 Z"/>
</g>
<path d="M22 22 L40 28 M98 18 L110 32 M16 96 L32 92 M100 106 L116 104" stroke="{INK}" stroke-width="2"/>'''),
    "fizzbomb": ("#ffd6c8", "#c43a2a", f'''
<path d="M64 22 Q66 10 80 12 Q92 14 96 22" fill="none" {S}/>
<path d="{star(98, 22, 14, 5, 6)}" fill="#ffd34d" {S3}/>
<circle cx="98" cy="22" r="4" fill="#ffffff"/>
<path d="M40 108 Q40 116 48 116 H80 Q88 116 88 108 V66 Q88 54 74 46 V32 H54 V46 Q40 54 40 66 Z" fill="#7a3a1a" {S}/>
<rect x="52" y="22" width="24" height="12" rx="3" fill="#ff5a5a" {S}/>
<rect x="40" y="74" width="48" height="20" fill="#ff5a5a" {S3}/>
<path d="M48 84 H80" stroke="#ffffff" stroke-width="4" stroke-linecap="round"/>
<path d="M48 60 V104" stroke="#ffffff" stroke-width="4" stroke-linecap="round" opacity="0.4"/>
<g fill="#ffffff" {S3}><circle cx="26" cy="56" r="6"/><circle cx="20" cy="80" r="4"/><circle cx="102" cy="54" r="5"/>
<circle cx="108" cy="78" r="7"/><circle cx="32" cy="30" r="4"/><circle cx="104" cy="100" r="4"/></g>'''),
    "volcano": ("#c8ecff", "#3a7fc0", f'''
<rect x="8" y="106" width="112" height="12" rx="4" fill="#5bd16a" {S3}/>
<path d="M16 108 L48 54 H80 L112 108 Z" fill="#a86a3a" {S}/>
<path d="M30 92 Q46 86 58 94 M76 80 Q90 76 98 86" fill="none" stroke="#7a4a22" stroke-width="3.5" stroke-linecap="round"/>
<path d="M42 58 Q32 50 40 40 Q38 28 52 30 Q58 18 70 26 Q84 20 86 34 Q98 36 92 48 Q96 58 84 58 Z" fill="#ff6a8a" {S}/>
<path d="M50 56 Q46 70 52 74 Q58 70 54 56 M76 56 Q72 76 80 80 Q86 74 80 56" fill="#ff6a8a" {S3}/>
<path d="M54 36 Q60 32 66 36" stroke="#ffffff" stroke-width="4" stroke-linecap="round" fill="none" opacity="0.8"/>
<g fill="#ff6a8a" {S3}><circle cx="30" cy="22" r="5"/><circle cx="100" cy="18" r="5"/><circle cx="64" cy="10" r="4"/></g>'''),
    "turret": ("#c8dcff", "#3a62c8", f'''
<rect x="74" y="44" width="42" height="14" rx="4" fill="#5a5f6e" {S}/>
<rect x="108" y="41" width="10" height="20" rx="3" fill="#5a5f6e" {S3}/>
<path d="M40 66 V48 Q40 30 62 30 Q84 30 84 48 V66 Z" fill="#ffd34d" {S}/>
<rect x="56" y="22" width="12" height="10" rx="3" fill="#ffd34d" {S3}/>
<rect x="24" y="64" width="80" height="50" rx="6" fill="#ffd34d" {S}/>
<path d="M30 70 V108" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.5"/>
<circle cx="50" cy="90" r="5" fill="#e0a300" {S3}/><circle cx="78" cy="90" r="5" fill="#e0a300" {S3}/>
<rect x="52" y="40" width="20" height="10" rx="3" fill="{INK}"/>'''),
    "rally": ("#fff0b0", "#d08a10", f'''
<rect x="44" y="72" width="12" height="28" rx="4" fill="#3a3a48" {S}/>
<rect x="14" y="54" width="18" height="22" rx="4" fill="#3a3a48" {S}/>
<path d="M30 52 L78 28 V100 L30 78 Z" fill="#ff5a5a" {S}/>
<ellipse cx="78" cy="64" rx="9" ry="36" fill="#ffffff" {S}/>
<path d="M38 56 L70 40" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.6"/>
<path d="M96 46 Q104 64 96 82 M106 34 Q120 64 106 94" fill="none" stroke="{INK}" stroke-width="10" stroke-linecap="round"/>
<path d="M96 46 Q104 64 96 82 M106 34 Q120 64 106 94" fill="none" stroke="#ffffff" stroke-width="5" stroke-linecap="round"/>'''),
    "golem": ("#e0e0e8", "#5a5a6e", f'''
<rect x="18" y="20" width="92" height="94" rx="8" fill="#c8643a" {S}/>
<path d="M18 42 H110 M18 66 H110 M18 90 H110 M50 20 V42 M84 20 V42 M34 42 V66 M70 42 V66 M98 42 V66 M50 66 V90 M84 66 V90 M30 90 V114 M70 90 V114 M98 90 V114" stroke="#8a3a1a" stroke-width="3"/>
<rect x="18" y="20" width="92" height="94" rx="8" fill="none" {S}/>
<path d="M28 46 L56 56 M100 46 L72 56" stroke="{INK}" stroke-width="9" stroke-linecap="round"/>
<rect x="32" y="56" width="22" height="14" rx="3" fill="#ffe14d" {S3}/>
<rect x="74" y="56" width="22" height="14" rx="3" fill="#ffe14d" {S3}/>
<rect x="36" y="84" width="56" height="16" rx="3" fill="{INK}"/>
<path d="M46 84 V92 M58 84 V92 M70 84 V92 M82 84 V92" stroke="#ffffff" stroke-width="4"/>'''),
    "bubble": ("#d8f6ff", "#3a9ad0", f'''
<circle cx="64" cy="64" r="46" fill="#bfeeff" fill-opacity="0.55" {S}/>
<path d="M28 80 Q44 104 74 104" fill="none" stroke="#ff9ee0" stroke-width="5" stroke-linecap="round" opacity="0.8"/>
<path d="M34 86 Q50 100 80 98" fill="none" stroke="#b8ff9e" stroke-width="4" stroke-linecap="round" opacity="0.8"/>
<path d="M36 48 Q44 30 64 26" fill="none" stroke="#ffffff" stroke-width="8" stroke-linecap="round"/>
<circle cx="88" cy="40" r="5" fill="#ffffff"/>'''),
    "boost": ("#d8fff0", "#2aa08a", f'''
<path d="M10 46 H34 M6 64 H28 M12 82 H34" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>
<circle cx="58" cy="64" r="28" fill="#bfeeff" fill-opacity="0.6" {S}/>
<path d="M42 52 Q48 42 58 40" fill="none" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>
<path d="M80 52 H100 V40 L122 64 L100 88 V76 H80 Z" fill="#ffd34d" {S}/>'''),
    "suds": ("#e0f4ff", "#4a7ad0", f'''
<g fill="#ffffff" {S3}>
<circle cx="30" cy="94" r="18"/><circle cx="98" cy="94" r="18"/><circle cx="48" cy="72" r="20"/>
<circle cx="80" cy="70" r="22"/><circle cx="64" cy="50" r="18"/><circle cx="64" cy="94" r="22"/>
<circle cx="40" cy="100" r="14"/><circle cx="88" cy="100" r="14"/></g>
<rect x="14" y="104" width="100" height="12" rx="6" fill="#ffffff" {S3}/>
<path d="M56 44 Q60 38 68 38 M70 62 Q76 56 84 58 M38 66 Q42 60 48 60" fill="none" stroke="#bfe0ff" stroke-width="4" stroke-linecap="round"/>
<g fill="#bfeeff" fill-opacity="0.7" {S3}><circle cx="98" cy="36" r="8"/><circle cx="28" cy="40" r="6"/><circle cx="84" cy="18" r="5"/></g>'''),
    "giantbubble": ("#f0e0ff", "#7a4ac8", f'''
<circle cx="64" cy="64" r="54" fill="#d8f4ff" fill-opacity="0.45" {S}/>
<path d="M30 30 Q44 16 64 14" fill="none" stroke="#ffffff" stroke-width="8" stroke-linecap="round"/>
<circle cx="100" cy="28" r="5" fill="#ffffff"/>
<path d="M22 86 Q38 112 72 114" fill="none" stroke="#ff9ee0" stroke-width="5" stroke-linecap="round" opacity="0.8"/>
<path d="M64 62 V84 M64 84 L54 98 M64 84 L74 98 M64 68 L50 56 M64 68 L78 56" fill="none" {S}/>
<circle cx="64" cy="52" r="9" fill="#ffd8b0" {S3}/>'''),
    "fetch": ("#c8ecff", "#2f7fbf", f'''
<path d="M10 50 H40 M14 66 H36 M10 82 H40" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>
<circle cx="76" cy="66" r="34" fill="#d8f03a" {S}/>
<path d="M50 44 Q70 66 50 90 M102 42 Q82 66 102 90" fill="none" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>
<circle cx="66" cy="50" r="6" fill="#ffffff" opacity="0.6"/>'''),
    "treat": ("#ffd0c8", "#c8343a", f'''
<g transform="rotate(-30 64 64)">
<g fill="{INK}" stroke="{INK}" stroke-width="10">
<rect x="34" y="54" width="60" height="20"/><circle cx="32" cy="52" r="13"/><circle cx="32" cy="76" r="13"/>
<circle cx="96" cy="52" r="13"/><circle cx="96" cy="76" r="13"/></g>
<g fill="#e8b878">
<rect x="34" y="54" width="60" height="20"/><circle cx="32" cy="52" r="13"/><circle cx="32" cy="76" r="13"/>
<circle cx="96" cy="52" r="13"/><circle cx="96" cy="76" r="13"/></g>
<path d="M28 46 Q32 42 36 44 M40 58 H84" stroke="#ffffff" stroke-width="4" stroke-linecap="round" fill="none" opacity="0.7"/>
<g fill="#a8723a"><circle cx="50" cy="66" r="2.5"/><circle cx="64" cy="64" r="2.5"/><circle cx="78" cy="67" r="2.5"/></g>
</g>'''),
    "raise": ("#d8ffe0", "#3aa870", f'''
<path d="M64 26 V12" {S}/><circle cx="64" cy="10" r="5" fill="#ff5a5a" {S3}/>
<rect x="34" y="26" width="60" height="44" rx="8" fill="#b8c0d0" {S}/>
<circle cx="52" cy="46" r="7" fill="#ffffff" {S3}/><circle cx="52" cy="46" r="2.5" fill="{INK}"/>
<path d="M70 41 L82 51 M82 41 L70 51" {S3}/>
<rect x="50" y="58" width="28" height="6" rx="2" fill="{INK}"/>
<rect x="38" y="74" width="52" height="40" rx="6" fill="#8a94a8" {S}/>
<path d="M44 84 L84 104" {S3}/><path d="M50 82 L46 90 M60 87 L56 95 M70 92 L66 100 M80 97 L76 105" {S3}/>
<g transform="rotate(30 64 40)"><rect x="40" y="32" width="48" height="13" rx="5" fill="#f4c49a" {S3}/>
<rect x="58" y="32" width="12" height="13" fill="#ffe8d4" {S3}/></g>
<path d="M108 100 V70 M98 80 L108 68 L118 80" fill="none" stroke="{INK}" stroke-width="11" stroke-linecap="round" stroke-linejoin="round"/>
<path d="M108 100 V70 M98 80 L108 68 L118 80" fill="none" stroke="#5bd16a" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"/>'''),
    "dogs": ("#fff0d0", "#c8862a", f'''
{dog(38, 70, "#c8864a", "#7a4a22")}
{dog(90, 66, "#f0f0f0", "#3a3a48")}
<path d="M84 84 Q90 96 96 84" fill="#ff7a9a" {S3}/>'''),
    # ---------------- more items
    "candy": ("#ffcf96", "#b0602a", f'''
<g transform="rotate(-25 64 64)">
<rect x="10" y="50" width="34" height="28" rx="3" fill="#7a3a1a" {S}/>
<path d="M22 51 V77 M33 51 V77" stroke="#5a2a10" stroke-width="3"/>
<path d="M36 46 L44 52 L36 58 L44 64 L36 70 L44 76 L36 82 H100 L108 76 L114 82 V46 L108 52 L100 46 Z" fill="#4d7cff" {S}/>
<rect x="56" y="52" width="32" height="24" rx="4" fill="#ffd34d" {S3}/>
<path d="M62 64 H82" {S3}/>
<path d="M48 52 H96" stroke="#ffffff" stroke-width="4" stroke-linecap="round" opacity="0.5"/>
</g>'''),
    "sneakers": ("#ffffff", "#9aa0b0", f'''
{sneaker(18, 34, 1.08, 0, "#ff5a5a")}
<path d="M14 100 H40 M24 110 H58" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.9"/>'''),
    "stopwatch": ("#dceaff", "#4a6a9a", f'''
<rect x="56" y="14" width="16" height="16" rx="4" fill="#c9ccd6" {S}/>
<rect x="50" y="8" width="28" height="10" rx="4" fill="#ff5a5a" {S}/>
<path d="M92 40 L100 32" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M92 40 L100 32" stroke="#c9ccd6" stroke-width="5" stroke-linecap="round"/>
<circle cx="64" cy="72" r="42" fill="#c9ccd6" {S}/>
<circle cx="64" cy="72" r="33" fill="#ffffff" {S3}/>
<path d="M64 43 V50 M64 94 V101 M35 72 H42 M86 72 H93" {S3}/>
<path d="M64 72 L82 52" stroke="#ff3030" stroke-width="5" stroke-linecap="round"/>
<path d="M64 72 V58" {S}/>
<circle cx="64" cy="72" r="4" fill="{INK}"/>
<path d="M34 54 Q40 40 54 34" stroke="#ffffff" stroke-width="5" stroke-linecap="round" fill="none" opacity="0.7"/>'''),
    "pads": ("#ffdcb0", "#d0601a", f'''
<g>
<rect x="18" y="16" width="40" height="100" rx="14" fill="#ff8a1f" {S}/>
<rect x="70" y="16" width="40" height="100" rx="14" fill="#ff8a1f" {S}/>
<path d="M20 44 H56 M20 60 H56 M72 44 H108 M72 60 H108" {S3}/>
<rect x="18" y="74" width="40" height="10" fill="#ffffff" {S3}/>
<rect x="70" y="74" width="40" height="10" fill="#ffffff" {S3}/>
<path d="M28 22 V40 M80 22 V40" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.6"/>
<path d="M38 92 V112 M90 92 V112" {S3} opacity="0.6"/>
</g>'''),
    "skates": ("#ffd6ec", "#d04a94", f'''
<path d="M30 20 H58 Q62 20 62 26 V60 Q86 60 100 70 Q108 76 106 84 H24 V26 Q24 20 30 20 Z" fill="#ffffff" {S}/>
<path d="M44 32 L60 28 M44 42 L60 38 M44 52 L60 48" stroke="#ff5aa8" stroke-width="4" stroke-linecap="round"/>
<path d="M24 34 H40" {S3}/>
<rect x="18" y="82" width="92" height="10" rx="4" fill="#ff5aa8" {S}/>
<path d="M108 80 L118 86 L114 96 L104 92 Z" fill="#3a3a48" {S3}/>
<circle cx="38" cy="102" r="12" fill="#ffd34d" {S}/><circle cx="90" cy="102" r="12" fill="#ffd34d" {S}/>
<circle cx="38" cy="102" r="4" fill="{INK}"/><circle cx="90" cy="102" r="4" fill="{INK}"/>'''),
    "walkie": ("#b0b4c0", "#2e3240", f'''
<path d="M44 40 V8" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M44 40 V8" stroke="#3a3a48" stroke-width="5" stroke-linecap="round"/>
<circle cx="44" cy="10" r="6" fill="#ff5a5a" {S3}/>
<path d="M86 24 Q94 32 86 40 M96 16 Q110 32 96 48" fill="none" stroke="#ffffff" stroke-width="5" stroke-linecap="round"/>
<rect x="36" y="36" width="56" height="82" rx="12" fill="#ffd34d" {S}/>
<rect x="44" y="46" width="40" height="18" rx="3" fill="#9dff9d" {S3}/>
<path d="M46 74 H82 M46 82 H82 M46 90 H82" stroke="{INK}" stroke-width="4" stroke-linecap="round"/>
<rect x="52" y="98" width="24" height="10" rx="4" fill="#ff5a5a" {S3}/>
<rect x="30" y="56" width="8" height="22" rx="3" fill="#3a3a48" {S3}/>'''),
    "firstaid": ("#ffffff", "#d84a4a", f'''
<path d="M48 40 V28 Q48 22 54 22 H74 Q80 22 80 28 V40" fill="none" stroke="{INK}" stroke-width="11" stroke-linecap="round"/>
<path d="M48 40 V28 Q48 22 54 22 H74 Q80 22 80 28 V40" fill="none" stroke="#c9ccd6" stroke-width="5" stroke-linecap="round"/>
<rect x="16" y="38" width="96" height="74" rx="10" fill="#ffffff" {S}/>
<path d="M56 50 H72 V66 H88 V82 H72 V98 H56 V82 H40 V66 H56 Z" fill="#ff3030" {S3}/>
<path d="M24 46 V100" stroke="#dfe4ee" stroke-width="5" stroke-linecap="round"/>'''),
    "glass": ("#dff2ff", "#3a8ad0", f'''
<path d="M74 74 L110 110" stroke="{INK}" stroke-width="22" stroke-linecap="round"/>
<path d="M74 74 L110 110" stroke="#9a5a2a" stroke-width="13" stroke-linecap="round"/>
<circle cx="52" cy="52" r="34" fill="#c9ccd6" {S}/>
<circle cx="52" cy="52" r="25" fill="#e8f8ff" {S3}/>
<path d="M36 46 Q40 34 52 32" fill="none" stroke="#ffffff" stroke-width="6" stroke-linecap="round"/>'''),
    "bandaids": ("#ffe6d2", "#c8784a", f'''
<g transform="rotate(38 64 64)">
<rect x="14" y="48" width="100" height="32" rx="16" fill="#f0b888" {S}/>
<rect x="50" y="50" width="28" height="28" rx="4" fill="#ffe0c4" {S3}/>
</g>
<g transform="rotate(-38 64 64)">
<rect x="14" y="48" width="100" height="32" rx="16" fill="#f0b888" {S}/>
<rect x="50" y="50" width="28" height="28" rx="4" fill="#ffe0c4" {S3}/>
<g fill="#c8885a"><circle cx="28" cy="60" r="2"/><circle cx="36" cy="68" r="2"/><circle cx="92" cy="60" r="2"/><circle cx="100" cy="68" r="2"/></g>
</g>'''),
    "tower": ("#e8f0ff", "#4a5a8a", f'''
<rect x="40" y="46" width="48" height="66" rx="5" fill="#d8b070" {S}/>
<path d="M30 48 V28 H42 V38 H54 V28 H74 V38 H86 V28 H98 V48 Z" fill="#e8c890" {S}/>
<rect x="56" y="70" width="16" height="22" rx="7" fill="{INK}"/>
<path d="M64 28 V8 L86 15 L64 22" fill="#ff5a5a" {S3}/>
<path d="M46 54 V104" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.45"/>'''),
    "wall": ("#ffe8d8", "#a85a3a", f'''
<rect x="14" y="30" width="100" height="72" rx="6" fill="#c8643a" {S}/>
<path d="M14 54 H114 M14 78 H114 M44 30 V54 M84 30 V54 M30 54 V78 M64 54 V78 M98 54 V78 M44 78 V102 M84 78 V102" stroke="#8a3a1a" stroke-width="4"/>
<rect x="14" y="30" width="100" height="72" rx="6" fill="none" {S}/>
<path d="M22 38 H60" stroke="#ffffff" stroke-width="5" stroke-linecap="round" opacity="0.45"/>'''),
    "ko": ("#fff0c8", "#c84a3a", f'''
<path d="{star(64, 64, 50, 24, 8)}" fill="#ffd34d" {S}/>
<path d="M44 50 L58 64 M58 50 L44 64 M70 50 L84 64 M84 50 L70 64" stroke="{INK}" stroke-width="7" stroke-linecap="round"/>
<path d="M50 84 Q64 76 78 84" fill="none" stroke="{INK}" stroke-width="6" stroke-linecap="round"/>'''),
}


def main() -> int:
    os.makedirs(OUT, exist_ok=True)
    only = set(sys.argv[1:])
    for key, (c1, c2, body) in ICONS.items():
        if only and key not in only:
            continue
        svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">{tile(c1, c2)}{body}</svg>'
        out = os.path.join(OUT, key + ".png")
        subprocess.run(["rsvg-convert", "-w", "128", "-h", "128", "-o", out], input=svg.encode(), check=True)
    print("wrote", len(ICONS) if not only else len(only), "icons to", os.path.normpath(OUT))
    return 0


if __name__ == "__main__":
    sys.exit(main())
