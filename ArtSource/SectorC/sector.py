"""Factory C, interior level. Blender 5.3 -b --factory-startup -P sector.py -- [review_dir]
All authoring distances are metres in the local coordinates of Freight lift and corridor.
UV0 = actual surface metres, UV1 = finish + shade variation. Colour is linear albedo.
"""
import bpy, bmesh, math, sys, random
from pathlib import Path
from mathutils import Matrix, Vector as V
from math import sin,cos,pi,tau
OUT=Path(__file__).resolve().parents[2]/'Assets/_Project/Resources/SectorC'
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
rng=random.Random(71)
x,y,z=V((1,0,0)),V((0,1,0)),V((0,0,1))
I=Matrix.Identity(3)
def tr(p):return V((-p[0],-p[2],p[1]))
def rot(axis,v):return Matrix.Rotation(v,3,axis)
def rgb(s):return tuple((n/255)**2.2 for n in bytes.fromhex(s))
# paint: concrete, metal, floor, cold lens, amber lens, markings, lacquer, glass 
def p(s,code=1):return (rgb(s),code)
stone=p('A89F91',0); lining=p('817C79',0); ground=p('8C8780',2); dark=p('292728')
steel=p('504F50'); edge=p('8D8781'); bolt=p('AAA191'); void=p('141518'); iron=p('343235')
yellow=p('F6AF3B',5); red=p('A63721',6); wire=p('242126'); light=p('FFE5C8',3); honey=p('FFBC67',4)
white=p('EBDCBF',6); ochre=p('A3602B'); copper=p('774133'); glass=p('383632',7)
objects=[]
def begin(name):
    global geo,coats,group
    geo=bmesh.new();coats=[];group=name
def part(vs,fs,mat,bevel=0):
    vv=[geo.verts.new(tr(a)) for a in vs]
    faces=[geo.faces.new([vv[i] for i in face]) for face in fs]
    idx=len(coats); coats.append((*mat,rng.uniform(.91,1.07)))
    for f in faces:f.material_index=idx
    bmesh.ops.recalc_face_normals(geo,faces=faces)
    if bevel:
        es=list({e for f in faces for e in f.edges if e.calc_face_angle()>.48})
        bmesh.ops.bevel(geo,geom=es,offset=bevel,segments=1,affect='EDGES',material=idx,clamp_overlap=True)
def loft(a,b,mat,e=0):
    n=len(a)
    part(a+b,[list(range(n)),list(range(n,n*2))]+[[i,(i+1)%n,n+(i+1)%n,n+i] for i in range(n)],mat,e)
def box(m,c,d,e=0,R=I):
    a,b,h=[n/2 for n in d]
    loft(*[[V(c)+R@V((i,j,k)) for i,j in ((a,b),(a,-b),(-a,-b),(-a,b))] for k in (-h,h)],m,e)
def rod(m,a,b,r,n=10,e=0):
    a,b=V(a),V(b);v=(b-a).normalized(); u=v.cross(x if abs(v.x)<.8 else y).normalized();w=v.cross(u)
    ring=[r*(u*cos(i*tau/n)+w*sin(i*tau/n)) for i in range(n)]
    loft([a+o for o in ring],[b+o for o in ring],m,e)
def beam(m,a,b,w,h,e=0):
    a,b=V(a),V(b)
    box(m,(a+b)*.5,(w,h,(b-a).length),e,(b-a).to_track_quat('Z','Y').to_matrix())
def cap(a,axis,r=.016):
    a=V(a); rod(bolt,a,a+V(axis)*r*.63,r,6)
