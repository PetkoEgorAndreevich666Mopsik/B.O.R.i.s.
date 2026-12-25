"""Upper service bay. Dimensions in millimetres, +Y up, front at -Z."""
from zh_parts import *


def _slab(x, z, w, d, low, high, r, material, fillet=0):
    contour = rect(x, z, w, d, r, 4)
    sweep([[(u, y, v) for u, v in contour] for y in (low, high)], material, fillet)


def _screw(x, y, z, r=4.8):
    lathe((x, y, z), Y, [(-.5, r), (.9, r), (1.7, r-.8)], 'Brass', n=16)
    box((x, y+1.72, z), (r*1.45, .26, 1.12), 'Bronze')


def _filter():
    part('Filter', (0, 284, -42.5))

    # A continuous rim with a recessed gasket underneath and a radiused lip.
    def rim(rows, material):
        sweep([[(x, y, z) for x, z in rect(0, -42.5, 306-2*t, 205-2*t, 26-t)]
               for y, t in rows], material, closed=True)

    rim([(284, 4), (285, 2), (288, 2), (288, 9), (284, 9)], 'Rubber')
    rim([(287.5, 2), (289.5, 0), (307, 0), (309, .8), (309.65, 3), (309.65, 10),
         (308, 12), (290, 12), (287.5, 10)], 'Dark')
    rim([(309.65, 4), (310, 5), (310, 5.9), (309.65, 6.9),
         (309.45, 6.9), (309.45, 4)], 'Iron')

    # One folded sheet, with solid edges on the underside as well. Vary the
    # fold length at the ends so that the media seats inside the curved rim.
    sections = []
    count = 22
    pitch = 282.6 / count
    for i in range(count):
        for offset, y in ((0, 289.3), (.08, 289.9), (.43, 306.9),
                          (.5, 307.6), (.57, 306.9), (.92, 289.9)):
            x = -141.3 + pitch*(i+offset)
            edge = max(0, abs(x)-127)
            half = 76.85 + sqrt(max(0, 14.4**2-edge**2))
            sections.append([(x, y+dy, -42.5+dz*half)
                             for dy, dz in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    sections.append([(141.3, y, z) for _, y, z in sections[0]])
    sweep(sections, 'Paper')


def _fasteners():
    part('AirMount', (0, 284, 0))
    for s in (-1, 1):
        lathe((165*s, 284, -42), Y,
              [(0, 11), (3, 11), (5, 8.5), (24, 8.5), (26, 9.5)], 'Pine', n=20)
        cyl((165*s, 309.6, -42), Y, 7, 2, 'Bronze', n=16)
    _socket(139, 91, 284)
    for s, side in ((1, 'L'), (-1, 'R')):
        part('Tab'+side, (165*s, 310, -42))
        _slab(155*s, -42, 40, 22, 310.7, 319, 8, 'Teal', 1.4)
        _screw(165*s, 319, -42, 5.7)
        for i in range(3):
            x = (141+4.4*i)*s
            _slab(x, -42, 2.2, 14, 318.75, 320.3, 1, 'Brass')


def _socket(x, z, y):
    # Recessed contact wells leave actual space for both pins.
    _slab(x, z, 24, 25, y, 295, 4, 'Pine', .8)
    _slab(x, z, 18, 12, 294.8, 295.3, 2, 'Shadow')
    sweep([[(u, h, v) for u, v in rect(x, z, w, d, r, 3)]
           for h, w, d, r in ((294.5, 22, 23, 3), (298, 22, 23, 3),
                              (299, 20, 21, 2), (299, 16, 9, 2),
                              (295.2, 16, 9, 2))], 'Iron', closed=True)
    for s in (-1, 1):
        lathe((x+4*s, 295, z), Y, [(.2, 3), (3.5, 3), (3.5, 2.2), (.2, 2.2)],
              'Bronze', closed=True, n=12)


def _jumper():
    # Both contacts unplug vertically, leaving the fan free to slide out.
    part('Plug', (139, 299, 91))
    for x, z in ((79, 113), (139, 91)):
        _slab(x, z, 21, 21, 299.4, 312, 3, 'Teal', 1)
        for s in (-1, 1):
            cyl((x+4*s, 298, z), Y, 1.65, 4, 'Gold', n=10)
        lathe((x, 312, z), Y, [(-.25, 7.5), (2, 7.5), (2, 6), (5, 6),
                               (5.7, 5.3)], 'Bronze', n=16)
        for q in (-1, 0, 1):
            box((x+4*q, 305.6, z-10.5), (1.9, 9, 1.6), 'Honey', .5)
    curve([(79, 315, 113), (79, 320, 113), (81, 324, 115),
           (85, 327, 118), (92, 328, 122), (102, 328, 125),
           (112, 327, 125), (122, 326, 122), (131, 325, 115),
           (137, 324, 106), (139, 323, 98), (139, 320, 93),
           (139, 315, 91)], 4.4, 'Brass', 12)


def _fan():
    part('Fan', (0, 284, 139))
    _slab(0, 134, 172, 136, 284, 290, 23, 'Rubber', 1.3)
    _slab(0, 134, 176, 139, 289, 294, 25, 'Steel', 1.3)
    for s in (-1, 1):
        for z in (80, 188):
            _screw(s*71, 294, z)
    _socket(79, 113, 293)
    p = (0, 294, 139)
    lathe(p, Y, [(-1, 67), (1, 70), (4, 70), (4.5, 67)], 'Iron', n=56)
    cyl((0, 298.75, 139), Y, 10, 1, 'Bronze', n=18)

    # Leave a real opening in the scroll at the back (+Z).
    wall = []
    for i in range(49):
        a = radians(26 + (360-52)*i/48)
        wall.append([(r*sin(a), y, 139+r*cos(a))
                     for r, y in ((54, 298), (69, 298), (69, 318), (54, 318))])
    sweep(wall, 'Steel')
    lathe(p, Y, [(23, 48), (23, 70), (29.5, 70), (32, 68),
                 (33, 65), (33, 49), (32.5, 47.5), (31, 47)],
          'Steel', closed=True, n=56)
    sweep([[(x, y, z) for x, y in rect(0, 307, w, h, r, 3)]
           for z, w, h, r in ((189, 56, 24, 4), (212, 65, 24, 4),
                              (223, 65, 24, 4), (225, 63, 22, 3),
                              (225, 56, 16, 2), (189, 44, 16, 2))], 'Iron', closed=True)

    # Two hollow rolled lifting ears, angled up from the blower casing.
    for s in (-1, 1):
        sweep([[(s*(66+u*.88), 323+u*.47+dy, 149+v)
                for u, v in rect(9, 0, length, width, r, 4)]
               for dy, length, width, r in ((-2, 30, 27, 7), (2, 30, 27, 7),
                                             (2, 16, 16, 4), (-2, 16, 16, 4))],
              'Steel', .7, closed=True)

    part('Impeller', (0, 298, 139), 'Fan')
    lathe(p, Y, [(5.4, 48), (6.1, 49), (7.5, 49), (8, 48)], 'Dark', n=48)
    lathe(p, Y, [(7, 17), (24, 17), (27, 16), (28, 14)], 'Steel', n=32)
    cyl((0, 322, 139), Y, 7.5, 1.3, 'Brass', .5, 18)
    # Backswept blades overlap only the hub and the rotor backplate.
    for turn in angles(14):
        blade = []
        for j in range(8):
            t = j / 7
            r = 16.5+32*t
            a = turn + .12*t + .42*t*t
            blade.append([(r*sin(a)+k*cos(a), y, 139+r*cos(a)-k*sin(a))
                          for k, y in ((-.9, 301.7), (.9, 301.7),
                                       (.68, 320-5*t), (-.68, 320-5*t))])
        sweep(blade, 'Steel')


def build():
    _filter()
    _fasteners()
    _fan()
    _jumper()
