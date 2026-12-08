"""The room floors: levels/floors4.png and levels/floors4.tres (build.py writes both).

Rows 0 and 1 hold the street, copied from floors3.png (the sheet before, which the test level still uses),
rows 2 and 3 the first room floors (16 px each). From row 4 down, every level has floors of its own, so no two
levels look alike. Those are 32 px squares (2 x 2 tiles) that repeat, so the 16 px grid doesn't show, and most
come in variants (another vein, a stain, a crack) that tools/levels/floorplan.py scatters at random. It finds
them through LAYOUT.
"""
import math, random
try:
    from PIL import Image
    from synthkit import C, mix
except ImportError:  # tools/levels/floorplan.py reads LAYOUT without Pillow: nothing gets drawn then
    Image, C, mix = None, lambda *a: None, lambda *a: None


# ---------------------------------------------------------------- rows 2 and 3: the first floors, 16 px tiles
# Each its own strong colour, so neighbouring rooms never look alike.
def noise(t, base, specks, chance=0.35):
    for y in range(16):
        for x in range(16):
            t.putpixel((x, y), random.choice(specks) if random.random() < chance else base)

def planks(colours, seam, joints):
    """Four boards across the tile, each with its end joint somewhere else."""
    t = Image.new('RGBA', (16, 16))
    for b in range(4):
        base = colours[b % len(colours)]
        for y in range(b * 4, b * 4 + 4):
            for x in range(16):
                c = base
                if y == b * 4 + 3 or x == joints[b]:
                    c = seam
                elif random.random() < 0.12:
                    c = mix(base, seam, 0.35)
                t.putpixel((x, y), c)
    return t

