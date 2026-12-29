"""15A precision bench. Run in the metric Y-up context of workstations.py."""


def rolled(m, center, u, v, w, h, radius, profile, loop=False):
    """Fold a strip round four radiused corners. Profile is depth and inset."""
    normal = u.cross(v)
    rings = []
    for depth, inset in profile:
        ring = []
        for i, (a, b) in enumerate(((1,1), (-1,1), (-1,-1), (1,-1))):
            corner = center + normal*depth + u*a*(w/2-radius) + v*b*(h/2-radius)
            for j in range(6):
                t = (i+j/5)*pi/2
                ring.append(corner + (u*cos(t)+v*sin(t))*(radius-inset))
        rings.append(ring)
    mesh(m, rings, loop=loop)


def flex(*knots):
    """Cubic sections sharing end points, for the cloth-covered lamp lead."""
    p = V(knots[0])
    path = [p]
    for i in range(1,len(knots),3):
        a,b,q = map(V,knots[i:i+3])
        for j in range(1,9):
            t = j/8
            s = 1-t
            path.append(p*s**3 + a*(3*s*s*t) + b*(3*s*t*t) + q*t**3)
        p = q
    cable('black',path,.0058,8)


def enamel_chips(center, axis, height, radius, slope, count, seed):
    """A few chips exposing metal at the contact edge of a spun part."""
    rng = random.Random(seed)
    u = axis.cross(Z).normalized()
    v = axis.cross(u)
    for j in range(count):
        t = (j+rng.uniform(.1,.7))*tau/count
        span = rng.uniform(.018,.076)
        size = rng.uniform(.0013,.0036)
        rings = []
        for a,k in ((t,.47),(t+span*.42,1),(t+span,.26)):
            d = u*cos(a)+v*sin(a)
            p = center + axis*height + d*radius
            rings.append([p + d*.00045, p - axis*(size*k) + d*(.00046-slope*size*k),
                          p - axis*(size*k*.52) - d*(.001+slope*size*k*.52)])
        mesh('alloy',rings)


