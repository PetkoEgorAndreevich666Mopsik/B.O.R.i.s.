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
WEST, EAST, AXIS = -6.40, 3.60, -4.88
# The lift door pocket reaches x=3.007, the outer shell of the belt
# begins at x=3.94. The stair turns toward the factory after a level landing.
LINE, GATE, DECK = 5.02, 2.85, 2.82
COVERS = (-.940,-1.965)
def overpass():
    side=LINE-1.10
    nose=-5.98
    rise,going=DECK/15,.27
    top=nose-going*15
    back=top-1.32
    left,right=3.086,side-.075
    cx=(left+right)*.5
    width=right-left
    assert left>3.007+.07 and right<LINE-1.08
    assert -2.85-nose>2.5 and DECK-.138>2.66

    # The wall of the stairwell follows the outside of the lift pocket.
    # The opposite cheek is independent of the thin inner belt liner.
    box(lining,(3.046,2.658,(back-6.92)/2),(.068,5.316,-6.92-back))
    box(lining,(side-.033,1.341,(back-2.84)/2),(.066,2.682,-2.84-back))
    box(lining,((left+right)/2,-.089,(back-6.99)/2),(width+.026,.174,-6.99-back))
    box(stone,((3.01+6.173)/2,2.656,back-.082),(6.173-3.01,5.312,.164))
    box(steel,(3.038,1.393,-6.936),(.054,2.776,.087),.007)
    for h in (.16,.645):
        box(iron,(side-.088,h,-4.386),(.057,.103,2.952),.009)
        box(steel,(side-.125,h+.028,-4.386),(.021,.019,2.892),.003)
        for j in range(5):
            cap((side-.116,h-.019,-3.12-j*.63),-x,.012)
    pilot((side-.066,.403,-4.08),-x,False)
    service_conduits(side)
    # Wall uprights catch the steel channels without covering the caged lamp.
    for zz in (-3.045,-4.984,-5.84):
        box(iron,(side-.084,1.516,zz),(.037,1.62,.127),.006)
        for h in (.772,2.256):
            box(steel,(side-.097,h,zz),(.026,.115,.16),.005)
            for sign in (-1,1):
                cap((side-.11,h,zz+.048*sign),-x,.013)

    # Closed folded-steel treads, nosings and stringers. The lower lobby
    # threshold and the last landing are level with the adjacent floors.
    for i in range(15):
        zz=nose-going*(i+.5)
        h=rise*(i+1)
        box(steel,(cx,h-.019,zz),(width,.038,going-.002),.004)
        box(iron,(cx,h-(rise+.038)*.5,zz+.11),(width-.021,rise-.038,.028),.003)
        box(edge,(cx,h+.003,zz+.106),(width-.008,.012,.051),.003)
        if i%4==0:
            box(yellow,(cx,h+.010,zz+.106),(width-.052,.003,.034))
            if h+.5 > DECK-.138:
                box(iron,(side-.035,DECK-.047,zz-going),(.063,.235,.193),.006)
            pilot((side-.066,h+.36,zz-going),-x,False)
        for xx in (left+.046,right-.046):
            cap((xx,h-.072,zz+.124),z,.009)
    for xx in (left+.031,right-.031):
        beam(iron,(xx,.02,nose-.029),(xx,DECK-.045,top+.04),.048,.152,.005)
        box(iron,(xx,.034,nose-.117),(.047,.073,.169),.003)
        for i in (0,4,8,12,14):
            zz=nose-going*(i+.5)
            h=rise*(i+1)
            box(steel,(xx,h+.018,zz),(.063,.038,.131),.005)
            for s in (-1,1): cap((xx,h+.037,zz+.048*s),y,.011)
            rod(iron,(xx,h+.03,zz),(xx,h+.92,zz),.021,12)
            rod(edge,(xx,h+.026,zz),(xx,h+.093,zz),.026,12,.002)
        for h,r,m in ((.47,.014,steel),(.92,.026,edge)):
            rod(m,(xx,rise+h,nose-going*.5),(xx,DECK+h,top+going*.5),r,14)
            rod(m,(xx,DECK+h,top+going*.5),(xx,DECK+h,top-.021),r,14)

    # The deck returns over the belt. The original gallery beyond it extends
    # to C-08. Parapets follow the stair cut-out and both exposed deck edges.
    def slab(a,b,c,d):
        box(lining,((a+b)*.5,DECK-.069,(c+d)*.5),(b-a,.138,d-c))
    slab(3.08,side,back,top)
    slab(side,6.18,back,-6.10)
    slab(6.18,25.3,-6.91,-2.85)
    box(iron,(side-.031,2.751,(top-6.10)/2),(.07,.14,-6.10-top))
    box(steel,(side-.028,1.35,-6.062),(.073,2.69,.078),.004)
    box(steel,(5.05,2.674,-4.475),(2.26,.018,3.25))
    box(lining,(6.22,1.341,-4.88),(.08,2.682,4.06))
    def guard(a,b,n,skip=False):
        a,b=V(a),V(b)
        for j in range(int(skip),n+1):
            at=a.lerp(b,j/n)
            box(iron,at+y*.018,(.096,.036,.096),.004)
            rod(steel,at+y*.025,at+y*.974,.024,10)
            for sign in (-1,1):
                cap(at+y*.035+x*(sign*.032),y,.008)
        for h,r in ((.10,.026),(.5,.017),(.975,.029)):
            rod(edge,a+y*h,b+y*h,r,12)
    guard((side+.05,DECK,top-.021),(side+.05,DECK,-6.165),4)
    guard((side+.05,DECK,-6.165),(6.245,DECK,-6.165),2,True)
    guard((6.245,DECK,-6.165),(6.245,DECK,-2.972),3,True)
    # Return both upper handrails to their own end support.
    for h,r,m in ((.47,.014,steel),(.92,.026,edge)):
        for xx,post in ((left+.031,3.08),(right-.031,side+.05)):
            rod(m,(xx,DECK+h,top-.021),(post,DECK+h,top-.021),r,12)
            if post==3.08:
                rod(steel,(post-.003,DECK+h,top-.021),(post+.013,DECK+h,top-.021),r+.02,16,.003)

    # Continuous high-level enclosure around the turning stair. Nothing
    # intrudes into the tunnel, even where it passes the head of the stairs.
    # Close the reveal above the gate pier all the way to the upper header.
    box(lining,(3.42,2.657,-2.766),(1.,5.314,.168))
    box(lining,(5.05,3.995,-2.766),(2.26,2.634,.168))
    box(lining,(15.74,2.656,-2.766),(19.12,5.312,.168))
    box(lining,(15.74,2.656,-6.99),(19.12,5.312,.16))
    box(lining,(6.26,3.998,(back-7.07)/2),(.174,2.636,-7.07-back))
    box(lining,(14.075,5.402,AXIS),(22.45,.18,4.163))
    box(lining,(4.69,5.402,(back-6.9615)/2),(3.36,.18,-6.9615-back))
    box(lining,(GATE,4.375,AXIS),(.156,1.89,4.16))
    for sign in (-1,1):
        box(steel,(GATE+.086,3.413,AXIS+sign*1.38),(.162,.106,1.27),.009)
    box(lining,(2.928,4.37,-6.973),(.168,1.891,.106))
    for xx,zz in ((3.42,-6.224),(3.42,-10.70)):
        box(iron,(xx,5.304,zz),(.513,.064,.153),.004)
        lamp((xx,5.24,zz),length=.57)
    upper_gallery(side,back,top)

