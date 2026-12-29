"""C-07 harbour, built in metres. Blender 5.3:
blender -b -t 4 --factory-startup --python-exit-code 1 --python ArtSource/Harbor/harbor.py

The lighthouse origin is mean water level. The pier origin is its threshold
at the factory wall. Each is a single draw with UV0 in metres, UV1 surface
type / seeded tonal variation, vertex RGB linear albedo, pier alpha contact shading. Optional
-- --review <folder> saves the editable scene for checking outside Assets.
Use -- --pier-only or -- --station-only to export either asset independently.
"""
from math import cos, sin, tau, pi
from pathlib import Path
import random
import sys
from runpy import run_path

import bmesh
import bpy
from mathutils import Vector, Matrix

OUT = Path(__file__).resolve().parents[2] / "Assets/_Project/Resources/HarborModels"
OUT.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
rnd = random.Random(12597)
j = rnd.uniform
V = Vector
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
ORIGIN = V((0, 0, 0))
I = Matrix.Identity(3)

# Helpers use Unity's XYZ so points can be checked against CoastalWorkshopBuilder.
def blender(p):
    return (-p.x, -p.z, p.y)


def ray(a):
    return V((sin(a), 0, -cos(a)))


def rot(a, axis='Y'):
    return Matrix.Rotation(a, 3, axis)


def paint(rgb, kind=0):
    return (tuple((c/255)**2.2 for c in bytes.fromhex(rgb)), kind)


# Surface classes match HarborSurface.shader.
ivory, stripe, saffron = paint("e7d6b4"), paint("a8402d"), paint("f4aa34")
grey, oxide, steel = paint("575451", 1), paint("854332", 1), paint("384247", 1)
lip, bolt, seal = paint("62696a", 1), paint("938574", 1), paint("211f20", 3)
stone, screed, rock = paint("756458", 3), paint("b39d85", 3), paint("484246", 3)
plaster, panel = paint("bda678", 3), paint("536865")
timber, tar, oak = paint("937864", 2), paint("534237", 2), paint("967153", 2)
window, lens, spare = paint("574231", 4), paint("263441", 5), paint("495669", 5)
roof = paint("964237")
material = bpy.data.materials.new("Harbour paint")
material.diffuse_color = (.43, .35, .28, 1)
models = []


class Kit:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.paints = []
        self.pos = ORIGIN
        self.rot = I

    def add(self, points, faces, color, edge=0, variance=.105):
        # Parts keep their own edge radii, measured after nonuniform scaling.
        bm = self.bm
        verts = [bm.verts.new(blender(self.pos + self.rot @ p)) for p in points]
        polys = [bm.faces.new([verts[n] for n in ids]) for ids in faces]
        bmesh.ops.recalc_face_normals(bm, faces=polys)
        index = len(self.paints)
        self.paints.append((*color, j(1-variance, 1+variance)))
        for f in polys:
            f.material_index = index
        if edge:
            edges = list({e for f in polys for e in f.edges if e.calc_face_angle() > .42})
            if edges:
                bmesh.ops.bevel(bm, geom=edges, offset=edge, segments=1, affect='EDGES',
                                clamp_overlap=True, material=index)

    def finish(self):
        bm = self.bm
        bmesh.ops.triangulate(bm, faces=list(bm.faces), quad_method='BEAUTY',
                              ngon_method='BEAUTY')
        bm.normal_update()
        assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
        assert all(f.calc_area() > 1e-9 for f in bm.faces)
        assert len(bm.faces) < 45000, len(bm.faces)
        # Dominant-axis projection keeps grain stable across each board and
        # guarantees non-zero texture area on chamfers and damaged edges.
        uv = bm.loops.layers.uv.new('Surface')
        style = bm.loops.layers.uv.new('Finish')
        colors = bm.loops.layers.float_color.new('Albedo')
        occlusion = pier_occlusion(bm) if self.name == "PassengerPier" else {}
        for f in bm.faces:
            rgb, kind, shade = self.paints[f.material_index]
            f.material_index = 0
            k = max(range(3), key=lambda i: abs(f.normal[i]))
            for loop in f.loops:
                x, z, y = loop.vert.co
                loop[uv].uv = ((-z, y), (-x, y), (-x, -z))[k]
                loop[style].uv = (kind, shade)
                loop[colors] = (*rgb, occlusion.get(loop.vert, 1))
        mesh = bpy.data.meshes.new(self.name)
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(material)
        mesh.update()
        assert not mesh.validate(verbose=True)
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(ob)
        bpy.context.view_layer.update()
        print(f'{self.name}: {len(mesh.polygons)} triangles, {len(mesh.vertices)} vertices, '
              f'{len(self.paints)} components, {tuple(round(n,3) for n in ob.dimensions)}')
        models.append(ob)


