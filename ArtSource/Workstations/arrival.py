"""C-07 entry wall. The Y-up joinery kit supplies the mesh and finish functions.

The wall is at local Z +25 mm, with an upright at X -430 mm. Keep the two
switches at Y 1.33 and the stand for the open suitcase in front of the seat clear.
"""


def screw(x, y, z, angle, r=.005):
    # Slotted screws seated in the face, the slot dark with oil.
    spin('brass', (x,y,z), -Z, [(-.001,r),(.0006,r),(.0015,r*.8)], 10)
    box('black', (x,y,z-.0014), (r*1.44,.0013,.0006), rotation=rot(angle,'Z'))


def hook(x):
    # Sand-cast backplate with a small rolled edge and a dark joint at the wall.
    def plate(z, r):
        return [V((x+sx*.022+r*cos(t),1.818+sy*.033+r*sin(t),z))
                for i,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                for t in (i*pi/2+j*pi/6 for j in range(4))]

    mesh('black', [plate(.026,.014),plate(.022,.014)])
    mesh('alloy', [plate(.0225,.012),plate(.020,.014),plate(.011,.014),
                   plate(.008,.011)])
    for a in (-1,1):
        for b in (-1,1):
            screw(x+a*.022,1.818+b*.03,.008,17*a+32*b+x*95)
    spin('iron', (x,1.811,.009), -Z,
         [(0,.021),(.004,.021),(.008,.018),(.022,.015),(.033,.015)], 14)

    # The long horn carries a hat. The short return catches a hanging loop.
    for radius,path in zip((.0115,.0105),(
        ((1.809,-.014),(1.817,-.036),(1.836,-.055),(1.893,-.086),(1.923,-.105)),
        ((1.811,-.014),(1.787,-.027),(1.766,-.046),(1.756,-.065),(1.754,-.082),
         (1.758,-.099),(1.771,-.112),(1.786,-.116)))):
        points = [V((x,y,z)) for y,z in path]
        cable('iron', points, radius, 10)
        axis = (points[-1]-points[-2]).normalized()
        spin('brass', points[-1], axis, [(-.007,.011),(-.004,.013),(-.001,.016),
             (.005,.017),(.011,.015),(.015,.010),(.017,.005)], 12)


for x in (-.26,0,.26):
    hook(x)
finish('Hooks')


def worn_edge(start, end, y, z, radius, seed):
    # Tiny splinters interrupted by long stretches of the original eased edge.
    wear = random.Random(seed)
    marks = []
    for _ in range(9):
        center = wear.uniform(start+.038,end-.038)
        for _ in range(wear.randint(1,4)):
            x = center + wear.uniform(-.022,.022)
            width = wear.uniform(.002,.016)
            depth = wear.uniform(.10,.38)*radius
            if any(abs(x-a)<(width+b)*.5+.001 for a,b in marks):
                continue
            marks.append((x,width))
            mesh('rim', [[V((x+f*width,y-h,z+d)) for h,d in (
                (radius*.24,radius*.34), (radius*.41+depth*w,radius*.17),
                (radius*.63,radius*.69))]
                for f,w in ((-.5,.08),(.08,1),(.5,.11))])


def leg(x):
    # A single bent steel strap per end, rolled across the edges of the strip.
    def bend(w, r):
        return [V((x+w,.208+sy*.154+r*cos(t),-.358+sz*.104+r*sin(t)))
                for i,(sy,sz) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                for t in (i*pi/2+j*pi/10 for j in range(6))]

    mesh('iron', [bend(w,r) for w,r in ((-.032,.049),(-.029,.052),(.029,.052),
                  (.032,.049),(.032,.034),(.029,.031),(-.029,.031),(-.032,.034))],
         loop=True)
    for z in (-.45,-.266):
        box('rubber', (x,.0015,z), (.061,.003,.071), .001)
    for z in (-.473,-.358,-.243):
        # Fix from below and leave the seating face smooth.
        fastener((x,.393,z), -Y, .008)
    for side in (-1,1):
        # Narrow rubbed line where a boot can brush the return.
        y = .185+.092*side
        mesh('alloy', [[V((x+side*w,y+dy,-.358-d)) for w,d in
                        ((.0307,.1541),(.0298,.1557),(.0288,.153))]
                       for dy in (-.028,.029)])


