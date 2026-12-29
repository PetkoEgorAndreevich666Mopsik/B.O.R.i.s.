"""C-07. Table 15A and screw stool 1A, in the Y-up kit of workstations.py."""


def oak_slab():
    # One piece of oak. The corners have a larger radius in plan than in
    # profile. Preserve the full clamp land on the underside of the front lip.
    def outline(y, inset):
        points = []
        for k, (x,z) in enumerate(((1.713,-.1755),(-.739,-.1755),
                                    (-.739,-.8865),(1.713,-.8865))):
            for j in range(6):
                angle = (k+j/5)*pi/2
                r = .028-inset
                points.append(V((x+r*cos(angle),y,z+r*sin(angle))))
        return points

    profile = [(.8385,.010),(.840,.005),(.8435,.0015),(.8485,0),
               (.9035,0),(.909,.0011),(.9135,.0041),(.9164,.0085),(.9175,.014)]
    mesh('oak',[outline(y,offset) for y,offset in profile])

    # Little irregular dents expose fresh end grain on the rolled edge.
    rng = random.Random(1501)
    for i in range(78):
        if rng.random() < .3:
            continue
        x = -.706+i*.0308+rng.uniform(-.004,.004)
        y, offset = profile[rng.choice((5,5,6))]
        length = rng.uniform(.003,.018)
        depth = rng.uniform(.001,.004)
        mesh('dark' if i%4 == 0 else 'rim',[
            [V((x+dx,y+dip+dy,-.9145+offset+dz))
             for dy,dz in ((.0004,-.00055),(-depth*scale,-.001),(-.001,.0025))]
            for dx,dip,scale in ((0,0,.28),(length*.4,-.0003,1),(length,.0002,.16))])


def boss(p, axis, r):
    # Dished steel washer and six flats with a turned chamfer on the crown.
    spin('cast',p,axis,[(-r*.08,r*1.28),(r*.20,r*1.28),(r*.28,r*1.17)],12)
    spin('nickel',p,axis,[(r*.22,r*.87),(r*.29,r),(r*.72,r),(r*.84,r*.82)],6)


def trestle(x, sides):
    # Casting with a slender web between slightly flared feet and shoulders.
    for z in (-.830,-.245):
        box('rubber',(x,.004,z),(.112,.008,.110),.0016)
        box('iron',(x,.018,z),(.121,.024,.118),.004)
        sections = [(.029,.048),(.038,.042),(.050,.038),(.117,.038),
                    (.163,.034),(.647,.034),(.754,.038),(.8385,.038)]
        mesh('iron',[[V((x+dx,y,z+dz)) for dx,dz in
                      ((w-.005,-w),(w,-w+.005),(w,w-.005),(w-.005,w),
                       (.005-w,w),(-w,w-.005),(-w,.005-w),(.005-w,-w))]
                     for y,w in sections])
        if z < -.5:
            for y in (.086,.788):
                boss(V((x,y,z-.038)),-Z,.019)
        # A narrow folded rib stiffens the exposed diagonal of each gusset.
        for s in sides:
            web = ((.031,.653),(.047,.661),(.155,.770),(.164,.792),(.031,.792))
            mesh('cast',[[V((x+s*u,y,z+d)) for u,y in web] for d in (-.018,.008)],.0025)
            rim = ((.031,.655),(.038,.648),(.174,.784),(.167,.791))
            mesh('iron',[[V((x+s*u,y,z+d)) for u,y in rim] for d in (-.025,.015)],.002)
    for y in (.135,.808):
        box('cast',(x,y,-.5375),(.056,.062,.532),.003)


def bench():
    oak_slab()
    for z in (-.826,-.245):
        # Seat the apron 1.5 mm into the oak, above the trestle shoulders.
        box('cast',(.4845,.8105,z),(2.345,.059,.060),.003)
    for x,sides in ((-.683,(1,)),(-.132,(-1,1)),(.334,(-1,1)),(1.652,(-1,))):
        trestle(x,sides)
    box('cast',(.4845,.143,-.245),(2.342,.049,.048),.003)
    # Open motor bay. Only the short middle span has a shelf.
    box('iron',(.101,.181,-.536),(.419,.041,.599),.003)
    box('cast',(.101,.161,-.835),(.403,.013,.012),.002)
    for x in (-.074,.276):
        fastener((x,.184,-.835),-Z,.007)


