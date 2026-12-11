"""Draws the props that move, as frame strips side by side (props/<name>_frames.png), in the same style as
build.py: the aquarium (fish swim, bubbles rise, the surface shimmers), the TV (its picture changes colour
with a burst of static between), the jukebox (its lights chase round), the arcade machine (its attract
screen scrolls), the floor lamp (on, dim, off: Prop.Flicker picks them for a dying bulb), the hot tub,
server racks, the vending machine, the DJ booth, speakers and the fireplace.
Each prop's scene says how many frames (Sprite hframes) and its light per frame (Prop.FrameLight).

    uv run --with pillow python tools/props/animated.py            all of them
    uv run --with pillow python tools/props/animated.py aquarium   just these
"""
import math, os, sys
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from synthkit import *
from build import grain, PROJECT, WOOD


def strip(frames):
    w, h = frames[0].im.size
    out = Image.new('RGBA', (w * len(frames), h))
    for i, p in enumerate(frames):
        out.alpha_composite(p.im, (i * w, 0))
    return out


def aquarium(f, n=72):
    """72 frames that loop with no seam: every movement repeats a whole number of times in the loop.
    Fish glide on a smooth back-and-forth (slowing to turn at each end), bubbles rise on their own
    rhythms, the shimmer on the surface drifts along."""
    p = P(34, 14, 3)
    p.box(0, 0, 34, 14, D0, D2, INK)
    p.grad(2, 2, 30, 10, [CY3, C('#185a9a'), C('#1e2f78'), D2])
    for x in range(2, 32):                                                  # gravel
        if (x * 7) % 5 < 2:
            p.set(x, 11, PU1)
    for x in range(2, 32):                                                  # the surface shimmer drifts right
        k = (x + f // 2) % 9
        if k in (0, 1, 2):
            p.set(x, 2, CY2 if k == 1 else CY1)
    sway = 1 if (f // 6) % 2 else 0                                         # the weed sways
    p.ellipse(8, 8, 2, 2.5, MG2); p.set(8 + sway, 6, MG); p.set(7, 8, HP1)   # coral
    p.ellipse(25, 9, 1.5, 2, PU2); p.set(25 - sway, 8, PU3)
    # (left end, swim span, depth, colour, laps in the loop, phase)
    for x0, span, y, c, laps, ph in ((4, 22, 5, YEL, 1, 0.0), (8, 18, 7, HP2, 2, 0.35), (12, 16, 4, CY2, 1, 0.6),
                                     (6, 10, 9, CY1, 3, 0.2)):
        a = 2 * math.pi * (laps * f / n + ph)
        x = round(x0 + span * (0.5 - 0.5 * math.cos(a)))
        d = 1 if math.sin(a) >= 0 else -1                                   # facing the way it's going
        bob = round(0.6 * math.sin(2 * math.pi * (4 * f / n + ph)))
        p.set(x + d, y + bob, c); p.set(x, y + bob, c); p.set(x - d, y + bob, mix(c, D0, 0.45))
    for bx, period, lag, c in ((29, 24, 0, WHT), (30, 18, 7, CY2), (28, 36, 20, CY2)):   # bubbles from the stone
        t = ((f + lag) % period) / period
        y = 10 - t * 9
        if y > 2:
            p.set(bx + (1 if int(y) % 3 == 0 else 0), y, c)
    p.rect(1, 1, 32, 1, CY1)                                                # the lid's light
    p.glow([CY1], 2, 70); p.underglow(CY1, 2, 55)
    return p


TV_PICTURES = [CY1, HP1, YEL, PU3, MGL]

def tv(f):
    """A big flat TV on a low cabinet; the screen faces down into the room. A picture holds 10 frames,
    then 2 frames of static before the next."""
    p = P(44, 18, 2)
    grain(p, 0, 6, 44, 12); p.frame(0, 6, 44, 12)                            # the cabinet
    p.line(15, 7, 15, 16, WD0); p.line(29, 7, 29, 16, WD0)                    # its three doors
    for x in (8, 22, 36):
        p.set(x, 13, CH[2])
    p.box(2, 0, 40, 7, D0, D1, INK)                                         # the TV, seen from above
    p.rect(4, 2, 36, 2, D1); p.set(21, 2, CH[3]); p.set(22, 2, CH[3])         # its back and the stand
    pic, k = divmod(f, 12)
    if k < 10:
        c = TV_PICTURES[pic % len(TV_PICTURES)]
        for x in range(3, 41):
            p.set(x, 6, mix(c, WHT, 0.35) if (x + k) % 13 == 0 else c)      # the screen's lit edge
            p.set(x, 5, mix(c, D0, 0.55))
    else:
        for x in range(3, 41):
            p.set(x, 6, [WHT, SOFT2, D3, CH[2]][(x * 7 + k * 3 + x * x) % 4])
            p.set(x, 5, [D3, CH[3], D1][(x * 5 + k) % 3])
    p.box(31, 9, 10, 5, D0, D2, INK); p.set(32, 11, HP1 if f % 6 < 3 else HP4)  # a console, its light blinking
    p.rect(4, 10, 7, 3, CH[3]); p.rect(5, 11, 5, 1, CH[1])                    # remote
    p.rim(only=WOOD)
    return p


JUKE = [MGL, CY1, YEL, HP1]

def jukebox(f):
    """8 frames: the dome's colours roll down and the two light bands chase round."""
    p = P(20, 16, 3)
    p.ellipse(10, 6, 9.5, 6.5, INK); p.rect(0, 6, 20, 10, INK)
    shape = lambda x, y: (((x + 0.5 - 10) / 8.5) ** 2 + ((y + 0.5 - 6) / 5.5) ** 2 <= 1) or (y >= 6 and 1 <= x < 19 and y < 15)
    stops = [SUN[1], SUN[3], SUN[4], SUN[5], PU1]
    roll = f % 4
    p.grad(1, 1, 18, 14, stops[roll:] + stops[:roll], mask=shape)
    p.ellipse(10, 6, 6.5, 3.5, CH[1]); p.ellipse(10, 6.5, 5, 2.5, CY4); p.line(6, 6, 14, 6, CH[2])
    p.set(7 + (f % 7), 6, CH[0])                                              # the record turning under the glass
    p.rect(3, 12, 14, 2, D0)
    for x in range(3, 17, 2):
        p.set(x, 12, CH[1] if (x // 2 + f) % 4 == 0 else CH[3])
    for x in range(1, 19):
        p.set(x, 10, JUKE[(x // 3 + f) % 4]); p.set(x, 11, JUKE[(x // 3 + f + 2) % 4])
    p.glow(JUKE, 2, 110); p.bloom(JUKE, 1.5, 0.35)
    return p


def arcade(f):
    """8 frames: the attract screen's grid scrolls toward you under the sun, a star twinkles."""
    p = P(16, 20, 3)
    p.rect(0, 0, 16, 20, D0); p.frame(0, 0, 16, 20)
    p.rect(1, 4, 1, 15, MG2); p.rect(14, 4, 1, 15, MG2)                      # side art
    p.grad(1, 1, 14, 3, SUN[:5] if f % 4 < 2 else SUN[1:6])                  # backlit marquee, pulsing
    p.rect(2, 5, 12, 8, INK)
    p.grad(3, 6, 10, 3, [C('#2a0b4a'), C('#6d2aa8')])
    p.disc(8, 9, 2.5, SUN[1]); p.rect(3, 9, 10, 3, C('#14062a'))
    p.line(3, 9, 12, 9, MG)                                                  # horizon
    for k in range(2):                                                       # grid lines run down the screen
        y = 10 + (f // 2 + k * 2) % 3
        if y <= 11:
            p.line(3, y, 12, y, MG2 if y == 10 else MG)
    p.set(4 + (f // 2) % 3, 11, MG); p.set(11 - (f // 2) % 3, 11, MG)
    if f % 8 < 3:
        p.set(11, 6, WHT)                                                    # a star
    p.chrome(1, 14, 14, 5); p.frame(1, 14, 14, 5, CH[4])
    p.disc(4.5, 16.5, 1.5, HP1); p.set(4, 16, WHT); p.set(8, 16, CY1); p.set(10, 16, YEL); p.set(12, 16, MG)
    p.glow(SUN[:5], 1.5, 80); p.bloom([MG, SUN[1]], 1, 0.3)
    return p


LAMP_SHADE = [C('#f6d9c8'), C('#e9b4a8'), C('#c98591'), C('#8e5470')]          # pleated fabric, warm inside

def floor_lamp(f):
    """A floor lamp seen from above: a round pleated shade, open on top so you look down onto the
    bulb. 0 on (the shade glows warm from inside), 1 dim (the bulb browning out), 2 off."""
    p = P(14, 14, 3)
    lit = (1.0, 0.45, 0.0)[f]
    p.disc(7, 7, 7, INK)
    for y in range(14):                                                     # the shade, pleats running round it
        for x in range(14):
            dx, dy = x + 0.5 - 7, y + 0.5 - 7
            r = math.hypot(dx, dy)
            if 4.5 < r <= 6.2:
                pleat = (int((math.atan2(dy, dx) + math.pi) / (2 * math.pi) * 16)) % 2
                base = LAMP_SHADE[1 + pleat] if lit > 0.3 else mix(LAMP_SHADE[2 + pleat // 2], D2, 0.5)
                rim = 1 - (r - 4.5) / 1.7                                   # lit most at the inner edge
                p.set(x, y, mix(base, C('#fff0dc'), 0.5 * rim * lit) if lit > 0 else base)
    p.ring(7, 7, 4.6, C('#5a3a3a') if lit < 0.3 else mix(C('#8e5470'), C('#ffcf9a'), lit))  # the shade's top rim
    if f == 0:
        p.disc(7, 7, 3.8, C('#ffd9a0')); p.disc(7, 7, 2.6, C('#fff0c8')); p.disc(7, 7, 1.4, WHT)
    elif f == 1:
        p.disc(7, 7, 3.8, C('#6e3c34')); p.disc(7, 7, 2.2, C('#c8743c')); p.disc(7, 7, 1, C('#ffb060'))
    else:
        p.disc(7, 7, 3.8, D1); p.disc(7, 7, 2, C('#3a3446')); p.set(7, 7, DIM)   # the dead bulb
    p.set(7, 3, CH[2])                                                      # the harp's top
    if f == 0:
        p.underglow(C('#ffcf9a'), 2.5, 70)
    return p


def hot_tub(f, n=24):
    """A round hot tub in a tiled surround, 24 frames that loop: bubbles boil up and pop in rings,
    the lit water's ripples run outward."""
    p = P(40, 40, 3)
    p.box(0, 0, 40, 40, CH[1], CH[0], CH[3])                                # the tiled surround
    for k in range(4, 37, 6):
        p.line(k, 1, k, 38, CH[2]); p.line(1, k, 38, k, CH[2])
    p.disc(20, 20, 16.5, INK); p.disc(20, 20, 15.5, CH[3])                  # its rim
    p.disc(20, 20, 14, CY4); p.disc(20, 20, 12, CY3); p.disc(20, 20, 7, C('#3fc8dc'))
    for r0 in (0, 8):                                                       # ripples run out from the jets
        r = 3 + ((f * 0.5 + r0) % 12)
        p.ring(20, 20, r, mix(CY2, CY3, (r - 3) / 12))
    for k in range(9):                                                      # bubbles rise and pop
        a = k * 2.4
        ph = (f + k * 5) % 12
        rr = 4 + (k * 37 % 9)
        x, y = 20 + rr * math.cos(a), 20 + rr * math.sin(a)
        if ph < 6:
            p.set(x, y, WHT if ph > 3 else CY2)
        elif ph < 8:
            p.ring(x, y, 1.2, CY2)
    for a in range(4):                                                      # the jets' lights
        x, y = 20 + 14.6 * math.cos(a * math.pi / 2 + 0.78), 20 + 14.6 * math.sin(a * math.pi / 2 + 0.78)
        p.set(x, y, WHT if (f // 3 + a) % 4 == 0 else CY1)
    p.glow([CY1, C('#3fc8dc')], 2, 70)
    return p


def server_rack(f, n=16):
    """Two server cabinets side by side, seen from above, their fronts facing down: rows of lights that
    blink on their own rhythms, 16 frames that loop."""
    p = P(32, 14, 2)
    for x0 in (0, 16):
        p.box(x0, 0, 16, 14, D1, D2, INK)
        for y in range(2, 10, 2):
            p.line(x0 + 2, y, x0 + 13, y, D0)                               # the vents on top
        p.rect(x0 + 1, 11, 14, 2, D0)                                       # the front edge
        for k in range(6):
            x = x0 + 2 + k * 2
            on = ((k * 5 + x0 + f * (1 + k % 3)) % 7) < 3
            p.set(x, 11, (CY1, HP1, YEL)[k % 3] if on else D3)
            p.set(x + 1, 12, CY1 if (f + k + x0) % 4 == 0 else D2)
    p.glow([CY1, HP1, YEL], 1.5, 80)
    return p


def vending_machine(f, n=8):
    """A drinks machine against the wall, seen from above: its lit front (facing down) hums and the
    selection light runs along it, 8 frames."""
    p = P(24, 14, 3)
    p.box(0, 0, 24, 14, D2, D3, INK)
    p.rect(2, 2, 20, 6, D1); p.rect(3, 3, 18, 1, D3)                        # the top
    p.grad(1, 9, 22, 4, [mix(HP1, WHT, 0.4), HP1, HP3])                     # the lit front
    for k in range(6):
        x = 2 + k * 3 + 1
        p.set(x, 11, YEL if k == f % 6 else (CY1, WHT, YEL)[k % 3] if f % 2 else mix(WHT, HP2, 0.5))
    if f % 8 < 7:
        p.rect(18, 9, 3, 1, WHT)                                            # the coin slot's light, a blink
    p.glow([HP1, mix(HP1, WHT, 0.4)], 2, 95)
    return p


def dj_booth(f, n=8):
    """A DJ desk facing down into the room: two decks with records turning, a mixer whose meters jump,
    and a light bar that chases, 8 frames."""
    p = P(52, 18, 3)
    p.box(0, 4, 52, 14, D1, D3, INK)                                        # the desk
    for k in range(52):                                                     # the light bar along its front
        p.set(k, 16, NEON[(k // 4 + f) % len(NEON)] if 0 < k < 51 else INK)
    for cx in (11, 41):                                                     # the decks
        p.box(cx - 8, 5, 16, 10, CH[3], CH[2], INK)
        p.disc(cx, 10, 4.5, INK); p.ring(cx, 10, 3.5, D3); p.disc(cx, 10, 1.2, HP1)
        a = (f / n) * 2 * math.pi * (1 if cx < 30 else -1)
        p.set(cx + 3 * math.cos(a), 10 + 3 * math.sin(a), CH[1])            # a mark on the record turning
        p.line(cx + 6, 6, cx + 4, 11, CH[1])                                # the tone arm
    p.box(21, 5, 10, 10, D0, D2, INK)                                       # the mixer
    for k, x in enumerate((23, 25, 27, 29)):
        h = (2, 5, 3, 6, 4, 1, 5, 3)[(f + k * 3) % 8]
        for y in range(h):
            p.set(x, 13 - y, YEL if y > 3 else (HP1 if y > 1 else CY1))
    p.rect(14, 0, 24, 4, D0); p.frame(14, 0, 24, 4)                         # a laptop behind
    p.rect(16, 1, 20, 2, mix(CY1, D0, 0.4 if f % 4 else 0.2))
    p.glow(NEON, 1.5, 85)
    return p


def speaker(f, n=4):
    """A big speaker facing up, its cone pumping to the beat, 4 frames."""
    p = P(18, 18, 2)
    p.box(0, 0, 18, 18, D1, D2, INK)
    r = (6.5, 7.2, 6.8, 6.3)[f]
    p.disc(9, 9, 7.6, INK); p.disc(9, 9, r, D3); p.ring(9, 9, r, CH[3])
    p.disc(9, 9, r * 0.55, D2); p.disc(9, 9, 2, CH[3] if f == 1 else D4)
    for x, y in ((2, 2), (15, 2), (2, 15), (15, 15)):
        p.set(x, y, CH[3])
    p.rect(2, 16, 14, 1, MG if f == 1 else MG2)                             # its rim light, flashing on the beat
    return p


FIRE = [C('#fff0b0'), C('#ffd060'), C('#ff9a3a'), C('#e8502a'), C('#8a1e1e')]

def fireplace(f, n=12):
    """A stone fireplace in the wall, the fire facing down into the room: flames lick and the embers
    glow, 12 frames that loop."""
    p = P(44, 16, 3)
    p.box(0, 0, 44, 16, CON1, C('#6a6276'), INK)                            # the stone surround
    for x in range(4, 44, 8):
        p.line(x, 1, x, 4, CON2)
    p.rect(8, 4, 28, 11, INK)                                               # the firebox
    p.grad(9, 5, 26, 10, [C('#2a0f14'), C('#5a1a16'), C('#a8381c')])
    p.rect(11, 12, 22, 2, WD0); p.rect(13, 11, 18, 1, WD1)                  # the logs
    for k in range(13):                                                     # flames, each on its own rhythm
        x = 11 + k * 1.7
        h = 3 + 3 * (0.5 + 0.5 * math.sin(2 * math.pi * (f / n * (1 + k % 3) + k * 0.37)))
        for y in range(int(h)):
            p.set(x, 11 - y, FIRE[min(4, int(y * 5 / max(h, 1)))] if y else FIRE[0])
    for k in range(5):                                                      # embers
        p.set(13 + k * 4, 13, FIRE[1] if (f + k) % 3 else FIRE[3])
    p.rect(6, 15, 32, 1, C('#6a6276'))                                      # the hearth's edge
    p.glow(FIRE[:3], 2.5, 110)
    return p


PROPS = {
    'aquarium': (aquarium, 72),
    'tv': (tv, 12 * len(TV_PICTURES)),
    'jukebox': (jukebox, 8),
    'arcade': (arcade, 8),
    'floor_lamp': (floor_lamp, 3),
    'hot_tub': (hot_tub, 24),
    'server_rack': (server_rack, 16),
    'vending_machine': (vending_machine, 8),
    'dj_booth': (dj_booth, 8),
    'speaker': (speaker, 4),
    'fireplace': (fireplace, 12),
}

if __name__ == '__main__':
    for name in sys.argv[1:] or list(PROPS):
        draw, n = PROPS[name]
        strip([draw(f) for f in range(n)]).save(os.path.join(PROJECT, 'props', name + '_frames.png'))
        print(name, n, 'frames')
