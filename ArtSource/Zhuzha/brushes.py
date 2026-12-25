"""Disassemblable disc brushes, keyed spindles and two inspection ports.

All dimensions are in the same millimetre coordinates as the chassis.
The discs run about Y. The bottom of each tuft, not the hub, is at Y=0.
"""
from math import acos, asin, atan2, cos, hypot, pi, sin

from zh_parts import *


def _tufts(x):
    """Two staggered rings of drilled bunches, one mesh per removable disc."""
    from random import Random
    rng = Random(321 if x > 0 else 917)
    verts, faces, tones = [], [], []
    # Each fibre is a closed, tapered triangular section. Shared side normals
    # keep the highlights soft without additional radial subdivisions.
    for row, (count, fibres, radius, reach) in enumerate(((30, 51, 87.4, 122),
                                                        (27, 34, 74.5, 99))):
        for i in range(count):
            a = 2*pi*(i + .52*row)/count
            u, v = cos(a), sin(a)
            bow = rng.uniform(-3, 3)
            fan = rng.uniform(.88, 1.02)
            lean = rng.uniform(9, 14)*(1 if x > 0 else -1)
            warm = rng.uniform(-.11, .11)
            # A dark ferrule holds the ends just inside the metal rim.
            cyl((x+radius*u, 55.2-row*1.9, -210+radius*v), Y,
                6.86-row*1.02, 4.2, 'Pine', n=12)
            for j in range(fibres):
                # Sunflower packing keeps the cut ends distinct even from below.
                phi = 2.399963*j + i*.8 + rng.uniform(-.019,.019)
                k = ((j+.4)/fibres)**.5
                radial, lateral = k*cos(phi), k*sin(phi)
                spread = rng.uniform(-.38,.38)
                flick = rng.uniform(-.43,.43)
                r0 = radius + radial*(6.25-row)
                r1 = reach + radial*10.9*fan + spread + bow*.47
                tip = max(0, rng.uniform(-1, 2.2) + k*.55)
                if j%19 == 7:
                    tip += rng.uniform(1, 4)
                    flick += 2.9*lateral
                w = rng.uniform(.78,.89)*(1-.04*row)
                # Nearest spiral neighbours are 5, 8, 13 or 21 samples apart.
                # Stagger their triangular faces to avoid parallel, touching sides.
                rot = a + (j % 9)*(2*pi/27) + rng.uniform(-.013,.013)
                sample = rng.random()+warm-.1*row
                shade = 0 if sample < .12 else 1 if sample < .58 else 2 if sample < .91 else 3
                root = rng.uniform(57.9, 59.65)-row*1.8
                cut = [rng.uniform(0, .94) for _ in range(3)]
                lowest = min(cut)
                base = len(verts)
                for h,t in enumerate((0, .36, .73, 1)):
                    r = r0 + (r1-r0)*(.58*t+.42*t*t) + bow*t*(1-t)
                    z = lateral*(6.67-row + 5.45*t*fan) + flick*t*t + lean*t*t
                    y = root*(1-t) + tip*t
                    for l in range(3):
                        th = rot + l*2*pi/3 + t*.28
                        d = w*(1,1.24,1.43,1.36)[h]
                        R, T = r+d*cos(th), z+d*sin(th)
                        end = cut[l]-lowest if h==3 else .38*sin(th)*(1-t)
                        verts.append((x+u*R-v*T, y+end, -210+v*R+u*T))
                        if h:
                            p = base+(h-1)*3
                            b, c = p+l, p+(l+1)%3
                            faces.append((b,c,c+3,b+3))
                            tones.append(shade)
                faces.extend([(base,base+2,base+1),(base+9,base+10,base+11)])
                tones.extend((0,min(3,shade+1)))

    mesh = bpy.data.meshes.new('Tufts')
    mesh.from_pydata([point(p) for p in verts], [], faces)
    for tone in ('StrawDark','Straw','StrawLight','Paper'):
        mesh.materials.append(materials[tone])
    mesh.polygons.foreach_set('material_index',tones)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces:
        f.smooth = len(f.verts)==4
    for e in bm.edges:
        e.smooth = all(f.smooth for f in e.link_faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    parts['BrushL' if x>0 else 'BrushR'].append(mesh)


def _disc(x, side):
    part('Brush' + side, (x, 64, -210), 'Spindle' + side)
    c = x, 0, -210
    _tufts(x)

    # Real keyway cut through the removable block. Corresponding angular
    # samples run all the way from the keyed bore out to the lip of the disc.
    a, b = atan2(4.45, 19.3), asin(4.45 / 15.7)
    theta = [-b, -a, 0, a, b] + angles(48)[3:-2]
    bore = [(x + 15.7 * cos(t), -210 + 15.7 * sin(t)) for t in theta]
    bore[1:4] = [(x + 19.3, -214.45), (x + 19.3, -210), (x + 19.3, -205.55)]
    profile = [(56, 0), (56, 45), (54, 47), (52, 50), (52, 71),
               (54, 74), (56, 93), (57, 96), (59, 97), (71, 96),
               (74, 93), (75, 87), (75, 35), (76, 33), (76, 0)]
    sweep([[(x + r * cos(t), y, -210 + r * sin(t)) for t in theta]
           if r else [(u, y, v) for u, v in bore] for y, r in profile],
          'Teal', closed=True)
    lathe(c, Y, [(74.8, 32), (74.8, 81), (77, 79), (80, 73),
                 (82, 59), (81, 45), (79, 39), (76, 32)], 'Honey', True, 44)
    lathe(c, Y, [(51, 48), (51, 50), (52.5, 50.8), (54, 47.8)],
          'Pine', True, 44)
    # Rolled lip, brass bead and indexing ticks on the replaceable rim.
    lathe(c, Y, [(57,95),(58,97.35),(61,97.45),(62,96.4),(62,95)],
          'Pine', True, 64)
    lathe(c, Y, [(70,95.2),(70.3,96.65),(72,96.45),(72.6,95.05),(72,94)],
          'Brass', True, 64)
    for k in range(3):
        a = pi*(.5 + k*2/3)
        sweep([[(x + r*cos(a+d), y, -210+r*sin(a+d))
                for d in (-.048,.048)] +
               [(x + (r-1.85)*cos(a+d), y, -210+(r-1.85)*sin(a+d))
                for d in (.048,-.048)]
               for y,r in ((63,97.65),(69,97.19))], 'Cream')
    for t in angles(4):
        dx, dz = 63 * cos(t), 63 * sin(t)
        lathe((x + dx, 0, -210 + dz), Y,
              [(49, 2.7), (49.6, 4.1), (50.8, 4.5), (52.2, 4.5)],
              'Brass', n=12)
        lathe((x + dx, 0, -210 + dz), Y,
              [(81, 5.7), (83, 5.7), (84.2, 4.7)], 'Brass', n=12)
        cyl((x + dx, 84.35, -210 + dz), Y, 2.2, .55, 'Bronze', n=6)

    # The screw shaft fits the blind bore. A genuinely split crown leaves a
    # slotted recess for the screwdriver once the snap cover is removed.
    part('Bolt' + side, (x, 52, -210), 'Spindle' + side)
    lathe(c, Y, [(52, 21.8), (53, 22.5), (55.8, 22.5), (56, 21.8),
                 (56, 5.1), (71.8, 5.1), (73, 4.3)], 'Brass', n=28)
    for sign in (-1, 1):
        arc = [.105 + i * (pi - .21) / 14 for i in range(15)]
        sweep([[(x + r * cos(t), y, -210 + sign * r * sin(t)) for t in arc]
               for y, r in ((48.2, 19), (49.6, 21), (52.2, 21))], 'Brass')
    box((x, 51.88, -210), (37, .42, 3.75), 'Bronze')
    for i in range(7):
        y = 57 + 2.1 * i
        lathe(c, Y, [(y, 4.95), (y + .8, 5.65), (y + 1.5, 4.95)],
              'Steel', True, 12)

    part('Cap' + side, (x, 42, -210), 'Spindle' + side)
    lathe(c, Y, [(41.6, 26), (41.9, 39), (42.8, 43), (44.8, 46),
                 (47, 46.9), (51.6, 46.9), (52, 44.8), (55.9, 44.8),
                 (55.9, 41.4), (46.1, 41.4), (45.2, 35)], 'Yellow', n=48)
    # The radial ivory witness mark is visible during a spin-down test.
    sweep([[(u, y, v) for u, v in rect(x, -178, 6.2, 19, 3, 3)]
           for y in (41.08, 42.8)], 'Cream')


def _shaft(x, side):
    part('Spindle' + side, (x, 108, -210), 'Drive' + side)
    c = x, 0, -210
    lathe(c, Y, [(75.5, 5.95), (57.3, 5.95), (56.6, 6.7), (56.6, 13.7),
                 (58, 15), (95, 15), (98, 16.7), (126, 16.7)], 'Steel', n=36)
    box((x + 15.7, 66.8, -210), (5.8, 17.3, 7.9), 'Iron', .65)
    lathe(c, Y, [(99, 16.45), (99, 29), (100, 30.8), (102, 30.8),
                 (102, 28), (116, 28), (116, 30.8), (118, 30.8),
                 (119, 29), (119, 16.45)], 'Bronze', True, 40)
    if side == 'L':
        part('LineL', (x, 84, -210), 'SpindleL')
        # Three turns at the shaft seal with a loose end for the tweezers.
        coil = [(x + 16.2 * cos(t), 87.5 - 7.8 * i / 96, -210 + 16.2 * sin(t))
                for i in range(97) for t in [6 * pi * i / 96]]
        curve(coil + [(x + 15, 79.2, -204), (x + 12, 78.5, -199),
                      (x + 7, 78.2, -195), (x + 1, 78.1, -192),
                      (x - 6, 77.9, -189), (x - 12, 77.7, -184)],
              1.07, 'Line', n=8)


def _belt(s, side):
    # Outer common tangents of two unequal circles, shared by both belt
    # edges. The roller sits tangentially on the outside of the return run.
    direction = atan2(144, 32)
    spread = acos((28 - 9.3) / hypot(144, 32))
    lo, hi = direction - spread, direction + spread

    def loop(y, offset):
        return [(s * (cx + (r + offset) * cos(t)), y, z + (r + offset) * sin(t))
                for cx, z, r, a, b, n in [(182, -66, 9.3, lo, hi, 15),
                                         (150, -210, 28, hi, lo + 2 * pi, 25)]
                for t in [a + (b - a) * i / n for i in range(n + 1)]]

    part('Belt' + side, (s * 150, 109, -210), 'Drive' + side)
    sweep([loop(y, offset) for y, offset in
           [(103, .13), (103, 2.25), (115, 2.25), (115, .13)]],
          'Rubber', closed=True)
    part('Motor' + side, (s * 182, 109, -66), 'Drive' + side)
    c = s * 182, 0, -66
    lathe(c, Y, [(98, 9.5), (99, 11.4), (102, 11.4), (102, 9.3),
                 (116, 9.3), (116, 11.4), (119, 11.4), (119, 6),
                 (126, 6)], 'Brass', n=24)
    cyl((s * 182, 97.7, -66), Y, 3.8, 1, 'Bronze', n=12)
    box((s * 182, 97.8, -59.6), (2.6, .65, 4.5), 'Cream')
    tx = s * (182 + 18.8 * cos(lo) + 3 * sin(lo))
    tz = -66 + 18.8 * sin(lo) - 3 * cos(lo)
    part('Tensioner' + side, (tx, 109, tz), 'Drive' + side)
    lathe((tx, 0, tz), Y, [(98, 3.7), (99, 6.5), (101, 6.5), (101, 4),
                            (123, 4)], 'Steel', n=20)
    box((tx, 97.95, tz), (5.2, .5, 1.45), 'Shadow')
    lathe((tx, 0, tz), Y, [(101, 3.9), (101, 6.3), (102, 7.15),
                            (116, 7.15), (117, 6.3), (117, 3.9)],
          'Honey', True, 20)
    box((tx + s * 3, 121.4, tz), (18, 4.8, 10), 'Steel', 1.2)
    box((tx, 120, tz + 7), (2.75, 4.8, 7), 'Yellow')


def _case(s, side):
    # The rear edge of the front deck and the port follow the tangent
    # to a 137 mm circle, leaving the 135 mm bristle sweep unobstructed.
    x = 150 * s
    part('Drive' + side, (x, 132, -210))

    def level(poly, y):
        return [(s * u, y, v) for u, v in poly]

    base = [(160.1, -85), (160.1, -49), (163, -42), (170, -38),
            (219, -38), (227, -42), (231, -49), (231, -81),
            (225, -94), (213, -105), (207, -119), (201, -210)]
    front = [(150 + 51 * cos(t), -210 - 51 * sin(t))
             for t in [i * pi / 20 for i in range(1, 21)]]
    base.extend(front + [(104, -176), (131, -114), (158, -88)])
    sweep([level(base, y) for y in (124, 132.5)], 'Pine', 1.5)
    # A continuous skirt follows the outer footprint. The lower shelf has
    # a bearing bore and stops just before the independently sliding port.
    inner = [(162, -85), (162, -50), (164.5, -44), (171, -40),
             (218, -40), (225, -44), (229, -50), (229, -80), (223, -93),
             (211, -104), (205, -118), (199, -210)]
    inner.extend([(150 + 49 * cos(t), -210 - 49 * sin(t))
                  for t in [i * pi / 20 for i in range(1, 21)]])
    inner.extend([(106, -176), (132.7, -115), (159.5, -89)])
    sweep([level(p, y) for p, y in [(base, 124.2), (base, 95.6),
                                    (inner, 95.6), (inner, 125)]],
          'Teal', closed=True)
    # Split the deck into a circular bearing housing and the belt neck.
    c = x, 0, -210
    lathe(c, Y, [(88.9, 32), (88.9, 47), (90, 50), (92, 50.5),
                 (97, 50.5), (97, 32)], 'Teal', True, 44)
    lathe(c, Y, [(89, 19), (89, 31.7), (90, 33), (96, 33), (96, 19)],
          'Brass', True, 36)
    lathe(c, Y, [(89.15, 15.25), (89.15, 18.7), (90, 19.4), (96, 19.4),
                 (96, 15.25)], 'Rubber', True, 32)
    for i in (-1, 1):
        cyl((x + i * 25.5, 88.8, -210), Y, 2.5, 1.8, 'Bronze', n=8)
    neck = [(160.1, -74), (227.5, -88.7), (212.5, -105), (206.5, -119),
            (200.5, -210)]
    # A concave half-round cutout closes the lower shelf against the
    # bearing shoulder without putting a solid plate across the axle.
    neck.extend([(150 + 44 * cos(t), -210 + 44 * sin(t))
                 for t in [i * pi / 16 for i in range(17)]])
    neck.extend([(99.5, -210), (104.5, -176), (131.5, -114), (158.4, -88)])
    sweep([level(neck, y) for y in (90.5, 96.7)], 'Pine', 1)
    box((s * 201, 122, -53), (2.7, 5.5, 7.6), 'Cream')

    part('Cover' + side, (s * 195, 92, -63), 'Drive' + side)
    # Angled leading edge, broad curved corners and a separate clear pane.
    border = [(160.7, -66), (162.3, -70), (165.4, -73),
              (222, -85.2), (227, -84), (230, -80), (230, -49),
              (227, -43), (220, -39), (171, -39), (164, -43), (160.7, -49)]
    def rim(y, scale):
        return level([(195 + (u - 195) * scale, -61 + (v + 61) * scale)
                      for u, v in border], y)
    sweep([rim(95.5, 1), rim(90, 1), rim(89, .97), rim(89, .81),
           rim(90, .78), rim(95.5, .78)], 'Teal', closed=True)
    sweep([rim(89.3, .93), rim(88.5, .93), rim(88.5, .85), rim(89.3, .85)],
          'Brass', closed=True)
    sweep([rim(91.7, .80), rim(93.6, .80)], 'Clear')
    box((s * 196, 89.6, -42), (19, 7.2, 8), 'Brass', 1.55)
    for i in (-1, 0, 1):
        box((s * 196 + i * 4.2, 85.95, -42), (1.7, .7, 4.3), 'Bronze')


def build():
    for s, side in ((1, 'L'), (-1, 'R')):
        _case(s, side)
        _belt(s, side)
        _shaft(s * 150, side)
        _disc(s * 150, side)
