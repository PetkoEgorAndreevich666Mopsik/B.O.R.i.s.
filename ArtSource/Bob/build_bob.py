"""Bob | maître d'hôtel. Use a fresh Blender 5.x background process.
blender -b --factory-startup -P ArtSource/Bob/build_bob.py -- [destination]
Coordinates are millimetres in Unity axes, camera looks along +Z.
The engine receives unposed rigid parts. The editable source retains the
hierarchy and the serving pose, including an independent cup and meal.
"""
import math
import sys
from pathlib import Path
from math import cos, sin, pi, radians, sqrt

import bmesh
import bpy
from mathutils import Vector, Quaternion

if not bpy.app.background or bpy.data.filepath:
    raise RuntimeError("Run in a new background instance with --factory-startup")
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
root = Path(args[0]) if args else Path(__file__).resolve().parents[2]
source = root / 'ArtSource/Bob/BobFit.blend'
export = root / 'Assets/_Project/Art/Models/BobFit.fbx'
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
group = bpy.data.collections.new('Bob | Maître d’hôtel · 01')
scene.collection.children.link(group)
materials, parts, pivots, parents = {}, {}, {}, {}
active = None
palette = dict(Wine='842839', Deep='5C1C29', Cream='F2DCB5', Bone='FFEDC8',
               Brass='CE9347', Gold='F7C86D', Bronze='805021', Steel='AB9B87',
               Glass='10232B', Eye='68E9E4', Rubber='302B2C', Iron='4F4540',
               Shadow='201C23', Oxide='C74628', Mint='63BFB0', Tea='572A18',
               Olive='737D3B', Coral='E3773C')
for name, value in palette.items():
    mat = materials[name] = bpy.data.materials.new('Bob_' + name)
    rgb = [int(value[k:k+2],16)/255 for k in [0,2,4]]
    mat.diffuse_color = (*[((c+.055)/1.055)**2.4 for c in rgb],1)
    if not mat.node_tree:
        mat.use_nodes = True
    bs = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Base Color'].default_value = mat.diffuse_color
    bs.inputs['Metallic'].default_value = .58 if name in ('Brass','Gold','Bronze','Steel') else .04
    bs.inputs['Roughness'].default_value = .62 if name in ('Rubber','Shadow') else .28
    if name == 'Eye':
        bs.inputs['Emission Color'].default_value = mat.diffuse_color
        bs.inputs['Emission Strength'].default_value = 1.6


def point(p):
    x,y,z = p
    return Vector((-x,-z,y))*.001


def part(name, pivot=(0,0,0), parent='Hull'):
    global active
    if name in parts:
        raise ValueError(name)
    active = name
    parts[name] = []
    parents[name] = parent
    pivots[name] = point(pivot)


def shape(verts, faces, color, bevel=0):
    mesh = bpy.data.meshes.new(active)
    mesh.from_pydata([point(p) for p in verts], [], faces)
    mesh.materials.append(materials[color])
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        edges = [e for e in bm.edges if e.calc_face_angle(0) > .62]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel*.001, segments=2,
                        clamp_overlap=True, profile=.5, affect='EDGES')
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = e.calc_face_angle(0) < .88
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>4])
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    parts[active].append(mesh)


def sweep(rings, color, bevel=0, closed=False):
    n, m = len(rings[0]), len(rings)
    faces = []
    for j in range(m if closed else m-1):
        for i in range(n):
            k,a,b = (i+1)%n, j*n, ((j+1)%m)*n
            faces.append([a+i,a+k,b+k,b+i])
    if not closed:
        faces.extend([list(range(n)), list(range(n*(m-1),n*m))])
    shape([p for ring in rings for p in ring], faces, color, bevel)


def outline(poly, z0, z1, color, bevel=0):
    sweep([[(x,y,z) for x,y in poly] for z in (z0,z1)],color,bevel)


def rect(x,y,w,h,r=0,n=6):
    if not r:
        return [(x+w*i/2,y+h*j/2) for i,j in ((1,1),(-1,1),(-1,-1),(1,-1))]
    return [(x+i*(w*.5-r)+r*cos((a+k/n)*pi*.5), y+j*(h*.5-r)+r*sin((a+k/n)*pi*.5))
            for a,(i,j) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))) for k in range(n+1)]


def box(p, size, color, bevel=0, radius=0):
    x,y,z = p
    w,h,d = size
    outline(rect(x,y,w,h,radius),z-d/2,z+d/2,color,bevel)


