"""The decoy skill's native pixel-art effect strips in art/decoy/ and art/decoy.tres (effects/DecoyEffect.cs):
    spawn     9 frames (44x44): crisp cyan/pink holographic projection bloom when the clone steps out
    shatter  12 frames (64x64): chromatic shock rings, VHS glitch bars, and pixel shards when an enemy shoots it
    fade      8 frames (40x40): scanline dissolution and rising sparks when the decoy expires naturally
    daze      6 frames (24x24, looping): tiny orbiting cyan/pink glitch sparks over a disoriented enemy's head

    python3 tools/anim/decoy.py

Native game resolution (1 picture pixel = 1 game pixel), dark ink outlines around solid pixels,
dithered fade edges, and Rent Day's tight VCR palette (cyan, hot pink, ice white, deep ink — zero green).
"""
import math, os, random, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'decoy')
TRES = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art', 'decoy.tres')

INK = (11, 6, 18)          # near-black outline
DEEP = (38, 42, 108)       # deep synth indigo shadow
CYAN = (45, 226, 230)      # electric cyan (#2de2e6)
PALE = (182, 248, 252)     # pale ice highlight
PINK = (255, 42, 109)      # hot neon pink (#ff2a6d)
PINK_PALE = (255, 168, 206)
WHITE = (254, 255, 254)    # flash core (#fefffe)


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

    def rect(self, x, y, w, h, color, alpha=255):
        for py in range(int(y), int(y + h)):
            for px in range(int(x), int(x + w)):
                self.put(px, py, color, alpha)

    def outline(self):
        """Dark ink around opaque pixels so effects read sharply against both dark asphalt and bright marble."""
        solid = [(x, y) for y in range(self.size) for x in range(self.size) if self.px[y][x][3] == 255]
        for x, y in solid:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if self.get(nx, ny)[3] == 0:
                    self.put(nx, ny, INK, 200)


def checker(x, y, phase=0):
    return (x + y + phase) % 2 == 0


def draw_ring(c, cx, cy, radius, thickness, primary, highlight, shadow, dither=True):
    if radius <= 0.5 or thickness <= 0.2:
        return
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(dx, dy)
            if radius - thickness <= d < radius:
                light = -(dx + dy) / max(d, 0.001) / math.sqrt(2)
                col = highlight if light > 0.3 else (primary if light > -0.4 else shadow)
                c.put(x, y, col)
            elif dither and radius - thickness - 2.0 <= d < radius - thickness and checker(x, y):
                c.put(x, y, primary, 130)


def draw_disc(c, cx, cy, radius, core, rim):
    if radius <= 0.5:
        return
    for y in range(c.size):
        for x in range(c.size):
            d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
            if d < radius * 0.58:
                c.put(x, y, core)
            elif d < radius:
                c.put(x, y, rim)


def draw_glitch_bars(c, progress, seed, count, max_spread, max_len):
    """Crisp 1-2 px tall horizontal VHS static bars tearing outward left and right."""
    rng = random.Random(seed)
    mid = c.size / 2
    for i in range(count):
        if progress > 0.8 and i % 2 == 0:
            continue
        side = -1 if i % 2 == 0 else 1
        y = mid + (rng.random() * 2 - 1) * (max_spread * 0.65)
        dist = (3.0 + progress * max_spread) * (0.45 + 0.65 * rng.random())
        length = max(2, int(max_len * (1.0 - progress * 0.65) * (0.6 + 0.5 * rng.random())))
        h = 2 if (i % 4 == 0 and progress < 0.45) else 1
        x = mid + side * dist - (length if side < 0 else 0)
        col = WHITE if (progress < 0.28 and i % 3 == 0) else (CYAN if side < 0 else PINK)
        alpha = 255 if progress < 0.6 else 165
        c.rect(x, y, length, h, col, alpha)


def draw_shards(c, progress, seed, count, spread):
    """Scattered cyan/pink/white holographic pixel shards flying outward."""
    rng = random.Random(seed)
    mid = c.size / 2
    for i in range(count):
        if progress > 0.78 and i % 2 == 0:
            continue
        ang = rng.random() * math.tau
        speed = 0.45 + 0.8 * rng.random()
        dist = (4.0 + progress * spread) * speed
        x = mid + math.cos(ang) * dist
        y = mid + math.sin(ang) * dist
        col = WHITE if (i % 5 == 0 and progress < 0.45) else (CYAN if i % 2 == 0 else PINK)
        alpha = 255 if progress < 0.55 else 170
        c.put(x, y, col, alpha)
        if progress < 0.45 and i % 3 == 0:
            c.put(x + 1, y, DEEP, alpha)


