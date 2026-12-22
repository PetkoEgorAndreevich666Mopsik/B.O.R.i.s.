"""Enamel shell, chassis, optics and rolling gear."""
from zh_parts import *

SIDES = ((1,'L'),(-1,'R'))


def deck(y, w, d, z, r, h, mat, bevel=0):
    sweep([[(x,t,b) for x,b in rect(0,z,w,d,r,8)] for t in (y,y+h)],mat,bevel)


def dome():
    # Double-wall longitudinal sections. Vent slots go through both skins.
    part('Hood',(0,287,311))
    half = [1.2,18,34,52,57,61,63,66,76,90,105,120,135,150,165,180,195,
            208,220,230,239,246,251,255,257,257.95]
    xkeys = [-v for v in reversed(half)] + half
    arc = [0,4,9,14,18,23,27,32] + list(range(36,181,4))
    nx, ny = len(xkeys), len(arc)
    pts, quads, paints = [], [], []

    def q(face, mat):
        quads.append(face)
        paints.append(mat)

    def idx(i,j,s=0):
        return (i+s*nx)*ny+j

    for s in (0,1):
        for x in xkeys:
            k = (1-(abs(x)/258)**2.6)**(1/2.6)
            for a in arc:
                t = radians(a)
                pts.append((x*(1-.028*s),285+(156-8*s)*k*sin(t),
                            12+(291-8*s)*k*cos(t)))
    slots = {(i,j) for i,x in enumerate(xkeys[:-1]) if x>=-66 and x<66 for j in (2,4,6)}
    for i,x in enumerate(xkeys[:-1]):
        for j in range(ny-1):
            ring = [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]
            if (i,j) in slots:
                continue
            color = 'Yellow'
            if -57<=x<57 and 8<=j<ny-3:
                color = 'Bronze' if x==-1.2 else 'Cream'
            if 61 <= abs((x+xkeys[i+1])*.5) <= 63 and 8<=j<ny-3:
                color = 'Cream'
            for s in (0,1):
                q([idx(a,b,s) for a,b in ring], 'Honey' if s else color)
            for e,neighbour in enumerate(((i,j-1),(i+1,j),(i,j+1),(i-1,j))):
                a,b = neighbour
                slot = neighbour in slots
                if slot or a<0 or b<0 or a>=nx-1 or b>=ny-1:
                    left,right = ring[e],ring[(e+1)%4]
                    q([idx(*left),idx(*right),idx(*right,1),idx(*left,1)],
                      'Bronze' if slot else 'Yellow')
    mesh = bpy.data.meshes.new('Enamel')
    mesh.from_pydata([point(p) for p in pts],[],quads)
    colors = list(dict.fromkeys(paints))
    for c in colors:
        mesh.materials.append(materials[c])
    for f,c in zip(mesh.polygons,paints):
        f.material_index = colors.index(c)
        f.use_smooth = True
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    for e in bm.edges:
        e.smooth = e.calc_face_angle(0)<.65
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    parts['Hood'].append(mesh)

    # Recessed dark plenum behind the three open louvers.
    for a in (11.5,20.5,29.5):
        t=radians(a)
        u=Vector((0,cos(t),-sin(t)))
        v=Vector((0,sin(t),cos(t)))
        c=Vector((0,285+136*sin(t),12+274*cos(t)))
        sweep([[c+u*y+v*z+Vector((x,0,0)) for y,z in rect(0,0,21,5,1.5,2)]
               for x in (-73,73)],'Shadow')

    # Rounded eyebrow rolled over the face. Cross sections follow the helmet.
    rings=[]
    for i in range(53):
        a=(i-26)/26
        x=222*sin(a*pi*.48)
        k=(1-(abs(x)/258)**2.6)**(1/2.6)
        z=12-291*k
        h=312-30*abs(a)**3
        end=1-.76*abs(a)**16
        rings.append([(x,h+dy*end,z+dz*end) for dy,dz in
                      [(0,16),(10,11),(13,-4),(10,-19),(5,-28),(-2,-30),
                       (-7,-26),(-9,-17),(-7,2)]])
    sweep(rings,'Yellow')
    # The return under the visor casts a thin shadow over the two lenses.
    curve([(r[7][0],r[7][1]+.35,r[7][2]-.45) for r in rings[3:-3]],1.6,'Honey',8)

    # Carrying bow folds forward against the top and follows the opening hood.
    for s,side in SIDES:
        cyl((s*110,425,4),X,19,24,'Teal',3,32)
        # Reinforcement pads on the inner skin around each lifting boss.
        cyl((s*110,415,4),Y,26,10,'Honey',3,32)
        cyl((s*110,410,4),Y,11,5,'Bronze',1,24)
        cyl((s*110,408,4),Y,9,4,'Brass',1,20)
        box((s*110,405.9,4),(12,1.3,2.1),'Bronze',.35)
        cyl((s*125,425,4),X,13,9,'Brass',2,32)
        cyl((s*131,425,4),X,8,5,'Gold',1,24)
        box((s*133.5,425,4),(1,2,11),'Bronze',.35)
    part('Handle',(0,425,4),'Hood')
    pts=[(-96,425,4),(-96,453,4)]
    pts.extend([(-79-17*cos(a),453+17*sin(a),4) for a in [pi*j/14 for j in range(1,8)]])
    pts.extend([(-x,y,z) for x,y,z in reversed(pts[:])])
    # Folded rest height 470 mm over the floor.
    t=radians(44.15)
    curve([(x,425+(y-425)*cos(t),4-(y-425)*sin(t)) for x,y,z in pts],10,'Brass',20)
    for length,rad,mat in ((152,12,'Bronze'),(144,12.3,'Gold'),(133,12.7,'Brass')):
        cyl((0,425+45*cos(t),4-45*sin(t)),X,rad,length,mat,1,32)

    # Central pin mounted on the fixed rear rail, three knuckles on the lid.
    part('Hinge',(0,287,311))
    cyl((0,287,311),X,6,213,'Bronze',1)
    for s,side in SIDES:
        box((s*93,268,302),(32,49,26),'Brass',6)
        cyl((s*93,287,311),X,13,33,'Brass',2,32)
        cyl((s*93,265,316),Z,8,6,'Gold',1)
        box((s*93,265,319),(2,10,1),'Bronze',.3)
    part('Knuckle',(0,287,311),'Hood')
    for x,l in ((0,72),(56,37),(-56,37)):
        cyl((x,287,311),X,12,l,'Brass',2,32)
    box((0,293,302),(142,12,16),'Brass',3)

    for s,side in SIDES:
        # Over-centre clips, one per cheek.
        part('Catch'+side,(s*244,258,-106))
        box((s*243,260,-106),(23,34,44),'Bronze',5)
        cyl((s*255,258,-106),Z,8,46,'Gold',1,20)
        part('Latch'+side,(s*255,258,-106))
        box((s*257,276,-106),(10,43,31),'Brass',3)
        box((s*251,299,-106),(21,8,33),'Gold',2)
        for j in range(3):
            box((s*262,267+5*j,-106),(2,2.5,26),'Bronze',.7)


