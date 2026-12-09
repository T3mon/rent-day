"""Subtle pixel-art sonar pulse ring for the Ping active skill (art/ping/pulse.png + art/ping.tres).
8 crisp 128x128 frames: a slim 1 px cyan/white ring with a light translucent ink backing so it reads
cleanly over bright marble without looking heavy or clunky, dissolving into delicate pixel arcs.
Run: python3 tools/anim/ping.py"""
import math
import os
import re

from pngio import png

HERE = os.path.dirname(__file__)
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(ROOT, 'art', 'ping')
TRES = os.path.join(ROOT, 'art', 'ping.tres')

SIZE = 128
CLEAR = (0, 0, 0, 0)


def uid_of(path, first_line_only=False):
    if not os.path.exists(path):
        return ''
    text = open(path, encoding='utf-8').readline() if first_line_only else open(path, encoding='utf-8').read()
    m = re.search(r'uid="(uid://[^"]+)"', text)
    return m.group(1) if m else ''


def draw_frame(radius, alpha, arc_break=0.0, show_ticks=True):
    px = [[CLEAR for _ in range(SIZE)] for _ in range(SIZE)]
    c = (SIZE - 1) * 0.5

    cyan = (45, 226, 230, alpha)
    bright = (210, 254, 255, min(255, int(alpha * 1.05)))
    pink = (255, 42, 109, int(alpha * 0.85))
    soft_ink = (7, 3, 15, int(alpha * 0.42))

    # Thin 1 px crisp ring
    solid = {}
    for y in range(2, SIZE - 2):
        dy = y - c
        for x in range(2, SIZE - 2):
            dx = x - c
            dist = math.hypot(dx, dy)
            if abs(dist - radius) <= 0.55:
                ang = (math.atan2(dy, dx) + math.tau) % math.tau
                if arc_break > 0.0:
                    seg = (ang / (math.tau / 16.0)) % 1.0
                    if seg > (1.0 - arc_break):
                        continue
                # Slight bright glints on diagonal quadrants, crisp cyan elsewhere
                col = bright if (int(ang / (math.pi / 4.0)) % 2 == 0 and abs(dist - radius) <= 0.35) else cyan
                solid[(x, y)] = col

    # Tiny 2 px cardinal radar ticks just inside the ring on middle frames
    if show_ticks:
        for k in range(4):
            a = k * (math.pi * 0.5)
            for step in (2.0, 3.0):
                tx = round(c + math.cos(a) * (radius - step))
                ty = round(c + math.sin(a) * (radius - step))
                if 2 <= tx < SIZE - 2 and 2 <= ty < SIZE - 2:
                    solid[(tx, ty)] = pink

    # Subtle 4-connected translucent dark backing (not a heavy solid black wall) for readability on marble
    for (x, y) in solid:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < SIZE and 0 <= ny < SIZE and (nx, ny) not in solid:
                px[ny][nx] = soft_ink

    for (x, y), col in solid.items():
        px[y][x] = col

    return px


def save():
    os.makedirs(OUT, exist_ok=True)
    # (duration_ms, radius, alpha, arc_break, show_ticks)
    specs = (
        (38, 11.0, 215, 0.0, False),
        (42, 18.0, 200, 0.0, True),
        (44, 26.0, 180, 0.0, True),
        (46, 34.0, 155, 0.12, True),
        (48, 42.0, 130, 0.28, False),
        (50, 49.0, 105, 0.45, False),
        (52, 55.0, 75, 0.62, False),
        (55, 60.0, 45, 0.76, False),
    )
    frames = [draw_frame(r, a, brk, ticks) for _, r, a, brk, ticks in specs]
    strip_path = os.path.join(OUT, 'pulse.png')
    rows = [[px for f in frames for px in f[y]] for y in range(SIZE)]
    png(strip_path, SIZE * len(frames), SIZE, rows)

    uid = uid_of(strip_path + '.import')
    uid_attr = f' uid="{uid}"' if uid else ''
    res = [f'[ext_resource type="Texture2D"{uid_attr} path="res://art/ping/pulse.png" id="t0"]']
    subs, fr = [], []
    for j, (dur, _, _, _, _) in enumerate(specs):
        sid = f'a0_{j}'
        subs.append(f'[sub_resource type="AtlasTexture" id="{sid}"]\natlas = ExtResource("t0")\nregion = Rect2({j * SIZE}, 0, {SIZE}, {SIZE})\n')
        fr.append(f'{{\n"duration": {dur / 1000!r},\n"texture": SubResource("{sid}")\n}}')

    tres_uid = uid_of(TRES, first_line_only=True)
    if tres_uid == uid:
        tres_uid = ''
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{tres_uid}"' if tres_uid else '')
    entry = f'{{\n"frames": [{", ".join(fr)}],\n"loop": 0,\n"name": &"pulse",\n"speed": 1.0\n}}'
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + entry + ']\n'
    open(TRES, 'w', encoding='utf-8', newline='\n').write(text)
    print(f'ping: {len(frames)} subtle frames -> {strip_path} + {TRES}')


if __name__ == '__main__':
    save()
