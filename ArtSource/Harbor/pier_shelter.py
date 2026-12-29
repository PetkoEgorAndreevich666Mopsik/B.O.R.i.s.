"""Passenger shelter. Uses the metre-space mesh helpers from harbor.py."""


def canopy():
    cx, spring, radius = .592, 2.744, 1.49
    stations = [5.64 + 2.624*i for i in range(4)] + [15.31,17.13]
    iron = paint("353b40", 1)
    rust = paint("654338", 1)
    edge = paint("765044", 1)
    ash = paint("525353", 1)

    # The two outside frames have lost their sheets. Carry the ridge tie
    # across both, with the lower purlins ending on the last intact frame.
    for side in (-1, 1):
        x = cx + side*radius
        middle = (stations[0]+stations[-1])/2
        box((x, spring, middle), (.142, .151, 11.94), iron, .012)
        box((x+.036*side, spring-.067, middle), (.208, .041, 11.99), ash)
        box((x+.085*side, spring+.061, middle), (.132, .039, 11.96), rust)
        for i, z in enumerate(stations):
            base = V((x, 0 if i == 0 else -.010, z))
            # Cast socket tapering up to the post, on a bolted footplate.
            # A deeper bedding plate at the broken bay seats the socket
            # across the cupped plank without changing the bolt datum.
            bed = .012 if i == 3 else 0
            box(base+(.029-bed*.5)*Y, (.37, .094+bed, .35), iron, .009)
            drum(base, [(.064,.157),(.103,.156),(.19,.108),(.34,.098)], rust, 8)
            drum(base, [(.31,.113),(.345,.114),(.369,.087)], ash, 8)
            for dx in (-.121,.121):
                for dz in (-.114,.114):
                    p = base + V((dx, .07, dz))
                    rod(p, p+.039*Y, .028, bolt, 6)
            rod(base+.318*Y, (x,2.682,z), .082, ash, 8, .073)
            drum((x,0,z), [(2.331,.075),(2.35,.103),(2.399,.103),(2.544,.085)], iron, 8)
            # Knee braces end against the lower flange, not in the void
            # at either end of the shelter.
            for k in (-1, 1):
                if 0 <= i+k < len(stations):
                    beam((x,2.376,z), (x,2.675,z+k*.352), .069, rust)
            box((x,2.604,z), (.215,.164,.232), iron)
            box((x,2.68,z), (.297,.061,.308), rust)
            # The clamp bridges both eave flanges. Its outer face and
            # fastener heads must clear the projecting drip lip.
            box((x+side*.128,spring,z), (.087,.276,.221), iron, .008)
            for dy in (-.066,.066):
                p = V((x+side*.164,spring+dy,z))
                rod(p,p+side*.036*X,.035,bolt,6)

    # Bend rectangular strip about the spring line. All skins and raised
    # seams share the same angular stops, including the arch soffit.
    def roll(r0, r1, z0, z1, color):
        rings = []
        for k in range(25):
            # Stagger the hems inside the angle iron at the spring line.
            trim = (r1 - radius)*.31
            angle = trim + (pi-2*trim)*k/24
            direction = X*cos(angle) + Y*sin(angle)
            rings.append([V((cx,spring,z)) + direction*r
                          for r,z in ((r0,z0),(r1,z0),(r1,z1),(r0,z1))])
        loft(rings, color)

    for i, z in enumerate(stations):
        roll(1.414,1.542,z-.065,z+.065,iron)
        if i >= 3:
            roll(1.424,1.555,z+.059,z+.089,rust)
            for k in (2,5,8,12,16,19,22):
                p = V((cx,spring,z+.083)) + 1.49*(X*cos(k*pi/24)+Y*sin(k*pi/24))
                rod(p,p+.036*Z,.033,bolt,6)
    for k in (5,12,19):
        theta = k*pi/24
        end = stations[-1] if k == 12 else stations[3]
        p = V((cx,spring,0)) + 1.419*(X*cos(theta)+Y*sin(theta))
        beam(p+Z*stations[0], p+Z*end, .074, ash)

    def skin(rows, color):
        # A two-sided grid with a closed cut edge. Keep the ends in quads
        # so a curled cross-section never needs a concave cap.
        points = [v for row in rows for pair in row for v in pair]
        stride, faces = 2*len(rows[0]), []
        for r in range(len(rows)):
            for c in range(len(rows[0])):
                i = r*stride + 2*c
                if r and c:
                    for j in (i,i+1):
                        faces.append((j-stride-2,j-stride,j,j-2))
                if c and r in (0,len(rows)-1):
                    faces.append((i-2,i-1,i+1,i))
                if r and c in (0,len(rows[0])-1):
                    faces.append((i-stride,i-stride+1,i+1,i))
        kit.add(points, faces, color)

    def buckled(z, peak, depth, skew, color):
        # Shallow impacts between seams. Leave both hems seated and put
        # a small displaced ridge beside the deeper side of the crease.
        rows = []
        for k in range(25):
            a = .02325 + (pi-.0465)*k/24
            radial = X*cos(a)+Y*sin(a)
            row = []
            for t in (0,.19,.36,.49,.63,.78,1):
                d = (k-peak-skew*(t-.49))/2.7
                dish = max(0,1-d*d)**2
                lip = max(0,1-((d-.7)*2.3)**2)**2
                shift = depth*(.36*lip-dish)*sin(t*pi)**2
                centre = V((cx,spring,z+.008+1.296*t))+radial*(1.55+shift)
                row.append((centre-.015*radial,centre+.015*radial))
            rows.append(row)
        skin(rows,color)

    # Standing seams and alternating old red paint. The folded caps hide
    # the butt joints, with a slight lip at the eaves to shed water.
    courses = [stations[0]+1.312*i for i in range(7)]
    for i, tone in enumerate(("7d4034","864636","803d31","894535","834135","773e33")):
        if i == 5:
            buckled(courses[i],20.1,.065,2.4,paint(tone,6))
        elif i == 4:
            buckled(courses[i],16.8,.037,-1.2,paint(tone,6))
        else:
            roll(1.535,1.565,courses[i]+.008,courses[i+1]-.008,paint(tone,6))
    for z in courses:
        roll(1.531,1.606,z-.029,z+.029,edge)
    for side in (-1,1):
        box((cx+side*1.554,spring+.086,9.576), (.073,.05,7.912), iron)
        # Only intermediate seams need a separate rivet at the eaves.
        for z in courses[1::2]:
            rod((cx+side*1.57,spring+.094,z), (cx+side*1.627,spring+.094,z),
                .037,bolt,6)

    # The torn seventh sheet is still trapped under the last seam. Keep
    # thickness around the rip, even where it curls back over the barrel.
    # Each gap cuts through the sheet and leaves the two outer hoops bare.
    def fragment(first, last, lengths, bend, color):
        rows = []
        for i, length in enumerate(lengths):
            t = i/(len(lengths)-1)
            a = (first+(last-first)*t)*pi/48
            radial = X*cos(a)+Y*sin(a)
            # Capture the torn hem under the raised seam, clear of the
            # 1.542 m hoop and just above the soffit of the adjacent rib.
            p = V((cx,spring,stations[3]+.112)) + 1.557*radial
            row = [(q-.009*radial,q+.009*radial) for q in (p-.094*Z,p)]
            # A single twist across each tongue. The short cuts stop
            # before the crease while long edges peel back over it.
            curl = bend*(.76+.39*t+.11*sin(t*tau))*min(1,length/.24)
            for fraction, turn in ((.31,.075),(.22,.31),(.21,.73),(.16,1.16),(.1,1.44)):
                angle = turn*curl
                p += length*fraction*(Z*cos(angle)+radial*sin(angle))
                offset = .009*(radial*cos(angle)-Z*sin(angle))
                row.append((p-offset,p+offset))
            rows.append(row)
        skin(rows,color)

    fragment(2,6, [.042,.13,.091,.192,.07], -.55, rust)
    fragment(6.35,15.35, [.13,.29,.32,.36,.47,.46,.49,.22,.395,.42,.32,.27,.19,.06],
             -1.14, paint("723a2c",6))
    fragment(15.7,22.7, [.091,.25,.341,.31,.215,.24,.083,.043], -.91, rust)
    # From C-07 the silhouette shows a curled top corner and a broader
    # turned-under apron, with a split just above the eave.
    fragment(25.3,28.3, [.048,.092,.11,.055], -.39, iron)
    fragment(28.8,38.1, [.062,.19,.31,.329,.37,.55,.557,.53,.46,.487,.41,.13,.21,.19,.094,.059],
             .92, paint("874635",6))
    fragment(38.4,45.4, [.117,.155,.31,.36,.294,.512,.589,.637,.621,.59,.439,.398,.153,.093],
             -1.22, paint("763d32",6))
    fragment(45.9,47.9, [.07,.129,.047], -.53, rust)

    # Remnants of clips still trapped under the hex heads on the two
    # stripped hoops. Isolate the extra parts from the landing's palette.
    state = rnd.getstate()
    for station,k,lift in ((4,5,.066),(4,16,.114),(4,22,.042),(5,8,.05),(5,19,.083)):
        a = k*pi/24
        radial, tangent = X*cos(a)+Y*sin(a), Y*cos(a)-X*sin(a)
        base = V((cx,spring,stations[station]))
        loft([[base+r*radial+(z+b)*Z+w*tangent
               for w,b in ((-.045,-.007),(.045,-.007),(.045,.007),(-.045,.007))]
              for r,z in ((1.441,.093),(1.554,.093),(1.578,.111),(1.584+lift*.4,.111+lift))], edge)
    rnd.setstate(state)