def seat():
    for x in (-.379,.379):
        leg(x)
    for j in (-1,0,1):
        box('oak', (0,.441,-.358+j*.115), (.908,.055,.11), .008, seg=3)
    worn_edge(-.454,.454,.4685,-.528,.008,21)
    for x in (-.379,.379):
        screw(x,.44,-.5267,54+x*87,.006)


def shelf():
    for x in (-.32,.546):
        box('iron', (x,2.005,.015), (.053,.162,.022), .005, seg=2)
        box('iron', (x,2.092,-.091), (.054,.016,.221), .004)
        beam('cast', (x,1.967,.008),(x,2.089,-.167),.019,.017,.003)
        screw(x,1.945,.004,23+x*117,.007)
        screw(x,2.053,.004,-38+x*73,.007)
        fastener((x,2.085,-.187), -Y, .006)
    box('oak', (.129,2.123,-.105), (.996,.046,.247), .007, seg=3)
    worn_edge(-.369,.627,2.146,-.2285,.007,39)


def blanket():
    # A continuous flat roll, including the exposed spiral on both ends.
    # Three woven stripes return under the last turn of the blanket.
    def spiral(i, x, inset):
        t = tau*(i/28-.23)
        radius = .0195+.021*i/28-inset
        # Keep the underside on the wood, with a soft dip at mid-span.
        lift = (.85-.052*cos(8*x))*(radius*sin(t)+.0825*sin(.23*tau))
        return V((x+.003*sin(2*t+.4)+.002*cos(t),
                  2.146+lift, -.119+radius*cos(t)+.005*sin(4*x)))

    mesh('felt', [[spiral(i,x,d) for x,d in (
        (-.313,.006),(-.309,0),(-.226,0),(-.13,0),(.026,0),(.265,0),(.27,.006),
        (.27,.013),(.265,.0185),(.026,.0185),(-.13,.0185),(-.226,.0185),
        (-.309,.0185),(-.313,.013))]
        for i in range(85)])
    for a in (-.226,-.187,-.148):
        mesh('paper', [[spiral(i,x,d) for x,d in (
            (a,-.0008),(a+.018,-.0008),(a+.018,.002),(a,.002))]
            for i in range(56,84)])


def key():
    # Hang the bow directly on the lower crook.
    p = V((-.26,1.737,-.078))
    spin('brass', p, -Z, [(-.004,.03),(-.004,.036),(-.002,.038),(.002,.038),
        (.004,.036),(.004,.03),(.002,.028),(-.002,.028)], 22, True)
    spin('brass', p, -Y, [(.034,.009),(.042,.009),(.045,.006),(.052,.006),
        (.054,.009),(.057,.009),(.06,.006),(.136,.006),(.139,.005)], 10)
    for dy,w in ((.117,.016),(.128,.022)):
        box('brass', p-Y*dy-X*(w*.5), (w,.007,.006), .001)


def cap():
    # A soft ribbed watch cap, hanging by its inside loop. The folded cuff
    # has its own rolled edge and flares slightly around the open mouth.
    cable('wool', [(x,y,-.08) for x,y in ((-.014,1.717),(-.011,1.764),
        (0,1.772),(.011,1.764),(.014,1.717))], .004)

    # Fold up the cuff so it clears the illuminated stock switch label.
    def ring(y, r):
        y = 1.735+.78*(y-1.735)
        points = []
        for i in range(72):
            t = i*tau/72
            radius = r*(1+.026*sin(3*t+4*y)) + (.0016 if i%2 else -.0016)
            points.append(V((radius*sin(t)+.084*(1.73-y),
                             y+.047*r*sin(t),-.079-.62*radius*cos(t))))
        return points

    mesh('wool', [ring(y,r) for y,r in (
        (1.735,.014),(1.716,.044),(1.678,.076),(1.62,.099),
        (1.558,.109),(1.51,.105),(1.504,.091),(1.55,.084),(1.609,.077))])
    mesh('wool', [ring(y,r) for y,r in (
        (1.504,.1),(1.509,.115),(1.52,.119),(1.569,.118),
        (1.581,.114),(1.586,.106),(1.58,.099))], loop=True)
    box('paper', (.014,1.584,-.153), (.034,.028,.006), .002)
    box('hide', (.014,1.586,-.156), (.022,.005,.002), .0006)


