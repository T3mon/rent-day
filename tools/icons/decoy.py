"""The decoy skill's ability icon: 14x14, one still picture, in art/icons/decoy.png
(the HUD dims it and sweeps a wedge over it while it recharges, and the Skill Wheel frames it).
Run: python3 tools/icons/decoy.py"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'anim'))
from pngio import png

SIZE = 14
SOFT = (216, 210, 232, 255)
CYAN = (45, 226, 230, 255)
PINK = (255, 42, 109, 255)
WHITE = (254, 255, 254, 255)

# A solid figure stepping back while its cyan/pink hologram twin strides forward.
ICON = """
..............
...SS....CC...
...SS...CCCP..
..SSSS..CCC...
...SS..C.WC.P.
...SS....CC...
..S..S..CC.P..
..S..S..C..C..
..S..S.C....C.
........P..C..
..............
..............
..............
..............
"""

PALETTE = {'S': SOFT, 'C': CYAN, 'P': PINK, 'W': WHITE}

scale = int(sys.argv[1]) if len(sys.argv) > 1 else 1
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'art', 'icons', 'decoy.png')
back = (7, 3, 15, 255) if scale > 1 else (0, 0, 0, 0)
rows = []
for line in ICON.split():
    row = []
    for ch in line:
        row += [PALETTE.get(ch, back)] * scale
    rows += [row] * scale
png(out, SIZE * scale, SIZE * scale, rows)
