"""C-07 harbour, built in metres. Blender 5.3:
blender -b -t 4 --factory-startup --python-exit-code 1 --python ArtSource/Harbor/harbor.py

The lighthouse origin is mean water level. The pier origin is its threshold
at the factory wall. Each is a single draw with UV0 in metres, UV1 surface
type / seeded tonal variation, vertex RGB linear albedo. Optional
-- --review <folder> saves the editable scene for checking outside Assets.
Use -- --pier-only to export just PassengerPier, keeping both seed sequences intact.
"""
from math import cos, sin, tau, pi
from pathlib import Path
import random
import sys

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
        for f in bm.faces:
            rgb, kind, shade = self.paints[f.material_index]
            f.material_index = 0
            k = max(range(3), key=lambda i: abs(f.normal[i]))
            for loop in f.loops:
                x, z, y = loop.vert.co
                loop[uv].uv = ((-z, y), (-x, y), (-x, -z))[k]
                loop[style].uv = (kind, shade)
                loop[colors] = (*rgb, 1)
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


def island():
    # Battered basalt rubble, broad at the waterline, irregular fracture planes.
    # Every stone continues under the lowest tide.
    for row in range(3):
        for i in range(19):
            t = i/18
            x = -13.4 + 23.8*t + j(-.46,.46)
            z = -3.55 + 3.6*row + j(-1.3,1.3)
            if (x+1.4)**2+z*z < 4.1**2:
                continue
            h = j(.66,1.55) * (.4+.6*sin(t*pi))
            size = j(1.05,2)
            r = j(.35,.74)
            pts = [ray((s+j(-.22,.22))*tau/7) for s in range(7)]
            foot = V((x,0,z))
            off = V((j(-.46,.46),0,j(-.45,.45)))
            rings = [[foot+size*pt-Y*(1.16+.037*i+.011*row) for pt in pts],
                     [foot+size*pt*j(.71,.99)+Y*h*j(.16,.55) for pt in pts],
                     [foot+off+size*pt*r+Y*h*(1+pt.x*.22-pt.z*.1) for pt in pts]]
            loft(rings,rnd.choice((stone,rock,rock,rock)))
    base = V((-1.25,0,0))
    drum(base,[(-1,6.46),(1.94,6.03)],seal,28)
    for row in range(3):
        y = -.36+row*.76
        for i in range(28):
            a = (i+.5*row)*tau/28
            r = 6.66-.13*row
            block(base,a+.002,a+tau/28-.002,y,y+.74,r,r-.13,.65,stone,.032)
    drum(base,[(1.88,6.5),(2.23,6.45),(2.31,6.37)],screed,28,.029)
    # Lower steps disappear into the water. Outer end follows the rock shoal.
    for i in range(7):
        h=2.15-.274*i
        box((5.12+i*.38,(h-.9)*.5,-.35),(.377,h+.9,2.42),stone,.034)


def tower():
    island()
    drum(ORIGIN,[(2.278,2.94),(2.524,2.92)],grey,12,.033)
    drum(ORIGIN,[(2.49,2.69),(10.87,1.972)],seal)
    # Five belts of pressed sheet. Corner bolts sit on the panel seams.
    for ring in range(5):
        y=2.51+ring*1.63
        r=2.74-ring*.14
        for side in range(12):
            a=(side-.5)*tau/12
            block(ORIGIN,a+.002,a+tau/12-.002,y,y+1.615,r,r-.14,.14,
                  stripe if ring%2 else ivory,.014)
            if side>4 and side<8:
                continue
            for h in (.11,1.49):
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
        rod(n*2.73+Y*11.14,n*2.73+Y*12.07,.041,steel)
        if i!=2:
            for h in (11.61,12.05):
                rod(n*2.73+Y*h,ray(a+tau/12-.006)*2.73+Y*h,.037,lip)
    # Lantern glazing, lead flashing and copper standing seams.
    drum(ORIGIN,[(11.16,1.88),(11.35,1.88)],grey)
    for i in range(12):
        a=(i-.5)*tau/12
        block(ORIGIN,a+.005,a+tau/12-.005,11.31,12.932,1.8,1.8,.09,spare if i==1 else lens)
        rod(ray(a)*1.8+Y*11.26,ray(a)*1.8+Y*12.961,.065,steel)
    drum(ORIGIN,[(12.87,1.87),(12.99,2.02)],steel)
    drum(ORIGIN,[(12.98,2.07),(13.14,1.98),(13.94,.17)],roof)
    for i in range(12):
        v=ray((i+.5)*tau/12)
        rod(v*2.01+Y*13.138,v*.145+Y*13.99,.029,oxide,5)
    drum(ORIGIN,[(13.85,.21),(14.03,.21),(14.05,.12),(14.36,.12)],grey,9)
    # Cleated personnel hatch with protective flashing.
    box((-.21,3.32,-2.62),(1.13,2.06,.29),steel,.029)
    box((-.21,3.32,-2.77),(.95,1.93,.069),grey,.022)
    for y in (2.79,3.94):
        box((-.68,y,-2.818),(.16,.16,.061),bolt,.008)
    rod((.056,3.38,-2.82),(.23,3.38,-2.82),.032,bolt)
    box((1.15,3.48,-2.39),(.58,.7,.46),saffron,.042)
    rod((1.15,3.79,-2.42),(1.15,7.01,-2.05),.038,saffron)
    for y in (4.16,5.32,6.51):
        rod((1.15,y,-2.54+.117*(y-3)),(1.15,y,-1.74),.045,steel)
    ladder()
    annex()

