"""The blink skill's pixel-art effect strips in art/blink/ and art/blink.tres (effects/Blink.cs plays them):
    out    10 frames (44x44): departure implosion where the player vanishes into a cyan/white phase tear
    in     11 frames (44x44): arrival bloom where the player materializes at the landing spot
    trail   7 frames (24x24): small phase wisp left along the straight line between start and destination

    python3 tools/anim/blink.py

Drawn pixel by pixel at native game resolution (1 picture pixel = 1 game pixel), with dark ink outlines
around solid pixels, upper-left lighting, dithered fade edges, and a tight 3-colour palette (cyan, white,
deep indigo/ink).
"""
import math, os, random, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'blink')
TRES = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'blink.tres')

# Tight 3-colour synthwave phase palette (no green, no 6-colour clutter):
INK = (11, 6, 18)          # near-black outline
DEEP = (28, 72, 118)       # shadow side of cyan rift (lower right)
CYAN = (45, 226, 230)      # core phase energy (#2de2e6)
PALE = (176, 248, 250)     # lit cyan highlight
WHITE = (254, 255, 254)    # bright flash core (#fefffe)

SIZE = 44
TRAIL_SIZE = 24


class Canvas:
    def __init__(self, size):
        self.size = size
        self.px = [[(0, 0, 0, 0)] * size for _ in range(size)]

    def put(self, x, y, color, alpha=255):
        x, y = int(math.floor(x)), int(math.floor(y))
        if 0 <= x < self.size and 0 <= y < self.size and alpha > 0:
            self.px[y][x] = (*color, int(alpha))

    def get(self, x, y):
        return self.px[y][x] if 0 <= x < self.size and 0 <= y < self.size else (0, 0, 0, 0)

    def outline(self):
        """Near-black ink around solid pixels only (never around semi-transparent dithered haze)."""
        solid = [(x, y) for y in range(self.size) for x in range(self.size) if self.px[y][x][3] == 255]
        for x, y in solid:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if self.get(nx, ny)[3] == 0:
                    self.put(nx, ny, INK, 200)


def checker(x, y, phase=0):
    return (x + y + phase) % 2 == 0


def draw_ring(c, radius, thickness, bright=False, dither_inside=True):
    """A pixel-art ring lit from the upper left and shaded on the lower right."""
    mid = c.size / 2
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - mid, y + 0.5 - mid
            d = math.hypot(dx, dy)
            if radius - thickness <= d < radius:
                light = -(dx + dy) / max(d, 0.001) / math.sqrt(2)
                if bright:
                    col = WHITE if light > -0.2 else PALE
                else:
                    col = PALE if light > 0.35 else (CYAN if light > -0.4 else DEEP)
                c.put(x, y, col)
            elif dither_inside and radius - thickness - 2.4 <= d < radius - thickness and checker(x, y):
                c.put(x, y, CYAN, 140)


def draw_tear(c, rx, ry, core_white=True):
    """An elliptical phase tear (vertical or stretched along +x) with upper-left lighting."""
    mid = c.size / 2
    if rx < 0.8 or ry < 0.8:
        return
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - mid, y + 0.5 - mid
            v = math.hypot(dx / rx, dy / ry)
            if v <= 1.0:
                light = -(dx + dy) / max(math.hypot(dx, dy), 0.001) / math.sqrt(2)
                if core_white and v < 0.52:
                    col = WHITE
                elif v < 0.78:
                    col = PALE if light > 0.1 else CYAN
                else:
                    col = CYAN if light > -0.35 else DEEP
                c.put(x, y, col)
            elif v <= 1.28 and checker(x, y):
                c.put(x, y, CYAN, 120)


def scatter_specks(c, progress, count, seed, spread, drift_x=0.0):
    """Stepped pixel specks drifting outward and thinning into dust."""
    rng = random.Random(seed)
    mid = c.size / 2
    for i in range(count):
        ang = rng.random() * math.tau
        speed = 0.45 + 0.75 * rng.random()
        dist = (3.0 + progress * spread) * speed
        x = mid + math.cos(ang) * dist + drift_x * progress
        y = mid + math.sin(ang) * dist
        if progress > 0.72 and i % 2 == 0:
            continue
        col = WHITE if i % 4 == 0 and progress < 0.5 else (PALE if i % 3 == 0 else CYAN)
        alpha = 255 if progress < 0.55 else 170
        c.put(x, y, col, alpha)
        if i % 3 == 0 and progress < 0.45:
            c.put(x + 1, y, DEEP, alpha)


