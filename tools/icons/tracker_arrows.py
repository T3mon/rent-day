"""16-direction pixel-art edge arrows for EnemyTracker (art/icons/tracker_arrows.png).
Layout: 16 columns (angles 0..15 clockwise from right, 22.5 deg steps), 2 rows:
  row 0: electric cyan (Ping)
  row 1: hot pink (Last One)
Each cell is 11x11 pixels, outlined in Ink with a white tip glint so it draws cleanly at 1:1
native pixels with zero rotation.
Run: python3 tools/icons/tracker_arrows.py"""
import math
import os
import sys

HERE = os.path.dirname(__file__)
sys.path.insert(0, os.path.join(HERE, '..', 'anim'))
from pngio import png

CELL = 11
DIRS = 16
OUT = os.path.join(HERE, '..', '..', 'art', 'icons', 'tracker_arrows.png')

CLEAR = (0, 0, 0, 0)
INK = (7, 3, 15, 255)
WHITE = (254, 255, 254, 255)
CYAN = (45, 226, 230, 255)
PINK = (255, 42, 109, 255)


def point_in_poly(px, py, poly):
    inside = False
    n = len(poly)
    for i in range(n):
        x1, y1 = poly[i]
        x2, y2 = poly[(i + 1) % n]
        if ((y1 > py) != (y2 > py)) and (px < (x2 - x1) * (py - y1) / (y2 - y1) + x1):
            inside = not inside
    return inside


def draw_arrow_cell(angle, fill):
    c = (CELL - 1) * 0.5  # 5.0
    cos_a, sin_a = math.cos(angle), math.sin(angle)

    # Chunky chevron polygon in local space (+X = forward)
    local_poly = [
        (4.1, 0.0),
        (-2.6, -3.5),
        (-1.1, 0.0),
        (-2.6, 3.5),
    ]
    poly = [(c + x * cos_a - y * sin_a, c + x * sin_a + y * cos_a) for x, y in local_poly]

    grid = [[CLEAR for _ in range(CELL)] for _ in range(CELL)]
    solid = set()
    for y in range(CELL):
        for x in range(CELL):
            # 2x2 sub-sample for clean, symmetric pixel-art rasterization
            hits = 0
            for sy in (-0.22, 0.22):
                for sx in (-0.22, 0.22):
                    if point_in_poly(x + sx, y + sy, poly):
                        hits += 1
            if hits >= 2:
                solid.add((x, y))

    # Ensure tip pixel is always crisp
    tip_x = max(1, min(CELL - 2, round(c + 3.2 * cos_a)))
    tip_y = max(1, min(CELL - 2, round(c + 3.2 * sin_a)))
    solid.add((tip_x, tip_y))

    # 1 px Ink outline (4-connected + diagonal corners around solid)
    for x, y in solid:
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                nx, ny = x + dx, y + dy
                if 0 <= nx < CELL and 0 <= ny < CELL and (nx, ny) not in solid:
                    grid[ny][nx] = INK

    for x, y in solid:
        grid[y][x] = fill

    # Crisp white glint right behind the tip
    glint_x = max(1, min(CELL - 2, round(c + 2.1 * cos_a)))
    glint_y = max(1, min(CELL - 2, round(c + 2.1 * sin_a)))
    if (glint_x, glint_y) in solid:
        grid[glint_y][glint_x] = WHITE

    return grid


def build():
    rows_out = [[CLEAR for _ in range(CELL * DIRS)] for _ in range(CELL * 2)]
    for row_idx, fill in enumerate((CYAN, PINK)):
        for d in range(DIRS):
            angle = d * (math.tau / DIRS)
            cell = draw_arrow_cell(angle, fill)
            for y in range(CELL):
                for x in range(CELL):
                    rows_out[row_idx * CELL + y][d * CELL + x] = cell[y][x]
    png(OUT, CELL * DIRS, CELL * 2, rows_out)
    print(f'wrote {OUT} ({CELL * DIRS}x{CELL * 2})')


if __name__ == '__main__':
    build()