def loft(rings, color, edge=0, loop=False):
    n = len(rings[0])
    m = len(rings)
    faces = [] if loop else [list(range(n)), list(range((m-1)*n, m*n))]
    for i in range(m if loop else m-1):
        a, b = i*n, (i+1) % m*n
        for k in range(n):
            h = (k+1) % n
            faces.append([a+k, a+h, b+h, b+k])
    kit.add([v for ring in rings for v in ring], faces, color, edge)


def box(c, d, color, edge=0, turn=I):
    x, y, z = (v/2 for v in d)
    loft([[V(c) + turn @ V((a,b,h)) for a,b in ((-x,-y),(x,-y),(x,y),(-x,y))]
          for h in (-z,z)], color, edge)


def rod(a, b, r, color, n=7, r2=None, edge=0, *, toe_y=None):
    a,b = V(a),V(b)
    v=(b-a).normalized()
    u=v.cross(X if abs(v.x)<.8 else Z).normalized()
    w=v.cross(u)
    rings = [[c + rad*(u*cos(i*tau/n) + w*sin(i*tau/n)) for i in range(n)]
             for c,rad in ((a,r),(b,r if r2 is None else r2))]
    if toe_y is not None:
        # Extend each side of the taper, preserving the head and the rake.
        extra = (a.y - toe_y) / (b.y - a.y)
        rings[0] = [foot + (foot - head)*extra for foot, head in zip(*rings)]
    loft(rings, color, edge)


def beam(a, b, size, color, edge=0):
    a,b = V(a),V(b)
    turn = Z.rotation_difference((b-a).normalized()).to_matrix()
    box((a+b)*.5,(size,size,(b-a).length),color,edge,turn)


def arc(c, u, v, r, tube, color, n=16, m=5, limit=tau, start=0):
    # Circular roll-formed hoop or bent tube. No coincident caps at full turn.
    normal = u.cross(v).normalized()
    closed = limit == tau
    rings=[]
    for i in range(n if closed else n+1):
        a = start+limit*i/n
        side = cos(a)*u+sin(a)*v
        rings.append([V(c) + side*(r+tube*cos(tau*k/m)) + normal*(tube*sin(tau*k/m)) for k in range(m)])
    loft(rings,color,loop=closed)


def drum(c, profile, color, n=12, edge=0):
    loft([[V(c)+Y*h+ray((i+.5)*tau/n)*r for i in range(n)]
          for h,r in profile],color,edge)


def block(c, a, b, base, top, r, r2, depth, color, edge=0):
    loft([[V(c)+Y*y+ray(ang)*(radius-inset)
           for ang,inset in ((a,0),(b,0),(b,depth),(a,depth))]
          for y,radius in ((base,r),(top,r2))],color,edge)


def basalt(foot, width, depth, h, strike, tilt, tint):
    # Broad inclined caps break along the same joint set. Independent erosion
    # of the two shoulders keeps the wet band from looking like a cut prism.
    outline = []
    for k in range(9):
        a = (k+j(-.19,.19))*tau/9
        d = ray(a)
        outline.append((rot(strike) @ V((width*d.x,0,depth*d.z)), j(.89,1.07)))
    rings = []
    toe = -1.848+.009*len(kit.paints)
    for elevation, scale, spread in ((toe,1,0),(.16,.98,.08),(.58,.86,.137),
                                      (.88,.64,.16),(1,.38,.12)):
        ring = []
        for direction, rough in outline:
            p = direction * (rough*scale+j(-spread,spread))
            y = elevation if elevation<0 else h*elevation*(1+j(-.065,.065))+p.x*tilt
            ring.append(foot+p+Y*y+X*(max(0,elevation)*.17))
        rings.append(ring)
    loft(rings,tint)