def jacket():
    # The canvas hangs from a tape loop over the short horn. The weight
    # pulls the left shoulder higher than the right, clear of the wool cap.
    cable('jacket', [(x,y,-.079) for x,y in (
        (.231,1.685),(.241,1.727),(.247,1.763),(.254,1.769),
        (.266,1.769),(.273,1.763),(.28,1.729),(.295,1.689))], .006, 8)

    def snap(p):
        spin('hide', p, -Z, [(-.004,.01),(.002,.01),(.004,.0085)], 10)
        spin('brass', p, -Z, [(.003,.007),(.006,.007),(.007,.005)], 10)

    # A slit shell rather than a filled bust. Each section gives height,
    # centre, breadth and depth radii, rotation of the fly, and half-opening.
    body = (
        (1.719,.261,-.078,.034,.022,.02,1.29),
        (1.685,.268,-.092,.064,.045,.07,.97),
        (1.632,.279,-.107,.099,.074,.14,.77),
        (1.578,.295,-.116,.122,.085,.22,.62),
        (1.518,.304,-.123,.138,.093,.29,.44),
        (1.446,.306,-.129,.142,.098,.38,.23),
        (1.373,.307,-.13,.139,.102,.4,.069),
        (1.307,.308,-.128,.146,.104,.4,.045),
        (1.241,.31,-.13,.144,.102,.39,.04),
        (1.19,.313,-.131,.151,.108,.38,.035),
        (1.13,.315,-.137,.158,.109,.36,.032),
        (1.08,.318,-.135,.158,.112,.35,.035),
        (1.025,.319,-.137,.161,.109,.34,.044),
        (.96,.317,-.141,.166,.111,.32,.061),
        (.89,.316,-.142,.174,.115,.29,.091),
        (.845,.315,-.143,.18,.114,.27,.145),
        (.815,.314,-.142,.19,.116,.26,.192),
        (.806,.314,-.141,.188,.116,.25,.201))

    def fabric(i, a, lift=0):
        y,x,z,w,d,lean,gap = body[i]
        # Gathered folds wander around the body as they fall. A small
        # twist in the placket leaves a glimpse of the lining at the hem.
        t = a + lean
        ripple = min(1,w/.11)*(.011*sin(6*a+4*y)+.006*cos(9*a-8*y)
                               +.004*cos(13*a+5*y)+.003*sin(17*a+y))
        fall = min(1,(1.72-y)*3.5)*(.026*sin(t)+.008*cos(4*t+y))
        return V((x+(w+ripple+lift)*sin(t),y+fall,
                  z-(d+ripple+lift)*cos(t)))

    def edge(i, side, lift=0):
        return fabric(i, side*body[i][-1], lift)

    def coat_ring(i):
        gap = body[i][-1]
        angles = [gap+(tau-2*gap)*j/38 for j in range(39)]
        return ([fabric(i,a) for a in angles] +
                [fabric(i,a,-.006) for a in reversed(angles)])

    mesh('jacket', [coat_ring(i) for i in range(len(body))])
    # Facing over the fly and the turned-up hem.
    def tape(rows):
        mesh('jacket', [[a,b,b+Z*.009,a+Z*.009] for a,b in rows])

    # The doubled facing extends just past the hem.
    fly = [(edge(i,-1,.006),fabric(i,-body[i][-1]-.186,.007))
           for i in range(5,len(body))]
    fly[-1] = tuple(p-Y*.004 for p in fly[-1])
    tape(fly)
    for i in (6,8,10,12,14,16):
        snap(fabric(i,-body[i][-1]-.091,.006))
    for side in (-1,1):
        cable('jacket', [edge(i,side,.002) for i in range(2,len(body))], .003, 6)
    cable('jacket', [fabric(16,.192+(tau-.384)*j/38,.001)
                     for j in range(39)], .004, 6)

    # Broad turned collar. The points fall over the seams of the sleeves.
    for side in (-1,1):
        tips = ((.223,1.681,-.086),(.178,1.637,-.109),(.128,1.582,-.155),
                (.17,1.576,-.21),(.245,1.533,-.245),(.32,1.452,-.238)) if side<0 else (
                (.315,1.684,-.079),(.356,1.632,-.113),(.421,1.565,-.19),
                (.436,1.539,-.206),(.41,1.496,-.219),(.395,1.441,-.222))
        outside = [V(p) for p in tips]
        inside = [edge(i,side,.005) for i in range(1,7)]
        tape(zip(inside,outside))
        cable('jacket', outside, .0055, 8)
        snap(outside[3]*.7+inside[3]*.3)

    # Follow the same meridians as the shell so the coarse folds of a
    # pocket do not cut back through the coat as the hem fans out.
    for side in (-1,1):
        def pocket_row(i, depth):
            gap = body[i][-1]
            return [fabric(i,side*(gap+(tau-2*gap)*k/38),depth) for k in range(2,7)]

        for top,bottom,depth in ((10,14,.007),(9,10,.015)):
            rows = []
            for i in range(top,bottom+1):
                row = pocket_row(i,depth)+pocket_row(i,-.002)[::-1]
                if i==top and top==10:
                    row = [p+Y*.005 for p in row]  # tuck under the flap
                rows.append(row)
            mesh('jacket', rows)
        cable('jacket', pocket_row(10,.015), .0035, 6)
        snap((pocket_row(9,.015)[2]+pocket_row(10,.015)[2])*.5)

    def sleeve(side):
        # Offset the elbows, with compressed folds on the inside of each
        # bend. Both cuffs end in hollow turnbacks, one resting farther back.
        def ring(y, r, crease=0):
            f = (1.58-y)/.64
            x = .3+side*(.074+.155*f-.031*f*f)+.018*f
            z = -.123+side*.037-.021*sin(f*pi)
            row = []
            for j in range(22):
                t = tau*j/22
                wave = .006*sin(4*t+7*f)+.003*cos(7*t-4*f)+crease*cos(2*t+6*f)
                drop = side*(.012*sin(t)-.008*cos(t))+crease*sin(t+1)
                row.append(V((x+(r+wave)*sin(t),y+drop,z-(r*.87+wave)*cos(t))))
            return row

        levels = ((1.591,.031),(1.565,.056),(1.524,.069),(1.463,.075),
                  (1.409,.071),(1.337,.074),(1.313,.068,.009),
                  (1.283,.077,-.009),(1.251,.064,.006),(1.23,.07,-.007),
                  (1.176,.068),(1.125,.07),(1.085,.065,.006),
                  (1.05,.066,-.004),(1.037,.062),(1.03,.071),
                  (1.021,.072),(.963,.07),(.956,.068),(.955,.057),
                  (.962,.055),(1.014,.052))
        shift = .024*side
        rows = [ring(y+shift,r,c[0] if c else 0) for y,r,*c in levels]
        mesh('jacket', rows)
        cable('jacket', rows[16], .0035, 6, True)
        snap(ring(.998+shift,.07)[0])

    sleeve(-1)
    sleeve(1)

    # Thin folded panels can be wound inward by local normal recalculation.
    # Orient each sewn piece by its signed volume after triangulation.
    bm = P['jacket']
    bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method='BEAUTY')
    unseen = set(bm.faces)
    while unseen:
        piece = [unseen.pop()]
        origin = piece[0].verts[0].co
        signed = 0
        for face in piece:
            a,b,c = (v.co-origin for v in face.verts)
            signed += a.dot(b.cross(c))
            for border in face.edges:
                for other in border.link_faces:
                    if other in unseen:
                        unseen.remove(other)
                        piece.append(other)
        if signed < 0:
            bmesh.ops.reverse_faces(bm, faces=piece)


