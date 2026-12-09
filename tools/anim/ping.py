"""Pixel-art sonar pulse ring for the Ping active skill (art/ping/pulse.png + art/ping.tres).
8 stepped 128x128 frames: ink-outlined cyan/white ring with hot-pink cardinal ticks that expands
across walls and dissolves into crisp pixel arcs.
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
INK = (7, 3, 15, 255)
CYAN = (45, 226, 230, 255)
BRIGHT = (210, 254, 255, 255)
PINK = (255, 42, 109, 255)


def uid_of(path):
    if not os.path.exists(path):
        return ''
    m = re.search(r'uid="(uid://[^"]+)"', open(path, encoding='utf-8').read())
    return m.group(1) if m else ''


def draw_frame(radius, thickness, arc_break=0.0, show_ticks=True):
    px = [[CLEAR for _ in range(SIZE)] for _ in range(SIZE)]
    c = (SIZE - 1) * 0.5
    inner_r = radius - thickness
    outer_r = radius

    solid = {}
    for y in range(1, SIZE - 1):
        dy = y - c
        for x in range(1, SIZE - 1):
            dx = x - c
            dist = math.hypot(dx, dy)
            if inner_r <= dist <= outer_r:
                ang = (math.atan2(dy, dx) + math.tau) % math.tau
                # On late frames, break the ring cleanly into 12 stepped pixel arcs
                if arc_break > 0.0:
                    seg = (ang / (math.tau / 12.0)) % 1.0
                    if seg > (1.0 - arc_break):
                        continue
                # Leading outer edge is pale cyan-white, inner body is electric cyan
                col = BRIGHT if dist >= outer_r - 0.95 else CYAN
                solid[(x, y)] = col

    # Cardinal hot-pink radar ticks on the inside of the ring
    if show_ticks and radius >= 14.0:
        for k in range(4):
            a = k * (math.pi * 0.5)
            for step in range(2, 5):
                tx = round(c + math.cos(a) * (inner_r - step * 0.85))
                ty = round(c + math.sin(a) * (inner_r - step * 0.85))
                if 1 <= tx < SIZE - 1 and 1 <= ty < SIZE - 1:
                    solid[(tx, ty)] = PINK

    # 1 px Ink outline around all solid pixels so the ring pops over bright marble floors
    for (x, y) in solid:
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                nx, ny = x + dx, y + dy
                if 0 <= nx < SIZE and 0 <= ny < SIZE and (nx, ny) not in solid:
                    px[ny][nx] = INK

    for (x, y), col in solid.items():
        px[y][x] = col

    return px


def save():
    os.makedirs(OUT, exist_ok=True)
    # (duration_ms, radius, thickness, arc_break, show_ticks)
    specs = (
        (45, 11.0, 2.6, 0.0, False),
        (50, 18.0, 2.6, 0.0, True),
        (55, 26.0, 2.4, 0.0, True),
        (55, 34.0, 2.2, 0.0, True),
        (60, 42.0, 2.0, 0.0, True),
        (65, 49.0, 1.8, 0.28, True),
        (70, 55.0, 1.5, 0.52, False),
        (75, 60.0, 1.2, 0.72, False),
    )
    frames = [draw_frame(r, th, brk, ticks) for _, r, th, brk, ticks in specs]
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

    tres_uid = uid_of(TRES)
    head = '[gd_resource type="SpriteFrames" format=3%s]' % (f' uid="{tres_uid}"' if tres_uid else '')
    entry = f'{{\n"frames": [{", ".join(fr)}],\n"loop": 0,\n"name": &"pulse",\n"speed": 1.0\n}}'
    text = head + '\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs) + '\n[resource]\nanimations = [' + entry + ']\n'
    open(TRES, 'w', encoding='utf-8', newline='\n').write(text)
    print(f'ping: {len(frames)} frames -> {strip_path} + {TRES}')


if __name__ == '__main__':
    save()