def ladder():
    # The upper flight steps in from a cantilevered intermediate landing.
    for y1,y2,x,z in ((2.3,7.76,2.91,-.64),(6.63,12.03,2.75,-.32)):
        for side in (-1,1):
            rod((x,y1,z+side*.276),(x,y2,z+side*.276),.051,saffron)
            for y in (y1+.42,y2-1.24):
                rod((x,y,z+side*.276),(1.75,y,z+side*.276),.045,grey)
        for k in range(14):
            y=y1+.21+.305*k
            rod((x,y,z-.283),(x,y,z+.283),.032,saffron)
    # Safety hoop. The mast is recessed behind the walk so the exit stays open.
    for h in (7.53,8.64,9.75,10.86,11.94):
        arc((3.018,h,-.32),X,Z,.414,.036,saffron,14)
    for a in (-1.39,0,1.39):
        n=V((cos(a),0,sin(a)))*.414
        rod(V((3.018,7.51,-.32))+n,V((3.018,11.98,-.32))+n,.028,saffron,5)
    box((2.72,6.59,-.76),(1.66,.158,1.69),steel,.023)
    for z in (-1.43,-.16):
        beam((1.68,5.77,z),(3.28,6.55,z),.132,grey,.015)
    for x,z in ((1.93,-1.56),(3.51,-1.56),(3.51,.047)):
        rod((x,6.59,z),(x,7.494,z),.033,steel)
    for y in (7.056,7.49):
        rod((1.93,y,-1.56),(3.51,y,-1.56),.034,grey)
        rod((3.51,y,-1.56),(3.51,y,.047),.034,grey)


def annex():
    box((-4.13,3.234,-.396),(4.86,1.95,3.02),plaster,.048)
    for x in (-6.49,-6.02,-5.51,-4.88,-4.29,-3.69,-3.02):
        box((x,2.462,-1.942),(.46,.32,.16),stone,.031)
    for y in (2.82,3.136,3.456,3.79,4.10):
        box((-6.432,y,-1.926),(j(.23,.46),.304,.088),stone,.019)
    box((-4.14,4.419,-.43),(5.17,.16,3.61),steel,.03,rot(-.162,'X'))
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


