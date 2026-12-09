"""The teleport skill's pixel-art strips in art/teleport/ and art/teleport.tres (effects/Teleport.cs plays them):
    pool_open   a shadow pool spreads under the player's feet
    pool        the loop while you pick a spot: its rim ripples, spiral arms turn inside, spikes wriggle out
    pool_close  the pool shrinks back to nothing
    wisps       the loop over the player while you pick: smoke wisps circle him and rise
    sink        the wisps whirl in and the pool swallows him: a dark implosion, specks thrown up
    rise        coming out at the spot: a dark column bursts, a ring rolls out, smoke puffs drift off
    gather      while he forms out of the new pool: smoke ribbons and specks pour in toward him
    burst       out whole: the ring rolls out and the smoke is flung off (rise without the column over him)
    puff        a small smoke puff left along the way between the two spots
    marker      the map view's spot under the cursor: a turning ring with four ticks closing in
    marker_bad  the same where you can't go: broken, dim, crossed out

    python3 tools/anim/teleport.py

Drawn pixel by pixel at the game's own size, lit from the upper left, with the near-black outline only around solid
pixels. Violet and pink with a pale pink light; white only in the arrival flash.
"""
import math, os, random, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png
from build import _uid

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'art', 'teleport')
TRES = os.path.join(HERE, '..', '..', 'art', 'teleport.tres')

INK = (11, 6, 18)           # the outline and the pool's deepest dark
SHADE = (36, 15, 56)        # the pool and the smoke's body
VIOLET = (104, 40, 158)     # the smoke's lit side, the spiral arms
PINK = (255, 42, 109)       # the game's pink: rims, tips, the ring
PALE = (255, 178, 214)      # pink light on the upper left
WHITE = (254, 255, 254)     # the arrival flash only

LOOPS = {'pool', 'wisps', 'marker', 'marker_bad'}


class Canvas:
    def __init__(self, size):
        self.size = size
        self.mid = size / 2
        self.px = [[(0, 0, 0, 0)] * size for _ in range(size)]

    def put(self, x, y, color, alpha=255):
        x, y = int(math.floor(x)), int(math.floor(y))
        if 0 <= x < self.size and 0 <= y < self.size and alpha > 0:
            self.px[y][x] = (*color, int(alpha))

    def get(self, x, y):
        return self.px[y][x] if 0 <= x < self.size and 0 <= y < self.size else (0, 0, 0, 0)

    def at(self, x, y, color, alpha=255):
        """Put relative to the middle."""
        self.put(self.mid + x, self.mid + y, color, alpha)

    def outline(self, alpha=210):
        """Ink round the solid pixels, never round the see-through haze (that would turn it muddy)."""
        solid = [(x, y) for y in range(self.size) for x in range(self.size) if self.px[y][x][3] == 255]
        for x, y in solid:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                if self.get(x + dx, y + dy)[3] == 0:
                    self.put(x + dx, y + dy, INK, alpha)


def checker(x, y, phase=0):
    return (int(x) + int(y) + phase) % 2 == 0


# ---- the pool under his feet ----

def draw_pool(c, r, phase, spikes=1.0):
    """A shadow pool of radius r: an inky middle, violet spiral arms turning by `phase`, a pink rim lit upper left,
    wriggling spikes reaching out and a dithered haze around it."""
    if r < 0.8:
        return
    m = c.mid
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - m, y + 0.5 - m
            d = math.hypot(dx, dy)
            ang = math.atan2(dy, dx)
            wob = r + 0.45 * math.sin(ang * 9 + phase * 3.0)  # the rim ripples
            if d <= wob:
                light = -(dx + dy) / max(d, 0.001) / math.sqrt(2)
                if d > wob - 1.2:
                    col = PALE if light > 0.55 else PINK if light > -0.5 else VIOLET
                elif d < r * 0.3:
                    col = INK
                elif math.sin(4 * ang - d * 0.6 + phase) > 0.5:
                    col = VIOLET  # spiral arms
                else:
                    col = SHADE
                c.put(x, y, col)
            elif d <= wob + 2.2 and checker(x, y):
                c.put(x, y, SHADE, 150)
    if spikes <= 0:
        return
    for k in range(7):
        base = k * math.tau / 7 + 0.4 * math.sin(phase + k)
        length = (2.5 + 2.5 * (0.5 + 0.5 * math.sin(phase * 1.5 + k * 2.1))) * spikes
        for s in range(int(length) + 1):
            bend = base + 0.08 * s * math.sin(phase + k)
            px_ = m + math.cos(bend) * (r + 0.5 + s)
            py_ = m + math.sin(bend) * (r + 0.5 + s)
            c.put(px_, py_, PINK if s >= length - 1 else SHADE)