def boot(side, x, z, yaw):
    # Sections run around a boot last, toe to heel. The inside edge is
    # straighter on the big-toe side. Mirror the last for the opposite foot.
    origin = V((x,.031,z))
    turn = rot(yaw)

    def at(u,h,v):
        return origin + turn @ V((u*side,h,v))

    outline = ((.00,.00),(.06,.56),(.15,.89),(.26,1),(.41,.96),
               (.61,.83),(.79,.84),(.91,.77),(.98,.5),(1,.0))

    def section(h, toe, heel, width):
        def point(a, t, w):
            skew = .006*max(0,1-t*4)*max(0,1-h/.118)
            return at(a*w*width-skew,h,toe+t*(heel-toe))
        return ([point(1,t,w) for t,w in outline] +
                [point(-1,t,w) for t,w in outline[-2:0:-1]])

    # Heel, forefoot tread, continuous rubber sole, waxed welt.
    for i,v in enumerate((-.111,-.078,-.045,-.012,.069,.102)):
        box('black', at(0,.005,v), ((.076,.104,.109,.098,.087,.078)[i],.01,.027),
            .002, turn)
    mesh('rubber', [section(*level) for level in (
        (.009,-.139,.125,.058),(.012,-.146,.13,.063),
        (.025,-.146,.13,.063),(.029,-.14,.125,.06))])
    mesh('felt', [section(*level) for level in (
        (.026,-.145,.13,.063),(.032,-.145,.13,.064),(.035,-.142,.129,.062))])
    throat = ((.082,-.082,.124,.062),(.101,-.052,.124,.06),
              (.126,-.029,.125,.059),(.15,-.02,.124,.058),
              (.175,-.016,.122,.057),(.201,-.022,.123,.061))
    mesh('hide', [section(*level) for level in (
        (.031,-.141,.127,.061),(.048,-.141,.129,.061),(.07,-.128,.126,.061),
        (.079,-.105,.125,.061),*throat,(.214,-.022,.123,.061))])
    # Padded collar with a recessed dark opening.
    mesh('rubber', [section(*level) for level in (
        (.199,-.023,.124,.062),(.206,-.028,.129,.066),(.22,-.026,.129,.065),
        (.226,-.018,.121,.058),(.225,-.004,.11,.048),(.209,-.002,.108,.047))],
        loop=True)
    mesh('black', [section(.213,-.01,.115,.053),section(.215,-.009,.114,.052)])

    # Laces pass over the curved tongue, between pairs of brass eyelets.
    for sign in (-1,1):
        points = []
        for h,toe,heel,w in throat:
            point = at(sign*w*.56,h,toe+.06*(heel-toe))
            points.append(point)
            axis = (turn @ V((side*sign*.42,.5 if h<.13 else .05,-1))).normalized()
            rod('brass', point-axis*.002,point+axis*.003,.0058,8)
        cable('felt', points, .003, 6)
        for i in range(1,len(throat)):
            a,b = throat[i-1:i+1]
            cross = []
            for t in (0,.25,.5,.75,1):
                h,toe,heel,w = [j+(k-j)*t for j,k in zip(a,b)]
                u = sign*(1-2*t)
                offset = .004+(.003 if sign==1 else 0)*sin(t*pi)
                cross.append(at(u*w*.56,h+(.004 if h<.13 else 0),
                                toe+.06*abs(u)*(heel-toe)-offset))
            cable('paper', cross, .0022, 6)
    # Raised seam across the toe cap.
    cable('felt', [at(a,b,c) for a,b,c in (
        (-.061,.039,-.081),(-.056,.066,-.084),(-.041,.076,-.09),
        (0,.081,-.095),(.041,.076,-.09),(.056,.066,-.084),(.061,.039,-.081))],
        .0018,6)
    cable('hide', [at(0,y,v) for y,v in ((.19,.124),(.236,.139),
        (.252,.132),(.25,.12),(.218,.115))], .006, 7)


def boots():
    # Shallow draining tray. Keep its front lip behind the seat's leading edge.
    box('rubber',(-.157,.008,-.358),(.349,.016,.328),.004)
    for i in range(11):
        box('cast',(-.157,.022,-.495+.0274*i),(.337,.018,.017),.002)
    for a in (-1,1):
        box('iron',(-.157+a*.17,.019,-.358),(.011,.026,.327),.002)
        box('iron',(-.157,.019,-.358+a*.158),(.33,.026,.011),.002)
    boot(-1,-.235,-.359,5)
    boot(1,-.083,-.364,-3)


seat()
shelf()
blanket()
key()
cap()
jacket()
boots()
finish('Settle')