def finish():
    bmesh.ops.triangulate(geo,faces=list(geo.faces))
    geo.normal_update()
    assert all(q.is_manifold and q.is_contiguous for q in geo.edges),group
    assert min(f.calc_area() for f in geo.faces)>1e-11,group
    uv=geo.loops.layers.uv.new('Metres')
    style=geo.loops.layers.uv.new('Surface')
    col=geo.loops.layers.float_color.new('Albedo')
    for f in geo.faces:
        tint,kind,t=coats[f.material_index]; f.material_index=0
        k=max(range(3),key=lambda n:abs(f.normal[n]))
        for c in f.loops:
            i,j,h=c.vert.co
            c[uv].uv=((-j,h),(-i,h),(-i,-j))[k]
            c[style].uv=(kind,t)
            c[col]=(*tint,1)
    me=bpy.data.meshes.new(group);geo.to_mesh(me);geo.free();me.update()
    assert not me.validate(verbose=True)
    ob=bpy.data.objects.new(group,me);bpy.context.collection.objects.link(ob)
    objects.append(ob)
    print(group,len(me.polygons),'triangles',len(coats),'parts')
    return ob

def lamp(c,angle=0,length=.72,w=.18,warm=False):
    # Recessed fitting with stepped gasket, opal diffuser, bent cage and end straps.
    R=rot('X',angle)
    def pad(m,a,b,e=0):box(m,V(c)+R@V(a),b,e,R)
    pad(iron,(0,0,0),(length+.095,.081,w+.08),.017)
    pad(edge,(0,-.038,0),(length+.032,.038,w+.033),.009)
    pad(honey if warm else light,(0,-.082,0),(length,.072,w),.023)
    for i in range(9):pad(steel,((i/8-.5)*length,-.111,0),(.009,.04,w+.012))
    for i in (-1,1):pad(iron,(0,-.13,i*w*.26),(length+.018,.008,.008))
def foot(cx,cz):
    box(iron,(cx,.39,cz),(.18,.36,.073),.021)
    box(light,(cx,.39,cz-.05),(.104,.261,.062),.025)
    for i in (-1,1):box(steel,(cx+.023*i,.39,cz-.081),(.009,.274,.009))
    for j in (-1,0,1):box(iron,(cx,.39+j*.086,cz-.078),(.131,.009,.022))
# Cross-aisle between the freight portal and the two shoulders of the service bay.
WEST, EAST, AXIS = -5.60, 3.60, -4.88
# C-07 intake is at world x=2.30, i.e. 5.02 from the workshop door.
# Give the straight line a clear 2.20 x 2.68 envelope through the cross-aisle.
LINE, GATE, DECK = 5.02, 2.85, 2.82
def grate(cx):
    # Two concertina leaves. Add repeating bays, keep the section of each bar.
    direction=1 if cx<0 else -1
    box(iron,(cx,3.259,AXIS),(.16,.319,4.16),.008)
    box(steel,(cx,3.105,AXIS),(.196,.039,4.18),.005)
    for j in (AXIS-1.93,AXIS-.05,AXIS+.05,AXIS+1.93):
        box(iron,(cx,1.585,j),(.14,3.15,.089),.008)
        for h in (.134,.75,1.45,2.28,3.044):cap((cx+.071*direction,h,j),direction*x)
    for h in (.067,2.96,3.257):
        box(steel,(cx,h,AXIS),(.075,.066,4.108),.009)
    for t in range(17):
        zz=AXIS-2+t*.25
        if t!=8:box(iron,(cx,1.508,zz),(.046,2.88,.028),.004)
        if t==16:continue
        for i in range(3):
            for sign in (-1,1):
                base=.19+i*.91; xx=cx+.018*sign
                beam(steel,(xx,base,zz+.125-.125*sign),(xx,base+.91,zz+.125+.125*sign),.019,.02)
            cap((cx+.024*direction,base+.455,zz+.125),direction*x,.017)
    box(dark,(cx+.078*direction,1.38,AXIS),(.036,.192,.212),.008)
    box(edge,(cx+.104*direction,1.38,AXIS),(.024,.056,.24),.006)
    for i in range(5):box(dark,(cx,3.12,AXIS-1.8+i*.9),(.044,.25,.038))
