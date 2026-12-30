"""Overhead services in local corridor metres, loaded by sector.py."""


def service_conduits(side):
    # Two independently clamped conduits from the C-07 corner, through
    # the concrete reveal, to a junction just short of the first flight.
    source, target = 3.432, side-.093
    z0, z1 = -2.57, -3.47
    offset = target-source
    angle = 2*math.atan(offset/(z0-z1))
    radius = offset/(2*(1-cos(angle)))
    for sign in (-1,1):
        start, finish = 2.598+sign*.048, 2.504+sign*.043
        profile = [(source,start,-.23,0)]
        for i in range(7):
            a = i*angle/6
            profile.append((source+radius*(1-cos(a)),start+(finish-start)*i/12,
                            z0-radius*sin(a),a))
        for i in range(5,-1,-1):
            a = i*angle/6
            profile.append((target-radius*(1-cos(a)),finish+(start-finish)*i/12,
                            z1+radius*sin(a),a))
        profile.append((target,finish,-5.692,0))
        points,faces = [],[]
        n = 12
        for cx,h,zz,a in profile:
            tangent = x*cos(a)+z*sin(a)
            base = len(points)
            for i in range(n):
                points.append(V((cx,h,zz))+.022*(tangent*cos(tau*i/n)+y*sin(tau*i/n)))
                if base:
                    k,j = base+i,base+(i+1)%n
                    faces.append((k-n,j-n,j,k))
        faces.extend((range(n),range(len(points)-n,len(points))))
        part(points,faces,iron)
        for zz in (-.22,-2.68):
            rod(steel,(source,start,zz-.028),(source,start,zz+.01),.034,16,.004)
        for cx,h,wall,stations in (
            (source,start,3.49,(-.528,-1.447,-2.371)),
            (target,finish,side-.066,(-3.627,-4.68,-5.392))):
            for zz in stations:
                box(steel,((wall+cx-.026)/2,h,zz),(wall-cx+.027,.064,.042),.005)
                cap((cx-.026,h,zz),-x,.009)
    # Both faces have a steel gland plate and a fire-stop behind the bend.
    for zz,cx,h in ((-2.674,3.422,2.598),(-2.857,3.524,2.57)):
        box(steel,(cx,h,zz),(.216,.208,.021),.006)
        for sign in (-1,1):
            cap((cx+.082*sign,h,zz+.009*(1 if zz>-2.8 else -1)),
                z if zz>-2.8 else -z,.012)
    box(iron,(side-.109,2.504,-5.78),(.097,.25,.235),.021)
    box(steel,(side-.164,2.504,-5.78),(.028,.212,.199),.009)
    for a in (-1,1):
        for b in (-1,1):
            cap((side-.178,2.504+a*.077,-5.78+b*.07),-x,.012)
    # Short buried take-off to the step lights, entering the belt-side wall.
    rod(iron,(target,2.504,-5.866),(target,2.504,-5.947),.023,12)
    rod(steel,(target,2.504,-5.947),(side-.056,2.504,-5.947),.034,14,.003)


def high_feed():
    # Sweep every conductor and side channel as a single closed shell. The
    # mounting frame turns about Z, so the clear spacing survives both bends.
    start, end = WEST-37.46, 24.81
    bend, radius, angle = 3.196, .84, .95
    rise = 5.312 - 3.445
    incline = (rise - 2*radius*(1-cos(angle))) / sin(angle)
    u = bend + radius*sin(angle)
    v = radius*(1-cos(angle))
    flat = u + incline*cos(angle) + radius*sin(angle)
    assert flat < 6.18 and 3.219+rise-DECK > 2.25

    def turn(a):
        return radius*sin(a), radius*(1-cos(a)), a

    def slope(length):
        return u+length*cos(angle), v+length*sin(angle), angle

    path = [(start,0,0)]
    steps = 7
    for i in range(steps+1):
        dx,dy,a = turn(i*angle/steps)
        path.append((bend+dx,dy,a))
    for i in range(steps,-1,-1):
        dx,dy,a = turn(i*angle/steps)
        path.append((flat-dx,rise-dy,a))
    path.append((end,rise,0))
    assert all(b[0]>a[0] for a,b in zip(path,path[1:]))

    def sweep(mat, profile):
        n = len(profile)
        vertices = [(cx-(h-3.32)*sin(a), 3.32+dy+(h-3.32)*cos(a), AXIS+off)
                    for cx,dy,a in path for h,off in profile]
        faces = [range(n), range(len(vertices)-n,len(vertices))]
        for i in range(0,len(vertices)-n,n):
            for j in range(n):
                p0,p1 = i+j,i+(j+1)%n
                faces.append((p0,p1,p1+n,p0+n))
        part(vertices,faces,mat)

    def channel(mat,h,offset,dy,dz):
        sweep(mat,[(h+dy*i*.5,offset+dz*j*.5) for i,j in ((1,1),(-1,1),(-1,-1),(1,-1))])

    def core(mat,h,offset,r,n=10):
        sweep(mat,[(h+r*sin(i*tau/n),offset+r*cos(i*tau/n)) for i in range(n)])

    # A recessed bed in each ceiling and an exposed ladder between them.
    for a,b,dy in ((start+.028,GATE-.11,0),(flat,end-.028,rise)):
        box(void, ((a+b)*.5,3.434+dy,AXIS), (b-a,.045,1.334))
    channel(iron,3.342,0,.148,.28)
    core(steel,3.25,0,.018)
    for s in (-1,1):
        channel(steel,3.33,s*.16,.181,.04)
        channel(dark,3.325,s*.573,.152,.035)
        channel(steel,3.414,s*.621,.026,.115)
        channel(steel,3.236,s*.615,.026,.127)
        channel(edge,3.220,s*.675,.006,.012)
        for i, mat in enumerate((red if s>0 else iron,wire,dark,iron,wire)):
            core(mat,3.297,s*(.224+.071*i),.033,12)
        for i, mat in enumerate((dark,red,wire,iron)):
            core(mat,3.273+.036*i,s*.648,.016)

    def rung(cx,dy=0,a=0,suspended=False):
        near = -13 < cx < 9
        at = V((cx,3.32+dy,AXIS))
        R = rot('Z',a)
        normal = R@y
        for s in (-1,1):
            def pos(h,d):return at+normal*(h-3.32)+z*(s*d)
            box(steel,pos(3.25,.37),(.066,.033,.432),.005 if near else 0,R)
            box(iron,pos(3.317,.675),(.061,.206,.03),.004 if near else 0,R)
            if near:
                for d in (.179,.556):cap(pos(3.236,d),-normal,.012)
                for h in (3.257,3.394):cap(pos(h,.688),s*z,.012)
            if suspended:
                # Both threaded rods are outboard of the outermost feeder.
                bottom = pos(3.315,.748)
                top = V((bottom.x,5.308,bottom.z))
                box(steel,pos(3.315,.716),(.084,.048,.104),.006,R)
                rod(iron,bottom-y*.05,top,.013)
                rod(edge,bottom-y*.043,bottom-y*.023,.023,6)
                box(steel,top-y*.015,(.165,.035,.119),.005)
                for side in (-1,1):cap(top-y*.031+x*(side*.054),-y,.013)

    for i in range(22):rung(WEST-.85-1.7*i)
    for i in range(-5,3):rung(i*1.1)
    for gate in (WEST,GATE):
        for s in (-1,1):rung(gate+s*.21)
    for fraction in (.14,.86):
        rung(*slope(incline*fraction),suspended=True)
    for i in range(12):rung(flat+.31+i*1.64,rise)

    # Compression plates seal the cable runs into the two distant bulkheads.
    for xx,h in ((start+.04,3.32),(end-.04,3.32+rise)):
        box(iron,(xx,h,AXIS),(.083,.249,1.456),.009)