def wall_rails():
    # Both roller and rail datums are shared with the sliding board. Keep
    # bracket webs behind the track and below the grooved wheels' flanges.
    for y in (1.278,1.956):
        box('cast',(.281,y,-.179),(2.028,.057,.045),.004)
        anchor = 1.910 if y > 1.9 else y
        lug = 1.937 if y > 1.9 else y
        for i in range(5):
            x=-.694+i*.485
            box('iron',(x,anchor,-.007),(.066,.100,.034),.004)
            box('iron',(x,lug,-.084),(.043,.046,.130),.003)
            # Short neck mates to the back of the bar, clear of both flanges.
            box('cast',(x,lug,-.152),(.037,.031,.019),.002)
            mesh('cast',[[V((x+d,h,z)) for h,z in
                           ((lug-.019,-.142),(anchor-.046,-.021),(lug-.019,-.021))]
                         for d in (-.006,.006)],.0018)
            if y > 1.9:
                fastener((x,1.945,-.201),-Z,.0095)
            else:
                fastener((x,y,-.201),-Z,.013)


def spindle(seat):
    # Even at the lower stop the screw clears the floor by over 100 mm.
    spin('iron',seat,Y,[(.231,.016),(.235,.019),(.505,.019),(.512,.028),
                       (.522,.068),(.526,.073),(.535,.073)],24)
    # Single-start, right-handed trapezoidal screw. The two visible runs
    # share the same 11 mm pitch and phase inside the threaded boss.
    for start,turns in ((.241,9),(.417,9)):
        mesh('alloy',[[seat+radial(-i*tau/20)*r+Y*(start+.011*i/20+dy)
                       for dy,r in ((-.0038,.018),(-.0019,.023),
                                    (.0019,.023),(.0038,.018))]
                      for i in range(20*turns+1)])
    spin('cast',seat,Y,[(.309,.030),(.313,.034),(.346,.034),(.351,.054),
                        (.355,.069),(.397,.063),(.401,.060)],36)
    spin('iron',seat,Y,[(.400,.036),(.402,.038),(.415,.038),(.418,.035)],24)
    spin('black',seat,Y,[(.417,.026),(.419,.026)],20)
    for i in range(3):
        boss(seat+radial(i*tau/3)*.055+Y*.521,-Y,.009)


def stool_leg(seat,u):
    # The tapered iron socket is a flared extension of the central nut.
    tangent = Y.cross(u)
    socket = ((.036,-.036),(.102,-.032),(.116,-.020),(.116,.020),(.102,.032),(.036,.036))
    mesh('iron',[[seat+Y*y+u*(a+shift)+tangent*b for a,b in socket]
                 for y,shift in ((.351,0),(.399,-.016))],.003)
    axis = (Y-u*.36).normalized()
    outward = (u+Y*.36).normalized()
    foot = seat+u*.210
    collar = foot+(Y-u*.36)*.154
    rod('oak',foot+axis*.031,foot+axis*.392,.0235,20,.026)
    # Level soles, turned sleeves. The ferrules follow the splay of the legs.
    spin('rubber',foot,Y,[(0,.022),(.003,.026),(.022,.026)],18)
    spin('iron',foot,axis,[(.012,.024),(.015,.027),(.057,.027),(.060,.025)],20)
    spin('alloy',foot,axis,[(.055,.0274),(.058,.0274)],20)
    spin('iron',collar,axis,[(-.013,.027),(-.011,.030),(.011,.030),(.013,.027)],20)
    boss(collar+outward*.029,outward,.008)
    boss(seat+u*.108+Y*.375,outward,.012)


def stool():
    seat = V((.787,0,-1.075))
    # Rounded rim flowing into a shallow dished seat.
    spin('oak',seat,Y,[(.532,.170),(.533,.176),(.536,.181),(.541,.184),
                      (.548,.186),(.567,.186),(.573,.184),(.578,.180),
                      (.581,.175),(.582,.163),(.581,.132),(.578,.082),(.577,.042)],64)
    spindle(seat)
    for i in range(3):
        stool_leg(seat,radial(i*tau/3+1.09))
    hoop('alloy',seat+Y*.154,X,Z,.210-.154*.36,.009,64)


bench()
wall_rails()
stool()
finish('Station')
