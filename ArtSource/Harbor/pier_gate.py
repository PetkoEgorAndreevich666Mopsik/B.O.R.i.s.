"""Passenger entrance fittings. Loaded by harbor.py in pier-local metres.

The recess, its floor and its soffit belong to CoastArchitecture. Looking
inland along -Z, the left leaf and the clerk's window are on the +X side.
"""


def ferry_mark():
    # Stencil in the plane of the left leaf. Keep the gangway and windows
    # legible without introducing another texture or a transparent draw.
    ink = paint("bd9159")

    def strip(l, r, y, h, inset=0):
        loft([[V((.72-u, 1.62+v, z)) for u,v in
               ((l+inset,y), (r-inset,y), (r,y+h), (l,y+h))]
              for z in (.117,.124)], ink)

    # Separate the masks just as the little bridges on a sheet stencil do.
    strip(-.411,.411,-.075,.095,.053)
    strip(-.276,.261,.023,.022)
    strip(-.257,.242,.094,.025)
    for x in (-.244,-.092,-.025,.097,.224):
        strip(x-.014,x+.014,.048,.043)
    strip(-.042,-.022,.122,.137)
    strip(-.079,-.045,.21,.024)
    strip(-.019,.015,.21,.024)
    wave = [V((.72+.404*i/12,1.49+.012*sin(i*pi/3),.122)) for i in range(-12,13)]
    loft([[p+V((0,y,z)) for y,z in ((-.011,-.005),(-.011,.003),(.011,.003),(.011,-.005))]
          for p in wave], ink)


def doors():
    frame, bronze = paint("403e3c",1), paint("aa8154",1)
    rubber = paint("25252a",7)
    box((0,1.316,.029),(3.027,2.642,.092),rubber,.013)
    box((0,2.637,.075),(3.052,.106,.167),steel,.012)
    box((0,.009,.093),(2.926,.019,.224),grey,.003)
    for s in (-1,1):
        box((s*1.502,1.296,.078),(.087,2.592,.169),steel,.009)
        enamel = paint("555960" if s==1 else "515862",9)
        box((s*.729,1.30,.089),(1.441,2.56,.062),enamel,.009)
        for y in (.422,2.24):
            x=s*1.418
            box((x,y,.131),(.123,.182,.044),frame,.007)
            rod((s*1.459,y-.121,.166),(s*1.459,y+.121,.166),.032,bronze,8)
            for dy in (-.049,.049):
                rod((s*1.392,y+dy,.149),(s*1.392,y+dy,.162),.011,bolt,6)
    ferry_mark()

    # The clear aperture and both sets of diagonal wires finish inside
    # the rolled rim. Slightly offset the wires at their intersections.
    x,y = -.714,1.682
    box((x,y,.142),(.494,.993,.061),bronze,.009)
    box((x,y,.164),(.453,.951,.036),rubber,.005)
    box((x,y,.179),(.417,.919,.019),paint("27333c",10),.004)
    for s in (-1,1):
        for i in range(-4,5):
            h=i*.17
            lo=max(-.212,(-.464-h)/1.38)
            hi=min(.212,(.464-h)/1.38)
            if hi-lo>.016:
                z=.194+s*.004
                rod((x+s*lo,y+h+1.38*lo,z),(x+s*hi,y+h+1.38*hi,z),.006,bolt,4)

    # Latch, cylinder and a thumb-worn ochre lever.
    handle=paint("b67f3e",1)
    box((-.156,.947,.14),(.132,.29,.052),handle,.011)
    rod((-.156,.874,.162),(-.156,.874,.175),.038,frame,10)
    box((-.156,.874,.176),(.008,.035,.006),rubber)
    rod((-.156,.975,.158),(-.156,.975,.246),.048,bronze,10,.042)
    box((-.345,.975,.249),(.419,.066,.071),handle,.017)
    # Worn brass fasteners and the split in the screw head catch only a
    # couple of pixels from the landing. Isolate them from the deck seed.
    state=rnd.getstate()
    for height in (.833,1.056):
        for x in (-.20,-.112):
            rod((x,height,.162),(x,height,.171),.009,bronze,8)
            box((x,height,.171),(.012,.002,.003),rubber,0,rot(.65+x*17,'Z'))
    rnd.setstate(state)


