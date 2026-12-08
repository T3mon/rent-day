"""Rain on a floor's outdoor ground, as pixel-art pictures in art/rain/ (effects/Rain.cs places and plays them):
    streak_near, streak_far  a falling drop: a short slanted line, bright at the bottom, fading up its tail.
                             Near drops are longer and brighter; far ones short and dim, so the rain has depth
    splash                   a drop hitting the ground: a dot, a crown of droplets, a ring that widens and breaks
                             into two dots (strip of frames)
    ripple                   a drop hitting a puddle: a ring that grows and fades (strip of frames)
    puddle_1..4              dark water lying on the street, lit on its upper-left rim

    python3 tools/anim/rain.py

Seen from straight above, rain comes toward the camera, so the streaks are kept short and the splashes on the
ground do most of the work. One picture pixel = one game pixel. Cool pale blues only (no green: green is the
crosshair's colour).
"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'rain')

LIGHT = (214, 230, 242)   # a drop's bright head, the splash's first flash
MID = (146, 174, 200)     # most of a drop and the splash ring
DIM = (92, 114, 140)      # tails, a fading ring, far drops
WATER = (46, 50, 74)      # puddle water: a little lighter and bluer than asphalt, as it holds the sky
DEEP = (38, 41, 62)       # its middle
RIM = (84, 96, 126)       # the puddle's wet, light-catching edge
SHEEN = (160, 182, 208)   # light caught on the upper-left of the water
CLEAR = (0, 0, 0, 0)
WIND = 0.35               # sideways pixels per pixel of fall: must match Rain.Wind


def blank(w, h):
    return [[CLEAR] * w for _ in range(h)]


def put(rows, x, y, c, a=255):
    if 0 <= y < len(rows) and 0 <= x < len(rows[0]):
        rows[y][x] = c + (a,)


def strip(frames, w, h):
    return [[px for f in frames for px in f[y]] for y in range(h)]


def streak(length, colours):
    """A slanted line falling down-right; the bottom pixel is the drop's head (Rain.cs puts it on the drop)."""
    w = int(round((length - 1) * WIND)) + 1
    rows = blank(w, length)
    for i in range(length):  # i = 0 at the top of the tail
        x = int(round(i * WIND))
        put(rows, x, i, colours[min(i * len(colours) // length, len(colours) - 1)])
    return rows, w, length


def ring(rows, cx, cy, r, c):
    """A 1 px circle (the view is straight down, so rings are round, not squashed)."""
    pts = set()
    for k in range(64):
        a = k / 64 * math.tau
        pts.add((cx + round(math.cos(a) * r), cy + round(math.sin(a) * r)))
    for x, y in pts:
        put(rows, x, y, c)


SPLASH = 13  # splash frame size, centre (6, 6)
VARIANTS = 4  # splash rows: each throws its droplets its own way, so a street of splashes doesn't repeat


def splash_frames(seed):
    """A dot, droplets thrown out at a few random angles, a ring that widens and breaks up, a few specks."""
    rnd = random.Random(seed)
    c = SPLASH // 2
    angles = [rnd.uniform(0, math.tau) for _ in range(rnd.randint(3, 4))]

    def throw(f, r, col):
        for a in angles:
            put(f, c + round(math.cos(a) * r), c + round(math.sin(a) * r), col)

    def broken_ring(f, r, col, keep):
        pts = {(c + round(math.cos(k / 48 * math.tau) * r), c + round(math.sin(k / 48 * math.tau) * r)) for k in range(48)}
        for x, y in sorted(pts):
            if rnd.random() < keep:
                put(f, x, y, col)

    frames = []
    f = blank(SPLASH, SPLASH)            # 1: the hit
    put(f, c, c, LIGHT); put(f, c + rnd.choice((-1, 1)), c, MID)
    frames.append(f)
    f = blank(SPLASH, SPLASH)            # 2: droplets jump out
    put(f, c, c, MID); throw(f, 2, LIGHT)
    frames.append(f)
    f = blank(SPLASH, SPLASH)            # 3: a ring opens, the droplets fly on
    broken_ring(f, 2, MID, 0.9); throw(f, 4, LIGHT)
    frames.append(f)
    f = blank(SPLASH, SPLASH)            # 4: the ring widens, dims and breaks up; droplets land
    broken_ring(f, 3, DIM, 0.6); throw(f, 5, MID)
    frames.append(f)
    f = blank(SPLASH, SPLASH)            # 5: specks where the droplets landed
    throw(f, 5, DIM)
    frames.append(f)
    return frames


RIPPLE = 13  # ripple frame size, centre (6, 6)


def ripple_frames():
    c = RIPPLE // 2
    frames = []
    for r, col in ((1, LIGHT), (2, MID), (3, MID), (4, DIM), (5, DIM)):
        f = blank(RIPPLE, RIPPLE)
        ring(f, c, c, r, col)
        if r == 1:
            put(f, c, c, LIGHT)
        if r >= 3:                       # an inner ring follows the first
            ring(f, c, c, r - 2, DIM)
        frames.append(f)
    return frames


def puddle(w, h, seed):
    """An irregular blob of water: a few overlapping ellipses, deep in the middle, a rim, sheen upper left."""
    rnd = random.Random(seed)
    blobs = []
    for i in range(4):  # lumps spread along the puddle, so its edge wanders instead of being one oval
        bw, bh = rnd.uniform(w * 0.18, w * 0.3), rnd.uniform(h * 0.28, h * 0.48)
        cx = bw + 1 + (w - 2 * bw - 2) * (i + rnd.uniform(-0.3, 0.3)) / 3
        blobs.append((min(max(cx, bw + 1), w - bw - 1), rnd.uniform(bh + 1, h - bh - 1), bw, bh))

    def depth(x, y):
        return max(1 - ((x + 0.5 - cx) / rx) ** 2 - ((y + 0.5 - cy) / ry) ** 2 for cx, cy, rx, ry in blobs)

    rows = blank(w, h)
    inside = {(x, y) for y in range(h) for x in range(w) if depth(x, y) > 0}
    for x, y in inside:
        edge = any((x + dx, y + dy) not in inside for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))
        d = depth(x, y)
        put(rows, x, y, RIM if edge else DEEP if d > 0.55 else WATER)
    # light from the upper left: a thin sheen on the water just inside the upper-left rim
    rim_ul = [(x, y) for x, y in inside if (x - 1, y) not in inside or (x, y - 1) not in inside]
    rim_ul = [p for p in rim_ul if p[0] < w * 0.45 and p[1] < h * 0.6]
    for x, y in sorted(rim_ul, key=lambda p: p[0] + 2 * p[1])[:max(2, w // 6)]:
        if (x + 1, y + 1) in inside:
            put(rows, x + 1, y + 1, SHEEN)
    return rows


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, length, colours in (('streak_near', 10, [DIM, MID, LIGHT, LIGHT]), ('streak_far', 6, [DIM, DIM, MID])):
        rows, w, h = streak(length, colours)
        png(os.path.join(OUT, name + '.png'), w, h, rows)
    s = [splash_frames(v) for v in range(VARIANTS)]
    png(os.path.join(OUT, 'splash.png'), SPLASH * len(s[0]), SPLASH * VARIANTS,
        [row for v in s for row in strip(v, SPLASH, SPLASH)])
    r = ripple_frames()
    png(os.path.join(OUT, 'ripple.png'), RIPPLE * len(r), RIPPLE, strip(r, RIPPLE, RIPPLE))
    for i, (w, h) in enumerate(((22, 11), (30, 14), (16, 9), (40, 17)), 1):
        png(os.path.join(OUT, f'puddle_{i}.png'), w, h, puddle(w, h, i))
    print('art/rain: 2 streaks,', VARIANTS, 'splashes of', len(s[0]), 'frames,', len(r), 'ripple frames, 4 puddles')


if __name__ == '__main__':
    main()