def angles(n):
    return [2*pi*i/n for i in range(n)]


def lathe(p,axis,profile,color,closed=False,n=36):
    c,axis = Vector(p),Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    sweep([[c+axis*t+(u*cos(a)+v*sin(a))*r for a in angles(n)]
           for t,r in profile],color,closed=closed)


def cyl(p,axis,radius,length,color,bevel=0,n=24):
    c,axis = Vector(p),Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    sweep([[c+axis*t+(u*cos(a)+v*sin(a))*radius for a in angles(n)]
           for t in (-length*.5,length*.5)],color,bevel)


def rod(a,b,r,color,bevel=0,n=16):
    v,w = Vector(a),Vector(b)
    cyl((v+w)*.5,w-v,r,(w-v).length,color,bevel,n)


def curve(points,r,color,n=10):
    pts = list(map(Vector,points))
    axis = (pts[1]-pts[0]).normalized()
    u = axis.orthogonal().normalized()
    rings = []
    for i,p in enumerate(pts):
        tangent = (pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized()
        u = axis.rotation_difference(tangent)@u
        axis,v = tangent,tangent.cross(u)
        rings.append([p+r*(u*cos(a)+v*sin(a)) for a in angles(n)])
    sweep(rings,color)


X,Y,Z = (1,0,0),(0,1,0),(0,0,1)


def sp(v,p=.75):
    return math.copysign(abs(v)**p,v)


def oval(p,r,color,power=1,n=24,m=12):
    x,y,z = p
    w,h,d = r
    sweep([[(x+w*sp(cos(b)*cos(a),power),y+h*sp(sin(b),power),z+d*sp(cos(b)*sin(a),power))
            for a in angles(n)] for b in [pi*(i/m-.5)*.986 for i in range(m+1)]],color)


def head():
    part('Neck',(0,1100,0))
    cyl((0,1188,0),Y,32,172,'Steel',3)
    cyl((0,1259,0),Y,43,42,'Iron',5)
    cyl((0,1246,0),Y,44,6,'Brass',1)
    part('Head',(0,1390,0),'Neck')
    # Superelliptic rings form the ceramic housing, recessed gasket and convex glass.
    def lens(rows,mat):
        sweep([[(w*sp(cos(a),.78),1390+h*sp(sin(a),.78),z) for a in angles(48)]
               for z,w,h in rows],mat)
    lens([(124,74,29),(116,141,64),(94,183,98),(66,207,118),(30,219,128),
          (0,222,130),(-36,218,127),(-67,207,117),(-89,192,103),
          (-104,178,88),(-110,169,80),(-111,162,75)],'Cream')
    lens([(-108,166,77),(-112,165,76),(-115,160,71),(-115,155,67)],'Bronze')
    lens([(-112,159,71),(-116,156,69),(-121,146,64),(-126,126,54),
          (-132,85,40),(-135,43,22)],'Glass')
    for s in (-1,1):
        cyl((s*217,1390,0),X,57,18,'Bronze',3,32)
        cyl((s*229,1390,0),X,52,29,'Brass',6,36)
        cyl((s*243,1390,0),X,41,3,'Gold',1,32)
        oval((s*71,1390,-131),(25,40,8),'Eye',.92)


def wheels():
    for s,side in [(-1,'R'),(1,'L')]:
        part('Wheel'+side,(s*282,133,0))
        p = (s*282,133,0)
        lathe(p,X,[(-41,102),(-41,120),(-36,129),(-30,133),(-16,133),(-14,129),
                   (-11,133),(11,133),(14,129),(16,133),(30,133),(36,129),
                   (41,120),(41,102)],'Rubber',n=48)
        for t,r,l,c in [(41,97,8,'Iron'),(46,76,10,'Bronze'),(51,69,12,'Cream'),
                        (57,34,8,'Brass'),(62,19,6,'Iron')]:
            cyl((s*(282+t),133,0),X,r,l,c,2,32)
    part('Chassis')
    box((0,60,0),(465,22,305),'Rubber',12,14)
    for s in (-1,1):
        cyl((s*236,133,0),X,64,38,'Steel',3)
        # Small free rollers under the front and rear edges support the extended load.
        for z in (-143,143):
            cyl((s*147,29,z),X,29,38,'Rubber',5)
            cyl((s*147,29,z),X,14,47,'Steel',2)
        # Fender arch, open at both ends, clears the entire tyre.
        rings=[]
        for x,ro in [(222,188),(241,194),(268,190),(292,182),(317,168),(330,151)]:
            arcs = [radians(24+i*119/22) for i in range(23)]
            rings.append([(s*x,133+r*sin(a),r*cos(a)) for r,aa in
                          [(ro,arcs),(143,arcs[::-1])] for a in aa])
        sweep(rings,'Wine',3)

# y, side radius, visible panel half-width, front, back. The belt and the
# diagonal fasteners can leave through the opening without scaling the drive.
base = [(63,221,213,153,155),(70,235,220,182,179),(90,238,220,199,190),
        (202,238,220,208,198),(270,242,220,204,194),(301,271,220,196,187),
        (324,278,220,188,180),(360,262,220,178,174),(392,242,220,170,164),
        (420,231,219,164,158)]
vest = [(423,229,215,164,158),(451,215,189,161,152),(510,191,152,155,144),
        (590,163,126,149,132),(675,143,107,144,121),(743,139,106,145,122),
        (807,144,110,148,125),(886,161,122,151,132),(951,183,137,151,139),
        (1004,179,140,147,136),(1045,151,125,138,124),(1083,104,87,105,105)]


def bow_y(y,t):
    return y-max(0,(y-886))*(1-abs(t)**1.15)*.675


def skin(row,t,offset=0,cut=False):
    y,w,a,d,b = row
    if cut:
        if y==423:
            y,w,a,d = 444,220,194,163
        if y>886:
            d += (151-d)*(1-abs(t))
        y=bow_y(y,t)
    return (a*t,y,-d+(d*.245)*t*t+offset)


def shell(rows):
    # U-shaped fixed back, solid lip and a dark bed for the mechanism.
    rings=[]
    for y,w,a,d,b in rows:
        start = -d*.755
        right=[(a,start),(a+(w-a)*.72,start*.72),(w,start*.25),
               (w,22),(.94*w,b*.58),(.76*w,b*.86),(.48*w,b*.97),(0,b)]
        inside=[(a-2,start),(a-2,b*.59),(a-8,b*.69),(a-22,b*.75),(0,b*.75)]
        path=right+[(-x,z) for x,z in right[-2::-1]]+[(-x,z) for x,z in inside]
        path+=inside[-2::-1]
        rings.append([(x,y,z) for x,z in path])
    sweep(rings,'Wine',1)
    sweep([[(s*(a-3),y,k*b) for s,k in [(-1,.575),(1,.575),(1,.615),(-1,.615)]]
           for y,w,a,d,b in rows],'Shadow')


def cover(rows,cut=False):
    ts = [i/12 for i in range(-12,13)]
    sweep([[skin(row,t,d,cut) for d,arr in [(0,ts),(9,ts[::-1])] for t in arr]
           for row in rows],'Wine',1.6)
    for y in ([687,788] if cut else [148]):
        for x in ([0] if cut else [-143,143]):
            z = (-145 if y==687 else -147) if cut else -182
            lathe((x,y,z),Z,[(-3,7),(-3,15),(5,15),(5,7)],'Bronze',True,20)
            cyl((x,y,z),Z,7,5,'Shadow',1,16)
    for t in (-.97,.97):
        curve([skin(row,t,-.3,cut) for row in rows],1.45,'Deep',6)


def button(name,center):
    x,y,z = center
    part(name,center)
    cyl((x,y,z+2),Z,32,10,'Bronze',2,30)
    lathe((x,y,z),Z,[(-15,20),(-14,25),(-10,29),(-4,30),(0,29)],'Brass')
    rod((x-17,y-17,z-15),(x+17,y+17,z-15),3.7,'Shadow',1,10)
    cyl((x,y,z+8),Z,8,12,'Steel',1,12)


def torso():
    part('Hull',parent=None)
    shell(base)
    shell(vest)
    # Permanent collar and bow, independent of the removable waistcoat.
    cyl((0,1081,0),Y,91,40,'Cream',7,40)
    cyl((0,1103,0),Y,62,28,'Iron',4)
    cyl((0,1118,0),Y,57,5,'Brass',1)
    sweep([[(s*w,y,z) for s,z in [(-1,-d),(1,-d),(1,0),(-1,0)]]
           for w,y,d in [(7,951,139),(54,1009,137),(93,1063,118),(84,1095,95)]],'Cream',4)
    for s in (-1,1):
        cyl((s*180,995,0),X,68,29,'Bronze',5)
        oval((s*199,995,0),(43,74,70),'Cream')
        sweep([[(s*x,1031+h*sp(sin(a),.54),-144+w*sp(cos(a),.62)) for a in angles(18)]
               for x,h,w in [(8,14,12),(45,31,21),(62,34,20),(69,31,16),(71,25,10)]],'Shadow')
        oval((s*32,1031,-164),(16,4,3),'Iron',1,12,6)
        box((s*56,778,132),(26,188,24),'Rubber',8,11)
    box((0,1031,-151),(38,38,41),'Rubber',9,10)
    for y in [960,982,1004]:
        box((0,y,137),(114,11,10),'Shadow',2,5)
    for y in [665,766]:
        cyl((0,y,17),Z,17,187,'Iron',2)
        cyl((0,y,-104),Z,12,65,'Brass',1)
    part('Vest',(0,720,-146))
    cover(vest,True)
    curve([skin(vest[-1],i/12,-1,True) for i in range(-12,13)],2,'Bronze')
    curve([(-1,953,-153),(-39,885,-149),(-40,807,-146),(-40,743,-143),
           (-40,675,-140),(-40,633,-144),(-14,612,-149)],2,'Deep')
    part('Skirt',(0,240,-202))
    cover(base)
    for y,w,a,d,b in [base[1],base[-1]]:
        row=(y,w,a,d,b)
        curve([skin(row,i/16,-2) for i in range(-16,17)],4,'Brass')
    # Waist band stays divided at the service seams.
    part('Band')
    sections=[]
    for y,e,w,d in [(401,220,243,172),(406,220,245,175),(438,203,230,168),(442,201,225,164)]:
        side=[(e,-.75*d),(w,-.5*d),(w+4,10),(.946*w,.59*d),(.76*w,.88*d),(.48*w,d)]
        section=side+[(0,d*1.035)]+[(-x,z) for x,z in reversed(side)]
        section.extend([(-e+4,-.7*d),(-e+4,.58*d),(-.57*w,.86*d),
                        (.57*w,.86*d),(e-4,.58*d),(e-4,-.7*d)])
        sections.append([(x,y,z) for x,z in section])
    sweep(sections,'Brass',1)
    part('Sash',(0,420,-168),'Skirt')
    ts=[i/18 for i in range(-18,19)]
    sweep([[(a*t,y,-d-4+d*.241*t*t+off) for off,arr in [(0,ts),(9,ts[::-1])] for t in arr]
           for y,a,d in [(401,219,174),(406,220,177),(438,200,171),(442,197,166)]],'Brass',1)
    button('StudTop',(0,788,-153))
    button('StudLow',(0,687,-152))
    button('StudR',(-143,148,-190))
    button('StudL',(143,148,-190))


def arms():
    for s,side in [(-1,'R'),(1,'L')]:
        x=s*210
        part('Upper'+side,(x,995,0))
        cyl((x,868,0),Y,26,202,'Brass',5)
        for y in (794,921):
            cyl((x,y,0),Y,29,16,'Bronze',2)
            cyl((x,y+6,0),Y,30,5,'Gold',1)
        part('Lower'+side,(x,745,0),'Upper'+side)
        oval((x,745,0),(43,43,41),'Brass')
        cyl((x,745,-33),Z,32,22,'Bronze',4)
        cyl((x,745,-45),Z,22,11,'Steel',4)
        cyl((x,745,-51),Z,8,3,'Iron',1)
        if s<0:
            cyl((x,745,33),Z,32,22,'Bronze',4)
            cyl((x,745,45),Z,22,11,'Steel',4)
            cyl((x,745,51),Z,8,3,'Iron',1)
        if s<0:
            cyl((x,630,0),Y,25,163,'Brass',4)
            cyl((x,544,0),Y,17,37,'Bronze',3)
        else:
            cyl((x,624,0),Y,25,216,'Cream',4)
        for y in [559 if s<0 else 539,699]:
            cyl((x,y,0),Y,26,14,'Iron' if s>0 else 'Bronze',3)
        part('Hand'+side,(x,495,0),'Lower'+side)
        if s<0:
            lathe((x,495,0),Y,[(-23,21),(-23,42),(-19,48),(13,48),(20,43),(20,21)],'Bronze',True)
            lathe((x,495,0),Y,[(-13,45),(-13,49),(10,49),(10,45)],'Brass',True)
            box((x,495,-49),(11,23,4),'Cream',1)
        else:
            oval((x,495,0),(39,42,33),'Iron')
            cyl((x,495,-31),Z,17,10,'Steel',2)
            for sign,name in [(-1,'Inner'),(1,'Outer')]:
                part(name,(x+sign*23,478,0),'HandL')
                pts=[(x+sign*w,495-y,0) for w,y in
                     [(18,19),(32,38),(39,57),(41,79),(37,97),(27,113),(19,120)]]
                curve(pts,17,'Cream',14)
                oval(pts[-1],(17,17,17),'Cream',1,12,6)


def service():
    part('Tray',(0,0,0))
    lathe((0,0,0),Y,[(2,165),(2,202),(5,208),(11,210),(38,210),(42,207),
                       (42,201),(39,199),(16,199),(12,193),(11,170)],'Brass',n=64)
    lathe((0,0,0),Y,[(38,199),(38,211),(43,211),(44,207),(44,200)],'Gold',True,n=64)
    cyl((0,0,0),Y,45,14,'Bronze',3)
    cyl((0,-23,0),Y,19,41,'Steel',3)
    box((0,-1,-45),(10,10,5),'Bone',1)
    for x,z in [(-74,-42),(73,65)]:
        lathe((x,11.3,z),Y,[(-1,47),(.25,47),(.25,49),(-1,49)],'Bronze',True)
    part('Cup',(0,11,0),'Tray')
    lathe((0,11,0),Y,[(0,42),(4,51),(17,60),(45,71),(95,79),(100,76),(100,71),(89,70),(18,51)],'Bone')
    lathe((0,11,0),Y,[(89,77),(89,79),(94,79),(94,77)],'Brass',True)
    cyl((0,94,0),Y,70,4,'Tea',1,40)
    curve([(69+48*sin(pi*i/14),66+34*cos(pi*i/14),0) for i in range(15)],9,'Cream')
    part('Meal',(0,11,0),'Tray')
    lathe((0,11,0),Y,[(0,96),(4,103),(17,133),(34,166),(38,168),(41,164),(37,149),(15,103)],'Bone',n=48)
    lathe((0,11,0),Y,[(40,158),(42,158),(42,164),(40,164)],'Mint',True,48)
    oval((25,51,0),(81,32,71),'Bronze',.9)
    for i in range(5):
        a = -1+i*.52
        oval((-82*cos(a),52,85*sin(a)),(28,28,28),'Olive' if i%2==0 else 'Coral',1,16,8)

def transmission():
    # The belt runs at z=-88. Match tangent points rather than burying
    # the two long straight runs in the pulleys. Separate stable pivot per axle.
    for name,y,r in [('High',875,67.5),('Low',231,45)]:
        part(name,(25,y,-88))
        lathe((25,y,-88),Z,[(-15,16),(-15,r-3),(-13,r+1),(-11,r+1),(-10,r),
                             (10,r),(11,r+1),(14,r+1),(15,r-4),(15,16)],'Brass',True,44)
        lathe((25,y,-88),Z,[(-19,16),(-19,20),(-16,22),(-14,22),(-14,16)],'Gold',True)
        lathe((25,y,-88),Z,[(-16,r-7),(-16,r-5),(-14,r-5),(-14,r-7)],'Bronze',True)
        for i in [0,.14,.28] if name=='High' else [0]:
            rod((25+(r-19)*cos(i),y+(r-19)*sin(i),-103),
                (25+(r-6)*cos(i),y+(r-6)*sin(i),-103),2,'Bone',n=8)
    part('Spine')
    cyl((25,875,-7),Z,14.7,212,'Steel',3)
    cyl((25,875,20),Z,39,128,'Iron',3)
    rod((25,875,32),(-133,995,32),26,'Steel')
    cyl((-144,995,32),X,27,59,'Iron')
    for s in [-1,1]:
        box((s*167,246,94),(52,296,16),'Iron',3,12)
        box((s*71,514,81),(42,56,22),'Iron',2,6)
    part('Belt',(25,553,-88))
    a=math.asin(22.5/644)
    outline_pts=[]
    for y,r,start,end in [(875,67.5,-a,pi+a),(231,45,pi+a,2*pi-a)]:
        for i in range(29):
            t=start+i*(end-start)/28
            outline_pts.append([(25+radius*cos(t),y+radius*sin(t),z) for radius,z in
                                [(r+1.6,-98),(r+9,-98),(r+9,-78),(r+1.6,-78)]])
    sweep(outline_pts,'Rubber',closed=True)
    part('Tension',(99,596,-48))
    cyl((99,596,5),Z,10,145,'Steel',1)
    rod((99,596,-57),(69.7,643,-57),14,'Brass',2)
    cyl((69.7,643,-88),Z,14,50,'Brass',2)
    cyl((69.7,643,-88),Z,15,21,'Iron',2)
    cyl((69.7,643,-111),Z,12,9,'Gold',2)
    import gearbox
    gearbox.build(sys.modules[__name__])
    part('Grommet')
    cyl((-221,119,-112),X,14,18,'Iron',2)
    cyl((-213,119,-112),X,11,6,'Rubber',1)
    part('Lead',(-155,200,-90),'Plug')
    curve([(-155,200,-89),(-155,200,-113),(-161,198,-130),(-179,187,-137),
           (-197,170,-136),(-212,142,-126),(-218,119,-112)],6,'Rubber')


def finish():
    objects = {}
    for name,meshes in parts.items():
        bm = bmesh.new()
        mats=[]
        for data in meshes:
            mat=data.materials[0]
            if mat not in mats:
                mats.append(mat)
            for f in data.polygons:
                f.material_index=mats.index(mat)
            bm.from_mesh(data)
            bpy.data.meshes.remove(data)
        bmesh.ops.translate(bm,verts=list(bm.verts),vec=-pivots[name])
        if any(not e.is_manifold for e in bm.edges):
            raise ValueError('Open edge in '+name)
        data=bpy.data.meshes.new(name)
        for mat in mats:
            data.materials.append(mat)
        bm.to_mesh(data)
        bm.free()
        data.update()
        obj=objects[name]=bpy.data.objects.new(name,data)
        group.objects.link(obj)
        obj.location=pivots[name]
        obj.select_set(True)
        bpy.context.view_layer.objects.active=obj
        mod=obj.modifiers.new('Weighted highlights','WEIGHTED_NORMAL')
        mod.keep_sharp=True
        mod.weight=22
        bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.context.view_layer.update()
    export.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(export),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
                             apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
                             bake_space_transform=True,mesh_smooth_type='FACE',
                             bake_anim=False,add_leaf_bones=False,path_mode='AUTO')
    for name,obj in objects.items():
        parent=parents[name]
        if parent:
            obj.parent=objects[parent]
            obj.location=pivots[name]-pivots[parent]
        obj.select_set(False)
    # Analytical two-link elbows. The right socket remains plumb under the tray.
    for side,wrist,pole in [('R',(-438,1038,-148),(-.63,-1,.16)),('L',(78,600,-222),(1,0,0))]:
        base=pivots['Upper'+side]
        end=point(wrist)
        d=end-base
        axis=d.normalized()
        hint=point(pole)
        elbow=base+d*.5+(hint-axis*hint.dot(axis)).normalized()*sqrt(.25**2-d.length_squared*.25)
        u=Vector((0,0,-1)).rotation_difference(elbow-base)
        l=Vector((0,0,-1)).rotation_difference(end-elbow)
        objects['Upper'+side].rotation_euler=u.to_euler()
        objects['Lower'+side].rotation_euler=(u.inverted()@l).to_euler()
        hand=Quaternion((0,1,0),radians(-78 if side=='L' else 0))
        objects['Hand'+side].rotation_euler=(l.inverted()@hand).to_euler()
    objects['Head'].rotation_euler.y=radians(16)
    objects['Tray'].parent=objects['HandR']
    objects['Tray'].location=point((0,31,0))
    objects['Meal'].hide_set(True)
    objects['Meal'].hide_render=True
    bpy.context.view_layer.update()
    for area in bpy.context.screen.areas if bpy.context.screen else ():
        if area.type == 'VIEW_3D':
            view=area.spaces.active
            view.region_3d.view_location=(.14,0,.76)
            view.region_3d.view_rotation=Vector((-.24,-1,-.12)).to_track_quat('-Z','Y')
            view.region_3d.view_distance=2.55
            view.shading.color_type='MATERIAL'
            view.overlay.show_overlays=False
    source.parent.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    print('Bob:',len(objects),'parts,',sum(len(o.data.loop_triangles) for o in objects.values()),'triangles')


torso()
head()
wheels()
arms()
service()
transmission()
finish()
