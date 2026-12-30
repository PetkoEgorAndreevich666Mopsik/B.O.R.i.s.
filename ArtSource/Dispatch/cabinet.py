"""C-07 switchboard. Profiles in mm, measured from the back of the enclosure.

Keep the rail pitches, pivots and flat writing surface in step with
FirstArrival.Dispatch and FirstArrival.Ink. Positive depth faces the operator.
"""
from math import sin, cos, pi


def make_board(g):
    g.pigment('Black', '353333', 34, 46)
    datum = (-2520, 1510, 231)
    g.section('Box', datum)
    _case(g)
    _rails(g, datum)
    _cover(g, datum)
    _harness(g, datum)
    _door(g, datum)


def _slot(g, x, y, d, radius, angle=.67):
    """Milled, slotted screw with an oxidised seat."""
    g.disk((x, y, d+.7), radius*1.16, 1.4, 'Seal', n=12)
    g.turn((x, y, d), [(1.35, radius), (3, radius), (4.5, radius*.8)], 'Nickel', n=12)
    g.box((x, y, d+4.7), radius*1.52, radius*.25, .5, 'Ink', angle=angle)


def _case(g):
    box, disk, frame, girder = g.box, g.disk, g.frame, g.girder
    # The left fold has a real opening so the loom can run through the gland.
    box((0, 0, 8), 799, 707, 16, 'Black', 16, 4)
    for s in (-1, 1):
        girder((0, s*345, 99), 790, 16, 166, 'Black')
    girder((387, 0, 99), 16, 674, 166, 'Black')
    for bottom, top in [(-337, -4), (62, 337)]:
        girder((-387, (bottom+top)/2, 99), 16, top-bottom, 166, 'Black', 1.6)
    for back, front in [(16, 53), (119, 182)]:
        girder((-387, 29, (back+front)/2), 16, 66, front-back, 'Black', 1.6)
    frame((0, 0, 193), 814, 716, 26, 20, 49, 'Black', 4)
    frame((0, 0, 208), 749, 656, 6, 13, 12, 'Seal', 1)
    # Recessed strike over the cam. The inside face of the flange starts
    # at x=-358, clear of both the swinging tongue and the removable apron.
    girder((-355, 0, 204.2), 12, 33, 1.8, 'Iron', .35)
    for u in (-382, 382):
        for h in (-334, 334):
            _slot(g, u, h, 206, 11, .7+u*.00074)
    # Matching stand-offs on the cabinet and the two parking studs to the left.
    for u in (-315, 315):
        for h in (-281, 281):
            disk((u, h, 90), 12, 148, 'Iron', n=12)
            disk((u, h, 168.5), 16, 9, 'Nickel', n=12)
        disk((u-955, 281, 6), 15, 12, 'Iron', n=16, bevel=1)
        disk((u-955, 281, 12.3), 8, 2, 'Nickel', n=10)
    # A swept elbow and a proper annular gland. The clips clear the stored cover.
    bend = [(-438-92*sin(a*pi/24), 121-92*cos(a*pi/24), 86) for a in range(13)]
    g.pipe([(-425, 29, 86), *bend, (-530, 1421, 86)], 34, 'Iron', 24)
    g.turn((-395, 29, 86), [(-29, 38), (-23, 42), (-12, 42), (-10, 48),
                             (0, 48), (0, 36), (17, 36), (20, 32), (-29, 32)],
           'Nickel', 'x', n=24, loop=True)
    for h in (208, 731, 1251):
        box((-530, h, 25), 134, 48, 50, 'Black', 8, 2)
        disk((-530, h, 86), 42, 38, 'Iron', 'y', n=20, bevel=2)
        for u in (-580, -480):
            _slot(g, u, h, 50, 7)


