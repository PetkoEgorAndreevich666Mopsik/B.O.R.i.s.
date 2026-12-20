"""Dust pan and paddle cassette. Dimensions in mm, Y up, drawer exits along +Z."""
from random import Random

from zh_parts import *


def _footprint(inset, height):
    return [(x, height, z)
            for x, z in rect(0, 210, 300 - 2*inset, 250 - 2*inset, 19 - inset, 4)]


def _tray():
    """One closed tray mesh with real apertures through its four walls."""
    part('Drawer', (0, 110, 210))
    verts, faces = [], []

    # Two faces of the acrylic pane are seen in series. Keep it clearer than
    # the smoked belt covers so the changing level remains readable in shade.
    lens = materials['BinLens'] = materials['Clear'].copy()
    lens.name = 'Zhuzha_BinLens'
    lens.diffuse_color = (.81, .88, .91, .065)
    shader = next(n for n in lens.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Base Color'].default_value = lens.diffuse_color
    shader.inputs['Alpha'].default_value = lens.diffuse_color[3]

    def ring(points):
        i = len(verts)
        verts.extend(points)
        return list(range(i, len(verts)))

    def bridge(a, b, walls=False):
        for i in range(len(a)):
            if walls and i % 5 == 4:
                continue
            j = (i + 1) % len(a)
            faces.append([a[i], a[j], b[j], b[i]])

    def surround(panel, aperture):
        # Match each straight edge to a curved window. Keep the fans planar.
        for i in range(4):
            j = (i + 1) % 4
            for k in range(5*i, 5*i+4):
                faces.append([panel[i], aperture[k], aperture[k+1]])
            faces.append([panel[i], aperture[5*i+4], aperture[5*j], panel[j]])

    profile = [(8, 56), (4, 57), (1.2, 60), (0, 64), (0, 66),
               (0, 150), (0, 158), (1, 160), (3, 161), (6, 161),
               (8, 159), (8, 150), (8, 66), (10, 64)]
    loops = [ring(_footprint(d, h)) for d, h in profile]
    for i in range(len(loops)-1):
        bridge(loops[i], loops[i+1], i in (4, 11))
    faces.extend([loops[0], loops[-1]])

    # Centre of the aperture, tangent, outward normal, width, height and corner.
    openings = [
        ((0, 106, 335), (-1, 0, 0), Z, 252, 66, 16),
        ((-150, 106, 245), (0, 0, -1), (-1, 0, 0), 126, 58, 13),
        ((0, 114, 85), X, (0, 0, -1), 254, 58, 7),
        ((150, 106, 245), Z, X, 126, 58, 13),
    ]
    for side, (center, tangent, normal, w, h, radius) in enumerate(openings):
        i = side*5+4
        j = (i+1) % 20

        def rim(depth, grow):
            return [Vector(center) + Vector(tangent)*s + Vector(normal)*depth + Vector(Y)*v
                    for s, v in rect(0, 0, w+2*grow, h+2*grow, radius+grow, 4)]

        edges = [ring(rim(d, g)) for d, g in [(0, 1), (-1, 0), (-7, 0), (-8, 1)]]
        for a, b in zip(edges, edges[1:]):
            bridge(a, b)
        for lower, upper, edge in [(4, 5, edges[0]), (12, 11, edges[-1])]:
            surround([loops[upper][j], loops[upper][i],
                      loops[lower][i], loops[lower][j]], edge)
        if side == 2:
            continue  # Inlet for the paddles, left clear.
        sweep([rim(d, g) for d, g in [(-6, .15), (-.7, .15), (.5, 1.8),
                                      (1.6, 1), (2.2, -.5), (2.2, -3.4),
                                      (1, -5), (-6, -5)]], 'Rubber', closed=True)
        sweep([rim(-4.5, -4.7), rim(-2.5, -4.7)], 'BinLens')
    shape(verts, faces, 'Teal')
    sweep([_footprint(d, h) for d, h in [(1.8, 160.8), (1.8, 163),
                                         (3, 164), (6, 164), (7, 160.8)]],
          'Pine', closed=True)
    for sign in (-1, 1):
        box((135.75*sign, 144, 108), (12, 15, 20), 'Pine', 2)
        cyl((135.75*sign, 144, 110), X, 6, 13, 'Bronze', .8, 16)

    # Recessed-looking skid plate. Even the screw slots clear the caster bridge
    # (Y = 54) when the full drawer passes over it.
    sweep([[(x, y, z) for x, z in rect(0, 191, w, h, r, 4)]
           for w, h, r, y in [(254, 152, 13, 56.3), (254, 152, 13, 55.4),
                              (253, 151, 12.5, 55.1), (249, 147, 10.5, 55.1),
                              (248, 146, 10, 55.4), (248, 146, 10, 56.3)]],
          'Pine', closed=True)
    for x in (-113, 113):
        for z in (129, 253):
            cyl((x, 55.65, z), Y, 5.3, 1.35, 'Brass', .4, 16)
            box((x, 54.9, z), (7, .45, 1.1), 'Bronze', .12)

    # Nested blades park below the rear sight glass, clear of the duct
    # (Z = 103..227). A lip on each blade overlaps the next when extended.
    def shutter_plate(y, z, depth, material):
        sweep([[(x, h, t) for x, t in rect(0,z,282,depth,11,5)]
               for h in (y-.7, y+.7)], material, .25)
    shutter_plate(158, 281, 90, 'Clear')
    for sign in (-1, 1):
        box((sign*140.1, 152.3, 210), (4, 1, 210), 'Bronze', .3)
        box((sign*139, 158.7, 281), (6.6, 1.6, 69), 'Brass', .35)
    box((0, 158.4, 237), (261, 1.5, 3), 'Teal', .45)
    for name, y, z, col in [('OutletRear', 156, 282, 'Teal'),
                            ('OutletFront', 154, 283, 'Pine')]:
        part(name, (0, y, z), 'Drawer')
        shutter_plate(y, z, 86, col)
        box((0, y+.45, z-40), (260, 1.1, 3), 'Brass', .35)
        for x in (-36, 0, 36):
            for d in (-1, 1):
                rod((x, y+.7, z-31), (x+7*d, y+.7, z-24), .5, 'Cream', 0, 8)

    part('DrawerLatch', (0, 152, 334), 'Drawer')
    box((0, 152, 335), (44, 9, 6), 'Bronze', 1, 4)
    box((0, 152, 340), (56, 18, 7), 'Brass', 2, 8)
    for y, w in [(147.5, 42), (152, 48), (156.5, 42)]:
        box((0, y, 344), (w, 2.5, 2), 'Gold', .55, 1)

    # The scoop ends at 105 mm. Close the flap behind it even when parked.
    part('InletFlap', (0, 144, 110), 'Drawer')
    cyl((0, 144, 110), X, 4, 273, 'Brass', 0, 16)
    box((0, 144, 140), (255, 4, 61), 'Iron', 1)
    box((0, 144, 170), (257.6, 5, 4), 'Rubber', 1)


def _sand():
    """Pull the whole load out by hiding SandPile or scale its height from the floor."""
    part('SandPile', (0, 64, 210), 'Drawer')
    rng = Random(702)
    corners = rect(0, 217, 280, 216, 13, 5)
    border = []
    for i, a in enumerate(corners):
        b = corners[(i+1) % len(corners)]
        count = max(1, round(hypot(a[0]-b[0], a[1]-b[1])/36))
        border.extend((a[0]+(b[0]-a[0])*j/count, a[1]+(b[1]-a[1])*j/count)
                      for j in range(count))
    rings = [[(x*.982, 64, 217+(z-217)*.982) for x, z in border]]
    for t in (0, .14, .3, .46, .62, .76, .87, .95):
        row = []
        for x, z in border:
            x = x*(1-t) + 23*t
            z = z*(1-t) + 246*t
            y = 71 + 43*t + .104*(z-109) + 3*sin(x*.053 + z*.023)
            y += max(0, (z-210)/115) * (14 + 3*cos(.041*x)) * (1-t)
            row.append((x, y + rng.uniform(-1.3, 1.3), z))
        rings.append(row)
    rings.append([(23 + (x-23)*.025, 130, 246 + (z-246)*.025) for x, z in border])
    sweep(rings, 'Sand')
    # Tiny faceted grains are embedded in the pile, including along the windows.
    centers = []
    for j in range(246):
        k = 0 if j < 110 else rng.randrange(1, 7)
        i = rng.randrange(6, 13) if k == 0 else rng.randrange(len(border))
        u, v = rng.random(), rng.random()
        if k == 0:
            v = .43 + .57*v
        a = Vector(rings[k][i]).lerp(Vector(rings[k][i-1]), u)
        b = Vector(rings[k+1][i]).lerp(Vector(rings[k+1][i-1]), u)
        center = a.lerp(b, v)
        if any((p-center).length_squared < 16 for p in centers):
            continue
        centers.append(center)
        r = rng.uniform(.8, 1.8)
        shape([center+Vector(axis)*r*s for axis in (X, Y, Z) for s in (-1, 1)],
              [[x, y, z] for x in (0, 1) for y in (2, 3) for z in (4, 5)],
              rng.choice(('Straw', 'StrawLight', 'StrawDark', 'Honey')))


def _runners():
    part('BinFrame')
    for sign in (-1, 1):
        box((sign*166, 109, 165), (15, 115, 156), 'Pine', 3)
        box((sign*166, 157, 278), (15, 18, 87), 'Teal', 2)
        box((sign*166, 103, 284), (13, 101, 16), 'Pine', 3)
        box((sign*151, 50, 206), (39, 10, 237), 'Iron', 2)
        box((sign*139, 55, 202), (10, 2, 222), 'Bronze', .7)
    box((0, 50, 285), (329, 8, 48), 'Teal', 2)
    for x in (-114, 114):
        cyl((x, 46, 285), Y, 6, 4, 'Brass', 1, 16)
        box((x, 44, 285), (7, 1, 1.3), 'Shadow', .2)
    part('Caster', (0, 48, 285))
    cyl((0, 45, 285), Y, 29, 4, 'Iron', 1, 28)
    for sign in (-1, 1):
        box((sign*18, 33, 285), (6.2, 23, 21), 'Teal', 2)
        cyl((sign*18, 21, 285), X, 10, 7, 'Teal', 1, 20)
        cyl((sign*22, 21, 285), X, 6, 3, 'Brass', .8, 16)
    part('CasterWheel', (0, 21, 285), 'Caster')
    lathe((0, 21, 285), X, [(-13, 12), (-13, 16), (-11, 19), (-7, 21),
                           (7, 21), (11, 19), (13, 16), (13, 12)], 'Rubber', n=24)
    cyl((0, 21, 285), X, 5, 34, 'Steel', 0, 14)


def _scoop():
    # The tray slides clear of the projecting upper lip before the cassette drops.
    part('RollerCaddy', (0, 132, -30))
    for sign in (-1, 1):
        x = sign*155
        box((x, 84, -30), (6, 96, 40), 'Teal', 2)
        cyl((x, 40, -30), X, 20, 7, 'Teal', 1, 24)
        cyl((sign*153, 40, -30), X, 14, 5, 'Bronze', .7, 16)
        box((x, 33, 1), (6, 24, 28), 'Teal', 1.5)
        box((sign*144, 32, 18), (29, 20, 12), 'Pine', 2)
    # Paddles sweep up towards +Z. The wear surface follows a 42 mm arc and
    # flattens out at the inlet. Wall thickness increases towards the supports.
    ramp = [(40-42*cos(a), -30+42*sin(a)) for a in (.42, .57, .72, .87, 1.02)]
    ramp += [(85, 46), (94, 56), (99, 69), (100, 84), (98, 105),
             (94, 105), (95, 84), (94, 69), (89, 59), (81, 51),
             (12, 10), (4, 4), (1, -4)]
    sweep([[(x, y, z) for y, z in ramp] for x in (-122, 122)], 'Iron')
    box((0, 7, 15), (300, 8, 10), 'Brass', 1.7)
    for sign in (-1, 1):
        wall = [(5, 1), (15, 4), (38, 12), (50, 12.4), (89, 39), (109, 58),
                (109, 83), (96, 83), (92, 68), (80, 49), (23, 19), (9, 19)]
        sweep([[(sign*x, y, z) for y, z in wall] for x in (121, 131)], 'Pine', .6)
        box((sign*145, 16, 15), (18, 18, 9), 'Teal', 1.6)
    for sign, side in ((-1, 'R'), (1, 'L')):
        part('RollerBolt' + side, (sign*145, 3, 15), 'RollerCaddy')
        cyl((sign*145, 2.5, 15), Y, 4.7, 2.5, 'Brass', .7, 16)
        box((sign*145, 1.25, 15), (6.5, .7, 1.1), 'Shadow', .15)
        cyl((sign*145, 12, 15), Y, 2.7, 18.6, 'Steel', .3, 12)

    part('Roller', (0, 40, -30), 'RollerCaddy')
    cyl((0, 40, -30), X, 30, 300, 'Rubber', 1, 32)
    cyl((0, 40, -30), X, 8, 314, 'Steel', .5, 16)
    for a in angles(12):
        profile = [(29, a-.09), (29, a+.09), (40, a+.034), (40, a-.044)]
        sweep([[(x, 40-r*cos(t), -30+r*sin(t)) for r, t in profile]
               for x in (-148, 148)], 'Iron', .7)


def build():
    _tray()
    _sand()
    _runners()
    _scoop()