def lamp():
    # The pressure shoe fits between the front apron and the lip of the oak.
    foot = V((1.248,.9175,-.811))
    box('rubber',foot-Z*.029+Y*.002,(.079,.0045,.133),.001)
    clamp = [(-.760,.921),(-.907,.921),(-.915,.914),(-.915,.824),(-.909,.815),
             (-.868,.815),(-.868,.791),(-.928,.791),(-.943,.806),(-.943,.926),
             (-.930,.945),(-.76,.945)]
    mesh('iron',[[V((1.248+dx,y,z)) for z,y in clamp] for dx in (-.035,.035)],.004,seg=2)
    screw = V((1.248,.762,-.891))
    spin('nickel',screw,Y,[(0,.016),(.011,.016),(.017,.009),(.065,.009),(.070,.018),(.075,.018)],14)
    rod('rubber',screw+Y*.074,screw+Y*.077,.016,14)
    bar = screw+Y*.006
    rod('nickel',bar-X*.045,bar+X*.058,.004)
    for end in (bar-X*.045,bar+X*.058):
        rod('brass',end-X*.003,end+X*.003,.007)
    spin('cast',screw,Y,[(.022,.019),(.025,.022),(.045,.022),(.049,.019)],12)
    cable('iron',[screw + radial(i*tau/12)*.009 + Y*(.048+i*.000255)
                  for i in range(73)],.00115,5)
    spin('cast',foot,Y,[(.025,.042),(.033,.042),(.038,.038),(.041,.028),(.070,.022)],24)
    spin('brass',foot,Y,[(.039,.028),(.043,.029),(.046,.028)],24)

    # Two bar pairs in one inclined plane, with a stepped journal at each end.
    a = foot + Y*.081
    b = V((1.437,1.436,-.667))
    c = V((1.091,1.516,-.644))
    front = (c-b).cross(b-a).normalized()
    for p,q,hand in ((a,b,1),(b,c,-1)):
        axis = (q-p).normalized()
        side = front.cross(axis)*hand
        for s in (-1,1):
            beam('iron',p+side*(s*.017),q+side*(s*.017),.014,.015,.0018)
        # Each extension spring pulls between two ears on opposite links.
        lugs = []
        for t,s in ((.11,1),(.62,-1)):
            pin = p.lerp(q,t)+side*(s*.017)
            eye = pin + front*.023
            rod('cast',pin-front*.008,eye+front*.006,.006,10)
            rod('brass',eye+front*.005,eye+front*.01,.0075,12)
            hoop('nickel',eye,X.rotation_difference(front)@Y,X.rotation_difference(front)@Z,.008,.0023,10)
            lugs.append(eye)
        start,end = lugs
        d = (end-start).normalized()
        w = d.cross(front)
        turns = 21 if p==a else 17
        coil = [start+d*.006]
        for i in range(turns*8+1):
            t = i/(turns*8)
            r = .009*(.55 if i in (0,turns*8) else 1)
            coil.append((start+d*.022).lerp(end-d*.022,t) +
                        (w*cos(i*pi/4)+front*sin(i*pi/4))*r)
        coil.append(end-d*.006)
        cable('nickel',coil,.00265,6)
    for pivot in (a,b,c):
        spin('cast',pivot,front,[(-.019,.025),(-.015,.029),(.014,.029),(.018,.025)],24)
        spin('brass',pivot,front,[(.017,.020),(.021,.020),(.022,.018)],20)
        spin('nickel',pivot,front,[(.021,.014),(.026,.014),(.03,.011),(.031,.006)],20)
        fastener(pivot-front*.018,-front,.009)

    # TaskLight's transform in C07Workshop.Workstations.cs is the socket datum.
    origin = V((1.006,1.516,-.644))
    axis = V((-.45,-1,-.15)).normalized()
    rod('iron',c,origin,.013,16)
    rod('cast',origin+X*.032,origin+X*.059,.019,20)
    rod('brass',origin+X*.056,origin+X*.061,.017,18)
    spin('green',origin,axis,[(-.059,.019),(-.054,.029),(-.046,.036),(-.035,.039),
         (.017,.044),(.021,.05),(.029,.05),(.035,.065),(.046,.08),(.059,.093),
         (.076,.104),(.096,.112),(.118,.117),(.143,.119),(.143,.114),(.112,.111),
         (.077,.1),(.048,.075),(.024,.039),(-.044,.029),(-.059,.014)],48,True)
    spin('bone',origin,axis,[(.022,.04),(.048,.076),(.077,.101),(.112,.112),(.144,.115),
         (.144,.11),(.112,.108),(.078,.097),(.05,.073),(.025,.035)],40,True)
    spin('brass',origin,axis,[(.137,.118),(.14,.121),(.145,.121),(.147,.118),(.147,.11),(.142,.11)],48,True)
    enamel_chips(origin,axis,.137,.11852,.08,17,227)
    spin('cast',origin,axis,[(-.078,.011),(-.066,.012),(-.063,.019),(-.055,.019),
         (-.051,.014),(.042,.021),(.05,.024)],20)
    rod('brass',origin-axis*.067,origin-axis*.058,.0195,24)
    u = axis.cross(Z).normalized()
    v = axis.cross(u)
    for i in range(24):
        t = i*tau/24
        p = origin + (u*cos(t)+v*sin(t))*.0194
        rod('brass',p-axis*.0665,p-axis*.0585,.0012,5)
    spin('opal',origin,axis,[(.045,.019),(.064,.023),(.082,.038),(.096,.043),
         (.108,.042),(.121,.036),(.13,.025),(.134,.013)],32)
    # Porcelain toggle in a brass socket, visible above the edge of the shade.
    toggle = origin - axis*.012
    spin('cast',toggle,-Z,[(.031,.016),(.049,.016),(.052,.014)],18)
    spin('brass',toggle,-Z,[(.049,.015),(.054,.015),(.058,.01)],18)
    spin('bone',toggle-Z*.054,V((.18,.53,-1)),[(0,.008),(.014,.005),(.033,.009),
         (.039,.008),(.042,.005)],14)

    # Cable saddle on the upper link, slack over the hinge, then strain relief.
    upper = (b-c).normalized()
    up = upper.cross(front)
    saddle = c.lerp(b,.3)+up*.032
    rod('nickel',saddle-up*.018,saddle+up*.004,.009,12)
    rod('iron',saddle-upper*.01,saddle+upper*.01,.010,14)
    lower = (b-a).normalized()
    clearance = front.cross(lower)*.036
    flex(origin-axis*.068,origin-axis*.145,c+Y*.134,saddle,
         saddle+upper*.068,b+up*.039,b+X*.038,
         b-lower*.12+clearance,a+lower*.11+clearance,foot+V((.031,.035,0)))
    flex(foot+V((.031,.035,0)),(1.368,.952,-.826),(1.413,.923,-.729),(1.353,.924,-.647),
         (1.293,.924,-.56),(1.212,.924,-.61),(1.209,.924,-.454),
         (1.21,.924,-.34),(1.131,.972,-.376),(1.131,1.032,-.296))


