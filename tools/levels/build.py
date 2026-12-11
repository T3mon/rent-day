"""Levels 1 to 5 as floor plans, and the command that checks them and writes their scenes.

    python tools/levels/build.py            check every level, draw its plan
    python tools/levels/build.py 3          just level 3
    python tools/levels/build.py 6 --write  a new level 6: also write levels/level_6.tscn

Each run prints the level's numbers (size in screens, enemies per screen, rooms) and anything that breaks the
level rules, and draws its plan to tools/levels/plans/level_<n>.svg (and .png when rsvg-convert is installed).
--write never writes over a level that is already there: once a level is edited in Godot, the scene is the
truth and its plan here is only where it started. Delete the scene first to build it again.
A new level: a function here that returns its Floor, added to FLOORS (see docs/architecture.md).
"""
import sys, os, shutil, subprocess
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from floorplan import Floor, ROOT

PLANS = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'plans')


def lobby():
    """Ground floor of an apartment block at night, walked into from the rainy street: a lobby with the
    reception desk and aquariums, a glass-fronted arcade beside it, a pool room and a bar with a jukebox,
    the super's TV room off the bar, a long hall to the laundry, the office with the stairs up, the toilets,
    and an empty storeroom with a shotgun in it. Everything that glows lights its room (props/glow.tres)."""
    f = Floor('level_1.tscn', 'Level1', ground=True)
    f.room('bar', 'room', 'walnut parquet', (96, 96, 328, 192))
    f.room('pool room', 'room', 'ring carpet', (96, 200, 328, 304))
    f.room('tv room', 'room', 'deco carpet', (336, 96, 440, 200))
    f.room('laundry', 'room', 'white hex', (448, 96, 600, 200))
    f.room('office', 'room', 'grid carpet', (608, 96, 720, 200))
    f.room('hall', 'hall', 'hotel carpet', (336, 208, 720, 304))
    f.room('arcade', 'room', 'arcade carpet', (96, 312, 248, 496))
    f.room('lobby', 'room', 'sandstone', (256, 312, 528, 496))
    f.room('storage', 'room', 'dirty tiles', (536, 312, 720, 392))
    f.room('toilets', 'room', 'grey tiles', (536, 400, 720, 496))

    f.gap_h(496, 360, 424, thick=16)                       # the front entrance
    f.gap_h(304, 400, 496)                                 # lobby - hall
    f.gap_h(304, 264, 320)                                 # lobby - pool room
    f.glass_v(248, 320, 384); f.gap_v(248, 400, 464)       # arcade: glass front and a doorway
    f.door_h(304, 136, 0)                                  # pool room - arcade
    f.gap_v(328, 224, 288)                                 # pool room - hall
    f.door_v(328, 140, 90)                                 # bar - tv room
    f.gap_h(200, 480, 560)                                 # laundry - hall
    f.gap_v(600, 120, 168)                                 # laundry - office
    f.gap_h(200, 616, 664)                                 # office - hall
    f.gap_h(304, 600, 680)                                 # storage - hall
    f.gap_v(528, 336, 384)                                 # storage - lobby
    f.door_v(528, 456, 270)                                # toilets - lobby
    f.gap_h(192, 200, 296)                                 # bar - pool room

    # bar: the jukebox, the counter, a couch, two lamps
    f.prop('jukebox', 190, 108); f.prop('couch', 256, 108)
    f.prop('bar_counter', 150, 170); f.prop('floor_lamp', 112, 112); f.prop('floor_lamp', 316, 108)
    # pool room
    f.prop('pool_table', 200, 256); f.prop('floor_lamp', 316, 212); f.prop('plant', 240, 292)
    # tv room: the big TV, a couch facing it, a lamp
    f.prop('tv', 392, 108); f.prop('couch', 400, 180, 180); f.prop('floor_lamp', 428, 108)
    # laundry
    for x in (472, 508, 544):
        f.prop('washer_dryer', x, 106)
    f.prop('sink', 586, 104); f.prop('box', 460, 188)
    # office, with the stairs up
    f.prop('desk', 650, 150); f.prop('office_chair', 650, 128); f.prop('filing_cabinets', 676, 190)
    f.prop('floor_lamp', 618, 106)
    f.stairs(up=(696, 124))
    # hall
    f.prop('couch', 388, 218); f.prop('plant', 344, 296); f.prop('trash_bins', 694, 296); f.prop('floor_lamp', 708, 220)
    # arcade: machines along the wall and the back, a bean bag, a lamp
    for y in (368, 392, 416, 440):
        f.prop('arcade', 108, y, 270)
    for x in (140, 164, 188):
        f.prop('arcade', x, 484, 180)
    f.prop('bean_bag', 230, 330); f.prop('floor_lamp', 236, 484)
    # lobby: reception desk, aquariums, pillars, a runner from the door
    f.prop('rug_runner', 392, 460)
    f.prop('counter', 464, 344); f.prop('office_chair', 464, 326)
    f.prop('aquarium', 516, 360, 90); f.prop('aquarium', 262, 480, 90)
    f.prop('pillar', 320, 440); f.prop('pillar', 464, 440)
    f.prop('floor_lamp', 512, 324); f.prop('plant', 480, 484)
    # storage: nobody, a shotgun, a dying lamp
    f.prop('box', 708, 380); f.prop('box', 692, 380); f.prop('box', 708, 364); f.prop('cabinet', 560, 322)
    f.prop('floor_lamp', 690, 330)
    f.weapon('shotgun', 630, 360)
    # toilets
    f.prop('toilet', 676, 486); f.prop('toilet', 704, 486); f.prop('sink', 600, 408); f.prop('sink', 624, 408)
    f.prop('floor_lamp', 708, 412)

    f.start(392, 540)
    f.weapon('pistol', 360, 530)

    E = f.enemy
    E(464, 326, face=90, pose='sit', look='b')                     # lobby: receptionist, a guard, a wanderer
    E(436, 326, face=90, gun='uzi')
    E(296, 330, face=90, pose='lean', gun='bat', look='c')
    E(126, 380, face=180, look='d')                                # arcade: two playing, one walking about
    E(164, 466, face=90, look='b')
    E(190, 350, act='wander', stay=True, gun='knife')
    E(150, 150, face=90, pose='drink', gun='bat', look='c')        # bar
    E(256, 110, face=90, pose='sit', gun='shotgun')
    E(220, 150, act='wander', stay=True, look='b')
    E(156, 256, face=0, pose='talk', gun='knife')                  # pool room
    E(244, 256, face=180, pose='talk', look='d')
    E(110, 230, face=0, pose='lean', gun='bat')
    E(620, 450, face=0, pose='smoke', gun='knife')                 # toilets
    E(646, 450, face=180, pose='phone', look='c')
    E(388, 180, face=270, pose='sit', look='b')                    # tv room
    E(412, 180, face=270, pose='sit', gun='bat')
    E(500, 150, face=180, pose='smoke', look='c')                  # laundry
    E(528, 150, face=180, pose='phone', gun='knife', look='d')
    E(650, 128, face=90, pose='sit', gun='uzi')                    # office
    E(690, 168, face=180, gun='shotgun', look='b')
    E(388, 220, face=90, pose='sit', look='c')                     # hall
    E(560, 256, act='patrol', gun='bat')
    return f


