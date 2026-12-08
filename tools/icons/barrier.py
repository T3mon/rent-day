"""The barrier skill's ability icon: 14x14, one still picture, in art/icons/barrier.png
(the HUD dims it and sweeps a wedge over it while it recharges). Run: python3 tools/icons/barrier.py"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'anim'))
from pngio import png

SIZE = 14
SOFT = (216, 210, 232, 255)   # the figure: pale, like the dash icon's runner
CYAN = (222, 184, 65, 255)    # the bubble: gold #DEB841, as in art/barrier
DEEP = (150, 118, 52, 255)    # the bubble's shadow side
WHITE = (254, 255, 254, 255)

# The player standing in the barrier's bubble, lit on the upper left like the bubble in art/barrier.
ICON = """
....WCCCCD....
..WC......DD..
.C....##....D.
.C....##....D.
C...######...D
C..#.####.#..D
C....####....D
C....#..#....D
C....#..#....D
.C..##..##..D.
.C..........D.
..CD......DD..
....DDDDDD....
..............
"""

PALETTE = {'#': SOFT, 'C': CYAN, 'D': DEEP, 'W': WHITE}

scale = int(sys.argv[1]) if len(sys.argv) > 1 else 1
out = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.dirname(__file__), '..', '..', 'art', 'icons', 'barrier.png')
back = (7, 3, 15, 255) if scale > 1 else (0, 0, 0, 0)
rows = []
for line in ICON.split():
    row = []
    for ch in line:
        row += [PALETTE.get(ch, back)] * scale
    rows += [row] * scale
png(out, SIZE * scale, SIZE * scale, rows)
