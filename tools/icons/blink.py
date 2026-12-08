"""The blink skill's ability icon: 14x14, one still picture, in art/icons/blink.png
(the HUD dims it and sweeps a wedge over it while it recharges). Run: python3 tools/icons/blink.py"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'anim'))
from pngio import png

SIZE = 14
SOFT = (216, 210, 232, 255)
CYAN = (45, 226, 230, 255)
PINK = (255, 42, 109, 255)
WHITE = (254, 255, 254, 255)

# A pale figure snapping out of a cyan/pink phase tear (matches art/icons/dash.png & barrier.png).
ICON = """
..............
......C.......
.....CW..SS...
....C.W..SS...
...C..W.SSSS..
..P..CC..SS...
..P.C.W..SS...
..P..CC.S..S..
...C..W.S..S..
....C.W.......
.....CW.......
......C.......
..............
..............
"""

PALETTE = {'S': SOFT, 'C': CYAN, 'P': PINK, 'W': WHITE}

scale = int(sys.argv[1]) if len(sys.argv) > 1 else 1
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'art', 'icons', 'blink.png')
back = (7, 3, 15, 255) if scale > 1 else (0, 0, 0, 0)
rows = []
for line in ICON.split():
    row = []
    for ch in line:
        row += [PALETTE.get(ch, back)] * scale
    rows += [row] * scale
png(out, SIZE * scale, SIZE * scale, rows)