def spa():
    """A spa. You come up into a quiet landing behind the changing room; the pool hall with its hot tubs is
    through a door, glass-walled onto the hall so you can watch the dogs go round. Gym, juice bar, office
    (the stairs up) and sauna along the top; hot tub room, massage and laundry down the right."""
    f = Floor('level_2.tscn', 'Level2')
    f.room('gym', 'room', 'gym rubber', (64, 64, 240, 184))
    f.room('juice bar', 'room', 'terrazzo', (248, 64, 432, 184))
    f.room('office', 'room', 'birch', (440, 64, 584, 184))
    f.room('sauna', 'room', 'ash boards', (592, 64, 704, 184))
    f.room('hall', 'hall', 'teak deck', (64, 192, 704, 256))
    f.room('changing', 'room', 'white hex', (64, 264, 160, 416))
    f.room('landing', 'room', 'tatami', (64, 424, 160, 512))
    f.room('pool', 'room', 'aqua mosaic', (168, 264, 480, 512))
    f.room('hot tubs', 'room', 'white marble', (488, 264, 704, 384))
    f.room('massage', 'room', 'plush', (488, 392, 592, 512))
    f.room('laundry', 'room', 'grey tiles', (600, 392, 704, 512))

    f.gap_v(240, 96, 152)                                  # gym - juice bar
    f.gap_h(184, 120, 184); f.gap_h(184, 296, 376)         # gym, juice bar - hall
    f.door_h(184, 480, 0)                                  # office - hall
    f.gap_h(184, 616, 680)                                 # sauna - hall
    f.gap_h(416, 112, 152)                                 # landing - changing
    f.door_v(160, 440, 90)                                 # landing - pool
    f.gap_v(160, 296, 344)                                 # changing - pool
    f.glass_h(256, 200, 328); f.gap_h(256, 360, 424)       # pool: glass onto the hall, a doorway
    f.gap_v(480, 296, 352)                                 # pool - hot tubs
    f.gap_h(256, 528, 600)                                 # hot tubs - hall
    f.gap_h(384, 512, 560); f.gap_h(384, 632, 680)         # massage, laundry - hot tubs
    f.gap_v(592, 424, 472)                                 # massage - laundry

    # gym
    f.prop('weight_bench', 104, 96); f.prop('weight_bench', 104, 150); f.prop('rug_tiger', 180, 124)
    f.prop('box', 226, 172); f.prop('floor_lamp', 226, 78)
    # juice bar
    f.prop('bar_counter', 340, 104); f.prop('fridge', 270, 76); f.prop('vending_machine', 304, 74)
    f.prop('jukebox', 410, 76); f.prop('chair', 316, 128, 180); f.prop('chair', 364, 128, 180)
    f.prop('plant', 420, 172)
    # office, with the stairs up
    f.prop('desk', 484, 118); f.prop('office_chair', 484, 100); f.prop('filing_cabinets', 560, 172)
    f.prop('aquarium', 520, 72); f.prop('floor_lamp', 454, 76)
    # sauna
    f.prop('couch', 648, 76); f.prop('fireplace', 694, 128, 90); f.prop('plant', 694, 76)
    # hall
    f.prop('plant', 76, 204); f.prop('plant', 692, 204); f.prop('couch', 210, 202)
    # changing
    f.prop('shower', 80, 280); f.prop('shower', 80, 310); f.prop('wardrobe', 84, 404)
    # landing: the way up, a pistol
    f.stairs(up=(564, 108), down=(88, 482))
    f.weapon('pistol', 136, 490)
    # pool hall: two hot tubs, loungers
    f.prop('hot_tub', 260, 340); f.prop('hot_tub', 388, 340)
    for x in (220, 252, 284):
        f.prop('single_bed', x, 470)
    f.prop('plant', 180, 500); f.prop('plant', 468, 500); f.prop('floor_lamp', 468, 276)
    # hot tub room
    f.prop('hot_tub', 530, 324); f.prop('hot_tub', 662, 324); f.prop('floor_lamp', 596, 276)
    # massage
    f.prop('single_bed', 516, 450); f.prop('single_bed', 564, 450); f.prop('floor_lamp', 500, 500)
    # laundry: a shotgun left by the machines
    f.prop('washer_dryer', 628, 500); f.prop('washer_dryer', 672, 500); f.prop('box', 690, 404)
    f.weapon('shotgun', 640, 440)

    E = f.enemy
    E(104, 92, face=90, pose='sit', look='b')                      # gym
    E(150, 136, face=180, pose='talk', gun='bat')
    E(124, 136, face=0, pose='talk', look='c')
    E(340, 86, face=90, look='d')                                  # juice bar
    E(316, 128, face=270, pose='sit', gun='knife')
    E(390, 150, act='wander', stay=True, look='b')
    E(484, 100, face=90, pose='sit', gun='uzi', look='c')          # office
    E(520, 150, face=270, gun='shotgun')
    E(632, 76, face=90, pose='sit', gun='knife', look='d')         # sauna
    E(664, 76, face=90, pose='sit')
    E(300, 224, 'dog')                                             # hall
    E(600, 224, act='patrol', gun='bat', look='b')
    E(90, 360, face=0, pose='talk', look='c')                      # changing
    E(118, 360, face=180, pose='talk', gun='knife')
    E(140, 224, 'dog')
    E(560, 372, 'dog')                                             # hot tubs
    E(300, 300, face=0, pose='smoke', gun='knife', look='c')       # pool
    E(252, 470, face=0, pose='sit', look='d')
    E(284, 470, face=0, pose='sit', gun='bat', look='b')
    E(330, 400, face=90, gun='uzi')
    E(596, 314, face=90, pose='smoke', look='c')                   # hot tubs
    E(596, 344, face=270, pose='phone', gun='knife')
    E(540, 420, face=90, look='d')                                 # massage
    E(564, 490, face=270, pose='lean', gun='bat')
    E(652, 452, act='wander', stay=True, look='b')                 # laundry
    return f