def island():
    # Preserve the stair approach on the east side. The lower shelf is
    # exposed at ebb, while the high fractured ridge stays above the foam.
    basalt_grey = paint("4d4d51",3)
    for row in range(3):
        for i in range(19):
            t = i/18
            x = -13.08 + 23.35*t + j(-.33,.33)
            z = -3.93 + 3.98*row + j(-.7,.7)
            if (x+1.25)**2+z*z < 4.84**2 or (row==1 and 3.3<x<10.2):
                continue
            h = j(.61,1.52)*(.37+.63*sin(t*pi))
            if row == 0:
                # Taller slabs at the foot of the annex. The rocks break
                # away on the landing side, keeping the lower steps legible.
                if -10.3 < x < -7.3:
                    h *= 1.33
                elif 4.75 < x < 8.4:
                    h *= .48
            basalt(V((x,0,z)),j(1.12,1.95),j(1.48,2.07),h,
                   j(-.24,.35),j(.08,.26),rnd.choice((basalt_grey,rock,rock)))
    for i in range(16):
        x = -12.38+1.398*i+j(-.31,.31)
        z = j(-5.18,-4.67)-1.045*sin(i*pi/15)
        h = .47 if x>4.5 else (1.43 if i in (3,9) else .86)
        basalt(V((x,0,z)),j(.47,1.28),j(.59,1.09),j(.33,.8)*h,.32,.14,rock)
    base = V((-1.25,0,0))
    drum(base,[(-1,6.46),(1.94,6.03)],seal,28)
    for row in range(3):
        y = -.36+row*.76
        for i in range(28):
            a = (i+.5*row)*tau/28
            r = 6.66-.13*row
            block(base,a+.002,a+tau/28-.002,y,y+.74,r,r-.13,.65,stone,.032)
    drum(base,[(1.88,6.31),(2.28,6.28),(2.31,6.24)],screed,28)
    for i in range(28):
        a = (i+.24)*tau/28
        block(base,a+.0017,a+tau/28-.0017,1.886,2.306,6.51,6.46,.42,
              stone if i==26 else screed,.039 if i%5 else .063)
    # Projecting stair cheeks key into the circular stone plinth. Two
    # replacement treads are lighter and less worn than the lower flight.
    for i in range(12):
        h=2.12-.19*i
        box((5.26+i*.334,(h-1.49)*.5,-.38),(.331,h+1.49,2.28+j(-.065,.065)),
            screed if i in (1,4) else stone,.029 if i<6 else .046)
    for side in (-1,1):
        for i in range(3):
            box((5.33+1.3*i,.25-.31*i,-.38+side*1.098),(1.305,2.56-.42*i,.21),stone,.031)