def column(cx,cz):
    box(lining,(cx,1.706,cz),(.314,3.44,.326),.024)
    box(steel,(cx,.304,cz),(.344,.608,.358),.014)
    for j in (.057,.591,3.18,3.318):box(iron,(cx,j,cz),(.36,.038,.372),.007)
    for s in (-1,1):
        for h in (.15,.528):cap((cx+.137*s,h,cz-.18),-z)
    foot(cx,cz-.187)
def overpass():
    # Climb along the flank of the tunnel. The old east steps ran through
    # the conveyor. The rear landing turns onto a raised service passage.
    side=LINE-1.10
    cx=(GATE+side)/2
    width=side-GATE-.14
    front=-3.48
    run=2.39
    rise=DECK/13
    for i in range(13):
        zz=front-run*(i+.5)/13
        h=rise*(i+1)
        box(steel,(cx,h*.5,zz),(width,h,run/13),.007)
        box(edge,(cx,h,zz+.066),(width+.018,.014,.054),.003)
        if i%3==0:box(ochre,(cx,h+.008,zz+.066),(width-.04,.003,.041))
    # The slab bridges both concrete cheeks, leaving the belt and ceiling clear.
    box(lining,((GATE+25.3)/2,DECK-.069,-6.385),(25.3-GATE,.138,1.03))
    box(lining,(side+.044,1.34,-4.88),(.088,2.68,4.18))
    for xx in (GATE+.111,side-.092):
        for i in (0,4,8,12):
            zz=front-run*(i+.5)/13
            h=rise*(i+1)
            rod(iron,(xx,h,zz),(xx,h+.88,zz),.022)
        rod(edge,(xx,rise+.88,front-run/26),(xx,DECK+.88,front-run*12.5/13),.03)
    for i in range(14):
        xx=side+1.59*i
        rod(steel,(xx,DECK,-5.904),(xx,DECK+.94,-5.904),.027)
    for h in (.49,.94):rod(edge,(side,DECK+h,-5.904),(24.8,DECK+h,-5.904),.03)
    # The gallery widens again on the far side of the crossing.
    edge_x=LINE+1.10
    box(lining,((25.3+edge_x)/2,DECK-.069,-4.31),(25.3-edge_x,.138,3.12))
    box(iron,(edge_x+.045,1.334,-4.323),(.08,2.68,2.954))
    for zz in (-2.762,-7.019):
        # Concrete returns around the aperture. No polygons across the belt.
        for a,b in ((1.685 if zz<-4 else EAST,side),(edge_x,25.35)):
            box(lining,((a+b)/2,1.344,zz),(b-a,2.688,.17))
        box(lining,((GATE+25.35)/2,4.084,zz),(25.35-GATE,2.808,.17))
    box(lining,(14.1,5.402,AXIS),(22.6,.18,4.37))
    box(lining,(GATE,4.423,AXIS),(.156,2.16,4.38))
    box(steel,(GATE-.013,3.387,AXIS),(.201,.131,4.2),.009)
    box(iron,(side+.032,2.707,AXIS),(.072,.093,4.05))
    for xx in (3.52,7.92,12.32,16.72,21.12):
        lamp((xx,5.24,-6.224),length=.63)
    for h in (.23,1.81,2.47):
        box(steel,(side-.027,h,AXIS),(.056,.046,3.93))
    foot(side-.049,-3.155)
