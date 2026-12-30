"""Suspended concertina gates. Loaded by sector.py with its mesh helpers."""


def grate(cx):
    # Positive depth always faces the player. Each half has its own lead stile.
    front = 1 if cx == WEST else -1
    enamel, link = p('393738'), p('494546')
    pewter = p('746E68')
    brass, gold, bronze = p('BF8543'), p('E6B567'), p('875932')

    def at(depth, height, offset):
        return V((cx + front*depth, height, AXIS + offset))

    def pin(m, h, u, start, end, r, n=10, bevel=0):
        rod(m, at(start,h,u), at(end,h,u), r, n, bevel)

    # A recessed wheel race between the two lips of the overhead channel.
    # The upper guide carries a shallow cable bridge. Its two stub beams
    # leave a clear 1.44 m penetration above the continuous wheel race.
    for sign in (-1,1):
        box(iron, at(0,3.304,sign*1.382), (.167,.224,1.324), .008)
        box(steel, at(0,3.318,sign*.731), (.191,.243,.025), .004)
        for level in (3.251,3.377):
            pin(pewter,level,sign*.776,.081,.099,.018,6)
    box(steel, at(0,3.437,0), (.181,.018,1.472), .003)
    box(void, at(-.056,3.131,0), (.038,.147,3.947), .004)
    box(steel, at(0,3.198,0), (.186,.031,4.043), .005)
    box(iron, at(0,3.058,0), (.156,.043,3.972), .004)
    box(pewter, at(.042,3.079,0), (.073,.012,3.964), .002)
    box(steel, at(.078,3.087,0), (.019,.056,3.975), .003)
    for j in (-4,-3,-2,2,3,4):
        pin(pewter,3.238,j*.434,.082,.094,.013,6)

    for side, jamb in ((-1,1.884),(1,1.815)):
        # Anchor to the steel return at the lift or the wider concrete column.
        us = [side*(.039 + (jamb-.039)*i/7) for i in range(8)]
        for i, u in enumerate(us):
            outside = i == 7
            broad = i == 0 or outside
            width = .085 if outside else .072 if broad else .026
            box(enamel, at(-.017,1.535,u), (.038,2.974,width), .0035)
            if broad:
                box(iron, at(-.035,1.534,u), (.051,2.995,width-.013), .005)
                for h in (.16,1.04,1.67,2.933):
                    pin(pewter,h,u,.001,.011,.011,6)
            if outside:
                for h in (.108,.927,2.032,2.949):
                    box(steel, at(.005,h,u+side*.036), (.023,.067,.128), .004)
                    pin(bolt,h,u,.014,.026,.014,6)
            else:
                # Wheel and axle behind a stamped hanger strap, below the lip.
                box(steel, at(.007,3.057,u), (.025,.208,.047), .005)
                pin(dark,3.120,u,-.022,.046,.036,16,.003)
                pin(pewter,3.120,u,.044,.055,.025,12,.003)
                pin(bolt,3.120,u,.053,.064,.013,6)
                pin(pewter,2.982,u,.018,.027,.012,6)
            box(steel, at(-.013,.079,u), (.056,.073,width+.004), .004)

        # The webs sit on separate planes. Shared pivots at the posts alternate
        # with sliding guides, leaving a clear view between the scissor bands.
        for h in (.423,2.552):
            for u in us:
                box(dark, at(.002,h+.177,u), (.008,.125,.017), .002)
                for level in (h-.177,h+.177):
                    pin(iron,level,u,-.007,.026,.014,8)
                    pin(pewter,level,u,.024,.032,.010,8)
            for a,b in zip(us,us[1:]):
                u = (a+b)/2
                for sense,d in ((1,.011),(-1,.021)):
                    angle = math.atan2((b-a)*sense, .354)
                    length = math.hypot(b-a,.354) + .016
                    box(link, at(d,h,u), (.008,length,.022), .002,
                        rot('X',angle))
                pin(dark,h,u,.005,.028,.017,10)
                pin(pewter,h,u,.027,.035,.011,8,.002)

    # Two backing plates and a hinged hasp spanning the centre joint.
    for k in (-1,1):
        box(iron, at(.012,1.386,k*.043), (.029,.211,.082), .007)
        for h in (1.307,1.465):
            for u in (.021,.064):
                pin(pewter,h,k*u,.025,.035,.009,8,.0015)
    box(steel, at(.036,1.386,.008), (.025,.075,.143), .005)
    rod(iron,at(.047,1.337,-.056),at(.047,1.435,-.056),.016,12,.002)
    rod(pewter,at(.047,1.361,-.056),at(.047,1.411,-.056),.018,12,.002)

    # Closed U-bends with tangent legs and continuous round sections.
    def bow(m, centre, axis, up, bend, leg, radius):
        rings = []
        for j in range(-1,18):
            a = min(16,max(0,j))*pi/16
            normal = axis*cos(a) + up*sin(a)
            c = centre + normal*bend
            if j in (-1,17):
                c -= up*leg
            rings.extend(c + radius*(normal*cos(i*tau/12)
                         + axis.cross(up)*sin(i*tau/12)) for i in range(12))
        faces = [list(range(12)), list(range(len(rings)-12,len(rings)))]
        for base in range(0,len(rings)-12,12):
            for i in range(12):
                a,b = base+i, base+(i+1)%12
                faces.append((a,b,b+12,a+12))
        part(rings,faces,m)

    u = .033
    bow(pewter,at(.078,1.386,u),y,x*front,.019,.036,.007)
    bow(brass,at(.077,1.354,u),z,y,.036,.055,.008)
    box(brass, at(.077,1.256,u), (.056,.102,.105), .009)
    for s in (-1,1):
        rod(bronze,at(.077,1.304,u+s*.036),at(.077,1.312,u+s*.036),.012,16,.001)
    pin(bronze,1.256,u,.103,.107,.033,24,.001)
    pin(gold,1.256,u,.106,.111,.029,24,.0015)
    # One continuous keyhole silhouette so the highlights never split the slot.
    outline = [(.011*cos(a),.008+.011*sin(a))
               for a in (i*pi/12 for i in range(-4,17))]
    outline += [(-.008,-.02),(.008,-.02)]
    loft(*[[at(d,1.256+v,u+w) for w,v in outline] for d in (.109,.113)],void)