def _rails(g, datum):
    x, y, z = datum
    box, disk, girder = g.box, g.disk, g.girder
    for i, h in enumerate((174, 0, -174)):
        # Hat-section rail and insulated abutments at either end.
        girder((10, h, 54), 646, 40, 22, 'Iron', 2)
        for u in (-300, 310):
            girder((u, h, 30), 28, 34, 28, 'Black')
            _slot(g, u, h, 65, 7)
        for v in (-1, 1):
            girder((10, h+v*18, 71), 650, 8, 14, 'Nickel', 1)
        for k in range(10):
            u = -169+(k-1)*48 if k else -240
            w = 46 if k else 92
            box((u, h, 116), w, 104, 77, 'Porcelain', 3, 1.5, segments=1)
            box((u, h, 167), w-2 if k else 86, 91, 28, 'Cream', 3, 1.6, segments=1)
            for v in (-1, 1):
                _slot(g, u+(0 if k else v*28), h+v*32, 181, 5, .4+.8*sin(k*11+i+v))
            if k:
                box((u, h, 183), 24, 32, 9, 'Ink', 3, 1, segments=1)
                box((u, h+6, 192), 28, 14, 16, 'Rail', 3, 1, segments=1)
                girder((u, h+8, 200), 18, 1.8, 1.5, 'Iron', .2)
                # Individual ferrules, with the insulation seated in the top socket.
                disk((u, h+53, 127), 7, 4, 'Seal', 'y', 10)
                disk((u, h+58, 127), 4.6, 7, 'Nickel', 'y', 10)
            else:
                for side in (-1, 1):
                    _slot(g, u+side*28, h-side*32, 181, 5, 1.32+side*.44)
                for col in range(4):
                    girder((u+4*col-6, h+32, 181.7), 1.8, 8, 1.6, 'Iron', .25)
                box((u, h, 181), 77, 41, 4, 'Seal', 5, 1)
        # Blanking plates beside the group. The terminal strip sits
        # beyond the aperture, revealed only after the cover is unclipped.
        girder((263, h, 116), 50, 93, 77, 'Porcelain', 2)
        girder((317, h, 102), 51, 95, 48, 'Ink', 2)
        for j in range(3):
            v = h+(j-1)*29
            box((317, v, 141), 50, 27, 30, 'Buff' if i == 2 else 'Blue', 3, 1)
            for u in (305, 329):
                _slot(g, u, v, 156, 6)
        for k in range(7):
            girder((242+6.35*k, h, 168), 5, 89, 28, 'Cream', 1)
        g.section('Breaker'+str(i), (x-240, y+h, z+181))
        disk((0, 0, 0), 12, 66, 'Ink', 'x', 16)
        for u in (-17, 17):
            box((u, 0, 13), 30, 23, 25, 'Signal', 4, 2)
        box((0, 0, 26), 67, 12, 16, 'Signal', 4, 2)
        girder((0, 0, 34), 7, 8, 1.4, 'Cream', .5)
        g.section('Box', datum)


def _cover(g, datum):
    g.section('Apron', datum)
    for h, n in [(-267, 80), (-87, 63), (87, 63), (267, 80)]:
        g.girder((0, h, 180), 570, n, 12, 'Porcelain', 1.8)
    for u in (-315, 315):
        g.girder((u, 0, 180), 62, 614, 13, 'Porcelain', 2)
        for h in (-281, 281):
            _slot(g, u, h, 186.5, 9, .61+sin(h+u))


def _harness(g, datum):
    g.section('Harness', datum)
    # All 27 leads have a terminal, an independent depth lane and a unique
    # exit location in the 64 mm bore. The top loops take the outside bend.
    insulation = ('Iron', 'Hide', 'Ink', 'Iron', 'Hide', 'Blue', 'Ink', 'Hide', 'Blue')
    for i, h in enumerate((174, 0, -174)):
        for k in range(9):
            u = -169+48*k
            d = 110-6*k
            end = 29+(1-i)*12
            branch = -361+i*17
            up = 1 if i == 2 else -1
            slack = h+89+13*sin(1.82*k+.56*i)
            path = [(u, h+60, 127), (u, h+67, 127), (u-4, h+75, 125),
                    (u-12, h+81, 119), (u-25, h+85, (d+125)*.5),
                    (u-38, h+90, d), (u-65, slack, d),
                    ((u-65+branch+30)*.5, h+92+15*cos(2*k+i), d),
                    (branch+30, h+79+6*sin(k*2.6+i), d),
                    (branch+11, h+79+up*6, d), (branch+3, h+79+up*14, d),
                    (branch, h+79+up*22, d), (branch, end-up*23, d),
                    (branch-4, end-up*10, d), (branch-13, end-up*3, d),
                    (branch-23, end, d), (-424.7, end, d)]
            g.pipe(path, 2.4, insulation[k], 7)


