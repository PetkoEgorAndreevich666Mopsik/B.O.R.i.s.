"""Fixed fittings of the abandoned landing. Built in harbor.py's metre frame."""


def fittings():
    iron = paint("41403d", 1)
    worn = paint("867564", 1)
    verdigris = paint("4e5d59", 1)
    rubber = paint("2d2e31", 7)
    tread = paint("232526", 7)

    def base(x, z, width, depth, thickness):
        box((x, thickness/2-.02, z), (width, thickness, depth), oxide, .015)
        top = V((x, thickness-.02, z))
        for dx in (-1, 1):
            for dz in (-1, 1):
                stud = top + V((dx*(width/2-.069), 0, dz*(depth/2-.069)))
                rod(stud-.005*Y, stud+.015*Y, .049, iron, 8)
                rod(stud+.012*Y, stud+.057*Y, .034, worn, 6, .031)
        return top

    # The plinth is still seated on the deck. The pipe above its cast socket
    # has bent towards the factory, carrying the swan neck with it.
    foot = base(-2.67, 19.117, .536, .535, .107)
    drum(foot, [(-.008,.209), (.052,.207), (.081,.169), (.29,.122),
                (.341,.12), (.357,.137), (.395,.136), (.41,.096)], iron)
    p = foot + .366*Y
    up = V((.046, 1, -.139)).normalized()
    crown = p + up*3.426
    rod(p, crown+.023*up, .098, verdigris, 12, .067)
    for h, radius in ((.08,.112), (1.22,.101), (2.86,.085), (3.366,.087)):
        c = p + up*h
        rod(c-.036*up, c+.036*up, radius, oxide, 10)
        rod(c+.027*up, c+.045*up, radius+.006, worn, 10)
    out = (Z-Z.dot(up)*up).normalized()
    bend = crown - out*.452
    arc(bend, out, up, .452, .068, iron, 16, 8, pi)
    end = bend - out*.452
    lamp = end - up*.164
    rod(end+.012*up, lamp-.022*up, .074, grey, 10)
    rod(lamp+.067*up, lamp-.016*up, .096, oxide, 10)
    # Rolled reflector rim, unlit frosted globe and its wire guard.
    drum(lamp, [(-.229,.319), (-.20,.318), (-.178,.276), (-.091,.202),
                (-.067,.145), (-.009,.136), (.022,.088)], verdigris, 16)
    drum(lamp, [(-.247,.319), (-.236,.333), (-.216,.333)], worn, 16)
    drum(lamp, [(-.429,.066), (-.4,.119), (-.332,.156), (-.241,.156)],
         paint("667277"), 12)
    arc(lamp-.36*Y, X, Z, .167, .014, iron, 12, 4)
    for d in (X, Z):
        arc(lamp-.278*Y, d, -Y, .174 if d==X else .183, .012, iron, 10, 4, pi+.52, -.26)

    # Cast bollard. Four webs tie the flared foot to the anchor plate.
    seat = base(-3.092, 10.756, .732, .784, .13)
    drum(seat, [(-.012,.296), (.038,.294), (.065,.23), (.149,.181),
                (.302,.171), (.34,.188), (.388,.301), (.427,.324),
                (.478,.317), (.531,.26), (.55,.104)], iron, 16)
    drum(seat, [(.425,.328), (.451,.334), (.482,.324)], worn, 16)
    for d in (X, -X, Z, -Z):
        normal = d.cross(Y)
        loft([[seat + d*r + normal*s + Y*h for r,h in
               ((.17,.024), (.34,.014), (.34,.047), (.17,.232))]
              for s in (-.031, .031)], grey)

    # Hollow truck tyre. Revolve the bead, sidewall, shoulder and recessed
    # grooves together so the water behind the central opening stays visible.
    wheel = V((-3.78, -.797, 8.817))
    profile = [(-.083,.222), (-.104,.224), (-.111,.266), (-.143,.327),
               (-.149,.396), (-.134,.463), (-.109,.491), (-.066,.502),
               (-.058,.49), (-.05,.503), (.05,.503), (.058,.49),
               (.066,.502), (.109,.491), (.134,.463), (.149,.396),
               (.143,.327), (.111,.266), (.104,.224), (.083,.222)]
    loft([[wheel + X*x + (Y*cos(i*tau/24) + Z*sin(i*tau/24))*r
           for x,r in profile] for i in range(24)], rubber, loop=True)
    arc(wheel-.14*X, Y, Z, .324, .011, tread, 24, 4)
    for i in range(24):
        a = i*tau/24
        direction = Y*cos(a) + Z*sin(a)
        box(wheel+.498*direction, (.211,.024,.077), tread,
            turn=rot(a,'X') @ rot(.25))

    # A single chain passes over the lip of the deck and returns through the
    # bead to the edge strap. Alternate links interlock in orthogonal planes.
    strap = wheel.z
    box((-3.418,.01,strap), (.321,.061,.161), iron, .008)
    box((-3.563,-.102,strap), (.046,.257,.16), oxide, .007)
    rod((-3.32,.026,strap), (-3.32,.081,strap), .038, worn, 6)
    arc((-3.483,.043,strap), X, Y, .063, .02, worn, 8, 5, pi+.52, -.26)
    path = [(-3.494,.083), (-3.746,.003), (-3.889,-.128), (-3.967,-.315),
            (-3.963,-.481), (-3.878,-.587), (-3.69,-.587), (-3.594,-.512),
            (-3.586,-.185)]
    points = [V((x,y,strap)) for x,y in path]
    lengths = [(b-a).length for a,b in zip(points,points[1:])]
    length = sum(lengths)

    def along(t):
        for a,b,span in zip(points,points[1:],lengths):
            if t <= span:
                return a.lerp(b, t/span)
            t -= span
        return points[-1]

    count = round(length/.1)
    for k in range(count):
        a,b = along(length*k/count), along(length*(k+1)/count)
        axis = (b-a).normalized()
        side = Z if k%2 else axis.cross(Z)
        normal = axis.cross(side)
        # Oval link, with the wire diameter preserved around both ends.
        rings = []
        for i in range(10):
            u,v = cos(i*tau/10), sin(i*tau/10)
            c = (a+b)*.5 + axis*(.065*u) + side*(.042*v)
            radial = (axis*(.042*u) + side*(.065*v)).normalized()
            rings.append([c+.015*d for d in (radial, normal, -radial, -normal)])
        loft(rings, oxide if k%3==0 else worn, loop=True)
    rod((-3.62,-.153,strap), (-3.522,-.153,strap), .039, worn, 6)
