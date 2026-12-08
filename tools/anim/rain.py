"""Draws the native pixel-art rain sprites into art/rain/:
  - streak_near.png, streak_far.png   two depth planes of diagonal raindrops (1:3 pixel slope)
  - splash_0..3.png                   4-frame ground impact splashes
  - ripple_0..4.png                   5-frame expanding elliptical puddle ripples
  - puddle_0..2.png                   3 organic wet puddles with subtle neon cyan/pink reflections

No green anywhere (green belongs exclusively to the crosshair). Run directly:
    python tools/anim/rain.py
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, 'art', 'rain')

CLEAR = (0, 0, 0, 0)
ICE = (234, 247, 255, 235)
CYAN_BRIGHT = (158, 224, 252, 210)
CYAN_MID = (114, 184, 224, 165)
SLATE_TAIL = (74, 124, 165, 95)
SLATE_FAINT = (62, 102, 140, 55)

PUDDLE_RIM = (8, 14, 26, 150)
PUDDLE_BODY = (14, 24, 42, 130)
PUDDLE_DEEP = (10, 18, 34, 155)
PUDDLE_SHEEN = (84, 132, 174, 80)
NEON_CYAN = (102, 226, 255, 72)
NEON_PINK = (255, 96, 176, 62)


def blank(w, h):
    return [[CLEAR] * w for _ in range(h)]


def plot(grid, x, y, color):
    if 0 <= y < len(grid) and 0 <= x < len(grid[0]):
        grid[y][x] = color


def draw_streak_near():
    """6x16 diagonal rain streak (top-right -> bottom-left, crisp 1:3 pixel step)."""
    w, h = 6, 16
    g = blank(w, h)
    # 15 vertical pixels stepping left 1 px every 3 rows: bright tip at bottom-left, fading tail up-right.
    colors = [
        SLATE_FAINT, SLATE_FAINT, SLATE_TAIL, SLATE_TAIL, SLATE_TAIL,
        CYAN_MID, CYAN_MID, CYAN_MID, CYAN_MID,
        CYAN_BRIGHT, CYAN_BRIGHT, CYAN_BRIGHT,
        ICE, ICE, ICE,
    ]
    for step, col in enumerate(colors):
        y = step + 1
        x = 5 - (step // 3)
        plot(g, x, y, col)
        # Subtle 1 px soft shoulder on the bright lower half so the streak reads cleanly on dark asphalt.
        if step >= 10:
            r, gr, b, a = col
            plot(g, x - 1, y, (r, gr, b, a // 3))
    png(os.path.join(OUT, 'streak_near.png'), w, h, g)


def draw_streak_far():
    """4x10 dimmer background rain streak for parallax depth."""
    w, h = 4, 10
    g = blank(w, h)
    colors = [
        (72, 112, 150, 40),
        (78, 122, 162, 65),
        (92, 142, 184, 90),
        (110, 166, 206, 115),
        (132, 190, 226, 135),
        (158, 212, 240, 155),
        (184, 228, 250, 170),
        (206, 238, 255, 185),
    ]
    for step, col in enumerate(colors):
        y = step + 1
        x = 3 - (step // 3)
        plot(g, x, y, col)
    png(os.path.join(OUT, 'streak_far.png'), w, h, g)


def draw_splashes():
    """4-frame 9x7 pixel-art pavement/asphalt impact splash."""
    w, h = 9, 7
    frames = [
        # Frame 0: crisp impact core + tiny flash
        [
            (4, 4, ICE), (3, 4, CYAN_BRIGHT), (5, 4, CYAN_BRIGHT),
            (4, 3, CYAN_BRIGHT), (4, 5, CYAN_MID),
        ],
        # Frame 1: little pixel crown jumping up & outward
        [
            (2, 2, ICE), (6, 2, ICE),
            (3, 3, CYAN_BRIGHT), (5, 3, CYAN_BRIGHT),
            (2, 4, CYAN_MID), (4, 4, CYAN_BRIGHT), (6, 4, CYAN_MID),
            (3, 5, SLATE_TAIL), (4, 5, CYAN_MID), (5, 5, SLATE_TAIL),
        ],
        # Frame 2: wider droplets arcing down
        [
            (1, 3, CYAN_BRIGHT), (7, 3, CYAN_BRIGHT),
            (2, 4, CYAN_MID), (6, 4, CYAN_MID),
            (3, 5, SLATE_TAIL), (5, 5, SLATE_TAIL),
        ],
        # Frame 3: faint settling mist specks
        [
            (1, 4, SLATE_TAIL), (7, 4, SLATE_TAIL),
            (3, 5, SLATE_FAINT), (5, 5, SLATE_FAINT),
        ],
    ]
    for idx, pixels in enumerate(frames):
        g = blank(w, h)
        for x, y, col in pixels:
            plot(g, x, y, col)
        png(os.path.join(OUT, f'splash_{idx}.png'), w, h, g)


def draw_ripples():
    """5-frame 15x11 expanding elliptical pixel-art puddle ripple."""
    w, h = 15, 11
    cx, cy = w // 2, h // 2
    specs = [
        (1.6, 1.1, ICE),
        (2.8, 1.8, CYAN_BRIGHT),
        (4.1, 2.6, CYAN_MID),
        (5.4, 3.4, SLATE_TAIL),
        (6.4, 4.1, SLATE_FAINT),
    ]
    for idx, (rx, ry, col) in enumerate(specs):
        g = blank(w, h)
        for y in range(h):
            for x in range(w):
                dx = (x - cx) / rx
                dy = (y - cy) / ry
                dist = math.hypot(dx, dy)
                if 0.78 <= dist <= 1.18:
                    plot(g, x, y, col)
        # Tiny bright center dot on frame 0
        if idx == 0:
            plot(g, cx, cy, ICE)
        png(os.path.join(OUT, f'ripple_{idx}.png'), w, h, g)


def draw_puddle(filename, w, h, lobes, neon_color):
    """Organic pixel-art puddle made from overlapping soft ellipses, with a dark wet rim and subtle neon sheen."""
    g = blank(w, h)
    mask = [[False] * w for _ in range(h)]
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            for lx, ly, rx, ry in lobes:
                if ((x - lx) / rx) ** 2 + ((y - ly) / ry) ** 2 <= 1.0:
                    mask[y][x] = True
                    break

    for y in range(h):
        for x in range(w):
            if not mask[y][x]:
                continue
            # Rim if any 4-neighbour is outside the puddle
            is_rim = any(
                not (0 <= x + ox < w and 0 <= y + oy < h and mask[y + oy][x + ox])
                for ox, oy in ((-1, 0), (1, 0), (0, -1), (0, 1))
            )
            if is_rim:
                g[y][x] = PUDDLE_RIM
            else:
                # Deeper interior vs subtle horizontal reflection bands
                g[y][x] = PUDDLE_DEEP if (y % 3 == 0) else PUDDLE_BODY

    # Horizontal wet sheen + faint neon reflection streaks inside the puddle interior
    for y in range(2, h - 2):
        for x in range(3, w - 3):
            if not mask[y][x] or g[y][x] == PUDDLE_RIM:
                continue
            if y == h // 2 - 2 and (x % 5 in (1, 2)):
                g[y][x] = PUDDLE_SHEEN
            elif y == h // 2 + 1 and (w // 3 <= x <= (2 * w) // 3) and (x % 3 != 0):
                g[y][x] = neon_color
            elif y == h // 2 + 2 and (w // 2 - 3 <= x <= w // 2 + 3) and (x % 2 == 0):
                g[y][x] = PUDDLE_SHEEN

    png(os.path.join(OUT, filename), w, h, g)


def main():
    os.makedirs(OUT, exist_ok=True)
    draw_streak_near()
    draw_streak_far()
    draw_splashes()
    draw_ripples()
    draw_puddle('puddle_0.png', 28, 16, [(11, 8, 9.5, 5.5), (18, 9, 8.0, 4.8), (14, 6, 7.0, 4.0)], NEON_CYAN)
    draw_puddle('puddle_1.png', 22, 14, [(9, 7, 7.5, 4.8), (14, 8, 6.2, 4.0)], NEON_PINK)
    draw_puddle('puddle_2.png', 34, 18, [(12, 9, 10.5, 6.0), (22, 10, 9.5, 5.2), (17, 7, 8.5, 4.6)], NEON_CYAN)
    print(f'wrote rain sprites to {OUT}')


if __name__ == '__main__':
    main()