def anim_spawn():
    """9 frames (44x44): bright chromatic projection burst as the clone steps forward."""
    size = 44
    mid = size / 2
    specs = (
        # (ms, core_r, cyan_r, pink_r, thick, bar_p, shard_p)
        (22, 8.0,  9.0,  0.0,  2.2, 0.05, 0.0),
        (24, 6.0, 12.5, 10.5,  2.0, 0.16, 0.08),
        (26, 3.0, 15.5, 13.5,  1.8, 0.28, 0.20),
        (28, 0.0, 17.8, 16.0,  1.5, 0.42, 0.34),
        (30, 0.0, 19.2, 17.8,  1.2, 0.56, 0.50),
        (32, 0.0, 20.0,  0.0,  1.0, 0.70, 0.65),
        (34, 0.0,  0.0,  0.0,  0.0, 0.82, 0.78),
        (36, 0.0,  0.0,  0.0,  0.0, 0.92, 0.88),
        (38, 0.0,  0.0,  0.0,  0.0, 0.99, 0.96),
    )
    frames, ms = [], []
    for dur, core_r, cr, pr, th, bp, sp in specs:
        c = Canvas(size)
        if pr > 0:
            draw_ring(c, mid + 1.5, mid, pr, th, PINK, PINK_PALE, DEEP, dither=False)
        if cr > 0:
            draw_ring(c, mid - 1.0, mid, cr, th, CYAN, PALE, DEEP, dither=core_r == 0)
        if core_r > 0:
            draw_disc(c, mid, mid, core_r, WHITE, PALE)
        draw_glitch_bars(c, bp, seed=101, count=7, max_spread=14.0, max_len=9)
        if sp > 0:
            draw_shards(c, sp, seed=107, count=12, spread=14.0)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, size, False


def anim_shatter():
    """12 frames (64x64): dramatic holo-disruption burst when an enemy shoots or hits the decoy."""
    size = 64
    mid = size / 2
    specs = (
        # (ms, core_r, cyan_r, pink_r, thick, bar_p, shard_p)
        (22, 13.0, 14.0,  0.0,  3.0, 0.04, 0.0),   # sudden white-hot glitch flash
        (24, 10.5, 19.5, 16.5,  2.8, 0.12, 0.06),  # dual chromatic shock rings snap out
        (24,  6.5, 24.0, 21.0,  2.4, 0.22, 0.15),
        (26,  3.0, 27.5, 24.5,  2.0, 0.34, 0.26),
        (28,  0.0, 29.5, 27.0,  1.6, 0.46, 0.38),
        (30,  0.0, 30.5, 28.8,  1.2, 0.56, 0.50),
        (32,  0.0,  0.0, 29.8,  1.0, 0.66, 0.60),
        (34,  0.0,  0.0,  0.0,  0.0, 0.75, 0.70),
        (36,  0.0,  0.0,  0.0,  0.0, 0.82, 0.78),
        (38,  0.0,  0.0,  0.0,  0.0, 0.89, 0.86),
        (40,  0.0,  0.0,  0.0,  0.0, 0.94, 0.92),
        (42,  0.0,  0.0,  0.0,  0.0, 0.99, 0.98),
    )
    frames, ms = [], []
    for dur, core_r, cr, pr, th, bp, sp in specs:
        c = Canvas(size)
        if pr > 0:
            draw_ring(c, mid + 2.0, mid, pr, th, PINK, PINK_PALE, DEEP, dither=False)
        if cr > 0:
            draw_ring(c, mid - 2.0, mid, cr, th, CYAN, PALE, DEEP, dither=core_r == 0)
        if core_r > 0:
            draw_disc(c, mid, mid, core_r, WHITE, PALE)
        draw_glitch_bars(c, bp, seed=211, count=12, max_spread=24.0, max_len=15)
        if sp > 0:
            draw_shards(c, sp, seed=223, count=22, spread=26.0)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, size, False


