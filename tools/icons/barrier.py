"""The barrier skill's ability icon: 14x14, one still picture, in art/icons/barrier.png
(the HUD dims it and sweeps a wedge over it while it recharges). Run: python3 tools/icons/barrier.py"""
import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..', 'anim'))
from pngio import png

SIZE = 14
GOLD = (253, 238, 130, 255)
AMBER = (255, 154, 74, 255)
MAGENTA = (255, 43, 214, 255)
CYAN = (45, 226, 230, 255)
WHITE = (255, 255, 255, 255)

# Faceted gold/amber octagon with cyan & magenta inner plasma arcs (mix of Concept 2 + 3).
ICON = """
....GGGGGG....
...A......A...
..A..CCCC..A..
.A..C....C..A.
G..M......C..G
G.M...WW...G.G
G.M..WWWW..M.G
G.C...WW...M.G
G..C......M..G
.A..M....M..A.
..A..MMMM..A..
...A......A...
....GGGGGG....
..............
"""

PALETTE = {'G': GOLD, 'A': AMBER, 'M': MAGENTA, 'C': CYAN, 'W': WHITE}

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