def pod(f, cx, cy):
    """Four desks back to back with their chairs: 72 x 36, blocks walking, not bullets."""
    for dx in (-18, 18):
        f.prop('desk', cx + dx, cy - 9, 180); f.prop('office_chair', cx + dx, cy - 30)
        f.prop('desk', cx + dx, cy + 9); f.prop('office_chair', cx + dx, cy + 30, 180)


def office():
    """An office floor. You come up in the lift lobby at the back, shut off by two doors; the open-plan
    office with its desk pods and a heavy walking the rows fills the left, the server room and the meeting
    room are walled in glass onto the corridor, and the boss's office with the stairs up is the far corner."""
    f = Floor('level_3.tscn', 'Level3')
    f.room('boss', 'room', 'mahogany herringbone', (64, 64, 248, 184))
    f.room('reception', 'room', 'navy carpet', (256, 64, 384, 184))
    f.room('servers', 'room', 'raised floor', (392, 64, 520, 184))
    f.room('meeting', 'room', 'ash boards', (528, 64, 704, 184))
    f.room('corridor', 'hall', 'beige checker', (64, 192, 704, 248))
    f.room('open office', 'room', 'carpet tiles', (64, 256, 400, 512))
    f.room('kitchen', 'room', 'grey tiles', (408, 256, 560, 376))
    f.room('copy room', 'room', 'walnut parquet', (568, 256, 704, 376))
    f.room('toilets', 'room', 'dirty tiles', (408, 384, 560, 512))
    f.room('lift lobby', 'room', 'black marble', (568, 384, 704, 512))

    f.gap_v(248, 120, 168)                                 # boss - reception
    f.gap_h(184, 280, 360)                                 # reception - corridor
    f.glass_h(184, 400, 496)                               # servers: glass onto the corridor ...
    f.gap_v(384, 96, 152)                                  # ... and in from reception
    f.glass_h(184, 544, 640); f.gap_h(184, 656, 696)       # meeting: glass and a doorway
    f.gap_h(248, 96, 176); f.gap_h(248, 272, 368)          # corridor - open office, twice
    f.gap_h(248, 432, 504)                                 # corridor - kitchen
    f.gap_v(560, 296, 344)                                 # kitchen - copy room
    f.gap_v(400, 280, 336); f.gap_v(400, 416, 480)         # open office - kitchen, toilets
    f.door_h(376, 600, 0)                                  # lift lobby - copy room
    f.door_v(560, 470, 270)                                 # lift lobby - toilets

    # boss, with the stairs up
    f.prop('desk', 180, 112, 180); f.prop('office_chair', 180, 92); f.prop('safe', 236, 76)
    f.prop('couch', 120, 170, 180); f.prop('rug_memphis', 150, 140); f.prop('aquarium', 200, 172)
    f.prop('floor_lamp', 236, 170)
    # reception
    f.prop('counter', 320, 100); f.prop('office_chair', 320, 82); f.prop('plant', 372, 172)
    f.prop('floor_lamp', 268, 170)
    # servers
    f.prop('server_rack', 448, 80); f.prop('server_rack', 496, 80); f.prop('server_rack', 448, 130); f.prop('server_rack', 496, 130)
    # meeting
    f.prop('table', 600, 110); f.prop('table', 632, 110)
    for x in (592, 624, 656):
        f.prop('chair', x, 88); f.prop('chair', x, 132, 180)
    f.prop('tv', 690, 120, 90); f.prop('floor_lamp', 540, 76)
    # corridor
    f.prop('vending_machine', 220, 202); f.prop('plant', 76, 236); f.prop('plant', 692, 236)
    # open office: desk pods, a heavy walking the rows
    pod(f, 144, 330); pod(f, 304, 330); pod(f, 144, 446); pod(f, 304, 446)
    f.prop('filing_cabinets', 80, 500); f.prop('floor_lamp', 388, 268); f.prop('floor_lamp', 76, 268)
    # kitchen
    f.prop('counter', 484, 366); f.prop('fridge', 420, 270); f.prop('round_table', 500, 304)
    f.prop('chair', 480, 304, 270); f.prop('chair', 520, 304, 90)
    # copy room
    f.prop('copier', 640, 270); f.prop('box', 690, 290); f.prop('box', 690, 306); f.prop('filing_cabinets', 596, 268)
    # toilets
    f.prop('toilet', 420, 500); f.prop('toilet', 444, 500); f.prop('sink', 420, 392); f.prop('sink', 440, 392)
    # lift lobby: you arrive here
    f.stairs(up=(100, 120), down=(680, 482))
    f.prop('armchair', 640, 498); f.prop('plant', 692, 396)
    f.weapon('pistol', 620, 440)

    E = f.enemy
    E(180, 92, face=90, pose='sit', gun='uzi', look='c')           # boss
    E(150, 150, face=180, pose='phone', look='b')
    E(140, 120, 'heavy', act='static', face=0)
    E(320, 82, face=90, pose='sit', look='d')                      # reception
    E(300, 150, face=0, pose='talk', gun='knife')
    E(330, 150, face=180, pose='talk', gun='bat', look='b')
    E(410, 120, face=0, gun='shotgun')                             # servers
    E(456, 156, face=180, pose='phone', look='c')
    E(592, 88, face=90, pose='sit', look='d')                      # meeting
    E(656, 132, face=270, pose='sit', gun='bat')
    E(624, 88, face=90, pose='sit', gun='uzi', look='b')
    E(420, 220, 'heavy')                                           # corridor
    E(126, 309, face=90, pose='sit', look='c')                     # open office
    E(162, 351, face=270, pose='sit', gun='knife')
    E(286, 425, face=90, pose='sit', look='d')
    E(322, 467, face=270, pose='sit', gun='bat', look='b')
    E(224, 388, 'heavy')
    E(360, 300, act='wander', stay=True, gun='uzi')
    E(440, 300, face=0, pose='drink', look='c')                  # kitchen
    E(520, 304, face=270, pose='sit', gun='knife')
    E(600, 300, face=90, pose='smoke', look='d')                   # copy room
    E(624, 300, face=180, pose='phone', gun='bat')
    E(470, 440, face=0, pose='pee', look='b')                      # toilets
    E(500, 460, face=180, pose='smoke', gun='knife')
    return f