def anim_fade():
    """8 frames (40x40): clean horizontal scanline dissolution when the decoy expires naturally."""
    size = 40
    mid = size / 2
    frames, ms = [], []
    for idx in range(8):
        p = idx / 7.0
        c = Canvas(size)
        # Shrinking stack of crisp horizontal scanlines flickering cyan/pink as they rise slightly
        band_count = max(1, int(7 * (1.0 - p)))
        for b in range(band_count):
            y = mid - 8 + b * 3 - int(p * 4)
            width = max(3, int((14 - abs(b - 3) * 2) * (1.0 - p * 0.65)))
            jitter = ((idx * 3 + b * 5) % 5) - 2
            col = WHITE if (idx == 0 and b == 3) else (CYAN if (b + idx) % 2 == 0 else PINK)
            alpha = 255 if p < 0.6 else 160
            c.rect(mid - width / 2 + jitter, y, width, 1, col, alpha)
        draw_shards(c, p, seed=313, count=10, spread=12.0)
        c.outline()
        frames.append(c.px)
        ms.append(34 + idx * 4)
    return frames, ms, size, False


def anim_daze():
    """6 frames (24x24, looping): subtle orbiting cyan/pink glitch sparks over a disoriented enemy's head."""
    size = 24
    mid = size / 2
    frames, ms = [], []
    for idx in range(6):
        c = Canvas(size)
        base_ang = idx * math.tau / 6.0
        for orb in range(3):
            ang = base_ang + orb * (math.tau / 3.0)
            ox = mid + math.cos(ang) * 7.0
            oy = mid + math.sin(ang) * 4.5
            col = CYAN if orb == 0 else (PINK if orb == 1 else WHITE)
            c.put(ox, oy, col)
            c.put(ox + 1, oy, col)
            c.put(ox, oy + 1, PALE if col == CYAN else PINK_PALE, 180)
        # Tiny flickering static tick near center
        tick_x = mid - 2 + (idx % 3) * 2
        tick_y = mid - 1 + ((idx + 1) % 2)
        c.rect(tick_x, tick_y, 3, 1, CYAN if idx % 2 == 0 else PINK, 200)
        c.outline()
        frames.append(c.px)
        ms.append(70)
    return frames, ms, size, True


def uid_of(path):
    if not os.path.exists(path):
        return None
    text = open(path, encoding='utf-8').read()
    m = re.search(r'uid="(uid://\w+)"', text)
    return m and m.group(1)


def save():
    os.makedirs(OUT, exist_ok=True)
    anims = {
        'spawn': anim_spawn(),
        'shatter': anim_shatter(),
        'fade': anim_fade(),
        'daze': anim_daze(),
    }
    res, subs, entries = [], [], []
    for i, (key, (frames, ms, size, loop)) in enumerate(anims.items()):
        strip_path = os.path.join(OUT, f'{key}.png')
        rows = [[px for f in frames for px in f[y]] for y in range(size)]
        png(strip_path, size * len(frames), size, rows)
        uid = uid_of(strip_path + '.import')
        uid_attr = f' uid="{uid}"' if uid else ''
        res.append(f'[ext_resource type="Texture2D"{uid_attr} path="res://art/decoy/{key}.png" id="t{i}"]')
        fr = []
        for j, dur in enumerate(ms):
            sid = f'a{i}_{j}'
            subs.append(f'[sub_resource type="AtlasTexture" id="{sid}"]\natlas = ExtResource("t{i}")\nregion = Rect2({j * size}, 0, {size}, {size})\n')
            fr.append(f'{{\n"duration": {dur / 1000!r},\n"texture": SubResource("{sid}")\n}}')
        loop_str = 'true' if loop else 'false'
        entries.append(f'{{\n"frames": [{", ".join(fr)}],\n"loop": {loop_str},\n"name": &"{key}",\n"speed": 1.0\n}}')

    tres_uid = uid_of(TRES)
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{tres_uid}"' if tres_uid else '')
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + ', '.join(entries) + ']\n'
    open(TRES, 'w', encoding='utf-8', newline='\n').write(text)
    print('decoy:', {k: len(v[0]) for k, v in anims.items()}, 'total frames:', sum(len(v[0]) for v in anims.values()))


if __name__ == '__main__':
    save()