POOL = 48
POOL_R = 12


def anim_pool_open():
    frames, ms = [], []
    for i, r in enumerate((2, 5, 8, 11, 13, 12)):
        c = Canvas(POOL)
        draw_pool(c, r, i * 0.6, spikes=min(1.0, i / 3))
        c.outline()
        frames.append(c.px)
        ms.append(40 if i < 4 else 50)
    return frames, ms, POOL


def anim_pool():
    frames, ms = [], []
    n = 10
    for i in range(n):
        c = Canvas(POOL)
        draw_pool(c, POOL_R, i * math.tau / n)
        c.outline()
        frames.append(c.px)
        ms.append(60)
    return frames, ms, POOL


def anim_pool_close():
    frames, ms = [], []
    for i, r in enumerate((13, 11, 8, 5, 3, 1.5, 0)):
        c = Canvas(POOL)
        draw_pool(c, r, i * 0.7, spikes=max(0.0, 1 - i / 3))
        if r == 0:  # the last specks
            for k in range(5):
                a = k * 1.3
                c.at(math.cos(a) * 5, math.sin(a) * 5, VIOLET, 180)
        c.outline()
        frames.append(c.px)
        ms.append(45)
    return frames, ms, POOL


# ---- smoke over him ----

OVER = 64


def clouds(c, circles, body=SHADE, lit=VIOLET, rim=PINK, hi=PALE):
    """Overlapping round puffs drawn as one cloud: each pixel takes the puff it's deepest in, lit from the upper
    left by that puff's own roundness, a pink rim and pale glint on the lit edge (rim None: plain smoke)."""
    if not circles:
        return
    lo_x = max(0, int(min(x - r for x, y, r in circles)) - 1)
    hi_x = min(c.size, int(max(x + r for x, y, r in circles)) + 2)
    lo_y = max(0, int(min(y - r for x, y, r in circles)) - 1)
    hi_y = min(c.size, int(max(y + r for x, y, r in circles)) + 2)
    for py in range(lo_y, hi_y):
        for px in range(lo_x, hi_x):
            best = None
            for cx, cy, r in circles:
                dx, dy = px + 0.5 - cx, py + 0.5 - cy
                depth = r - math.hypot(dx, dy)
                if depth >= 0 and (best is None or depth > best[0]):
                    best = (depth, dx, dy, r)
            if best is None:
                continue
            depth, dx, dy, r = best
            d = max(math.hypot(dx, dy), 0.001)
            light = -(dx + dy) / d / math.sqrt(2)
            if rim and depth < 1.0 and light > 0.1:
                col = hi if light > 0.75 and r > 1.6 else rim
            elif light > 0.2 and d > r * 0.35:
                col = lit
            else:
                col = body
            c.put(px, py, col)