def tower():
    island()
    drum(ORIGIN,[(2.278,2.94),(2.524,2.92)],grey,12,.033)
    for i in range(12):
        n = ray((i+.5)*tau/12)
        rod(n*2.8+Y*2.5,n*2.8+Y*2.58,.076,bolt,6)
    drum(ORIGIN,[(2.49,2.69),(10.87,1.972)],seal)
    # Five belts of pressed sheet. Corner bolts sit on the panel seams.
    for ring in range(5):
        y=2.51+ring*1.63
        r=2.74-ring*.14
        for side in range(12):
            a=(side-.5)*tau/12
            enamel = stripe if ring%2 else ivory
            # Narrower mill finish on two later replacement skins.
            if (ring,side) == (1,11):
                enamel=paint("a92f24")
            elif (ring,side) == (2,1):
                enamel=paint("eee1c9")
            block(ORIGIN,a+.002,a+tau/12-.002,y,y+1.615,r,r-.14,.14,enamel,.014)
            if side>4 and side<8:
                continue
            for h in (.11,.805,1.49):
                normal=ray(a+.037)
                p=normal*(r-h*.14/1.63-.035)+Y*(y+h)
                rod(p-normal*.04,p+normal*.054,.046,bolt,5)
    # Bracketed maintenance walk with an opening at the ladder.
    drum(ORIGIN,[(10.36,2.063),(10.81,2.17),(10.93,2.79),(11.12,2.79)],steel,12,.016)
    drum(ORIGIN,[(11.11,2.83),(11.19,2.83)],lip,12,.014)
    for i in range(12):
        a=(i+.5)*tau/12
        n=ray(a)
        beam(n*1.97+Y*10.28,n*2.68+Y*10.98,.14,grey,.018)
        rod(n*2.73+Y*11.14,n*2.73+Y*12.07,.046,steel)
        rod(n*2.73+Y*11.18,n*2.73+Y*11.32,.086,grey,8)
        rod(n*2.084+Y*10.054,n*2.084+Y*10.57,.121,steel,6)
        if i!=2:
            for h in (11.61,12.05):
                rod(n*2.73+Y*h,ray(a+tau/12-.006)*2.73+Y*h,.043,lip)
    # Lantern glazing, lead flashing and copper standing seams.
    drum(ORIGIN,[(11.16,1.88),(11.35,1.88)],grey)
    for i in range(12):
        a=(i-.5)*tau/12
        block(ORIGIN,a+.005,a+tau/12-.005,11.31,12.932,1.8,1.8,.09,spare if i==1 else lens)
        rod(ray(a)*1.8+Y*11.26,ray(a)*1.8+Y*12.961,.069,steel)
        rod(ray(a)*1.8+Y*11.32,ray(a)*1.8+Y*11.5,.102,grey,6)
    drum(ORIGIN,[(12.87,1.87),(12.99,2.02)],steel)
    drum(ORIGIN,[(12.93,2.062),(12.975,2.084)],lip)
    drum(ORIGIN,[(12.98,2.07),(13.14,1.98),(13.94,.17)],roof)
    for i in range(12):
        v=ray((i+.5)*tau/12)
        rod(v*2.01+Y*13.138,v*.145+Y*13.99,.029,oxide,5)
    drum(ORIGIN,[(13.85,.21),(14.03,.21),(14.05,.12),(14.294,.12)],grey,9)
    drum(ORIGIN,[(14.27,.16),(14.33,.158),(14.36,.097)],lip,9)
    # Cleated personnel hatch with protective flashing.
    box((-.21,3.32,-2.62),(1.13,2.06,.29),steel,.029)
    box((-.21,3.32,-2.77),(.95,1.93,.069),grey,.022)
    for y in (2.79,3.94):
        box((-.68,y,-2.818),(.16,.16,.061),bolt,.008)
        rod((-.692,y-.114,-2.848),(-.692,y+.122,-2.848),.048,steel)
    box((-.21,4.356,-2.714),(1.228,.066,.536),lip,.011,rot(-.131,'X'))
    box((-.21,2.412,-2.914),(1.219,.209,.469),stone,.028)
    rod((.056,3.38,-2.82),(.23,3.38,-2.82),.032,bolt)
    box((1.15,3.48,-2.39),(.58,.7,.46),saffron,.042)
    box((1.15,3.48,-2.625),(.509,.625,.058),saffron,.015)
    box((1.368,3.459,-2.661),(.049,.18,.041),grey)
    rod((1.15,3.79,-2.42),(1.15,7.01,-2.05),.047,saffron)
    rod((1.15,7.01,-2.05),(1.15,7.018,-1.832),.054,grey)
    for y in (4.16,5.32,6.51):
        p = V((1.15,y,-2.42+.115*(y-3.79)))
        rod(p,(1.15,y,-1.74),.046,steel)
        rod(p-Y*.044,p+Y*.048,.073,bolt)
    ladder()
    annex()