def anim_out():
    """Departure (10 frames, 280 ms): bright flash compresses the player's spot into a tight rift and snaps away."""
    specs = (
        # (ms, rx, ry, ring_r, ring_t, bright_ring, speck_p)
        (22, 11.0, 12.0, 0.0, 0.0, False, 0.0),   # sudden white-cyan flash over silhouette
        (24, 13.5, 10.0, 14.5, 2.2, True, 0.0),   # snaps wide along blink direction (+x)
        (24, 14.0, 7.2,  16.5, 1.8, False, 0.1),  # stretches thin into horizontal tear
        (24, 11.0, 4.8,  13.0, 1.4, False, 0.2),  # compresses sharply inward
        (26, 7.5,  3.2,  0.0, 0.0, False, 0.35),  # tight glowing core
        (28, 4.5,  2.2,  0.0, 0.0, False, 0.5),
        (30, 2.4,  1.4,  0.0, 0.0, False, 0.65),
        (32, 0.0,  0.0,  0.0, 0.0, False, 0.78),  # only drifting cyan specks remain
        (36, 0.0,  0.0,  0.0, 0.0, False, 0.90),
        (38, 0.0,  0.0,  0.0, 0.0, False, 0.98),
    )
    frames, ms = [], []
    for dur, rx, ry, rr, rt, br, sp in specs:
        c = Canvas(SIZE)
        if rr > 0:
            draw_ring(c, rr, rt, bright=br, dither_inside=not br)
        if rx > 0:
            draw_tear(c, rx, ry, core_white=sp < 0.4)
        if sp > 0:
            scatter_specks(c, sp, 14, seed=11, spread=12.0, drift_x=5.0)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, SIZE


def anim_in():
    """Arrival (11 frames, 300 ms): pinprick rift blooms open, crisp snap ring expands as the player materializes."""
    specs = (
        (20, 3.0,  2.0,  0.0,  0.0, False, 0.0),
        (22, 7.5,  5.5,  8.5,  1.8, True,  0.0),
        (22, 12.0, 10.5, 13.0, 2.4, True,  0.05),  # bright arrival snap
        (24, 10.5, 10.5, 16.5, 2.2, False, 0.15),  # shock ring expanding outward
        (26, 6.0,  6.0,  18.8, 1.8, False, 0.28),
        (26, 0.0,  0.0,  20.2, 1.5, False, 0.42),
        (28, 0.0,  0.0,  21.0, 1.2, False, 0.56),
        (30, 0.0,  0.0,  0.0,  0.0, False, 0.68),
        (32, 0.0,  0.0,  0.0,  0.0, False, 0.80),
        (36, 0.0,  0.0,  0.0,  0.0, False, 0.90),
        (38, 0.0,  0.0,  0.0,  0.0, False, 0.98),
    )
    frames, ms = [], []
    for dur, rx, ry, rr, rt, br, sp in specs:
        c = Canvas(SIZE)
        if rr > 0:
            draw_ring(c, rr, rt, bright=br, dither_inside=sp < 0.35)
        if rx > 0:
            draw_tear(c, rx, ry, core_white=sp < 0.2)
        if sp > 0:
            scatter_specks(c, sp, 16, seed=29, spread=15.0, drift_x=2.0)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, SIZE


def anim_trail():
    """Straight-line phase wisp (7 frames, 200 ms) spawned along the blink path."""
    specs = (
        (24, 6.5, 2.2, 0.0),
        (26, 7.5, 2.6, 0.15),
        (26, 5.5, 2.0, 0.32),
        (28, 3.2, 1.4, 0.50),
        (30, 0.0, 0.0, 0.68),
        (32, 0.0, 0.0, 0.84),
        (34, 0.0, 0.0, 0.96),
    )
    frames, ms = [], []
    for dur, rx, ry, sp in specs:
        c = Canvas(TRAIL_SIZE)
        if rx > 0:
            draw_tear(c, rx, ry, core_white=sp < 0.25)
        if sp > 0:
            scatter_specks(c, sp, 7, seed=41, spread=7.0, drift_x=3.0)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, TRAIL_SIZE


def uid_of(path):
    if not os.path.exists(path):
        return None
    text = open(path, encoding='utf-8').read()
    m = re.search(r'uid="(uid://\w+)"', text)
    return m and m.group(1)


def save():
    os.makedirs(OUT, exist_ok=True)
    anims = {'out': anim_out(), 'in': anim_in(), 'trail': anim_trail()}
    res, subs, entries = [], [], []
    for i, (key, (frames, ms, size)) in enumerate(anims.items()):
        strip_path = os.path.join(OUT, f'{key}.png')
        rows = [[px for f in frames for px in f[y]] for y in range(size)]
        png(strip_path, size * len(frames), size, rows)
        uid = uid_of(strip_path + '.import')
        uid_attr = f' uid="{uid}"' if uid else ''
        res.append(f'[ext_resource type="Texture2D"{uid_attr} path="res://art/blink/{key}.png" id="t{i}"]')
        fr = []
        for j, dur in enumerate(ms):
            sid = f'a{i}_{j}'
            subs.append(f'[sub_resource type="AtlasTexture" id="{sid}"]\natlas = ExtResource("t{i}")\nregion = Rect2({j * size}, 0, {size}, {size})\n')
            fr.append(f'{{\n"duration": {dur / 1000!r},\n"texture": SubResource("{sid}")\n}}')
        entries.append(f'{{\n"frames": [{", ".join(fr)}],\n"loop": false,\n"name": &"{key}",\n"speed": 1.0\n}}')

    tres_uid = uid_of(TRES)
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{tres_uid}"' if tres_uid else '')
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + ', '.join(entries) + ']\n'
    open(TRES, 'w', encoding='utf-8', newline='\n').write(text)
    print('blink:', {k: len(v[0]) for k, v in anims.items()}, 'total frames:', sum(len(v[0]) for v in anims.values()))


if __name__ == '__main__':
    save()