def line():
    # Paint in the concrete plane only. Both stripes follow the factory
    # route, crossing the path from the freight car to the shop.
    for s in (-1,1):
        zz=AXIS+s*1.043
        box(yellow,(-20.684,.0001,zz),(46.164,.003,.099))

def landing():
    for a in (WEST,GATE):
        begin('WestGate' if a<0 else 'EastGate')
        threshold_pier(a,-2.86)
        grate(a)
        box(steel,(a,3.225,-2.91),(.21,.263,.081),.008)
        for i in (1,-1):
            cap((a+i*.065,3.211,-2.946),-z)
        box(steel,(a,1.584,-6.874),(.244,3.17,.147),.016)
        finish()
    begin('Crossing')
    overpass()
    box(dark,(24.85,4.1,AXIS),(.14,2.8,4.18))
    finish()
    begin('PressureMain')
    riser()
    finish()
def lift_returns():
    # Shallow service covers and replaceable rubbing strips on the hoistway wall.
    # The panels sit outside the door pockets. The upper transverse run continues
    # through both gates, behind the guide beams.
    for side,limit in ((-1,-WEST),(1,GATE-.126)):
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
            rod(iron,(1.826*side,h,-6.864),((limit+.027)*side,h,-6.864),.033,12)
            for cx in ((2.105,2.57) if side>0 else (-2.12,mid,-limit+.36)):
                box(steel,(cx,h,-6.873),(.046,.087,.117),.005)
            for xx in (1.86,limit-.053):
                rod(steel,((xx-.029)*side,h,-6.864),((xx+.029)*side,h,-6.864),.041,14,.003)
        # High ventilated inspection shutters, with recessed pulls and hinge pins.
        cx=side*(limit-1.26) if side<0 else 2.301
        box(iron,(cx,1.54,-6.904),(1.59 if side<0 else .754,1.43,.109),.021)
        for d in ((-1,1) if side<0 else (1,)):
            c=cx+.374*d if side<0 else cx
            box(steel,(c,1.54,-6.845),(.716,1.326,.046),.014)
            for j in range(5):
                box(void,(c,1.857+.054*j,-6.819),(.498,.031,.008))
                box(iron,(c,1.873+.054*j,-6.808),(.521,.018,.027),.004,rot('X',-.28))
            box(dark,(c-.262*d,1.45,-6.82),(.089,.208,.017),.008)
            box(edge,(c-.262*d,1.45,-6.805),(.023,.137,.025),.003)
            for h in (1.051,2.004):
                rod(iron,(c+.354*d,h-.047,-6.817),(c+.354*d,h+.047,-6.817),.021,10)
        # Lintel brackets continue the vertical line of the portal.
        box(lining,(1.788*side,1.718,-6.887),(.164,3.426,.155),.015)
        for h in (.185,.55,2.65):
            box(iron,(1.795*side,h,-6.796),(.178,.058,.032),.006)
            cap((1.795*side,h,-6.78),z)