def ladder():
    # Offset the two flights so the climber can step sideways off the lower
    # flight. Keep the landing open above it and clear of the climbing cage.
    for y1,y2,x,z,turn in ((2.3,7.68,2.94,-1.21,.48),(6.63,12.08,2.939,0,0)):
        tangent=rot(turn) @ Z
        axis=rot(turn) @ X
        centre=V((x,0,z))
        for side in (-1,1):
            u=centre+tangent*(side*.289)
            rod(u+Y*y1,u+Y*y2,.054,saffron)
            for y in (y1+.42,y1+2.17,y2-1.44):
                p = u+Y*y
                rod(p,p-axis*1.28,.045,grey)
                rod(p-axis*.042,p+axis*.068,.072,lip,6)
        for k in range(15):
            p=centre+Y*(y1+.205+.293*k)
            rod(p-tangent*.299,p+tangent*.299,.039,saffron)
    # Half-round safety hoops return to the stiles. No bar across the exit.
    for h in (7.66,8.68,9.79,10.88,12.026):
        arc((3.24,h,0),X,Z,.428,.041,saffron,10,limit=pi,start=-pi/2)
        for side in (-1,1):
            rod((3.24,h,side*.428),(2.939,h,side*.289),.042,saffron,6)
    for a in (-1.39,0,1.39):
        n=V((cos(a),0,sin(a)))*.428
        rod(V((3.24,7.64,0))+n,V((3.24,12.047,0))+n,.031,saffron,5)
    for y in (11.62,12.05):
        for side in (-1,1):
            rod((2.637,y,.707*side),(2.939,y,.303*side),.046,lip)
    box((2.783,6.59,-.095),(1.83,.156,1.371),steel,.023)
    box((2.169,6.586,-1.267),(1.066,.157,1.085),steel,.019)
    for z in (-1.747,.485):
        beam((1.528,5.77,z),(3.573,6.56,z),.134,grey,.013)
        box((2.716,6.518,z),(1.949,.215,.14),steel,.015)
    box((3.674,6.572,-.631),(.135,.196,2.352),grey,.014)
    corners = [(1.897,-1.748),(3.687,-1.748),(3.687,.508),(2.178,.508)]
    for x,z in corners:
        rod((x,6.594,z),(x,7.637,z),.044,steel)
    for y in (7.103,7.61):
        for (x,z),(xx,zz) in zip(corners,corners[1:]):
            rod((x,y,z),(xx,y,zz),.041 if x==xx else .044,grey)


def annex():
    # The high end of the roof bears on a sloping gable, without leaving
    # daylight above the back wall. Small blocks show patch repairs.
    loft([[V((x,y,z)) for z,y in ((-1.906,2.259),(1.114,2.259),
                                  (1.114,4.632),(-1.906,4.145))]
          for x in (-6.56,-1.7)],plaster,.035)
    for x in (-6.49,-6.02,-5.51,-4.88,-4.29,-3.69,-3.02):
        box((x,2.462,-1.942),(.46,.32,.16),stone,.031)
    for y in (2.82,3.136,3.456,3.79,4.10):
        box((-6.432,y,-1.926),(j(.23,.46),.304,.088),stone,.019)
    box((-4.14,4.419,-.43),(5.17,.16,3.61),steel,.03,rot(-.162,'X'))
    box((-4.14,4.138,-2.21),(5.187,.153,.098),oxide,.016)
    for i in range(11):
        x=-6.60+i*.487
        rod((x,4.216,-2.20),(x,4.79,1.33),.04,oxide)
    box((-4.641,3.28,-1.973),(1.47,1.129,.225),oak,.028)
    box((-4.641,3.28,-2.098),(1.288,.962,.041),window)
    for x in (-4.852,-4.43):
        box((x,3.28,-2.122),(.047,1.004,.035),steel)
    box((-4.641,3.282,-2.142),(1.286,.048,.035),steel)
    for x in (-5.575,-3.707):
        box((x,3.28,-1.974),(.414,1.117,.154),tar,.016)
        for y in (2.954,3.61):
            box((x,y,-2.088),(.463,.067,.078),grey)
    box((-4.641,2.72,-2.038),(1.61,.12,.28),stone,.014)
    box((-4.641,3.869,-2.024),(1.626,.068,.326),lip,.012,rot(-.09,'X'))
    for x in (-5.318,-3.964):
        rod((x,2.775,-2.105),(x,3.827,-2.105),.045,grey)
    for y in (2.864,3.164,3.467):
        box((-6.108,y,-1.936),(.339,.269,.117),stone,.02)