def ceiling():
    for off in (-.4,.4):
        box(void,(-11.25,3.38,AXIS+off),(28.30,.13,.41))
        for i in range(-10,1):
            box(steel,(i*2.41,3.297,AXIS+off),(2.382,.028,.379))
    box(void,(-11.25,3.37,AXIS),(28.32,.17,.53))
    for i in range(7):
        rod([iron,wire,red,dark,iron,wire,steel][i],(-25,3.272,AXIS-.192+.064*i),(GATE,3.272,AXIS-.192+.064*i),.023 if i!=2 else .029)
    for i in range(-18,3):
        box(edge,(1.33*i,3.228,AXIS),(.033,.028,.55))
        for s in (-1,1):
            box(iron,(1.33*i,3.295,AXIS+.256*s),(.052,.151,.043))
            cap((1.33*i,3.217,AXIS+.23*s),-y)
    for s in (-1,1):
        cz=AXIS+s*.465
        box(edge,(0,3.265,cz),(1.42,.053,.36),.012)
        box(void,(0,3.232,cz),(1.36,.023,.295))
        for i in range(-12,13):
            box(steel,(.054*i,3.21,cz),(.027,.036,.287),0,rot('Z',.48))
    for i in (-20,-16,-12,-8,-4,0):lamp((i,3.173,AXIS),length=.97)
    # Long rebates tie the lintels together without lowering the headroom.
    for offset in (-1.45,1.45):
        box(lining,(-11.25,3.38,AXIS+offset),(28.32,.16,.26),.018)
        box(iron,(-11.25,3.301,AXIS+offset),(28.32,.028,.083))
        for i in range(-6,1):
            box(steel,(3.92*i,3.285,AXIS+offset),(.201,.028,.145),.004)
            for d in (-.067,.067):cap((3.92*i+d,3.27,AXIS+offset),-y,.012)
def line():
    for s in (-1,1):
        zz=AXIS+s*.92
        for i in range(-10,1):
            box(yellow,(i*2.4+1.2,.001,zz),(2.397,.003,.093))
def landing():
    for a in (WEST,GATE):
        column(a,-2.86)
        grate(a)
        # The two halves of the track end against a steel stop on the lintel.
        box(steel,(a,3.225,-2.91),(.21,.263,.081),.008)
        for i in (1,-1):
            cap((a+i*.065,3.211,-2.946),-z)
        box(steel,(a,1.584,-6.874),(.244,3.17,.147),.016)
    overpass()
    rod(steel,(3.207,0,-2.39),(3.207,3.47,-2.39),.154,28)
    for h in (.07,.865,1.48,2.16,3.288):
        rod(iron,(3.207,h-.046,-2.39),(3.207,h+.046,-2.39),.197,24,.009)
        for i in range(8):
            a=i*tau/8
            cap((3.207+.17*cos(a),h+.044,-2.39+.17*sin(a)),y,.013)
    rod(edge,(3.207,1.93,-2.51),(3.207,1.93,-2.629),.125,24,.008)
    rod(white,(3.207,1.93,-2.63),(3.207,1.93,-2.638),.102,32)
    for i in range(-8,9):
        a=.29*i
        box(dark,(3.207+.087*sin(a),1.93+.087*cos(a),-2.64),(.005,.015,.004),0,rot('Z',-a))
    beam(red,(3.207,1.93,-2.645),(3.246,1.996,-2.645),.009,.008)
    cap((3.207,1.93,-2.636),-z,.026)