def bench():
    # First covered bay, facing the loading edge. Feet straddle the
    # concrete/timber transition without landing on its steel cover.
    x,z = 1.60,6.952
    plank = paint("726b65",2)
    frame = paint("41484b",1)
    rake = rot(-.164,'Z')
    for sign in (-1,1):
        t = z+sign*.855
        for side in (-1,1):
            foot = V((x+.239*side,0,t))
            box(foot+.011*Y,(.178,.067,.16),frame,.006)
            for k in (-1,1):
                stud = foot+V((side*.058,.04,k*.049))
                rod(stud,stud+.024*Y,.018,bolt,6)
            rod(foot+.034*Y,(x+.139*side,.387,t),.056,frame,7,.037)
        box((x,.39,t),(.611,.098,.082),frame,.009)
        beam((x+.218,.366,t),(x+.322,.969,t),.068,frame,.007)
        beam((x-.148,.348,t),(x+.201,.167,t),.044,grey)
    beam((x,.337,z-.885),(x,.337,z+.885),.061,frame)
    for i in range(3):
        box((x-.173+i*.159,.47,z),(.147,.074,2.19),plank,.011)
        centre = V((x+.212+i*.024,.587+i*.146,z))
        box(centre,(.064,.13,2.196),plank,.012,rake)
        for sign in (-1,1):
            p = centre+sign*.855*Z
            rod(p-.024*X,p-.045*X,.022,bolt,6)