def ceiling():
    high_feed()


    def pendant(cx):
        near = cx > -13
        def pad(mat, h, dx, dy, dz, e=0):
            box(mat, (cx, h, AXIS), (dx, dy, dz), e if near else 0)

        pad(dark, 3.229, .71, .062, .138, .009)
        pad(steel, 3.193, .808, .064, .238, .014)
        pad(edge, 3.163, .761, .028, .213, .006)
        pad(light, 3.115, .711, .087, .173, .032)
        if not near:
            for i in range(-2, 3):
                box(iron, (cx+.155*i, 3.068, AXIS), (.011, .017, .179))
            return

        # Closed U-shaped wire hoops in section. Both ends land in the bezel.
        def arch(r):
            pts = [(.05+r, 3.157)]
            for s in (1, -1):
                for j in range(4):
                    t = (j if s == 1 else 3-j)*pi/6
                    pts.append((s*(.05+r*cos(t)), 3.111-r*sin(t)))
            return pts + [(-.05-r, 3.157)]

        profile = arch(.053) + arch(.045)[::-1]
        for i in range(-3, 4):
            loft(*[[(cx+.111*i+d, h, AXIS+offset) for offset, h in profile]
                    for d in (-.0045, .0045)], iron)
        for s in (-1, 1):
            zz = AXIS+.044*s
            rod(steel, (cx-.341, 3.06, zz), (cx+.341, 3.06, zz), .004, 8)
            for side in (-1, 1):
                cap((cx+.383*s, 3.164, AXIS+.078*side), -y, .009)

    def grille(cx, cz, dy=0):
        # Spun flange around a recessed diamond mesh intake.
        rod(void, (cx, 3.425+dy, cz), (cx, 3.456+dy, cz), .183, 40)
        n = 40
        section = ((.181, 3.45), (.181, 3.415), (.185, 3.41),
                   (.211, 3.41), (.218, 3.417), (.218, 3.45))
        verts = [(cx+r*cos(i*tau/n), h+dy, cz+r*sin(i*tau/n))
                 for r, h in section for i in range(n)]
        faces = []
        for j in range(len(section)):
            a, b = j*n, (j+1)%len(section)*n
            for i in range(n):
                k = (i+1)%n
                faces.append((a+i, a+k, b+k, b+i))
        part(verts, faces, steel)
        for s in (-1, 1):
            for i in range(-8, 9):
                d = .021*i
                half = math.sqrt(.184**2-d*d)
                c = V((cx, 3.419+s*.002+dy, cz)) + (z-s*x).normalized()*d
                v = (x+s*z).normalized()*half
                rod(iron, c-v, c+v, .0026, 6)
            for sign in (-1, 1):
                cap((cx+s*.14, 3.412+dy, cz+sign*.14), -y, .009)

    for cx in (-2.2, 0, 2.2):
        pendant(cx)
    for i in range(11):
        pendant(WEST-1.7-3.4*i)
    for side in (-1, 1):
        grille(WEST-1.7, AXIS+side*1.325)
    # The high return has the same covered globes and intake pattern as
    # the low hall. Preserve clearance over the top landing of the stair.
    for i in range(4):
        box(steel,(7.92+4.4*i,5.103,AXIS),(.578,.053,.122),.003)
        lamp((7.92+4.4*i,5.061,AXIS),length=.71,w=.173)
    for side in (-1,1):
        # Draw a second intake pair in the upper structure using the same tooling.
        grille(7.92,AXIS+side*1.325,5.312-3.445)