def lift_returns():
    # Shallow service covers and replaceable rubbing strips on the hoistway wall.
    # The panels sit outside the door pockets. The upper transverse run continues
    # through both gates, behind the guide beams.
    for side,limit in ((-1,-WEST),(1,EAST)):
        mid=side*(limit+1.87)*.5
        span=limit-2.11
        box(steel,(mid,.079,-6.892),(span,.125,.072),.008)
        box(iron,(mid,.328,-6.873),(span,.205,.099),.017)
        box(dark,(mid,.328,-6.812),(span-.086,.133,.045),.012)
        box(edge,(mid,.387,-6.79),(span-.127,.012,.016))
        for i in range(4 if side<0 else 3):
            a=mid+span*.43*(2*i/(3 if side<0 else 2)-1)
            cap((a,.316,-6.79),z,.019)
        for j in range(2):
            h=2.741+.092*j
            rod(iron,(1.826*side,h,-6.864),(limit*side,h,-6.864),.033,12)
            for cx in (2.12*side,mid,(limit-.36)*side):
                box(steel,(cx,h,-6.873),(.046,.087,.117),.005)
        # High ventilated inspection shutters, with recessed pulls and hinge pins.
        cx=side*(limit-1.26) if side<0 else 2.729
        box(iron,(cx,1.54,-6.904),(1.59,1.43,.109),.021)
        for d in (-1,1):
            c=cx+.374*d
            box(steel,(c,1.54,-6.845),(.731,1.326,.046),.014)
            for j in range(5):
                box(void,(c,1.857+.054*j,-6.819),(.498,.031,.008))
                box(iron,(c,1.873+.054*j,-6.808),(.521,.018,.027),.004,rot('X',-.28))
            box(dark,(cx+.112*d,1.45,-6.82),(.089,.208,.017),.008)
            box(edge,(cx+.112*d,1.45,-6.805),(.023,.137,.025),.003)
            for h in (1.051,2.004):
                rod(iron,(cx+.739*d,h-.047,-6.817),(cx+.739*d,h+.047,-6.817),.021,10)
        # Lintel brackets continue the vertical line of the portal.
        box(lining,(1.788*side,1.718,-6.887),(.164,3.426,.155),.015)
        for h in (.185,.55,2.65):
            box(iron,(1.795*side,h,-6.796),(.178,.058,.032),.006)
            cap((1.795*side,h,-6.78),z)
def corridor():
    begin('Passage')
    # Slabs stop at the existing lift return. Horizontal run behind gates.
    box(ground,(-10.8,-.089,-3.56),(29.4,.174,6.86))
    box(lining,(-11.25,3.55,-3.46),(28.32,.21,7.11))
    box(lining,(3.34,3.55,-1.29),(1.01,.21,2.93))
    box(stone,(-12.92,1.72,-.164),(24.41,3.45,.11),.006)
    box(stone,(2.21,1.72,-.164),(2.99,3.45,.11),.006)
    box(lining,(-13.45,1.72,-7.019),(23.53,3.45,.2))
    box(lining,(2.268,3.07,-7.019),(1.166,.77,.2))
    box(lining,(3.79,1.72,-1.46),(.31,3.46,2.75))
    box(lining,(3.205,1.338,-2.762),(.79,2.67,.179))
    box(lining,(0,3.096,-7.024),(3.52,.75,.182))
    box(stone,(0,2.897,-.154),(1.44,1.102,.134))
    box(lining,(EAST,1.72,-1.48),(.22,3.47,2.7),.012)
    box(steel,(3.462,.142,-1.47),(.047,.254,2.47),.01)
    box(lining,(-5.55,1.72,-1.53),(.16,3.48,2.65))
    for s in (-1,1):
        start=abs(WEST) if s<0 else EAST
        if s>0:
            box(dark,(24.85,4.1,AXIS),(.14,2.8,4.18))
            continue
        box(lining,(s*(start+25.4)*.5,1.721,-2.762),(25.4-start,3.46,.169))
        box(dark,(s*24.85,1.72,AXIS),(.14,3.45,4.18))
        for zz in (-2.896,-6.865):
            for i in range(7):
                cx=s*(start+1.46+2.91*i)
                box(iron,(cx,.273,zz),(2.87,.231,.104),.014)
                box(edge,(cx,.339,zz),(2.79,.019,.115))
                box(steel,(cx,.077,zz),(2.9,.085,.128))
                if i%2==0:
                    box(dark,(cx,1.394,zz),(1.86,1.342,.11),.021)
                    for k in (-1,1):
                        box(steel,(cx+.452*k,1.394,zz),(.88,1.296,.131),.014)
                        for j in range(5):
                            box(iron,(cx+.452*k,1.672+.058*j,zz),(.65,.027,.162))
                        box(edge,(cx+.112*k,1.208,zz),(.039,.17,.16))
                for dx in (-1.13,1.13):box(steel,(cx+dx,1.74,zz),(.09,3.44,.111))
                if zz<-4 and i in (0,1,3,4):
                    box(ochre,(cx,.476,zz-.039),(.215,.12,.047))
    for x0 in (-.794,.794):
        box(dark,(x0,1.179,-.185),(.166,2.38,.312),.009)
        box(edge,(x0,1.155,-.347),(.026,2.207,.025),.005)
        box(iron,(x0,1.15,-.032),(.172,2.3,.06))
        for h in (.104,.651,1.71,2.255):cap((x0+.047, h,-.338),-z)
    box(iron,(0,2.358,-.194),(1.759,.145,.311),.012)
    box(steel,(0,.008,-.216),(1.45,.014,.17),.003)
    lamp((0,2.561,-.33),pi/2,.607,.132,True)
    box(iron,(0,2.753,-.255),(.582,.171,.073),.01)
    for s in (-1,1):cap((s*.246,2.753,-.293),-z,.013)
    for j in range(3):
        zz=-.25-.023*j;h=2.919+.066*j
        rod(iron,(-2.31,h,zz),(3.494,h,zz),.023)
        for cx in (-1.85,-.66,.72,1.68,2.98):box(edge,(cx,h,zz),(.044,.061,.058),.003)
    for cx in (1.073,1.267):
        rod(steel,(cx,.033,-.307),(cx,3.44,-.307),.033)
        for h in (.258,1.19,2.315,3.313):rod(iron,(cx,h,-.307),(cx,h+.049,-.307),.048)
    for i in range(2):
        cz=-.736-1.004*i
        box(iron,(3.452,1.462,cz),(.097,1.511,.868),.017)
        box(void,(3.40,1.462,cz),(.023,1.431,.81))
    lift_returns()
    line();ceiling();landing()
    finish()
    begin('TrunkCover')
    box(steel,(0,0,0),(.046,1.406,.789),.014)
    for i in (-1,1):
        for j in (-1,1):cap((-.023,.647*i,.337*j),-x,.013)
        box(iron,(-.027,i*.479,.387),(.034,.127,.037),.006)
    box(iron,(-.025,.006,-.301),(.024,.174,.083),.007)
    rod(edge,(-.036,.01,-.301),(-.055,.01,-.301),.029,14)
    box(dark,(-.055,.01,-.301),(.004,.009,.038))
    finish()