def magnifier():
    # Weighted cast base, red cam locks and independent swivel at the bezel.
    foot = V((.214,.9175,-.7))
    spin('rubber',foot,Y,[(0,.082),(.006,.085)],32)
    spin('green',foot,Y,[(.005,.086),(.008,.089),(.013,.089),(.04,.085),(.045,.081),(.048,.073)],36)
    enamel_chips(foot,Y,.044,.0818,-.8,18,237)
    for i in range(3):
        fastener(foot+Y*.048+radial(.94+i*tau/3)*.064,Y,.010)
    spin('iron',foot,Y,[(.046,.032),(.051,.034),(.063,.034),(.067,.021),(.133,.021)],20)
    rod('brass',foot+Y*.064,foot+Y*.069,.025,20)
    a = foot+Y*.136
    b = V((.484,1.16,-.759))
    beam('iron',a,b,.026,.031,.003)
    for p,t in ((a,3.39),(b,.78)):
        spin('cast',p,-Z,[(-.026,.022),(-.023,.028),(.022,.028),(.026,.024)],22)
        spin('brass',p,-Z,[(.025,.021),(.03,.021),(.032,.018)],20)
        v = X*cos(t)+Y*sin(t)
        u = X*sin(t)-Y*cos(t)
        # A rounded thumb pad, narrowing at the shank of the lever.
        profile = [(-.01,.012),(.012,.013),(.029,.009),(.048,.013),(.056,.013),
                   (.062,.01),(.066,.004)]
        outline = profile+[(x,-y) for x,y in reversed(profile)]
        mesh('oxide',[[p+v*x+u*y-Z*z for x,y in outline] for z in (.031,.043)],.002,seg=2)
        spin('oxide',p,-Z,[(.03,.016),(.033,.018),(.043,.018),(.046,.016)],20)
        spin('brass',p,-Z,[(.045,.009),(.049,.009),(.051,.007)],14)
    spin('iron',b,X,[(0,.019),(.03,.019),(.034,.014),(.049,.014),(.053,.023),(.065,.023)],20)
    rod('brass',b+X*.035,b+X*.04,.016,16)
    lens = b+X*.16
    axis = V((0,.94,-1)).normalized()
    spin('cast',lens,axis,[(-.013,.104),(-.01,.108),(.011,.108),(.015,.104),
         (.015,.097),(.01,.094),(-.011,.094),(-.013,.097)],48,True)
    spin('brass',lens,axis,[(.012,.105),(.015,.106),(.017,.104),(.017,.101),(.014,.099)],48,True)
    spin('glass',lens,axis,[(-.018,.014),(-.016,.045),(-.012,.073),(-.006,.096),
         (.006,.096),(.012,.073),(.016,.045),(.018,.014)],48)