def pier_occlusion(bm):
    """Bake local contact shading into vertex alpha without a lightmap atlas."""
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromBMesh(bm)
    # Equal solid angles on the sphere, projected against the vertex normal.
    rays = []
    for i in range(48):
        h = (i+.5)/24-1
        r = (1-h*h)**.5
        rays.append(V((r*cos(i*2.39996),r*sin(i*2.39996),h)))
    result = {}
    for vertex in bm.verts:
        n = vertex.normal
        src = vertex.co + .007*n
        shadow = 0
        for d in rays:
            cosine = n.dot(d)
            if cosine <= 0:
                continue
            dist = tree.ray_cast(src,d,1.55)[3]
            if dist is not None:
                shadow += cosine*(1-dist/1.55)**2
        result[vertex] = 1-.62*min(1,shadow/12)
    return result


def pier():
    # The caisson terminates at the true plane of the factory. The recessed
    # walls and floor inside the lip belong to CoastArchitecture.PierLobby.
    curb = paint("565962", 3)
    box((0,-3.62,3.36),(6.99,6.54,6.80),paint("4c5058",3),.052)
    for i in range(4):
        z=.773+1.72*i if i else .814
        length=1.709 if i else 1.628
        box((0,-.1925,z),(7.244,.385,length),paint("65676e",3),.014)
        for s in (-1,1):
            box((s*3.477,-1.838,z),(.171,3.076,length),curb,.018)
    run_path(str(Path(__file__).with_name("pier_gate.py")), init_globals=globals())["factory_gate"]()
    pier_bents()
    pier_deck()
    # Inspection strip over the joint. The ferrules are set flush with the
    # thin ramp; the steel bears on both the timber and the coping.
    box((0,.002,6.795),(7.107,.046,.352),grey,.011)
    for i in range(16):
        for dz in (-.105,.105):
            x=-3.33+i*.444
            rod((x,.019,6.795+dz),(x,.034,6.795+dz),.033,bolt,7)
    for i in range(11):
        z=.108+1.903*i
        rod((3.363,-.073,z),(3.363,1.034,z),.049,steel,8)
        rod((3.363,-.032,z),(3.363,.076,z),.117,oxide,8,.092)
        for y in (.484,1.008):
            rod((3.363,y-.063,z),(3.363,y+.062,z),.067,grey,8)
    for y in (.484,1.008):
        rod((3.363,y,.006),(3.363,y,19.219),.045,lip,8)
    # Each subassembly receives the same mesh builder and world-space axes.
    # Keep local variables (and changes to either file) out of the other.
    for module, parts in (("pier_shelter", ("canopy", "bench")), ("pier_iron", ("fittings",))):
        library = run_path(str(Path(__file__).with_name(module + ".py")), init_globals=globals())
        for part in parts:
            library[part]()


def pier_bents():
    # Pile caps take the five longitudinal stringers. Cross braces lap on
    # opposite sides of each timber; through bolts secure the ends.
    tarred = paint("574437", 2)
    collar = paint("554f48", 1)
    toe = -6.90  # 68 cm into TideShore.Floor even at the deepest point.
    for x in (-3.063,-1.535,0,1.535,3.063):
        box((x,-.354,13.38),(.265,.319,13.464),tar,.019)
    for i in range(7):
        z=7.197+i*2.114
        box((0,-.634,z),(6.89,.264,.349),tarred,.024)
        for s in (-1,1):
            x=3.063*s
            rod((x,-3.257,z),(x,-.719,z),.245,tarred,12,.219,toe_y=toe)
            # Rolled shoe wraps the end grain on the sea face.
            box((s*3.438,-.628,z),(.073,.293,.381),collar)
            for dz in (-.092,.092):
                rod((3.452*s,-.632,z+dz),(3.506*s,-.632,z+dz),.042,bolt,6)
            rod((x,-.911,z),(x,-.78,z),.238,collar,12)
            for y in (-.933,-1.749):
                rod((s*3.185,y,z),(s*3.425,y,z),.054,oxide,8)
                rod((s*3.412,y,z),(s*3.467,y,z),.036,bolt,6)
            if i<6:
                for facing in (-1,1):
                    u=x+facing*.233
                    beam((u,-1.328+.472*facing,z-.081),
                         (u,-1.328-.472*facing,z+2.195),.155,tar,.011)
    # Two broken double piles, strapped above the tide. One leans away
    # from the other. Water remains visible between these and the header.
    for index,z in enumerate((21.864,23.246)):
        for side in (-1,1):
            centre=V((-3.254-.099*side,0,z+.264*side))
            height=.045-.053*index+j(-.071,.048)
            head=centre+height*Y
            foot=centre+V((-.019*side,-3.23,-.08))
            # Split heartwood and ragged end grain, not sawn-off cylinders.
            rings=[[],[],[],[]]
            for k in range(12):
                d=ray(k*tau/12)
                rings[0].append(head+(foot-head)*((toe-height)/(foot.y-height))+d*.259)
                rings[1].append(head+d*.209-.18*Y)
                rings[2].append(head+d*j(.183,.212)+Y*j(-.055,.043))
                rings[3].append(head+d*j(.06,.156)+Y*j(-.067,.093))
            loft(rings,tarred)
            rod(head-.30*Y,head-.181*Y,.228,collar,12)
        beam((-3.334,-.349,z-.478),(-3.656,-.349,z+.373),.111,collar,.009)
        for s in (-1,1):
            x=-3.254-.099*s
            rod((x-.047,-.345,z+.264*s),(x-.327,-.345,z+.164*s),.044,bolt,7)


