"""Boris' belongings, C-07 wall 48 and 49. Run workstations.py -- --nook.

The Y-up joinery kit supplies sealed parts, in metres. Local +X goes to
reception and -Z faces the player. The shelf and the trunk never move.
PaperBoat and PaddleWheel alone are authored at their moving pivots.
"""
import json
import math

oak, brass, bronze, iron, oxblood, navy, cream, green, dark, wool, gold, ivory, jade = range(13)
light_card, sunset_card, sign, oak_up = 13, 14, 15, 16
fringe = 17
prints = {
    light_card: (.922,1.292,.332,.227,4),
    sunset_card: (1.114,1.112,.333,.227,-6),
    sign: (-2.59,1.82,.664,.306,0),
}


def atlas_uv(material, point, axis, center, span):
    x, y, z = point
    if material in prints and axis!=1:
        material = cream
    if material==wool and axis!=2:
        material = fringe
    if material in prints:
        a,b,w,h,angle = prints[material]
        q = rot(-angle,'Z') @ V((x-a,y-b,0))
        u,v = q.x/w+.5, q.y/h+.5
        margin = .005
    elif material == wool:
        u,v = x/2.54+.5,(z+.521)/.845+.5
        margin = .012
    else:
        u,v = ((z,y), (x,y), (x,z))[axis]
        p,q = ((center.z,center.y),(center.x,center.y),(center.x,center.z))[axis]
        # The upright boards are cut along the grain. The smaller fittings
        # sample different patches of the same weathered stock.
        if material == oak_up:
            u,v,p,q = v,u,q,p
        if material in (oak,oak_up):
            u,v = .5+(u-p)/max(1.57,span),.5+(v-q)/max(1.02,span)
        else:
            u,v = .5+(u-p)/max(.36,span),.5+(v-q)/max(.36,span)
        margin = .052
    index = {oak_up:oak,fringe:wool}.get(material,material)
    def pad(t):
        return margin + (1-2*margin)*min(1,max(0,t))
    return (index%4 + pad(u))*.25,(3-index//4 + pad(v))*.25


def pigment(name,colour):
    mat=bpy.data.materials.new(name)
    if not mat.node_tree:
        mat.use_nodes=True
    shader=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    shader.inputs['Base Color'].default_value=(*colour,1)
    return mat,shader


def atlas_material():
    mat,shader = pigment('Nook',(.36,.21,.135))
    node = mat.node_tree.nodes.new
    link = mat.node_tree.links.new
    def texture(suffix):
        img = node('ShaderNodeTexImage')
        img.image = bpy.data.images.load(str(out/('Nook'+suffix+'.png')),check_existing=True)
        if suffix!='Color':
            img.image.colorspace_settings.name='Non-Color'
        return img
    link(texture('Color').outputs[0],shader.inputs['Base Color'])
    packed = texture('Mask')
    packed.image.alpha_mode='CHANNEL_PACKED'
    metal = node('ShaderNodeSeparateColor')
    link(packed.outputs[0],metal.inputs[0])
    link(metal.outputs[0],shader.inputs['Metallic'])
    rough = node('ShaderNodeMath')
    rough.operation='SUBTRACT'
    rough.inputs[0].default_value=1.0
    link(packed.outputs[1],rough.inputs[1])
    link(rough.outputs[0],shader.inputs['Roughness'])
    normal=node('ShaderNodeNormalMap')
    normal.inputs['Strength'].default_value=.72
    link(texture('Normal').outputs[0],normal.inputs['Color'])
    link(normal.outputs[0],shader.inputs['Normal'])
    return mat


atlas = atlas_material()


def finish_nook(label):
    # Combine every finish into one submesh per independent assembly.
    group = bmesh.new()
    for tile,bm in P.items():
        bm.normal_update()
        for e in bm.edges:
            assert e.is_manifold and e.is_contiguous, (label,tile,'open')
            e.smooth = e.calc_face_angle() < .64
        bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
        bm.normal_update()
        uv = bm.loops.layers.uv.new('Atlas')
        coords = [V((-v.co.x,v.co.z,-v.co.y)) for v in bm.verts]
        lo,hi = [V([fn(p[i] for p in coords) for i in range(3)]) for fn in (min,max)]
        center = .5*(lo+hi)
        span = max(hi-lo)
        for face in bm.faces:
            assert face.calc_area() > 1e-10, (label,tile,'degenerate')
            face.smooth = True
            axis = max(range(3),key=lambda i:abs(face.normal[i]))
            for loop in face.loops:
                p = loop.vert.co
                loop[uv].uv = atlas_uv(tile,(-p.x,p.z,-p.y),axis,center,span)
        part = bpy.data.meshes.new('Surface')
        bm.to_mesh(part)
        bm.free()
        group.from_mesh(part)
        bpy.data.meshes.remove(part)
    data = bpy.data.meshes.new(label)
    group.to_mesh(data)
    group.free()
    data.update()
    assert data.uv_layers and not data.validate(verbose=True), label
    data.materials.append(atlas)
    ob = bpy.data.objects.new(label,data)
    scene.collection.objects.link(ob)
    assemblies[label] = ob
    P.clear()
    print(label,len(data.polygons),'triangles')


def stud(x,y,z,r=.005,finish=brass):
    spin(finish,(x,y,z),-Z,[(-r*.13,r),(r*.24,r),(.51*r,.76*r),(.64*r,.33*r)],10)


def abrasion(x,y,z,dx,dy,finish,count):
    # Isolated cuts through the finish, interrupted by untouched edges.
    for i in range(count):
        t = (i+rng.uniform(.32,.68))/count
        length = rng.uniform(.002,min(.011,.52*max(abs(dx),abs(dy))/count))
        w = rng.uniform(.0005,.0015)
        a = X if abs(dx)>abs(dy) else Y
        b = Y if abs(dx)>abs(dy) else X
        center = V((x+dx*t,y+dy*t,z))+rng.uniform(-.002,.002)*b
        mesh(finish,[[center+f*length*a+w*g*b+Z*d for f,g in
                      ((-.6,0),(-.11,1),(.5,.4),(.08,-.36))]
                     for d in (-rng.uniform(.00055,.00085),.001)])


def wall():
    x,y,w,h,_ = prints[sign]
    box(iron,(x,y,.003),(w+.008,h+.008,.014),.006,seg=2)
    box(sign,(x,y,-.008),(w,h,.009),.004,seg=2)
    for i in (-1,1):
        for j in (-1,1):
            a,b = x+i*.296,y+j*.115
            stud(a,b,-.012,.009,iron)
            box(dark,(a,b,-.0176),(.013,.0015,.0007),rotation=rot(i*j*29,'Z'))
    finish_nook('Plate')


def rug():
    box(wool,(0,.014,-.521),(2.54,.014,.845),.006,seg=2)
    for s in (-1,1):
        for i in range(52):
            z = -.932+i*.016
            end = 1.286+rng.uniform(0,.022)
            cable(fringe,[(1.262*s,.014,z),(1.276*s,.012,z+.003),
                        (end*s,.0108,z+rng.uniform(-.007,.007))],.0037,5)
    for z in (-.942,-.1):
        rod(fringe,(-1.266,.016,z),(1.266,.016,z),.004,8)


def book(x,y,z,w,d,h,tilt):
    # Cloth spine, slightly proud of the page ends, with gilt rules.
    turn = rot(tilt)
    def part(mat,local,dims,r):
        box(mat,V((x,y,z))+turn@V(local),dims,r,turn,2)
    part(ivory,(0,h*.5,0),(w-.013,h-.012,d-.011),.002)
    for t in (.003,h-.003):
        part(navy,(0,t,0),(w,.006,d),.002)
    part(navy,(0,h*.5,-d*.5+.005),(w-.002,h-.002,.026),.011)
    for t in (-.442,-.32,.32,.442):
        part(brass,(w*t,h*.5,-d*.5-.0085),(.0038,h-.017,.002),.0008)
    for t in (.025,h-.025):
        part(bronze,(0,t,-d*.5-.0086),(.132,.0018,.0017),.0005)
    for t,wid in ((.005,.071),(-.004,.049)):
        part(brass,(0,h*.5+t,-d*.5-.0086),(wid,.0025,.0017),.0005)


def crate():
    for x in (.468,1.212):
        box(oak_up,(x,.281,-.334),(.054,.414,.46),.006,seg=2)
    for j in range(5):
        box(oak_up,(.568+j*.136,.281,-.122),(.134,.414,.028),.002)
    for y in (.048,.515):
        box(oak,(.84,y,-.334),(.803,.054,.461),.006,seg=2)
        abrasion(.506,y+.019,-.5645,.658,0,brass,10)
    for x in (.459,1.221):
        abrasion(x,.117,-.564,0,.32,brass,7)
    # Bent brass corner pieces carry three rivets each.
    for s in (-1,1):
        for t in (-1,1):
            x,y = .84+.402*s,.2815+.2605*t
            contour = [(0,0),(.08,0),(.08,.035),(.045,.04),(.038,.082),(0,.082)]
            mesh(bronze,[[V((x-s*a,y-t*b,z)) for a,b in contour]
                         for z in (-.562,-.573)],.002)
            box(bronze,(x+s*.001,y-t*.04,-.53),(.005,.08,.078),.0015)
            for a,b in ((.018,.018),(.061,.017),(.017,.063)):
                stud(x-s*a,y-t*b,-.573,.0065,gold)
    book(.78,.075,-.383,.398,.269,.09,3)
    book(.774,.165,-.373,.364,.25,.081,-4)
    for tile,z in ((light_card,.0086),(sunset_card,.0056)):
        x,y,w,h,a = prints[tile]
        box(tile,(x,y,z),(w,h,.0028),.0011,rot(a,'Z'))
        if tile==sunset_card:
            # Adhesive foam lifts the lower card over the corner of the first.
            box(ivory,(x,y,.0085),(.132,.078,.003),.0006,rot(a,'Z'))
        box(ivory,(x,y+h*.49,z-.0019),(.112,.042,.0012),.00035,rot(a-3,'Z'))


def lantern():
    x,z = 1.10,-.354
    p = V((x,.542,z))
    spin(bronze,p,Y,[(0,.079),(.010,.08),(.019,.076),(.025,.059),(.046,.055),
                     (.049,.075),(.057,.078),(.066,.069)],32)
    spin(bronze,p,Y,[(.207,.069),(.213,.078),(.224,.078),(.239,.061),(.244,.038),
                     (.263,.036),(.268,.041),(.276,.037),(.278,.025)],32)
    for h,r in ((.014,.078),(.054,.078),(.103,.077),(.153,.077),(.216,.078),(.266,.039)):
        hoop(brass,p+h*Y,X,Z,r,.0028,24)
    for i in range(8):
        a = radial(i*tau/8+.22)
        cable(bronze,[p+Y*h+a*r for h,r in ((.052,.07),(.076,.077),(.196,.077),(.218,.07))],.0032)
    cable(bronze,[p+V((-.058,.228,0))]+
          [p+V((-.058*cos(i*pi/14),.302+.054*sin(i*pi/14),0)) for i in range(15)]+
          [p+V((.058,.228,0))],.0046)
    stud(x,.575,z-.055,.008)
    finish_nook('First')
    spin(cream,p,Y,[(.061,.064),(.074,.069),(.188,.069),(.208,.062),(.214,.05)],32)
    finish_nook('LanternGlass')


def boat():
    # Closed paper-thickness folds. The same little boat changes shelf.
    for s in (-1,1):
        rim = [(-.129,.088,0),(-.074,0,.026),(.074,0,.026),
               (.129,.088,0),(0,.031,.042)]
        for a,b,c in ((0,1,4),(1,2,4),(2,3,4)):
            mesh(ivory,[[V((x,y,s*(z+d))) for x,y,z in (rim[a],rim[b],rim[c])]
                        for d in (0,.0015)])
        mesh(cream,[[V((-.067,.002,s*(d+.021))),V((.067,.002,s*(d+.021))),
                     V((0,.108,s*d))] for d in (0,.0016)])
    box(ivory,(0,.001,0),(.147,.002,.052))
    finish_nook('PaperBoat')


def trunk():
    p = -.02
    def contour(y,r):
        return [V((p+s*.381+r*cos(a),y,-.355+t*.208+r*sin(a)))
                for i,(s,t) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                for a in ((i+j/7)*pi/2 for j in range(8))]
    mesh(oxblood,[contour(y,r) for y,r in
                  ((.021,.027),(.024,.038),(.03,.045),(.041,.049),(.062,.05),
                   (.293,.05),(.31,.049),(.319,.043))])
    mesh(bronze,[contour(y,r) for y,r in
                 ((.313,.05),(.315,.052),(.333,.052),(.335,.05))])
    mesh(oxblood,[contour(y,r) for y,r in
                  ((.334,.044),(.341,.05),(.399,.05),(.421,.046),(.433,.037),(.439,.013))])
    for y in (.06,.302,.351,.401):
        cable(bronze,contour(y,.049),.002,6,True)
    for y in (.069,.296,.395):
        abrasion(p-.371,y,-.613,.742,0,brass,10)
    for i in range(32):
        x = p-.356+.023*i
        box(bronze,(x,.053,-.613),(.011,.0019,.001),.0004)
    for s in (-1,1):
        x = p+.249*s
        for y in (.278,.346):
            box(brass,(x,y,-.62),(.084,.049,.014),.006,seg=2)
            for a in (-.031,.031):
                stud(x+a,y,-.627,.004,gold)
        box(bronze,(x,.302,-.632),(.042,.103,.015),.007,seg=2)
        rod(gold,(x-.024,.342,-.64),(x+.024,.342,-.64),.008)
        box(brass,(x,.289,-.642),(.036,.056,.012),.005)
        stud(x,.294,-.649,.006,dark)
        box(dark,(x,.286,-.649),(.004,.011,.002))
        abrasion(p+.376*s,.076,-.613,0,.208,brass,12)
        for t in (-1,1):
            # Deep-drawn brass corner cups are coaxial with the leather case.
            x1 = p+.381*s
            z = -.355+.208*t
            for y,dir_y in ((.022,1),(.438,-1)):
                def arc(h,r):
                    return [V((x1+s*a,y+dir_y*h,z+t*b))
                            for a,b in [(-.039,-.042),(r,-.042)] +
                            [(r*cos(i*pi/16),r*sin(i*pi/16)) for i in range(9)] +
                            [(-.039,r)]]
                mesh(brass,[arc(h,r) for h,r in ((0,.034),(.005,.044),(.017,.052),
                                                 (.028,.055),(.066,.055),(.07,.052))])
                if t<0:
                    stud(x1-s*.015,y+.05*dir_y,z-.055,.0055,gold)
        for i in range(6):
            stud(p+s*(.08+i*.06),.325,-.615,.0035,brass)
        # Handle, hinged on both sides of the case.
        for z in (-.414,-.296):
            rod(brass,(p+s*.429,.241,z),(p+s*.441,.241,z),.018)
        cable(bronze,[(p+s*x1,y,z) for x1,y,z in
                      ((.441,.241,-.414),(.442,.198,-.408),(.443,.188,-.395),
                       (.443,.188,-.315),(.442,.198,-.302),(.441,.241,-.296))],.008)
    box(brass,(p,.272,-.615),(.086,.021,.004),.001)
    box(bronze,(p,.272,-.618),(.06,.009,.003),.001)


def shelf():
    for x in (-.406,.406):
        box(bronze,(x,.628,-.0065),(.036,.162,.033),.004)
        beam(brass,(x,.576,-.02),(x,.698,-.155),.014,.019)
        stud(x,.564,-.021,.005,gold)
    for x in (-.681,.681):
        box(oak_up,(x,1.078,-.101),(.031,.73,.216),.003,seg=2)
    for y in (.698,1.458):
        box(oak,(0,y,-.101),(1.398,.03,.216),.004,seg=2)
    for x,y1,y2 in [(-.536,1.184,1.443),(-.287,.713,1.443),(-.421,.713,1.168),
                    (.22,.713,1.033),(.271,.713,1.199),(.334,1.146,1.443),
                    (.534,.713,1.443),(.428,1.278,1.443),(.426,.713,.947),
                    (.006,.713,.816),(-.115,1.049,1.195),(-.168,1.207,1.443)]:
        box(oak_up,(x,(y1+y2)*.5,-.096),(.016,y2-y1,.184),.002)
    for l,r,h in [(-.666,-.287,1.176),(-.287,.34,1.199),(-.666,.274,1.041),
                  (-.287,.224,.824),(-.666,-.42,.877),(-.421,-.287,.906),
                  (.269,.667,.949),(.271,.537,1.146),(.333,.667,1.278),
                  (.535,.667,.821),(-.667,-.536,1.317),(-.287,-.17,1.32)]:
        box(oak,((l+r)*.5,h,-.098),(r-l,.016,.19),.002)
    # The open back lets the workshop paint show through.
    for y in (.698,1.458):
        for x in (-.68,.68):
            stud(x,y,-.209,.004,bronze)
        abrasion(-.631,y+.009,-.209,1.262,0,brass,17)


def lighthouse():
    p = V((-.409,1.184,-.105))
    spin(bronze,p,Y,[(0,.067),(.012,.067),(.017,.051)],20)
    for i in range(5):
        r = .038-.004*i
        rod(cream if i%2 else oxblood,p+Y*(.017+.028*i),p+Y*(.045+.028*i),r,18,r-.004)
    spin(iron,p,Y,[(.156,.031),(.163,.031),(.165,.023)],16)
    rod(gold,p+.164*Y,p+.19*Y,.018,12)
    for i in range(4):
        a = p+radial(i*pi/2+.45)*.019
        rod(iron,a+.163*Y,a+.188*Y,.002,6)
    spin(oxblood,p,Y,[(.188,.029),(.193,.029),(.205,.007),(.216,.004)],16)
    for h in (.057,.114):
        stud(p.x,p.y+h,p.z-.038+h*.13,.004,dark)


def shell():
    # Vary neighbouring flutes, like the ribs of a scallop.
    def arc(r):
        return [V((-.203+r*sin(a),1.049 if r==.004 else 1.05+r*cos(a),-.116+side*.017*(1-(a/1.2)**2)+
                   cos(j*pi)*.002)) for side in (1,-1)
                for j in (range(25) if side==1 else range(24,-1,-1))
                for a in ((j-12)*.092,)]
    mesh(cream,[arc(r) for r in (.004,.053,.074,.078)])


def driftwood():
    # Forked, salt-bleached root, split at one end and worn round at the other.
    points = [(-.094,1.272,.004),(-.087,1.268,.013),(-.043,1.254,.031),
              (-.014,1.241,.04),(.021,1.258,.034),(.114,1.235,.029),
              (.188,1.221,.019),(.222,1.234,.014),(.237,1.237,.004)]
    mesh(oak,[[V((x,max(1.207,y+r*cos(a)*rng.uniform(.88,1.08)),-.108+r*sin(a)))
               for a in (j*tau/12 for j in range(12))] for x,y,r in points])
    cable(oak,[(-.022,1.272,-.114),(-.045,1.297,-.117),(-.063,1.298,-.121),
               (-.081,1.281,-.114)],.011)
    cable(oak,[(.126,1.241,-.1),(.147,1.266,-.108),(.181,1.272,-.118),
               (.2,1.289,-.128)],.009)
    for i in range(3):
        cable(bronze,[(x,y+r*(i-1)*.38,-.108-r*(.90 if i!=1 else .99))
                      for x,y,r in points[1:-1]],.0013,5)


def gull():
    p = V((-.123,.832,-.107))
    def shape(offset,dims,material=cream,tilt=0):
        w,h,d = dims
        mesh(material,[[p+V(offset)+rot(tilt,'Z')@V((w*sin(a),h*cos(a)*cos(t),d*cos(a)*sin(t)))
                        for t in (j*tau/16 for j in range(16))]
                       for a in (-1.5,-1.12,-.72,-.36,0,.36,.72,1.12,1.5)])
    shape((0,.059,0),(.075,.045,.043))
    shape((-.049,.101,0),(.038,.039,.035))
    for s in (-1,1):
        shape((.027,.062,s*.03),(.06,.025,.018),ivory,13)
        shape((-.059,.107,s*.033),(.004,.005,.004),dark)
        rod(gold,p+V((s*.021,0,0)),p+V((s*.021,.024,0)),.008)
    rod(gold,p+V((-.082,.097,0)),p+V((-.115,.094,0)),.011,9,.003)
    rod(cream,p+V((.042,.064,0)),p+V((.101,.101,0)),.026,12,.006)
    finish_nook('Collection')


def mementos():
    # Suspend the compass by its ring on a shouldered peg.
    x,y,z = -.548,.944,-.165
    spin(bronze,(x,1.020,.01),-Z,[(0,.01),(.006,.01),(.011,.0035),
                                  (.174,.0035),(.175,.005),(.18,.005)],12)
    spin(brass,(x,y,z),-Z,[(-.031,.042),(-.019,.054),(-.004,.053),(0,.049)],24)
    hoop(gold,(x,y,z),X,Y,.047,.003,24)
    hoop(brass,(x,y+.067,z+.01),X,Y,.015,.0028,16)
    rod(ivory,(x,y,z),(x,y,z-.002),.044,24)
    for i in range(12):
        angle = i*tau/12
        box(dark,(x+.037*sin(angle),y+.037*cos(angle),z-.0025),(.002,.007,.001),
            rotation=rot(i*-30,'Z'))
    for s in (-1,1):
        rod(oxblood if s==1 else iron,(x,y,z-.004),(x+s*.014,y+s*.03,z-.004),.005,7,.001)
    stud(x,y,z-.005,.004,gold)
    for x,h,mat in ((-.536,.133,oxblood),(-.485,.117,green)):
        box(mat,(x,.713+h*.5,-.113),(.046,h,.112),.004,seg=2)
        for b in (.018,h-.013,h-.02):
            box(brass,(x,.713+b,-.169),(.044,.002,.001))
    # Hand-knotted glass fishing float, with a separate handle.
    p = V((.41,1.024,-.111))
    spin(jade,p,Y,[(-.058,.018),(-.048,.032),(-.031,.047),(-.013,.053),(.009,.053),
                   (.028,.047),(.046,.034),(.054,.018),(.063,.017)],16)
    rod(brass,p+Y*.058,p+Y*.068,.02)
    hoop(bronze,p+.084*Y,X,Y,.016,.0025,14)
    for s in (-1,1):
        for i in range(5):
            curve = [p + radial(i*tau/5+s*t)*(.057*cos(t))+Y*(.06*sin(t))
                     for t in (j*.18 for j in range(-7,8))]
            cable(brass,curve,.0019 if s==1 else .0024,5)
    hoop(bronze,p-.06*Y,X,Z,.024,.007,16)


def seat():
    # Squashed rolled cushion. A shallow crown, an inset welt, two seams
    # and six dimples distinguish it from the rigid case underneath.
    center = V((-.02,.439,-.355))
    def perimeter(inset,height):
        return [center+V((s*.363+r*cos(t),height,q*.19+r*sin(t))) for i,(s,q) in
                enumerate(((1,1),(-1,1),(-1,-1),(1,-1)))
                for t in ((i+j/7)*pi/2 for j in range(8)) for r in (.068-inset,)]
    mesh(green,[perimeter(i,h) for i,h in ((.036,0),(.012,.007),(.002,.018),(0,.04),
                                            (.007,.058),(.022,.073),(.054,.08))])
    for h in (.019,.038):
        cable(bronze if h<.02 else green,perimeter(.001,h),.0032,6,True)
    def crown_row(v):
        row=[]
        for j in range(41):
            u = j/20-1
            x,z = u*.377,v*.204
            depression = sum(.014*math.exp(-((x-a)**2+(z-b)**2)/.0017)
                             for a in (-.214,0,.214) for b in (-.098,.098))
            y = (.023-depression)*(1-u**4)*(1-v**4)
            row.append(center+V((x,.077+y,z)))
        return row+[center+V((.377,.069,z)),center+V((-.377,.069,z))]
    # Keep a single top skin to avoid a second surface clipping through the tufts.
    mesh(green,[crown_row(k/12) for k in range(-12,13)])
    for x in (-.214,0,.214):
        for z in (-.098,.098):
            spin(green,center+V((x,.085,z)),Y,[(0,.009),(.003,.009),(.006,.005)],12)


def steamer():
    p = V((.72,.542,-.32))
    box(oak,p+Y*.012,(.402,.024,.156),.006,seg=2)
    for s in (-1,1):
        x = .72+s*.119
        box(brass,(x,.589,-.32),(.024,.046,.138),.005)
        stud(x,.581,-.389,.0055,gold)
    def waterline(h,w,d):
        return [p+V((w*x,h,d*z)) for x,z in [(-.97,-.63),(-.83,-.96),(-.46,-1),
                (.36,-1),(.73,-.85),(.94,-.52),(1.03,0),(.94,.52),(.73,.85),(.36,1),
                (-.46,1),(-.83,.96),(-.97,.63),(-1,0)]]
    mesh(oxblood,[waterline(h,w,d) for h,w,d in
                   ((.07,.16,.04),(.084,.195,.061),(.116,.217,.075),(.153,.238,.081))])
    mesh(iron,[waterline(.149,.239,.082),waterline(.172,.24,.084)])
    mesh(gold,[waterline(.17,.242,.085),waterline(.179,.242,.085)])
    for h in (.12,.14):
        cable(bronze,waterline(h,.22+(h-.12)*.57,.076+(h-.12)*.16),.0019,6,True)
    for sign_z in (-1,1):
        for x in (.085,.151,.21):
            rod(brass,p+V((x,.178,sign_z*.056)),p+V((x,.222,sign_z*.056)),.0033,8)
        rod(brass,p+V((.082,.221,sign_z*.056)),p+V((.215,.221,sign_z*.056)),.003,7)
    box(cream,p+V((-.033,.228,0)),(.213,.099,.139),.012,seg=3)
    box(brass,p+V((-.033,.281,0)),(.228,.017,.16),.005,seg=2)
    for x in (-.055,.025):
        q = p+V((x,.232,-.0695))
        rod(gold,q,q-.007*Z,.02,16)
        hoop(bronze,q-.005*Z,X,Y,.021,.004,18)
    for z in (-.03,.03):
        rod(bronze,p+V((.073,.234,z)),p+V((.077,.234,z)),.014)
    # Banded funnel, whistle and small safety valve.
    base = p+.018*X
    for i in range(5):
        rod(oxblood if i%2==0 else cream,base+Y*(.289+.023*i),base+Y*(.312+.023*i),.025,18)
    spin(bronze,base,Y,[(.4,.025),(.403,.03),(.418,.03),(.418,.021),(.405,.021)],18,True)
    rod(dark,base+Y*.404,base+Y*.406,.023,18)
    spin(gold,p-.094*X,Y,[(.289,.013),(.296,.013),(.299,.008),(.327,.008),(.331,.013),
                           (.337,.012),(.342,.007)],14)
    rod(bronze,p+V((-.164,.125,-.064)),p+V((-.164,.125,-.126)),.011)


def paddle():
    for z in (-.013,.013):
        hoop(brass,(0,0,z),X,Y,.077,.005,32)
    for i in range(10):
        a = i*tau/10
        v = X*cos(a)+Y*sin(a)
        rod(gold,.009*v,.084*v,.0033,7)
        box(oxblood,.083*v,(.023,.011,.039),.002,rot(36*i,'Z'))
        stud(.076*v.x,.076*v.y,-.016,.003,gold)
    spin(bronze,O,-Z,[(-.02,.016),(.016,.016),(.019,.02),(.023,.02)],16)
    stud(0,0,-.023,.010,gold)
    finish_nook('PaddleWheel')


def sconce():
    p = V((1.354,1.42,.01))
    spin(brass,p,-Z,[(0,.076),(.012,.076),(.02,.067),(.024,.045),(.035,.037),
                      (.046,.028)],28)
    for y in (1.475,1.365):
        stud(p.x,y,-.01,.005,bronze)
    cable(brass,[(1.354,1.42,-.032),(1.354,1.42,-.102),(1.354,1.49,-.142),
                 (1.334,1.56,-.196),(1.288,1.603,-.235),(1.234,1.628,-.275),
                 (1.126,1.656,-.314),(1.022,1.65,-.329),(.951,1.626,-.34),
                 (.91,1.59,-.345),(.891,1.542,-.35),(.89,1.51,-.35)],.0125,12)
    p = V((.89,1.51,-.35))
    spin(bronze,p,-Y,[(0,.032),(.009,.035),(.041,.035),(.044,.043),(.057,.043)],24)
    hoop(gold,p-.029*Y,X,Z,.035,.003,24)
    spin(green,p,-Y,[(.048,.032),(.057,.066),(.069,.087),(.088,.105),(.113,.12),
                      (.148,.131),(.148,.126),(.117,.114),(.094,.101),(.063,.059),(.055,.032)],
         36,True)
    hoop(brass,p-.147*Y,X,Z,.129,.005,36)
    finish_nook('Pier')
    spin(cream,p,-Y,[(.057,.03),(.109,.031),(.13,.042),(.148,.043),(.165,.035),
                       (.179,.019),(.181,.005)],24)
    finish_nook('SconceBulb')


wall()
rug()
crate()
lantern()
boat()
trunk()
shelf()
lighthouse()
shell()
driftwood()
gull()
mementos()
seat()
steamer()
sconce()
paddle()
assert not P
bpy.context.view_layer.update()
assert sum(len(ob.data.polygons) for ob in scene.objects)<60000
bpy.ops.export_scene.fbx(filepath=str(out/'Nook.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
                        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
                        use_space_transform=True,bake_space_transform=True,
                        mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False)

if review:
    review.mkdir(parents=True,exist_ok=True)
    assemblies['PaddleWheel'].location = convert((.556,.667,-.425))
    assemblies['PaperBoat'].location = convert((.072,1.049,-.104))
    bpy.context.view_layer.update()

if '--qa' in sys.argv:
    sys.path.insert(0,sys.argv[sys.argv.index('--qa')+1])
    import qa_check
    report=qa_check.run(objects=list(assemblies),profile='game',eps=.0001,tol=.003)
    print('QA Nook:',len(report['errors']),'errors',len(report['warnings']),'warnings')
    if review:
        (review/'nook-qa.json').write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf8')
    if '--seams' in sys.argv:
        from mathutils.bvhtree import BVHTree
        for obj in assemblies.values():
            verts = [v.co for v in obj.data.vertices]
            faces = obj.data.polygons
            bvh = BVHTree.FromPolygons(verts,[tuple(f.vertices) for f in faces])
            seams = set()
            for f in faces:
                center = f.center
                for i in (None,*f.vertices):
                    p = center if i is None else center.lerp(verts[i],.6)
                    for _,n,index,_ in bvh.find_nearest_range(p,.0001):
                        other=faces[index]
                        if f.normal.dot(n)<.999 or set(f.vertices)&set(other.vertices):
                            continue
                        a,b,c = (verts[j] for j in other.vertices)
                        if qa_check._point_in_tri(p-n*n.dot(p-a),a,b,c,n):
                            seams.add(tuple(round(t,3) for t in (-p.x,p.z,-p.y)))
            if seams:
                print(obj.name,'seams',sorted(seams))


if review and '--render' in sys.argv:
    # The review set, camera and lights do not enter the game asset.
    scene.world=bpy.data.worlds.new('Harbour daylight')
    if not scene.world.node_tree:
        scene.world.use_nodes=True
    next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs['Color'].default_value=(.17,.19,.23,1)
    def background(name,loc,dims,tint):
        bpy.ops.mesh.primitive_cube_add(location=convert(loc))
        ob=bpy.context.object
        ob.name=name
        ob.dimensions=V(abs(v) for v in convert(dims))
        ob.data.materials.append(pigment(name,tint)[0])
    background('Wall',(-1,1.8,.05),(6,3.6,.08),(.119,.084,.068))
    background('Plinth',(-1,.045,-.01),(6,.09,.035),(.055,.045,.041))
    background('Stripe',(-1,2.951,.008),(6,.136,.003),(.51,.227,.018))
    background('Apron',(-1,-.032,-2),(6,.078,4.05),(.068,.054,.047))
    def place(ob,point,target):
        ob.location=V(convert(point))
        ob.rotation_euler=(V(convert(target))-ob.location).to_track_quat('-Z','Y').to_euler()
    for name,pos,energy,colour,size in (
         ('Afternoon',(-2.14,2.72,-1.66),240,(1,.69,.46),1.4),
         ('Ceiling',(2.75,3,-2.2),90,(.62,.78,1),2),
         ('Room fill',(-.72,.71,-2.764),27,(.88,.91,1),1.15)):
        data=bpy.data.lights.new(name,'AREA')
        data.energy, data.color, data.shape, data.size = energy,colour,'DISK',size
        ob=bpy.data.objects.new(name,data)
        scene.collection.objects.link(ob)
        place(ob,pos,(0,.68,0))
    task=bpy.data.lights.new('Reading lamp','SPOT')
    task.energy=11
    task.color=(1,.57,.21)
    task.spot_size=91*pi/180
    task.spot_blend=.64
    task.shadow_soft_size=.04
    shade=bpy.data.objects.new('Reading pool',task)
    scene.collection.objects.link(shade)
    place(shade,(.89,1.323,-.35),(.72,.62,-.29))
    lit,shader = pigment('Warm',(.9,.55,.27))
    shader.inputs['Emission Color'].default_value=(1,.42,.115,1)
    shader.inputs['Emission Strength'].default_value=8
    cold,_ = pigment('Idle',(.31,.224,.155))
    cam=bpy.data.objects.new('Review',bpy.data.cameras.new('Lens'))
    scene.collection.objects.link(cam)
    scene.camera=cam
    scene.render.engine='CYCLES'
    scene.cycles.samples=5
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1280
    scene.render.resolution_y=800
    scene.render.resolution_percentage=100
    for stage,pos,target,lens in (
            ('03',(-.23,1.24,-3.71),(.04,.789,-.21),34),
            ('toy',(.23,.906,-1.078),(.717,.742,-.323),41),
            ('shelf',(-.61,1.24,-1.57),(.003,1.088,-.112),33),
            ('plate',(-2.45,1.824,-1.025),(-2.59,1.82,0),42),
            ('02',(-.23,1.24,-3.71),(.04,.789,-.21),34),
            ('01',(-.23,1.24,-3.71),(.04,.789,-.21),34)):
        late = stage not in ('01','02')
        shade.hide_render = not late
        for part in ('Pier','PaddleWheel','SconceBulb'):
            assemblies[part].hide_render = not late
        assemblies['Collection'].hide_render = stage=='01'
        assemblies['LanternGlass'].data.materials[0]=cold if late else lit
        assemblies['SconceBulb'].data.materials[0]=lit
        assemblies['PaperBoat'].location = convert((.072,1.049,-.104) if late else (.747,.542,-.339))
        place(cam,pos,target)
        cam.data.lens=lens
        scene.render.filepath=str(review/(stage+'.png'))
        bpy.ops.render.render(write_still=True)