def leaf():
    # The sill clears the animated lever rose (1.173 + .061) on both sides.
    sill,head=1.297,2.055
    mid=(sill+head)*.5
    height=head-sill
    for lo,hi,win in ((-.671,-.353,-.479),(-.349,.67,-.173)):
        begin('Fixed09' if hi<0 else 'Door09')
        ctr=(lo+hi)*.5; w=hi-lo
        # One continuous steel skin around the window, without panel seams.
        outer=[(lo,.017),(hi,.017),(hi,2.273),(lo,2.273)]
        opening=[(win-.056,sill),(win+.056,sill),(win+.056,head),(win-.056,head)]
        points=[(u,v,d) for d in (-.0375,.0375) for u,v in outer+opening]
        faces=[]
        for i in range(4):
            j=(i+1)%4
            for a,b in ((0,4),(8,12),(0,8),(4,12)):
                faces.append((a+i,a+j,b+j,b+i))
        part(points,faces,steel,.003)
        box(glass,(win,mid,0),(.11,height-.002,.012),.002)
        for side in (-1,1):
            zz=.042*side
            for i in (-1,1):
                box(edge,(win+.063*i,mid,zz),(.02,height+.036,.019),.003)
                box(edge,(win,mid+i*(height*.5+.008),zz),(.104,.02,.019),.003)
                box(void,(win+.051*i,mid,.022*side),(.012,height-.003,.039),.002)
                box(void,(win,mid+i*(height*.5-.003),.022*side),(.089,.008,.039),.002)
                for h in (sill+.013,head-.013):cap((win+.063*i,h,.051*side),z*side,.005)
            # A separate rubber rubbing strip bolts through each kick plate.
            box(edge,(ctr,.343,.045*side),(w-.021,.566,.016),.003)
            box(dark,(ctr,.306,.072*side),(w-.085,.111,.04),.01)
            for i in (-1,1):
                for h in (.086,.598):cap((ctr+i*(w*.5-.039),h,.0525*side),z*side,.009)
                cap((ctr+i*(w*.5-.076),.306,.091*side),z*side,.012)
            if hi<0:
                # The vertical sliding bolt and its lever face the workshop.
                if side<0:continue
                rod(edge,(-.384,.016,.078),(-.384,2.275,.078),.011,12)
                for h in (.124,.671,1.236,2.167):
                    box(iron,(-.384,h,.063),(.047,.057,.056),.005)
                    cap((-.384,h,.09),z,.008)
                box(iron,(-.384,1.096,.065),(.052,.126,.06),.006)
                rod(bolt,(-.384,1.117,.094),(-.384,1.117,.125),.021,12,.003)
                rod(red,(-.384,1.117,.122),(-.431,.972,.122),.014,12,.003)
            else:
                for h in (.086,.598):cap((ctr,h,.0525*side),z*side,.009)
                rod(edge,(-.179,1.173,.036*side),(-.179,1.173,.09*side),.061,18,.004)
                rod(edge,(-.179,.889,.036*side),(-.179,.889,.063*side),.039,16,.003)
                box(void,(-.179,.889,.062*side),(.008,.036,.009))
        cx=-.666 if hi<0 else .672
        for h in (.334,1.765):
            rod(iron,(cx,h,-.057),(cx,h+.223,-.057),.028,16,.003)
            rod(edge,(cx,h+.066,-.057),(cx,h+.157,-.057),.031,16,.002)
        finish()
    begin('Lever09')
    for side in (-1,1):
        rod(edge,(0,0,side*.056),(0,0,side*.115),.026,14)
        rod(red,(0,0,side*.111),(.177,0,side*.111),.026,16,.004)
        rod(bolt,(.174,0,side*.111),(.19,0,side*.111),.027,16,.004)
    finish()