def ribbon(c, ang, radius, length, size, spin=0.3, spread=0.75, hot=True):
    """A curling smoke ribbon along a spiral: puffs shrinking from a fat head (at `ang`, `radius`) to a thin tail."""
    out = []
    for j in range(length):
        a = ang - j * spin
        rr = radius + j * spread
        r = size * (1 - j / (length + 1)) + 0.6
        out.append((c.mid + math.cos(a) * rr, c.mid + math.sin(a) * rr, r))
    head, tail = out[:max(2, length // 3)], out[max(2, length // 3):]
    clouds(c, tail, rim=None)
    clouds(c, head, rim=PINK if hot else None)


def specks(c, seed, count, t, inner, outer, colors=(PALE, PINK, VIOLET)):
    """Specks flung outward from the middle, `t` 0..1 through their life; they thin out as they go."""
    rng = random.Random(seed)
    for k in range(count):
        a = rng.random() * math.tau
        life = (t + rng.random()) % 1.0
        d = inner + life * (outer - inner) * (0.7 + 0.3 * rng.random())
        if life > 0.85 or (life > 0.6 and k % 2):
            continue
        col = colors[0] if life < 0.3 else colors[1] if life < 0.6 else colors[2]
        c.at(math.cos(a) * d, math.sin(a) * d, col)
        if life < 0.25:
            c.at(math.cos(a) * (d - 1), math.sin(a) * (d - 1), colors[1])


def anim_wisps():
    """While you pick: four fat smoke ribbons circle him and rise off the pool, specks drift up out of it."""
    frames, ms = [], []
    n, count = 12, 4
    for i in range(n):
        c = Canvas(OVER)
        turn = i * (math.tau / count) / n  # one ribbon's spacing per loop: seamless
        for k in range(count):
            bob = 1.0 * math.sin(i * math.tau / n * 2 + k * 1.7)
            ribbon(c, k * math.tau / count + turn, 11 + bob, 11, 2.8, spin=0.17, spread=0.75)
        specks(c, 7, 10, i / n, 5, 24)
        c.outline()
        frames.append(c.px)
        ms.append(55)
    return frames, ms, OVER


def anim_sink():
    """He's swallowed: the ribbons whirl in tight and fast, a dark ball crushes down inside a collapsing pink ring,
    then specks are thrown up out of the hole."""
    frames, ms = [], []
    specs = (  # (ms, ribbon radius, ribbon size, ball radius, ring radius, specks)
        (45, 12, 2.6, 0, 0, None),
        (40, 10, 2.8, 0, 19, None),
        (40, 8, 3.0, 4, 15, None),
        (40, 6, 2.8, 7, 12, None),
        (40, 4, 2.2, 9, 9, None),
        (45, 2, 1.6, 7, 6, None),
        (45, 0, 0, 4, 0, 0.0),
        (50, 0, 0, 2, 0, 0.2),
        (55, 0, 0, 0, 0, 0.4),
        (60, 0, 0, 0, 0, 0.6),
    )
    for i, (dur, wr, size, ball, ring, sp) in enumerate(specs):
        c = Canvas(OVER)
        m = c.mid
        if ring:
            annulus(c, ring, 2.0 if ring > 10 else 1.4)
        if wr:
            for k in range(4):
                ribbon(c, k * math.tau / 4 + i * 1.1, wr, 10, size, spin=0.3, spread=0.4)
        if ball:
            clouds(c, [(m, m, ball)], body=INK, lit=SHADE, rim=VIOLET, hi=PINK)
        if sp is not None:
            specks(c, 23, 16, sp, 3, 26)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, OVER


def annulus(c, ring, thick, alpha=255):
    """A clean pink ring, lit pale on its upper left and sinking to violet on the lower right."""
    m = c.mid
    for y in range(c.size):
        for x in range(c.size):
            dx, dy = x + 0.5 - m, y + 0.5 - m
            d = math.hypot(dx, dy)
            if ring - thick <= d < ring:
                light = -(dx + dy) / max(d, 0.001) / math.sqrt(2)
                c.put(x, y, PALE if light > 0.4 else PINK if light > -0.5 else VIOLET, alpha)


RISE = 80


def anim_gather():
    """While he forms out of the new pool: smoke ribbons curl in from all round and pour into him, specks are drawn in
    after them, faster and tighter toward the end."""
    frames, ms = [], []
    n = 12
    for i in range(n):
        t = i / (n - 1)
        c = Canvas(OVER)
        for k in range(5):
            # each ribbon's head comes in from far out, curling, and the ribbon shortens as it pours in
            r = 24 - 20 * t + 2 * math.sin(k * 1.9 + t * 3)
            ribbon(c, k * math.tau / 5 + t * 2.4, max(r, 3), max(3, int(10 - 6 * t)), 2.6 - 1.2 * t,
                   spin=-0.22, spread=0.9, hot=True)
        rng = random.Random(31)
        for k in range(18):  # specks sucked in toward the middle
            a = rng.random() * math.tau
            life = (t * 1.4 + rng.random()) % 1.0
            d = 28 * (1 - life) + 4
            if life < 0.9:
                c.at(math.cos(a) * d, math.sin(a) * d, PALE if life > 0.6 else PINK if life > 0.3 else VIOLET)
        c.outline()
        frames.append(c.px)
        ms.append(55)
    return frames, ms, OVER


def anim_rise(column=True):
    """Coming out: a pinprick, a dark column with a white-hot core bursts, a pink ring rolls out, the ribbons are flung
    out unwinding, and smoke clouds roll off and thin to dust."""
    frames, ms = [], []
    rng = random.Random(5)
    puffs = [(k * math.tau / 7 + rng.random() * 0.5, 0.75 + 0.4 * rng.random(), 3.2 + rng.random() * 1.4) for k in range(7)]
    specs = (  # (ms, column r, core r, ring r, ring thickness, unwinding (0..1), cloud progress)
        (35, 2, 1, 0, 0, 0, 0),
        (35, 6, 3, 0, 0, 0, 0),
        (40, 10, 6, 13, 3.0, 0.05, 0),
        (40, 10, 4, 18, 2.6, 0.2, 0.1),
        (40, 8, 2, 23, 2.2, 0.35, 0.2),
        (45, 6, 0, 27, 1.8, 0.5, 0.3),
        (45, 4, 0, 30, 1.4, 0.65, 0.42),
        (50, 2, 0, 32, 1.0, 0.8, 0.54),
        (55, 0, 0, 0, 0, 0.95, 0.66),
        (60, 0, 0, 0, 0, 0, 0.78),
        (65, 0, 0, 0, 0, 0, 0.88),
        (70, 0, 0, 0, 0, 0, 0.96),
    )
    if not column:  # the burst as he comes out whole: no dark column over him, straight into the ring
        specs = tuple((d, 0, 0, r, th, u, p) for d, _, _, r, th, u, p in specs[2:])
    for dur, col_r, core, ring, thick, unwind, pp in specs:
        c = Canvas(RISE)
        m = c.mid
        if ring:
            annulus(c, ring, thick)
        if pp:
            for k, (a, speed, size) in enumerate(puffs):
                d = 9 + pp * 24 * speed
                r = size * (1.0 - 0.7 * pp)
                cx, cy = m + math.cos(a) * d, m + math.sin(a) * d
                if pp < 0.8:
                    clouds(c, [(cx, cy, r), (cx + r * 0.8, cy + r * 0.3, r * 0.7), (cx - r * 0.3, cy + r * 0.7, r * 0.6)],
                           rim=PINK if pp < 0.45 else None)
                else:  # thinning to dust
                    for s in range(4):
                        if checker(cx + s, cy, k):
                            c.put(cx + s - 1, cy + (s % 2), VIOLET if s % 2 else SHADE)
        if unwind:
            for k in range(5):
                ribbon(c, k * math.tau / 5 - unwind * 2.2, 7 + unwind * 18, max(3, int(8 * (1 - unwind * 0.6))),
                       2.4 * (1 - unwind * 0.6), spin=0.3, spread=0.8, hot=unwind < 0.6)
        if col_r:
            clouds(c, [(m, m, col_r)], body=INK, lit=SHADE, rim=PINK, hi=PALE)
        if core:
            clouds(c, [(m, m, core)], body=PALE, lit=WHITE, rim=WHITE, hi=WHITE)
        c.outline()
        frames.append(c.px)
        ms.append(dur)
    return frames, ms, RISE


PUFF = 24


def anim_puff():
    frames, ms = [], []
    for i, (r, p) in enumerate(((2.0, 0), (3.5, 0), (4.0, 0.1), (3.5, 0.3), (2.5, 0.5), (1.5, 0.7), (0, 0.9))):
        c = Canvas(PUFF)
        if r:
            clouds(c, [(c.mid - 0.5, c.mid - 0.5 - i * 0.5, r), (c.mid + r * 0.6, c.mid - i * 0.5, r * 0.7)], rim=PINK if i < 3 else None)
        if p:
            for k in range(6):
                a = k * math.tau / 6 + 0.4
                d = 3 + p * 7
                if checker(k, i):
                    c.at(math.cos(a) * d, math.sin(a) * d - i * 0.6, VIOLET if p < 0.6 else SHADE)
        c.outline()
        frames.append(c.px)
        ms.append(45)
    return frames, ms, PUFF


# ---- the map view's spot ----

MARK = 32


def draw_marker(c, i, n, bad):
    m = c.mid
    turn = i * (math.pi / 2) / n  # a quarter turn per loop: the four gaps look the same
    pulse = math.sin(i * math.tau / n)
    ring_col, lit_col = (VIOLET, SHADE) if bad else (PINK, PALE)
    for a in range(96):
        ang = a * math.tau / 96
        seg = ((ang - turn) % (math.pi / 2)) / (math.pi / 2)
        if bad and 0.35 < seg < 0.65:
            continue  # broken
        if not bad and seg > 0.8:
            continue  # four gaps
        light = -(math.cos(ang) + math.sin(ang)) / math.sqrt(2)
        c.at(math.cos(ang) * 9, math.sin(ang) * 9, lit_col if light > 0.55 and not bad else ring_col)
    if bad:
        for s in range(-3, 4):
            c.at(s, s, VIOLET)
            c.at(s, -s, VIOLET)
        return
    reach = 13.5 - 1.5 * (0.5 + 0.5 * pulse)  # the ticks close in and back
    for k in range(4):
        ang = k * math.pi / 2 + math.pi / 4
        for s in range(3):
            c.at(math.cos(ang) * (reach + s), math.sin(ang) * (reach + s), PALE if s == 0 else PINK)
    c.at(-0.5, -0.5, PALE)
    c.at(0.5, -0.5, PINK)
    c.at(-0.5, 0.5, PINK)
    c.at(0.5, 0.5, PINK)


def anim_marker(bad):
    frames, ms = [], []
    n = 8
    for i in range(n):
        c = Canvas(MARK)
        draw_marker(c, i, n, bad)
        c.outline()
        frames.append(c.px)
        ms.append(70)
    return frames, ms, MARK


def save():
    os.makedirs(OUT, exist_ok=True)
    anims = {
        'pool_open': anim_pool_open(), 'pool': anim_pool(), 'pool_close': anim_pool_close(),
        'wisps': anim_wisps(), 'sink': anim_sink(), 'rise': anim_rise(), 'gather': anim_gather(), 'burst': anim_rise(column=False), 'puff': anim_puff(),
        'marker': anim_marker(False), 'marker_bad': anim_marker(True),
    }
    res, subs, entries = [], [], []
    for i, (key, (frames, ms, size)) in enumerate(anims.items()):
        strip = os.path.join(OUT, f'{key}.png')
        png(strip, size * len(frames), size, [[p for f in frames for p in f[y]] for y in range(size)])
        uid = _uid(strip + '.import')
        res.append(f'[ext_resource type="Texture2D"{f" uid={chr(34)}{uid}{chr(34)}" if uid else ""} path="res://art/teleport/{key}.png" id="t{i}"]')
        fr = []
        for j, dur in enumerate(ms):
            sid = f'a{i}_{j}'
            subs.append(f'[sub_resource type="AtlasTexture" id="{sid}"]\natlas = ExtResource("t{i}")\nregion = Rect2({j * size}, 0, {size}, {size})\n')
            fr.append(f'{{\n"duration": {dur / 1000!r},\n"texture": SubResource("{sid}")\n}}')
        entries.append(f'{{\n"frames": [{", ".join(fr)}],\n"loop": {int(key in LOOPS)},\n"name": &"{key}",\n"speed": 1.0\n}}')
    tres_uid = _uid(TRES)
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{tres_uid}"' if tres_uid else '')
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + ', '.join(entries) + ']\n'
    open(TRES, 'w', encoding='utf-8', newline='\n').write(text)
    print('teleport:', {k: len(v[0]) for k, v in anims.items()})


if __name__ == '__main__':
    save()
