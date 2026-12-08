"""Every animation in the game, as posed frames: built from parts, rendered per character.

A pose is a dict; a missing key means the default. Coordinates are in the character's own frame:
facing +x, centred on the body, right side = +y. Each animation is a list of (pose, milliseconds).
"""
import math
from puppet import (Layer, C, SIZE, INK, blank, capsule, head, torso, arm, hand, rot,
                    read_png, PROJECT)
import headband as hb

WEAPONS = {}


def weapon_px(name):
    if name not in WEAPONS:
        w, h, px = read_png(f'{PROJECT}weapons/{name}.png')
        WEAPONS[name] = (w, h, px)
    return WEAPONS[name]


RH, LH = (1, 10.5), (1, -10.5)       # resting hands: right (+y), left (-y)
R_SHOULDER, L_SHOULDER = (-1.5, 8.5), (-1.5, -8.5)
HOLD = {'bat': 7.5, 'knife': 3.5, 'katana': 9.0}  # the picture's centre is this far up the weapon from the hand


def lerp(a, b, t):
    if a is None or b is None:
        return a if t < 0.5 else b
    if isinstance(a, tuple):
        return tuple(lerp(x, y, t) for x, y in zip(a, b))
    if isinstance(a, (int, float)) and not isinstance(a, bool):
        return a + (b - a) * t
    return a if t < 0.5 else b


def blend(p, q, t):
    keys = set(p) | set(q)
    return {k: lerp(p.get(k, DEFAULT.get(k)), q.get(k, DEFAULT.get(k)), t) for k in keys}


DEFAULT = {'shear': 0.0, 'body': (0.0, 0.0), 'head': (0.0, 0.0), 'turn': 0.0, 'rh': RH, 'lh': LH,
           'weapon': None, 'wpos': (0.0, 0.0), 'wang': 0.0, 'wlen': 1.0, 'gun_arm': False,
           'smear': None, 'items': (), 'hands_top': False, 'legs': None}


# ---------------------------------------------------------------- rendering a standing pose
def draw_weapon(canvas, name, grip, angle, length=1.0):
    w, h, px = weapon_px(name)
    hold = HOLD[name] * length
    cx, cy = C + grip[0] + math.cos(angle) * hold, C + grip[1] + math.sin(angle) * hold
    ca, sa = math.cos(-angle), math.sin(-angle)
    R = int(math.hypot(w, h)) + 2
    for y in range(-R, R + 1):
        for x in range(-R, R + 1):
            u = (x * ca - y * sa) / max(length, 0.2) + w / 2
            v = x * sa + y * ca + h / 2
            sx, sy = math.floor(u), math.floor(v)
            if 0 <= sx < w and 0 <= sy < h and px[sy][sx][3]:
                X, Y = math.floor(cx + x), math.floor(cy + y)
                if 0 <= X < SIZE and 0 <= Y < SIZE:
                    canvas[Y][X] = px[sy][sx]


def draw_smear(canvas, smear):
    """A pale arc behind a fast swing: (centre, inner radius, outer radius, from angle, to angle[, colors]) in degrees.
    Optional colors is (outer_rgba, inner_rgba); omitted keeps the default pale white/silver arc."""
    if len(smear) == 6:
        (cx, cy), r0, r1, a0, a1, (outer_col, inner_col) = smear
    else:
        (cx, cy), r0, r1, a0, a1 = smear
        outer_col, inner_col = (255, 252, 240, 255), (220, 220, 230, 255)
    lo, hi = min(a0, a1), max(a0, a1)
    for y in range(SIZE):
        for x in range(SIZE):
            dx, dy = x + 0.5 - (C + cx), y + 0.5 - (C + cy)
            r = math.hypot(dx, dy)
            if r0 <= r <= r1:
                a = math.degrees(math.atan2(dy, dx))
                for a_ in (a, a + 360, a - 360):
                    if lo <= a_ <= hi:
                        # thicker toward the newest end; the old end frays into dots
                        k = (a_ - a0) / (a1 - a0) if a1 != a0 else 1
                        if k > 0.35 or (x + y) % 2 == 0:
                            if canvas[y][x][3] == 0:
                                canvas[y][x] = outer_col if r > (r0 + r1) / 2 - 0.5 or k > 0.6 else inner_col
                        break


def draw_item(canvas, item):
    kind, pos = item[0], item[1]
    x, y = C + pos[0], C + pos[1]
    put = lambda dx, dy, c: (0 <= math.floor(y + dy) < SIZE and 0 <= math.floor(x + dx) < SIZE) and canvas[math.floor(y + dy)].__setitem__(math.floor(x + dx), c)
    if kind == 'cig':
        ang = item[2] if len(item) > 2 else 0
        for i in range(3):
            put(math.cos(ang) * i, math.sin(ang) * i, (240, 236, 226, 255))
        put(math.cos(ang) * 3, math.sin(ang) * 3, (255, 120, 40, 255))
    elif kind == 'puff':
        r = item[2]
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if dx * dx + dy * dy <= r * r and (dx + dy) % 2 == 0:
                    put(dx, dy, (205, 205, 215, 255))
    elif kind == 'bottle':  # an amber glass beer bottle, from its bottom along `ang`: body, label, shoulder, neck, cap
        ang = item[2]
        ax, ay = math.cos(ang), math.sin(ang)    # along it
        sx, sy = -ay, ax                        # across it
        AMBER, DARK, SHINE = (168, 88, 22, 255), (104, 52, 14, 255), (240, 182, 92, 255)
        LABEL, CAP = (232, 214, 168, 255), (200, 200, 196, 255)
        px = {}
        for i in range(11):
            for j in (-1, 0, 1):
                if i <= 5:                       # the body, three wide
                    c = LABEL if i in (2, 3) else (SHINE if j == -1 and i in (1, 4, 5) else (DARK if j == 1 else AMBER))
                elif i == 6 and j != 1:          # the shoulder, narrowing
                    c = SHINE if j == -1 else AMBER
                elif 7 <= i <= 9 and j == 0:     # the neck
                    c = AMBER if i < 9 else DARK
                elif i == 10 and j == 0:
                    c = CAP
                else:
                    continue
                px[(math.floor(x + ax * i + sx * j), math.floor(y + ay * i + sy * j))] = c
        for (X, Y) in list(px):                 # a dark outline, so it reads against his hand and the floor
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                q = (X + dx, Y + dy)
                if q not in px and 0 <= q[0] < SIZE and 0 <= q[1] < SIZE:
                    canvas[q[1]][q[0]] = INK
        for (X, Y), c in px.items():
            if 0 <= X < SIZE and 0 <= Y < SIZE:
                canvas[Y][X] = c
    elif kind == 'stream':  # pee: a broken yellow line out ahead of him to `pos`, with a puddle where it lands
        for i in range(0, int(pos[0]) - 7, 2):
            put(-pos[0] + 7 + i, -pos[1] + pos[1] * (7 + i) / pos[0], (236, 206, 70, 255))
        r = item[2]
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if dx * dx + dy * dy <= r * r:
                    put(dx, dy, (214, 180, 52, 255) if dx * dx + dy * dy < r * r - 1 else (180, 148, 40, 255))
    elif kind == 'phone':
        for dy in range(-2, 2):
            for dx in range(-1, 1):
                put(dx, dy, (40, 40, 48, 255))
        put(-2, -2, INK); put(1, -2, INK)
    elif kind == 'thrust':
        # Straight piercing thrust needle & speed streaks along +x: ('thrust', (start_x, y), length, width)
        length, half_w = item[2], item[3]
        for i in range(length):
            frac = i / max(1, length - 1)
            for dy in range(-half_w, half_w + 1):
                if abs(dy) <= half_w * (1.0 - 0.65 * frac):
                    if frac > 0.25 or (i + dy) % 2 == 0:
                        col = (255, 250, 232, 255) if dy == 0 else ((255, 154, 74, 255) if abs(dy) == 1 else (255, 42, 109, 255))
                        put(i, dy, col)


def leg_parts(legs):
    """Extra leg pieces drawn into the body frame (sitting, kneeling, kicking): list of (hip, foot)."""
    return legs or ()


