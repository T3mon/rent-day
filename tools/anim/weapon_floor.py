"""How a weapon looks on the floor before anyone has picked it up, as looping pixel-art strips in weapons/
(WeaponPickup plays them, and stops once the weapon is picked up, dropped or thrown):
    knife   stuck point-down in the floor, like the katana (weapons/katana_planted), a glint running down its blade
            -> knife_planted.png / .tres (WeaponData.PlantedLook)
    guns and the bat  lying flat as always, with a faint glint that sweeps across them now and then
            -> <name>_shine.png / .tres (WeaponData.FloorShine), drawn over the floor look, so only the light is in it

    python3 tools/anim/weapon_floor.py

Drawn at the game's own size with the weapons' own colours and near-black outline.
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from pngio import png, read_png
from build import _uid

WEAPONS = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'weapons')
FPS = 14
WAIT = 3.5  # seconds between glints
PEAK, EDGE = 0.45, 0.15  # how far a glint lifts a pixel toward LIGHT: its middle, its edges

INK = (11, 6, 18, 255)
CRACK = (11, 6, 18, 70)
LIGHT = (255, 243, 214)  # the katana's highlight
CLEAR = (0, 0, 0, 0)

# The knife upright, 7 wide, its point in the floor at the bottom row (the katana's base row, so both sit alike).
# i ink, d/h handle, M guard, L/m/s blade light/mid/shade, + crack in the floor
KNIFE = """
..iii..
.iddhi.
.idhhi.
.idhhi.
.idhhi.
.idhhi.
iiiiiii
iMMMMsi
iiiiiii
.iLmsi.
.iLmsi.
.iLmsi.
.iLmsi.
.iLmi..
+.iLi++
"""
KNIFE_COLOURS = {'i': INK, 'd': (42, 42, 51, 255), 'h': (70, 70, 84, 255), 'M': (120, 120, 140, 255),
                 'L': (226, 226, 238, 255), 'm': (168, 168, 188, 255), 's': (120, 120, 140, 255), '+': CRACK}
SIZE = 34      # the katana's frame size
BASE_ROW = 29  # the katana's crack row


def mix(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3)) + (255,)


def blank(w, h):
    return [[CLEAR] * w for _ in range(h)]


def glint(src, w, h, along, overlay):
    """A still frame held for the wait, then a band of light crossing the non-outline pixels.
    along 'x': it sweeps across a lying weapon; 'y': it runs down an upright one.
    overlay: frames hold only the light (drawn over the floor look), else the whole picture."""
    solid = lambda x, y: src[y][x][3] == 255 and src[y][x][:3] != INK[:3]
    base = blank(w, h) if overlay else [row[:] for row in src]
    frames = [(base, WAIT)]
    length = w + h // 2 if along == 'x' else h + w // 2
    for pos in range(-2, length + 3, 2):
        rows = [row[:] for row in base]
        for y in range(h):
            for x in range(w):
                d = abs((x + y // 2 if along == 'x' else y + x // 2) - pos)
                if d <= 1 and solid(x, y):
                    rows[y][x] = mix(src[y][x], LIGHT, PEAK if d == 0 else EDGE)
        frames.append((rows, 1 / FPS))
    return frames, w, h


def knife_frames():
    art = [line for line in KNIFE.strip('\n').split('\n')]
    top, left = BASE_ROW - len(art) + 1, (SIZE - len(art[0])) // 2
    rows = blank(SIZE, SIZE)
    for y, line in enumerate(art):
        for x, ch in enumerate(line):
            if ch != '.':
                rows[top + y][left + x] = KNIFE_COLOURS[ch]
    return glint(rows, SIZE, SIZE, 'y', overlay=False)


def shine_frames(name):
    w, h, src = read_png(os.path.join(WEAPONS, name + '_floor.png'))
    return glint(src, w, h, 'x', overlay=True)


def save(name, anims):
    """weapons/<name>.tres with one looping animation per entry; each animation's strip is <name>[_<anim>].png."""
    res, subs, entries = [], [], []
    for i, (anim, (frames, w, h)) in enumerate(anims.items()):
        pic = name if anim == 'idle' else f'{name}_{anim}'
        rows = [[px for f, _ in frames for px in f[y]] for y in range(h)]
        png(os.path.join(WEAPONS, pic + '.png'), w * len(frames), h, rows)
        uid = _uid(os.path.join(WEAPONS, pic + '.png.import'))  # shortcut: a new strip has none until Godot imports it, so run this again after
        res.append(f'[ext_resource type="Texture2D"{f" uid=\"{uid}\"" if uid else ""} path="res://weapons/{pic}.png" id="t{i}"]')
        subs += [f'[sub_resource type="AtlasTexture" id="a{i}_{j}"]\natlas = ExtResource("t{i}")\nregion = Rect2({j * w}, 0, {w}, {h})\n'
                 for j in range(len(frames))]
        fr = ', '.join(f'{{\n"duration": {round(s * FPS, 3)!r},\n"texture": SubResource("a{i}_{j}")\n}}' for j, (_, s) in enumerate(frames))
        entries.append(f'{{\n"frames": [{fr}],\n"loop": 1,\n"name": &"{anim}",\n"speed": {FPS}.0\n}}')
        print(pic, len(frames), 'frames')
    tres = os.path.join(WEAPONS, name + '.tres')
    old = open(tres, encoding='utf-8').readline() if os.path.exists(tres) else ''
    uid = f' uid="{old.split("uid=")[1].split(chr(34))[1]}"' if 'uid="' in old else ''
    text = (f'[gd_resource type="SpriteFrames" format=3{uid}]\n\n' + '\n'.join(res) + '\n\n' + '\n'.join(subs)
            + '\n[resource]\nanimations = [' + ', '.join(entries) + ']\n')
    open(tres, 'w', encoding='utf-8', newline='\n').write(text)


if __name__ == '__main__':
    save('knife_planted', {'idle': knife_frames()})
    for weapon in ['pistol', 'silenced_pistol', 'uzi', 'shotgun', 'bat']:
        save(weapon + '_shine', {'idle': shine_frames(weapon)})
