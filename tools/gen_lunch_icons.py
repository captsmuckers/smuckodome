#!/usr/bin/env python3
"""Lunch Wars item and ability icons: cartoon drawings as SVG, rendered to 128 px PNGs in ui/lunch/.

    python3 tools/gen_lunch_icons.py          (needs rsvg-convert; then `godot --headless --path . --import`)

Each icon is a rounded tile in the item's colour (same colours as lunch_combat.gd ITEMS) with a thick-outlined
drawing on it, so it reads at 40 px in the item slots and 26 px in the shop rows.
"""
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


ICONS = {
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