def club():
    """A club. You come up through the loading dock at the back, behind two doors; the dance floor is the
    middle, with dodgers in the crowd and the DJ on the stage, the VIP lounge looks onto it through glass,
    and the manager's office with the stairs up is past the VIP room or round by the stage."""
    f = Floor('level_4.tscn', 'Level4')
    f.room('cloakroom', 'room', 'red parquet', (64, 64, 184, 184))
    f.room('bar', 'room', 'arcade carpet', (192, 64, 440, 184))
    f.room('vip', 'room', 'gold velvet', (448, 64, 584, 184))
    f.room('manager', 'room', 'worn boards', (592, 64, 704, 184))
    f.room('dance floor', 'room', 'dance floor', (192, 192, 560, 416))
    f.room('toilets', 'room', 'dirty tiles', (64, 192, 184, 304))
    f.room('back hall', 'hall', 'grey tiles', (64, 312, 184, 416))
    f.room('dock', 'room', 'tread plate', (64, 424, 248, 512))
    f.room('lounge', 'room', 'deco carpet', (256, 424, 560, 512))
    f.room('stage', 'room', 'stage boards', (568, 192, 704, 320))
    f.room('backstage', 'room', 'plush', (568, 328, 704, 416))
    f.room('kitchen', 'room', 'white hex', (568, 424, 704, 512))

    f.door_h(416, 136, 0)                                  # dock - back hall
    f.door_v(248, 456, 90)                                 # dock - lounge
    f.gap_h(304, 96, 152)                                  # back hall - toilets
    f.gap_v(184, 336, 400)                                 # back hall - dance floor
    f.gap_h(184, 96, 152)                                  # cloakroom - toilets
    f.gap_v(184, 96, 152)                                  # cloakroom - bar
    f.gap_h(184, 240, 400)                                 # bar - dance floor
    f.gap_v(440, 112, 160)                                 # bar - vip
    f.glass_h(184, 456, 552)                               # vip: glass onto the dance floor
    f.gap_v(584, 96, 144)                                  # vip - manager
    f.gap_h(184, 616, 680)                                 # manager - stage
    f.gap_v(560, 224, 304)                                 # dance floor - stage
    f.gap_h(320, 600, 672)                                 # stage - backstage
    f.gap_h(416, 600, 672)                                 # backstage - kitchen
    f.gap_v(560, 448, 496)                                 # kitchen - lounge
    f.gap_h(416, 288, 528)                                 # lounge - dance floor

    # cloakroom
    f.prop('wardrobe', 96, 72); f.prop('wardrobe', 150, 72); f.prop('counter', 124, 130); f.prop('floor_lamp', 76, 172)
    # bar
    f.prop('bar_counter', 260, 96); f.prop('bar_counter', 340, 96); f.prop('fridge', 210, 76)
    for x in (244, 276, 324, 356):
        f.prop('chair', x, 120, 180)
    f.prop('arcade', 428, 80); f.prop('jukebox', 404, 76); f.prop('floor_lamp', 204, 172)
    # vip
    f.prop('velvet_sectional', 490, 100); f.prop('coffee_table', 520, 130); f.prop('aquarium', 520, 72)
    f.prop('floor_lamp', 572, 76)
    # manager, with the stairs up
    f.prop('desk', 620, 140); f.prop('office_chair', 620, 160, 180); f.prop('safe', 692, 172)
    f.stairs(up=(676, 104), down=(88, 484))
    # dance floor: speakers in the corners, the crowd
    f.prop('speaker', 206, 206); f.prop('speaker', 546, 206); f.prop('speaker', 206, 402); f.prop('speaker', 546, 402)
    # toilets
    f.prop('toilet', 76, 220, 270); f.prop('toilet', 76, 248, 270); f.prop('sink', 170, 220, 90); f.prop('sink', 170, 240, 90)
    # back hall
    f.prop('trash_bins', 80, 324); f.prop('box', 76, 404)
    # dock: you arrive here
    f.prop('box', 200, 496); f.prop('box', 216, 496); f.prop('box', 200, 480); f.prop('pizza_boxes', 150, 500)
    f.weapon('pistol', 150, 470)
    # lounge: booths
    for x in (320, 420, 520):
        f.prop('couch', x, 500, 180); f.prop('coffee_table', x, 474)
    f.prop('floor_lamp', 370, 500); f.prop('floor_lamp', 470, 500)
    # stage: the DJ, speakers
    f.prop('dj_booth', 636, 252); f.prop('speaker', 586, 208); f.prop('speaker', 688, 208); f.prop('keytar', 680, 300)
    # backstage
    f.prop('couch', 636, 404, 180); f.prop('vanity', 690, 350, 90); f.prop('floor_lamp', 582, 340)
    # kitchen
    f.prop('stove', 600, 500); f.prop('counter', 660, 500); f.prop('fridge', 694, 436)
    f.weapon('knife', 620, 450)

    E = f.enemy
    E(100, 110, face=0, pose='talk', look='b')                     # cloakroom
    E(124, 112, face=90, gun='bat')
    E(300, 76, face=90, look='c')                                  # bar
    E(244, 120, face=270, pose='sit', gun='knife')
    E(356, 120, face=270, pose='sit', look='d')
    E(300, 150, face=180, pose='drink', gun='bat', look='b')
    E(476, 100, face=90, pose='sit', gun='uzi')                     # vip
    E(500, 100, face=90, pose='sit', look='c')
    E(540, 150, face=270, gun='shotgun', look='d')
    E(620, 160, face=270, pose='sit', gun='uzi', look='b')          # manager
    E(660, 150, face=180, pose='phone', gun='knife')
    E(300, 300, 'dodger', act='wander', stay=True)                 # dance floor
    E(380, 260, 'dodger', act='wander', stay=True, gun='bat')
    E(460, 340, 'dodger', act='wander', stay=True)
    E(380, 360, act='wander', stay=True, look='c')
    E(120, 270, face=0, pose='pee', look='d')                      # toilets
    E(150, 280, face=180, pose='smoke', gun='knife')
    E(150, 330, face=0, pose='smoke', gun='bat', look='b')         # back hall
    E(636, 236, face=90, look='c')                                 # stage
    E(596, 296, 'dodger', face=180)
    E(620, 404, face=270, pose='sit', look='d')                    # backstage
    E(650, 370, face=180, pose='smoke', gun='bat')
    E(320, 500, face=270, pose='sit', gun='shotgun', look='b')     # lounge
    E(420, 500, face=270, pose='sit', look='c')
    E(444, 474, face=180, pose='talk', gun='knife')
    E(640, 460, face=90, pose='eat', look='d')                     # kitchen
    E(680, 470, face=180, pose='talk', gun='bat')
    return f