def render(ch, pose):
    p = {**DEFAULT, **pose}
    canvas = blank()
    layers = []
    # legs that show in this frame (sitting, kneeling, a kick) lie under everything
    for hip, ft in leg_parts(p['legs']):
        l = Layer()
        capsule(l, (C + hip[0], C + hip[1]), (C + ft[0], C + ft[1]), 2.2, ch.pants)
        capsule(l, (C + ft[0], C + ft[1]), (C + ft[0] + 0.01, C + ft[1]), 2.2, ch.shoe_dark)
        layers.append(l)
    body = torso(ch, p['shear'], p['body'])
    layers.append(body)
    for l in layers:
        l.stamp_onto(canvas)
    # arms (a sleeve shows once a hand is away from its resting spot), weapon, hands, head
    arms = []
    for hand_at, shoulder, rest in ((p['rh'], R_SHOULDER, RH), (p['lh'], L_SHOULDER, LH)):
        if hand_at is not None and math.dist(hand_at, rest) > 2.5:
            arms.append(arm(ch, shoulder, hand_at))
    for l in arms:
        l.stamp_onto(canvas)
    if p['weapon']:
        draw_weapon(canvas, p['weapon'], p['wpos'], p['wang'], p['wlen'])
    hands = [hand(ch, h) for h in (p['rh'], p['lh']) if h is not None]
    if not p['hands_top']:
        for l in hands:
            l.stamp_onto(canvas)
    face = head(ch, p['head'], p['turn'])
    if hb.worn(ch):
        hb.draw_tails(canvas, ch, p)  # under the head: they come out from behind it
        hb.ring(face)
    face.stamp_onto(canvas)
    if p['hands_top']:
        for l in hands:
            l.stamp_onto(canvas)
    if p['gun_arm']:
        for (x, y), c in ch.gun_arm.items():
            canvas[C + y][C + x] = c
    for item in p['items']:
        draw_item(canvas, item)
    for smear in p['smear'] if isinstance(p['smear'], list) else [p['smear']] if p['smear'] else []:
        draw_smear(canvas, smear)
    return canvas


# ---------------------------------------------------------------- lying bodies (canvas centred on the body)
def corpse(ch, kind):
    canvas = blank()
    for (x, y), c in ch.corpses[kind].items():
        canvas[C + y][C + x] = c
    return canvas


def lying(ch, torso_len=16, head_x=12, legs=((-8, 3.5, -20, 5.0), (-8, -3.5, -20, -5.0)), hands=((6, 11), (6, -11)), back=True):
    """A body flat on the floor along +x (head forward), from parts."""
    canvas = blank()
    layers = []
    for hx, hy, fx, fy in legs:
        l = Layer()
        capsule(l, (C + hx, C + hy), (C + fx, C + fy), 2.4, ch.pants)
        layers.append(l)
        s = Layer()
        capsule(s, (C + fx - 1, C + fy), (C + fx + 0.5, C + fy), 2.4, ch.shoe_dark)
        layers.append(s)
    t = Layer()
    half = torso_len / 2
    for y in range(-8, 8):
        for x in range(-int(half), int(half)):
            edge = abs(y + 0.5) > 6.6 or x < -half + 1.5
            c = ch.jacket_dark if edge else (ch.shirt if back and abs(y + 0.5) < 3.5 and x > -half + 3 else ch.jacket)
            t.put(C + x, C + y, c)
    layers.append(t)
    for hx, hy in hands:
        layers.append(arm(ch, (half - 2, 7 if hy > 0 else -7), (hx, hy)))
        layers.append(hand(ch, (hx, hy)))
    hd = Layer()
    capsule(hd, (C + head_x, C), (C + head_x + 0.01, C), 4.5, ch.hair)
    band = hb.worn(ch) and hb.lying_band(head_x)
    layers += [band[0], hd, band[1]] if band else [hd]
    for l in layers:
        l.stamp_onto(canvas)
    return canvas


# ---------------------------------------------------------------- the animations
def bat_pose(e, lift=0.0):
    """The bat swing in the hands' arc: e 0 = resting over the right shoulder, 1 = finished on the left."""
    half = math.radians(100)
    hands = half * (1 - 2 * e)                         # +100 deg (right, behind) -> -100 deg (left)
    lead = math.radians(65) * (1 - 2 * e)              # the bat trails behind the hands, straight out at impact
    grip = (math.cos(hands) * 11, math.sin(hands) * 11)
    ang = hands + lead
    off = (grip[0] - math.cos(ang) * 3, grip[1] - math.sin(ang) * 3)
    return {'rh': grip, 'lh': off, 'weapon': 'bat', 'wpos': grip, 'wang': ang, 'wlen': 1.0 - lift}


def knife_pose(e):
    half = math.radians(60)
    hands = half * (1 - 2 * e)                         # right front -> left front
    lead = math.radians(-40) * (1 - 2 * e)             # the blade leads the hand
    grip = (math.cos(hands) * 12, math.sin(hands) * 12)
    return {'rh': grip, 'weapon': 'knife', 'wpos': grip, 'wang': hands + lead}


def katana_pose(e, lift=0.0, radius=10.0):
    """Two-handed heavy odachi swing: e 0 = coiled low at the right hip, 1 = swept across the left side."""
    half = math.radians(110)
    hands = half * (1 - 2 * e)
    lead = math.radians(48) * (1 - 2 * e)
    grip = (math.cos(hands) * radius, math.sin(hands) * radius)
    ang = hands + lead
    # Left hand grips lower on the long two-handed hilt behind the right hand.
    off = (grip[0] - math.cos(ang) * 4.5, grip[1] - math.sin(ang) * 4.5)
    return {'rh': grip, 'lh': off, 'weapon': 'katana', 'wpos': grip, 'wang': ang, 'wlen': 1.0 - lift}


KATANA_WARM = ((255, 246, 214, 255), (255, 154, 74, 255))
KATANA_HOT = ((255, 250, 230, 255), (255, 42, 109, 255))


def katana_smear(a0, a1, r0=27, r1=33, center=(0, 0), colors=KATANA_WARM):
    return (center, r0, r1, a0, a1, colors)