corridor();leaf()
bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=str(OUT/'ServiceHall.fbx'),object_types={'MESH'},
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    use_space_transform=True,bake_space_transform=True,mesh_smooth_type='FACE',colors_type='LINEAR',
    use_triangles=True,add_leaf_bones=False,bake_anim=False)
if '--' in sys.argv:
    review=Path(sys.argv[sys.argv.index('--')+1]);review.mkdir(parents=True,exist_ok=True)
    # Geometry inspection using vertex paint. Glass, equipment and labels are separate Unity layers.
    objects[1].location=tr((3.363,1.462,-.736))
    cover=objects[1].copy();bpy.context.collection.objects.link(cover);cover.location=tr((3.363,1.462,-1.74))
    objects[2].location=objects[3].location=tr((0,0,-.1));objects[4].location=tr((-.179,1.173,-.1))
    scene.render.engine='BLENDER_WORKBENCH'
    s=scene.display.shading;s.light='STUDIO';s.color_type='VERTEX';s.show_cavity=True;s.cavity_type='BOTH'
    scene.render.resolution_x=1320;scene.render.resolution_y=780;scene.render.resolution_percentage=100
    scene.camera=bpy.data.objects.new('Inspection',bpy.data.cameras.new('Lens'))
    bpy.context.collection.objects.link(scene.camera);scene.camera.data.lens=20
    for name,c,t in [('rail',(-3.1,1.5,-4.89),(3.32,1.5,-3.6)),('crossing',(5.02,1.36,-.8),(5.02,1.35,-6.91)),('lobby',(0,1.48,-6.73),(0,1.55,-.19)),
                     ('return',(0,1.46,-1.25),(-.68,1.6,-6.88))]:
        scene.camera.location=tr(c);scene.camera.rotation_euler=(tr(t)-tr(c)).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath=str(review/(name+'.png'));bpy.ops.render.render(write_still=True)