def extractor():
    # Rubber feet under a pressed enclosure. The grille projects forward of the
    # chassis, leaving room for the actual angled louvres and the filter behind.
    case = V((1.483,1.03,-.344))
    for x in (-.174,.174):
        for z in (-.112,.112):
            p = case+X*x+Z*z
            rod('rubber',p-Y*.1125,p-Y*.098,.017,16)
    rolled('green',case,X,Y,.431,.205,.017,
           [(-.132,.006),(-.130,.002),(-.127,0),(.144,0),(.147,.003),(.149,.008)])
    for s in (-1,1):
        for y in (-.084,.084):
            p = case + X*(s*.198)+Y*y-Z*.131
            spin('nickel',p,-Z,[(0,.007),(.004,.007),(.006,.005)],12)
            box('black',p-Z*.006,(.008,.0018,.001),0,rot(32*s,'Z'))
    grille = case-X*.032-Z*.13
    rolled('green',grille,X,Y,.332,.17,.022,
           [(0,0),(-.026,0),(-.033,.003),(-.035,.007),(-.035,.013),(0,.013)],True)
    rolled('nickel',grille,X,Y,.322,.16,.017,
           [(-.033,0),(-.036,.001),(-.037,.003),(-.037,.006),(-.032,.008)],True)
    rolled('black',grille,X,Y,.31,.148,.013,[(.001,0),(-.005,0)])
    for j in range(5):
        p = grille + Y*((j-2)*.026) - Z*.019
        box('iron',p,(.307,.005,.032),.0017,rot(-24,'X'))
    dial = case+X*.163-Z*.131
    spin('brass',dial,-Z,[(0,.032),(.005,.032),(.008,.029)],28)
    rod('cast',dial-Z*.006,dial-Z*.011,.028,26)
    spin('oxide',dial,-Z,[(.009,.023),(.012,.026),(.033,.026),(.036,.023)],28)
    for i in range(22):
        d = X*sin(i*tau/22)+Y*cos(i*tau/22)
        p = dial+d*.026-Z*.022
        box('oxide',p,(.003,.003,.018),0,rot(-i*360/22,'Z'))
    p = dial+Y*.017-X*.007
    rod('bone',p-Z*.035,p-Z*.037,.0036,12)
    for i in range(-3,4):
        d = X*sin(i*.54)+Y*cos(i*.54)
        box('bone',dial+d*.041-Z*.0018,(.002,.008 if i==0 else .005,.002),0,rot(-i*31,'Z'))

    flange = V((1.483,1.132,-.357))
    spin('cast',flange,Y,[(0,.092),(.008,.092),(.011,.089),(.012,.07)],28)
    for i in range(6):
        fastener(flange+Y*.01+radial(i*tau/6)*.081,Y,.006)
    # Two tangent 60-degree bends offset the riser, one elbow enters the wall.
    pipe = [flange+Y*.006]
    for j in range(9):
        t = j*pi/24
        pipe.append(V((1.483,1.18+.115*sin(t),-.357+.115*(1-cos(t)))))
    for j in range(1,9):
        t = (8-j)*pi/24
        pipe.append(V((1.483,1.18+.115*(2*sin(pi/3)-sin(t)),-.242-.115*(1-cos(t)))))
    for j in range(12):
        t = j*pi/22
        pipe.append(V((1.483,2.575+.13*sin(t),-.242+.13*(1-cos(t)))))
    wall = V((1.483,2.705,0))
    pipe.append(wall-Z*.012)
    cable('iron',pipe,.069,24)
    for p,d in ((pipe[1],Y),(pipe[9],Y*.5+Z*sin(pi/3)),(pipe[17],Y),
                (pipe[18],Y),(pipe[-2],Z)):
        spin('nickel',p,d,[(-.008,.069),(-.006,.072),(.006,.072),(.008,.069)],24)
    spin('cast',wall,-Z,[(0,.114),(.015,.114),(.02,.109),(.021,.081),(.044,.078)],28)
    for i in range(4):
        t = i*pi/2+pi/4
        fastener(wall+(X*cos(t)+Y*sin(t))*.095-Z*.02,-Z,.008)
    for y in (1.478,2.41):
        p = V((1.483,y,-.242))
        box('cast',p+Z*.12,(.059,.032,.242),.003)
        box('iron',p,(.202,.038,.016),.003)
        spin('nickel',p,Y,[(-.02,.071),(-.017,.075),(.017,.075),(.02,.071)],24)
        for s in (-1,1):
            fastener(p+X*(s*.088)-Z*.008,-Z,.007)
    # Rear power strip and two separate moulded plugs.
    strip = V((1.173,1.057,-.19))
    box('cast',strip+Z*.09,(.04,.061,.201),.003)
    box('bone',strip,(.191,.093,.056),.009,seg=2)
    for s in (-1,1):
        p = strip+X*(s*.042)-Z*.027
        rod('iron',p,p-Z*.011,.034,18)
        spin('black',p,-Z,[(.009,.028),(.042,.028),(.049,.022),(.054,.011)],18)
        d = V((0,-.6,-.8))
        spin('rubber',p-Z*.046,d,[(0,.013),(.03,.011),(.049,.008)],12)
    flex((1.215,1.03,-.302),(1.216,.962,-.344),(1.246,.975,-.42),(1.273,.974,-.42))
    rod('black',(1.253,.974,-.42),(1.28,.974,-.42),.011,12)


mat = V((.733,.9175,-.618))
rolled('pad',mat,X,-Z,.84,.482,.034,
       [(0,.003),(.003,0),(.009,0),(.012,.003),(.012,.01),
        (.01,.012),(.01,.014),(.012,.016)])
rolled('rubber',mat,X,-Z,.816,.458,.022,
       [(.009,0),(.0105,0),(.0105,.002),(.009,.002)],True)
lamp()
magnifier()
extractor()
finish('Fitout')