def katana_combo():
    """High-frame-count 3-hit odachi combo:
    1. katana_swing   (24 frames): heavy shoulder-windup diagonal cleave with forward lunge
    2. katana_swing_2 (24 frames): low crouched dash-slash rockets forward with rising cross-cut
    3. katana_swing_3 (32 frames): full-body 360-degree circular cyclone lunge finisher"""
    rest = katana_pose(0.0)

    # --- Hit 1: Heavy diagonal cleave (24 frames, 460 ms) ---
    swing1 = []
    # Anticipation pullback over right shoulder (5 frames)
    for e, sh, bx, ms in ((0.0, 0.0, 0.0, 18), (-0.04, -0.7, -0.5, 18), (-0.09, -1.4, -1.0, 20),
                          (-0.14, -2.0, -1.5, 20), (-0.17, -2.3, -1.8, 22)):
        p = katana_pose(e)
        p.update({'shear': sh, 'body': (bx, 0.0), 'head': (bx * 0.7, 0.0), 'turn': -0.18 * abs(sh) / 2.3})
        swing1.append((p, ms))
    # Explosive right-to-left cleave with forward lunge and double-layered warm gold/amber smear (11 frames)
    cleave_steps = (
        (-0.04, 18, None, None),
        (0.10, 16, (118, 82), (124, 92)),
        (0.24, 16, (105, 48), (112, 58)),
        (0.39, 16, (88, 12), (96, 22)),
        (0.54, 16, (62, -26), (70, -14)),
        (0.69, 16, (28, -64), (36, -50)),
        (0.82, 16, (-10, -96), (0, -82)),
        (0.93, 18, (-48, -118), (-36, -106)),
        (1.01, 18, (-82, -126), None),
        (1.05, 20, (-102, -128), None),
        (1.06, 22, None, None),
    )
    for e, ms, outer_arc, inner_arc in cleave_steps:
        p = katana_pose(e, radius=10.8)
        lunge = math.sin(math.pi * max(0.0, min(1.0, e)))
        p.update({
            'shear': 2.6 * lunge,
            'body': (2.4 * lunge, 0.0),
            'head': (2.8 * lunge, 0.0),
            'turn': 0.22 * (e - 0.5),
            'legs': (((-1, 4), (-9 * lunge, 6)), ((-1, -4), (8 * lunge, -6))) if lunge > 0.25 else None,
        })
        smears = []
        if outer_arc:
            smears.append(katana_smear(outer_arc[0], outer_arc[1], 28, 34, (1, 0), KATANA_WARM))
        if inner_arc:
            smears.append(katana_smear(inner_arc[0], inner_arc[1], 22, 27, (1, 0), KATANA_HOT))
        if smears:
            p['smear'] = smears
        swing1.append((p, ms))
    # Weighted follow-through and recovery back to hip guard (8 frames)
    end1 = katana_pose(1.04)
    mid_lift = katana_pose(0.45, lift=0.45, radius=8.5)
    mid_lift.update({'rh': (2, 2), 'lh': (1, -2.5), 'wpos': (2, 2), 'wang': math.radians(165)})
    for frac, ms in ((0.15, 20), (0.35, 20), (0.65, 22), (0.95, 22)):
        swing1.append((blend(end1, mid_lift, frac), ms))
    for frac, ms in ((0.25, 22), (0.55, 22), (0.82, 24), (1.0, 24)):
        swing1.append((blend(mid_lift, rest, frac), ms))

    # --- Hit 2: Longer forward dash-thrust (24 frames, 440 ms) ---
    swing2 = []
    # Coiled low stance: blade pulled straight back at the right hip, tip aimed dead ahead (+x) (5 frames)
    coil2 = {
        'rh': (-3.5, 7.5), 'lh': (-8.0, 8.0), 'weapon': 'katana', 'wpos': (-3.5, 7.5),
        'wang': math.radians(-4), 'wlen': 1.0, 'shear': -2.2, 'body': (-2.2, 0.0), 'head': (-1.6, 0.0),
        'legs': (((-1, 4), (-7, 7)), ((-1, -4), (5, -7))),
    }
    for frac, ms in ((0.25, 16), (0.55, 16), (0.85, 18), (1.0, 18), (1.0, 18)):
        swing2.append((blend(rest, coil2, frac), ms))

    # Explosive forward dash-thrust: blade drives straight ahead (+x) with piercing needle & speed streaks (11 frames)
    thrust_steps = (
        (0.35, 16, 0, 0, 0.5),
        (0.75, 16, 18, 1, 0.85),
        (1.00, 16, 28, 2, 1.0),
        (1.00, 16, 32, 2, 1.0),
        (1.00, 16, 30, 2, 1.0),
        (0.98, 16, 26, 2, 0.95),
        (0.95, 18, 22, 1, 0.85),
        (0.90, 18, 16, 1, 0.72),
        (0.84, 18, 10, 1, 0.55),
        (0.76, 18, 0, 0, 0.4),
        (0.66, 20, 0, 0, 0.25),
    )
    for ext, ms, streak_len, streak_w, dash_k in thrust_steps:
        rh_x = -3.5 + 17.0 * ext
        rh_y = 7.5 - 5.5 * ext
        lh_x = rh_x - 4.8
        lh_y = rh_y + 0.5
        items = []
        if dash_k >= 0.65:
            items.append(('puff', (-12, 3), 2))
            items.append(('puff', (-15, -2), 1))
        if streak_len > 0:
            items.append(('thrust', (rh_x + 4, rh_y), streak_len, streak_w))
        p = {
            'rh': (rh_x, rh_y),
            'lh': (lh_x, lh_y),
            'weapon': 'katana',
            'wpos': (rh_x, rh_y),
            'wang': 0.0,
            'wlen': 1.0,
            'shear': 3.0 * dash_k,
            'body': (3.8 * dash_k, 0.0),
            'head': (4.2 * dash_k, 0.0),
            'turn': 0.0,
            'legs': (((-1, 4), (-15 * dash_k, 6)), ((-1, -4), (10 * dash_k, -8))),
            'items': tuple(items),
        }
        swing2.append((p, ms))

    # Hard front-foot brake and smooth draw back to hip guard ready for Hit 3 (8 frames)
    brake2 = {
        'rh': (7.0, 4.0), 'lh': (2.5, 4.5), 'weapon': 'katana', 'wpos': (7.0, 4.0),
        'wang': math.radians(10), 'wlen': 1.0, 'shear': -1.0, 'body': (-0.8, 0.0), 'head': (-1.0, 0.0),
        'legs': (((-1, 4), (10, 6)), ((-1, -4), (-6, -5))),
        'items': (('puff', (11, 5), 2),),
    }
    end_thrust = swing2[-1][0]
    for frac, ms in ((0.4, 18), (0.8, 20), (1.0, 22), (0.85, 20)):
        swing2.append((blend(end_thrust, brake2, frac), ms))
    for frac, ms in ((0.25, 20), (0.55, 22), (0.82, 22), (1.0, 24)):
        swing2.append((blend(brake2, rest, frac), ms))

    # --- Hit 3: Lunge in a circle — 360-degree cyclone finisher (32 frames, 580 ms) ---
    swing3 = []
    # Deep coil to the left before launching into the full spin (5 frames)
    coil3 = katana_pose(0.95, radius=9.5)
    coil3.update({'shear': -2.2, 'body': (-1.5, 0.0), 'head': (-1.0, 0.0), 'turn': -0.35,
                  'legs': (((-1, 4), (-5, 7)), ((-1, -4), (5, -7)))})
    for frac, ms in ((0.25, 16), (0.55, 16), (0.85, 18), (1.0, 18), (1.0, 18)):
        swing3.append((blend(rest, coil3, frac), ms))
    # Full 360-degree spinning lunge (18 frames, 20 degrees per frame!)
    for idx in range(18):
        frac = idx / 17.0
        spin_deg = -110.0 + frac * 370.0  # full circle + slight follow-through
        spin_rad = math.radians(spin_deg)
        lunge = math.sin(math.pi * frac)
        grip = (math.cos(spin_rad) * 10.5, math.sin(spin_rad) * 10.5)
        blade_ang = spin_rad + math.radians(28)
        off = (grip[0] - math.cos(blade_ang) * 4.5, grip[1] - math.sin(blade_ang) * 4.5)
        leg_a = spin_rad + math.pi * 0.6
        leg_b = spin_rad - math.pi * 0.4
        p = {
            'rh': grip,
            'lh': off,
            'weapon': 'katana',
            'wpos': grip,
            'wang': blade_ang,
            'wlen': 1.0,
            'shear': 2.4 * math.cos(spin_rad),
            'body': (2.5 * lunge, math.sin(spin_rad) * 1.2),
            'head': (2.8 * lunge, math.sin(spin_rad) * 1.0),
            'turn': spin_rad,
            'legs': (((-1, 3), (math.cos(leg_a) * 10, math.sin(leg_a) * 10)),
                     ((-1, -3), (math.cos(leg_b) * 10, math.sin(leg_b) * 10))),
            'smear': [
                katana_smear(spin_deg - 95, spin_deg + 8, 28, 34, (0, 0), KATANA_WARM),
                katana_smear(spin_deg - 125, spin_deg - 10, 22, 27, (0, 0), KATANA_HOT),
            ],
        }
        swing3.append((p, 16))
    # Dramatic braking hero stance and weighted settle back to rest (9 frames)
    hero = katana_pose(-0.12, radius=11.0)
    hero.update({'shear': 1.5, 'body': (1.5, 0.0), 'head': (1.5, 0.0), 'turn': 0.15,
                 'legs': (((-1, 4), (9, 6)), ((-1, -4), (-8, -5))),
                 'items': (('puff', (10, 6), 2), ('puff', (-8, -5), 1))})
    for frac, ms in ((0.4, 18), (0.8, 20), (1.0, 26), (1.0, 24)):
        swing3.append((blend(katana_pose(0.05), hero, frac), ms))
    for frac, ms in ((0.2, 22), (0.45, 22), (0.7, 22), (0.9, 24), (1.0, 28)):
        swing3.append((blend(hero, rest, frac), ms))

    return swing1, swing2, swing3


def smear_for(kind, e0, e1):
    if kind == 'bat':
        a0 = math.degrees(math.radians(100) * (1 - 2 * e0))
        a1 = math.degrees(math.radians(100) * (1 - 2 * e1))
        return ((0, 0), 24, 27, a0, a1)   # a thin band along the bat's tip, like the original
    a0 = math.degrees(math.radians(60) * (1 - 2 * e0))
    a1 = math.degrees(math.radians(60) * (1 - 2 * e1))
    return ((0, 0), 15, 17.5, a0, a1)