def chassis():
    part('Hull',(0,0,0),None)
    deck(131.8,493,230,-152,57,35,'Pine',5)
    box((0,220,261),(320,102,43),'Pine',12)
    box((0,224,-204),(403,113,123),'Teal',19)
    for s in (-1,1):
        box((s*173,222,-97),(61,105,162),'Pine',8)
    # Boxed suction channel, from the mouth above the bin to the filter.
    # The middle is a continuous void; walls on the far side conceal the wheel hubs.
    for s,side in SIDES:
        box((s*158,219,90),(36,105,329),'Pine',4)
        cyl((s*181,140,114),X,42,25,'Iron',2)
    # Shoulder panels with a rubber rub strip and brass screws.
    for w,d,z,y,h,c in ((505,244,-150,133,37,'Rubber'),(491,226,-151,168,6,'Bronze')):
        deck(y,w,d,z,58,h,c,6 if h>10 else 1.5)
    for x in (-174,174):
        cyl((x,151,-272),Z,10,6,'Brass',1)
        rod((x-4,155,-275),(x+4,147,-275),1.25,'Shadow',0,8)
    # Upper ledge has a genuine aperture. Rear air passes the fan through the plenum.
    outer = [(253*sp(cos(a),.77),12+286*sp(sin(a),.77)) for a in
             [2*pi*i/40 for i in range(40)]]
    hole = rect(0,-42.5,284,185,15,9)
    sweep([[(x,y,z) for x,z in r] for y,r in
           [(281.2,outer),(284,outer),(284,hole),(281.2,hole)]],'Dark',.65,True)
    sweep([[(x,y,z) for x,z in r] for y,r in
           [(266,rect(0,11,353,504,64,9)),(281.6,rect(0,11,353,504,64,9)),
            (281.6,hole),(266,hole)]],'Pine',2,True)
    # Keep dust away from the dry side bays. The top of the duct matches the
    # filter aperture and the bottom follows the drawer's upper lip.
    duct = [(166,165,262,124,13),(185,149,266,157,14),
            (233,36,272,215,15),(261,-42.5,284,185,15),
            (267,-42.5,284,185,15)]
    def throat(row,pad):
        y,z,w,d,r=row
        return [(x,y,v) for x,v in rect(0,z,w+2*pad,d+2*pad,r+pad,6)]
    sweep([throat(row,0) for row in duct]+
          [throat(row,5) for row in reversed(duct)],'Iron',closed=True)
    # Rubber gasket with a thin polished edge around the service bay.
    def rim(y,w,d):
        return [(w*sp(cos(a),.77),y,12+d*sp(sin(a),.77)) for a in angles(80)]
    sweep([rim(y,w,d) for y,w,d in [(283.4,248,281),(285.5,248,281),
           (286,245,278),(286,234,267),(283.4,234,267)]],'Rubber',closed=True)
    sweep([rim(y,w,d) for y,w,d in [(283.6,233,266),(285,233,266),
           (285,230,263),(283.6,230,263)]],'Brass',closed=True)
    for s,side in SIDES:
        # Recessed cheek service panels and ventilated motor housings.
        for y,w,d,r,mat in ((285.2,52,127,19,'Rubber'),(286.2,48,123,18,'Teal')):
            sweep([[(x,t,z) for x,z in rect(195*s,-27,w,d,r,4)]
                   for t in (y-1.5,y)],mat,.4)
        for i in range(6):
            z=-57+12*i
            box((195*s,286.37,z),(29,1.4,5),'Dark',.52)
        for z in (-77,22):
            cyl((s*195,286.4,z),Y,4.4,2,'Brass',.5,12)
            box((s*195,287.5,z),(5,1,1.3),'Bronze')
        for x,z in ((99,-193),(133,149),(0,-229)):
            if not x and s<0:
                continue
            cyl((s*x,284.2,z),Y,6.3,3,'Brass',.8,16)
            box((s*x,285.6,z),(8,1.2,1.6),'Bronze',.3)
    # Helmet seat tapers in front of the wheel crowns.
    for s in (-1,1):
        box((s*210,225,-140),(58,110,171),'Yellow',20)
        box((s*215,230,-128),(56,94,132),'Honey',15)
        box((s*225,231,-126),(43,89,126),'Yellow',14)
        cyl((s*241,264,-134),Z,8,83,'Brass',2)
        for z in (-180,-78):
            cyl((s*244,201,z),X,4,6,'Brass',.7,16)
        # Three stamped air slots on the motor access panel.
        for j in range(3):
            sweep([[(s*h, y, z) for z,y in rect(-147, 245-j*13, 44-4*j, 6, 2.7, 4)]
                   for h in (245.8,247.4)],'Bronze',.55)
            sweep([[(s*h, y, z) for z,y in rect(-147, 245.7-j*13, 40-4*j, 3.6, 1.5, 3)]
                   for h in (247,247.78)],'Dark')
        for j in range(3):
            # Copper cheek vents set into the small gap beside the optics.
            rod((s*(168+6*j),186,-265.2),(s*(171+6*j),197,-265.2),1.45,'Brass',0,8)
    sweep([[(x,y,z) for x,z in rect(0,base,w,d,r,8)] for y,base,w,d,r in
           [(171,279,335,84,33),(178,278,355,99,38),(196,278,364,102,42),
            (240,273,366,96,43),(268,265,357,85,39),(277,264,335,78,38)]],'Yellow')
    box((0,171,309),(314,12,42),'Dark',4)
    for s,side in SIDES:
        p=(s*84,208,-250)
        part('Optic'+side,p)
        lathe(p,Z,[(-21,68),(-20,74),(-15,76),(7,76),(17,69),(17,49),(-16,49)],'Dark',True,56)
        lathe(p,Z,[(-30,55),(-31,58),(-31,68),(-28,72),(-21,73),(-16,72),(-13,66),(-13,54)],'Brass',True,64)
        lathe(p,Z,[(-30,53),(-32,54),(-31,56),(-26,57),(-25,52)],'Bronze',True,48)
        lathe(p,Z,[(-23,54),(-28,53),(-34,47),(-39,32),(-41,17),(-41.8,5)],'Glass',n=56)
        # Small catchlights stay on the convex glass when the pupil blinks.
        for dx,dy,r,z in ((-25,24,3.65,-288.2),(-32,16,1.8,-287.9)):
            lathe((s*84+dx,208+dy,z),Z,[(-1.6,r*.45),(-1,r*.88),
                  (0,r),(1.52,r*.65)],'Paper',n=14)
        for i,a in enumerate(angles(4)):
            x,y=s*84+63*cos(a),208+63*sin(a)
            cyl((x,y,-281),Z,5,5,'Bronze',.8,16)
            cyl((x,y,-283),Z,3.9,3,'Gold',.5,16)
            rod((x-2,y-2,-284.5),(x+2,y+2,-284.5),.72,'Bronze',0,8)
        part('Eye'+side,(s*84,208,-291),'Optic'+side)
        oval((s*84,208,-289.8),(18.5,27,5.8),'Eye',.95,32,12)