def service_light():
    # Feed from the isolator up the wall, then around two swept elbows.
    conduit = paint("b37a32",1)
    bronze = paint("aa8154",1)
    iron = paint("454145",1)
    x,z=-1.886,.085
    box((x,.992,.065),(.321,.376,.154),iron,.017)
    box((x,.992,.142),(.302,.355,.038),grey,.012)
    for a in (-.116,.116):
        for b in (-.14,.14):
            rod((x+a,.992+b,.157),(x+a,.992+b,.173),.015,bronze,6)
    # Rotary isolator in its off detent. A Bakelite grip on a brass collar,
    # with a small brass stop and an old enamel witness mark.
    state=rnd.getstate()
    spindle=V((x,.992,.16))
    bakelite=paint("302a26",7)
    rod(spindle-.005*Z,spindle+.021*Z,.079,iron,16,.073)
    rod(spindle+.017*Z,spindle+.029*Z,.064,bronze,16)
    rod(spindle+.025*Z,spindle+.055*Z,.051,bakelite,12,.045)
    off=rot(-.43,'Z')
    box(spindle+.064*Z-.028*(off@Y),(.042,.132,.037),bakelite,.008,off)
    box(spindle+.082*Z+.018*(off@Y),(.012,.023,.004),paint("aa926a",1),0,off)
    for angle in (-.43,pi/2-.43):
        tick=rot(angle,'Z')
        box(spindle+.097*(tick@Y)+.003*Z,(.011,.027,.01),bronze,.002,tick)
    rnd.setstate(state)
    rod((x,1.171,z),(x,3.087,z),.036,conduit,9)
    arc((x+.128,3.08,z),-X,Y,.128,.036,conduit,6,8,pi/2)
    rod((x+.122,3.208,z),(-.121,3.208,z),.036,conduit,9)
    arc((-.128,3.08,z),X,Y,.128,.036,conduit,6,8,pi/2)
    rod((0,3.086,z),(0,2.973,z),.036,conduit,9)
    for a,b,d in ((x,1.28,Y),(x,2.51,Y),(x,2.94,Y),(-1.398,3.208,X),(-.408,3.208,X)):
        p=V((a,b,z))
        box(p-.05*Z,(.048,.048,.089),grey,.004)
        rod(p-.031*d,p+.031*d,.048,bolt,8)

    # Cast oval base, opal diffuser and a shallow protective cage. No emission.
    base=V((0,2.961,0))
    def shell(rings,finish):
        loft([[base+V((a*cos(i*tau/16),b*sin(i*tau/16),c)) for i in range(16)]
              for a,b,c in rings],finish)
    shell([(.311,.139,-.01),(.325,.163,.125),(.308,.148,.153)],iron)
    shell([(.298,.137,.146),(.274,.119,.213),(.205,.097,.237)],paint("ae9e82"))
    for s in (-1,1):
        for scale in (.32,.74):
            u=.309*scale*s
            rise=.149*(1-scale*scale)**.5
            loft([[base+V((u+a,b+t*cos(angle),c+t*sin(angle))) for a,t in
                   ((-.009,-.006),(.009,-.006),(.009,.006),(-.009,.006))]
                  for b,c,angle in ((-rise,.131,0),(-.78*rise,.25,pi/4),
                                    (.78*rise,.25,3*pi/4),(rise,.131,pi))],iron)
        rod(base+V((-.242,s*.055,.25)),base+V((.242,s*.055,.25)),.01,steel,6)


def clerk_window():
    # The room is a shallow glazed shadow box on the side return. The panes
    # use the same dark safety glass as the door. The clock and blind relief
    # sit between the glass backing and the front sash.
    # Leave the outer 78 cm of the reveal empty. At the most oblique
    # balcony sightline even the projecting counter remains behind the jamb.
    kit.pos,kit.rot=V((2.8,1.67,-1.53)),rot(-pi/2)
    black = paint("2d3134",7)
    brass = paint("816d55",1)
    box((0,0,.009),(1.355,1.323,.046),black,.009)
    for s in (-1,1):
        box((s*.324,0,.031),(.645,1.278,.027),paint("38434a",10))
        box((s*.666,0,.074),(.063,1.36,.164),steel,.007)
        box((0,s*.65,.082),(1.30,.063,.161),grey,.006)
        box((s*.633,0,.165),(.027,1.254,.023),brass)
        box((0,s*.618,.163),(1.242,.022,.023),brass,.003)
    box((0,0,.151),(.035,1.266,.033),brass,.005)
    box((0,-.70,.123),(1.482,.05,.287),grey,.009)
    box((0,-.675,.198),(1.489,.017,.159),bolt,.004)
    for x in (-.507,.507):
        beam((x,-.716,.221),(x,-.876,-.009),.035,steel)

    # A dusty card file in silhouette behind the uncovered pane.
    box((.256,-.538,.059),(.409,.19,.059),grey,.008)
    box((.256,-.449,.064),(.436,.021,.085),steel,.003)
    box((.256,-.506,.092),(.119,.032,.013),brass)
    for i in range(8):
        y=.584-i*.056
        box((0,y,.092),(1.292,.014,.069),paint("a49179",1),0,rot(1.01+.054*sin(i*2.23),'X'))
    for x in (-.494,0,.494):
        rod((x,.628,.119),(x,.115,.119),.005,black,4)
    box((0,.141,.099),(1.286,.024,.047),brass,.004)

    # The dial faces the inside of the pocket, hidden from C-07 by the jamb.
    face=V((-.347,-.121,.099))
    rod(face-.065*Z,face,.201,black,24)
    rod(face-.011*Z,face+.009*Z,.191,brass,24)
    rod(face+.005*Z,face+.012*Z,.172,paint("d2bc98"),24)
    for i in range(12):
        a=i*pi/6
        axis=rot(a,'Z')
        box(face+.147*(axis@Y)+.013*Z,(.012,.027 if i%3 else .041,.004),black,0,axis)
    for a,length,depth in ((-pi/3,.099,.018),(pi/3,.137,.022)):
        axis=rot(a,'Z')
        box(face+.42*length*(axis@Y)+depth*Z,(.013,length,.006),black,0,axis)
    rod(face+.003*Z,face+.033*Z,.016,black,8)


def drain():
    # Recessed dark trough just below the slotted covers. Gaps between
    # the six removable lengths are deliberately wider than a single slot.
    floor=paint("191f22",7)
    box((0,-.004,-.20),(5.526,.019,.19),floor)
    for s in (-1,1):
        box((0,.004,-.20+s*.09),(5.54,.024,.024),steel,.002)
    for i in range(6):
        centre=(i-2.5)*.92
        for j in range(11):
            box((centre+.083*j-.415,.006,-.2),(.041,.017,.162),grey)


def factory_gate():
    kit.pos=V((0,0,-2.4))
    doors()
    service_light()
    clerk_window()
    kit.pos,kit.rot=ORIGIN,I
    drain()

