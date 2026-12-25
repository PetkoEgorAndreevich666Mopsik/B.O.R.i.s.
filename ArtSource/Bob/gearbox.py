"""Bob's PR-2, in the same front-facing millimetre coordinates as build_bob."""
from math import acos, cos, pi, radians, sin, sqrt, tan


SHAFT = (25, 231)
SCREWS = ((-145, 341), (105, 151))
SOCKET = (-155, 200)
Z = (0, 0, 1)


def _ring(api, xy, inner, outer, start, end, color, count=24):
    x, y = xy
    angles = [i * 2 * pi / count for i in range(count)]
    api.sweep([[(x + r*cos(a), y + r*sin(a), z) for a in angles]
               for r, z in ((inner, start), (outer, start), (outer, end), (inner, end))],
              color, closed=True)


def _lid(api):
    """Split the cover at each bore's centreline to keep all four holes open."""
    def lower_edge(x, y, w, h, radius):
        return [(x + sign*(w/2-radius) + radius*cos(a), y-h/2+radius + radius*sin(a))
                for sign, start in ((-1, pi), (1, 1.5*pi))
                for a in [start + i*pi/12 for i in range(7)]]

    def bore(xy, r, n):
        x, y = xy
        return [(x-r*cos(i*pi/n), y-r*sin(i*pi/n)) for i in range(n+1)]

    # Each strip and the corresponding vertical walls share edge vertices.
    x, y = SOCKET
    socket = [(x-29, y), *lower_edge(x, y, 58, 36, 6), (x+29, y)]
    rows = [bore(SCREWS[1], 8, 8), socket, bore(SHAFT, 20, 16), bore(SCREWS[0], 8, 8)]
    bottom = lower_edge(-20, 246, 380, 340, 32)
    top = [(x, 492-y) for x, y in bottom]
    outer = [*bottom, *((170, row[0][1]) for row in rows), *reversed(top),
             *((-210, row[0][1]) for row in reversed(rows))]
    strips, loops = [], [outer]
    previous = bottom
    for lower in rows:
        y = lower[0][1]
        upper = [(x, 2*y-v) for x, v in lower[1:-1]]
        loops.append(lower + list(reversed(upper)))
        strips.append(previous + [(170, y), *reversed(lower), (-210, y)])
        previous = [(-210, y), lower[0], *upper, lower[-1], (170, y)]
    strips.append(previous + list(reversed(top)))

    index = {pt: i for i, pt in enumerate(p for loop in loops for p in loop)}
    n = len(index)
    verts = [(x, y, z) for z in (-35, -15) for x, y in index]
    faces = [[index[p]+offset for p in strip] for strip in strips for offset in (0, n)]
    for loop in loops:
        for p, q in zip(loop, loop[1:]+loop[:1]):
            a, b = index[p], index[q]
            faces.append([a, b, b+n, a+n])
    api.shape(verts, faces, 'Oxide', 2)
    _ring(api, SHAFT, 18, 48, -39, -34, 'Iron', 36)
    _ring(api, SHAFT, 17, 43, -43, -38, 'Steel', 36)
    _ring(api, SHAFT, 16, 26, -45, -42, 'Iron', 32)


def _bolt(api, name, xy):
    """A six-sided well cut into a round cap with a dark floor."""
    x, y = xy
    api.part(name, (x, y, -41), 'Drive')
    api.cyl((x, y, 13), Z, 6, 104, 'Iron', n=12)
    api.cyl((x, y, -36.6), Z, 19, 3, 'Rubber', n=20)
    angles = [i*pi/12 for i in range(24)]
    def section(r, z, hexagonal=False):
        return [(x+s*cos(a), y+s*sin(a), z) for a in angles
                for s in [r/cos(a % (pi/3) - pi/6) if hexagonal else r]]
    api.sweep([section(16, -37), section(16, -45), section(14, -47),
               section(7, -47, True), section(7, -40, True)], 'Iron')
    api.cyl((x, y, -40.5), Z, 7.8, 1.5, 'Shadow', n=6)