def factory_gate():
    # A splayed entrance makes the doors visible from C-07 along the wall.
    kit.rot=rot(-.558)
    kit.pos=V((0,0,1.56))
    box((0,1.86,-1.68),(4.88,3.72,3.3),stone,.047)
    for x in (-2.025,2.025):
        box((x,1.986,.143),(.57,3.98,.542),screed,.036)
    box((0,3.672,.154),(4.646,.656,.559),screed,.038)
    box((0,1.695,.026),(3.524,3.396,.171),seal,.021)
    for sign in (-1,1):
        x=.822*sign
        box((x,1.634,.112),(1.614,3.19,.134),panel,.024)
        box((x,.26,.197),(1.53,.38,.066),grey,.014)
        box((x-.203*sign,2.059,.197),(.558,1.189,.062),bolt,.011)
        box((x-.203*sign,2.059,.224),(.481,1.125,.058),seal,.01)
        for k in (-1,1):
            rod((x-.203*sign,1.526+.005*k,.255),(x-.203*sign+.21*k,2.06,.255),.016,steel,5)
            rod((x-.203*sign+.21*k,2.069,.255),(x-.203*sign,2.594+.005*k,.255),.016,steel,5)
        for h in (1.01,1.592):
            rod((sign*.198,h,.172),(sign*.198,h,.31),.041,bolt)
        rod((sign*.198,1.01,.31),(sign*.198,1.602,.31),.039,bolt)
        for h in (.62,2.74):
            box((sign*1.618,h,.207),(.187,.256,.099),grey,.012)
    # Clamped conduit to a caged fitting. The power is off.
    rod((0,3.866,.447),(2.125,3.866,.447),.034,steel)
    rod((2.125,3.864,.447),(2.125,.022,.447),.034,steel)
    for y in (.32,1.446,2.814,3.716):
        box((2.125,y,.446),(.141,.049,.122),bolt,.012)
    box((2.125,1.157,.505),(.283,.368,.189),grey,.017)
    rod((0,3.686,.29),(0,3.686,.607),.062,grey)
    box((0,3.55,.593),(.337,.45,.279),screed,.047)
    box((0,3.799,.576),(.481,.125,.371),steel,.025)
    for x in (-.154,0,.154):
        rod((x,3.758,.74),(x,3.306,.74),.019,grey,5)
    for h in (3.317,3.508):
        rod((-.16,h,.74),(.16,h,.74),.02,grey,5)
    kit.pos, kit.rot = ORIGIN, I


def pier():
    # TideShore.Floor bottoms at -5.48 m, the pier datum is +0.74 m.
    # Keep every pile at least 0.65 m into the bed, including the broken bay.
    toe = -6.90
    # Existing vertical wall is z=0. Level threshold and threshold-to-timber joint.
    box((0,-1.672,3.35),(7.07,3.21,6.92),stone,.034)
    box((0,-.222,3.343),(7.285,.441,6.927),screed,.029)
    for x in (-3.542,3.542):
        box((x,-1.058,6.729),(.227,1.817,.247),grey,.028)
    factory_gate()
    for side in (-1,1):
        x=side*3.063
        box((x,-.391,13.677),(.282,.394,13.854),tar,.023)
        for i in range(7):
            z=7.197+i*2.114
            rod((x,-3.257,z),(x,-.205,z),.208,tar,9,.231,toe_y=toe)
            box((x,-.494,z),(.582,.462,.517),grey,.032)
            rod((x+.182*side,-.505,z),(x+.347*side,-.505,z),.078,bolt,7)
            if i<6:
                for s in (-1,1):
                    x2=x+s*.097
                    beam((x2,-.966+.595*s,z),(x2,-.966-.595*s,z+2.114),.137,tar,.017)
    for x in (-1.535,0,1.535):
        box((x,-.424,13.66),(.191,.407,13.716),tar)
    for i in range(44):
        z=6.969+i*.311
        # The last few planks stop at broken supports.
        x0 = -3.55+j(-.044,.044)+(j(.1,.35) if i>40 else 0)
        x1 = 3.55+j(-.036,.036)-(j(.35,1.855) if i>40 else 0)
        box(((x0+x1)/2,j(-.114,-.10),z),(x1-x0,.19,.298),timber,.012)
        if i<40:
            box((x0-.013,-.082,z),(.096,.212,.265),saffron if i%7 else timber,.009)
    for i in range(4):
        x=-2.81+i*.47
        end=V((x+j(-.145,.096),j(-1.19,-.751),j(21.75,22.47)))
        beam((x,-.191,20.245),end,.173,tar,.018)
        beam(end,end+V((j(-.067,.067),-.26,.34)),.064,timber)
    box((0,.013,6.806),(7.11,.061,.398),grey,.006)
    for i in range(18):
        x=-3.281+i*.387
        rod((x,.031,6.816),(x,.077,6.816),.036,bolt,6)
    # The missing outer bay survives as two pairs of leaning piles.
    for z in (21.964,23.421):
        for x in (-2.71,1.96):
            h=j(-.494,-.123)
            rod((x,-3.346,z),(x+.137,h,z+.104),.258,tar,10,.193,toe_y=toe)
            rod((x+.116,h-.278,z+.083),(x+.143,h-.151,z+.106),.218,steel,10)
    for i in range(8):
        z=5.165+2.0*i
        rod((3.45,-.069,z),(3.45,1.01,z),.048,steel)
    for y in (.48,.993):
        rod((3.45,y,5.161),(3.45,y,19.174),.046,lip)
    canopy()
    bench()
    fittings()


