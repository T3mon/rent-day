"""Rain on a floor's outdoor ground, as pixel-art pictures in art/rain/ (effects/Rain.cs places and plays them):
    streak_near, streak_far  a falling drop: a short slanted line, bright at the bottom, fading up its tail.
                             Near drops are longer and brighter; far ones short and dim, so the rain has depth.
                             One picture per slant in SLANTS (side by side), as gusts lean the rain more or less
    splash                   a drop hitting the ground: a dot, a crown of droplets, a ring that widens and breaks
                             into specks (4 variants, one per row, 5 frames each)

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
CLEAR = (0, 0, 0, 0)
SLANTS = (0.2, 0.35, 0.5) # sideways pixels per pixel of fall, calm to gusty: must match Rain.Slants


def blank(w, h):
    return [[CLEAR] * w for _ in range(h)]


def put(rows, x, y, c, a=255):
    if 0 <= y < len(rows) and 0 <= x < len(rows[0]):
        rows[y][x] = c + (a,)


def strip(frames, w, h):
    return [[px for f in frames for px in f[y]] for y in range(h)]


def streak(length, colours, slant, w):
    """A slanted line falling down-right in a w-wide picture; its bottom-right pixel is the drop's head
    (Rain.cs puts that on the drop)."""
    rows = blank(w, length)
    for i in range(length):  # i = 0 at the top of the tail
        x = w - 1 - int(round((length - 1 - i) * slant))
        put(rows, x, i, colours[min(i * len(colours) // length, len(colours) - 1)])
    return rows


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


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, length, colours in (('streak_near', 10, [DIM, MID, LIGHT, LIGHT]), ('streak_far', 6, [DIM, DIM, MID])):
        w = int(round((length - 1) * max(SLANTS))) + 1  # every slant in a cell this wide, head bottom-right
        png(os.path.join(OUT, name + '.png'), w * len(SLANTS), length,
            strip([streak(length, colours, slant, w) for slant in SLANTS], w, length))
    s = [splash_frames(v) for v in range(VARIANTS)]
    png(os.path.join(OUT, 'splash.png'), SPLASH * len(s[0]), SPLASH * VARIANTS,
        [row for v in s for row in strip(v, SPLASH, SPLASH)])
    print('art/rain: 2 streaks at', len(SLANTS), 'slants,', VARIANTS, 'splashes of', len(s[0]), 'frames')


if __name__ == '__main__':
    main()
