"""Fixed steel support for the C-07 island, in the Y-up kit of workstations.py."""


def weld():
    # A continuous fillet. Bow each ripple in the direction of travel and
    # vary the feed very slightly so light breaks across the crown.
    sections = []
    count = 164
    for i in range(count * 4):
        a = tau*i/(count*4)
        a += .0018*sin(13*a) + .0008*sin(37*a)
        rise = (.0002, .0011, .0007, -.0006)[i%4] + .0004*sin(23*a)
        sections.append([radial(a+lead)*r + Y*y for r,y,lead in (
            (.596,.067,0), (.596,.091,0), (.602,.090+rise, .002),
            (.608+rise,.086+rise, .006), (.616+rise,.078+rise, .007),
            (.620+rise,.072, .003), (.621,.067,0))])
    mesh('nickel',sections,loop=True)


def anchor(p, angle):
    # Hardened washer, forged hex nut and the exposed end of the stud.
    spin('iron',p,Y,[(-.002,.053),(.006,.053),(.009,.050)],24)

    # The turned chamfer cuts a shallow arc into each flat. Two short
    # support edges per corner keep the broad wrench faces planar in light.
    rays = [(radial(angle + k*tau/6 + t), .036/cos(pi/6-abs(t)))
            for k in range(6) for t in (-.09,-.03,.03,.09,pi/6)]

    def ring(h, radius=None):
        return [p + Y*h + d*(radius or r) for d,r in rays]

    shoulder = [p + Y*(.040-.82*(r-.034)) + d*r for d,r in rays]
    mesh('nickel',[ring(.007,.034),ring(.011),shoulder,ring(.040,.034),
                   ring(.040,.023),ring(.037,.020),ring(.007,.020)],loop=True)
    spin('alloy',p,Y,[(.006,.0206),(.041,.0206),(.042,.0192),
                      (.043,.0206),(.046,.0206),(.048,.018)],20)


# A recessed floor pad and a steel flange with rolled outer edges.
spin('rubber',O,Y,[(0,.767),(.002,.771),(.010,.771)],128)
spin('alloy',O,Y,[(.008,.783),(.010,.787),(.013,.789),(.017,.790),
                  (.064,.790),(.067,.789),(.070,.786)],160)
spin('steelbody',O,Y,[(.065,.600),(.893,.600),(.902,.601),(.909,.604),
                      (.914,.609),(.918,.617),(.923,.638)],160)
weld()
for i in range(14):
    a = tau*i/14
    anchor(radial(a)*.707 + Y*.070, a + .36*sin(17*i))

# Load plate and cast gussets stay inside the inner edge of drawer A02.
# The top 2 mm of the plate seats in the oak.
spin('iron',O,Y,[(.920,1.040),(.924,1.046),(.930,1.050),
                 (.954,1.050),(.961,1.043)],128)
for i in range(8):
    a = tau*i/8
    d = radial(a)
    tangent = V((cos(a),0,sin(a)))
    web = ((.590,.759),(.612,.759),(.651,.797),(.699,.830),
           (.759,.857),(.833,.877),(.935,.891),(.951,.902),
           (.951,.926),(.590,.926))
    mesh('iron',[[d*r + Y*h + tangent*w for r,h in web]
                 for w in (-.017,.017)],.004,seg=2)
    fastener(radial(a+tau/16)*.962 + Y*.922,-Y,.029)
