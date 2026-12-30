"""Landing riser. Executed in sector.py's authoring frame, Y up."""


def riser(cx=2.637, cz=-2.43):
    base = V((cx, 0, cz))
    mill = p('78736D')
    cast = p('474549')
    bright = p('ABA092')
    brass = p('99744F')
    oxide = p('584338')

    def sleeve(mat, lo, hi, radius, bevel=0):
        rod(mat, base+y*lo, base+y*hi, radius, 40, bevel)

    def fasteners(h, sign, count, pitch):
        # The bearing washer sits under the nut. Two threads stand proud.
        up = y*sign
        for i in range(count):
            a = tau*(i+.5)/count
            pos = base + y*h + (x*cos(a)+z*sin(a))*pitch
            rod(steel, pos-up*.002, pos+up*.004, .017, 10)
            rod(bright, pos+up*.003, pos+up*.018, .014, 6)
            rod(mill, pos+up*.016, pos+up*.024, .0085, 8)

    sleeve(cast, -.013, 3.46, .154)
    # Sealed deck penetrations with sockets and opposing anchor bolts.
    for h, sign in ((0, 1), (3.445, -1)):
        def seat(mat, a, b, radius, bevel):
            sleeve(mat, h+sign*a, h+sign*b, radius, bevel)
        seat(dark, -.008, .024, .214, .004)
        seat(steel, .019, .092, .211, .006)
        seat(mill, .079, .096, .209, .003)
        seat(iron, .088, .124, .169, .006)
        fasteners(h+sign*.096, sign, 12, .189)

    # A newer spool bolted between the two older lengths of pipe.
    sleeve(mill, 1.055, 1.523, .157)
    for h in (1.06, 1.52):
        sleeve(void, h-.009, h+.009, .183)
        for sign in (-1, 1):
            sleeve(steel, h+sign*.006, h+sign*.039, .207, .004)
            sleeve(edge, h+sign*.008, h+sign*.014, .208, .0015)
            sleeve(mill, h+sign*.032, h+sign*.058, .167, .005)
            sleeve(oxide, h+sign*.055, h+sign*.064, .161, .002)
            fasteners(h+sign*.039, sign, 12, .187)
        for i in range(12):
            a = tau*(i+.5)/12
            pos = base+y*h + (x*cos(a)+z*sin(a))*.187
            rod(iron, pos-y*.012, pos+y*.012, .009, 8)

    # Wall shoes and gusseted cantilevers on the near face of the pier.
    for h in (.78, 1.86):
        shoe = V((GATE-.033, h, -2.69))
        box(iron, shoe, (.202, .21, .028), .006)
        for side in (-1, 1):
            for end in (-1, 1):
                cap(shoe+x*(.074*side)+y*(.077*end)+z*.012, z, .013)
        box(steel, (shoe.x, h, (shoe.z+cz)/2), (.068, .079, cz-shoe.z), .004)
        beam(steel, (shoe.x+.022, h, cz), (cx+.151, h, cz), .062, .073, .004)
        beam(iron, shoe-x*.041, (cx+.164, h, cz-.024), .031, .059, .003)
        sleeve(dark, h-.042, h+.042, .16, .004)
        sleeve(mill, h-.034, h+.034, .172, .004)
        for side in (-1, 1):
            for end in (-1, 1):
                box(steel, base+y*h+z*(side*.181)+x*(end*.011), (.015,.058,.035), .003)
            pt = base+y*h+z*(side*.186)
            rod(bright, pt-x*.031, pt+x*.029, .012, 6)
            rod(iron, pt-x*.037, pt+x*.01, .007, 8)

    # Pressure takeoff and isolating cock. The dial faces the lift centre.
    R = rot('Y', .53)
    front, right = R@(-z), R@x
    tap = base + y*1.86
    stem = tap + front*.217
    rod(steel, tap+front*.162, stem, .032, 20, .004)
    rod(brass, stem-front*.016, stem+front*.017, .026, 6, .002)
    rod(mill, stem, stem+y*.254, .013, 16)
    for a, b in ((.018, .046), (.102, .167), (.219, .255)):
        rod(brass, stem+y*a, stem+y*b, .023, 6, .002)
    cock = stem+y*.135
    rod(steel, cock, cock+front*.036, .022, 16, .003)
    rod(bright, cock+front*.033, cock+front*.043, .016, 16, .002)
    box(dark, cock+front*.043, (.005, .024, .003), 0, R)

    centre = stem+y*.367

    def dial(mat, lo, hi, radius, bevel=0, sides=48):
        rod(mat, centre+front*lo, centre+front*hi, radius, sides, bevel)

    dial(iron, -.048, .021, .129, .009)
    dial(mill, .012, .04, .133, .006)
    dial(bright, .036, .045, .127, .003)
    dial(dark, .041, .049, .119, .002)
    dial(white, .047, .051, .109)
    for i in range(41):
        a = (i/40-.5)*pi*1.5
        major = i%5 == 0
        length = .017 if major else .008
        offset = (right*sin(a)+y*cos(a))*(.102-length*.5)
        box(red if i>=35 else void, centre+offset+front*.0515,
            (.0048 if major else .0023, length, .002), 0, R@rot('Z', -a))

    # Upright figures on the enamel, in bar. Sweep single strokes with
    # mitred corners so the tiny counters stay open at oblique angles.
    def stroke(at, path, closed=False, depth=.052):
        pts = [right*u*.001+y*v*.001 for u,v in path]
        n = len(pts)
        perp = [(pts[(i+1)%n]-pts[i]).normalized().cross(front) for i in range(n)]
        vertices, faces = [], []
        for i, point in enumerate(pts):
            a, b = perp[i-1], perp[i]
            if not closed and i == 0: a = b
            if not closed and i == n-1: b = a
            width = (a+b)*(.0013/(1+a.dot(b)))
            vertices.extend(at+point+width*k+front*d
                            for d,k in ((depth-.002,-1),(depth-.002,1),(depth,1),(depth,-1)))
            if closed or i < n-1:
                j = (i+1)%n
                for u in range(4):
                    v = (u+1)%4
                    faces.append((i*4+u,i*4+v,j*4+v,j*4+u))
        if not closed:
            faces.extend((range(4),range(4*n-4,4*n)))
        part(vertices, faces, void)

    figures = [
        [(-5,-5),(-5,5),(-3,8),(3,8),(5,5),(5,-5),(3,-8),(-3,-8)],
        [(-4,4),(1,8),(1,-8)],
        [(-5,4),(-3,8),(3,8),(5,5),(5,2),(-5,-6),(-5,-8),(6,-8)],
        [(-5,8),(3,8),(5,6),(5,3),(2,0),(5,-3),(5,-6),(2,-8),(-3,-8),(-5,-5)],
        [(3,8),(-5,-1),(-5,-3),(6,-3)],
    ]
    for i, path in enumerate(figures):
        a = (i-2)*pi*.375
        at = centre+(right*sin(a)+y*cos(a))*.069
        stroke(at, path, i == 0)
        if i == 4:
            stroke(at, [(3,4),(3,-8)], depth=.0525)

    # Tapered pointer, short counterweight and brass hub.
    angle = .62
    along = right*sin(angle)+y*cos(angle)
    across = right*cos(angle)-y*sin(angle)
    outline = [(-.039,-.006), (-.039,.006), (.087,.001), (.087,-.001)]
    loft(*[[centre+front*d+along*u+across*v for u,v in outline]
           for d in (.054, .058)], void)
    dial(iron, .05, .061, .013, .002, 20)
    dial(brass, .06, .064, .008, .001, 16)