def canopy():
    # Six frames. Battens over the outer bay are bare after a storm.
    x, y = .592,2.744
    for side in (-1,1):
        col=x+side*1.49
        box((col,y,12.234),(.168,.148,13.61),steel,.019)
        for i in range(6):
            z=5.64+2.624*i
            rod((col,-.062,z),(col,2.788,z),.087,grey,8)
            box((col,.048,z),(.35,.135,.355),oxide,.018)
            rod((col,.086,z),(col,.333,z),.146,oxide,8,.106)
            beam((col,2.41,z),(col,2.763,z+(.4 if i<5 else -.4)),.073,oxide)
            box((col,2.665,z),(.234,.226,.224),bolt,.028)
    for i in range(6):
        z=5.64+2.624*i
        arc((x,y,z),X,Y,1.49,.091,oxide,22,6,pi+.026)
        arc((x,y,z),X,Y,1.41,.041,steel,22,5,pi-.043,.022)
    # Rolled sheet with a ragged edge, retaining a continuous double skin.
    rings=[]
    for i in range(23):
        a=.017+i*(pi-.034)/22
        v=cos(a)*X+sin(a)*Y
        p=V((x,y,0))
        end=(16.112 if i>=9 else 14.044)+j(-.428,.289)
        rings.append([p+v*r+Z*z for r,z in ((1.508,5.581),(1.508,end),(1.556,end),(1.556,5.581))])
    loft(rings,roof)
    for k in range(1,8,2):
        arc((x,y,5.64+1.312*k),X,Y,1.57,.034,bolt,22,5,pi+.036)
    for a in (.54,1.61,2.46):
        v=cos(a)*X+sin(a)*Y
        p=V((x,y,0))+v*1.393
        rod(p+Z*5.599,p+Z*18.809,.034,grey)


def bench():
    x,z=2.76,5.32
    for i in (-1,1):
        for s in (-1,1):
            beam((x+.239*i,0,z+.87*s),(x+.149*i,.426,z+.87*s),.071,steel,.008)
        beam((x+.27,.332,z+.87*i),(x+.38,.966,z+.87*i),.068,steel)
        box((x,.388,z+.87*i),(.59,.11,.092),grey,.017)
    for i in range(3):
        box((x-.167+i*.162,.471,z),(.151,.073,2.191),oak,.016)
        box((x+.292+i*.023,.615+i*.15,z),(.061,.132,2.193),timber,.013,rot(-.144,'Z'))


def fittings():
    # Swan-neck lantern, mooring bollard, chain and tyre fender.
    x,z=-2.669,18.959
    box((x,.028,z),(.39,.116,.386),oxide,.021)
    rod((x,.064,z),(x,.482,z+.051),.196,grey,9,.126)
    rod((x,.381,z+.048),(x+.28,3.552,z+.534),.103,lip,10,.066)
    p=V((x+.28,3.552,z+.104))
    arc(p,Z,Y,.43,.071,grey,14,7,pi+.023)
    rod(p-.43*Z,p-.43*Z-.211*Y,.094,grey)
    drum(p-.43*Z,[(-.368,.281),(-.293,.257),(-.181,.109)],steel)
    drum(p-.43*Z,[(-.512,.065),(-.391,.15),(-.31,.145)],bolt)
    box((-3.104,.059,10.756),(.654,.154,.714),oxide,.035)
    drum(V((-3.104,.119,10.756)),[(0,.229),(.097,.194),(.321,.19),(.347,.243),(.393,.299),
                                         (.454,.306),(.514,.261),(.558,.154)],grey,12)
    arc((-3.657,-.64,8.817),Y,Z,.387,.127,seal,20,9)
    for i in range(7):
        n=(X if i%2 else Z)
        arc((-3.598,-.321+i*.066,8.817),n,Y,.056,.013,oxide,8,4)
    rod((-3.595,.07,8.825),(-3.21,-.049,8.825),.028,grey)


for name, build in [('SignalStation', tower), ('PassengerPier', pier)]:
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

# Build both in order even on a partial export, as they share the same RNG.
for ob in models:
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