def penthouse():
    """The penthouse, the last floor: no stairs up, the floor is done when everyone is dead. You come up in
    the service lift behind the kitchen; the big living room with its fireplace and the pool deck are the
    middle, shields guard the hall to the master suite, and every kind of enemy is here."""
    f = Floor('level_5.tscn', 'Level5')
    f.room('service', 'room', 'grey tiles', (64, 424, 176, 512))
    f.room('kitchen', 'room', 'white marble', (64, 288, 232, 416))
    f.room('dining', 'room', 'walnut chevron', (64, 160, 232, 280))
    f.room('library', 'room', 'mahogany herringbone', (64, 64, 232, 152))
    f.room('living', 'room', 'deco carpet', (240, 64, 520, 256))
    f.room('hall', 'hall', 'white oak', (528, 64, 592, 512))
    f.room('pool deck', 'room', 'sandstone', (240, 264, 520, 512))
    f.room('master', 'room', 'plush', (600, 64, 704, 200))
    f.room('bathroom', 'room', 'black marble', (600, 208, 704, 280))
    f.room('cinema', 'room', 'star carpet', (600, 288, 704, 416))
    f.room('gym', 'room', 'gym rubber', (600, 424, 704, 512))
    f.room('nook', 'room', 'red parquet', (184, 424, 232, 512))

    f.door_h(416, 128, 0)                                  # service - kitchen
    f.gap_v(176, 440, 496)                                 # service - nook
    f.gap_h(280, 96, 200)                                  # kitchen - dining
    f.gap_v(232, 320, 384)                                 # kitchen - pool deck
    f.gap_h(152, 112, 184)                                 # dining - library
    f.gap_v(232, 184, 240)                                 # dining - living
    f.gap_v(232, 88, 128)                                  # library - living
    f.gap_h(256, 280, 344)                                 # living - pool deck
    f.glass_h(256, 384, 512)                               # living: glass onto the pool
    f.gap_v(520, 96, 224)                                  # living - hall
    f.gap_v(520, 432, 496)                                 # pool deck - hall
    f.gap_v(232, 448, 488)                                 # nook - pool deck
    f.door_v(592, 112, 90)                                 # hall - master
    f.gap_v(592, 224, 264)                                 # hall - bathroom
    f.gap_v(592, 320, 384)                                 # hall - cinema
    f.gap_v(592, 448, 496)                                 # hall - gym

    # library
    f.prop('vhs_shelf', 120, 70); f.prop('vhs_shelf', 176, 70); f.prop('armchair', 96, 120); f.prop('floor_lamp', 220, 140)
    # dining
    f.prop('table', 132, 220); f.prop('table', 164, 220)
    for x in (124, 156, 188):
        f.prop('chair', x, 198); f.prop('chair', x, 242, 180)
    f.prop('floor_lamp', 76, 172)
    # kitchen
    f.prop('counter', 108, 296); f.prop('stove', 160, 298); f.prop('fridge', 196, 298)
    f.prop('kitchen_island', 140, 352)
    # service lift: you arrive here
    f.stairs(down=(88, 484))
    f.prop('trash_bins', 150, 504)
    f.weapon('pistol', 136, 470)
    # nook: two arcade machines
    f.prop('arcade', 196, 436); f.prop('arcade', 220, 436)
    # living: the fireplace, sofas round it, the TV
    f.prop('fireplace', 380, 72); f.prop('velvet_sectional', 340, 140); f.prop('couch', 420, 150, 180)
    f.prop('coffee_table', 380, 124); f.prop('rug_sunset', 380, 130); f.prop('aquarium', 252, 160, 270)
    f.prop('tv', 480, 72); f.prop('jukebox', 260, 76); f.prop('floor_lamp', 504, 140); f.prop('floor_lamp', 256, 240)
    f.prop('plant', 508, 244)
    # pool deck: hot tub and loungers
    f.prop('hot_tub', 440, 340); f.prop('hot_tub', 440, 420)
    for x in (280, 320, 360):
        f.prop('single_bed', x, 480)
    f.prop('floor_lamp', 504, 500); f.prop('plant', 252, 276); f.prop('round_table', 320, 360)
    # hall
    f.prop('plant', 560, 76); f.prop('plant', 560, 500)
    # master suite
    f.prop('bed', 672, 140); f.prop('nightstand', 650, 104); f.prop('nightstand', 692, 104); f.prop('wardrobe', 680, 188)
    f.prop('floor_lamp', 616, 180)
    # bathroom
    f.prop('bathtub', 680, 244, 90); f.prop('sink', 620, 216); f.prop('toilet', 612, 268, 270)
    # cinema
    f.prop('tv', 650, 296); f.prop('couch', 650, 360, 180); f.prop('couch', 650, 400, 180)
    # gym
    f.prop('weight_bench', 660, 456); f.prop('speaker', 690, 500)
    f.weapon('shotgun', 620, 500)

    E = f.enemy
    E(96, 108, face=0, pose='sit', look='b')                       # library
    E(140, 110, face=180, gun='bat')
    E(124, 198, face=90, pose='sit', gun='uzi', look='c')          # dining
    E(156, 242, face=270, pose='sit', look='d')
    E(188, 198, face=90, pose='sit', gun='knife')
    E(200, 330, face=180, pose='eat', look='b')                    # kitchen
    E(110, 390, face=0, pose='phone', gun='bat')
    E(330, 132, face=90, pose='sit', gun='shotgun', look='c')      # living
    E(420, 150, face=270, pose='sit', look='d')
    E(300, 210, 'heavy')
    E(470, 100, face=180, pose='phone', gun='knife')
    E(300, 330, 'dodger', act='wander', stay=True)                 # pool deck
    E(320, 480, face=0, pose='sit', look='b')
    E(360, 480, face=0, pose='sit', gun='bat')
    E(380, 380, face=90, pose='drink', look='c')
    E(560, 160, 'shield', face=180)                                # hall: the shields
    E(560, 300, 'shield', face=180)
    E(560, 420, 'dog')
    E(560, 240, 'dog')
    E(640, 140, face=180, pose='lean', gun='uzi', look='d')        # master
    E(620, 160, 'shield', face=0)
    E(650, 240, face=180, pose='smoke', look='b')                  # bathroom
    E(630, 360, face=270, pose='sit', gun='knife')                 # cinema
    E(670, 400, face=270, pose='sit', look='c')
    E(640, 470, 'heavy', act='static', face=180)                   # gym
    E(620, 440, 'dodger', face=0)
    return f