def walk_cycle(base, frames=12, swing=3.5, shear=1.5, free_left=True, free_right=True, bob=None):
    out = []
    for i in range(frames):
        s = math.sin(2 * math.pi * i / frames)
        p = dict(base)
        p['shear'] = shear * s
        if free_left:
            p['lh'] = (LH[0] + swing * s, LH[1])
        if free_right:
            p['rh'] = (RH[0] - swing * s, RH[1])
        if bob:
            bob(p, s)
        out.append((p, 100))
    return out


def dash(base, way, free_right=True):
    """The dash (Player.DashTime, 0.3 s), still facing the cursor; `way` is where he goes from there: 'f'
    forward, 'b' back, 'l'/'r' to his left or right side. Each is load, launch, a pose held for most of it,
    brake, settle. The legs are in the poses; a weapon hand keeps its grip (the free hand still moves)."""
    def pose(shear, body, head, rh, lh, legs):
        p = dict(base, shear=shear, body=body, head=head, lh=lh, legs=legs)
        if free_right:
            p['rh'] = rh
        return p
    if way == 'f':  # a lunge: arms swept back, legs split
        load = pose(-1.0, (-1, 0), (-1, 0), (-3, 11), (-3, -11), (((-1, 4), (-5, 8)), ((-1, -4), (4, -8))))
        launch = pose(2.5, (2, 0), (3, 0), (-8, 9), (-8, -9), (((-1, 4), (-12, 6)), ((-1, -4), (7, -9))))
        fly = pose(3.0, (2.5, 0), (4, 0), (-10, 8), (-10, -8), (((-1, 4), (-15, 6)), ((-1, -4), (8, -10))))
        brake = pose(-1.5, (-1, 0), (-1.5, 0), (7, 11), (7, -11), (((-1, 4), (10, 6)), ((-1, -4), (-6, -5))))
    elif way == 'b':  # a hop back: leaning in toward the aim, both feet pushing off ahead, arms out for balance
        load = pose(1.0, (1, 0), (1.5, 0), (6, 10), (6, -10), (((-1, 4), (3, 7)), ((-1, -4), (3, -7))))
        launch = pose(1.5, (-2, 0), (-1, 0), (4, 12), (4, -12), (((-1, 4), (8, 5)), ((-1, -4), (6, -7))))
        fly = pose(2.0, (-3, 0), (-2, 0), (4, 13), (4, -13), (((-1, 4), (9, 6)), ((-1, -4), (7, -8))))
        brake = pose(-0.5, (-1, 0), (-1, 0), (3, 11), (3, -11), (((-1, 4), (-8, 6)), ((-1, -4), (2, -6))))
    else:  # a sidestep: s = +1 to his right (+y), -1 to his left; the lead foot reaches, the other trails
        s = 1 if way == 'r' else -1
        side = lambda x, y: (x, y * s)
        hands = lambda lead, trail: (side(*lead), side(*trail)) if s > 0 else (side(*trail), side(*lead))
        legs = lambda lead, trail: (((-1, 4 * s), side(*lead)), ((-1, -4 * s), side(*trail)))
        rh, lh = hands((1, 11), (1, -12))
        load = pose(0.0, side(0, -1), side(0, -1), rh, lh, legs((1, 6), (0, -9)))
        rh, lh = hands((3, 12), (-2, -12))
        launch = pose(0.5, side(0, 2), side(0, 2.5), rh, lh, legs((2, 9), (-1, -14)))
        rh, lh = hands((4, 13), (-3, -13))
        fly = pose(0.5, side(0, 2.5), side(0, 3), rh, lh, legs((3, 10), (0, -15)))
        rh, lh = hands((5, 11), (5, -11))
        brake = pose(0.0, side(0, -1), side(0, -1.5), rh, lh, legs((0, 12), (1, -5)))
    # in-betweens at every step so it flows; each frame lasts at least one tick at 60 fps (Player.Smush follows)
    return [(blend(base, load, 0.5), 20), (load, 20), (blend(load, launch, 0.5), 20), (launch, 25),
            (blend(launch, fly, 0.5), 20), (fly, 95), (blend(fly, brake, 0.5), 25), (brake, 35),
            (blend(brake, base, 0.4), 20), (blend(brake, base, 0.75), 20)]


def breathe(base, extra=None):
    """Standing still: a slow breath, the hands drifting out a pixel and back."""
    a = dict(base)
    b = dict(base)
    for k, side in (('lh', -1), ('rh', 1)):
        if base.get(k, DEFAULT[k]) in (LH, RH):
            v = base.get(k, DEFAULT[k])
            b[k] = (v[0], v[1] + 0.6 * side)
    return [(a, 700), (blend(a, b, 0.5), 250), (b, 600), (blend(a, b, 0.5), 250)]


def look_around(base, free):
    """Standing and looking around: the head turns right, then left; the shoulders and the `free` hands
    turn a little with it."""
    out = []
    for turn, ms in ((0.0, 150), (0.5, 80), (1.1, 400), (0.5, 80), (0.0, 120), (-0.5, 80), (-1.1, 400), (-0.5, 80)):
        p = dict(base)
        p['turn'] = turn
        p['shear'] = 1.3 * turn
        for k in free:
            p[k] = rot(base.get(k, DEFAULT[k]), turn * 0.15)
        out.append((p, ms))
    return out


GUN = {'gun_arm': True, 'rh': None}
KNIFE_REST = {'rh': (5, 9), 'weapon': 'knife', 'wpos': (5, 9), 'wang': math.radians(25)}

# The dodger's slide aside (enemies/Dodger.cs): DodgeTime long, at DodgeSpeed times Pace, still facing the way he
# was. Copied here for where his feet land and how his headband's tails fly.
SPIN_TIME, SPIN_SPEED, SPIN_ANGLE = 0.3, 225.0, math.radians(35)  # SPIN_ANGLE: Dodger.DodgeAngle
SPIN_PACE = ((0.0, 0.3), (0.12, 0.3), (0.2, 1.4), (0.6, 1.0), (0.8, 0.5), (0.92, 0.1), (1.0, 0.0))
WALK_SPEED = 120.0  # the walk cycles: how fast his headband's tails take him to be going


def pace(x):
    for (x0, v0), (x1, v1) in zip(SPIN_PACE, SPIN_PACE[1:]):
        if x <= x1:
            return v0 + (v1 - v0) * (x - x0) / (x1 - x0)
    return 0.0