def parquet(light, dark, seam):
    """Basket weave: 8 px squares of strips, turning a quarter turn from one square to the next."""
    t = Image.new('RGBA', (16, 16))
    for y in range(16):
        for x in range(16):
            across = ((x // 8) + (y // 8)) % 2 == 0
            along = y if across else x
            c = light if (along // 2) % 2 == 0 else dark
            if x % 8 == 7 or y % 8 == 7:
                c = seam
            t.putpixel((x, y), c)
    return t

def tiles(size, colours, grout, shine=None):
    t = Image.new('RGBA', (16, 16))
    for y in range(16):
        for x in range(16):
            k = (x // size + y // size * 3) % len(colours)
            c = grout if x % size == size - 1 or y % size == size - 1 else colours[k]
            if shine and x % size == 0 and y % size == 0:
                c = shine
            t.putpixel((x, y), c)
    return t

def carpet(base, dark, light):
    t = Image.new('RGBA', (16, 16))
    noise(t, base, [dark, dark, light], 0.4)
    return t

def stone():
    t = Image.new('RGBA', (16, 16))
    noise(t, C('#e0d4b4'), [C('#d2c5a2'), C('#ece2c6')], 0.3)
    for i in range(16):
        t.putpixel((15, i), C('#b0a280')); t.putpixel((i, 15), C('#b0a280'))
    return t

def velvet():
    t = Image.new('RGBA', (16, 16))
    noise(t, C('#4e2a7a'), [C('#3e1e66'), C('#6a3a9a')], 0.45)
    for _ in range(5):
        t.putpixel((random.randrange(16), random.randrange(16)), C('#b05aa8'))
    return t

def concrete():
    t = Image.new('RGBA', (16, 16))
    noise(t, C('#8e8a96'), [C('#827e8c'), C('#9a96a2')], 0.35)
    t.putpixel((4, 11), C('#6e6a78')); t.putpixel((5, 11), C('#6e6a78')); t.putpixel((11, 3), C('#a6a2ae'))
    return t

FIRST = [   # row 2, then row 3, left to right
    ('oak', lambda: planks([C('#c8955a'), C('#bd8a50'), C('#cf9d63')], C('#8a5e34'), (5, 13, 1, 9))),
    ('honey', lambda: planks([C('#d6833e'), C('#c9762f'), C('#e09050')], C('#8e4a1e'), (11, 3, 8, 14))),
    ('cherry', lambda: planks([C('#8e3e2e'), C('#9c4a36'), C('#82352a')], C('#4e1c18'), (2, 10, 6, 13))),
    ('parquet', lambda: parquet(C('#b8804c'), C('#9c6638'), C('#6e4422'))),
    ('red carpet', lambda: carpet(C('#a82a3c'), C('#962234'), C('#ba384a'))),
    ('purple carpet', lambda: carpet(C('#7a2e8e'), C('#6a2480'), C('#8c3aa0'))),
    ('blue carpet', lambda: carpet(C('#2c4aa0'), C('#24408e'), C('#3a58b4'))),
    ('teal carpet', lambda: carpet(C('#1f8090'), C('#18707e'), C('#2a92a4'))),
    ('pink tiles', lambda: tiles(8, [C('#f0a0c4'), C('#ea96bc')], C('#c87aa0'), C('#fbc4dc'))),
    ('pool tiles', lambda: tiles(4, [C('#6ad0ec'), C('#58c0e0'), C('#7ad8f0')], C('#3a98bc'))),
    ('checker', lambda: tiles(8, [C('#1e1a26'), C('#ece8ee')], C('#8a8494'))),
    ('terracotta', lambda: tiles(8, [C('#c86a40'), C('#b85e38')], C('#7e3e24'), C('#d8804e'))),
    ('cream stone', stone),
    ('lavender lino', lambda: carpet(C('#a59ad0'), C('#9488c0'), C('#b6acdc'))),
    ('purple velvet', velvet),
    ('polished concrete', concrete),
]


# ---------------------------------------------------------------- rows 4 and down: each level's own floors
# Every drawing is a 32 px square that repeats (whatever runs off one edge comes back on the other).
def square(base):
    return Image.new('RGBA', (32, 32), base)

def specks(im, colours, chance):
    px = im.load()
    for y in range(32):
        for x in range(32):
            if random.random() < chance:
                px[x, y] = random.choice(colours)
    return im

def frame(im, colour):
    """A 1 px line down the right edge and along the bottom: the joint to the next slab."""
    px = im.load()
    for i in range(32):
        px[31, i] = px[i, 31] = colour
    return im

def boards(tones, joint, width=4, ends=0.5, nails=None):
    """Long boards running across, width px apart (the last row of each is the joint). Some rows show where
    one board ends and the next begins (ends: how many)."""
    im = square(tones[0])
    px = im.load()
    for r in range(32 // width):
        start = random.randrange(32) if random.random() < ends else None
        tone = random.choice(tones)
        grain = random.randrange(r * width, (r + 1) * width - 1)
        for y in range(r * width, (r + 1) * width):
            for x in range(32):
                c = tone
                if y == (r + 1) * width - 1 or x == start:
                    c = joint
                elif (y == grain and random.random() < 0.5) or random.random() < 0.05:
                    c = mix(c, joint, 0.22)
                px[x, y] = c
        if nails:
            for x in (5, 21):
                px[x, r * width + 1] = nails
    return im

def herringbone(tones, joint):
    """Boards 4 x 16 px in a zigzag, each one's end butting against the side of the next."""
    im = square(tones[0])
    px = im.load()
    tone = {}
    for y in range(32):
        for x in range(32):
            u, w = x // 4, y // 4
            s = (u - w + 4) // 8            # which zigzag
            d = u - 8 * s - w               # 0..3: lying across, -4..-1: standing up
            if d >= 0:
                key, edge = (0, (w + 8 * s) % 8, w % 8), y % 4 == 3 or (d == 3 and x % 4 == 3)
            else:
                key, edge = (1, u % 8, (u - 8 * s + 1) % 8), x % 4 == 3 or (d == -4 and y % 4 == 3)
            if key not in tone:
                tone[key] = random.choice(tones)
            c = joint if edge else tone[key]
            if not edge and random.random() < 0.08:
                c = mix(c, joint, 0.22)
            px[x, y] = c
    return im

def chevron(tones, joint):
    """Boards cut at 45 degrees in 8 px columns, each column leaning the other way: rows of arrows."""
    im = square(tones[0])
    px = im.load()
    tone = {}
    for y in range(32):
        for x in range(32):
            col, lx = x // 8, x % 8
            t = y + lx if col % 2 else y + 7 - lx
            key = (col % 4, t // 4 % 8)
            if key not in tone:
                tone[key] = random.choice(tones)
            c = joint if t % 4 == 3 or lx == 7 else tone[key]
            if c != joint and random.random() < 0.08:
                c = mix(c, joint, 0.22)
            px[x, y] = c
    return im

def basket(tones, joint):
    """Basket-weave parquet: 8 px squares of 2 px strips, each square a quarter turn from the next."""
    im = square(tones[0])
    px = im.load()
    tone = {}
    for y in range(32):
        for x in range(32):
            along = y if (x // 8 + y // 8) % 2 == 0 else x
            key = (x // 8, y // 8, along % 8 // 2)
            if key not in tone:
                tone[key] = random.choice(tones)
            c = tone[key]
            if x % 8 == 7 or y % 8 == 7:
                c = joint
            elif along % 2:
                c = mix(c, joint, 0.25)
            px[x, y] = c
    return im

def tiled(size, pick, grout, shine=None):
    """Square tiles size px apart with 1 px of grout; pick(i, j) colours tile i, j."""
    im = square(grout)
    px = im.load()
    for j in range(32 // size):
        for i in range(32 // size):
            c = pick(i, j)
            for y in range(j * size, (j + 1) * size - 1):
                for x in range(i * size, (i + 1) * size - 1):
                    px[x, y] = c
            if shine:
                px[i * size, j * size] = mix(c, shine, 0.5)
    return im

def any_of(*tones):
    return lambda i, j: random.choice(tones)

def checker(a, b):
    return lambda i, j: (a, b)[(i + j) % 2]

def hexes(tones, grout, shade=None):
    """Hexagon tiles about 9 px across: every pixel belongs to the nearest centre of a honeycomb that
    repeats every 16 px across and 8 down, and grout runs where two centres are about as near."""
    im = square(grout)
    px = im.load()
    centres = [(16 * i + 8 * (j % 2), 4 * j) for j in range(-2, 11) for i in range(-1, 3)]
    tone = {}
    for y in range(32):
        for x in range(32):
            (d1, c1), (d2, _) = sorted((math.hypot(x + 0.5 - cx, y + 0.5 - cy), (cx % 32, cy % 32)) for cx, cy in centres)[:2]
            if c1 not in tone:
                tone[c1] = random.choice(tones)
            if d2 - d1 >= 1.1:
                px[x, y] = mix(tone[c1], shade, 0.3) if shade and d2 - d1 < 2.2 and y + 0.5 > c1[1] else tone[c1]
    return im

def veins(px, colour, deep, halo, n):
    """n veins, each from the top or left edge across the slab, bending slowly."""
    for _ in range(n):
        if random.random() < 0.5:
            x, y, a = random.uniform(2, 28), 0.0, random.uniform(0.7, 2.4)
        else:
            x, y, a = 0.0, random.uniform(2, 28), random.uniform(-0.8, 0.8)
        bend = random.uniform(-0.05, 0.05)
        while 0 <= x < 31 and 0 <= y < 31:
            px[int(x), int(y)] = deep if random.random() < 0.2 else colour
            if random.random() < 0.35 and int(x) + 1 < 31:
                px[int(x) + 1, int(y)] = halo
            a += bend + random.uniform(-0.18, 0.18)
            x, y = x + math.cos(a), y + math.sin(a)

def marble(base, shades, vein, deep, joint, inlay=None):
    """A polished 32 px slab with a vein or two running across it. inlay = (stone, rim): a small
    diamond set where four slabs meet."""
    im = specks(square(base), shades, 0.3)
    px = im.load()
    veins(px, vein, deep, mix(base, vein, 0.4), random.choice((1, 1, 2)))
    frame(im, joint)
    if inlay:
        for y in range(-3, 4):
            for x in range(-3, 4):
                if abs(x) + abs(y) <= 3:
                    px[(31 + x) % 32, (31 + y) % 32] = inlay[0] if abs(x) + abs(y) <= 2 else inlay[1]
    return im

def pavers(tones, joint, pits):
    """Stone slabs 32 x 16 px, each row shifted half a slab."""
    im = square(tones[0])
    px = im.load()
    tone = [random.choice(tones) for _ in range(2)]
    for y in range(32):
        for x in range(32):
            c = tone[y // 16]
            if random.random() < 0.3:
                c = mix(c, joint, random.uniform(0.05, 0.2))
            if random.random() < 0.02:
                c = pits
            if y % 16 == 15 or (x + 16 * (y // 16)) % 32 == 31:
                c = joint
            px[x, y] = c
    return im

def terrazzo(base, shades, chips, strip):
    """Cast stone full of chips, in 32 px panels split by a brass strip."""
    im = specks(square(base), shades, 0.25)
    px = im.load()
    for _ in range(70):
        x, y, c = random.randrange(31), random.randrange(31), random.choice(chips)
        for dx, dy in random.choice((((0, 0),), ((0, 0),), ((0, 0), (1, 0)), ((0, 0), (0, 1)))):
            px[min(30, x + dx), min(30, y + dy)] = c
    return frame(im, strip)

def vinyl(tones, flecks, joint):
    """Vinyl tiles (16 px), flecks of other colours pressed in."""
    im = square(joint)
    px = im.load()
    for y in range(32):
        for x in range(32):
            c = tones[(x // 16 + y // 16) % len(tones)]
            if random.random() < 0.1:
                c = random.choice(flecks)
            if x % 16 == 15 or y % 16 == 15:
                c = mix(c, joint, 0.6)
            px[x, y] = c
    return im

def carpet_tiles(base, dark, light, joint):
    """Carpet squares (16 px) with a fine rib, every other one a quarter turn round."""
    im = square(base)
    px = im.load()
    for y in range(32):
        for x in range(32):
            along = y if (x // 16 + y // 16) % 2 == 0 else x
            c = dark if along % 4 == 0 else base
            if random.random() < 0.15:
                c = random.choice((dark, light))
            if x % 16 == 15 or y % 16 == 15:
                c = mix(c, joint, 0.6)
            px[x, y] = c
    return im

def rug(base, shades, chance=0.4, motif=None):
    """A carpet: speckled pile, and a pattern woven in."""
    im = specks(square(base), shades, chance)
    if motif:
        motif(im.load())
    return im

def diamonds(line, middle, spot):
    """Small diamonds on a staggered 16 px grid, a dot between them."""
    def put(px):
        for cx, cy in ((8, 8), (24, 24)):
            for y in range(-3, 4):
                for x in range(-3, 4):
                    d = abs(x) + abs(y)
                    if d == 3:
                        px[cx + x, cy + y] = line
                    elif d <= 1:
                        px[cx + x, cy + y] = middle
        for cx, cy in ((24, 8), (8, 24)):
            px[cx, cy] = spot
    return put

def rings(line, spot):
    """Rings that link into each other, a dot in each."""
    def put(px):
        for y in range(32):
            for x in range(32):
                for cx, cy in ((0, 0), (8, 8)):
                    d = math.hypot((x - cx + 8) % 16 - 8, (y - cy + 8) % 16 - 8)
                    if 6.5 <= d < 7.5:
                        px[x, y] = line
                    elif d < 1:
                        px[x, y] = spot
    return put

def grid(line, step=8):
    def put(px):
        for y in range(32):
            for x in range(32):
                if x % step == 0 or y % step == 0:
                    px[x, y] = mix(px[x, y], line, 0.35)
    return put

def blocks(square_colour, dot):
    """Small squares on an 8 px grid, a dot between them: office carpet."""
    def put(px):
        for y in range(0, 32, 8):
            for x in range(0, 32, 8):
                for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
                    px[x + dx, y + dy] = square_colour
                px[x + 4, y + 4] = dot
    return put

def lattice(line, shade):
    """Thin diagonal lines crossing every 16 px, a shadow under each."""
    def put(px):
        for y in range(32):
            for x in range(32):
                if (x + y) % 16 == 0 or (x - y) % 16 == 0:
                    px[x, y] = line
                elif (x + y) % 16 == 1 or (x - y) % 16 == 15:
                    px[x, y] = mix(px[x, y], shade, 0.5)
    return put

def stars(gold, dim):
    """Little stars, scattered."""
    def put(px):
        for y in range(0, 32, 8):
            for x in range(0, 32, 8):
                if random.random() < 0.6:
                    sx, sy = x + random.randint(1, 6), y + random.randint(1, 6)
                    if random.random() < 0.5:
                        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                            px[(sx + dx) % 32, (sy + dy) % 32] = dim
                    px[sx, sy] = gold
    return put

def scales(line, fill):
    """Fish scales: rings 16 px wide in rows 8 px apart, each row laid over the one above."""
    def put(px):
        for y in range(32):
            for x in range(32):
                best = None
                for k in range(-1, 7):                  # rows below win
                    cx = 8 * (k % 2) + round((x - 8 * (k % 2)) / 16) * 16
                    d = math.hypot(x - cx, y - 8 * k)
                    if d < 8:
                        best = d
                if best is not None:
                    px[x, y] = line if 7 <= best or 4 <= best < 5 else fill
    return put

def coins(base, flecks, top, light, shade):
    """Rubber with round studs on a staggered 8 px grid."""
    im = specks(square(base), flecks, 0.12)
    px = im.load()
    for j in range(4):
        for i in range(4):
            x, y = i * 8 + 4 * (j % 2) + 2, j * 8 + 2
            for dx, dy in ((1, 0), (2, 0), (0, 1), (1, 1), (2, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (1, 3), (2, 3)):
                px[(x + dx) % 32, y + dy] = top
            for dx, dy in ((1, 0), (0, 1)):
                px[(x + dx) % 32, y + dy] = light
            for dx, dy in ((3, 2), (2, 3)):
                px[(x + dx) % 32, y + dy] = shade
    return im

def tread(base, light, shade):
    """Steel tread plate: short raised bars, turned the other way each time."""
    im = specks(square(base), [mix(base, shade, 0.3), mix(base, light, 0.2)], 0.2)
    px = im.load()
    for j in range(4):
        for i in range(4):
            x, y = i * 8 + 2, j * 8 + 2
            bar = ((0, 3), (1, 2), (2, 1), (3, 0)) if (i + j) % 2 == 0 else ((0, 0), (1, 1), (2, 2), (3, 3))
            for dx, dy in bar:
                px[x + dx + 1, y + dy + 1] = shade
            for dx, dy in bar:
                px[x + dx, y + dy] = light
    return im

def raised(base, light, joint, pin):
    """Raised floor panels (16 px), a pin in each corner."""
    im = specks(square(base), [mix(base, joint, 0.15), mix(base, light, 0.3)], 0.15)
    px = im.load()
    for y in range(32):
        for x in range(32):
            if x % 16 == 15 or y % 16 == 15:
                px[x, y] = joint
            elif x % 16 == 0 or y % 16 == 0:
                px[x, y] = light
    for y in (2, 13, 18, 29):
        for x in (2, 13, 18, 29):
            px[x, y] = pin
    return im

def tatami(straw, rush, edge, across=False):
    """Two straw mats side by side (across: one above the other), cloth along their long sides."""
    im = square(straw)
    px = im.load()
    for y in range(32):
        for x in range(32):
            a, b = (y, x) if across else (x, y)     # a runs across the mats, b along them
            c = rush if b % 2 else straw
            if random.random() < 0.1:
                c = mix(c, rush, 0.5)
            if a % 16 in (0, 15):
                c = edge
            px[x, y] = c
    return im

def lit(core, rim, edge=C('#0c0812')):
    """A dance floor square, lit from below: bright in the middle, darker to the edge."""
    im = square(edge)
    px = im.load()
    for y in range(1, 31):
        for x in range(1, 31):
            d = math.hypot(x - 15.5, y - 15.5) / 20.5
            px[x, y] = mix(core, rim, min(1, 0.2 + d ** 1.2))
    return im

def leopard(base, light, spot, middle):
    """Leopard print: broken dark rings round a darker middle."""
    im = specks(square(base), [light, mix(base, middle, 0.5)], 0.25)
    px = im.load()
    for j in range(3):
        for i in range(3):
            cx, cy = i * 11 + random.randint(0, 6), j * 11 + random.randint(0, 6)
            for y in range(-3, 4):
                for x in range(-3, 4):
                    d = math.hypot(x, y * 1.2)
                    p = ((cx + x) % 32, (cy + y) % 32)
                    if d < 1.6:
                        px[p] = middle
                    elif d < 3.2 and random.random() < 0.7:
                        px[p] = spot
    for _ in range(8):
        px[random.randrange(32), random.randrange(32)] = spot
    return im

def arcade(base, shades, neons):
    """Bowling-alley carpet: neon squiggles, rings and triangles on black."""
    im = specks(square(base), shades, 0.3)
    px = im.load()
    shapes = [((0, 2), (1, 1), (2, 0), (3, 1), (4, 2), (5, 1), (6, 0)),
              ((1, 0), (2, 0), (3, 1), (3, 2), (2, 3), (1, 3), (0, 2), (0, 1)),
              ((2, 0), (1, 1), (3, 1), (0, 2), (1, 2), (2, 2), (3, 2), (4, 2)),
              ((0, 0), (1, 0), (0, 1), (1, 1))]
    for j in range(4):
        for i in range(4):
            if random.random() < 0.45:
                c, shape = random.choice(neons), random.choice(shapes)
                x, y = i * 8 + random.randint(0, 2), j * 8 + random.randint(0, 3)
                for dx, dy in shape:
                    px[(x + dx) % 32, (y + dy) % 32] = c
    return im

# Variants: each takes the plain floor and adds to it, staying 2 px clear of the edges, so the floor next
# to it (often the plain one) still joins up.
def stain(colour, r=5, k=0.45):
    def put(im):
        px = im.load()
        cx, cy = random.randint(r + 2, 29 - r), random.randint(r + 2, 29 - r)
        for y in range(-r, r + 1):
            for x in range(-r, r + 1):
                d = math.hypot(x, y) / r
                if d < 1 and random.random() > d * d:
                    px[cx + x, cy + y] = mix(px[cx + x, cy + y], colour, k)
        return im
    return put

def crack(colour, n=12):
    def put(im):
        px = im.load()
        x, y, a = random.uniform(6, 25), random.uniform(6, 25), random.uniform(0, math.tau)
        for _ in range(n):
            a += random.uniform(-0.35, 0.35)
            x, y = min(29, max(2, x + math.cos(a))), min(29, max(2, y + math.sin(a)))
            px[int(x), int(y)] = colour
        return im
    return put

def burns(colour, ring, n=3):
    """Cigarette burns."""
    def put(im):
        px = im.load()
        for _ in range(n):
            x, y = random.randint(3, 28), random.randint(3, 28)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                px[x + dx, y + dy] = mix(px[x + dx, y + dy], ring, 0.6)
            px[x, y] = colour
        return im
    return put

def scuffs(colour, n=3):
    """Black heel marks."""
    def put(im):
        px = im.load()
        for _ in range(n):
            x, y = random.randint(3, 24), random.randint(3, 27)
            for i in range(random.randint(3, 5)):
                p = (x + i, y + (i in (0, 4)))
                px[p] = mix(px[p], colour, 0.7)
        return im
    return put

def tape(colour):
    """A cross of tape marking a spot on stage."""
    def put(im):
        px = im.load()
        x, y = random.randint(4, 22), random.randint(4, 22)
        for i in range(6):
            px[x + i, y + i] = px[x + 5 - i, y + i] = colour
        return im
    return put

def vents(hole):
    """One panel of the four turned into a vent."""
    def put(im):
        px = im.load()
        ox, oy = random.choice((0, 16)), random.choice((0, 16))
        for y in range(4, 12, 2):
            for x in range(4, 12, 2):
                px[ox + x, oy + y] = hole
        return im
    return put

def other(draw):
    """A variant that is a drawing of its own, not the plain floor with something added."""
    return lambda im: draw()

# (name, colour on the plans, the plain floor, variants: (how often, what to add or None)).
# A floor with nothing to add has each variant drawn afresh (other veins, other chips).
# Floor i sits on rows 4 + 2i and 5 + 2i, its variants side by side: add new floors at the end.
FLOORS = [
    # level 1, the lobby: worn cream marble, burgundy and brass, 70s brown
    ('cream marble', '#e4d8be', lambda: marble(C('#e6dac0'), [C('#ddd0b2'), C('#ece2cc')], C('#cbb994'), C('#ab9774'),
                                                C('#b8a684'), (C('#2a2228'), C('#a8844a'))), [(1, None)] * 3),
    ('hotel carpet', '#7a2232', lambda: rug(C('#7a1e30'), [C('#6a1828'), C('#88283a')], 0.4,
                                            diamonds(C('#c49a52'), C('#4e1220'), C('#b08442'))),
     [(5, None), (1, stain(C('#3e0e18')))]),
    ('cafe hex', '#c0603a', lambda: hexes([C('#c4643a'), C('#b85a34'), C('#cc6e42'), C('#ae5230')], C('#6e3a26'), C('#7e3a22')),
     [(5, None), (1, crack(C('#5a2a1a')))]),
    ('ring carpet', '#6e4630', lambda: rug(C('#6e4630'), [C('#62402a'), C('#7a5038')], 0.4, rings(C('#b47c3a'), C('#d09a48'))),
     [(5, None), (1, stain(C('#3a2418')))]),
    ('coin rubber', '#34323a', lambda: coins(C('#2c2a32'), [C('#26242c'), C('#32303a')], C('#46444e'), C('#62606c'), C('#1a1820')),
     [(1, None)]),
    ('speckled vinyl', '#d4c6a8', lambda: vinyl([C('#d8caae'), C('#cdbd9e')], [C('#a89a7e'), C('#eee4ce'), C('#8a7c64')], C('#b4a488')),
     [(4, None), (1, scuffs(C('#4a4038')))]),
    ('grid carpet', '#9a7c5c', lambda: rug(C('#9a7c5c'), [C('#8e7052'), C('#a68868')], 0.4, grid(C('#6e5438'))),
     [(5, None), (1, stain(C('#5a4430')))]),
    # level 2, the spa: aqua and white tiles, teak, straw
    ('teak deck', '#a86c3c', lambda: boards([C('#a86a3a'), C('#b27646'), C('#9e6234')], C('#3a2418'), 4, 0.4, C('#5e3c24')),
     [(4, None), (1, stain(C('#6e4426'), 4, 0.35))]),
    ('aqua mosaic', '#4ab8d8', lambda: tiled(4, any_of(C('#3cb4d8'), C('#50c4e4'), C('#2ea2c8'), C('#6ad0ec'), C('#46bcdc')),
                                             C('#d8eef4')), [(1, None)] * 3),
    ('white hex', '#e8eef4', lambda: hexes([C('#eef2f6'), C('#e6ecf2'), C('#f4f6fa')], C('#a6b2c2'), C('#c4cedc')),
     [(5, None), (1, crack(C('#8a96a8')))]),
    ('tatami', '#d2b064', lambda: tatami(C('#d4b266'), C('#c4a056'), C('#3a2a22')),
     [(1, None), (1, other(lambda: tatami(C('#d4b266'), C('#c4a056'), C('#3a2a22'), True)))]),
    ('gym rubber', '#2a2830', lambda: specks(square(C('#2a2830')), [C('#4a7ac8'), C('#8a8e9a'), C('#3a3842'), C('#3a3842')], 0.12),
     [(1, None)] * 2),
    ('terrazzo', '#eee8de', lambda: terrazzo(C('#eee8de'), [C('#e6e0d4'), C('#f4f0e8')],
                                             [C('#f08850'), C('#f4c04a'), C('#e85a5a'), C('#b8b0a8'), C('#8a8078')], C('#c8a060')),
     [(1, None)] * 2),
    ('birch', '#dcc496', lambda: boards([C('#e0c89a'), C('#d6bc8c'), C('#e8d2a8')], C('#b0946a')),
     [(4, None), (1, stain(C('#b89a70'), 4, 0.3))]),
    # level 3, the office: grey-blue carpet, navy, beige, dark wood
    ('carpet tiles', '#5c6a80', lambda: carpet_tiles(C('#5c6a80'), C('#505d72'), C('#68778e'), C('#3e4a5e')),
     [(6, None), (1, stain(C('#4a3a34'), 4, 0.45))]),
    ('navy carpet', '#1e2a4a', lambda: rug(C('#1e2a4a'), [C('#19233e'), C('#253258')], 0.4, blocks(C('#41609a'), C('#6a86b8'))),
     [(1, None)]),
    ('beige checker', '#c8c2b4', lambda: tiled(16, checker(C('#d2ccbe'), C('#a8a49c')), C('#8e8a84'), C('#ffffff')),
     [(5, None), (1, scuffs(C('#3a3632')))]),
    ('mahogany herringbone', '#6a2e22', lambda: herringbone([C('#6e3024'), C('#7c3a2a'), C('#62281e')], C('#3a1610')),
     [(1, None)]),
    ('grey tiles', '#b4bcc8', lambda: tiled(8, any_of(C('#b8c0cc'), C('#b0b8c4'), C('#bcc4d0')), C('#8a94a4'), C('#d8dee8')),
     [(5, None), (1, crack(C('#6a7484')))]),
    ('raised floor', '#9aa0ac', lambda: raised(C('#9aa0ac'), C('#b0b6c2'), C('#626874'), C('#4e5460')),
     [(3, None), (1, vents(C('#3a3e48')))]),
    ('ash boards', '#a89c8c', lambda: boards([C('#aea292'), C('#a29684'), C('#b6aa9a')], C('#6e6458')), [(1, None)]),
    ('walnut parquet', '#5e3e2a', lambda: basket([C('#644230'), C('#563826'), C('#6e4a36')], C('#2e1e14')), [(1, None)]),
    # level 4, the club: black, neon, gold
    ('dance floor', '#8a2ab0', lambda: lit(C('#e652cc'), C('#5a0c58')),
     [(3, None), (3, other(lambda: lit(C('#5ad8e0'), C('#0c5262')))), (2, other(lambda: lit(C('#9a6ae8'), C('#301464')))),
      (2, other(lambda: lit(C('#e85a8a'), C('#5e1030')))), (1, other(lambda: lit(C('#e8b860'), C('#6a3e10')))),
      (6, other(lambda: lit(C('#2a2238'), C('#1a1424'))))]),
    ('arcade carpet', '#1a1424', lambda: arcade(C('#16121e'), [C('#120e18'), C('#1e1828')],
                                                [C('#ff2a6d'), C('#2de2e6'), C('#fdee82'), C('#b06ae8')]), [(1, None)]),
    ('gold velvet', '#4a1a6a', lambda: rug(C('#4a1a6a'), [C('#3e145c'), C('#561e78')], 0.45, lattice(C('#c8a04a'), C('#2a0e3e'))),
     [(1, None)]),
    ('dirty tiles', '#8a1e2a', lambda: tiled(8, any_of(C('#8a1e2a'), C('#801a26'), C('#92242e')), C('#3a1016'), C('#c04a56')),
     [(4, None), (1, stain(C('#2a1814'), 4, 0.5)), (1, crack(C('#2a0a10')))]),
    ('red parquet', '#8a3428', lambda: basket([C('#8e3a2a'), C('#7e3022'), C('#9a4432')], C('#3e1610')), [(1, None)]),
    ('stage boards', '#26242e', lambda: boards([C('#28262e'), C('#2e2c36'), C('#24222a')], C('#121016')),
     [(4, None), (1, tape(C('#ff2a6d'))), (1, tape(C('#fdee82')))]),
    ('worn boards', '#7a5034', lambda: boards([C('#7e5236'), C('#72482e'), C('#86583c')], C('#3a2216')),
     [(3, None), (1, burns(C('#1e1210'), C('#4a3020'))), (1, stain(C('#4a2e1e'), 5, 0.4))]),
    ('tread plate', '#7a7e88', lambda: tread(C('#7a7e88'), C('#b4b8c2'), C('#4e525c')), [(1, None)]),
    # level 5, the penthouse: white and black marble, gold, pale wood
    ('white oak', '#e0cfae', lambda: boards([C('#e4d4b4'), C('#dccaa8'), C('#e8dabe')], C('#b8a482'), 8), [(1, None)]),
    ('sandstone', '#cfb48a', lambda: pavers([C('#d2b88e'), C('#c8ae84'), C('#dac29a')], C('#a08660'), C('#b09670')),
     [(3, None), (1, stain(C('#b89c74'), 5, 0.3))]),
    ('star carpet', '#1a1420', lambda: rug(C('#1a1420'), [C('#140f1a'), C('#221a2a')], 0.4, stars(C('#e0b858'), C('#7a5e30'))),
     [(1, None)]),
    ('white marble', '#ecebf0', lambda: marble(C('#eeedf2'), [C('#e6e5ec'), C('#f4f4f8')], C('#bcbecb'), C('#9a9eae'), C('#c8cad4')),
     [(1, None)] * 3),
    ('walnut chevron', '#5a3a26', lambda: chevron([C('#5e3e28'), C('#523420'), C('#684630')], C('#2a1a10')), [(1, None)]),
    ('plush', '#e2d6c6', lambda: specks(square(C('#e2d6c6')), [C('#d8cab8'), C('#eadfd2')], 0.5), [(1, None)]),
    ('black marble', '#1e1c22', lambda: marble(C('#1e1c22'), [C('#26242c'), C('#18161c')], C('#c8a050'), C('#8a6a32'), C('#0e0c12')),
     [(1, None)] * 3),
    ('deco carpet', '#1c2440', lambda: rug(C('#1c2440'), [C('#18203a'), C('#222c4c')], 0.3, scales(C('#c8a050'), C('#1c2440'))),
     [(1, None)]),
]

# name -> (its first row, how often each variant comes up)
LAYOUT = {name: (4 + 2 * i, [w for w, _ in variants]) for i, (name, _, _, variants) in enumerate(FLOORS)}
SWATCH = {name: colour for name, colour, _, _ in FLOORS}


def sheet(old):
    """The whole sheet: the street (rows 0 and 1) from the old one, rows 2 and 3, then each level's floors."""
    out = Image.new('RGBA', (256, 64 + 32 * len(FLOORS)))
    out.alpha_composite(old.crop((0, 0, 128, 32)), (0, 0))
    for i, (name, fn) in enumerate(FIRST):
        random.seed(name)
        out.alpha_composite(fn(), ((i % 8) * 16, 32 + (i // 8) * 16))
    for name, _, draw, variants in FLOORS:
        fresh = all(add is None for _, add in variants)
        for v, (_, add) in enumerate(variants):
            random.seed(f'{name} {v}' if fresh else name)
            im = draw()
            if add:
                random.seed(f'{name} {v}')
                im = add(im)
            out.alpha_composite(im, (32 * v, 16 * LAYOUT[name][0]))
    return out


def tileset(sheet):
    """levels/floors4.tres: a tile for every 16 px square of the sheet with something on it."""
    cells = [f'{x}:{y}/0 = 0' for y in range(sheet.height // 16) for x in range(sheet.width // 16)
             if sheet.crop((16 * x, 16 * y, 16 * x + 16, 16 * y + 16)).getbbox()]
    return ('[gd_resource type="TileSet" format=3 uid="uid://bjgk3il0xpp14"]\n\n'
            '[ext_resource type="Texture2D" path="res://levels/floors4.png" id="1_tex"]\n\n'
            '[sub_resource type="TileSetAtlasSource" id="TileSetAtlasSource_f"]\n'
            'texture = ExtResource("1_tex")\n' + '\n'.join(cells) + '\n\n'
            '[resource]\nsources/0 = SubResource("TileSetAtlasSource_f")\n')