FLOORS = [lobby, spa, office, club, penthouse]


def report(name, f):
    s = f.stats()
    print(f'== {name}: {s["area"] / 1000:.0f}k px2 = {s["screens"]:.2f} screens, {s["enemies"]} enemies '
          f'({s["per_screen"]:.1f}/screen), melee {s["melee"]}, walking {s["walk"]}, kinds {s["kinds"]}')
    print(f'   doors {s["doors"]}, glass panes {s["panes"]}, nearest-enemy median {s["nn"]:.0f} px, biggest room '
          f'{s["biggest"] * 100:.0f}%, small rooms {s["small"]}, longer than sight {s["long"]}, empty {s["empty"]}, '
          f'weapons {s["weapons"]}, exit {s["exit"]:.0f} px from start')
    for name, w, h, a, e in s['rooms']:
        print(f'   {name:12s} {w:4d} x {h:<4d} {a / 1000:5.1f}k  {e} enemies')
    for p in f.problems:
        print('   !', p)
    return s


def main():
    args = sys.argv[1:]
    write = '--write' in args
    pick = [int(a) for a in args if a != '--write'] or range(1, len(FLOORS) + 1)
    os.makedirs(PLANS, exist_ok=True)
    for n in pick:
        f = FLOORS[n - 1]()
        f.build(); f.check()
        name = f.file[:-5]
        report(f'{name} ({FLOORS[n - 1].__name__})', f)
        f.svg(f'{PLANS}/{name}.svg')
        if shutil.which('rsvg-convert'):
            subprocess.run(['rsvg-convert', '-z', '1.5', f'{PLANS}/{name}.svg', '-o', f'{PLANS}/{name}.png'], check=True)
        if write:
            path = f'{ROOT}/levels/{f.file}'
            if os.path.exists(path):  # it may hold hand edits
                print(f'   levels/{f.file} is already there, not written (delete it first to build it again)')
            else:
                open(path, 'w').write(f.tscn())
                print('   wrote levels/' + f.file)


if __name__ == '__main__':
    main()