def spin(base, way, free_right=True):
    """The dodger's slide aside, to his right ('r') or left ('l') and a little forward, still facing the way he
    was: a big feet-first slide along the floor. Load (crouched low, leaning away, arms wound back), push off (the
    far foot driving, stretched long), drop (the near leg shoots out ahead, he sits back onto the floor), the slide
    (the near leg out straight, the far one tucked, leaning back on the far hand dragging behind, the near hand up for
    balance, dust kicked up behind), the brake (the near foot digs in, dust at it, he comes up over it), up, settle.
    A weapon hand keeps its grip. 13 frames, 300 ms."""
    s = 1 if way == 'r' else -1
    tx, ty = math.sin(SPIN_ANGLE), math.cos(SPIN_ANGLE) * s  # where he goes
    along = lambda k, at=(0.0, 0.0): (at[0] + tx * k, at[1] + ty * k)
    near_hip, far_hip = (-1, 4 * s), (-1, -4 * s)

    def pose(shear, body, head, turn, near, far, legs=None, dust=()):
        rh, lh = (near, far) if s > 0 else (far, near)
        p = dict(base, shear=shear, body=body, head=head, turn=turn, lh=lh, legs=legs,
                 items=tuple(('puff', along(k, (dx, 0)), r) for k, dx, r in dust))
        if free_right:
            p['rh'] = rh
        return p

    def slide(k, bob, dust):  # on the floor: near leg out ahead, far leg tucked, leaning back on the far hand
        return pose(-2.0 * s, along(-2.5 + bob), along(-4.0 + bob), -0.25 * s, (6, 12 * s), along(-12, (-2, -4 * s)),
                    ((near_hip, along(13 + k, near_hip)), (far_hip, along(6, (3, -2 * s)))), dust)

    frames = [
        (blend(base, pose(-1.0 * s, along(-1.0), along(-0.5), 0.3 * s, (2, 9 * s), (2, -9 * s)), 0.6), 14),
        (pose(-2.0 * s, along(-2.0), along(-1.5), 0.5 * s, (-1, 9 * s), (-1, -10 * s),
              ((near_hip, (1, 7 * s)), (far_hip, (1, -7 * s)))), 16),                            # load, low
        (pose(1.0 * s, along(0.5), along(1.5), 0.35 * s, (4, 11 * s), (-4, -11 * s),
              ((near_hip, along(4, near_hip)), (far_hip, along(-8, far_hip)))), 16),             # push off
        (pose(2.5 * s, along(2.0), along(3.0), 0.2 * s, (6, 12 * s), (-6, -10 * s),
              ((near_hip, along(10, near_hip)), (far_hip, along(-11, far_hip)))), 18),           # stretched long
        (pose(0.5 * s, along(0.0), along(-1.0), 0.0, (6, 12 * s), along(-9, (-1, -4 * s)),
              ((near_hip, along(14, near_hip)), (far_hip, along(-3, far_hip))), ((-9, 0, 1),)), 20),  # dropping
        (slide(1, 0.0, ((-10, 0, 2),)), 24),                                                        # hits the floor
        (slide(1, 0.3, ((-12, 0, 2), (-9, 3, 1))), 26),
        (slide(0, 0.0, ((-15, 0, 3), (-11, 2, 2))), 26),
        (slide(0, -0.3, ((-17, 1, 3), (-13, -1, 2))), 26),
        (pose(-1.0 * s, along(-1.0), along(-1.5), -0.15 * s, (5, 12 * s), along(-10, (-1, -4 * s)),
              ((near_hip, along(11, near_hip)), (far_hip, along(4, (2, -2 * s)))),
              ((-18, 1, 2), (10, 0, 2), (12, 2, 1))), 28),                                          # brake: dust at the foot
        (pose(1.0 * s, along(1.5), along(1.0), 0.1 * s, (4, 11 * s), (2, -11 * s),
              ((near_hip, along(8, near_hip)), (far_hip, along(-2, far_hip))), ((11, 1, 2),)), 30),  # up over it
        (blend(pose(0.5 * s, along(0.5), along(0.5), 0.0, (3, 10 * s), (2, -10 * s)), base, 0.4), 28),
        (blend(pose(0.5 * s, along(0.5), along(0.5), 0.0, (3, 10 * s), (2, -10 * s)), base, 0.8), 28),
    ]
    assert sum(ms for _, ms in frames) == round(SPIN_TIME * 1000)
    return frames


def spin_motion(s):
    """The slide's way through the world (motion_for): t seconds in -> ((x, y), facing), from facing +x."""
    tx, ty = math.sin(SPIN_ANGLE), math.cos(SPIN_ANGLE) * s

    def at(t):
        x = min(t / SPIN_TIME, 1.0)
        gone = sum(pace(x * (k + 0.5) / 40) for k in range(40)) / 40 * x * SPIN_TIME * SPIN_SPEED
        return (tx * gone, ty * gone), 0.0
    return at


def motion_for(name):
    """How the body goes through the world in an animation: t seconds in -> ((x, y), facing), from facing +x at the
    start; None: it stays put. Only for what trails behind him (the headband's tails)."""
    if '_spin_' in name:
        return spin_motion(1 if name.endswith('r') else -1)
    if name.startswith('dash_') or '_dash_' in name:
        dx, dy = {'f': (1, 0), 'b': (-1, 0), 'l': (0, -1), 'r': (0, 1)}[name[-1]]
        return lambda t: ((225.0 * dx * t, 225.0 * dy * t), 0.0)  # Player.DashSpeed
    if name.endswith('walk'):
        return lambda t: ((WALK_SPEED * t, 0.0), 0.0)
    return None


def dodge_animations():
    """The dodger's own: the slide aside, each way, with whatever is in hand."""
    A = {}
    for way in 'lr':
        A['dash_spin_' + way] = spin({}, way)
        A['gun_dash_spin_' + way] = spin(GUN, way, free_right=False)
        A['bat_dash_spin_' + way] = spin(bat_pose(0), way, free_right=False)
        A['knife_dash_spin_' + way] = spin(KNIFE_REST, way, free_right=False)
        A['katana_dash_spin_' + way] = spin(katana_pose(0), way, free_right=False)
    return A


def barrier_cast(base, free_right=True):
    """Raising the barrier (Player, 0.27 s, timed to its bubble in art/barrier): the hands pull in to the
    chest, then fling out to the sides as the bubble pops up, and ease back. A weapon hand keeps its grip."""
    def pose(shear, body, head, rh, lh):
        p = dict(base, shear=shear, body=body, head=head, lh=lh)
        if free_right:
            p['rh'] = rh
        return p
    gather = pose(-1.0, (-1, 0), (-1, 0), (4, 4), (4, -4))
    push = pose(1.5, (1, 0), (1.5, 0), (6, 13), (6, -13))
    hold = pose(0.5, (0.5, 0), (0.5, 0), (4, 12), (4, -12))
    return [(blend(base, gather, 0.5), 25), (gather, 40), (blend(gather, push, 0.5), 20), (push, 60),
            (blend(push, hold, 0.5), 40), (hold, 45), (blend(hold, base, 0.5), 40)]


def blink_land(base, free_right=True):
    """Materializing out of a blink (Player, 0.25 s, timed to art/blink in): lands low in a split brace,
    momentum leaning forward, face clear, then rises cleanly into ready stance. A weapon hand keeps its grip."""
    def pose(shear, body, head, rh, lh, legs=None):
        p = dict(base, shear=shear, body=body, head=head, lh=lh, legs=legs)
        if free_right:
            p['rh'] = rh
        return p
    snap = pose(2.4, (2.2, 0), (2.6, 0), (-5, 11), (-5, -11), (((-1, 4), (9, 6)), ((-1, -4), (-9, -6))))
    brace = pose(1.6, (1.2, 0), (1.4, 0), (4, 12), (4, -12), (((-1, 4), (10, 6)), ((-1, -4), (-7, -5))))
    rise = pose(0.6, (0.4, 0), (0.5, 0), (3, 11), (3, -11), (((-1, 4), (5, 5)), ((-1, -4), (-3, -5))))
    return [(snap, 35), (blend(snap, brace, 0.5), 30), (brace, 50), (blend(brace, rise, 0.5), 35),
            (rise, 40), (blend(rise, base, 0.5), 35), (blend(rise, base, 0.85), 25)]


def player_animations():
    """The player's own skill poses (barrier and blink), with whatever is in hand."""
    A = {'barrier': barrier_cast({}),
         'gun_barrier': barrier_cast(GUN, free_right=False),
         'bat_barrier': barrier_cast(bat_pose(0), free_right=False),
         'knife_barrier': barrier_cast(KNIFE_REST, free_right=False),
         'katana_barrier': barrier_cast(katana_pose(0), free_right=False),
         'blink': blink_land({}),
         'gun_blink': blink_land(GUN, free_right=False),
         'bat_blink': blink_land(bat_pose(0), free_right=False),
         'knife_blink': blink_land(KNIFE_REST, free_right=False),
         'katana_blink': blink_land(katana_pose(0), free_right=False)}
    return A