def pier_deck():
    edge = paint("c58b39", 8)
    repairs = {7: "907960", 8: "89725e", 25: "69625b", 32: "8a7c6a"}
    # The dry side of each timber shrinks across the grain. Keep the ends
    # seated on both bolt lines and let only the unsupported spans sag.
    def cupped_board(i, x0, x1, z, top, color):
        cup = .007 + .005*cos(2.7*i)
        twist = .008*sin(1.65*i)
        rings = []
        for x in (x0,x0+.014,-3.063,-2.31,-1.535,0,.768,1.535,3.063,x1-.014,x1):
            bevel = .014 if x in (x0,x1) else 0
            sag = .009+.007*sin(2.78*i+x) if x in (-2.31,.768) else 0
            roll = twist*sin(x*1.16+i)
            # Let the weathered stripe wrap over the left end without a gap.
            u = min(1,(x-x0)*3,(x1-x)*3)
            section = [(-.14,-.196),(-.151,-.185),(-.151,-.012),
                       (-.139,0),(.015,-max(.0015,cup*u)),(.139,0),
                       (.151,-.012),(.151,-.185),(.14,-.196)]
            rings.append([V((x,top+h-sag+roll*u*d/.151+(-bevel if h>-.1 else bevel),z+d))
                          for d,h in section])
        loft(rings,color)

    # Each tuple describes the centre and reach of a split running with
    # the grain, plus the chipped corner on the remaining tongue. The last
    # three planks have lost different amounts at the opposite end as well.
    splits = {18:(-.074,.168,.042), 31:(.041,.253,.029), 39:(.069,.205,.096),
              40:(-.049,.271,.069), 41:(.087,.155,.024), 42:(-.024,.389,.212)}
    def broken_board(i, x0, x1, z, top, color):
        cut,depth,chip = splits[i]
        rings = []
        for d,loss in ((-.151,chip),(-.138,chip*.84),(-.106,.008),
                       (cut-.019,.017),(cut-.005,depth),(cut+.012,.032),
                       (.124,chip*.39),(.138,chip*.89),(.151,chip)):
            left = x0+loss
            right = x1-(.012+.71*chip*(1+sin(41*d+i)) if i>=40 else 0)
            y = top-(.013 if abs(d)>.14 else 0)
            # Ease the corners on the upper face. Vary the length of the
            # bottom fibres so that the exposed split is raked, not vertical.
            rings.append([V((x,h,z+d)) for x,h in (
                (left-.12*loss,top-.196),(left,y-.024-.19*loss),
                (left+.018,y),(right-.016,y),(right,y-.017),(right+.006,top-.196))])
        loft(rings,color)

    # Ochre paint is confined to the wearing edge of each plank. The nail
    # heads follow the two outside stringers. Keep daylight between boards.
    driftwood = paint('756c64',2)
    boards = paint('82776e',2)
    for i in range(43):
        z=6.969+i*.311
        x0=-3.55+j(-.025,.025)
        x1=3.55+j(-.03,.03)
        if i>=40:
            x0+=(.13,.39,1.36)[i-40]
            x1-=(.18,.81,2.55)[i-40]
        top=j(-.015,-.006)
        color=driftwood if i%11 in (0,3,8) else boards
        if i in splits:
            broken_board(i,x0,x1,z,top,color)
        elif i in (1,5,9,14,15,20,24,28,34,37):
            cupped_board(i,x0,x1,z,top,color)
        else:
            if i in repairs:
                color=paint(repairs[i],2)
            box(((x0+x1)*.5,top-.098,z),(x1-x0,.196,.302),color,.011)
        if i<40 and i not in (6,18,31,32,39):
            width=j(.104,.148)
            box((x0+width*.5-.008,top-.042,z+j(-.007,.007)),
                (width,.091,j(.228,.28)),edge)
        for x in (-3.063,3.063):
            if x0+.07<x<x1-.07:
                if i in repairs:
                    # Refasten to sound wood on either side of the old hole.
                    rod((x,top-.024,z-.071),(x,top+.009,z-.071),.024,steel,6)
                    state=rnd.getstate()
                    rod((x,top-.024,z+.071),(x,top+.009,z+.071),.024,steel,6)
                    rnd.setstate(state)  # Preserve subsequent timber lengths.
                else:
                    rod((x,top-.024,z),(x,top+.007,z),.027,grey,6)
    # The transverse decking stops short. Narrow stringer fragments and
    # torn fibres are still caught beneath the cap. Vary their rake and split.
    for x,z,rake,length in ((-3.065,19.68,.88,1.47),(-2.81,19.632,.63,1.36),
                            (-1.535,19.82,.89,1.34),(-1.32,19.78,.44,1.573),
                            (0,19.81,.21,1.27),(1.535,19.84,.72,1.42),
                            (3.063,19.56,.55,1.48)):
        origin=V((x,-.274,z))
        axis=rot((-.11 if x<0 else .084)+x*.017) @ rot(rake,'X')
        w=j(.111,.153)
        for side in (-1,1):
            rings=[]
            for h in (0,length*.687,length):
                rings.append([origin+axis@V((side*(w*.49+a),b,h if h<length else h+j(-.189,.121)))
                              for a,b in ((-w*.50,-.063),(w*.50,-.063),(w*.50,.063),(-w*.50,.063))])
            loft(rings,tar if side<0 else timber)
    # Shattered end of the near board, still pinned at the last spike.
    for i,(z,angle) in enumerate(((19.614,1.09),(19.827,.693),(20.024,.888))):
        start=V((-3.124,-.14,z))
        line=rot(-angle,'Y') @ rot(.52+i*.147,'X')
        for u in (-.059,.059):
            length=1.08+.14*i+j(-.117,.117)
            loft([[start+line@V((u+a,b,t if t==0 else t+j(-.164,.079)))
                   for a,b in ((-.061,-.066),(.061,-.066),(.061,.066),(-.061,.066))]
                  for t in (0,length)],timber)


for name, build in [('SignalStation', tower), ('PassengerPier', pier)]:
    if name == 'PassengerPier':
        # Freeze the original pier stream at its legacy 32-bit offset. New
        # station parts must never alter pier boards, repairs or wear.
        rnd.seed(12597)
        rnd.getrandbits(3697*32)
    kit=Kit(name)
    build()
    kit.finish()

if '--' in sys.argv:
    args=sys.argv[sys.argv.index('--')+1:]
    if '--review' in args:
        folder=Path(args[args.index('--review')+1])
        folder.mkdir(parents=True, exist_ok=True)
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Harbor.blend'), compress=True)

for ob in models:
    if '--station-only' in sys.argv and ob.name != 'SignalStation':
        continue
    if '--pier-only' in sys.argv and ob.name != 'PassengerPier':
        continue
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(OUT/(ob.name+'.fbx')), use_selection=True,
                             object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             use_space_transform=True, bake_space_transform=True,
                             mesh_smooth_type='FACE', colors_type='LINEAR',
                             use_triangles=True, add_leaf_bones=False, bake_anim=False)