def _teeth(api, xy, count, color, chipped=False):
    # Module 6, 22.5 degree involute. Leave 0.5 mm clearance per flank.
    x, y = xy
    pitch = count * 3
    pressure = radians(22.5)
    base = pitch*cos(pressure)
    root, tip = pitch-7.5, pitch+6
    width = pi/(2*count) - .5/pitch + tan(pressure) - pressure
    flank = [(width+.005, root), (width, base)]
    for r in (pitch, pitch+3, tip):
        a = acos(base/r)
        flank.append((width-tan(a)+a, r))
    # The output has a gap at 3 o'clock. The input tooth points at the
    # corresponding valley on the output at 135 degrees (10.5 pitches).
    profile = []
    for i in range(count):
        centre = 2*pi*i/count + (0 if chipped else -pi/4)
        if chipped and i == 0:
            profile.extend([(-width-.005, root), (-.054, root+4), (-.022, root+1),
                            (.025, root+2.5), (.053, root+1), (width+.005, root)])
        else:
            profile.extend((centre-a, r) for a, r in flank)
            profile.extend((centre+a, r) for a, r in reversed(flank))
    api.sweep([[(x+(r-inset)*cos(a), y+(r-inset)*sin(a), z) for a, r in profile]
               for z, inset in ((-3, 1.2), (-1.5, 0), (20, 0), (21.5, 1.2))], color)


def build(api):
    api.part('Drive', (-20, 246, 25))

    def rim(inset, z):
        return [(x, y, z) for x, y in api.rect(-20, 246, 380-2*inset, 340-2*inset, 32-inset)]

    api.sweep([rim(5, 85), rim(0, 80), rim(0, -10), rim(2, -12),
               rim(13, -12), rim(13, 67), rim(17, 71)], 'Oxide')
    api.sweep([rim(3, -14.9), rim(3, -11.8), rim(11, -11.8), rim(11, -14.9)],
              'Rubber', closed=True)
    api.box((-20, 246, 71), (346, 306, 4), 'Deep', radius=16)
    for xy in SCREWS:
        _ring(api, xy, 7, 19, -12, 70, 'Oxide')
        _ring(api, xy, 7, 13, -14, -11, 'Iron', 16)
        _ring(api, xy, 7, 9, -14.5, -13, 'Steel', 16)

    # The fixed motor sits behind the pinion, clear of the upper screw.
    motor = (25-126/sqrt(2), 231+126/sqrt(2))
    api.cyl((*motor, 48), Z, 55, 45, 'Steel', 2, 28)
    api.cyl((*motor, 26), Z, 50, 5, 'Brass', 1, 28)
    api.cyl((*SHAFT, 47), Z, 35, 46, 'Iron', 2)
    api.cyl((*SHAFT, 25), Z, 26, 4, 'Steel', 1)
    api.outline([(127, 216), (130, 221), (140, 218), (141, 214),
                 (130, 210), (125, 213)], 57, 70, 'Bone', 1)

    # The socket stays on the motor housing as the lid slides off.
    x, y = SOCKET
    api.box((x, y, 21), (54, 32, 98), 'Iron', 2, 5)
    def socket_edge(w, h, z):
        return [(px, py, z) for px, py in api.rect(x, y, w, h, 4, 3)]
    api.sweep([socket_edge(52, 30, -26), socket_edge(52, 30, -42),
               socket_edge(43, 21, -42), socket_edge(43, 21, -26)], 'Cream', closed=True)
    for dx in (-10, 10):
        api.box((x+dx, y, -34), (6, 10, 14), 'Gold', 1)

    api.part('DriveLid', (-20, 246, -25), 'Drive')
    _lid(api)
    _bolt(api, 'DriveA', SCREWS[0])
    _bolt(api, 'DriveB', SCREWS[1])
    api.part('Gear', (*SHAFT, 0), 'Drive')
    _teeth(api, SHAFT, 28, 'Bone', chipped=True)
    _ring(api, SHAFT, 53, 57, -4.5, -2, 'Cream', 36)
    api.cyl((*SHAFT, -4), Z, 32, 6, 'Brass', 1.2)
    api.cyl((*SHAFT, -7), Z, 26, 5, 'Iron', 1)
    api.cyl((*SHAFT, -50.1), Z, 15, 145.8, 'Steel', 1.5, 28)
    api.part('Pinion', (*motor, 0), 'Drive')
    _teeth(api, motor, 14, 'Brass')
    api.cyl((*motor, -4), Z, 18, 6, 'Gold', 1)
    api.cyl((*motor, 6.6), Z, 12, 33.2, 'Steel', 1)

    api.part('Plug', (x, y, -65), 'Hull')
    api.box((x, y, -58.25), (64, 42, 32), 'Cream', 2, 7)
    for dx in (-24, 24):
        api.box((x+dx, y, -74), (5, 25, 4), 'Bone', 1, 2)
    api.cyl((x, y, -79), Z, 13, 11, 'Iron', 1, 16)
    api.cyl((x, y, -86), Z, 10, 8, 'Rubber', 1, 16)