def animations():
    A = {}
    fists = {}
    gun = GUN
    bat_rest = bat_pose(0)
    knife_rest = KNIFE_REST
    katana_rest = katana_pose(0)

    # holding nothing / a gun / a bat / a knife / a katana: standing and walking
    A['idle'] = breathe(fists)
    A['walk'] = walk_cycle(fists)
    A['gun_idle'] = breathe(gun)
    A['gun_walk'] = walk_cycle(gun, shear=1.0, free_right=False)
    A['bat_idle'] = breathe(bat_rest)
    A['bat_walk'] = walk_cycle(bat_rest, shear=1.0, free_left=False, free_right=False,
                               bob=lambda p, s: p.update(bat_pose(0.0 - 0.03 * s)))
    A['knife_idle'] = breathe(knife_rest)
    A['knife_walk'] = walk_cycle(knife_rest, free_right=False)
    A['katana_idle'] = breathe(katana_rest)
    A['katana_walk'] = walk_cycle(katana_rest, shear=1.0, free_left=False, free_right=False,
                                  bob=lambda p, s: p.update(katana_pose(0.0 - 0.025 * s)))
    for way in 'fblr':  # the dash, each way he can go from where he aims
        A['dash_' + way] = dash(fists, way)
        A['gun_dash_' + way] = dash(gun, way, free_right=False)
        A['bat_dash_' + way] = dash(bat_rest, way, free_right=False)
        A['knife_dash_' + way] = dash(knife_rest, way, free_right=False)
        A['katana_dash_' + way] = dash(katana_rest, way, free_right=False)

    # attacks: short wind-up, smears on the fast part, a held follow-through, a quick recovery
    A['punch'] = [(fists, 20), ({'rh': (-3, 10.5), 'shear': -1.0}, 30), ({'rh': (15, 3), 'shear': 2.0}, 40),
                  ({'rh': (15, 3), 'shear': 2.0, 'smear': None}, 40), ({'rh': (14, 3.5), 'shear': 1.5}, 40),
                  ({'rh': (7, 8), 'shear': 0.5}, 30), (fists, 30)]
    bat = []
    for e, ms, sm in ((0.0, 20, None), (-0.06, 30, None), (0.22, 20, (0.0, 0.22)), (0.45, 20, (0.15, 0.45)),
                      (0.62, 20, (0.35, 0.62)), (0.8, 25, (0.55, 0.8)), (0.95, 30, None)):
        p = bat_pose(e)
        p['shear'] = 2.0 * math.sin(math.pi * max(0, e))
        if sm:
            p['smear'] = smear_for('bat', *sm)
        bat.append((p, ms))
    lift = bat_pose(0.5, lift=0.55)
    lift.update({'rh': (2, 3), 'lh': (2, -1), 'wpos': (2, 2), 'wang': math.radians(170)})
    bat += [(lift, 30), (bat_rest, 30)]
    A['bat_swing'] = bat
    knife = []
    for e, ms, sm in ((0.0, 15, None), (-0.08, 20, None), (0.25, 15, (0.0, 0.25)), (0.5, 15, (0.2, 0.5)),
                      (0.75, 15, (0.45, 0.75)), (0.95, 20, None)):
        p = knife_pose(e)
        if sm:
            p['smear'] = smear_for('knife', *sm)
        p['shear'] = 1.5 * math.sin(math.pi * max(0, e))
        knife.append((p, ms))
    knife += [(blend(knife_pose(0.95), knife_rest, 0.5), 25), (knife_rest, 25)]
    A['knife_swing'] = knife
    A['katana_swing'], A['katana_swing_2'], A['katana_swing_3'] = katana_combo()

    # throw, pick up, push a door (left or right side)
    A['throw'] = [({'rh': (-4, 11), 'shear': -1.0}, 40), ({'rh': (3, 7), 'shear': 0.5}, 40),
                  ({'rh': (16, 2), 'shear': 2.0}, 60), ({'rh': (15, 3), 'shear': 1.5}, 60), ({'rh': (6, 9)}, 50)]
    A['pickup'] = [({'rh': (6, 9), 'body': (0.5, 0)}, 40), ({'rh': (12, 6), 'body': (1, 0), 'head': (1, 0)}, 70),
                   ({'rh': (11, 7), 'body': (1, 0), 'head': (1, 0)}, 50), ({'rh': (5, 9.5)}, 40)]
    A['push_r'] = [({'rh': (6, 12), 'shear': -0.5}, 50), ({'rh': (9, 13), 'shear': -1.0, 'body': (0, 0.5)}, 110),
                   ({'rh': (8, 12.5), 'shear': -1.0}, 90), ({'rh': (4, 11)}, 50)]
    A['push_l'] = [({'lh': (6, -12), 'shear': 0.5}, 50), ({'lh': (9, -13), 'shear': 1.0, 'body': (0, -0.5)}, 110),
                   ({'lh': (8, -12.5), 'shear': 1.0}, 90), ({'lh': (4, -11)}, 50)]

    # finishing a downed enemy (the player kneels on him; the camera sees the back of the player)
    A['fin_fists'] = [({'rh': (-2, 9), 'shear': -1.0}, 30), ({'rh': (13, 2), 'shear': 1.5}, 40),
                      ({'rh': (12, 2.5), 'shear': 1.0}, 60), ({'rh': (4, 8)}, 70)]
    up = bat_pose(0.0)
    up.update({'rh': (1, 4), 'lh': (1, 1), 'wpos': (1, 3), 'wang': math.radians(180), 'wlen': 0.45})
    down = {'rh': (10, 2), 'lh': (8, -1), 'weapon': 'bat', 'wpos': (10, 1), 'wang': 0.0, 'shear': 1.5}
    A['fin_bat'] = [(up, 40), ({**down, 'wpos': (8, 1), 'smear': ((0, 0), 22, 25, -40, 0)}, 30), (down, 70),
                    (blend(down, up, 0.5), 60)]
    grab = {'lh': (12, -3), 'rh': (6, 10), 'weapon': 'knife', 'wpos': (6, 10), 'wang': math.radians(30)}
    cut = {'lh': (12, -3), 'rh': (11, -2), 'weapon': 'knife', 'wpos': (11, -2), 'wang': math.radians(-80),
           'smear': ((10, 0), 5, 7, 60, -80), 'shear': 1.0, 'hands_top': True}
    A['fin_knife'] = [(grab, 120), ({**grab, 'rh': (9, 9), 'wpos': (9, 9)}, 120), ({**grab, 'rh': (12, 6), 'wpos': (12, 6), 'wang': math.radians(-20)}, 120),
                      (blend(grab, cut, 0.6), 80), (cut, 160), ({**cut, 'smear': None}, 180)]
    # Katana downed finisher (16 frames, 780 ms): two-handed raise, sharp downward plunge, clean draw-out
    k_raise = {'rh': (3, 4), 'lh': (1, -1), 'weapon': 'katana', 'wpos': (3, 4), 'wang': math.radians(175), 'wlen': 0.55, 'shear': -1.0}
    k_plunge = {'rh': (11, 2), 'lh': (8, -2), 'weapon': 'katana', 'wpos': (11, 2), 'wang': math.radians(-10), 'wlen': 0.95, 'shear': 2.0, 'hands_top': True}
    k_draw = {'rh': (9, -8), 'lh': (6, -10), 'weapon': 'katana', 'wpos': (9, -8), 'wang': math.radians(-75), 'wlen': 1.0, 'shear': 1.2, 'hands_top': True}
    A['fin_katana'] = [
        (blend(katana_rest, k_raise, 0.35), 45), (blend(katana_rest, k_raise, 0.7), 45),
        (k_raise, 60), ({**k_raise, 'body': (-1, 0), 'wlen': 0.45}, 60),
        (blend(k_raise, k_plunge, 0.4), 35), (blend(k_raise, k_plunge, 0.75), 35),
        ({**k_plunge, 'smear': katana_smear(50, -30, 18, 26, (4, 0), KATANA_WARM)}, 45),
        (k_plunge, 80), ({**k_plunge, 'body': (1, 0)}, 60),
        (blend(k_plunge, k_draw, 0.35), 40),
        ({**blend(k_plunge, k_draw, 0.7), 'smear': katana_smear(10, -80, 16, 24, (6, 0), KATANA_HOT)}, 40),
        (k_draw, 65), ({**k_draw, 'smear': None}, 50),
        (blend(k_draw, katana_rest, 0.4), 40), (blend(k_draw, katana_rest, 0.75), 40), (katana_rest, 40),
    ]
    hold = {'rh': (12, 4), 'lh': (12, -4), 'hands_top': True}
    A['choke'] = [(hold, 90), ({**hold, 'shear': 1.0, 'rh': (12, 5)}, 90), (hold, 90), ({**hold, 'shear': -1.0, 'lh': (12, -5)}, 90)]

    # human shield: he's held 12 px ahead, the left arm locked across his neck; whatever is in the right
    # hand stays there (a one-handed gun out front). The snap: both hands to his head, a sharp twist.
    neck = {'lh': (12, 4), 'hands_top': True}
    A['shield'] = breathe({**neck, 'rh': (11, -6)})
    A['gun_shield'] = breathe({**neck, 'rh': (15, 11)})  # the gun hand past his right shoulder (Player.ShieldGunHand)
    A['bat_shield'] = breathe({**bat_rest, **neck})
    A['knife_shield'] = breathe({**knife_rest, **neck})
    A['katana_shield'] = breathe({**katana_rest, **neck})
    grip = {'lh': (13, -4), 'rh': (13, 4), 'hands_top': True}
    twist = {'lh': (15, -1), 'rh': (11, 3), 'shear': 1.5, 'hands_top': True}
    A['snap'] = [(grip, 60), (blend(grip, twist, 0.5), 40), (twist, 60), ({**twist, 'lh': (15, 0), 'rh': (10, 2), 'shear': 1.0}, 140)]
    # picking him up off the floor (Player.LiftTime): reach down, grip, pull him up, lock the arm round his neck
    reach = {'rh': (14, 6), 'lh': (14, -6), 'body': (1, 0), 'head': (1.5, 0), 'shear': 1.0, 'hands_top': True}
    pull = {'rh': (10, 5), 'lh': (11, -3), 'body': (0.5, 0), 'shear': 0.5, 'hands_top': True}
    # shoving him away (Player.ThrowShield): both hands into his back, a hard push, back to rest
    A['shove'] = [({'rh': (11, 6), 'lh': (11, -6), 'hands_top': True}, 40),
                  ({'rh': (18, 5), 'lh': (18, -5), 'shear': 2.0, 'body': (1, 0), 'hands_top': True}, 60),
                  ({'rh': (16, 5), 'lh': (16, -5), 'shear': 1.0, 'hands_top': True}, 70), ({'rh': (6, 9), 'lh': (6, -9)}, 60)]
    A['shield_grab'] = [(reach, 60), ({**reach, 'rh': (12, 5), 'lh': (12, -5), 'shear': 1.5}, 60), (pull, 60),
                        ({**neck, 'rh': (11, 7)}, 70)]
    # the enemy held up as one: arms pinned to his sides, squirming a little
    held = {'rh': (-1, 9.5), 'lh': (-1, -9.5), 'head': (0.5, 0)}
    A['held'] = [(held, 400), ({**held, 'shear': 0.8, 'rh': (0, 10)}, 250), (held, 400), ({**held, 'shear': -0.8, 'lh': (0, -10)}, 250)]
    leg = lambda f: ((-2, 4), f)
    A['kick'] = [({'legs': (leg((-6, 6)),), 'shear': -1.0}, 40), ({'legs': (leg((16, 3)),), 'shear': 2.0}, 50),
                 ({'legs': (leg((15, 3)),), 'shear': 1.5}, 70), ({'legs': (leg((4, 5)),)}, 60)]

    # enemies' idle poses for level design
    cig_side = ('cig', (2, 12), 0.4)
    smoke = [({'items': (cig_side,)}, 700), ({'rh': (5, 8), 'items': (('cig', (6, 9), -0.6),)}, 100),
             ({'rh': (8, 4), 'items': (('cig', (9, 4), -1.2),), 'hands_top': True}, 100),
             ({'rh': (9, 2), 'items': (('cig', (10, 2), -1.4),), 'hands_top': True}, 600),
             ({'rh': (6, 7), 'items': (('cig', (7, 7), -0.6),)}, 100), ({'items': (cig_side, ('puff', (11, 0), 1))}, 200),
             ({'items': (cig_side, ('puff', (14, -1), 2))}, 220), ({'items': (cig_side, ('puff', (17, -2), 2))}, 240),
             ({'items': (cig_side, ('puff', (20, -3), 1))}, 260), ({'items': (cig_side,)}, 900)]
    A['smoke'] = smoke
    phone = {'lh': (3, -6), 'items': (('phone', (4, -6)),), 'hands_top': True}
    A['phone'] = [(phone, 600), ({**phone, 'head': (0, -0.5)}, 400), (phone, 500), ({**phone, 'rh': (7, 11)}, 300),
                  ({**phone, 'rh': (9, 10)}, 300), ({**phone, 'rh': (6, 11)}, 300), (phone, 700), ({**phone, 'head': (0.5, 0)}, 400)]
    hide = {'body': (-1, 0), 'head': (-1, 0), 'rh': (5, 6), 'lh': (5, -6), 'shear': 0.0}
    A['hide'] = [(hide, 900), ({**hide, 'head': (-0.5, 0)}, 700)]
    sit_legs = (((-1, 4), (11, 5)), ((-1, -4), (11, -5)))
    sit = {'legs': sit_legs, 'rh': (6, 7), 'lh': (6, -7)}
    A['sit'] = breathe(sit)
    lean = {'shear': 2.0, 'body': (-1, 0), 'rh': (4, -3), 'lh': (4, 3), 'turn': 0.2}
    A['lean'] = breathe(lean)
    talk = {}
    # drinking a beer: the bottle down at his side, up to his mouth, head back for a swig, down again
    # drinking a beer: the bottle in his hand at his side, up with its neck to his mouth, head back for a swig, down
    low = ('bottle', (-1, 11.5), 0.15)                 # gripped round the body, the neck pointing forward
    up = lambda hand, bottom, head=(0, 0): {'rh': hand, 'head': head, 'hands_top': True,
                                            'items': (('bottle', bottom, math.atan2(1 - bottom[1], 3 - bottom[0])),)}
    A['drink'] = [({'rh': (2, 11), 'items': (low,)}, 900),
                  ({'rh': (6, 10), 'items': (('bottle', (4, 13), -0.9),)}, 100),
                  (up((9, 8), (12, 10)), 100),
                  (up((10, 4), (14, 6), head=(-0.8, 0)), 250),                       # the swig, head back
                  (up((10, 3.5), (14, 5), head=(-1.0, 0.3)), 450),
                  (up((9, 8), (12, 10)), 100),
                  ({'rh': (6, 10), 'items': (('bottle', (4, 13), -0.9),)}, 100),
                  ({'rh': (2, 11), 'items': (low,)}, 700),
                  ({'rh': (2, 11), 'lh': (5, -8), 'items': (low,)}, 300)]  # wipes his mouth
    # peeing: hands at his fly, head down, swaying a little; a stream out ahead and a puddle where it lands
    pee = {'rh': (6, 2), 'lh': (6, -2), 'head': (0.8, 0), 'hands_top': True}
    A['pee'] = [({**pee, 'items': (('stream', (18, 0), 3),)}, 300), ({**pee, 'items': (('stream', (18, 1), 3),)}, 300),
                ({**pee, 'shear': 0.6, 'items': (('stream', (19, 1), 3),)}, 300), ({**pee, 'items': (('stream', (18, 0), 3),)}, 300),
                ({**pee, 'shear': -0.6, 'head': (0.8, -0.4), 'items': (('stream', (18, -1), 3),)}, 400),
                ({**pee, 'items': (('stream', (18, 0), 3),)}, 300)]
    A['talk'] = [(talk, 500), ({'rh': (6, 11)}, 150), ({'rh': (10, 9)}, 300), ({'rh': (8, 10), 'head': (0.5, 0)}, 200),
                 ({'rh': (11, 8)}, 300), ({'rh': (5, 11)}, 200), (talk, 400), ({'head': (0.5, 0)}, 300)]
    # getting up out of those when something alerts him: short enough to finish inside his reaction time
    A['sit_up'] = [({'legs': sit_legs, 'rh': (9, 7), 'lh': (9, -7), 'shear': 1.5, 'body': (1, 0), 'head': (1.5, 0)}, 60),
                   ({'legs': (((-1, 4), (6, 5)), ((-1, -4), (6, -5))), 'rh': (7, 8), 'lh': (7, -8), 'shear': 1.0,
                     'body': (1, 0), 'head': (1, 0)}, 60),
                   ({'legs': (((-1, 4), (2, 5)), ((-1, -4), (2, -5))), 'rh': (3, 10), 'lh': (3, -10), 'shear': 0.5,
                     'body': (0.5, 0)}, 60),
                   (fists, 60)]
    A['hide_up'] = [(blend(hide, fists, 0.35), 60), (blend(hide, fists, 0.75), 60), (fists, 40)]
    A['lean_off'] = [({'shear': 1.0, 'body': (0.5, 0), 'rh': (6, 2), 'lh': (6, -2), 'turn': 0.1}, 60),
                     ({'shear': 0.5, 'body': (1, 0), 'rh': (3, 9), 'lh': (3, -9)}, 60), (fists, 60)]
    # looking around an empty spot (an enemy who lost you, a wanderer between walks), with whatever is in hand
    A['look'] = look_around(fists, ('lh', 'rh'))
    A['gun_look'] = look_around(gun, ('lh',))
    A['bat_look'] = look_around(bat_rest, ())
    A['knife_look'] = look_around(knife_rest, ('lh',))
    A['katana_look'] = look_around(katana_rest, ())

    return A


