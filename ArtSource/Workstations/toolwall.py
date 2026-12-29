"""Rail carriage, hanging tools and parts bins. Uses the workstations build context."""

def plate(m, p, profile, depth, edge=0, rotation=I):
    mesh(m,[[V(p)+rotation@V((x,y,z)) for x,y in profile]
            for z in (-depth/2,depth/2)],edge)


def routed(m,p,profile,steps=4):
    # Trace a continuous moulding around the rounded corners.
    mesh(m,[[V(p)+V((cx*(w/2-r)+r*cos(a),cy*(h/2-r)+r*sin(a),z))
             for k,(cx,cy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
             for j in range(steps+1) for a in [(k+j/steps)*pi/2]]
            for w,h,r,z in profile],loop=True)


def carriage(s):
    x=.071+s*.28
    wheel=V((x,2.0455,-.179))
    # 61 mm tread, retaining flanges clear the top of the hanger plates.
    spin('cast',wheel,-Z,[(-.036,.063),(-.034,.065),(-.026,.065),
         (-.025,.061),(.025,.061),(.026,.065),(.036,.065),(.039,.062),
         (.039,.052),(.036,.049),(-.033,.049),(-.036,.052)],32,True)
    spin('iron',wheel,-Z,[(.038,.060),(.040,.059),(.040,.056),(.038,.055)],32,True)
    for j in range(7):
        plate('iron',wheel-Z*.022,[(-.008,.019),(-.006,.028),(-.006,.043),
              (-.011,.051),(.011,.051),(.006,.043),(.006,.028),(.008,.019)],
              .018,.0014,rot((j+.17*s)*360/7,'Z'))
    spin('iron',wheel,-Z,[(-.028,.020),(.031,.023),(.035,.020),
         (.035,.011),(-.028,.011)],20,True)
    finish('WheelLeft' if s<0 else 'WheelRight')


for side in (-1,1):
    carriage(side)


def noticeboard():
    centre=V((.071,1.558,-.311))
    routed('oak',centre,[(.768,.577,.032,.025),(.778,.587,.037,.020),
        (.778,.587,.037,-.019),(.774,.583,.035,-.025),(.766,.575,.031,-.028),
        (.702,.508,.019,-.028),(.692,.498,.014,-.023),(.692,.498,.014,.025)],6)
    routed('rim',centre,[(.704,.510,.020,-.027),(.704,.510,.020,-.029),
        (.699,.505,.0175,-.029),(.697,.503,.0165,-.024)])
    box('bone',centre+Z*.0005,(.709,.516,.036),.005)
    for s in (-1,1):
        x=.071+s*.28
        # Stationary through axle and the forged strap over the top rail.
        axle=V((x,2.0455,-.179))
        rod('nickel',axle+Z*.033,axle-Z*.077,.011,16)
        spin('brass',axle,-Z,[(.035,.015),(.039,.017),(.053,.017)],18)
        plate('cast',(x,1.934,-.243),[(-.024,-.114),(-.024,.108),
              (-.020,.125),(-.011,.134),(.011,.134),(.020,.125),
              (.024,.108),(.024,-.114)],.024,.003)
        fastener((x,2.0455,-.255),-Z,.013)
        box('iron',(x,1.832,-.27),(.045,.035,.046),.003)
        box('cast',(x,1.828,-.315),(.048,.069,.066),.006,seg=2)
        fastener((x,1.83,-.348),-Z,.011)
        for t in (-1,1):
            fastener((.071+s*.329,1.558+t*.231,-.328),-Z,.005)
            for i in (0,1):
                box('dark',(.071+s*.378,1.558+t*(.245+.018*i),-.339),
                    (.017,.009,.002),.0006)

    # Bent pull and two escutcheons inside the Unity grip volume.
    for y in (1.474,1.666):
        spin('brass',(-.298,y,-.338),-Z,[(0,.019),(.004,.019),(.009,.015)],18)
    p=[(-.298,1.474,-.344)]
    for s in (-1,1):
        for i in range(6):
            a=pi/2*(i if s<0 else 5-i)/5
            p.append((-.298,1.570+s*(.064+.032*cos(a)),-.368-.032*sin(a)))
    cable('nickel',p+[(-.298,1.666,-.344)],.013,14)
    # The raised lip stops the capped pens rolling off.
    box('oak',(.074,1.283,-.368),(.617,.022,.087),.008,seg=2)
    box('rim',(.074,1.295,-.407),(.610,.016,.012),.004)
    for x in (-.227,.375):
        box('oak',(x,1.298,-.369),(.016,.031,.077),.006)
    for x,m in ((-.199,'oxide'),(-.026,'ink')):
        p=V((x,1.306,-.375))
        spin('bone',p,X,[(.038,.010),(.125,.010),(.127,.009)],14)
        spin(m,p,X,[(0,.008),(.002,.012),(.040,.012),(.043,.011)],14)
        spin(m,p,X,[(.122,.0104),(.13,.0104),(.132,.008)],14)
        box(m,p+X*.025+Y*.012,(.04,.003,.007),.001)
    box('oak',(.242,1.301,-.367),(.140,.014,.052),.004)
    box('felt',(.242,1.322,-.367),(.142,.030,.055),.009,seg=2)
    # A loose sheet gripped at its top edge, with a lightly curled lower hem.
    note=V((.21,1.688,-.329))
    mesh('paper',[[note+rot(-5,'Z')@V((x,y,z)) for y,z in
         ((.048,0),(-.02,-.001),(-.044,-.005),(-.053,-.009))] +
         [note+rot(-5,'Z')@V((x,y,z-.001)) for y,z in
         ((-.053,-.009),(-.044,-.005),(-.02,-.001),(.048,0))]
         for x in (-.047,.047)])
    for x,y,z in ((.212,1.722,-.3296),(.299,1.747,-.328),(.343,1.71,-.328)):
        spin('brass',(x,y,z),-Z,[(0,.014),(.003,.016),(.005,.016)],16)
        spin('oxide',(x,y,z),-Z,[(.004,.015),(.012,.015),(.015,.012),(.016,.009)],16)
    finish('Board')


noticeboard()


def tool_strip():
    # Stops meet the front flange at the two end positions.
    for x in (-.670,.436):
        box('cast',(x,1.99,-.181),(.038,.102,.093),.004)
        box('rubber',(x,2.04,-.18),(.04,.037,.088),.005)
        fastener((x,1.97,-.227),-Z,.009)
    box('iron',(-.17,1.749,-.188),(1.127,.042,.024),.003)
    for x in (-.69,.351):
        box('cast',(x,1.749,-.09),(.035,.065,.2),.003)
        fastener((x,1.749,-.2),-Z,.008)
    for i in range(17):
        x=-.628+i*.056
        rod('black',(x,1.749,-.199),(x,1.749,-.201),.006,9)
    for x in (-.630,-.543,-.464,-.397,-.335,-.245,-.13,.032):
        cable('brass',[(x,1.749,-.198),(x,1.749,-.213),(x,1.744,-.22),
              (x,1.718,-.224),(x,1.71,-.231),(x,1.71,-.248),
              (x,1.718,-.254),(x,1.731,-.254)],.0045,8)
    for x,size in ((-.630,1),(-.543,.83)):
        pivot=V((x,1.705-.044*size,-.24))
        for s in (-1,1):
            jaw=[(.002,.053),(.006,.053),(.017,.013),(.015,.003),(.011,-.020),
                 (.018,-.042),(.009,-.045),(.001,-.019),(-.009,-.008),
                 (-.008,.006),(.009,.017)]
            plate('nickel',pivot+Z*.003*s,[(a*s*size,b*size) for a,b in jaw],.009,.0009)
            mesh('oxide',[[pivot+V(((u+r*cos(a*tau/10))*s,v,r*sin(a*tau/10)))*size
                 for a in range(10)] for u,v,r in ((.013,-.027,.01),(.0155,-.03,.014),
                 (.016,-.036,.014),(.016,-.039,.011),(.026,-.081,.011),
                 (.029,-.106,.012),(.025,-.141,.012),(.023,-.151,.009),(.023,-.154,.005))])
        spin('nickel',pivot,-Z,[(-.01,.015),(.011,.015),(.013,.013)],14)
        rod('iron',pivot-Z*.012,pivot-Z*.015,.008,12)
    for x,f in ((-.464,1),(-.397,.8)):
        # Ring end, forged shank, open jaw with a relieved throat.
        eye=V((x,1.7145-.012*f,-.241))
        spin('nickel',eye,-Z,[(h*f,r*f) for h,r in
             ((-.007,.019),(.005,.019),(.007,.017),(.007,.012),(-.007,.012))],16,True)
        jaw=[(-.012,-.013),(-.009,-.029),(-.009,-.138),(-.014,-.15),
             (-.024,-.159),(-.027,-.173),(-.023,-.185),(-.014,-.194),
             (-.014,-.167),(-.008,-.163),(.008,-.163),(.014,-.167),
             (.014,-.194),(.023,-.185),(.027,-.173),(.024,-.159),(.014,-.15),
             (.009,-.138),(.009,-.029),(.012,-.013)]
        plate('nickel',eye,[(a*f,b*f) for a,b in jaw],.012*f,.0012)
        box('iron',eye-Y*(.082*f)-Z*(.006*f),(.009*f,.106*f,.0018),.0008)
    for x,m in ((-.335,'oxide'),(-.13,'dark')):
        p=V((x,1.7065,-.241))
        spin('nickel',p,Z,[(-.005,.014),(.005,.014),(.005,.008),(-.005,.008)],14,True)
        spin(m,p,-Y,[(.009,.01),(.013,.017),(.023,.021),(.052,.021),
              (.084,.014),(.094,.017),(.1,.016)],12)
        spin('brass',p,-Y,[(.098,.014),(.11,.014),(.112,.012)],12)
        rod('nickel',p-Y*.11,p-Y*.207,.0045,8)
        box('nickel',p-Y*.21,(.011,.015,.003),.0007)


tool_strip()


def cassette(p,r):
    """p is the top of the floor at the back of the box."""
    box('oak',p+r@V((0,-.006,-.099)),(.202,.012,.198),.0025,r)
    box('oak',p+r@V((0,.054,-.007)),(.202,.11,.014),.002,r)
    front=[(-.101,-.001),(-.101,.046),(-.033,.046),(-.029,.044),
           (-.023,.033),(-.018,.031),(.018,.031),(.023,.033),
           (.029,.044),(.033,.046),(.101,.046),(.101,-.001)]
    plate('oak',p-r@Z*.191,front,.014,.0015,r)
    for s in (-1,1):
        mesh('oak',[[p+r@V((x*s,y,z)) for y,z in
              ((-.001,-.013),(.108,-.013),(.046,-.185),(-.001,-.185))]
              for x in (.089,.101)],.0016)
        for h in (.008,.031):
            box('dark',p+r@V((s*.095,h,-.198)),(.011,.009,.002),.0007,r)


def bearing(p,axis,r):
    spin('alloy',p,axis,[(h*r,d*r) for h,d in
         ((0,1),(.52,1),(.57,.95),(.57,.47),(.52,.42),(0,.42))],16,True)
    spin('black',p,axis,[(h*r,d*r) for h,d in
         ((.56,.87),(.59,.87),(.59,.55),(.56,.55))],16,True)
    for j in range(9):
        u=axis.cross(X)
        q=p+(axis*.57+X*(.71*cos(tau*j/9))+u*(.71*sin(tau*j/9)))*r
        spin('nickel',q,axis,[(0,.115*r),(.08*r,.1*r),(.118*r,.05*r)],6)


def gear(p,r,radius,n):
    # Trace the tooth flanks, then return through the open bore.
    profile=[(tau*(j+a)/n,radius*d) for j in range(n)
             for a,d in ((0,.81),(.12,1),(.5,1),(.62,.81))]
    mesh('brass',[[p+r@V((cos(a)*(bore or d),y,sin(a)*(bore or d))) for a,d in profile]
          for y,bore in ((0,0),(.028,0),(.028,.29*radius),(0,.29*radius))],loop=True)
    spin('alloy',p,r@Y,[(.027,radius*.47),(.037,radius*.47),
         (.039,radius*.42),(.039,radius*.28),(.027,radius*.28)],14,True)


def wall_bins():
    tilt=rot(-34,'X')
    axis=tilt@Y
    for i in range(3):
        x=.639+i*.227
        p=V((x,1.798,-.19))
        cassette(p,tilt)
        for s in (-1,1):
            u=x+s*.069
            mesh('cast',[[V((u+d,y,z)) for y,z in
                  ((1.967,-.195),(1.967,-.217),(1.904,-.267),(1.858,-.257),
                   (1.862,-.237),(1.898,-.248),(1.95,-.195))]
                  for d in (-.013,.013)],.002)
            fastener((u,1.954,-.22),-Z,.008)
        if i==0:
            for a,b,d in ((-.042,-.067,.038),(.04,-.069,.041),
                          (-.052,-.145,.027),(.006,-.153,.023),(.055,-.151,.019)):
                q=p+tilt@V((a,0,b))
                bearing(q,axis,d)
                if d>.03:
                    bearing(q+axis*(d*.687),axis,d)
        elif i==1:
            for k in range(12):
                layer,j=divmod(k,6)
                # Each bottom screw rests on a head flat and the threaded end.
                u=rot((-1)**j*6+(180 if j%2 else 0))@rot(4,'Z')@X
                q=p+tilt@V((.04*(j%2*2-1),.0092,-.05-.048*(j//2)))
                if layer:
                    q=p+tilt@V((-.052+.052*(j//2),.0235,-.058-.082*(j%2)))
                    u=rot(90+(-1)**j*6)@X
                v=tilt@u
                rod('alloy',q-v*.033,q+v*.024,.006,8)
                spin('nickel',q,v,[(.023,.011),(.031,.011),(.033,.009)],6)
                for t in range(4):
                    rod('nickel',q-v*(.031-t*.005),q-v*(.029-t*.005),.0069,7)
        else:
            for a,b,d,n in ((-.035,-.074,.050,16),(.052,-.063,.031,11),
                            (.038,-.139,.04,13),(-.042,-.153,.023,9)):
                gear(p+tilt@V((a,0,b)),tilt,d,n)


wall_bins()


def bench_bin():
    r=rot(-6)
    p=V((-.37,.9295,-.57))+r@Z*.099
    cassette(p,r)
    for x,z,d,n in ((-.042,-.061,.041,14),(.044,-.059,.035,11)):
        gear(p+r@V((x,0,z)),r,d,n)
    # Three stacks of annular shims, with a few loose ones near the cut-out.
    for x,z,d,layers in ((-.061,-.127,.023,4),(-.006,-.137,.028,3),
                         (.054,-.121,.024,5),(.033,-.162,.017,1),(.07,-.16,.016,1)):
        for j in range(layers):
            q=p+r@V((x+.001*sin(j*2),j*.005,z+.001*cos(j)))
            spin('nickel' if j%3 else 'alloy',q,Y,
                 [(0,d),(.004,d),(.005,d-.001),(.005,d*.49),(0,d*.49)],12,True)


bench_bin()