def corridor():
    begin('Passage')
    # Slabs stop at the existing lift return. Horizontal run behind gates.
    box(ground,(-20.071,-.089,-3.56),(47.828,.174,6.86))
    box(lining,(-20.566,3.55,-3.46),(46.84,.21,7.11))
    box(lining,(3.274,3.548,-1.36),(.86,.21,2.946))
    box(stone,(-3.57,1.717,-.164),(5.719,3.478,.11),.006)
    box(stone,(2.21,1.72,-.164),(2.99,3.45,.11),.006)
    box(lining,(2.3485,1.339,-7.022),(1.327,2.678,.209))
    box(lining,(-4.042,1.72,-7.019),(4.716,3.45,.2))
    box(lining,(2.3485,3.062,-7.019),(1.327,.768,.2))
    box(lining,(3.79,1.72,-1.46),(.31,3.46,2.75))
    box(lining,(0,3.096,-7.024),(3.52,.75,.182))
    box(stone,(0,2.897,-.154),(1.44,1.102,.134))
    box(lining,(EAST,1.72,-1.48),(.22,3.47,2.7),.012)
    box(steel,(3.462,.142,-1.47),(.047,.254,2.47),.01)
    box(lining,(-6.35,1.72,-1.53),(.16,3.48,2.65))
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
    # Three lighting conduits terminate in the service box above the
    # post lintel. The descending pair crosses on a separate support.
    box(iron,(-2.069,2.986,-.279),(.31,.252,.144),.014)
    box(steel,(-2.069,2.986,-.363),(.275,.218,.027),.007)
    for sign in (-1,1):
        for side in (-1,1):
            cap((-2.069+.103*sign,2.986+.081*side,-.375),-z,.01)
    for j in range(3):
        zz=-.25-.023*j;h=2.919+.066*j
        rod(iron,(-1.93,h,zz),(3.502,h,zz),.023)
        for cx in (-1.713,-.978,.997,1.68,2.98):
            box(edge,(cx,h,(zz-.251)/2),(.044,.061,-zz-.181),.003)
        for cx in (-1.9,3.474):
            rod(steel,(cx-.019,h,zz),(cx+.02,h,zz),.029,12,.002)
    for cx in (1.073,1.267):
        rod(steel,(cx,-.006,-.372),(cx,3.449,-.372),.033)
        for h in (.027,.258,1.19,2.315,3.313,3.398):
            rod(iron,(cx,h-.027,-.372),(cx,h+.049,-.372),.048)
            if .2<h<3.35:
                box(steel,(cx,h+.012,-.285),(.052,.049,.146),.006)
    for cz in COVERS:
        box(iron,(3.452,1.462,cz),(.097,1.511,.868),.017)
        box(void,(3.40,1.462,cz),(.023,1.431,.81))
    lift_returns()
    passage_edges()
    line()
    finish()
    inspection_door()
    begin('ServiceTray')
    ceiling()
    finish()
    west_branch()
    landing()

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