def lying_animations():
    L = {}
    # knocked down along the hit, head first: jerked forward, tipping, in the air with the arms out, hitting the
    # floor stretched out (held), a bounce, then face down, the pose he stays in. ~0.33 s, played while he slides
    L['fall'] = [('knocked', 40), ('tipping', 40),
                 (dict(face_down=True, torso_len=11, head_x=8, legs=((-5, 3.5, -12, 4), (-5, -3.5, -12, -4)), hands=((11, 11), (11, -11)), back=False), 40),
                 (dict(face_down=True, torso_len=14, head_x=11, legs=((-7, 3.5, -17, 4.5), (-7, -3.5, -17, -4.5)), hands=((14, 12), (14, -12)), back=False), 40),
                 (dict(face_down=True, torso_len=17, head_x=13, legs=((-8, 3.5, -21, 6), (-8, -3.5, -21, -6)), hands=((16, 14), (16, -14)), back=False), 80),
                 (dict(face_down=True, torso_len=15, head_x=12, legs=((-7, 3.5, -19, 5), (-7, -3.5, -19, -5)), hands=((12, 13), (12, -13)), back=False), 50),
                 ('dead_face_slid', 40), ('dead_face', 40)]
    # getting up from face down: hands under the shoulders, push up, knees pulled in, kneel, crouch, rising
    # (then standing takes over). Character starts it early enough to end as the down time runs out
    L['getup'] = [('dead_face', 70),
                  (dict(face_down=True, torso_len=15, head_x=11, legs=((-7, 3.5, -19, 4.5), (-7, -3.5, -19, -4.5)), hands=((8, 10), (8, -10)), back=False), 70),
                  (dict(face_down=True, torso_len=12, head_x=9, legs=((-6, 3.5, -18, 4), (-6, -3.5, -18, -4)), hands=((6, 10), (6, -10)), back=False), 70),
                  (dict(face_down=True, torso_len=11, head_x=8, legs=((-5, 3.5, -12, 6), (-5, -3.5, -11, -5)), hands=((6, 10), (6, -10)), back=False), 60),
                  ('kneel', 70), ('crouch', 70), ('rising', 60)]
    # knocked into a wall: sitting slumped against it (the wall behind, -x)
    L['slump'] = [('slump', 500), ('slump2', 500)]
    L['slump_getup'] = [('slump_up1', 90), ('slump_up2', 90), ('crouch', 80)]
    L['dead_lean'] = [('dead_lean', 1000)]
    # thrown into a wall: flat against it, arms flung out, then sliding down it into a heap
    L['splat'] = [('splat', 70), ('splat_slide1', 90), ('splat_slide2', 100), ('dead_wall', 1000)]
    L['dead'] = [(0, 1000), (1, 1000), (2, 1000),
                 # sprawled on the back: arms flung up, legs wide
                 (dict(torso_len=16, head_x=12, legs=((-8, 3.5, -19, 11), (-8, -3.5, -18, -12)), hands=((15, 13), (14, -15))), 1000),
                 # crumpled face down: one knee drawn up, an arm under the body
                 (dict(torso_len=15, head_x=11, legs=((-7, 3.5, -12, 11), (-7, -3.5, -19, -3)), hands=((3, 4), (9, -13)), back=False), 1000)]
    return L