def _door(g, datum):
    x, y, z = datum
    origin = x+381, y, z+224
    box, disk, girder = g.box, g.disk, g.girder
    g.section('Shutter', origin)
    # Raised folded edge and sealed window. There is no hidden panel behind
    # this opening. Both views through the glass show real geometry.
    girder((-299, 0, 0), 556, 636, 19, 'Black', 1.2)
    # Fold the stile around the lock spindle. The escutcheons hide the
    # clearance slot on both faces, leaving a continuous bore for rotation.
    for k in (-1, 1):
        girder((-701, k*165, 0), 76, 306, 19, 'Black', .45)
    girder((-730.5, 0, 0), 17, 24, 19, 'Black', .32)
    girder((-680.5, 0, 0), 35, 24, 19, 'Black', .32)
    for k in (-1, 1):
        girder((-620, 264*k, 0), 86, 108, 19, 'Black', 1.2)
    g.frame((-382, 0, 0), 734, 656, 25, 15, 13, 'Black', 3)
    girder((-620, 0, 0), 86, 421, 7, 'Ice', 1)
    g.frame((-620, 0, 0), 100, 434, 23, 9, 10, 'Seal', 1)
    for side in (-1, 1):
        g.frame((-620, 0, 14*side), 118, 454, 12, 11, 16, 'Iron', 2)
        for k in (-1, 1):
            box((-294, k*246, 13*side), 471, 23, 14, 'Black', 11, 5)
            for h in (-217, 217):
                if side == 1:
                    _slot(g, -620+k*49, h, 20, 6, .65+k*.21)
                else:
                    disk((-620+k*49, h, -21), 5.6, 3, 'Nickel', n=12)
    for h in (-209, 209):
        # The fixed knuckles flank the moving one. A single hinge pin runs
        # all the way through, with narrow seams left at the turning surfaces.
        g.section('Box', datum)
        disk((381, h, 224), 7, 102, 'Iron', 'y', 18)
        for sign in (-1, 1):
            yd = h+sign*34
            disk((381, yd, 224), 12, 29, 'Iron', 'y', 18, 1.8)
            disk((381, h+sign*50, 224), 9, 4, 'Nickel', 'y', 16, 1)
            girder((381, yd, 210), 17, 19, 14, 'Iron', 1)
        g.section('Shutter', origin)
        g.turn((0, h, 0), [(-18, 8), (-18, 11), (-16, 12), (16, 12),
                           (18, 11), (18, 8)], 'Iron', 'y', 18, loop=True)
        girder((-15, h, 0), 10, 30, 12, 'Iron', 1)
    for side in (-1, 1):
        g.turn((-710, 0, side*13), [(-5.2, 11), (-5.2, 27), (-4, 29),
                                   (4, 29), (5.2, 27), (5.2, 11)], 'Iron', n=24, loop=True)
    # A short butterfly handle winds clockwise and clears the sight glass.
    for step in range(8):
        a = (.22+.03*step)*pi
        box((-710+35*cos(a), 35*sin(a), 10), 2.4, 2.8, 1.3, 'Buff', angle=a)
    g.section('Latch', (origin[0]-710, y, origin[2]+30))
    disk((0, 0, -31), 10, 59, 'Nickel', n=18)
    box((0, 0, 0), 22, 59, 23, 'Hide', 8, 3)
    disk((0, 0, 9), 17, 12, 'Iron', n=20, bevel=2)
    disk((0, 0, 16), 12, 7, 'Nickel', n=14, bevel=1.6)
    box((-8, 0, -54), 38, 15, 6, 'Nickel', 4, 1.3)
    disk((0, 0, -60), 12, 9, 'Iron', n=6, bevel=1)
    g.section('Shutter', origin)
    g.extrude((-252, 82, 10), [(-64,-46), (64,-46), (0,65)], 1.6, 'Ochre', .45)
    g.extrude((-252, 82, 11), [(-53,-41), (53,-41), (0,53)], 1, 'Black')
    g.extrude((-252, 82, 12), [(3,29), (-13,-8), (2,-7), (-4,-34), (17,3), (-2,0), (14,29)], 1.2, 'Ochre')
