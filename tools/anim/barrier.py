"""The barrier skill's bubble around the player, as pixel-art strips in art/barrier/ (Barrier.cs plays them):
    raise  the bubble pops up from the player's chest and overshoots a little
    hold   the loop while it's up: a glint runs round the shell, sparks twinkle in it
    warn   the loop for its last moments: the shell cracks and flickers dim
    fade   ran out: the shell crumbles into specks
    pop    a hit broke it: a white flash, then shards fly out and fade

    python3 tools/anim/barrier.py

Drawn pixel by pixel at the game's own size (one picture pixel = one game pixel), so it sits in the world like
the characters do, with the same near-black outline. Many short frames keep the motion smooth.
"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png
from build import _uid

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'barrier')

# Espresso, gold and white: gold for the shell, white for light, espresso for its outline and shadow,
# and the warning dims it toward espresso instead of bringing in a new colour.
INK = (54, 48, 49)         # espresso #363031: the outline
GOLD = (222, 184, 65)      # #DEB841: the shell
DEEP = (150, 118, 52)      # gold sunk toward espresso: the shell's shadow side
WHITE = (254, 255, 254)    # #FEFFFE: glints and the flash
PALE = (240, 222, 160)     # between white and gold
ORANGE = (110, 92, 60)     # the warning: the shell flickers dim, toward espresso
AMBER = (222, 184, 65)     # sparks on the pop: gold

R = 15        # the shell's radius: a little wider than the player's shoulders
SIZE = 40     # frame size for the bubble
BIG = 80      # frame size for the pop (shards fly out past the bubble)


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

    def outline(self, outward=True):
        """Ink round the solid pixels (the characters' look), half see-through. Only on the side away from the
        middle when `outward`, so the bubble's inside stays clear; the see-through haze gets none, or the ink
        between its dots would turn it muddy."""
        solid = [(x, y) for y in range(self.size) for x in range(self.size) if self.px[y][x][3] == 255]
        mid = self.size / 2
        for x, y in solid:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if self.get(nx, ny)[3]:
                    continue
                if outward and math.hypot(nx + 0.5 - mid, ny + 0.5 - mid) < math.hypot(x + 0.5 - mid, y + 0.5 - mid):
                    continue
                self.put(nx, ny, INK, 170)

    def rows(self):
        return self.px


def angle_of(x, y):
    return math.atan2(y, x) % math.tau


def near_angle(a, b):
    return abs((a - b + math.pi) % math.tau - math.pi)


def checker(x, y, phase=0):
    return (x + y + phase) % 2 == 0


def shell(c, radius, t, glint=True, warn=0.0, crack=0.0, rng=None, fill=True):
    """One bubble: a gold ring (darker on the lower right, lit on the upper left), a dithered rim inside it, a
    glint running round at loop position t (0..1). warn 0..1 dims it in flickers; crack 0..1 opens gaps."""
    mid = c.size / 2
    glint_at = math.tau * t - math.pi / 2
    second_at = glint_at + math.pi
    gaps = []
    if crack > 0:
        r = random.Random(7)
        gaps = [(r.random() * math.tau, 0.08 + 0.5 * crack * r.random()) for _ in range(6)]
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - mid, y + 0.5 - mid
            d = math.hypot(dx, dy)
            a = angle_of(dx, dy)
            if any(near_angle(a, g) < w / 2 for g, w in gaps):
                continue
            light = -(dx + dy) / max(d, 0.001) / math.sqrt(2)  # +1 upper left, -1 lower right
            ring_color = ORANGE if warn and (math.sin(warn * 40 + a * 3) > 0.2) else (GOLD if light > -0.45 else DEEP)
            if radius - 1.6 <= d < radius:
                color = ring_color
                if glint and near_angle(a, glint_at) < 0.22:
                    color = WHITE
                elif glint and (near_angle(a, glint_at) < 0.45 or near_angle(a, second_at) < 0.18):
                    color = PALE
                c.put(x, y, color)
            elif fill and radius - 4.0 <= d < radius - 1.6 and checker(x, y):
                # the rim's inside: a dithered haze, thinner further in, so the player stays easy to see
                depth = (radius - 1.6 - d) / 2.4
                if depth < 0.5 or checker(x // 2, y // 2):
                    c.put(x, y, ORANGE if ring_color == ORANGE else GOLD, 150 if depth < 0.5 else 90)


def sparks(c, t, count=3, seed=1, color=WHITE):
    """A few single pixels on the shell that twinkle on and off through the loop."""
    r = random.Random(seed)
    mid = c.size / 2
    for i in range(count):
        a = r.random() * math.tau
        phase = (t + i / count) % 1.0
        if phase < 0.25:
            d = R - 2.5 - r.random() * 2
            x, y = mid + math.cos(a) * d, mid + math.sin(a) * d
            c.put(x, y, color)
            if phase < 0.12:  # brightest: a small plus
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    c.put(x + dx, y + dy, PALE, 200)


def raise_frames():
    """The bubble pops up from his chest: a bright ring grows past full size, settles back, and a flash of
    haze fills it for a moment."""
    out = []
    steps = [(4, 0.0), (7, 0.0), (10, 0.0), (13, 0.0), (16, 0.6), (17, 1.0), (16, 0.7), (15, 0.4), (15, 0.15)]
    for i, (radius, flash) in enumerate(steps):
        c = Canvas(SIZE)
        mid = SIZE / 2
        for y in range(SIZE):
            for x in range(SIZE):
                d = math.hypot(x + 0.5 - mid, y + 0.5 - mid)
                if radius - 2.2 <= d < radius:
                    c.put(x, y, WHITE if i < 4 else PALE)
                elif flash and d < radius - 2.2 and checker(x, y, i) and d > (1 - flash) * radius:
                    c.put(x, y, WHITE if flash > 0.65 else GOLD, 230 if flash > 0.65 else 170)
        if i >= 6:
            shell(c, radius, 0.0, glint=False)
        c.outline()
        out.append((c, 28))
    return out


def hold_frames(n=16):
    out = []
    for i in range(n):
        t = i / n
        c = Canvas(SIZE)
        shell(c, R, t)
        sparks(c, t)
        c.outline()
        out.append((c, 50))
    return out


def warn_frames(n=8):
    """Its last moments: gaps open in the shell and it flickers dim every other frame."""
    out = []
    for i in range(n):
        t = i / n
        c = Canvas(SIZE)
        shell(c, R if i % 2 else R - 1, t, warn=(i % 2) * 0.5 + 0.05, crack=0.35 + 0.25 * (i % 4) / 3)
        sparks(c, t, count=2, seed=3, color=ORANGE)
        c.outline()
        out.append((c, 45))
    return out


def fade_frames():
    """Ran out: the shell breaks up into specks that drift out a little and wink out."""
    out = []
    r = random.Random(11)
    specks = [(r.random() * math.tau, R - 1 - r.random() * 2, 0.5 + r.random()) for _ in range(46)]
    for i in range(8):
        k = i / 7
        c = Canvas(SIZE)
        if i < 2:
            shell(c, R, 0.0, glint=False, crack=0.6 + 0.3 * i, fill=False)
        mid = SIZE / 2
        for j, (a, d, speed) in enumerate(specks):
            if (j * 37 % 100) / 100 < k:  # each speck goes out at its own moment
                continue
            dist = d + speed * 4 * k
            c.put(mid + math.cos(a) * dist, mid + math.sin(a) * dist, PALE if j % 3 else WHITE)
        c.outline(outward=False)
        out.append((c, 40))
    return out


def pop_frames():
    """A hit broke it: a white flash fills it, then a ring of shards flies out, slows, tumbles and fades
    (each shard thins out in a dither before it's gone), with a faint shock ring running ahead."""
    out = []
    mid = BIG / 2
    r = random.Random(5)
    shards = []
    for i in range(14):
        a = i / 14 * math.tau + r.uniform(-0.15, 0.15)
        shards.append((a, r.uniform(24, 36), r.uniform(-1.5, 1.5), r.choice((3, 4, 4, 5))))
    frames = [(0, 30), (1, 30), (2, 30), (3, 35), (4, 35), (5, 40), (6, 40), (7, 45), (8, 45), (9, 50), (10, 55), (11, 60)]
    for i, ms in frames:
        k = i / 11
        ease = 1 - (1 - k) ** 3
        c = Canvas(BIG)
        if i == 0:  # the flash: the whole bubble goes white
            for y in range(BIG):
                for x in range(BIG):
                    d = math.hypot(x + 0.5 - mid, y + 0.5 - mid)
                    if d < R + 1 and (d > R - 2 or checker(x, y)):
                        c.put(x, y, WHITE)
        else:
            # the shock ring: thin, dithered, running out ahead of the shards
            ring = R + 24 * ease
            if i < 7:
                for y in range(BIG):
                    for x in range(BIG):
                        d = math.hypot(x + 0.5 - mid, y + 0.5 - mid)
                        if ring - 2 <= d < ring and (i < 3 or checker(x, y, i)):
                            c.put(x, y, WHITE if i < 3 else GOLD, 255 if i < 3 else 230 - 25 * i)
            # the shards: short bits of the shell, turning as they fly
            for j, (a, reach, turn, length) in enumerate(shards):
                if k > 0.55 and (j + i) % 3 == 0 and k > 0.55 + (j % 4) * 0.1:
                    continue  # winking out one by one
                dist = R + (reach - R) * ease
                cx, cy = mid + math.cos(a) * dist, mid + math.sin(a) * dist
                along = a + math.pi / 2 + turn * k * 3
                for s in range(length):
                    off = s - (length - 1) / 2
                    px, py = cx + math.cos(along) * off, cy + math.sin(along) * off
                    if k > 0.7 and checker(int(px), int(py), i):
                        continue  # thinning out
                    color = WHITE if (i < 3 or s == 0) else GOLD
                    c.put(px, py, color)
                    if k < 0.6:  # thick while it's fresh: a second row on the outside, in the shadow colour
                        c.put(px + math.cos(a), py + math.sin(a), DEEP if i >= 3 else PALE)
            # a few sparks shooting further, early on
            if i < 6:
                for j in range(8):
                    a = j / 8 * math.tau + 0.2
                    dist = R + 30 * ease * (1.1 + 0.1 * (j % 3))
                    c.put(mid + math.cos(a) * dist, mid + math.sin(a) * dist, WHITE if j % 2 else AMBER)
        c.outline(outward=False)
        out.append((c, ms))
    return out


ANIMATIONS = {'raise': raise_frames, 'hold': hold_frames, 'warn': warn_frames, 'fade': fade_frames, 'pop': pop_frames}


def save(name, frames):
    size = frames[0][0].size
    rows = [[px for c, _ in frames for px in c.rows()[y]] for y in range(size)]
    png(os.path.join(OUT, name + '.png'), size * len(frames), size, rows)
    return [ms for _, ms in frames]


LOOPS = {'hold', 'warn'}


def write_frames(timings):
    """art/barrier.tres: one animation per strip, frame times in seconds, written the way build.py writes the
    characters'."""
    res, subs, entries = [], [], []
    for i, (name, (ms, size)) in enumerate(timings.items()):
        uid = _uid(os.path.join(OUT, name + '.png.import'))  # shortcut: a new strip has none until Godot imports it, so run this again after
        res.append(f'[ext_resource type="Texture2D"{f" uid=\"{uid}\"" if uid else ""} path="res://art/barrier/{name}.png" id="t{i}"]')
        fr = []
        for j, m in enumerate(ms):
            sid = f'a{i}_{j}'
            subs.append(f'[sub_resource type="AtlasTexture" id="{sid}"]\natlas = ExtResource("t{i}")\nregion = Rect2({j * size}, 0, {size}, {size})\n')
            fr.append(f'{{\n"duration": {m / 1000!r},\n"texture": SubResource("{sid}")\n}}')
        entries.append(f'{{\n"frames": [{", ".join(fr)}],\n"loop": {int(name in LOOPS)},\n"name": &"{name}",\n"speed": 1.0\n}}')
    path = os.path.join(OUT, '..', 'barrier.tres')
    old = open(path, encoding='utf-8').readline() if os.path.exists(path) else ''
    uid = old.split('uid="')[1].split('"')[0] if 'uid="' in old else None
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{uid}"' if uid else '')
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + ', '.join(entries) + ']\n'
    open(path, 'w', encoding='utf-8', newline='\n').write(text)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    timings = {}
    for name, make in ANIMATIONS.items():
        frames = make()
        timings[name] = (save(name, frames), frames[0][0].size)
        print(name, len(frames), 'frames', sum(timings[name][0]), 'ms')
    write_frames(timings)