for source in ('lattice','services','gallery','riser'):
    path=Path(__file__).with_name(source+'.py')
    exec(compile(path.read_text(encoding='utf-8'),str(path),'exec'))
corridor();leaf()
bpy.context.view_layer.update()
bpy.ops.export_scene.fbx(filepath=str(OUT/'ServiceHall.fbx'),object_types={'MESH'},
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    use_space_transform=True,bake_space_transform=True,mesh_smooth_type='FACE',colors_type='LINEAR',
    use_triangles=True,add_leaf_bones=False,bake_anim=False)
if '--' in sys.argv:
    review=Path(sys.argv[sys.argv.index('--')+1]);review.mkdir(parents=True,exist_ok=True)
    # Geometry inspection using vertex paint. Glass, equipment and labels are separate Unity layers.
    objects[1].location=tr((3.363,1.462,COVERS[0]))
    cover=objects[1].copy();bpy.context.collection.objects.link(cover);cover.location=tr((3.363,1.462,COVERS[1]))
    for name in ('Door09','Fixed09'):
        bpy.data.objects[name].location=tr((0,0,-.1))
    bpy.data.objects['Lever09'].location=tr((-.179,1.173,-.1))
    scene.render.engine='BLENDER_WORKBENCH'
    s=scene.display.shading;s.light='STUDIO';s.color_type='VERTEX';s.show_cavity=True;s.cavity_type='BOTH'
    scene.render.resolution_x=1320;scene.render.resolution_y=780;scene.render.resolution_percentage=100
    scene.camera=bpy.data.objects.new('Inspection',bpy.data.cameras.new('Lens'))
    bpy.context.collection.objects.link(scene.camera);scene.camera.data.lens=20
    for name,c,t in [('west',(WEST-.22,1.36,-4.77),(-13,1.42,-4.88)),('bolt',(WEST+.639,1.495,-4.51),(WEST,1.31,-4.88)),
                     ('riser',(1.72,1.93,-3.38),(2.637,1.91,-2.43)),('top',(3.50,4.16,-10.67),(3.55,3.24,-7.91)),('step',(3.40,1.52,-3.44),(3.42,1.51,-7)),('plates',(1.753,1.60,-1.485),(3.42,1.42,-1.487)),('rail',(-3.1,1.5,-4.89),(3.32,1.5,-5.3)),('crossing',(5.02,1.36,-.8),(5.02,1.35,-6.91)),('lobby',(0,1.48,-6.73),(0,1.55,-.19)),
                     ('return',(0,1.46,-1.25),(-.68,1.6,-6.88))]:
        scene.camera.location=tr(c);scene.camera.rotation_euler=(tr(t)-tr(c)).to_track_quat('-Z','Y').to_euler()
        scene.render.filepath=str(review/(name+'.png'));bpy.ops.render.render(write_still=True)