# standing-type frames used while on the floor or getting up (rendered like standing, shown on the lying layer)
FLOOR_POSES = {
    'knocked': {'body': (1.5, 0), 'head': (3, 0), 'rh': (-3, 11), 'lh': (-3, -11)},
    'tipping': {'legs': (((-2, 4), (-8, 4)), ((-2, -4), (-8, -4))), 'body': (3, 0), 'head': (6, 0), 'rh': (2, 12), 'lh': (2, -12)},
    'rising': {'legs': (((-1, 4), (-3, 5)), ((-1, -4), (-3, -5))), 'body': (-0.25, 0)},
    'kneel': {'legs': (((-3, 4), (-11, 4)), ((-3, -4), (-11, -4))), 'body': (-0.5, 0)},
    'crouch': {'legs': (((-2, 4), (-6, 5)), ((-2, -4), (-6, -5))), 'body': (-0.5, 0), 'rh': (2, 10), 'lh': (2, -10)},
    'slump': {'legs': (((0, 4), (14, 5)), ((0, -4), (14, -5))), 'rh': (4, 11), 'lh': (3, -11), 'head': (1.5, 1.5), 'turn': 0.35},
    'slump2': {'legs': (((0, 4), (14, 5)), ((0, -4), (14, -5))), 'rh': (4, 11), 'lh': (3, -11.5), 'head': (1.5, 2.0), 'turn': 0.45},
    'slump_up1': {'legs': (((0, 4), (8, 5)), ((0, -4), (8, -5))), 'rh': (-2, 11), 'lh': (-2, -11), 'head': (1, 1), 'turn': 0.2},
    'slump_up2': {'legs': (((-1, 4), (3, 5)), ((-1, -4), (3, -5))), 'rh': (-1, 11), 'lh': (-1, -11), 'body': (-0.5, 0)},
    'dead_lean': {'legs': (((0, 4), (14, 6)), ((0, -4), (13, -6))), 'rh': (7, 13), 'lh': (5, -13), 'head': (2.5, 3), 'turn': 0.8},
    'splat': {'rh': (-2, 13), 'lh': (-2, -13), 'body': (-1.5, 0), 'head': (-1.5, 0)},
    'splat_slide1': {'legs': (((0, 4), (6, 6)), ((0, -4), (6, -6))), 'rh': (-1, 12.5), 'lh': (-1, -12.5), 'head': (0, 0.5)},
    'splat_slide2': {'legs': (((0, 4), (11, 6)), ((0, -4), (11, -6))), 'rh': (1, 12), 'lh': (0, -12), 'head': (1, 1.5), 'turn': 0.3},
    'dead_wall': {'legs': (((0, 4), (12, 9)), ((0, -4), (13, -3))), 'rh': (6, 13), 'lh': (-1, -12), 'body': (0, 1), 'head': (2.5, 4), 'turn': 1.0},
}


def shifted(canvas, dx):
    out = blank()
    for y in range(SIZE):
        for x in range(SIZE):
            if canvas[y][x][3] and 0 <= x + dx < SIZE:
                out[y][x + dx] = canvas[y][x]
    return out


def lying_frame(ch, spec):
    """Frames on the lying layer, which sits 3 px ahead of the body (like the old corpse sprite)."""
    if isinstance(spec, int):
        return corpse(ch, spec)
    if spec == 'dead_face':
        return corpse(ch, 1)
    if spec == 'dead_face_slid':
        return shifted(corpse(ch, 1), 1)
    if isinstance(spec, str):
        return shifted(render(ch, FLOOR_POSES[spec]), -3)
    if spec.get('face_down'):
        spec = {k: v for k, v in spec.items() if k != 'face_down'}
        return face_down_head(ch, lying(ch, **spec), spec['head_x'])
    return lying(ch, **spec)


def face_down_head(ch, canvas, head_x):
    """Swaps lying()'s plain hair blob for the hand-drawn head of the face-down corpse, moved to head_x."""
    hair = [(x, y) for (x, y), c in ch.corpses[1].items() if c[:3] == ch.hair[:3]]
    cx, cy = sum(x for x, _ in hair) / len(hair), sum(y for _, y in hair) / len(hair)
    dx = round(head_x - cx)
    out = [row[:] for row in canvas]
    for (x, y), c in ch.corpses[1].items():
        if math.dist((x, y), (cx, cy)) <= 5.8 and 0 <= C + x + dx < SIZE:
            out[C + y][C + x + dx] = c
    return out
