"""The skill tree's icons, 14x14 like the other ability icons, in art/icons/<node id>.png (passives in
art/icons/passives/).
Skills and passives get their own picture; an upgrade is its skill's icon with a small mark in the
bottom-right corner (ink-outlined so it reads over the picture): >> faster, skull kills, arrow further,
hourglass longer, 2 twice, burst trap, crossed eye hidden, back arrow reflect, battery bigger, up arrow refill.
Run: python3 tools/icons/skill_tree.py"""
import os, sys
HERE = os.path.dirname(__file__)
sys.path.insert(0, os.path.join(HERE, '..', 'anim'))
from pngio import png, read_png

SIZE = 14
OUT = os.path.join(HERE, '..', '..', 'art', 'icons')
PALETTE = {
    'S': (216, 210, 232, 255),  # pale figure
    'C': (45, 226, 230, 255),   # cyan accent
    'P': (255, 42, 109, 255),   # pink accent
    'W': (254, 255, 254, 255),  # white
}
INK = (7, 3, 15, 255)

# Pictures of their own: rows of 14, '.' see-through.
OWN = {
    'slow_motion': """
..............
....SSSSSS....
...S......S...
..S...C....S..
.S....C.....S.
.S....C.....S.
.S....PCCC..S.
.S..........S.
.S..........S.
..S........S..
...S......S...
....SSSSSS....
..............
..............
""",
    'ping': """
..............
....CCCCCC....
..CC......CC..
..C..SSSS..C..
.C..S....S..C.
.C.S..WW..S.C.
.C.S.WWWW.S.C.
.C.S..WW..S.C.
.C..S....S..C.
..C..SSSS..C..
..CC....P.CC..
....CCC.PP....
........P.....
..............
""",
    'door_kill': """
..............
..SSSSSS......
..S....W......
..S....WW.....
..S....WWW.P..
..S....WWWWPP.
..S..C.WWC.PP.
..S...CWW..P..
..S....WW.P...
..S....W......
..S....W......
..SSSSSS......
..............
..............
""",
    'lethal_fists': """
..............
..............
..........P...
....WWWW..PP..
...W.W.WW.PP..
.CCWWWWWWP.P..
..CWWWWWWPP...
.CCWWWWWW.P...
...SSSSWW..P..
....SSSS......
....SSSS......
..............
..............
..............
""",
    'last_one': """
..............
..............
.........SS...
.........SS...
........SSSS..
....P....SS...
....PP...SS...
CCCCPPP.S..S..
....PP..S..S..
....P...S..S..
..............
..............
..............
..............
""",
    'quick_hands': """
..............
..............
..............
...C.WWWWWWWW.
..C..WWWWWWWW.
.C...WWW.W....
..C..WW.......
...C.WW.......
.....SS.......
....SSSS......
....SSSS......
..............
..............
..............
""",
}

# Upgrade marks, up to 6x6, drawn at the bottom-right corner.
MARKS = {
    'faster': ["C..C..", ".C..C.", "..C..C", ".C..C.", "C..C.."],
    'kill': [".WWW.", "W.W.W", "WWWWW", ".WWW.", ".W.W."],
    'further': ["...C.", "....C", "CCCCC", "....C", "...C."],
    'longer': ["WWWWW", ".WCW.", "..C..", ".W.W.", "WWWWW"],
    'twice': [".CCC.", "C...C", "...C.", "..C..", "CCCCC"],
    'trap': ["P.P.P", ".PPP.", "PPWPP", ".PPP.", "P.P.P"],
    'hidden': ["....P", ".WWP.", "W.P.W", ".PWW.", "P...."],
    'reflect': ["..W..", ".W...", "WWWWW", ".W..W", "..W.W"],
    'bigger': ["WWWW.", "WCCWW", "WCCWW", "WWWW."],
    'refill': ["..C..", ".CCC.", "C.C.C", "..C..", "..C.."],
}

UPGRADES = {  # node id: (skill icon, mark)
    'quick_dash': ('dash', 'faster'), 'ram_dash': ('dash', 'kill'), 'double_dash': ('dash', 'twice'),
    'far_blink': ('blink', 'further'), 'blink_strike': ('blink', 'kill'),
    'long_decoy': ('decoy', 'longer'), 'booby_trap': ('decoy', 'trap'), 'vanish': ('decoy', 'hidden'),
    'long_barrier': ('barrier', 'longer'), 'reflect': ('barrier', 'reflect'),
    'big_meter': ('slow_motion', 'bigger'), 'kill_refill': ('slow_motion', 'refill'),
    'long_ping': ('ping', 'longer'), 'quick_ping': ('ping', 'faster'),
}

CLEAR = (0, 0, 0, 0)


def picture(text):
    rows = text.split()
    assert len(rows) == SIZE and all(len(r) == SIZE for r in rows), text
    return [[PALETTE.get(c, CLEAR) for c in r] for r in rows]


def marked(base, mark):
    px = [row[:] for row in base]
    w, h = max(len(r) for r in mark), len(mark)
    left, top = SIZE - w, SIZE - h
    solid = {(left + x, top + y) for y, r in enumerate(mark) for x, c in enumerate(r) if c != '.'}
    for x in range(left - 1, SIZE):  # clear the corner, then an ink outline around the mark
        for y in range(top - 1, SIZE):
            px[y][x] = CLEAR
    for (x, y) in solid:
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                if 0 <= x + dx < SIZE and 0 <= y + dy < SIZE and (x + dx, y + dy) not in solid:
                    px[y + dy][x + dx] = INK
    for (x, y) in solid:
        px[y][x] = PALETTE[mark[y - top][x - left]]
    return px


icons = {name: picture(text) for name, text in OWN.items()}
for name in ('dash', 'blink', 'decoy', 'barrier'):
    w, h, rows = read_png(os.path.join(OUT, name + '.png'))
    icons[name] = [list(r) for r in rows]
for node, (skill, mark) in UPGRADES.items():
    icons[node] = marked(icons[skill], MARKS[mark])
PASSIVES = ('door_kill', 'lethal_fists', 'last_one', 'quick_hands')
os.makedirs(os.path.join(OUT, 'passives'), exist_ok=True)
for name in list(OWN) + list(UPGRADES):
    png(os.path.join(OUT, 'passives' if name in PASSIVES else '', name + '.png'), SIZE, SIZE, icons[name])
print('wrote', len(OWN) + len(UPGRADES), 'icons')