def wheels():
    for s,side in SIDES:
        axis=(s,0,0)
        c=(s*220,140,114)
        part('Wheel'+side,c)
        lathe(c,axis,[(-35,94),(-35,123),(-33,132),(-28,137),(-22,138),
                      (22,138),(28,137),(33,132),(35,123),(35,94)],'Rubber',True,64)
        for i,a in enumerate(angles(36)):
            # Wide chamfered tread blocks, with alternating shoulder grooves.
            a += .061  # Place a tread vertex at the ground contact.
            def band(t,r,phase):
                return [(s*(220+t),140+r*cos(a+phase+d),114+r*sin(a+phase+d)) for d in (-.074,.074)]
            sweep([band(t,134,k)+band(t,r,k)[::-1] for t,k,r in
                   [(-28,-.013,137),(0,.013,140),(28,-.013,137)]],'Rubber')
        for ofs,r,length,mat in ((0,102,73,'Iron'),(34,90,12,'Dark'),
                                 (40,85,13,'Teal'),(46,32,5,'Pine'),(50,28,8,'Brass')):
            cyl((s*(220+ofs),140,114),X,r,length,mat,2,48)
        lathe(c,axis,[(45,75),(47,76),(48,78),(47,80),(45,81)],'Brass',True,52)
        lathe(c,axis,[(45,35),(48,37),(48,40),(45,42)],'Dark',True,44)
        rod((s*274,131,98),(s*274,149,130),2.6,'Bronze',.4,12)
        for a in angles(3):
            y,z=140+64*cos(a),114+64*sin(a)
            cyl((s*268,y,z),X,6.6,6,'Brass',1,16)
            cyl((s*271,y,z),X,2.3,.6,'Bronze',0,6)
        part('Fender'+side,(s*240,140,114))
        def arch(t):
            # A rolled double wall and a broad teal crown over the black tire.
            return [(s*x,140+r*sin(t),114+r*cos(t)) for x,r in
                    [(176,141),(253,141),(276,141),(300,143),(308,146),(310,151),
                     (307,159),(296,165),(280,167),(270,163),(262,153),(259,144),
                     (251,143.8),(196,143.8),(175,143.8),(173,142)]]
        sweep([arch(radians(-3+186*i/36)) for i in range(37)],'Teal')
        sweep([[(s*x,140+r*sin(t),114+r*cos(t)) for x,r in
                [(275,164),(275,168),(279,168),(279,164)]]
               for t in [radians(-2+184*i/44) for i in range(45)]],'Cream')
        for z in (-37,265):
            box((s*284,132,z),(43,7,14),'Brass',2)


def build():
    chassis()
    dome()
    wheels()
